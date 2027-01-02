using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Stellt mehrfach Gespeichertes nebeneinander. Ausgewählt ist nichts, und vor dem Aufräumen fragt das Programm noch einmal.</summary>
public sealed class DuplicateWindow : Window, IWorking
{
    public bool Working => _work != null;
    private const int Page = 30;
    private readonly MainModel _model;
    /// <summary>Nur die Fassungen dieses Albums, null zeigt alle.</summary>
    private string? _only;
    private readonly Button _everything = new() { Content = T("Alle Doppelten zeigen") };
    private readonly Button _advise = new() { Content = T("Alle Empfehlungen übernehmen") };
    private readonly Border _network;
    private readonly Grid _place;
    private readonly CheckBox _songs = new() { Content = T("Auch Lieder zeigen, die auf mehreren Alben liegen, etwa auf einem Best-of") };
    private readonly StackPanel _list = new() { Spacing = 16, Margin = new Thickness(0, 0, 16, 0) };
    private readonly Button _more = new() { Content = T("Weitere anzeigen"), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ScrollViewer _scroll;
    private readonly TextBox _target = new() { PlaceholderText = T("Zum Beispiel D:\\Aussortiert") };
    private readonly Button _browse = new() { Content = T("Ordner wählen") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _bar = new() { Maximum = 1, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _cancel = new() { Content = T("Abbrechen"), IsVisible = false };
    private readonly Button _run = new() { Content = T("Aufräumen"), Classes = { "accent" } };
    private List<DuplicateGroup> _groups = [];
    /// <summary>Bringt die Auswahl einer gezeigten Fassung auf den Stand der Daten.</summary>
    private readonly Dictionary<DuplicateCopy, Action> _refresh = [];
    private int _shown, _round;
    private CancellationTokenSource? _work;
    private static DuplicateWindow? _open;

    /// <param name="only">Zeigt nur die Fassungen dieses Albums.</param>
    public static void Open(MainModel model, Window owner, CollectionItem? only = null)
    {
        if (_open != null)
        {
            _open._only = only?.RecordPath;
            _open.Reload();
            _open.Activate();
            return;
        }
        _open = new DuplicateWindow(model) { _only = only?.RecordPath };
        _open.Closed += (_, _) => _open = null;
        _open.Show(owner);
    }

    private DuplicateWindow(MainModel model)
    {
        _model = model;
        Title = T("Doppelte vergleichen");
        Width = 900;
        Height = 660;
        MinWidth = 700;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _songs.IsChecked = model.Settings.DuplicateSongs;
        _target.Text = model.Settings.DuplicateFolder;
        _songs.IsCheckedChanged += (_, _) => _model.CountDuplicateSongs(_songs.IsChecked == true);
        _more.Click += (_, _) => ShowMore();
        _browse.Click += async (_, _) => await BrowseAsync();
        _target.TextChanged += (_, _) => UpdateButtons();
        _run.Click += async (_, _) => await RunAsync();
        _cancel.Click += (_, _) => _work?.Cancel();
        _everything.Click += (_, _) => { _only = null; Reload(); };
        // Lieder bleiben außen vor: Sonst fehlten Alben einzelne Titel, ohne dass es jemand so entschieden hat.
        _advise.Click += (_, _) => { foreach (var g in _groups.Where(g => !g.IsSong && g.Copies.All(c => c.Action == DuplicateAction.Keep))) Follow(g); };
        _network = new Border
        {
            Padding = new Thickness(12), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray, IsVisible = false,
            Child = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Text = T("Auf Netzlaufwerken hat Windows keinen Papierkorb. Gelöschtes ist danach möglicherweise endgültig weg. Ein Papierkorb am Netzlaufwerk selbst, etwa im NAS, kann es auffangen, darauf verlassen kann sich das Programm aber nicht.") },
        };

        var intro = new SelectableTextBlock { Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, Text = T("Wähl bei jeder Fassung, was mit ihr geschieht, und klick dann unten auf „Aufräumen“. Vorher fragt das Programm noch einmal. Eine Fassung bleibt immer in der Sammlung.") };
        var top = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 0, 12), Children = { intro, _network, new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _everything, _advise } }, _songs } };
        _scroll = new ScrollViewer { Content = new StackPanel { Spacing = 16, Children = { _list, _more } } };
        var label = new TextBlock { Text = T("Verschieben nach"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_target, 1);
        Grid.SetColumn(_browse, 2);
        _place = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8, Children = { label, _target, _browse } };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Bottom, Children = { _cancel, _run } };
        Grid.SetColumn(buttons, 1);
        var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Spacing = 8, Children = { _place, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { _status, buttons } }, _bar } };
        Zugang.Benenne(_target, T("Verschieben nach"));
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Meldung(_status);
        Zugang.Reihenfolge(top, _scroll, bottom);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { top, bottom, _scroll } };

        _model.CollectionChanged += Reload;
        _model.PropertyChanged += OnModelChanged;
        Closed += (_, _) => { _model.CollectionChanged -= Reload; _model.PropertyChanged -= OnModelChanged; _work?.Cancel(); };
        Opened += (_, _) => Reload();
        UpdateButtons();
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainModel.CanChange) && _work == null && Duplicates.Chosen(_groups).Count > 0) UpdateButtons();
    }

    private void Reload() { if (_work == null) _ = LoadAsync(); }

    /// <summary>Sucht neu und behält, was schon ausgewählt war.</summary>
    private async Task LoadAsync(string result = "")
    {
        var round = ++_round;
        if (_model.Collection is not { } collection) { _status.Text = T("Die Sammlung wird durchsucht …"); return; }
        if (result == "") _status.Text = T("Die Sammlung wird durchsucht …");
        var (frozen, songs) = (collection.Snapshot(), _songs.IsChecked == true);
        List<DuplicateGroup> found;
        try { found = frozen.Offline ? [] : await Task.Run(() => Duplicates.Find(frozen, songs)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (round == _round) _status.Text = e.Message; return; }
        if (round != _round) return;
        var chosen = _groups.SelectMany(g => g.Copies).Where(c => c.Action != DuplicateAction.Keep).ToDictionary(c => (c.Item.RecordPath, c.Track), c => c.Action);
        foreach (var c in found.SelectMany(g => g.Copies))
            if (chosen.TryGetValue((c.Item.RecordPath, c.Track), out var action)) c.Action = action;
        if (_only != null)
        {
            var mine = found.Where(g => g.Copies.Any(c => c.Item.RecordPath.Equals(_only, StringComparison.OrdinalIgnoreCase))).ToList();
            // Ist hier schon aufgeräumt, geht es mit den übrigen Funden weiter.
            if (mine.Count > 0 || result != "") found = mine; else _only = null;
        }
        (_groups, _shown) = (found, 0);
        _list.Children.Clear();
        _refresh.Clear();
        ShowMore();
        UpdateButtons(result != "" ? result : frozen.Offline ? T($"Der Ordner der Sammlung ist nicht erreichbar: {_model.Settings.EffectiveCollectionFolder}. Es gilt der letzte bekannte Stand.") : "");
    }

    private void ShowMore()
    {
        foreach (var g in _groups.Skip(_shown).Take(Page)) _list.Children.Add(View(g));
        _shown = Math.Min(_groups.Count, _shown + Page);
        _more.IsVisible = _shown < _groups.Count;
    }

    /// <summary>Behält die empfohlene Fassung. Die übrigen kommen in den Papierkorb. Wo es keinen gibt, ziehen sie um, endgültig löscht nur, wer es selbst auswählt.</summary>
    private void Follow(DuplicateGroup g)
    {
        if (!g.Copies.Any(c => c.Recommended)) return;
        foreach (var c in g.Copies)
        {
            c.Action = c.Recommended ? DuplicateAction.Keep : !c.OnNetwork && SourceCleanup.HasRecycleBin(c.Item.Folder) ? DuplicateAction.Delete : DuplicateAction.Move;
            if (_refresh.TryGetValue(c, out var refresh)) refresh();
        }
        UpdateButtons();
    }

    private StackPanel View(DuplicateGroup g)
    {
        // Zwei Spalten, damit sich die Fassungen auf einen Blick vergleichen lassen.
        var cards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 8, RowSpacing = 8, RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", (g.Copies.Count + 1) / 2))) };
        for (var i = 0; i < g.Copies.Count; i++)
        {
            var card = Card(g, g.Copies[i]);
            Grid.SetRow(card, i / 2);
            Grid.SetColumn(card, i % 2);
            cards.Children.Add(card);
        }
        var advice = new WrapPanel { ItemSpacing = 12, LineSpacing = 4, Children = { new SelectableTextBlock { Text = g.Advice, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center } } };
        if (g.Copies.Any(c => c.Recommended))
        {
            var follow = new Button { Content = T("Empfehlung übernehmen") };
            Zugang.Benenne(follow, $"{T("Empfehlung übernehmen")}: {g.Name}");
            follow.Click += (_, _) => Follow(g);
            advice.Children.Add(follow);
        }
        var tracks = new StackPanel { Spacing = 6, IsVisible = false };
        if (!g.IsSong)
        {
            var compare = new Button { Content = T("Titel vergleichen") };
            Zugang.Benenne(compare, $"{T("Titel vergleichen")}: {g.Name}");
            compare.Click += async (_, _) => { compare.IsVisible = false; await ShowTracksAsync(g, tracks); };
            advice.Children.Add(compare);
            // Geht es nur um dieses eine Album, stehen seine Titel gleich da.
            if (_only != null) { compare.IsVisible = false; _ = ShowTracksAsync(g, tracks); }
        }
        return new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new SelectableTextBlock { Text = g.Name, FontWeight = FontWeight.SemiBold, FontSize = 15, TextWrapping = TextWrapping.Wrap },
                advice, cards, tracks,
            },
        };
    }

    /// <summary>Liest die Dateien der Fassungen und stellt ihre Titel nebeneinander.</summary>
    private static async Task ShowTracksAsync(DuplicateGroup g, StackPanel panel)
    {
        var status = new SelectableTextBlock { Text = T("Die Titel werden gelesen …"), TextWrapping = TextWrapping.Wrap };
        Zugang.Meldung(status);
        panel.Children.Add(status);
        panel.IsVisible = true;
        List<TrackRowCompare> rows;
        try { rows = await Task.Run(() => TrackCompare.Rows([.. g.Copies.Select(c => TrackCompare.Read(c.Item))])); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { status.Text = e.Message; return; }
        var different = rows.Count(r => r.Differs);
        status.Text = different == 0 ? T("Alle Titel stimmen in Name und Länge überein.") : T($"Titel mit Unterschieden: {different} von {rows.Count}. Sie sind fett gedruckt.");
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(string.Join(',', Enumerable.Repeat("*", g.Copies.Count))), ColumnSpacing = 12, RowSpacing = 4,
            RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", rows.Count + 1))),
        };
        void Cell(int row, int column, string text, bool strong, bool best = false)
        {
            var cell = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal };
            var box = new Border { Child = cell, Padding = new Thickness(6, 2), CornerRadius = new CornerRadius(4) };
            if (best) Look.Good(box);
            Grid.SetRow(box, row);
            Grid.SetColumn(box, column);
            grid.Children.Add(box);
        }
        for (var c = 0; c < g.Copies.Count; c++) Cell(0, c, $"{T("Ordner")}: {Path.GetFileName(g.Copies[c].Item.Folder)}" + (rows.Count(r => r.Best?.Copy == c) is > 0 and var wins ? $"\n✓ {T($"beste Fassung bei {wins} von {rows.Count} Titeln")}" : ""), true);
        for (var n = 0; n < rows.Count; n++)
            for (var c = 0; c < g.Copies.Count; c++) Cell(n + 1, c, Text(rows[n], c), rows[n].Differs, rows[n].Best?.Copy == c);
        panel.Children.Add(grid);

        // Der Unterschied steht auch als Wort da, nicht nur an der Schrift.
        static string Text(TrackRowCompare row, int copy)
        {
            var t = row.Copies[copy];
            if (t == null) return T("Fehlt hier");
            var length = TimeSpan.FromSeconds(Math.Round(t.Seconds));
            var facts = new List<string>();
            if (t.Seconds > 0) facts.Add($"{(int)length.TotalMinutes}:{length.Seconds:00}" + (row.OtherLength ? $" ({T("andere Länge")})" : ""));
            if (t.Quality is { } quality) facts.Add(quality.Facts);
            if (row.OtherTitle) facts.Add(T("anderer Name"));
            if (!t.Listed) facts.Add(T("gehört nicht zum gespeicherten Album"));
            var best = row.Best is { } b && b.Copy == copy ? $"✓ {b.Reason switch { BestReason.Only => T("nur hier vorhanden"), BestReason.Quality => T("beste Qualität"), _ => T("richtig benannt") }}\n" : "";
            return best + $"{(t.Number > 0 ? $"{t.Number}. " : "")}{t.Title}\n{Texts.Isolate(string.Join(", ", facts))}";
        }
    }

    private Border Card(DuplicateGroup g, DuplicateCopy c)
    {
        var folder = Path.GetRelativePath(_model.Settings.EffectiveCollectionFolder, c.Item.Folder);
        var panel = new StackPanel { Spacing = 4 };
        if (c.Recommended) panel.Children.Add(new TextBlock { Text = "✓ " + T("Empfehlung"), FontWeight = FontWeight.SemiBold });
        void Line(string text) => panel.Children.Add(new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        if (g.IsSong) Line($"{T("Album")}: {Duplicates.NameOf(c.Item)}");
        if (c.Quality is { } quality) Line(T($"Qualität: {quality.Description}"));
        if (!g.IsSong) Line(CollectionWindow.Facts(c.Item));
        if (!g.IsSong && c.Item.Incomplete) Line(T("Es fehlen Musikdateien"));
        Line($"{T("Größe")}: {Size(c.Size)}");
        Line($"{T("Ordner")}: {folder}");
        var choices = new WrapPanel { ItemSpacing = 16, Margin = new Thickness(0, 4, 0, 0) };
        foreach (var (name, action) in new[] { (T("Behalten"), DuplicateAction.Keep), (T("Verschieben"), DuplicateAction.Move), (T("Löschen"), DuplicateAction.Delete) })
        {
            var choice = new RadioButton { Content = name, MinWidth = 0, IsChecked = c.Action == action };
            Zugang.Benenne(choice, $"{name}, {T("Ordner")}: {folder}");
            choice.IsCheckedChanged += (_, _) => { if (choice.IsChecked == true && c.Action != action) { c.Action = action; UpdateButtons(); } };
            choices.Children.Add(choice);
        }
        _refresh[c] = () => ((RadioButton)choices.Children[(int)c.Action]).IsChecked = true;
        panel.Children.Add(choices);
        var card = new Border { Padding = new Thickness(12), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(c.Recommended ? 2 : 1), BorderBrush = Brushes.Gray, Child = panel };
        if (c.Recommended) Look.Good(card);
        return card;
    }

    private static string Size(long bytes) => bytes < 1e9 ? T($"{bytes / 1e6:0} MB") : T($"{bytes / 1e9:0.0} GB");

    private void UpdateButtons(string result = "")
    {
        var chosen = Duplicates.Chosen(_groups);
        var (move, delete) = (chosen.Count(c => c.Action == DuplicateAction.Move), chosen.Count(c => c.Action == DuplicateAction.Delete));
        _songs.IsEnabled = _scroll.IsEnabled = _target.IsEnabled = _browse.IsEnabled = _work == null;
        _cancel.IsVisible = _bar.IsVisible = _work != null;
        _run.IsEnabled = _work == null && chosen.Count > 0 && _model.CanChange;
        _everything.IsVisible = _only != null;
        _everything.IsEnabled = _advise.IsEnabled = _work == null;
        _advise.IsVisible = _groups.Count(g => !g.IsSong && g.Copies.Any(c => c.Recommended)) > 1;
        _network.IsVisible = _groups.Any(g => g.Copies.Any(c => c.OnNetwork));
        // Der Ordner zählt erst, wenn etwas umziehen soll.
        _place.IsVisible = move > 0;
        if (_work != null) return;
        _status.Text = result != "" ? result : _groups.Count == 0 ? T("Nichts ist doppelt.")
            : Duplicates.WithoutSurvivor(_groups).FirstOrDefault() is { } none ? $"{none.Name}: {T("Eine Fassung muss bleiben.")}"
            : chosen.Count > 0 && !_model.CanChange ? T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.")
            : chosen.Count > 0 ? T($"Verschieben: {move}, löschen: {delete}, zusammen {Size(chosen.Sum(c => c.Size))}.")
            : T($"Funde: {_groups.Count}. Ausgewählt ist nichts.");
        if (_run.IsEnabled && Duplicates.WithoutSurvivor(_groups).Count > 0) _run.IsEnabled = false;
    }

    private async Task BrowseAsync()
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = T("Ordner wählen") }, _target.Text);
        if (choice.Pfad is { } path) _target.Text = path;
        if (choice.Problem != "") _status.Text = choice.Problem;
    }

    private async Task RunAsync()
    {
        var chosen = Duplicates.Chosen(_groups);
        // Fehlt der Ordner noch, fragt das Programm gleich danach.
        if (chosen.Any(c => c.Action == DuplicateAction.Move) && string.IsNullOrWhiteSpace(_target.Text)) await BrowseAsync();
        var target = (_target.Text ?? "").Trim().Trim('"');
        var (move, delete) = (chosen.Where(c => c.Action == DuplicateAction.Move).ToList(), chosen.Where(c => c.Action == DuplicateAction.Delete).ToList());
        if (move.Count > 0 && Duplicates.CheckTarget(target, _model.Settings) is { Length: > 0 } problem) { _status.Text = problem; _target.Focus(); return; }

        string Names(List<DuplicateCopy> copies) => string.Join('\n', copies.Take(6).Select(c => "    " + (c.Track is { } n ? $"{c.Item.Album.Tracks.FirstOrDefault(t => t.Number == n)?.Title}, " : "") + Path.GetRelativePath(_model.Settings.EffectiveCollectionFolder, c.Item.Folder))) + (copies.Count > 6 ? "\n    …" : "");
        var question = new List<string>();
        if (move.Count > 0) question.Add($"{T("Verschieben nach")} {target}: {move.Count}, {Size(move.Sum(c => c.Size))}" + "\n" + Names(move));
        if (delete.Count > 0) question.Add($"{T("Löschen")}: {delete.Count}, {Size(delete.Sum(c => c.Size))}" + "\n" + Names(delete) + "\n"
                                           + (delete.Any(c => c.OnNetwork) ? T("Auf Netzlaufwerken hat Windows keinen Papierkorb. Gelöschtes ist danach möglicherweise endgültig weg. Ein Papierkorb am Netzlaufwerk selbst, etwa im NAS, kann es auffangen, darauf verlassen kann sich das Programm aber nicht.")
                                               : delete.All(c => SourceCleanup.HasRecycleBin(c.Item.Folder)) ? T("Sie kommen in den Papierkorb, solange er groß genug ist.") : T("Dieses Laufwerk hat keinen Papierkorb. Die Dateien sind danach endgültig weg.")));
        if (chosen.Where(c => c.Track != null && !Importer.IsLoose(c.Item.Album.Title)).Select(c => c.Item).Distinct().Count() is > 0 and var torn) question.Add(T($"Alben, denen danach einzelne Lieder fehlen: {torn}"));
        if (!await new AskWindow(T("Aufräumen") + "?", string.Join("\n\n", question), T("Aufräumen"), T("Abbrechen")).ShowDialog<bool>(this)) return;

        if (!_model.CanChange) { UpdateButtons(); return; }
        _work = new CancellationTokenSource();
        UpdateButtons();
        var progress = new Progress<(string Text, double Fraction)>(p =>
        {
            if (_work == null) return;
            _status.Text = $"{p.Text} …";
            _bar.Value = p.Fraction;
        });
        var text = "";
        try
        {
            var r = await _model.CleanDuplicatesAsync(_groups, target, progress, _work.Token);
            text = T($"Verschoben: {r.Moved}, gelöscht: {r.Deleted}.") + (r.Failed.Count > 0 ? " " + string.Join(" ", r.Failed.Take(5)) + (r.Failed.Count > 5 ? " …" : "") : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { text = e.Message; }
        finally { _work.Dispose(); _work = null; }
        await LoadAsync(text);
    }
}
