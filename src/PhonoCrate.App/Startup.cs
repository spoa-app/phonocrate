using System.Diagnostics;
using System.Runtime.InteropServices;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Sorgt dafür, dass ein missglückter Start nie stumm bleibt: Er steht im Fehlerprotokoll und als Meldung auf dem Bildschirm.</summary>
public static class Startup
{
    private static volatile string _step = "Anfang";
    private static volatile bool _done;

    /// <summary>Wobei das Programm gerade ist. Steht im Protokoll, wenn der Start hängen bleibt.</summary>
    public static void Step(string name) => _step = name;
    public static void Done() => _done = true;

    /// <summary>Schreibt nach einer halben Minute ohne Fenster ins Protokoll, woran es hängt.</summary>
    public static void Watch() => new Thread(() =>
    {
        Thread.Sleep(30_000);
        if (!_done) ErrorLog.Write($"Der Start dauert ungewöhnlich lange. Letzter Schritt: {_step}");
    }) { IsBackground = true }.Start();

    public static void Failed(object error)
    {
        if (_done) return;
        _done = true;
        Say(T($"PhonoCrate konnte nicht starten: {(error as Exception)?.Message ?? error.ToString()}\n\nEinzelheiten stehen in {ErrorLog.FilePath}"), 0x10);
    }

    /// <summary>Fragt, ob ein laufendes Programm ohne Fenster beendet werden soll, und tut es. Liefert true, wenn es beendet ist.</summary>
    public static bool EndHanging()
    {
        var others = Others();
        // Ein Fenster, das antwortet, kommt nach vorn. Dann ist alles in Ordnung.
        if (others.Count == 0 || others.Any(p => p.MainWindowHandle != 0 && p.Responding)) return false;
        if (Say(T("PhonoCrate läuft schon, reagiert aber nicht. Vielleicht prüft es gerade der Virenscanner.\n\nBeenden und neu starten?"), 0x4 | 0x20) != 6) return false;
        foreach (var p in others)
            try { p.Kill(); p.WaitForExit(5000); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { ErrorLog.Write(e); }
        return true;
    }

    private static List<Process> Others()
    {
        using var me = Process.GetCurrentProcess();
        return Process.GetProcessesByName(me.ProcessName).Where(p => p.Id != me.Id && p.SessionId == me.SessionId).ToList();
    }

    private static int Say(string text, uint buttons)
    {
        if (!OperatingSystem.IsWindows()) return 0;
        return MessageBox(0, text, "PhonoCrate", buttons | 0x10000);
    }

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(nint window, string text, string title, uint type);
}
