using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Eine gespeicherte CD, gelesen aus ihrer cd-info.json.</summary>
public sealed class CollectionItem
{
    public required string RecordPath { get; init; }
    public required AlbumRecord Record { get; init; }
    /// <summary>Endungen der vorhandenen Dateien, zum Beispiel ".flac".</summary>
    public required IReadOnlySet<string> Formats { get; init; }
    /// <summary>Formate, in denen jeder Musiktitel der CD vorliegt.</summary>
    public required IReadOnlySet<string> CompleteFormats { get; init; }
    /// <summary>Das ganze Album liegt mehrfach vor.</summary>
    public bool DuplicateAlbum { get; internal set; }
    /// <summary>Titel, die es auch auf einem anderen Album gibt. Leer, solange das nicht als doppelt gelten soll.</summary>
    public IReadOnlySet<int> DuplicateTracks { get; internal set; } = Empty;
    internal static readonly IReadOnlySet<int> Empty = new HashSet<int>();
    public bool Duplicate => DuplicateAlbum || DuplicateTracks.Count > 0;
    /// <summary>Künstler, Album und Titel, die auch anders geschrieben vorkommen und über die noch nicht entschieden ist.</summary>
    public IReadOnlyList<SpellingProposal> OpenSpellings { get; set; } = [];
    /// <summary>Weitere Titel derselben CD im selben Ordner, die getrennt gespeichert sind.</summary>
    public IReadOnlyList<CollectionItem> OtherParts { get; internal set; } = [];
    /// <summary>Andere CDs dieses Albums, deren Albumtitel etwas anders geschrieben ist.</summary>
    public IReadOnlyList<CollectionItem> OtherTitles { get; internal set; } = [];
    /// <summary>Liegt ein Bild im Ordner oder steckt eines in der Musik? Null, wenn das noch nicht bekannt ist.</summary>
    public bool? HasCover { get; init; }
    /// <summary>Je Titel die beste vorhandene Datei. Null, wenn das noch nicht bekannt ist.</summary>
    public IReadOnlyDictionary<int, Quality>? Qualities { get; init; }
    /// <summary>Null, wenn keine Datei da oder lesbar ist.</summary>
    public Quality? Quality => _quality ??= Quality.OfAlbum(Qualities?.Values ?? []);
    private Quality? _quality;
    /// <summary>Für Sprache genügt eine niedrige Bitrate.</summary>
    public bool IsWeak => !Album.IsAudiobook && Quality is { Grade: QualityGrade.Weak };
    public bool IsLossy => Quality is { Lossless: false };

    public AlbumInfo Album => Record.Album;
    public string Folder => Path.GetDirectoryName(RecordPath)!;
    public int TrackCount => Record.Tracks.Count(t => t.IsAudio);
    public int Confirmed => Record.Tracks.Count(t => t.IsAudio && t.Confirmed > 0);
    /// <summary>Den versteckten Titel kennt die Datenbank mit den Prüfsummen nicht.</summary>
    public int Checkable => Record.Tracks.Count(t => t.IsAudio && t.Number != TocTrack.HiddenNumber);
    public List<int> BadTracks => Record.Tracks.Where(t => t.Unsure).Select(t => t.Number).ToList();
    public bool Incomplete => CompleteFormats.Count == 0;
    /// <summary>Bei Alben ohne Titeldaten fehlt ohnehin alles, und lose Lieder haben nichts Gemeinsames.</summary>
    private bool ExpectsDetails => !Album.IsUnknown && !Importer.IsLoose(Album.Title);
    public bool LacksCover => ExpectsDetails && HasCover == false;
    public bool LacksYear => ExpectsDetails && string.IsNullOrWhiteSpace(Album.Year);
    public bool LacksGenre => ExpectsDetails && string.IsNullOrWhiteSpace(Album.Genre);

    /// <summary>Null, wenn die Datei fehlt oder nicht lesbar ist.</summary>
    public static CollectionItem? Read(string recordPath)
    {
        try
        {
            var record = AlbumRecord.Load(recordPath);
            var folder = Path.GetDirectoryName(recordPath)!;
            var present = Directory.EnumerateFiles(folder).Select(f => Path.GetFileName(f)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var perTrack = record.Tracks.Where(t => t.IsAudio)
                .Select(t => t.Files.Where(present.Contains).Select(f => Path.GetExtension(f).ToLowerInvariant()).ToHashSet()).ToList();
            var formats = perTrack.SelectMany(f => f).ToHashSet();
            return new CollectionItem
            {
                RecordPath = recordPath, Record = record, Formats = formats,
                CompleteFormats = formats.Where(f => perTrack.All(t => t.Contains(f))).ToHashSet(),
                Qualities = record.Tracks.Where(t => t.IsAudio).Select(t => (t.Number, Best: Best(folder, t, present))).Where(t => t.Best != null).DistinctBy(t => t.Number).ToDictionary(t => t.Number, t => t.Best!),
                HasCover = present.Any(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif")
                    ? true : HasEmbeddedCover(record.Tracks.SelectMany(t => t.Files).Where(present.Contains).Select(f => Path.Combine(Path.GetDirectoryName(recordPath)!, f)).FirstOrDefault()),
            };
        }
        // Was auch immer an einem Album nicht stimmt, darf die übrigen nicht verdecken.
        catch (Exception) { return null; }
    }

    /// <summary>Gibt es den Titel verlustfrei, kommt es auf die Fassung daneben nicht an.</summary>
    private static Quality? Best(string folder, RecordedTrack t, HashSet<string> present)
    {
        var files = t.Files.Where(present.Contains).Select(f => Path.Combine(folder, f)).ToList();
        var flac = files.Where(f => Path.GetExtension(f).Equals(".flac", StringComparison.OrdinalIgnoreCase)).ToList();
        return (flac.Count > 0 ? flac : files).Select(f => Quality.Read(f, t is { Confirmed: > 0, Unsure: false })).OfType<Quality>()
            .Aggregate((Quality?)null, (best, q) => best == null || q.IsClearlyBetterThan(best) ? q : best);
    }

    private static bool? HasEmbeddedCover(string? file)
    {
        if (file == null) return false;
        try { return Tagger.Read(file, TagLib.ReadStyle.None, f => f.Tag.Pictures.Length > 0); }
        catch (Exception e) when (e is TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { return false; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

/// <summary>Coverbilder in den Albumordnern.</summary>
public static class CoverFiles
{
    /// <summary>Das vorhandene Coverbild unter einem der eingestellten Namen.</summary>
    public static string? Find(string folder, Settings settings) => settings.CoverFileNames
        .SelectMany(n => new[] { ".jpg", ".png", ".gif" }.Select(e => Path.Combine(folder, n + e))).FirstOrDefault(File.Exists);

    private static byte[]? Embedded(CollectionItem item)
    {
        if (item.Record.Tracks.SelectMany(t => t.Files).Select(f => Path.Combine(item.Folder, f)).FirstOrDefault(File.Exists) is not { } music) return null;
        return Tagger.Read(music, TagLib.ReadStyle.None, f => f.Tag.Pictures.FirstOrDefault()?.Data.Data);
    }

    /// <summary>Das Bild eines Albums: aus dem Ordner, sonst aus der Musik. Null, wenn es keines gibt oder der Ordner nicht erreichbar ist.</summary>
    public static byte[]? Load(CollectionItem item, Settings settings)
    {
        try
        {
            // Bei Einzeltiteln hat jedes Lied sein eigenes Bild, das Bild im Ordner passt höchstens zu einem davon.
            if (Importer.IsLoose(item.Album.Title) && Embedded(item) is { Length: > 0 } own) return own;
            var file = Find(item.Folder, settings) ?? Directory.EnumerateFiles(item.Folder).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif");
            if (file != null) return File.ReadAllBytes(file);
            return Embedded(item);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { }
        return null;
    }

    /// <summary>Kopiert ein vorhandenes Cover auf die Namen, die noch fehlen. Ändert keine vorhandene Datei.</summary>
    /// <returns>Zahl der ergänzten Ordner und der Ordner, in die sich nicht schreiben ließ.</returns>
    public static (int Added, int Failed) Complete(IEnumerable<string> folders, Settings settings)
    {
        var (added, failed) = (0, 0);
        foreach (var folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
            try
            {
                if (Find(folder, settings) is not { } source) continue;
                var missing = settings.CoverFileNames.Select(n => Path.Combine(folder, n + Path.GetExtension(source))).Where(f => !File.Exists(f)).ToList();
                foreach (var file in missing) File.Copy(source, file);
                if (missing.Count > 0) added++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed++; }
        return (added, failed);
    }
}

/// <summary>Alle gespeicherten CDs unterhalb des Zielordners.</summary>
public sealed class Collection
{
    private readonly List<CollectionItem> _items;
    public IReadOnlyList<CollectionItem> Items => _items;

    private readonly string _root;
    private readonly CollectionDatabase _database;
    /// <summary>Der Zielordner war nicht erreichbar, gezeigt wird der letzte bekannte Stand.</summary>
    public bool Offline { get; }
    /// <summary>Alben, deren Angaben beim letzten Durchsuchen beschädigt oder gesperrt waren.</summary>
    public IReadOnlyList<string> Unreadable { get; private init; } = [];

    private Collection(List<CollectionItem> items, string root, CollectionDatabase database, bool offline)
    {
        (_items, _root, _database, Offline) = (items, root, database, offline);
        MarkDuplicates();
    }

    /// <summary>Der jetzige Stand für eine Arbeit im Hintergrund.</summary>
    public Collection Snapshot() => new([.. _items], _root, _database, Offline) { CountSongs = _songs };

    public List<TrackHit> FindTracks(SearchQuery q, int limit = 1000) => _database.FindTracks(_root, q, limit);
    public HashSet<string> FindAlbums(SearchQuery q) => _database.FindAlbums(_root, q);

    /// <summary>Liest nur neue und geänderte Alben, den Rest kennt die Datenbank.</summary>
    public static Collection Scan(string root, CollectionDatabase? database = null)
    {
        database ??= new CollectionDatabase();
        var known = database.Load(root);
        Collection Last() => new(known.Values.Select(k => k.Item).ToList(), root, database, known.Count > 0);
        if (!Directory.Exists(root)) return Last();
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        try
        {
            var found = Directory.EnumerateFiles(root, "cd-info*.json", options).AsParallel().Select(path =>
            {
                var stamp = Stamp(path);
                return known.TryGetValue(path, out var k) && k.Stamp == stamp ? (Path: path, Stamp: stamp, k.Item, New: false) : (Path: path, Stamp: stamp, Item: CollectionItem.Read(path), New: true);
            }).ToList();
            var unreadable = found.Where(f => f.Item == null).Select(f => f.Path).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
            found.RemoveAll(f => f.Item == null);
            var paths = found.Select(f => f.Item!.RecordPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // Ein wackeliges Netzlaufwerk liefert manchmal nur einen Teil. Ein Album gilt erst als gelöscht, wenn seine Datei fehlt, der Ordner der Sammlung aber da ist.
            var missing = known.Keys.Where(p => !paths.Contains(p)).ToList();
            var gone = missing.Where(p => !File.Exists(p)).ToList();
            if (gone.Count > 0 && !Directory.Exists(root)) return Last();
            database.Save(root, found.Where(f => f.New).Select(f => (f.Stamp, f.Item!)), gone);
            return new([.. found.Select(f => f.Item!), .. missing.Except(gone).Select(p => known[p].Item)], root, database, false) { Unreadable = unreadable };
        }
        // Zum Beispiel ein Netzlaufwerk, das mitten im Durchsuchen verschwindet.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or AggregateException) { return Last(); }
    }

    /// <summary>Ändert sich, sobald die Datei neu geschrieben wird oder im Ordner Dateien dazukommen oder verschwinden.</summary>
    private static string Stamp(string recordPath)
    {
        var file = new FileInfo(recordPath);
        return $"{file.LastWriteTimeUtc.Ticks}-{(file.Exists ? file.Length : 0)}-{Directory.GetLastWriteTimeUtc(file.DirectoryName!).Ticks}";
    }

    /// <summary>Findet die CD, wenn sie vollständig in allen gewünschten Formaten vorliegt. Sieht dafür noch einmal auf der Festplatte nach.</summary>
    public CollectionItem? FindComplete(string discId, Settings settings)
    {
        var found = _items.ToList().Where(i => i.Record.MusicBrainzDiscId == discId).Select(i => CollectionItem.Read(i.RecordPath)).OfType<CollectionItem>().ToList();
        // FLAC und MP3 können in getrennten Ordnern liegen.
        var formats = found.SelectMany(i => i.CompleteFormats).ToHashSet();
        return (!settings.WriteFlac || formats.Contains(".flac")) && (!settings.WriteMp3 || formats.Contains(".mp3")) ? found.FirstOrDefault() : null;
    }

    /// <summary>CDs, die hier fehlen oder nicht in allen Formaten der anderen Sammlung vorliegen.</summary>
    public List<CollectionItem> MissingFrom(Collection other)
    {
        var here = _items.ToLookup(i => i.Record.MusicBrainzDiscId, i => i.CompleteFormats);
        return other._items.Where(i => !i.Formats.All(f => here[i.Record.MusicBrainzDiscId].Any(c => c.Contains(f)))).ToList();
    }

    /// <summary>Liest die genannten Alben neu ein. Was es nicht mehr gibt, fällt heraus.</summary>
    public void Update(params IEnumerable<string> recordPaths)
    {
        var paths = recordPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Apply(paths, ReadAll(paths));
    }

    /// <summary>Wie Update, liest aber im Hintergrund, damit ein langsames Netzlaufwerk das Fenster nicht anhält.</summary>
    public async Task UpdateAsync(IEnumerable<string> recordPaths)
    {
        var paths = recordPaths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Apply(paths, await Task.Run(() => ReadAll(paths)));
    }

    private static List<(string Stamp, CollectionItem Item)> ReadAll(List<string> paths) =>
        paths.Select(p => (Item: CollectionItem.Read(p), Path: p)).Where(f => f.Item != null).Select(f => (Stamp(f.Path), f.Item!)).ToList();

    private void Apply(List<string> paths, List<(string Stamp, CollectionItem Item)> fresh)
    {
        _items.RemoveAll(i => paths.Contains(i.RecordPath, StringComparer.OrdinalIgnoreCase));
        _items.AddRange(fresh.Select(f => f.Item));
        _database.Save(_root, fresh, paths);
        MarkDuplicates();
    }

    private bool _songs;
    /// <summary>Gilt ein Lied als doppelt, das zum Beispiel auf einem Album und auf einem Best-of liegt?</summary>
    public bool CountSongs
    {
        get => _songs;
        set { if (_songs != value) { _songs = value; MarkDuplicates(); } }
    }

    private void MarkDuplicates()
    {
        AlbumSets.Mark(_items);
        foreach (var i in _items) (i.DuplicateAlbum, i.DuplicateTracks) = (false, CollectionItem.Empty);
        var albums = Duplicates.Albums(_items);
        foreach (var i in albums.SelectMany(g => g)) i.DuplicateAlbum = true;
        if (!_songs) return;
        foreach (var i in Duplicates.Songs(_items, albums).SelectMany(g => g).GroupBy(t => t.Item)) i.Key.DuplicateTracks = i.Select(t => t.Number).ToHashSet();
    }
}
