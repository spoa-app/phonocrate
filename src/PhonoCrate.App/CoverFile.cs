using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Ein Cover aus einer eigenen Datei.</summary>
public static class CoverFile
{
    public static FilePickerFileType Types => new(T("Bilder")) { Patterns = ["*.jpg", "*.jpeg", "*.png", "*.gif", "*.webp"] };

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
        return OnlineData.ToCover(data, T("eigene Datei"));
    }

    private static byte[]? ToJpeg(byte[] data)
    {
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

    /// <returns>Null, wenn es kein passendes Bild ist.</returns>
    public static async Task<Cover?> FromFileAsync(string path)
    {
        // Ein Cover ist nie so groß. So bleibt ein versehentlich abgelegter Film folgenlos.
        if (new FileInfo(path) is not { Exists: true, Length: < 50_000_000 }) return null;
        return Read(await File.ReadAllBytesAsync(path));
    }
}
