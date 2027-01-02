using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Alle gespeicherten CDs mit Suche und Filtern. Bleibt beim Rippen offen.</summary>
public sealed class CollectionWindow : Window
{
    private readonly MainModel _model;
    private readonly TextBox _search = new() { PlaceholderText = T("Suchen, auch Wortteile: Titel, Künstler, Album, Genre, Jahr") };
    private readonly ComboBox _view = new() { ItemsSource = new[] { T("Interpreten und Alben"), T("Alben"), T("Einzelne Titel") }, MinWidth = 140 };
    private const int TrackView = 2;
    /// <summary>Alben in der Mitte, mit oder ohne die Interpreten links davon.</summary>
    private bool ShowsAlbums => _view.SelectedIndex != TrackView;
    private bool ShowsPeople => _view.SelectedIndex == 0;
    private readonly ComboBox _role = new() { ItemsSource = new[] { T("Interpreten"), T("Komponisten") }, HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ListBox _people = new() { IsTextSearchEnabled = true };
    private readonly Region _left, _middle;
    /// <summary>Klappt auf einmal ein, was beim Hören nicht gebraucht wird, und holt alles wieder zurück.</summary>
    private readonly Button _compact = new();
    private readonly ComboBox _kind = new();
    /// <summary>Nur Alben mit diesem Genre. Der Knopf zeigt es an und hebt es wieder auf.</summary>
    private string _genre = "";
    private readonly Button _onlyGenre = new() { CornerRadius = new CornerRadius(12), Classes = { "accent" }, IsVisible = false };
    private Area[] _areas = [];
    private readonly ComboBox _order = new() { ItemsSource = new[] { T("Nach Interpret"), T("Nach Albumtitel"), T("Nach Jahr") } };
    private readonly StackPanel _years = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
    private readonly TextBox _from = new() { MaxLength = 4, Width = 64 };
    private readonly TextBox _to = new() { MaxLength = 4, Width = 64 };
    /// <summary>Was sich an der Sammlung prüfen lässt, mit einem Rat, wie es sich beheben lässt.</summary>
    private static (string Name, string Advice, Func<CollectionItem, bool> Applies)[] Checks =>
    [
        (T("Alle CDs"), "", _ => true),
        (T("Ohne Cover"), T("Weder im Ordner noch in der Musik steckt ein Bild. Wähl ein Album aus und klick rechts daneben auf „Cover suchen“ oder „Bild vom PC wählen“."), i => i.LacksCover),
        (T("Unvollständig"), T("Es fehlen Musikdateien. Leg die CD noch einmal ein, dann liest das Programm die fehlenden Titel."), i => i.Incomplete),
        (T("Doppelt"), T("Dieselbe CD oder dasselbe Album ist mehrfach gespeichert. Mit „Doppelte vergleichen“ siehst du die Fassungen nebeneinander und entscheidest, was mit ihnen geschieht."), i => i.Duplicate),
        (T("Ohne Jahr"), T("Trag das Jahr unter „Bearbeiten“ ein, auch für mehrere Alben auf einmal."), i => i.LacksYear),
        (T("Ohne Genre"), T("Trag das Genre unter „Bearbeiten“ ein, auch für mehrere Alben auf einmal."), i => i.LacksGenre),
        (T("Ohne Titeldaten"), T("Künstler und Titel fehlen noch. Markier die CD und klick auf „Neu taggen“."), i => i.Album.IsUnknown),
        (T("Unsicher gelesen"), T("Mindestens ein Titel ließ sich nicht sicher lesen. Reinige die CD und leg sie noch einmal ein."), i => i.BadTracks.Count > 0),
        (T("Mit Verlust"), T("Diese Alben gibt es nur als MP3 oder in einem ähnlichen Format. Hast du die CD noch, bekommst du durch neues Einlesen das Original."), i => i.IsLossy),
        (T("Schwache Qualität"), T("Mindestens ein Titel ist so stark komprimiert, dass man es hören kann. Hier lohnt sich neues Einlesen zuerst."), i => i.IsWeak),
        (T("Schreibweisen"), T("Künstler, Album oder Titel stehen in verschiedenen Schreibweisen in der Sammlung. Wähl ein Album aus und klick rechts daneben auf „Schreibweisen angleichen“."), i => i.OpenSpellings.Count > 0),
    ];
    /// <summary>Ein Punkt der Auswahl mit der Zahl seiner Funde, die sich laufend ändert.</summary>
    private sealed class CheckLine(string name) : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public string Text { get; private set; } = "";
        public void Count(int hits)
        {
            if (Text == $"{name}: {hits}") return;
            Text = $"{name}: {hits}";
            PropertyChanged?.Invoke(this, new(nameof(Text)));
        }
        public override string ToString() => Text;
    }

    private readonly CheckLine[] _checks = [.. Checks.Select(c => new CheckLine(c.Name))];
    private readonly ComboBox _checkBox = new() { MinWidth = 200, SelectedIndex = 0 };
    private const int Twice = 3;
    private readonly Button _all = new() { Content = T("Alle markieren") };
    private readonly SelectableTextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Multiple };
    private readonly Button _edit = new() { Content = T("Bearbeiten") };
    private readonly Button _undo = new() { Content = T("Rückgängig"), IsVisible = false };
    private readonly Button _retag = new() { Content = T("Neu taggen") };
    private readonly MenuItem _covers = new() { Header = T("Cover ergänzen") };
    private readonly Button _spellings = new();
    private readonly MenuItem _renumber = new() { Header = T("Nummerierung angleichen") }, _narrators = new() { Header = T("Sprecher nachschlagen") };
    private readonly Button _ripped = new() { IsVisible = false };
    private readonly MenuItem _export = new() { Header = T("Liste exportieren") };
    private readonly Button _playlists = new() { Content = T("Wiedergabelisten") };
    private readonly Button _enlist = new() { Content = T("Zur Wiedergabeliste") };
    private readonly Button _twice = new() { Content = T("Doppelte vergleichen") };
    private readonly MenuItem _import = new() { Header = T("Alte Musik übernehmen") };
    private readonly Button _backup = new() { Content = T("Sammlung sichern"), Classes = { "accent" } };
    private readonly MenuItem _player = new() { Header = T("Auf Player übertragen") };
    private readonly Button _more = new() { Content = T("Weitere Aktionen") };
    private readonly Button _play = new() { Content = T("Abspielen"), Classes = { "accent" } };
    private readonly Button _queue = new() { Content = T("Zur Warteschlange") };
    private readonly Button _folder = new() { Content = T("Ordner öffnen") };
    private readonly Button _mp3 = new() { Content = T("MP3 erstellen") };
    private readonly Button _device = new() { Content = T("Auf Stick oder Handy") };
    /// <summary>Was ein Klick tut, legt das Hauptfenster fest.</summary>
    public GearButton Settings { get; } = new();
    public void Say(string text) => _summary.Text = text;
    private readonly Button _web = new() { Content = T("Im Browser hören") };
    private readonly Covers _pictures;
    /// <summary>Das gewählte Album mit seinen Titeln, rechts neben den Alben oder darunter.</summary>
    private readonly AlbumView _album;
    private readonly Grid _split;
    private bool _filling, _held, _late;
    private string? _running;
    private Dictionary<string, int> _places = [];

    /// <summary>Eine Zeile: ein Album oder ein einzelner Titel daraus.</summary>
    /// <param name="Discs">Alle CDs des Albums, Item ist die erste. Bei einem Titel nur seine CD.</param>
    private sealed record Entry(CollectionItem Item, TrackHit? Track, IReadOnlyList<CollectionItem> Discs)
    {
        public Entry(CollectionItem item, TrackHit? track) : this(item, track, [item]) { }
    }

    /// <summary>Eine Zeile links. Ohne Namen stehen dahinter die Alben, bei denen er fehlt, und ohne Schlüssel alle.</summary>
    private sealed record Person(string? Key, string Name, int Albums)
    {
        public override string ToString() => $"{Name}: {Albums}";
    }

    /// <summary>Zu diesem Fenster gehören die Fenster, die von hier aus aufgehen.</summary>
    public Window Home => Owner as Window ?? this;

    /// <param name="showMain">Holt das Hauptfenster nach vorn, falls die Sammlung für sich steht. Sonst gehört sie zum Hauptfenster.</param>
    public CollectionWindow(MainModel model, Action? showMain = null)
    {
        _model = model;
        var own = showMain != null;
        Title = own ? $"{T("Sammlung")} – PhonoCrate" : T("Sammlung");
        MinWidth = 640;
        MinHeight = 480;
        Look.Size(this, 1350, 910);
        _pictures = new(() => _model.Settings);
        _album = new(_model, _pictures, Fold);
        WindowStartupLocation = own ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        AlbumDrop.Enable(this, _model, t => _summary.Text = t);
        if (own)
        {
            using var icon = Avalonia.Platform.AssetLoader.Open(new("avares://PhonoCrate/Assets/cd.ico"));
            Icon = new(icon);
            // Die Fenster von hier aus gehen mit zu. Was gerade kopiert oder aufgeräumt wird, soll das nicht unbemerkt abbrechen.
            Closing += (_, e) =>
            {
                if (!IsEnabled || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown) return;
                if (OwnedWindows.FirstOrDefault(w => w is IWorking { Working: true }) is not { } working) return;
                e.Cancel = true;
                _summary.Text = T("Hier läuft noch etwas. Warte, bis es fertig ist, oder brich es dort ab.");
                if (working.WindowState == WindowState.Minimized) working.WindowState = WindowState.Normal;
                working.Activate();
            };
        }

        _search.TextChanged += (_, _) => Fill();
        _from.TextChanged += (_, _) => Fill();
        _to.TextChanged += (_, _) => Fill();
        _view.SelectedIndex = (int)_model.Settings.CollectionView;
        _view.SelectionChanged += (_, _) =>
        {
            // Einzelne Titel sucht man zwischendurch, das nächste Mal geht wieder die gewohnte Ansicht auf.
            var problem = ShowsAlbums ? _model.Change(s => s.CollectionView = (CollectionView)Math.Max(0, _view.SelectedIndex)) : "";
            Fill();
            if (problem != "") _summary.Text = problem;
        };
        _kind.SelectionChanged += (_, _) => { ShowRole(); Fill(); };
        _album.PickGenre += ShowGenre;
        _onlyGenre.Click += (_, _) => { PickGenre(""); Fill(); _list.Focus(); };
        ToolTip.SetTip(_onlyGenre, T("Wieder alle Genres zeigen"));
        _role.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            var (id, composers) = (AreaId, _role.SelectedIndex == 1);
            var problem = _model.Change(s => { s.ComposerAreas.RemoveAll(a => a == id); if (composers) s.ComposerAreas.Add(id); });
            Fill();
            if (problem != "") _summary.Text = problem;
        };
        _people.ItemTemplate = new FuncDataTemplate<Person>((p, _) =>
        {
            if (p == null) return null;
            var name = new TextBlock { Text = p.Name, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = string.IsNullOrEmpty(p.Key) ? FontWeight.SemiBold : FontWeight.Normal };
            var albums = new TextBlock { Text = p.Albums.ToString(), Classes = { "hint" }, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(albums, 1);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { name, albums } };
            ToolTip.SetTip(row, p.Name);
            return row;
        });
        CopyText.Enable(_people, o => o is Person p ? p.Name : "", o => o.ToString()!);
        _people.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            Fill();
            // Erst wenn die neuen Zeilen stehen, sonst bleibt die oberste angeschnitten.
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (_list.SelectedIndex > 0) _list.ScrollIntoView(_list.SelectedIndex);
                else if (_list.Scroll is { } scroll) scroll.Offset = default;
            }, Avalonia.Threading.DispatcherPriority.Background);
        };
        _left = new(T("Interpreten"), _people, () => Fold("people"), _role);
        _middle = new(T("Alben"), _list, () => Fold("albums"));
        _compact.Click += (_, _) => FoldAll(Folds.Length == 0);
        _order.SelectedIndex = (int)_model.Settings.AlbumOrder;
        _order.SelectionChanged += (_, _) =>
        {
            var problem = _model.Change(s => s.AlbumOrder = (AlbumOrder)Math.Max(0, _order.SelectedIndex));
            Fill();
            if (_list.SelectedItem is { } chosen) _list.ScrollIntoView(chosen);
            if (problem != "") _summary.Text = problem;
        };
        _checkBox.ItemsSource = _checks;
        _checkBox.SelectedIndex = 0;
        var line = new FuncDataTemplate<CheckLine>((_, _) => { var text = new TextBlock(); text.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(CheckLine.Text))); return text; });
        _checkBox.ItemTemplate = line;
        _checkBox.SelectionChanged += (_, _) => Fill();
        _all.Click += (_, _) => { _album.Tracks.UnselectAll(); _list.SelectAll(); _list.Focus(); };
        _list.SelectionChanged += (_, _) => { if (!_filling) ShowAlbum(); };
        // Was zuletzt angefasst wurde, gilt: ganze Alben links oder einzelne Titel rechts.
        _list.AddHandler(PointerPressedEvent, (_, _) => _album.Tracks.UnselectAll(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        _list.KeyDown += (_, e) => { if (e.Key != Avalonia.Input.Key.Tab) _album.Tracks.UnselectAll(); };
        _album.Unselect += () => { if (_list.SelectedIndex is >= 0 and var first) { _list.Choose([_list.Items[first]!]); _list.ScrollIntoView(first); } };
        _album.Tracks.SelectionChanged += (_, _) => UpdateButtons();
        _list.ItemTemplate = new FuncDataTemplate<Entry>((item, _) => item == null ? null : item.Track is { } t ? new TrackLine(TrackRow(item.Item, t), _model.PlayItems(item.Item, t.Number).FirstOrDefault()?.Path, _places) : new AlbumLine(item.Discs, _pictures, AlbumRow(item.Discs, _model.Settings.AlbumOrder, ChosenPerson is { Length: > 0 } ? _role.SelectedIndex == 1 ? Head.Composer : Head.Artist : Head.None), _running));
        CopyText.Enable(_list, o => o is Entry e ? Text(e) : "");
        CopyText.Enable(_album.Tracks, o => o is AlbumTrack t ? Text(ToEntry(t)) : "");
        static string Text(Entry e) => e is { Item: var i, Track: var t }
            ? $"{(t != null ? T($"{t.Title} – {t.Artist}, Titel {Shown(i, t)} auf ") : $"{i.Album.Artist} – ")}{i.Album.Title}{(i.Album.Year != "" ? $" ({i.Album.Year})" : "")}{Environment.NewLine}{i.Folder}" : "";
        foreach (var list in new[] { _list, _album.Tracks })
        {
            list.DoubleTapped += (_, e) => { if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) != null) Play(); };
            list.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter && _play.IsEnabled) { e.Handled = true; Play(); } };
            Dragging.Enable(list, () => new(Chosen(), false));
        }
        _play.Click += (_, _) => Play();
        _queue.Click += (_, _) => _model.Enqueue(Chosen());
        ToolTip.SetTip(_play, T("Spielt die markierten Alben oder Titel, auch mit Doppelklick. Ein einzelner Titel spielt danach mit der Liste weiter."));
        ToolTip.SetTip(_queue, T("Hängt die markierten Alben oder Titel an die Warteschlange an. Du kannst sie auch mit der Maus nach unten auf die Leiste ziehen."));
        _folder.Click += (_, _) => OpenFolder();
        _mp3.Click += (_, _) => Mp3Window.Open(_model, Home, Marked());
        _device.Click += (_, _) => DeviceWindow.Open(_model, Home, Marked(), [.. (_list.ItemsSource as IEnumerable<Entry> ?? []).SelectMany(e => e.Discs.Select(i => (i, e.Track?.Number)))]);
        ToolTip.SetTip(_mp3, Mp3Window.What);
        _web.Click += (_, _) => WebWindow.Open(_model, Home);
        ToolTip.SetTip(_web, T("Hör deine Sammlung auf Handy, Tablet oder iPod im Browser, ohne App. Die Geräte können nur suchen und abspielen, nichts ändern."));
        ToolTip.SetTip(_device, T("Kopiert Musik auf einen USB-Stick, eine Speicherkarte, einen MP3-Player oder für das Handy, auf Wunsch als MP3"));
        _renumber.Click += async (_, _) => { if (_model.CanChange) await MainWindow.RenumberAsync(_model, this, false); };
        _spellings.Click += (_, _) => SpellingWindow.Open(_model, Home);
        _narrators.Click += (_, _) => NarratorWindow.Open(_model, Home, Selection().Select(e => e.Item).FirstOrDefault(i => i.Album.IsAudiobook));
        _retag.Click += async (_, _) =>
        {
            var discs = Selection().Select(e => e.Item).Distinct().ToList();
            if (discs.Count == 0 || !_model.CanChange) return;
            // Das Hauptfenster zeigt immer eine CD.
            if (discs.Count > 1) AlbumView.ShowMenu(_retag, discs.Select(i => ($"CD {i.Album.DiscNumber}", (Action)(() => _ = Open(i)))));
            else await Open(discs[0]);

            async Task Open(CollectionItem item)
            {
                if (showMain != null) showMain(); else (Owner as Window)?.Activate();
                await _model.OpenRecordAsync(item.RecordPath);
            }
        };
        _edit.Click += async (_, _) => await EditAsync();
        _undo.Click += async (_, _) => await UndoAsync();
        ToolTip.SetTip(_undo, T("Nimmt die letzte Änderung aus „Bearbeiten“ zurück, auch Dateinamen, Ordner und Cover"));
        ToolTip.SetTip(_edit, T("Tags und Cover ändern, auch für mehrere Alben oder Titel. Mit Strg oder Umschalt wählst du mehrere aus."));
        _covers.Click += async (_, _) =>
        {
            _covers.IsEnabled = false;
            _summary.Text = await _model.CompleteCoversAsync();
            _covers.IsEnabled = true;
        };
        _ripped.Click += (_, _) => ImportWindow.Open(_model, Home, true);
        ToolTip.SetTip(_ripped, T("Kopiert gerippte CDs, die noch nicht in der Sammlung sind, nach einer Vorschau dorthin"));
        _import.Click += (_, _) => ImportWindow.Open(_model, Home);
        _backup.Click += (_, _) => BackupWindow.Open(_model, Home, false);
        _player.Click += (_, _) => BackupWindow.Open(_model, Home, true);
        _export.Click += async (_, _) => await ExportAsync();
        _playlists.Click += (_, _) => PlaylistWindow.Open(_model, Home);
        _twice.Click += (_, _) => DuplicateWindow.Open(_model, Home);
        _enlist.Click += async (_, _) => await ShowListsAsync();
        ToolTip.SetTip(_import, T("Alte Musikordner einlesen, Vorschau ansehen und in die Sammlung kopieren"));
        ToolTip.SetTip(_player, T("Bringt zum Beispiel den Bluesound Vault auf den Stand der Sammlung"));
        ToolTip.SetTip(_backup, T("Geprüfte Kopie der ganzen Sammlung auf einer anderen Festplatte anlegen oder aktualisieren"));
        ToolTip.SetTip(_export, T("Die Sammlung oder das Suchergebnis als PDF oder Tabelle speichern"));
        ToolTip.SetTip(_playlists, T("Listen für Player zusammenstellen, von Hand oder nach Regeln"));
        ToolTip.SetTip(_enlist, T("Nimmt die markierten Alben oder Titel in eine Wiedergabeliste auf"));
        ToolTip.SetTip(_covers, T($"Legt in jedem Album das vorhandene Cover auch unter den fehlenden Namen ab: {string.Join(", ", _model.Settings.CoverFileNames)}"));
        ToolTip.SetTip(_retag, T("Öffnet das Album im Hauptfenster, auch zum Prüfen der Kopie"));

        static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };
        _years.Children.AddRange([Label(T("Jahr von")), _from, Label(T("bis")), _to]);
        // Reicht die Breite nicht, rücken die Filter in eine zweite Zeile. Suche und Zahnrad bleiben immer da.
        var limits = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { _kind, _view, _years } };
        Grid.SetColumn(limits, 1);
        Grid.SetColumn(Settings, 2);
        _more.Flyout = new MenuFlyout { Items = { _import, _player, new Separator(), _covers, _renumber, _narrators, new Separator(), _export } };
        if (showMain != null)
        {
            var back = new MenuItem { Header = T("Hauptfenster zeigen") };
            back.Click += (_, _) => showMain();
            ((MenuFlyout)_more.Flyout).Items.Insert(0, back);
            ((MenuFlyout)_more.Flyout).Items.Insert(1, new Separator());
        }
        var tools = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { _ripped, _twice, _spellings, _playlists, _more, _backup } };
        Grid.SetColumn(tools, 1);
        var filters = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { _onlyGenre, _checkBox, _order, _compact } };
        _search.VerticalAlignment = Settings.VerticalAlignment = VerticalAlignment.Top;
        var first = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Children = { _search, limits, Settings } };
        first.SizeChanged += (_, _) => limits.MaxWidth = Math.Max(200, first.Bounds.Width - 220);
        var top = new StackPanel
        {
            Spacing = 8, Margin = new Thickness(0, 0, 0, 12),
            Children = { first, new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Children = { filters, tools } } },
        };
        // Mit langen Beschriftungen stehen die Knöpfe in zwei Zeilen.
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { _play, _queue, _enlist, _edit, _undo, _retag, _mp3, _device, _web, _folder } };
        Grid.SetColumn(_all, 1);
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { _summary, _all } }, buttons } };
        _split = new Grid { Children = { _left, _middle, _album } };
        _split.SizeChanged += (_, _) => Arrange();
        Zugang.Benenne(_search, _search.PlaceholderText);
        Zugang.Benenne(_kind, T("Bereich"));
        Zugang.Benenne(_view, T("Ansicht"));
        Zugang.Benenne(_order, T("Reihenfolge"));
        Zugang.Benenne(_from, T("Jahr von"));
        Zugang.Benenne(_to, T("Jahr bis"));
        Zugang.Benenne(_checkBox, T("Anzeigen"));
        Zugang.Benenne(_list, T("Sammlung"));
        Zugang.Benenne(_role, T("Interpreten oder Komponisten"));
        Zugang.Benenne(_people, T("Interpreten oder Komponisten"));
        Zugang.Meldung(_summary);
        Zugang.Reihenfolge(_left, _middle, _album);
        Zugang.Reihenfolge(top, _split, bottom);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        var main = new DockPanel { Margin = new Thickness(16), Children = { top, bottom, _split } };
        var bar = new PlayerBar(_model, true);
        DockPanel.SetDock(bar, Dock.Bottom);
        var sound = new SoundPanel(_model);
        DockPanel.SetDock(sound, Dock.Bottom);
        // „Links“ meint die linke Seite des Bildschirms, auch wenn das Fenster von rechts nach links läuft.
        var mirrored = Texts.RightToLeft;
        DockPanel.SetDock(sound.LeftEdge, mirrored ? Dock.Right : Dock.Left);
        DockPanel.SetDock(sound.RightEdge, mirrored ? Dock.Left : Dock.Right);
        var whole = new DockPanel { Children = { bar, sound.LeftEdge, sound.RightEdge, sound, main } };
        Content = whole;
        // Auf niedrigen Fenstern und mit großer Schrift rollt dieser Teil, damit die Alben Platz behalten.
        _fit = () =>
        {
            // Schmaler darf der Teil mit den Alben nicht werden. Die Filter rücken vorher in eine zweite Zeile.
            sound.Arrange(whole.Bounds.Width - 680 * Math.Min(1.5, Look.TextScale));
            sound.MaxHeight = Math.Max(46, whole.Bounds.Height - bar.Bounds.Height - top.Bounds.Height - bottom.Bounds.Height - 32 - 20 - (_album.Below ? 480 : 130));
        };
        sound.Turned += () => _fit();
        foreach (var part in new Control[] { whole, bar, top, bottom }) part.SizeChanged += (_, _) => _fit();
        Zugang.Reihenfolge(main, sound.LeftEdge, sound.RightEdge, sound, bar);

        // Solange die Maustaste gedrückt ist, bleibt die Liste stehen. Sonst ginge der Klick ins Leere.
        AddHandler(PointerPressedEvent, (_, _) => _held = true, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        AddHandler(PointerReleasedEvent, (_, _) => Release(), Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        AddHandler(PointerCaptureLostEvent, (_, _) => Release(), Avalonia.Interactivity.RoutingStrategies.Tunnel | Avalonia.Interactivity.RoutingStrategies.Bubble, true);
        _model.CollectionChanged += Refresh;
        _model.SpellingsChanged += ShowSpellings;
        ShowSpellings();
        _model.AreasChanged += ShowAreas;
        ShowAreas();
        _model.PropertyChanged += OnModelChanged;
        _model.PlayerChanged += ShowRunning;
        ShowRunning();
        _model.ViewChanged += ShowParts;
        ShowParts();
        Closed += (_, _) => { _model.ViewChanged -= ShowParts; _model.PlayerChanged -= ShowRunning; _model.AreasChanged -= ShowAreas; _model.SpellingsChanged -= ShowSpellings; _model.CollectionChanged -= Refresh; _model.PropertyChanged -= OnModelChanged; };
        Opened += (_, _) =>
        {
            // Wie breit die Knöpfe sind, hängt von der Sprache ab.
            var most = limits.MaxWidth;
            limits.MaxWidth = double.PositiveInfinity;
            limits.Measure(Size.Infinity);
            MinWidth = Math.Max(MinWidth, limits.DesiredSize.Width + 288);
            limits.MaxWidth = most;
            Width = Math.Max(Width, MinWidth);
        };
        Fill();
    }

    private bool _composers;
    private string _layout = "";
    private Action _fit = () => { };

    private static readonly string[] Parts = ["people", "albums", "cover", "tracks"];
    private string[] Folds => [.. Parts.Where(_model.Settings.Folded.Contains)];

    private void Fold(string part) => Keep([.. Folds.Contains(part) ? Folds.Where(f => f != part) : Folds.Append(part)]);

    /// <param name="compact">Übrig bleiben die Alben mit ihren Titeln und die Abspielleiste.</param>
    private void FoldAll(bool compact)
    {
        Keep(compact ? ["people", "cover"] : []);
        _model.MeterOpen = !compact;
        if (compact) _model.EqualizerOpen = false;
        _model.ShowView();
    }

    private void Keep(List<string> folds)
    {
        var problem = _model.Change(s => s.Folded = folds);
        Arrange();
        if (problem != "") _summary.Text = problem;
    }

    /// <summary>
    /// Nebeneinander, solange genug Platz ist, sonst stehen die Titel unter den Alben. Die Interpreten bleiben immer links.
    /// Eingeklappte Teile werden zum Streifen, die übrigen bekommen ihren Platz.
    /// </summary>
    private void Arrange()
    {
        bool Closed(string part) => _model.Settings.Folded.Contains(part);
        var (people, list, album) = (Closed("people"), ShowsAlbums && Closed("albums"), Closed("cover") && Closed("tracks"));
        var first = ShowsPeople ? 1 : 0;
        double left = people ? Region.Strip : 230;
        var below = !list && !album && _split.Bounds.Width - first * (left + 12) < 780;
        _left.IsVisible = ShowsPeople;
        _left.Title = _composers ? T("Komponisten") : T("Interpreten");
        _left.Show(people, true);
        _middle.HasHead = ShowsAlbums;
        _middle.Show(list, true);
        _album.Fold(Closed("cover"), Closed("tracks"));
        _album.IsVisible = ShowsAlbums;
        _order.IsVisible = ShowsAlbums && _model.Settings.Shows("col.order");
        // Ist rechts davon alles zu, bekommen die Interpreten den Platz.
        var widths = new List<string>();
        if (first == 1) widths.Add(list && album && !people ? "*" : $"{left}");
        if (!ShowsAlbums || below) widths.Add("*");
        else widths.AddRange([list ? $"{Region.Strip}" : album ? "*" : "5*", album ? $"{Region.Strip}" : list ? "*" : "6*"]);
        var (columns, rows) = (string.Join(',', widths), ShowsAlbums && below ? Closed("tracks") ? "*,Auto" : "*,2*" : "*");
        if (_layout != columns + rows)
        {
            _layout = columns + rows;
            (_split.ColumnDefinitions, _split.RowDefinitions) = (new ColumnDefinitions(columns), new RowDefinitions(rows));
        }
        (_split.ColumnSpacing, _split.RowSpacing) = (12, below ? 8 : 0);
        Grid.SetRowSpan(_left, ShowsAlbums && below ? 2 : 1);
        Grid.SetColumn(_middle, first);
        Grid.SetColumn(_album, ShowsAlbums && !below ? first + 1 : first);
        Grid.SetRow(_album, ShowsAlbums && below ? 1 : 0);
        _album.Below = below;
        _fit();
        var (text, tip) = Folds.Length == 0 ? (T("Kompakt"), T("Klappt Interpreten, Cover, Anzeige und Equalizer ein. Übrig bleiben die Alben mit ihren Titeln.")) : (T("Alles zeigen"), T("Holt alle eingeklappten Teile zurück."));
        if (_compact.Content as string == text) return;
        Zugang.Benenne(_compact, (string)(_compact.Content = text));
        ToolTip.SetTip(_compact, tip);
    }

    /// <summary>Blendet aus, was in den Einstellungen unter „Ansicht“ abgewählt ist. Ein Filter, den man nicht mehr sieht, gilt auch nicht mehr.</summary>
    private void ShowParts()
    {
        var s = _model.Settings;
        foreach (var (part, control) in new (string, Control)[] { ("area", _kind), ("view", _view), ("year", _years), ("check", _checkBox), ("compact", _compact), ("twice", _twice), ("spellings", _spellings),
            ("playlists", _playlists), ("more", _more), ("backup", _backup), ("all", _all), ("queue", _queue), ("enlist", _enlist), ("edit", _edit), ("retag", _retag), ("mp3", _mp3), ("device", _device), ("web", _web), ("folder", _folder) })
            control.IsVisible = s.Shows("col." + part);
        _fit();
        if (!_kind.IsVisible) _kind.SelectedIndex = 0;
        if (!_checkBox.IsVisible) _checkBox.SelectedIndex = 0;
        if (!_years.IsVisible) _from.Text = _to.Text = "";
        _album.ShowFacts = s.Shows("col.facts");
        _album.ShowGenres = s.Shows("col.genre");
        Arrange();
    }

    /// <summary>Leer für alle Bereiche.</summary>
    private string AreaId => _kind.SelectedIndex > 0 ? _areas[_kind.SelectedIndex - 1].Id : "";

    /// <summary>Ob links Interpreten oder Komponisten stehen, merkt sich das Programm für jeden Bereich.</summary>
    private void ShowRole()
    {
        var before = _filling;
        _filling = true;
        _role.SelectedIndex = _model.Settings.ComposerAreas.Contains(AreaId) ? 1 : 0;
        _filling = before;
    }

    /// <summary>Null, wenn alle Alben zu sehen sind. Leer bei Alben ohne Komponist.</summary>
    private string? ChosenPerson => ShowsPeople ? (_people.SelectedItem as Person)?.Key : null;
    private string PersonOf(CollectionItem i) => ((_role.SelectedIndex == 1 ? i.Album.Composer : i.Album.Artist) ?? "").Trim();

    /// <summary>Füllt die Liste links und lässt von den Alben nur die des gewählten Eintrags übrig.</summary>
    private List<CollectionItem> OfPerson(List<CollectionItem> found, HashSet<string> selected)
    {
        var names = StringComparer.CurrentCultureIgnoreCase;
        var composers = _role.SelectedIndex == 1;
        var groups = found.GroupBy(PersonOf, names)
            // Kommt ein Name mal groß und mal klein geschrieben vor, zählt die häufigere Schreibweise.
            .ToDictionary(g => g.GroupBy(PersonOf).OrderByDescending(n => n.Count()).ThenByDescending(n => n.Key.Count(char.IsUpper)).First().Key, g => AlbumSets.Discs(g).Count, names);
        var people = groups.OrderBy(g => g.Key == "").ThenBy(g => g.Key, names)
            .Select(g => new Person(g.Key, g.Key != "" ? g.Key : composers ? T("Ohne Komponist") : T("Unbekannter Künstler"), g.Value)).ToList();
        people.Insert(0, new(null, composers ? T("Alle Komponisten") : T("Alle Interpreten"), groups.Values.Sum()));
        // Ein Interpret ist als Komponist meist nicht dabei, deshalb beginnt die andere Liste bei allen.
        var wanted = composers == _composers ? ChosenPerson : null;
        // Heißt der Gewählte nach dem Bearbeiten anders, geht es beim markierten Album weiter.
        if (wanted != null && !groups.ContainsKey(wanted)) wanted = found.FirstOrDefault(i => selected.Contains(i.RecordPath)) is { } moved ? PersonOf(moved) : null;
        _composers = composers;
        var now = people.First(p => wanted == null ? p.Key == null : p.Key != null && names.Equals(p.Key, wanted));
        if (_people.ItemsSource is not List<Person> old || !old.SequenceEqual(people)) _people.ItemsSource = people;
        if (!now.Equals(_people.SelectedItem)) { _people.SelectedItem = now; _people.ScrollIntoView(now); }
        return now.Key == null ? found : [.. found.Where(i => names.Equals(PersonOf(i), now.Key))];
    }

    private void ShowAreas()
    {
        var chosen = _kind.SelectedIndex > 0 ? _areas[_kind.SelectedIndex - 1] : null;
        _filling = true;
        _areas = Areas.All;
        _album.Show([]);
        _kind.ItemsSource = _areas.Select(Areas.NameOf).Prepend(T("Alle Bereiche")).ToArray();
        _kind.SelectedIndex = chosen == null ? 0 : Array.IndexOf(_areas, chosen) + 1;
        ShowRole();
        _filling = false;
        Fill();
    }

    /// <summary>Zeigt das zuerst markierte Album, bei mehreren nur ihre Zahl.</summary>
    private void ShowAlbum()
    {
        if (ShowsAlbums) _album.Show([.. Rows().Select(e => e.Discs)]);
        UpdateButtons();
    }

    /// <summary>Die Zahl der offenen Vorschläge. Der Knopf bleibt immer da, denn dort steht auch, was festgelegt ist.</summary>
    private void ShowSpellings()
    {
        var text = _model.OpenSpellings is { Count: > 0 } open ? T($"Schreibweisen: {open.Count}") : T("Schreibweisen");
        if (text != _spellings.Content as string) Zugang.Benenne(_spellings, (string)(_spellings.Content = text));
        if (_list.ItemsSource != null) Refresh();
    }

    private void ShowRunning()
    {
        var path = _model.Player.State.Current?.Path;
        _places = UpNext.Places(_model.Player, i => i.Path, StringComparer.OrdinalIgnoreCase);
        _album.Mark(_places);
        foreach (var line in _list.GetVisualDescendants().OfType<TrackLine>()) line.Mark(_places);
        var folder = path == null ? null : Path.GetDirectoryName(path);
        if (folder == _running) return;
        _running = folder;
        foreach (var line in _list.GetVisualDescendants().OfType<AlbumLine>()) line.Mark(folder);
    }

    private static Entry ToEntry(AlbumTrack t) => new(t.Item, new(t.Item.RecordPath, t.Track.Number, t.Track.Title, t.Track.Artist is { Length: > 0 } a ? a : t.Item.Album.Artist, t.Play?.Seconds ?? 0));

    private async Task ExportAsync()
    {
        if (_model.Collection is not { } collection) return;
        var shown = (_list.ItemsSource as IEnumerable<Entry> ?? []).SelectMany(e => e.Discs).DistinctBy(i => i.RecordPath, StringComparer.OrdinalIgnoreCase).ToList();
        await new ExportWindow([.. collection.Items], shown).ShowDialog(this);
    }

    /// <summary>Zeigt die Listen, die sich von Hand füllen lassen.</summary>
    private async Task ShowListsAsync()
    {
        try
        {
            var lists = await _model.WithPlaylistsAsync(s => s.Load());
            var menu = new MenuFlyout();
            foreach (var p in lists.Where(p => p.Rule == null)) Add(p.Name, p);
            Add(T("Neue Liste"), new Playlist { Name = PlaylistWindow.FreeName(lists.Select(p => p.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase)) });
            menu.ShowAt(_enlist);

            void Add(string name, Playlist p)
            {
                // Ein Unterstrich im Namen ist kein Zugriffskürzel.
                var item = new MenuItem { Header = new TextBlock { Text = name } };
                Zugang.Benenne(item, name);
                item.Click += async (_, _) => await EnlistAsync(p);
                menu.Items.Add(item);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _summary.Text = e.Message; }
    }

    private async Task EnlistAsync(Playlist list)
    {
        var chosen = Selection().SelectMany(e => e.Track is { } t ? [(e.Item, t.Number)] : e.Item.Album.Tracks.OrderBy(t => t.ShownNumber).Select(t => (e.Item, t.Number))).ToList();
        var isNew = list.File == "";
        try
        {
            var added = await _model.WithPlaylistsAsync(s =>
            {
                var fresh = chosen.Select(c => s.Entry(c.Item, c.Number)).OfType<PlaylistEntry>().Where(e => list.Entries.All(x => x.Path != e.Path)).Distinct().ToList();
                list.Entries.AddRange(fresh);
                s.Save(list);
                return fresh.Count;
            });
            _summary.Text = added == 1 ? T($"1 Titel zu „{list.Name}“ hinzugefügt.") : T($"{added} Titel zu „{list.Name}“ hinzugefügt.");
            // Eine neue Liste braucht gleich einen Namen.
            if (isNew) PlaylistWindow.Open(_model, Home, list.File);
            else _model.NotifyPlaylists();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _summary.Text = T($"Nicht gespeichert: {e.Message}"); }
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainModel.CanChange)) UpdateButtons();
    }

    private void UpdateButtons()
    {
        var chosen = Selection();
        var albums = chosen.Select(e => e.Item).Distinct().Count();
        var one = albums == 1 || ShowsAlbums && _album.Selected.Count == 0 && Rows().Count == 1;
        _folder.IsEnabled = one;
        Settings.IsEnabled = _model.CanChange;
        _mp3.IsEnabled = albums > 0 && _model.CanChange && _model.Collection is { Offline: false };
        _device.IsEnabled = _model.Collection is { Offline: false, Items.Count: > 0 };
        _retag.IsEnabled = one && _model.CanChange;
        _renumber.IsEnabled = _model.CanChange;
        // Der Knopf erscheint erst, wenn es etwas zurückzunehmen gibt.
        (_undo.IsVisible, _undo.IsEnabled) = (_model.LastEdit.Count > 0, _model.CanChange);
        _enlist.IsEnabled = _play.IsEnabled = _queue.IsEnabled = albums > 0 && _model.Collection is { Offline: false };
        _album.CanChange = _model.CanChange && _model.Collection is { Offline: false };
        _edit.IsEnabled = albums > 0 && _model.CanChange && _model.Collection is { Offline: false };
    }

    /// <summary>Worauf sich die Knöpfe beziehen: die markierten Titel des gezeigten Albums, sonst die markierten Zeilen der Liste.</summary>
    private List<Entry> Selection() => _album.Selected is { Count: > 0 } tracks && ShowsAlbums ? [.. tracks.Select(ToEntry)] : ListSelection();

    /// <summary>Die markierten Zeilen, Alben aus mehreren CDs einzeln je CD.</summary>
    private List<Entry> ListSelection() => [.. Rows().SelectMany(e => e.Track != null ? [e] : e.Discs.Select(i => new Entry(i, null)))];

    /// <summary>Die markierten Zeilen in der Reihenfolge der Liste.</summary>
    private List<Entry> Rows()
    {
        var chosen = _list.Chosen().OfType<Entry>().ToHashSet();
        return (_list.ItemsSource as IEnumerable<Entry> ?? []).Where(chosen.Contains).ToList();
    }

    private List<(CollectionItem Item, int? Number)> Marked() => [.. Selection().Select(e => (e.Item, e.Track?.Number))];
    private List<PlayItem> Chosen() => [.. Selection().SelectMany(e => _model.PlayItems(e.Item, e.Track?.Number))];

    private void Play()
    {
        if (!_play.IsEnabled) return;
        var chosen = Chosen();
        if (chosen.Count == 0) { _summary.Text = T("Datei fehlt"); return; }
        // Ein einzelner Titel nimmt sein Album oder die übrige Liste mit, damit es danach weitergeht.
        if (Selection() is [{ Track: not null }])
        {
            var all = ShowsAlbums ? [.. _album.All.Select(t => t.Play).OfType<PlayItem>()] : (_list.ItemsSource as IEnumerable<Entry> ?? []).SelectMany(e => _model.PlayItems(e.Item, e.Track?.Number)).ToList();
            _model.Player.Play(all, all.FirstOrDefault(i => i.Path == chosen[0].Path));
        }
        else _model.Player.Play(chosen);
    }

    private async Task UndoAsync()
    {
        if (!_model.CanChange || _model.LastEdit is not { Count: > 0 } edit) return;
        var names = string.Join("\n", edit.Take(12).Select(u => u.Name)) + (edit.Count > 12 ? "\n…" : "");
        var text = names + "\n\n" + T("Diese Alben bekommen ihre vorherigen Tags, Dateinamen, Ordner und Cover zurück. Die Musik selbst bleibt unverändert.");
        if (!await new AskWindow(T("Letzte Änderung zurücknehmen") + "?", text, T("Rückgängig"), T("Abbrechen")).ShowDialog<bool>(this) || !_model.CanChange) return;
        _summary.Text = T("Die letzte Änderung wird zurückgenommen …");
        var problems = await _model.UndoEditAsync();
        _summary.Text = problems.Count == 0 ? T("Die letzte Änderung ist zurückgenommen.") : string.Join("\n", problems.Take(5));
    }

    private async Task EditAsync()
    {
        var chosen = Selection();
        if (chosen.Count == 0 || !_model.CanChange) return;
        var items = chosen.Select(e => e.Item).DistinctBy(i => i.RecordPath, StringComparer.OrdinalIgnoreCase).ToList();
        var tracks = chosen[0].Track == null ? null : chosen.Select(e => (e.Item.RecordPath, e.Track!.Number)).ToHashSet();
        await new EditWindow(_model, items, tracks).ShowDialog(this);
    }

    /// <summary>Die Sammlung hat sich geändert, etwa weil das Programm sie beim Start noch durchsucht.</summary>
    private void Refresh()
    {
        if (_held) _late = true;
        else Fill();
    }

    private void Release()
    {
        _held = false;
        // Erst wenn der Klick selbst verarbeitet ist.
        if (_late) Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (!_late || _held) return; _late = false; Fill(); });
    }

    private void PickGenre(string genre)
    {
        (_genre, _onlyGenre.IsVisible, _onlyGenre.Content) = (genre, genre != "", new TextBlock { Text = $"{T("Genre")}: {genre}  ✕" });
        Zugang.Benenne(_onlyGenre, $"{T("Genre")}: {genre}. {T("Wieder alle Genres zeigen")}");
    }

    /// <summary>Alle Alben mit diesem Genre. Andere Filter fallen weg, sonst fehlten welche.</summary>
    private void ShowGenre(string genre)
    {
        _filling = true;
        PickGenre(genre);
        (_search.Text, _from.Text, _to.Text, _kind.SelectedIndex, _checkBox.SelectedIndex, _people.ItemsSource) = ("", "", "", 0, 0, null);
        _filling = false;
        Fill();
    }

    private void Fill()
    {
        if (_filling) return;
        _filling = true;
        try { FillList(); }
        finally { _filling = false; }
        Arrange();
        ShowAlbum();
    }

    private void FillList()
    {
        var check = Math.Max(0, _checkBox.SelectedIndex);
        if (_model.Collection is not { } collection)
        {
            _summary.Text = T("Die Sammlung wird durchsucht …");
            return;
        }
        var waiting = _model.Waiting;
        (_ripped.IsVisible, _ripped.Content) = (waiting > 0, waiting == 1 ? T("1 gerippte CD übernehmen") : T($"{waiting} gerippte CDs übernehmen"));
        var known = collection.Items.Select(i => i.RecordPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var selected = ListSelection().Select(e => (known.Contains(e.Item.RecordPath) ? e.Item.RecordPath : _model.Moved.GetValueOrDefault(e.Item.RecordPath, ""), e.Track?.Number)).ToHashSet();
        var query = new SearchQuery(_search.Text ?? "", Year(_from), Year(_to));
        var items = _kind.SelectedIndex <= 0 ? collection.Items : [.. collection.Items.Where(i => i.Album.Area == _areas[_kind.SelectedIndex - 1])];
        if (_genre != "") items = [.. items.Where(i => Areas.Genres(i.Album.Genre).Contains(_genre, StringComparer.CurrentCultureIgnoreCase))];
        var chosen = items.Where(Checks[check].Applies);
        for (var n = 0; n < Checks.Length; n++) _checks[n].Count(items.Count(Checks[n].Applies));
        List<Entry> shown;
        string count;
        if (!ShowsAlbums)
        {
            const int limit = 1000;
            var byPath = chosen.ToDictionary(i => i.RecordPath, StringComparer.OrdinalIgnoreCase);
            // Der Filter greift erst nach der Datenbank, deshalb dann alle Treffer holen.
            var hits = collection.FindTracks(query, check > 0 || _kind.SelectedIndex > 0 || _genre != "" ? int.MaxValue : limit + 1).Where(h => byPath.TryGetValue(h.RecordPath, out var i) && (check != Twice || i.DuplicateAlbum || i.DuplicateTracks.Contains(h.Number))).ToList();
            shown = hits.Take(limit).Select(h => new Entry(byPath[h.RecordPath], h)).ToList();
            count = hits.Count > limit ? T($"Die ersten {limit} Titel, grenze die Suche weiter ein") : hits.Count == 1 ? T("1 Titel") : T($"{hits.Count} Titel");
        }
        else
        {
            var matches = query.IsEmpty ? null : collection.FindAlbums(query);
            var found = chosen.Where(i => matches == null || matches.Contains(i.RecordPath)).ToList();
            if (ShowsPeople) found = OfPerson(found, [.. selected.Select(x => x.Item1)]);
            var names = StringComparer.CurrentCultureIgnoreCase;
            shown = [.. AlbumSets.Discs((_model.Settings.AlbumOrder switch
                {
                    AlbumOrder.Title => found.OrderBy(i => i.Album.Title, names).ThenBy(i => i.Album.Artist, names).ThenBy(i => i.Album.Year),
                    // Alben ohne Jahr stehen am Ende.
                    AlbumOrder.Year => found.OrderBy(i => i.Album.Year == "").ThenBy(i => i.Album.Year).ThenBy(i => i.Album.Artist, names).ThenBy(i => i.Album.Title, names),
                    _ => found.OrderBy(i => i.Album.Artist, names).ThenBy(i => i.Album.Year).ThenBy(i => i.Album.Title, names),
                }).ThenBy(i => i.Album.DiscNumber).ThenBy(i => i.Album.Tracks.Select(t => t.Number).DefaultIfEmpty().Min())).Select(d => new Entry(d[0], null, d))];
            var all = collection.Items.Count == 1 ? T("1 CD") : T($"{collection.Items.Count} CDs");
            var discs = shown.Sum(e => e.Discs.Count);
            count = discs == collection.Items.Count ? all : T($"{discs} von {all}");
        }
        _list.ItemsSource = shown;
        _list.Choose(shown.Where(e => e.Discs.Any(i => selected.Contains((i.RecordPath, e.Track?.Number)))));
        // Beim Öffnen und nach einer Suche ist gleich ein Album zu sehen.
        if (ShowsAlbums && _list.Selection.Count == 0 && shown.Count > 0) _list.SelectedIndex = 0;
        _summary.Text = collection.Items.Count == 0 ? T($"In der Sammlung ist noch keine CD: {_model.Settings.EffectiveCollectionFolder}") : count + (collection.Offline ? T(". Der Ordner der Sammlung ist nicht erreichbar, das ist der letzte bekannte Stand.") : "") + (check > 0 && shown.Count > 0 ? $". {Checks[check].Advice}" : "")
            + (ChosenPerson == "" && _role.SelectedIndex == 1 ? " " + T("Den Komponisten trägst du unter „Bearbeiten“ ein, auch für mehrere Alben auf einmal.") : "");
        _all.IsEnabled = shown.Count > 0;
    }

    private static int? Year(TextBox box) => box.Text is { Length: 4 } t && int.TryParse(t, out var year) ? year : null;

    private static int Shown(CollectionItem i, TrackHit t) => i.Album.Tracks.FirstOrDefault(x => x.Number == t.Number)?.ShownNumber ?? t.Number;

    /// <summary>Ein Titel in der Ansicht „Einzelne Titel“, mit Farbe und Zeichen, wenn er läuft oder bald kommt.</summary>
    private sealed class TrackLine : Border
    {
        private readonly string? _path;
        private readonly UpNext.Mark _sign = new() { Margin = new Thickness(8, 0, 4, 0) };

        public TrackLine(Control text, string? path, Dictionary<string, int> places)
        {
            _path = path;
            Grid.SetColumn(_sign, 1);
            (CornerRadius, Padding, Margin) = (new CornerRadius(4), new Thickness(6, 4), new Thickness(-6, -4));
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { text, _sign } };
            Mark(places);
        }

        public void Mark(Dictionary<string, int> places) => _sign.Show(this, _path != null && places.TryGetValue(_path, out var place) ? place : null);
    }

    private static StackPanel TrackRow(CollectionItem i, TrackHit t)
    {
        var a = i.Album;
        var panel = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = $"{t.Title} – {t.Artist}", FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = T($"{t.Seconds / 60}:{t.Seconds % 60:00}, Titel {Shown(i, t)} auf {a.Title}{(a.Year != "" ? $" ({a.Year})" : "")}{(a.DiscCount > 1 ? T($", CD {a.DiscNumber}") : "")}"), Classes = { "hint" } },
            },
        };
        if (i.Qualities?.GetValueOrDefault(t.Number) is { } quality) panel.Children.Add(new TextBlock { Text = T($"Qualität: {quality.Description}"), Classes = { "hint" } });
        ToolTip.SetTip(panel, i.Qualities?.GetValueOrDefault(t.Number) is { } q ? $"{T($"Qualität: {q.Description}")}\n{i.Folder}" : i.Folder);
        return panel;
    }

    /// <summary>Welche CD es ist oder wie viele das Album hier hat.</summary>
    internal static string DiscText(IReadOnlyList<CollectionItem> discs) =>
        discs.Count > 1 ? ", " + T($"{discs.Count} CDs") : discs[0].Album is { DiscCount: > 1 } a ? T($", CD {a.DiscNumber} von {a.DiscCount}") : "";

    internal static string Facts(params IReadOnlyList<CollectionItem> discs)
    {
        var i = discs[0];
        var (tracks, confirmed, checkable) = (discs.Sum(d => d.TrackCount), discs.Sum(d => d.Confirmed), discs.Sum(d => d.Checkable));
        var formats = string.Join(T(" und "), discs.SelectMany(d => d.Formats).Distinct().Order().Select(f => f[1..].ToUpperInvariant()));
        return T($"{tracks} Titel{(formats != "" ? $", {formats}" : "")}, {(i.Record.ImportedFrom != "" ? T("übernommen") : T("gespeichert"))} am {i.Record.SavedAt:dd.MM.yyyy}")
                    + (i.Record.Approximate ? "" : ", ")
                    + (i.Record.Approximate ? "" : confirmed == 0 && i.Record.ImportedFrom != "" ? T("Kopie noch nicht geprüft") : confirmed == checkable ? T("alle Titel bestätigt") : T($"{confirmed} von {checkable} Titeln bestätigt"));
    }

    /// <summary>Was an einem Album aus mehreren CDs auffällt. Gilt etwas nur für eine davon, steht ihre Nummer davor.</summary>
    internal static List<string> Hints(IReadOnlyList<CollectionItem> discs)
    {
        if (discs.Count == 1) return Hints(discs[0]);
        var each = discs.Select(i => (Disc: i.Album.DiscNumber, Hints: Hints(i))).ToList();
        return [.. each.SelectMany(d => d.Hints.Select(h => each.All(o => o.Hints.Contains(h)) ? h : $"CD {d.Disc}: {h}")).Distinct()];
    }

    /// <summary>Was an einem Album auffällt.</summary>
    internal static List<string> Hints(CollectionItem i)
    {
        var a = i.Album;
        var hints = new List<string>();
        if (i.BadTracks.Count > 0) hints.Add(T($"Titel {string.Join(", ", i.BadTracks)} unsicher gelesen"));
        if (i.Incomplete) hints.Add(T("Es fehlen Musikdateien"));
        if (i.OtherParts.Count > 0) hints.Add(T("Diese CD ist in mehreren Teilen gespeichert"));
        if (i.DuplicateAlbum) hints.Add(T("Mehrfach vorhanden"));
        if (i.DuplicateTracks.Count > 0) hints.Add(T($"Auch auf anderen Alben: Titel {string.Join(", ", i.DuplicateTracks.Order().Select(n => i.Album.Tracks.FirstOrDefault(t => t.Number == n)?.ShownNumber ?? n))}"));
        if (a.Area != Area.Music) hints.Add(Areas.NameOf(a.Area));
        if (a.IsUnknown) hints.Add(T("Künstler und Titel fehlen"));
        return hints;
    }

    /// <summary>Wer links gewählt ist und deshalb nicht in jeder Zeile stehen muss.</summary>
    private enum Head { None, Artist, Composer }

    /// <summary>Kurz gehalten, alles Weitere steht beim gewählten Album.</summary>
    private static StackPanel AlbumRow(IReadOnlyList<CollectionItem> discs, AlbumOrder order, Head head)
    {
        var i = discs[0];
        var a = i.Album;
        var panel = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        // Fett steht, wonach die Liste geordnet ist.
        var byArtist = order == AlbumOrder.Artist && !a.IsUnknown && head == Head.None;
        panel.Children.Add(new TextBlock { Text = byArtist ? a.Artist : a.Title, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        var second = $"{(a.IsUnknown ? Facts(i) : byArtist ? a.Title : a.Artist)}{(a.Year != "" ? $", {a.Year}" : "")}{DiscText(discs)}";
        if (head == Head.Artist && !a.IsUnknown && second.Length > a.Artist.Length + 2) second = second[(a.Artist.Length + 2)..];
        panel.Children.Add(new TextBlock { Text = second, Classes = { "hint" }, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis });
        if (Hints(discs) is { Count: > 0 } hints) panel.Children.Add(new TextBlock { Text = string.Join(". ", hints) + ".", Classes = { "hint" }, TextWrapping = TextWrapping.Wrap });
        ToolTip.SetTip(panel, QualityTip(discs));
        return panel;
    }

    /// <summary>Format und Qualität, einzeln für jeden Titel, sobald sie sich unterscheiden. Dieselben Angaben stehen in der Ansicht „Einzelne Titel“ auch ohne Maus.</summary>
    internal static string QualityTip(IReadOnlyList<CollectionItem> discs) => string.Join("\n\n", discs.Select(QualityTip));

    private static string QualityTip(CollectionItem i)
    {
        var lines = new List<string>();
        var tracks = i.Album.Tracks.Where(t => i.Qualities?.ContainsKey(t.Number) == true).Select(t => (Track: t, Text: i.Qualities![t.Number].Description)).ToList();
        if (tracks.Select(t => t.Text).Distinct().Count() == 1) lines.Add(T($"Qualität: {tracks[0].Text}"));
        else
        {
            lines.AddRange(tracks.Take(30).Select(t => $"{t.Track.ShownNumber:00} {t.Track.Title}: {t.Text}"));
            if (tracks.Count > 30) lines.Add("…");
        }
        return string.Join('\n', [.. lines, i.Folder]);
    }

    private void OpenFolder()
    {
        if (Selection().FirstOrDefault() is not { Item: var item } entry) return;
        var file = entry.Track == null ? null : item.Record.Tracks.FirstOrDefault(t => t.Number == entry.Track.Number)?.Files.FirstOrDefault();
        _model.ShowFolder(item.Folder, file == null ? null : Path.Combine(item.Folder, Path.GetFileName(file)));
    }
}
