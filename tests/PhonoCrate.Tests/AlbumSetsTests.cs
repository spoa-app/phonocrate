using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class AlbumSetsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-sets").FullName;
    private string Root => Path.Combine(_dir, "Musik");
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    /// <summary>Eine CD oder ein Teil davon, so wie sie nach dem Übernehmen alter MP3 aussieht.</summary>
    private string Disc(string folder, string title, int disc, int from, int count, int discs = 2, string year = "2002", string artist = "Aerosmith", int kbit = 128)
    {
        var path = Directory.CreateDirectory(Path.Combine(Root, folder)).FullName;
        var toc = new Toc(Enumerable.Range(0, count).Select(i => new TocTrack(from + i, 150 + i * 200 * 75 + (from + i) * 75, true)), 150 + count * 200 * 75 + 99 * 75);
        var results = Enumerable.Range(from, count).Select(n => new TrackResult(n, TrackState.Done, [Path.Combine(path, $"{disc}{n:00} Lied {n}.mp3")], "", "", 0)).ToList();
        foreach (var r in results)
        {
            using var encoder = Encoder.CreateMp3(r.Files[0], Mp3Mode.Cbr, 0, kbit);
            encoder.Write(new byte[44100 * 4]);
            encoder.Finish();
        }
        var record = AlbumRecord.Create(path, toc, new AlbumInfo { Artist = artist, Title = title, Year = year, DiscNumber = disc, DiscCount = discs, Tracks = [.. results.Select(r => new TrackInfo { Number = r.Track, Title = $"Lied {r.Track}", Artist = artist })] }, results);
        (record.Approximate, record.ImportedFrom) = (true, "D:\\Alt");
        var file = AlbumRecord.PathFor(path, toc);
        record.Save(file);
        return file;
    }

    [Fact]
    public void CDsEinesAlbumsStehenAlsEineZeile()
    {
        Disc("AC-DC/Live", "Live", 1, 1, 3, artist: "AC-DC");
        Disc("AC-DC/Live", "Live", 2, 1, 2, artist: "AC-DC");
        Disc("AC-DC/Black Ice", "Black Ice", 1, 1, 2, 1, artist: "AC-DC");
        // CD 2 zweimal in verschiedenen Ordnern: zusammen gehört nur, was im selben Ordner liegt.
        Disc("G/Gold", "Gold", 1, 1, 3);
        Disc("G/Gold", "Gold", 2, 1, 2);
        Disc("G/Gold (2)", "Gold", 2, 1, 2);
        var items = Collection.Scan(Root).Items.OrderBy(i => i.Folder).ThenByDescending(i => i.Album.DiscNumber).ToList();
        var sets = AlbumSets.Discs(items);
        Assert.Equal(items.Count, sets.Sum(s => s.Count));
        Assert.Equal([1, 2], sets.Single(s => s[0].Album.Title == "Live").Select(i => i.Album.DiscNumber));
        Assert.Equal([1, 1, 2, 2], sets.Select(s => s.Count).Order());
    }

    [Fact]
    public void TeileEinerCdSindNichtDoppeltUndWerdenEinAlbum()
    {
        var first = Disc("Aerosmith/O, Yeah!", "O, Yeah! Ultimate Aerosmith Hits", 2, 1, 14);
        var second = Disc("Aerosmith/O, Yeah!", "O, Yeah! Ultimate Aerosmith Hits", 2, 15, 3, year: "");
        Assert.NotEqual(first, second);
        var collection = Collection.Scan(Root);
        Assert.All(collection.Items, i => Assert.False(i.Duplicate));
        Assert.All(collection.Items, i => Assert.Single(i.OtherParts));
        Assert.Empty(Duplicates.Find(collection, true));

        var music = Directory.GetFiles(Path.GetDirectoryName(first)!, "*.mp3").ToDictionary(f => f, f => Convert.ToHexString(File.ReadAllBytes(f)));
        var path = AlbumSets.Join([second, first]);
        Assert.Equal(first, path);
        Assert.False(File.Exists(second));
        var whole = Assert.Single(Collection.Scan(Root).Items);
        Assert.Equal(Enumerable.Range(1, 17), whole.Record.Tracks.Select(t => t.Number));
        Assert.Equal(Enumerable.Range(1, 17), whole.Album.Tracks.Select(t => t.Number));
        Assert.Equal("2002", whole.Album.Year);
        Assert.False(whole.Incomplete);
        Assert.Empty(whole.OtherParts);
        // Längen bleiben, bis auf den jeweils letzten Titel mit dem Rest seiner CD.
        Assert.Equal(200, whole.Record.Toc.LengthOf(whole.Record.Toc.Tracks[15]).TotalSeconds, 1.1);
        Assert.All(music, m => Assert.Equal(m.Value, Convert.ToHexString(File.ReadAllBytes(m.Key))));
        // Einheitliche Tags ohne Umbenennen
        Retagger.Write(path, whole.Album, null, new Settings { TargetFolder = Root }, false);
        Assert.Equal(music.Keys.Order(), Directory.GetFiles(Path.GetDirectoryName(first)!, "*.mp3").Order());
        // Eine echte zweite Fassung überschneidet sich und bleibt doppelt.
        Disc("Aerosmith/Noch mal", "O, Yeah! Ultimate Aerosmith Hits", 2, 1, 17);
        Assert.All(Collection.Scan(Root).Items, i => Assert.True(i.DuplicateAlbum && i.OtherParts.Count == 0));
    }

    [Fact]
    public void ÜberschneidenSichTeileBleibtAllesWieEsIst()
    {
        var a = Disc("A/X", "Album X", 1, 1, 4);
        var b = Disc("A/X", "Album X", 1, 4, 3);
        Assert.All(Collection.Scan(Root).Items, i => Assert.Empty(i.OtherParts));
        Assert.Throws<IOException>(() => AlbumSets.Join([a, b]));
        Assert.True(File.Exists(a) && File.Exists(b));
    }

    [Fact]
    public void FastGleicheAlbumtitelFallenAuf()
    {
        Disc("A/1", "Oh Yeah! Ultimate Aerosmith Hits", 1, 1, 2);
        Disc("A/2", "O, Yeah! Ultimate Aerosmith Hits", 2, 1, 2);
        Disc("A/3", "Greatest Hits Vol. 1", 1, 1, 2);
        Disc("A/4", "Greatest Hits Vol. 2", 2, 1, 2);
        var items = Collection.Scan(Root).Items;
        Assert.Equal(["O, Yeah! Ultimate Aerosmith Hits", "Oh Yeah! Ultimate Aerosmith Hits"], items.Where(i => i.OtherTitles.Count > 0).Select(i => i.Album.Title).Order(StringComparer.Ordinal));
        Assert.False(AlbumSets.Close("gold", "bold"));
    }

    [Fact]
    public void MehrereCDsNachEinstellungBenennen()
    {
        for (var n = 1; n <= 3; n++) Disc($"Box/{n}", "Box", n, 1, 2 + n, 3);
        List<string> Files() => [.. Directory.GetFiles(Root, "*.mp3", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Root, f).Replace('\\', '/')).Order(StringComparer.Ordinal)];
        void Apply(Settings s)
        {
            var changes = AlbumSets.Numbered(AlbumSets.Discs(Collection.Scan(Root).Items).Single(), s);
            Assert.Equal(3, changes.Count);
            foreach (var (item, album) in changes) Retagger.Write(item.RecordPath, album, null, s);
            Assert.Empty(AlbumSets.Numbered(AlbumSets.Discs(Collection.Scan(Root).Items).Single(), s));
        }
        var one = new Settings { TargetFolder = Root };
        var each = new Settings { TargetFolder = Root, DiscFolders = true };
        // Die Dateien heißen schon 101, liegen aber in drei Ordnern.
        Apply(one);
        Assert.Equal(["101", "102", "103", "201", "202", "203", "204", "301", "302", "303", "304", "305"], Files().Select(f => f.Split('/')[^1][..3]));
        Assert.Single(Files().Select(Path.GetDirectoryName).Distinct());
        Apply(each);
        Assert.Equal(["Aerosmith/Box (2002)/CD 1", "Aerosmith/Box (2002)/CD 2", "Aerosmith/Box (2002)/CD 3"], Files().Select(f => Path.GetDirectoryName(f)!.Replace('\\', '/')).Distinct());
        Assert.All(Files(), f => Assert.StartsWith("0", Path.GetFileName(f)));
        Apply(one);
        Assert.Single(Files().Select(Path.GetDirectoryName).Distinct());
        Assert.Equal(12, Files().Count);
        // Wer sein Muster selbst gestaltet, bekommt keinen Vorschlag, der nichts ändert.
        Assert.Empty(AlbumSets.Numbered(AlbumSets.Discs(Collection.Scan(Root).Items).Single(), new Settings { TargetFolder = Root, FilePattern = "{titel}" }));
        // Einzelne CDs und „Immer 101“ bleiben ohne Unterordner.
        var album = new AlbumInfo { Artist = "A", Title = "B", Tracks = [new() { Number = 1, Title = "C" }] };
        Assert.Equal("A/B/01 - C", NameTemplate.BuildPath(each, album, album.Tracks[0], "FLAC").Replace('\\', '/'));
        (album.DiscNumber, album.DiscCount) = (2, 2);
        Assert.Equal("A/B/CD 2/01 - C", NameTemplate.BuildPath(each, album, album.Tracks[0], "FLAC").Replace('\\', '/'));
        album.Numbering = Numbering.WithDisc;
        Assert.Equal("A/B/201 - C", NameTemplate.BuildPath(each, album, album.Tracks[0], "FLAC").Replace('\\', '/'));
    }

    private Dictionary<string, string> Everything() => Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(_dir, f), f => Convert.ToHexString(File.ReadAllBytes(f)) + File.GetLastWriteTimeUtc(f).Ticks * (f.EndsWith("mp3") ? 1 : 0));

    [Fact]
    public void UnterbrochenesUmbenennenWirdZurueckgenommen()
    {
        var log = Path.Combine(_dir, "umbenennen.json");
        var journal = new RenameJournal(log);
        foreach (var n in new[] { 1, 2 }) Disc("Aerosmith/Box (2002)", "Box", n, 1, 2 + n);
        var home = Path.Combine(Root, "Aerosmith/Box (2002)");
        File.WriteAllText(Path.Combine(home, "cover.jpg"), "Bild");
        File.WriteAllText(Path.Combine(home, "Box.m3u8"), "101 Lied 1.mp3\n");
        var each = new Settings { TargetFolder = Root, DiscFolders = true };
        var before = Everything();
        List<(CollectionItem Item, AlbumInfo Album)> Changes() => AlbumSets.Numbered(AlbumSets.Discs(Collection.Scan(Root).Items).Single(), each);
        var (item, album) = Changes()[0];
        var moves = Retagger.Plan(item.RecordPath, item.Record, album, each);

        // Nach jeder einzelnen Datei kann der Strom ausfallen.
        for (var done = 0; done <= moves.Count; done++)
        {
            journal.Begin(item.RecordPath, moves);
            foreach (var m in moves.Take(done)) { Directory.CreateDirectory(Path.GetDirectoryName(m.To)!); File.Move(m.From, m.To); }
            if (done == moves.Count) { File.Delete(item.RecordPath); File.Move(Path.Combine(home, "cover.jpg"), Path.Combine(Path.GetDirectoryName(moves[0].To)!, "cover.jpg")); }
            // Solange die Platte fehlt, bleibt alles vorgemerkt.
            Directory.Move(Root, Root + "-weg");
            Assert.Null(journal.Restore());
            Assert.True(File.Exists(log));
            Directory.Move(Root + "-weg", Root);
            Assert.Equal(item.RecordPath, journal.Restore());
            Assert.Equal(before, Everything());
        }

        // Ein Fehler mittendrin nimmt das Album gleich zurück.
        Directory.CreateDirectory(moves[2].To);
        Assert.ThrowsAny<IOException>(() => Retagger.Write(item.RecordPath, album, null, each, true, journal, true));
        Directory.Delete(moves[2].To);
        Directory.Delete(Path.GetDirectoryName(moves[2].To)!);
        Assert.Equal(before, Everything());

        // Und ohne Störung bleibt die Musik Byte für Byte gleich, auch die Zeit der Dateien. Beide CDs haben danach das Cover.
        foreach (var (i, a) in Changes()) Retagger.Write(i.RecordPath, a, null, each, true, journal, true);
        Assert.False(File.Exists(log));
        Assert.Null(journal.Restore());
        var after = Everything();
        Assert.Equal(before.Where(f => f.Key.EndsWith("mp3")).Select(f => f.Value).Order(), after.Where(f => f.Key.EndsWith("mp3")).Select(f => f.Value).Order());
        Assert.Equal(2, after.Keys.Count(f => f.EndsWith("cover.jpg")));
        Assert.Empty(Changes());

        // War schon alles fertig und nur das Protokoll übrig, wird nichts zurückgedreht.
        journal.Begin(Collection.Scan(Root).Items[0].RecordPath, moves);
        Assert.Null(journal.Restore());
        Assert.Equal(after, Everything());

        // Verschwindet die Musik, bleiben die Angaben zu ihr erhalten.
        var gone = Collection.Scan(Root).Items[0];
        var text = File.ReadAllText(gone.RecordPath);
        File.Delete(Directory.GetFiles(gone.Folder, "*.mp3")[0]);
        Assert.Throws<IOException>(() => Retagger.Write(gone.RecordPath, gone.Album, null, new Settings { TargetFolder = Root }, true, journal, true));
        Assert.Equal(text, File.ReadAllText(gone.RecordPath));
    }

    [Fact]
    public void BesteFassungJeTitel()
    {
        static FolderTrack Song(string title, int kbit) => new(1, title, 200, new("MP3", false, kbit, 44100, 0, 2, false), true);
        static (int, BestReason)? Best(params FolderTrack?[] copies) => new TrackRowCompare(copies).Best;
        Assert.Equal((1, BestReason.Quality), Best(Song("A", 128), Song("A", 256)));
        Assert.Null(Best(Song("A", 192), Song("B", 200)));
        Assert.Equal((0, BestReason.Only), Best(Song("A", 128), null));
        Assert.Equal((1, BestReason.Name), Best(Song("Track 03", 192), Song("Cryin'", 192)));
        Assert.Null(Best(Song("99 Luftballons", 192), Song("99 Luftballons", 192)));
    }

    /// <summary>Nach dem Zurücknehmen liegt alles wieder wie vorher, auch Umzug, Listen und Bilder.</summary>
    [Fact]
    public void ÄnderungZurücknehmen()
    {
        foreach (var n in new[] { 1, 2 }) Disc("AC-DC/Box (2002)", "Box", n, 1, 2 + n);
        var home = Path.Combine(Root, "AC-DC/Box (2002)");
        File.WriteAllText(Path.Combine(home, "cover.png"), "altes Bild");
        File.WriteAllText(Path.Combine(home, "Box.m3u8"), "101 Lied 1.mp3\n");
        foreach (var f in Directory.GetFiles(home, "*.mp3"))
            using (var file = TagLib.File.Create(f))
            {
                (file.Tag.Performers, file.Tag.Genres, file.Tag.Composers, file.Tag.Year, file.Tag.Comment) = (["AC/DC"], ["Rock; Hard Rock"], ["Young"], 1999, "bleibt");
                file.Save();
            }
        Dictionary<string, string> State() => Directory.GetFiles(Root, "*", SearchOption.AllDirectories).ToDictionary(f => Path.GetRelativePath(Root, f), f =>
        {
            if (!f.EndsWith(".mp3")) return f.EndsWith(".json") ? AlbumRecord.Load(f).ToJson() : File.ReadAllText(f);
            using var t = TagLib.File.Create(f);
            return string.Join("|", t.Tag.Title, t.Tag.JoinedPerformers, t.Tag.JoinedAlbumArtists, t.Tag.Album, t.Tag.JoinedGenres, t.Tag.JoinedComposers, t.Tag.Year, t.Tag.Track, t.Tag.Disc, t.Tag.Comment, t.Tag.Pictures.Length, t.Tag.MusicBrainzReleaseId);
        });
        var settings = new Settings { TargetFolder = Root };
        var journal = new RenameJournal(Path.Combine(_dir, "umbenennen.json"));
        var before = State();
        var cover = new Cover([0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3], "image/jpeg", ".jpg", "");
        List<EditUndo> Edit(string artist, Cover? picture)
        {
            var undo = new List<EditUndo>();
            foreach (var item in Collection.Scan(Root).Items)
            {
                var album = AlbumRecord.Load(item.RecordPath).Album;
                (album.Artist, album.Genre, album.Year, album.Composer) = (artist, "Pop", "2010", "Jemand");
                foreach (var t in album.Tracks) (t.Title, t.Artist) = ($"Neu {t.Number}", "");
                var u = new EditUndo(item.RecordPath, picture != null, settings);
                u.Done(Retagger.Write(item.RecordPath, album, picture, settings, true, journal));
                undo.Add(u);
            }
            return undo;
        }

        var edit = Edit("Falsch", cover);
        Assert.False(Directory.Exists(home));
        foreach (var u in edit.Reverse<EditUndo>()) Assert.Equal([u.RecordPath], u.Run(settings, journal));
        Assert.Equal(before, State());

        // Ohne neues Bild bleiben die Bilder unberührt, im selben Ordner ebenso.
        edit = Edit("AC-DC", null);
        Assert.NotEqual(before, State());
        foreach (var u in edit.Reverse<EditUndo>()) u.Run(settings, journal);
        Assert.Equal(before, State());

        // Danach noch einmal geändert, oder der alte Name ist vergeben: Es bleibt alles, wie es ist.
        edit = Edit("Falsch", null);
        var now = State();
        var taken = Path.Combine(home, before.Keys.Where(k => k.EndsWith(".mp3")).Select(Path.GetFileName).First()!);
        Directory.CreateDirectory(home);
        File.WriteAllText(taken, "fremd");
        Assert.Contains(edit, u => { try { u.Run(settings, journal); return false; } catch (IOException) { return true; } });
        Assert.Equal("fremd", File.ReadAllText(taken));
        File.Delete(taken);
        Edit("Anders", null);
        now = State();
        foreach (var u in edit) Assert.Throws<IOException>(() => u.Run(settings, journal));
        Assert.Equal(now, State());
    }
}
