using System.Diagnostics;
using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class AreaTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-bereiche").FullName;
    private string Old => Path.Combine(_dir, "alt");
    private string New => Path.Combine(_dir, "neu");

    private static string Run(string program, params string[] arguments)
    {
        using var p = Process.Start(new ProcessStartInfo(program, arguments) { RedirectStandardError = true, RedirectStandardOutput = true })!;
        var text = p.StandardOutput.ReadToEnd();
        Assert.Equal("", p.StandardError.ReadToEnd());
        p.WaitForExit();
        return text;
    }

    private string Sound(string path, params string[] tags)
    {
        path = Path.Combine(Old, path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Run("ffmpeg", ["-v", "error", "-y", "-f", "lavfi", "-i", "sine=duration=6", .. tags.SelectMany(t => new[] { "-metadata", t }), "-b:a", "64k", path]);
        return path;
    }

    private Settings Separate(params Area[] areas) => new() { TargetFolder = New, AreaPlaces = areas.ToDictionary(a => a, _ => new AreaPlace { Separate = true }) };

    private async Task<(ImportPlan Plan, Collection Collection)> Import(Settings s, Area? all = null)
    {
        var importer = new Importer(new OnlineData(OnlineData.CreateClient(new Demo.Handler()), () => s), s) { AllArea = all };
        var plan = await importer.ScanAsync([Old], Collection.Scan(New), false);
        await importer.CopyAsync(plan, _ => { });
        return (plan, Collection.Scan(New));
    }

    [Theory]
    [InlineData("Klassik", Area.Classical), InlineData("Classical", Area.Classical), InlineData("Música clásica", Area.Classical), InlineData("Barock", Area.Classical), InlineData("Κλασική μουσική", Area.Classical), InlineData("Klasik", Area.Classical)]
    [InlineData("Classic Rock", Area.Music), InlineData("Rock Opera", Area.Music), InlineData("Baroque Pop", Area.Music), InlineData("Neoclassical Metal", Area.Music), InlineData("Rock", Area.Music), InlineData("", Area.Music)]
    [InlineData("Soundtrack", Area.Soundtrack), InlineData("OST", Area.Soundtrack), InlineData("Filmmusik", Area.Soundtrack), InlineData("サウンドトラック", Area.Soundtrack), InlineData("Lost Wave", Area.Music)]
    [InlineData("Hörbuch", Area.Audiobook), InlineData("Audiobook", Area.Audiobook), InlineData("Books & Spoken", Area.Audiobook), InlineData("Аудіокнига", Area.Audiobook)]
    public void GenreVerrätDenBereich(string genre, Area area) => Assert.Equal(area, Areas.OfGenre(genre));

    [Fact]
    public void JederBereichHatAufWunschEigeneOrdner()
    {
        var album = new AlbumInfo { Artist = "Wiener Philharmoniker", Composer = "Mozart", Title = "Requiem", Year = "1990", Genre = "Klassik", Tracks = [new() { Number = 1, Title = "Introitus", Artist = "Wiener Philharmoniker" }] };
        string PathOf(Settings s) => NameTemplate.BuildPath(s, album, album.Tracks[0], "FLAC").Replace(Path.DirectorySeparatorChar, '/');
        Assert.Equal("Wiener Philharmoniker/Requiem (1990)/01 - Introitus", PathOf(new()));
        Assert.Equal("Wiener Philharmoniker/Requiem (1990)/01 - Introitus", PathOf(Separate(Area.Audiobook)));
        var s = Separate(Area.Classical);
        Assert.Equal("Klassik/Mozart/Requiem/01 - Introitus", PathOf(s));
        s.AreaPlaces[Area.Classical].FolderPattern = "K/{album}";
        Assert.Equal("K/Requiem/01 - Introitus", PathOf(s.Clone()));
        // Von Hand als gewöhnliche Musik eingeordnet.
        album.OwnArea = Area.Music;
        Assert.Equal("Wiener Philharmoniker/Requiem (1990)/01 - Introitus", PathOf(s));
    }

    [Fact]
    public async Task HörbuchAlsM4bBehältKapitelUndLandetImEigenenOrdner()
    {
        var plain = Sound("Bücher/x.m4a");
        var chapters = Path.Combine(_dir, "kapitel.txt");
        File.WriteAllText(chapters, ";FFMETADATA1\ntitle=Der lange Weg\nartist=Anna Muster\n[CHAPTER]\nTIMEBASE=1/1000\nSTART=0\nEND=3000\ntitle=Eins\n[CHAPTER]\nTIMEBASE=1/1000\nSTART=3000\nEND=6000\ntitle=Zwei\n");
        Run("ffmpeg", "-v", "error", "-i", plain, "-i", chapters, "-map_metadata", "1", "-c", "copy", "-f", "ipod", "-movflags", "+faststart", Path.Combine(Old, "Bücher/weg.m4b"));
        File.Delete(plain);
        File.Copy(Path.Combine(Old, "Bücher/weg.m4b"), Path.Combine(Old, "Bücher/zweites.m4b"));
        using (var f = TagLib.File.Create(Path.Combine(Old, "Bücher/zweites.m4b"), "taglib/m4b", TagLib.ReadStyle.None)) { f.Tag.Title = "Das andere Buch"; f.Save(); }

        // Auch wer M4A zu MP3 umwandeln lässt, behält das Hörbuch mit seinen Kapiteln.
        var s = Separate(Area.Audiobook);
        s.LossyImport = LossyImport.Mp3;
        var (plan, c) = await Import(s);
        Assert.Empty(plan.OtherFormats);
        Assert.Equal(2, c.Items.Count);
        Assert.All(c.Items, i => Assert.True(i.Album.IsAudiobook && !i.IsWeak && !i.Incomplete));
        var file = Path.Combine(New, "Hörbücher", "Anna Muster", "Der lange Weg", "01 - Der lange Weg.m4b");
        Assert.True(File.Exists(file));
        Assert.Equal(["Eins", "Zwei"], Run("ffprobe", "-v", "error", "-show_entries", "chapter_tags=title", "-of", "csv=p=0", file).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
        Assert.Equal(SourceCleanup.AudioHash(Path.Combine(Old, "Bücher/weg.m4b")), SourceCleanup.AudioHash(file));
        Run("ffmpeg", "-v", "error", "-i", file, "-f", "null", "-");
    }

    [Fact]
    public async Task UnbeschrifteteHörbuchdateienKommenInDerReihenfolgeDerNamen()
    {
        foreach (var n in new[] { 1, 2, 10 }) Sound($"Der Roman/Teil {n}.mp3", "artist=Bea Beispiel");
        var (_, c) = await Import(Separate(Area.Audiobook), Area.Audiobook);
        var album = Assert.Single(c.Items).Album;
        Assert.Equal(("Bea Beispiel", "Der Roman", Area.Audiobook), (album.Artist, album.Title, album.Area));
        Assert.Equal(["Teil 1", "Teil 2", "Teil 10"], album.Tracks.Select(t => t.Title));
    }

    [Theory]
    [InlineData(".mp3"), InlineData(".flac"), InlineData(".m4a"), InlineData(".ogg")]
    public async Task BereichStehtInDerDateiOhneDasGenreZuÄndern(string extension)
    {
        foreach (var n in new[] { 1, 2 }) Sound($"A/{n}{extension}", $"title=Lied {n}", $"track={n}", "artist=Orchester", "album=Werk", "genre=Romantik", $"composer=Komponist {n}");
        var s = Separate(Area.Classical);
        var (_, c) = await Import(s);
        var item = Assert.Single(c.Items);
        Assert.Equal(Area.Music, item.Album.Area);
        Assert.Contains("Orchester", item.Folder);

        // Von Hand eingeordnet: Das Album zieht um, das Genre und die Komponisten der Titel bleiben.
        var moved = Retagger.Run(item.RecordPath, new TagEdit { Area = Area.Classical }.Apply(item.Album, new Dictionary<int, (string, string)>()), null, s);
        Assert.Equal(Path.Combine(New, "Klassik", "Komponist 1", "Werk"), moved);
        var file = Directory.GetFiles(moved, "02*" + extension).Single();
        using (var f = TagLib.File.Create(file)) Assert.Equal(("Romantik", "Komponist 2", (Area?)Area.Classical), (f.Tag.FirstGenre, f.Tag.FirstComposer, Tagger.ReadArea(f)));

        // Ein neuer Komponist gilt für alle Titel, und der festgelegte Bereich verschwindet wieder.
        var record = Path.Combine(moved, "cd-info.json");
        var album = new TagEdit { Composer = "Brahms" }.Apply(AlbumRecord.Load(record).Album, new Dictionary<int, (string, string)>());
        album.OwnArea = null;
        moved = Retagger.Run(record, album, null, s);
        using (var f = TagLib.File.Create(Directory.GetFiles(moved, "02*" + extension).Single())) Assert.Equal(("Brahms", (Area?)null), (f.Tag.FirstComposer, Tagger.ReadArea(f)));
    }

    [Fact]
    public async Task BereichÜberlebtOhneBegleitdatei()
    {
        foreach (var n in new[] { 1, 2 }) Sound($"A/{n}.flac", $"title=Lied {n}", $"track={n}", "artist=Orchester", "album=Werk", "genre=Romantik");
        await Import(new Settings { TargetFolder = New }, Area.Soundtrack);
        Directory.Delete(Old, true);
        Directory.Move(New, Old);
        foreach (var f in Directory.GetFiles(Old, "*.json", SearchOption.AllDirectories)) File.Delete(f);
        var (_, c) = await Import(new Settings { TargetFolder = New });
        Assert.Equal((Area.Soundtrack, "Romantik"), (Assert.Single(c.Items).Album.Area, c.Items[0].Album.Genre));
    }

    [Fact]
    public void MusicBrainzKenntFilmmusikUndKomponisten()
    {
        AlbumInfo Parse(string artist, string kind, string genre = "") => OnlineData.ParseMusicBrainz(System.Text.Encoding.UTF8.GetBytes($$"""
            {"releases":[{"id":"1","title":"T","artist-credit":[{"name":"{{artist}}","joinphrase":""}],"release-group":{"id":"2","secondary-types":[{{(kind == "" ? "" : $"\"{kind}\"")}}]},"genres":[{{(genre == "" ? "" : $"{{\"name\":\"{genre}\",\"count\":1}}")}}],
             "media":[{"format":"CD","discs":[{"id":"{{Demo.Toc.MusicBrainzId}}"}],"tracks":[]}]}]}
            """), Demo.Toc, "DE").Single();
        Assert.Equal(Area.Soundtrack, Parse("Hans", "Soundtrack", "classical").Area);
        Assert.Equal(Area.Audiobook, Parse("Hans", "Audio drama").Area);
        Assert.Equal((Area.Music, null), (Parse("Hans", "Live", "rock").Area, Parse("Hans; Franz", "", "rock").Composer));
        var classic = Parse("Mozart; Wiener Philharmoniker", "");
        Assert.Equal((Area.Classical, "Mozart"), (classic.Area, classic.Composer));
    }
}
