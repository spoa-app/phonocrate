using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Rendering.Composition;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

public static class Program
{
    public static bool DemoMode { get; private set; }
    /// <summary>Automatisches Sichern auch in der Demo, zum Ausprobieren.</summary>
    public static bool ForceBackup { get; private set; }
    /// <summary>Vom Autostart geöffnet.</summary>
    public static bool Minimized { get; private set; }
    /// <summary>Demo mit einer CD, die erst über Künstler und Album gefunden wird.</summary>
    public static bool DemoUnknown { get; private set; }
    /// <summary>Albumordner, der gleich beim Start zum Taggen geöffnet wird.</summary>
    public static string? RetagFolder { get; private set; }
    public static string SettingsPath { get; private set; } = Settings.DefaultPath;

    /// <summary>Zeigt einen unerwarteten Fehler im Hauptfenster.</summary>
    public static Action<string>? ErrorShown { get; set; }
    private static string[] _args = [];
    /// <summary>Startet das Programm neu, zum Beispiel nach einem Update.</summary>
    public static void Restart()
    {
        var start = new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!);
        start.ArgumentList.Add(SingleInstance.RestartArgument);
        foreach (var a in _args) start.ArgumentList.Add(a);
        System.Diagnostics.Process.Start(start);
    }

    /// <summary>Eigene Sprachdateien liegen bei den Einstellungen, denn der Programmordner wird bei jedem Update überschrieben.</summary>
    public static string LanguageFolder => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(SettingsPath))!, "Sprachen");
    public static void LoadTexts() => Texts.Load(Path.Combine(AppContext.BaseDirectory, "Sprachen"), LanguageFolder);

    [STAThread]
    public static void Main(string[] args)
    {
        var order = ExplorerMenu.Parse(args);
        // Ein Auftrag aus dem Explorer gilt nur einmal, nicht auch nach einem Neustart.
        if (Array.IndexOf(args, ExplorerMenu.Argument) is >= 0 and var from) args = [.. args.Take(from), .. args.Skip(from + 3)];
        _args = args.Where(a => a is not (Autostart.Argument or SingleInstance.RestartArgument)).ToArray();
        Minimized = args.Contains(Autostart.Argument);
        ForceBackup = args.Contains("--demo-sichern");
        DemoUnknown = args.Contains("--demo-unbekannt");
        DemoMode = DemoUnknown || args.Contains("--demo");
        var i = Array.IndexOf(args, "--einstellungen");
        if (i >= 0 && i + 1 < args.Length) SettingsPath = Path.GetFullPath(args[i + 1]);
        i = Array.IndexOf(args, "--neu-taggen");
        if (i >= 0 && i + 1 < args.Length) RetagFolder = Path.GetFullPath(args[i + 1]);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { ErrorLog.Write(e.ExceptionObject); Startup.Failed(e.ExceptionObject); };
        TaskScheduler.UnobservedTaskException += (_, e) => { ErrorLog.Write(e.Exception); e.SetObserved(); };
        Auswahl.Fehler = ErrorLog.Write;
        i = Array.IndexOf(args, Installation.TakeOverArgument);
        if (i >= 0 && i + 1 < args.Length)
        {
            try { Environment.ExitCode = Installation.TakeOver(args[i + 1], Environment.ProcessPath!); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); Environment.ExitCode = 1; }
            return;
        }
        i = Array.IndexOf(args, Installation.RemoveArgument);
        if (i >= 0 && i + 1 < args.Length) { Installation.RemoveAsAdmin(args[i + 1], Environment.ProcessPath!); return; }
        if (!DemoMode && !StorePackage.Active && ExeName.Move(args)) { SingleInstance.End(); return; }
        // So früh schon, damit auch eine Meldung vor dem ersten Fenster in der eingestellten Sprache erscheint.
        LoadTexts();
        try { Texts.Use((DemoMode ? null : Installation.ChosenLanguage) ?? Settings.Load(SettingsPath).Language); }
        catch (Exception e) when (e is System.Text.Json.JsonException or IOException or UnauthorizedAccessException) { Texts.Use(""); }
        if (order != null) ExplorerMenu.Leave(order);
        // „Neu taggen“ von außen darf neben dem laufenden Programm öffnen.
        if (!DemoMode && RetagFolder == null && !SingleInstance.Acquire(SettingsPath, args.Contains(SingleInstance.RestartArgument), Minimized)) return;
        if (!DemoMode)
        {
            Startup.Watch();
            Startup.Step("Ordner umbenennen");
            var own = SettingsPath == Settings.DefaultPath;
            var problems = Folders.Rename();
            if (own) SettingsPath = Settings.DefaultPath;
            foreach (var p in problems.Concat<object>(Texts.Problems)) ErrorLog.Write(p);
        }
        Startup.Step("Oberfläche laden");
        var app = AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
        // Beim Zeichnen wartet das Fenster auf die Grafikausgabe. Antwortet der Treiber nicht, bliebe es für immer leer stehen.
        // Für diese Oberfläche reicht der Prozessor, deshalb kommt die Grafikkarte nur auf Wunsch zum Einsatz.
        if (!args.Contains("--mit-grafikkarte"))
            app = app.With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software], CompositionMode = [Win32CompositionMode.RedirectionSurface] });
        app.StartWithClassicDesktopLifetime(args);
    }
}

public sealed class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        Zugang.Einrichten();
        Look.Start(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // Ein Fehler in einem einzelnen Klick soll nicht das ganze Programm beenden, während vielleicht gerade eine CD gelesen wird.
        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            ErrorLog.Write(e.Exception);
            Program.ErrorShown?.Invoke(T($"Unerwarteter Fehler: {e.Exception.Message} Einzelheiten stehen in {ErrorLog.FilePath}"));
            e.Handled = true;
        };
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) 
        {
            Startup.Step("Hauptfenster anlegen");
            desktop.MainWindow = new MainWindow();
            Startup.Step("Hauptfenster anzeigen");
            var first = true;
            desktop.MainWindow.Opened += async (_, _) =>
            {
                // Das Hauptfenster kann zugehen und wiederkommen, solange die Sammlung offen ist.
                if (!first) return;
                first = false;
                Startup.Step("Fenster zeichnen");
                // Offen ist es erst, wenn das erste Bild fertig ist.
                await ElementComposition.GetElementVisual(desktop.MainWindow)!.Compositor.RequestCompositionBatchCommitAsync().Rendered;
                Startup.Done();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
