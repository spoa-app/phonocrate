using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Verschiedene Schreibweisen mit ihren Covern, ein Klick legt eine fest. Daneben alles, was schon festgelegt ist.</summary>
public sealed class SpellingWindow : Window
{
    private const int Page = 30;
    private readonly MainModel _model;
    private readonly Covers _covers;
    /// <summary>Dieser Vorschlag steht zuerst.</summary>
    private string? _first;
    private readonly StackPanel _list = new() { Spacing = 12, Margin = new Thickness(0, 0, 16, 0) };
    private readonly StackPanel _fixed = new() { Spacing = 12, Margin = new Thickness(0, 0, 16, 0) };
    private readonly Button _more = new() { Content = T("Weitere anzeigen"), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ComboBox _kind = new() { ItemsSource = new[] { T("Alle"), T("Künstler"), T("Alben"), T("Titel") }, SelectedIndex = 0 };
    private readonly CheckBox _rename = new() { Content = T("Dateien und Ordner nach dem Muster umbenennen") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly SelectableTextBlock _empty = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TabItem _openTab = new() { FontSize = 18 }, _fixedTab = new() { FontSize = 18 };
    private readonly CancellationTokenSource _closed = new();
    private List<SpellingProposal> _open = [];
    /// <summary>Karten bleiben stehen, solange sich ihr Vorschlag nicht ändert. Sonst verlöre eine halb getippte Schreibweise ihren Text.</summary>
    private readonly Dictionary<string, (SpellingProposal Proposal, Control Card)> _cards = [];
    /// <summary>Was andere schreiben, je Vorschlag.</summary>
    private readonly Dictionary<string, List<(string Source, string Name)>> _found = [];
    private int _shown = Page;
    private static SpellingWindow? _window;

    /// <param name="first">Kennung des Vorschlags, der zuerst stehen soll.</param>
    public static void Open(MainModel model, Window owner, string? first = null)
    {
        if (_window != null)
        {
            (_window._first, _window._kind.SelectedIndex, _window._openTab.IsSelected) = (first, 0, true);
            _window.Load();
            _window.Activate();
            return;
        }
        _window = new SpellingWindow(model, first);
        _window.Closed += (_, _) => _window = null;
        _window.Show(owner);
    }

    private SpellingWindow(MainModel model, string? first = null)
    {
        (_model, _first) = (model, first);
        _covers = new(() => _model.Settings);
        Title = T("Schreibweisen");
        MinWidth = 560;
        MinHeight = 420;
        Look.Size(this, 860, 760);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _more.Click += (_, _) => { _shown += Page; Load(); };
        _kind.SelectionChanged += (_, _) => { _shown = Page; Load(); };
        _rename.IsChecked = _model.Settings.SpellingRename;
        _rename.IsCheckedChanged += (_, _) => { if (_model.Change(s => s.SpellingRename = _rename.IsChecked == true) is { Length: > 0 } problem) _status.Text = problem; };
        Zugang.Benenne(_kind, T("Anzeigen"));
        Zugang.Meldung(_status);

        var hint = new SelectableTextBlock
        {
            Classes = { "hint" }, TextWrapping = TextWrapping.Wrap,
            Text = T("Ein Klick legt eine Schreibweise fest. Das Programm gleicht danach alle Alben im Hintergrund an, und sie gilt auch für neue Alben. Im Zweifel gilt, was auf dem Cover steht: Ein Klick auf das Bild zeigt es groß."),
        };
        Grid.SetColumn(_kind, 1);
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16, Margin = new Thickness(0, 12), Children = { hint, _kind } };
        DockPanel.SetDock(head, Dock.Top);
        _openTab.Content = new DockPanel { Children = { head, new ScrollViewer { Content = new StackPanel { Spacing = 12, Children = { _empty, _list, _more } } } } };
        _fixedTab.Content = new ScrollViewer { Margin = new Thickness(0, 12, 0, 0), Content = _fixed };
        var tabs = new TabControl { Items = { _openTab, _fixedTab }, Padding = new Thickness(0) };
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _status, _rename } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, tabs } };
        Zugang.Reihenfolge(tabs, bottom);
        _model.SpellingsChanged += Load;
        Closed += (_, _) => { _model.SpellingsChanged -= Load; _closed.Cancel(); };
        Load();
    }

    private void Load()
    {
        var all = _model.OpenSpellings ?? [];
        _open = [.. all.Where(p => _kind.SelectedIndex <= 0 || (int)p.Kind == _kind.SelectedIndex - 1).OrderBy(p => p.Id != _first)];
        var cards = _open.Take(_shown).Select(Card).ToList();
        if (!cards.SequenceEqual(_list.Children))
        {
            // Steht die Tastatur auf einer Karte, die gerade entschieden wurde, geht es bei der nächsten weiter.
            var at = _list.Children.ToList().FindIndex(c => c.IsKeyboardFocusWithin);
            foreach (var gone in _list.Children.Except(cards).ToList()) _list.Children.Remove(gone);
            for (var n = 0; n < cards.Count; n++)
                if (n >= _list.Children.Count) _list.Children.Add(cards[n]);
                else if (_list.Children[n] != cards[n]) { _list.Children.Remove(cards[n]); _list.Children.Insert(n, cards[n]); }
            if (at >= 0 && !_list.IsKeyboardFocusWithin && cards.Count > 0) FirstButton(cards[Math.Min(at, cards.Count - 1)])?.Focus(Avalonia.Input.NavigationMethod.Tab);
        }
        foreach (var gone in _cards.Keys.Except(all.Select(p => p.Id)).ToList()) _cards.Remove(gone);
        _more.IsVisible = _shown < _open.Count;
        _empty.IsVisible = _open.Count == 0;
        _empty.Text = _model.OpenSpellings == null ? T("Die Sammlung wird durchsucht …") : T("Alles ist einheitlich geschrieben oder entschieden.");
        var rules = _model.OpenSpellings == null ? [] : _model.Book.Rules;
        (_openTab.Header, _fixedTab.Header) = (T($"Vorschläge: {all.Count}"), T($"Festgelegt: {rules.Count}"));
        ShowRules(rules);
    }

    private static Button? FirstButton(Control card) => Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(card).OfType<Button>().FirstOrDefault(b => b.Classes.Contains("name"));

    private static Border Frame(Control child) => new()
    {
        BorderBrush = new SolidColorBrush(Color.Parse("#7F7F7F")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 8), Child = child,
    };

    private static string Heading(SpellingKind kind, string artist) => kind switch { SpellingKind.Album => T($"Album von {artist}"), SpellingKind.Track => T($"Titel von {artist}"), _ => T("Künstler") };

    // ---- Vorschläge ----

    private Control Card(SpellingProposal p)
    {
        if (_cards.TryGetValue(p.Id, out var known) && Same(known.Proposal, p)) return known.Card;
        var card = Frame(View(p));
        _cards[p.Id] = (p, card);
        return card;

        static bool Same(SpellingProposal a, SpellingProposal b) => a.Names.Count == b.Names.Count && a.Names.Zip(b.Names).All(n => (n.First.Name, n.First.Albums, n.First.Tracks) == (n.Second.Name, n.Second.Albums, n.Second.Tracks) && n.First.Items[0].RecordPath == n.Second.Items[0].RecordPath);
    }

    private StackPanel View(SpellingProposal p)
    {
        var rows = new StackPanel { Spacing = 8 };
        var own = new TextBox { MinWidth = 260 };
        var name = p.Names[0].Name;
        void ShowNames()
        {
            rows.Children.Clear();
            var found = _found.GetValueOrDefault(p.Id) ?? [];
            if (p.Wanted is { } wanted && p.Names.All(n => n.Name != wanted)) rows.Children.Add(Row(p, wanted, null, found));
            foreach (var n in p.Names) rows.Children.Add(Row(p, n.Name, n, found));
            // Schreibt es ein Dienst noch einmal anders, steht das zusätzlich zur Wahl.
            foreach (var other in found.Select(f => f.Name).Distinct().Where(f => f != p.Wanted && p.Names.All(n => n.Name != f))) rows.Children.Add(Row(p, other, null, found));
        }
        ShowNames();

        Zugang.Benenne(own, $"{name}: {T("Andere Schreibweise")}");
        own.PlaceholderText = T("Andere Schreibweise");
        var take = new Button { Content = T("Festlegen"), IsEnabled = false };
        Zugang.Benenne(take, $"{name}: {T("Festlegen")}");
        own.TextChanged += (_, _) => take.IsEnabled = !string.IsNullOrWhiteSpace(own.Text);
        own.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter && take.IsEnabled) { e.Handled = true; Decide(p, own.Text!.Trim()); } };
        take.Click += (_, _) => Decide(p, own.Text!.Trim());
        var leave = new Button { Content = T("So lassen") };
        Zugang.Benenne(leave, $"{name}: {T("So lassen")}");
        leave.Click += (_, _) => Decide(p, null);
        var look = new Button { Content = T("Im Internet nachsehen") };
        Zugang.Benenne(look, $"{name}: {T("Im Internet nachsehen")}");
        ToolTip.SetTip(look, T("Fragt MusicBrainz und Wikidata. Übertragen werden nur Künstler und Name."));
        var answer = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, IsVisible = false };
        Zugang.Meldung(answer);
        look.Click += async (_, _) =>
        {
            look.IsEnabled = false;
            (answer.Text, answer.IsVisible) = (T("Suche im Internet, das dauert ein paar Sekunden …"), true);
            try
            {
                var (found, problem) = await _model.LookUpSpellingAsync(p, _closed.Token);
                _found[p.Id] = found;
                ShowNames();
                answer.Text = string.Join(" ", new[] { found.Count == 0 && problem == "" ? T("Nichts Passendes gefunden.") : string.Join(", ", found.Select(f => $"{f.Source}: {f.Name}")), problem }.Where(t => t != ""));
            }
            catch (OperationCanceledException) { }
            finally { look.IsEnabled = true; }
        };
        return new StackPanel
        {
            Spacing = 8,
            Children = { new TextBlock { Text = Heading(p.Kind, p.Artist), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, rows, new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { own, take, leave, look } }, answer },
        };
    }

    /// <summary>Cover, Schreibweise zum Anklicken und wo sie vorkommt.</summary>
    private Grid Row(SpellingProposal p, string name, SpellingName? here, List<(string Source, string Name)> found)
    {
        var sources = found.Where(f => f.Name == name).Select(f => f.Source).ToList();
        var count = here == null ? "" : here.Albums == 0 ? here.Tracks == 1 ? T("1 Titel") : T($"{here.Tracks} Titel") : here.Albums == 1 ? T("1 Album") : T($"{here.Albums} Alben");
        var facts = string.Join(", ", new[] { count, name == p.Wanted ? T("so in den Einstellungen") : "", sources.Count > 0 ? T($"so bei {string.Join(", ", sources)}") : "" }.Where(t => t != ""));
        var choose = new Button { Classes = { "name" }, Content = new TextBlock { Text = name, TextWrapping = TextWrapping.Wrap }, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        Zugang.Benenne(choose, $"{T("Festlegen")}: {name}{(facts != "" ? $", {facts}" : "")}");
        choose.Click += (_, _) => Decide(p, name);
        var where = new SelectableTextBlock { Text = facts, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(choose, 1);
        Grid.SetColumn(where, 2);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("64,Auto,*"), ColumnSpacing = 12, Children = { choose, where } };
        if (here == null) return row;
        var item = here.Items.FirstOrDefault(i => i.HasCover == true) ?? here.Items[0];
        var box = new CoverBox(_covers, Covers.Small) { Edge = 64 };
        box.Show(item);
        var picture = new Button { Content = box, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), IsEnabled = item.HasCover != false };
        Zugang.Benenne(picture, $"{T("Cover groß anzeigen")}: {name}");
        ToolTip.SetTip(picture, $"{item.Album.Artist} – {item.Album.Title}");
        picture.Click += (_, _) => { var settings = _model.Settings; _ = new PictureWindow($"{item.Album.Artist} {item.Album.Title}", () => CoverFiles.Load(item, settings)).ShowDialog(this); };
        row.Children.Insert(0, picture);
        return row;
    }

    private async void Decide(SpellingProposal p, string? name) => _status.Text = await _model.DecideSpellingAsync(p, name);

    // ---- Festgelegtes ----

    private readonly Dictionary<string, (string State, Control Card)> _rules = [];

    private void ShowRules(List<SpellingRule> rules)
    {
        var cards = new List<Control>();
        foreach (var r in rules.OrderBy(r => r.Kind).ThenBy(r => r.Name ?? r.Variants.FirstOrDefault() ?? "", StringComparer.CurrentCultureIgnoreCase))
        {
            var changed = _model.Book.Changed(r);
            var state = $"{r.Name}\n{r.Artist}\n{string.Join('\n', r.Variants)}\n{changed}";
            if (!_rules.TryGetValue(r.Id, out var known) || known.State != state) _rules[r.Id] = known = (state, Frame(RuleView(r, changed)));
            cards.Add(known.Card);
        }
        if (cards.Count == 0) cards.Add(new SelectableTextBlock { Text = T("Noch ist nichts festgelegt."), TextWrapping = TextWrapping.Wrap });
        if (cards.SequenceEqual(_fixed.Children)) return;
        _fixed.Children.Clear();
        _fixed.Children.AddRange(cards);
    }

    private StackPanel RuleView(SpellingRule r, int changed)
    {
        var view = new StackPanel { Spacing = 8, Children = { new TextBlock { Text = Heading(r.Kind, r.Artist), FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap } } };
        var label = r.Name ?? r.Variants.FirstOrDefault() ?? "";
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        if (r.Name != null)
        {
            var name = new TextBox { Text = r.Name, MinWidth = 260 };
            Zugang.Benenne(name, $"{T("Schreibweisen")}: {label}");
            var change = new Button { Content = T("Ändern"), IsEnabled = false };
            Zugang.Benenne(change, $"{label}: {T("Ändern")}");
            name.TextChanged += (_, _) => change.IsEnabled = !string.IsNullOrWhiteSpace(name.Text) && name.Text.Trim() != r.Name;
            change.Click += async (_, _) => { var text = name.Text!.Trim(); _status.Text = await _model.ChangeBookAsync(b => b.Change(r, text)); };
            buttons.Children.AddRange([name, change]);
        }
        var others = r.Variants.Where(v => v != r.Name).ToList();
        if (others.Count > 0) view.Children.Add(new SelectableTextBlock { Text = r.Name == null ? T($"Bleibt verschieden: {string.Join(", ", others)}") : T($"Statt: {string.Join(", ", others)}"), TextWrapping = TextWrapping.Wrap });
        if (changed > 0) view.Children.Add(new SelectableTextBlock { Text = T($"Geänderte Alben: {changed}"), TextWrapping = TextWrapping.Wrap });
        var delete = new Button { Content = T("Löschen") };
        Zugang.Benenne(delete, $"{label}: {T("Löschen")}");
        delete.Click += async (_, _) => _status.Text = await _model.ChangeBookAsync(b => b.Remove(r, false));
        buttons.Children.Add(delete);
        if (changed > 0)
        {
            var undo = new Button { Content = T("Löschen und Änderungen zurücknehmen") };
            Zugang.Benenne(undo, $"{label}: {T("Löschen und Änderungen zurücknehmen")}");
            undo.Click += async (_, _) => _status.Text = await _model.ChangeBookAsync(b => b.Remove(r, true));
            buttons.Children.Add(undo);
        }
        view.Children.Add(buttons);
        return view;
    }
}
