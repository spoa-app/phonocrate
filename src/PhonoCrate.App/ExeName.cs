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
            // Liegt dort schon eine gleich neue oder neuere Fassung, wird nur sie gestartet. Fremdes bleibt unberührt.
            var there = VersionOf(next);
            if (File.Exists(next) && there == null) return false;
            if (there == null || there < VersionOf(exe))
            {
                var part = next + ".neu";
                File.Copy(exe, part, true);
                File.Move(part, next, true);
            }
            var start = new ProcessStartInfo(next);
            foreach (var a in args) start.ArgumentList.Add(a);
            Process.Start(start);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { ErrorLog.Write(e); return false; }
        // Ab hier läuft das neue Programm. Was jetzt scheitert, ist nur eine Verknüpfung.
        Redirect(exe, next);
        return true;
    }

    /// <summary>Lässt Autostart und Verknüpfungen auf die neue Programmdatei zeigen.</summary>
    /// <param name="everyone">Verknüpfungen für alle Windows-Konten, dafür braucht es Administratorrechte.</param>
    public static void Redirect(string exe, string next, bool everyone = false)
    {
        if (!OperatingSystem.IsWindows()) return;
        try { Autostart.Redirect(exe, next); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(e); }
        // Windows kann an einer einzelnen Verknüpfung hängen bleiben. Das darf dieses Programm nicht am Beenden hindern.
        var links = new Thread(() =>
        {
            try { if (OperatingSystem.IsWindows()) RedirectShortcuts(exe, next, everyone); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
        }) { IsBackground = true };
        links.SetApartmentState(ApartmentState.STA);
        links.Start();
        links.Join(10_000);
    }

    /// <summary>Entfernt nach dem Umbenennen die Dateien mit dem alten Namen, sobald sie beendet sind. Klappt es nicht, versucht es der nächste Start wieder.</summary>
    public static async Task CleanUpAsync(string exe)
    {
        if (!Path.GetFileName(exe).Equals(Current, StringComparison.OrdinalIgnoreCase)) return;
        foreach (var name in new[] { Old, Path.ChangeExtension(Old, ".alt.exe") })
        {
            var old = Path.Combine(Path.GetDirectoryName(exe)!, name);
            for (var i = 1; VersionOf(old) is { } version && version <= VersionOf(exe); i++)
            {
                try { File.Delete(old); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    if (i == 30) { ErrorLog.Write(e); break; }
                    await Task.Delay(2000);
                }
            }
        }
    }

    /// <summary>Die Version einer Programmdatei von uns, sonst null.</summary>
    internal static Version? VersionOf(string file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            var info = FileVersionInfo.GetVersionInfo(file);
            return info.ProductName is "CD-Ripper" or "PhonoCrate" && Version.TryParse(info.FileVersion, out var v) ? v : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    [SupportedOSPlatform("windows")]
    private static void RedirectShortcuts(string from, string to, bool everyone)
    {
        string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var places = everyone ? [(Special(Environment.SpecialFolder.CommonDesktopDirectory), false), (Special(Environment.SpecialFolder.CommonStartMenu), true)] : new[]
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
