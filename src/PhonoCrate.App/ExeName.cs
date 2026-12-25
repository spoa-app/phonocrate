using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;

namespace PhonoCrate.App;

/// <summary>Wer von „CD-Ripper“ kommt, hat noch dessen Dateinamen. Beim nächsten Start wird daraus PhonoCrate.exe, samt Autostart und Verknüpfungen.</summary>
public static class ExeName
{
    private const string Old = "CD-Ripper.exe", Current = "PhonoCrate.exe";

    /// <summary>Legt das Programm unter dem neuen Namen ab und startet es. Liefert true, wenn sich dieses hier beenden soll.</summary>
    public static bool Move(string[] args)
    {
        if (!OperatingSystem.IsWindows() || Environment.ProcessPath is not { } exe || !Path.GetFileName(exe).Equals(Old, StringComparison.OrdinalIgnoreCase)) return false;
        var next = Path.Combine(Path.GetDirectoryName(exe)!, Current);
        try
        {
            // Eine andere Fassung unter diesem Namen wird nicht überschrieben.
            if (File.Exists(next)) { if (!SameFile(exe, next)) return false; }
            else
            {
                var part = next + ".neu";
                File.Copy(exe, part, true);
                File.Move(part, next);
            }
            var start = new ProcessStartInfo(next);
            foreach (var a in args) start.ArgumentList.Add(a);
            Process.Start(start);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { ErrorLog.Write(e); return false; }
        // Ab hier läuft das neue Programm. Was jetzt scheitert, ist nur eine Verknüpfung.
        try { Autostart.Redirect(exe, next); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(e); }
        RedirectShortcuts(exe, next);
        return true;
    }

    /// <summary>Entfernt nach dem Umbenennen die Datei mit dem alten Namen, sobald sie beendet ist.</summary>
    public static async Task CleanUpAsync(string exe)
    {
        if (!Path.GetFileName(exe).Equals(Current, StringComparison.OrdinalIgnoreCase)) return;
        var old = Path.Combine(Path.GetDirectoryName(exe)!, Old);
        for (var i = 0; i < 10; i++)
        {
            try
            {
                if (File.Exists(old) && !await Task.Run(() => SameFile(exe, old))) return;
                File.Delete(old);
                break;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(2000); }
        }
        await Core.AppUpdate.CleanUpAsync(old);
    }

    private static bool SameFile(string a, string b)
    {
        if (new FileInfo(a).Length != new FileInfo(b).Length) return false;
        using var x = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var y = new FileStream(b, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return System.Security.Cryptography.SHA256.HashData(x).AsSpan().SequenceEqual(System.Security.Cryptography.SHA256.HashData(y));
    }

    [SupportedOSPlatform("windows")]
    private static void RedirectShortcuts(string from, string to)
    {
        string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var places = new[]
        {
            (Special(Environment.SpecialFolder.DesktopDirectory), false),
            (Special(Environment.SpecialFolder.StartMenu), true),
            (Path.Combine(Special(Environment.SpecialFolder.ApplicationData), "Microsoft", "Internet Explorer", "Quick Launch"), true), // auch die Taskleiste
        };
        foreach (var (folder, deep) in places)
        {
            if (folder == "" || !Directory.Exists(folder)) continue;
            foreach (var link in Directory.EnumerateFiles(folder, "*.lnk", new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true }))
                try { Redirect(link, from, to); }
                catch (Exception e) when (e is COMException or IOException or UnauthorizedAccessException or ArgumentException) { ErrorLog.Write(e); }
        }
    }

    [SupportedOSPlatform("windows")]
    private static void Redirect(string file, string from, string to)
    {
        var link = (IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new("00021401-0000-0000-C000-000000000046"))!)!;
        try
        {
            ((IPersistFile)link).Load(file, 2); // lesen und schreiben
            var text = new StringBuilder(1024);
            link.GetPath(text, text.Capacity, 0, 0);
            if (!text.ToString().Equals(from, StringComparison.OrdinalIgnoreCase)) return;
            link.SetPath(to);
            text.Clear();
            link.GetIconLocation(text, text.Capacity, out var icon);
            if (text.ToString().Equals(from, StringComparison.OrdinalIgnoreCase)) link.SetIconLocation(to, icon);
            ((IPersistFile)link).Save(file, true);
        }
        finally { Marshal.FinalReleaseComObject(link); }
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, nint data, uint flags);
        void GetIDList(out nint list);
        void SetIDList(nint list);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, uint reserved);
        void Resolve(nint window, uint flags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
