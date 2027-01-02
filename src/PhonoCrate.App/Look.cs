using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Microsoft.Win32;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Lesbare Farben, auch mit den Kontrastdesigns von Windows, und die Textgröße aus den Windows-Einstellungen.</summary>
public static class Look
{
    /// <summary>Die Farben eines Kontrastdesigns.</summary>
    public sealed record Contrast(Color Window, Color Text, Color Highlight, Color HighlightText, Color Button, Color ButtonText, Color Disabled);

    /// <summary>Das Blau von PhonoCrate. Die Akzentfarbe von Windows ist oft ein Grau, darin fallen die wichtigen Knöpfe nicht auf.</summary>
    private static readonly Color Blue = Color.FromRgb(0, 99, 184);
    private static ResourceDictionary? _own;
    private static Styles? _borders;

    /// <summary>Textgröße in Windows, 1 bis 2,25.</summary>
    public static double TextScale { get; set; } = 1;

    public static void Start(Application app)
    {
        if (OperatingSystem.IsWindows() && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", null) is int percent) TextScale = Math.Clamp(percent / 100.0, 1, 2.25);
        if (app.PlatformSettings is { } platform)
        {
            Apply(app, platform.GetColorValues());
            platform.ColorValuesChanged += (_, values) => Apply(app, values);
        }
        // Das Menü der Textfelder wäre sonst englisch.
        foreach (var (key, text) in new[] { ("Cut", T("Ausschneiden")), ("Copy", T("Kopieren")), ("Paste", T("Einfügen")) }) app.Resources[$"StringTextFlyout{key}Text"] = text;
        CopyText.EverywhereElse();
        Window.WindowOpenedEvent.AddClassHandler<Window>((w, _) =>
        {
            w.FlowDirection = Texts.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Enlarge(w);
        });
        // Beim Eingabefeld nur der Text darin, damit Rand und Pfeil an ihrem Platz bleiben.
        TextPresenter.TextProperty.Changed.AddClassHandler<TextPresenter>((text, _) => Direct(text, text.Text, TextPresenter.TextAlignmentProperty));
        SelectableTextBlock.CopyingToClipboardEvent.AddClassHandler<SelectableTextBlock>((block, e) =>
        {
            if (!Texts.RightToLeft || TopLevel.GetTopLevel(block)?.Clipboard is not { } clipboard) return;
            e.Handled = true;
            _ = clipboard.SetTextAsync(Texts.Plain(block.SelectedText));
        });
        TextBlock.TextProperty.Changed.AddClassHandler<TextBlock>((block, _) => Direct(block, block.Text, TextBlock.TextAlignmentProperty));
    }

    /// <summary>In einem Fenster von rechts nach links laufen Pfade, Namensmuster und lateinische Titel trotzdem von links nach rechts, sonst wandern ihre Satzzeichen. Am rechten Rand stehen sie weiter.</summary>
    private static void Direct(Control c, string? text, StyledProperty<TextAlignment> alignment)
    {
        if (!Texts.RightToLeft || c.GetValue(alignment) == TextAlignment.Center) return;
        if (text != null && Texts.RunsLeftToRight(text))
        {
            c.FlowDirection = FlowDirection.LeftToRight;
            c.SetValue(alignment, TextAlignment.Right);
        }
        else if (c.IsSet(Visual.FlowDirectionProperty))
        {
            c.ClearValue(Visual.FlowDirectionProperty);
            c.ClearValue(alignment);
        }
    }

    private static void Apply(Application app, PlatformColorValues values) =>
        Apply(app, Blue, values.ContrastPreference == ColorContrastPreference.High && OperatingSystem.IsWindows() ? FromWindows() : null);

    /// <param name="contrast">Null für die normalen Farben.</param>
    public static void Apply(Application app, Color accent, Contrast? contrast)
    {
        if (_own != null) app.Resources.MergedDictionaries.Remove(_own);
        if (_borders != null) app.Styles.Remove(_borders);
        (_own, _borders) = (new ResourceDictionary(), null);
        _own["TipFontSize"] = 12 * TextScale;
        var palettes = app.Styles.OfType<FluentTheme>().First().Palettes;
        palettes.Clear();
        if (contrast == null)
        {
            app.RequestedThemeVariant = ThemeVariant.Default;
            _own["HintOpacity"] = 0.75;
            // Zart genug für normalen Text darauf, im hellen und im dunklen Design.
            _own["GoodBrush"] = new SolidColorBrush(Color.FromArgb(52, 40, 170, 80));
            // Läuft, kommt als Nächstes, danach und als Drittes.
            foreach (var (variant, strong) in new[] { (ThemeVariant.Light, 1.0), (ThemeVariant.Dark, 0.5) })
            {
                var colors = new ResourceDictionary();
                foreach (var (name, alpha, color) in new[] { ("Running", 110, Color.FromRgb(40, 180, 80)), ("Next1", 110, Color.FromRgb(255, 235, 80)), ("Next2", 150, Color.FromRgb(245, 190, 30)), ("Next3", 110, Color.FromRgb(255, 140, 50)) })
                    colors[name + "Brush"] = new SolidColorBrush(Color.FromArgb((byte)(alpha * strong), color.R, color.G, color.B));
                _own.ThemeDictionaries[variant] = colors;
            }
            foreach (var (variant, text) in new[] { (ThemeVariant.Light, Color.FromRgb(90, 90, 90)), (ThemeVariant.Dark, Color.FromRgb(175, 175, 175)) })
                Fill((ResourceDictionary)_own.ThemeDictionaries[variant], ["TextControlPlaceholderForeground", "ComboBoxPlaceHolderForeground"], text);
            while (Ratio(accent, Colors.White) < 5) accent = Mix(accent, Colors.Black, 0.05);
            // Regler und Markierungen, im dunklen Design etwas heller.
            palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = accent };
            palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = Mix(accent, Colors.White, 0.1) };
            Pair(["AccentButton", "ToggleButton*Checked"], accent, Colors.White, accent);
            foreach (var state in new[] { "PointerOver", "Pressed" })
            {
                var darker = Mix(accent, Colors.Black, state == "Pressed" ? 0.3 : 0.15);
                Pair([$"AccentButton*{state}", $"ToggleButton*Checked{state}"], darker, Colors.White, darker);
            }
        }
        else UseContrast(app, palettes, contrast);
        app.Resources.MergedDictionaries.Add(_own);
        if (_borders != null) app.Styles.Add(_borders);
    }

    /// <summary>Leichtes Grün für die beste Wahl. Was es bedeutet, steht immer auch als Text dabei, Kontrastdesigns behalten ihre Farben.</summary>
    public static void Good(Border box) => box.Bind(Border.BackgroundProperty, box.GetResourceObservable("GoodBrush"));

    private static void UseContrast(Application app, IDictionary<ThemeVariant, ColorPaletteResources> palettes, Contrast c)
    {
        var variant = Light(c.Window) > 0.5 ? ThemeVariant.Light : ThemeVariant.Dark;
        app.RequestedThemeVariant = variant;
        palettes[variant] = new ColorPaletteResources
        {
            Accent = c.Highlight, RegionColor = c.Window, ErrorText = c.Text,
            BaseHigh = c.Text, BaseMediumHigh = c.Text, BaseMedium = c.Text, BaseMediumLow = c.Disabled, BaseLow = c.Window,
            AltHigh = c.Window, AltMediumHigh = c.Window, AltMedium = c.Window, AltMediumLow = c.Window, AltLow = c.Window,
            ListLow = c.Window, ListMedium = c.Window,
            ChromeHigh = c.Text, ChromeMedium = c.Window, ChromeMediumLow = c.Window, ChromeLow = c.Window, ChromeAltLow = c.Text,
            ChromeDisabledHigh = c.Disabled, ChromeDisabledLow = c.Disabled, ChromeGray = c.Disabled, ChromeWhite = c.HighlightText,
            ChromeBlackHigh = c.Window, ChromeBlackMedium = c.Window, ChromeBlackMediumLow = c.Window, ChromeBlackLow = c.Window,
        };
        _own!["HintOpacity"] = 1.0;
        foreach (var name in new[] { "Good", "Running", "Next1", "Next2", "Next3" }) _own[name + "Brush"] = Brushes.Transparent;
        Fill(_own, ["TextControlPlaceholderForeground", "ComboBoxPlaceHolderForeground"], c.Text);
        _own["ButtonBorderThemeThickness"] = _own["ToggleButtonBorderThemeThickness"] = new Thickness(1);
        Pair(["Button", "AccentButton", "ToggleButton"], c.Button, c.ButtonText, c.ButtonText);
        Pair(["Button*Disabled", "AccentButton*Disabled", "ToggleButton*Disabled", "ToggleButton*CheckedDisabled", "ComboBox*Disabled", "TextControl*Disabled"], c.Window, c.Disabled, c.Disabled);
        Pair(["ComboBox", "ComboBoxItem", "TextControl", "TextControl*PointerOver", "TextControl*Focused"], c.Window, c.Text, c.Text);
        // Was gewählt ist oder unter der Maus liegt, bekommt immer das Farbpaar für Hervorgehobenes.
        Pair(["Button*PointerOver", "Button*Pressed", "AccentButton*PointerOver", "AccentButton*Pressed", "ToggleButton*PointerOver", "ToggleButton*Pressed",
            "ToggleButton*Checked", "ToggleButton*CheckedPointerOver", "ToggleButton*CheckedPressed", "ComboBox*PointerOver", "ComboBox*Pressed",
            "ComboBoxItem*PointerOver", "ComboBoxItem*Pressed", "ComboBoxItem*Selected", "ComboBoxItem*SelectedPointerOver", "ComboBoxItem*SelectedPressed",
            "MenuFlyoutItem*PointerOver", "MenuFlyoutItem*Pressed"], c.Highlight, c.HighlightText, c.HighlightText);
        Fill(_own, ["SliderTrackFill", "SliderThumbBackground"], c.Text);
        foreach (var state in new[] { "Unselected", "UnselectedPointerOver", "UnselectedPressed" }) _own[$"TabItemHeaderForeground{state}"] = new SolidColorBrush(c.Text);

        _borders = [];
        Style List(Func<Selector?, Selector> state) => new(x => state(x.OfType<ListBoxItem>()).Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>())
        {
            Setters = { new Setter(Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, new SolidColorBrush(c.Highlight)), new Setter(Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, new SolidColorBrush(c.HighlightText)) },
        };
        _borders.Add(List(x => x!.Class(":selected")));
        _borders.Add(List(x => x!.Class(":pointerover")));
        _borders.Add(new Style(x => x.OfType<ProgressBar>()) { Setters = { new Setter(ProgressBar.BorderBrushProperty, new SolidColorBrush(c.Text)), new Setter(ProgressBar.BorderThicknessProperty, new Thickness(1)), new Setter(ProgressBar.MinHeightProperty, 8.0) } });
    }

    /// <summary>„Button*Pressed“ steht für ButtonBackgroundPressed, ButtonForegroundPressed und ButtonBorderBrushPressed.</summary>
    private static void Pair(string[] names, Color background, Color text, Color border)
    {
        foreach (var name in names)
        {
            var (control, state) = name.Split('*') is [var a, var b] ? (a, b) : (name, "");
            _own![$"{control}Background{state}"] = new SolidColorBrush(background);
            _own[$"{control}Foreground{state}"] = new SolidColorBrush(text);
            _own[$"{control}BorderBrush{state}"] = new SolidColorBrush(border);
        }
    }

    private static ResourceDictionary Fill(ResourceDictionary target, string[] names, Color color)
    {
        foreach (var name in names)
            foreach (var state in new[] { "", "PointerOver", "Pressed", "Focused", "FocusedPressed" }) target[name + state] = new SolidColorBrush(color);
        return target;
    }

    private static Color Mix(Color a, Color b, double part) => Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));

    /// <summary>Helligkeit nach WCAG.</summary>
    private static double Light(Color c)
    {
        static double Part(byte v) => v / 255.0 is var x && x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
    }

    /// <summary>Kontrast nach WCAG, 1 bis 21. Für Text sind mindestens 4,5 gefordert.</summary>
    public static double Ratio(Color a, Color b) => (Math.Max(Light(a), Light(b)) + 0.05) / (Math.Min(Light(a), Light(b)) + 0.05);

    [DllImport("user32.dll")]
    private static extern uint GetSysColor(int index);

    private static Contrast FromWindows()
    {
        static Color Get(int index) => GetSysColor(index) is var c ? Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16)) : default;
        return new(Get(5), Get(8), Get(13), Get(14), Get(15), Get(18), Get(17));
    }

    /// <summary>Die Größe beim Öffnen, auf kleinen Bildschirmen so, dass alles darauf passt.</summary>
    public static void Size(Window window, double width, double height)
    {
        var screen = window.Screens.Primary ?? window.Screens.All.FirstOrDefault();
        var space = screen is { } s ? s.WorkingArea.Size.ToSize(s.Scaling) : new Size(width, height) / 0.9;
        window.Width = Math.Max(window.MinWidth, Math.Min(width, space.Width * 0.95));
        window.Height = Math.Max(window.MinHeight, Math.Min(height, space.Height * 0.9));
    }

    /// <summary>Vergrößert den Inhalt wie in Windows eingestellt. Passt er nicht mehr auf den Bildschirm, lässt er sich rollen.</summary>
    private static void Enlarge(Window window)
    {
        if (TextScale <= 1 || window.Content is not Control content) return;
        var scale = TextScale;
        var least = new Size(window.MinWidth, window.MinHeight);
        var screen = window.Screens.ScreenFromWindow(window) is { } s ? s.WorkingArea.Size.ToSize(s.Scaling) : new Size(1920, 1040);
        window.Content = null;
        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Content = new LayoutTransformControl { LayoutTransform = new ScaleTransform(scale, scale), Child = content },
        };
        window.Content = scroll;
        if (window.SizeToContent != SizeToContent.Manual) return;
        void Fit()
        {
            var margin = content.Margin;
            content.Width = Math.Max(least.Width, (window.ClientSize.Width - 2) / scale) - margin.Left - margin.Right;
            content.Height = Math.Max(least.Height, (window.ClientSize.Height - 2) / scale) - margin.Top - margin.Bottom;
        }
        window.MinWidth = Math.Min(least.Width * scale, screen.Width * 0.6);
        window.MinHeight = Math.Min(least.Height * scale, screen.Height * 0.6);
        window.Width = Math.Min(window.Width * scale, screen.Width * 0.95);
        window.Height = Math.Min(window.Height * scale, screen.Height * 0.9);
        window.PropertyChanged += (_, e) => { if (e.Property == TopLevel.ClientSizeProperty) Fit(); };
        Fit();
    }
}
