using Avalonia.Media.Imaging;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Öffnet Bilder aus fremden Dateien.</summary>
public static class Pictures
{
    /// <summary>So viele Bildpunkte hat kein Cover. Ein kleines, stark gepacktes Riesenbild würde sonst den Arbeitsspeicher füllen.</summary>
    public const long Limit = 100_000_000;

    /// <param name="width">Auf diese Breite verkleinern, 0 lässt die Größe.</param>
    public static Bitmap Decode(byte[] data, int width = 0)
    {
        if (!Fits(data)) throw new ArgumentException(T("Das Bild ist zu groß."));
        var stream = new MemoryStream(data);
        return width > 0 ? Bitmap.DecodeToWidth(stream, width) : new Bitmap(stream);
    }

    /// <returns>Null, wenn es kein lesbares Bild ist.</returns>
    public static SKBitmap? ForEditing(byte[] data)
    {
        if (!Fits(data)) return null;
        using var codec = SKCodec.Create(new MemoryStream(data));
        return codec == null ? null : SKBitmap.Decode(codec);
    }

    /// <summary>Liest nur die Angaben am Anfang. Was kein Bild ist, fällt erst beim Öffnen auf.</summary>
    public static bool Fits(byte[] data)
    {
        using var codec = SKCodec.Create(new MemoryStream(data));
        return codec == null || (long)codec.Info.Width * codec.Info.Height <= Limit;
    }
}
