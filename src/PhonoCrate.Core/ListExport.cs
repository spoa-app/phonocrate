namespace PhonoCrate.Core;

/// <summary>Was in der exportierten Liste steht.</summary>
/// <param name="Tracks">Alle Titel, sonst nur die Alben.</param>
/// <param name="Folders">Ordner und Kennung der CD. Beides ist privat und nur für den eigenen Gebrauch gedacht.</param>
public sealed record ListOptions(bool Tracks, bool Quality, bool Folders);

/// <summary>Die Sammlung als Liste zum Ansehen, Drucken und Verschicken.</summary>
public static class ListExport
{
    public static List<CollectionItem> Sort(IEnumerable<CollectionItem> items) =>
        [.. items.OrderBy(i => i.Album.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.Year).ThenBy(i => i.Album.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.DiscNumber)];

    public static string Time(TimeSpan t) => t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
    public static TimeSpan LengthOf(CollectionItem i) { var toc = i.Record.Toc; return TimeSpan.FromSeconds(toc.AudioTracks.Sum(t => toc.LengthOf(t).TotalSeconds)); }
    public static string Formats(CollectionItem i) => string.Join(", ", i.Formats.Order().Select(f => f[1..].ToUpperInvariant()));

    /// <summary>Tabelle für Excel und andere Programme.</summary>
    public static void SaveCsv(string path, IEnumerable<CollectionItem> items, ListOptions o)
    {
        // Die Spalten am Ende gibt es nur auf Wunsch.
        string[] Row(string[] always, string quality, CollectionItem? i) =>
            [.. always, .. o.Quality ? new[] { quality } : [], .. o.Folders ? i == null ? new[] { T("Ordner"), "Disc-ID" } : [i.Folder, i.Record.Approximate ? "" : i.Record.MusicBrainzDiscId] : []];
        var head = o.Tracks ? new[] { T("Künstler"), T("Album"), T("Jahr"), T("Genre"), "CD", "CDs", T("Nr."), T("Titel"), T("Titelkünstler"), T("Länge"), T("Formate") }
            : [T("Künstler"), T("Album"), T("Jahr"), T("Genre"), "CD", "CDs", T("Zahl der Titel"), T("Länge"), T("Formate")];
        Csv.Write(path, [Row(head, T("Qualität"), null), .. Sort(items).SelectMany(i =>
        {
            var a = i.Album;
            string[] album = [a.Artist, a.Title, a.Year, a.Genre, a.DiscNumber.ToString(), a.DiscCount.ToString()];
            if (!o.Tracks) return new[] { Row([.. album, i.TrackCount.ToString(), Time(LengthOf(i)), Formats(i)], i.Quality?.Description ?? "", i) };
            var toc = i.Record.Toc;
            return toc.AudioTracks.Select(t =>
            {
                var info = a.Tracks.FirstOrDefault(x => x.Number == t.Number);
                return Row([.. album, (info?.ShownNumber ?? t.Number).ToString(), info?.Title ?? "", info?.Artist ?? "", Time(toc.LengthOf(t)), Formats(i)], i.Qualities?.GetValueOrDefault(t.Number)?.Description ?? "", i);
            }).ToArray();
        })]);
    }
}
