using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zeichnet die Wellenform eines Decks: das ganze Stück oder den Ausschnitt um die Stelle, die gerade zu hören ist.</summary>
/// <param name="whole">Das ganze Stück mit einer wandernden Linie. Sonst steht die Linie, und die Musik zieht vorbei.</param>
public sealed class WaveView(bool whole) : Control
{
    /// <summary>So viele Sekunden zeigt der Ausschnitt zu beiden Seiten.</summary>
    public const double Around = 5;
    private DeckState? _deck;
    private (object?, int, double, double, object?) _shown;

    public void Show(DeckState deck)
    {
        _deck = deck;
        var now = ((object?)deck.Wave, deck.Wave?.Count ?? 0, Math.Round(deck.Position, whole ? 1 : 3), deck.Rate, (object?)deck.Beats);
        if (now.Equals(_shown)) return;
        _shown = now;
        InvalidateVisual();
    }

    private IBrush Brush(string name) => this.TryFindResource(name, ActualThemeVariant, out var found) && found is IBrush b ? b : Brushes.Gray;

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        var text = Brush("SystemControlForegroundBaseHighBrush");
        context.FillRectangle(Brush("SystemControlBackgroundChromeMediumLowBrush"), new Rect(Bounds.Size));
        if (_deck is not { Wave: { } wave } deck || width < 4) return;
        var perSecond = whole ? width / Math.Max(1, deck.Length) : width / (2 * Around) / deck.Rate;
        var left = whole ? 0 : deck.Position - width / 2 / perSecond;

        const double column = 2;
        var middle = height / 2;
        StreamGeometry low = new(), high = new();
        using (var l = low.Open())
        using (var h = high.Open())
        {
            // Beim Weiterziehen bleiben die Spalten an ihrer Musik, sonst flimmert die Zeichnung.
            var each = column / perSecond;
            for (var i = (long)Math.Floor(left / each); ; i++)
            {
                var x = (i * each - left) * perSecond;
                if (x > width) break;
                var (from, to) = ((int)(i * each * Waveform.PerSecond), (int)((i + 1) * each * Waveform.PerSecond));
                if (to < 0 || from >= wave.Count) continue;
                var (bass, rest) = wave.Max(from, to);
                Bar(h, x, Math.Max(rest, bass) * (middle - 2));
                Bar(l, x, bass * (middle - 2));
            }
        }
        void Bar(StreamGeometryContext g, double x, double size)
        {
            if (size < 0.5) size = 0.5;
            g.BeginFigure(new(x, middle - size), true);
            g.LineTo(new(x + column - 0.5, middle - size));
            g.LineTo(new(x + column - 0.5, middle + size));
            g.LineTo(new(x, middle + size));
            g.EndFigure(true);
        }
        using (context.PushOpacity(0.45)) context.DrawGeometry(text, null, high);
        context.DrawGeometry(Brush("SystemControlHighlightAccentBrush"), null, low);

        if (!whole && deck.Beats is { } beats)
        {
            var (thin, thick) = (new Pen(text), new Pen(text, 2));
            for (var i = beats.After(left); i < beats.Beats.Count; i++)
            {
                var x = (beats.Beats[i] - left) * perSecond;
                if (x > width) break;
                var bar = beats.IsBar(i);
                // Am Anfang eines Takts durchgehend, sonst nur am Rand.
                if (bar) using (context.PushOpacity(0.8)) context.DrawLine(thick, new(x, 0), new(x, height));
                else { context.DrawLine(thin, new(x, 0), new(x, height * 0.15)); context.DrawLine(thin, new(x, height * 0.85), new(x, height)); }
            }
        }
        var line = whole ? deck.Position * perSecond : width / 2;
        context.FillRectangle(Brush("SystemControlBackgroundAltHighBrush"), new Rect(line - 2.5, 0, 5, height));
        context.FillRectangle(text, new Rect(line - 1, 0, 2, height));
    }
}
