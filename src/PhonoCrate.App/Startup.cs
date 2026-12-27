using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Sorgt dafür, dass ein missglückter Start nie stumm bleibt: Er steht im Protokoll und als Meldung auf dem Bildschirm.</summary>
public static class Startup
{
    private static readonly Stopwatch Clock = Stopwatch.StartNew();
    private static volatile string _step = "Anfang";
    private static volatile bool _done;
    private static uint _mainThread;

    private static string Folder => Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!;
    /// <summary>Jeder Schritt der letzten Starts. Wird sofort geschrieben und bleibt deshalb auch nach einem gewaltsamen Ende erhalten.</summary>
    private static string LogPath => Path.Combine(Folder, "start.log");
    /// <summary>Momentaufnahme eines hängenden Programms. Sie zeigt, in welchem Baustein jeder Faden wartet, und verlässt den PC nicht.</summary>
    private static string DumpPath => Path.Combine(Folder, "haenger.dmp");
    private static string NoticeTitle => T("PhonoCrate startet noch");

    /// <summary>Wobei das Programm gerade ist.</summary>
    public static void Step(string name)
    {
        if (_mainThread == 0 || !OperatingSystem.IsWindows() || GetCurrentThreadId() == _mainThread) _step = name;
        if (Program.DemoMode) return;
        try
        {
            Directory.CreateDirectory(Folder);
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 200_000) File.Move(LogPath, LogPath + ".alt", true);
            File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {OnlineData.Version}  Prozess {Environment.ProcessId}  {Clock.ElapsedMilliseconds,6} ms  {name}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Das Fenster ist da.</summary>
    public static void Done()
    {
        if (_done) return;
        _done = true;
        Step("Fenster offen");
        SingleInstance.Ready();
        if (!OperatingSystem.IsWindows()) return;
        CloseNotice();
        // Die Überwachung läuft weiter: Ein Fenster, das nicht mehr antwortet, soll ebenfalls eine Spur hinterlassen.
        var answered = Environment.TickCount64;
        var reported = false;
        Background(() =>
        {
            while (true)
            {
                Avalonia.Threading.Dispatcher.UIThread.Post(() => Interlocked.Exchange(ref answered, Environment.TickCount64), Avalonia.Threading.DispatcherPriority.Input);
                Thread.Sleep(5_000);
                var silent = (Environment.TickCount64 - Interlocked.Read(ref answered)) / 1000;
                if (silent < 30) { reported = false; continue; }
                if (!reported) Report($"Das Fenster antwortet seit {silent} Sekunden nicht.");
                reported = true;
            }
        });
    }

    /// <summary>Beobachtet den Start vom Hintergrund aus. Dauert er zu lange, erfährt es erst der Benutzer, dann das Protokoll.</summary>
    public static void Watch()
    {
        if (!OperatingSystem.IsWindows()) return;
        _mainThread = GetCurrentThreadId();
        Background(() =>
        {
            Thread.Sleep(8_000);
            if (_done) return;
            if (!Program.Minimized)
                Background(() =>
                {
                    Say(T("PhonoCrate startet noch. Beim ersten Mal nach einem Update kann das dauern, zum Beispiel weil der Virenscanner das Programm prüft.\n\nBitte nicht noch einmal starten. Diese Meldung verschwindet, sobald das Fenster offen ist."), 0x40, NoticeTitle);
                });
            Thread.Sleep(1_000);
            // Das Fenster kann genau dazwischen aufgegangen sein.
            if (_done) { CloseNotice(); return; }
            Thread.Sleep(16_000);
            if (_done) { CloseNotice(); return; }
            Report($"Der Start dauert ungewöhnlich lange. Letzter Schritt: {_step}");
        });
    }

    public static void Failed(object error)
    {
        if (_done) return;
        _done = true;
        CloseNotice();
        Say(T($"PhonoCrate konnte nicht starten: {(error as Exception)?.Message ?? error.ToString()}\n\nEinzelheiten stehen in {ErrorLog.FilePath}"), 0x10);
    }

    /// <summary>Fragt, ob das andere, hängende Programm beendet werden soll, und tut es. Liefert true, wenn es beendet ist.</summary>
    public static bool EndHanging()
    {
        var others = Others();
        ErrorLog.Write($"Ein laufendes PhonoCrate reagiert nicht: {string.Join("; ", others.Select(Describe))}{Environment.NewLine}Letzte Schritte:{Environment.NewLine}{LastSteps()}");
        if (Say(T("PhonoCrate läuft schon, reagiert aber nicht. Vielleicht prüft es gerade der Virenscanner.\n\nBeenden und neu starten?"), 0x4 | 0x20) != 6) return false;
        var ended = true;
        foreach (var p in Others())
            try { p.Kill(); ended &= p.WaitForExit(10_000); }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException) { ErrorLog.Write(e); }
        if (ended) return true;
        ErrorLog.Write("Das hängende PhonoCrate ließ sich nicht beenden.");
        Say(T("Das hängende PhonoCrate lässt sich nicht beenden. Starte Windows neu und versuch es dann noch einmal."), 0x30);
        return false;
    }

    /// <summary>Hat ein anderes PhonoCrate ein Fenster, das antwortet?</summary>
    public static bool OtherResponds() => Others().Any(p =>
    {
        try { return p.MainWindowHandle != 0 && p.Responding; }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return false; }
    });

    private static List<Process> Others()
    {
        using var me = Process.GetCurrentProcess();
        return Process.GetProcessesByName(me.ProcessName).Where(p =>
        {
            try { return p.Id != me.Id && p.SessionId == me.SessionId; }
            catch (Exception e) when (e is Win32Exception or InvalidOperationException) { return false; }
        }).ToList();
    }

    private static string LastSteps()
    {
        try { return string.Join(Environment.NewLine, File.ReadLines(LogPath).TakeLast(25)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return "keine"; }
    }

    private static void Report(string text)
    {
        ErrorLog.Write($"{text}{Environment.NewLine}Letzte Schritte:{Environment.NewLine}{LastSteps()}");
        // Getrennt davon, falls auch diese Abfragen hängen bleiben.
        using var me = Process.GetCurrentProcess();
        ErrorLog.Write($"{Describe(me)}{Environment.NewLine}Fremde Bausteine im Programm: {Foreign(me)}");
        try
        {
            using var file = File.Create(DumpPath);
            // 0x1000: mit Startzeit und Rechenzeit je Faden, aber ohne den übrigen Arbeitsspeicher.
            var written = MiniDumpWriteDump(me.Handle, (uint)me.Id, file.SafeFileHandle, 0x1000, 0, 0, 0);
            ErrorLog.Write(written ? $"Momentaufnahme: {DumpPath}" : $"Keine Momentaufnahme: {Marshal.GetLastPInvokeErrorMessage()}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
    }

    /// <summary>Worauf der Prozess wartet. Rechnet er, wächst die Rechenzeit; wartet er, steht der Grund am Hauptfaden.</summary>
    private static string Describe(Process p)
    {
        try
        {
            p.Refresh();
            var threads = p.Threads.Cast<ProcessThread>().ToList();
            var own = p.Id == Environment.ProcessId;
            // Der Hauptfaden ist der erste, den Windows nennt.
            var main = (own ? threads.FirstOrDefault(t => t.Id == _mainThread) : null) ?? threads.FirstOrDefault();
            var state = main == null ? "unbekannt" : main.ThreadState == System.Diagnostics.ThreadState.Wait ? $"wartet ({main.WaitReason})" : main.ThreadState.ToString();
            return $"Prozess {p.Id}, gestartet {p.StartTime:HH:mm:ss}, Rechenzeit {p.TotalProcessorTime.TotalSeconds:0.0} s, {threads.Count} Fäden, Hauptfaden {state}, Fenster {(p.MainWindowHandle == 0 ? "keines" : "vorhanden")}";
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException) { return $"Prozess nicht abfragbar: {e.Message}"; }
    }

    /// <summary>Virenscanner und Grafikzusätze hängen eigene Bausteine in jedes Programm.</summary>
    private static string Foreign(Process p)
    {
        try
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return string.Join(", ", p.Modules.Cast<ProcessModule>()
                .Where(m => !m.FileName.StartsWith(windows + @"\WinSxS", StringComparison.OrdinalIgnoreCase) && !(m.FileVersionInfo.CompanyName ?? "").StartsWith("Microsoft"))
                .Select(m => $"{m.ModuleName} ({m.FileVersionInfo.CompanyName})"));
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException) { return e.Message; }
    }

    private static void Background(Action action) => new Thread(() => action()) { IsBackground = true }.Start();

    private static void CloseNotice()
    {
        if (!OperatingSystem.IsWindows()) return;
        var window = FindWindow("#32770", NoticeTitle);
        if (window != 0) PostMessage(window, 0x10, 0, 0);
    }

    private static int Say(string text, uint buttons, string title = "PhonoCrate")
    {
        if (!OperatingSystem.IsWindows()) return 0;
        return MessageBox(0, text, title, buttons | 0x10000);
    }

    [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(nint window, string text, string title, uint type);
    [DllImport("user32.dll", EntryPoint = "FindWindowW", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string type, string title);
    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool MiniDumpWriteDump(nint process, uint id, Microsoft.Win32.SafeHandles.SafeFileHandle file, uint type, nint exception, nint user, nint callback);
}
