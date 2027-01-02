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

    /// <summary>Links die Interpreten oder Komponisten, rechts ihre Alben.</summary>
    [Fact]
    public Task InterpretenLinks() => _stage.Session.Dispatch(async () =>
    {
        var target = Path.Combine(_stage.Folder, "interpreten");
        (string Artist, string Title, string Year, string Genre, string? Composer)[] albums =
        [
            ("Nordlicht", "Erste Fahrt", "1998", "Rock", null), ("nordlicht", "Zweite Fahrt", "2001", "Rock", null), ("Alma Quartett", "Streichquartette", "2010", "Classical", "Joseph Haydn"),
            ("Alma Quartett", "Späte Quartette", "2012", "Classical", "Ludwig van Beethoven"), ("Trio Wald", "Trios", "2005", "Classical", "joseph haydn"), ("Trio Wald", "Zugaben", "2007", "Classical", null),
        ];
        foreach (var (a, n) in albums.Select((a, n) => (a, n)))
        {
            var folder = Directory.CreateDirectory(Path.Combine(target, a.Artist + n)).FullName;
            File.WriteAllText(Path.Combine(folder, "01.flac"), "");
            new AlbumRecord
            {
                MusicBrainzDiscId = "id" + n, FreedbId = "f" + n, LeadOut = 20000 + n * 100, SavedAt = new DateTime(2026, 1, 1), Tracks = [new() { Number = 1, Offset = 150, Files = ["01.flac"] }],
                Album = new() { Artist = a.Artist, Title = a.Title, Year = a.Year, Genre = a.Genre, Composer = a.Composer, Tracks = [new() { Number = 1, Title = "Stück " + n, Artist = a.Artist }] },
            }.Save(Path.Combine(folder, "cd-info.json"));
        }
        var main = await SecondAsync(new { Language = "de", TargetFolder = target, PlaySound = false, WatchDrives = false });
        var model = (MainModel)main.DataContext!;
        await Wait(() => model.Collection is { Items.Count: 6 });
        var window = new CollectionWindow(model);
        window.Show();
        T Field<T>(string name) => (T)typeof(CollectionWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(window)!;
        var (people, list, role, kind, view) = (Field<ListBox>("_people"), Field<ListBox>("_list"), Field<ComboBox>("_role"), Field<ComboBox>("_kind"), Field<ComboBox>("_view"));
        string[] Names() => [.. people.Items.Select(p => p!.ToString()!)];
        void Choose(string name) => people.SelectedItem = people.Items.Single(p => p!.ToString()!.StartsWith(name));
        Assert.Equal((0, 0, 6), (view.SelectedIndex, people.SelectedIndex, list.ItemCount));
        Assert.Equal(["Alle Interpreten: 6", "Alma Quartett: 2", "Nordlicht: 2", "Trio Wald: 2"], Names(), StringComparer.OrdinalIgnoreCase);
        Choose("Alma");
        Assert.Equal((2, 0), (list.ItemCount, list.SelectedIndex));
        await Task.Delay(300);
        Shoot(window, "interpreten");

        // Eine Suche behält den Gewählten, solange er Treffer hat.
        var search = Field<TextBox>("_search");
        search.Text = "Späte";
        await Wait(() => (2, 1, 1) == (people.ItemCount, people.SelectedIndex, list.ItemCount));
        search.Text = "Fahrt";
        await Wait(() => (0, 2) == (people.SelectedIndex, list.ItemCount));
        search.Text = "";
        await Wait(() => list.ItemCount == 6);

        kind.SelectedIndex = Array.IndexOf(Areas.All, Area.Classical) + 1;
        Assert.Equal(0, role.SelectedIndex);
        role.SelectedIndex = 1;
        Assert.Equal(["Alle Komponisten: 4", "Joseph Haydn: 2", "Ludwig van Beethoven: 1", "Ohne Komponist: 1"], Names(), StringComparer.OrdinalIgnoreCase);
        Choose("Joseph");
        Assert.Equal(2, list.ItemCount);
        await Task.Delay(300);
        Assert.Equal(0, list.Scroll!.Offset.Y);
        Shoot(window, "komponisten");
        Choose("Ohne");
        Assert.Equal(1, list.ItemCount);
        Assert.Contains("Den Komponisten trägst du", Field<SelectableTextBlock>("_summary").Text);

        // Der Bereich merkt sich die Komponisten, die übrigen bleiben bei den Interpreten.
        kind.SelectedIndex = 0;
        Assert.Equal((0, 6), (role.SelectedIndex, list.ItemCount));
        kind.SelectedIndex = Array.IndexOf(Areas.All, Area.Classical) + 1;
        Assert.Equal(1, role.SelectedIndex);
        window.Width = 900;
        await Task.Delay(300);
        Shoot(window, "komponisten-schmal");
        view.SelectedIndex = 1;
        Assert.False(people.IsEffectivelyVisible);
        window.Close();
        window = new CollectionWindow(model);
        Assert.Equal(1, Field<ComboBox>("_view").SelectedIndex);
        Assert.Equal(CollectionView.Albums, model.Settings.CollectionView);
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    /// <summary>Einschalten, Gerät verbinden, entfernen und ausschalten, alles über das Fenster.</summary>
    [Fact]
    public Task ImBrowserHören() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "browser"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        ScanWindow.OwnAddresses = () => [System.Net.IPAddress.Loopback];
        try
        {
            Assert.False(model.Settings.WebPlayer);
            WebWindow.Open(model, main);
            var window = main.OwnedWindows.OfType<WebWindow>().Single();
            string Said() => string.Join("|", window.GetVisualDescendants().OfType<SelectableTextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text));
            await Task.Delay(200);
            Assert.DoesNotContain("http://", Said());
            var on = window.GetVisualDescendants().OfType<CheckBox>().Single();
            on.IsChecked = true;
            await Wait(() => Said().Contains("http://"));
            var address = Said().Split('|').Single(t => t.StartsWith("http://"));
            using var phone = new HttpClient();
            phone.DefaultRequestHeaders.Add("User-Agent", "iPhone");
            Assert.Equal(System.Net.HttpStatusCode.OK, await Task.Run(async () => (await phone.PostAsync(address, null)).StatusCode));
            await Wait(() => Said().Contains("iPhone ist verbunden."));
            // Der verbrauchte Code ist durch einen neuen ersetzt.
            Assert.DoesNotContain(address, Said());
            Shoot(window, "browser");
            var root = new Uri(new Uri(address), "/").ToString();
            await using (var zip = new System.IO.Compression.GZipStream(await Task.Run(() => phone.GetStreamAsync(root + "liste")), System.IO.Compression.CompressionMode.Decompress))
            using (var reader = new StreamReader(zip)) Assert.Contains(model.Collection!.Items[0].Album.Title, await reader.ReadToEndAsync());

            // Die Einstellungen zu speichern wirft kein Gerät hinaus.
            model.Apply(new Settings { Language = "de", TargetFolder = model.Settings.TargetFolder, PlaySound = false, WatchDrives = false });
            Assert.Single(model.Settings.WebDevices);
            window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == "Entfernen").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(() => Said().Contains("Noch kein Gerät verbunden."));
            Assert.Equal(System.Net.HttpStatusCode.Forbidden, await Task.Run(async () => (await phone.GetAsync(root)).StatusCode));
            on.IsChecked = false;
            await Wait(() => !Said().Contains("http://"));
            await Assert.ThrowsAsync<HttpRequestException>(() => Task.Run(() => phone.GetAsync(root)));
            window.Close();
        }
        finally { ScanWindow.OwnAddresses = PhoneScan.OwnAddresses; }
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
