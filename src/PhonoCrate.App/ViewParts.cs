using Avalonia;
using Avalonia.Controls;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Was sich in den Einstellungen unter „Ansicht“ ausblenden lässt. Ausgeblendet wird nur die Anzeige, die Funktion bleibt.</summary>
public sealed class ViewParts : AvaloniaObject
{
    public sealed record Part(string Id, string Name);

    /// <summary>Alle Teile nach Fenstern. Was zum Arbeiten nötig ist, steht nicht dabei und bleibt immer.</summary>
    public static (string Title, Part[] Parts)[] Groups =>
    [
        (T("Hauptfenster"),
        [
            new("main.cover", "Cover"), new("main.batch", T("Stapelbetrieb")), new("main.numbering", T("Nummerierung")), new("main.details", T("Herkunft und Kennung der CD")),
            new("main.barcode", T("Strichcode")), new("main.genre", T("Genre")), new("main.year", T("Jahr")), new("main.discs", T("Nummer dieser CD im Album")), new("main.area", T("Bereich")),
            new("main.narrator", T("Gelesen von")), new("main.artists", $"{T("Titel")}: {T("Künstler")}"), new("main.length", $"{T("Titel")}: {T("Länge")}"),
            new("main.folder", T("Ordner öffnen")), new("main.retag", T("Neu taggen")), new("main.read", T("CD einlesen")), new("main.dvd", "DVD"),
        ]),
        (T("Sammlung"),
        [
            new("col.area", T("Bereich")), new("col.view", T("Ansicht")), new("col.year", T("Jahr")), new("col.check", $"{T("Ohne Cover")}, {T("Unvollständig")} …"), new("col.order", T("Reihenfolge")), new("col.compact", T("Kompakt")),
            new("col.twice", T("Doppelte vergleichen")), new("col.spellings", T("Schreibweisen")), new("col.playlists", T("Wiedergabelisten")), new("col.more", T("Weitere Aktionen")), new("col.backup", T("Sammlung sichern")), new("col.all", T("Alle markieren")),
            new("col.queue", T("Zur Warteschlange")), new("col.enlist", T("Zur Wiedergabeliste")), new("col.edit", T("Bearbeiten")), new("col.retag", T("Neu taggen")), new("col.mp3", T("MP3 erstellen")), new("col.device", T("Auf Stick oder Handy")),
            new("col.web", T("Im Browser hören")), new("col.folder", T("Ordner öffnen")), new("col.genre", T("Genre")), new("col.narrator", T("Gelesen von")), new("col.videos", T("Musikvideos")), new("col.facts", $"{T("Qualität")}, {T("Ordner")}"),
        ]),
        (T("Abspielen"),
        [
            new("player.meter", T("Anzeige zur Musik")), new("player.equalizer", T("Equalizer")), new("player.same", T("Gleiche Lautstärke für alle Stücke")), new("player.shuffle", T("Zufall")), new("player.repeat", T("Wiederholen")),
            new("player.queue", T("Warteschlange")), new("player.volume", T("Lautstärke")),
        ]),
    ];

    /// <summary>Spalten als Eigenschaft, damit sich auch die Spalten in einer Vorlage binden lassen.</summary>
    public static readonly AttachedProperty<string> ColumnsProperty = AvaloniaProperty.RegisterAttached<ViewParts, Grid, string>("Columns", "");
    public static string GetColumns(Grid g) => g.GetValue(ColumnsProperty);
    public static void SetColumns(Grid g, string columns) => g.SetValue(ColumnsProperty, columns);
    static ViewParts() => ColumnsProperty.Changed.AddClassHandler<Grid>((g, e) => { if (e.NewValue is string { Length: > 0 } s) g.ColumnDefinitions = new(s); });
}
