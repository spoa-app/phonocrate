using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zeigt, was gerade zu hören ist: zwei Zeiger wie am Tapedeck, Balken über die Tonhöhen oder die Schwingung selbst.</summary>
public sealed class MeterView : Control
{
    /// <summary>Ab hier wird es laut, ab hier wird es knapp. In Dezibel unter Vollaussteuerung, je Balken.</summary>
    private const double Loud = -18, Full = -6;
    /// <summary>Dieser mittlere Pegel steht am Zeiger bei 0, wie bei alten Geräten mit Luft nach oben.</summary>
    private const double Zero = -14;
    /// <summary>Höchster Ausschlag der Kurve: ab der Hälfte laut, ab neun Zehnteln knapp.</summary>
    private const double WaveLoud = 0.5, WaveFull = 0.9;
    private static readonly double[] Lines = [0, Full, Loud, -36, -60], Pitches = [31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 16000], Ticks = [-20, -10, -7, -5, -3, -1, 0, 1, 2, 3];
    private static readonly IBrush Green = new SolidColorBrush(Color.FromRgb(40, 148, 76)), Orange = new SolidColorBrush(Color.FromRgb(200, 112, 0)), Red = new SolidColorBrush(Color.FromRgb(214, 48, 49));

    private readonly Meter _meter;
    private readonly DispatcherTimer _timer;
    private readonly double[] _bars = new double[Meter.Bands], _tops = new double[Meter.Bands];
    private float[] _wave = [];
    private double _left = Meter.Floor, _right = Meter.Floor;
    private bool _still;
    private long _last;

    public MeterKind Kind { get; set { field = value; _still = false; InvalidateVisual(); } }

    public MeterView(Meter meter, MeterKind kind)
    {
        (_meter, Kind) = (meter, kind);
        Array.Fill(_bars, Meter.Floor);
        Array.Fill(_tops, Meter.Floor);
        FlowDirection = FlowDirection.LeftToRight;
        ClipToBounds = true;
        Zugang.Benenne(this, T("Anzeige zur Musik"));
        // Wer in Windows Animationen abschaltet, bekommt nur zweimal in der Sekunde ein neues Bild.
        _timer = new(TimeSpan.FromMilliseconds(Calm ? 500 : 40), DispatcherPriority.Background, (_, _) => Step());
        _timer.Stop();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); _timer.Start(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); _timer.Stop(); }

    private void Step()
    {
        if (!IsEffectivelyVisible || TopLevel.GetTopLevel(this) is Window { WindowState: WindowState.Minimized }) return;
        var now = Environment.TickCount64;
        var seconds = Math.Clamp((now - _last) / 1000.0, 0.01, 0.5);
        _last = now;
        var heard = _meter.Read(Kind);
        // Steht die Musik und sind alle Zeiger unten, wird auch nicht mehr gezeichnet.
        if (heard == null && _still) return;
        // Wie beim Tapedeck braucht der Zeiger 0,3 Sekunden für den vollen Weg.
        var follow = 1 - Math.Exp(-seconds / 0.065);
        _left += ((heard?.Left ?? Meter.Floor) - _left) * follow;
        _right += ((heard?.Right ?? Meter.Floor) - _right) * follow;
        var calm = _left < Meter.Floor + 0.5 && _right < Meter.Floor + 0.5;
        for (var i = 0; i < Meter.Bands; i++)
        {
            var goal = heard is { Spectrum: { Length: > 0 } s } ? s[i] : Meter.Floor;
            _bars[i] = Math.Max(goal, _bars[i] - 50 * seconds);
            _tops[i] = Math.Max(_bars[i], _tops[i] - 12 * seconds);
            calm &= _tops[i] <= Meter.Floor;
        }
        _wave = heard?.Wave ?? [];
        _still = heard == null && calm;
        InvalidateVisual();
    }

    private IBrush Brush(string name) => this.TryFindResource(name, ActualThemeVariant, out var found) && found is IBrush b ? b : Brushes.Gray;
    private IBrush Front => Brush("SystemControlForegroundBaseHighBrush");
    private IBrush Thin => Brush("SystemControlForegroundBaseMediumLowBrush");

    private FormattedText Write(string text, double size = 11) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(GetValue(TextBlock.FontFamilyProperty)), size, Front);

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        context.FillRectangle(Brush("SystemControlBackgroundAltHighBrush"), new Rect(Bounds.Size));
        if (width < 80 || height < 30) return;
        switch (Kind)
        {
            case MeterKind.Spectrum: Spectrum(context, width, height); break;
            case MeterKind.Wave: Wave(context, width, height); break;
            default:
                var each = Math.Min((width - 12) / 2, height * 2.4);
                Needle(context, new Rect(width / 2 - 6 - each, 0, each, height), _left, "L");
                Needle(context, new Rect(width / 2 + 6, 0, each, height), _right, "R");
                break;
        }
    }

    /// <summary>Kurze Schreibweise der Tonhöhe, wie sie auf Geräten steht.</summary>
    public static string Pitch(double hertz) => hertz >= 1000 ? (hertz / 1000).ToString("0.##", CultureInfo.CurrentCulture) + "k" : Math.Floor(hertz).ToString(CultureInfo.CurrentCulture);

    public static string Hertz(double hertz) => hertz >= 1000 ? $"{(hertz / 1000).ToString("0.##", CultureInfo.CurrentCulture)} kHz" : $"{Math.Floor(hertz)} Hz";

    private void Spectrum(DrawingContext context, double width, double height)
    {
        const double left = 34, top = 7, bottom = 18;
        var (wide, high) = (width - left - 8, height - top - bottom);
        double Y(double level) => top + level / Meter.Floor * high;
        var line = new Pen(Thin, 1);
        foreach (var level in Lines)
        {
            var y = Math.Round(Y(level)) + 0.5;
            context.DrawLine(line, new(left, y), new(width - 8, y));
            if (high < 60 && (level == Full || level == -36)) continue;
            var text = Write(level == 0 ? "0 dB" : $"{level:0}");
            context.DrawText(text, new(left - 5 - text.Width, y - text.Height / 2));
        }
        var each = wide / Meter.Bands;
        for (var i = 0; i < Meter.Bands; i++)
        {
            var (x, w) = (left + i * each + 1, Math.Max(1, each - 2));
            void Part(double from, double to, IBrush brush) { if (_bars[i] > from) { var y = Y(Math.Min(to, _bars[i])); context.FillRectangle(brush, new Rect(x, y, w, Y(from) - y)); } }
            Part(Meter.Floor, Loud, Green);
            Part(Loud, Full, Orange);
            Part(Full, 0, Red);
            if (_tops[i] > Meter.Floor) context.FillRectangle(Front, new Rect(x, Y(_tops[i]) - 1, w, 1.5));
        }
        foreach (var pitch in Pitches)
        {
            var x = left + (16.5 + 3 * Math.Log2(pitch / 1000)) * each;
            var text = Write(wide > 600 ? Hertz(pitch) : Pitch(pitch));
            context.DrawText(text, new(Math.Min(x - text.Width / 2, width - text.Width), height - text.Height - 1));
        }
    }

    private void Needle(DrawingContext context, Rect box, double level, string name)
    {
        // Der Drehpunkt liegt unter dem Rand, sichtbar ist nur der obere Teil des Bogens.
        var half = Math.PI / 4;
        var radius = Math.Min(box.Width / 2 / Math.Sin(half) - 10, box.Height * 1.25);
        var pivot = new Point(box.X + box.Width / 2, box.Y + 20 + radius);
        static double Angle(double units) => -Math.PI / 4 + Math.Clamp(Math.Pow(10, units / 20) / Math.Pow(10, 3 / 20.0), 0, 1.02) * Math.PI / 2;
        Point At(double angle, double distance) => new(pivot.X + Math.Sin(angle) * distance, pivot.Y - Math.Cos(angle) * distance);
        using var clip = context.PushClip(box);
        void Arc(double from, double to, IBrush brush)
        {
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(At(from, radius), false);
                for (var i = 1; i <= 16; i++) g.LineTo(At(from + (to - from) * i / 16, radius));
                g.EndFigure(false);
            }
            context.DrawGeometry(null, new Pen(brush, 4), shape);
        }
        Arc(-half, Angle(-3), Green);
        Arc(Angle(-3), Angle(0), Orange);
        Arc(Angle(0), half, Red);
        var pen = new Pen(Front, 1);
        foreach (var tick in Ticks)
        {
            var angle = Angle(tick);
            context.DrawLine(pen, At(angle, radius - 2), At(angle, radius - 9));
            if (tick is -1 or 1 or 2 || (radius < 110 && tick is -7 or -5)) continue;
            var text = Write(tick > 0 ? $"+{tick:0}" : $"{tick:0}");
            var place = At(angle, radius + 9);
            context.DrawText(text, new(place.X - text.Width / 2, place.Y - text.Height / 2 - 1));
        }
        var to = Angle(level - Zero);
        if (level <= Meter.Floor + 1) to = -half;
        context.DrawLine(new Pen(Front, 2), At(to, radius * 0.25), At(to, radius - 5));
        var title = Write(name + "  VU", 12);
        context.DrawText(title, new(pivot.X - title.Width / 2, Math.Min(box.Bottom - title.Height - 2, At(0, radius * 0.5).Y)));
    }

    private void Wave(DrawingContext context, double width, double height)
    {
        const double left = 34, edge = 7;
        var (middle, half, wide) = (height / 2, height / 2 - edge, width - left - 8);
        var line = new Pen(Thin, 1);
        foreach (var level in new[] { 1, WaveLoud, 0 })
            foreach (var sign in new[] { -1, 1 })
            {
                var y = Math.Round(middle + sign * level * half) + 0.5;
                context.DrawLine(line, new(left, y), new(width - 8, y));
                if (level == 0 || sign > 0) continue;
                var text = Write(level == 1 ? "0 dB" : "-6");
                context.DrawText(text, new(left - 5 - text.Width, y - text.Height / 2));
            }
        if (_wave.Length == 0) return;
        var curve = new StreamGeometry();
        using (var g = curve.Open())
        {
            g.BeginFigure(new(left, middle - _wave[0] * half), false);
            for (var i = 1; i < _wave.Length; i++) g.LineTo(new(left + wide * i / (_wave.Length - 1), middle - _wave[i] * half));
            g.EndFigure(false);
        }
        void Part(double from, double to, IBrush brush)
        {
            foreach (var y in from == 0 ? new[] { middle - to * half } : [middle - to * half, middle + from * half])
                using (context.PushClip(new Rect(left, y, wide, (from == 0 ? 2 * to : to - from) * half))) context.DrawGeometry(null, new Pen(brush, 1.8), curve);
        }
        Part(0, WaveLoud, Green);
        Part(WaveLoud, WaveFull, Orange);
        Part(WaveFull, 1.1, Red);
    }

    /// <summary>„Animationseffekte“ sind in Windows ausgeschaltet.</summary>
    private static bool Calm => OperatingSystem.IsWindows() && SystemParametersInfo(0x1042, 0, out var on, 0) && on == 0;
    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")]
    private static extern bool SystemParametersInfo(uint action, uint size, out int value, uint change);
}
