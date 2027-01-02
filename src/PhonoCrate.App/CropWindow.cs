using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Schneidet Cover quadratisch zu, immer aus dem ursprünglichen Bild, damit es nicht mit jedem Mal schlechter wird.</summary>
public static class Crop
{
    private sealed record Origin(Cover Full, PixelRect Part);
    private static readonly ConditionalWeakTable<Cover, Origin> Origins = [];

    /// <summary>Das Bild vor dem Zuschneiden und der Ausschnitt daraus.</summary>
    public static (Cover Full, PixelRect? Part) Before(Cover cover) => Origins.TryGetValue(cover, out var o) ? (o.Full, o.Part) : (cover, null);

    /// <returns>Null, wenn das Bild nicht lesbar ist.</returns>
    public static Cover? Cut(Cover full, PixelRect part)
    {
        using var picture = Pictures.ForEditing(full.Data);
        if (picture == null) return null;
        part = part.Intersect(new PixelRect(0, 0, picture.Width, picture.Height));
        if (part.Width <= 0 || part.Height <= 0) return null;
        if (part.Width == picture.Width && part.Height == picture.Height) return full;
        // JPG kennt keine Durchsichtigkeit, sie würde sonst schwarz.
        using var cut = new SKBitmap(part.Width, part.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(cut)) { canvas.Clear(SKColors.White); canvas.DrawBitmap(picture, -part.X, -part.Y); }
        using var jpeg = cut.Encode(SKEncodedImageFormat.Jpeg, 95);
        if (OnlineData.ToCover(jpeg.ToArray(), full.Source) is not { } cover) return null;
        Origins.Add(cover, new(full, part));
        return cover;
    }
}

/// <summary>Ein Bild mit einem quadratischen Ausschnitt, den Maus und Tastatur verschieben und in der Größe ändern.</summary>
public sealed class CropView : Control
{
    private const double Grip = 14;
    private readonly Bitmap _picture;
    private PixelSize Full => _picture.PixelSize;
    private int Most => Math.Min(Full.Width, Full.Height);
    private int Least => Math.Min(Most, 40);

    public PixelRect Part { get; private set; }
    public event Action? Moved;

    public CropView(Bitmap picture, PixelRect? part)
    {
        (_picture, Focusable, ClipToBounds) = (picture, true, true);
        Part = part is { } p && p.Width == p.Height && new PixelRect(Full).Contains(p) ? p : new((Full.Width - Most) / 2, (Full.Height - Most) / 2, Most, Most);
    }

    /// <summary>So groß und an dieser Stelle steht das Bild im Fenster.</summary>
    private (double Scale, Point At) Place()
    {
        var scale = Math.Min((Bounds.Width - Grip) / Full.Width, (Bounds.Height - Grip) / Full.Height);
        scale = Math.Max(0.001, scale);
        return (scale, new((Bounds.Width - Full.Width * scale) / 2, (Bounds.Height - Full.Height * scale) / 2));
    }

    private Rect Shown()
    {
        var (scale, at) = Place();
        return new(at.X + Part.X * scale, at.Y + Part.Y * scale, Part.Width * scale, Part.Height * scale);
    }

    private void Take(int x, int y, int size)
    {
        size = Math.Clamp(size, Least, Most);
        Part = new(Math.Clamp(x, 0, Full.Width - size), Math.Clamp(y, 0, Full.Height - size), size, size);
        InvalidateVisual();
        Moved?.Invoke();
    }

    public override void Render(DrawingContext g)
    {
        var (scale, at) = Place();
        var whole = new Rect(at, new Size(Full.Width * scale, Full.Height * scale));
        var part = Shown();
        g.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        g.DrawImage(_picture, new Rect(0, 0, _picture.Size.Width, _picture.Size.Height), whole);
        var dark = new SolidColorBrush(Color.FromArgb(160, 0, 0, 0));
        g.DrawGeometry(dark, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(whole), new RectangleGeometry(part)));
        // Hell und dunkel nebeneinander, damit der Rand auf jedem Bild zu sehen ist.
        g.DrawRectangle(new Pen(Brushes.Black, 4), part);
        g.DrawRectangle(new Pen(Brushes.White, 2, IsFocused ? null : new DashStyle([4, 3], 0)), part);
        foreach (var corner in Corners(part)) g.DrawRectangle(Brushes.White, new Pen(Brushes.Black, 1), new Rect(corner.X - Grip / 2, corner.Y - Grip / 2, Grip, Grip));
    }

    private static Point[] Corners(Rect r) => [r.TopLeft, r.TopRight, r.BottomRight, r.BottomLeft];

    /// <summary>Beim Verschieben der Abstand zur Ecke links oben, beim Aufziehen die feste Ecke gegenüber, beides in Bildpunkten.</summary>
    private (bool Moves, Point From)? _drag;

    private Point InPicture(PointerEventArgs e)
    {
        var (scale, at) = Place();
        var p = e.GetPosition(this);
        return new((p.X - at.X) / scale, (p.Y - at.Y) / scale);
    }

    private int CornerAt(Point p) => Array.FindIndex(Corners(Shown()), c => Math.Abs(c.X - p.X) <= Grip && Math.Abs(c.Y - p.Y) <= Grip);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Focus();
        var (p, place) = (InPicture(e), e.GetPosition(this));
        if (CornerAt(place) is >= 0 and var corner)
            _drag = (false, corner switch { 0 => new(Part.Right, Part.Bottom), 1 => new(Part.X, Part.Bottom), 2 => new(Part.X, Part.Y), _ => new(Part.Right, Part.Y) });
        else if (Shown().Contains(place) && Part.Width < Most) _drag = (true, new(p.X - Part.X, p.Y - Part.Y));
        else _drag = (false, new(Math.Clamp(p.X, 0, Full.Width), Math.Clamp(p.Y, 0, Full.Height)));
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var place = e.GetPosition(this);
        if (_drag is not { } drag)
        {
            Cursor = new(CornerAt(place) switch { 0 or 2 => StandardCursorType.TopLeftCorner, 1 or 3 => StandardCursorType.TopRightCorner, _ => Shown().Contains(place) && Part.Width < Most ? StandardCursorType.SizeAll : StandardCursorType.Cross });
            return;
        }
        var p = InPicture(e);
        if (drag.Moves) { Take((int)Math.Round(p.X - drag.From.X), (int)Math.Round(p.Y - drag.From.Y), Part.Width); return; }
        // Ein Klick ohne Ziehen soll den Ausschnitt nicht verlieren.
        var (x, y) = (p.X - drag.From.X, p.Y - drag.From.Y);
        var (left, up) = (x < 0, y < 0);
        var room = Math.Min(left ? drag.From.X : Full.Width - drag.From.X, up ? drag.From.Y : Full.Height - drag.From.Y);
        var size = (int)Math.Min(Math.Max(Math.Abs(x), Math.Abs(y)), room);
        if (size < Least) return;
        Take((int)Math.Round(left ? drag.From.X - size : drag.From.X), (int)Math.Round(up ? drag.From.Y - size : drag.From.Y), size);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) { base.OnPointerReleased(e); _drag = null; }
    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) { base.OnPointerCaptureLost(e); _drag = null; }
    protected override void OnGotFocus(FocusChangedEventArgs e) { base.OnGotFocus(e); InvalidateVisual(); }
    protected override void OnLostFocus(FocusChangedEventArgs e) { base.OnLostFocus(e); InvalidateVisual(); }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        // Mit Strg geht es Punkt für Punkt.
        var step = e.KeyModifiers.HasFlag(KeyModifiers.Control) ? 1 : Math.Max(1, Most / 50);
        void Grow(int by) => Take(Part.X - by, Part.Y - by, Part.Width + 2 * by);
        switch (e.Key)
        {
            case Key.Left: Take(Part.X - step, Part.Y, Part.Width); break;
            case Key.Right: Take(Part.X + step, Part.Y, Part.Width); break;
            case Key.Up: Take(Part.X, Part.Y - step, Part.Width); break;
            case Key.Down: Take(Part.X, Part.Y + step, Part.Width); break;
            case Key.Add or Key.OemPlus: Grow(step); break;
            case Key.Subtract or Key.OemMinus: Grow(-step); break;
            default: return;
        }
        e.Handled = true;
    }
}

/// <summary>Das Ergebnis ist das neue Cover oder null, wenn alles bleibt.</summary>
public sealed class CropWindow : Window
{
    /// <summary>Öffnet das Fenster für dieses Cover.</summary>
    /// <returns>Das neue Cover oder null, wenn sich nichts ändert, und ein Problem oder ein leerer Text.</returns>
    public static async Task<(Cover? Cover, string Problem)> AskAsync(Window owner, Cover cover)
    {
        var (full, part) = Crop.Before(cover);
        try
        {
            var picture = await Task.Run(() => Pictures.Decode(full.Data));
            return (await new CropWindow(full, picture, part, part != null).ShowDialog<Cover?>(owner), "");
        }
        catch (Exception e) when (e is IOException or ArgumentException or InvalidOperationException) { return (null, T($"Bild lässt sich nicht öffnen: {e.Message}")); }
    }

    /// <param name="cut">Das Cover ist schon zugeschnitten, „Ganzes Bild“ macht das rückgängig.</param>
    public CropWindow(Cover full, Bitmap picture, PixelRect? part, bool cut)
    {
        Title = T("Cover zuschneiden");
        (Width, Height, MinWidth, MinHeight) = (760, 820, 460, 420);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var view = new CropView(picture, part);
        var status = new SelectableTextBlock { TextWrapping = TextWrapping.Wrap };
        var hint = new SelectableTextBlock
        {
            Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
            Text = T("Zieh ein Quadrat über das Cover. An den Ecken änderst du die Größe, innen verschiebst du es. Mit der Tastatur: Pfeiltasten verschieben, Plus und Minus ändern die Größe."),
        };
        void Tell()
        {
            status.Text = T($"Ausschnitt: {view.Part.Width} × {view.Part.Height} Bildpunkte, {view.Part.X} von links, {view.Part.Y} von oben");
            Zugang.Benenne(view, $"{T("Cover zuschneiden")}. {status.Text}");
        }
        view.Moved += Tell;
        Tell();
        var whole = new Button { Content = T("Ganzes Bild"), IsVisible = cut || picture.PixelSize.Width != picture.PixelSize.Height };
        whole.Click += (_, _) => Close(cut ? full : null);
        var accept = new Button { Content = T("Übernehmen"), Classes = { "accent" }, IsDefault = true };
        accept.Click += async (_, _) =>
        {
            IsEnabled = false;
            var wanted = view.Part;
            var cover = await Task.Run(() => Crop.Cut(full, wanted));
            IsEnabled = true;
            if (cover != null) Close(cover == full && !cut ? null : cover);
        };
        var cancel = new Button { Content = T("Abbrechen"), IsCancel = true };
        cancel.Click += (_, _) => Close(null);
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { whole, accept, cancel } };
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { status, buttons } };
        Zugang.Meldung(status);
        DockPanel.SetDock(hint, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { hint, bottom, view } };
        Zugang.Reihenfolge(view, bottom);
        Opened += (_, _) => view.Focus();
    }
}
