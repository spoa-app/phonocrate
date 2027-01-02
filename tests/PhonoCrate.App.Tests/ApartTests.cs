using PhonoCrate.Core;
using Avalonia.VisualTree;
using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Controls;
using PhonoCrate.App;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    // Jeder Test muss mit „return true“ enden. Sonst wartet Dispatch nicht auf ihn, und er besteht immer.
    private static CollectionWindow? Shown(MainWindow main) => (CollectionWindow?)typeof(MainWindow).GetField("_collection", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(main);
    private static async Task Wait(Func<bool> done) { for (var i = 0; i < 1200 && !done(); i++) await Task.Delay(50); Assert.True(done()); }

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
        // Die Einstellungen gehen auch von der Sammlung aus auf, aber nur einmal.
        await Wait(() => ((MainModel)main.DataContext!).Collection != null);
        main.ShowNewVersion(new AppUpdate.Release(new Version(99, 0, 0), "", "", "", 0), false);
        Assert.Contains("accent", collection.Settings.Classes);
        void Press() => collection.Settings.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Press();
        Press();
        var settings = Assert.Single(collection.OwnedWindows.OfType<SettingsWindow>());
        settings.Close(new Settings { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "leer"), PlaySound = false, WatchDrives = false, CheckForUpdates = false });
        await Wait(() => collection.GetVisualDescendants().OfType<SelectableTextBlock>().Any(t => t.Text == "Einstellungen gespeichert."));
        Assert.True(!main.IsVisible && collection.IsVisible && !collection.Settings.Classes.Contains("accent"));
        collection.Close();
        await Wait(() => closed);
        Assert.Null(Shown(main));
        return true;
    }, CancellationToken.None);

    /// <summary>Eine neue Version bleibt am Zahnrad und am Reiter „Updates“ zu sehen und zu hören, auch wenn die Zeile oben weg ist.</summary>
    [Fact]
    public Task NeueVersionBleibtSichtbar() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "leer"), PlaySound = false, WatchDrives = false, CheckForUpdates = false });
        main.Show();
        var (gear, line) = (main.FindControl<Button>("SettingsButton")!, main.FindControl<Border>("UpdateNote")!);
        static string? Spoken(Control c) => Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(c).GetName();
        Assert.Equal(("Einstellungen", false), (Spoken(gear), gear.Classes.Contains("accent")));
        var release = new AppUpdate.Release(new Version(99, 0, 0), "- Neu: **Fett** und mehr", "", "", 0);
        main.ShowNewVersion(release, true);
        Assert.Equal(("Einstellungen. Version 99.0.0 ist da.", true, true), (Spoken(gear), gear.Classes.Contains("accent"), line.IsVisible));
        // Wer „Später“ wählt, wird zur selben Version nicht noch einmal gestört.
        line.IsVisible = false;
        main.ShowNewVersion(release, true);
        Assert.True(!line.IsVisible && gear.Classes.Contains("accent"));

        var settings = new SettingsWindow(new Settings { CheckForUpdates = false }, known: release);
        settings.Show();
        Assert.Equal("Updates. Version 99.0.0 ist da.", Spoken(settings.FindControl<TabItem>("UpdatesTab")!));
        Assert.Contains("new", settings.FindControl<Border>("UpdatesMark")!.Classes);
        // „Schlüssel holen“ braucht nur, wer noch keinen hat.
        var (key, get) = (settings.FindControl<TextBox>("DiscogsKey")!, settings.FindControl<Button>("GetKey")!);
        Assert.True(get.IsVisible);
        key.Text = "abc";
        Assert.False(get.IsVisible);
        key.Text = "";
        Assert.True(get.IsVisible);
        settings.Close();

        main.ShowNewVersion(null, true);
        Assert.Equal(("Einstellungen", false), (Spoken(gear), gear.Classes.Contains("accent")));

        var box = new SelectableTextBlock();
        Notes.Show(box, "## 1.0\n\n- Neu: **Fett** und `mehr`\n- 2 ** 3");
        Assert.Equal("1.0\n\n•  Neu: Fett und mehr\n•  2 ** 3", Spoken(box));
        Assert.Equal(["1.0", "Fett"], box.Inlines!.OfType<Avalonia.Controls.Documents.Run>().Where(r => r.FontWeight == Avalonia.Media.FontWeight.SemiBold).Select(r => r.Text));
        main.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Nach dem Installieren bleibt „Jetzt neu starten“ da, auch während etwas läuft und nachdem die Einstellungen zu waren. Der Neustart wartet, bis alles fertig ist.</summary>
    [Fact]
    public Task NeustartNachUpdateGehtNichtVerloren() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "leer"), PlaySound = false, WatchDrives = false, CheckForUpdates = false });
        main.Show();
        var (line, text, button, restarts, before) = (main.FindControl<Border>("UpdateNote")!, main.FindControl<SelectableTextBlock>("UpdateText")!, main.FindControl<Button>("UpdateRestart")!, 0, Updater.Restart);
        var release = new AppUpdate.Release(new Version(99, 0, 0), "", "", "", 0);
        void Work(bool on) => typeof(MainModel).GetProperty("Busy")!.GetSetMethod(true)!.Invoke(main.DataContext, [on]);
        static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Updater.Restart = () => restarts++;
        try
        {
            var settings = new SettingsWindow(new Settings { CheckForUpdates = false }, known: release);
            settings.Show();
            Updater.Show(release, null, "");
            Assert.Equal("Version 99.0.0 wird geladen …", settings.FindControl<SelectableTextBlock>("AppState")!.Text);
            // Mitten im Laden zu: Es geht trotzdem weiter.
            settings.Close();
            Work(true);
            Updater.Show(null, release, "");
            Assert.True(line.IsVisible && button.IsEffectivelyVisible && button.IsEffectivelyEnabled);
            Assert.Equal("Version 99.0.0 ist installiert und läuft nach einem Neustart.", text.Text);
            settings = new SettingsWindow(new Settings { CheckForUpdates = false }, known: release);
            settings.Show();
            Assert.True(settings.FindControl<Button>("AppRestart")!.IsVisible && !settings.FindControl<Button>("AppInstall")!.IsVisible);
            settings.Close();
            // Eine spätere Suche räumt den Hinweis nicht weg.
            main.ShowNewVersion(null, true);
            Assert.True(line.IsVisible);

            Click(button);
            Assert.Equal("PhonoCrate startet von selbst neu, sobald alles fertig ist.", text.Text);
            Shoot(main, "neustart");
            await Task.Delay(4500);
            Assert.Equal(0, restarts);
            Work(false);
            await Wait(() => restarts == 1 && !main.IsVisible);
        }
        finally
        {
            Updater.Show(null, null, "");
            Updater.Restart = before;
            if (main.IsVisible) main.Close();
        }
        return true;
    }, CancellationToken.None);

    private static readonly List<MenuItem> _opened = [];
    static AccessTests() => Control.LoadedEvent.AddClassHandler<MenuItem>((m, _) => _opened.Add(m));

    /// <summary>Unter dem Künstler steht eine Rückfrage, wenn er in der Sammlung anders heißt. Ein Klick übernimmt ihn samt Titeln.</summary>
    [Fact]
    public Task KünstlerVertippt() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        var delay = ArtistHint.Delay;
        ArtistHint.Delay = TimeSpan.Zero;
        try
        {
            var item = model.Collection!.Items.First(i => i.Album.Artist.Split(' ').Any(w => w.Length > 6) && i.Album.Tracks.Any(t => t.Artist == i.Album.Artist));
            var right = item.Album.Artist;
            var word = right.Split(' ').First(w => w.Length > 6);
            var wrong = right.Replace(word, word[..3] + word[2] + word[3..]);
            var edit = new EditWindow(model, [item]);
            edit.Show();
            await Task.Delay(100);
            var box = edit.GetVisualDescendants().OfType<ComboBox>().First(c => c.IsEditable && c.Text == right);
            var hint = edit.GetVisualDescendants().OfType<ArtistHint>().Single();
            Assert.False(hint.IsVisible);
            int Named(string name) => edit.GetVisualDescendants().OfType<TextBox>().Count(t => t.Text == name);
            var before = Named(right);
            box.Text = wrong;
            Assert.Equal(before, Named(wrong));
            await Wait(() => hint.IsVisible);
            Assert.Contains($"„{right}“", hint.Children.OfType<SelectableTextBlock>().Single().Text);
            hint.Children.OfType<Button>().Single().RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal((false, right, before), (hint.IsVisible, box.Text, Named(right)));

            // Ein Rechtsklick auf eine Beschriftung oder einen Knopf kopiert den Text.
            Assert.Equal("Kopieren", Avalonia.Application.Current!.FindResource("StringTextFlyoutCopyText"));
            await Task.Delay(100);
            foreach (var text in new[] { "Album", "Vorschau" })
            {
                var label = edit.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == text && t.IsEffectivelyVisible);
                var at = label.TranslatePoint(new Avalonia.Point(5, 5), edit)!.Value;
                edit.MouseDown(at, Avalonia.Input.MouseButton.Right);
                edit.MouseUp(at, Avalonia.Input.MouseButton.Right);
                await Task.Delay(100);
                var menu = _opened.Last(m => m.Header as string == "Kopieren");
                menu.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
                await Task.Delay(50);
                Assert.Equal(text, await Avalonia.Input.Platform.ClipboardExtensions.TryGetTextAsync(edit.Clipboard!));
            }
            edit.Close();
        }
        finally { ArtistHint.Delay = delay; }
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
        await Wait(() => model.IsLast || model.NoDisc);
        Assert.StartsWith("Fertig", model.Status);
        Assert.Equal((keep, keep, !keep), (model.IsLast, model.HasView, model.NoDisc));
        if (!keep) { Assert.Empty(model.Tracks); model.ClosePlayer(); return true; }

        Assert.True(model.Title != "" && model.Tracks.Count == 4 && model.Tracks.All(t => t.State != ""));
        Assert.StartsWith("Zuletzt gelesene CD, nicht mehr im Laufwerk, 4 Titel", model.DiscText);
        Assert.Contains("FreeDB-ID", model.Details());
        Assert.Equal((true, false, "Tags schreiben", 4), (model.HasDisc, model.IsLocked, model.SaveText, model.Tracks.Count));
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

    /// <summary>Was nicht sauber erkannt wurde, lässt sich nach dem Auswerfen gleich verbessern, ohne dass die nächste CD es wegwischt.</summary>
    [Fact]
    public Task ZuletztGeleseneBearbeiten() => _stage.Session.Dispatch(async () =>
    {
        var (rip, home) = (Path.Combine(_stage.Folder, "rip"), Path.Combine(_stage.Folder, "daheim"));
        Directory.CreateDirectory(home);
        var main = await SecondAsync(new { Language = "de", TargetFolder = rip, CollectionFolder = home, PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteFlac = true, WriteMp3 = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var drive = (PhonoCrate.Core.SimulatedDrive)typeof(MainModel).GetField("_demoDrive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;
        var check = typeof(MainModel).GetMethod("Check", BindingFlags.Instance | BindingFlags.NonPublic)!;
        model.ReadAgain();
        await Wait(() => drive.Ejected == 1 && !model.Busy);
        check.Invoke(model, null);
        await Wait(() => model.IsLast);
        string[] Records() => Directory.GetFiles(rip, "cd-info*.json", SearchOption.AllDirectories);
        var before = Assert.Single(Records());

        // Eine Suche im Internet geht auch ohne CD.
        await model.SearchAsync();
        Assert.True(model.IsLast && model.Tracks.Count == 4);

        (model.Title, model.DiscNumber, model.DiscCount, model.Tracks[0].Title) = ("Nachgearbeitet", "2", "2", "Erstes Lied");
        var toc = drive.Toc;
        drive.Insert(new(toc.Tracks.Select(t => t with { Offset = t.Offset + 75 }), toc.LeadOut + 75));
        check.Invoke(model, null);
        await Wait(() => model.Status.StartsWith("Die neue CD wartet"));
        Assert.Equal((true, "Nachgearbeitet", "Erstes Lied"), (model.IsLast, model.Title, model.Tracks[0].Title));
        Shoot(main, "nachbearbeiten");

        drive.Eject();
        check.Invoke(model, null);
        await Wait(() => !(bool)typeof(MainModel).GetField("_checking", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!);
        await model.RipAsync();
        Assert.StartsWith("Fertig. Neu getaggt", model.Status);
        Assert.True(model.IsLast && model.Title == "Nachgearbeitet");
        var after = Assert.Single(Records());
        Assert.NotEqual(Path.GetDirectoryName(before), Path.GetDirectoryName(after));
        Assert.False(Directory.Exists(Path.GetDirectoryName(before)));
        var record = PhonoCrate.Core.AlbumRecord.Load(after);
        Assert.Equal(("Nachgearbeitet", 2, 2, "Erstes Lied"), (record.Album.Title, record.Album.DiscNumber, record.Album.DiscCount, record.Album.Tracks[0].Title));
        foreach (var file in record.Tracks[0].Files)
        {
            Assert.StartsWith("201 - Erstes Lied", file);
            using var tags = TagLib.File.Create(Path.Combine(Path.GetDirectoryName(after)!, file));
            Assert.Equal(("Erstes Lied", "Nachgearbeitet", 2u), (tags.Tag.Title, tags.Tag.Album, tags.Tag.Disc));
        }
        Assert.Equal(2, record.Tracks[0].Files.Count);

        // Derselbe Ordner auf das Fenster gezogen: Er liegt nicht in der Sammlung und bleibt im Ordner für gerippte CDs.
        var folder = Path.GetDirectoryName(after)!;
        Assert.Single(AlbumDrop.Find([folder]));
        Assert.Single(AlbumDrop.Find([.. Directory.GetFiles(folder)]));
        Assert.Single(AlbumDrop.Find([rip]));
        Assert.Empty(AlbumDrop.Find([home]));
        var told = "";
        await AlbumDrop.OpenAsync(main, model, [home], t => told = t);
        Assert.StartsWith("Hier liegt keine cd-info.json", told);
        var open = AlbumDrop.OpenAsync(main, model, [.. Directory.GetFiles(folder)], t => told = t);
        await Wait(() => main.OwnedWindows.OfType<EditWindow>().Any());
        var edit = main.OwnedWindows.OfType<EditWindow>().Single();
        T Field<T>(string name) => (T)typeof(EditWindow).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(edit)!;
        (Field<ComboBox>("_disc").Text, Field<ComboBox>("_album").Text) = ("1", "Gezogen");
        void Next() => Field<Button>("_next").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Next();
        await Wait(() => Field<Button>("_back").IsVisible);
        Assert.DoesNotContain("..", Field<SelectableTextBlock>("_preview").Text);
        Shoot(edit, "gezogen");
        Next();
        await open;
        var last = Assert.Single(Records());
        Assert.Equal(("Gezogen", 1), (PhonoCrate.Core.AlbumRecord.Load(last).Album.Title, PhonoCrate.Core.AlbumRecord.Load(last).Album.DiscNumber));
        Assert.Empty(Directory.GetFiles(home, "cd-info*", SearchOption.AllDirectories));
        // Das Hauptfenster zeigt dieselbe CD und zieht mit.
        await Wait(() => model.Title == "Gezogen");
        Assert.Equal((true, "1", Path.GetDirectoryName(last)), (model.IsLast, model.DiscNumber, model.LastFolder));

        drive.Insert(drive.Toc);
        check.Invoke(model, null);
        await Wait(() => !model.IsLast && model.Tracks.Count == 4 && !model.Busy);
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    /// <summary>Ein Handscanner tippt die Nummer und Enter, ins eigene Feld oder in das, in dem der Cursor gerade steht.</summary>
    [Fact]
    public Task StrichcodeStattName() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "strichcode"), PlaySound = false, WatchDrives = false, CompareChecksums = false, AutoStart = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var drive = (PhonoCrate.Core.SimulatedDrive)typeof(MainModel).GetField("_demoDrive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;
        drive.Insert(PhonoCrate.Core.Demo.UnknownToc);
        model.ReadAgain();
        await Wait(() => model.Status.StartsWith("Diese CD ist nicht bekannt"));
        Assert.Equal("", model.Artist);
        Shoot(main, "strichcode");
        // Nur wer die CD nicht findet, bekommt das Eintragen angeboten, und ohne Häkchen und Namen geht dort nichts.
        var opened = new List<string>();
        Button[] Ways(out SubmitWindow window)
        {
            var (album, toc, code) = model.ToSubmit()!.Value;
            (window = new(album, toc, code, page => { opened.Add(page); return Task.CompletedTask; })).Show();
            var on = window.GetVisualDescendants().OfType<CheckBox>().Single();
            var ways = window.GetVisualDescendants().OfType<Button>().Where(b => b.IsVisible && b.Content is string t && t != "Schließen").ToArray();
            Assert.All(ways, b => Assert.False(b.IsEnabled));
            on.IsChecked = true;
            return ways;
        }
        Assert.True(model.CanSubmit);
        var empty = Ways(out var submit);
        Assert.Equal([true, false], empty.Select(b => b.IsEnabled));
        submit.Close();
        (model.Artist, model.Title) = ("Die Demoband", "Selbst getippt");
        foreach (var t in model.Tracks) t.Title = $"Stück {t.Number}";
        var full = Ways(out submit);
        Shoot(submit, "eintragen");
        foreach (var b in full) b.RaiseEvent(new(Button.ClickEvent));
        await Wait(() => opened.Count == 2);
        Assert.StartsWith("https://musicbrainz.org/cdtoc/attach?id=", opened[0]);
        Assert.Contains("value=\"Selbst getippt\"", File.ReadAllText(opened[1]));
        File.Delete(opened[1]);
        submit.Close();

        model.Barcode = "724352190202";
        await model.SearchAsync(true);
        Assert.StartsWith("Das ist kein gültiger Strichcode", model.Status);
        model.Barcode = "724352190201";
        await model.SearchAsync(true);
        Assert.Equal(("Testsignale", "724352190201", false), (model.Title, model.Barcode, model.BarcodeReady));
        Assert.False(model.CanSubmit);

        // Der Künstler oben zieht die Titel mit, die genauso oder nur vertippt heißen. Gäste bleiben.
        var was = (model.Artist, model.Tracks.Select(t => t.Artist).ToList());
        model.Artist = "Alanis Morrisette";
        Assert.All(model.Tracks, t => Assert.Equal("Alanis Morrisette", t.Artist));
        (model.Tracks[1].Artist, model.Tracks[2].Artist) = ("Ein Gast", "Alanis Morisette");
        model.Artist = "Alanis Morissette";
        Assert.Equal(["Alanis Morissette", "Ein Gast", "Alanis Morissette"], model.Tracks.Take(3).Select(t => t.Artist));
        model.Artist = was.Item1;
        for (var n = 0; n < model.Tracks.Count; n++) model.Tracks[n].Artist = was.Item2[n];

        // Wer den Bereich wählt, bekommt dessen Genre, und beim Zurückschalten das alte.
        var areas = main.GetVisualDescendants().OfType<ComboBox>().Single(c => c.ItemsSource is string[] names && names.Contains("Hörbücher"));
        model.Genre = "misc";
        areas.SelectedItem = "Hörbücher";
        Assert.Equal("Hörbuch", model.Genre);
        areas.SelectedItem = "Klassik";
        Assert.Equal("Klassik", model.Genre);
        areas.SelectedItem = "Musik";
        Assert.Equal(("misc", 0), (model.Genre, model.AreaIndex));

        model.ReadAgain();
        await Wait(() => model.Status.StartsWith("Diese CD ist nicht bekannt"));
        Assert.Equal("", model.Barcode);
        var artist = main.FindControl<TextBox>("ArtistBox")!;
        main.Activate();
        artist.Focus();
        Avalonia.Headless.HeadlessWindowExtensions.KeyTextInput(main, "0724352190201");
        Avalonia.Headless.HeadlessWindowExtensions.KeyPress(main, Avalonia.Input.Key.Enter, Avalonia.Input.RawInputModifiers.None, Avalonia.Input.PhysicalKey.Enter, null);
        await Wait(() => model.Title == "Testsignale");
        Assert.Equal(("0724352190201", "Die Demoband"), (model.Barcode, model.Artist));
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    /// <summary>Die Webcam sucht das Album und schließt sich, die Seite fürs Handy bleibt für die nächste CD offen.</summary>
    [Fact]
    public Task StrichcodeMitKameraUndHandy() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "scannen"), PlaySound = false, WatchDrives = false, CompareChecksums = false, AutoStart = false });
        var model = (MainModel)main.DataContext!;
        main.Show();
        var drive = (PhonoCrate.Core.SimulatedDrive)typeof(MainModel).GetField("_demoDrive", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!;
        drive.Insert(PhonoCrate.Core.Demo.UnknownToc);
        model.ReadAgain();
        await Wait(() => model.Status.StartsWith("Diese CD ist nicht bekannt"));

        var file = BarcodePicture("0724352190201");
        var stopped = 0;
        var connected = Camera.List;
        Camera.List = () => [new("Testkamera", async (frame, ct) =>
        {
            await Task.Yield();
            _ = Task.Run(async () => { while (!ct.IsCancellationRequested) { frame(file); await Task.Delay(50); } });
            return () => { stopped++; return Task.CompletedTask; };
        })];
        try
        {
            var closed = false;
            var scan = new ScanWindow(model);
            scan.Closed += (_, _) => closed = true;
            scan.Show(main);
            await Wait(() => closed && stopped == 1 && model.Title == "Testsignale");
            Assert.Equal("724352190201", model.Barcode.TrimStart('0'));
            Assert.Equal("Testkamera", model.Settings.Camera);

            model.ReadAgain();
            await Wait(() => model.Status.StartsWith("Diese CD ist nicht bekannt"));
            Camera.List = () => [];
            ScanWindow.OwnAddresses = () => [System.Net.IPAddress.Loopback];
            scan = new ScanWindow(model);
            scan.Show(main);
            string State() => string.Join("|", scan.GetVisualDescendants().OfType<SelectableTextBlock>().Select(t => t.Text));
            await Wait(() => State().Contains("Keine Kamera gefunden"));
            scan.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
            await Wait(() => State().Contains("http://"));
            await Task.Delay(200);
            Shoot(scan, "strichcode-handy");
            var address = State().Split('|').Single(t => t.StartsWith("http://"));
            using var http = new HttpClient();
            var answer = await Task.Run(async () => await (await http.PostAsync(address, new ByteArrayContent(file))).Content.ReadAsStringAsync());
            Assert.Equal("724352190201\nDie Demoband – Testsignale", answer.TrimStart('0'));
            Assert.Equal("Testsignale", model.Title);
            Assert.True(scan.IsVisible);
            Assert.True(model.Settings.ScanByPhone);
            scan.Close();
            await Assert.ThrowsAsync<HttpRequestException>(() => Task.Run(() => http.GetAsync(address)));
        }
        finally { (Camera.List, ScanWindow.OwnAddresses) = (connected, PhonoCrate.Core.PhoneScan.OwnAddresses); }
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);

    private static byte[] BarcodePicture(string code)
    {
        var matrix = new ZXing.BarcodeWriterGeneric { Format = ZXing.BarcodeFormat.EAN_13, Options = new() { Width = 600, Height = 300, Margin = 12 } }.Encode(code);
        using var picture = new Avalonia.Media.Imaging.WriteableBitmap(new Avalonia.PixelSize(matrix.Width, matrix.Height), new Avalonia.Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using (var frame = picture.Lock())
            for (var y = 0; y < matrix.Height; y++) for (var x = 0; x < matrix.Width; x++) System.Runtime.InteropServices.Marshal.WriteInt32(frame.Address, y * frame.RowBytes + 4 * x, matrix[x, y] ? unchecked((int)0xFF202020) : unchecked((int)0xFFE0E0E0));
        using var file = new MemoryStream();
        picture.Save(file, 100);
        return file.ToArray();
    }
}
