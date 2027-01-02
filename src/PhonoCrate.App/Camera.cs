using FlashCap;

namespace PhonoCrate.App;

/// <summary>Eine angeschlossene Kamera. Die Bilder kommen als fertige Bilddateien (JPEG oder BMP) aus einem fremden Faden.</summary>
public sealed record Camera(string Name, Func<Action<byte[]>, CancellationToken, Task<Func<Task>>> StartAsync)
{
    // Das liest die Sprachausgabe vor.
    public override string ToString() => Name;

    /// <summary>Tests setzen hier eine eigene Kamera ein.</summary>
    public static Func<List<Camera>> List { get; set; } = Connected;

    private static List<Camera> Connected()
    {
        // „Video for Windows“ öffnet eigene Auswahlfenster, und dieselbe Kamera soll nur einmal dastehen.
        var all = new CaptureDevices().EnumerateDescriptors().Where(d => d.DeviceType != DeviceTypes.VideoForWindows && Best(d) != null).ToList();
        return all.GroupBy(d => d.DeviceType).OrderByDescending(g => g.Key == DeviceTypes.DirectShow).FirstOrDefault()?.Select(d => new Camera(d.Name, (frame, ct) => OpenAsync(d, frame, ct))).ToList() ?? [];
    }

    /// <summary>Rund 1280 Punkte Breite reichen für die Striche, mehr bremst nur.</summary>
    private static VideoCharacteristics? Best(CaptureDeviceDescriptor d) => d.Characteristics.Where(c => c.PixelFormat != PixelFormats.Unknown && c.Height > 0)
        .OrderBy(c => (double)c.FramesPerSecond < 5).ThenBy(c => Math.Abs(c.Width - 1280) + Math.Abs(c.Height - 720)).ThenByDescending(c => (double)c.FramesPerSecond <= 30).ThenByDescending(c => (double)c.FramesPerSecond).FirstOrDefault();

    private static async Task<Func<Task>> OpenAsync(CaptureDeviceDescriptor d, Action<byte[]> frame, CancellationToken ct)
    {
        var device = await d.OpenAsync(Best(d)!, TranscodeFormats.Auto, scope => frame(scope.Buffer.CopyImage()), ct);
        try { await device.StartAsync(ct); }
        catch { await device.DisposeAsync(); throw; }
        return async () => { try { await device.StopAsync(); } finally { await device.DisposeAsync(); } };
    }
}
