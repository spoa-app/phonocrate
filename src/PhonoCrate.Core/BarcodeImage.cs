using ZXing;
using ZXing.Common;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace PhonoCrate.Core;

/// <summary>Liest den Strichcode aus einem Bild und zeichnet den QR-Code für das Handy.</summary>
public static class BarcodeImage
{
    /// <param name="gray">Ein Byte Helligkeit je Bildpunkt, Zeile für Zeile.</param>
    /// <returns>Die geprüfte Nummer, oder null, wenn keiner zu erkennen ist.</returns>
    public static string? Read(byte[] gray, int width, int height)
    {
        var reader = new BarcodeReaderGeneric { Options = new DecodingOptions { TryHarder = true, PossibleFormats = [BarcodeFormat.EAN_13, BarcodeFormat.UPC_A] } };
        string? Try(byte[] g, int w, int h) => reader.Decode(new RGBLuminanceSource(g, w, h, RGBLuminanceSource.BitmapFormat.Gray8)) is { } hit ? Barcode.Parse(hit.Text) : null;
        while (true)
        {
            // Entlang der Striche gemittelt verschwindet das Rauschen, und die Kanten bleiben scharf. Danach dasselbe hochkant.
            if ((Try(gray, width, height) ?? Try(Smooth(gray, width, height), width, height)) is { } code) return code;
            var turned = Turn(gray, width, height);
            if ((Try(turned, height, width) ?? Try(Smooth(turned, height, width), height, width)) is { } upright) return upright;
            // Kleiner wird auch ein sehr nah oder leicht unscharf aufgenommener Code lesbar.
            if (Math.Min(width, height) < 400) return null;
            (gray, width, height) = Half(gray, width, height);
        }
    }

    /// <summary>Mittelt jeden Bildpunkt mit seinen Nachbarn darüber und darunter.</summary>
    private static byte[] Smooth(byte[] gray, int width, int height)
    {
        const int reach = 5;
        if (height <= 2 * reach) return gray;
        var result = new byte[gray.Length];
        var sums = new int[width];
        for (var y = 0; y < 2 * reach; y++) for (var x = 0; x < width; x++) sums[x] += gray[y * width + x];
        for (var y = reach; y < height - reach; y++)
            for (int x = 0, at = y * width; x < width; x++, at++)
            {
                sums[x] += gray[at + reach * width];
                result[at] = (byte)(sums[x] / (2 * reach + 1));
                sums[x] -= gray[at - reach * width];
            }
        return result;
    }

    private static byte[] Turn(byte[] gray, int width, int height)
    {
        var result = new byte[gray.Length];
        for (var y = 0; y < height; y++) for (var x = 0; x < width; x++) result[x * height + height - 1 - y] = gray[y * width + x];
        return result;
    }

    private static (byte[], int, int) Half(byte[] gray, int width, int height)
    {
        var (w, h) = (width / 2, height / 2);
        var result = new byte[w * h];
        for (var y = 0; y < h; y++)
            for (int x = 0, a = 2 * y * width, b = a + width; x < w; x++, a += 2, b += 2) result[y * w + x] = (byte)((gray[a] + gray[a + 1] + gray[b] + gray[b + 1]) / 4);
        return (result, w, h);
    }

    /// <returns>Die Felder des QR-Codes ohne Rand, [Zeile, Spalte], true ist schwarz.</returns>
    public static bool[,] Qr(string text)
    {
        var matrix = new QRCodeWriter().encode(text, BarcodeFormat.QR_CODE, 0, 0, new Dictionary<EncodeHintType, object> { [EncodeHintType.MARGIN] = 0, [EncodeHintType.ERROR_CORRECTION] = ErrorCorrectionLevel.M });
        var result = new bool[matrix.Height, matrix.Width];
        for (var y = 0; y < matrix.Height; y++) for (var x = 0; x < matrix.Width; x++) result[y, x] = matrix[x, y];
        return result;
    }
}
