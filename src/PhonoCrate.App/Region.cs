using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Ein Teil der Sammlung mit Überschrift. Ein Klick darauf macht ihn zum schmalen Streifen, der nächste holt ihn zurück.</summary>
public sealed class Region : DockPanel
{
    public const double Strip = 36;
    private const string Closed = "M8,4 L16,12 L8,20 Z", Opened = "M4,8 L20,8 L12,16 Z", Turned = "M4,16 L20,16 L12,8 Z";
    private readonly Button _head = new() { MinHeight = 30, Padding = new(6, 3), Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Left };
    private readonly PathIcon _arrow = new() { Width = 12, Height = 12 };
    private readonly TextBlock _title = new() { FontWeight = FontWeight.SemiBold };
    private readonly LayoutTransformControl _turned;
    private readonly Control _body;
    private readonly Control? _side;
    private readonly DockPanel _line;

    /// <param name="side">Steht statt der Überschrift in der Zeile, solange der Teil offen ist.</param>
    public Region(string title, Control body, Action click, Control? side = null)
    {
        (_body, _side) = (new Decorator { Child = body }, side);
        _turned = new() { Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _arrow, _title } } };
        _head.Content = _turned;
        _head.Click += (_, _) => click();
        _line = new() { Children = { _head }, Margin = new(0, 0, 0, side == null ? 2 : 8) };
        SetDock(_head, Dock.Left);
        if (side != null) _line.Children.Add(side);
        Children.AddRange([_line, _body]);
        _name = title;
        Show(false, false);
    }

    private string _name;
    public string Title { set { _name = value; Show(Folded, _upright); } }
    public bool Folded { get; private set; }
    private bool _upright;
    /// <summary>Ohne Überschrift lässt sich der Teil nicht einklappen.</summary>
    public bool HasHead { set => _line.IsVisible = value; }

    /// <param name="upright">Der Streifen steht senkrecht, sonst liegt er.</param>
    public void Show(bool folded, bool upright)
    {
        (Folded, _upright) = (folded, upright);
        var strip = folded && upright;
        _body.IsVisible = !folded;
        if (_side != null) _side.IsVisible = !folded;
        _title.Text = _name;
        _title.IsVisible = folded || _side == null;
        _arrow.Data = Geometry.Parse(strip ? Turned : folded ? Closed : Opened);
        _turned.LayoutTransform = strip ? new RotateTransform(90) : null;
        LastChildFill = !folded || strip;
        // Der senkrechte Streifen ist auf ganzer Höhe anklickbar.
        SetDock(_line, strip ? Dock.Left : Dock.Top);
        _line.LastChildFill = strip || _side != null;
        (_head.Width, _head.MinWidth) = (strip ? Strip : double.NaN, 0);
        (_head.VerticalAlignment, _head.VerticalContentAlignment) = strip ? (VerticalAlignment.Stretch, VerticalAlignment.Top) : (VerticalAlignment.Center, VerticalAlignment.Center);
        _head.HorizontalContentAlignment = strip ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        if (strip) _head.Bind(BackgroundProperty, _head.GetResourceObservable("SystemControlBackgroundChromeMediumLowBrush")); else _head.Background = Brushes.Transparent;
        var what = folded ? T("Ausklappen") : T("Einklappen");
        ToolTip.SetTip(_head, $"{_name}: {what}");
        Zugang.Benenne(_head, $"{_name}: {what}");
    }
}
