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
    private static readonly List<Mutex> Held = [];
    private static readonly List<EventWaitHandle> Wakes = [];
    private static readonly List<EventWaitHandle> Opened = [];

    /// <summary>Liefert false, wenn das Programm schon läuft. Dessen Fenster kommt dann nach vorn.</summary>
    public static bool Acquire(string settings, bool restart, bool quiet)
    {
        if (!OperatingSystem.IsWindows()) return true;
        // Beim ersten Start mit umbenanntem Ordner gilt der alte Pfad neben dem neuen, sonst liefen kurz zwei Programme.
        return new[] { settings, PhonoCrate.Core.Folders.Renamed(settings) }.Distinct(StringComparer.OrdinalIgnoreCase).All(s => AcquireOne(s, restart, quiet));
    }

    private static bool AcquireOne(string settings, bool restart, bool quiet)
    {
        var id = @"Local\PhonoCrate-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(settings.ToUpperInvariant())))[..16];
        Mutex mutex;
        EventWaitHandle wake, opened;
        try
        {
            mutex = new Mutex(false, id);
            wake = new EventWaitHandle(false, EventResetMode.AutoReset, id + "-zeigen");
            opened = new EventWaitHandle(false, EventResetMode.ManualReset, id + "-offen");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException) { ErrorLog.Write(e); return true; }
        Held.Add(mutex);
        Wakes.Add(wake);
        Opened.Add(opened);
        if (Wait(mutex, restart ? 60_000 : 0)) { opened.Reset(); return true; }
        if (!quiet) { AllowSetForegroundWindow(-1); wake.Set(); }
        // Es kann gerade noch starten oder sich beenden, beides darf eine Weile dauern. Erst danach gilt es als hängend.
        for (var i = 0; i < 20; i++)
        {
            if (Wait(mutex, 1500)) { opened.Reset(); return true; }
            if (quiet && i > 0) return false;
            if (opened.WaitOne(0) && Startup.OtherResponds()) return false;
        }
        if (!Startup.EndHanging() || !Wait(mutex, 3000)) return false;
        opened.Reset();
        return true;
    }

    /// <summary>Sagt einem zweiten Start, dass das Fenster dieses Programms offen ist.</summary>
    public static void Ready() { foreach (var o in Opened) o.Set(); }

    private static bool Wait(Mutex mutex, int milliseconds)
    {
        try { return mutex.WaitOne(milliseconds); }
        catch (AbandonedMutexException) { return true; }
    }

    /// <summary>Ruft die Aktion auf, wenn das Programm ein zweites Mal gestartet wurde.</summary>
    public static void OnSecondStart(Action action)
    {
        foreach (var wake in Wakes) ThreadPool.RegisterWaitForSingleObject(wake, (_, _) => action(), null, Timeout.Infinite, false);
    }

    /// <summary>Beendet den Prozess spätestens nach zehn Sekunden, auch wenn ihn etwas festhält. Sonst bliebe er unsichtbar liegen und sperrte die Programmdatei.</summary>
    public static void EndSoon() => new Thread(() => { Thread.Sleep(10_000); End(); }) { IsBackground = true }.Start();

    public static void End() => Process.GetCurrentProcess().Kill();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int process);
}
