using Avalonia;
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

    /// <summary>Anzeige und Equalizer an den Rand des Fensters, eingeklappt zum Streifen und bei wenig Platz doch nach unten.</summary>
    [Fact]
    public Task AnzeigeAmRand() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "rand"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var window = new CollectionWindow(model, () => { }) { Width = 1350, Height = 860 };
        window.Show();
        var sound = window.GetVisualDescendants().OfType<SoundPanel>().Single();
        var (left, right) = (sound.LeftEdge, sound.RightEdge);
        async Task Place(SoundPlace meter, SoundPlace equalizer)
        {
            var s = model.Settings.Clone();
            (s.MeterPlace, s.EqualizerPlace) = (meter, equalizer);
            model.Apply(s);
            await Task.Delay(50);
        }
        (model.MeterOpen, model.EqualizerOpen) = (true, true);
        await Place(SoundPlace.Below, SoundPlace.Below);
        Assert.Equal((true, false, false), (sound.IsVisible, left.IsVisible, right.IsVisible));
        await Place(SoundPlace.Left, SoundPlace.Right);
        Shoot(window, "rand-beide");
        Assert.Equal((false, true, true), (sound.IsVisible, left.IsVisible, right.IsVisible));
        Assert.Equal(Avalonia.Layout.Orientation.Horizontal, right.GetVisualDescendants().OfType<Slider>().First().Orientation);
        // Die Regler wirken auch dort.
        var bands = right.GetVisualDescendants().OfType<Slider>().ToList();
        bands[2].Value = 6;
        Assert.Equal(6, model.Player.Tone.Bands[2]);
        await Place(SoundPlace.Right, SoundPlace.Right);
        Shoot(window, "rand-rechts");
        Assert.Equal((false, false, true), (sound.IsVisible, left.IsVisible, right.IsVisible));
        (model.MeterOpen, model.EqualizerOpen) = (false, false);
        model.ShowView();
        await Task.Delay(50);
        Assert.Equal(Region.Strip, right.Bounds.Width);
        Shoot(window, "rand-streifen");
        var strips = right.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible).ToList();
        Assert.Equal(2, strips.Count);
        strips[1].RaiseEvent(new(Button.ClickEvent));
        await Task.Delay(50);
        Assert.Equal((false, true), (model.MeterOpen, model.EqualizerOpen));
        Assert.True(right.Bounds.Width > 200);
        // Ist das Fenster schmal, behalten die Alben den Platz.
        window.Width = window.MinWidth;
        await Task.Delay(100);
        Assert.Equal((true, false), (sound.IsVisible, right.IsVisible));
        Shoot(window, "rand-schmal");
        window.Width = 1350;
        await Task.Delay(100);
        Assert.Equal((false, true), (sound.IsVisible, right.IsVisible));
        window.Close();
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Was der Explorer übergibt, und was daraus wird.</summary>
    [Fact]
    public void AuftraegeAusDemExplorer()
    {
        var folder = Path.Combine(_stage.Folder, "explorer-musik");
        Directory.CreateDirectory(folder);
        Assert.Equal(new(ExplorerMenu.Act.Mp3, folder), ExplorerMenu.Parse(["--explorer", "mp3", folder]));
        foreach (var wrong in new string[][] { [], ["--explorer"], ["--explorer", "mp3"], ["--explorer", "loeschen", folder], ["--explorer", "play", "nur-name"] }) Assert.Null(ExplorerMenu.Parse(wrong));
        Assert.Equal("\"C:\\P\\PhonoCrate.exe\" --explorer play \"%1\"", ExplorerMenu.Command(@"C:\P\PhonoCrate.exe", ExplorerMenu.Act.Play));
        foreach (var name in new[] { "10 - Zehn.flac", "2 - Zwei.flac", "2 - Zwei.mp3", "Cover.jpg" }) File.WriteAllText(Path.Combine(folder, name), "");
        ExplorerMenu.Collect();
        foreach (var name in new[] { "10 - Zehn.flac", "2 - Zwei.flac" }) ExplorerMenu.Leave(new(ExplorerMenu.Act.Play, Path.Combine(folder, name)));
        Assert.Equal(["2 - Zwei.flac", "10 - Zehn.flac"], ExplorerMenu.Collect().Select(o => Path.GetFileName(o.Path)));
        Assert.Empty(ExplorerMenu.Collect());
        // Ein Titel in zwei Formaten spielt einmal, und ohne lesbare Angaben steht der Dateiname da.
        Assert.Equal(["2 - Zwei", "10 - Zehn"], ExplorerMenu.Songs([folder]).Select(s => s.Title));
        Assert.Empty(ExplorerMenu.Songs([Path.Combine(folder, "fehlt")]));
        // Die Deinstallation räumt jede Dateiart wieder weg.
        var root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "Setup"))) root = Path.GetDirectoryName(root)!;
        var setup = File.ReadAllText(Path.Combine(root, "Setup", "PhonoCrate.nsi"));
        Assert.Equal(ExplorerMenu.Endings, System.Text.RegularExpressions.Regex.Matches(setup, "insertmacro KONTEXTMENUE_WEG \"(.+?)\"").Select(m => m.Groups[1].Value));
    }

    /// <summary>Wer eine CD oder DVD einlegt, landet beim passenden Reiter, außer es ist abgeschaltet oder dort steht noch etwas Ungespeichertes.</summary>
    [Fact]
    public async Task SpringtZurEingelegtenScheibe() => await _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "sprung"), PlaySound = false, WatchDrives = false, CheckForUpdates = false, CollectionAtStart = false });
        main.Show();
        var (model, dvd) = (Inside<MainModel>(main, "_model"), Inside<DvdSicherung.Oberflaeche.DvdModell>(main, "_dvd"));
        var (tabs, cd, film) = (main.FindControl<TabControl>("Tabs")!, main.FindControl<TabItem>("CdTab")!, main.FindControl<TabItem>("DvdTab")!);
        void Insert(object o, string name) => Inside<Action>(o, name)();
        Insert(dvd, "DvdErkannt");
        Assert.Same(film, tabs.SelectedItem);
        Insert(model, "DiscFound");
        Assert.Same(cd, tabs.SelectedItem);
        model.Change(s => s.FollowDisc = false);
        Insert(dvd, "DvdErkannt");
        Assert.Same(cd, tabs.SelectedItem);
        model.Change(s => s.FollowDisc = true);
        tabs.SelectedItem = film;
        dvd.Formular.Zielordner += "x";
        Assert.True(dvd.Formular.Geaendert);
        Insert(model, "DiscFound");
        Assert.Same(film, tabs.SelectedItem);
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Lässt sich eine Disc nicht lesen, sagt das je Disc genau ein Fenster, ohne etwas anzuhalten.</summary>
    [Fact]
    public async Task UnlesbareDiscBekommtEinFenster() => await _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "unlesbar"), PlaySound = false, WatchDrives = false, CheckForUpdates = false, CollectionAtStart = false });
        main.Show();
        var (model, dvd) = (Inside<MainModel>(main, "_model"), Inside<DvdSicherung.Oberflaeche.DvdModell>(main, "_dvd"));
        Inside<DiscProblems>(main, "_problems").Patience = TimeSpan.FromMilliseconds(300);
        List<DiscProblemWindow> Open() => [.. main.OwnedWindows.OfType<DiscProblemWindow>()];
        void Cd(string text, bool sure) => Inside<Action<string, string, bool>>(model, "DiscProblem")("G:", text, sure);
        void Gone() => Inside<Action<string>>(model, "DiscGone")("G:");
        void Dvd(string? problem) => Inside<Action<string, string?>>(dvd, "DiscGelesen")("G:", problem);

        Cd(PhonoCrate.Core.Toc.ContradictoryText, true);
        var window = Assert.Single(Open());
        Assert.StartsWith("Laufwerk G: Diese CD lässt sich nicht einlesen.", window.Text);
        Assert.True(main.IsEnabled);
        Shoot(window, "unlesbar");
        // Dieselbe Disc meldet sich nicht noch einmal, auch nicht nach dem Schließen.
        Dvd("auch nicht");
        window.Close();
        Cd("noch einmal", true);
        Assert.Empty(Open());
        // Nach dem Entnehmen zählt die nächste wieder.
        Gone();
        Dvd("Kopierschutz");
        Assert.Single(Open());
        Gone();
        Assert.Empty(Open());
        // Was der CD-Teil nicht kennt, kann eine DVD sein.
        Cd("unbekannt", false);
        Dvd(null);
        Cd("zu spät", false);
        await Task.Delay(500);
        Assert.Empty(Open());
        Gone();
        Cd("unbekannt", false);
        await Wait(() => Open().Count == 1);
        Gone();
        model.Change(s => s.ShowDiscProblems = false);
        Cd("aus", true);
        Assert.Empty(Open());
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Genres als Schildchen: eintippen, entfernen, Vorschläge, nach vorn stellen, und in der Sammlung danach filtern.</summary>
    [Fact]
    public Task GenresAlsSchildchen() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "schildchen"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteFlac = true, WriteMp3 = false, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection?.Items.Count == 1 && !model.Busy);
        static void Key(Window w, Avalonia.Input.Key key) => Avalonia.Headless.HeadlessWindowExtensions.KeyPress(w, key, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.None, null);
        static void Click(Visual root, string name) => root.GetVisualDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == name).RaiseEvent(new(Button.ClickEvent));
        static string?[] Names(Visual root) => [.. root.GetVisualDescendants().OfType<Button>().Select(b => Avalonia.Automation.AutomationProperties.GetName(b))];

        var window = new EditWindow(model, [model.Collection!.Items[0]]);
        window.Show();
        window.Activate();
        var tags = Inside<GenreTags>(window, "_genre");
        tags.Known = ["Rock", "Ambient", "Folk, World, & Country"];
        tags.Text = "Classical";
        await Task.Delay(50);
        var input = tags.GetVisualDescendants().OfType<TextBox>().Single();
        input.Focus();
        // Ein Komma gehört zum Namen, erst der Strichpunkt trennt.
        Avalonia.Headless.HeadlessWindowExtensions.KeyTextInput(window, "Folk, World, & Country");
        Key(window, Avalonia.Input.Key.Enter);
        Assert.Equal(("Classical; Folk, World, & Country", "", true), (tags.Text, input.Text, input.IsFocused));
        await Task.Delay(50);
        Assert.Equal(["Classical, Hauptgenre", "Entfernen: Classical", "Folk, World, & Country", "Entfernen: Folk, World, & Country", "Hinzufügen: Rock", "Hinzufügen: Ambient"], Names(tags).Where(n => n != null));
        Shoot(window, "genre-bearbeiten");
        // Angefangenes sucht in den Vorschlägen und zählt nicht, wenn man einen davon anklickt, auch nicht mit der Maus.
        Avalonia.Headless.HeadlessWindowExtensions.KeyTextInput(window, "amb");
        await Task.Delay(50);
        var offer = tags.GetVisualDescendants().OfType<Button>().Single(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Hinzufügen: Ambient");
        var at = offer.TranslatePoint(new Point(offer.Bounds.Width / 2, offer.Bounds.Height / 2), window)!.Value;
        Avalonia.Headless.HeadlessWindowExtensions.MouseDown(window, at, Avalonia.Input.MouseButton.Left);
        Avalonia.Headless.HeadlessWindowExtensions.MouseUp(window, at, Avalonia.Input.MouseButton.Left);
        Assert.Equal("Classical; Folk, World, & Country; Ambient", tags.Text);
        await Task.Delay(50);
        Click(tags, "Ambient");
        Assert.Equal("Ambient; Classical; Folk, World, & Country", tags.Text);
        await Task.Delay(50);
        Click(tags, "Entfernen: Classical");
        input.Focus();
        Key(window, Avalonia.Input.Key.Back);
        Assert.Equal("Ambient", tags.Text);
        // Was ohne Enter stehen bleibt, geht nicht verloren.
        Avalonia.Headless.HeadlessWindowExtensions.KeyTextInput(window, "Jazz");
        tags.Commit();
        Assert.Equal("Ambient; Jazz", tags.Text);
        // Bei verschiedenen Genres bleibt jedes Album ohne Eingabe, wie es ist.
        tags.Text = null;
        await Task.Delay(50);
        Assert.Contains("Entfernen: ‹beibehalten›", Names(tags));
        window.Close();

        model.Genre = "Filmmusik; Classical";
        await Task.Delay(50);
        Assert.Contains("Filmmusik, Hauptgenre", Names(main.FindControl<GenreTags>("GenrePart")!));
        Shoot(main, "genre-haupt");

        model.Collection.Items[0].Album.Genre = "Filmmusik; Classical";
        var list = new CollectionWindow(model, () => { }) { Width = 1200, Height = 800 };
        list.Show();
        await Wait(() => Names(list).Contains("Genre: Classical"));
        Inside<TextBox>(list, "_search").Text = "gibt es nicht";
        await Task.Delay(50);
        Assert.Empty(Inside<ListBox>(list, "_list").Items);
        Inside<TextBox>(list, "_search").Text = "";
        await Task.Delay(50);
        Click(list, "Genre: Classical");
        await Task.Delay(50);
        Shoot(list, "genre-sammlung");
        Assert.Single(Inside<ListBox>(list, "_list").Items);
        typeof(CollectionWindow).GetMethod("ShowGenre", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(list, ["Rock"]);
        Assert.Empty(Inside<ListBox>(list, "_list").Items);
        Inside<Button>(list, "_onlyGenre").RaiseEvent(new(Button.ClickEvent));
        Assert.Single(Inside<ListBox>(list, "_list").Items);
        list.Close();
        main.Close();
        return true;
    }, CancellationToken.None);
}
