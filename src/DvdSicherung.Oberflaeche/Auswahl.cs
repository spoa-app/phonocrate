using Avalonia.Platform.Storage;

namespace DvdSicherung.Oberflaeche;

/// <summary>Die Auswahlfenster von Windows, ohne dass ein Fehler darin das Programm beendet.</summary>
public static class Auswahl
{
    /// <summary>Hierhin geht der genaue Fehler, falls die Auswahl scheitert.</summary>
    public static Action<Exception>? Fehler { get; set; }

    public static Task<Wahlergebnis> OrdnerAsync(this IStorageProvider s, FolderPickerOpenOptions o) => Versuche(async () => await s.OpenFolderPickerAsync(o));
    public static Task<Wahlergebnis> DateiAsync(this IStorageProvider s, FilePickerOpenOptions o) => Versuche(async () => await s.OpenFilePickerAsync(o));
    public static Task<Wahlergebnis> SpeichernAsync(this IStorageProvider s, FilePickerSaveOptions o) => Versuche(async () => await s.SaveFilePickerAsync(o) is { } f ? [f] : []);

    /// <summary>
    /// Avalonia wirft einen Fehler, wenn der gewählte Ordner im selben Moment nicht erreichbar ist,
    /// zum Beispiel weil er im Auswahlfenster gerade erst angelegt und umbenannt wurde oder das NAS noch aufwacht.
    /// </summary>
    private static async Task<Wahlergebnis> Versuche(Func<Task<IEnumerable<IStorageItem>>> auswahl)
    {
        try { return new((await auswahl()).Select(i => i.TryGetLocalPath()).OfType<string>().ToList(), ""); }
        catch (Exception e)
        {
            Fehler?.Invoke(e);
            return new([], T("Windows konnte die Auswahl nicht übergeben. Versuch es noch einmal oder tipp den Pfad ein."));
        }
    }
}

/// <param name="Pfade">Leer, wenn nichts gewählt wurde.</param>
/// <param name="Problem">Leer, wenn alles geklappt hat.</param>
public sealed record Wahlergebnis(List<string> Pfade, string Problem)
{
    public string? Pfad => Pfade.FirstOrDefault();
}
