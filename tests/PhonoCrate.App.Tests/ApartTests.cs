using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using PhonoCrate.App;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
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
    }, CancellationToken.None);
}
