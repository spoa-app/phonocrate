using System.Text;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>Setzt Platzhalter wie {titel} ein und macht daraus gültige Windows-Pfade.</summary>
public static partial class NameTemplate
{
    public static IReadOnlyList<(string Name, string Meaning)> Placeholders =>
    [
        ("cdnr", T("Fertige Titelnummer: 01, 02, bei mehreren CDs 101, 201. {nr} ist darin schon enthalten")),
        ("nr", T("Titelnummer ohne CD-Nummer: 01, 02")), ("titel", T("Titel")), ("kuenstler", T("Künstler des Titels")),
        ("albumkuenstler", T("Künstler des Albums")), ("komponist", T("Komponist, sonst Künstler des Albums")), ("sprecher", T("Sprecher eines Hörbuchs, sonst leer")), ("album", T("Album")), ("jahr", T("Jahr")), ("genre", T("Genre")),
        ("cd", T("Nummer der CD")), ("cds", T("Anzahl der CDs")),
        ("cdordner", T("\"CD 1\" bei mehreren CDs, sonst leer")), ("format", T("FLAC oder MP3")),
    ];

    [GeneratedRegex(@"\{([^{}]*)\}")] private static partial Regex Placeholder();
    [GeneratedRegex(@"\s*(\(\s*\)|\[\s*\])")] private static partial Regex EmptyBrackets();
    [GeneratedRegex(@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)", RegexOptions.IgnoreCase)] private static partial Regex Reserved();

    /// <summary>Unbekannte Platzhalter im Muster, für die Prüfung beim Speichern der Einstellungen.</summary>
    public static string[] UnknownPlaceholders(string pattern) => Placeholder().Matches(pattern)
        .Select(m => m.Groups[1].Value).Where(n => Placeholders.All(p => p.Name != n.ToLowerInvariant())).ToArray();

    /// <summary>Relativer Pfad ohne Dateiendung.</summary>
    public static string BuildPath(Settings s, AlbumInfo album, TrackInfo track, string format)
    {
        var folder = BuildFolder(s, album, track, format);
        // Wechselnde Stimmen oder Orchester machen in einem eigenen Bereich noch keinen Sampler.
        var file = Render(s.PlaceOf(album) is { } own ? own.File : album.IsCompilation ? s.CompilationFilePattern : s.FilePattern, s, album, track, format);
        if (file == "") file = track.ShownNumber.ToString("00");
        return Path.Combine(folder, file);
    }

    private static string BuildFolder(Settings s, AlbumInfo album, TrackInfo track, string format) =>
        (s.PlaceOf(album)?.Folder ?? s.FolderPattern) is var pattern && Render(pattern, s, album, track, format) is var folder
            && s.DiscFolders && album.DiscCount > 1 && album.Numbering != Numbering.WithDisc && !pattern.Contains("{cd}", StringComparison.OrdinalIgnoreCase) && !pattern.Contains("{cdordner}", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(folder, Clean($"CD {album.DiscNumber}", s)) : folder;

    private static string Render(string pattern, Settings s, AlbumInfo a, TrackInfo t, string format)
    {
        // „Automatisch“ richtet sich bei mehreren CDs nach den Einstellungen.
        var numbering = a.Numbering == Numbering.Auto && s.DiscFolders ? Numbering.Plain : a.Numbering;
        // Wer {cdnr}{nr} schreibt, meint 101 und nicht 10101.
        pattern = pattern.Replace("{cdnr}{nr}", "{cdnr}", StringComparison.OrdinalIgnoreCase);
        if (numbering == Numbering.Plain) pattern = pattern.Replace("{cd}{nr}", "{nr}", StringComparison.OrdinalIgnoreCase);
        var plain = t.ShownNumber.ToString("00");
        var withDisc = $"{a.DiscNumber}{plain}";
        // Der Umschalter soll auch bei Mustern wirken, die nur {nr} enthalten.
        var hasDisc = pattern.Contains("{cd}", StringComparison.OrdinalIgnoreCase) || pattern.Contains("{cdnr}", StringComparison.OrdinalIgnoreCase);
        var parts = pattern.Split('/', '\\').Select(segment =>
        {
            var hadPlaceholder = false;
            var text = Placeholder().Replace(segment, m =>
            {
                hadPlaceholder = true;
                return m.Groups[1].Value.ToLowerInvariant() switch
                {
                    "cdnr" => numbering == Numbering.WithDisc || (numbering == Numbering.Auto && a.DiscCount > 1) ? withDisc : plain,
                    "nr" => numbering == Numbering.WithDisc && !hasDisc ? withDisc : plain,
                    "titel" => t.Title,
                    "kuenstler" => t.Artist != "" ? t.Artist : a.Artist,
                    "albumkuenstler" => a.Artist,
                    "komponist" => a.Composer is { Length: > 0 } composer ? composer : a.Artist,
                    "sprecher" => a.Narrator ?? "",
                    "album" => a.Title,
                    "jahr" => a.Year,
                    "genre" => a.Genre,
                    "cd" => a.DiscNumber.ToString(),
                    "cds" => a.DiscCount.ToString(),
                    "cdordner" => numbering != Numbering.WithDisc && a.DiscCount > 1 ? $"CD {a.DiscNumber}" : "",
                    "format" => format,
                    _ => m.Value,
                };
            });
            // Fehlt zum Beispiel das Jahr, soll kein " - Album" übrig bleiben.
            if (hadPlaceholder)
            {
                text = EmptyBrackets().Replace(text, "").Trim();
                if (text.StartsWith("- ")) text = text[2..];
                if (text.EndsWith(" -")) text = text[..^2];
            }
            return Clean(text, s);
        }).Where(p => p != "");
        return string.Join(Path.DirectorySeparatorChar, parts);
    }

    /// <summary>Macht aus beliebigem Text genau einen gültigen Datei- oder Ordnernamen.</summary>
    public static string Clean(string text, Settings s)
    {
        const string invalid = "<>:\"/\\|?*";
        var replacement = new string(s.InvalidCharReplacement.Where(c => !invalid.Contains(c) && c >= 32).ToArray());
        var sb = new StringBuilder();
        foreach (var c in text)
            if (invalid.Contains(c)) sb.Append(replacement);
            else if (c >= 32) sb.Append(c);
        var name = sb.ToString().Trim();
        if (name.Length > 100)
        {
            var cut = char.IsHighSurrogate(name[99]) ? 99 : 100;
            name = name[..cut];
        }
        // Windows entfernt Punkte und Leerzeichen am Ende selbst, das ergäbe andere Pfade als erwartet.
        name = name.TrimEnd('.', ' ');
        if (Reserved().IsMatch(name)) name = "_" + name;
        if (s.ReplaceSpaces) name = name.Replace(' ', '_');
        return name;
    }
}
