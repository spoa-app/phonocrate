using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Die Anzeige zur Musik und der Equalizer, beide einklappbar. Sie stehen über der Abspielleiste oder am linken oder rechten Rand des Fensters.</summary>
public sealed class SoundPanel : UserControl
{
    private const string Closed = "M8,4 L16,12 L8,20 Z", Opened = "M4,8 L20,8 L12,16 Z";
    private readonly MainModel _model;
    private readonly Player _player;
    private readonly MeterView _view;
    private readonly ComboBox _kind = new() { ItemsSource = new[] { T("Zeiger"), T("Balken"), T("Schwingung") }, MinWidth = 130 };
    private readonly CheckBox _same = new() { Content = new TextBlock { Text = T("Gleiche Lautstärke für alle Stücke"), TextTrimming = TextTrimming.CharacterEllipsis } };
    private readonly CheckBox _on = new() { Content = T("Eingeschaltet") };
    private readonly ComboBox _preset = new() { MinWidth = 190, PlaceholderText = T("Selbst eingestellt") };
    private readonly Button _save = new() { Content = T("Als Vorlage speichern") };
    private readonly Button _delete = new() { Content = T("Vorlage löschen") };
    private readonly CheckBox _byArea = new() { Content = T("Passend zum Bereich") };
    private readonly Button _areas = new() { Content = T("Zuordnen") };
    private readonly Grid _sliders = new() { FlowDirection = FlowDirection.LeftToRight };
    private readonly TextBlock _state = new() { Classes = { "hint" }, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 };
    private readonly ComboBox _count = new() { ItemsSource = EqualizerSettings.Layouts.Select(l => T($"Bänder: {l.Length}")).ToArray(), MinWidth = 120 };
    private readonly Button _pitches = new() { Content = T("Frequenzen") };
    private readonly StackPanel _meterRow, _equalizerRow;
    private readonly StackPanel _below = new() { Spacing = 4, Margin = new(16, 6) };
    private readonly Panel _shared = new();
    private readonly Edge _leftEdge, _rightEdge;
    public Control LeftEdge => _leftEdge;
    public Control RightEdge => _rightEdge;
    private (SoundPlace Meter, SoundPlace Equalizer) _places;
    private bool _placed, _upright;
    private Action _turns = () => { };
    private readonly List<(Slider Bar, TextBlock Value)> _bands = [];
    private double[] _centers = [];
    private List<(string Id, string Name)> _presets = [];
    /// <summary>Die Anzeige stellt Regler und Häkchen, ohne dass jemand sie bedient hat.</summary>
    private bool _showing;

    public SoundPanel(MainModel model)
    {
        (_model, _player) = (model, model.Player);
        _view = new(_player.Meter, _player.MeterKind) { Height = 130 };
        _kind.SelectedIndex = (int)_player.MeterKind;
        _kind.SelectionChanged += (_, _) => { _view.Kind = _player.MeterKind = (MeterKind)Math.Max(0, _kind.SelectedIndex); _model.SavePlayer(); };
        Zugang.Benenne(_kind, T("Anzeige zur Musik"));
        Zugang.Benenne(_same, T("Gleiche Lautstärke für alle Stücke"));
        ToolTip.SetTip(_same, T("Misst jedes Stück beim ersten Hören und gleicht die Lautstärke nur bei der Wiedergabe an. Die Dateien bleiben unverändert. Ein Album am Stück behält seine leisen und lauten Stellen."));
        _same.IsCheckedChanged += (_, _) => { if (_showing) return; _player.SameLoudness = _same.IsChecked == true; _model.SavePlayer(); };

        _on.IsCheckedChanged += (_, _) => Change(t => t with { On = _on.IsChecked == true });
        ToolTip.SetTip(_on, T("Ändert nur, was du hörst. Dateien, Kopien und die Seite im Browser bleiben unverändert. Hebst du etwas an, wird alles so viel leiser, dass nichts übersteuert."));
        Zugang.Benenne(_on, T("Equalizer"));
        Zugang.Benenne(_preset, T("Klangvorlage"));
        _preset.SelectionChanged += (_, _) =>
        {
            if (_showing || _preset.SelectedIndex < 0) return;
            var id = _presets[_preset.SelectedIndex].Id;
            // Wer eine Vorlage wählt, will sie auch hören.
            Change(t => t with { Preset = id, Bands = t.Find(id)?.Bands ?? t.Bands, On = true });
        };
        _save.Flyout = SaveFlyout();
        _delete.Click += (_, _) => Change(t => t with { Own = [.. t.Own.Where(o => EqualizerSettings.IdOf(o) != t.Preset)], Areas = t.Areas.Where(a => a.Value != t.Preset).ToDictionary(), Preset = "" });
        _byArea.IsCheckedChanged += (_, _) => Change(t => t with { ByArea = _byArea.IsChecked == true });
        ToolTip.SetTip(_byArea, T("Nimmt für jeden Bereich die Vorlage, die du ihm zuordnest. In den DJ-Decks gelten immer die Regler."));
        var places = new Flyout { Placement = PlacementMode.Top };
        places.Opening += (_, _) => places.Content = AreaList();
        _areas.Flyout = places;

        Zugang.Benenne(_count, T("Anzahl der Bänder"));
        ToolTip.SetTip(_count, T("Wenige Bänder sind schnell eingestellt, viele wirken genauer. Der eingestellte Klang bleibt dabei möglichst gleich."));
        _count.SelectionChanged += (_, _) => { if (_count.SelectedIndex >= 0) Change(t => t.With(EqualizerSettings.Layouts[_count.SelectedIndex]) ?? t); };
        var pitches = new Flyout { Placement = PlacementMode.Top };
        pitches.Opening += (_, _) => pitches.Content = PitchList(pitches);
        _pitches.Flyout = pitches;

        var meterBody = new StackPanel { Spacing = 6, Children = { _view } };
        var tools = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Children = { _on, _preset, _save, _delete, _byArea, _areas, _count, _pitches } };
        var equalizerBody = new StackPanel { Spacing = 8, Children = { tools, _sliders } };
        _meterRow = Row(T("Anzeige zur Musik"), _kind, meterBody, () => _model.MeterOpen, open => _model.MeterOpen = open);
        _equalizerRow = Row(T("Equalizer"), _state, equalizerBody, () => _model.EqualizerOpen, open => _model.EqualizerOpen = open);
        // Das Häkchen gehört zu keiner der beiden Zeilen und bleibt auch ohne sie.
        _same.HorizontalAlignment = HorizontalAlignment.Right;
        _same.VerticalAlignment = VerticalAlignment.Top;
        // Auf niedrigen Fenstern lässt sich dieser Teil rollen, damit die Alben Platz behalten.
        var scroll = new ScrollViewer { Content = _below };
        (_leftEdge, _rightEdge) = (new(false), new(true));
        var border = new Border { BorderThickness = new(0, 1, 0, 0), Child = scroll };
        border.Bind(Border.BackgroundProperty, border.GetResourceObservable("SystemControlBackgroundChromeMediumLowBrush"));
        border.Bind(Border.BorderBrushProperty, border.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
        Content = border;
        Put(SoundPlace.Below, SoundPlace.Below);
        AttachedToVisualTree += (_, _) => { _model.PlayerChanged += Show; Show(); };
        DetachedFromVisualTree += (_, _) => _model.PlayerChanged -= Show;
        Show();
    }

    /// <summary>Stellt beide dorthin, wo sie laut Einstellungen hingehören. Bleibt für die Alben zu wenig Platz, stehen sie doch unten.</summary>
    /// <param name="room">So breit dürfen die Ränder zusammen sein.</param>
    public void Arrange(double room)
    {
        var s = _model.Settings;
        var meter = s.Shows("player.meter") ? s.MeterPlace : SoundPlace.Below;
        var equalizer = s.Shows("player.equalizer") ? s.EqualizerPlace : SoundPlace.Below;
        double Needed()
        {
            double Of(SoundPlace place) => meter != place && equalizer != place ? 0 : meter == place && _model.MeterOpen || equalizer == place && _model.EqualizerOpen ? Edge.Wide : Region.Strip;
            return Of(SoundPlace.Left) + Of(SoundPlace.Right);
        }
        if (Needed() > room && meter != equalizer) equalizer = SoundPlace.Below;
        if (Needed() > room) (meter, equalizer) = (SoundPlace.Below, SoundPlace.Below);
        if (!_placed || _places != (meter, equalizer)) Put(meter, equalizer);
        _leftEdge.Show();
        _rightEdge.Show();
    }

    private void Put(SoundPlace meter, SoundPlace equalizer)
    {
        (_placed, _places) = (true, (meter, equalizer));
        foreach (var box in new Panel[] { _below, _shared, _leftEdge.Rows, _rightEdge.Rows }) box.Children.Clear();
        _leftEdge.Strips.Clear();
        _rightEdge.Strips.Clear();
        void Add(SoundPlace place, StackPanel row, string title, Func<bool> opened, Action open)
        {
            var edge = place == SoundPlace.Left ? _leftEdge : _rightEdge;
            edge.Rows.Children.Add(row);
            edge.Strips.Add((title, opened, () => { open(); Show(); }));
        }
        // Am Rand steht die Auswahl unter der Überschrift, sonst reicht die Breite nicht.
        foreach (var (side, place) in new (Control, SoundPlace)[] { (_kind, meter), (_state, equalizer) })
        {
            Grid.SetRow(side, place == SoundPlace.Below ? 0 : 1);
            Grid.SetColumn(side, place == SoundPlace.Below ? 1 : 0);
            Grid.SetColumnSpan(side, place == SoundPlace.Below ? 1 : 2);
        }
        if (meter == SoundPlace.Below) _below.Children.Add(_meterRow);
        else Add(meter, _meterRow, T("Anzeige zur Musik"), () => _model.MeterOpen, () => _model.MeterOpen = true);
        if (equalizer == SoundPlace.Below) _shared.Children.Add(_equalizerRow);
        else Add(equalizer, _equalizerRow, T("Equalizer"), () => _model.EqualizerOpen, () => _model.EqualizerOpen = true);
        // Das Häkchen steht neben dem Equalizer, und ohne etwas anderes unten geht es mit ihm an den Rand.
        var alone = meter != SoundPlace.Below && equalizer != SoundPlace.Below;
        _same.HorizontalAlignment = alone ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        if (alone) (equalizer == SoundPlace.Left ? _leftEdge : _rightEdge).Rows.Children.Add(_same);
        else
        {
            _shared.Children.Add(_same);
            _below.Children.Add(_shared);
        }
        if (_upright == (equalizer != SoundPlace.Below)) return;
        _upright = !_upright;
        _centers = [];
        Show();
    }

    /// <summary>Ein Rand des Fensters. Ist dort alles eingeklappt, bleibt ein schmaler Streifen zum Anklicken.</summary>
    private sealed class Edge : Border
    {
        public static double Wide => 290 * Math.Min(1.5, Look.TextScale);
        public readonly StackPanel Rows = new() { Spacing = 10, Margin = new(12, 10) };
        public readonly List<(string Title, Func<bool> Opened, Action Open)> Strips = [];
        private readonly ScrollViewer _scroll;
        private readonly Grid _strip = new();

        public Edge(bool right)
        {
            _scroll = new() { Content = Rows };
            Child = new Panel { Children = { _scroll, _strip } };
            BorderThickness = right ? new(1, 0, 0, 0) : new(0, 0, 1, 0);
            Bind(BackgroundProperty, this.GetResourceObservable("SystemControlBackgroundChromeMediumLowBrush"));
            Bind(BorderBrushProperty, this.GetResourceObservable("SystemControlForegroundBaseMediumLowBrush"));
            IsVisible = false;
        }

        public void Show()
        {
            IsVisible = Strips.Count > 0;
            var open = Strips.Any(s => s.Opened());
            (_scroll.IsVisible, _strip.IsVisible, Width) = (open, !open, open ? Wide : Region.Strip);
            var names = string.Join('\n', Strips.Select(s => s.Title));
            if (Equals(_strip.Tag, names)) return;
            _strip.Tag = names;
            _strip.Children.Clear();
            _strip.RowDefinitions = new(string.Join(',', Strips.Select(_ => "*")));
            foreach (var (s, i) in Strips.Select((s, i) => (s, i)))
            {
                var text = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new PathIcon { Width = 12, Height = 12, Data = Geometry.Parse("M4,16 L20,16 L12,8 Z") }, new TextBlock { Text = s.Title, FontWeight = FontWeight.SemiBold } } };
                var button = new Button { Content = new LayoutTransformControl { LayoutTransform = new RotateTransform(90), Child = text }, MinWidth = 0, Padding = new(3, 8), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Top };
                Zugang.Benenne(button, $"{s.Title}: {T("Ausklappen")}");
                ToolTip.SetTip(button, $"{s.Title}: {T("Ausklappen")}");
                button.Click += (_, _) => s.Open();
                Grid.SetRow(button, i);
                _strip.Children.Add(button);
            }
        }
    }

    /// <summary>Etwas ist auf- oder zugeklappt, die Ränder brauchen vielleicht mehr oder weniger Platz.</summary>
    public event Action? Turned;

    private StackPanel Row(string title, Control side, Control body, Func<bool> opened, Action<bool> keep)
    {
        var arrow = new PathIcon { Width = 12, Height = 12 };
        var head = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { arrow, new TextBlock { Text = title, FontWeight = FontWeight.SemiBold } } }, MinHeight = 32, Padding = new(6, 4), Background = Brushes.Transparent, Classes = { "fold" } };
        Grid.SetColumn(side, 1);
        side.HorizontalAlignment = HorizontalAlignment.Left;
        void Turn()
        {
            var open = opened();
            if (_drawn.TryGetValue(body, out var before) && before == open) return;
            (_drawn[body], body.IsVisible) = (open, open);
            arrow.Data = Geometry.Parse(body.IsVisible ? Opened : Closed);
            var what = open ? T("Einklappen") : T("Ausklappen");
            ToolTip.SetTip(head, what);
            Zugang.Benenne(head, $"{title}: {what}");
            if (side == _kind) _kind.IsVisible = body.IsVisible;
            Turned?.Invoke();
        }
        Turn();
        _turns += Turn;
        head.Click += (_, _) => { keep(!opened()); Show(); };
        return new() { Spacing = 6, Children = { new Grid { ColumnDefinitions = new("Auto,*"), RowDefinitions = new("Auto,Auto"), ColumnSpacing = 12, Children = { head, side } }, body } };
    }

    private void Change(Func<EqualizerSettings, EqualizerSettings> how)
    {
        if (_showing) return;
        _model.SetTone(how(_player.Tone));
        Show();
    }

    private void Show()
    {
        _showing = true;
        var (tone, settings) = (_player.Tone, _model.Settings);
        _turns();
        (_meterRow.IsVisible, _equalizerRow.IsVisible, _same.IsVisible) = (settings.Shows("player.meter"), settings.Shows("player.equalizer"), settings.Shows("player.same"));
        IsVisible = _below.Children.Any(c => c == _shared ? _shared.Children.Any(x => x.IsVisible) : c.IsVisible);
        _count.SelectedIndex = Array.FindIndex(EqualizerSettings.Layouts, l => l.Length == tone.Centers.Length);
        _same.IsChecked = _player.SameLoudness;
        _on.IsChecked = tone.On;
        _byArea.IsChecked = tone.ByArea;
        _areas.IsVisible = tone.ByArea;
        var presets = tone.Presets();
        if (!presets.SequenceEqual(_presets)) { _presets = presets; _preset.ItemsSource = presets.Select(p => p.Name).ToArray(); }
        _preset.SelectedIndex = presets.FindIndex(p => p.Id == tone.Preset);
        _delete.IsVisible = tone.Own.Any(o => EqualizerSettings.IdOf(o) == tone.Preset);
        if (!_centers.AsSpan().SequenceEqual(tone.Centers)) Build(tone.Centers);
        for (var i = 0; i < _bands.Count; i++)
        {
            var (bar, value) = _bands[i];
            bar.Value = tone.Bands[i];
            value.Text = Level(tone.Bands[i]);
        }
        // Mit „Passend zum Bereich“ gilt für das laufende Stück vielleicht eine andere Vorlage.
        var area = _player.State.Current?.Area;
        var used = tone.On && tone.ByArea && area != null && tone.Areas.TryGetValue(area.Id, out var id) && tone.Find(id) != null ? id : tone.Preset;
        _state.Text = !tone.On ? T("aus") : presets.Find(p => p.Id == used).Name ?? T("Selbst eingestellt");
        _showing = false;
    }

    private readonly Dictionary<Control, bool> _drawn = [];

    /// <summary>Die Mitte jedes Bandes zum Eintippen. Beim Übernehmen werden sie der Größe nach geordnet.</summary>
    private Control PitchList(Flyout flyout)
    {
        var fields = new WrapPanel { ItemSpacing = 8, LineSpacing = 8 };
        foreach (var (center, n) in _player.Tone.Centers.Select((c, i) => (c, i)))
        {
            var box = new NumericUpDown { Minimum = 20, Maximum = 20000, Increment = 10, FormatString = "0.##", Value = (decimal)center, Width = 130 };
            Zugang.Benenne(box, $"{n + 1}: {MeterView.Hertz(center)}");
            fields.Children.Add(box);
        }
        var usual = new Button { Content = T("Standardwerte") };
        usual.Click += (_, _) => { flyout.Hide(); Change(t => t.With(EqualizerSettings.Layouts.FirstOrDefault(l => l.Length == t.Centers.Length) ?? EqualizerSettings.Usual) ?? t); };
        var ok = new Button { Content = T("Übernehmen"), Classes = { "accent" }, IsDefault = true };
        ok.Click += (_, _) => { flyout.Hide(); Change(t => t.With(fields.Children.Cast<NumericUpDown>().Select(b => (double)(b.Value ?? 0)).Where(c => c > 0)) ?? t); };
        return new StackPanel
        {
            Spacing = 10, MaxWidth = 420,
            Children = { new TextBlock { Text = T("Mitte jedes Bandes in Hertz, von 20 bis 20 000. Ein leeres Feld lässt das Band weg."), TextWrapping = TextWrapping.Wrap }, new ScrollViewer { MaxHeight = 320, Content = fields },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { usual, ok } } },
        };
    }

    private static string Level(double value) => value.ToString("+0.#;-0.#;0", System.Globalization.CultureInfo.CurrentCulture);

    private void Build(double[] centers)
    {
        _centers = centers;
        _bands.Clear();
        _sliders.Children.Clear();
        var each = string.Join(',', centers.Select(_ => _upright ? "Auto" : "*"));
        // Am Rand liegen die Regler untereinander, tiefe Töne oben.
        _sliders.ColumnDefinitions = new(_upright ? "Auto,*,Auto" : each);
        _sliders.RowDefinitions = new(_upright ? each : "Auto,110,Auto");
        _sliders.ColumnSpacing = _upright ? 8 : 0;
        for (var i = 0; i < centers.Length; i++)
        {
            var band = i;
            var bar = new Slider { Orientation = _upright ? Orientation.Horizontal : Orientation.Vertical, Minimum = -EqualizerSettings.Most, Maximum = EqualizerSettings.Most, SmallChange = 0.5, LargeChange = 3, TickFrequency = 0.5, IsSnapToTickEnabled = true, HorizontalAlignment = _upright ? HorizontalAlignment.Stretch : HorizontalAlignment.Center };
            var value = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 };
            var pitch = new TextBlock { Text = _upright || centers.Length <= 10 ? MeterView.Hertz(centers[i]) : MeterView.Pitch(centers[i]), HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 };
            Zugang.Benenne(bar, MeterView.Hertz(centers[i]));
            bar.ValueChanged += (_, _) => Change(t => t with { Preset = "", Bands = [.. t.Bands.Select((b, n) => n == band ? Math.Round(bar.Value, 1) : b)] });
            // Doppelklick stellt das Band auf null.
            bar.DoubleTapped += (_, _) => bar.Value = 0;
            if (_upright)
            {
                (value.MinWidth, value.TextAlignment) = (32, TextAlignment.Right);
                (value.VerticalAlignment, pitch.VerticalAlignment, pitch.HorizontalAlignment) = (VerticalAlignment.Center, VerticalAlignment.Center, HorizontalAlignment.Right);
            }
            foreach (var (c, n) in new (Control, int)[] { (_upright ? pitch : value, 0), (bar, 1), (_upright ? value : pitch, 2) })
            {
                Grid.SetRow(c, _upright ? i : n);
                Grid.SetColumn(c, _upright ? n : i);
                _sliders.Children.Add(c);
            }
            _bands.Add((bar, value));
        }
    }

    private Flyout SaveFlyout()
    {
        var name = new TextBox { Width = 220, MaxLength = 40, PlaceholderText = T("Name der Vorlage") };
        var ok = new Button { Content = T("Speichern"), Classes = { "accent" }, IsDefault = true, IsEnabled = false };
        var flyout = new Flyout { Placement = PlacementMode.Top, Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { name, ok } } };
        Zugang.Benenne(name, T("Name der Vorlage"));
        name.TextChanged += (_, _) => ok.IsEnabled = !string.IsNullOrWhiteSpace(name.Text);
        flyout.Opened += (_, _) => { name.Text = _player.Tone.Own.FirstOrDefault(o => EqualizerSettings.IdOf(o) == _player.Tone.Preset)?.Name ?? ""; name.Focus(); };
        ok.Click += (_, _) =>
        {
            // Derselbe Name ersetzt die alte Vorlage.
            var own = new SoundPreset(name.Text!.Trim(), _player.Tone.Centers, _player.Tone.Bands);
            Change(t => t with { Own = [.. t.Own.Where(o => o.Name != own.Name), own], Preset = EqualizerSettings.IdOf(own) });
            flyout.Hide();
        };
        return flyout;
    }

    private Control AreaList()
    {
        var tone = _player.Tone;
        var list = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 12, RowSpacing = 6 };
        foreach (var area in Areas.All)
        {
            var row = list.RowDefinitions.Count;
            list.RowDefinitions.Add(new(GridLength.Auto));
            var name = new TextBlock { Text = Areas.NameOf(area), VerticalAlignment = VerticalAlignment.Center };
            var box = new ComboBox { MinWidth = 200, ItemsSource = _presets.Select(p => p.Name).Prepend(T("Wie eingestellt")).ToArray(), SelectedIndex = tone.Areas.TryGetValue(area.Id, out var id) ? _presets.FindIndex(p => p.Id == id) + 1 : 0 };
            Zugang.Benenne(box, Areas.NameOf(area));
            box.SelectionChanged += (_, _) => Change(t =>
            {
                var areas = new Dictionary<string, string>(t.Areas);
                if (box.SelectedIndex > 0) areas[area.Id] = _presets[box.SelectedIndex - 1].Id; else areas.Remove(area.Id);
                return t with { Areas = areas };
            });
            Grid.SetRow(name, row);
            Grid.SetRow(box, row);
            Grid.SetColumn(box, 1);
            list.Children.Add(name);
            list.Children.Add(box);
        }
        return new ScrollViewer { MaxHeight = 360, Content = list };
    }
}
