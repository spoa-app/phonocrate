using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PhonoCrate.App;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    private static void Shoot(Window w, string name)
    {
        if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is not { } folder) return;
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        w.CaptureRenderedFrame()!.Save(Path.Combine(folder, name + ".png"));
    }

    /// <summary>Beide Fenster von der Sammlung aus, mit echten Dateien.</summary>
    [Fact]
    public Task Mp3UndStick() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "mp3"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        var collection = new CollectionWindow(model);
        collection.Show(main);
        static T Field<T>(object o, string name) { for (var t = o.GetType(); ; t = t.BaseType!) if (t.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) is { } f) return (T)f.GetValue(o)!; }
        static void Click(Button b) { Assert.True(b.IsEnabled); b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
        static SelectableTextBlock StatusOf(Window w) => Field<SelectableTextBlock>(w, "Status");
        Field<ListBox>(collection, "_list").SelectAll();
        Shoot(collection, "sammlung-knoepfe");

        Click(Field<Button>(collection, "_mp3"));
        var mp3 = collection.OwnedWindows.Concat(main.OwnedWindows).OfType<Mp3Window>().Single();
        await Wait(() => Field<Button>(mp3, "Start").IsEnabled);
        Assert.StartsWith("4 Titel, ungefähr", StatusOf(mp3).Text);
        Shoot(mp3, "mp3");
        Click(Field<Button>(mp3, "Start"));
        await Wait(() => StatusOf(mp3).Text!.StartsWith("Fertig"));
        await Wait(() => model.Collection!.Items[0].CompleteFormats.Contains(".mp3") && model.CanChange);
        Assert.False(Field<Button>(mp3, "Start").IsEnabled);
        mp3.Close();

        Click(Field<Button>(collection, "_device"));
        var device = collection.OwnedWindows.Concat(main.OwnedWindows).OfType<DeviceWindow>().Single();
        var target = Path.Combine(_stage.Folder, "stick");
        Field<TextBox>(device, "_target").Text = target;
        await Wait(() => Field<Button>(device, "Start").IsEnabled);
        Assert.StartsWith("4 Titel", StatusOf(device).Text);
        Shoot(device, "stick");
        Click(Field<Button>(device, "Start"));
        await Wait(() => StatusOf(device).Text!.StartsWith("Fertig"));
        Assert.Equal(4, Directory.GetFiles(target, "*.mp3", SearchOption.AllDirectories).Length);
        Assert.Empty(Directory.GetFiles(target, "*.flac", SearchOption.AllDirectories));
        Assert.Equal(target, model.Settings.DeviceFolder);
        Shoot(device, "stick-fertig");
        device.Close();
        collection.Close();
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
