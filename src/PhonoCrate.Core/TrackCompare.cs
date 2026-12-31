namespace PhonoCrate.Core;

/// <summary>Ein Titel, wie er wirklich im Ordner liegt.</summary>
/// <param name="Seconds">Aus der Datei gelesen, 0 heißt unbekannt.</param>
/// <param name="Listed">Falsch bei Musik, die im Ordner liegt, aber nicht zum gespeicherten Album gehört.</param>
public sealed record FolderTrack(int Number, string Title, double Seconds, Quality? Quality, bool Listed);

/// <summary>Derselbe Titel in jeder Fassung, in der Reihenfolge der Fassungen. Null heißt: dort fehlt er.</summary>
public sealed record TrackRowCompare(IReadOnlyList<FolderTrack?> Copies)
{
    public bool Missing => Copies.Any(c => c == null);
    public bool OtherLength => Known(c => c.Seconds > 0) is { Count: > 1 } known && known.Max(c => c.Seconds) - known.Min(c => c.Seconds) > TrackCompare.Tolerance;
    public bool OtherTitle => Known(c => c.Title != "").Select(c => TrackCompare.Key(c.Title)).Distinct().Count() > 1;
    public bool Differs => Missing || OtherLength || OtherTitle;

    /// <summary>Die Fassung, die hier die anderen schlägt: nur dort vorhanden, klar besser im Klang oder als einzige richtig benannt. Null, wenn sie gleich gut sind.</summary>
    public (int Copy, BestReason Reason)? Best
    {
        get
        {
            var there = Copies.Select((t, n) => (Track: t, Copy: n)).Where(c => c.Track != null).ToList();
            if (there.Count == 1) return Copies.Count > 1 ? (there[0].Copy, BestReason.Only) : null;
            bool Better(FolderTrack a, FolderTrack b) => a.Quality is { } x && (b.Quality is not { } y || x.IsClearlyBetterThan(y));
            foreach (var c in there) if (there.All(o => o == c || Better(c.Track!, o.Track!))) return (c.Copy, BestReason.Quality);
            // Bei unentschiedener Qualität entscheidet der Name. „Track 03“ sagt nichts.
            if (there.Any(a => there.Any(b => Better(a.Track!, b.Track!)))) return null;
            return there.Where(c => !TrackCompare.IsNameless(c.Track!.Title)).ToList() is [var named] ? (named.Copy, BestReason.Name) : null;
        }
    }

    private List<FolderTrack> Known(Func<FolderTrack, bool> where) => [.. Copies.OfType<FolderTrack>().Where(where)];
}

public enum BestReason { Only, Quality, Name }

/// <summary>Stellt die Titel mehrerer Fassungen eines Albums nebeneinander. Grundlage sind die Dateien im Ordner.</summary>
public static partial class TrackCompare
{
    [System.Text.RegularExpressions.GeneratedRegex(@"^\s*(\d+\W*)?((titel|track|audio ?track|spur|unknown|unbekannt)[\s_-]*\d*)?\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Nameless();
    internal static bool IsNameless(string title) => Nameless().IsMatch(title);

    /// <summary>So viele Sekunden Unterschied machen verschiedene Pressungen und Umwandlungen aus.</summary>
    internal const double Tolerance = 3;

    internal static string Key(string title) => ImportAlbum.Key(CollectionDatabase.Fold(title));

    /// <summary>Liest jede Datei. Auf Netzlaufwerken dauert das, also nicht im Faden der Oberfläche aufrufen.</summary>
    public static List<FolderTrack> Read(CollectionItem item, CancellationToken ct = default)
    {
        var files = Directory.EnumerateFiles(item.Folder).Where(f => AudioFormats.Readable.Contains(Path.GetExtension(f).ToLowerInvariant())).ToDictionary(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
        var names = item.Album.Tracks.DistinctBy(t => t.Number).ToDictionary(t => t.Number, t => t.Title);
        var result = new List<FolderTrack>();
        foreach (var t in item.Record.Tracks.Where(t => t.IsAudio))
        {
            // Liegt der Titel als FLAC und als MP3 da, zählt die bessere Datei.
            var found = new List<FolderTrack>();
            foreach (var name in t.Files.Select(f => Path.GetFileName(f)))
            {
                ct.ThrowIfCancellationRequested();
                if (files.Remove(name, out var path)) found.Add(Read(path, t.Number, names.GetValueOrDefault(t.Number), t is { Confirmed: > 0, Unsure: false }));
            }
            if (found.Count > 0) result.Add(found.Aggregate((best, f) => f.Quality is { } q && (best.Quality is not { } b || q.IsClearlyBetterThan(b)) ? f : best));
        }
        foreach (var path in files.Values.Order(StringComparer.CurrentCultureIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            result.Add(Read(path, 0, null, false));
        }
        return result;
    }

    private static FolderTrack Read(string path, int number, string? title, bool confirmed)
    {
        var (listed, seconds) = (title != null || number > 0, 0.0);
        try
        {
            using var file = TagLib.File.Create(path, "taglib/" + Path.GetExtension(path).ToLowerInvariant()[1..], TagLib.ReadStyle.Average);
            seconds = file.Properties?.Duration.TotalSeconds ?? 0;
            if (!listed) (number, title) = ((int)file.Tag.Track, file.Tag.Title);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException
                                      or ArgumentException or IndexOutOfRangeException or OverflowException or NullReferenceException) { }
        return new(number, title is { Length: > 0 } ? title : Path.GetFileNameWithoutExtension(path), seconds, Quality.Read(path, confirmed), listed);
    }

    /// <summary>Ordnet zuerst gleiche Namen einander zu, dann gleiche Nummern mit gleicher Länge. Was übrig bleibt, steht allein.</summary>
    public static List<TrackRowCompare> Rows(IReadOnlyList<IReadOnlyList<FolderTrack>> copies)
    {
        var rows = new List<FolderTrack?[]>();
        for (var c = 0; c < copies.Count; c++)
        {
            var open = copies[c].ToList();
            void Match(Func<FolderTrack, FolderTrack, bool> same)
            {
                foreach (var t in open.ToList())
                {
                    if (rows.FirstOrDefault(r => r[c] == null && r.Any(o => o != null && same(o, t))) is not { } row) continue;
                    row[c] = t;
                    open.Remove(t);
                }
            }
            bool Length(FolderTrack a, FolderTrack b) => a.Seconds > 0 && b.Seconds > 0 && Math.Abs(a.Seconds - b.Seconds) <= Tolerance;
            bool Name(FolderTrack a, FolderTrack b) => Key(a.Title) == Key(b.Title);
            Match((a, b) => Name(a, b) && a.Number == b.Number);
            Match((a, b) => Name(a, b) && Length(a, b));
            Match(Name);
            Match((a, b) => a.Number > 0 && a.Number == b.Number && Length(a, b));
            foreach (var t in open)
            {
                var row = new FolderTrack?[copies.Count];
                row[c] = t;
                rows.Add(row);
            }
        }
        return [.. rows.Select(r => new TrackRowCompare(r)).OrderBy(r => r.Copies.OfType<FolderTrack>().First() is var t && t is { Listed: true, Number: > 0 } ? t.Number : int.MaxValue)];
    }
}
