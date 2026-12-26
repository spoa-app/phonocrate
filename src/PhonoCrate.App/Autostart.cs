using Microsoft.Win32;

namespace PhonoCrate.App;

/// <summary>Trägt das Programm in den Autostart des Windows-Kontos ein.</summary>
public static class Autostart
{
    public const string Argument = "--minimiert";
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "PhonoCrate", OldName = "CD-Ripper";
    private static string Command => $"\"{Environment.ProcessPath}\" {Argument}";

    public static bool Enabled
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue(Name) != null;
        }
    }

    /// <summary>Übernimmt den Eintrag von früher, als das Programm „CD-Ripper“ hieß, und zeigt damit auf diese EXE.</summary>
    public static void TakeOver()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        if (key?.GetValue(OldName) == null) return;
        key.SetValue(Name, Command);
        key.DeleteValue(OldName, false);
    }

    /// <summary>Wer den Programmordner von Hand umbenennt, hätte sonst einen Autostart ins Leere.</summary>
    public static void Repair()
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        if (key?.GetValue(Name) is string command && command.Split('"') is [_, var exe, ..] && !File.Exists(exe)) key.SetValue(Name, Command);
    }

    /// <summary>Zeigt nach dem Umbenennen der EXE auf den neuen Namen.</summary>
    public static void Redirect(string from, string to)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.OpenSubKey(Key, true);
        foreach (var name in new[] { Name, OldName })
            if (key?.GetValue(name) is string command && command.Contains(from, StringComparison.OrdinalIgnoreCase))
                key.SetValue(name, command.Replace(from, to, StringComparison.OrdinalIgnoreCase));
    }

    public static void Set(bool enabled)
    {
        if (!OperatingSystem.IsWindows()) return;
        using var key = Registry.CurrentUser.CreateSubKey(Key);
        if (enabled) key.SetValue(Name, Command);
        else key.DeleteValue(Name, false);
    }
}
