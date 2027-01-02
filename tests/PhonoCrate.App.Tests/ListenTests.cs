using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    private static T Inside<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;

    /// <summary>Das Fenster zum Erkennen am Klang, erst mit der Frage nach dem Schlüssel, dann mit Vorschlägen.</summary>
    private static async Task SoundWindowsAsync(MainModel model, Func<string, Window, Task> check)
    {
        var (app, item) = (OnlineData.SoundAppKey, model.Collection!.Items[0]);
        OnlineData.SoundAppKey = "test";
        try
        {
            var songs = item.Album.Tracks.Select(t => new SoundWindow.Song(t.Number, t.Number == 1 ? t.Title : "Titel " + t.Number, t.Artist, t.Number == 2 ? [] : Mp3Maker.FilesOf(item, t.Number))).ToList();
            model.Change(s => s.SoundToken = "");
            var window = new SoundWindow(model, songs, true);
            window.Show();
            window.Activate();
            await check("Am Klang erkennen, Schlüssel", window);
            Inside<TextBox>(window, "_key").Text = "abc";
            var start = window.GetVisualDescendants().OfType<Button>().Single(b => b.Classes.Contains("accent"));
            start.RaiseEvent(new(Button.ClickEvent));
            for (var i = 0; i < 300 && !Inside<bool>(window, "_done"); i++) await Task.Delay(50);
            await check("Am Klang erkennen", window);
            window.Close();
            var edit = new EditWindow(model, [item]);
            edit.Show();
            edit.Activate();
            await check("Bearbeiten, ein Album", edit);
            edit.Close();
        }
        finally { (OnlineData.SoundAppKey, _) = (app, model.Change(s => s.SoundToken = "")); }
    }

    /// <summary>Vorschläge landen im Fenster „Bearbeiten“, geschrieben wird nichts.</summary>
    [Fact]
    public Task AmKlangErkennen() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "klang"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        static Button Named(Window w, string text) => w.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == text && b.IsEffectivelyVisible);
        static void Click(Button b) => b.RaiseEvent(new(Button.ClickEvent));
        var item = model.Collection!.Items[0];
        var files = Directory.GetFiles(item.Folder).ToDictionary(f => f, File.GetLastWriteTimeUtc);
        // Ohne Kennung des Programms gibt es den Knopf nicht.
        var app = OnlineData.SoundAppKey;
        OnlineData.SoundAppKey = "";
        var without = new EditWindow(model, [item]);
        without.Show(main);
        Assert.DoesNotContain(without.GetVisualDescendants().OfType<Button>(), b => b.Content as string == "Am Klang erkennen" && b.IsEffectivelyVisible);
        without.Close();
        OnlineData.SoundAppKey = "test";
        try
        {
            var edit = new EditWindow(model, [item]);
            edit.Show(main);
            Inside<ComboBox>(edit, "_album").Text = "Unbekannt";
            var boxes = edit.GetVisualDescendants().OfType<TextBox>().Where(b => b.Text is "Guten Morgen" or "Was nun?" or "Nachtzug: Teil 1/2").ToList();
            Assert.Equal(3, boxes.Count);
            foreach (var b in boxes) b.Text = "Track";
            Shoot(edit, "klang-bearbeiten");
            Click(Named(edit, "Am Klang erkennen"));
            await Wait(() => edit.OwnedWindows.Count == 1);
            var sound = (SoundWindow)edit.OwnedWindows[0];
            var start = Inside<Button>(sound, "Start");
            await Task.Delay(100);
            Assert.False(start.IsEnabled);
            Shoot(sound, "klang-schluessel");
            Inside<TextBox>(sound, "_key").Text = "abc";
            await Task.Delay(50);
            Click(start);
            await Wait(() => Inside<bool>(sound, "_done"));
            Assert.Equal("abc", model.Settings.SoundToken);
            await Task.Delay(200);
            Shoot(sound, "klang-vorschlaege");
            // Album und drei Titel, der unveränderte hat kein Häkchen. Der unsichere ist nicht ausgewählt.
            var choices = sound.GetVisualDescendants().OfType<CheckBox>().ToList();
            Assert.Equal([true, true, true, false], choices.Select(c => c.IsChecked == true));
            Click(start);
            await Wait(() => edit.OwnedWindows.Count == 0 && Inside<ComboBox>(edit, "_album").Text != "Unbekannt");
            Assert.Equal("Testsignale", Inside<ComboBox>(edit, "_album").Text);
            Assert.Equal(["Guten Morgen", "Was nun?", "Track"], boxes.Select(b => b.Text));
            edit.Close();
            Assert.All(files, f => Assert.Equal(f.Value, File.GetLastWriteTimeUtc(f.Key)));
        }
        finally { OnlineData.SoundAppKey = app; }
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
