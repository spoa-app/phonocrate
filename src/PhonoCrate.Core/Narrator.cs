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
