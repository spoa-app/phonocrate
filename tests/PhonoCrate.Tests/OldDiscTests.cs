using System.Buffers.Binary;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

/// <summary>Versteckte Titel vor dem ersten Lied und CDs mit angehobenen Höhen.</summary>
public sealed class OldDiscTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("alt").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly Toc Plain = new([new(1, 150 + 900, true), new(2, 1800, true), new(3, 2400, true)], 3000);
    private static Toc Found(SimulatedDrive d) => HiddenTrack.Find(d, d.Toc);

    private Task<RipResult> Rip(SimulatedDrive d, Toc toc, AlbumInfo album, Action<Settings>? change = null, params int[] tracks)
    {
        var s = new Settings { TargetFolder = _dir, WriteMp3 = false, WriteFlac = true };
        change?.Invoke(s);
        return new Ripper(d, toc, s).RunAsync(album, tracks, null);
    }

    [Fact]
    public void VersteckterTitelAendertKeineKennung()
    {
        var toc = Found(new SimulatedDrive(Plain));
        Assert.Equal((0, 150, 900), (toc.Hidden!.Number, toc.Hidden.Offset, toc.SectorsOf(toc.Hidden)));
        Assert.Equal((Plain.MusicBrainzId, Plain.FreedbId, Plain.MusicBrainzToc, Plain.TotalSeconds), (toc.MusicBrainzId, toc.FreedbId, toc.MusicBrainzToc, toc.TotalSeconds));
        Assert.Equal([1, 2, 3], toc.AudioTracks.Select(t => t.Number));
        Assert.Equal([0, 1, 2, 3], toc.AllAudio.Select(t => t.Number));
    }

    [Fact]
    public void StilleUnlesbaresUndKurzeAbstaendeSindKeinTitel()
    {
        var silent = Found(new SimulatedDrive(Plain) { Disturb = (_, data) => data.Span.Clear() });
        Assert.Equal((null, true), (silent.Hidden, silent.SilentBefore));
        var reads = 0;
        var refusing = Found(new SimulatedDrive(Plain) { Disturb = (_, _) => { reads++; throw new IOException("geht nicht"); } });
        Assert.Equal((null, true, 3), (refusing.Hidden, refusing.SilentBefore, reads));
        var usual = Found(new SimulatedDrive(new([new(1, 182, true), new(2, 1800, true)], 3000)));
        Assert.Equal((null, false), (usual.Hidden, usual.SilentBefore));
        // Vor einer CD mit Daten an erster Stelle liegt keine Musik.
        Assert.Null(Found(new SimulatedDrive(new([new(1, 1050, false), new(2, 15000, true)], 30000))).Hidden);
    }

    [Fact]
    public async Task VersteckterTitelWirdMitgespeichertUndBleibtBekannt()
    {
        var drive = new SimulatedDrive(Plain);
        var toc = Found(drive);
        var album = AlbumInfo.Unknown(toc);
        (album.Artist, album.Title) = ("Beispielband", "Versteckspiel");
        album.Tracks.ForEach(t => t.Artist = album.Artist);
        var r = await Rip(drive, toc, album, null, 0, 1, 2, 3);
        Assert.True(r.Success);
        var path = AlbumRecord.PathFor(r.Folders[0], toc);
        var record = AlbumRecord.Load(path);
        Assert.Equal((4, 900), (record.Tracks.Count, record.Toc.SectorsOf(record.Toc.Hidden!)));
        Assert.Equal(toc.MusicBrainzId, record.Toc.MusicBrainzId);
        Assert.StartsWith("00 - Versteckter Titel", record.Tracks[0].Files[0]);
        var item = CollectionItem.Read(path)!;
        Assert.Equal((false, 4, 3), (item.Incomplete, item.TrackCount, item.Checkable));
        // Später ohne die Suche noch einmal gelesen: Der Titel und sein Name bleiben.
        var again = AlbumInfo.Unknown(Plain);
        (again.Artist, again.Title) = (album.Artist, album.Title);
        again.Tracks.ForEach(t => t.Artist = album.Artist);
        await Rip(drive, Plain, again, s => s.ExistingFiles = ExistingFiles.Overwrite, 1, 2, 3);
        record = AlbumRecord.Load(path);
        Assert.Equal([0, 1, 2, 3], record.Tracks.Select(t => t.Number));
        Assert.Equal("Versteckter Titel", record.Album.Tracks[0].Title);
        Assert.False(CollectionItem.Read(path)!.Incomplete);
    }

    [Fact]
    public async Task AbgewaehlterVersteckterTitelFehltNicht()
    {
        var drive = new SimulatedDrive(Plain);
        var toc = Found(drive);
        var r = await Rip(drive, toc, AlbumInfo.Unknown(toc), null, 1, 2, 3);
        Assert.False(CollectionItem.Read(AlbumRecord.PathFor(r.Folders[0], toc))!.Incomplete);
    }

    [Fact]
    public void KennlinieStimmtMitDerNormUeberein()
    {
        static double Wanted(double f)
        {
            double Part(double micro) => 1 + Math.Pow(2 * Math.PI * f * micro * 1e-6, 2);
            return 10 * Math.Log10(Part(15) / Part(50));
        }
        for (var f = 20.0; f <= 20000; f *= 1.05) Assert.True(Math.Abs(Deemphasis.GainAt(f) - Wanted(f)) <= 0.1, $"{f:0} Hz: {Deemphasis.GainAt(f):0.000} statt {Wanted(f):0.000}");
    }

    [Theory]
    [InlineData(400)]
    [InlineData(10000)]
    public void KorrekturWirktAuchStueckweise(double frequency)
    {
        var pcm = new byte[44100 * 4];
        for (var i = 0; i < 44100; i++)
            for (var c = 0; c < 2; c++) BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 4 + c * 2), (short)(10000 * Math.Sin(2 * Math.PI * frequency * i / 44100)));
        var whole = (byte[])pcm.Clone();
        new Deemphasis().Apply(whole);
        var parts = (byte[])pcm.Clone();
        var filter = new Deemphasis();
        for (var at = 0; at < parts.Length; at += 2352) filter.Apply(parts.AsSpan(at, Math.Min(2352, parts.Length - at)));
        Assert.Equal(whole, parts);
        static double Power(byte[] b) => Enumerable.Range(4410, 30000).Sum(i => Math.Pow(BinaryPrimitives.ReadInt16LittleEndian(b.AsSpan(i * 4)), 2));
        Assert.Equal(Deemphasis.GainAt(frequency), 10 * Math.Log10(Power(whole) / Power(pcm)), 0.02);
        var silence = new byte[4000];
        new Deemphasis().Apply(silence);
        Assert.All(silence, b => Assert.Equal(0, b));
    }

    private static byte[] Sub(int control, int address = 1, bool broken = false)
    {
        var q = new byte[12];
        q[0] = (byte)(control << 4 | address);
        q[1] = 3;
        var crc = Subcode.Crc(q.AsSpan(0, 10));
        (q[10], q[11]) = ((byte)(crc >> 8), (byte)(broken ? crc ^ 1 : crc));
        // In den übrigen Bits stehen andere Kanäle.
        return [.. Enumerable.Range(0, 96).Select(i => (byte)(0x80 | ((q[i / 8] >> (7 - i % 8) & 1) << 6) | i & 0x3F))];
    }

    [Fact]
    public void AngehobeneHoehenStehenNebenDerMusik()
    {
        static bool? Read(params byte[][] s) => Subcode.Emphasis(s.Select(x => (ReadOnlyMemory<byte>)x));
        Assert.True(Read(Sub(1), Sub(1), Sub(0)));
        Assert.False(Read(Sub(0), Sub(2), Sub(1)));
        // Kopierbit gesetzt, ISRC statt Zeit, kaputte Prüfsumme, Datentitel.
        Assert.True(Read(Sub(3)));
        Assert.Null(Read(Sub(1, 3), Sub(1, 1, true), Sub(5), new byte[96]));
        // Prüfsumme wie im Standard: CRC-16 mit 0x1021, umgekehrt gespeichert.
        Assert.Equal(~0x31C3 & 0xFFFF, Subcode.Crc("123456789"u8));
    }

    [Theory]
    [InlineData(true, null, true, true)]
    [InlineData(false, true, true, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, null, false, false)]
    public async Task NurDieDateiWirdKorrigiertNichtDiePruefsumme(bool toc, bool? subcode, bool setting, bool corrected)
    {
        var disc = new Toc(Plain.Tracks.Select(t => t with { Emphasis = toc }), Plain.LeadOut);
        var album = AlbumInfo.Unknown(disc);
        var usual = await Rip(new SimulatedDrive(Plain), Plain, album, s => s.TargetFolder = Path.Combine(_dir, "a"), 1, 2, 3);
        var r = await Rip(new SimulatedDrive(disc) { Emphasis = subcode }, disc, album, s => (s.TargetFolder, s.CorrectEmphasis) = (Path.Combine(_dir, "b"), setting), 1, 2, 3);
        Assert.Equal(usual.Tracks.Select(t => t.Checksum), r.Tracks.Select(t => t.Checksum));
        Assert.All(r.Tracks, t => Assert.Equal((TrackState.Done, corrected), (t.State, t.Corrected)));
        Assert.Equal(corrected || !setting, r.Tracks[0].Message.Contains("Pre-Emphasis"));
        var path = AlbumRecord.PathFor(r.Folders[0], disc);
        var record = AlbumRecord.Load(path);
        Assert.All(record.Tracks, t => Assert.Equal(corrected, t.Corrected));
        static byte[] Sound(string f) { using var d = FlacInfo.Read(f) is null ? throw new IOException() : File.OpenRead(f); return System.Security.Cryptography.SHA256.HashData(d); }
        Assert.Equal(!corrected, Sound(usual.Tracks[0].Files[0]).AsSpan().SequenceEqual(Sound(r.Tracks[0].Files[0])));
    }

    [Fact]
    public async Task VergleichMitAnderenGiltAuchNachDerKorrektur()
    {
        var database = ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc)!;
        var s = new Settings { TargetFolder = _dir, WriteMp3 = false, WriteFlac = true };
        var r = await new Ripper(new SimulatedDrive(Demo.Toc) { Emphasis = true }, Demo.Toc, s).RunAsync(AlbumInfo.Unknown(Demo.Toc), [1, 2, 3, 4], null, null, default, database);
        Assert.All(r.Tracks.Where(t => t.Confirmed > 0), t => Assert.Contains("Pre-Emphasis", t.Message));
        var path = AlbumRecord.PathFor(r.Folders[0], Demo.Toc);
        var before = AlbumRecord.Load(path).Tracks.Select(t => (t.Confirmed, t.Checksum, t.Unsure)).ToList();
        Assert.Contains(before, t => t.Confirmed > 0);
        // „Kopie prüfen“ darf die absichtlich geänderten Dateien nicht für fehlerhaft halten.
        var results = ChecksumCheck.CheckAlbum(path, database);
        Assert.All(results, t => Assert.Equal(TrackState.Skipped, t.State));
        Assert.Equal(before, AlbumRecord.Load(path).Tracks.Select(t => (t.Confirmed, t.Checksum, t.Unsure)));
    }
}
