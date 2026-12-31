using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class RobustTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-robust").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    private static readonly Cover Big = new([.. new byte[] { 0xFF, 0xD8, 0xFF }, .. new byte[3_000_000]], "image/jpeg", ".jpg", "x");

    private async Task<Settings> RipAsync(params string[] titles)
    {
        var s = new Settings { TargetFolder = _dir, WriteMp3 = true, WriteFlac = true, SaveCoverFile = false };
        foreach (var (title, toc) in titles.Zip([Demo.Toc, Demo.UnknownToc]))
            await new Ripper(new SimulatedDrive(toc), toc, s).RunAsync(new() { Artist = "Wer", Title = title, Year = "1986", Tracks = [new() { Number = 1, Title = "Eins", Artist = "Wer" }, new() { Number = 2, Title = "Zwei", Artist = "Wer" }] }, [1, 2], null);
        return s;
    }

    private string[] Files(string pattern = "*") => [.. Directory.GetFiles(_dir, pattern, SearchOption.AllDirectories).Order()];

    [Fact]
    public async Task EinAbbruchBeimSchreibenLässtDasOriginalHeil()
    {
        await RipAsync("Eins");
        foreach (var file in Files("*.flac").Concat(Files("*.mp3")))
        {
            var before = File.ReadAllBytes(file);
            // Bricht mittendrin ab.
            Assert.Throws<IOException>(() => SafeFile.EditMusic(file, copy => { File.WriteAllText(copy, "halb"); throw new IOException("voll"); }));
            // Läuft durch, hat aber die Musik beschädigt.
            Assert.Throws<IOException>(() => SafeFile.EditMusic(file, copy => { using var f = File.OpenWrite(copy); f.SetLength(f.Length - 2000); }));
            Assert.Equal(before, File.ReadAllBytes(file));

            var music = SourceCleanup.AudioHash(file);
            SafeFile.EditMusic(file, copy => Tagger.Write(copy, Path.GetExtension(file), new() { Title = "Neu" }, new() { Title = "Lied" }, Big, new(), null));
            Assert.Equal(music, SourceCleanup.AudioHash(file));
            Assert.Equal((3_000_003, "Lied"), Tagger.Read(file, TagLib.ReadStyle.None, f => (f.Tag.Pictures[0].Data.Count, f.Tag.Title)));
        }
        Assert.DoesNotContain(Files(), f => f.EndsWith(SafeFile.PartSuffix));
    }

    [Fact]
    public async Task EinAbgebrochenesBearbeitenStelltDenAltenOrdnerWiederHer()
    {
        var s = await RipAsync("Eins");
        var item = Assert.Single(Collection.Scan(_dir).Items);
        string[] Album() => [.. Files().Where(f => Path.GetExtension(f) != ".txt")];
        var before = Album();
        var journal = new RenameJournal(Path.Combine(_dir, "..", Path.GetFileName(_dir) + ".json"));
        var album = new TagEdit { Title = "Anders" }.Apply(item.Album, new Dictionary<int, (string, string)>());
        // Ein Ordner steht dort, wo die neue cd-info.json hingehört.
        var target = Path.GetDirectoryName(Retagger.Plan(item.RecordPath, item.Record, album, s)[0].To)!;
        Directory.CreateDirectory(Path.Combine(target, "cd-info.json"));
        Assert.ThrowsAny<Exception>(() => Retagger.Write(item.RecordPath, album, null, s, true, journal));
        Assert.Equal(before, Album());
        Assert.False(journal.Waiting);
    }

    [Fact]
    public void AbgeschnitteneMp3FälltAuf()
    {
        foreach (var mode in new[] { Mp3Mode.Cbr, Mp3Mode.Vbr })
        {
            var file = Path.Combine(_dir, $"{mode}.mp3");
            var random = new Random(1);
            var pcm = new byte[44100 * 4 * 7];
            for (var i = 0; i < pcm.Length; i += 2) pcm[i + 1] = (byte)random.Next(-20, 20);
            using (var e = Encoder.CreateMp3(file, mode, 0, 320)) { e.Write(pcm); e.Finish(); }
            Assert.True(Encoder.IsWholeMp3(file, 44100 * 7));
            Assert.False(Encoder.IsWholeMp3(file, 44100 * 7 + 5000));
            using (var f = File.OpenWrite(file)) f.SetLength(f.Length - 700);
            Assert.False(Encoder.IsWholeMp3(file, 44100 * 7));
        }
    }

    [Fact]
    public async Task EinBeschädigtesAlbumVerdecktDieÜbrigenNicht()
    {
        await RipAsync("Eins", "Zwei");
        var records = Files("cd-info*.json");
        // Musik beschädigt, Angaben heil: Das Album bleibt sichtbar.
        foreach (var file in Directory.GetFiles(Path.GetDirectoryName(records[0])!, "*.mp3")) File.WriteAllBytes(file, [.. "ID3"u8, 3, 0, 0, 0, 0, 0, 90, .. "APIC"u8, 0, 0, 0, 80, 0, 0, 1]);
        Assert.Equal(2, Collection.Scan(_dir).Items.Count);
        // Unvollständige Angaben.
        foreach (var text in new[] { "", "{", "null", "[]", "{\"Tracks\":[null]}", "{\"Tracks\":[{\"Number\":1}],\"Album\":{\"Artist\":null,\"Tracks\":[null]}}", "{\"Tracks\":[{\"Number\":1,\"Files\":null},{\"Number\":1}],\"Album\":null}" })
        {
            File.WriteAllText(records[0], text);
            var found = Collection.Scan(_dir);
            Assert.Contains(found.Items, i => i.RecordPath == records[1]);
            Assert.Equal(text.Contains("Number") ? [] : [records[0]], found.Unreadable);
        }
    }

    [Fact]
    public void DateinamenInDenAngabenZeigenNurInDenEigenenOrdner()
    {
        var files = AlbumRecord.Parse("""{"Tracks":[{"Number":1,"Files":["a.mp3","../b.mp3","//server/x/c.mp3","\\\\server\\x\\d.mp3","C:e.mp3","..",null,"Teil: 1.mp3"]}]}""").Tracks[0].Files;
        Assert.Equal(["a.mp3", "b.mp3", "c.mp3", "d.mp3", "Teil: 1.mp3"], files);
    }

    [Fact]
    public void BeschädigteMusikMeldetSichImmerGleich()
    {
        var random = new Random(3);
        var file = Path.Combine(_dir, "x");
        foreach (var (kind, start) in new[] { (".ogg", "OggS"), (".wma", "\u0030\u0026"), (".mp3", "ID3"), (".flac", "fLaC"), (".m4a", "    ftyp"), (".ape", "MAC "), (".wv", "wvpk") })
            for (var n = 0; n < 40; n++)
            {
                var data = new byte[random.Next(0, 400)];
                random.NextBytes(data);
                File.WriteAllBytes(file, [.. System.Text.Encoding.Latin1.GetBytes(start), .. data]);
                try { Tagger.Read(file, TagLib.ReadStyle.Average, f => f.Tag.Title, kind); }
                catch (Exception e) when (e is IOException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { }
            }
    }

    private sealed class Silence : ISoundOutput { public void Start(Render render, Action<string> problem) { } public void Stop() { } }

    /// <summary>Ein unerwarteter Fehler in einem Hintergrundfaden würde das ganze Programm beenden, hier den Testlauf.</summary>
    [Fact]
    public void UnlesbareStückeBeendenDenPlayerNicht()
    {
        static ISound Open(PlayItem i, CancellationToken ct) => throw new NullReferenceException("kaputt");
        PlayItem[] items = [new("/a.ogg", "Wer", "a", "", 1), new("/b.wma", "Wer", "b", "", 1)];
        using (var player = new Player(new() { SameLoudness = true }, Open, new Silence()))
        {
            player.Add(items);
            player.Start(items[0]);
            for (var i = 0; i < 300 && items.Any(x => x.Problem == ""); i++) Thread.Sleep(10);
            Assert.All(items, i => Assert.Equal("kaputt", i.Problem));
        }
        var decks = new Decks(Open, new Silence());
        decks.Load(0, items[0]);
        for (var i = 0; i < 300 && decks[0].Loading; i++) Thread.Sleep(10);
        Assert.Equal("kaputt", decks[0].Problem);
    }

    private sealed class Odd(float value) : ISound
    {
        private int _left = 44100;
        public long Length => 44100;
        public int Read(Span<float> target) { var n = Math.Min(_left, target.Length / 2); target.Fill(value); _left -= n; return n; }
        public void Seek(long frame) { }
        public void Dispose() { }
    }

    [Fact]
    public void UngültigeWerteKommenNichtInDenSpeicher()
    {
        Assert.Equal([0, 0, 0, 0.5f], new[] { float.NaN, float.PositiveInfinity, 1e30f, 0.5f }.Select(Sound.Valid));
        var (music, file) = (Path.Combine(_dir, "a.flac"), Path.Combine(_dir, "lautheit.json"));
        File.WriteAllText(music, "x");
        var store = new LoudnessStore(file);
        store.Add(music, Loudness.Measure(new Odd(float.NaN)));
        store.Add(music, new(-10, 1));
        store.Save();
        Assert.Equal(-10, new LoudnessStore(file).Find(music)!.Lufs);
    }

    [Fact]
    public void ÜbertragenÄndertNurSeinenOrdner()
    {
        var (source, target, outside) = (Path.Combine(_dir, "Sammlung"), Path.Combine(_dir, "Player"), Path.Combine(_dir, "Fremd"));
        foreach (var d in new[] { source, target, outside }) Directory.CreateDirectory(d);
        File.WriteAllText(Path.Combine(source, "a.mp3"), "Musik");
        File.WriteAllText(Path.Combine(target, "alt.mp3"), "alt");
        var other = Path.Combine(outside, "wichtig.mp3");
        File.WriteAllText(other, "wichtig");
        Directory.CreateSymbolicLink(Path.Combine(target, "Verweis"), outside);
        var entry = """{"Size":7,"Modified":"2026-01-01T00:00:00Z","Sha256":"AA"}""";
        var json = System.Text.Json.JsonSerializer.Serialize(other);
        foreach (var player in new[] { true, false })
        {
            File.WriteAllText(Path.Combine(target, "alt.mp3"), "alt");
            File.WriteAllText(Path.Combine(target, Backup.ManifestName), $$$"""{"Source":null,"Files":{"../Fremd/wichtig.mp3":{{{entry}}},{{{json}}}:{{{entry}}},"C:/x":{{{entry}}},"a/../../Fremd/wichtig.mp3":{{{entry}}},"Verweis/wichtig.mp3":{{{entry}}},"alt.mp3":{{{entry}}},"ALT.mp3":{{{entry}}},"leer":null} }""");
            var plan = new Backup(source, target, player).Scan();
            Assert.Equal(["Verweis/wichtig.mp3", "alt.mp3"], plan.Steps.Where(s => s.Action == BackupAction.Removed).Select(s => s.Path).Order(StringComparer.Ordinal));
            new Backup(source, target, player).Run(plan);
            Assert.True(File.Exists(other));
            Assert.False(File.Exists(Path.Combine(target, "alt.mp3")));
        }
    }
}
