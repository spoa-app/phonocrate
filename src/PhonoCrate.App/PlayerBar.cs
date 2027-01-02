using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Leiste am unteren Rand: Pause, Weiter, Stelle im Stück, Zufall, Wiederholen, Lautstärke. Mehrere Fenster zeigen dieselbe Wiedergabe.</summary>
public sealed class PlayerBar : UserControl
{
    // Eigene Zeichnungen auf einem Raster von 24 mal 24.
    internal const string PlayShape = "M6,3 L20,12 L6,21 Z", PauseShape = "M6,4 H10 V20 H6 Z M14,4 H18 V20 H14 Z",
        PreviousShape = "M4,4 H7 V20 H4 Z M20,4 V20 L8,12 Z", NextShape = "M4,4 L16,12 L4,20 Z M17,4 H20 V20 H17 Z",
        ShuffleShape = "M2,6 H7.5 L10.6,9.9 L9.3,11.5 L6.5,8 H2 Z M2,16 H6.5 L14.5,6 H17 V3 L22,7 L17,11 V8 H15.5 L7.5,18 H2 Z M12,14.9 L13.3,13.3 L15.5,16 H17 V13 L22,17 L17,21 V18 H14.5 Z",
        RepeatShape = "M3,11 V5.5 H16 V2 L22,6.5 L16,11 V7.5 H5 V11 Z M21,13 V18.5 H8 V22 L2,17.5 L8,13 V16.5 H19 V13 Z", OneShape = " M10.4,9.2 L12.2,8.6 H13.2 V15.4 H11.6 V10.5 L10.4,10.9 Z",
        QueueShape = "M2,4 H22 V6 H2 Z M2,10 H22 V12 H2 Z M2,16 H12 V18 H2 Z M15,14 L22,18 L15,22 Z",
        DjShape = "M12,3 C6.5,3 2,7.5 2,13 V20 H8 V12 H4.1 C4.6,8 7.9,5 12,5 C16.1,5 19.4,8 19.9,12 H16 V20 H22 V13 C22,7.5 17.5,3 12,3 Z",
        DecksShape = "M6,6.5 A5.5,5.5 0 1 0 6,17.5 A5.5,5.5 0 1 0 6,6.5 Z M6,10.5 A1.5,1.5 0 1 1 6,13.5 A1.5,1.5 0 1 1 6,10.5 Z M18,6.5 A5.5,5.5 0 1 0 18,17.5 A5.5,5.5 0 1 0 18,6.5 Z M18,10.5 A1.5,1.5 0 1 1 18,13.5 A1.5,1.5 0 1 1 18,10.5 Z",
        SpeakerShape = "M2,9 H6.5 L12,4 V20 L6.5,15 H2 Z M15,8.2 L16.4,6.8 C19.3,9.7 19.3,14.3 16.4,17.2 L15,15.8 C17.1,13.7 17.1,10.3 15,8.2 Z";

    private readonly MainModel _model;
    private readonly Player _player;
    private readonly bool _always;
    private readonly Button _previous = Icon(new Button(), PreviousShape, T("Voriges Stück"));
    private readonly Button _play = Icon(new Button { Classes = { "accent" } }, PlayShape, T("Abspielen"));
    private readonly Button _next = Icon(new Button(), NextShape, T("Nächstes Stück"));
    private readonly TextBlock _title = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _problem = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false, Classes = { "hint" } };
    private readonly TextBlock _now = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 36, TextAlignment = TextAlignment.Right };
    private readonly TextBlock _total = new() { VerticalAlignment = VerticalAlignment.Center, MinWidth = 36 };
    private readonly Slider _position = new() { VerticalAlignment = VerticalAlignment.Center, SmallChange = 5, LargeChange = 30 };
    private readonly ToggleButton _shuffle = Icon(new ToggleButton(), ShuffleShape, T("Zufall"));
    private readonly ToggleButton _repeat = Icon(new ToggleButton(), RepeatShape, T("Wiederholen: aus"));
    private readonly ToggleButton _dj = Icon(new ToggleButton(), DjShape, T("Auto-DJ"));
    private readonly Button _decks = Icon(new Button(), DecksShape, T("DJ-Decks"));
    private readonly Slider _volume = new() { Maximum = 100, SmallChange = 5, LargeChange = 10, Width = 90 };
    private readonly Button _queue = Icon(new Button(), QueueShape, T("Warteschlange"));
    private readonly PathIcon _speaker;
    private readonly DispatcherTimer _timer;
    /// <summary>Die Anzeige ändert Regler und Schalter, ohne dass jemand sie bedient hat.</summary>
    private bool _showing, _dragging, _elsewhere;
    /// <summary>Ein anderes Fenster zeigt die Leiste schon.</summary>
    public bool Elsewhere { set { _elsewhere = value; Show(); } }
    private TopLevel? _window;

    /// <param name="always">Auch zeigen, solange nichts in der Warteschlange steht.</param>
    public PlayerBar(MainModel model, bool always)
    {
        (_model, _player, _always) = (model, model.Player, always);
        _previous.Click += (_, _) => _player.Previous();
        _play.Click += (_, _) => _player.PlayPause();
        _next.Click += (_, _) => _player.Next();
        _shuffle.Click += (_, _) => { _player.Shuffle = _shuffle.IsChecked == true; _model.SavePlayer(); };
        _repeat.Click += (_, _) => { _player.Repeat = (RepeatMode)(((int)_player.Repeat + 1) % 3); _model.SavePlayer(); Show(); };
        _dj.Click += (_, _) => { _player.AutoDj = _dj.IsChecked == true; _model.SavePlayer(); };
        _decks.Click += (_, _) => DeckWindow.Open(_model, (Window)TopLevel.GetTopLevel(this)!);
        _queue.Click += (_, _) => QueueWindow.Open(_model, (Window)TopLevel.GetTopLevel(this)!);
        _volume.ValueChanged += (_, _) => { if (_showing) return; _player.Volume = (int)Math.Round(_volume.Value); _model.SavePlayer(); };
        _position.ValueChanged += (_, _) => { if (!_showing && !_dragging) _player.Seek(_position.Value); else if (_dragging) _now.Text = Time(_position.Value); };
        // Beim Ziehen springt die Musik erst beim Loslassen, sonst ruckelt sie von Stelle zu Stelle.
        _position.AddHandler(PointerPressedEvent, (_, _) => _dragging = true, RoutingStrategies.Tunnel, true);
        _position.AddHandler(PointerReleasedEvent, (_, _) => { if (_dragging) _player.Seek(_position.Value); _dragging = false; }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        _position.PointerCaptureLost += (_, _) => _dragging = false;
        Zugang.Benenne(_position, T("Stelle im Stück"));
        Zugang.Benenne(_volume, T("Lautstärke"));
        ToolTip.SetTip(_volume, T("Lautstärke"));
        Zugang.Meldung(_problem);

        // Diese Knöpfe zeigen überall in dieselbe Richtung, auch in Sprachen von rechts nach links.
        var transport = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, Children = { _previous, _play, _next } };
        Grid.SetColumn(_position, 1);
        Grid.SetColumn(_total, 2);
        var line = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 8, FlowDirection = FlowDirection.LeftToRight, Children = { _now, _position, _total } };
        var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, line, _problem } };
        Grid.SetColumn(middle, 1);
        _speaker = new PathIcon { Data = Geometry.Parse(SpeakerShape), Width = 18, Height = 18, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight, Children = { _shuffle, _repeat, _dj, _decks, _queue, _speaker, _volume } };
        Grid.SetColumn(right, 2);
        var border = new Border
        {
            Padding = new Thickness(16, 6), BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), ColumnSpacing = 16, Children = { transport, middle, right } },
        };
        border.Bind(Border.BackgroundProperty, border.GetResourceObservable("SystemControlBackgroundChromeMediumLowBrush"));
        border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
        Content = border;
        // Was schon in der Warteschlange steht, bleibt an seinem Platz.
        _ = new DropPlace(border, load => !load.FromQueue, at => border.Opacity = at != null ? 0.7 : 1, (load, _) => _model.Enqueue(load.Items));

        _timer = new(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) => Show());
        _timer.Stop();
        Show();
    }

    internal static T Icon<T>(T button, string shape, string name) where T : ContentControl
    {
        button.Content = new PathIcon { Data = Geometry.Parse(shape), Width = 18, Height = 18 };
        (button.MinWidth, button.MinHeight, button.VerticalAlignment, button.HorizontalContentAlignment) = (40, 32, VerticalAlignment.Center, HorizontalAlignment.Center);
        Zugang.Benenne(button, name);
        ToolTip.SetTip(button, name);
        return button;
    }

    internal static void Say(Control c, string name)
    {
        if (Avalonia.Automation.AutomationProperties.GetName(c) == name) return;
        Zugang.Benenne(c, name);
        ToolTip.SetTip(c, name);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _model.PlayerChanged += Show;
        if ((_window = TopLevel.GetTopLevel(this)) != null) _window.KeyDown += OnKey;
        _timer.Start();
        Show();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _model.PlayerChanged -= Show;
        if (_window != null) _window.KeyDown -= OnKey;
        _timer.Stop();
    }

    /// <summary>Medientasten der Tastatur, solange ein Fenster von PhonoCrate vorn ist.</summary>
    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        switch (e.Key)
        {
            case Key.MediaPlayPause: _player.PlayPause(); break;
            case Key.MediaNextTrack: _player.Next(); break;
            case Key.MediaPreviousTrack: _player.Previous(); break;
            default: e.Handled = false; break;
        }
    }

    internal static string Time(double seconds) => ListExport.Time(TimeSpan.FromSeconds((long)seconds));

    private void Show()
    {
        var s = _player.State;
        IsVisible = !_elsewhere && (_always || s.Current != null);
        if (!IsVisible) return;
        _showing = true;
        _title.Text = s.Current?.Name ?? T("Zieh Alben oder Titel hierher, oder klick auf „Abspielen“.");
        ToolTip.SetTip(_title, s.Current == null ? null : s.Current.Album != "" ? $"{s.Current.Name}\n{s.Current.Album}" : s.Current.Name);
        (_problem.Text, _problem.IsVisible) = (s.Problem, s.Problem != "");
        _play.IsEnabled = _previous.IsEnabled = _next.IsEnabled = _position.IsEnabled = s.Current != null;
        var shape = s.Playing ? PauseShape : PlayShape;
        if (!Equals(_play.Tag, shape)) (_play.Tag, ((PathIcon)_play.Content!).Data) = (shape, Geometry.Parse(shape));
        Say(_play, s.Playing ? T("Pause") : T("Abspielen"));
        if (!_dragging)
        {
            _position.Maximum = Math.Max(1, s.Length);
            _position.Value = s.Position;
            (_now.Text, _total.Text) = (Time(s.Position), Time(s.Length));
        }
        _shuffle.IsChecked = _player.Shuffle;
        _dj.IsChecked = _player.AutoDj;
        var settings = _model.Settings;
        _dj.IsVisible = _decks.IsVisible = settings.DjMode;
        (_shuffle.IsVisible, _repeat.IsVisible, _queue.IsVisible, _volume.IsVisible) = (settings.Shows("player.shuffle"), settings.Shows("player.repeat"), settings.Shows("player.queue"), settings.Shows("player.volume"));
        _speaker.IsVisible = _volume.IsVisible;
        var repeat = _player.Repeat;
        _repeat.IsChecked = repeat != RepeatMode.Off;
        if (!Equals(_repeat.Tag, repeat)) (_repeat.Tag, ((PathIcon)_repeat.Content!).Data) = (repeat, Geometry.Parse(repeat == RepeatMode.One ? RepeatShape + OneShape : RepeatShape));
        Say(_repeat, repeat switch { RepeatMode.All => T("Wiederholen: alles"), RepeatMode.One => T("Wiederholen: dieses Stück"), _ => T("Wiederholen: aus") });
        _volume.Value = _player.Volume;
        _showing = false;
    }
}
