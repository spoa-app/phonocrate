using Avalonia.Input.Platform;
using Avalonia.LogicalTree;
using System.Reflection;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using PhonoCrate.App;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

/// <summary>Öffnet jedes Fenster ohne Bildschirm und prüft, ob es sich mit Tastatur, Bildschirmleseprogramm, Kontrastdesign und großer Schrift bedienen lässt.</summary>
public sealed partial class AccessTests : IClassFixture<AccessTests.Stage>
{
    /// <summary>Startet die Oberfläche in der Demo mit einer gespeicherten CD.</summary>
    public sealed class Stage : IDisposable
    {
        public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(Stage), AvaloniaTestIsolationLevel.PerAssembly);
        public string Folder { get; } = Directory.CreateTempSubdirectory("phonocrate-").FullName;
        public MainWindow? Main { get; set; }

        public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

        public void Dispose()
        {
            Session.Dispose();
            try { Directory.Delete(Folder, true); } catch (IOException) { }
        }
    }

    private static readonly Look.Contrast Night = new(Colors.Black, Colors.White, Color.Parse("#1AEBFF"), Colors.Black, Colors.Black, Colors.Yellow, Color.Parse("#3FF23F"));
    private static readonly Look.Contrast Day = new(Colors.White, Colors.Black, Color.Parse("#37006E"), Colors.White, Colors.White, Colors.Black, Color.Parse("#600000"));
    private static readonly Color Blue = Color.Parse("#0078D7");
    private readonly Stage _stage;

    public AccessTests(Stage stage) => _stage = stage;

    [Fact]
    public Task JedesBedienelementHatEinenNamen() => InEveryWindow((name, window) =>
        Interactive(window).Where(c => Name(c) is var n && (string.IsNullOrWhiteSpace(n) || n.Contains("PhonoCrate.") || n.Contains("Avalonia.") || n.Contains(" { "))).Select(c => $"{name}: {c.GetType().Name} „{Name(c)}“ bei {c.TranslatePoint(default, window)}"));

    [Fact]
    public Task DieTabulatortasteErreichtAllesUndLäuftImKreis() => InEveryWindow((name, window) =>
    {
        var problems = new List<string>();
        var order = new List<Control>();
        for (var i = 0; i < 200; i++)
        {
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            if (window.FocusManager?.GetFocusedElement() is not Control now) break;
            if (order.Contains(now)) { if (now != order[0]) problems.Add($"{name}: Nach „{Name(order[^1])}“ geht es zurück zu „{Name(now)}“ statt zum Anfang „{Name(order[0])}“"); break; }
            order.Add(now);
        }
        if (order.Count == 0) problems.Add($"{name}: Die Tabulatortaste kommt nirgends an (sichtbar {window.IsVisible}, aktiv {window.IsActive}, bedienbar {window.IsEffectivelyEnabled})");
        // Von einer Gruppe aus Reitern oder Zeilen ist immer nur eine ein Halt, dazwischen führen die Pfeiltasten.
        problems.AddRange(Interactive(window).Where(c => c is not (TabItem or ListBoxItem or ListBox) && c.TemplatedParent is not ButtonSpinner && c.IsEffectivelyEnabled && !order.Any(o => o == c || c.IsVisualAncestorOf(o))).Select(c => $"{name}: „{Name(c)}“ ist nicht erreichbar"));
        // Die Knöpfe am unteren Rand kommen nach dem Inhalt.
        if (order.FindIndex(c => c is TabItem) is >= 0 and var tab) order = [.. order.Skip(tab), .. order.Take(tab)];
        if (order.FindIndex(c => c is Button b && b.Classes.Contains("accent") && b.FindAncestorOfType<GenreTags>() == null) is >= 0 and var end && order.Skip(end).Any(c => c is TextBox)) problems.Add($"{name}: „{Name(order[end])}“ kommt vor den Eingabefeldern");
        return problems;
    });

    [Theory]
    [InlineData("hell", 4.5), InlineData("dunkel", 4.5), InlineData("Kontrast dunkel", 7), InlineData("Kontrast hell", 7)]
    public Task TextIstGutZuLesen(string look, double least) => InEveryWindow((name, window) => TooWeak(window, least).Select(p => $"{look}, {name}: {p}"), () =>
    {
        Look.Apply(Application.Current!, Blue, look == "Kontrast dunkel" ? Night : look == "Kontrast hell" ? Day : null);
        if (!look.StartsWith("Kontrast")) Application.Current!.RequestedThemeVariant = look == "hell" ? ThemeVariant.Light : ThemeVariant.Dark;
    });

    [Theory]
    [InlineData(1.5), InlineData(2.25)]
    public Task GroßeSchriftBleibtErreichbar(double scale) => InEveryWindow((name, window) =>
    {
        var scroll = window.Content as ScrollViewer;
        if (scroll == null) return [$"{name}: nicht vergrößert"];
        return Interactive(window).Where(c => !c.GetVisualAncestors().TakeWhile(a => a != scroll).Any(a => a is ScrollViewer) && c.TranslatePoint(new Point(c.Bounds.Width, c.Bounds.Height), window) is { } p
            && (p.X + scroll.Offset.X > scroll.Extent.Width + 1 || p.Y + scroll.Offset.Y > scroll.Extent.Height + 1)).Select(c => $"{name}: „{Name(c)}“ liegt außerhalb");
    }, () => Look.TextScale = scale);

    public static TheoryData<string> Languages => new(Texts.Languages.Select(l => l.Code));

    /// <summary>Übersetzungen sind oft länger als der deutsche Text. Nichts darf dabei abgeschnitten werden oder aus dem Fenster rutschen.</summary>
    [Theory, MemberData(nameof(Languages))]
    public Task JedeSpracheHatPlatz(string language) => InEveryWindow((name, window) =>
        Interactive(window).Concat(window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.TextTrimming == TextTrimming.None && !string.IsNullOrWhiteSpace(t.Text)))
            .Where(c => IsCut(c, window)).Select(c => $"{language}, {name}: „{(c as TextBlock)?.Text ?? Name(c)}“ ist abgeschnitten"), () => SetLanguage(language));

    /// <summary>Das Hauptfenster nimmt die Sprache aus den Einstellungen, die übrigen Fenster die laufende.</summary>
    private void SetLanguage(string language)
    {
        var path = Path.Combine(_stage.Folder, "einstellungen.json");
        var settings = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
        settings["Language"] = language;
        File.WriteAllText(path, settings.ToJsonString());
        Texts.Use(language);
    }

    private static bool IsCut(Control c, Window window)
    {
        if (c is TextBlock { TextWrapping: TextWrapping.NoWrap } t && t.TextLayout.WidthIncludingTrailingWhitespace > t.Bounds.Width + 1) return true;
        // Bricht eine Zeile mitten im Wort um, ist der Platz zu schmal. Im Japanischen ist das üblich.
        if (c is TextBlock { TextWrapping: TextWrapping.Wrap, Text: { } words } w && w.TextLayout.TextLines.Skip(1).Any(l => l.FirstTextSourceIndex is var i && i > 0 && i < words.Length && char.IsLetter(words[i - 1]) && char.IsLetter(words[i]) && words[i] < 0x2E80)) return true;
        foreach (var a in c.GetVisualAncestors().OfType<Control>())
        {
            // Was in einem Rollbereich steht, lässt sich erreichen, solange er in diese Richtung rollt.
            if (a is ScrollContentPresenter { CanHorizontallyScroll: true }) return false;
            if (a is TextBox) return false;
            // Von rechts nach links liegt der Anfang eines Elements rechts.
            if ((a.ClipToBounds || a == window) && new[] { default, new Point(c.Bounds.Width, 0) }.Any(corner => c.TranslatePoint(corner, a) is { } p && (p.X > a.Bounds.Width + 1 || p.X < -1))) return true;
        }
        return false;
    }

    private static string? Name(Control c) => ControlAutomationPeer.CreatePeerForElement(c).GetName();

    private static IEnumerable<Control> Interactive(Window window) => window.GetVisualDescendants().OfType<Control>()
        .Where(c => c is not (ScrollViewer or SelectableTextBlock) && c is { Focusable: true, IsEffectivelyVisible: true } && (c.TemplatedParent == null || c is ListBoxItem or TextBox || c.TemplatedParent is ButtonSpinner));

    private static unsafe IEnumerable<string> TooWeak(Window window, double least)
    {
        var problems = new List<string>();
        using var frame = window.CaptureRenderedFrame()!.Lock();
        foreach (var text in window.GetVisualDescendants().OfType<TextBlock>().Where(t => t is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true, Foreground: ISolidColorBrush } && !string.IsNullOrWhiteSpace(t.Text)))
        {
            var area = new Rect(text.TranslatePoint(default, window)!.Value, text.Bounds.Size);
            foreach (var a in text.GetVisualAncestors().OfType<Control>().Where(a => a.ClipToBounds)) area = area.Intersect(new Rect(a.TranslatePoint(default, window)!.Value, a.Bounds.Size));
            area = area.Intersect(new Rect(0, 0, frame.Size.Width, frame.Size.Height));
            if (area.Width < 3 || area.Height < 6) continue;
            // Der Hintergrund ist die häufigste Farbe hinter dem Text.
            var pixels = new Dictionary<uint, int>();
            for (var y = (int)area.Y; y < (int)area.Bottom; y++)
                for (var x = (int)area.X; x < (int)area.Right; x++)
                    if (((uint*)(frame.Address + y * frame.RowBytes))[x] is var p) pixels[p] = pixels.GetValueOrDefault(p) + 1;
            var most = pixels.MaxBy(p => p.Value).Key;
            var (first, green, third) = ((byte)most, (byte)(most >> 8), (byte)(most >> 16));
            var back = frame.Format == Avalonia.Platform.PixelFormat.Bgra8888 ? Color.FromRgb(third, green, first) : Color.FromRgb(first, green, third);
            var brush = (ISolidColorBrush)text.Foreground!;
            var opacity = brush.Opacity * brush.Color.A / 255 * text.GetSelfAndVisualAncestors().OfType<Visual>().Aggregate(1.0, (o, v) => o * v.Opacity);
            byte Over(byte a, byte b) => (byte)(b + (a - b) * opacity);
            if (opacity == 0) continue;
            var ratio = Look.Ratio(Color.FromRgb(Over(brush.Color.R, back.R), Over(brush.Color.G, back.G), Over(brush.Color.B, back.B)), back);
            if (ratio < least) problems.Add($"Kontrast {ratio:0.0} statt {least}: „{text.Text}“");
        }
        return problems;
    }

    private Task InEveryWindow(Func<string, Window, IEnumerable<string>> check, Action? before = null) => _stage.Session.Dispatch(async () =>
    {
        var problems = new List<string>();
        async Task Check(string name, Window window)
        {
            await Task.Delay(150);
            // Meldet sich inzwischen ein Fenster eines anderen Tests, ginge die Tabulatortaste dorthin.
            window.Activate();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            problems.AddRange(check(name, window));
        }
        async Task Open(string name, Window window)
        {
            window.Show();
            window.Activate();
            await Check(name, window);
            window.Close();
        }
        static Window Create(Type type, params object?[] arguments) => (Window)type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).First(c => c.GetParameters().Length == arguments.Length).Invoke(arguments);

        try
        {
            var model = (MainModel)(await StartAsync()).DataContext!;
            before?.Invoke();
            var main = new MainWindow();
            main.Show();
            main.Activate();
            // Kommt die Antwort aus dem Netz erst während der Prüfung, springt die Tastatur mittendrin zu „Künstler“.
            var own = (MainModel)main.DataContext!;
            for (var i = 0; i < 300 && !(own.IsStored || own.LookFailed || Inside<bool>(own, "_looked") || own.Status.Contains("Testsignale")); i++) await Task.Delay(100);
            await Check("Hauptfenster", main);
            // Der Kopf der Titelliste erscheint sonst nur mit einer CD im Laufwerk.
            main.FindControl<CheckBox>("AllTracks")!.GetLogicalAncestors().OfType<DockPanel>().First().IsVisible = true;
            await Check("Titelliste", main);
            var tabs = main.GetVisualDescendants().OfType<TabControl>().ToList();
            tabs[0].SelectedIndex = 1;
            await Check("DVD", main);
            main.GetVisualDescendants().OfType<TabControl>().Last().SelectedIndex = 1;
            await Task.Delay(50);
            foreach (var e in main.GetVisualDescendants().OfType<Expander>()) e.IsExpanded = true;
            await Check("DVD-Einstellungen", main);
            // Der Verweis auf Discogs steht nur da, wenn die Angaben von dort kommen.
            tabs[0].SelectedIndex = 0;
            var credit = main.GetVisualDescendants().OfType<HyperlinkButton>().Single(h => h.Content as string == MainModel.DataCredit);
            credit.IsVisible = ((Control)credit.Parent!).IsVisible = true;
            await Check("Hauptfenster mit Herkunft", main);
            var release = new AppUpdate.Release(new Version(99, 0, 0), "", "", "", 0);
            main.ShowNewVersion(release, true);
            await Check("Hauptfenster mit neuer Version", main);
            main.ShowNewVersion(null, false);
            main.Hide();

            // Ohne Abfrage im Netz bleibt der Reiter „Updates“ markiert.
            var plain = model.Settings.Clone();
            plain.CheckForUpdates = false;
            var settings = new SettingsWindow(plain, known: release);
            settings.Show();
            settings.Activate();
            await Task.Delay(50);
            var pages = settings.GetVisualDescendants().OfType<TabControl>().First();
            for (var i = 0; i < pages.ItemCount; i++)
            {
                pages.SelectedIndex = i;
                ((TabItem)pages.Items[i]!).Focus();
                await Check($"Einstellungen, {((TabItem)pages.Items[i]!).Header as string ?? "Updates"}", settings);
            }
            settings.Close();

            // Mit einem angehaltenen Stück zeigt auch das Hauptfenster die Leiste.
            var songs = model.Collection!.Items.SelectMany(i => model.PlayItems(i)).ToList();
            model.Player.Add(songs);
            ((MainModel)main.DataContext!).Player.Add(songs);
            tabs[0].SelectedIndex = 0;
            main.Show();
            main.Activate();
            await Check("Hauptfenster mit Leiste", main);
            main.Hide();
            var queue = Create(typeof(QueueWindow), model);
            queue.Show();
            queue.Activate();
            queue.GetVisualDescendants().OfType<ListBox>().First().SelectAll();
            queue.GetVisualDescendants().OfType<Slider>().First().Value = 5;
            model.Player.AutoDj = true;
            await Check("Warteschlange", queue);
            model.Player.AutoDj = false;
            queue.Close();
            var decks = Create(typeof(DeckWindow), model);
            decks.Show();
            decks.Activate();
            decks.GetVisualDescendants().OfType<ListBox>().First().SelectedIndex = 0;
            await Check("DJ-Decks, leer", decks);
            var mixer = model.OpenDecks();
            for (var i = 0; i < 2; i++) mixer.Load(i, model.Player.Items[i]);
            for (var i = 0; i < 200 && (mixer[0].Reading || mixer[1].Reading); i++) await Task.Delay(50);
            await Check("DJ-Decks", decks);
            decks.Close();
            model.Player.Clear();
            await Open("Warteschlange, leer", Create(typeof(QueueWindow), model));
            await Open("Sammlung", new CollectionWindow(model));
            await Open("Sammlung, schmal", new CollectionWindow(model) { Width = 1 });
            var single = new CollectionWindow(model);
            single.Show();
            single.Activate();
            single.GetVisualDescendants().OfType<ComboBox>().First(c => c.ItemCount == 3 && c.Items[2] is string s && s == Texts.T("Einzelne Titel")).SelectedIndex = 2;
            await Check("Sammlung, einzelne Titel", single);
            single.Close();
            var connected = Camera.List;
            Camera.List = () => [new("Testkamera", (_, _) => Task.FromResult(() => Task.CompletedTask))];
            ScanWindow.OwnAddresses = () => [System.Net.IPAddress.Loopback, System.Net.IPAddress.Parse("127.0.0.2")];
            var scan = new ScanWindow(model);
            scan.Show();
            scan.Activate();
            await Task.Delay(200);
            await Check("Strichcode, Webcam", scan);
            scan.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
            await Task.Delay(300);
            await Check("Strichcode, Handy", scan);
            scan.Close();
            await Open("Bei MusicBrainz eintragen", new SubmitWindow(new() { Artist = "Die Demoband", Title = "Testsignale" }, PhonoCrate.Core.Demo.Toc, "", _ => Task.CompletedTask));
            await model.Web.SwitchAsync(true);
            var web = Create(typeof(WebWindow), model);
            web.Show();
            web.Activate();
            await Task.Delay(300);
            await Check("Im Browser hören", web);
            web.Close();
            await model.Web.SwitchAsync(false);
            (Camera.List, ScanWindow.OwnAddresses) = (connected, PhoneScan.OwnAddresses);
            await Open("Auswahl wird geöffnet", DvdSicherung.Oberflaeche.Auswahl.Hinweis(new()));
            await Open("Alte Musik", Create(typeof(ImportWindow), model));
            var items = model.Collection!.Items.ToList();
            var covers = new CoverWindow(model, items[0].Album);
            covers.Show();
            covers.Activate();
            for (var i = 0; i < 60 && covers.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault() == null; i++) await Task.Delay(100);
            covers.GetVisualDescendants().OfType<ListBox>().Single().SelectedIndex = 0;
            await Check("Cover suchen", covers);
            covers.Close();
            await Open("Cover suchen, Lied", new CoverWindow(model, items[0].Album, items[0].Album.Tracks[0]));
            var whole = OnlineData.ToCover(Demo.CoverImage(), "")!;
            await Open("Cover zuschneiden", new CropWindow(whole, Pictures.Decode(whole.Data), new(10, 10, 100, 100), true));
            var picture = new PictureWindow("Die Demoband Testsignale", Demo.CoverImage, _ => Task.CompletedTask);
            picture.Show();
            picture.Activate();
            await Task.Delay(300);
            await Check("Cover groß", picture);
            picture.Close();
            await Open("Export", new ExportWindow(items, items));
            var chosen = items.Select(i => (i, (int?)null)).ToList();
            foreach (var (name, type, arguments) in new (string, Type, object?[])[] { ("MP3 erstellen", typeof(Mp3Window), [model, chosen]), ("Auf Stick oder Handy", typeof(DeviceWindow), [model, chosen, chosen]) })
            {
                var job = Create(type, arguments);
                job.Show();
                job.Activate();
                await Task.Delay(300);
                await Check(name, job);
                var more = job.GetVisualDescendants().OfType<Expander>().ToList();
                foreach (var e in more) e.IsExpanded = true;
                if (more.Count > 0) await Check($"{name}, aufgeklappt", job);
                job.Close();
            }
            // Eine zweite Fassung der Demo-CD, damit es etwas zu vergleichen gibt.
            var twin = Path.Combine(_stage.Folder, "Musik", "Doppelt");
            Directory.CreateDirectory(twin);
            foreach (var f in Directory.GetFiles(items[0].Folder)) File.Copy(f, Path.Combine(twin, Path.GetFileName(f)), true);
            await model.Collection.UpdateAsync([Path.Combine(twin, "cd-info.json")]);
            var twice = Create(typeof(DuplicateWindow), model);
            twice.Show();
            twice.Activate();
            await (Task)typeof(DuplicateWindow).GetMethod("LoadAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(twice, [""])!;
            // Zuletzt steht „Löschen“, davor „Verschieben“. Erst mit ihm erscheint der Ordner.
            var choice = twice.GetVisualDescendants().OfType<RadioButton>().SkipLast(1).Last();
            typeof(DuplicateWindow).GetField("_only", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(twice, items[0].RecordPath);
            await (Task)typeof(DuplicateWindow).GetMethod("LoadAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(twice, [""])!;
            await Task.Delay(300);
            choice = twice.GetVisualDescendants().OfType<RadioButton>().SkipLast(1).Last();
            await Check("Doppelte", twice);
            choice.IsChecked = true;
            await Check("Doppelte, ausgewählt", twice);
            twice.Close();
            var found = new CollectionWindow(model);
            found.Show();
            found.Activate();
            await Check("Sammlung mit Doppelten", found);
            found.Close();
            var twinRecord = Path.Combine(twin, "cd-info.json");
            var renamed = AlbumRecord.Load(twinRecord);
            renamed.Album.Artist = renamed.Album.Artist.ToUpperInvariant() + "!";
            renamed.Save(twinRecord);
            await model.Collection.UpdateAsync([twinRecord]);
            await model.RefreshSpellingsAsync();
            var (book, was) = (model.Collection.Items[0], model.Collection.Items[0].Album.OwnArea);
            book.Album.OwnArea = PhonoCrate.Core.Area.Audiobook;
            var readers = Create(typeof(NarratorWindow), model, book);
            readers.Show();
            readers.Activate();
            readers.GetVisualDescendants().OfType<Button>().First(b => b.Content as string == PhonoCrate.Core.Texts.T("Im Internet nachsehen")).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            for (var i = 0; i < 100 && !readers.GetVisualDescendants().OfType<Button>().Any(b => b.Classes.Contains("name")); i++) await Task.Delay(50);
            await Check("Sprecher nachschlagen", readers);
            readers.Close();
            book.Album.OwnArea = was;
            var names = Create(typeof(SpellingWindow), model, null!);
            names.Show();
            names.Activate();
            Assert.Contains(names.GetVisualDescendants().OfType<Button>(), b => b.Classes.Contains("name"));
            await Check("Schreibweisen", names);
            await model.DecideSpellingAsync(model.OpenSpellings![0], null);
            names.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
            await Check("Festgelegte Schreibweisen", names);
            foreach (var rule in model.Book.Rules) await model.ChangeBookAsync(b => b.Remove(rule, false));
            names.Close();
            await Open("Vorschau der Schreibweisen", new EditWindow(model, [new(items[0], new TagEdit { Artist = "ACDC" }.Apply(items[0].Album, new Dictionary<int, (string, string)>()))], false));
            Directory.Delete(twin, true);
            await model.Collection.UpdateAsync([Path.Combine(twin, "cd-info.json")]);
            await Open("Laufwerkstest", new DriveTestWindow(model));
            await Open("Disc nicht lesbar", new DiscProblemWindow("G", PhonoCrate.Core.Toc.ContradictoryText, () => Task.CompletedTask));
            await Open("Rückfrage", new AskWindow(Texts.T("Quelle löschen?"), Texts.T("Dieses Laufwerk hat keinen Papierkorb. Die Dateien sind danach endgültig weg."), Texts.T("Löschen"), Texts.T("Behalten")));
            await model.WithPlaylistsAsync(s =>
            {
                foreach (var p in s.Load()) s.Delete(p);
                s.Save(new() { Name = "Von Hand", Entries = [.. items[0].Album.Tracks.Select(t => s.Entry(items[0], t.Number)!), new("Fehlt/Lied.mp3", "Wer", "Was", 60)] });
                s.Save(new() { Name = "Zuerst", Rule = new("", "Rock", 1980, 1989) });
                return true;
            });
            var playlists = (PlaylistWindow)Create(typeof(PlaylistWindow), model);
            playlists.Show();
            playlists.Activate();
            await (Task)typeof(PlaylistWindow).GetMethod("LoadAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(playlists, [""])!;
            var lists = playlists.GetVisualDescendants().OfType<ListBox>().First();
            foreach (var p in lists.Items.OfType<Playlist>().ToList())
            {
                lists.SelectedItem = p;
                playlists.GetVisualDescendants().OfType<ListBox>().Last().SelectAll();
                await Check($"Wiedergabeliste {p.Name}", playlists);
            }
            playlists.Close();
            await Open("Sicherung", Create(typeof(BackupWindow), model, false));
            await Open("Bearbeiten", new EditWindow(model, model.Collection!.Items.ToList()));
            await SoundWindowsAsync(model, Check);
            var list = Path.Combine(_stage.Folder, "nacharbeiten-test.json");
            await File.WriteAllTextAsync(list, JsonSerializer.Serialize(new[] { new ReworkEntry { DiscId = "1", RecordPath = model.Collection.Items[0].RecordPath, MissingData = true }, new ReworkEntry { DiscId = "2", RecordPath = model.Collection.Items[0].RecordPath, Artist = "Anna Muster", Title = "Kleine Lieder", BadTracks = [2] } }));
            await Open("Nacharbeiten", new ReworkWindow(new ReworkList(list)));
        }
        finally
        {
            Look.TextScale = 1;
            SetLanguage("de");
            Look.Apply(Application.Current!, Blue, null);
        }
        Assert.True(problems.Count == 0, string.Join(Environment.NewLine, problems.Distinct()));
        return true;
    }, CancellationToken.None);

    /// <summary>Spielt aus der Sammlung, zieht einen Titel in die Warteschlange und ordnet dort um.</summary>
    [Fact]
    public Task AbspielenUndZiehen() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        var player = model.Player;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var collection = new CollectionWindow(model);
        collection.Show();
        collection.Activate();
        Field<ComboBox>(collection, "_view").SelectedIndex = 2;
        var titles = Field<ListBox>(collection, "_list");
        titles.SelectedIndex = 1;
        Click(Field<Button>(collection, "_play"));
        for (var i = 0; i < 100 && player.State.Position < 0.3; i++) await Task.Delay(50);
        Assert.True(player.State.Position >= 0.3, player.State.Problem);
        Assert.Equal((4, player.Items[1]), (player.Items.Length, player.State.Current));
        player.PlayPause();
        player.Clear();

        // Von der Sammlung auf die Leiste
        Point Middle(Control c, Window w) => c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), w)!.Value;
        async Task Drag(Window w, Control from, Point to)
        {
            w.MouseDown(Middle(from, w), MouseButton.Left);
            w.MouseMove(Middle(from, w) + new Point(0, 10), RawInputModifiers.LeftMouseButton);
            w.MouseMove(to, RawInputModifiers.LeftMouseButton);
            w.MouseUp(to, MouseButton.Left);
            await Task.Delay(100);
        }
        await Task.Delay(100);
        titles.SelectAll();
        await Drag(collection, titles.ContainerFromIndex(0)!, Middle(collection.GetVisualDescendants().OfType<PlayerBar>().Single(), collection));
        Assert.Equal(4, player.Items.Length);
        Assert.False(player.State.Playing);

        // In der Warteschlange das erste Stück hinter das dritte
        var queue = (Window)Activator.CreateInstance(typeof(QueueWindow), BindingFlags.Instance | BindingFlags.NonPublic, null, [model], null)!;
        queue.Show();
        queue.Activate();
        await Task.Delay(100);
        var before = player.Items;
        var rows = Field<ListBox>(queue, "_list");
        var third = rows.ContainerFromIndex(2)!;
        await Drag(queue, rows.ContainerFromIndex(0)!, Middle(third, queue) + new Point(0, 12));
        Assert.Equal([before[1], before[2], before[0], before[3]], player.Items);
        Click(Field<Button>(queue, "_up"));
        Assert.Equal([before[1], before[0], before[2], before[3]], player.Items);
        queue.Close();
        collection.Close();
        player.Clear();
        return true;
    }, CancellationToken.None);

    /// <summary>Zwei Titel auf die Decks, abspielen, angleichen, überblenden. Der Player und die Decks lösen sich dabei ab.</summary>
    [Fact]
    public Task ZweiDecks() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        var player = model.Player;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static async Task Until(Func<bool> done) { for (var i = 0; i < 200 && !done(); i++) await Task.Delay(50); Assert.True(done()); }
        var before = model.Settings.Clone();
        player.Play(model.PlayItems(model.Collection!.Items[0]));
        await Until(() => player.State.Position > 0.2);

        var window = (Window)Activator.CreateInstance(typeof(DeckWindow), BindingFlags.Instance | BindingFlags.NonPublic, null, [model], null)!;
        window.Show();
        window.Activate();
        await Task.Delay(100);
        var decks = model.OpenDecks();
        void Press(string name) { var b = window.GetVisualDescendants().OfType<Button>().Single(b => Name(b) == name); Assert.True(b.IsEffectivelyEnabled, name); b.Command?.Execute(null); b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
        var list = Field<ListBox>(window, "_list");
        Assert.Equal(4, list.ItemCount);
        list.SelectedIndex = 1;
        await Task.Delay(100);
        Press("Auf Deck A legen");
        // Aus der Liste auf Deck B ziehen
        var from = list.ContainerFromIndex(2)!.TranslatePoint(new Point(30, 8), window)!.Value;
        var to = window.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Deck B").TranslatePoint(new Point(5, 5), window)!.Value;
        window.MouseDown(from, MouseButton.Left);
        window.MouseMove(from + new Point(0, 10), RawInputModifiers.LeftMouseButton);
        window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        window.MouseUp(to, MouseButton.Left);
        Assert.Equal((player.Items[1], player.Items[2]), (decks[0].Item, decks[1].Item));
        await Until(() => decks[0] is { Reading: false, Loading: false } && decks[1] is { Reading: false, Loading: false });
        await Task.Delay(100);

        Assert.True(player.State.Playing);
        Press("Deck A: Abspielen");
        Assert.False(player.State.Playing);
        await Until(() => decks[0].Position > 0.3);
        Press("Hinüberblenden");
        await Until(() => decks.Cross > 0.05);
        Assert.True(decks[1].Playing);
        if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } folder) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "decks.png")); }

        // Der Player löst die Decks ab.
        player.PlayPause();
        await Until(() => !decks.Playing);
        player.PlayPause();

        // Ohne DJ-Modus verschwindet alles davon, der Player bleibt.
        var collection = new CollectionWindow(model);
        collection.Show();
        await Task.Delay(100);
        var bar = collection.GetVisualDescendants().OfType<PlayerBar>().Single();
        int Shown() => new[] { (Control)Field<Button>(bar, "_decks"), Field<Avalonia.Controls.Primitives.ToggleButton>(bar, "_dj") }.Count(c => c.IsEffectivelyVisible);
        Assert.Equal(2, Shown());
        player.AutoDj = true;
        var without = model.Settings.Clone();
        without.DjMode = false;
        model.Apply(without);
        await Task.Delay(100);
        Assert.Equal((0, false, false), (Shown(), window.IsVisible, player.AutoDj));
        Assert.True(bar.IsVisible);
        model.Apply(before);
        collection.Close();
        player.Clear();
        return true;
    }, CancellationToken.None);

    /// <summary>Ändert sich im Hintergrund etwas an der Warteschlange, bleibt die Tastatur auf dem Stück, auf dem sie steht.</summary>
    [Fact]
    public Task DieTastaturBleibtInDerWarteschlangeStehen() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        model.Player.Add([.. model.PlayItems(model.Collection!.Items[0])]);
        var window = (Window)Activator.CreateInstance(typeof(QueueWindow), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [model], null)!;
        window.Show();
        window.Activate();
        await Task.Delay(100);
        var list = window.GetVisualDescendants().OfType<ListBox>().First();
        Assert.True(list.ContainerFromIndex(2)!.Focus(NavigationMethod.Tab));
        model.Player.Remove([model.Player.Items[1]]);
        for (var i = 0; i < 100 && list.ItemCount > 3; i++) await Task.Delay(20);
        Assert.Same(list.ContainerFromIndex(1), window.FocusManager!.GetFocusedElement());
        window.Close();
        model.Player.Clear();
        return true;
    }, CancellationToken.None);

    /// <summary>Windows gibt das Schreiben der Einstellungen nie zurück, wie es ein Virenscanner auslösen kann. Springen, Lautstärke und Stopp gehen weiter.</summary>
    [Fact]
    public Task EinHängendesLaufwerkHältDasFensterNichtAuf() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        var player = model.Player;
        using var release = new ManualResetEventSlim();
        Settings.Before = _ => release.Wait();
        try
        {
            player.Play(model.PlayItems(model.Collection!.Items[0]));
            for (var i = 0; i < 100 && player.State.Position < 0.2; i++) await Task.Delay(50);
            var (longest, last) = (0L, Environment.TickCount64);
            for (var i = 0; i < 40; i++)
            {
                if (i % 5 == 0) { player.Seek(i % 3 * 0.5); player.Volume = 50 + i; model.SavePlayer(); }
                if (i % 25 == 24) ErrorLog.Write("Probe");
                await Task.Delay(100);
                (longest, last) = (Math.Max(longest, Environment.TickCount64 - last), Environment.TickCount64);
            }
            Assert.InRange(longest, 0, 1000);
            // Auch wer beim Klick auf das Ergebnis wartet, bekommt nach kurzer Zeit eine Antwort.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.Contains("Das Laufwerk antwortet nicht.", model.Change(s => s.DuplicateSongs = s.DuplicateSongs));
            Assert.InRange(clock.ElapsedMilliseconds, 0, 5000);
        }
        finally { Settings.Before = null; release.Set(); player.Clear(); }
        await Task.Delay(200);
        Assert.Equal("", model.Change(_ => { }));
        return true;
    }, CancellationToken.None);

    /// <summary>Ein Doppelklick auf einen Titel des gezeigten Albums spielt ab dort. Die Leiste steht nur in einem Fenster.</summary>
    [Fact]
    public Task AlbumMitTiteln() => _stage.Session.Dispatch(async () =>
    {
        var main = await StartAsync();
        var model = (MainModel)main.DataContext!;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        main.Show();
        typeof(MainWindow).GetMethod("OpenCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, [null, null]);
        var window = Field<CollectionWindow>(main, "_collection");
        await Task.Delay(300);
        var view = window.GetVisualDescendants().OfType<AlbumView>().Single();
        Assert.Equal(4, view.All.Count);
        var row = view.Tracks.ContainerFromIndex(2)!;
        var at = row.TranslatePoint(new Point(80, row.Bounds.Height / 2), window)!.Value;
        for (var i = 0; i < 2; i++) { window.MouseDown(at, MouseButton.Left); window.MouseUp(at, MouseButton.Left); }
        for (var i = 0; i < 100 && model.Player.State.Position < 0.2; i++) await Task.Delay(50);
        Assert.Equal((4, model.Player.Items[2]), (model.Player.Items.Length, model.Player.State.Current));
        await Task.Delay(300);
        // Das laufende Stück und das eine danach tragen Farbe und Zeichen.
        Dictionary<string, string> Badges(Window w) => w.GetVisualDescendants().OfType<UpNext.Mark>().Where(m => m.IsEffectivelyVisible).GroupBy(m => ((TextBlock)m.Child!).Text!).ToDictionary(g => g.Key, g => Name(g.First())!);
        Assert.Equal(new() { ["▶"] = "Läuft gerade", ["+1"] = "Kommt als Nächstes" }, Badges(window));
        model.Player.Play(model.Player.Items);
        for (var i = 0; i < 100 && Badges(window).Count < 4; i++) await Task.Delay(50);
        Assert.Equal(new() { ["▶"] = "Läuft gerade", ["+1"] = "Kommt als Nächstes", ["+2"] = "Kommt an 2. Stelle", ["+3"] = "Kommt an 3. Stelle" }, Badges(window));
        if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } folder)
        {
            var queue = (Window)Activator.CreateInstance(typeof(QueueWindow), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, [model], null)!;
            queue.Show();
            await Task.Delay(300);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            window.CaptureRenderedFrame()!.Save(Path.Combine(folder, "naechste.png"));
            queue.CaptureRenderedFrame()!.Save(Path.Combine(folder, "warteschlange.png"));
            queue.Close();
        }
        Field<ComboBox>(window, "_view").SelectedIndex = 2;
        for (var i = 0; i < 100 && Badges(window).Count < 4; i++) await Task.Delay(50);
        Assert.Equal(4, Badges(window).Count);
        if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } place) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); window.CaptureRenderedFrame()!.Save(Path.Combine(place, "einzeln.png")); }
        Field<ComboBox>(window, "_view").SelectedIndex = 0;
        await Task.Delay(200);
        view.Tracks.SelectedIndex = 2;

        // Mit einem markierten Titel gelten die Knöpfe für ihn, nach einem Klick auf das Album wieder für alle.
        void Enqueue() { model.Player.Clear(); Field<Button>(window, "_queue").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
        Enqueue();
        Assert.Single(model.Player.Items);
        var album = Field<ListBox>(window, "_list").ContainerFromIndex(0)!;
        at = album.TranslatePoint(new Point(80, 20), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Enqueue();
        Assert.Equal(4, model.Player.Items.Length);

        var bar = Field<PlayerBar>(main, "_bar");
        Assert.False(bar.IsVisible);
        window.WindowState = WindowState.Minimized;
        Assert.True(bar.IsVisible);
        window.WindowState = WindowState.Normal;
        Assert.False(bar.IsVisible);
        window.Close();
        Assert.True(bar.IsVisible);
        model.Player.Clear();
        return true;
    }, CancellationToken.None);

    /// <summary>Fehlt das Cover, stehen die Knöpfe dafür am Album. Doppeltes führt von dort zum Vergleich genau dieser Fassungen.</summary>
    [Fact]
    public Task CoverUndDoppelteAmAlbum() => _stage.Session.Dispatch(async () =>
    {
        var main = await StartAsync();
        var model = (MainModel)main.DataContext!;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static void Click(Button b) { Assert.True(b.IsEffectivelyVisible && b.IsEffectivelyEnabled, Name(b)); b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
        static async Task Until(Func<bool> done) { for (var i = 0; i < 100 && !done(); i++) await Task.Delay(50); Assert.True(done()); }
        void Shot(Window w, string name) { if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } folder) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); w.CaptureRenderedFrame()!.Save(Path.Combine(folder, name)); } }

        // Eine zweite Fassung ohne Bild, weder im Ordner noch in der Musik.
        var first = model.Collection!.Items[0];
        var twin = Path.Combine(_stage.Folder, "Musik", "Ohne Bild");
        Directory.CreateDirectory(twin);
        foreach (var f in Directory.GetFiles(first.Folder).Where(f => !f.EndsWith(".jpg"))) File.Copy(f, Path.Combine(twin, Path.GetFileName(f)));
        foreach (var f in Directory.GetFiles(twin).Where(f => Path.GetExtension(f) is ".mp3" or ".flac"))
        {
            using var tags = TagLib.File.Create(f);
            tags.Tag.Pictures = [];
            tags.Save();
        }
        var record = Path.Combine(twin, "cd-info.json");
        await model.Collection.UpdateAsync([record]);
        main.Show();
        typeof(MainWindow).GetMethod("OpenCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, [null, null]);
        var window = Field<CollectionWindow>(main, "_collection");
        await Task.Delay(300);
        var (list, view) = (Field<ListBox>(window, "_list"), Field<AlbumView>(window, "_album"));
        void Choose(string path) => list.SelectedItem = list.Items.First(e => ((CollectionItem)e!.GetType().GetProperty("Item")!.GetValue(e)!).RecordPath == path);

        Choose(first.RecordPath);
        await Task.Delay(300);
        Assert.False(Field<Button>(view, "_search").IsVisible);
        Choose(record);
        await Task.Delay(300);
        Shot(window, "album.png");
        Click(Field<Button>(view, "_search"));
        await Until(() => window.OwnedWindows.OfType<CoverWindow>().Any());
        var covers = window.OwnedWindows.OfType<CoverWindow>().Single();
        var pictures = Field<ListBox>(covers, "_list");
        await Until(() => pictures.ItemCount > 0);
        // Ein kopiertes Bild steht vorn zur Auswahl, gewählt wird hier trotzdem das gefundene.
        var before = pictures.ItemCount;
        await covers.Clipboard!.SetBitmapAsync(new Avalonia.Media.Imaging.Bitmap(new MemoryStream(Demo.CoverImage())));
        Click(Field<Button>(covers, "_paste"));
        await Until(() => pictures.ItemCount == before + 1 && pictures.SelectedIndex == 0);
        await Task.Delay(200);
        Shot(covers, "cover.png");
        Assert.Contains("AC%2FDC%20Live", CoverWindow.GoogleSearch("AC/DC Live").AbsoluteUri);
        pictures.SelectedIndex = 1;
        Click(Field<Button>(covers, "_accept"));
        await Until(() => model.CanEdit && File.Exists(Path.Combine(twin, "cover.jpg")));
        await Until(() => !Field<Button>(view, "_search").IsVisible);
        Assert.False(model.Collection.Items.Single(i => i.RecordPath == record).LacksCover);
        // Tags und Dateinamen sind geblieben.
        Assert.Equal(first.Album.Title, model.Collection.Items.Single(i => i.RecordPath == record).Album.Title);
        Assert.Equal(Directory.GetFiles(first.Folder).Select(Path.GetFileName).Order(), Directory.GetFiles(twin).Select(Path.GetFileName).Order());

        // Die Reihenfolge bleibt gespeichert.
        Field<ComboBox>(window, "_order").SelectedIndex = 1;
        Assert.Equal(AlbumOrder.Title, Settings.Load(Program.SettingsPath).AlbumOrder);

        Click(Field<Button>(view, "_compare"));
        await Until(() => window.OwnedWindows.OfType<DuplicateWindow>().Any());
        var twice = window.OwnedWindows.OfType<DuplicateWindow>().Single();
        await Until(() => twice.GetVisualDescendants().OfType<RadioButton>().Count() == 6);
        Assert.True(Field<Button>(twice, "_everything").IsVisible);
        var run = Field<Button>(twice, "_run");
        Assert.False(run.IsEnabled);
        var delete = twice.GetVisualDescendants().OfType<RadioButton>().Last();
        delete.IsChecked = true;
        Assert.True(run.IsEnabled);
        await Task.Delay(200);
        Shot(twice, "doppelte.png");
        // Beide zu löschen geht nicht.
        twice.GetVisualDescendants().OfType<RadioButton>().ElementAt(2).IsChecked = true;
        Assert.False(run.IsEnabled);
        twice.Close();

        // Dieselbe Band anders geschrieben: Der Hinweis steht am Album, nach der Vorschau ist sie einheitlich.
        var other = AlbumRecord.Load(record);
        other.Album.Artist = first.Album.Artist.ToUpperInvariant() + "!";
        other.Save(record);
        await model.Collection.UpdateAsync([record]);
        await model.RefreshSpellingsAsync();
        Choose(record);
        await Until(() => Field<Button>(view, "_spelling").IsVisible);
        Assert.True(Field<Button>(view, "_folder").IsVisible);
        await Task.Delay(200);
        Shot(window, "schreibweise.png");
        Click(Field<Button>(view, "_spelling"));
        await Until(() => window.OwnedWindows.OfType<SpellingWindow>().Any());
        var names = window.OwnedWindows.OfType<SpellingWindow>().Single();
        await Task.Delay(300);
        Button Named(string text) => names.GetVisualDescendants().OfType<Button>().First(b => (Name(b) ?? "").Contains(text) && b.IsEffectivelyVisible);
        names.GetVisualDescendants().OfType<TextBox>().First(t => t.PlaceholderText == Texts.T("Andere Schreibweise")).Text = "AC/DC";
        await Task.Delay(200);
        Shot(names, "angleichen.png");
        var artists = model.Collection.Items.Select(i => (i.RecordPath, i.Album.Artist)).OrderBy(i => i.RecordPath).ToList();
        // Ein Klick legt fest, danach gleicht das Programm von selbst an.
        Click(Named($": {Texts.T("Festlegen")}"));
        await Until(() => !model.Renaming && model.Collection.Items.Count(i => i.Album.Artist == "AC/DC") >= 2 && model.OpenSpellings!.All(p => p.Kind != SpellingKind.Artist));
        Assert.Contains(model.Collection.Items, i => i.RecordPath == record && i.Album.Artist == "AC/DC");
        Assert.All(model.Collection.Items.Where(i => i.Album.Artist == "AC/DC"), i => Assert.All(i.Record.Tracks.SelectMany(t => t.Files).Where(f => f.EndsWith(".flac")), f => Assert.Equal("AC/DC", Tagger.Read(Path.Combine(i.Folder, f), TagLib.ReadStyle.None, t => t.Tag.FirstAlbumArtist))));
        names.GetVisualDescendants().OfType<TabControl>().Single().SelectedIndex = 1;
        await Task.Delay(200);
        Shot(names, "festgelegt.png");
        // Und wieder zurück.
        Click(Named(Texts.T("Löschen und Änderungen zurücknehmen")));
        await Until(() => !model.Renaming && model.Book.Rules.Count == 0 && model.Collection.Items.All(i => i.Album.Artist != "AC/DC"));
        Assert.Equal(artists, model.Collection.Items.Select(i => (i.RecordPath, i.Album.Artist)).OrderBy(i => i.RecordPath));
        model.HideBackupText();
        names.Close();
        window.Close();
        Directory.Delete(twin, true);
        await model.Collection.UpdateAsync([record]);
        return true;
    }, CancellationToken.None);

    /// <summary>Zwei CDs stehen als ein Album in der Liste, Teile einer CD werden wieder eine, und Einzeltitel bekommen ihr Cover je Lied.</summary>
    [Fact]
    public Task DoppelCdTeileUndEinzeltitel() => _stage.Session.Dispatch(async () =>
    {
        var main = await StartAsync();
        var model = (MainModel)main.DataContext!;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static void Click(Button b) { Assert.True(b.IsEffectivelyVisible && b.IsEffectivelyEnabled, Name(b)); b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); }
        static async Task Until(Func<bool> done) { for (var i = 0; i < 100 && !done(); i++) await Task.Delay(50); Assert.True(done()); }
        void Shot(Window w, string name) { if (Environment.GetEnvironmentVariable("PHONOCRATE_BILDER") is { } folder) { AvaloniaHeadlessPlatform.ForceRenderTimerTick(); w.CaptureRenderedFrame()!.Save(Path.Combine(folder, name)); } }

        var first = model.Collection!.Items[0];
        var root = Path.Combine(_stage.Folder, "Musik", "Neu");
        string Copy(string name, Action<AlbumRecord> change, string json = "cd-info.json")
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
            foreach (var f in Directory.GetFiles(first.Folder).Where(f => !f.EndsWith(".json"))) File.Copy(f, Path.Combine(folder, Path.GetFileName(f)), true);
            var record = AlbumRecord.Load(first.RecordPath);
            change(record);
            var path = Path.Combine(folder, json);
            record.Save(path);
            return path;
        }
        static Action<AlbumRecord> Disc(string title, int number, params int[] tracks) => r =>
        {
            (r.Album.Title, r.Album.DiscNumber, r.Album.DiscCount) = (title, number, 2);
            if (r.Tracks.FirstOrDefault(t => t.Number == tracks.LastOrDefault() + 1) is { } next && tracks.Length > 0) r.LeadOut = next.Offset;
            else r.LeadOut += number * 75;
            r.Tracks.RemoveAll(t => tracks.Length > 0 && !tracks.Contains(t.Number));
            r.Album.Tracks.RemoveAll(t => tracks.Length > 0 && !tracks.Contains(t.Number));
            (r.MusicBrainzDiscId, r.FreedbId) = (r.Toc.MusicBrainzId, r.Toc.FreedbId);
        };
        string[] paths = [Copy("Live/CD 1", Disc("Live", 1)), Copy("Live/CD 2", Disc("Live", 2)),
            Copy("Teile", Disc("Oh Yeah! Hits", 2, 1, 2)), Copy("Teile", Disc("Oh Yeah! Hits", 2, 3, 4), "cd-info-b.json"), Copy("Erste", Disc("O, Yeah! Hits", 1)),
            Copy("Einzeltitel", r => r.Album.Title = "Einzeltitel")];
        await model.Collection.UpdateAsync(paths);
        main.Show();
        typeof(MainWindow).GetMethod("OpenCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, [null, null]);
        var window = Field<CollectionWindow>(main, "_collection");
        await Task.Delay(300);
        var (list, view) = (Field<ListBox>(window, "_list"), Field<AlbumView>(window, "_album"));
        static CollectionItem Of(object? e) => (CollectionItem)e!.GetType().GetProperty("Item")!.GetValue(e)!;
        void Choose(string title) => list.SelectedItem = list.Items.First(e => Of(e).Album.Title == title);

        Assert.Single(list.Items, e => Of(e).Album.Title == "Live");
        Choose("Live");
        await Until(() => view.All.Count == 8);
        await Task.Delay(300);
        Assert.Equal(["CD 1", "", "", "", "CD 2", "", "", ""], view.All.Select(t => t.Heading));
        Shot(window, "doppelcd.png");
        // Abspielen nimmt beide CDs in der richtigen Reihenfolge.
        model.Player.Clear();
        Click(Field<Button>(window, "_queue"));
        Assert.Equal(view.All.Select(t => t.Play!.Path), model.Player.Items.Select(i => i.Path));
        model.Player.Clear();

        Click(Field<Button>(view, "_picture"));
        await Until(() => window.OwnedWindows.OfType<PictureWindow>().Any());
        var picture = window.OwnedWindows.OfType<PictureWindow>().Single();
        await Until(() => Field<Image>(picture, "_image").Source != null);
        await Task.Delay(200);
        Shot(picture, "gross.png");
        Assert.Contains("AC%2FDC%20Live", PictureWindow.AlbumSearch("AC/DC Live").AbsoluteUri);
        picture.Close();

        // Klicks gelten je einem Album, auch wenn die Liste dazwischen neu aufgebaut wird. Mehrere markierte stehen rechts mit Namen.
        async Task ClickRow(int index, RawInputModifiers keys = RawInputModifiers.None, int shake = 0)
        {
            var row = list.ContainerFromIndex(index)!;
            var at = row.TranslatePoint(new Point(80, 20), window)!.Value;
            window.MouseDown(at, MouseButton.Left, keys);
            if (shake != 0) window.MouseMove(at + new Point(shake, 0), keys | RawInputModifiers.LeftMouseButton);
            window.MouseUp(at + new Point(shake, 0), MouseButton.Left, keys);
            await Task.Delay(100);
        }
        void Refill() => ((Action)typeof(MainModel).GetField("CollectionChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!)();
        foreach (var index in new[] { 0, 2, 1 })
        {
            await ClickRow(index);
            Refill();
            await Task.Delay(100);
            Assert.Equal([list.Items[index]], list.SelectedItems!.Cast<object>());
        }
        await ClickRow(0, RawInputModifiers.Control);
        await ClickRow(2, RawInputModifiers.Control);
        Assert.Equal(3, list.SelectedItems!.Count);
        Assert.Equal(list.SelectedItems.Cast<object>().Sum(e => Of(e).Album.Title == "Live" ? 8 : Of(e).TrackCount), view.All.Count);
        Assert.Contains(view.All, t => t.Heading == $"{first.Album.Artist} – Live, CD 2");
        Shot(window, "mehrere.png");
        await ClickRow(2, shake: 9);
        Assert.Equal([list.Items[2]], list.SelectedItems.Cast<object>());
        list.SelectAll();
        await Task.Delay(100);
        Click(Field<Button>(view, "_unselect"));
        Assert.Single(list.SelectedItems);

        // CD 1 und 2 nach 101 und 201 benennen, erst nach einer Vorschau.
        Choose("Live");
        await Until(() => Field<Button>(view, "_renumber").IsVisible);
        Click(Field<Button>(view, "_renumber"));
        await Until(() => window.OwnedWindows.OfType<EditWindow>().Any());
        var edit = window.OwnedWindows.OfType<EditWindow>().Single();
        await Until(() => Field<object?>(edit, "_changes") != null);
        await Task.Delay(200);
        Shot(edit, "nummern.png");
        Assert.True(File.Exists(paths[0]) && File.Exists(paths[1]));
        Click(Field<Button>(edit, "_next"));
        await Until(() => model.CanEdit && !Field<Button>(view, "_renumber").IsVisible);
        Assert.Equal(["101", "102", "103", "104", "201", "202", "203", "204"], view.All.Select(t => Path.GetFileName(t.Play!.Path)[..3]));
        foreach (var folder in view.All.Select(t => t.Item.Folder).Distinct()) paths = [.. paths, folder];

        // Umgeschaltet: erst fragen, dann Vorschau, dann im Hintergrund umbenennen. Wiedergabelisten und Warteschlange ziehen mit.
        var song = view.All[5].Play!.Path;
        await model.WithPlaylistsAsync(p => { p.Save(new Playlist { Name = "Probe", Entries = [p.Entry(view.All[5].Item, view.All[5].Track.Number)!] }); return true; });
        Click(Field<Button>(window, "_queue"));
        model.Settings.DiscFolders = true;
        var asking = MainWindow.RenumberAsync(model, window, true);
        await Until(() => window.OwnedWindows.OfType<AskWindow>().Any());
        var offer = window.OwnedWindows.OfType<AskWindow>().Single();
        await Task.Delay(200);
        Shot(offer, "angleichen.png");
        Click(offer.GetVisualDescendants().OfType<Button>().First(b => Name(b) == Texts.T("Vorschau")));
        await Until(() => window.OwnedWindows.OfType<EditWindow>().Any());
        edit = window.OwnedWindows.OfType<EditWindow>().Single();
        await Until(() => Field<object?>(edit, "_changes") != null);
        await Task.Delay(200);
        Shot(edit, "angleichen-vorschau.png");
        Assert.True(File.Exists(song));
        Click(Field<Button>(edit, "_next"));
        await asking;
        await Until(() => !model.Renaming);
        Assert.False(File.Exists(song));
        Assert.Contains(model.Player.Items, i => i.Path.EndsWith(Path.Combine("CD 2", "02" + Path.GetFileName(song)[3..])) && File.Exists(i.Path));
        Assert.Contains("/CD 2/02", (await model.WithPlaylistsAsync(p => p.Load())).Single(l => l.Name == "Probe").Entries[0].Path);
        await Task.Delay(200);
        Shot(main, "angleichen-fertig.png");
        Assert.Empty(await model.FindUnnumberedAsync());
        // Gleich abgebrochen bleibt alles, wie es ist, und geht später weiter.
        model.Settings.DiscFolders = false;
        var back = await model.FindUnnumberedAsync();
        Assert.Equal("", await model.StartRenamingAsync(back));
        Assert.NotEqual("", await model.StartRenamingAsync(back));
        model.CancelBackup();
        await Until(() => !model.Renaming);
        if ((await model.FindUnnumberedAsync()) is { Count: > 0 } rest) Assert.Equal("", await model.StartRenamingAsync(rest));
        await Until(() => !model.Renaming && File.Exists(song));
        model.Player.Clear();
        await model.WithPlaylistsAsync(p => { foreach (var l in p.Load().Where(l => l.Name == "Probe")) p.Delete(l); return true; });
        model.HideBackupText();

        Choose("Oh Yeah! Hits");
        await Until(() => Field<Button>(view, "_join").IsVisible && Field<Button>(view, "_spelling").IsVisible);
        Assert.False(Field<Button>(view, "_compare").IsVisible);
        await Task.Delay(200);
        Shot(window, "teile.png");
        Click(Field<Button>(view, "_join"));
        await Until(() => window.OwnedWindows.OfType<AskWindow>().Any());
        var ask = window.OwnedWindows.OfType<AskWindow>().Single();
        await Task.Delay(200);
        Shot(ask, "frage.png");
        Click(ask.GetVisualDescendants().OfType<Button>().First(b => Name(b) == Texts.T("Zusammenführen")));
        await Until(() => model.CanEdit && !File.Exists(paths[3]) && !Field<Button>(view, "_join").IsVisible);
        Assert.Equal([1, 2, 3, 4], model.Collection.Items.Single(i => i.Album.Title == "Oh Yeah! Hits").Album.Tracks.Select(t => t.Number));

        Choose("Einzeltitel");
        await Until(() => Field<Button>(view, "_search").IsVisible);
        view.Tracks.SelectedIndex = 1;
        await Task.Delay(200);
        Shot(window, "einzeltitel.png");
        Click(Field<Button>(view, "_search"));
        await Until(() => window.OwnedWindows.OfType<CoverWindow>().Any());
        var covers = window.OwnedWindows.OfType<CoverWindow>().Single();
        await Until(() => Field<ListBox>(covers, "_list").ItemCount > 0);
        await Task.Delay(200);
        Shot(covers, "liedcover.png");
        Assert.Contains(covers.GetVisualDescendants().OfType<TextBox>(), t => t.Text == first.Album.Tracks[1].Title);
        covers.Close();
        window.Close();
        var left = model.Collection.Items.Where(i => i.Album.Title != first.Album.Title).Select(i => i.Folder);
        foreach (var folder in left.Append(root).ToList().Where(Directory.Exists)) Directory.Delete(folder, true);
        await model.Collection.UpdateAsync([.. model.Collection.Items.Select(i => i.RecordPath)]);
        // Was hier übrig bliebe, brächte spätere Tests durcheinander.
        Assert.Equal([first.Album.Title], model.Collection.Items.Select(i => i.Album.Title));
        return true;
    }, CancellationToken.None);

    /// <summary>Wird die Liste neu gefüllt, während die Maustaste gedrückt ist, zeigt jeder Klick danach weiter die Titel genau eines Albums.</summary>
    [Fact]
    public Task TitelBleibenBeimNeuFuellenSichtbar() => _stage.Session.Dispatch(async () =>
    {
        var main = await StartAsync();
        var model = (MainModel)main.DataContext!;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        var first = model.Collection!.Items[0];
        var root = Path.Combine(_stage.Folder, "Musik", "Viele");
        var paths = new List<string>();
        for (var i = 0; i < 4; i++)
        {
            var folder = Directory.CreateDirectory(Path.Combine(root, $"{i}")).FullName;
            foreach (var f in Directory.GetFiles(first.Folder)) File.Copy(f, Path.Combine(folder, Path.GetFileName(f)), true);
            var record = AlbumRecord.Load(first.RecordPath);
            record.Album.Title = $"Album {i}";
            paths.Add(Path.Combine(folder, "cd-info.json"));
            record.Save(paths[^1]);
        }
        await model.Collection.UpdateAsync(paths);
        main.Show();
        typeof(MainWindow).GetMethod("OpenCollection", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(main, [null, null]);
        var window = Field<CollectionWindow>(main, "_collection");
        await Task.Delay(300);
        var (list, view) = (Field<ListBox>(window, "_list"), Field<AlbumView>(window, "_album"));
        async Task Click(int row, bool refill)
        {
            var at = list.ContainerFromIndex(row)!.TranslatePoint(new Point(80, 20), window)!.Value;
            window.MouseDown(at, MouseButton.Left);
            if (refill) ((Action)typeof(MainModel).GetField("CollectionChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(model)!)();
            window.MouseUp(at, MouseButton.Left);
            await Task.Delay(100);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Assert.Equal((1, 4, row), (list.Selection.Count, view.All.Count, list.SelectedIndex));
        }
        foreach (var refill in new[] { false, true })
        {
            list.SelectAll();
            await Task.Delay(100);
            for (var row = 2; row >= 0; row--) await Click(row, refill);
            for (var row = 0; row < 3; row++) await Click(row, false);
        }
        window.Close();
        Directory.Delete(root, true);
        await model.Collection.UpdateAsync(paths);
        return true;
    }, CancellationToken.None);

    /// <summary>So wie es Browser unter Windows liefern: als Datei ohne Pfad, als eingebettetes Bild oder nur als Adresse.</summary>
    [Fact]
    public Task BilderAusDemBrowserAblegen() => _stage.Session.Dispatch(async () =>
    {
        var picture = Demo.CoverImage();
        static DataTransfer Html(string html)
        {
            var data = new DataTransfer();
            data.Add(DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat("HTML Format"), System.Text.Encoding.UTF8.GetBytes("Version:0.9\r\n<html><!--StartFragment-->" + html + "<!--EndFragment--></html>")));
            return data;
        }
        var virtualFile = new DataTransfer();
        virtualFile.Add(DataTransferItem.Create(DataFormat.File, PathlessFile.Create(picture)));
        Assert.True(CoverFile.CanDrop(virtualFile));
        Assert.Equal(picture, (await CoverFile.FromDropAsync(virtualFile))!.Data);
        Assert.Equal(picture, (await CoverFile.FromDropAsync(Html($"<a href='x'><img alt=\"a\" src=\"data:image/jpeg;base64,{Convert.ToBase64String(picture)}\"></a>")))!.Data);
        var web = new Web(picture);
        Assert.Equal(picture, (await CoverFile.FromDropAsync(Html("<img src=\"https://example.com/a.jpg?b=1&amp;c=2\">"), web))!.Data);
        Assert.Equal("https://example.com/a.jpg?b=1&c=2", web.Asked);
        Assert.Equal(picture, (await CoverFile.FromDropAsync(Html("<img src=\"//example.com/b.webp\">"), web))!.Data);
        Assert.Equal("https://example.com/b.webp", web.Asked);
        var address = new DataTransfer();
        address.Add(DataTransferItem.Create(DataFormat.CreateBytesPlatformFormat("UniformResourceLocatorW"), System.Text.Encoding.Unicode.GetBytes("https://example.com/c.jpg\0\0")));
        Assert.Equal(picture, (await CoverFile.FromDropAsync(address, web))!.Data);
        Assert.Equal("https://example.com/c.jpg", web.Asked);
        Assert.Null(await CoverFile.FromDropAsync(Html("<img src=\"file:///C:/geheim.jpg\">")));
        Assert.Null(await CoverFile.FromDropAsync(Html("<b>Text</b>")));
        return true;
    }, CancellationToken.None);

    private sealed class Web(byte[] answer) : HttpMessageHandler
    {
        public string Asked = "";
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct) { Asked = r.RequestUri!.AbsoluteUri; return Task.FromResult(new HttpResponseMessage { Content = new ByteArrayContent(answer) }); }
    }

    /// <summary>Avalonia lässt eigene Klassen dafür nicht zu, deshalb ein Stellvertreter.</summary>
    public class PathlessFile : DispatchProxy
    {
        private byte[] _data = [];
        public static Avalonia.Platform.Storage.IStorageFile Create(byte[] data)
        {
            var file = Create<Avalonia.Platform.Storage.IStorageFile, PathlessFile>();
            ((PathlessFile)(object)file)._data = data;
            return file;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? arguments) => method!.Name switch
        {
            "get_Name" => "bild.jpg", "get_Path" => new Uri("virtual-file:///bild.jpg"), "OpenReadAsync" => Task.FromResult<Stream>(new MemoryStream(_data)), "Dispose" => null, _ => throw new NotSupportedException(method.Name),
        };
    }

    /// <summary>Ein neuer Bereich aus den Einstellungen steht danach in der Sammlung zur Wahl und bekommt passende Alben.</summary>
    [Fact]
    public Task EigenenBereichAnlegen() => _stage.Session.Dispatch(async () =>
    {
        var main = await StartAsync();
        var model = (MainModel)main.DataContext!;
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        static void Click(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        var before = model.Settings.Clone();
        var collection = new CollectionWindow(model);
        collection.Show();
        var window = new SettingsWindow(model.Settings.Clone(), false, model.UsesArea);
        window.Show();
        var pages = window.GetVisualDescendants().OfType<TabControl>().First();
        pages.SelectedItem = pages.Items.OfType<TabItem>().Single(t => t.Header as string == "Bereiche");
        await Task.Delay(100);
        Click(window.FindControl<Button>("AreaNew")!);
        var boxes = window.FindControl<StackPanel>("AreaPanel")!.GetLogicalDescendants().OfType<TextBox>().ToList();
        boxes[0].Text = "Messtöne";
        boxes[1].Text = "Testsignale";
        await Task.Delay(100);
        Click(window.FindControl<Button>("AreaUp")!);
        Click(window.GetVisualDescendants().OfType<Button>().Single(b => b.IsDefault));
        var changed = Field<Settings>(window, "_settings");
        Assert.Equal("Messtöne", changed.AreaList[^2].Id);
        model.Apply(changed);
        Assert.Equal(Texts.T("Einstellungen gespeichert."), model.Status);
        CollectionItem Signals() => model.Collection!.Items.Single(i => i.Album.Title.Contains("Testsignale"));
        Assert.Equal("Messtöne", Signals().Album.Area.Id);
        var kinds = collection.GetVisualDescendants().OfType<ComboBox>().First(c => c.ItemCount == 8);
        kinds.SelectedIndex = 6;
        Assert.Equal("Messtöne", kinds.SelectedItem);
        Assert.Equal(1, Field<ListBox>(collection, "_list").ItemCount);

        // Beim Entfernen fragt das Programm nach dem neuen Bereich.
        window = new SettingsWindow(model.Settings.Clone(), false, model.UsesArea);
        window.Show();
        window.FindControl<ListBox>("AreaBox")!.SelectedIndex = 4;
        window.FindControl<Button>("AreaRemove")!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(200);
        var ask = window.OwnedWindows.OfType<AskWindow>().Single();
        ask.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = "Geräusche & Effekte";
        Click(ask.GetVisualDescendants().OfType<Button>().First());
        await Task.Delay(200);
        Click(window.GetVisualDescendants().OfType<Button>().Single(b => b.IsDefault));
        model.Apply(Field<Settings>(window, "_settings"));
        Assert.Equal(Area.Effects, Signals().Album.Area);

        // Ohne den Bereich zählt das Album wieder zur Musik, die Auswahl springt zurück.
        model.Apply(before);
        Assert.Equal(Area.Music, Signals().Album.Area);
        Assert.Equal(0, kinds.SelectedIndex);
        collection.Close();
        return true;
    }, CancellationToken.None);

    /// <summary>Liest die Demo-CD einmal ein, damit die Sammlung nicht leer ist.</summary>
    private async Task<MainWindow> StartAsync()
    {
        if (_stage.Main is { } ready) return ready;
        var path = Path.Combine(_stage.Folder, "einstellungen.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "Musik"), PlaySound = false }));
        Set(nameof(Program.SettingsPath), path);
        Set(nameof(Program.DemoMode), true);
        Texts.Use("de");
        var window = new MainWindow();
        window.Show();
        var model = (MainModel)window.DataContext!;
        for (var i = 0; i < 300 && (model.Busy || model.Collection is not { Items.Count: > 0 }); i++) await Task.Delay(100);
        Assert.True(model.Collection is { Items.Count: > 0 }, $"Die Demo-CD kam nicht in die Sammlung: {model.Status}");
        return _stage.Main = window;
    }

    private static void Set(string property, object value) => typeof(Program).GetProperty(property)!.SetValue(null, value);
}
