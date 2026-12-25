using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace PhonoCrate.App;

public static class CopyText
{
    /// <summary>Strg+C und Rechtsklick kopieren die gewählte Zeile. Die Liste selbst bleibt normal bedienbar.</summary>
    public static void Enable(ListBox list, Func<object, string> text)
    {
        async Task CopyAsync()
        {
            if (list.SelectedItems is { Count: > 0 } items && TopLevel.GetTopLevel(list)?.Clipboard is { } clipboard) await clipboard.SetTextAsync(string.Join(Environment.NewLine, items.OfType<object>().Select(text)));
        }
        var copy = new MenuItem { Header = T("Zeile kopieren") };
        copy.Click += async (_, _) => await CopyAsync();
        list.ContextMenu = new ContextMenu { Items = { copy } };
        list.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.C || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
            e.Handled = true;
            await CopyAsync();
        };
    }
}
