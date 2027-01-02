using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Avalonia.Threading;
using PhonoCrate.Core;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Hält die Seite zum Hören im Browser am Laufen, solange sie eingeschaltet ist. Alles hier gehört dem Fensterfaden.</summary>
public sealed class WebHost
{
    /// <summary>Immer derselbe Anschluss, damit ein Lesezeichen auf dem Handy gültig bleibt.</summary>
    private const int FirstPort = 45870;
    private readonly MainModel _model;
    private readonly DispatcherTimer _again;
    private volatile Settings _settings;
    private volatile IReadOnlyList<WebDevice> _allowed = [];
    private WebPlayer? _page;
    private IPAddress? _own;
    private int _round;
    private bool _closed;

    public IReadOnlyList<IPAddress> Addresses { get; private set; } = [];
    public bool Running => _page != null;
    /// <summary>Nach den Adressen dieses PCs wurde schon gesehen.</summary>
    public bool Looked { get; private set; }
    /// <summary>Seite, Adressen oder Geräte sind andere.</summary>
    public event Action? Changed;
    public event Action<WebDevice>? Joined;

    public WebHost(MainModel model)
    {
        (_model, _settings) = (model, model.Settings.Clone());
        // Das Netz ist beim Start des PCs oder nach dem Aufwachen oft noch nicht da.
        _again = new(TimeSpan.FromSeconds(30), DispatcherPriority.Background, (_, _) => { if (!Running) _ = RefreshAsync(); });
        _again.Stop();
        NetworkChange.NetworkAddressChanged += Moved;
    }

    private void Moved(object? s, EventArgs e) => Dispatcher.UIThread.Post(() => _ = RefreshAsync());

    /// <summary>Bringt die Seite auf den Stand der Einstellungen.</summary>
    public async Task RefreshAsync()
    {
        var round = ++_round;
        var wanted = _model.Settings.WebPlayer && !_closed;
        (_settings, _allowed) = (_model.Settings.Clone(), [.. _model.Settings.WebDevices]);
        List<IPAddress> own = [];
        if (wanted)
        {
            try { own = await Task.Run(ScanWindow.OwnAddresses); }
            catch (NetworkInformationException e) { ErrorLog.Write(e); }
            if (round != _round) return;
        }
        (Addresses, Looked) = (own, wanted);
        var best = own.FirstOrDefault(a => a.ToString() == _model.Settings.WebAddress) ?? own.FirstOrDefault();
        if (!Equals(best, _own) || _page == null)
        {
            _page?.Dispose();
            (_page, _own) = (null, null);
            if (best != null) Start(best);
        }
        if (wanted) _again.Start(); else _again.Stop();
        Changed?.Invoke();
    }

    private void Start(IPAddress own)
    {
        for (var port = FirstPort; port < FirstPort + 5 && _page == null; port++)
            try { (_page, _own) = (new WebPlayer(own, port, Source()), own); }
            catch (SocketException e) { ErrorLog.Write(e); }
        if (_page != null) _page.Used += () => Dispatcher.UIThread.Post(() => Changed?.Invoke());
    }

    private WebSource Source() => new(
        async () => await Dispatcher.UIThread.InvokeAsync(() => { _settings = _model.Settings.Clone(); return (IReadOnlyList<CollectionItem>?)_model.Collection?.Items.ToList(); }),
        (item, width) => CoverFiles.Load(item, _settings) is { } data ? Smaller(data, width) : null,
        (item, number, source, ct) => new Mp3Maker(_settings, _model.FindFfmpeg).Convert(item, number, source, ct),
        () => _allowed,
        device => Dispatcher.UIThread.Invoke(() =>
        {
            Report(_model.Change(s => s.WebDevices = [.. s.WebDevices, device]));
            _allowed = [.. _model.Settings.WebDevices];
            Joined?.Invoke(device);
        }),
        StayAwake);

    private static void Report(string problem) { if (problem != "") ErrorLog.Write(problem); }

    /// <summary>Die Adresse für ein neues Gerät, oder null, solange die Seite nicht läuft.</summary>
    public string? Invite() => _page?.Invite();
    public void StopInviting() => _page?.StopInviting();

    public async Task<string> SwitchAsync(bool on)
    {
        var problem = _model.Change(s => s.WebPlayer = on);
        await RefreshAsync();
        return problem;
    }

    public async Task ChooseAsync(IPAddress address)
    {
        Report(_model.Change(s => s.WebAddress = address.ToString()));
        await RefreshAsync();
    }

    public async Task<string> RemoveAsync(WebDevice device)
    {
        var problem = _model.Change(s => s.WebDevices = [.. s.WebDevices.Where(d => d.Key != device.Key)]);
        // Neu gestartet hört ein Gerät, das gerade spielt, sofort auf.
        _page?.Dispose();
        _page = null;
        await RefreshAsync();
        return problem;
    }

    public void Close()
    {
        _closed = true;
        _round++;
        NetworkChange.NetworkAddressChanged -= Moved;
        _again.Stop();
        _page?.Dispose();
        _page = null;
    }

    private static byte[]? Smaller(byte[] data, int width)
    {
        if (!Pictures.Fits(data)) return null;
        using var picture = SKBitmap.Decode(data);
        if (picture == null) return null;
        var scale = Math.Min(1, width / (double)Math.Max(picture.Width, picture.Height));
        using var small = new SKBitmap(Math.Max(1, (int)(picture.Width * scale)), Math.Max(1, (int)(picture.Height * scale)), SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(small))
        using (var image = SKImage.FromBitmap(picture))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawImage(image, new SKRect(0, 0, small.Width, small.Height), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var jpeg = small.Encode(SKEncodedImageFormat.Jpeg, 85);
        return jpeg.ToArray();
    }

    private static long _awake;

    /// <summary>Verschiebt das Einschlafen des PCs, solange jemand hört. Danach schläft er wie eingestellt.</summary>
    private static void StayAwake()
    {
        var (now, last) = (Environment.TickCount64, Interlocked.Read(ref _awake));
        if (now - last < 30_000 || Interlocked.CompareExchange(ref _awake, now, last) != last) return;
        if (OperatingSystem.IsWindows()) SetThreadExecutionState(1);
    }

    [DllImport("kernel32")]
    private static extern uint SetThreadExecutionState(uint state);
}
