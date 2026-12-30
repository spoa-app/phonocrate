using Avalonia.Controls;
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
            using var picture = SKBitmap.Decode(data);
            if (picture == null) return null;
            // JPG kennt keine Durchsichtigkeit, sie würde sonst schwarz.
            using var solid = new SKBitmap(picture.Width, picture.Height, SKColorType.Rgba8888, SKAlphaType.Opaque);
            using (var canvas = new SKCanvas(solid)) { canvas.Clear(SKColors.White); canvas.DrawBitmap(picture, 0, 0); }
            using var jpeg = solid.Encode(SKEncodedImageFormat.Jpeg, 92);
            data = jpeg.ToArray();
        }
        return OnlineData.ToCover(data, T("eigene Datei"));
    }
}
