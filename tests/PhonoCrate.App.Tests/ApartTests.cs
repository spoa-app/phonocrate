using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using PhonoCrate.App;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    // Jeder Test muss mit „return true“ enden. Sonst wartet Dispatch nicht auf ihn, und er besteht immer.
    private static CollectionWindow? Shown(MainWindow main) => (CollectionWindow?)typeof(MainWindow).GetField("_collection", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(main);
    private static async Task Wait(Func<bool> done) { for (var i = 0; i < 200 && !done(); i++) await Task.Delay(50); Assert.True(done()); }

    /// <summary>Ein zweites Programm mit eigenen Einstellungen, denn es geht im Test zu.</summary>
    private async Task<MainWindow> SecondAsync(object settings)
    {
        await StartAsync();
        var (path, shown) = (Program.SettingsPath, Program.ErrorShown);
        var folder = Directory.CreateTempSubdirectory("phonocrate-").FullName;
        Set(nameof(Program.SettingsPath), Path.Combine(folder, "einstellungen.json"));
        await File.WriteAllTextAsync(Program.SettingsPath, JsonSerializer.Serialize(settings));
        try { return new MainWindow(); }
        finally { Set(nameof(Program.SettingsPath), path); Program.ErrorShown = shown; }
    }

    /// <summary>Steht die Sammlung für sich, geht erst mit dem letzten Fenster das Programm zu.</summary>
    [Fact]
    public Task SammlungAlsEigenesFenster() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "leer"), PlaySound = false, WatchDrives = false, CollectionAtStart = true });
        var closed = false;
        main.Closed += (_, _) => closed = true;
        main.Show();
        var collection = Shown(main)!;
        Assert.Null(collection.Owner);
        main.WindowState = WindowState.Minimized;
        Assert.True(collection.IsVisible);

        main.Close();
        Assert.True(!main.IsVisible && collection.IsVisible && !closed);
        // Eine eingelegte CD oder der Menüpunkt holt das Hauptfenster zurück.
        typeof(MainWindow).GetMethod("ShowMain", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, null);
        Assert.True(main.IsVisible && main.WindowState == WindowState.Normal && Shown(main) == collection);

        main.Close();
        Assert.False(main.IsVisible);
        collection.Close();
        await Wait(() => closed);
        Assert.Null(Shown(main));
        return true;
    }, CancellationToken.None);

    /// <summary>Ohne die Einstellung gehört die Sammlung wie früher zum Hauptfenster und geht mit ihm zu.</summary>
    [Fact]
    public Task SammlungAmHauptfenster() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "leer"), PlaySound = false, WatchDrives = false, CollectionApart = false });
        var closed = false;
        main.Closed += (_, _) => closed = true;
        main.Show();
        Assert.Null(Shown(main));
        typeof(MainWindow).GetMethod("OpenCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, [null, null]);
        Assert.Same(main, Shown(main)!.Owner);
        main.Close();
        await Wait(() => closed);
        Assert.Null(Shown(main));
        return true;
    }, CancellationToken.None);

    /// <summary>Auswerfen geht auch mitten im Lesen und hinterlässt keinen Stand, der nach Arbeit aussieht.</summary>
    [Fact]
    public Task AuswerfenBrichtDasLesenAb() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "abbruch"), PlaySound = false, WatchDrives = false });
        var model = (MainModel)main.DataContext!;
        var drive = (PhonoCrate.Core.SimulatedDrive)typeof(MainModel).GetField("_demoDrive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;
        drive.Disturb = (_, _) => Thread.Sleep(5);
        model.ReadAgain();
        await Wait(() => model.Tracks.Any(t => t.State == "liest"));
        Assert.True(model.CanEject && !model.CanEdit);
        await model.EjectAsync();
        await Task.Delay(200);
        Assert.Equal((1, "Abgebrochen. Es wurde kein Titel gespeichert."), (drive.Ejected, model.Status));
        Assert.Equal(["abgebrochen", "", "", ""], model.Tracks.Select(t => t.State));
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    /// <summary>Die gelesene CD bleibt nach dem Auswerfen zum Nachlesen stehen, bis die nächste eingelegt wird.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public Task ZuletztGeleseneBleibtStehen(bool keep) => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "zuletzt" + keep), PlaySound = false, WatchDrives = false, CompareChecksums = false, KeepLastDisc = keep });
        var model = (MainModel)main.DataContext!;
        var drive = (PhonoCrate.Core.SimulatedDrive)typeof(MainModel).GetField("_demoDrive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;
        var check = typeof(MainModel).GetMethod("Check", BindingFlags.Instance | BindingFlags.NonPublic)!;
        model.ReadAgain();
        await Wait(() => drive.Ejected == 1 && !model.Busy);
        check.Invoke(model, null);
        await Wait(() => !model.HasDisc);
        Assert.StartsWith("Fertig", model.Status);
        Assert.Equal((keep, keep, !keep), (model.IsLast, model.HasView, model.NoDisc));
        if (!keep) { Assert.Empty(model.Tracks); model.ClosePlayer(); return true; }

        var (title, status) = (model.Title, model.Status);
        Assert.True(title != "" && model.Tracks.Count == 4 && model.Tracks.All(t => t.State != ""));
        Assert.StartsWith("Zuletzt gelesene CD, nicht mehr im Laufwerk, 4 Titel", model.DiscText);
        Assert.Contains("FreeDB-ID", model.Details());
        // Speichern und Suchen gehen ohne CD nicht und ändern nichts an der Anzeige.
        await model.RipAsync();
        await model.SearchAsync();
        Assert.Equal((title, status, 4), (model.Title, model.Status, model.Tracks.Count));
        if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } images)
        {
            main.Show();
            await Task.Delay(300);
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Avalonia.Headless.HeadlessWindowExtensions.CaptureRenderedFrame(main)!.Save(Path.Combine(images, "zuletzt.png"));
        }
        drive.Insert(drive.Toc);
        check.Invoke(model, null);
        // Dieselbe CD noch einmal: Die alte Anzeige ist weg, und sie kommt gleich wieder heraus.
        await Wait(() => drive.Ejected == 2);
        Assert.Contains("Diese CD hast du schon", model.Status);
        Assert.True(!model.IsLast && model.Tracks.Count == 0);
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
