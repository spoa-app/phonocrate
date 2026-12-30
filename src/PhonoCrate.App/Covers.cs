using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Lädt Coverbilder im Hintergrund, das zuletzt gewünschte zuerst. Ein hängendes Netzlaufwerk hält so kein Fenster auf.</summary>
public sealed class Covers(Func<Settings> settings)
{
    public const int Small = 96, Large = 400;
    private const int Limit = 600;
    private readonly Lock _lock = new();
    private readonly LinkedList<CoverBox.Wish> _waiting = [];
    /// <summary>Die kleinen Bilder. Ein geändertes Album ist ein neues Objekt und wird deshalb neu geladen.</summary>
    private readonly Dictionary<CollectionItem, Bitmap?> _small = [];
    private readonly Queue<CollectionItem> _order = [];
    private bool _working;

    internal bool TryGet(CollectionItem item, out Bitmap? picture)
    {
        lock (_lock) return _small.TryGetValue(item, out picture);
    }

    internal void Request(CoverBox.Wish wish)
    {
        lock (_lock)
        {
            _waiting.AddFirst(wish);
            if (_working) return;
            _working = true;
        }
        _ = Task.Run(Work);
    }

    private void Work()
    {
        while (true)
        {
            CoverBox.Wish wish;
            lock (_lock)
            {
                if (_waiting.First is not { } first) { _working = false; return; }
                _waiting.RemoveFirst();
                wish = first.Value;
            }
            // Schon weitergeblättert.
            if (wish.Cancelled) continue;
            Bitmap? picture = null;
            try { if (CoverFiles.Load(wish.Item, settings()) is { Length: > 0 } data) picture = Bitmap.DecodeToWidth(new MemoryStream(data), wish.Width); }
            catch (Exception e) { if (e is OutOfMemoryException) ErrorLog.Write(e); }
            if (wish.Width == Small)
                lock (_lock)
                {
                    if (_small.TryAdd(wish.Item, picture)) _order.Enqueue(wish.Item);
                    if (_order.Count > Limit) _small.Remove(_order.Dequeue());
                }
            Dispatcher.UIThread.Post(() => wish.Done(picture));
        }
    }
}

/// <summary>Ein Cover oder, solange es keines gibt, eine angedeutete CD.</summary>
public sealed class CoverBox : Border
{
    internal sealed class Wish(CollectionItem item, int width, Action<Bitmap?> done)
    {
        public CollectionItem Item => item;
        public int Width => width;
        public volatile bool Cancelled;
        public void Done(Bitmap? picture) { if (!Cancelled) done(picture); }
    }

    private const string Disc = "M12,2 A10,10 0 1 0 12,22 A10,10 0 1 0 12,2 Z M12,9 A3,3 0 1 1 12,15 A3,3 0 1 1 12,9 Z";
    private readonly Covers _covers;
    private readonly int _width;
    private readonly Image _image = new() { Stretch = Stretch.UniformToFill };
    private readonly PathIcon _disc = new() { Data = Geometry.Parse(Disc), Opacity = 0.35 };
    private CollectionItem? _item;
    private Wish? _wish;
    /// <summary>Meldet nach dem Laden, ob es ein Bild gibt.</summary>
    public event Action<bool>? PictureKnown;

    public CoverBox(Covers covers, int width)
    {
        (_covers, _width) = (covers, width);
        (CornerRadius, ClipToBounds, VerticalAlignment) = (new CornerRadius(4), true, VerticalAlignment.Center);
        Bind(BackgroundProperty, this.GetResourceObservable("SystemControlBackgroundBaseLowBrush"));
        Child = new Panel { Children = { _disc, _image } };
        Zugang.Benenne(_image, "Cover");
    }

    /// <summary>Kantenlänge auf dem Bildschirm.</summary>
    public double Edge { set { (Width, Height) = (value, value); (_disc.Width, _disc.Height) = (value / 2, value / 2); } }

    public void Show(CollectionItem? item)
    {
        if (item == _item) return;
        _item = item;
        Load();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_wish == null) Load();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        if (_wish != null) (_wish.Cancelled, _wish) = (true, null);
    }

    private void Load()
    {
        if (_wish != null) (_wish.Cancelled, _wish) = (true, null);
        Bitmap? known = null;
        var ready = _item != null && _covers.TryGet(_item, out known);
        // Bis das große Bild da ist, genügt das kleine.
        Set(known);
        if (ready && known == null) PictureKnown?.Invoke(false);
        if (_item == null || ready && (_width == Covers.Small || known == null) || TopLevel.GetTopLevel(this) == null) return;
        _covers.Request(_wish = new(_item, _width, p => { Set(p); PictureKnown?.Invoke(p != null); }));
    }

    private void Set(Bitmap? picture) => (_image.Source, _disc.IsVisible) = (picture, picture == null);
}
