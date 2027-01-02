using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;

using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

public static class CopyText
{
    /// <summary>
    /// Ein Rechtsklick auf irgendeinen Text bietet „Kopieren“ an, auch auf Beschriftungen und Knöpfe. Listen, Eingabefelder und
    /// markierbare Texte haben ihr eigenes Menü und kommen zuerst dran.
    /// </summary>
    public static void EverywhereElse()
    {
        InputElement.ContextRequestedEvent.AddClassHandler<TopLevel>((top, e) =>
        {
            if (e.Handled || e.Source is not Avalonia.Visual from || TextAt(top, from, e) is not { } text || top.Clipboard is not { } clipboard) return;
            var copy = new MenuItem { Header = T("Kopieren") };
            copy.Click += async (_, _) => await clipboard.SetTextAsync(Texts.Plain(text));
            var menu = new ContextMenu { Items = { copy } };
            e.Handled = true;
            menu.Open(from as Control ?? top);
        });
    }

    private static string? TextAt(TopLevel top, Avalonia.Visual from, ContextRequestedEventArgs e)
    {
        // Ein Text ist für die Maus nur dort, wo Buchstaben sind. Dazwischen trifft der Klick etwas anderes, oft nicht einmal den Behälter.
        bool Under(Avalonia.Visual v) => v is InputElement i && e.TryGetPosition(i, out var at) && new Avalonia.Rect(v.Bounds.Size).Contains(at);
        List<TextBlock> In(Avalonia.Visual area) => [.. area.GetSelfAndVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrWhiteSpace(Words(t)))];
        if (from.GetSelfAndVisualAncestors().OfType<Button>().FirstOrDefault() is { } button && In(button) is [var only]) return Words(only);
        // Was ein Rollbereich gerade verbirgt, ist nicht gemeint.
        return In(top).LastOrDefault(t => Under(t) && t.GetVisualAncestors().OfType<InputElement>().All(a => !a.ClipToBounds || Under(a))) is { } text ? Words(text) : null;
    }

    private static string? Words(TextBlock t) => t.Text ?? t.Inlines?.Text;

    /// <summary>Strg+C und Rechtsklick kopieren die gewählte Zeile. Die Liste selbst bleibt normal bedienbar.</summary>
    public static void Enable(ListBox list, Func<object, string> text, Func<object, string>? spoken = null)
    {
        async Task CopyAsync()
        {
            if (list.Chosen() is { Count: > 0 } items && TopLevel.GetTopLevel(list)?.Clipboard is { } clipboard) await clipboard.SetTextAsync(Texts.Plain(string.Join(Environment.NewLine, items.Select(text))));
        }
        var copy = new MenuItem { Header = T("Zeile kopieren") };
        copy.Click += async (_, _) => await CopyAsync();
        // Derselbe Text beschreibt die Zeile auch für Bildschirmleseprogramme.
        list.ContainerPrepared += (_, e) => { if (list.ItemsView.ElementAtOrDefault(e.Index) is { } item) Zugang.Benenne(e.Container, (spoken ?? text)(item)); };
        list.ContextMenu = new ContextMenu { Items = { copy } };
        list.KeyDown += async (_, e) =>
        {
            if (e.Key != Key.C || !e.KeyModifiers.HasFlag(KeyModifiers.Control)) return;
            e.Handled = true;
            await CopyAsync();
        };
    }
}
