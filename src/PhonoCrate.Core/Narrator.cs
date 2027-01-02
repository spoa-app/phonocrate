using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>Wer ein Hörbuch liest. Der Autor bleibt der Künstler des Albums.</summary>
public static partial class Narrator
{
    /// <summary>Unter diesem Namen steht der Sprecher in der Datei. Viele Hörbuchprogramme lesen ihn stattdessen im Feld für den Komponisten, deshalb steht er zusätzlich dort, wenn es frei ist.</summary>
    public const string TagName = "NARRATOR";

    [GeneratedRegex(@"^(.+?)[\s,;:/(\-–]+(?:gelesen von|vorgelesen von|gesprochen von|es liest|read by|narrated by|lu par|leído por|narrado por|lido por|letto da|voorgelezen door|gelezen door|læst af|uppläst av|lest av|czyta|читает)[\s:]+(.+?)\)?$", RegexOptions.IgnoreCase)]
    private static partial Regex ReadBy();

    /// <summary>Trennt „Thomas Mann gelesen von Gert Westphal“ in Autor und Sprecher.</summary>
    public static (string Author, string? Narrator) Split(string artist) =>
        ReadBy().Match(artist.Trim()) is { Success: true } m ? (m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim()) : (artist, null);

    private const string Word = @"(?:(?:\p{Lu}|Dr|Prof|St)\.|\p{Lu}[\p{L}'’\-]+)", Person = $@"{Word}(?:\s+(?:von|van|de|der|den|di|da|du|la|le|{Word})){{0,3}}\s+{Word}";

    [GeneratedRegex($@"\b(?i:lesung\s+(?:mit|von)|gelesen\s+von|vorgelesen\s+von|gesprochen\s+von|erzählt\s+von|es\s+liest|sprecher(?:in)?|read\s+by|narrated\s+by|narrator|lu\s+par|leído\s+por|narrado\s+por|letto\s+da|voorgelezen\s+door)\b[\s:]+((?:{Person})(?:\s*(?:,|&|\bund\b|\band\b)\s*(?:{Person})){{0,3}})")]
    private static partial Regex Mention();

    /// <summary>Sucht in einem Text „gelesen von …“ und gibt die Namen dahinter zurück.</summary>
    public static string? Find(string text) => Mention().Match(text) is { Success: true } m ? string.Join(", ", Between().Split(m.Groups[1].Value).Select(n => n.Trim(' ', '.')).Where(n => n != "")) : null;

    [GeneratedRegex(@"\s*(?:,|&|\bund\b|\band\b)\s*")]
    private static partial Regex Between();

    [GeneratedRegex(@"[\(\[][^\)\]]*[\)\]]|\b(?:(?:un)?gekürzte?\s+(?:lesung|fassung)|(?:un)?gekürzt|autorenlesung|hörbuch|audiobook|(?:un)?abridged)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Extras();

    /// <summary>Der Titel ohne Zusätze wie „(Ungekürzte Lesung)“, die in den Datenbanken anders lauten.</summary>
    public static string PlainTitle(string title)
    {
        var plain = Extras().Replace(OnlineData.SplitDisc(title).Title, " ").Trim(' ', '-', '–', ':', ',', ';', '.');
        return string.Join(' ', (plain == "" ? title : plain).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Meint dasselbe Buch: gleich, oder einer hat noch einen Untertitel.</summary>
    public static bool SameTitle(string a, string b)
    {
        static string Key(string t) => $" {string.Join(' ', new string([.. CollectionDatabase.Fold(PlainTitle(t)).Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries))} ";
        var (x, y) = (Key(a), Key(b));
        return x.Trim() != "" && y.Trim() != "" && (x.StartsWith(y) || y.StartsWith(x));
    }

    /// <summary>Holt den Sprecher aus dem Künstler eines Hörbuchs. Ein schon bekannter Sprecher bleibt.</summary>
    public static void Take(AlbumInfo album)
    {
        if (!album.IsAudiobook) return;
        var before = album.Artist;
        var (author, narrator) = Split(before);
        if (narrator != null) { album.Artist = author; album.Narrator ??= narrator; }
        foreach (var t in album.Tracks)
            if (t.Artist == before) t.Artist = album.Artist;
            else if (Split(t.Artist) is (var by, { } reader)) { t.Artist = by; album.Narrator ??= reader; }
    }
}
