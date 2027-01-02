using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Ein Bild aus dem Browser oder dem Explorer auf die Coverfläche ziehen oder mit Strg+V einfügen.</summary>
public static class CoverDrop
{
    /// <param name="ready">Ob gerade ein Cover gewählt werden kann.</param>
    /// <param name="over">Zeigt, dass das Bild hier abgelegt werden kann.</param>
    public static void Enable(Window window, Control place, Func<bool> ready, Action<bool> over, Action<Cover> use, Action<string> tell)
    {
        DragDrop.SetAllowDrop(place, true);
        void Over(object? s, DragEventArgs e)
        {
            // Ordner und Musikdateien bekommt das Fenster, auch wenn sie hier landen.
            if (!IsPicture(e.DataTransfer)) { over(false); return; }
            e.Handled = true;
            e.DragEffects = ready() ? DragDropEffects.Copy : DragDropEffects.None;
            over(ready());
        }
        DragDrop.AddDragEnterHandler(place, Over);
        DragDrop.AddDragOverHandler(place, Over);
        DragDrop.AddDragLeaveHandler(place, (_, _) => over(false));
        DragDrop.AddDropHandler(place, async (_, e) =>
        {
            over(false);
            if (!IsPicture(e.DataTransfer)) return;
            e.Handled = true;
            if (!ready()) return;
            // Die Daten gibt es nur, bis dieser Aufruf zurückkehrt, deshalb zuerst lesen.
            Task<Cover?> read;
            try { read = CoverFile.FromDropAsync(e.DataTransfer); }
            catch (Exception x) when (Expected(x)) { read = Task.FromException<Cover?>(x); }
            await TakeAsync(read, T("Bitte ein Bild im Format JPG, PNG, GIF oder WebP wählen."), ready, use, tell);
        });
        window.AddHandler(InputElement.KeyDownEvent, async (_, e) =>
        {
            if (e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control || !place.IsEffectivelyVisible || !ready() || window.Clipboard is not { } clipboard) return;
            var typing = e.Source is TextBox;
            // Im Textfeld geht kopierter Text vor.
            try { if (typing && !string.IsNullOrEmpty(await clipboard.TryGetTextAsync())) return; }
            catch (Exception x) when (Expected(x)) { return; }
            await TakeAsync(CoverFile.FromClipboardAsync(clipboard), typing ? "" : T("In der Zwischenablage ist kein Bild."), ready, use, tell);
        }, RoutingStrategies.Bubble, true);
    }

    private static async Task TakeAsync(Task<Cover?> read, string nothing, Func<bool> ready, Action<Cover> use, Action<string> tell)
    {
        try
        {
            if (await read is { } cover) { if (ready()) use(cover); }
            else if (nothing != "") tell(nothing);
        }
        catch (Exception e) when (Expected(e)) { tell(T($"Bild lässt sich nicht öffnen: {e.Message}")); }
    }

    private static bool Expected(Exception e) => e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or COMException or TimeoutException or HttpRequestException or OperationCanceledException;

    /// <summary>Eine einzelne Bilddatei oder etwas aus dem Browser.</summary>
    private static bool IsPicture(IDataTransfer data)
    {
        if (!CoverFile.CanDrop(data)) return false;
        // Die Datei eines Browsers wird erst beim Ablegen angefasst.
        if (CoverFile.FromBrowser(data)) return true;
        return data.TryGetFiles() is [IStorageFile file] && (file.TryGetLocalPath() is not { } path || CoverFile.HasEnding(path));
    }
}
