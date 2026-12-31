using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Stücke, die gerade gezogen werden.</summary>
public sealed record DragLoad(IReadOnlyList<PlayItem> Items, bool FromQueue);

/// <summary>Hier lassen sich Stücke ablegen, solange das Element zu sehen ist.</summary>
/// <param name="over">Bekommt die Stelle unter der Maus, null sobald sie weg ist.</param>
public sealed class DropPlace
{
    internal static readonly List<DropPlace> All = [];
    internal Control Target { get; }
    internal Func<DragLoad, bool> Accepts { get; }
    internal Action<Point?> Over { get; }
    internal Action<DragLoad, Point> Drop { get; }

    public DropPlace(Control target, Func<DragLoad, bool> accepts, Action<Point?> over, Action<DragLoad, Point> drop)
    {
        (Target, Accepts, Over, Drop) = (target, accepts, over, drop);
        target.AttachedToVisualTree += (_, _) => { if (!All.Contains(this)) All.Add(this); };
        target.DetachedFromVisualTree += (_, _) => All.Remove(this);
    }
}

/// <summary>
/// Ziehen mit der Maus zwischen den Fenstern des Programms. Bewusst ohne die Zwischenstation über Windows (OLE):
/// Die braucht es nur für fremde Programme, und im Versuch stürzte sie ab.
/// </summary>
public static class Dragging
{
    public static void Enable(ListBox list, Func<DragLoad> load)
    {
        Point? pressed = null;
        List<object>? before = null;
        object? one = null;
        DragLoad? carried = null;
        DropPlace? place = null;

        void End()
        {
            place?.Over(null);
            (pressed, before, carried, place) = (null, null, null, null);
            list.ClearValue(InputElement.CursorProperty);
        }

        list.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            End();
            if (!e.GetCurrentPoint(list).Properties.IsLeftButtonPressed || (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) is not { } row) return;
            pressed = e.GetPosition(list);
            // Der Klick auf eine von mehreren markierten Zeilen hebt die übrigen auf. Zum Ziehen gelten sie weiter.
            if (e.KeyModifiers == KeyModifiers.None && row.IsSelected && list.Chosen() is { Count: > 1 } several) (before, one) = (several, row.Content);
        }, RoutingStrategies.Tunnel, true);
        list.AddHandler(InputElement.PointerMovedEvent, (_, e) =>
        {
            if (pressed is not { } start) return;
            if (!e.GetCurrentPoint(list).Properties.IsLeftButtonPressed) { End(); return; }
            var at = e.GetPosition(list);
            if (carried == null)
            {
                if (Math.Abs(at.X - start.X) < 6 && Math.Abs(at.Y - start.Y) < 6) return;
                if (before != null) list.Choose(before);
                carried = load();
                if (carried.Items.Count == 0) { End(); return; }
            }
            var (found, point) = Find(list, at, carried);
            if (found != place) place?.Over(null);
            place = found;
            place?.Over(point);
            list.Cursor = new Cursor(place != null ? StandardCursorType.DragMove : StandardCursorType.No);
        }, RoutingStrategies.Tunnel, true);
        list.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            var (what, target) = (carried, carried == null ? (null, default) : Find(list, e.GetPosition(list), carried));
            var back = target.Place == null && before != null ? one : null;
            End();
            // Nirgends abgelegt: Dann war es ein Klick mit unruhiger Hand, und nur diese Zeile gilt.
            if (back != null) list.Choose([back]);
            if (what != null) target.Place?.Drop(what, target.Point);
        }, RoutingStrategies.Tunnel, true);
        list.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => End(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
    }

    /// <summary>Fenster, die zum eigenen gehören, liegen immer davor. Danach kommt das eigene, denn es ist seit dem Klick vorn, dann alle anderen.</summary>
    private static (DropPlace? Place, Point Point) Find(Control source, Point at, DragLoad load)
    {
        var home = TopLevel.GetTopLevel(source)!;
        var inside = new Rect(home.ClientSize).Contains(source.TranslatePoint(at, home) ?? default);
        var screen = source.PointToScreen(at);
        foreach (var p in DropPlace.All.OrderBy(p => (TopLevel.GetTopLevel(p.Target) as Window)?.Owner == home ? 0 : 1))
        {
            var window = TopLevel.GetTopLevel(p.Target);
            if (!p.Target.IsEffectivelyVisible || !p.Accepts(load) || (window as Window)?.Owner != home && inside != (window == home)) continue;
            var point = p.Target.PointToClient(screen);
            if (new Rect(p.Target.Bounds.Size).Contains(point)) return (p, point);
        }
        return (null, default);
    }
}
