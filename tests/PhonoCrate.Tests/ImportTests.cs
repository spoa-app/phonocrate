using System.Security.Cryptography;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

public class ImportTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-import").FullName;
    private string Old => Path.Combine(_dir, "alt");
    private Settings New => new() { TargetFolder = Path.Combine(_dir, "neu") };
    private static OnlineData Online(Settings s) => new(OnlineData.CreateClient(new Demo.Handler()), () => s);

    /// <summary>Legt ein altes Album ohne cd-info.json an, wie es ein anderes Programm hinterlassen hätte.</summary>
    private async Task<string> OldAlbum(string folder, Toc? toc = null, Action<Settings>? change = null, Action<TagLib.Tag, int>? tag = null)
    {
        toc ??= Demo.Toc;
        var s = new Settings { TargetFolder = Old, FolderPattern = folder, FilePattern = "{nr} {titel}", WriteLog = false };
        change?.Invoke(s);
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        while (album.Tracks.Count > toc.Tracks.Count) album.Tracks.RemoveAt(album.Tracks.Count - 1);
        await new Ripper(new SimulatedDrive(toc), toc, s).RunAsync(album, toc.Tracks.Select(t => t.Number).ToList(), null);
        var path = Path.Combine(Old, folder);
        foreach (var f in AlbumRecord.FindIn(path)) File.Delete(f);
        if (tag != null)
            foreach (var f in Directory.GetFiles(path))
            {
                using var t = TagLib.File.Create(f);
                tag(t.Tag, (int)t.Tag.Track);
                t.Save();
            }
        return path;
    }

    private Task<ImportPlan> Scan(Settings s, bool online = false, params string[] sources) =>
        new Importer(Online(s), s).ScanAsync(sources.Length > 0 ? sources : [Old], Collection.Scan(s.TargetFolder), online);

    private static Dictionary<string, string> Hashes(string dir) =>
        Directory.GetFiles(dir, "*", SearchOption.AllDirectories).ToDictionary(f => f, f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))));

    /// <summary>Bei zwei von vier Titeln fehlt der Künstler des Albums. Trotzdem ist es eine CD.</summary>
    [Fact]
    public async Task FehlendeTagsZerteilenKeineCd()
    {
        var s = New;
        await OldAlbum("teile", change: x => x.WriteMp3 = false, tag: (t, _) => { if (t.Track > 2) t.AlbumArtists = []; });
        var album = Assert.Single((await Scan(s, false)).Albums);
        Assert.Equal([1, 2, 3, 4], album.Tracks.Select(t => t.Number));
        Assert.Equal(ImportState.Ready, album.State);
    }

    [Fact]
    public async Task AltesAlbumWirdErkanntUndGeprüftKopiert()
    {
        await OldAlbum("Mein Vault/x");
        File.WriteAllBytes(Path.Combine(Old, "Mein Vault/x/Front.jpg"), Demo.CoverImage());
        File.WriteAllText(Path.Combine(Old, "Mein Vault/y.m4p"), "");
        File.WriteAllText(Path.Combine(Old, "Mein Vault/kaputt.flac"), "kaputt");
        var before = Hashes(Old);
        var s = New;
        var plan = await Scan(s);
        Assert.False(Directory.Exists(s.TargetFolder));
        Assert.Equal(["FLAC", "MP3"], plan.Albums.Select(a => a.Formats));
        Assert.All(plan.Albums, a => Assert.Equal((ImportState.Ready, true, false), (a.State, a.Selected, a.Approximate)));
        Assert.Equal(Demo.Toc.MusicBrainzId, plan.Albums[0].Toc.MusicBrainzId);
        Assert.Equal(1, plan.OtherFormats[".m4p"]);
        Assert.EndsWith("kaputt.flac", Assert.Single(plan.Unreadable).Path);

        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        Assert.All(plan.Albums, a => Assert.Equal(ImportState.Copied, a.State));
        Assert.Equal(before, Hashes(Old));
        var folder = Path.Combine(s.TargetFolder, "Die Demoband", "Testsignale (2024)");
        Assert.Equal(["01 - Guten Morgen.flac", "01 - Guten Morgen.mp3", "02 - Regen auf Blech.flac", "02 - Regen auf Blech.mp3", "03 - Was nun_.flac", "03 - Was nun_.mp3",
            "04 - Nachtzug_ Teil 1_2.flac", "04 - Nachtzug_ Teil 1_2.mp3", "cd-info.json", "cover.jpg", "folder.jpg"], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetDirectories(s.TargetFolder, ".cdripper*"));
        Assert.Contains("Regen auf Blech", File.ReadAllText(Directory.GetFiles(Path.Combine(s.TargetFolder, "PhonoCrate-Protokolle")).Single()));

        // Die Sammlung kennt das Album jetzt wie eine selbst gelesene CD.
        var c = Collection.Scan(s.TargetFolder);
        Assert.NotNull(c.FindComplete(Demo.Toc.MusicBrainzId, s));
        var results = ChecksumCheck.CheckAlbum(Assert.Single(c.Items).RecordPath, ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc)!);
        Assert.All(results, r => Assert.Equal(12, r.Confirmed));
        var inventory = Path.Combine(_dir, "inventar.csv");
        ListExport.SaveCsv(inventory, c.Items, new(true, true, true));
        Assert.Equal(5, File.ReadAllLines(inventory).Length);
        using var tags = TagLib.File.Create(Path.Combine(folder, "02 - Regen auf Blech.flac"));
        Assert.Single(tags.Tag.Pictures);

        // Ein zweiter Lauf hat nichts mehr zu tun.
        Assert.All((await Scan(s)).Albums, a => Assert.Equal((ImportState.Duplicate, false), (a.State, a.Selected)));
        // Auch dann nicht, wenn die neue Sammlung innerhalb des durchsuchten Ordners liegt.
        Assert.All((await Scan(s, false, _dir)).Albums, a => Assert.StartsWith(Old, a.Folder));
    }

    [Fact]
    public async Task SelbstGerippteCdsBehaltenPrüfsummenBeimUmzug()
    {
        var before = new Settings { TargetFolder = Old };
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, before).RunAsync(album, [1, 2, 3, 4], null, null, default, ChecksumDatabase.Parse(Demo.ChecksumAnswer(), Demo.Toc));
        var s = New;
        var plan = await Scan(s);
        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        var (old, moved) = (Assert.Single(Collection.Scan(Old).Items), Assert.Single(Collection.Scan(s.TargetFolder).Items));
        Assert.Equal((4, "", old.Record.SavedAt), (moved.Confirmed, moved.Record.ImportedFrom, moved.Record.SavedAt));
        Assert.Equal(old.Record.Tracks.Select(t => t.Checksum), moved.Record.Tracks.Select(t => t.Checksum));
        Assert.Equal(2, moved.CompleteFormats.Count);
        Assert.True(File.Exists(Path.Combine(moved.Folder, "protokoll.txt")));
    }

    [Fact]
    public async Task BessereFassungGewinntOhneEtwasZuLöschen()
    {
        await OldAlbum("eins");
        await OldAlbum("zwei", change: s => s.WriteFlac = false);
        // Dieselben Töne unter anderem Namen.
        await OldAlbum("drei", change: s => s.WriteMp3 = false, tag: (t, _) => t.Album = "Falscher Name");
        var s = New;
        s.WriteMp3 = false;
        var plan = await Scan(s);
        Assert.Single(plan.Albums, a => a.Selected);
        Assert.True(plan.Albums.Single(a => a.Selected).Lossless);
        Assert.Equal(3, plan.Albums.Count(a => a.State == ImportState.Duplicate));
        Assert.Contains(plan.Albums, a => a.Note.StartsWith("Als FLAC vorhanden"));

        // Eine Ausgabe mit mehr Titeln ist kein Doppel und bekommt einen eigenen Ordner.
        await new Importer(Online(s), s).CopyAsync(await Scan(s, false, await OldAlbum("kurz", Demo.MakeToc(8, 6, 10), x => x.WriteMp3 = false)), _ => { });
        var longer = (await Scan(s, false, Path.Combine(Old, "eins"))).Albums.Single(a => a.Lossless);
        Assert.Equal(ImportState.Ready, longer.State);
        Assert.EndsWith("Testsignale (2024) (2)", longer.TargetFolder);
    }

    [Fact]
    public async Task QuelleWirdNurNachVergleichDerMusikGelöscht()
    {
        await OldAlbum("mp3", change: s => s.WriteFlac = false);
        var foreign = Path.Combine(Old, "mp3", "Booklet.jpg");
        File.WriteAllBytes(foreign, Demo.CoverImage());
        var s = New;
        var plan = await Scan(s);
        // Vor dem Kopieren gibt es nichts zu löschen.
        Assert.Empty(SourceCleanup.Check(plan, s.TargetFolder).Files);
        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        var files = Directory.GetFiles(Old, "*.mp3", SearchOption.AllDirectories).Order().ToList();
        Assert.Equal((0, 0, 4), SourceCleanup.Check(plan, s.TargetFolder, isNetwork: _ => true) is var n ? (n.Files.Count, n.Kept, n.OnNetwork) : default);
        // Eine beschädigte Kopie behält ihr Original.
        var copy = Path.Combine(s.TargetFolder, plan.Albums[0].Tracks.Single(t => t.Path == files[1]).Target);
        var bytes = File.ReadAllBytes(copy);
        bytes[^3000] ^= 1;
        File.WriteAllBytes(copy, bytes);
        var check = SourceCleanup.Check(plan, s.TargetFolder);
        Assert.Equal((3, 1, 0), (check.Files.Count, check.Kept, check.OnNetwork));
        // Ist die „Kopie“ in Wahrheit dieselbe Datei, bleibt sie erst recht.
        var other = Path.Combine(s.TargetFolder, plan.Albums[0].Tracks.Single(t => t.Path == files[0]).Target);
        var aside = other + ".echt";
        File.Move(other, aside);
        File.CreateSymbolicLink(other, files[0]);
        Assert.DoesNotContain(SourceCleanup.Check(plan, s.TargetFolder).Files, f => f.Path == files[0]);
        File.Delete(other);
        File.Move(aside, other);
        Assert.Empty(SourceCleanup.Delete(check, s));
        Assert.Equal([files[1], foreign], Directory.GetFiles(Old, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal));
        Assert.Equal(4, Directory.GetFiles(s.TargetFolder, "*.mp3", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task GerippteCdVerschwindetSamtBegleitdateien()
    {
        var rips = new Settings { TargetFolder = Old, WritePlaylist = true };
        await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, rips).RunAsync(OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0], Demo.Toc.Tracks.Select(t => t.Number).ToList(), OnlineData.ToCover(Demo.CoverImage(), ""));
        var s = New;
        s.WriteMp3 = rips.WriteMp3;
        var plan = await Scan(s);
        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        var check = SourceCleanup.Check(plan, s.TargetFolder);
        Assert.Equal((plan.Albums.Sum(a => a.Tracks.Count), 0), (check.Files.Count, check.Kept));
        // Wer mittendrin nicht löschen kann, behält die Datei und erfährt davon.
        Assert.Equal(check.Files.Count, SourceCleanup.Delete(check, s, recycle: _ => false).Count);
        Assert.Empty(SourceCleanup.Delete(check, s));
        Assert.Empty(Directory.GetFiles(Old, "*", SearchOption.AllDirectories));
        Assert.False(Assert.Single(Collection.Scan(s.TargetFolder).Items).Incomplete);
    }

    [Fact]
    public async Task BessereDateienErsetzenSchwächereUndDieAltenBleibenAufgehoben()
    {
        await OldAlbum("schwach", change: s => (s.WriteFlac, s.Mp3Mode, s.Mp3Bitrate) = (false, Mp3Mode.Cbr, 96));
        await OldAlbum("gut", change: s => (s.WriteFlac, s.Mp3Mode, s.Mp3Bitrate) = (false, Mp3Mode.Cbr, 320));
        await OldAlbum("flac", change: s => s.WriteMp3 = false);
        var s = New;
        s.WriteMp3 = false;
        string From(string name) => Path.Combine(Old, name);
        async Task<ImportAlbum> Take(string name)
        {
            var plan = await Scan(s, false, From(name));
            await new Importer(Online(s), s).CopyAsync(plan, _ => { });
            return Assert.Single(plan.Albums);
        }
        CollectionItem Item() => Assert.Single(Collection.Scan(s.TargetFolder).Items);
        await Take("schwach");
        Assert.Equal(QualityGrade.Weak, Item().Quality!.Grade);
        // Von Hand verbesserte Angaben gehen beim Ersetzen nicht verloren.
        var edited = Item().Album;
        edited.Genre = "Eigenes Genre";
        Retagger.Run(Item().RecordPath, edited, null, s);
        var weak = Directory.GetFiles(Item().Folder, "*.mp3").Order().Select(f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))).ToList();

        var plan = await Scan(s, false, From("gut"), From("flac"));
        Assert.Equal([ImportState.Better, ImportState.Duplicate], plan.Albums.Select(a => a.State));
        var better = Assert.Single(await Task.WhenAll(Take("gut")));
        Assert.Equal((ImportState.Copied, QualityGrade.Weak, QualityGrade.VeryGood), (better.State, better.Existing!.Grade, better.Quality!.Grade));
        Assert.Equal((QualityGrade.VeryGood, "Eigenes Genre", 4), (Item().Quality!.Grade, Item().Album.Genre, Directory.GetFiles(Item().Folder, "*.mp3").Length));
        using (var tags = TagLib.File.Create(Directory.GetFiles(Item().Folder, "*.mp3").Order().First())) Assert.Equal("Eigenes Genre", tags.Tag.FirstGenre);
        var kept = Directory.GetFiles(Path.Combine(s.TargetFolder, Importer.ReplacedFolder), "*", SearchOption.AllDirectories).Order().ToList();
        Assert.Equal(weak, kept.Select(f => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))));
        // Auf den Player gehören die alten Dateien nicht.
        Assert.DoesNotContain(new Backup(s.TargetFolder, Path.Combine(_dir, "player"), true).Scan().Steps, x => x.Path.Contains(Importer.ReplacedFolder));

        Assert.Equal(ImportState.Duplicate, (await Take("schwach")).State);
        Assert.Contains("nicht kopieren", (await Take("schwach")).Advice);
        Assert.Equal(ImportState.Copied, (await Take("flac")).State);
        Assert.Equal((QualityGrade.Lossless, 0, false), (Item().Quality!.Grade, Directory.GetFiles(Item().Folder, "*.mp3").Length, Item().Incomplete));
        Assert.Equal(8, Directory.GetFiles(Path.Combine(s.TargetFolder, Importer.ReplacedFolder), "*.mp3", SearchOption.AllDirectories).Length);
        Assert.Empty(Directory.GetDirectories(s.TargetFolder, ".cdripper*"));
        Assert.Equal(ImportState.Duplicate, (await Take("flac")).State);
    }

    [Fact]
    public async Task ErsetzenOhneErfolgLässtAllesWieEsWar()
    {
        await OldAlbum("schwach", change: s => (s.WriteFlac, s.Mp3Mode, s.Mp3Bitrate) = (false, Mp3Mode.Cbr, 96));
        await OldAlbum("flac", change: s => s.WriteMp3 = false);
        var s = New;
        s.WriteMp3 = false;
        await new Importer(Online(s), s).CopyAsync(await Scan(s, false, Path.Combine(Old, "schwach")), _ => { });
        var item = Assert.Single(Collection.Scan(s.TargetFolder).Items);
        // Am Platz des letzten Titels liegt eine fremde Datei. Sie darf nicht überschrieben werden.
        File.WriteAllText(Path.ChangeExtension(Directory.GetFiles(item.Folder, "04*.mp3").Single(), ".flac"), "fremd");
        var before = Hashes(item.Folder);
        var plan = await Scan(s, false, Path.Combine(Old, "flac"));
        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        Assert.Equal(ImportState.Failed, Assert.Single(plan.Albums).State);
        Assert.Equal(before, Hashes(item.Folder));
    }

    [Fact]
    public async Task WerMp3DazuMöchteBehältEsNebenFlac()
    {
        await OldAlbum("mp3", change: s => s.WriteFlac = false);
        await OldAlbum("flac", change: s => s.WriteMp3 = false);
        var s = New;
        foreach (var name in new[] { "mp3", "flac" }) await new Importer(Online(s), s).CopyAsync(await Scan(s, false, Path.Combine(Old, name)), _ => { });
        Assert.False(Directory.Exists(Path.Combine(s.TargetFolder, Importer.ReplacedFolder)));
        Assert.Equal(4, Directory.GetFiles(s.TargetFolder, "*.mp3", SearchOption.AllDirectories).Length);
        Assert.Equal(4, Directory.GetFiles(s.TargetFolder, "*.flac", SearchOption.AllDirectories).Length);
    }

    [Theory]
    [InlineData("MP3", 320, QualityGrade.VeryGood), InlineData("MP3", 192, QualityGrade.Good), InlineData("MP3", 128, QualityGrade.Weak), InlineData("M4A", 256, QualityGrade.VeryGood), InlineData("M4A", 128, QualityGrade.Good), InlineData("OPUS", 96, QualityGrade.Good)]
    public void QualitätRichtetSichNachFormatUndBitrate(string format, int bitrate, QualityGrade grade)
    {
        var q = new Quality(format, false, bitrate, 44100, 0, 2, false);
        var flac = new Quality("FLAC", true, 0, 44100, 16, 2, false);
        Assert.Equal(grade, q.Grade);
        Assert.True(flac.IsClearlyBetterThan(q) && !q.IsClearlyBetterThan(flac) && !q.IsClearlyBetterThan(q));
        Assert.True((flac with { Confirmed = true }).IsClearlyBetterThan(flac with { Bits = 24 }));
        Assert.Equal(QualityGrade.Lossless, Quality.OfAlbum([flac, flac with { Confirmed = true }])!.Grade);
    }

    [Fact]
    public async Task OhneTagsHilftDasInternetSonstBleibtEsUnklar()
    {
        await OldAlbum("CD 1", change: x => x.WriteMp3 = false, tag: (t, _) => { t.Title = t.Album = null; t.Performers = t.AlbumArtists = t.Genres = []; t.Year = t.Track = t.Disc = 0; });
        var s = New;
        var offline = Assert.Single((await Scan(s)).Albums);
        Assert.Equal((ImportState.Unclear, false), (offline.State, offline.Selected));
        Assert.True(offline.Album.IsUnknown);

        // Platzhalter anderer Programme sind keine echten Namen.
        foreach (var f in Directory.GetFiles(Path.Combine(Old, "CD 1")))
        {
            using var t = TagLib.File.Create(f);
            (t.Tag.Title, t.Tag.Album, t.Tag.Performers) = ("Track 01", "Unknown Album", ["Unknown Artist"]);
            t.Save();
        }
        Assert.Equal(ImportState.Unclear, Assert.Single((await Scan(s)).Albums).State);

        var filled = Assert.Single((await Scan(s, true)).Albums);
        Assert.Equal((ImportState.Ready, "Die Demoband", "Testsignale"), (filled.State, filled.Album.Artist, filled.Album.Title));

        // Bewusst trotzdem gewählt: Die Dateien kommen mit und stehen auf der Liste zum Nacharbeiten.
        offline.Selected = true;
        var plan = new ImportPlan { Albums = { offline } };
        var list = new ReworkList(Path.Combine(_dir, "nacharbeiten.json"));
        await new Importer(Online(s), s).CopyAsync(plan, c => list.AfterRip(c.Album.Toc, c.Album.Album, c.Result));
        Assert.True(Assert.Single(list.Entries).MissingData);
        var folder = Retagger.Run(list.Entries[0].RecordPath, filled.Album, null, s);
        Assert.EndsWith("Testsignale (2024)", folder);
        Assert.Equal(Path.Combine(Old, "CD 1"), Assert.Single(Collection.Scan(s.TargetFolder).Items).Record.ImportedFrom);
    }

    [Fact]
    public async Task MehrereCdsSamplerUndMp3WerdenRichtigZugeordnet()
    {
        await OldAlbum("Box/CD 1", change: x => x.WriteMp3 = false, tag: (t, _) => (t.Album, t.Disc, t.DiscCount) = ("Box (Disc 1)", 0, 0));
        await OldAlbum("Box/CD 2", Demo.MakeToc(5, 6, 7), x => x.WriteMp3 = false, (t, _) => (t.Album, t.Disc, t.DiscCount) = ("Box (Disc 2)", 0, 0));
        await OldAlbum("Sampler", Demo.MakeToc(9, 6, 7), x => x.WriteFlac = false,
            (t, n) => (t.Album, t.AlbumArtists, t.Performers, t.Track, t.Disc) = ("Hits", [], [$"Band {n}"], (uint)(200 + n), 0));
        var s = New;
        var plan = await Scan(s);
        Assert.Equal([("Box", 1, 2, 4), ("Box", 2, 2, 3), ("Hits", 2, 2, 3)],
            plan.Albums.OrderBy(a => a.Album.Title).ThenBy(a => a.Album.DiscNumber).Select(a => (a.Album.Title, a.Album.DiscNumber, a.Album.DiscCount, a.Tracks.Count)));
        var hits = plan.Albums.Single(a => a.Album.Title == "Hits");
        Assert.Equal(("Various Artists", true), (hits.Album.Artist, hits.Approximate));
        Assert.Equal(Path.Combine("Various Artists", "Hits (2024)", "201 - Band 1 - Guten Morgen.mp3"), hits.Tracks[0].Target);
        await new Importer(Online(s), s).CopyAsync(plan, _ => { });
        Assert.Equal(3, Collection.Scan(s.TargetFolder).Items.Count);
        Assert.Single(Directory.GetDirectories(Path.Combine(s.TargetFolder, "Die Demoband")));
        Assert.True(Collection.Scan(s.TargetFolder).Items.Single(i => i.Album.Title == "Hits").Record.Approximate);
    }

    [Fact]
    public async Task AbbruchUndFehlerHinterlassenNichts()
    {
        await OldAlbum("x", change: x => x.WriteMp3 = false);
        var s = New;
        var plan = await Scan(s);
        using var stop = new CancellationTokenSource();
        var importer = new Importer(Online(s), s);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => importer.CopyAsync(plan, _ => { }, new Stop(stop), stop.Token));
        Assert.Empty(Collection.Scan(s.TargetFolder).Items);
        Assert.Empty(Directory.GetFiles(s.TargetFolder, "*.flac", SearchOption.AllDirectories));

        // Eine Zieldatei, die inzwischen aufgetaucht ist, wird nicht überschrieben.
        var clash = Path.Combine(s.TargetFolder, plan.Albums[0].Tracks[2].Target);
        Directory.CreateDirectory(Path.GetDirectoryName(clash)!);
        File.WriteAllText(clash, "fremd");
        await importer.CopyAsync(plan, _ => { });
        Assert.Equal(ImportState.Failed, plan.Albums[0].State);
        Assert.Equal("fremd", File.ReadAllText(clash));
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(clash)!));
    }

    private sealed class Stop(CancellationTokenSource source) : IProgress<(string, double)>
    {
        public void Report((string, double) value) => source.Cancel();
    }
}

public class FormatTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-formate").FullName;
    private string Old => Path.Combine(_dir, "alt");
    private Settings New => new() { TargetFolder = Path.Combine(_dir, "neu") };

    private static void Ffmpeg(params string[] arguments)
    {
        using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ffmpeg", ["-v", "error", "-y", .. arguments]) { RedirectStandardError = true })!;
        Assert.Equal("", p.StandardError.ReadToEnd());
        p.WaitForExit();
    }

    /// <summary>Drei Titel in einem alten Format, mit Tags soweit das Format sie trägt.</summary>
    private string Make(string folder, string extension, params string[] codec)
    {
        var path = Directory.CreateDirectory(Path.Combine(Old, folder)).FullName;
        for (var n = 1; n <= 3; n++)
            Ffmpeg(["-f", "lavfi", "-i", $"sine=frequency={300 * n}:sample_rate=44100:duration={n + 2}", "-ac", "2", "-metadata", "artist=Älteste Band", "-metadata", $"album={folder}",
                "-metadata", $"title=Stück {n}", "-metadata", $"track={n}", "-metadata", "date=1987", "-metadata", "Year=1987", "-metadata", "WM/Year=1987", .. codec, Path.Combine(path, $"{n:00} Stück {n}{extension}")]);
        return path;
    }

    private async Task<(ImportPlan Plan, Settings Settings)> Import(Action<Settings>? change = null)
    {
        var s = New;
        change?.Invoke(s);
        var importer = new Importer(new OnlineData(OnlineData.CreateClient(new Demo.Handler()), () => s), s);
        var plan = await importer.ScanAsync([Old], Collection.Scan(s.TargetFolder), false);
        await importer.CopyAsync(plan, _ => { });
        return (plan, s);
    }

    [Theory]
    [InlineData(".wav", ".flac", "pcm_s16le")]
    [InlineData(".aiff", ".flac", "pcm_s16be")]
    [InlineData(".m4a", ".flac", "alac")]
    [InlineData(".wv", ".flac", "wavpack")]
    [InlineData(".m4a", ".m4a", "aac")]
    [InlineData(".ogg", ".ogg", "libvorbis")]
    [InlineData(".wma", ".wma", "wmav2")]
    [InlineData(".aac", ".m4a", "aac")]
    [InlineData(".opus", ".mp3", "libopus")]
    public async Task AltesFormatKommtRichtigAn(string from, string to, string codec)
    {
        var old = Make("Probe", from, "-c:a", codec, "-write_id3v2", "1", "-ar", codec == "libopus" ? "48000" : "44100");
        if (from is ".aac" or ".wav")
            foreach (var f in Directory.GetFiles(old))
                using (var t = TagLib.File.Create(f))
                {
                    var n = uint.Parse(Path.GetFileName(f)[..2]);
                    (t.Tag.Title, t.Tag.Album, t.Tag.Performers, t.Tag.Track, t.Tag.Year) = ($"Stück {n}", "Probe", ["Älteste Band"], n, 1987);
                    t.Save();
                }
        var before = Directory.GetFiles(old).ToDictionary(f => f, f => File.ReadAllBytes(f).Length);
        var (plan, s) = await Import();
        var album = Assert.Single(plan.Albums);
        Assert.True(album.State == ImportState.Copied, $"{album.State} {album.Note} {string.Join(", ", plan.Unreadable)}");
        var item = Assert.Single(Collection.Scan(s.TargetFolder).Items);
        Assert.Equal([to], item.CompleteFormats);
        Assert.Equal(("Älteste Band", "Probe", "1987"), (item.Album.Artist, item.Album.Title, item.Album.Year));
        Assert.Equal(to != ".flac", item.Record.Approximate);
        using var tags = TagLib.File.Create(Path.Combine(item.Folder, "02 - Stück 2" + to));
        Assert.Equal(("Stück 2", 2u, "Älteste Band"), (tags.Tag.Title, tags.Tag.Track, tags.Tag.FirstAlbumArtist));
        Assert.InRange(tags.Properties.Duration.TotalSeconds, 3.9, 4.2);
        Assert.Equal(before, Directory.GetFiles(old).ToDictionary(f => f, f => File.ReadAllBytes(f).Length));

        // Umbenennen klappt danach in jedem Format.
        item.Album.Title = "Neu";
        Retagger.Run(item.RecordPath, item.Album, null, s);
        Assert.Equal([to], Assert.Single(Collection.Scan(s.TargetFolder).Items).CompleteFormats);
    }

    [Fact]
    public async Task HoheAuflösungBleibtErhaltenUndBeschädigtesFälltAuf()
    {
        Make("Fein", ".wav", "-c:a", "pcm_s24le", "-ar", "96000");
        var broken = Make("Kaputt", ".wv", "-c:a", "wavpack");
        var file = Path.Combine(broken, "02 Stück 2.wv");
        var data = File.ReadAllBytes(file);
        for (var i = data.Length / 2; i < data.Length / 2 + 400; i++) data[i] ^= 0x55;
        File.WriteAllBytes(file, data);
        var (plan, s) = await Import();
        Assert.Equal([ImportState.Failed], plan.Albums.Where(a => a.Folder == broken).Select(a => a.State));
        var fine = plan.Albums.Single(a => a.Folder != broken);
        fine.Selected = fine.State == ImportState.Unclear;
        await new Importer(new OnlineData(OnlineData.CreateClient(new Demo.Handler()), () => s), s).CopyAsync(plan, _ => { });
        var flac = Directory.GetFiles(s.TargetFolder, "*.flac", SearchOption.AllDirectories);
        Assert.Equal(3, flac.Length);
        Assert.Equal((96000, 24), (FlacInfo.Read(flac[0])!.SampleRate, FlacInfo.Read(flac[0])!.Bits));
    }

    [Fact]
    public async Task AufWunschWirdAllesZuMp3UndOhneFfmpegWartetDasAlbum()
    {
        Make("Alt", ".m4a", "-c:a", "aac");
        var (waiting, _) = await Import(s => (s.LossyImport, s.FfmpegPath) = (LossyImport.Mp3, "/gibt/es/nicht"));
        Assert.Equal((ImportState.NeedsConverter, false), (waiting.Albums[0].State, waiting.Albums[0].Selected));
        var (_, s) = await Import(s => s.LossyImport = LossyImport.Mp3);
        Assert.Equal([".mp3"], Assert.Single(Collection.Scan(s.TargetFolder).Items).CompleteFormats);
    }

    [Fact]
    public async Task GeteiltesUndGemischtesAlbumBleibtVollständig()
    {
        // Titel 1 und 2 in einem Ordner als MP3, Titel 3 in einem anderen als M4A.
        var a = Make("Geteilt", ".mp3", "-c:a", "libmp3lame");
        var b = Directory.CreateDirectory(Path.Combine(Old, "Rest")).FullName;
        File.Delete(Path.Combine(a, "03 Stück 3.mp3"));
        Make("Geteilt", ".m4a", "-c:a", "aac");
        File.Move(Path.Combine(a, "03 Stück 3.m4a"), Path.Combine(b, "03 Stück 3.m4a"));
        foreach (var f in Directory.GetFiles(a, "*.m4a")) File.Delete(f);
        var (plan, s) = await Import();
        Assert.All(plan.Albums, x => Assert.Equal(ImportState.Copied, x.State));
        var folder = Assert.Single(Directory.GetDirectories(Path.Combine(s.TargetFolder, "Älteste Band")));
        Assert.Equal(["01 - Stück 1.mp3", "02 - Stück 2.mp3", "03 - Stück 3.m4a"], Directory.GetFiles(folder).Select(f => Path.GetFileName(f)).Where(f => !f.EndsWith(".json")).Order());
    }
}

public class DatabaseTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-db").FullName;

    private void Album(string artist, string title, string year, params string[] titles)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_dir, "Musik", artist, title)).FullName;
        var toc = Demo.MakeToc(titles.Select((_, i) => 100 + i + title.Length).ToArray());
        var results = titles.Select((_, i) => new TrackResult(i + 1, TrackState.Done, [Path.Combine(folder, $"{i + 1}.flac")], "")).ToList();
        foreach (var r in results) File.WriteAllText(r.Files[0], "");
        AlbumRecord.Create(folder, toc, new AlbumInfo
        {
            Artist = artist, Title = title, Year = year, Genre = "Pop",
            Tracks = titles.Select((t, i) => new TrackInfo { Number = i + 1, Title = t, Artist = artist }).ToList(),
        }, results).Save(Path.Combine(folder, "cd-info.json"));
    }

    [Fact]
    public void SucheFindetWortteileJahreUndAkzente()
    {
        Album("Björk", "Debut", "1993", "Human Behaviour", "Venus as a Boy");
        Album("Falco", "Falco 3", "1985", "Rock Me Amadeus", "Vienna Calling", "100% Wien_");
        Album("Straßenband", "Später", "", "Wien bei Nacht");
        var root = Path.Combine(_dir, "Musik");
        var c = Collection.Scan(root);
        string[] Tracks(string text, int? from = null, int? to = null) => c.FindTracks(new(text, from, to)).Select(t => t.Title).ToArray();
        Assert.Equal(["Rock Me Amadeus"], Tracks("madeu"));
        Assert.Equal(["Rock Me Amadeus"], Tracks("FALCO me 1985"));
        Assert.Equal(["Human Behaviour", "Venus as a Boy"], Tracks("bjork"));
        Assert.Equal(["Wien bei Nacht"], Tracks("strassen"));
        Assert.Equal(["100% Wien_"], Tracks("100%"));
        Assert.Equal(["100% Wien_"], Tracks("n_"));
        Assert.Equal(2, Tracks("", 1990, 1999).Length);
        Assert.Equal(3, Tracks("", null, 1989).Length);
        Assert.Empty(Tracks("'; DROP TABLE album; --"));
        // Bei Alben dürfen die Wörter in verschiedenen Titeln stehen.
        Assert.EndsWith(Path.Combine("Falco 3", "cd-info.json"), Assert.Single(c.FindAlbums(new("amadeus vienna"))));
    }

    [Fact]
    public void ÜbersichtFindetLücken()
    {
        Album("A", "Mit allem", "2000", "x");
        Album("B", "Ohne alles", "", "y");
        Album("Unbekannter Künstler", "Unbekanntes Album 1", "", "z");
        var (root, file) = (Path.Combine(_dir, "Musik"), Path.Combine(_dir, "sammlung.db"));
        File.WriteAllBytes(Path.Combine(root, "A", "Mit allem", "cover.jpg"), [1]);
        string[] Titles(Func<CollectionItem, bool> which) { using var db = new CollectionDatabase(file); return Collection.Scan(root, db).Items.Where(which).Select(i => i.Album.Title).ToArray(); }

        // Beim zweiten Mal kommt alles aus der Datenbank.
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(["Ohne alles"], Titles(i => i.LacksCover));
            Assert.Equal(["Ohne alles"], Titles(i => i.LacksYear));
        }

        // Eine Datenbank aus 0.16.0 kennt die Cover noch nicht und behält ihre Alben.
        using (var old = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False"))
        {
            old.Open();
            using var c = old.CreateCommand();
            c.CommandText = "ALTER TABLE album DROP COLUMN cover; ALTER TABLE album DROP COLUMN qualitaet; PRAGMA user_version = 1";
            c.ExecuteNonQuery();
        }
        Directory.Move(root, root + "-weg");
        Assert.Equal(3, Titles(_ => true).Length);
        Assert.Empty(Titles(i => i.LacksCover));
        Directory.Move(root + "-weg", root);
        Assert.Equal(["Ohne alles"], Titles(i => i.LacksCover));
    }

    [Fact]
    public void DatenbankFolgtDenOrdnernUndÜberstehtAusfälle()
    {
        Album("A", "Eins", "2000", "x");
        Album("B", "Zwei", "2001", "y");
        var (root, file) = (Path.Combine(_dir, "Musik"), Path.Combine(_dir, "sammlung.db"));
        using (var db = new CollectionDatabase(file)) Assert.Equal(2, Collection.Scan(root, db).Items.Count);

        // Geändert, gelöscht und neu, während das Programm zu war.
        Directory.Delete(Path.Combine(root, "A"), true);
        File.Delete(Path.Combine(root, "B", "Zwei", "1.flac"));
        Album("C", "Drei", "2002", "z");
        using (var db = new CollectionDatabase(file))
        {
            var c = Collection.Scan(root, db);
            Assert.Equal(["Drei", "Zwei"], c.Items.Select(i => i.Album.Title).Order());
            Assert.True(c.Items.Single(i => i.Album.Title == "Zwei").Incomplete);
            Assert.Empty(c.FindTracks(new("x")));
            Assert.False(c.Offline);
        }

        // Das NAS ist aus: Der letzte Stand bleibt durchsuchbar und geht nicht verloren.
        Directory.Move(root, root + "-weg");
        using (var db = new CollectionDatabase(file))
        {
            var c = Collection.Scan(root, db);
            Assert.True(c.Offline);
            Assert.Single(c.FindTracks(new("drei")));
            Assert.Null(c.FindComplete(c.Items[0].Record.MusicBrainzDiscId, new Settings()));
        }
        Directory.Move(root + "-weg", root);

        // Eine Datei ist gerade nicht lesbar, etwa bei einem Aussetzer im Netz: Das Album bleibt.
        var info = Path.Combine(root, "C", "Drei", "cd-info.json");
        var text = File.ReadAllText(info);
        File.WriteAllText(info, "{");
        using (var db = new CollectionDatabase(file)) Assert.Equal(["Drei", "Zwei"], Collection.Scan(root, db).Items.Select(i => i.Album.Title).Order());
        File.WriteAllText(info, text);

        File.WriteAllText(file, "keine Datenbank, aber lang genug, damit SQLite die Kopfzeile prüft und den Fehler auch wirklich meldet.");
        using (var db = new CollectionDatabase(file)) Assert.Equal(2, Collection.Scan(root, db).Items.Count);
        Assert.True(File.Exists(file + ".defekt"));
    }
}

public class LooseTrackTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-lose").FullName;
    private string Old => Path.Combine(_dir, "alt");
    private Settings New => new() { TargetFolder = Path.Combine(_dir, "neu") };

    private void Song(string file, int seconds, string artist = "", string title = "", string album = "", int bitrate = 64)
    {
        var path = Path.Combine(Old, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var p = System.Diagnostics.Process.Start("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", $"sine=frequency={200 + seconds * 20}:duration={seconds}", "-map_metadata", "-1", "-b:a", $"{bitrate}k", path]);
        p.WaitForExit();
        if (artist + title + album == "") return;
        using var t = TagLib.File.Create(path);
        (t.Tag.Performers, t.Tag.Title, t.Tag.Album) = (artist != "" ? [artist] : [], title, album);
        t.Save();
    }

    private sealed class Answers : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(request.RequestUri!.AbsolutePath != "/ws/2/recording" ? new(System.Net.HttpStatusCode.NotFound) : new HttpResponseMessage
            {
                Content = new StringContent("""
                    {"recordings":[{"title":"All That She Wants","releases":[
                      {"title":"Happy Nation","media":[{"position":1,"format":"12\" Vinyl","track-offset":7,"track":[{"number":"B1","length":5000}]}]},
                      {"title":"Happy Nation","media":[{"position":1,"format":"CD","track-offset":2,"track":[{"number":"3","length":5200}]}]},
                      {"title":"Greatest Hits","media":[{"position":1,"format":"CD","track-offset":0,"track":[{"number":"1","length":5000}]}]}]}]}
                    """),
            });
    }

    private async Task<ImportPlan> Import(Settings s, bool online = false, bool copy = true)
    {
        var importer = new Importer(new OnlineData(OnlineData.CreateClient(new Answers()), () => s), s);
        var plan = await importer.ScanAsync([Old], Collection.Scan(s.TargetFolder), online);
        if (copy) await importer.CopyAsync(plan, _ => { });
        return plan;
    }

    private static string[] Music(Settings s) => Directory.GetFiles(s.TargetFolder, "*.mp3", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(s.TargetFolder, f)).Order(StringComparer.Ordinal).ToArray();

    [Fact]
    public async Task LoseLiederKommenZumKünstler()
    {
        // Wie in einem echten alten Ordner: teils ohne Tags, teils mit Album, aber ohne Titelnummer.
        Song("Ace of Base/Ace of Base - All that she wants.mp3", 5, "Ace of Base", "All that she wants", "Happy Nation");
        Song("Ace of Base/Ace of Base - Cool Summer.mp3", 6);
        Song("Ace of Base/Ace of Base - Life Is A Flower (Original).mp3", 7, "Ace of Base", "Life Is A Flower (Original)", "Flowers");
        Song("Ace of Base/Ace of Base - Travel to romantis.mp3", 8);
        var s = New;
        var plan = await Import(s, true);
        Assert.All(plan.Albums, a => Assert.Equal(ImportState.Copied, a.State));
        Assert.Equal(["Ace of Base/Einzeltitel/01 - Cool Summer.mp3", "Ace of Base/Einzeltitel/02 - Life Is A Flower (Original).mp3", "Ace of Base/Einzeltitel/03 - Travel to romantis.mp3",
            "Ace of Base/Happy Nation/03 - All that she wants.mp3"], Music(s));
        using (var t = TagLib.File.Create(Path.Combine(s.TargetFolder, "Ace of Base/Einzeltitel/01 - Cool Summer.mp3")))
            Assert.Equal(("Cool Summer", "Ace of Base", "Einzeltitel"), (t.Tag.Title, t.Tag.FirstPerformer, t.Tag.Album));

        // Noch einmal: alles schon da. Ein neues Lied hängt sich hinten an.
        var again = await Import(s, true, false);
        Assert.All(again.Albums, a => Assert.Equal(ImportState.Duplicate, a.State));
        Song("Neu/Ace of Base - Beautiful Life.mp3", 9);
        await Import(s);
        Assert.Contains("Ace of Base/Einzeltitel/04 - Beautiful Life.mp3", Music(s));
        Assert.Equal(5, Music(s).Length);
        Assert.All(Collection.Scan(s.TargetFolder).Items, i => Assert.False(i.Duplicate));
    }

    [Fact]
    public async Task EinLosesLiedErsetztSeineSchwächereFassung()
    {
        Song("Falco - Jeanny.mp3", 5);
        Song("Falco - Amadeus.mp3", 7);
        var s = New;
        await Import(s);
        Song("Neu/Falco - Jeanny.mp3", 5, bitrate: 256);
        var plan = await Import(s);
        var better = Assert.Single(plan.Albums, a => a.Replaces != null);
        Assert.Equal((ImportState.Copied, "Jeanny"), (better.State, better.Album.Tracks.Single().Title));
        Assert.Equal(["Falco/Einzeltitel/01 - Amadeus.mp3", "Falco/Einzeltitel/02 - Jeanny.mp3"], Music(s).Where(m => !m.StartsWith(Importer.ReplacedFolder)));
        Assert.EndsWith("Einzeltitel/02 - Jeanny.mp3", Assert.Single(Music(s), m => m.StartsWith(Importer.ReplacedFolder)));
        var item = Assert.Single(Collection.Scan(s.TargetFolder).Items);
        Assert.Equal((QualityGrade.Weak, QualityGrade.VeryGood), (item.Qualities![1].Grade, item.Qualities[2].Grade));
        using (var t = TagLib.File.Create(Path.Combine(s.TargetFolder, "Falco/Einzeltitel/02 - Jeanny.mp3"))) Assert.Equal(("Jeanny", 2u), (t.Tag.Title, t.Tag.Track));
        Assert.All((await Import(s, copy: false)).Albums, a => Assert.Equal(ImportState.Duplicate, a.State));
    }

    [Fact]
    public async Task GästeUndDoppelteWerdenErkanntUnbekanntesBleibtUnklar()
    {
        Song("Mix/Falco - Jeanny.mp3", 5);
        Song("Mix/Kopie/Falco - Jeanny.mp3", 5);
        Song("Mix/Falco - Jeanny (lang).mp3", 9);
        Song("Mix/x.mp3", 4, "Falco feat. Gast", "Duett");
        Song("Mix/50 Cent - In da Club.mp3", 6);
        Song("Mix/irgendwas.mp3", 7);
        var s = New;
        var plan = await Import(s);
        Assert.Equal(["50 Cent/Einzeltitel/01 - In da Club.mp3", "Falco/Einzeltitel/01 - Falco feat. Gast - Duett.mp3", "Falco/Einzeltitel/02 - Falco - Jeanny.mp3", "Falco/Einzeltitel/03 - Falco - Jeanny (lang).mp3"], Music(s));
        Assert.Single(plan.Albums, a => a.State == ImportState.Duplicate);
        Assert.EndsWith("irgendwas.mp3", Assert.Single(Assert.Single(plan.Albums, a => a.State == ImportState.Unclear).Tracks).Path);
    }

    [Theory]
    [InlineData("Ace of Base - Cool Summer", 0, "Ace of Base", "Cool Summer")]
    [InlineData("01 Titel", 1, "", "Titel")]
    [InlineData("1 Titel", 1, "", "Titel")]
    [InlineData("07 - Falco - Jeanny", 7, "Falco", "Jeanny")]
    [InlineData("101 - Eid", 101, "", "Eid")]
    [InlineData("50 Cent - In da Club", 0, "50 Cent", "In da Club")]
    [InlineData("2 Unlimited - No Limit", 0, "2 Unlimited", "No Limit")]
    [InlineData("99 Luftballons", 0, "", "99 Luftballons")]
    [InlineData("99. Luftballons", 99, "", "Luftballons")]
    [InlineData("03_Mein_Lied", 3, "", "Mein Lied")]
    [InlineData("12", 12, "", "")]
    public void DateinamenWerdenVerstanden(string name, int number, string artist, string title) => Assert.Equal((number, artist, title), Importer.FromFileName(name));

    [Fact]
    public void EineDatenbankOhneAntwortHältNichtAuf()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        using var stuck = new ManualResetEventSlim();
        var opened = DatabasePlace.OpenInTime(dir, dir, dir, TimeSpan.FromMilliseconds(100), () => { stuck.Wait(); return DatabasePlace.Open(dir, dir, dir); });
        stuck.Set();
        Assert.NotEqual("", opened.Problem);
        Assert.Empty(PhonoCrate.Core.Collection.Scan(dir, opened.Database).Items);
        opened.Database.Dispose();
        var good = DatabasePlace.OpenInTime(dir, dir, dir, TimeSpan.FromSeconds(30));
        good.Database.Dispose();
        Assert.Equal("", good.Problem);
    }

    [Fact]
    public void DatenbankZiehtUm()
    {
        var dir = Directory.CreateTempSubdirectory().FullName;
        var (home, other) = (Path.Combine(dir, "heim"), Path.Combine(dir, "neu", "tief"));
        string At(string folder) => Path.Combine(folder, DatabasePlace.FileName);
        var first = DatabasePlace.Open(home, home, home);
        first.Database.Dispose();
        Assert.Equal((home, "", null), (first.Folder, first.Problem, first.Leftover));
        using (var mark = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={At(home)};Pooling=False"))
        {
            mark.Open();
            using var c = mark.CreateCommand();
            c.CommandText = "CREATE TABLE marke (x)";
            c.ExecuteNonQuery();
        }

        var moved = DatabasePlace.Open(home, other, home);
        moved.Database.Dispose();
        Assert.Equal((other, "", At(home)), (moved.Folder, moved.Problem, moved.Leftover));
        using (var check = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={At(other)};Pooling=False"))
        {
            check.Open();
            using var c = check.CreateCommand();
            c.CommandText = "SELECT count(*) FROM marke";
            Assert.Equal(0L, c.ExecuteScalar());
        }
        Assert.Equal([At(other)], Directory.GetFiles(other));

        // Geht der neue Ort nicht, gilt der alte weiter.
        var file = Path.Combine(dir, "datei");
        File.WriteAllText(file, "");
        var stays = DatabasePlace.Open(home, Path.Combine(file, "x"), other);
        stays.Database.Dispose();
        Assert.Equal((other, null), (stays.Folder, stays.Leftover));
        Assert.NotEqual("", stays.Problem);

        // Geht auch der bisherige nicht, bleibt der Arbeitsspeicher.
        var none = DatabasePlace.Open(home, Path.Combine(file, "x"), Path.Combine(file, "x"));
        Assert.NotEqual("", none.Problem);
        Assert.Empty(Collection.Scan(dir, none.Database).Items);
        none.Database.Dispose();
    }

    /// <summary>Eine gesperrte Datenbank ist nicht beschädigt. Sie bleibt liegen, und das Programm kommt trotzdem weiter.</summary>
    [Fact]
    public void GesperrteDatenbankHältNichtAuf()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory().FullName, "sammlung.db");
        new CollectionDatabase(file).Dispose();
        using var other = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False");
        other.Open();
        using var c = other.CreateCommand();
        c.CommandText = "BEGIN EXCLUSIVE";
        c.ExecuteNonQuery();
        using var db = new CollectionDatabase(file);
        Assert.NotEqual("", db.Problem);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(file)!, "*.defekt"));
    }
}
