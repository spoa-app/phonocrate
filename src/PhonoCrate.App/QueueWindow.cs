using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Was läuft und was als Nächstes kommt. Stücke lassen sich hineinziehen und umordnen, mit der Maus oder über die Knöpfe.</summary>
public sealed class QueueWindow : Window
{
    private readonly MainModel _model;
    private readonly Player _player;
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Multiple };
    private readonly Border _mark = new() { Height = 3, IsVisible = false, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top };
    private readonly Button _play = new() { Content = T("Abspielen") };
    private readonly Button _up = new() { Content = T("Nach oben") };
    private readonly Button _down = new() { Content = T("Nach unten") };
    private readonly Button _remove = new() { Content = T("Entfernen") };
    private readonly Button _clear = new() { Content = T("Leeren") };
    private readonly TextBlock _fadeText = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Slider _fade = new() { Maximum = PlayerSettings.LongestFade, TickFrequency = 1, IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 3, Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly CheckBox _same = new() { Content = T("Gleiche Lautstärke für alle Stücke") };
    private readonly CheckBox _dj = new() { Content = new TextBlock { Text = T("Auto-DJ: passendes Tempo suchen und im Takt mischen"), TextWrapping = TextWrapping.Wrap } };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private PlayItem? _current;
    private Dictionary<PlayItem, int> _places = [];

    private static QueueWindow? _open;

    public static void Open(MainModel model, Window owner)
    {
        if (_open?.Owner == owner) { _open.Activate(); return; }
        _open?.Close();
        // Gehört zu dem Fenster, aus dem es kommt, und bleibt deshalb beim Ziehen davor stehen.
        var window = _open = new QueueWindow(model);
        window.Closed += (_, _) => { if (_open == window) _open = null; };
        window.Opened += (_, _) =>
        {
            // Rechts daneben, soweit Platz ist, damit die Alben zu sehen bleiben.
            if (window.Screens.ScreenFromWindow(owner) is not { } screen) return;
            var width = (int)((window.FrameSize ?? window.ClientSize).Width * window.RenderScaling);
            var right = owner.Position.X + (int)((owner.FrameSize ?? owner.ClientSize).Width * owner.RenderScaling);
            window.Position = new(Math.Max(screen.WorkingArea.X, Math.Min(right, screen.WorkingArea.Right - width)), Math.Max(screen.WorkingArea.Y, owner.Position.Y));
        };
        window.Show(owner);
    }

    private QueueWindow(MainModel model)
    {
        (_model, _player) = (model, model.Player);
        Title = T("Warteschlange");
        Width = 560;
        Height = 560;
        MinWidth = 420;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _list.ItemTemplate = new FuncDataTemplate<PlayItem>((i, _) =>
        {
            if (i == null) return null;
            var line = new TextBlock { Text = Line(i), TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = i == _current ? FontWeight.Bold : FontWeight.Normal };
            ToolTip.SetTip(line, i.Album != "" ? $"{i.Name}\n{i.Album}" : i.Name);
            Grid.SetColumn(line, 1);
            var badge = new UpNext.Mark();
            var row = new Border { Padding = new Thickness(4, 2), CornerRadius = new CornerRadius(4), Child = new Grid { ColumnDefinitions = new ColumnDefinitions("30,*"), Children = { badge, line } } };
            badge.Show(row, _places.TryGetValue(i, out var place) ? place : null);
            return row;
        });
        CopyText.Enable(_list, o => o is PlayItem i ? i.Name : "");
        _list.SelectionChanged += (_, _) => UpdateButtons();
        _list.DoubleTapped += (_, _) => PlaySelected();
        _list.KeyDown += (_, e) =>
        {
            var by = e.KeyModifiers == KeyModifiers.Alt ? e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0 : 0;
            if (e.Key == Key.Delete) Remove(); else if (e.Key == Key.Enter) PlaySelected(); else if (by != 0) Shift(by); else return;
            e.Handled = true;
        };
        _play.Click += (_, _) => PlaySelected();
        _up.Click += (_, _) => Shift(-1);
        _down.Click += (_, _) => Shift(1);
        _remove.Click += (_, _) => Remove();
        _clear.Click += (_, _) => _player.Clear();
        _fade.Value = _player.FadeSeconds;
        _fade.ValueChanged += (_, _) => { _player.FadeSeconds = (int)Math.Round(_fade.Value); _model.SavePlayer(); ShowFade(); };
        _same.IsChecked = _player.SameLoudness;
        _same.IsCheckedChanged += (_, _) => { if (_player.SameLoudness == (_same.IsChecked == true)) return; _player.SameLoudness = _same.IsChecked == true; _model.SavePlayer(); };
        _dj.IsChecked = _player.AutoDj;
        _dj.IsCheckedChanged += (_, _) => { if (_player.AutoDj == (_dj.IsChecked == true)) return; _player.AutoDj = _dj.IsChecked == true; _model.SavePlayer(); };
        Zugang.Benenne(_dj, T("Auto-DJ: passendes Tempo suchen und im Takt mischen"));
        ToolTip.SetTip(_dj, T("Nimmt als Nächstes das Stück aus der Warteschlange, dessen Tempo am besten passt, und mischt es im Takt hinein. Was du selbst verschiebst, bleibt an seinem Platz. Passt kein Tempo, blendet er einfach über. Die Dateien bleiben unverändert."));
        ToolTip.SetTip(_same, T("Misst jedes Stück beim ersten Hören und gleicht die Lautstärke nur bei der Wiedergabe an. Die Dateien bleiben unverändert. Ein Album am Stück behält seine leisen und lauten Stellen."));
        ToolTip.SetTip(_up, T("Auch mit der Alt-Taste und den Pfeiltasten"));
        ToolTip.SetTip(_down, T("Auch mit der Alt-Taste und den Pfeiltasten"));
        Zugang.Benenne(_list, T("Warteschlange"));
        Zugang.Meldung(_status);
        ShowFade();

        _mark.Bind(Border.BackgroundProperty, _mark.GetResourceObservable("SystemControlHighlightAccentBrush"));
        var area = new Panel { Background = Brushes.Transparent, Children = { _list, _mark } };
        _ = new DropPlace(area, _ => true, at =>
        {
            _mark.IsVisible = at != null;
            if (at is not { } p) return;
            // Am Rand rollt die Liste weiter.
            if (_list.Scroll is { } scroll && (p.Y < 16 || p.Y > area.Bounds.Height - 16)) scroll.Offset = scroll.Offset.WithY(Math.Clamp(scroll.Offset.Y + (p.Y < 16 ? -12 : 12), 0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)));
            _mark.Margin = new Thickness(0, Place(p.Y, area).Y, 0, 0);
        }, (load, p) =>
        {
            var at = Place(p.Y, area).Index;
            if (load.FromQueue) Keep(load.Items, () => _player.Move(load.Items, at)); else _model.Enqueue(load.Items, at);
        });
        Dragging.Enable(_list, () => new(Selection(), true));

        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { _clear, _remove, _up, _down, _play } };
        var fade = new StackPanel { Children = { _fadeText, _fade } };
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _status, buttons, _dj, fade, _same } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, area } };
        Zugang.Reihenfolge(area, bottom);

        _model.PlayerChanged += Fill;
        Closed += (_, _) => _model.PlayerChanged -= Fill;
        Fill();
    }

    private string Line(PlayItem i) => $"{i.Name}{(i.Seconds > 0 ? $"  {PlayerBar.Time(i.Seconds)}" : "")}{(_player.AutoDj && i.Beat is { Steady: true } b ? $"  {T($"{Math.Round(b.Bpm)} BPM")}" : "")}{(i.Problem != "" ? $"  ({i.Problem})" : "")}";

    private void ShowFade()
    {
        var text = _player.FadeSeconds is > 0 and var s ? T($"Überblenden: {s} s") : T("Überblenden: aus, Stücke folgen ohne Pause");
        _fadeText.Text = text;
        Zugang.Benenne(_fade, text);
    }

    private string _shown = "";

    private void Fill()
    {
        var items = _player.Items;
        var state = _player.State;
        // Nur neu aufbauen, wenn sich wirklich etwas geändert hat, sonst verliert die Liste ihre Stelle.
        var places = UpNext.Places(_player, i => i);
        var print = string.Join('|', places.Select(p => $"{p.Value}{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(p.Key)}")) + string.Join('|', items.Select(i => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(i) + i.Problem + i.Beat?.Bpm)) + state.Current?.GetHashCode() + _player.AutoDj;
        _dj.IsChecked = _player.AutoDj;
        _dj.IsVisible = _model.Settings.DjMode;
        if (print != _shown)
        {
            _shown = print;
            _places = places;
            var chosen = Selection();
            var moved = _current != state.Current;
            _current = state.Current;
            var offset = _list.Scroll?.Offset;
            // Wer mit der Tastatur auf einem Stück steht, bleibt dort.
            var here = (FocusManager?.GetFocusedElement() as ListBoxItem)?.DataContext as PlayItem;
            _list.ItemsSource = items;
            _list.Choose(items.Where(chosen.Contains));
            if (here != null && items.Contains(here))
            {
                _list.UpdateLayout();
                _list.ScrollIntoView(here);
                (_list.ContainerFromItem(here) ?? _list).Focus();
            }
            if (moved && _current != null) _list.ScrollIntoView(_current); else if (offset is { } o) Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (_list.Scroll is { } s) s.Offset = o; });
        }
        _status.Text = items.Length == 0 ? T("Die Warteschlange ist leer. Zieh aus der Sammlung Alben oder Titel hierher, oder markier sie dort und klick auf „Zur Warteschlange“.")
            : (items.Length == 1 ? T("1 Titel") : T($"{items.Length} Titel")) + $", {PlayerBar.Time(items.Sum(i => (double)i.Seconds))}" + (_player.Listening ? "\n" + T("Der Auto-DJ ermittelt gerade das Tempo der nächsten Stücke.") : "");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var count = _list.Selection.Count;
        _play.IsEnabled = count == 1;
        _up.IsEnabled = _down.IsEnabled = _remove.IsEnabled = count > 0;
        _clear.IsEnabled = _list.ItemCount > 0;
    }

    private List<PlayItem> Selection()
    {
        var chosen = _list.Chosen().OfType<PlayItem>().ToHashSet();
        return [.. _list.Items.OfType<PlayItem>().Where(chosen.Contains)];
    }

    private void PlaySelected() { if (Selection() is [var one, ..]) _player.Start(one); }
    private void Remove() { if (Selection() is { Count: > 0 } chosen) _player.Remove(chosen); }

    private void Shift(int by)
    {
        if (Selection() is not { Count: > 0 } chosen) return;
        var items = _player.Items;
        var (first, last) = (Array.IndexOf(items, chosen[0]), Array.IndexOf(items, chosen[^1]));
        if (by < 0 ? first == 0 && last == chosen.Count - 1 : last == items.Length - 1 && first == items.Length - chosen.Count) return;
        Keep(chosen, () => _player.Move(chosen, by < 0 ? Math.Max(0, first - 1) : Math.Min(items.Length, last + 2)));
    }

    /// <summary>Nach dem Umordnen bleiben dieselben Stücke markiert und sichtbar.</summary>
    private void Keep(IReadOnlyList<PlayItem> chosen, Action change)
    {
        change();
        Fill();
        _list.Choose(chosen);
        _list.ScrollIntoView(chosen[0]);
        _list.ContainerFromItem(chosen[0])?.Focus();
    }

    /// <summary>Zwischen welche Zeilen etwas fällt, und wo dort die Linie steht.</summary>
    private (int Index, double Y) Place(double y, Visual area)
    {
        var rows = _list.GetRealizedContainers().Select(c => (Index: _list.IndexFromContainer(c), Top: c.TranslatePoint(default, area)?.Y ?? 0, c.Bounds.Height)).OrderBy(r => r.Index).ToList();
        foreach (var r in rows) if (y < r.Top + r.Height / 2) return (r.Index, Math.Max(0, r.Top - 1));
        return rows.Count == 0 ? (0, 0) : (rows[^1].Index + 1, rows[^1].Top + rows[^1].Height - 1);
    }
}
