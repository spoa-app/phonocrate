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

    private Settings Separate(params Area[] areas) => new() { TargetFolder = New, AreaList = [.. areas.Select(a => new AreaSettings { Id = a.Id, Separate = true })] };

    private async Task<(ImportPlan Plan, Collection Collection)> Import(Settings s, Area? all = null)
    {
        var importer = new Importer(new OnlineData(OnlineData.CreateClient(new Demo.Handler()), () => s), s) { AllArea = all };
        var plan = await importer.ScanAsync([Old], Collection.Scan(New), false);
        await importer.CopyAsync(plan, _ => { });
        return (plan, Collection.Scan(New));
    }

    [Theory]
    [InlineData("Klassik", "Classical"), InlineData("Classical", "Classical"), InlineData("Música clásica", "Classical"), InlineData("Barock", "Classical"), InlineData("Κλασική μουσική", "Classical"), InlineData("Klasik", "Classical")]
    [InlineData("Classic Rock", "Music"), InlineData("Rock Opera", "Music"), InlineData("Baroque Pop", "Music"), InlineData("Neoclassical Metal", "Music"), InlineData("Rock", "Music"), InlineData("", "Music")]
    [InlineData("Soundtrack", "Soundtrack"), InlineData("OST", "Soundtrack"), InlineData("Filmmusik", "Soundtrack"), InlineData("サウンドトラック", "Soundtrack"), InlineData("Lost Wave", "Music")]
    [InlineData("Hörbuch", "Audiobook"), InlineData("Audiobook", "Audiobook"), InlineData("Books & Spoken", "Audiobook"), InlineData("Аудіокнига", "Audiobook")]
    public void GenreVerrätDenBereich(string genre, string area) => Assert.Equal(area, Areas.OfGenre(genre).Id);

    [Theory]
    [InlineData("Nature Sounds", "Nature"), InlineData("Naturgeräusche", "Nature"), InlineData("Nature", "Nature"), InlineData("Sound Effects", "Effects"), InlineData("Geräusche", "Effects"), InlineData("Good Natured Pop", "Music")]
    public void GeräuscheHabenEigeneBereiche(string genre, string area) => Assert.Equal(area, Areas.OfGenre(genre).Id);

    [Fact]
    public void EigeneBereicheMitStichwörtern()
    {
        var set = new AreaSet([new() { Id = "Kinder", Name = "Kinderlieder", Keywords = "Kinder, Meer" }, new() { Id = "Effects", Keywords = "Star Trek" }, new() { Id = "Classical", Hidden = true }]);
        Assert.Equal(["Music", "Kinder", "Effects", "Soundtrack", "Audiobook", "Nature"], set.All.Select(a => a.Id));
        Assert.Equal("Kinderlieder", set.NameOf(new("Kinder")));
        string Of(string genre, string title, Area? own = null) => set.Of(new AlbumInfo { Genre = genre, Title = title, OwnArea = own }).Id;
        Assert.Equal("Kinder", Of("Kinder", "Lieder"));
        Assert.Equal("Effects", Of("", "Star Trek: Sounds of the Enterprise"));
        // Ein bekanntes Genre geht vor dem Titel, von Hand Gesetztes vor allem.
        Assert.Equal("Soundtrack", Of("Soundtrack", "Star Trek"));
        Assert.Equal("Music", Of("Kinder", "Star Trek", Area.Music));
        Assert.Equal(("Kinder", "Music"), (Of("Pop", "Am Meer"), Of("Pop", "Meerschaum")));
        // Abgeschaltete und entfernte Bereiche geben ihre Alben zurück.
        Assert.Equal(("Music", "Music"), (Of("Klassik", "Requiem"), Of("Rock", "Lieder", new Area("Weg"))));
        Assert.Equal("Nature", Of("", "Naturgeräusche: Regen im Wald"));
    }

    [Fact]
    public void AlbenEinesEntferntenBereichsKommenInDenGewählten()
    {
        var album = new AlbumInfo { Genre = "Pop", Title = "Lieder", OwnArea = new("Alt") };
        var moved = new Dictionary<string, string> { ["Alt"] = "Mitte", ["Mitte"] = "Nature" };
        Assert.Equal(Area.Nature, new AreaSet([], moved).Of(album));
        Assert.Equal("Alt", new AreaSet([new() { Id = "Alt" }], moved).Of(album).Id);
        Assert.Equal(Area.Music, new AreaSet([], new Dictionary<string, string> { ["Alt"] = "Mitte", ["Mitte"] = "Alt" }).Of(album));
    }

    [Fact]
    public void AlteEinstellungenBehaltenIhreOrdner()
    {
        var path = Path.Combine(_dir, "alt.json");
        File.WriteAllText(path, """{ "Version": 3, "AreaPlaces": { "Classical": { "Separate": true, "FolderPattern": "K/{album}", "FilePattern": "" } } }""");
        var s = Settings.Load(path);
        var classical = s.AreaList.Single(a => a.Id == "Classical");
        Assert.Equal((true, "K/{album}", 5), (classical.Separate, classical.FolderPattern, s.AreaList.Count));
        s.Save(path);
        Assert.DoesNotContain("AreaPlaces", File.ReadAllText(path));
        Assert.Equal("K/{album}", Settings.Load(path).AreaList.Single(a => a.Id == "Classical").FolderPattern);
    }

    [Fact]
    public void EigeneBereicheStehenInAlbumUndDateinamen()
    {
        var s = new Settings { AreaList = [new() { Id = "Kinder", Name = "Für {Kinder}", Separate = true }] };
        var album = new AlbumInfo { Artist = "A", Title = "B", OwnArea = new("Kinder"), Tracks = [new() { Number = 1, Title = "C", Artist = "A" }] };
        Assert.Equal("Für (Kinder)/A/B/01 - C", NameTemplate.BuildPath(s, album, album.Tracks[0], "FLAC").Replace(Path.DirectorySeparatorChar, '/'));
        var json = System.Text.Json.JsonSerializer.Serialize(album);
        Assert.Contains("\"OwnArea\":\"Kinder\"", json);
        Assert.Equal(new Area("Kinder"), System.Text.Json.JsonSerializer.Deserialize<AlbumInfo>(json)!.OwnArea);
    }

    [Fact]
    public void JederBereichHatAufWunschEigeneOrdner()
    {
        var album = new AlbumInfo { Artist = "Wiener Philharmoniker", Composer = "Mozart", Title = "Requiem", Year = "1990", Genre = "Klassik", Tracks = [new() { Number = 1, Title = "Introitus", Artist = "Wiener Philharmoniker" }] };
        string PathOf(Settings s) => NameTemplate.BuildPath(s, album, album.Tracks[0], "FLAC").Replace(Path.DirectorySeparatorChar, '/');
        Assert.Equal("Wiener Philharmoniker/Requiem (1990)/01 - Introitus", PathOf(new()));
        Assert.Equal("Wiener Philharmoniker/Requiem (1990)/01 - Introitus", PathOf(Separate(Area.Audiobook)));
        var s = Separate(Area.Classical);
        Assert.Equal("Klassik/Mozart/Requiem/01 - Introitus", PathOf(s));
        s.AreaList[0].FolderPattern = "K/{album}";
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

        // Mehrere Genres stehen in jedem Format in der Datei und kommen vollständig zurück.
        var more = Assert.Single(Collection.Scan(New).Items);
        moved = Retagger.Run(more.RecordPath, new TagEdit { Genre = "Klassik; Romantik" }.Apply(more.Album, new Dictionary<int, (string, string)>()), null, s);
        file = Directory.GetFiles(moved, "02*" + extension).Single();
        using (var f = TagLib.File.Create(file)) Assert.Equal(["Klassik", "Romantik"], f.Tag.Genres.Select(g => g.Trim()));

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
        await Import(new Settings { TargetFolder = New, AreaList = [new() { Id = "Soundtrack", FillGenre = false }] }, Area.Soundtrack);
        Directory.Delete(Old, true);
        Directory.Move(New, Old);
        foreach (var f in Directory.GetFiles(Old, "*.json", SearchOption.AllDirectories)) File.Delete(f);
        var (_, c) = await Import(new Settings { TargetFolder = New });
        Assert.Equal((Area.Soundtrack, "Romantik"), (Assert.Single(c.Items).Album.Area, c.Items[0].Album.Genre));
    }

    [Theory]
    [InlineData("Thomas Mann gelesen von Gert Westphal", "Thomas Mann", "Gert Westphal")]
    [InlineData("Thomas Mann, gelesen von: Gert Westphal", "Thomas Mann", "Gert Westphal")]
    [InlineData("Jules Verne (read by A. Reader)", "Jules Verne", "A. Reader")]
    [InlineData("Jules Verne lu par X & Y", "Jules Verne", "X & Y")]
    [InlineData("Die Gelesenen von Rom", "Die Gelesenen von Rom", null)]
    [InlineData("Gelesen von Hans", "Gelesen von Hans", null)]
    public void TrenntAutorUndSprecher(string artist, string author, string? reader) => Assert.Equal((author, reader), Narrator.Split(artist));

    [Fact]
    public void SprecherGibtEsNurBeiHörbüchern()
    {
        AlbumInfo Book(Area area) => new() { Artist = "Mann read by Frau", Title = "T", OwnArea = area, Tracks = [new() { Number = 1, Title = "a", Artist = "Mann read by Frau" }, new() { Number = 2, Title = "b", Artist = "Mann" }] };
        var (book, song) = (Book(Area.Audiobook), Book(Area.Music));
        Narrator.Take(book); Narrator.Take(song);
        Assert.Equal(("Mann", "Frau", "Mann", false), (book.Artist, book.Narrator, book.Tracks[0].Artist, book.IsCompilation));
        Assert.Equal(("Mann read by Frau", null), (song.Artist, song.Narrator));
    }

    [Theory]
    [InlineData(".mp3"), InlineData(".flac"), InlineData(".m4a"), InlineData(".ogg")]
    public async Task SprecherStehtInDerDateiUndKommtZurück(string extension)
    {
        foreach (var n in new[] { 1, 2 }) Sound($"A/{n}{extension}", $"title=Kapitel {n}", $"track={n}", "artist=Autor", "album=Buch", "genre=Hörbuch");
        var s = new Settings { TargetFolder = New };
        var (_, c) = await Import(s);
        var item = Assert.Single(c.Items);
        (string?, string?, string?, string?) Tags(string folder) { using var f = TagLib.File.Create(Directory.GetFiles(folder, "02*" + extension).Single()); return (f.Tag.FirstPerformer, f.Tag.FirstAlbumArtist, f.Tag.FirstComposer, Tagger.ReadText(f, Narrator.TagName)); }
        string Change(string path, TagEdit edit) => Path.Combine(Retagger.Run(path, edit.Apply(AlbumRecord.Load(path).Album, new Dictionary<int, (string, string)>()), null, s), "cd-info.json");
        var before = new EditUndo(item.RecordPath, false, s);
        var path = Change(item.RecordPath, new TagEdit { Narrator = "Eva Eins, Zoe Zwei" });
        before.Done([path]);
        // Der Autor bleibt. Im Feld für den Komponisten suchen viele Hörbuchprogramme den Sprecher.
        Assert.Equal(("Autor", "Autor", "Eva Eins, Zoe Zwei", "Eva Eins, Zoe Zwei"), Tags(Path.GetDirectoryName(path)!));
        Assert.Single(Collection.Scan(New).FindAlbums(new("zoe", null, null)));
        // Beim Übernehmen wird daraus wieder der Sprecher und kein Komponist.
        var other = new Settings { TargetFolder = Path.Combine(New, "..", "zweite") };
        var plan = await new Importer(new OnlineData(new HttpClient(), () => other), other).ScanAsync([Path.GetDirectoryName(path)!], Collection.Scan(other.TargetFolder), false);
        Assert.Equal(("Eva Eins, Zoe Zwei", null), (Assert.Single(plan.Albums).Album.Narrator, plan.Albums[0].Album.Composer));
        path = Change(path, new TagEdit { Narrator = "Nur Eine" });
        Assert.Equal(("Autor", "Autor", "Nur Eine", "Nur Eine"), Tags(Path.GetDirectoryName(path)!));
        path = Change(path, new TagEdit { Narrator = "" });
        Assert.Equal(("Autor", "Autor", null, null), Tags(Path.GetDirectoryName(path)!));
        // Ein echter Komponist, etwa der Musik im Hörspiel, bleibt stehen.
        path = Change(path, new TagEdit { Composer = "Carl Komponist" });
        path = Change(path, new TagEdit { Narrator = "Eva Eins" });
        Assert.Equal(("Autor", "Autor", "Carl Komponist", "Eva Eins"), Tags(Path.GetDirectoryName(path)!));
    }

    [Fact]
    public void SprecherAlsPlatzhalter()
    {
        var album = new AlbumInfo { Artist = "A", Title = "B", Narrator = "Eva", Tracks = [new() { Number = 1, Title = "C" }] };
        var s = new Settings { FolderPattern = "{albumkuenstler}/{album} ({sprecher})" };
        Assert.Empty(NameTemplate.UnknownPlaceholders(s.FolderPattern));
        Assert.StartsWith(Path.Combine("A", "B (Eva)"), NameTemplate.BuildPath(s, album, album.Tracks[0], "MP3"));
        album.Narrator = null;
        Assert.StartsWith(Path.Combine("A", "B") + Path.DirectorySeparatorChar, NameTemplate.BuildPath(s, album, album.Tracks[0], "MP3"));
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
        // Steht der Bereich durch die Quelle fest, muss das Genre dazu passen.
        Assert.Equal("Filmmusik; Classical", Parse("Hans", "Soundtrack", "classical").Genre);
        Assert.Equal("Filmmusik; Ambient", Parse("Hans", "Soundtrack", "ambient").Genre);
        Assert.Equal("Hörbuch", Parse("Hans", "Audiobook").Genre);
        Assert.Equal("Rock", Parse("Hans", "Live", "rock").Genre);
        var silent = new AlbumInfo { Artist = "Hans", Title = "T", Genre = "Classical", OwnArea = Area.Soundtrack };
        new AreaSet([new() { Id = "Soundtrack", FillGenre = false }]).Agree(silent);
        Assert.Equal("Classical", silent.Genre);
        var classic = Parse("Mozart; Wiener Philharmoniker", "");
        Assert.Equal((Area.Classical, "Mozart"), (classic.Area, classic.Composer));
    }

    [Theory]
    [InlineData("misc", "Music", "Audiobook", "Hörbuch")]
    [InlineData("", "Music", "Audiobook", "Hörbuch")]
    [InlineData("Krimi", "Music", "Audiobook", "Hörbuch; Krimi")]
    [InlineData("audiobook; Krimi; Other", "Music", "Audiobook", "Hörbuch; Krimi")]
    [InlineData("Classical; Barock", "Music", "Classical", "Klassik; Barock")]
    [InlineData("Hörbuch; Krimi", "Audiobook", "Soundtrack", "Filmmusik; Krimi")]
    [InlineData("Hörbuch; Krimi", "Audiobook", "Music", "Krimi")]
    [InlineData("misc", "Audiobook", "Music", "misc")]
    [InlineData("Folk, World, & Country", "Music", "Nature", "Naturgeräusche; Folk, World, & Country")]
    [InlineData("Audiobook", "Audiobook", "Audiobook", "Audiobook")]
    [InlineData("Yoga", "Music", "Entspannung", "Entspannung; Wellness; Yoga")]
    [InlineData("misc", "Music", "Effects", "misc")]
    public void BereichBringtSeinGenreMit(string genre, string from, string to, string expected)
    {
        var set = new AreaSet([new() { Id = "Entspannung", Name = "Ruhe", Genre = "Entspannung;Wellness" }, new() { Id = "Effects", FillGenre = false }]);
        Assert.Equal(expected, set.GenreFor(genre, new(from), new(to)));
    }

    [Fact]
    public void AusprobierenDerBereicheVerliertNichts()
    {
        // Fehlt einem Album von früher das Genre seines Bereichs, kommt es dazu, wenn der Bereich noch einmal gewählt wird.
        var wrong = new AreaGenre();
        Assert.Equal("Classical", wrong.Choose("Classical", Area.Soundtrack, Area.Music));
        Assert.Equal("Filmmusik; Classical", wrong.Choose("Classical", Area.Music, Area.Soundtrack));
        var choice = new AreaGenre();
        Assert.Equal("Hörbuch", choice.Choose("misc", Area.Music, Area.Audiobook));
        Assert.Equal("Klassik", choice.Choose("Hörbuch", Area.Audiobook, Area.Classical));
        Assert.Equal("misc", choice.Choose("Klassik", Area.Classical, Area.Music));
        Assert.Equal("Hörbuch", choice.Choose("misc", Area.Music, Area.Audiobook));
        // Von Hand ergänzt: Das bleibt.
        Assert.Equal("Filmmusik; Krimi", choice.Choose("Hörbuch; Krimi", Area.Audiobook, Area.Soundtrack));
    }

    [Fact]
    public void MehrereGenresVerratenDenBereich()
    {
        Assert.Equal(Area.Classical, Areas.OfGenre("Klassik; Pop"));
        Assert.Equal(Area.Audiobook, Areas.OfGenre("Krimi; Hörbuch"));
        Assert.Equal(Area.Music, Areas.OfGenre("Rock; Pop"));
    }

    [Fact]
    public void JedesAlbumBekommtDasGenreDesBereichs()
    {
        var edit = new TagEdit { Area = Area.Audiobook, FillGenre = true };
        Assert.Equal("Hörbuch; Krimi", edit.Apply(new() { Genre = "Krimi" }, new Dictionary<int, (string, string)>()).Genre);
        Assert.Equal("Hörbuch", edit.Apply(new() { Genre = "Other" }, new Dictionary<int, (string, string)>()).Genre);
        edit.Genre = "Lesung";
        Assert.Equal("Lesung", edit.Apply(new() { Genre = "Krimi" }, new Dictionary<int, (string, string)>()).Genre);
    }
}
