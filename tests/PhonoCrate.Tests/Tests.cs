using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using PhonoCrate.Core;

public class TocTests
{
    // Beispiel aus der MusicBrainz-Dokumentation zur Berechnung der Disc-ID.
    private static readonly Toc Documented = new(
        new[] { 150, 15363, 32314, 46592, 63414, 80489 }.Select((o, i) => new TocTrack(i + 1, o, true)), 95462);

    [Fact]
    public void MusicBrainzIdStimmtMitDokumentationÜberein() => Assert.Equal("49HHV7Eb8UKF3aQiNmu1GR8vKTY-", Documented.MusicBrainzId);

    [Fact]
    public void DatentitelAmEndeZähltNichtZurMusik()
    {
        var enhanced = new Toc(Documented.Tracks.Append(new TocTrack(7, 95462 + 11400, false)), 200000);
        Assert.Equal(Documented.MusicBrainzId, enhanced.MusicBrainzId);
        Assert.Equal(95462 - 80489, enhanced.SectorsOf(enhanced.Tracks[5]));
        Assert.Equal(6, enhanced.AudioTracks.Count());
    }

    [Fact]
    public void FreedbIdFolgtDerBeschreibung()
    {
        // Sekunden 2, 204, 430, 621, 845, 1073: Quersummen 2+6+7+9+17+11 = 52; Länge 1272-2 = 1270; 6 Titel.
        Assert.Equal("3404f606", Documented.FreedbId);
    }

    [Fact]
    public void WindowsInhaltsverzeichnisWirdGelesen()
    {
        var raw = new byte[804];
        raw[2] = 1; raw[3] = 2;
        void Entry(int i, byte control, byte number, byte m, byte s, byte f) =>
            new byte[] { 0, control, number, 0, 0, m, s, f }.CopyTo(raw, 4 + i * 8);
        Entry(0, 0x10, 1, 0, 2, 0);
        Entry(1, 0x14, 2, 3, 4, 5);
        Entry(2, 0x10, 0xAA, 10, 0, 1);
        var toc = WindowsDrive.ParseToc(raw);
        Assert.Equal([new TocTrack(1, 150, true), new TocTrack(2, 13805, false)], toc.Tracks);
        Assert.Equal(45001, toc.LeadOut);
    }
}

public class NameTests
{
    private static readonly AlbumInfo Album = new()
    {
        Artist = "AC/DC", Title = "Was: nun?", Year = "1999", DiscNumber = 2, DiscCount = 3,
        Tracks = [new() { Number = 3, Title = "Lied \"Eins\"...", Artist = "AC/DC" }],
    };

    private static string Build(Action<Settings> change, AlbumInfo? album = null)
    {
        var s = new Settings();
        change(s);
        return NameTemplate.BuildPath(s, album ?? Album, (album ?? Album).Tracks[0], "MP3").Replace('\\', '/');
    }

    [Fact]
    public void StandardmusterErgibtGültigeNamen() =>
        Assert.Equal("AC_DC/Was_ nun_ (1999)/203 - Lied _Eins_", Build(_ => { }));

    [Fact]
    public void EigenesMuster() =>
        Assert.Equal("MP3/AC_DC_-_Was__nun_/03_Lied__Eins_",
            Build(s => { s.FolderPattern = "{format}/{kuenstler} - {album}"; s.FilePattern = "{nr} {titel}"; s.ReplaceSpaces = true; }));

    [Fact]
    public void FehlendesJahrUndEinzelneCdHinterlassenKeineReste()
    {
        var a = new AlbumInfo { Artist = "A", Title = "B", Tracks = [new() { Number = 1, Title = "../../x", Artist = "A" }] };
        Assert.Equal("A/B/01 - .._.._x", Build(_ => { }, a));
    }

    [Theory]
    [InlineData(Numbering.Auto, 2, "{cdnr} - {titel}", "203 - L")]
    [InlineData(Numbering.Auto, 1, "{cdnr} - {titel}", "03 - L")]
    [InlineData(Numbering.Auto, 2, "{nr} - {titel}", "03 - L")]
    [InlineData(Numbering.Auto, 2, "{cdnr}{nr} - {titel}", "203 - L")]
    [InlineData(Numbering.WithDisc, 1, "{cdnr} - {titel}", "203 - L")]
    [InlineData(Numbering.WithDisc, 1, "{nr} - {titel}", "203 - L")]
    [InlineData(Numbering.WithDisc, 2, "{cd}{nr} - {titel}", "203 - L")]
    [InlineData(Numbering.Plain, 2, "{cdnr} - {titel}", "03 - L")]
    [InlineData(Numbering.Plain, 2, "{cd}{nr} - {titel}", "03 - L")]
    public void Nummerierung(Numbering numbering, int count, string pattern, string expected)
    {
        var a = new AlbumInfo { Artist = "K", Title = "A", DiscNumber = 2, DiscCount = count, Numbering = numbering, Tracks = [new() { Number = 3, Title = "L", Artist = "K" }] };
        Assert.Equal("A/" + expected, Build(s => { s.FolderPattern = "{album}"; s.FilePattern = pattern; }, a));
    }

    [Fact]
    public void SamplerNutztEigenesMuster()
    {
        var a = new AlbumInfo { Artist = "Verschiedene", Title = "Mix", Tracks = [new() { Number = 1, Title = "T", Artist = "K" }] };
        Assert.Equal("Verschiedene/Mix/01 - K - T", Build(_ => { }, a));
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("Ende. ", "Ende")]
    [InlineData("..", "")]
    public void WindowsSonderfälle(string input, string expected) => Assert.Equal(expected, NameTemplate.Clean(input, new Settings()));

    [Fact]
    public void UnbekannterPlatzhalterWirdGemeldet() => Assert.Equal(["foo"], NameTemplate.UnknownPlaceholders("{nr} {foo}"));
}

public class SettingsTests
{
    [Fact]
    public void SpeichernUndLaden()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "neu", "einstellungen.json");
        var s = new Settings { TargetFolder = "/x/Müsik", Mp3Mode = Mp3Mode.Cbr, Mp3Bitrate = 200, CoverSize = 77, FilePattern = " " };
        s.Save(path);
        var loaded = Settings.Load(path);
        Assert.Equal("/x/Müsik", loaded.TargetFolder);
        Assert.Equal((192, 1200, Mp3Mode.Cbr), (loaded.Mp3Bitrate, loaded.CoverSize, loaded.Mp3Mode));
        Assert.Equal("{cdnr} - {titel}", loaded.FilePattern);
        Assert.Contains("\"Cbr\"", File.ReadAllText(path));
    }

    [Fact]
    public void AlteStandardmusterWerdenUmgestelltEigeneNicht()
    {
        Settings From(string folder, string file)
        {
            var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "e.json");
            File.WriteAllText(path, $$"""{ "TargetFolder": "X", "FolderPattern": "{{folder}}", "FilePattern": "{{file}}", "CompilationFilePattern": "{nr} - {kuenstler} - {titel}" }""");
            var first = Settings.Load(path);
            first.Save(path);
            Assert.False(Settings.Load(path).Migrated);
            return first;
        }
        var old = From("{albumkuenstler}/{jahr} - {album}/{cdordner}", "{nr} - {titel}");
        Assert.Equal(("X", "{albumkuenstler}/{album} ({jahr})", "{cdnr} - {titel}", "{cdnr} - {kuenstler} - {titel}", true),
            (old.TargetFolder, old.FolderPattern, old.FilePattern, old.CompilationFilePattern, old.Migrated));
        var own = From("Musik/{album}/{cdordner}", "{nr} - {titel}");
        Assert.Equal(("Musik/{album}/{cdordner}", "{nr} - {titel}", false), (own.FolderPattern, own.FilePattern, own.Migrated));
    }

    [Theory]
    [InlineData("""{ "Version": 2, "CoverFileName": "cover" }""", "cover, folder")]
    [InlineData("""{ "CoverFileName": "cover" }""", "cover, folder")]
    [InlineData("""{ "Version": 2, "CoverFileName": "folder" }""", "folder")]
    [InlineData("""{ "Version": 3, "CoverFileName": "cover" }""", "cover")]
    public void CovernameWirdEinmalErweitert(string json, string expected)
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "e.json");
        File.WriteAllText(path, json);
        Assert.Equal(expected, Settings.Load(path).CoverFileName);
    }

    [Fact]
    public void CoverWirdErgänztAberNieÜberschrieben()
    {
        var root = Directory.CreateTempSubdirectory().FullName;
        string Album(params string[] files)
        {
            var f = Directory.CreateDirectory(Path.Combine(root, Guid.NewGuid().ToString())).FullName;
            foreach (var n in files) File.WriteAllText(Path.Combine(f, n), n);
            return f;
        }
        var (one, both, png, none) = (Album("cover.jpg"), Album("cover.jpg", "folder.jpg"), Album("folder.png"), Album("x.txt"));
        Assert.Equal((2, 0), CoverFiles.Complete([one, both, png, none, one], new Settings()));
        Assert.Equal("cover.jpg", File.ReadAllText(Path.Combine(one, "folder.jpg")));
        Assert.Equal("folder.jpg", File.ReadAllText(Path.Combine(both, "folder.jpg")));
        Assert.Equal("folder.png", File.ReadAllText(Path.Combine(png, "cover.png")));
        Assert.Single(Directory.GetFiles(none));
    }

    [Fact]
    public void JedeEinstellungÜberlebtDasSpeichern()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "e.json");
        var s = new Settings();
        foreach (var p in typeof(Settings).GetProperties().Where(p => p.CanWrite).Where(p => p.PropertyType == typeof(bool))) p.SetValue(s, !(bool)p.GetValue(s)!);
        s.Save(path);
        var l = Settings.Load(path);
        foreach (var p in typeof(Settings).GetProperties().Where(p => p.SetMethod is { IsPublic: true })) Assert.Equal(Text(p, s), Text(p, l));
        // Ein Datensatz mit Listen darin gleicht nur sich selbst.
        static object? Text(System.Reflection.PropertyInfo p, Settings s) => p.PropertyType == typeof(PlayerSettings) ? System.Text.Json.JsonSerializer.Serialize(s.Player) : p.GetValue(s);
    }

    /// <summary>Windows gibt einen Schreibaufruf nie zurück. Das hält weder den Aufrufer noch spätere Stände auf.</summary>
    [Fact]
    public void EinHängenderSchreibaufrufHältNichtsAuf()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var path = Path.Combine(folder, "e.json");
        using var release = new ManualResetEventSlim();
        var before = 0;
        Settings.Before = temp => { if (temp == path + ".neu") { Interlocked.Increment(ref before); release.Wait(); } };
        try
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Throws<IOException>(() => new Settings { Mp3Bitrate = 192 }.Save(path));
            Assert.InRange(clock.ElapsedMilliseconds, 1500, 6000);
            clock.Restart();
            new Settings { Mp3Bitrate = 256 }.Save(path);
            Assert.InRange(clock.ElapsedMilliseconds, 0, 1500);
            // Kommt der alte Aufruf doch noch zurück, gewinnt trotzdem der neuere Stand.
            release.Set();
            Assert.Equal(256, Settings.Load(path).Mp3Bitrate);
            // Sobald er fertig ist, wird seine Zwischendatei wieder benutzt.
            for (var i = 0; i < 500 && before < 2; i++) { Thread.Sleep(10); new Settings { Mp3Bitrate = 320 }.Save(path); }
            Assert.Equal((320, 2), (Settings.Load(path).Mp3Bitrate, before));
            Assert.Equal([path], Directory.GetFiles(folder));
        }
        finally { Settings.Before = null; release.Set(); Directory.Delete(folder, true); }
    }
}

public class WatcherTests
{
    [Fact]
    public void EinlegenUndEntnehmenWerdenEinmalGemeldet()
    {
        var drive = new SimulatedDrive(Demo.Toc);
        var log = new List<string>();
        var w = new DiscWatcher(() => [drive]);
        w.Inserted += (_, t) => log.Add($"ein {t.Tracks.Count}");
        w.Removed += _ => log.Add("aus");
        w.Ignored += (_, m) => log.Add(m);
        // Eine Daten-CD ist nicht unlesbar.
        w.Unreadable += (_, m, _) => log.Add("unlesbar");
        w.Check(); w.Check();
        drive.Eject(); w.Check(); w.Check();
        drive.Insert(new Toc([new TocTrack(1, 150, false)], 5000)); w.Check();
        Assert.Equal(["ein 4", "aus", "Das ist keine Audio-CD."], log);
    }

    /// <summary>Ein Laufwerk, das nicht antwortet, hält die anderen nicht auf. Sobald es wieder antwortet, wird seine CD gemeldet.</summary>
    [Fact]
    public void StummesLaufwerkHältNiemandenAuf()
    {
        var (mute, drive, log) = (new MuteDrive(), new SimulatedDrive(Demo.Toc), new List<string>());
        var w = new DiscWatcher(() => [mute, drive]) { Patience = TimeSpan.FromMilliseconds(700) };
        w.Inserted += (d, _) => log.Add(d == mute ? "stumm" : "ein");
        w.Check(); w.Check();
        Assert.Equal(["ein"], log);
        w.Reset(); w.Check(); w.Check();
        Assert.Equal(["ein", "ein"], log);
        mute.Answers.Set();
        Assert.True(SpinWait.SpinUntil(() => mute.Asked, 5000));
        Thread.Sleep(50);
        w.Check(); w.Check();
        Assert.Equal(["ein", "ein", "stumm"], log);
    }

    private sealed class MuteDrive : IDiscDrive
    {
        private readonly SimulatedDrive _inner = new(Demo.Toc);
        public readonly ManualResetEventSlim Answers = new(false);
        public volatile bool Asked;
        public string Name => "stumm";
        public uint? MediaState() { Answers.Wait(); Asked = true; return _inner.MediaState(); }
        public Toc ReadToc() => _inner.ReadToc();
        public void ReadSectors(int sector, int count, Span<byte> target) => _inner.ReadSectors(sector, count, target);
        public void SetSpeed(int factor) { }
        public void Eject() => _inner.Eject();
    }

    /// <summary>Eine liegende CD wird auf Wunsch noch einmal gemeldet, eine inzwischen entnommene geht nicht verloren.</summary>
    [Fact]
    public void NochEinmalMeldenVergisstNichts()
    {
        var drive = new SimulatedDrive(Demo.Toc);
        var log = new List<string>();
        var w = new DiscWatcher(() => [drive]);
        w.Inserted += (_, t) => log.Add($"ein {t.Tracks.Count}");
        w.Removed += _ => log.Add("aus");
        w.Check(); w.Reset(); w.Check(); w.Check();
        w.Reset(); drive.Eject(); w.Check(); w.Check();
        drive.Insert(Demo.UnknownToc); w.Check();
        Assert.Equal(["ein 4", "ein 4", "aus", $"ein {Demo.UnknownToc.Tracks.Count}"], log);
    }
}

public class DifficultDiscTests : IDisposable
{
    /// <summary>Ein einziges falsches Byte in der fertigen Datei fällt auf, ob in den Daten oder am Ende.</summary>
    [Fact]
    public void BeschädigteDateiFälltAuf()
    {
        var (path, pcm) = (Path.Combine(_dir, "a.flac"), new byte[44100 * 4]);
        new Random(1).NextBytes(pcm);
        using (var e = PhonoCrate.Core.Encoder.CreateFlac(path, 5)) { e.Write(pcm); e.Finish(); }
        Assert.True(Ripper.Holds(path, Crc32.Update(0xFFFFFFFF, pcm)));
        pcm[1000] ^= 1;
        Assert.False(Ripper.Holds(path, Crc32.Update(0xFFFFFFFF, pcm)));
        pcm[1000] ^= 1;
        var file = File.ReadAllBytes(path);
        file[file.Length / 2] ^= 4;
        File.WriteAllBytes(path, file);
        bool same;
        try { same = Ripper.Holds(path, Crc32.Update(0xFFFFFFFF, pcm)); } catch (IOException) { same = false; }
        Assert.False(same);
    }

    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-test").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    /// <summary>Endet die CD laut Verzeichnis mitten in der Musik, wird sie gemeldet statt gelesen.</summary>
    [Fact]
    public async Task WidersprüchlichesVerzeichnisWirdNurGemeldet()
    {
        var toc = new Toc(Demo.Toc.Tracks, 150 + 28 * 75 / 10);
        Assert.True(toc.IsContradictory);
        Assert.False(Demo.Toc.IsContradictory || new Toc([new(1, 295, true), new(2, 17523, true), new(3, 40000, false)], 50000).IsContradictory);
        var drive = new SimulatedDrive(toc);
        var (inserted, told) = (0, new List<string>());
        var w = new DiscWatcher(() => [drive]);
        w.Inserted += (_, _) => inserted++;
        w.Ignored += (_, m) => told.Add(m);
        var unreadable = new List<(string, bool)>();
        w.Unreadable += (_, m, sure) => unreadable.Add((m, sure));
        w.Check(); w.Check();
        Assert.Equal((0, Toc.ContradictoryText), (inserted, Assert.Single(told)));
        Assert.Equal((Toc.ContradictoryText, true), Assert.Single(unreadable));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new Ripper(drive, toc, new Settings { TargetFolder = _dir }).RunAsync(AlbumInfo.Unknown(toc), [1], null));
        Assert.Equal(0, drive.Reads);
    }

    [Fact]
    public async Task NachDemAbbrechenBleibtKeinLeererOrdner()
    {
        var drive = new SimulatedDrive(Demo.Toc);
        using var stop = new CancellationTokenSource();
        drive.Disturb = (sector, _) => { if (sector > 300) stop.Cancel(); };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new Ripper(drive, Demo.Toc, new Settings { TargetFolder = _dir }).RunAsync(AlbumInfo.Unknown(Demo.Toc), [1], null, null, stop.Token));
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
    }

    /// <summary>Ein kaum lesbarer Titel hält die übrigen nicht auf.</summary>
    [Fact]
    public async Task NachZuVielenLesefehlernGehtEsMitDemNächstenTitelWeiter()
    {
        var drive = new SimulatedDrive(Demo.Toc);
        var second = Demo.Toc.Tracks[1];
        drive.Disturb = (sector, _) => { if (sector >= second.Offset && sector < Demo.Toc.EndOf(second)) { Thread.Sleep(20); throw new IOException("Kratzer"); } };
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = await new Ripper(drive, Demo.Toc, new Settings { TargetFolder = _dir, WriteMp3 = false }) { Patience = TimeSpan.FromMilliseconds(200) }.RunAsync(AlbumInfo.Unknown(Demo.Toc), [1, 2, 3], null);
        Assert.Equal([TrackState.Done, TrackState.Failed, TrackState.Done], result.Tracks.Select(t => t.State));
        Assert.StartsWith("Zu viele Lesefehler", result.Tracks[1].Message);

        // Scheitert erst das Prüfen, bleibt der Titel erhalten und gilt als unsicher.
        var seen = new HashSet<int>();
        drive.Disturb = (sector, _) => { if (sector >= second.Offset && sector < Demo.Toc.EndOf(second) && !seen.Add(sector)) { Thread.Sleep(20); throw new IOException("Kratzer"); } };
        result = await new Ripper(drive, Demo.Toc, new Settings { TargetFolder = _dir, WriteMp3 = false }) { Patience = TimeSpan.FromMilliseconds(200) }.RunAsync(AlbumInfo.Unknown(Demo.Toc), [2], null);
        Assert.Equal(TrackState.Suspicious, Assert.Single(result.Tracks).State);
        Assert.Single(result.Tracks[0].Files);
    }
}

public class OnlineTests
{
    private sealed class Fake(Func<HttpRequestMessage, (HttpStatusCode, byte[])> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Requests.Add(r);
            var (code, body) = answer(r);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new ByteArrayContent(body) });
        }
    }

    private static OnlineData Online(HttpMessageHandler h, Settings? s = null) => new(OnlineData.CreateClient(h), () => s ?? new Settings());

    [Fact]
    public async Task MusicBrainzLiefertBevorzugtesLandZuerst()
    {
        var fake = new Fake(_ => (HttpStatusCode.OK, Demo.MusicBrainzAnswer()));
        var problems = new List<string>();
        var albums = await Online(fake).FindAlbumsAsync(Demo.Toc, problems);
        Assert.Empty(problems);
        Assert.Equal(["2024", "2025"], albums.Select(a => a.Year));
        Assert.Equal("Electronic", albums[0].Genre);
        Assert.Equal("Nachtzug: Teil 1/2", albums[0].Tracks[3].Title);
        var url = fake.Requests[0].RequestUri!.ToString();
        Assert.Contains($"/ws/2/discid/{Demo.Toc.MusicBrainzId}?toc=1+4+{Demo.Toc.LeadOut}+150+750+1200+1950", url);
        Assert.StartsWith("PhonoCrate/", fake.Requests[0].Headers.UserAgent.ToString());
    }

    [Fact]
    public async Task UnbekannteCdWirdÜberKünstlerGefunden()
    {
        var online = Online(new Demo.Handler());
        Assert.Empty(await online.FindAlbumsAsync(Demo.UnknownToc, new List<string>()));
        var found = await online.SearchAsync("Die Demoband", "", Demo.UnknownToc, new List<string>());
        Assert.Equal(("Testsignale", Match.LengthsFit), (found[0].Title, found[0].Match));
        Assert.True(OnlineData.IsCertain(found));
    }

    [Fact]
    public async Task SucheMaskiertSonderzeichenUndPrüftTitelzahl()
    {
        var fake = new Fake(_ => (HttpStatusCode.OK, "{\"releases\":[]}"u8.ToArray()));
        await Online(fake).SearchAsync("AC/DC", "NOT: (Live)", Demo.Toc, new List<string>());
        var query = Uri.UnescapeDataString(fake.Requests[0].RequestUri!.Query);
        Assert.Contains("query=artist:(ac\\/dc) AND release:(not\\: \\(live\\)) AND tracksmedium:4&", query);
    }

    [Theory, InlineData("0724352190201", "0724352190201"), InlineData("7 24352-19020 1", "724352190201"), InlineData("724352190202", null), InlineData("4006381333931", "4006381333931"),
        InlineData("1989", null), InlineData("", null), InlineData("0000000000000", null), InlineData("72435219020A", null)]
    public void StrichcodeBrauchtEineRichtigePrüfziffer(string text, string? digits) => Assert.Equal(digits, Barcode.Parse(text));

    [Fact]
    public async Task StrichcodeFindetAlbumMitUndOhneFührendeNull()
    {
        var problems = new List<string>();
        var (found, other) = await Online(new Demo.Handler()).FindBarcodeAsync("724352190201", Demo.UnknownToc, problems);
        Assert.Empty(problems);
        Assert.Null(other);
        Assert.Equal(("Testsignale", Match.LengthsFit), (found[0].Title, found[0].Match));

        var fake = new Fake(r => (HttpStatusCode.OK, r.RequestUri!.AbsolutePath == "/ws/2/release"
            ? """{"releases":[{"id":"a1","title":"Ganz anders","artist-credit":[{"name":"Jemand"}]}]}"""u8.ToArray()
            : """{"id":"a1","title":"Ganz anders","media":[{"format":"CD","tracks":[{"position":1,"title":"Eins","length":1000}]}]}"""u8.ToArray()));
        (found, other) = await Online(fake).FindBarcodeAsync("724352190201", Demo.Toc, problems);
        Assert.Empty(found);
        Assert.Equal(("Jemand", "Ganz anders"), other);
        Assert.Contains("query=barcode:(724352190201 OR 0724352190201)&", Uri.UnescapeDataString(fake.Requests[0].RequestUri!.Query));
    }

    [Fact]
    public void NurEindeutigeTrefferGeltenAlsSicher()
    {
        static AlbumInfo A(string title, Match m) => new() { Artist = "X", Title = title, Match = m };
        Assert.True(OnlineData.IsCertain([A("Eins", Match.DiscId), A("eins", Match.DiscId), A("Zwei", Match.Weak)]));
        Assert.False(OnlineData.IsCertain([A("Eins", Match.DiscId), A("Zwei", Match.DiscId)]));
        Assert.False(OnlineData.IsCertain([A("Eins", Match.Weak)]));
        Assert.False(OnlineData.IsCertain([]));
        // Vier passende Längen ohne Namenssuche können Zufall sein.
        Assert.Equal(Match.Weak, OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(1), Demo.UnknownToc, "DE")[0].Match);
        // Andere Titellängen: gleiche Titelzahl allein reicht nicht.
        Assert.Equal(Match.Weak, OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(1), Demo.MakeToc(200, 180, 240, 300), "DE", 3)[0].Match);
    }

    [Fact]
    public async Task ÜberlasteterDienstWirdErneutGefragt()
    {
        var n = 0;
        var fake = new Fake(_ => n++ == 0 ? (HttpStatusCode.ServiceUnavailable, []) : (HttpStatusCode.OK, Demo.MusicBrainzAnswer()));
        Assert.Equal(2, (await Online(fake).FindAlbumsAsync(Demo.Toc, new List<string>())).Count);
    }

    [Theory]
    [InlineData("CD*,DVD-Video", 1, 1)]
    [InlineData("DVD-Video,CD*", 1, 1)]
    [InlineData("CD,Enhanced CD*,Blu-ray", 2, 2)]
    [InlineData("CD,CD,HDCD*", 3, 3)]
    [InlineData("CD*", 1, 1)]
    public void NurCdsZählenFürDieNummer(string formats, int number, int count)
    {
        // Das Sternchen markiert die eingelegte CD.
        var media = formats.Split(',').Select((f, i) => $"{{\"position\":{i + 1},\"format\":\"{f.TrimEnd('*')}\",\"tracks\":[],\"discs\":[{(f.EndsWith('*') ? $"{{\"id\":\"{Demo.Toc.MusicBrainzId}\"}}" : "")}]}}");
        var json = $"{{\"releases\":[{{\"id\":\"x\",\"title\":\"A\",\"media\":[{string.Join(',', media)}]}}]}}";
        var album = OnlineData.ParseMusicBrainz(Encoding.UTF8.GetBytes(json), Demo.Toc, "DE")[0];
        Assert.Equal((number, count), (album.DiscNumber, album.DiscCount));
    }

    [Fact]
    public async Task AusfallWirdGemeldetStattAbzustürzen()
    {
        var problems = new List<string>();
        var albums = await Online(new Fake(_ => throw new HttpRequestException("kein Netz"))).FindAlbumsAsync(Demo.Toc, problems);
        Assert.Empty(albums);
        Assert.StartsWith("MusicBrainz antwortet nicht.", Assert.Single(problems));
    }

    /// <summary>Bittet der Dienst um eine Pause, hält das Programm sie ein, auch bei der nächsten Suche.</summary>
    [Fact]
    public async Task GewünschtePauseWirdEingehalten()
    {
        var times = new List<DateTime>();
        var busy = new Busy(() => { times.Add(DateTime.UtcNow); return times.Count == 1 ? 4 : null; });
        var problems = new List<string>();
        await Online(busy).FindAlbumsAsync(Demo.Toc, problems);
        Assert.Empty(problems);
        Assert.InRange((times[1] - times[0]).TotalSeconds, 3.9, 12);
    }

    [Fact]
    public async Task ÜberlastungWirdVerständlichGemeldet()
    {
        var problems = new List<string>();
        var spelling = new SpellingProposal(SpellingKind.Artist, "", "", ["abba"], [new("Abba", 1, 1, []), new("ABBA", 1, 1, [])]);
        await Online(new Busy(() => 0), new Settings { UseMusicBrainz = false }).FindSpellingsAsync(spelling, problems);
        Assert.Equal("Wikidata ist gerade überlastet. Bitte versuch es in ein paar Minuten noch einmal.", Assert.Single(problems));
    }

    /// <summary>Antwortet mit 503 und der genannten Wartezeit in Sekunden, bei null normal.</summary>
    private sealed class Busy(Func<int?> next) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            if (next() is not { } wait) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Demo.MusicBrainzAnswer()) });
            var answer = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            answer.Headers.RetryAfter = new(TimeSpan.FromSeconds(wait));
            return Task.FromResult(answer);
        }
    }

    [Fact]
    public async Task GnuDbSpringtEin()
    {
        var fake = new Fake(r =>
        {
            var q = Uri.UnescapeDataString(r.RequestUri!.Query.Replace('+', ' '));
            var body = r.RequestUri.AbsolutePath.StartsWith("/ws/2") ? "{\"releases\":[]}"
                : q.Contains("cddb query") ? "200 rock 1b001f04 Band / Platte\r\n"
                : "210 rock 1b001f04 ok\r\n# Kommentar\r\nDTITLE=Band / Pla\r\nDTITLE=tte\r\nDYEAR=1988\r\nDGENRE=Rock\r\nTTITLE0=Eins\r\nTTITLE1=Gast / Zwei\r\nTTITLE2=Drei\r\nTTITLE3=\r\n.\r\n";
            return (HttpStatusCode.OK, Encoding.UTF8.GetBytes(body));
        });
        var a = Assert.Single(await Online(fake, new Settings { UseGnuDb = true, ContactEmail = "test@example.com" }).FindAlbumsAsync(Demo.Toc, new List<string>()));
        Assert.Equal(("Band", "Platte", "1988"), (a.Artist, a.Title, a.Year));
        Assert.Equal(["Band - Eins", "Gast - Zwei", "Band - Drei", "Band - Titel 04"], a.Tracks.Select(t => $"{t.Artist} - {t.Title}"));
    }

    /// <summary>Bei einer CD mit einem Titel besagt die Kennung nur, wie lang sie ist. Das reicht nicht, um sie zu speichern.</summary>
    [Theory]
    [InlineData(1, Match.None), InlineData(3, Match.None), InlineData(4, Match.LengthsFit)]
    public async Task GnuDbIstBeiWenigenTitelnNurEinVorschlag(int count, Match match)
    {
        var toc = new Toc([.. Demo.Toc.Tracks.Take(count)], count < Demo.Toc.Tracks.Count ? Demo.Toc.Tracks[count].Offset : Demo.Toc.LeadOut);
        var fake = new Fake(r => (HttpStatusCode.OK, Encoding.UTF8.GetBytes(r.RequestUri!.AbsolutePath.StartsWith("/ws/2") ? "{\"releases\":[]}"
            : r.RequestUri.Query.Contains("query") ? $"200 rock {toc.FreedbId} Band / Platte\r\n" : $"210 rock {toc.FreedbId} ok\r\nDISCID={toc.FreedbId}\r\nDTITLE=Band / Platte\r\nTTITLE0=Eins\r\n.\r\n")));
        var found = await Online(fake, new Settings { UseGnuDb = true, ContactEmail = "test@example.com" }).FindAlbumsAsync(toc, new List<string>());
        Assert.Equal((match, match == Match.LengthsFit), (Assert.Single(found).Match, OnlineData.IsCertain(found)));
    }

    [Theory]
    [InlineData("Hoch wie nie - CD 1", "Hoch wie nie", 1, 2)]
    [InlineData("Hoch wie nie (Disc 2)", "Hoch wie nie", 2, 2)]
    [InlineData("Best Of [CD3 of 4]", "Best Of", 3, 4)]
    [InlineData("Best Of cd2", "Best Of", 2, 2)]
    [InlineData("Hoch wie nie (2007 remaster)", "Hoch wie nie (2007 remaster)", 1, 1)]
    [InlineData("CD 1", "CD 1", 1, 1)]
    [InlineData("ABCD 12", "ABCD 12", 1, 1)]
    public void FreedbCdNummerWirdErkannt(string raw, string title, int number, int count)
    {
        var a = OnlineData.ParseCddb([$"DTITLE=K / {raw}"], Demo.Toc);
        Assert.Equal((title, number, count), (a.Title, a.DiscNumber, a.DiscCount));
    }

    [Fact]
    public async Task CoverFälltAufAndereQuellenZurück()
    {
        var fake = new Fake(r => r.RequestUri!.AbsolutePath.Contains("/release-group/") && !r.RequestUri.AbsolutePath.EndsWith("-1200")
            ? (HttpStatusCode.OK, Demo.CoverImage()) : r.RequestUri.AbsolutePath.Contains("/release/")
            ? (HttpStatusCode.OK, "<html>Fehler</html>"u8.ToArray()) : (HttpStatusCode.NotFound, []));
        var cover = await Online(fake).FindCoverAsync(new AlbumInfo { ReleaseId = "r", ReleaseGroupId = "g" }, new List<string>());
        Assert.Equal(".jpg", cover!.Extension);
        Assert.Equal(4, fake.Requests.Count);
    }

    [Fact]
    public async Task CoverSucheZeigtJedesBildEinmal()
    {
        // Zuerst findet die Suche mit Künstler nichts, dann mit dem Titel allein zwei Alben mit drei Ausgaben.
        var releases = """{"releases":[{"id":"a1","title":"Eins","date":"1999-01-02","country":"DE","artist-credit":[{"name":"X"}],"release-group":{"id":"A"}},{"id":"a2","title":"Eins","release-group":{"id":"A"}},{"id":"b1","title":"Zwei","release-group":{"id":"B"}},{"id":"c1","title":"Drei","release-group":{"id":"C"}}]}""";
        var fake = new Fake(r =>
        {
            var url = Uri.UnescapeDataString(r.RequestUri!.ToString());
            if (r.RequestUri.Host != "coverartarchive.org") return (HttpStatusCode.OK, Encoding.UTF8.GetBytes(url.Contains("artist:") ? """{"releases":[]}""" : releases));
            return url.Contains("/c1/") ? (HttpStatusCode.NotFound, []) : (HttpStatusCode.OK, [0xFF, 0xD8, 0xFF, (byte)(url.Contains("/a2/") ? 2 : 1)]);
        });
        var (hits, problems) = (new List<CoverHit>(), new List<string>());
        await Online(fake).FindCoversAsync("Verschiedene", "Eins", null, hits.Add, problems);
        Assert.Empty(problems);
        Assert.Equal([("release", "a1", "X – Eins, 1999, DE"), ("release", "a2", "Eins")], hits.Select(h => (h.Kind, h.Id, h.Text)));
        // Mit bekannter Kennung kommt deren Bild zuerst.
        hits.Clear();
        await Online(fake).FindCoversAsync("K", "Eins", new() { Artist = "K", Title = "Eins", Year = "1998", ReleaseGroupId = "A" }, hits.Add, problems);
        Assert.Equal(("release-group", "A", "K – Eins, 1998"), (hits[0].Kind, hits[0].Id, hits[0].Text));
        Assert.Equal(".jpg", (await Online(fake).LoadCoverAsync(hits[0], problems))!.Extension);
    }

    [Theory]
    [InlineData(true, 1200, 500)]
    [InlineData(false, 1200, 1200)]
    [InlineData(true, 0, 500)]
    public async Task ZuGroßesCoverWirdDurchKleineresErsetzt(bool limit, int size, int expected)
    {
        // Das Original hat 2 MB, die Fassung mit 1200 Pixeln 700 KB, die mit 500 Pixeln 100 KB.
        var fake = new Fake(r =>
        {
            var path = r.RequestUri!.AbsolutePath;
            var data = new byte[path.EndsWith("-1200") ? 700_000 : path.EndsWith("-500") ? 100_000 : 2_000_000];
            new byte[] { 0xFF, 0xD8, 0xFF }.CopyTo(data, 0);
            return (HttpStatusCode.OK, data);
        });
        var cover = await new OnlineData(OnlineData.CreateClient(fake), () => new Settings { LimitCoverFile = limit, CoverSize = size })
            .FindCoverAsync(new AlbumInfo { ReleaseId = "r" }, new List<string>());
        Assert.Equal(expected == 500 ? 100_000 : 700_000, cover!.Data.Length);
    }
}

public class ChecksumTests
{
    [Fact]
    public void AbfrageEntsprichtDerSchreibweiseDerDatenbank()
    {
        Assert.Equal("0:600:1050:1800:2325", ChecksumDatabase.TocParameter(Demo.Toc));
        var toc = new Toc([new(1, 295, true), new(2, 17523, true), new(3, 40000, false)], 50000);
        Assert.Equal("145:17373:-39850:49850", ChecksumDatabase.TocParameter(toc));
    }

    [Fact]
    public void ZusammengesetztePrüfsummeStimmt()
    {
        var data = new byte[60000 * 4];
        new Random(1).NextBytes(data);
        TrackPrint Print(int from, int to) { var p = new TrackPrint(to - from); p.Add(data.AsSpan(from * 4, (to - from) * 4)); return p; }
        var (a, b, c) = (Print(0, 5000), Print(5000, 45000), Print(45000, 60000));
        foreach (var (from, to) in new[] { (-7, 40000), (-7, 40009), (12, 39000), (0, 40000), (5, 40003) })
            Assert.Equal(~Crc32.Update(0xFFFFFFFF, data.AsSpan((5000 + from) * 4, (to - from) * 4)), TrackPrint.Range(a, b, c, from, to));
        Assert.Null(TrackPrint.Range(null, b, c, -1, 40000));
        Assert.Null(TrackPrint.Range(a, b, null, 0, 40001));
    }

    [Fact]
    public void UnbekannteCdUndFehlerseite()
    {
        Assert.Null(ChecksumDatabase.Parse("<ctdb xmlns=\"x\"/>"u8.ToArray(), Demo.Toc));
        Assert.Throws<FormatException>(() => ChecksumDatabase.Parse("Fehler"u8.ToArray(), Demo.Toc));
    }
}

public partial class RipTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-test").FullName;

    private async Task<(RipResult Result, SimulatedDrive Drive, AlbumInfo Album)> Rip(Action<Settings>? change = null, Action<SimulatedDrive>? prepare = null, int[]? tracks = null)
    {
        var s = new Settings { TargetFolder = _dir };
        change?.Invoke(s);
        var drive = new SimulatedDrive(Demo.Toc);
        prepare?.Invoke(drive);
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        var cover = OnlineData.ToCover(Demo.CoverImage(), "Test");
        return (await new Ripper(drive, Demo.Toc, s).RunAsync(album, tracks ?? [1, 2, 3, 4], cover), drive, album);
    }

    private async Task<RipResult> RipWithDatabase(byte[] answer, Action<SimulatedDrive>? prepare = null)
    {
        var drive = new SimulatedDrive(Demo.Toc);
        prepare?.Invoke(drive);
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        return await new Ripper(drive, Demo.Toc, new Settings { TargetFolder = _dir }).RunAsync(album, [1, 2, 3, 4], null, null, default,
            ChecksumDatabase.Parse(answer, Demo.Toc));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(30)]
    [InlineData(-667)]
    [InlineData(2939)]
    public async Task AndereKopienBestätigenTrotzVersatz(int shift)
    {
        var r = await RipWithDatabase(Demo.ChecksumAnswer(shift));
        Assert.All(r.Tracks, t => Assert.Equal((TrackState.Done, 12), (t.State, t.Confirmed)));
        Assert.Contains("mindestens 12 andere Kopien", File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt")));
        Assert.All(AlbumRecord.Load(Path.Combine(AlbumDir, "cd-info.json")).Tracks, t => Assert.Equal(12, t.Confirmed));
    }

    [Fact]
    public async Task AbweichenderTitelFälltAuf()
    {
        // Ein Fehler, der sich bei jedem Lesen gleich wiederholt, ist nur über den Vergleich zu finden.
        var r = await RipWithDatabase(Demo.ChecksumAnswer(), d => d.Disturb = (s, data) => { if (s == 1000) data.Span[9] ^= 1; });
        Assert.Equal([TrackState.Done, TrackState.Suspicious, TrackState.Done, TrackState.Done], r.Tracks.Select(t => t.State));
        Assert.False(r.Success);
        // Eine einzige andere Kopie reicht nicht als Beweis für einen Lesefehler.
        ChecksumDatabase few = ChecksumDatabase.Parse(Demo.ChecksumAnswer(copies: 1, wrongTrack: 2), Demo.Toc)!;
        var applied = ChecksumCheck.Apply(Demo.Toc, r.Tracks.Select(t => t with { State = TrackState.Done }).ToList(), [1, 0, 1, 1], few);
        Assert.Equal(TrackState.Done, applied[1].State);
    }

    [Theory]
    [InlineData(ExistingFiles.Skip)]
    [InlineData(ExistingFiles.Rename)]
    public async Task UnsichererTitelWirdGezieltNeuGelesen(ExistingFiles existing)
    {
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        var database = ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc);
        var listFile = Path.Combine(_dir, "nacharbeiten.json");
        Action<int, Memory<byte>> scratch = (s, data) => { if (s == 1000) data.Span[9] ^= 1; };
        var settings = new Settings { TargetFolder = _dir, ExistingFiles = existing };

        async Task<RipResult> Insert(Action<int, Memory<byte>>? disturb)
        {
            var list = new ReworkList(listFile);
            var redo = list.BadTracksOf(Demo.Toc.MusicBrainzId);
            var r = await new Ripper(new SimulatedDrive(Demo.Toc) { Disturb = disturb }, Demo.Toc, redo.Count > 0 ? new Settings { TargetFolder = _dir } : settings)
                .RunAsync(album, [1, 2, 3, 4], null, null, default, database, redo);
            list.AfterRip(Demo.Toc, album, r);
            return r;
        }

        await Insert(scratch);
        var entry = Assert.Single(new ReworkList(listFile).Entries);
        Assert.Equal([2], entry.BadTracks);
        Assert.False(entry.MissingData);

        // Noch immer verkratzt: Der Titel wird neu gelesen, bleibt aber auf der Liste.
        var second = await Insert(scratch);
        Assert.Equal([TrackState.Skipped, TrackState.Suspicious, TrackState.Skipped, TrackState.Skipped], second.Tracks.Select(t => t.State));
        Assert.Single(new ReworkList(listFile).Entries);

        var third = await Insert(null);
        Assert.Equal((TrackState.Done, 12), (third.Tracks[1].State, third.Tracks[1].Confirmed));
        Assert.Empty(new ReworkList(listFile).Entries);
        Assert.Equal(8, Directory.GetFiles(AlbumDir).Count(f => f.EndsWith(".flac") || f.EndsWith(".mp3")));
        Assert.Contains("Weicht von allen", File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt")));
    }

    [Fact]
    public async Task KopiePrüfenSetztAlbumAufDieListeUndErsetztAnOrtUndStelle()
    {
        // Gespeichert mit einem alten Namensmuster und einem Fehler, der beim Lesen nicht auffiel.
        await Rip(s => { s.FolderPattern = "Alt/{album}"; s.FilePattern = "{nr} - {titel}"; }, d => d.Disturb = (s, data) => { if (s == 1000) data.Span[9] ^= 1; });
        var folder = Path.Combine(_dir, "Alt", "Testsignale");
        var path = Path.Combine(folder, "cd-info.json");
        var before = Directory.GetFiles(folder).Order().ToArray();
        var database = ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc)!;
        var album = AlbumRecord.Load(path).Album;
        var list = new ReworkList(Path.Combine(_dir, "nacharbeiten.json"));
        list.AfterCheck(path, Demo.Toc, album, ChecksumCheck.CheckAlbum(path, database));
        Assert.Equal([2], list.BadTracksOf(Demo.Toc.MusicBrainzId));
        Assert.Equal([2], CollectionItem.Read(path)!.BadTracks);

        var r = await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, new Settings { TargetFolder = _dir })
            .RunAsync(album, [1, 2, 3, 4], null, null, default, database, [2], list.RecordsOf(Demo.Toc.MusicBrainzId));
        list.AfterRip(Demo.Toc, album, r);
        Assert.Empty(list.Entries);
        Assert.Empty(CollectionItem.Read(path)!.BadTracks);
        Assert.Equal(before, Directory.GetFiles(folder).Order().ToArray());
        Assert.False(Directory.Exists(AlbumDir));
        Assert.Equal(6 * 44100 * 4, Decode(Path.Combine(folder, "02 - Regen auf Blech.flac")).Length);
    }

    [Fact]
    public async Task SammlungErkenntVorhandeneUnvollständigeUndDoppelteCds()
    {
        var both = new Settings { TargetFolder = _dir };
        var id = Demo.Toc.MusicBrainzId;
        Assert.Empty(Collection.Scan(Path.Combine(_dir, "gibt es nicht")).Items);

        // FLAC und MP3 in getrennten Ordnern sind zusammen eine vollständige CD und nicht doppelt.
        var (r, _, album) = await Rip(s => s.FolderPattern = "{format}/{album}");
        var c = Collection.Scan(_dir);
        Assert.Equal(2, c.Items.Count);
        Assert.All(c.Items, i => Assert.False(i.Duplicate || i.Incomplete));
        Assert.NotNull(c.FindComplete(id, both));
        Assert.Null(c.FindComplete("andere", both));

        // Dasselbe Album noch einmal an anderer Stelle.
        await Rip();
        c.Update(Path.Combine(AlbumDir, "cd-info.json"));
        Assert.All(c.Items, i => Assert.True(i.Duplicate));

        // Gelöschte Dateien und Ordner werden bemerkt, ohne neu zu suchen.
        Directory.Delete(AlbumDir, true);
        File.Delete(r.Tracks[1].Files.First(f => f.EndsWith(".mp3")));
        Assert.Null(c.FindComplete(id, both));
        Assert.NotNull(c.FindComplete(id, new Settings { WriteMp3 = false }));
        c.Update(c.Items.Select(i => i.RecordPath).ToList());
        Assert.Equal(2, c.Items.Count);
        Assert.Single(c.Items, i => i.Incomplete);
        Assert.DoesNotContain(c.Items, i => i.Duplicate);
    }

    [Fact]
    public async Task UnsichererTitelBleibtNachDemTaggenMarkiert()
    {
        byte n = 0;
        var (_, _, album) = await Rip(prepare: d => d.Disturb = (sector, data) => { if (sector == 800) data.Span[7] = n++; });
        album.Title = "Neuer Name";
        var folder = Retagger.Run(Path.Combine(AlbumDir, "cd-info.json"), album, null, new Settings { TargetFolder = _dir });
        Assert.Equal([2], Assert.Single(Collection.Scan(_dir).Items).BadTracks);
        Assert.EndsWith("Neuer Name (2024)", folder);
    }

    [Fact]
    public async Task UnbekannteCdBleibtBisZumTaggenAufDerListe()
    {
        var listFile = Path.Combine(_dir, "nacharbeiten.json");
        var list = new ReworkList(listFile);
        var settings = new Settings { TargetFolder = _dir };
        var unknown = AlbumInfo.Unknown(Demo.Toc);
        list.AfterRip(Demo.Toc, unknown, await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, settings).RunAsync(unknown, [1, 2, 3, 4], null));
        var entry = new ReworkList(listFile).Find(Demo.Toc.MusicBrainzId)!;
        Assert.True(entry.MissingData);

        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        var folder = Retagger.Run(entry.RecordPath, album, null, settings);
        Assert.Equal(AlbumDir, folder);
        list.AfterRetag(entry.RecordPath, AlbumRecord.PathFor(folder, Demo.Toc), Demo.Toc, album);
        Assert.Empty(new ReworkList(listFile).Entries);
        Assert.False(Directory.Exists(Path.Combine(_dir, "Unbekannter Künstler")));
    }

    [Fact]
    public void DefekteListeWirdBeiseitegelegt()
    {
        var file = Path.Combine(_dir, "nacharbeiten.json");
        File.WriteAllText(file, "[{");
        Assert.Empty(new ReworkList(file).Entries);
        Assert.Equal("[{", File.ReadAllText(file + ".defekt"));
    }

    [Fact]
    public async Task GespeichertesAlbumLässtSichNachprüfen()
    {
        await Rip();
        var record = Path.Combine(AlbumDir, "cd-info.json");
        var before = File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt"));
        var results = ChecksumCheck.CheckAlbum(record, ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc)!);
        Assert.All(results, t => Assert.Equal(12, t.Confirmed));
        Assert.Equal(12, AlbumRecord.Load(record).Tracks[3].Confirmed);
        Assert.StartsWith(before, File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt")));
        // Erneutes Einlegen überspringt alles und darf das Protokoll nicht ersetzen.
        await Rip();
        Assert.Contains("Nachgeprüft", File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt")));
    }

    [Fact]
    public async Task CdDatenErlaubenSpäteresTaggen()
    {
        var toc = Demo.UnknownToc;
        var s = new Settings { TargetFolder = _dir, WritePlaylist = true };
        await new Ripper(new SimulatedDrive(toc), toc, s).RunAsync(AlbumInfo.Unknown(toc), [1, 2, 3, 4], null);
        var old = Path.Combine(_dir, "Unbekannter Künstler", $"Unbekanntes Album {toc.FreedbId}");
        var record = AlbumRecord.Load(Path.Combine(old, "cd-info.json"));
        Assert.Equal((toc.MusicBrainzId, toc.FreedbId), (record.MusicBrainzDiscId, record.FreedbId));
        Assert.Equal(toc.MusicBrainzId, record.Toc.MusicBrainzId);
        var audio = Decode(Path.Combine(old, "02 - Titel 02.flac"));

        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(1), toc, "DE")[0];
        var folder = Retagger.Run(Path.Combine(old, "cd-info.json"), album, OnlineData.ToCover(Demo.CoverImage(), "x"), s);
        Assert.Equal(AlbumDir, folder);
        Assert.False(Directory.Exists(Path.GetDirectoryName(old)));
        Assert.Equal(["01 - Guten Morgen.flac", "01 - Guten Morgen.mp3", "02 - Regen auf Blech.flac", "02 - Regen auf Blech.mp3",
            "03 - Was nun_.flac", "03 - Was nun_.mp3", "04 - Nachtzug_ Teil 1_2.flac", "04 - Nachtzug_ Teil 1_2.mp3",
            "cd-info.json", "cover.jpg", "folder.jpg", "protokoll.txt"], Files());
        Assert.Equal(audio, Decode(Path.Combine(folder, "02 - Regen auf Blech.flac")));
        using var f = TagLib.File.Create(Path.Combine(folder, "02 - Regen auf Blech.mp3"));
        Assert.Equal(("Regen auf Blech", "Die Demoband", toc.MusicBrainzId), (f.Tag.Title, f.Tag.FirstPerformer, f.Tag.MusicBrainzDiscId));
        var after = AlbumRecord.Load(Path.Combine(folder, "cd-info.json"));
        Assert.Equal(record.Tracks.Select(t => t.Checksum), after.Tracks.Select(t => t.Checksum));
        Assert.Equal("Testsignale", after.Album.Title);
        // Ein zweiter Durchlauf mit denselben Daten ändert keine Namen.
        var files = Files();
        Retagger.Run(Path.Combine(folder, "cd-info.json"), album, null, s);
        Assert.Equal(files, Files());
    }

    [Fact]
    public async Task AndereCdMitGleichemNamenGehtNichtVerloren()
    {
        foreach (var mode in new[] { ExistingFiles.Skip, ExistingFiles.Overwrite })
        {
            var s = new Settings { TargetFolder = Path.Combine(_dir, mode.ToString()), WriteMp3 = false, ExistingFiles = mode };
            var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(1), Demo.Toc, "DE")[0];
            var first = await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, s).RunAsync(album, [1, 2], null);
            var before = File.ReadAllBytes(first.Tracks[1].Files[0]);
            var second = await new Ripper(new SimulatedDrive(Demo.UnknownToc), Demo.UnknownToc, s).RunAsync(album, [1, 2], null);
            Assert.All(second.Tracks, t => Assert.Equal(TrackState.Done, t.State));
            Assert.EndsWith("02 - Regen auf Blech (2).flac", second.Tracks[1].Files[0]);
            Assert.Equal(before, File.ReadAllBytes(first.Tracks[1].Files[0]));
        }
    }

    [Fact]
    public async Task MehrfachCdsAusAltenUnterordnernZiehenInEinenOrdnerUm()
    {
        var cover = OnlineData.ToCover(Demo.CoverImage(), "x");
        var alt = new Settings { TargetFolder = _dir, WriteMp3 = false, WritePlaylist = true, FolderPattern = "{album}/{cdordner}", FilePattern = "{nr} - {titel}" };
        var neu = new Settings { TargetFolder = _dir, FolderPattern = "{album}" };
        var discs = new[] { (Toc: Demo.Toc, Number: 1), (Toc: Demo.UnknownToc, Number: 2) };
        AlbumInfo Album(int number)
        {
            var a = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(1), Demo.Toc, "DE")[0];
            (a.DiscNumber, a.DiscCount) = (number, 2);
            return a;
        }
        foreach (var d in discs) await new Ripper(new SimulatedDrive(d.Toc), d.Toc, alt).RunAsync(Album(d.Number), [1, 2], cover);
        var root = Path.Combine(_dir, "Testsignale");
        Assert.True(File.Exists(Path.Combine(root, "CD 2", "Testsignale - CD 2.m3u8")));
        foreach (var d in discs) Retagger.Run(Path.Combine(root, $"CD {d.Number}", "cd-info.json"), Album(d.Number), cover, neu);
        Assert.Empty(Directory.GetDirectories(root));
        Assert.Equal(["101 - Guten Morgen.flac", "102 - Regen auf Blech.flac", "201 - Guten Morgen.flac", "202 - Regen auf Blech.flac",
            $"cd-info-{Demo.UnknownToc.FreedbId}.json", "cd-info.json", "cover.jpg", "folder.jpg", $"protokoll-{Demo.UnknownToc.FreedbId}.txt", "protokoll.txt"],
            Directory.GetFiles(root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        var second = AlbumRecord.Load(Path.Combine(root, $"cd-info-{Demo.UnknownToc.FreedbId}.json"));
        Assert.Equal(["201 - Guten Morgen.flac"], second.Tracks[0].Files);
    }

    [Fact]
    public async Task ZweiCdsImSelbenOrdnerBehaltenIhreDaten()
    {
        var s = new Settings { TargetFolder = _dir, FolderPattern = "Alles", FilePattern = "{cd}-{nr}", CompilationFilePattern = "{cd}-{nr}" };
        foreach (var (toc, cd) in new[] { (Demo.Toc, 1), (Demo.UnknownToc, 2), (Demo.Toc, 1) })
        {
            var a = AlbumInfo.Unknown(toc);
            a.DiscNumber = cd;
            await new Ripper(new SimulatedDrive(toc), toc, s).RunAsync(a, [1, 2, 3, 4], null);
        }
        var records = AlbumRecord.FindIn(Path.Combine(_dir, "Alles")).Select(AlbumRecord.Load).ToList();
        Assert.Equal([Demo.UnknownToc.FreedbId, Demo.Toc.FreedbId], records.Select(r => r.FreedbId));
        Assert.All(records, r => Assert.All(r.Tracks, t => Assert.True(t.Files.Count == 2 && t.Checksum != "")));
    }

    private string AlbumDir => Path.Combine(_dir, "Die Demoband", "Testsignale (2024)");
    private string[] Files() => Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(AlbumDir, f)).Order(StringComparer.Ordinal).ToArray();

    private static byte[] Expected(SimulatedDrive d, int track, int shift = 0)
    {
        var t = d.Toc.Tracks[track - 1];
        var all = new byte[(d.Toc.LeadOut + 20) * 2352L];
        for (var i = 150; i < d.Toc.LeadOut; i++) d.Fill(i, all.AsSpan(i * 2352, 2352));
        return all.AsSpan(t.Offset * 2352 + shift * 4, d.Toc.SectorsOf(t) * 2352).ToArray();
    }

    [Fact]
    public async Task BeideFormateMitCoverPlaylistUndProtokoll()
    {
        var (r, drive, _) = await Rip(s => s.WritePlaylist = true);
        Assert.True(r.Success);
        Assert.Equal(["01 - Guten Morgen.flac", "01 - Guten Morgen.mp3", "02 - Regen auf Blech.flac", "02 - Regen auf Blech.mp3",
            "03 - Was nun_.flac", "03 - Was nun_.mp3", "04 - Nachtzug_ Teil 1_2.flac", "04 - Nachtzug_ Teil 1_2.mp3",
            "Testsignale (FLAC).m3u8", "Testsignale (MP3).m3u8", "cd-info.json", "cover.jpg", "folder.jpg", "protokoll.txt"], Files());
        for (var n = 1; n <= 4; n++)
            Assert.Equal(Expected(drive, n), Decode(r.Tracks[n - 1].Files[0])); // FLAC ist bitgenau
        Assert.Equal(Demo.CoverImage(), File.ReadAllBytes(Path.Combine(AlbumDir, "cover.jpg")));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task TagsStehenInBeidenFormaten(int id3)
    {
        var (r, _, album) = await Rip(s => s.Id3Version = id3, tracks: [4]);
        foreach (var path in r.Tracks[0].Files)
        {
            using var f = TagLib.File.Create(path);
            Assert.Equal("Nachtzug: Teil 1/2", f.Tag.Title);
            Assert.Equal("Die Demoband", f.Tag.FirstPerformer);
            Assert.Equal("Die Demoband", f.Tag.FirstAlbumArtist);
            Assert.Equal("Testsignale", f.Tag.Album);
            Assert.Equal((2024u, 4u, 4u, 1u), (f.Tag.Year, f.Tag.Track, f.Tag.TrackCount, f.Tag.Disc));
            Assert.Equal("Electronic", f.Tag.FirstGenre);
            Assert.Equal(album.ReleaseId, f.Tag.MusicBrainzReleaseId);
            Assert.Equal(Demo.CoverImage(), f.Tag.Pictures[0].Data.Data);
            Assert.InRange(f.Properties.Duration.TotalSeconds, 6.9, 7.1);
            if (path.EndsWith(".mp3")) Assert.Equal(id3, ((TagLib.Id3v2.Tag)f.GetTag(TagLib.TagTypes.Id3v2)).Version);
        }
    }

    [Theory]
    [InlineData(true, false, ".flac")]
    [InlineData(false, true, ".mp3")]
    public async Task EinzelnesFormat(bool flac, bool mp3, string ext)
    {
        await Rip(s => { s.WriteFlac = flac; s.WriteMp3 = mp3; s.WriteLog = false; s.SaveCoverFile = false; }, tracks: [2]);
        Assert.Equal(["02 - Regen auf Blech" + ext, "cd-info.json"], Files());
    }

    [Theory]
    [InlineData(128)]
    [InlineData(192)]
    [InlineData(256)]
    [InlineData(320)]
    public async Task FesteBitrate(int rate)
    {
        var (r, _, _) = await Rip(s => { s.WriteFlac = false; s.Mp3Mode = Mp3Mode.Cbr; s.Mp3Bitrate = rate; s.EmbedCover = false; }, tracks: [3]);
        using var f = TagLib.File.Create(r.Tracks[0].Files[0]);
        Assert.InRange(new FileInfo(r.Tracks[0].Files[0]).Length * 8 / 10.0 / 1000, rate * 0.98, rate * 1.03);
    }

    [Fact]
    public async Task VorhandeneDateien()
    {
        await Rip(tracks: [1]);
        var flac = Path.Combine(AlbumDir, "01 - Guten Morgen.flac");
        File.WriteAllText(flac, "alt");
        Assert.Equal(TrackState.Skipped, (await Rip(tracks: [1])).Result.Tracks[0].State);
        Assert.Equal("alt", File.ReadAllText(flac));
        await Rip(s => s.ExistingFiles = ExistingFiles.Rename, tracks: [1]);
        Assert.Contains("01 - Guten Morgen (2).flac", Files());
        Assert.Equal("alt", File.ReadAllText(flac));
        await Rip(s => s.ExistingFiles = ExistingFiles.Overwrite, tracks: [1]);
        Assert.True(new FileInfo(flac).Length > 1000);
    }

    [Fact]
    public async Task GleicherNameÜberschreibtKeinenTitel()
    {
        await Rip(s => { s.FilePattern = "{album}"; s.WriteMp3 = false; s.WriteLog = false; s.SaveCoverFile = false; });
        Assert.Equal(["Testsignale (2).flac", "Testsignale (3).flac", "Testsignale (4).flac", "Testsignale.flac", "cd-info.json"], Files());
    }

    [Fact]
    public async Task SeltenerLesefehlerWirdKorrigiert()
    {
        var first = true;
        var (r, drive, _) = await Rip(prepare: d => d.Disturb = (sector, data) =>
        {
            if (sector == 800 && first) { data.Span[7] ^= 0x55; first = false; }
        }, tracks: [2]);
        Assert.Equal(TrackState.Done, r.Tracks[0].State);
        Assert.Equal(Expected(drive, 2), Decode(r.Tracks[0].Files[0]));
    }

    [Fact]
    public async Task DauerhafterLesefehlerWirdGemeldet()
    {
        byte n = 0;
        var (r, _, _) = await Rip(prepare: d => d.Disturb = (sector, data) => { if (sector == 800) data.Span[7] = n++; }, tracks: [1, 2]);
        Assert.Equal([TrackState.Done, TrackState.Suspicious], r.Tracks.Select(t => t.State));
        Assert.False(r.Success);
        Assert.Contains("nicht sicher lesbar", File.ReadAllText(Path.Combine(AlbumDir, "protokoll.txt")));
    }

    [Fact]
    public async Task UnlesbarerSektorBrichtNichtAb()
    {
        var (r, _, _) = await Rip(s => s.ReadMode = ReadMode.Fast, d => d.Disturb = (sector, _) => { if (sector == 800) throw new IOException("Kratzer"); }, [2]);
        Assert.Equal(TrackState.Suspicious, r.Tracks[0].State);
        Assert.Equal(6 * 44100 * 4, Decode(r.Tracks[0].Files[0]).Length);
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(-600, 1)]
    [InlineData(667, 4)]
    public async Task LesekorrekturVerschiebtBitgenau(int offset, int track)
    {
        var (r, drive, _) = await Rip(s => s.ReadOffsetSamples = offset, tracks: [track]);
        Assert.Equal(TrackState.Done, r.Tracks[0].State);
        Assert.Equal(Expected(drive, track, offset), Decode(r.Tracks[0].Files[0]));
    }

    [Fact]
    public async Task AbbruchHinterlässtKeineHalbenDateien()
    {
        using var cts = new CancellationTokenSource();
        var drive = new SimulatedDrive(Demo.Toc) { Disturb = (s, _) => { if (s == 1000) cts.Cancel(); } };
        var album = AlbumInfo.Unknown(Demo.Toc);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new Ripper(drive, Demo.Toc, new Settings { TargetFolder = _dir }).RunAsync(album, [1, 2], null, null, cts.Token));
        Assert.Equal(["01 - Titel 01.flac", "01 - Titel 01.mp3"], Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order());
    }

    // ---- FLAC zum Vergleich wieder einlesen ----

    private static unsafe byte[] Decode(string path)
    {
        var info = stackalloc byte[32];
        new Span<byte>(info, 32).Clear();
        var f = OperatingSystem.IsWindows() ? sf_wchar_open(path, 0x10, info) : sf_open(path, 0x10, info);
        Assert.NotEqual(0, f);
        var frames = *(long*)info;
        var data = new byte[frames * 4];
        fixed (byte* p = data) Assert.Equal(frames, sf_readf_short(f, (short*)p, frames));
        sf_close(f);
        return data;
    }

    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf16)] private static unsafe partial nint sf_wchar_open(string path, int mode, void* info);
    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf8)] private static unsafe partial nint sf_open(string path, int mode, void* info);
    [LibraryImport("sndfile")] private static unsafe partial long sf_readf_short(nint file, short* data, long frames);
    [LibraryImport("sndfile")] private static partial int sf_close(nint file);
}
