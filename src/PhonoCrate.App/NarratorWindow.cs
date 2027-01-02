using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Trägt bei Hörbüchern nach, wer sie liest: aus dem Internet oder vom Cover abgelesen. Gespeichert wird erst nach einer Vorschau.</summary>
public sealed class NarratorWindow : Window
{
    /// <summary>Ein Hörbuch mit allen seinen CDs.</summary>
    private sealed class Book(IReadOnlyList<CollectionItem> discs) : Observable
    {
        private string _name = discs.Select(d => d.Album.Narrator).FirstOrDefault(n => n is { Length: > 0 }) ?? "";
        private string _state = "";
        public IReadOnlyList<CollectionItem> Discs { get; } = discs;
        public AlbumInfo Album => Discs[0].Album;
        public string Title => $"{Album.Artist} – {Album.Title}";
        public string Name { get => _name; set { if (Set(ref _name, value)) Changed(nameof(Below)); } }
        public string State { get => _state; set { if (Set(ref _state, value)) Changed(nameof(Below)); } }
        public string Below => Name.Trim() != "" ? $"{T("Gelesen von")}: {Name.Trim()}" : State;
        public List<NarratorHit>? Found { get; set; }
        public string Problem { get; set; } = "";
        public bool IsChanged => Name.Trim() != "" && Discs.Any(d => (d.Album.Narrator ?? "") != Name.Trim());
        public override string ToString() => $"{Title}. {Below}";
    }

    private readonly MainModel _model;
    private readonly CoverBox _cover;
    private readonly Button _picture;
    private readonly ListBox _list = new();
    private readonly SelectableTextBlock _title = new() { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _name = new();
    private readonly Button _look = new() { Content = T("Im Internet nachsehen") };
    private readonly Button _every = new() { Content = T("Alle nachsehen") };
    private readonly Button _stop = new() { Content = T("Abbrechen"), IsVisible = false };
    private readonly Button _save = new() { Content = T("Vorschau"), Classes = { "accent" }, IsEnabled = false };
    private readonly CheckBox _known = new() { Content = T("Auch Hörbücher zeigen, deren Sprecher schon eingetragen ist") };
    private readonly SelectableTextBlock _answer = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _hits = new() { Spacing = 8 };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Control _page;
    private List<Book> _books = [];
    private Book? _shown;
    private CancellationTokenSource? _work;
    private static NarratorWindow? _open;

    private Book? Chosen => _list.SelectedItem as Book;

    /// <param name="first">Dieses Hörbuch steht zuerst.</param>
    public static void Open(MainModel model, Window owner, CollectionItem? first = null)
    {
        if (_open != null) { _open.Load(first); _open.Activate(); return; }
        _open = new NarratorWindow(model, first);
        _open.Closed += (_, _) => _open = null;
        _open.Show(owner);
    }

    private NarratorWindow(MainModel model, CollectionItem? first)
    {
        _model = model;
        Title = T("Sprecher nachschlagen");
        (MinWidth, MinHeight) = (720, 480);
        Look.Size(this, 980, 780);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _cover = new CoverBox(new Covers(() => _model.Settings), Covers.Large) { Edge = 400 };
        _picture = new Button { Content = _cover, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, Cursor = new(Avalonia.Input.StandardCursorType.Hand) };
        _picture.Click += (_, _) => { if (Chosen is { } b) { var (item, settings) = (b.Discs[0], _model.Settings); _ = new PictureWindow($"{item.Album.Artist} {item.Album.Title}", () => CoverFiles.Load(item, settings)).ShowDialog(this); } };
        _cover.PictureKnown += known => _picture.IsEnabled = known;
        Zugang.Benenne(_picture, T("Cover groß anzeigen"));
        ToolTip.SetTip(_picture, T("Cover groß anzeigen"));
        ToolTip.SetTip(_name, T("Bei mehreren Sprechern mit Komma trennen"));
        Zugang.Benenne(_name, T("Gelesen von"));
        Zugang.Benenne(_list, T("Hörbücher"));
        Zugang.Meldung(_answer);
        Zugang.Meldung(_status);
        _list.ItemTemplate = new FuncDataTemplate<Book>((b, _) =>
        {
            var (title, below) = (new TextBlock { TextWrapping = TextWrapping.Wrap }, new TextBlock { TextWrapping = TextWrapping.Wrap, Classes = { "hint" } });
            title.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(Book.Title)));
            below.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(Book.Below)));
            return new StackPanel { Children = { title, below } };
        });
        _list.ContainerPrepared += (_, e) => e.Container.Bind(AutomationProperties.NameProperty, new Avalonia.Data.Binding(nameof(Book.Below)) { Source = _list.Items[e.Index], StringFormat = ((Book)_list.Items[e.Index]!).Title.Replace("{", "{{").Replace("}", "}}") + ". {0}" });
        _list.SelectionChanged += (_, _) => ShowBook();
        _name.TextChanged += (_, _) => { if (_shown is { } b) b.Name = _name.Text ?? ""; UpdateButtons(); };
        _look.Click += async (_, _) => { if (Chosen is { } b) await LookAsync([b]); };
        _every.Click += async (_, _) => await LookAsync([.. _books.Where(b => b.Found == null && b.Name.Trim() == "")]);
        _stop.Click += (_, _) => _work?.Cancel();
        _save.Click += async (_, _) => await SaveAsync();
        _known.IsCheckedChanged += (_, _) => Load(Chosen?.Discs[0]);

        var label = new TextBlock { Text = T("Gelesen von"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_name, 1);
        Grid.SetColumn(_look, 2);
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8, Children = { label, _name, _look } };
        _page = new ScrollViewer { Content = new StackPanel { Spacing = 12, Margin = new Thickness(0, 0, 16, 0), Children = { _title, line, _answer, _hits, _picture } } };
        Grid.SetColumn(_page, 1);
        var intro = new SelectableTextBlock
        {
            Classes = { "hint" }, TextWrapping = TextWrapping.Wrap,
            Text = T("Vom selben Buch gibt es oft mehrere Lesungen. Im Zweifel gilt, was auf dem Cover steht: Ein Klick auf das Bild zeigt es groß. Übertragen werden nur Autor und Titel."),
        };
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 12), Children = { intro, _known } };
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("320,*"), ColumnSpacing = 16, Children = { _list, _page } };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { _stop, _every, _save } };
        Grid.SetColumn(buttons, 1);
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 12, 0, 0), Children = { _status, buttons } };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { top, bottom, body } };
        Zugang.Reihenfolge(top, body, bottom);

        void Reload() => Load(Chosen?.Discs[0]);
        void Changed(object? s, System.ComponentModel.PropertyChangedEventArgs e) { if (e.PropertyName == nameof(MainModel.CanChange)) UpdateButtons(); }
        _model.CollectionChanged += Reload;
        _model.PropertyChanged += Changed;
        Closed += (_, _) => { _model.CollectionChanged -= Reload; _model.PropertyChanged -= Changed; _work?.Cancel(); };
        // Wer ein Hörbuch mit Sprecher markiert hat, will es hier auch sehen.
        if (first?.Album.Narrator is { Length: > 0 }) _known.IsChecked = true;
        Load(first);
    }

    /// <summary>Liest die Sammlung neu. Eingetipptes und Gefundenes bleibt, solange das Hörbuch da ist.</summary>
    private void Load(CollectionItem? first)
    {
        var old = _books.ToDictionary(b => b.Discs[0].RecordPath, StringComparer.OrdinalIgnoreCase);
        _books = [.. AlbumSets.Discs((_model.Collection?.Items ?? []).Where(i => i.Album.IsAudiobook)).Where(d => _known.IsChecked == true || d.Any(i => i.Album.Narrator is not { Length: > 0 }))
            .Select(d =>
            {
                var book = new Book(d);
                if (!old.TryGetValue(d[0].RecordPath, out var was)) return book;
                (book.Found, book.Problem, book.State) = (was.Found, was.Problem, was.State);
                if (was.IsChanged) book.Name = was.Name;
                return book;
            }).OrderBy(b => b.Title, StringComparer.CurrentCultureIgnoreCase)];
        _list.ItemsSource = _books;
        _list.SelectedItem = _books.FirstOrDefault(b => first != null && b.Discs.Any(d => d.RecordPath.Equals(first.RecordPath, StringComparison.OrdinalIgnoreCase))) ?? _books.FirstOrDefault();
        if (_list.SelectedItem is { } at) _list.ScrollIntoView(at);
        if (_work == null) _status.Text = _books.Count == 0 ? T("Bei allen Hörbüchern ist der Sprecher eingetragen.") : $"{T("Hörbücher")}: {_books.Count}";
        ShowBook();
    }

    private void ShowBook()
    {
        // Erst das Hörbuch wechseln, dann das Feld füllen: Sonst bekäme das alte den Namen des neuen.
        _shown = null;
        var b = Chosen;
        _page.IsVisible = b != null;
        _title.Text = b?.Title ?? "";
        _name.Text = b?.Name ?? "";
        _shown = b;
        if (b != null) _cover.Show(b.Discs[0]);
        ShowHits();
        UpdateButtons();
    }

    private void ShowHits()
    {
        _hits.Children.Clear();
        var b = _shown;
        _answer.Text = b?.Found is { } f ? string.Join(" ", new[] { f.Count == 0 && b.Problem == "" ? T("Nichts Passendes gefunden.") + " " + T("Vielleicht steht der Name auf dem Cover.") : "", b.Problem }.Where(t => t != "")) : "";
        _answer.IsVisible = _answer.Text != "";
        foreach (var g in (b?.Found ?? []).GroupBy(h => Spellings.Key(h.Name)).OrderByDescending(g => g.Count()))
        {
            var name = g.First().Name;
            var choose = new Button { Classes = { "name" }, Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap }, HorizontalAlignment = HorizontalAlignment.Left };
            Zugang.Benenne(choose, $"{T("Übernehmen")}: {name}");
            choose.Click += (_, _) => _name.Text = name;
            _hits.Children.Add(choose);
            foreach (var hit in g.Take(5))
            {
                var text = new SelectableTextBlock { Text = $"{hit.Source}: {hit.Edition}", Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8, Margin = new Thickness(12, 0, 0, 0), Children = { text } };
                Grid.SetColumn(text, 1);
                if (hit.Page is { } page)
                {
                    var open = new Button { Content = T("Ansehen") };
                    Zugang.Benenne(open, $"{T("Ansehen")}: {hit.Source}, {hit.Edition}");
                    open.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri(page));
                    row.Children.Insert(0, open);
                }
                _hits.Children.Add(row);
            }
        }
    }

    private void UpdateButtons()
    {
        var count = _books.Count(b => b.IsChanged);
        (_look.IsEnabled, _every.IsEnabled, _stop.IsVisible) = (_work == null && Chosen != null, _work == null && _books.Any(b => b.Found == null && b.Name.Trim() == ""), _work != null);
        _save.IsEnabled = count > 0 && _work == null && _model.CanChange && _model.Collection is { Offline: false };
    }

    private async Task LookAsync(List<Book> books)
    {
        if (books.Count == 0 || _work != null) return;
        using var work = _work = new CancellationTokenSource();
        UpdateButtons();
        var (done, hits, silent) = (0, 0, 0);
        try
        {
            foreach (var book in books)
            {
                _status.Text = books.Count == 1 ? T("Suche im Internet, das dauert ein paar Sekunden …") : $"{done + 1}/{books.Count}: {book.Title}";
                var (found, problem) = await _model.LookUpNarratorAsync(book.Album, work.Token);
                // Inzwischen kann die Liste neu gelesen worden sein.
                var now = _books.FirstOrDefault(b => b.Discs[0].RecordPath == book.Discs[0].RecordPath) ?? book;
                var names = found.Select(h => Spellings.Key(h.Name)).Distinct().Count();
                // Ohne Antwort bleibt das Hörbuch für den nächsten Versuch offen.
                (now.Found, now.Problem, now.State) = (found.Count == 0 && problem != "" && books.Count > 1 ? null : found, problem, names > 0 ? T($"Vorschläge: {names}") : problem != "" ? "" : T("Nichts Passendes gefunden."));
                if (now == _shown) ShowHits();
                done++;
                if (names > 0) hits++;
                silent = found.Count == 0 && problem != "" ? silent + 1 : 0;
                if (silent == 3) { _status.Text = problem; return; }
            }
            _status.Text = books.Count == 1 ? "" : $"{T("Hörbücher")}: {done}. {T($"Vorschläge: {hits}")}";
        }
        catch (OperationCanceledException) { _status.Text = ""; }
        finally { _work = null; UpdateButtons(); }
    }

    private async Task SaveAsync()
    {
        var changes = _books.Where(b => b.IsChanged).SelectMany(b => b.Discs.Where(d => (d.Album.Narrator ?? "") != b.Name.Trim()).Select(d => new MainModel.AlbumChange(d, new TagEdit { Narrator = b.Name.Trim() }.Apply(d.Album, new Dictionary<int, (string, string)>())))).ToList();
        if (changes.Count == 0 || !_model.CanChange) return;
        // Steht der Sprecher im Namensmuster, sollen auch Dateien und Ordner stimmen. Die Vorschau zeigt es.
        var s = _model.Settings.ForCollection();
        var rename = new[] { s.FolderPattern, s.FilePattern, s.CompilationFilePattern }.Concat(s.AreaList.SelectMany(a => new[] { a.FolderPattern, a.FilePattern })).Any(p => p?.Contains("{sprecher", StringComparison.OrdinalIgnoreCase) == true);
        await new EditWindow(_model, changes, rename).ShowDialog(this);
        Load(Chosen?.Discs[0]);
    }
}
