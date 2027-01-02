using System.Net;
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

    private WebPlayer Page(List<WebDevice> devices, params CollectionItem[] items) => new(IPAddress.Loopback, 0, new(() => Task.FromResult<IReadOnlyList<CollectionItem>?>(items),
        (i, _) => CoverFiles.Load(i, Settings), (i, n, source, ct) => new Mp3Maker(Settings, NoTool).Convert(i, n, source, ct), () => [.. devices], devices.Add, () => { }));

    [Fact]
    public async Task ImBrowserHören()
    {
        var item = Album("Back in Black", ".flac", false, "Hells Bells", "Shoot to Thrill");
        var old = Album("Highway to Hell", ".mp3", false, "Touch Too Much");
        var flac = Directory.GetFiles(item.Folder, "01*.flac").Single();
        var before = Directory.GetFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash);
        var devices = new List<WebDevice>();
        var page = Page(devices, item, old);
        using var stranger = new HttpClient();
        using var phone = new HttpClient();
        phone.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (iPod touch; CPU iPhone OS 15_8 like Mac OS X)");
        var invitation = page.Invite();
        var root = new Uri(new Uri(invitation), "/").ToString();

        // Ohne Einladung gibt es nichts, und ein bloßer Abruf verbraucht sie nicht.
        foreach (var path in new[] { "", "liste", "neu/falsch" }) Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(root + path)).StatusCode);
        Assert.Contains("method=\"post\"", await stranger.GetStringAsync(invitation));
        Assert.Empty(devices);
        Assert.Contains("id=\"audio\"", await (await phone.PostAsync(invitation, null)).Content.ReadAsStringAsync());
        Assert.Equal("iPod", Assert.Single(devices).Name);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync(invitation, null)).StatusCode);
        page.Invite();
        page.StopInviting();
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsync(root + "neu/", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync(root + "liste")).StatusCode);

        // Ein fremder Name für diesen PC kommt auch mit Schlüssel nicht durch.
        var foreign = new HttpRequestMessage(HttpMethod.Get, root) { Headers = { Host = "example.com" } };
        Assert.Equal(HttpStatusCode.NotFound, (await phone.SendAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await phone.DeleteAsync(root + "liste")).StatusCode);

        using var zipped = new System.IO.Compression.GZipStream(await phone.GetStreamAsync(root + "liste"), System.IO.Compression.CompressionMode.Decompress);
        using var list = await System.Text.Json.JsonDocument.ParseAsync(zipped);
        Assert.DoesNotContain(Root, list.RootElement.GetRawText());
        var albums = list.RootElement.GetProperty("alben").EnumerateArray().ToList();
        Assert.Equal(["Back in Black", "Highway to Hell"], albums.Select(a => a.GetProperty("name").GetString()));
        var songs = albums[0].GetProperty("lieder").EnumerateArray().ToList();
        Assert.Equal(["Hells Bells", "Shoot to Thrill"], songs.Select(s => s.GetProperty("name").GetString()));
        string Song(int album, string can) => $"{root}lied/{albums[album].GetProperty("id").GetString()}/1?k={can}";

        Assert.Equal("image/jpeg", (await phone.GetAsync($"{root}bild/{albums[0].GetProperty("bild").GetString()}")).Content.Headers.ContentType!.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync(root + "bild/..%2f..")).StatusCode);

        // FLAC so, wie es ist, auch stückweise wie Safari es holt.
        var whole = await File.ReadAllBytesAsync(flac);
        Assert.Equal(whole, await phone.GetByteArrayAsync(Song(0, "flac,ogg")));
        var some = new HttpRequestMessage(HttpMethod.Get, Song(0, "flac")) { Headers = { Range = new(100, 1099) } };
        var part = await phone.SendAsync(some);
        Assert.Equal((HttpStatusCode.PartialContent, $"bytes 100-1099/{whole.Length}"), (part.StatusCode, part.Content.Headers.ContentRange!.ToString()));
        Assert.Equal(whole[100..1100], await part.Content.ReadAsByteArrayAsync());

        // Kann der Browser kein FLAC, kommt ein MP3, das beim Beenden wieder verschwindet.
        var mp3 = await phone.GetAsync(Song(0, ""));
        Assert.Equal("audio/mpeg", mp3.Content.Headers.ContentType!.MediaType);
        Assert.InRange(mp3.Content.Headers.ContentLength!.Value, 50_000, 200_000);
        Assert.Equal(HttpStatusCode.OK, (await phone.GetAsync(Song(1, "flac"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await phone.GetAsync(Song(0, "").Replace("/1?", "/9?"))).StatusCode);

        // Entfernt heißt sofort draußen.
        devices.Clear();
        Assert.Equal(HttpStatusCode.Forbidden, (await phone.GetAsync(Song(0, "flac"))).StatusCode);
        page.Dispose();
        await Assert.ThrowsAsync<HttpRequestException>(() => phone.GetAsync(root));
        Assert.Equal(before, Directory.GetFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(f => f, Hash));
    }

    [Theory]
    [InlineData("", 0, 99, false)]
    [InlineData("bytes=0-1", 0, 1, true)]
    [InlineData("bytes=50-", 50, 99, true)]
    [InlineData("bytes=-10", 90, 99, true)]
    [InlineData("bytes=90-500", 90, 99, true)]
    [InlineData("bytes=100-", -1, 0, true)]
    [InlineData("bytes=0-1,5-6", 0, 99, false)]
    [InlineData("bytes=x-y", 0, 99, false)]
    [InlineData("bytes=5-99999999999999999999", 0, 99, false)]
    public void TeilDerDatei(string head, long from, long to, bool part) => Assert.Equal((from, to, part), WebPlayer.Range(head, 100));
}
