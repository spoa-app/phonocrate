using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Albumordner oder ihre Dateien aus dem Explorer auf ein Fenster ziehen, um sie zu bearbeiten.</summary>
public static class AlbumDrop
{
    public const int Most = 100;
    public static string Nothing => T("Hier liegt keine cd-info.json. Ältere Musik nimmst du zuerst in der Sammlung mit „Alte Musik übernehmen“ auf.");

    /// <param name="tell">Zeigt eine Meldung im Fenster.</param>
    public static void Enable(Window window, MainModel model, Action<string> tell)
    {
        DragDrop.SetAllowDrop(window, true);
        DragDrop.AddDragOverHandler(window, (_, e) => e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None);
        DragDrop.AddDropHandler(window, async (_, e) =>
        {
            // Die Daten gibt es nur, bis dieser Aufruf zurückkehrt, deshalb zuerst lesen.
            var paths = (e.DataTransfer.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
            if (paths.Count > 0) await OpenAsync(window, model, paths, tell);
        });
    }

    public static async Task OpenAsync(Window window, MainModel model, IReadOnlyList<string> paths, Action<string> tell)
    {
        if (!model.CanChange) { tell(T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.")); return; }
        List<CollectionItem> items;
        try { items = await Task.Run(() => Find(paths)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { tell(T($"Album nicht lesbar: {e.Message}")); return; }
        if (items.Count == 0) { tell(Nothing); return; }
        if (items.Count > Most) { tell(T($"Das sind mehr als {Most} Alben. Zieh weniger auf einmal hierher.")); return; }
        window.Activate();
        await new EditWindow(model, items).ShowDialog(window);
    }

    /// <summary>Zu jedem Ordner alle Alben darin, zu einzelnen Dateien die CD, zu der sie gehören.</summary>
    public static List<CollectionItem> Find(IReadOnlyList<string> paths)
    {
        var found = new List<CollectionItem>();
        foreach (var folder in paths.Where(Directory.Exists))
            found.AddRange(Directory.EnumerateFiles(folder, "cd-info*.json", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Take(Most + 1).Select(CollectionItem.Read).OfType<CollectionItem>());
        foreach (var files in paths.Where(File.Exists).GroupBy(p => Path.GetDirectoryName(p)!))
        {
            var here = AlbumRecord.FindIn(files.Key).Select(CollectionItem.Read).OfType<CollectionItem>().ToList();
            var named = here.Where(i => files.Any(f => f.Equals(i.RecordPath, StringComparison.OrdinalIgnoreCase)
                || i.Record.Tracks.Any(t => t.Files.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)))).ToList();
            // Cover und Protokoll allein sagen bei mehreren CDs im Ordner nicht, welche gemeint ist.
            found.AddRange(named.Count > 0 ? named : here);
        }
        return [.. found.DistinctBy(i => i.RecordPath, StringComparer.OrdinalIgnoreCase).OrderBy(i => i.Folder, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.DiscNumber)];
    }
}
