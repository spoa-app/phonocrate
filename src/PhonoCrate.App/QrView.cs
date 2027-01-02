using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace PhonoCrate.App;

/// <summary>Schwarz auf Weiß in jedem Farbschema, mit dem vorgeschriebenen Rand.</summary>
public sealed class QrView : Control
{
    private bool[,]? _fields;
    public bool[,]? Fields { get => _fields; set { _fields = value; InvalidateVisual(); } }

    public QrView() => FlowDirection = FlowDirection.LeftToRight;

    public override void Render(DrawingContext context)
    {
        if (_fields == null) return;
        context.FillRectangle(Brushes.White, new Rect(Bounds.Size));
        var size = Math.Floor(Bounds.Width / (_fields.GetLength(0) + 8));
        var start = Math.Floor((Bounds.Width - size * _fields.GetLength(0)) / 2);
        for (var y = 0; y < _fields.GetLength(0); y++)
            for (var x = 0; x < _fields.GetLength(1); x++)
                if (_fields[y, x]) context.FillRectangle(Brushes.Black, new Rect(start + x * size, start + y * size, size, size));
    }
}
