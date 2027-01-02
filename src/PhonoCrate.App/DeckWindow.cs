using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zwei Decks zum Selbermischen, dazwischen der Überblendregler, darunter die Warteschlange als Vorrat.</summary>
public sealed class DeckWindow : Window
{
    private const double GlideSeconds = 8;
    private const string BackShape = "M4,4 H7 V20 H4 Z M20,4 V20 L8,12 Z";
    private readonly MainModel _model;
    private readonly Decks _decks;
    private readonly Side[] _sides;
    private readonly Slider _cross = new() { Maximum = 100, Value = 0, SmallChange = 5, LargeChange = 25, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _volume = new() { Maximum = 100, SmallChange = 5, LargeChange = 10, Width = 120, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _glide = new() { Content = T("Hinüberblenden"), VerticalAlignment = VerticalAlignment.Center };
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Multiple, MinHeight = 90 };
    private readonly TextBlock _empty = new() { Text = T("Zieh Alben oder Titel aus der Sammlung hierher oder gleich auf ein Deck."), TextWrapping = TextWrapping.Wrap, Classes = { "hint" }, Margin = new Thickness(12), IsHitTestVisible = false };
    private readonly SelectableTextBlock _problem = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    private readonly DispatcherTimer _timer;
    /// <summary>Die Anzeige bewegt die Regler, ohne dass jemand sie bedient hat.</summary>
    private bool _showing;
    private string _shown = "";

    private static DeckWindow? _open;

    public static void Open(MainModel model, Window owner)
    {
        if (_open is { } there) { there.Activate(); return; }
        var window = _open = new DeckWindow(model);
        // Beim Ziehen aus der Sammlung bleibt es davor stehen.
        window.Show(owner);
    }

    private DeckWindow(MainModel model)
    {
        (_model, _decks) = (model, model.OpenDecks());
        Title = T("DJ-Decks");
        MinWidth = 780;
        MinHeight = 720;
        // So viele Regler übereinander brauchen flachere Zeilen.
        Resources["SliderPreContentMargin"] = Resources["SliderPostContentMargin"] = new GridLength(6);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Look.Size(this, 1040, 860);
        _sides = [new(this, 0, "A"), new(this, 1, "B")];

        _cross.ValueChanged += (_, _) => { if (!_showing) _decks.Cross = _cross.Value / 100; };
        _volume.ValueChanged += (_, _) => { if (_showing) return; _model.Player.Volume = _decks.Volume = (int)Math.Round(_volume.Value); _model.SavePlayer(); };
        _glide.Click += (_, _) => _decks.Glide(GlideSeconds);
        ToolTip.SetTip(_glide, T("Blendet in 8 Sekunden zum anderen Deck über und startet es, wenn es noch steht."));
        Zugang.Benenne(_cross, T("Überblendregler zwischen Deck A und Deck B"));
        Zugang.Benenne(_volume, T("Gesamtlautstärke"));
        ToolTip.SetTip(_cross, T("Überblendregler zwischen Deck A und Deck B"));
        Zugang.Benenne(_list, T("Warteschlange"));
        Zugang.Meldung(_problem);

        _list.ItemTemplate = new FuncDataTemplate<PlayItem>((i, _) =>
        {
            if (i == null) return null;
            var line = new TextBlock { Text = $"{i.Name}{(i.Seconds > 0 ? $"  {PlayerBar.Time(i.Seconds)}" : "")}{(i.Beat is { Steady: true } b ? $"  {T($"{Math.Round(b.Bpm)} BPM")}" : "")}", TextTrimming = TextTrimming.CharacterEllipsis };
            ToolTip.SetTip(line, i.Album != "" ? $"{i.Name}\n{i.Album}" : i.Name);
            return line;
        });
        CopyText.Enable(_list, o => o is PlayItem i ? i.Name : "");
        _list.SelectionChanged += (_, _) => Update();
        _list.DoubleTapped += (_, _) => LoadFree();
        _list.KeyDown += (_, e) => { if (e.Key == Key.Enter) { LoadFree(); e.Handled = true; } };
        Dragging.Enable(_list, () => new([.. Selection()], true));

        // Die Decks stehen in jeder Sprache links und rechts, nur ihr Text folgt der Schreibrichtung.
        var waves = new StackPanel { Spacing = 2, FlowDirection = FlowDirection.LeftToRight, Children = { _sides[0].Wave, _sides[1].Wave } };
        Grid.SetColumn(_sides[1].Box, 1);
        var both = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12, FlowDirection = FlowDirection.LeftToRight, Children = { _sides[0].Box, _sides[1].Box } };
        var (a, b) = (new TextBlock { Text = "A", FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = "B", FontWeight = FontWeight.Bold, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_cross, 1);
        Grid.SetColumn(b, 2);
        var fader = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 12, FlowDirection = FlowDirection.LeftToRight, Children = { a, _cross, b } };
        var volumeText = new TextBlock { Text = T("Gesamtlautstärke"), VerticalAlignment = VerticalAlignment.Center };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _glide, volumeText, _volume } };
        Grid.SetColumn(right, 1);
        var mixer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 16, Children = { fader, right } };
        var top = new StackPanel { Spacing = 10, Children = { waves, both, mixer, _problem } };
        DockPanel.SetDock(top, Dock.Top);
        var loads = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0), Children = { _sides[0].Load, _sides[1].Load } };
        DockPanel.SetDock(loads, Dock.Bottom);
        var heading = new TextBlock { Text = T("Warteschlange"), FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
        DockPanel.SetDock(heading, Dock.Top);
        var area = new Panel { Background = Brushes.Transparent, Children = { _list, _empty } };
        _ = new DropPlace(area, load => !load.FromQueue, at => area.Opacity = at != null ? 0.7 : 1, (load, _) => _model.Enqueue(load.Items));
        Content = new DockPanel { Margin = new Thickness(16), Children = { top, heading, loads, area } };
        Zugang.Reihenfolge(top, area, loads);

        _timer = new(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => Update());
        _model.PlayerChanged += Fill;
        Closed += (_, _) =>
        {
            _timer.Stop();
            _model.PlayerChanged -= Fill;
            _model.CloseDecks();
            if (_open == this) _open = null;
        };
        Fill();
        _timer.Start();
    }

    private void Fill()
    {
        if (!_model.Settings.DjMode) { Close(); return; }
        var items = _model.Player.Items;
        var print = string.Join('|', items.Select(i => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(i) + ":" + i.Beat?.Bpm));
        _empty.IsVisible = items.Length == 0;
        if (print != _shown)
        {
            _shown = print;
            var chosen = Selection().ToHashSet();
            var offset = _list.Scroll?.Offset;
            _list.ItemsSource = items;
            _list.Choose(items.Where(chosen.Contains));
            if (offset is { } o) Dispatcher.UIThread.Post(() => { if (_list.Scroll is { } s) s.Offset = o; });
        }
        Update();
    }

    private IEnumerable<PlayItem> Selection() => _list.Chosen().OfType<PlayItem>();

    private void LoadFree()
    {
        if (Selection().FirstOrDefault() is not { } item) return;
        // Zuerst ein leeres Deck, sonst das, was gerade nicht spielt.
        var free = new[] { 0, 1 }.Where(s => !_decks[s].Playing).OrderBy(s => _decks[s].Item == null ? 0 : 1).ToList();
        if (free.Count > 0) _decks.Load(free[0], item);
    }

    private void Update()
    {
        _showing = true;
        var one = _list.Selection.Count == 1;
        var (left, right) = (_decks[0], _decks[1]);
        _sides[0].Show(left, right, one);
        _sides[1].Show(right, left, one);
        _cross.Value = _decks.Cross * 100;
        _volume.Value = _decks.Volume = _model.Player.Volume;
        _glide.IsEnabled = _decks.Gliding || (_decks.Cross < 0.5 ? right : left) is { Item: not null, Loading: false };
        if (_problem.Text != _decks.Problem) (_problem.Text, _problem.IsVisible) = (_decks.Problem, _decks.Problem != "");
        // Das Tempo steht erst fest, wenn ein Deck das Stück gelesen hat.
        var known = _list.Items.OfType<PlayItem>().Count(i => i.Beat != null);
        _showing = false;
        if (known != _known) { _known = known; Fill(); }
    }

    private int _known;

    /// <summary>Alles, was zu einem Deck gehört.</summary>
    private sealed class Side
    {
        private readonly Decks _decks;
        private readonly int _side;
        private readonly string _name;
        private bool _showing, _dragging;
        public WaveView Wave { get; } = new(false) { Height = 84 };
        public Border Box { get; }
        public Button Load { get; }
        private readonly WaveView _whole = new(true) { Height = 40, Cursor = new Cursor(StandardCursorType.Hand) };
        private readonly MeterView _meter;
        private readonly TextBlock _title = new() { TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _status = new() { TextTrimming = TextTrimming.CharacterEllipsis, Classes = { "hint" } };
        private readonly TextBlock _now = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 36, TextAlignment = TextAlignment.Right };
        private readonly TextBlock _total = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 36 };
        private readonly Slider _position = new() { SmallChange = 5, LargeChange = 30, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _play, _back;
        private readonly ToggleButton _sync = new() { Content = T("Im Takt"), MinHeight = 32, VerticalAlignment = VerticalAlignment.Center };
        private readonly TextBlock _tempoText = new() { VerticalAlignment = VerticalAlignment.Center };
        private readonly Slider _tempo = new() { Minimum = -100 * Decks.MostChange, Maximum = 100 * Decks.MostChange, SmallChange = 0.1, LargeChange = 1, VerticalAlignment = VerticalAlignment.Center };
        private readonly Slider _volume = new() { Maximum = 100, Value = 100, SmallChange = 5, LargeChange = 10, VerticalAlignment = VerticalAlignment.Center };

        public Side(DeckWindow window, int side, string name)
        {
            (_decks, _side, _name) = (window._decks, side, name);
            _meter = new(_decks.MeterOf(side), window._model.Player.MeterKind) { Height = 72, IsVisible = window._model.MeterOpen };
            _play = PlayerBar.Icon(new Button { Classes = { "accent" } }, PlayerBar.PlayShape, T($"Deck {name}") + ": " + T("Abspielen"));
            _back = PlayerBar.Icon(new Button(), BackShape, T($"Deck {name}") + ": " + T("Zum ersten Schlag"));
            Load = new Button { Content = T($"Auf Deck {name} legen") };
            Load.Click += (_, _) => { if (window.Selection().FirstOrDefault() is { } item) _decks.Load(side, item); };
            _play.Click += (_, _) => _decks.PlayPause(side);
            _back.Click += (_, _) => _decks.Back(side);
            _sync.Click += (_, _) => _decks.SetSync(side, _sync.IsChecked == true);
            ToolTip.SetTip(_sync, new TextBlock { Text = T("Übernimmt Tempo und Takt vom anderen Deck. Die Tonhöhe bleibt."), TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
            _tempo.ValueChanged += (_, _) => { if (!_showing) _decks.SetRate(side, 1 + _tempo.Value / 100); };
            // Doppelklick stellt das eigene Tempo wieder her.
            _tempo.DoubleTapped += (_, _) => _decks.SetRate(side, 1);
            _volume.ValueChanged += (_, _) => { if (!_showing) _decks.SetVolume(side, (int)Math.Round(_volume.Value)); };
            _position.ValueChanged += (_, _) => { if (_showing) return; if (_dragging) _now.Text = PlayerBar.Time(_position.Value); else _decks.Seek(side, _position.Value); };
            _position.AddHandler(PointerPressedEvent, (_, _) => _dragging = true, RoutingStrategies.Tunnel, true);
            _position.AddHandler(PointerReleasedEvent, (_, _) => { if (_dragging) _decks.Seek(side, _position.Value); _dragging = false; }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
            _position.PointerCaptureLost += (_, _) => _dragging = false;
            _whole.PointerPressed += (_, e) => { if (_whole.Bounds.Width > 0) _decks.Seek(side, e.GetPosition(_whole).X / _whole.Bounds.Width * _decks[side].Length); };
            Zugang.Benenne(_position, T($"Deck {name}") + ": " + T("Stelle im Stück"));
            Zugang.Benenne(_volume, T($"Deck {name}") + ": " + T("Lautstärke"));
            Zugang.Benenne(_sync, T($"Deck {name}") + ": " + T("Im Takt"));
            Zugang.Meldung(_status);

            var text = Texts.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            static Grid Row(Control a, Control b, Control? c = null)
            {
                Grid.SetColumn(b, 1);
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8, Children = { a, b } };
                if (c != null) { Grid.SetColumn(c, 2); row.Children.Add(c); }
                return row;
            }
            var line = Row(_now, _position, _total);
            line.FlowDirection = _whole.FlowDirection = _tempo.FlowDirection = _volume.FlowDirection = FlowDirection.LeftToRight;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, FlowDirection = FlowDirection.LeftToRight, Children = { _back, _play, _sync } };
            _tempoText.TextAlignment = TextAlignment.Right;
            var heading = new TextBlock { Text = T($"Deck {name}"), FontWeight = FontWeight.Bold };
            Box = new Border
            {
                Padding = new Thickness(12, 8), BorderThickness = new Thickness(1), FlowDirection = text,
                Child = new StackPanel
                {
                    Spacing = 4,
                    Children = { Row(heading, _title), _status, _whole, line, _meter, Row(buttons, _tempoText), Row(new TextBlock { Text = T("Tempo"), VerticalAlignment = VerticalAlignment.Center }, _tempo), Row(new TextBlock { Text = T("Lautstärke"), VerticalAlignment = VerticalAlignment.Center }, _volume) },
                },
            };
            Box.Bind(Border.BackgroundProperty, Box.GetResourceObservable("SystemControlBackgroundAltHighBrush"));
            Box.Bind(Border.BorderBrushProperty, Box.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
            _ = new DropPlace(Box, _ => !_decks[side].Playing, at => Box.Opacity = at != null ? 0.7 : 1, (load, _) => _decks.Load(side, load.Items[0]));
        }

        public void Show(DeckState s, DeckState other, bool one)
        {
            _showing = true;
            Wave.Show(s);
            _whole.Show(s);
            _title.Text = s.Item?.Name ?? T("leer");
            ToolTip.SetTip(_title, s.Item?.Name);
            _status.Text = s.Problem != "" ? s.Problem : s.Loading ? T("Wird geladen …") : s.Reading ? T("Tempo und Wellenform entstehen …")
                : s.TooFar ? T("Das Tempo der beiden Stücke liegt zu weit auseinander.") : s.Item != null && s.Beats == null ? T("Kein gleichmäßiger Takt gefunden.") : s.Item?.Album ?? "";
            ToolTip.SetTip(_status, _status.Text != "" ? _status.Text : null);
            var ready = s.Item != null && !s.Loading && s.Length > 0 && s.Wave != null;
            _play.IsEnabled = _back.IsEnabled = _position.IsEnabled = _tempo.IsEnabled = ready;
            _sync.IsEnabled = ready && (s.InTime || s.Beats != null && other.Beats != null);
            _sync.IsChecked = s.InTime;
            Load.IsEnabled = one && !s.Playing;
            var shape = s.Playing ? PlayerBar.PauseShape : PlayerBar.PlayShape;
            if (!Equals(_play.Tag, shape))
            {
                (_play.Tag, ((PathIcon)_play.Content!).Data) = (shape, Geometry.Parse(shape));
                PlayerBar.Say(_play, T($"Deck {_name}") + ": " + (s.Playing ? T("Pause") : T("Abspielen")));
            }
            if (!_dragging)
            {
                _position.Maximum = Math.Max(1, s.Length);
                _position.Value = s.Position;
                (_now.Text, _total.Text) = (PlayerBar.Time(s.Position), PlayerBar.Time(s.Length));
            }
            _tempo.Value = (s.Rate - 1) * 100;
            var change = Math.Round((s.Rate - 1) * 100, 1).ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.CurrentCulture);
            var tempo = s.Bpm > 0 ? $"{s.Bpm.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture)} BPM  {change} %" : $"{change} %";
            if (_tempoText.Text != tempo) { _tempoText.Text = tempo; Zugang.Benenne(_tempo, T($"Deck {_name}") + ": " + T("Tempo") + " " + tempo); }
            _volume.Value = _decks.GetVolume(_side);
            _showing = false;
        }
    }
}
