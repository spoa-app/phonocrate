namespace PhonoCrate.Core;

/// <summary>Erkennt Künstler, die mal so und mal so geschrieben sind.</summary>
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
}
