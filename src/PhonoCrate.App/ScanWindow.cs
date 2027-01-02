using System.Net;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Liest den Strichcode mit der Webcam oder nimmt ihn vom Handy entgegen.</summary>
public sealed class ScanWindow : Window
{
    private readonly MainModel _model;
    private readonly TabControl _ways = new();
    private readonly ComboBox _cameras = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    // Gespiegelt wie im Spiegel, sonst bewegt man die Hülle immer in die falsche Richtung.
    private readonly Image _picture = new() { Stretch = Stretch.Uniform, RenderTransform = new ScaleTransform(-1, 1), FlowDirection = FlowDirection.LeftToRight };
    private readonly SelectableTextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _addresses = new() { HorizontalAlignment = HorizontalAlignment.Stretch, IsVisible = false };
    private readonly QrView _qr = new() { Width = 240, Height = 240, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly SelectableTextBlock _address = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    /// <summary>Tests setzen hier eine eigene Adresse ein.</summary>
    public static Func<List<IPAddress>> OwnAddresses { get; set; } = PhoneScan.OwnAddresses;
    private PhoneScan? _phone;
    private CancellationTokenSource _camera = new();
    private bool _closed;

    public ScanWindow(MainModel model)
    {
        _model = model;
        Title = T("Strichcode scannen");
        (Width, Height, MinWidth, MinHeight) = (640, 620, 440, 420);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var hint = new SelectableTextBlock { Text = T("Halte die Rückseite der Hülle so vor die Kamera, dass der Strichcode scharf ist und etwa die halbe Breite füllt."), TextWrapping = TextWrapping.Wrap };
        var head = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 12), Children = { hint, _cameras } };
        DockPanel.SetDock(head, Dock.Top);
        var webcam = new TabItem { Header = T("Webcam"), Content = new DockPanel { Children = { head, new Border { Background = Brushes.Black, MinHeight = 160, Child = _picture } } } };
        var phone = new TabItem
        {
            Header = T("Handy"),
            Content = new ScrollViewer
            {
                Content = new StackPanel
                {
                    Spacing = 12, Margin = new Thickness(0, 12, 0, 0),
                    Children =
                    {
                        new SelectableTextBlock { Text = T("Scanne diesen QR-Code mit der Kamera-App und öffne die Seite. Dort fotografierst du den Strichcode jeder CD. Installieren musst du nichts."), TextWrapping = TextWrapping.Wrap },
                        _qr, _address, _addresses,
                        new SelectableTextBlock { Text = T("PC und Handy müssen im selben Netz (WLAN) sein. Fragt die Windows-Firewall, erlaube private Netzwerke. Die Seite gibt es nur, solange dieses Fenster offen ist."), TextWrapping = TextWrapping.Wrap },
                    },
                },
            },
        };
        _ways.Items.Add(webcam);
        _ways.Items.Add(phone);
        _ways.SelectedIndex = model.Settings.ScanByPhone ? 1 : 0;
        Zugang.Benenne(_cameras, T("Kamera"));
        Zugang.Benenne(_picture, T("Kamera"));
        Zugang.Benenne(_qr, "QR-Code");
        Zugang.Benenne(_addresses, T("Adresse des PCs"));
        Zugang.Meldung(_state);

        var close = new Button { Content = T("Schließen"), IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close();
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _state, close } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, _ways } };
        Zugang.Reihenfolge(_ways, bottom);

        _ways.SelectionChanged += async (_, e) => { if (e.Source == _ways) await SwitchAsync(); };
        _cameras.SelectionChanged += async (_, _) => { if (_cameras.SelectedItem is Camera c) { _model.Settings.Camera = c.Name; await WatchAsync(c); } };
        _addresses.SelectionChanged += (_, _) => { if (_addresses.SelectedItem is IPAddress a) Serve(a); };
        Opened += async (_, _) => await SwitchAsync();
        Closed += (_, _) =>
        {
            _closed = true;
            _camera.Cancel();
            _phone?.Dispose();
            _model.Change(_ => { });
        };
    }

    /// <summary>Kamera und Seite laufen nur, solange ihr Reiter zu sehen ist.</summary>
    private async Task SwitchAsync()
    {
        _model.Settings.ScanByPhone = _ways.SelectedIndex == 1;
        _state.Text = "";
        if (_ways.SelectedIndex == 1)
        {
            _camera.Cancel();
            _picture.Source = null;
            _cameras.SelectedItem = null;
            if (_phone != null) return;
            var own = await Task.Run(OwnAddresses);
            if (_closed || _ways.SelectedIndex != 1 || _phone != null) return;
            if (own.Count == 0) { _state.Text = NoPage; return; }
            _addresses.ItemsSource = own;
            _addresses.IsVisible = own.Count > 1;
            _addresses.SelectedIndex = 0;
            return;
        }
        _phone?.Dispose();
        _phone = null;
        (_addresses.ItemsSource, _qr.Fields, _address.Text) = (null, null, "");
        _state.Text = T("Kamera wird geöffnet …");
        List<Camera> found;
        try { found = await Task.Run(Camera.List); }
        catch (Exception e) { ErrorLog.Write(e); found = []; }
        if (_closed || _ways.SelectedIndex != 0) return;
        _cameras.ItemsSource = found;
        if (found.Count == 0) { _state.Text = T("Keine Kamera gefunden. Mit dem Handy geht es auch."); return; }
        _cameras.SelectedItem = found.FirstOrDefault(c => c.Name == _model.Settings.Camera) ?? found[0];
    }

    private async Task WatchAsync(Camera camera)
    {
        _camera.Cancel();
        var mine = _camera = new CancellationTokenSource();
        var (busy, seen, last) = (0, false, "");
        void Frame(byte[] file)
        {
            // Kommt ein Bild, während das vorige noch geprüft wird, fällt es aus.
            if (mine.IsCancellationRequested || Interlocked.Exchange(ref busy, 1) == 1) return;
            _ = Task.Run(async () =>
            {
                try
                {
                    var (picture, code) = Decode(file);
                    // Erst zweimal dieselbe Nummer gilt, ein unscharfes Bild täuscht sonst.
                    var sure = code != null && code == last;
                    last = code ?? last;
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        if (mine.IsCancellationRequested) { picture.Dispose(); return; }
                        if (!seen) (seen, _state.Text) = (true, T("Warte auf einen Strichcode …"));
                        var old = _picture.Source as IDisposable;
                        _picture.Source = picture;
                        old?.Dispose();
                        if (!sure) return;
                        mine.Cancel();
                        _ = _model.TakeBarcodeAsync(code!);
                        Close();
                    });
                }
                catch (Exception) { /* ein kaputtes Bild, das nächste kommt gleich */ }
                finally { Volatile.Write(ref busy, 0); }
            });
        }
        _state.Text = T("Kamera wird geöffnet …");
        Func<Task>? stop = null;
        try
        {
            stop = await Task.Run(() => camera.StartAsync(Frame, mine.Token));
            await Task.Delay(8000, mine.Token);
            if (!seen) _state.Text = Blocked;
            await Task.Delay(Timeout.Infinite, mine.Token);
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            ErrorLog.Write(e);
            if (!mine.IsCancellationRequested) _state.Text = Blocked;
        }
        finally
        {
            // Manche Treiber brauchen zum Anhalten lange, das Fenster wartet nicht darauf.
            if (stop != null) _ = Task.Run(async () => { try { await stop(); } catch (Exception e) { ErrorLog.Write(e); } });
        }
    }

    private static string Blocked => T("Die Kamera liefert kein Bild. Vielleicht benutzt sie ein anderes Programm, oder Windows oder der Virenschutz sperrt den Zugriff.");

    private static string NoPage => T("Die Seite für das Handy lässt sich nicht öffnen. Ist der PC mit deinem Netz verbunden?");

    private void Serve(IPAddress own)
    {
        _phone?.Dispose();
        _phone = null;
        try
        {
            _phone = new PhoneScan(own, file => { var (picture, code) = Decode(file); picture.Dispose(); return code; }, code => Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var answer = _closed ? "" : await _model.TakeBarcodeAsync(code);
                _state.Text = $"{code}: {answer}";
                return answer;
            }));
            (_qr.Fields, _address.Text) = (BarcodeImage.Qr(_phone.Address), _phone.Address);
        }
        catch (Exception e)
        {
            ErrorLog.Write(e);
            _state.Text = NoPage;
        }
    }

    private static unsafe (WriteableBitmap Picture, string? Code) Decode(byte[] file)
    {
        using var stream = new MemoryStream(file);
        var picture = WriteableBitmap.Decode(stream);
        using var frame = picture.Lock();
        var (w, h) = (frame.Size.Width, frame.Size.Height);
        var gray = new byte[w * h];
        for (var y = 0; y < h; y++)
        {
            var row = (byte*)frame.Address + y * frame.RowBytes;
            for (var x = 0; x < w; x++) gray[y * w + x] = (byte)((row[4 * x] + 2 * row[4 * x + 1] + row[4 * x + 2]) / 4);
        }
        return (picture, BarcodeImage.Read(gray, w, h));
    }

    /// <summary>Schwarz auf Weiß in jedem Farbschema, mit dem vorgeschriebenen Rand.</summary>
    private sealed class QrView : Control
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
}
