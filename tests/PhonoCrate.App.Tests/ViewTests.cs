using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    /// <summary>Teile der Sammlung einklappen, unter „Ansicht“ ausblenden und die Bänder des Equalizers ändern.</summary>
    [Fact]
    public Task Ansicht() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "ansicht"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        var window = new CollectionWindow(model);
        window.Show(main);
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static void Click(Button b) => b.RaiseEvent(new(Button.ClickEvent));
        var album = Field<AlbumView>(window, "_album");
        var regions = new[] { Field<Region>(window, "_left"), Field<Region>(window, "_middle"), Field<Region>(album, "_coverPart"), Field<Region>(album, "_trackPart") };
        void Turn(int i) => Click(Field<Button>(regions[i], "_head"));
        var (list, compact) = (Field<ListBox>(window, "_list"), Field<Button>(window, "_compact"));
        list.SelectedIndex = 0;
        await Task.Delay(200);
        Shoot(window, "ansicht-offen");
        var wide = album.Bounds.Width;
        Assert.All(regions, r => Assert.False(r.Folded));

        // Eingeklappt bleibt ein Streifen, der Rest wird breiter.
        Turn(0);
        await Task.Delay(100);
        Assert.Equal(Region.Strip, regions[0].Bounds.Width);
        Assert.True(album.Bounds.Width > wide);
        Turn(1);
        await Task.Delay(100);
        Assert.False(list.IsEffectivelyVisible);
        Assert.True(album.Bounds.Width > window.Width * 0.8);
        Shoot(window, "ansicht-titel");
        Turn(3);
        await Task.Delay(100);
        Shoot(window, "ansicht-cover");
        Assert.Equal(["people", "albums", "tracks"], model.Settings.Folded);
        Turn(2);
        Turn(0);
        await Task.Delay(100);
        Shoot(window, "ansicht-interpreten");
        Assert.True(regions[0].Bounds.Width > window.Width * 0.8);

        Assert.Equal("Alles zeigen", compact.Content);
        Click(compact);
        Assert.Empty(model.Settings.Folded);
        Click(compact);
        await Task.Delay(100);
        Shoot(window, "ansicht-kompakt");
        Assert.True(list.IsEffectivelyVisible && album.Tracks.IsEffectivelyVisible);
        Assert.False(Field<MeterView>(window.GetVisualDescendants().OfType<SoundPanel>().Single(), "_view").IsEffectivelyVisible);
        Click(compact);

        // Nur das Nötigste. Ein Filter, den man nicht mehr sieht, gilt auch nicht mehr.
        Field<ComboBox>(window, "_checkBox").SelectedIndex = 1;
        Field<TextBox>(window, "_from").Text = "1900";
        var settings = new SettingsWindow(model.Settings.Clone());
        settings.Show();
        typeof(SettingsWindow).GetMethod("ShowFewParts", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(settings, [null, new RoutedEventArgs()]);
        var changed = (Settings)settings.DataContext!;
        Assert.False(changed.DjMode);
        Assert.Equal(ViewParts.Groups.Sum(g => g.Parts.Length), changed.Hidden.Count);
        settings.Close();
        model.Apply(changed);
        await Task.Delay(200);
        Shoot(window, "ansicht-wenig");
        Shoot(main, "ansicht-wenig-haupt");
        Assert.Equal((0, ""), (Field<ComboBox>(window, "_checkBox").SelectedIndex, Field<TextBox>(window, "_from").Text));
        Assert.Equal(1, list.ItemCount);
        Assert.True(Field<Button>(window, "_play").IsEffectivelyVisible && window.Settings.IsEffectivelyVisible);
        Assert.False(window.GetVisualDescendants().OfType<SoundPanel>().Single().IsVisible);
        Assert.False(main.FindControl<TabItem>("DvdTab")!.IsVisible);
        Assert.True(Settings.Load(Program.SettingsPath).Hidden.Count > 0 || model.Settings.Hidden.Count > 0);

        var all = model.Settings.Clone();
        all.Hidden.Clear();
        model.Apply(all);
        var panel = window.GetVisualDescendants().OfType<SoundPanel>().Single();
        Click(panel.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("fold")).Last());
        var count = Field<ComboBox>(panel, "_count");
        Assert.Equal(1, count.SelectedIndex);
        model.SetTone(model.Player.Tone with { On = true, Bands = [6, 6, 5, 3, 1, 0, 0, 0, 0, 0] });
        count.SelectedIndex = 3;
        await Task.Delay(200);
        Shoot(window, "ansicht-31");
        Assert.Equal(31, Field<Grid>(panel, "_sliders").Children.OfType<Slider>().Count());
        Assert.Equal(6, model.Player.Tone.Bands[1]);
        window.Close();
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    /// <summary>Bearbeiten, umbenennen, und mit einem Knopf zurück.</summary>
    [Fact]
    public Task Rückgängig() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "zurueck"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = true, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        var window = new CollectionWindow(model);
        window.Show(main);
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        string[] Names() => [.. Directory.GetFiles(model.Settings.EffectiveTargetFolder, "*", SearchOption.AllDirectories).Where(f => !f.EndsWith(".csv") && !Path.GetFileName(f).StartsWith("Änder")).Order()];
        var (before, undo) = (Names(), Field<Button>(window, "_undo"));
        Assert.False(undo.IsVisible);

        var item = model.Collection!.Items[0];
        var album = AlbumRecord.Load(item.RecordPath).Album;
        (album.Artist, album.Title) = ("Falsch", "Ganz falsch");
        Assert.Empty(await model.EditAsync([new(item, album)], null, true, new Progress<int>()));
        await Task.Delay(100);
        Assert.Equal("Falsch", Assert.Single(model.Collection.Items).Album.Artist);
        Assert.True(undo.IsEffectivelyVisible && undo.IsEnabled);
        Shoot(window, "rueckgaengig");
        undo.RaiseEvent(new(Button.ClickEvent));
        await Wait(() => window.OwnedWindows.OfType<AskWindow>().Any());
        var ask = window.OwnedWindows.OfType<AskWindow>().Single();
        Shoot(ask, "rueckgaengig-frage");
        ask.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Rückgängig").RaiseEvent(new(Button.ClickEvent));
        await Wait(() => model.LastEdit.Count == 0 && !model.Busy);
        await Task.Delay(100);
        Assert.Equal("Die Demoband", Assert.Single(model.Collection.Items).Album.Artist);
        Assert.Equal(before, Names().Where(before.Contains));
        Assert.DoesNotContain(Names(), n => n.Contains("Falsch"));
        Assert.False(undo.IsVisible);
        window.Close();
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
