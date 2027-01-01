using System.Security.Cryptography;
using PhonoCrate.Core;

namespace PhonoCrate.Tests;

/// <summary>MP3 aus vorhandenen Dateien, neben die Sammlung und auf Stick oder Gerät.</summary>
public class Mp3Tests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-mp3").FullName;
    private string Root => Path.Combine(_dir, "Musik");
    private string Stick => Path.Combine(_dir, "Stick", "Musik");
    private Settings Settings => new() { TargetFolder = Root, Mp3Mode = Mp3Mode.Cbr, Mp3Bitrate = 192 };
    private static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
    private static string? NoTool() => null;

    private CollectionItem Album(string folder, string extension, bool embed, params string[] titles)
    {
        var path = Directory.CreateDirectory(Path.Combine(Root, folder)).FullName;
        var toc = Demo.MakeToc(titles.Select((_, i) => 3 + i).ToArray());
        var album = new AlbumInfo { Artist = "AC/DC", Title = folder, Year = "1980", Genre = "Rock", Tracks = [.. titles.Select((t, i) => new TrackInfo { Number = i + 1, Title = t })] };
        var results = titles.Select((t, i) => new TrackResult(i + 1, TrackState.Done, [Path.Combine(path, $"{i + 1:00} - {t}{extension}")], "", "AB", 3)).ToList();
        var cover = OnlineData.ToCover(Demo.CoverImage(), "")!;
        for (var i = 0; i < titles.Length; i++)
        {
            var file = results[i].Files[0];
            using (var e = extension == ".flac" ? Encoder.CreateFlac(file, 5) : Encoder.CreateMp3(file, Mp3Mode.Cbr, 0, 128))
            {
                var pcm = new byte[44100 * 4 * (3 + i)];
                for (var n = 0; n < pcm.Length / 4; n++) BitConverter.TryWriteBytes(pcm.AsSpan(n * 4), (short)(8000 * Math.Sin(n * 0.06)));
                e.Write(pcm);
                e.Finish();
            }
            Tagger.Write(file, extension, album, album.Tracks[i], embed ? cover : null, Settings, toc);
        }
        File.WriteAllBytes(Path.Combine(path, "cover.jpg"), cover.Data);
        AlbumRecord.Create(path, toc, album, results).Save(Path.Combine(path, "cd-info.json"));
        return CollectionItem.Read(Path.Combine(path, "cd-info.json"))!;
    }

    private static (CollectionItem, int?)[] All(params CollectionItem[] items) => [.. items.Select(i => (i, (int?)null))];

    [Theory, InlineData(true), InlineData(false)]
    public void Mp3LiegtNebenFlac(bool embed)
    {
        var item = Album("Back in Black", ".flac", embed, "Hells Bells", "Shoot to Thrill");
        var before = Directory.GetFiles(item.Folder, "*.flac").ToDictionary(f => f, Hash);
        var plan = Mp3Maker.Plan(All(item));
        Assert.Equal((2, 0, 0), (plan.Songs.Count, plan.Done, plan.Other));
        var finished = new List<string>();
        Assert.Empty(new Mp3Maker(Settings, NoTool).Run(plan.Songs, finished.Add));
        Assert.Equal([item.RecordPath], finished);

        Assert.All(before, f => Assert.Equal(f.Value, Hash(f.Key)));
        var now = CollectionItem.Read(item.RecordPath)!;
        Assert.Equal([".flac", ".mp3"], now.CompleteFormats.Order());
        // Prüfsumme und Bestätigung der CD bleiben, und das Album gilt weiter als bestätigtes Original.
        Assert.All(now.Record.Tracks, t => Assert.Equal(("AB", 3, 2), (t.Checksum, t.Confirmed, t.Files.Count)));
        Assert.Equal(QualityGrade.Confirmed, now.Quality!.Grade);
        using (var file = TagLib.File.Create(Path.Combine(item.Folder, "02 - Shoot to Thrill.mp3")))
        {
            Assert.Equal(("Shoot to Thrill", "AC/DC", "Back in Black", 1980u, 2u, "Rock"), (file.Tag.Title, file.Tag.JoinedAlbumArtists.Replace("; ", "/"), file.Tag.Album, file.Tag.Year, file.Tag.Track, file.Tag.FirstGenre));
            Assert.Equal(Demo.CoverImage(), Assert.Single(file.Tag.Pictures).Data.Data);
            Assert.InRange(file.Properties.Duration.TotalSeconds, 3.9, 4.2);
            Assert.Equal(192, file.Properties.AudioBitrate);
        }
        Assert.Empty(Directory.GetFiles(item.Folder, "*" + SafeFile.PartSuffix));

        // Ein zweites Mal gibt es nichts mehr zu tun.
        plan = Mp3Maker.Plan(All(now));
        Assert.Equal((0, 2, 0), (plan.Songs.Count, plan.Done, plan.Other));
    }

    [Fact]
    public void FremdesUndBeschädigtesBleibtUnberührt()
    {
        var item = Album("X", ".flac", false, "Eins", "Zwei", "Drei");
        var foreign = Path.Combine(item.Folder, "01 - Eins.mp3");
        File.WriteAllText(foreign, "etwas anderes");
        var broken = Path.Combine(item.Folder, "02 - Zwei.flac");
        File.WriteAllBytes(broken, File.ReadAllBytes(broken)[..^3000]);
        var problems = new Mp3Maker(Settings, NoTool).Run(Mp3Maker.Plan(All(item)).Songs, _ => { });
        Assert.Equal([1, 2], problems.Select(p => p.Song.Number).Order());
        Assert.Equal("etwas anderes", File.ReadAllText(foreign));
        Assert.False(File.Exists(Path.ChangeExtension(broken, ".mp3")));
        Assert.Equal([1, 1, 2], CollectionItem.Read(item.RecordPath)!.Record.Tracks.Select(t => t.Files.Count));
    }

    [Fact]
    public void NurFlacWirdUmgewandeltUndHochaufgelöstesBrauchtFfmpeg()
    {
        var old = Album("Alt", ".mp3", false, "Eins");
        Assert.Equal((0, 1, 0), Mp3Maker.Plan(All(old)) is var p ? (p.Songs.Count, p.Done, p.Other) : default);
        var item = Album("Neu", ".flac", true, "Eins");
        var flac = Path.Combine(item.Folder, "01 - Eins.flac");
        using (var run = System.Diagnostics.Process.Start("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", "sine=frequency=440:duration=3:sample_rate=96000", "-ac", "2", "-sample_fmt", "s32", flac])) run.WaitForExit();
        var songs = Mp3Maker.Plan(All(item)).Songs;
        Assert.Contains("ffmpeg", Assert.Single(new Mp3Maker(Settings, NoTool).Run(songs, _ => { })).Problem);
        Assert.Empty(new Mp3Maker(Settings, () => "ffmpeg").Run(songs, _ => { }));
        using var file = TagLib.File.Create(Path.ChangeExtension(flac, ".mp3"));
        Assert.Equal("Eins", file.Tag.Title);
        Assert.InRange(file.Properties.Duration.TotalSeconds, 2.9, 3.2);
    }

    [Fact]
    public void StickBekommtMp3InDerselbenOrdnung()
    {
        var (a, b) = (Album("A", ".flac", true, "Eins", "Zwei"), Album("B", ".mp3", false, "Drei"));
        var before = Directory.GetFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash);
        var export = new DeviceExport(Settings, Stick, true, NoTool);
        var plan = export.Plan([(a, null), (b, 1)]);
        Assert.Equal(["A/cover.jpg", "A/01 - Eins.mp3", "A/02 - Zwei.mp3", "B/cover.jpg", "B/01 - Drei.mp3"], plan.Select(s => s.Path));
        Assert.Equal(5, export.Run(plan, "Unterwegs: laut"));
        Assert.All(plan, s => Assert.Equal("", s.Error));
        // Vorhandenes MP3 wird kopiert und nicht noch einmal komprimiert.
        Assert.Equal(before[Path.Combine(b.Folder, "01 - Drei.mp3")], Hash(Path.Combine(Stick, "B", "01 - Drei.mp3")));
        using (var file = TagLib.File.Create(Path.Combine(Stick, "A", "02 - Zwei.mp3"))) Assert.Equal("Zwei", file.Tag.Title);
        var list = Assert.Single(Directory.GetFiles(Stick, "*.m3u8"));
        Assert.Equal(["A/01 - Eins.mp3", "A/02 - Zwei.mp3", "B/01 - Drei.mp3"], File.ReadAllLines(list).Where(l => l[0] != '#'));
        // Die Sammlung ist unverändert, und beim zweiten Mal ist alles aktuell.
        Assert.Equal(before, Directory.GetFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash));
        Assert.Equal(0, export.Run(plan, "Unterwegs: laut"));
        // Eine andere Qualität ersetzt nur die umgewandelten Titel.
        var other = Settings;
        other.Mp3Bitrate = 128;
        export = new DeviceExport(other, Stick, true, NoTool);
        Assert.Equal(2, export.Run(export.Plan(All(a, b))));
    }

    [Fact]
    public void FremdesAufDemStickBleibt()
    {
        var a = Album("A", ".flac", false, "Eins");
        Directory.CreateDirectory(Path.Combine(Stick, "A"));
        File.WriteAllText(Path.Combine(Stick, "A", "01 - Eins.flac"), "von früher");
        var export = new DeviceExport(Settings, Stick, false, NoTool);
        var plan = export.Plan(All(a));
        Assert.Equal(1, export.Run(plan));
        Assert.NotEqual("", plan.Single(s => s.Item != null).Error);
        Assert.Equal("von früher", File.ReadAllText(Path.Combine(Stick, "A", "01 - Eins.flac")));
        Assert.Throws<IOException>(() => new DeviceExport(Settings, Path.Combine(Root, "Stick"), true, NoTool).Run(plan));
        Assert.Throws<IOException>(() => new DeviceExport(Settings, "", true, NoTool).Run(plan));
    }

    [Fact]
    public void AbbrechenHinterlässtNichts()
    {
        var a = Album("A", ".flac", false, "Eins", "Zwei", "Drei");
        using var stop = new CancellationTokenSource();
        var export = new DeviceExport(Settings, Stick, true, NoTool);
        Assert.ThrowsAny<OperationCanceledException>(() => export.Run(export.Plan(All(a)), "", new Now(p => { if (p.Text.Contains("02")) stop.Cancel(); }), stop.Token));
        Assert.DoesNotContain(Directory.GetFiles(Stick, "*", SearchOption.AllDirectories), f => f.EndsWith(SafeFile.PartSuffix));
        Assert.True(File.Exists(Path.Combine(Stick, "A", "01 - Eins.mp3")));
        Assert.Equal(2, export.Run(export.Plan(All(a))));
        using var none = new CancellationTokenSource();
        none.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => new Mp3Maker(Settings, NoTool).Run(Mp3Maker.Plan(All(a)).Songs, _ => { }, null, none.Token));
    }

    private sealed class Now(Action<(string Text, double Fraction)> action) : IProgress<(string Text, double Fraction)> { public void Report((string, double) value) => action(value); }
}
