using Avalonia.Controls;

namespace PhonoCrate.App;

/// <summary>
/// Die Markierung einer Liste, gelesen und gesetzt über Selection. SelectedItems ist dafür nicht zuverlässig:
/// Wird die Liste neu gefüllt, während die Maustaste gedrückt ist, behält es alte Einträge für immer.
/// </summary>
public static class Picks
{
    public static List<object> Chosen(this ListBox list) => [.. list.Selection.SelectedItems.OfType<object>()];

    /// <summary>Markiert genau diese Einträge.</summary>
    public static void Choose(this ListBox list, IEnumerable<object> items)
    {
        var wanted = items.ToHashSet();
        list.Selection.BeginBatchUpdate();
        try
        {
            list.Selection.Clear();
            for (var i = 0; i < list.ItemCount; i++) if (list.Items[i] is { } item && wanted.Contains(item)) list.Selection.Select(i);
        }
        finally { list.Selection.EndBatchUpdate(); }
    }
}
