using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Ändert Tags und Cover für ein Album, mehrere Alben oder einzelne Titel. Geschrieben wird erst nach der Vorschau.</summary>
public sealed class EditWindow : Window
{
    /// <summary>Ein Titel in der Tabelle.</summary>
    private sealed class Row(CollectionItem item, TrackInfo track) : System.ComponentModel.INotifyPropertyChanged
    {
        private string _artist = track.Artist;
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public CollectionItem Item => item;
        public int Position => track.Number;
        public string Number { get; set; } = track.ShownNumber.ToString();
        public string Album => $"{item.Album.Artist} – {item.Album.Title}{(item.Album.DiscCount > 1 ? T($", CD {item.Album.DiscNumber}") : "")}";
        private string _title = track.Title;
        public string Title { get => _title; set { _title = value; PropertyChanged?.Invoke(this, new(nameof(Title))); } }
        public string Artist { get => _artist; set { _artist = value; Follows = Spellings.Follows(value, AlbumArtist); PropertyChanged?.Invoke(this, new(nameof(Artist))); } }
        private string AlbumArtist { get; set; } = item.Album.Artist;
        private bool Follows { get; set; } = Spellings.Follows(track.Artist, item.Album.Artist);
        /// <summary>Der Künstler des Albums ist geändert, Titel mit demselben Namen gehen mit. Null heißt: wie bisher.</summary>
        public void Follow(string? artist)
        {
            AlbumArtist = artist ?? item.Album.Artist;
            if (!Follows) return;
            _artist = artist ?? track.Artist;
            PropertyChanged?.Invoke(this, new(nameof(Artist)));
        }
    }

    private static string Keep => T("‹beibehalten›");
    private static string Clear => T("‹leeren›");

    private readonly MainModel _model;
    private readonly List<CollectionItem> _items;
    private readonly List<Row> _rows;
    private readonly bool _wholeAlbums;
    private readonly ComboBox _artist, _album, _year, _disc, _discs, _composer, _narrator;
    private readonly GenreTags _genre;
    private readonly ComboBox _area = new() { MinWidth = 150 };
    private readonly CheckBox _number = new() { Content = T("CDs in dieser Reihenfolge durchnummerieren") };
    private readonly TextBox _performer = new() { PlaceholderText = T("Künstler für alle Titel in der Liste") };
    private readonly CheckBox _rename = new() { Content = T("Dateien und Ordner nach dem Muster umbenennen"), IsChecked = true };
    private readonly Image _picture = new() { Width = 130, Height = 130, Stretch = Stretch.Uniform };
    private readonly TextBlock _pictureText = new() { MaxWidth = 164, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6) };
    private readonly Button _search = new() { Content = T("Im Internet suchen"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _bar = new() { Maximum = 1, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _back = new() { Content = T("Zurück"), IsVisible = false };
    private readonly Button _next = new() { Content = T("Vorschau"), Classes = { "accent" } };
    private readonly SelectableTextBlock _preview = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Control _editor, _previewPage;
    private Cover? _cover;
    private readonly Button _crop = new() { Content = T("Zuschneiden"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, IsVisible = false };
    private readonly List<Area?> _areas;
    private readonly int _areaBefore;
    private List<MainModel.AlbumChange>? _changes;
    private bool _busy, _saved;
    /// <summary>Die Änderungen stehen schon fest, es gibt kein Zurück zu den Eingaben.</summary>
    private readonly bool _preset;
    /// <summary>Übernimmt das Schreiben im Hintergrund, sonst schreibt das Fenster selbst.</summary>
    private readonly Func<Task<string>>? _start;

    /// <param name="tracks">Nur diese Titel, sonst ganze Alben.</param>
    /// <summary>Das offene Fenster, falls gerade etwas bearbeitet wird.</summary>
    public static EditWindow? Current { get; private set; }

    public EditWindow(MainModel model, List<CollectionItem> items, HashSet<(string Path, int Number)>? tracks = null)
    {
        Opened += (_, _) => Current = this;
        Closed += (_, _) => Current = null;
        (_model, _items, _wholeAlbums) = (model, items, tracks == null);
        _rows = items.SelectMany(i => i.Album.Tracks.Where(t => tracks == null || tracks.Contains((i.RecordPath, t.Number))).OrderBy(t => t.ShownNumber).Select(t => new Row(i, t))).ToList();
        Title = !_wholeAlbums ? _rows.Count == 1 ? T("1 Titel bearbeiten") : T($"{_rows.Count} Titel bearbeiten") : items.Count == 1 ? T("1 Album bearbeiten") : T($"{items.Count} Alben bearbeiten");
        Width = 900;
        Height = 680;
        MinWidth = 760;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _artist = Field(a => a.Artist, false);
        _album = Field(a => a.Title, false);
        _year = Field(a => a.Year, true);
        var genres = items.Select(i => i.Album.Genre).Distinct().ToList();
        _genre = new GenreTags { Text = genres.Count > 1 ? null : genres[0], Known = model.KnownGenres };
        _disc = Field(a => a.DiscNumber.ToString(), false);
        _discs = Field(a => a.DiscCount.ToString(), false);
        _composer = Field(a => a.Composer ?? "", true);
        _narrator = Field(a => a.Narrator ?? "", true);
        // Bei gemischter Auswahl bleibt ohne Eingabe jedes Album in seinem Bereich.
        var areas = items.Select(i => i.Album.Area).Distinct().ToList();
        _areas = areas.Count > 1 ? [null, .. Areas.All.Cast<Area?>()] : [.. Areas.All.Cast<Area?>()];
        _area.ItemsSource = _areas.Select(a => a is { } known ? Areas.NameOf(known) : Keep).ToList();
        _area.SelectedIndex = _areaBefore = areas.Count > 1 ? 0 : _areas.IndexOf(areas[0]);
        var (shown, filling) = (_area.SelectedIndex, new AreaGenre());
        _area.SelectionChanged += (_, _) =>
        {
            var at = _area.SelectedIndex;
            // Bei verschiedenen Genres oder Bereichen rechnet erst das Speichern für jedes Album.
            if (at >= 0 && shown >= 0 && _genre.Text is { } genre && _areas[shown] is { } from && _areas[at] is { } to) _genre.Text = filling.Choose(genre, from, to);
            shown = at;
        };
        _number.IsVisible = items.Count > 1;
        _number.IsCheckedChanged += (_, _) => _disc.IsEnabled = _discs.IsEnabled = _number.IsChecked != true;

        var choose = new Button { Content = T("Cover wählen"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        choose.Click += async (_, _) => await ChooseCoverAsync();
        _search.Click += async (_, _) => await SearchCoverAsync();
        _crop.Click += async (_, _) => await CropAsync();
        ToolTip.SetTip(_crop, T("Cover zuschneiden"));
        // Je Album ein anderes Bild ungesehen zu übernehmen, wäre zu unsicher.
        _search.IsVisible = items.Select(i => i.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;
        ShowCover();

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,Auto,Auto"), RowSpacing = 8, ColumnSpacing = 12 };
        void Line(int row, string label, Control control)
        {
            var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            // Hinweise und Vorschläge unter dem Feld ziehen die Beschriftung nicht mit nach unten.
            var head = new Panel { IsVisible = label != "", VerticalAlignment = VerticalAlignment.Top, Children = { text } };
            _album.SizeChanged += (_, e) => head.Height = e.NewSize.Height;
            Grid.SetRow(head, row);
            Grid.SetRow(control, row);
            Grid.SetColumn(control, 1);
            if (control is ComboBox) Zugang.Benenne(control, label);
            fields.Children.Add(head);
            fields.Children.Add(control);
        }
        var hintLine = new ArtistHint { Take = name => _artist.Text = name };
        var who = new StackPanel { Children = { _artist, hintLine } };
        Line(0, T("Künstler"), who);
        Zugang.Benenne(_artist, T("Künstler"));
        // Bei verschiedenen Künstlern gibt es nichts zu prüfen.
        void AskArtist() { if (_wholeAlbums) hintLine.Ask(model, Value(_artist) ?? "", _items.All(i => i.Album.ReleaseId != null && i.Album.Artist == Value(_artist))); }
        _artist.PropertyChanged += (_, e) =>
        {
            if (e.Property != ComboBox.TextProperty || Value(_artist) == "") return;
            foreach (var r in _rows) r.Follow(Value(_artist));
            AskArtist();
        };
        Opened += (_, _) => AskArtist();
        Line(1, T("Album"), _album);
        Line(2, T("Jahr"), _year);
        Line(3, T("Genre"), _genre);
        Line(4, "CD", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _disc, new TextBlock { Text = T("von"), VerticalAlignment = VerticalAlignment.Center }, _discs } });
        Zugang.Benenne(_disc, T("Nummer dieser CD im Album"));
        Zugang.Benenne(_discs, T("Anzahl der CDs im Album"));
        var composerLabel = new TextBlock { Text = T("Komponist"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(composerLabel, 1);
        Grid.SetColumn(_composer, 2);
        Line(5, T("Bereich"), new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"), ColumnSpacing = 12, Children = { _area, composerLabel, _composer } });
        Zugang.Benenne(_area, T("Bereich"));
        Zugang.Benenne(_composer, T("Komponist"));
        Line(6, T("Gelesen von"), _narrator);
        ToolTip.SetTip(_narrator, T("Bei mehreren Sprechern mit Komma trennen"));
        // Nur bei Hörbüchern. Bei verschiedenen Bereichen genügt es, wenn eines dabei ist.
        void ShowNarrator()
        {
            var books = _area.SelectedIndex >= 0 && _areas[_area.SelectedIndex] is { } area ? area == Area.Audiobook : _items.Any(i => i.Album.IsAudiobook);
            foreach (var c in fields.Children.Where(c => Grid.GetRow(c) == 6)) c.IsVisible = books;
        }
        _area.SelectionChanged += (_, _) => ShowNarrator();
        ShowNarrator();
        Line(7, "", _number);
        var picture = new StackPanel
        {
            Spacing = 8, MinWidth = 180,
            Children = { new Border { Height = 132, Background = new SolidColorBrush(Color.Parse("#207F7F7F")), BackgroundSizing = BackgroundSizing.InnerBorderEdge, Child = new Panel { Children = { _picture, _pictureText } } }, choose, _search, _crop },
        };
        Grid.SetColumn(picture, 1);
        var album = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16, Children = { fields, picture }, IsVisible = _wholeAlbums };
        var hint = new SelectableTextBlock { Classes = { "hint" }, IsVisible = !_wholeAlbums, Text = T("Album, Jahr, Genre und Cover gelten immer für das ganze Album. Dafür in der Sammlung „Alben“ statt „Einzelne Titel“ wählen.") };

        var fill = new Button { Content = T("Eintragen") };
        fill.Click += (_, _) => { if ((_performer.Text ?? "").Trim() is { Length: > 0 } name) foreach (var r in _rows) r.Artist = name; };
        Grid.SetColumn(fill, 1);
        var performer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 12, 0, 8), Children = { _performer, fill }, IsVisible = _rows.Count > 1 || OnlineData.KnowsSound };
        var listen = new Button { Content = T("Am Klang erkennen"), IsVisible = OnlineData.KnowsSound };
        listen.Click += async (_, _) => await ListenAsync();
        Help.SetText(listen, SoundWindow.What);
        Grid.SetColumn(listen, 2);
        performer.Children.Add(listen);
        (_performer.IsVisible, fill.IsVisible) = (_rows.Count > 1, _rows.Count > 1);
        var several = items.Count > 1;
        var list = new ItemsControl
        {
            ItemsSource = _rows, ItemsPanel = new FuncTemplate<Panel?>(() => new VirtualizingStackPanel()),
            ItemTemplate = new FuncDataTemplate<Row>((r, _) => r == null ? null : View(r, several)),
        };
        var header = new Grid { ColumnDefinitions = Columns(several), ColumnSpacing = 8, Margin = new Thickness(0, _rows.Count > 1 ? 0 : 12, 12, 4) };
        foreach (var (text, column) in new[] { (T("Nr."), 0), (T("Titel"), 1), (T("Künstler"), 2) })
        {
            var label = new TextBlock { Text = text };
            Grid.SetColumn(label, column);
            header.Children.Add(label);
        }
        var top = new StackPanel { Children = { album, hint, performer, header } };
        var rows = new ScrollViewer { Content = list };
        Zugang.Benenne(_performer, _performer.PlaceholderText);
        Zugang.Benenne(_picture, "Cover");
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Meldung(_status);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(_rename, Dock.Bottom);
        _editor = new DockPanel { Children = { top, _rename, rows } };
        Zugang.Reihenfolge(top, rows, _rename);
        _previewPage = new ScrollViewer { Content = _preview, IsVisible = false };

        _back.Click += (_, _) => ShowPreview(null);
        _next.Click += async (_, _) => { if (_saved) Close(); else if (_changes == null) await PreviewAsync(); else await SaveAsync(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _back, _next } };
        Grid.SetColumn(buttons, 1);
        var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { _status, buttons } }, _bar } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        var pages = new Panel { Children = { _editor, _previewPage } };
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, pages } };
        Zugang.Reihenfolge(pages, bottom);
        // Mitten im Schreiben bliebe unklar, was schon geändert ist.
        Closing += (_, e) => e.Cancel = _busy;
    }

    /// <summary>Zeigt für fertige Änderungen gleich die Vorschau.</summary>
    public EditWindow(MainModel model, IReadOnlyList<MainModel.AlbumChange> changes, bool rename, Func<Task<string>>? start = null) : this(model, [.. changes.Select(c => c.Item)])
    {
        (_preset, _rename.IsChecked, _editor.IsVisible, _next.IsEnabled, _start) = (true, rename, false, false, start);
        if (start != null) (Title, _status.Text) = (T("Nummerierung angleichen"), T("Die Vorschau wird erstellt …"));
        Opened += async (_, _) =>
        {
            var (text, touched) = await Task.Run(() => Describe([.. changes], false, rename));
            _next.IsEnabled = true;
            _preview.Text = text;
            ShowPreview(touched);
        };
    }

    /// <summary>Ein Feld für alle Alben. Unterscheiden sie sich, bleibt es ohne Eingabe bei „beibehalten“.</summary>
    private ComboBox Field(Func<AlbumInfo, string> value, bool canClear)
    {
        var values = _items.Select(i => value(i.Album)).Distinct().ToList();
        var choices = values.Count > 1 ? values.Where(v => v != "").Order(StringComparer.CurrentCultureIgnoreCase).Prepend(Keep) : values.Where(v => v != "");
        if (canClear) choices = choices.Append(Clear);
        return new ComboBox { IsEditable = true, ItemsSource = choices.ToList(), Text = values.Count > 1 ? Keep : values.FirstOrDefault() ?? "", HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 90 };
    }

    /// <summary>Null, wenn das Feld in jedem Album bleiben soll, wie es ist.</summary>
    private static string? Value(ComboBox box) => (box.Text ?? "").Trim() is var t && t == Keep ? null : t == Clear ? "" : t;

    private static ColumnDefinitions Columns(bool several) => new(several ? "52,*,*,220" : "52,*,*");

    private static Control View(Row row, bool several)
    {
        var grid = new Grid { ColumnDefinitions = Columns(several), ColumnSpacing = 8, Margin = new Thickness(0, 0, 12, 4) };
        var number = new TextBox { MinWidth = 0, [!TextBox.TextProperty] = new Binding(nameof(Row.Number)) { Mode = BindingMode.TwoWay } };
        var title = new TextBox { [!TextBox.TextProperty] = new Binding(nameof(Row.Title)) { Mode = BindingMode.TwoWay } };
        var artist = new TextBox { [!TextBox.TextProperty] = new Binding(nameof(Row.Artist)) { Mode = BindingMode.TwoWay } };
        Zugang.Benenne(number, T($"Nummer von Titel {row.Number}"));
        Zugang.Benenne(title, T($"Titel {row.Number}"));
        Zugang.Benenne(artist, T($"Künstler von Titel {row.Number}"));
        Grid.SetColumn(title, 1);
        Grid.SetColumn(artist, 2);
        grid.Children.AddRange([number, title, artist]);
        if (several)
        {
            var album = new SelectableTextBlock { Text = row.Album, Classes = { "hint" }, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(album, row.Album);
            Grid.SetColumn(album, 3);
            grid.Children.Add(album);
        }
        return grid;
    }

    private async void ShowCover()
    {
        _picture.Source = null;
        _crop.IsVisible = false;
        _pictureText.Text = "";
        var (cover, folder, settings) = (_cover, _items[0].Folder, _model.SettingsFor(_items[0].RecordPath));
        if (cover == null && !_search.IsVisible) { _pictureText.Text = T("Jedes Album behält sein Cover"); return; }
        Bitmap? picture = null;
        // Im Hintergrund, denn ein hängendes Netzlaufwerk soll das Fenster nicht aufhalten.
        try { picture = await Task.Run(() => (cover?.Data ?? (CoverFiles.Find(folder, settings) is { } file ? File.ReadAllBytes(file) : null)) is { } data ? Pictures.Decode(data) : null); }
        // Ein beschädigtes Bild soll das Bearbeiten nicht verhindern.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { }
        // Inzwischen kann ein anderes Bild gewählt sein.
        if (cover != _cover) return;
        _picture.Source = picture;
        _crop.IsVisible = picture != null;
        if (picture == null) _pictureText.Text = T("Kein Cover");
    }

    private async Task ChooseCoverAsync()
    {
        var (cover, problem) = await CoverFile.ChooseAsync(this);
        if (problem != "") _status.Text = problem;
        if (cover != null) { _cover = cover; ShowCover(); }
    }

    private async Task CropAsync()
    {
        var (folder, settings) = (_items[0].Folder, _model.SettingsFor(_items[0].RecordPath));
        Cover? before;
        try { before = _cover ?? await Task.Run(() => CoverFiles.Find(folder, settings) is { } file ? OnlineData.ToCover(File.ReadAllBytes(file), T("Albumordner")) : null); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = T($"Bild lässt sich nicht öffnen: {e.Message}"); return; }
        if (before == null) return;
        var (cover, problem) = await CropWindow.AskAsync(this, before);
        if (problem != "") _status.Text = problem;
        if (cover == null) return;
        _cover = cover;
        ShowCover();
        _status.Text = T("Noch ist nichts geändert.");
    }

    private async Task SearchCoverAsync()
    {
        if (await new CoverWindow(_model, _items[0].Album).ShowDialog<Cover?>(this) is not { } cover) return;
        _cover = cover;
        ShowCover();
        _status.Text = T("Cover gefunden. Es wird erst mit dem Speichern übernommen.");
    }

    /// <summary>Trägt ein, was am Klang erkannt und ausgewählt wurde. Gespeichert wird wie sonst erst nach der Vorschau.</summary>
    private async Task ListenAsync()
    {
        var songs = _rows.Select(r => new SoundWindow.Song(int.TryParse(r.Number, out var n) ? n : r.Position, r.Title, r.Artist, Mp3Maker.FilesOf(r.Item, r.Position))).ToList();
        var oneAlbum = _wholeAlbums && _items.Count == 1;
        if (await new SoundWindow(_model, songs, oneAlbum).ShowDialog<SoundWindow.Choice?>(this) is not { } choice) return;
        if (choice.Album is { } album) (_artist.Text, _album.Text) = (album.Artist, album.Title);
        foreach (var (at, match) in choice.Songs) (_rows[at].Title, _rows[at].Artist) = (match.Title, match.Artist);
        _status.Text = T("Noch ist nichts geändert.");
    }

    /// <summary>Liest die Eingaben. Bei einem Fehler steht er in der Statuszeile, und das Ergebnis ist null.</summary>
    private TagEdit? ReadFields()
    {
        _genre.Commit();
        var edit = new TagEdit();
        if (!_wholeAlbums) return edit;
        (edit.Artist, edit.Title, edit.Year, edit.Genre, edit.NumberDiscs) = (Value(_artist), Value(_album), Value(_year), _genre.Text?.Trim(), _number.IsChecked == true);
        edit.Composer = Value(_composer);
        if (_narrator.IsVisible) edit.Narrator = Value(_narrator);
        if (_area.SelectedIndex != _areaBefore) (edit.Area, edit.FillGenre) = (_areas[_area.SelectedIndex], true);
        if (edit.Artist == "" || edit.Title == "") { _status.Text = T("Künstler und Album dürfen nicht leer sein."); return null; }
        if (edit.Year is { Length: > 0 } year && !(year.Length >= 4 && year[..4].All(char.IsAsciiDigit))) { _status.Text = T("Das Jahr braucht vier Ziffern."); return null; }
        if (edit.NumberDiscs) return edit;
        foreach (var (box, set) in new (ComboBox, Action<int>)[] { (_disc, n => edit.DiscNumber = n), (_discs, n => edit.DiscCount = n) })
        {
            if (Value(box) is not { } text) continue;
            if (!int.TryParse(text, out var n) || n is < 1 or > 99) { _status.Text = T("Die CD-Nummer muss eine Zahl von 1 bis 99 sein."); return null; }
            set(n);
        }
        return edit;
    }

    private async Task PreviewAsync()
    {
        if (ReadFields() is not { } edit) return;
        if (edit.Artist is { } by && _model.Book.OfArtist(by)?.Name == null) edit.Artist = Sampler.Unify(by, _model.Settings);
        if (_rows.Any(r => string.IsNullOrWhiteSpace(r.Title))) { _status.Text = T("Ein Titel ist leer."); return; }
        if (_rows.Any(r => !int.TryParse(r.Number, out var n) || n > 99 || n < Math.Min(r.Position, 1))) { _status.Text = T("Die Titelnummer muss eine Zahl von 1 bis 99 sein."); return; }
        var rows = _rows.ToLookup(r => r.Item);
        var changes = _items.Select((item, i) => new MainModel.AlbumChange(item, edit.Apply(item.Album, rows[item].ToDictionary(r => r.Position, r => (r.Title.Trim(), r.Artist.Trim())), i + 1, _items.Count,
            rows[item].ToDictionary(r => r.Position, r => int.Parse(r.Number))))).ToList();
        if (changes.FirstOrDefault(c => c.New.Tracks.DistinctBy(t => t.ShownNumber).Count() < c.New.Tracks.Count) is { } twice)
        {
            _status.Text = T($"In „{twice.New.Title}“ gibt es eine Titelnummer doppelt.");
            return;
        }
        var (cover, rename) = (_cover, _rename.IsChecked == true);
        _next.IsEnabled = false;
        var (text, touched) = await Task.Run(() => Describe(changes, cover != null, rename));
        _next.IsEnabled = true;
        if (touched.Count == 0) { _status.Text = T("Es ist nichts geändert."); return; }
        _preview.Text = text;
        ShowPreview(touched);
    }

    private void ShowPreview(List<MainModel.AlbumChange>? changes)
    {
        _changes = changes;
        (_editor.IsVisible, _previewPage.IsVisible, _back.IsVisible) = (changes == null, changes != null, changes != null && !_preset);
        _next.Content = changes == null ? T("Vorschau") : changes.Count == 1 ? T("1 Album speichern") : T($"{changes.Count} Alben speichern");
        _status.Text = changes == null ? "" : T("Noch ist nichts geändert.");
        if (_start == null || changes == null) return;
        _next.Content = T("Umbenennen");
        _status.Text += " " + T("Das Umbenennen läuft danach im Hintergrund. Du kannst weiter Musik hören und CDs einlesen.");
    }

    /// <summary>Text der Vorschau und die Alben, bei denen sich etwas ändert.</summary>
    private (string Text, List<MainModel.AlbumChange> Touched) Describe(List<MainModel.AlbumChange> changes, bool cover, bool rename)
    {
        var text = new List<string>();
        var touched = new List<MainModel.AlbumChange>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var discs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in changes)
        {
            var (fields, settings) = (TagEdit.Changes(c.Item.Album, c.New), _model.SettingsFor(c.Item.RecordPath));
            var root = Path.GetFullPath(settings.EffectiveTargetFolder);
            var moves = Retagger.Plan(c.Item.RecordPath, c.Item.Record, c.New, settings, rename, taken).Where(m => m.From != m.To).ToList();
            if (fields.Count == 0 && moves.Count == 0 && !cover) continue;
            touched.Add(c);
            text.Add($"{c.Item.Album.Artist} – {c.Item.Album.Title}{(c.Item.Album.DiscCount > 1 ? T($", CD {c.Item.Album.DiscNumber}") : "")}");
            text.AddRange(fields.Select(f => $"    {f.Field}: {(f.Old == "" ? T("(leer)") : f.Old)} → {(f.New == "" ? T("(leer)") : f.New)}"));
            if (cover) text.Add("    " + T("Cover wird ersetzt"));
            text.AddRange(moves.Select(m => $"    {Path.GetRelativePath(root, m.From)} → {(Path.GetDirectoryName(m.From) == Path.GetDirectoryName(m.To) ? Path.GetFileName(m.To) : Path.GetRelativePath(root, m.To))}"));
            if (!discs.TryAdd($"{c.New.Artist}\n{c.New.Title}\n{c.New.DiscNumber}", "")) text.Add("    " + T("Achtung: Ein anderes Album der Auswahl hat danach denselben Namen und dieselbe CD-Nummer."));
            text.Add("");
        }
        return (string.Join(Environment.NewLine, text), touched);
    }

    private async Task SaveAsync()
    {
        if (_changes is not { } changes) return;
        if (!_model.CanChange) { _status.Text = T("Gerade wird eine CD gelesen. Speichere, sobald sie fertig ist."); return; }
        if (_start != null)
        {
            _next.IsEnabled = false;
            if (await _start() is { Length: > 0 } problem) (_status.Text, _next.IsEnabled) = (problem, true);
            else Close();
            return;
        }
        _busy = true;
        _back.IsEnabled = _next.IsEnabled = false;
        _bar.IsVisible = true;
        var problems = await _model.EditAsync(changes, _cover, _rename.IsChecked == true, new Progress<int>(n =>
        {
            _bar.Value = n / (double)changes.Count;
            _status.Text = T($"Album {Math.Min(n + 1, changes.Count)} von {changes.Count} wird geschrieben …");
        }));
        (_busy, _saved, _bar.IsVisible, _back.IsVisible, _next.IsEnabled, _next.Content) = (false, true, false, false, true, T("Schließen"));
        var done = changes.Count - problems.Count;
        // Fortschrittsmeldungen können noch in der Warteschlange stehen.
        await Task.Yield();
        _status.Text = done == 1 ? T("1 Album gespeichert.") : T($"{done} Alben gespeichert.");
        if (problems.Count == 0) { Close(); return; }
        _status.Text += T(" Bei den anderen ging es nicht, sie stehen oben.");
        _preview.Text = string.Join(Environment.NewLine, problems);
    }
}
