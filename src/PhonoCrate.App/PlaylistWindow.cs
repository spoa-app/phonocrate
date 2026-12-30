using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Wiedergabelisten zusammenstellen, von Hand oder nach Regeln. Jede Änderung wird gleich gespeichert.</summary>
public sealed class PlaylistWindow : Window
{
    private readonly MainModel _model;
    private readonly ListBox _lists = new();
    private readonly Button _new = new() { Content = T("Neue Liste") };
    private readonly Button _delete = new() { Content = T("Löschen") };
    private readonly TextBox _name = new() { MaxLength = 80 };
    private readonly CheckBox _byRule = new() { Content = T("Nach Regeln füllen") };
    private readonly TextBox _text = new();
    private readonly AutoCompleteBox _genre = new() { FilterMode = AutoCompleteFilterMode.Contains, MinimumPrefixLength = 0 };
    private readonly TextBox _from = new() { MaxLength = 4, Width = 64, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBox _to = new() { MaxLength = 4, Width = 64, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Grid _rule;
    private readonly ListBox _tracks = new() { SelectionMode = SelectionMode.Multiple };
    private readonly Button _up = new() { Content = T("Nach oben") };
    private readonly Button _down = new() { Content = T("Nach unten") };
    private readonly Button _remove = new() { Content = T("Entfernen") };
    private readonly Button _play = new() { Content = T("Abspielen"), Classes = { "accent" } };
    private readonly Button _queue = new() { Content = T("Zur Warteschlange") };
    private readonly Button _outside = new() { Content = T("In anderem Player öffnen") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly DockPanel _right;
    private HashSet<string> _known = [];
    /// <summary>Beim Anzeigen ändern sich Felder, ohne dass jemand etwas eingegeben hat.</summary>
    private bool _filling;

    private static PlaylistWindow? _open;

    public static void Open(MainModel model, Window owner, string file = "")
    {
        if (_open != null) _open.Activate();
        else
        {
            _open = new PlaylistWindow(model);
            _open.Closed += (_, _) => _open = null;
            _open.Show(owner);
        }
        _ = _open.LoadAsync(file);
    }

    private PlaylistWindow(MainModel model)
    {
        _model = model;
        Title = T("Wiedergabelisten");
        Width = 860;
        Height = 560;
        MinWidth = 680;
        MinHeight = 440;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _lists.ItemTemplate = new FuncDataTemplate<Playlist>((p, _) => p == null ? null : new StackPanel
        {
            Children = { new TextBlock { Text = p.Name, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = Facts(p), Classes = { "hint" }, TextTrimming = TextTrimming.CharacterEllipsis } },
        });
        _tracks.ItemTemplate = new FuncDataTemplate<PlaylistEntry>((e, _) =>
        {
            if (e == null) return null;
            var missing = !_known.Contains(PathOf(e));
            return new TextBlock { Text = $"{e.Name}  {ListExport.Time(TimeSpan.FromSeconds(e.Seconds))}{(missing ? $"  ({T("Datei fehlt")})" : "")}", TextTrimming = TextTrimming.CharacterEllipsis };
        });
        CopyText.Enable(_lists, o => o is Playlist p ? $"{p.Name}, {Facts(p)}" : "");
        CopyText.Enable(_tracks, o => o is PlaylistEntry e ? e.Name + (_known.Contains(PathOf(e)) ? "" : $" ({T("Datei fehlt")})") : "");
        _lists.SelectionChanged += (_, _) => { if (!_filling) ShowList(); };
        _tracks.SelectionChanged += (_, _) => UpdateButtons();
        _tracks.KeyDown += async (_, e) => { if (e.Key == Key.Delete && _remove.IsEnabled) { e.Handled = true; await RemoveAsync(); } };
        _new.Click += async (_, _) => await CreateAsync();
        _delete.Click += async (_, _) => await DeleteAsync();
        _up.Click += async (_, _) => await MoveAsync(-1);
        _down.Click += async (_, _) => await MoveAsync(1);
        _remove.Click += async (_, _) => await RemoveAsync();
        _play.Click += (_, _) => Play(_tracks.SelectedItem as PlaylistEntry);
        _tracks.DoubleTapped += (_, _) => Play(_tracks.SelectedItem as PlaylistEntry);
        _queue.Click += (_, _) => { if (Current is { } p) _model.Enqueue([.. (Chosen() is { Count: > 0 } some ? some : p.Entries).Select(e => _model.PlayItem(e))]); };
        _outside.Click += (_, _) => { if (Current is { File: not "" } p) _model.OpenFile(p.File); };
        Dragging.Enable(_tracks, () => new([.. Chosen().Select(e => _model.PlayItem(e))], false));
        _name.LostFocus += async (_, _) => await RenameAsync();
        _name.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await RenameAsync(); };
        _byRule.IsCheckedChanged += async (_, _) => { if (!_filling) await SwitchAsync(); };
        foreach (var box in new[] { _text, _from, _to })
        {
            box.LostFocus += async (_, _) => await ApplyRuleAsync();
            box.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ApplyRuleAsync(); };
        }
        _genre.LostFocus += async (_, _) => await ApplyRuleAsync();
        _genre.KeyDown += async (_, e) => { if (e.Key == Key.Enter) await ApplyRuleAsync(); };
        // Ein Klick ins leere Feld zeigt die vorhandenen Genres.
        _genre.GotFocus += (_, _) => { if (string.IsNullOrEmpty(_genre.Text)) _genre.IsDropDownOpen = true; };

        static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };
        static T At<T>(T control, int row, int column) where T : Control { Grid.SetRow(control, row); Grid.SetColumn(control, column); return control; }
        var years = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _from, Label(T("bis")), _to } };
        _rule = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), ColumnSpacing = 8, RowSpacing = 8, Margin = new Thickness(0, 8, 0, 0),
            Children = { At(Label(T("Genre")), 0, 0), At(_genre, 0, 1), At(Label(T("Jahr von")), 1, 0), At(years, 1, 1), At(Label(T("Suche")), 2, 0), At(_text, 2, 1) },
        };
        ToolTip.SetTip(_text, T("Wortteile in Titel, Künstler, Album, Genre oder Jahr. Mehrere Wörter grenzen weiter ein."));
        ToolTip.SetTip(_byRule, T("Die Liste enthält alle passenden Titel und nimmt neue von selbst auf."));
        Zugang.Benenne(_lists, T("Wiedergabelisten"));
        Zugang.Benenne(_tracks, T("Titel der Liste"));
        Zugang.Benenne(_name, T("Name der Liste"));
        Zugang.Benenne(_genre, T("Genre"));
        // Die Sprachausgabe steht im inneren Feld.
        _genre.TemplateApplied += (_, e) => { if (e.NameScope.Find<TextBox>("PART_TextBox") is { } inner) Zugang.Benenne(inner, T("Genre")); };
        Zugang.Benenne(_from, T("Jahr von"));
        Zugang.Benenne(_to, T("Jahr bis"));
        Zugang.Benenne(_text, T("Suche"));
        Zugang.Meldung(_status);

        var listButtons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _new, _delete } };
        DockPanel.SetDock(listButtons, Dock.Bottom);
        var left = new DockPanel { Children = { listButtons, _lists } };
        var nameRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 8, Children = { Label(T("Name der Liste")), At(_name, 0, 1) } };
        var head = new StackPanel { Margin = new Thickness(0, 0, 0, 12), Children = { nameRow, _byRule, _rule } };
        _byRule.Margin = new Thickness(0, 8, 0, 0);
        var trackButtons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, Children = { _up, _down, _remove, _outside, _queue, _play } };
        DockPanel.SetDock(head, Dock.Top);
        DockPanel.SetDock(trackButtons, Dock.Bottom);
        _right = new DockPanel { Children = { head, trackButtons, _tracks } };
        Zugang.Reihenfolge(head, _tracks, trackButtons);
        Grid.SetColumn(_right, 1);
        _status.Margin = new Thickness(0, 12, 0, 0);
        DockPanel.SetDock(_status, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { _status, new Grid { ColumnDefinitions = new ColumnDefinitions("240,*"), ColumnSpacing = 16, Children = { left, _right } } } };

        _model.PlaylistsChanged += Reload;
        Closed += (_, _) => _model.PlaylistsChanged -= Reload;
        ShowList();
    }

    private Playlist? Current => _lists.SelectedItem as Playlist;
    private string PathOf(PlaylistEntry e) => Path.GetFullPath(Path.Combine(_model.Settings.EffectiveCollectionFolder, e.Path.Replace('/', Path.DirectorySeparatorChar)));
    private static string Facts(Playlist p) => (p.Entries.Count == 1 ? T("1 Titel") : T($"{p.Entries.Count} Titel")) + (p.Rule != null ? $", {T("nach Regeln")}" : "");

    private List<PlaylistEntry> Chosen()
    {
        var chosen = _tracks.SelectedItems?.OfType<PlaylistEntry>().ToHashSet() ?? [];
        return [.. _tracks.Items.OfType<PlaylistEntry>().Where(chosen.Contains)];
    }

    private void Play(PlaylistEntry? from)
    {
        if (Current is not { Entries.Count: > 0 } p) return;
        var items = p.Entries.Select(e => _model.PlayItem(e)).ToList();
        _model.Player.Play(items, from != null && p.Entries.IndexOf(from) is >= 0 and var at ? items[at] : null);
    }

    private void Reload() => _ = LoadAsync();

    /// <summary>Liest die Listen neu und behält die Auswahl.</summary>
    private async Task LoadAsync(string file = "")
    {
        // Was gerade getippt wird, darf das Auffrischen nicht verwerfen.
        if (file == "" && _right.IsKeyboardFocusWithin && Current != null && (_name.IsFocused || _text.IsFocused || _from.IsFocused || _to.IsFocused || _genre.IsKeyboardFocusWithin)) return;
        await RunAsync(async () =>
        {
            var wanted = file != "" ? file : Current?.File ?? "";
            var lists = await _model.WithPlaylistsAsync(s => s.Load());
            if (_model.Collection?.Snapshot() is { } c)
            {
                _known = await Task.Run(() => Playlists.Known(c));
                _genre.ItemsSource = c.Items.Select(i => i.Album.Genre).Where(g => g != "").Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            _filling = true;
            _lists.ItemsSource = lists;
            _lists.SelectedItem = lists.FirstOrDefault(p => p.File.Equals(wanted, StringComparison.OrdinalIgnoreCase)) ?? lists.FirstOrDefault();
            _filling = false;
            ShowList();
        });
    }

    private void ShowList()
    {
        var p = Current;
        _filling = true;
        _right.IsEnabled = _delete.IsEnabled = p != null;
        _name.Text = p?.Name ?? "";
        _byRule.IsChecked = p?.Rule != null;
        _rule.IsVisible = p?.Rule != null;
        (_text.Text, _genre.Text, _from.Text, _to.Text) = (p?.Rule?.Text ?? "", p?.Rule?.Genre ?? "", p?.Rule?.YearFrom?.ToString() ?? "", p?.Rule?.YearTo?.ToString() ?? "");
        _tracks.ItemsSource = p?.Entries.ToList();
        _filling = false;
        if (p == null) _status.Text = T("Noch keine Liste. Leg eine an, oder markier in der Sammlung Alben oder Titel und klick auf „Zur Wiedergabeliste“.");
        else if (p is { Entries.Count: 0, Rule: null }) _status.Text = T("Markier in der Sammlung Alben oder Titel und klick auf „Zur Wiedergabeliste“.");
        else _status.Text = T($"Gesamtlänge {ListExport.Time(TimeSpan.FromSeconds(p.Entries.Sum(e => (long)e.Seconds)))}. Gespeichert: {p.File}");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var byHand = Current is { Rule: null } && _tracks.SelectedItems is { Count: > 0 };
        _up.IsEnabled = _down.IsEnabled = _remove.IsEnabled = byHand;
        _play.IsEnabled = _queue.IsEnabled = _outside.IsEnabled = Current is { Entries.Count: > 0, File: not "" };
    }

    private async Task RunAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = T($"Nicht gespeichert: {e.Message}"); }
    }

    /// <summary>Speichert die gewählte Liste, füllt sie vorher nach ihrer Regel und zeigt sie neu an.</summary>
    private Task SaveAsync(Playlist p, IReadOnlyCollection<PlaylistEntry>? select = null) => RunAsync(async () =>
    {
        var collection = _model.Collection?.Snapshot();
        await _model.WithPlaylistsAsync(s =>
        {
            if (p.Rule != null && collection is { Offline: false }) p.Entries = s.Fill(p.Rule, collection);
            s.Save(p);
            return true;
        });
        await LoadAsync(p.File);
        if (select == null) return;
        foreach (var e in _tracks.Items.OfType<PlaylistEntry>().Where(select.Contains)) _tracks.SelectedItems!.Add(e);
        if (_tracks.SelectedItem is { } first) _tracks.ScrollIntoView(first);
        _tracks.Focus();
    });

    private async Task CreateAsync()
    {
        var names = _lists.Items.OfType<Playlist>().Select(p => p.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        await SaveAsync(new Playlist { Name = FreeName(names) });
        _name.Focus();
        _name.SelectAll();
    }

    internal static string FreeName(HashSet<string> names, string? wanted = null)
    {
        wanted ??= T("Neue Liste");
        var name = wanted;
        for (var n = 2; names.Contains(name); n++) name = $"{wanted} {n}";
        return name;
    }

    private async Task DeleteAsync()
    {
        if (Current is not { } p || !await new AskWindow(T("Liste löschen"), T($"„{p.Name}“ löschen? Die Musik bleibt."), T("Löschen"), T("Behalten")).ShowDialog<bool>(this)) return;
        await RunAsync(async () => { await _model.WithPlaylistsAsync(s => { s.Delete(p); return true; }); await LoadAsync(); });
    }

    private async Task RenameAsync()
    {
        if (_filling || Current is not { } p || (_name.Text ?? "").Trim() is not { Length: > 0 } name || name == p.Name) return;
        p.Name = name;
        await SaveAsync(p);
    }

    private async Task SwitchAsync()
    {
        if (Current is not { } p) return;
        if (_byRule.IsChecked == true)
        {
            // Von Hand Zusammengestelltes ginge verloren.
            if (p.Entries.Count > 0 && !await new AskWindow(T("Nach Regeln füllen"), T("Die Titel dieser Liste werden durch die ersetzt, die zur Regel passen."), T("Ersetzen"), T("Abbrechen")).ShowDialog<bool>(this)) { ShowList(); return; }
            p.Rule = new();
        }
        // Umgekehrt bleiben die gefundenen Titel stehen und lassen sich dann von Hand ordnen.
        else p.Rule = null;
        await SaveAsync(p);
    }

    private async Task ApplyRuleAsync()
    {
        static int? Year(string? text) => text is { Length: 4 } && int.TryParse(text, out var y) ? y : null;
        if (_filling || Current is not { Rule: not null } p) return;
        var rule = new PlaylistRule((_text.Text ?? "").Trim(), (_genre.Text ?? "").Trim(), Year(_from.Text), Year(_to.Text));
        if (rule == p.Rule) return;
        p.Rule = rule;
        await SaveAsync(p);
    }

    /// <summary>Verschiebt die markierten Titel gemeinsam um eine Stelle.</summary>
    private async Task MoveAsync(int by)
    {
        if (Current is not { Rule: null } p) return;
        var chosen = _tracks.SelectedItems!.OfType<PlaylistEntry>().ToHashSet();
        var order = p.Entries.ToList();
        if (by < 0) { for (var i = 1; i < order.Count; i++) if (chosen.Contains(order[i]) && !chosen.Contains(order[i - 1])) (order[i - 1], order[i]) = (order[i], order[i - 1]); }
        else for (var i = order.Count - 2; i >= 0; i--) if (chosen.Contains(order[i]) && !chosen.Contains(order[i + 1])) (order[i + 1], order[i]) = (order[i], order[i + 1]);
        if (order.SequenceEqual(p.Entries)) return;
        p.Entries = order;
        await SaveAsync(p, chosen);
    }

    private async Task RemoveAsync()
    {
        if (Current is not { Rule: null } p) return;
        var chosen = _tracks.SelectedItems!.OfType<PlaylistEntry>().ToHashSet();
        p.Entries = p.Entries.Where(e => !chosen.Contains(e)).ToList();
        await SaveAsync(p);
    }
}
