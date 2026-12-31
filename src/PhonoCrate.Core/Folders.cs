namespace PhonoCrate.Core;

/// <summary>Bis 0.12.0 hieß das Programm CD-Ripper. Seine Ordner bekommen beim Start den neuen Namen. Geht das gerade nicht, wird der alte weiter benutzt.</summary>
public static class Folders
{
    private const string Name = "PhonoCrate";
    private static string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);

    /// <summary>Alter und neuer Ordner für Einstellungen, ffmpeg und gerippte CDs. Den Musikordner hat nur 0.15.0 umbenannt.</summary>
    private static readonly (string Old, string New)[] Own =
        [.. new[] { (Special(Environment.SpecialFolder.ApplicationData), "CdRipper"), (Special(Environment.SpecialFolder.LocalApplicationData), "CdRipper"), (Special(Environment.SpecialFolder.MyMusic), "CD-Ripper") }
            .Where(p => p.Item1 != "").Select(p => (Path.Combine(p.Item1, p.Item2), Path.Combine(p.Item1, Name)))];

    /// <summary>Der Ordner mit dem neuen Namen, außer es gibt nur den mit dem alten.</summary>
    public static string Pick(string parent, string name, string oldName)
    {
        var (current, old) = (Path.Combine(parent, name), Path.Combine(parent, oldName));
        return !Directory.Exists(current) && Directory.Exists(old) ? old : current;
    }

    /// <summary>Benennt die Ordner des Programms um. Der Musikordner behält seinen Namen: Andere Programme kennen ihn, und Virenscanner schützen ihn oft vor Änderungen. Muss laufen, bevor daraus etwas geöffnet ist.</summary>
    /// <returns>Was nicht ging. Der nächste Start versucht es wieder.</returns>
    public static List<Exception> Rename()
    {
        var problems = new List<Exception>();
        foreach (var (old, current) in Own.Where(f => !f.Old.StartsWith(Special(Environment.SpecialFolder.MyMusic) + Path.DirectorySeparatorChar)))
            try { Rename(old, current); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problems.Add(e); }
        return problems;
    }

    /// <summary>Gibt es unter dem neuen Namen schon etwas, bleibt beides, wie es ist.</summary>
    public static bool Rename(string old, string current)
    {
        if (!Directory.Exists(old)) return false;
        if (Directory.Exists(current))
        {
            if (Directory.EnumerateFileSystemEntries(current).Any()) return false;
            Directory.Delete(current);
        }
        Directory.Move(old, current);
        return true;
    }

    /// <summary>Ein gespeicherter Pfad, der noch in einen inzwischen umbenannten Ordner zeigt, mit dem neuen Namen.</summary>
    public static string Current(string path) => Current(path, Own);

    public static string Current(string path, IEnumerable<(string Old, string New)> folders)
    {
        foreach (var (old, current) in folders)
            if (IsIn(path, old) && !Directory.Exists(old) && Directory.Exists(current)) return current + path[old.Length..];
        return path;
    }

    /// <summary>Der Pfad, den eine Datei nach dem Umbenennen hat, ob es schon geschehen ist oder nicht.</summary>
    public static string Renamed(string path) => Own.Where(f => IsIn(path, f.Old)).Select(f => f.New + path[f.Old.Length..]).FirstOrDefault(path);

    /// <summary>Antwortet der Ordner binnen zehn Sekunden? Windows selbst wartet bei einem abgebrochenen Netzlaufwerk viel länger.</summary>
    public static bool Reachable(string folder) => Task.Run(() => Directory.Exists(folder)) is var t && t.Wait(10_000) && t.Result;

    /// <summary>Fragt nur Windows nach der Art des Laufwerks, nicht das Laufwerk selbst.</summary>
    public static bool IsNetwork(string folder) => folder.StartsWith(@"\\")
        || OperatingSystem.IsWindows() && folder is [>= 'A' and <= 'Z' or >= 'a' and <= 'z', ':', ..] && new DriveInfo(folder[..1]).DriveType == DriveType.Network;

    /// <summary>Liegt der Pfad auf einem Server, der zu keinem dieser Ordner gehört? Windows meldet sich an einem Server von selbst an, deshalb öffnet das Programm dort nichts, nur weil es in einer Liste steht.</summary>
    public static bool IsForeignServer(string path, params IEnumerable<string> own) => Server(path) is { } server && !own.Any(o => server.Equals(Server(o), StringComparison.OrdinalIgnoreCase));

    private static string? Server(string path)
    {
        path = path.Replace('/', '\\');
        if (!path.StartsWith(@"\\")) return null;
        if (path.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase) || path.StartsWith(@"\\.\UNC\", StringComparison.OrdinalIgnoreCase)) path = @"\\" + path[8..];
        return path[2..].Split('\\')[0];
    }

    public static bool Same(string a, string b) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)).Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    private static bool IsIn(string path, string folder) =>
        path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && (path.Length == folder.Length || path[folder.Length] is '\\' or '/');
}
