using System.Diagnostics;
using Microsoft.Win32;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zusammenspiel mit dem Setup-Programm, siehe Setup/PhonoCrate.nsi.</summary>
public static class Installation
{
    /// <summary>Damit ruft das Setup das frisch installierte Programm auf, wenn es eine entpackte Fassung ablöst. Dahinter steht deren Programmdatei.</summary>
    public const string TakeOverArgument = "--uebernehmen";
    /// <summary>Entfernt mit Administratorrechten eine alte Fassung aus einem geschützten Ordner wie „C:\Program Files“.</summary>
    public const string RemoveArgument = "--alte-entfernen";
    /// <summary>Rückgabe an das Setup: Die alte Fassung läuft noch.</summary>
    private const int StillRunning = 3;
    private const string Key = @"Software\PhonoCrate", UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\PhonoCrate", ChosenDatabase = "DatenbankordnerNeu", NewLanguage = "SpracheNeu";
    private static readonly string[] Subfolders = ["Lizenzen", "Datenschutz", "Sprachen"];
    private static readonly string[] DataFiles = ["sammlung.db", "nacharbeiten.json", "dvd-einstellungen.json", "fehler.log", "einstellungen.json"];

    /// <summary>Der Ordner für die Datenbank, der im Setup neu gewählt wurde, sonst null.</summary>
    public static string? ChosenDatabaseFolder => Chosen(ChosenDatabase);
    public static void ForgetChosenDatabaseFolder() => Forget(ChosenDatabase);

    /// <summary>Das Kürzel der Sprache, die im Setup neu gewählt wurde, sonst null.</summary>
    public static string? ChosenLanguage => Chosen(NewLanguage);
    public static void ForgetChosenLanguage() => Forget(NewLanguage);

    private static string? Chosen(string name)
    {
        if (!OperatingSystem.IsWindows()) return null;
        using var key = Registry.CurrentUser.OpenSubKey(Key);
        return key?.GetValue(name) as string;
    }

    private static void Forget(string name)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        key?.DeleteValue(name, false);
    }

    /// <summary>Merkt sich für das Setup die Sprache und wo Programm und Datenbank liegen, und hält nach einem Update die Version in der Windows-Liste der Apps aktuell.</summary>
    public static void Remember(string exe, string databaseFolder)
    {
        if (!OperatingSystem.IsWindows()) return;
        using (var key = Registry.CurrentUser.CreateSubKey(Key))
        {
            key.SetValue("Programm", exe);
            key.SetValue("Datenbankordner", databaseFolder);
            key.SetValue("Sprache", Texts.Language);
        }
        using var app = Registry.CurrentUser.OpenSubKey(UninstallKey, true);
        if (app?.GetValue("InstallLocation") is string folder && Same(folder, Path.GetDirectoryName(exe)!)) app.SetValue("DisplayVersion", OnlineData.Version);
    }

    /// <summary>Übernimmt Einstellungen neben der alten Programmdatei, Autostart und Verknüpfungen und entfernt dann die alten Programmdateien.</summary>
    public static int TakeOver(string oldExe, string exe)
    {
        var (from, to) = (Path.GetDirectoryName(Path.GetFullPath(oldExe))!, Path.GetDirectoryName(Path.GetFullPath(exe))!);
        if (Same(from, to) || ExeName.VersionOf(oldExe) == null) return 0;
        if (IsRunning(oldExe)) return StillRunning;
        CopyData(from, to);
        ExeName.Redirect(oldExe, exe);
        if (RemoveProgram(oldExe, to) || !OperatingSystem.IsWindows()) return 0;
        try
        {
            var start = new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" };
            start.ArgumentList.Add(RemoveArgument);
            start.ArgumentList.Add(oldExe);
            using var admin = Process.Start(start);
            admin?.WaitForExit();
        }
        // Wer die Nachfrage von Windows ablehnt, behält nur die alten Dateien. Benutzt wird schon die neue Fassung.
        catch (System.ComponentModel.Win32Exception e) { ErrorLog.Write(e); }
        return 0;
    }

    public static void RemoveAsAdmin(string oldExe, string exe)
    {
        if (ExeName.VersionOf(oldExe) == null || Same(Path.GetDirectoryName(Path.GetFullPath(oldExe))!, Path.GetDirectoryName(exe)!)) return;
        ExeName.Redirect(oldExe, exe, everyone: true);
        RemoveProgram(oldExe, Path.GetDirectoryName(exe)!);
    }

    private static bool IsRunning(string exe) => Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Any(p =>
    {
        try { return p.MainModule?.FileName is { } file && file.Equals(exe, StringComparison.OrdinalIgnoreCase); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { return false; }
    });

    /// <summary>Lagen die Einstellungen neben dem Programm, sollen sie dort auch bleiben. Die alten Dateien bleiben als Reserve liegen.</summary>
    private static void CopyData(string from, string to)
    {
        if (!File.Exists(Path.Combine(from, "einstellungen.json")) || File.Exists(Path.Combine(to, "einstellungen.json"))) return;
        foreach (var name in DataFiles.Where(n => File.Exists(Path.Combine(from, n)))) File.Copy(Path.Combine(from, name), Path.Combine(to, name), true);
    }

    /// <summary>Löscht nur Dateien, die auch das neue Programm mitbringt, und den Ordner, wenn er danach leer ist.</summary>
    /// <returns>False, wenn etwas davon nicht ging.</returns>
    private static bool RemoveProgram(string oldExe, string installed)
    {
        var folder = Path.GetDirectoryName(oldExe)!;
        var names = Directory.GetFiles(installed, "*.md").Concat(Directory.GetFiles(installed, "*.txt")).Select(f => Path.GetFileName(f)!)
            .Concat(Subfolders.Where(s => Directory.Exists(Path.Combine(installed, s))).SelectMany(s => Directory.GetFiles(Path.Combine(installed, s)).Select(f => Path.Combine(s, Path.GetFileName(f)))));
        var all = true;
        foreach (var file in names.Select(n => Path.Combine(folder, n)).Prepend(Path.ChangeExtension(oldExe, ".alt.exe")).Prepend(oldExe))
            try { if (File.Exists(file)) File.Delete(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { all = false; }
        foreach (var f in Subfolders.Select(s => Path.Combine(folder, s)).Append(folder))
            try { if (Directory.Exists(f) && !Directory.EnumerateFileSystemEntries(f).Any()) Directory.Delete(f); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { all = false; }
        return all;
    }

    private static bool Same(string a, string b) => Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);
}
