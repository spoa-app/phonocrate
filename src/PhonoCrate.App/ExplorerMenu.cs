using Avalonia.Controls;
using Microsoft.Win32;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>
/// Der Eintrag „PhonoCrate“ im Kontextmenü des Windows Explorers, für Ordner und Musikdateien.
/// Windows startet je markierter Datei ein eigenes Programm. Jedes legt nur einen Auftrag ab, das laufende PhonoCrate holt sie gesammelt.
/// </summary>
public static class ExplorerMenu
{
    public const string Argument = "--explorer";
    public enum Act { Play, Edit, Import, Mp3 }
    public sealed record Order(Act Act, string Path);

    public static (Act Act, string Name)[] Entries => [(Act.Play, T("Abspielen")), (Act.Edit, T("Bearbeiten")), (Act.Import, T("In die Sammlung übernehmen")), (Act.Mp3, T("MP3 erstellen"))];

    private const string Classes = @"Software\Classes\", Entry = @"\shell\PhonoCrate";
    /// <summary>Dieselben Dateiarten stehen in Setup/PhonoCrate.nsi, damit auch die Deinstallation alles findet.</summary>
    public static readonly string[] Endings = [".flac", ".mp3", ".m4a", ".m4b", ".ogg", ".opus", ".wma", ".wav", ".aif", ".aiff", ".ape", ".wv"];
    private static IEnumerable<string> Places => Endings.Select(e => $@"{Classes}SystemFileAssociations\{e}{Entry}").Prepend($"{Classes}Directory{Entry}");

    /// <summary>Trägt das Menü ein oder entfernt es. Auch nach einem Umzug des Programms oder in einer neuen Sprache stimmt es danach wieder.</summary>
    public static void Set(bool on, string exe)
    {
        if (!OperatingSystem.IsWindows()) return;
        foreach (var place in Places)
        {
            if (!on) { Registry.CurrentUser.DeleteSubKeyTree(place, false); continue; }
            using var menu = Registry.CurrentUser.CreateSubKey(place);
            menu.SetValue("MUIVerb", "PhonoCrate");
            menu.SetValue("Icon", $"\"{exe}\",0");
            // Leer heißt: Die Einträge stehen darunter.
            menu.SetValue("SubCommands", "");
            menu.SetValue("MultiSelectModel", "Player");
            foreach (var ((act, name), i) in Entries.Select((e, i) => (e, i)))
            {
                using var verb = menu.CreateSubKey($@"shell\{i + 1}{act}");
                verb.SetValue("MUIVerb", name.Replace("&", "&&"));
                verb.SetValue("MultiSelectModel", "Player");
                using var command = verb.CreateSubKey("command");
                command.SetValue("", Command(exe, act));
            }
        }
    }

    public static string Command(string exe, Act act) => $"\"{exe}\" {Argument} {act.ToString().ToLowerInvariant()} \"%1\"";

    /// <summary>Der Auftrag aus der Befehlszeile, sonst null.</summary>
    public static Order? Parse(string[] args)
    {
        var i = Array.IndexOf(args, Argument);
        return i >= 0 && i + 2 < args.Length && Enum.TryParse<Act>(args[i + 1], true, out var act) && Path.IsPathFullyQualified(args[i + 2]) ? new(act, args[i + 2]) : null;
    }

    // ---- Übergabe ----

    private static string Inbox => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, "explorer");

    public static void Leave(Order order)
    {
        try
        {
            Directory.CreateDirectory(Inbox);
            var file = Path.Combine(Inbox, $"{Guid.NewGuid():N}");
            File.WriteAllText(file + ".neu", $"{order.Act}\n{order.Path}");
            // Erst mit dem richtigen Namen ist die Datei fertig.
            File.Move(file + ".neu", file + ".txt");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
    }

    /// <summary>Holt alle Aufträge ab. Was liegen geblieben ist, weil das Programm nicht starten konnte, verfällt nach fünf Minuten.</summary>
    public static List<Order> Collect()
    {
        var orders = new List<Order>();
        try
        {
            if (!Directory.Exists(Inbox)) return orders;
            foreach (var file in new DirectoryInfo(Inbox).EnumerateFiles().ToList())
            {
                var old = DateTime.UtcNow - file.LastWriteTimeUtc > TimeSpan.FromMinutes(5);
                if (file.Extension != ".txt" && !old) continue;
                var lines = old ? [] : File.ReadAllText(file.FullName).Split('\n', 2);
                file.Delete();
                if (lines.Length == 2 && Enum.TryParse<Act>(lines[0], out var act)) orders.Add(new(act, lines[1]));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
        return [.. orders.Distinct().OrderBy(o => o.Path, NaturalOrder.Instance)];
    }

    // ---- Ausführen ----

    private const int Most = 2000;

    public static async Task RunAsync(MainModel model, Window window, IReadOnlyList<Order> orders, Action<string> tell)
    {
        foreach (var group in orders.GroupBy(o => o.Act))
        {
            var paths = group.Select(o => o.Path).ToList();
            switch (group.Key)
            {
                case Act.Play:
                    var songs = await Task.Run(() => Songs(paths));
                    if (songs.Count == 0) tell(T("Hier liegen keine Musikdateien."));
                    else model.Player.Play(songs);
                    break;
                case Act.Import:
                    ImportWindow.Open(model, window, sources: await Task.Run(() => paths.Select(p => Directory.Exists(p) ? p : Path.GetDirectoryName(p)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList()));
                    break;
                case Act.Edit:
                    // Zwei offene Fassungen würden sich gegenseitig überschreiben.
                    if (EditWindow.Current is { } open) open.Activate();
                    else await AlbumDrop.OpenAsync(window, model, paths, tell);
                    break;
                case Act.Mp3:
                    var chosen = await Task.Run(() => Chosen(paths));
                    if (chosen.Count == 0) tell(AlbumDrop.Nothing);
                    else Mp3Window.Open(model, window, chosen);
                    break;
            }
        }
    }

    /// <summary>Ganze Alben zu den Ordnern, einzelne Titel zu den Dateien.</summary>
    public static List<(CollectionItem Item, int? Number)> Chosen(IReadOnlyList<string> paths)
    {
        var folders = AlbumDrop.Find([.. paths.Where(Directory.Exists)]);
        var files = paths.Where(File.Exists).ToList();
        var chosen = folders.Select(i => (i, (int?)null)).ToList();
        foreach (var item in AlbumDrop.Find(files).Where(i => folders.All(f => f.RecordPath != i.RecordPath)))
            chosen.AddRange(item.Record.Tracks.Where(t => t.Files.Any(f => files.Contains(Path.Combine(item.Folder, Path.GetFileName(f)), StringComparer.OrdinalIgnoreCase))).Select(t => (item, (int?)t.Number)));
        return chosen;
    }

    public static List<PlayItem> Songs(IReadOnlyList<string> paths)
    {
        IEnumerable<string> In(string path)
        {
            if (!Directory.Exists(path)) return File.Exists(path) ? [path] : [];
            var files = Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                .Where(f => Endings.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(Most).ToList();
            // Liegt ein Titel als FLAC und MP3 nebeneinander, spielt nur einer davon.
            return files.GroupBy(f => Path.ChangeExtension(f, null), StringComparer.OrdinalIgnoreCase).Select(g => g.OrderBy(f => Array.IndexOf(Endings, Path.GetExtension(f).ToLowerInvariant())).First()).OrderBy(f => f, NaturalOrder.Instance);
        }
        try { return [.. paths.SelectMany(In).Take(Most).Select(Song)]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    private static PlayItem Song(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        try
        {
            return Tagger.Read(path, TagLib.ReadStyle.Average, f => new PlayItem(path, f.Tag.FirstPerformer ?? "", string.IsNullOrWhiteSpace(f.Tag.Title) ? name : f.Tag.Title, f.Tag.Album ?? "", (int)(f.Properties?.Duration.TotalSeconds ?? 0)));
        }
        // Ohne lesbare Angaben spielt das Stück trotzdem, dann steht der Dateiname da.
        catch (Exception) { return new PlayItem(path, "", name); }
    }

    /// <summary>„2“ vor „10“, wie im Explorer.</summary>
    private sealed class NaturalOrder : IComparer<string>
    {
        public static readonly NaturalOrder Instance = new();
        private static readonly StringComparer Numeric = StringComparer.Create(System.Globalization.CultureInfo.CurrentCulture, System.Globalization.CompareOptions.NumericOrdering | System.Globalization.CompareOptions.IgnoreCase);
        public int Compare(string? a, string? b) => Numeric.Compare(a, b);
    }
}
