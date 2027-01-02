namespace PhonoCrate.Core;

/// <summary>Änderungen für mehrere Alben auf einmal. Null heißt: Der Wert bleibt in jedem Album, wie er ist.</summary>
public sealed class TagEdit
{
    public string? Artist { get; set; }
    public string? Title { get; set; }
    public string? Year { get; set; }
    public string? Genre { get; set; }
    public string? Composer { get; set; }
    public string? Narrator { get; set; }
    public Area? Area { get; set; }
    /// <summary>Mit dem Bereich bekommt jedes Album auch dessen Genre.</summary>
    public bool FillGenre { get; set; }
    public int? DiscNumber { get; set; }
    public int? DiscCount { get; set; }
    /// <summary>Macht aus den Alben CD 1 bis n in ihrer Reihenfolge.</summary>
    public bool NumberDiscs { get; set; }

    /// <param name="tracks">Von Hand geänderte Titel und Künstler je Titelnummer.</param>
    /// <param name="numbers">Von Hand geänderte Nummern, ebenfalls je Titelnummer der CD.</param>
    /// <param name="position">Stelle des Albums in der Auswahl, ab 1.</param>
    public AlbumInfo Apply(AlbumInfo old, IReadOnlyDictionary<int, (string Title, string Artist)> tracks, int position = 1, int count = 1, IReadOnlyDictionary<int, int>? numbers = null)
    {
        var artist = Artist ?? old.Artist;
        var number = NumberDiscs ? position : DiscNumber ?? old.DiscNumber;
        return new AlbumInfo
        {
            Artist = artist, Title = Title ?? old.Title, Year = Year ?? old.Year, Genre = Genre ?? (FillGenre && Area != null ? Areas.Current.GenreFor(old.Genre, old.Area, Area) : old.Genre), OwnArea = Area ?? old.OwnArea, Composer = Composer ?? old.Composer, Narrator = Narrator ?? old.Narrator,
            DiscNumber = number, DiscCount = Math.Max(number, NumberDiscs ? count : DiscCount ?? old.DiscCount),
            ReleaseId = old.ReleaseId, ReleaseGroupId = old.ReleaseGroupId, Source = old.Source, Description = old.Description, Numbering = old.Numbering, Match = old.Match,
            Tracks = old.Tracks.Select(t =>
            {
                var (title, performer) = tracks.TryGetValue(t.Number, out var own) ? own : (t.Title, t.Artist);
                // Stand beim Titel der Künstler des Albums, geht er mit. Sonst würde aus dem Album ein Sampler.
                if (performer == t.Artist && Same(t.Artist, old.Artist)) performer = artist;
                var shown = numbers?.TryGetValue(t.Number, out var n) == true ? n : t.ShownNumber;
                return new TrackInfo { Number = t.Number, OwnNumber = shown == t.Number ? null : shown, Title = title, Artist = performer, RecordingId = t.RecordingId };
            }).ToList(),
        };
    }

    /// <summary>Was sich an den Angaben ändert, für die Vorschau.</summary>
    public static List<(string Field, string Old, string New)> Changes(AlbumInfo old, AlbumInfo now)
    {
        var list = new List<(string, string, string)>();
        void Add(string field, string a, string b) { if (a != b) list.Add((field, a, b)); }
        Add(T("Künstler"), old.Artist, now.Artist);
        Add(T("Album"), old.Title, now.Title);
        Add(T("Jahr"), old.Year, now.Year);
        Add(T("Genre"), old.Genre, now.Genre);
        Add(T("Bereich"), Areas.NameOf(old.Area), Areas.NameOf(now.Area));
        Add(T("Komponist"), old.Composer ?? "", now.Composer ?? "");
        Add(T("Gelesen von"), old.Narrator ?? "", now.Narrator ?? "");
        Add("CD", $"{old.DiscNumber}/{old.DiscCount}", $"{now.DiscNumber}/{now.DiscCount}");
        foreach (var t in now.Tracks)
        {
            if (old.Tracks.FirstOrDefault(x => x.Number == t.Number) is not { } before) continue;
            Add(T($"Nummer von Titel {before.ShownNumber}"), before.ShownNumber.ToString(), t.ShownNumber.ToString());
            Add(T($"Titel {before.ShownNumber}"), before.Title, t.Title);
            // Folgt der Künstler nur dem Album, steht das schon oben.
            if (!(Same(before.Artist, old.Artist) && t.Artist == now.Artist)) Add(T($"Künstler von Titel {before.ShownNumber}"), before.Artist, t.Artist);
        }
        return list;
    }

    private static bool Same(string a, string b) => a.Trim().Equals(b.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Hält alte und neue Angaben fest, damit sich ein Versehen nachvollziehen lässt.</summary>
    public static void WriteLog(string root, IEnumerable<(string Folder, string Field, string Old, string New)> changes)
    {
        try
        {
            var folder = Directory.CreateDirectory(Importer.LogFolder(root)).FullName;
            Csv.Write(Path.Combine(folder, $"Bearbeitet {DateTime.Now:yyyy-MM-dd HH-mm-ss}.csv"),
                [[T("Ordner"), T("Feld"), T("Alt"), T("Neu")], .. changes.Select(c => new[] { c.Folder, c.Field, c.Old, c.New })]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
