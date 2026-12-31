using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zeigt Künstler, die verschieden geschrieben sind. Ausgewählt ist nichts, und vor dem Schreiben kommt eine Vorschau.</summary>
public sealed class SpellingWindow : Window
{
    private const int Page = 30;
    private readonly MainModel _model;
    /// <summary>Dieser Künstler steht zuerst.</summary>
    private string? _first;
    private readonly StackPanel _list = new() { Spacing = 12, Margin = new Thickness(0, 0, 16, 0) };
    private readonly Button _more = new() { Content = T("Weitere anzeigen"), HorizontalAlignment = HorizontalAlignment.Center };
    private readonly CheckBox _rename = new() { Content = T("Dateien und Ordner nach dem Muster umbenennen") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _next = new() { Content = T("Vorschau"), Classes = { "accent" } };
    private List<SpellingGroup> _groups = [];
    /// <summary>Die gewählte Schreibweise je Künstler.</summary>
    private readonly Dictionary<string, string> _chosen = [];
    private int _shown;
    private static SpellingWindow? _open;

    /// <param name="first">Schlüssel des Künstlers, der zuerst stehen soll.</param>
    public static void Open(MainModel model, Window owner, string? first = null)
    {
        if (_open != null)
        {
            _open._first = first;
            _open.Load();
            _open.Activate();
            return;
        }
        _open = new SpellingWindow(model, first);
        _open.Closed += (_, _) => _open = null;
        _open.Show(owner);
    }

    private SpellingWindow(MainModel model, string? first = null)
    {
        (_model, _first) = (model, first);
        Title = T("Schreibweisen angleichen");
        Width = 760;
        Height = 600;
        MinWidth = 560;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _more.Click += (_, _) => ShowMore();
        _next.Click += async (_, _) => await PreviewAsync();
        var hint = new TextBlock
        {
            Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
            Text = T("Diese Namen unterscheiden sich nur in Zeichen, Leerzeichen, Akzenten, Groß- und Kleinschreibung, „The“ oder „und“. Wähl je Künstler die richtige Schreibweise. Danach zeigt eine Vorschau jede Änderung, vorher wird nichts geschrieben."),
        };
        Grid.SetColumn(_next, 1);
        var bottom = new StackPanel
        {
            Spacing = 8, Margin = new Thickness(0, 12, 0, 0),
            Children = { _rename, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { _status, _next } } },
        };
        var scroll = new ScrollViewer { Content = new StackPanel { Spacing = 12, Children = { _list, _more } } };
        Zugang.Meldung(_status);
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { hint, bottom, scroll } };
        Zugang.Reihenfolge(scroll, bottom);
        _model.CollectionChanged += Load;
        Closed += (_, _) => _model.CollectionChanged -= Load;
        Load();
    }

    private void Load()
    {
        _groups = _model.Collection is { } collection ? [.. Spellings.Find(collection.Items).OrderBy(g => g.Key != _first)] : [];
        foreach (var gone in _chosen.Keys.Except(_groups.Select(g => g.Key)).ToList()) _chosen.Remove(gone);
        var count = Math.Max(Page, _shown);
        _list.Children.Clear();
        _shown = 0;
        while (_shown < Math.Min(count, _groups.Count)) ShowMore();
        _more.IsVisible = _shown < _groups.Count;
        _status.Text = _model.Collection == null ? T("Die Sammlung wird durchsucht …") : _groups.Count == 0 ? T("Alle Künstler sind einheitlich geschrieben.") : "";
        _next.IsEnabled = _rename.IsEnabled = _groups.Count > 0;
    }

    private void ShowMore()
    {
        foreach (var g in _groups.Skip(_shown).Take(Page)) _list.Children.Add(View(g));
        _shown = Math.Min(_shown + Page, _groups.Count);
        _more.IsVisible = _shown < _groups.Count;
    }

    private Border View(SpellingGroup group)
    {
        var name = group.Names[0].Name;
        var chosen = _chosen.GetValueOrDefault(group.Key);
        var choices = new StackPanel { Spacing = 2 };
        RadioButton Choice(string text, string label, string? value)
        {
            var button = new RadioButton { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, GroupName = group.Key, IsChecked = chosen == value };
            Zugang.Benenne(button, label);
            button.IsCheckedChanged += (_, _) =>
            {
                if (button.IsChecked != true) return;
                if (value == null) _chosen.Remove(group.Key); else _chosen[group.Key] = value;
                _status.Text = "";
            };
            choices.Children.Add(button);
            return button;
        }
        foreach (var s in group.Names)
        {
            var text = $"{s.Name} ({(s is { Albums: 0 } ? s.Tracks == 1 ? T("1 Titel") : T($"{s.Tracks} Titel") : s.Albums == 1 ? T("1 Album") : T($"{s.Albums} Alben"))})";
            Choice(text, text, s.Name);
        }
        // Von Hand, etwa „AC/DC“, das als Ordnername nicht geht.
        var own = new TextBox { MinWidth = 220, Text = chosen != null && group.Names.All(n => n.Name != chosen) ? chosen : "" };
        Zugang.Benenne(own, $"{name}: {T("Andere Schreibweise")}");
        var free = new RadioButton { Content = T("Andere Schreibweise"), GroupName = group.Key, IsChecked = own.Text != "" };
        Zugang.Benenne(free, $"{name}: {T("Andere Schreibweise")}");
        void TakeOwn()
        {
            if (free.IsChecked != true) return;
            if ((own.Text ?? "").Trim() is { Length: > 0 } text) _chosen[group.Key] = text; else _chosen.Remove(group.Key);
            _status.Text = "";
        }
        free.IsCheckedChanged += (_, _) => { TakeOwn(); if (free.IsChecked == true) own.Focus(); };
        own.TextChanged += (_, _) => { if ((own.Text ?? "").Trim() != "" && free.IsChecked != true) free.IsChecked = true; TakeOwn(); };
        choices.Children.Add(new WrapPanel { ItemSpacing = 8, Children = { free, own } });
        Choice(T("So lassen"), $"{name}: {T("So lassen")}", null);
        return new Border
        {
            BorderBrush = new SolidColorBrush(Color.Parse("#7F7F7F")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 8),
            Child = new StackPanel { Spacing = 4, Children = { new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, choices } },
        };
    }

    private async Task PreviewAsync()
    {
        if (_model.Collection is not { } collection) return;
        if (!_model.CanChange || collection.Offline) { _status.Text = T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal."); return; }
        var wanted = _groups.Where(g => _chosen.ContainsKey(g.Key)).SelectMany(g => g.Names.Select(n => (Old: n.Name, New: _chosen[g.Key]))).ToDictionary(n => n.Old, n => n.New);
        var changes = Spellings.Apply(collection.Items, wanted);
        if (changes.Count == 0) { _status.Text = T("Wähl zuerst mindestens eine Schreibweise aus."); return; }
        await new EditWindow(_model, [.. changes.Select(c => new MainModel.AlbumChange(c.Item, c.New))], _rename.IsChecked == true).ShowDialog(this);
    }
}
