using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Ein Cover aus einer eigenen Datei.</summary>
public static partial class CoverFile
{
    private const long Limit = 50_000_000;

    private static readonly string[] Endings = [".jpg", ".jpeg", ".png", ".gif", ".webp"];
    public static FilePickerFileType Types => new(T("Bilder")) { Patterns = [.. Endings.Select(e => "*" + e)] };
    public static bool HasEnding(string path) => Endings.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <returns>Beides leer, wenn die Auswahl abgebrochen wurde.</returns>
    public static async Task<(Cover? Cover, string Problem)> ChooseAsync(Window window)
    {
        var choice = await window.DateiAsync(new FilePickerOpenOptions { Title = T("Cover wählen"), FileTypeFilter = [Types] });
        if (choice.Pfad is not { } path) return (null, choice.Problem);
        try { return Read(await File.ReadAllBytesAsync(path)) is { } cover ? (cover, "") : (null, T("Bitte ein Bild im Format JPG, PNG, GIF oder WebP wählen.")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return (null, T($"Bild lässt sich nicht öffnen: {e.Message}")); }
    }

    /// <summary>Browser speichern Bilder oft als WebP. Player kennen das nicht, deshalb wird daraus ein JPG.</summary>
    /// <returns>Null, wenn es kein passendes Bild ist.</returns>
    public static Cover? Read(byte[] data)
    {
        if (data.Length > 12 && data.AsSpan(0, 4).SequenceEqual("RIFF"u8) && data.AsSpan(8, 4).SequenceEqual("WEBP"u8))
        {
            if (ToJpeg(data) is not { } jpeg) return null;
            data = jpeg;
        }
        return Pictures.Fits(data) ? OnlineData.ToCover(data, T("eigene Datei")) : null;
    }

    private static byte[]? ToJpeg(byte[] data)
    {
        if (!Pictures.Fits(data)) return null;
        using var picture = SKBitmap.Decode(data);
        if (picture == null) return null;
        // JPG kennt keine Durchsichtigkeit, sie würde sonst schwarz.
        using var solid = new SKBitmap(picture.Width, picture.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(solid)) { canvas.Clear(SKColors.White); canvas.DrawBitmap(picture, 0, 0); }
        using var jpeg = solid.Encode(SKEncodedImageFormat.Jpeg, 92);
        return jpeg.ToArray();
    }

    /// <summary>Ein kopiertes Bild oder eine kopierte Bilddatei. Die Zwischenablage liefert Bilder unverpackt, als JPG passen sie in jede Musikdatei.</summary>
    public static async Task<Cover?> FromClipboardAsync(IClipboard clipboard)
    {
        if (await clipboard.TryGetFileAsync() is { } file && file.TryGetLocalPath() is { } path) return await FromFileAsync(path);
        var picture = await clipboard.TryGetBitmapAsync();
        if (picture == null) return null;
        using var png = new MemoryStream();
        picture.Save(png, new PngBitmapEncoderOptions());
        return ToJpeg(png.ToArray()) is { } jpeg ? OnlineData.ToCover(jpeg, T("eigene Datei")) : null;
    }

    private static readonly DataFormat<byte[]> Html = DataFormat.CreateBytesPlatformFormat("HTML Format");
    /// <summary>Die Adresse, mit Nullzeichen am Ende.</summary>
    private static readonly DataFormat<byte[]> Address = DataFormat.CreateBytesPlatformFormat("UniformResourceLocatorW");
    [GeneratedRegex(@"<img\b[^>]*?\ssrc\s*=\s*[""']([^""']+)", RegexOptions.IgnoreCase)] private static partial Regex Source();

    public static bool CanDrop(IDataTransfer data) => data.Contains(DataFormat.File) || FromBrowser(data);
    public static bool FromBrowser(IDataTransfer data) => data.Contains(Html) || data.Contains(Address);

    /// <summary>Eine Datei aus dem Explorer oder ein Bild aus dem Browser. Browser liefern eine Datei ohne Pfad oder nur die Adresse des Bildes.</summary>
    public static Task<Cover?> FromDropAsync(IDataTransfer data, HttpMessageHandler? handler = null)
    {
        // Hier noch nichts abwarten: Nach dem Ablegen gibt Windows die Daten frei.
        var file = data.TryGetFile();
        if (file?.TryGetLocalPath() is { } path) return FromFileAsync(path);
        Cover? cover = null;
        try { if (file is IStorageFile open && open.OpenReadAsync() is { IsCompletedSuccessfully: true } ready) using (var stream = ready.Result) cover = Read(Bytes(stream)); }
        catch (Exception e) when (e is IOException or COMException or NotSupportedException) { }
        finally { file?.Dispose(); }
        if (cover != null) return Task.FromResult<Cover?>(cover);
        var html = data.TryGetValue(Html) is { } bytes ? Encoding.UTF8.GetString(bytes) : "";
        if (Source().Match(html) is { Success: true } m) return FromAddressAsync(WebUtility.HtmlDecode(m.Groups[1].Value), handler);
        return data.TryGetValue(Address) is { } wide ? FromAddressAsync(Encoding.Unicode.GetString(wide).Split('\0')[0], handler) : Task.FromResult<Cover?>(null);
    }

    private static byte[] Bytes(Stream stream)
    {
        using var copy = new MemoryStream();
        var part = new byte[81920];
        for (int n; (n = stream.Read(part, 0, part.Length)) > 0 && copy.Length < Limit;) copy.Write(part, 0, n);
        return copy.ToArray();
    }

    private static async Task<Cover?> FromAddressAsync(string address, HttpMessageHandler? handler)
    {
        if (address.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) && address.IndexOf(";base64,", StringComparison.OrdinalIgnoreCase) is > 0 and var at)
        {
            try { return Read(Convert.FromBase64String(address[(at + 8)..])); }
            catch (FormatException) { return null; }
        }
        if (address.StartsWith("//", StringComparison.Ordinal)) address = "https:" + address;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "http")) return null;
        using var http = OnlineData.CreateClient(handler);
        return Read(await http.GetByteArrayAsync(uri));
    }

    /// <returns>Null, wenn es kein passendes Bild ist.</returns>
    public static async Task<Cover?> FromFileAsync(string path)
    {
        // Ein Cover ist nie so groß. So bleibt ein versehentlich abgelegter Film folgenlos.
        if (new FileInfo(path) is not { Exists: true, Length: < Limit }) return null;
        return Read(await File.ReadAllBytesAsync(path));
    }
}
