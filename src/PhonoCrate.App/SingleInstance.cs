using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.App;

/// <summary>Hält das Programm je Einstellungsdatei einmalig. Zwei gleichzeitig würden um Laufwerke streiten und beide automatisch sichern.</summary>
public static class SingleInstance
{
    /// <summary>Kennzeichnet einen Neustart: Das vorige Programm beendet sich gerade noch.</summary>
    public const string RestartArgument = "--neustart";
    private static Mutex? _mutex;
    private static EventWaitHandle? _wake;

    /// <summary>Liefert false, wenn das Programm schon läuft. Dessen Fenster kommt dann nach vorn.</summary>
    public static bool Acquire(string settings, bool restart, bool quiet)
    {
        if (!OperatingSystem.IsWindows()) return true;
        var id = @"Local\PhonoCrate-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(settings.ToUpperInvariant())))[..16];
        try
        {
            _mutex = new Mutex(false, id);
            _wake = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-zeigen");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException) { ErrorLog.Write(e); return true; }
        if (Wait(restart ? 60_000 : 0)) return true;
        if (!quiet) { AllowSetForegroundWindow(-1); _wake.Set(); }
        // Vielleicht wurde es gerade geschlossen und ist gleich weg.
        return Wait(3000);
    }

    private static bool Wait(int milliseconds)
    {
        try { return _mutex!.WaitOne(milliseconds); }
        catch (AbandonedMutexException) { return true; }
    }

    /// <summary>Ruft die Aktion auf, wenn das Programm ein zweites Mal gestartet wurde.</summary>
    public static void OnSecondStart(Action action)
    {
        if (_wake != null) ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) => action(), null, Timeout.Infinite, false);
    }

    /// <summary>Beendet den Prozess spätestens nach zehn Sekunden, auch wenn ihn etwas festhält. Sonst bliebe er unsichtbar liegen und sperrte die Programmdatei.</summary>
    public static void EndSoon() => new Thread(() => { Thread.Sleep(10_000); End(); }) { IsBackground = true }.Start();

    public static void End() => Process.GetCurrentProcess().Kill();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int process);
}
