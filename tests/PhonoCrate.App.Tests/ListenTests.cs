using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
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

    /// <summary>„Gelesen von“ gibt es nur bei Hörbüchern, und ein zweifelhafter Treffer steht nicht ungefragt in den Feldern.</summary>
    /// <summary>Nach dem Lesen geht nur das Laufwerk auf, aus dem gelesen wurde, und nie eines, aus dem eine DVD gesichert wird.</summary>
    [Fact]
    public Task SprecherUndZweiLaufwerke() => _stage.Session.Dispatch(async () =>
    {
        var folder = Path.Combine(_stage.Folder, "zweilaufwerke");
        var other = new PhonoCrate.Core.SimulatedDrive(PhonoCrate.Core.Demo.UnknownToc, "F:");
        other.Eject();
        try
        {
            var main = await SecondAsync(new { Language = "de", TargetFolder = folder, PlaySound = false, WatchDrives = true, CompareChecksums = false, DownloadCover = false, AutoStart = true, AutoSaveUnknown = true, EjectWhenDone = true, WriteMp3 = false, CheckForUpdates = false, KeepLastDisc = true });
            MainModel.MoreDrives.Add(other);
            var model = (MainModel)main.DataContext!;
            var first = Inside<PhonoCrate.Core.SimulatedDrive>(model, "_demoDrive");
            main.Show();
            // Die zweite CD ist schon gesichert.
            var album = PhonoCrate.Core.AlbumInfo.Unknown(PhonoCrate.Core.Demo.UnknownToc);
            await new PhonoCrate.Core.Ripper(new PhonoCrate.Core.SimulatedDrive(PhonoCrate.Core.Demo.UnknownToc), PhonoCrate.Core.Demo.UnknownToc, new PhonoCrate.Core.Settings { TargetFolder = folder, WriteMp3 = false })
                .RunAsync(album, [.. PhonoCrate.Core.Demo.UnknownToc.Tracks.Select(t => t.Number)], null);
            typeof(MainModel).GetMethod("RescanCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(model, null);
            for (var i = 0; i < 200 && !model.Busy && first.Ejected == 0; i++) await Task.Delay(50);
            Assert.True(model.Busy || first.Ejected > 0, $"{model.Status} | {model.DiscText} | {model.Albums.Count} {model.Settings.AutoStart} {model.Settings.AutoSaveUnknown}");
            other.Insert(PhonoCrate.Core.Demo.UnknownToc);
            for (var i = 0; i < 800 && (first.Ejected == 0 || model.Busy); i++) await Task.Delay(50);
            Assert.True(first.Ejected == 1 && !model.Busy, $"{first.Ejected} {model.Busy} {model.Status} | {string.Join(", ", model.Tracks.Select(t => t.State))}");
            // Die zweite CD bleibt liegen, und im ersten Laufwerk geht es weiter.
            await Task.Delay(5000);
            Assert.Equal((1, 1), (first.Ejected, other.Ejected));
            Assert.DoesNotContain("Laufwerk F:", model.DiscText);
            first.Insert(first.Toc);
            await Wait(() => first.Ejected == 2);
            await Task.Delay(2500);
            Assert.Equal(1, other.Ejected);
            // Erst auf Wunsch wird sie gezeigt.
            model.ReadAgain();
            first.Eject();
            await Wait(() => model.DiscText.Contains("Laufwerk F:"));
            await Task.Delay(300);
            Assert.Equal(1, other.Ejected);

            // Auswerfen trifft das Laufwerk mit der CD, aber nie eines mit laufender DVD-Sicherung.
            string? dvd = "F:";
            model.DvdDrive = () => dvd;
            await model.EjectAsync();
            Assert.Equal((3, 1), (first.Ejected, other.Ejected));
            Assert.Contains("DVD gesichert", model.Status);
            await model.EjectAsync("F");
            Assert.Equal(1, other.Ejected);
            dvd = null;
            await model.EjectAsync();
            Assert.Equal((3, 2), (first.Ejected, other.Ejected));
            // Auch danach ist noch dieses Laufwerk gemeint.
            await Wait(() => !model.DiscText.Contains("Laufwerk F:"));
            await model.EjectAsync();
            Assert.Equal((3, 3), (first.Ejected, other.Ejected));
            main.Close();
        }
        finally { MainModel.MoreDrives.Clear(); }
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task SprecherUndLaufwerkstest() => _stage.Session.Dispatch(async () =>
    {
        try
        {
            var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "laufwerkstest"), PlaySound = false, WatchDrives = false, CompareChecksums = false, DownloadCover = false, AutoStart = false, CheckForUpdates = false });
            main.Show();
            var model = (MainModel)main.DataContext!;
            var first = Inside<PhonoCrate.Core.SimulatedDrive>(model, "_demoDrive");
            var window = new DriveTestWindow(model, TimeSpan.FromMilliseconds(400));
            window.Show(main);
            string Said() => Inside<SelectableTextBlock>(window, "Status").Text ?? "";
            var start = Inside<Button>(window, "Start");
            Button By(string text) => window.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == text);
            void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(() => Said().Contains("Neu suchen"));
            // Solange das Fenster offen ist, liest sonst niemand. Ein zweites bekommt nichts.
            Assert.True(model.Busy && !start.IsEnabled);
            Assert.Null((await model.HoldDrivesAsync()).Hold);

            var other = new PhonoCrate.Core.SimulatedDrive(PhonoCrate.Core.Demo.UnknownToc, "F:") { About = new("BD-RE Beispiel 1.05", "SATA"), Disturb = (_, _) => Thread.Sleep(1) };
            (first.About, first.Disturb) = (new("DVD-RW Beispiel 2.01", "IDE/ATAPI", "0.0"), (_, _) => Thread.Sleep(1));
            MainModel.MoreDrives.Add(other);
            Click(By("Neu suchen"));
            await Wait(() => start.IsEnabled);
            Shoot(window, "laufwerkstest-bereit");
            Click(start);
            await Wait(() => Said() == "Fertig.");
            Shoot(window, "laufwerkstest-fertig");
            var report = Inside<SelectableTextBlock>(window, "_report").Text!;
            Assert.Contains("F: BD-RE Beispiel 1.05, SATA", report);
            Assert.Contains("F: Nur dieses Laufwerk ging auf.", report);
            Assert.Equal((1, 1), (first.Ejected, other.Ejected));
            Assert.False(start.IsEnabled);
            window.Close();
            Assert.False(model.Busy);
            main.Close();
        }
        finally { MainModel.MoreDrives.Clear(); }
        return true;
    }, CancellationToken.None);

    /// <summary>Videos kommen mit der Musik mit. Fehlen sie bei einer schon gespeicherten CD, werden sie nachgeholt, und erst dann geht das Laufwerk auf.</summary>
    [Fact]
    public Task SprecherUndMusikvideos() => _stage.Session.Dispatch(async () =>
    {
        var (folder, disc) = (Path.Combine(_stage.Folder, "musikvideos"), Path.Combine(_stage.Folder, "scheibe"));
        Directory.CreateDirectory(disc);
        await File.WriteAllBytesAsync(Path.Combine(disc, "clip_1.avi"), new byte[1_200_000]);
        await File.WriteAllBytesAsync(Path.Combine(disc, "start.exe"), new byte[1_200_000]);
        var audio = PhonoCrate.Core.Demo.Toc;
        var toc = new PhonoCrate.Core.Toc([.. audio.Tracks, new(audio.Tracks.Count + 1, audio.LeadOut + 11400, false)], audio.LeadOut + 11400 + 3000);
        object With(bool auto) => new { Language = "de", TargetFolder = folder, PlaySound = false, WatchDrives = false, CompareChecksums = false, DownloadCover = false, AutoStart = auto, EjectWhenDone = true, WriteMp3 = false, WriteLog = false, CheckForUpdates = false, Videos = 1 };
        var main = await SecondAsync(With(false));
        main.Show();
        var model = (MainModel)main.DataContext!;
        var drive = Inside<PhonoCrate.Core.SimulatedDrive>(model, "_demoDrive");
        drive.DataFolder = disc;
        drive.Insert(toc);
        model.ReadAgain();
        await Wait(() => model.HasDisc && model.HasVideos);
        var row = Assert.Single(model.Videos);
        // Ohne Namen in der Datenbank heißt das einzige Video wie das Album, und ein eigener Name bleibt.
        (model.Artist, model.Title) = ("Wer", "Ein Lied");
        row.Title = "Mein Clip";
        row.Selected = false;
        Assert.False(model.CanSaveVideos);
        Shoot(main, "videos-gefunden");
        await model.RipAsync();
        Assert.True(!row.Done && Directory.GetFiles(folder, "*Video*", SearchOption.AllDirectories).Length == 0, model.Status);
        main.Close();

        // Mit Automatik wird das Fehlende geholt, dann geht das Laufwerk auf.
        main = await SecondAsync(With(true));
        main.Show();
        model = (MainModel)main.DataContext!;
        drive = Inside<PhonoCrate.Core.SimulatedDrive>(model, "_demoDrive");
        (drive.DataFolder, drive.Disturb) = (disc, (_, _) => throw new IOException("Musik wird nicht noch einmal gelesen"));
        drive.Insert(toc);
        model.Settings.WatchDrives = true;
        for (var i = 0; i < 400 && drive.Ejected == 0; i++) await Task.Delay(50);
        Assert.True(drive.Ejected == 1, $"{model.Status} | {model.DiscText} | {string.Join(", ", model.Videos.Select(v => v.State))}");
        var file = Assert.Single(Directory.GetFiles(folder, "*Video*", SearchOption.AllDirectories));
        Assert.EndsWith("Ein Lied [Video].avi", file);
        Shoot(main, "videos-gespeichert");

        // In der Sammlung steht es beim Album.
        await Wait(() => model.Collection?.Items.Any(i => i.Record.Videos != null) == true);
        var view = new AlbumView(model, new Covers(model.Settings.ForCollection), _ => { });
        view.Show([[.. model.Collection!.Items.Where(i => i.Record.Videos != null)]]);
        Assert.Contains(Inside<WrapPanel>(view, "_videos").Children.OfType<Button>(), b => (b.Content as string)!.Contains("Ein Lied"));
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Der Ausschnitt ist immer quadratisch, bleibt im Bild und kommt jedes Mal aus dem ursprünglichen Bild.</summary>
    [Fact]
    public Task SprecherUndCoverZuschneiden() => _stage.Session.Dispatch(async () =>
    {
        using var drawn = new SkiaSharp.SKBitmap(600, 400);
        drawn.Erase(SkiaSharp.SKColors.Black);
        for (var x = 200; x < 400; x++) for (var y = 100; y < 300; y++) drawn.SetPixel(x, y, SkiaSharp.SKColors.Red);
        using var png = drawn.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var full = PhonoCrate.Core.OnlineData.ToCover(png.ToArray(), "")!;
        var window = new CropWindow(full, Pictures.Decode(full.Data), null, false);
        window.Show();
        await Task.Delay(50);
        var view = window.GetVisualDescendants().OfType<CropView>().Single();
        Assert.Equal(new PixelRect(100, 0, 400, 400), view.Part);
        // Bildpunkt im Fenster
        Point At(double x, double y)
        {
            var scale = Math.Min((view.Bounds.Width - 14) / 600, (view.Bounds.Height - 14) / 400);
            return view.TranslatePoint(new((view.Bounds.Width - 600 * scale) / 2 + x * scale, (view.Bounds.Height - 400 * scale) / 2 + y * scale), window)!.Value;
        }
        void Drag(Point a, Point b) { window.MouseDown(a, MouseButton.Left); window.MouseMove(b); window.MouseUp(b, MouseButton.Left); }
        static bool Near(PixelRect a, PixelRect b) => a.Width == a.Height && Math.Abs(a.X - b.X) < 4 && Math.Abs(a.Y - b.Y) < 4 && Math.Abs(a.Width - b.Width) < 4;
        // Neu aufziehen, an der Ecke ändern, verschieben, über den Rand hinaus.
        Drag(At(200, 100), At(400, 290));
        Assert.True(Near(view.Part, new(200, 100, 200, 200)), view.Part.ToString());
        await Task.Delay(50);
        Shoot(window, "zuschneiden");
        Drag(At(200, 100), At(250, 150));
        Assert.True(Near(view.Part, new(250, 150, 150, 150)), view.Part.ToString());
        Drag(At(300, 200), At(900, 900));
        Assert.Equal((600, 400), (view.Part.Right, view.Part.Bottom));
        var before = view.Part;
        window.MouseDown(At(50, 50), MouseButton.Left);
        window.MouseUp(At(50, 50), MouseButton.Left);
        Assert.Equal(before, view.Part);
        Drag(At(400, 300), At(0, 0));
        Assert.True(Near(view.Part, new(100, 0, 300, 300)), view.Part.ToString());
        // Tastatur
        before = view.Part;
        window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.Control);
        window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
        Assert.Equal(new PixelRect(before.X + 1, before.Y + 8, before.Width, before.Height), view.Part);
        window.KeyPressQwerty(PhysicalKey.NumPadSubtract, RawInputModifiers.None);
        Assert.Equal((before.Width - 16, before.Height - 16), (view.Part.Width, view.Part.Height));
        for (var i = 0; i < 60; i++) window.KeyPressQwerty(PhysicalKey.NumPadAdd, RawInputModifiers.None);
        Assert.Equal((400, 400), (view.Part.Width, view.Part.Height));
        window.Close();

        var cut = Crop.Cut(full, new(200, 100, 200, 200))!;
        using (var seen = SkiaSharp.SKBitmap.Decode(cut.Data)) Assert.Equal((200, 200, true), (seen.Width, seen.Height, seen.GetPixel(3, 3).Red > 240 && seen.GetPixel(196, 196).Red > 240));
        Assert.Equal((full, new PixelRect(200, 100, 200, 200)), Crop.Before(cut));
        Assert.Same(full, Crop.Cut(full, new(0, 0, 600, 400)));
        Assert.Null(Crop.Cut(new([1, 2, 3], "", "", ""), new(0, 0, 10, 10)));

        // Vom Hauptfenster aus, mit dem Weg zurück zum ganzen Bild.
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "zuschneiden"), PlaySound = false, WatchDrives = false, CompareChecksums = false, DownloadCover = false, AutoStart = false, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var crop = Inside<Button>(main, "CropButton");
        model.ReadAgain();
        await Wait(() => model.HasDisc && model.Artist != "");
        Assert.False(crop.IsVisible);
        model.UseCover(full);
        await Task.Delay(50);
        Assert.True(crop.IsVisible);
        async Task<CropWindow> Open()
        {
            crop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Wait(() => main.OwnedWindows.OfType<CropWindow>().Any());
            return main.OwnedWindows.OfType<CropWindow>().Single();
        }
        static void Press(Window w, string text) => w.GetVisualDescendants().OfType<Button>().Single(b => b.Content as string == text).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var ask = await Open();
        await Task.Delay(50);
        Press(ask, "Übernehmen");
        await Wait(() => model.CurrentCover != full);
        Assert.Equal(new PixelSize(400, 400), model.CoverImage!.PixelSize);
        Shoot(main, "zugeschnitten");
        ask = await Open();
        await Task.Delay(50);
        Press(ask, "Ganzes Bild");
        await Wait(() => model.CurrentCover == full);
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Bilder aus Browser und Explorer landen auf der Coverfläche, Ordner und Musik weiter im Fenster.</summary>
    [Fact]
    public Task SprecherUndCoverZiehen() => _stage.Session.Dispatch(async () =>
    {
        var folder = Path.Combine(_stage.Folder, "ziehen");
        var main = await SecondAsync(new { Language = "de", TargetFolder = folder, PlaySound = false, WatchDrives = false, CompareChecksums = false, DownloadCover = false, AutoStart = false, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var (place, here) = (Inside<Border>(main, "CoverPlace"), Inside<Border>(main, "CoverHere"));
        var picture = PhonoCrate.Core.Demo.CoverImage();
        static DataTransfer Html(byte[] picture)
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat("HTML Format"), System.Text.Encoding.UTF8.GetBytes($"<a href='x'><img src=\"data:image/jpeg;base64,{Convert.ToBase64String(picture)}\"></a>")));
            return data;
        }
        async Task<DataTransfer> File(string path)
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.File, Directory.Exists(path) ? (await main.StorageProvider.TryGetFolderFromPathAsync(new Uri(path)))! : (await main.StorageProvider.TryGetFileFromPathAsync(new Uri(path)))!));
            return data;
        }
        Point At() => place.TranslatePoint(new(90, 90), main)!.Value;
        void Drag(Avalonia.Input.Raw.RawDragEventType type, DataTransfer data) => main.DragDrop(At(), type, data, DragDropEffects.Copy);
        void Drop(DataTransfer data) { Drag(Avalonia.Input.Raw.RawDragEventType.DragEnter, data); Drag(Avalonia.Input.Raw.RawDragEventType.DragOver, data); Drag(Avalonia.Input.Raw.RawDragEventType.Drop, data); }

        // Ohne CD gibt es nichts, wozu das Bild gehören könnte.
        Drop(Html(picture));
        await Task.Delay(50);
        Assert.Null(model.CoverImage);
        model.ReadAgain();
        await Wait(() => model.HasDisc && model.Artist != "");
        await Task.Delay(50);
        Assert.Null(model.CoverImage);
        Shoot(main, "ziehen-leer");

        Drag(Avalonia.Input.Raw.RawDragEventType.DragEnter, Html(picture));
        Drag(Avalonia.Input.Raw.RawDragEventType.DragOver, Html(picture));
        Assert.True(here.IsVisible);
        await Task.Delay(50);
        Shoot(main, "ziehen-darueber");
        Drag(Avalonia.Input.Raw.RawDragEventType.DragLeave, Html(picture));
        Assert.False(here.IsVisible);
        Drop(Html(picture));
        await Wait(() => model.CoverImage != null);
        Assert.False(here.IsVisible);

        Directory.CreateDirectory(folder);
        var (image, music) = (Path.Combine(folder, "bild.JPG"), Path.Combine(folder, "lied.mp3"));
        System.IO.File.WriteAllBytes(image, picture);
        System.IO.File.WriteAllBytes(music, [1, 2, 3]);
        var before = model.CoverImage;
        Drop(await File(image));
        await Wait(() => model.CoverImage != before);
        // Ordner und Musik gehören nicht zum Cover.
        before = model.CoverImage;
        foreach (var other in new[] { folder, music })
        {
            model.Status = "";
            Drag(Avalonia.Input.Raw.RawDragEventType.DragEnter, await File(other));
            Assert.False(here.IsVisible);
            Drag(Avalonia.Input.Raw.RawDragEventType.Drop, await File(other));
            await Wait(() => model.Status == AlbumDrop.Nothing);
            Assert.Same(before, model.CoverImage);
        }

        // Strg+V: auch aus einem Textfeld, solange dort kein Text einzufügen ist.
        var box = Inside<TextBox>(main, "ArtistBox");
        box.Focus();
        await main.Clipboard!.SetDataAsync(await File(image));
        main.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
        await Wait(() => model.CoverImage != before);
        before = model.CoverImage;
        await main.Clipboard!.SetTextAsync("Wer");
        main.KeyPressQwerty(PhysicalKey.V, RawInputModifiers.Control);
        await Task.Delay(100);
        Assert.Same(before, model.CoverImage);
        Assert.Contains("Wer", model.Artist);
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Sprecher nachschlagen, auswählen und nach der Vorschau in die Dateien schreiben.</summary>
    [Fact]
    public Task SprecherNachschlagen() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "nachschlagen"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteFlac = true, WriteMp3 = false, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection?.Items.Count == 1 && !model.Busy && model.CanChange);
        var item = model.Collection!.Items[0];
        Assert.Empty(await model.EditAsync([new(item, new PhonoCrate.Core.TagEdit { Area = PhonoCrate.Core.Area.Audiobook }.Apply(item.Album, new Dictionary<int, (string, string)>()))], null, false, new Progress<int>()));
        await Wait(() => model.Collection.Items is [{ Album.IsAudiobook: true }] && model.CanChange);
        var list = new CollectionWindow(model, () => { }) { Width = 1200, Height = 800 };
        list.Show();
        Button Named(Window w, string text) => w.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && (b.Content as string ?? (b.Content as TextBlock)?.Text) == text);
        static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Wait(() => list.GetVisualDescendants().OfType<Button>().Any(b => b.IsEffectivelyVisible && b.Content as string == "Sprecher nachschlagen"));
        Click(Named(list, "Sprecher nachschlagen"));
        var window = ((Window)list).OwnedWindows.Concat(main.OwnedWindows).OfType<NarratorWindow>().Single();
        var (name, save) = (Inside<TextBox>(window, "_name"), Inside<Button>(window, "_save"));
        Assert.True(name.Text is null or "" && !save.IsEnabled);
        Click(Named(window, "Im Internet nachsehen"));
        await Wait(() => window.GetVisualDescendants().OfType<Button>().Any(b => b.Classes.Contains("name") && b.IsEffectivelyVisible));
        // Ein Fund allein ändert noch nichts.
        Assert.True(name.Text is null or "" && !save.IsEnabled);
        Click(Named(window, "Eva Beispiel"));
        Assert.Equal("Eva Beispiel", name.Text);
        await Wait(() => save.IsEnabled);
        await Task.Delay(300);
        Shoot(window, "sprecher-nachschlagen");
        Click(save);
        await Wait(() => window.OwnedWindows.OfType<EditWindow>().Any(w => Inside<Button>(w, "_next") is { IsEnabled: true }));
        var preview = window.OwnedWindows.OfType<EditWindow>().Single();
        Assert.Contains("Eva Beispiel", Inside<object>(preview, "_preview") is SelectableTextBlock t ? t.Text : (Inside<object>(preview, "_preview") as TextBox)?.Text);
        Assert.NotEqual("Eva Beispiel", model.Collection.Items[0].Album.Narrator);
        Click(Inside<Button>(preview, "_next"));
        await Wait(() => model.Collection.Items[0].Album.Narrator == "Eva Beispiel" && !preview.IsVisible);
        using (var file = TagLib.File.Create(Directory.GetFiles(model.Collection.Items[0].Folder, "*.flac", SearchOption.AllDirectories)[0]))
            Assert.Equal("Eva Beispiel", ((TagLib.Ogg.XiphComment)file.GetTag(TagLib.TagTypes.Xiph)).GetFirstField("NARRATOR"));
        await Wait(() => Inside<ListBox>(window, "_list").ItemCount == 0);
        window.Close();
        list.Close();
        main.Close();
        return true;
    }, CancellationToken.None);

    [Fact]
    public Task SprecherUndZweifelhafteTreffer() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "sprecher"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteFlac = true, WriteMp3 = false, CheckForUpdates = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection?.Items.Count == 1 && !model.Busy);
        bool Shown() => main.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(t) == "Gelesen von");
        Assert.False(Shown());
        model.AreaIndex = Array.IndexOf(PhonoCrate.Core.Areas.All, PhonoCrate.Core.Area.Audiobook);
        model.Narrator = "Eva Beispiel";
        await Task.Delay(50);
        Assert.True(Shown());
        Shoot(main, "sprecher-haupt");

        var item = model.Collection!.Items[0];
        var window = new EditWindow(model, [item]);
        window.Show();
        var (box, area) = (Inside<ComboBox>(window, "_narrator"), Inside<ComboBox>(window, "_area"));
        Assert.False(box.IsVisible);
        area.SelectedIndex = model.AreaIndex;
        Assert.True(box.IsVisible);
        box.Text = "Eva Beispiel, Otto Muster";
        await Task.Delay(50);
        Shoot(window, "sprecher-bearbeiten");
        window.Close();
        (item.Album.OwnArea, item.Album.Narrator) = (PhonoCrate.Core.Area.Audiobook, "Eva Beispiel");
        var list = new CollectionWindow(model, () => { }) { Width = 1200, Height = 800 };
        list.Show();
        await Wait(() => list.GetVisualDescendants().OfType<SelectableTextBlock>().Any(t => t.Text?.Contains("Gelesen von: Eva Beispiel") == true));
        list.Close();

        // Ein Treffer, der nur wegen der Länge passt, ist ein Vorschlag.
        typeof(MainModel).GetField("_recordPath", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, null);
        (model.Artist, model.Title) = ("", "");
        PhonoCrate.Core.AlbumInfo Guess(PhonoCrate.Core.Match match) => new() { Artist = "Fremde Band", Title = "Fremdes Album", Source = "GnuDB", Description = "Fremde Band", Match = match,
            Tracks = [.. model.Tracks.Select(t => new PhonoCrate.Core.TrackInfo { Number = t.Number, Title = $"Fremdes Lied {t.Number}", Artist = "Fremde Band" })] };
        void Results(PhonoCrate.Core.AlbumInfo a) => typeof(MainModel).GetMethod("ShowResults", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(model, [new List<string>(), new List<PhonoCrate.Core.AlbumInfo> { a }]);
        Results(Guess(PhonoCrate.Core.Match.None));
        Assert.Equal(("", "", "Eigene Angaben", true), (model.Artist, model.Title, model.SelectedAlbum?.Description, model.HasChoice));
        Assert.DoesNotContain(model.Tracks, t => t.Title.StartsWith("Fremd"));
        model.SelectedAlbum = model.Albums[0];
        Assert.Equal("Fremde Band", model.Artist);
        Assert.All(model.Tracks, t => Assert.StartsWith("Fremdes Lied", t.Title));
        // Wer unten etwas ändert, sieht die Treffer nicht mehr, und holt sie mit einem Knopf zurück.
        var (edition, back) = (Inside<ComboBox>(main, "EditionBox"), Inside<Button>(main, "EditionBack"));
        Assert.Equal((true, false), (edition.IsEffectivelyVisible, back.IsEffectivelyVisible));
        model.Tracks[0].Title = "Verbessert";
        Assert.Equal((false, true), (edition.IsEffectivelyVisible, back.IsEffectivelyVisible));
        await Task.Delay(50);
        Shoot(main, "edition-versteckt");
        model.Tracks[0].Title = "Fremdes Lied 1";
        Assert.Equal((true, false), (edition.IsEffectivelyVisible, back.IsEffectivelyVisible));
        model.Albums[0].ReleaseId = "kennung";
        model.Year = "1999";
        model.ReopenEdition();
        Assert.Equal((true, false, "Eigene Angaben", "kennung"), (edition.IsEffectivelyVisible, back.IsEffectivelyVisible, (edition.SelectedItem as PhonoCrate.Core.AlbumInfo)?.Description, model.SelectedAlbum?.ReleaseId));
        await Task.Delay(50);
        Shoot(main, "edition-wieder");
        model.SelectedAlbum = model.Albums[0];
        Assert.Equal("", model.Year);
        model.SelectedAlbum = model.Albums[^1];
        Assert.Equal("1999", model.Year);
        model.SelectedAlbum = model.Albums[0];
        model.Albums[0].ReleaseId = null;
        // Wer Künstler und Album überschreibt, hat eine andere CD.
        model.Artist = "Thomas Mann";
        Assert.All(model.Tracks, t => Assert.StartsWith("Fremdes Lied", t.Title));
        model.Title = "Der kleine Herr Friedemann";
        Assert.DoesNotContain(model.Tracks, t => t.Title.StartsWith("Fremd"));
        Assert.Equal("Eigene Angaben", model.SelectedAlbum?.Description);
        // Ein Blick auf einen Treffer oder eine neue Suche kostet die eigenen Eingaben nicht.
        foreach (var t in model.Tracks) t.Title = $"Kapitel {t.Number}";
        await Task.Delay(50);
        Shoot(main, "eigene-angaben");
        Assert.True(back.IsEffectivelyVisible);
        model.SelectedAlbum = model.Albums[0];
        Assert.Equal("Fremde Band", model.Artist);
        model.SelectedAlbum = model.Albums[^1];
        Assert.Equal(("Thomas Mann", "Der kleine Herr Friedemann", "Kapitel 1"), (model.Artist, model.Title, model.Tracks[0].Title));
        Results(Guess(PhonoCrate.Core.Match.Weak));
        Assert.Equal(("Thomas Mann", "Eigene Angaben", "Kapitel 1", 2), (model.Artist, model.SelectedAlbum?.Description, model.Tracks[0].Title, model.Albums.Count));
        // Ein sicherer Treffer verliert seine Titel nicht.
        Results(Guess(PhonoCrate.Core.Match.LengthsFit));
        Assert.Equal("Fremde Band", model.Artist);
        (model.Artist, model.Title) = ("Thomas Mann", "Der kleine Herr Friedemann");
        Assert.All(model.Tracks, t => Assert.StartsWith("Fremdes Lied", t.Title));

        // Hat MusicBrainz nicht geantwortet, geht neu Anlegen erst nach erneutem Nachsehen.
        var (asked, album) = (new Queue<(PhonoCrate.Core.AlbumInfo?, string)>([(null, "MusicBrainz ist überlastet."), (null, ""), (Guess(PhonoCrate.Core.Match.DiscId), "")]), Guess(PhonoCrate.Core.Match.None));
        SubmitWindow Ask()
        {
            var w = new SubmitWindow(album, PhonoCrate.Core.Demo.Toc, "", _ => Task.CompletedTask, () => Task.FromResult(asked.Dequeue()));
            w.Show();
            w.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked = true;
            return w;
        }
        Button Of(Window w, string text) => w.GetVisualDescendants().OfType<Button>().Single(b => b.Content is string s && s == text);
        void Press(Window w) => Of(w, "Noch einmal nachsehen").RaiseEvent(new(Button.ClickEvent));
        var submit = Ask();
        Shoot(submit, "eintragen-gestoert");
        Assert.Equal((true, false), (Of(submit, "Nachsehen und CD zuordnen").IsEnabled, Of(submit, "Neues Album eintragen").IsEnabled));
        Press(submit);
        Assert.False(Of(submit, "Neues Album eintragen").IsEnabled);
        Press(submit);
        Assert.True(Of(submit, "Neues Album eintragen").IsEnabled);
        submit.Close();
        submit = Ask();
        Press(submit);
        Assert.False(Of(submit, "Nachsehen und CD zuordnen").IsEnabled || Of(submit, "Neues Album eintragen").IsEnabled);
        submit.Close();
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
        // Die Vorschläge unter dem Genre machen die Zeile höher, aber nicht die Felder daneben.
        var (fields, year) = (main.FindControl<GenreTags>("GenrePart")!, main.FindControl<TextBox>("YearPart")!);
        fields.SetCurrentValue(GenreTags.KnownProperty, ["Pop", "Hard Rock", "Rap"]);
        await Task.Delay(100);
        main.UpdateLayout();
        var (line, artist) = (fields.GetVisualDescendants().OfType<Border>().First(), main.FindControl<TextBox>("ArtistBox")!);
        Assert.True(fields.Bounds.Height > year.Bounds.Height + 10);
        Assert.Equal(artist.Bounds.Height, year.Bounds.Height, 1.0);
        Assert.Equal(artist.Bounds.Height, line.Bounds.Height, 1.0);
        Assert.Equal(fields.TranslatePoint(default, main)!.Value.Y, year.TranslatePoint(default, main)!.Value.Y, 1.0);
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
