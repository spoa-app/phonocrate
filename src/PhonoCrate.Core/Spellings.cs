namespace PhonoCrate.Core;

/// <summary>Eine Schreibweise und wo sie vorkommt.</summary>
/// <param name="Albums">Alben, deren Künstler so geschrieben ist.</param>
/// <param name="Tracks">Einzelne Titel auf anderen Alben, etwa auf einem Sampler.</param>
public sealed record Spelling(string Name, int Albums, int Tracks);

/// <summary>Verschiedene Schreibweisen, hinter denen vermutlich derselbe Künstler steckt. Die häufigste steht vorn.</summary>
public sealed record SpellingGroup(string Key, IReadOnlyList<Spelling> Names);

/// <summary>Findet Künstler, die mal so und mal so geschrieben sind, und gleicht sie auf Wunsch an.</summary>
public static class Spellings
{
    private static readonly HashSet<string> Joins = ["and", "und", "et", "y", "e", "en", "og", "och"];

    /// <summary>Gleich für AC/DC, AC-DC und ACDC, für Björk und Bjork, für „The Beatles“ und „Beatles, The“ und für „&amp;“ und „und“.</summary>
    public static string Key(string name)
    {
        var words = Areas.Words(name).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count == 0) return name.Trim().ToUpperInvariant();
        if (words.Count > 1 && words[0] == "the") words.RemoveAt(0);
        else if (words.Count > 1 && words[^1] == "the") words.RemoveAt(words.Count - 1);
        // Nur zwischen zwei Namen ist es ein Bindewort.
        return string.Concat(words.Where((w, n) => n == 0 || n == words.Count - 1 || !Joins.Contains(w)));
    }

    /// <summary>Alle Künstler, die in mehr als einer Schreibweise vorkommen.</summary>
    public static List<SpellingGroup> Find(IReadOnlyList<CollectionItem> items)
    {
        var found = new Dictionary<string, (int Albums, int Tracks)>();
        foreach (var i in items)
        {
            foreach (var (name, album) in Names(i))
            {
                var (albums, tracks) = found.GetValueOrDefault(name);
                found[name] = album ? (albums + 1, tracks) : (albums, tracks + 1);
            }
        }
        return [.. found.GroupBy(f => Key(f.Key)).Where(g => g.Count() > 1)
            .Select(g => new SpellingGroup(g.Key, [.. g.Select(f => new Spelling(f.Key, f.Value.Albums, f.Value.Tracks)).OrderByDescending(s => s.Albums).ThenByDescending(s => s.Tracks).ThenBy(s => s.Name, StringComparer.Ordinal)]))
            .OrderBy(g => g.Names[0].Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>Der Künstler des Albums und jeder abweichende seiner Titel.</summary>
    private static IEnumerable<(string Name, bool Album)> Names(CollectionItem i)
    {
        var artist = i.Album.IsUnknown ? "" : i.Album.Artist.Trim();
        if (artist != "") yield return (artist, true);
        foreach (var t in i.Album.Tracks)
            if (t.Artist.Trim() is { Length: > 0 } own && own != artist) yield return (own, false);
    }

    /// <summary>Merkt sich bei jedem Album, wie seine Künstler anderswo geschrieben sind.</summary>
    internal static void Mark(IReadOnlyList<CollectionItem> items)
    {
        var others = Find(items).SelectMany(g => g.Names.Select(n => (n.Name, g))).ToDictionary(n => n.Name, n => n.g);
        foreach (var i in items)
            i.OtherSpellings = Names(i).Select(n => others.GetValueOrDefault(n.Name)).FirstOrDefault(g => g != null);
    }

    /// <summary>Die Alben mit den neuen Schreibweisen. Geschrieben wird hier noch nichts.</summary>
    /// <param name="wanted">Zu jeder alten Schreibweise die neue.</param>
    public static List<(CollectionItem Item, AlbumInfo New)> Apply(IReadOnlyList<CollectionItem> items, IReadOnlyDictionary<string, string> wanted)
    {
        var result = new List<(CollectionItem, AlbumInfo)>();
        foreach (var i in items)
        {
            string? New(string old) => wanted.TryGetValue(old.Trim(), out var name) && name != old ? name : null;
            var artist = i.Album.IsUnknown ? null : New(i.Album.Artist);
            var tracks = i.Album.Tracks.Select(t => (t, Name: New(t.Artist))).Where(t => t.Name != null).ToDictionary(t => t.t.Number, t => (t.t.Title, t.Name!));
            if (artist != null || tracks.Count > 0) result.Add((i, new TagEdit { Artist = artist }.Apply(i.Album, tracks)));
        }
        return result;
    }
}
