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

    /// <summary>
    /// Wohl derselbe Name mit einem Tippfehler, etwa „Morissette“ und „Morrisette“. Nur ein Wort darf abweichen, es muss lang genug sein
    /// und gleich anfangen: „Tom Jones“ und „Tim Jones“ sind zwei Leute.
    /// </summary>
    public static bool Near(string a, string b) => Near(Split(a), Split(b));

    /// <summary>Gemeint ist wohl derselbe Künstler, nur anders geschrieben oder vertippt.</summary>
    public static bool Alike(string a, string b) => Key(a) == Key(b) || Near(a, b);

    /// <summary>Folgt dieser Titel dem Künstler des Albums? Leer heißt, dass keiner eingetragen ist.</summary>
    public static bool Follows(string track, string album) => track.Trim() == "" || Alike(track, album);

    private static string[] Split(string name) => Areas.Words(name).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static bool Near(string[] a, string[] b)
    {
        if (a.Length != b.Length) return false;
        var different = -1;
        for (var n = 0; n < a.Length; n++)
            if (a[n] != b[n]) { if (different >= 0) return false; different = n; }
        if (different < 0) return false;
        var (x, y) = (a[different], b[different]);
        var length = Math.Min(x.Length, y.Length);
        // Ziffern unterscheiden absichtlich, und „Manuel“ ist nicht „Manuela“.
        if (length < 5 || x[0] != y[0] || Math.Abs(x.Length - y.Length) > 2 || x.Any(char.IsDigit) || y.Any(char.IsDigit) || x + "a" == y || y + "a" == x) return false;
        return Distance(x, y) <= (length < 8 ? 1 : 2);
    }

    /// <summary>Wie viele Buchstaben fehlen, zu viel, falsch oder mit dem Nachbarn vertauscht sind.</summary>
    private static int Distance(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
            {
                d[i, j] = Math.Min(Math.Min(d[i - 1, j], d[i, j - 1]) + 1, d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) d[i, j] = Math.Min(d[i, j], d[i - 2, j - 2] + 1);
            }
        return d[a.Length, b.Length];
    }

    /// <summary>Fasst Schlüssel zusammen, deren Namen sich nur durch einen Tippfehler unterscheiden.</summary>
    /// <param name="names">Schlüssel und ein Name dazu.</param>
    internal static List<List<string>> Cluster(IEnumerable<(string Key, string Name)> names)
    {
        var groups = new List<List<string>>();
        // Was nah beieinander liegt, hat gleich viele Wörter mit denselben Anfangsbuchstaben. So bleibt es auch bei Tausenden Künstlern schnell.
        foreach (var alike in names.Select(n => (n.Key, Words: Split(n.Name))).GroupBy(n => string.Concat(n.Words.Select(w => w[0]))))
        {
            var left = alike.OrderBy(n => n.Key, StringComparer.Ordinal).ToList();
            while (left.Count > 0)
            {
                var group = new List<(string Key, string[] Words)> { left[0] };
                left.RemoveAt(0);
                for (var n = 0; n < group.Count && left.Count > 0; n++)
                {
                    var near = left.Where(o => Near(group[n].Words, o.Words)).ToList();
                    group.AddRange(near);
                    left.RemoveAll(near.Contains);
                }
                groups.Add([.. group.Select(g => g.Key)]);
            }
        }
        return groups;
    }
}
