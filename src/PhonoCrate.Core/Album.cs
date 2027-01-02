namespace PhonoCrate.Core;

public sealed class TrackInfo
{
    /// <summary>Stelle auf der CD. Darüber gehören Titel, Datei und Prüfsumme zusammen, deshalb bleibt sie immer gleich.</summary>
    public int Number { get; set; }
    /// <summary>Von Hand vergebene Nummer für Tags und Dateinamen, falls sie von der Stelle auf der CD abweicht.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? OwnNumber { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public int ShownNumber => OwnNumber ?? Number;
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string? RecordingId { get; set; }
}

/// <summary>Wie sicher eine gefundene Ausgabe zur eingelegten CD gehört.</summary>
public enum Match { None, Weak, LengthsFit, DiscId }

/// <summary>Titelnummern mit oder ohne CD-Nummer davor. Auto richtet sich nach der Zahl der CDs.</summary>
public enum Numbering { Auto, Plain, WithDisc }

public sealed class AlbumInfo
{
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public string Year { get; set; } = "";
    public string Genre { get; set; } = "";
    public int DiscNumber { get; set; } = 1;
    public int DiscCount { get; set; } = 1;
    public string? ReleaseId { get; set; }
    public string? ReleaseGroupId { get; set; }
    public string Source { get; set; } = "";
    /// <summary>Die Seite, von der die Angaben stammen, wenn der Dienst einen Verweis darauf verlangt.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Page { get; set; }
    /// <summary>Kurze Beschreibung für die Auswahl, wenn mehrere Ausgaben passen.</summary>
    public string Description { get; set; } = "";
    /// <summary>So lesen Bildschirmleseprogramme die Auswahl der Editionen vor.</summary>
    public override string ToString() => Description;
    /// <summary>Von Hand, durch MusicBrainz oder die Art der Dateien festgelegt. Null heißt: Genre und Titel entscheiden.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Area? OwnArea { get; set; }
    [System.Text.Json.Serialization.JsonIgnore] public Area Area => Areas.Current.Of(this);
    [System.Text.Json.Serialization.JsonIgnore] public bool IsAudiobook => Area == Area.Audiobook;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string? Composer { get; set; }
    /// <summary>Wer das Hörbuch liest, bei mehreren durch Komma getrennt.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string? Narrator { get; set; }
    public Numbering Numbering { get; set; }
    public Match Match { get; set; }
    public List<TrackInfo> Tracks { get; set; } = [];
    /// <summary>Namen der Stücke im Datenteil der CD, meist Musikvideos.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public IReadOnlyList<string> DataTitles { get; set; } = [];

    public bool IsCompilation => Tracks.Any(t => t.Artist != "" && !t.Artist.Equals(Artist, StringComparison.OrdinalIgnoreCase));

    private const string UnknownArtist = "Unbekannter Künstler", UnknownTitle = "Unbekanntes Album";
    public bool IsUnknown => Texts.Is(Artist, UnknownArtist) && Texts.StartsWith(Title, UnknownTitle);

    public static AlbumInfo Unknown(Toc toc) => new()
    {
        Artist = T("Unbekannter Künstler"),
        // Die Kennung verhindert, dass zwei unbekannte CDs im selben Ordner landen.
        Title = $"{T("Unbekanntes Album")} {toc.FreedbId}",
        Source = T("keine Treffer"),
        Description = T("Ohne Titeldaten"),
        Tracks = toc.AllAudio.Select(t => new TrackInfo
        {
            Number = t.Number, Title = TocTrack.NameOf(t.Number), Artist = T("Unbekannter Künstler"),
        }).ToList(),
    };
}
