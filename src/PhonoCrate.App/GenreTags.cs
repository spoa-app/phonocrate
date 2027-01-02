using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Das Feld für die Genres. Jedes steht als Schildchen da, das erste ist das Hauptgenre. Gespeichert wird wie sonst mit Strichpunkt, ein Komma gehört zum Namen.</summary>
public sealed class GenreTags : StackPanel
{
    /// <summary>Null heißt: In jedem Album bleibt das Genre, wie es ist.</summary>
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<GenreTags, string?>(nameof(Text), "", defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> IsReadOnlyProperty = AvaloniaProperty.Register<GenreTags, bool>(nameof(IsReadOnly));
    /// <summary>Genres der Sammlung, die häufigsten zuerst.</summary>
    public static readonly StyledProperty<IReadOnlyList<string>?> KnownProperty = AvaloniaProperty.Register<GenreTags, IReadOnlyList<string>?>(nameof(Known));
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool IsReadOnly { get => GetValue(IsReadOnlyProperty); set => SetValue(IsReadOnlyProperty, value); }
    public IReadOnlyList<string>? Known { get => GetValue(KnownProperty); set => SetValue(KnownProperty, value); }

    private const int Offers = 5;
    private readonly TextBox _input = new() { MinWidth = 130, MinHeight = 30, BorderThickness = new Thickness(0), Background = Brushes.Transparent, PlaceholderText = T("Genre, dann Enter") };
    private readonly WrapPanel _chips = new() { ItemSpacing = 6, LineSpacing = 4 };
    private readonly WrapPanel _offers = new() { ItemSpacing = 6, LineSpacing = 4 };

    public GenreTags()
    {
        Spacing = 4;
        Zugang.Benenne(_input, T("Genre"));
        var box = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0), Child = _chips };
        box.Bind(Border.BorderBrushProperty, box.GetResourceObservable("TextControlBorderBrush"));
        box.Bind(Border.BackgroundProperty, box.GetResourceObservable("TextControlBackground"));
        // Neben den Schildchen geklickt, geht es mit dem Tippen los.
        box.PointerPressed += (_, e) => { if (e.Source is not TextBox) _input.Focus(); };
        Children.AddRange([box, _offers]);
        _input.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        // Wer auf ein Schildchen oder einen Vorschlag klickt, ist noch beim Ausfüllen. Sonst wäre der Knopf unter der Maus schon ausgetauscht.
        _input.LostFocus += (_, e) => { if (e.NewFocusedElement is not Visual to || !this.IsVisualAncestorOf(to)) Commit(); };
        _input.TextChanged += (_, _) => { if (_input.Text?.Contains(';') == true) Commit(); else ShowOffers(); };
        Show();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_input == null) return;
        if (e.Property == TextProperty || e.Property == IsReadOnlyProperty) Show();
        else if (e.Property == KnownProperty) ShowOffers();
    }

    private List<string> Now => Areas.Genres(Text ?? "");

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(_input.Text)) { e.Handled = true; Commit(); }
        else if (e.Key == Key.Back && string.IsNullOrEmpty(_input.Text) && Now is { Count: > 0 } now && !IsReadOnly) { e.Handled = true; Set(now.SkipLast(1)); }
    }

    /// <summary>Übernimmt, was noch im Eingabefeld steht.</summary>
    public void Commit()
    {
        if (_input.Text is not { Length: > 0 } text) return;
        _input.Text = "";
        if (!string.IsNullOrWhiteSpace(text)) Set(Now.Concat(Areas.Genres(text)));
    }

    private void Set(IEnumerable<string> genres) => SetCurrentValue(TextProperty, string.Join("; ", genres.DistinctBy(g => g, StringComparer.CurrentCultureIgnoreCase)));

    private void Show()
    {
        // Das Eingabefeld bleibt dasselbe, sonst verlöre es beim Hinzufügen den Fokus.
        while (_chips.Children.Count > 0 && _chips.Children[0] != _input) _chips.Children.RemoveAt(0);
        if (_chips.Children.Count == 0) _chips.Children.Add(_input);
        _input.IsVisible = !IsReadOnly;
        var now = Now;
        var chips = Text == null ? [Chip(T("‹beibehalten›"), false, null, () => Set([]))]
            : now.Select((g, n) => Chip(g, n == 0, n == 0 ? null : () => Set(now.Where(x => x != g).Prepend(g)), () => Set(now.Where(x => x != g)))).ToList();
        _chips.Children.InsertRange(0, chips);
        ShowOffers();
    }

    private Control Chip(string genre, bool main, Action? first, Action remove)
    {
        var name = Look(new Button { Content = new TextBlock { Text = genre, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 }, CornerRadius = new CornerRadius(12, 0, 0, 12), Padding = new Thickness(10, 2, 4, 2) }, main);
        Zugang.Benenne(name, main ? $"{genre}, {T("Hauptgenre")}" : genre);
        ToolTip.SetTip(name, main ? T("Hauptgenre") : first != null ? T("Nach vorn stellen, als Hauptgenre") : null);
        name.Focusable = first != null && !IsReadOnly;
        name.Click += (_, _) => { if (first == null || IsReadOnly) return; first(); _input.Focus(); };
        var gone = Look(new Button { Content = "✕", CornerRadius = new CornerRadius(0, 12, 12, 0), Padding = new Thickness(4, 2, 8, 2), IsVisible = !IsReadOnly }, main);
        if (IsReadOnly) (name.CornerRadius, name.Padding) = (new CornerRadius(12), new Thickness(10, 2));
        Zugang.Benenne(gone, $"{T("Entfernen")}: {genre}");
        ToolTip.SetTip(gone, T("Entfernen"));
        gone.Click += (_, _) => { remove(); _input.Focus(); };
        return new StackPanel { Margin = new Thickness(0, 3), Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { name, gone } };
    }

    private static Button Look(Button b, bool main)
    {
        (b.VerticalAlignment, b.BorderThickness) = (VerticalAlignment.Stretch, new Thickness(0));
        if (main) b.Classes.Add("accent");
        return b;
    }

    private void ShowOffers()
    {
        _offers.Children.Clear();
        var (typed, now) = ((_input.Text ?? "").Trim(), Now);
        if (!IsReadOnly && Text != null && Known is { } known)
            foreach (var g in known.Where(g => !now.Contains(g, StringComparer.CurrentCultureIgnoreCase) && g.Contains(typed, StringComparison.CurrentCultureIgnoreCase)).Take(Offers))
            {
                var offer = new Button { Content = new TextBlock { Text = $"+ {g}" }, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 2) };
                Zugang.Benenne(offer, $"{T("Hinzufügen")}: {g}");
                offer.Click += (_, _) => { _input.Text = ""; Set(Now.Append(g)); _input.Focus(); };
                _offers.Children.Add(offer);
            }
        _offers.IsVisible = _offers.Children.Count > 0;
    }

    /// <summary>Die Genres der Sammlung, die häufigsten zuerst.</summary>
    public static List<string> Of(Collection? collection) => [.. (collection?.Items ?? []).SelectMany(i => Areas.Genres(i.Album.Genre)).GroupBy(g => g, StringComparer.CurrentCultureIgnoreCase)
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase).Select(g => g.Key)];

    /// <summary>Ein Schildchen zum Anklicken, das nichts ändert.</summary>
    public static Button Link(string genre, Action open)
    {
        var b = new Button { Content = new TextBlock { Text = genre }, CornerRadius = new CornerRadius(12), Padding = new Thickness(10, 2) };
        Zugang.Benenne(b, $"{T("Genre")}: {genre}");
        ToolTip.SetTip(b, T("Zeigt alle Alben mit diesem Genre"));
        b.Click += (_, _) => open();
        return b;
    }
}
