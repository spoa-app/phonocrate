using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>Was in der Sammlung zusammengehört: die CDs eines Albums, und Teile einer CD, die getrennt gespeichert sind.</summary>
public static class AlbumSets
{
    private static bool Named(CollectionItem i) => !i.Album.IsUnknown && !Importer.IsLoose(i.Album.Title);
    internal static string TitleKey(CollectionItem i) => ImportAlbum.Key(CollectionDatabase.Fold(i.Album.Title));
    private static string NameKey(CollectionItem i) => $"{Spellings.Key(i.Album.Artist)}\n{TitleKey(i)}";

    // ---- Doppel-CDs ----

    /// <summary>Fasst die CDs eines Albums zusammen, nach CD-Nummer geordnet. Alles andere steht allein. Ändert keine Dateien.</summary>
    public static List<IReadOnlyList<CollectionItem>> Discs(IEnumerable<CollectionItem> items)
    {
        var all = items.ToList();
        var set = new Dictionary<CollectionItem, IReadOnlyList<CollectionItem>>();
        foreach (var album in all.Where(i => i.Album.DiscCount > 1 && Named(i)).GroupBy(NameKey).Where(g => g.Count() > 1))
        {
            // Liegt eine CD mehrfach vor, etwa als FLAC und als MP3, gehört nur zusammen, was im selben Ordner liegt.
            foreach (var part in Distinct(album) ? [album] : album.GroupBy(i => i.Folder, StringComparer.OrdinalIgnoreCase).Cast<IEnumerable<CollectionItem>>())
                if (part.Count() > 1 && Distinct(part))
                {
                    var discs = part.OrderBy(i => i.Album.DiscNumber).ToList();
                    foreach (var i in discs) set[i] = discs;
                }
        }
        // Jedes Album steht dort, wo seine erste CD in der Reihenfolge stand.
        var done = new HashSet<CollectionItem>();
        return [.. all.Where(done.Add).Select(i => { var discs = set.GetValueOrDefault(i) ?? [i]; done.UnionWith(discs); return discs; })];

        static bool Distinct(IEnumerable<CollectionItem> discs) => discs.GroupBy(i => i.Album.DiscNumber).All(g => g.Count() == 1);
    }

    /// <summary>Die CDs so benannt, wie es für mehrere CDs eingestellt ist: 101, 201 in einem Ordner oder 01, 02 in einem Ordner je CD. Leer, wenn sie schon so heißen oder das eigene Namensmuster das nicht vorsieht.</summary>
    public static List<(CollectionItem Item, AlbumInfo Album)> Numbered(IReadOnlyList<CollectionItem> discs, Settings s)
    {
        // „Immer 01, 02, 03“ hat jemand für dieses Album ausdrücklich gewählt.
        if (!discs.Any(i => i.Album.DiscCount > 1) || discs.Any(i => i.OtherParts.Count > 0 || !s.DiscFolders && i.Album.Numbering == Numbering.Plain)) return [];
        var all = discs.Select(i => (Item: i, Album: new TagEdit().Apply(i.Album, new Dictionary<int, (string, string)>()))).ToList();
        foreach (var (_, album) in all) album.Numbering = s.DiscFolders ? Numbering.Auto : Numbering.WithDisc;
        var tracks = all.SelectMany(d => d.Album.Tracks.Select(t => (d.Item, d.Album, Track: t, Number: new Regex($@"(?<!\d){(s.DiscFolders ? "" : d.Album.DiscNumber)}{t.ShownNumber:00}(?!\d)")))).ToList();
        if (tracks.Any(t => !t.Number.IsMatch(Path.GetFileName(NameTemplate.BuildPath(s, t.Album, t.Track, "FLAC"))))) return [];
        return all.Any(d => InOwnFolder(d.Item, all.Select(o => o.Item)) != s.DiscFolders && (s.DiscFolders || all.Count > 1))
            || tracks.Any(t => t.Item.Record.Tracks.Where(r => r.Number == t.Track.Number).SelectMany(r => r.Files).Any(f => !t.Number.IsMatch(Path.GetFileNameWithoutExtension(f)))) ? all : [];

        // Allein steht eine CD richtig, wenn ihr Ordner ihre Nummer nennt. Sonst zählt, ob sie ihn mit den anderen teilt.
        static bool InOwnFolder(CollectionItem i, IEnumerable<CollectionItem> all) => all.Count() > 1
            ? all.Count(o => o.Folder.Equals(i.Folder, StringComparison.OrdinalIgnoreCase)) == 1
            : Regex.IsMatch(Path.GetFileName(i.Folder), $@"(?<!\d)0?{i.Album.DiscNumber}(?!\d)");
    }

    // ---- Getrennt gespeicherte Teile und abweichende Titel ----

    /// <summary>Keine gemeinsame Titelnummer: Dann sind es Teile derselben CD und keine Doppelten.</summary>
    internal static bool AreParts(CollectionItem a, CollectionItem b) => !Numbers(a).Overlaps(Numbers(b));
    private static HashSet<int> Numbers(CollectionItem i) => [.. i.Record.Tracks.Where(t => t.IsAudio).Select(t => t.Number)];

    internal static void Mark(IReadOnlyList<CollectionItem> items)
    {
        foreach (var i in items) (i.OtherParts, i.OtherTitles) = ([], []);
        foreach (var g in items.Where(Named).GroupBy(i => $"{i.Folder.ToLowerInvariant()}\n{NameKey(i)}\n{i.Album.DiscNumber}").Where(g => g.Count() > 1))
        {
            var parts = g.OrderBy(i => Numbers(i).DefaultIfEmpty().Min()).ToList();
            if (parts.Any(a => parts.Any(b => a != b && !(AreParts(a, b) && a.Formats.Overlaps(b.Formats))))) continue;
            foreach (var i in parts) i.OtherParts = [.. parts.Where(p => p != i)];
        }
        // „O, Yeah!“ und „Oh Yeah!“: verschiedene CDs, die sich fast nur in einem Buchstaben unterscheiden.
        foreach (var g in items.Where(i => i.Album.DiscCount > 1 && Named(i)).GroupBy(i => (Spellings.Key(i.Album.Artist), i.Album.DiscCount)))
        {
            var titles = g.GroupBy(TitleKey).ToList();
            foreach (var a in titles)
                foreach (var b in titles)
                    if (a != b && Close(a.Key, b.Key) && !a.Any(x => b.Any(y => x.Album.DiscNumber == y.Album.DiscNumber || x.Album.Year != "" && y.Album.Year != "" && x.Album.Year != y.Album.Year)))
                        foreach (var i in a) i.OtherTitles = [.. i.OtherTitles, .. b];
        }
    }

    /// <summary>„Teil 1“ und „Teil 2“ sind verschiedene Alben, deshalb müssen Ziffern übereinstimmen.</summary>
    public static bool Close(string a, string b)
    {
        if (Math.Min(a.Length, b.Length) < 6 || !a.Where(char.IsDigit).SequenceEqual(b.Where(char.IsDigit))) return false;
        var most = Math.Clamp(Math.Min(a.Length, b.Length) / 8, 1, 3);
        if (Math.Abs(a.Length - b.Length) > most) return false;
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var before = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++) (before, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, before + (a[i - 1] == b[j - 1] ? 0 : 1)));
        }
        return row[^1] <= most;
    }

    /// <summary>Macht aus den Teilen einer CD wieder ein Album. Die Musik bleibt unverändert liegen, nur die Angaben dazu werden zusammengelegt.</summary>
    /// <returns>Die cd-info.json des ganzen Albums.</returns>
    public static string Join(IReadOnlyList<string> recordPaths)
    {
        // Frisch gelesen: Seit der Anzeige kann sich etwas geändert haben.
        var parts = recordPaths.Select(p => (Path: p, Record: AlbumRecord.Load(p))).OrderByDescending(p => p.Record.Tracks.Count(t => t.IsAudio)).ThenBy(p => p.Record.Tracks.Select(t => t.Number).DefaultIfEmpty().Min()).ToList();
        var main = parts[0];
        if (parts.SelectMany(p => p.Record.Tracks).GroupBy(t => t.Number).Any(g => g.Count() > 1) || parts.Any(p => !Path.GetDirectoryName(p.Path)!.Equals(Path.GetDirectoryName(main.Path), StringComparison.OrdinalIgnoreCase)))
            throw new IOException(T("Die Teile passen nicht mehr zusammen. Bitte aktualisiere die Sammlung."));
        var tracks = parts.SelectMany(p => p.Record.Tracks.Select(t => (Track: t, Length: p.Record.Toc is var toc ? toc.SectorsOf(toc.AllTracks.First(x => x.Number == t.Number)) : 0))).OrderBy(t => t.Track.Number).ToList();
        var position = 150;
        foreach (var (t, length) in tracks) { t.Offset = position; position += Math.Max(1, length); }
        var (record, album) = (main.Record, main.Record.Album);
        (record.Tracks, record.LeadOut, record.Approximate) = ([.. tracks.Select(t => t.Track)], position, true);
        (record.MusicBrainzDiscId, record.FreedbId) = (record.Toc.MusicBrainzId, record.Toc.FreedbId);
        album.Tracks = [.. parts.SelectMany(p => p.Record.Album.Tracks).DistinctBy(t => t.Number).OrderBy(t => t.Number)];
        foreach (var other in parts.Skip(1).Select(p => p.Record.Album))
        {
            if (album.Year == "") album.Year = other.Year;
            if (album.Genre == "") album.Genre = other.Genre;
            album.Composer ??= other.Composer;
            album.Narrator ??= other.Narrator;
            album.ReleaseId ??= other.ReleaseId;
            album.ReleaseGroupId ??= other.ReleaseGroupId;
            album.DiscCount = Math.Max(album.DiscCount, other.DiscCount);
        }
        record.Videos = parts.SelectMany(p => p.Record.Videos ?? []).ToList() is { Count: > 0 } videos ? videos : null;
        record.Save(main.Path);
        // Erst wenn das ganze Album geschrieben ist, verschwinden die Angaben zu den Teilen.
        foreach (var p in parts.Skip(1)) File.Delete(p.Path);
        return main.Path;
    }
}
