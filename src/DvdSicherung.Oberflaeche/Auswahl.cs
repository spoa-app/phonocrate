using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace DvdSicherung.Oberflaeche;

/// <summary>Die Auswahlfenster von Windows, ohne dass ein Fehler oder ein Stillstand darin das Programm mitreißt.</summary>
public static class Auswahl
{
    /// <summary>Hierhin geht der genaue Fehler, falls die Auswahl scheitert.</summary>
    public static Action<Exception>? Fehler { get; set; }

    /// <param name="start">In diesem Ordner geht die Auswahl auf, falls er antwortet.</param>
    public static Task<Wahlergebnis> OrdnerAsync(this TopLevel t, FolderPickerOpenOptions o, string? start = null) =>
        Versuche(t, Wahlart.Ordner, o, start, async s => await s.OpenFolderPickerAsync(o));
    public static Task<Wahlergebnis> DateiAsync(this TopLevel t, FilePickerOpenOptions o, string? start = null) =>
        Versuche(t, Wahlart.Datei, o, start, async s => await s.OpenFilePickerAsync(o));
    public static Task<Wahlergebnis> SpeichernAsync(this TopLevel t, FilePickerSaveOptions o, string? start = null) =>
        Versuche(t, Wahlart.Speichern, o, start, async s => await s.SaveFilePickerAsync(o) is { } f ? [f] : []);

    private static Task<Wahlergebnis> Versuche(TopLevel t, Wahlart art, PickerOptions o, string? start, Func<IStorageProvider, Task<IEnumerable<IStorageItem>>> sonst) => FangeAsync(async () =>
    {
        if (OperatingSystem.IsWindows() && t is Window fenster) return await ZeigeAsync(fenster, new Fensterwahl(art, o, start));
        return new((await sonst(t.StorageProvider)).Select(i => i.TryGetLocalPath()).OfType<string>().ToList(), "");
    });

    /// <summary>Macht aus einem Fehler in der Auswahl eine Meldung.</summary>
    public static async Task<Wahlergebnis> FangeAsync(Func<Task<Wahlergebnis>> auswahl)
    {
        try { return await auswahl(); }
        catch (Exception e)
        {
            Fehler?.Invoke(e);
            return new([], T("Windows konnte die Auswahl nicht übergeben. Versuch es noch einmal oder tipp den Pfad ein."));
        }
    }

    /// <summary>Sperrt das Fenster, solange die Auswahl offen ist. Steckt sie fest, erscheint ein Hinweis, mit dem es auch ohne sie weitergeht.</summary>
    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task<Wahlergebnis> ZeigeAsync(Window fenster, Fensterwahl wahl)
    {
        var aufgeben = new TaskCompletionSource();
        Window? hinweis = null;
        void NachVorn(object? s, EventArgs e) => wahl.NachVorn();
        void Taste(object? s, KeyEventArgs e) => e.Handled = true;
        void Zu(object? s, EventArgs e) => aufgeben.TrySetResult();
        var inhalt = fenster.Content as Control;
        inhalt?.IsHitTestVisible = false;
        fenster.Activated += NachVorn;
        fenster.Closed += Zu;
        fenster.AddHandler(InputElement.KeyDownEvent, Taste, RoutingStrategies.Tunnel);
        try
        {
            var gelegt = false;
            var gut = Environment.TickCount64;
            while (await Task.WhenAny(wahl.Ergebnis, aufgeben.Task, Task.Delay(100)) is var fertig && fertig != wahl.Ergebnis)
            {
                if (fertig == aufgeben.Task)
                {
                    wahl.GibAuf();
                    Fehler?.Invoke(new TimeoutException("Das Auswahlfenster von Windows hat nicht geantwortet."));
                    return new([], T("Windows konnte die Auswahl nicht öffnen. Vielleicht antwortet ein Laufwerk nicht. Tipp den Pfad ein."));
                }
                if (!wahl.Steckt)
                {
                    gut = Environment.TickCount64;
                    hinweis?.Close();
                    hinweis = null;
                    if (!gelegt && fenster.TryGetPlatformHandle() is { } h) wahl.Mittig(h.Handle);
                    gelegt = true;
                }
                else if (hinweis == null && Environment.TickCount64 - gut > 2_500)
                {
                    hinweis = Hinweis(aufgeben);
                    hinweis.Show(fenster);
                }
            }
            return new(await wahl.Ergebnis, "");
        }
        finally
        {
            hinweis?.Close();
            fenster.Activated -= NachVorn;
            fenster.Closed -= Zu;
            fenster.RemoveHandler(InputElement.KeyDownEvent, Taste);
            inhalt?.IsHitTestVisible = true;
            fenster.Activate();
        }
    }

    /// <summary>Erscheint, wenn das Auswahlfenster auf sich warten lässt.</summary>
    public static Window Hinweis(TaskCompletionSource aufgeben)
    {
        var text = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Text = T("Windows öffnet die Auswahl noch. Das dauert, wenn ein Laufwerk nicht antwortet, zum Beispiel ein getrenntes Netzlaufwerk.\n\nDu kannst weiter warten oder den Pfad eintippen.") };
        var knopf = new Button { Content = T("Nicht länger warten"), HorizontalAlignment = HorizontalAlignment.Right, IsCancel = true };
        knopf.Click += (_, _) => aufgeben.TrySetResult();
        Zugang.Meldung(text);
        return new()
        {
            Title = T("Auswahl wird geöffnet"), Width = 440, SizeToContent = SizeToContent.Height, CanResize = false, ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel { Margin = new Thickness(16), Spacing = 16, Children = { text, knopf } },
        };
    }
}

/// <param name="Pfade">Leer, wenn nichts gewählt wurde.</param>
/// <param name="Problem">Leer, wenn alles geklappt hat.</param>
public sealed record Wahlergebnis(List<string> Pfade, string Problem)
{
    public string? Pfad => Pfade.FirstOrDefault();
}
