using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

public class ScanTests
{
    /// <summary>Ein Strichcode auf hellgrauem Grund, leicht verrauscht wie von einer Kamera.</summary>
    private static (byte[] Gray, int Width, int Height) Picture(string code, int width, int height, int bar, int noise)
    {
        var matrix = new ZXing.BarcodeWriterGeneric { Format = ZXing.BarcodeFormat.EAN_13, Options = new() { Width = bar, Height = bar / 2, Margin = 10 } }.Encode(code.PadLeft(13, '0'));
        var gray = new byte[width * height];
        var random = new Random(1);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var (bx, by) = (x - (width - matrix.Width) / 2, y - (height - matrix.Height) / 2);
                var inside = bx >= 0 && by >= 0 && bx < matrix.Width && by < matrix.Height;
                gray[y * width + x] = (byte)Math.Clamp((inside ? matrix[bx, by] ? 50 : 200 : 150) + random.Next(-noise, noise + 1), 0, 255);
            }
        return (gray, width, height);
    }

    [Theory, InlineData("4006381333931", 1280, 720, 600, 30), InlineData("724352190201", 1280, 720, 400, 20), InlineData("4006381333931", 2000, 1500, 1800, 60)]
    public void StrichcodeWirdImBildErkannt(string code, int width, int height, int bar, int noise)
    {
        var (gray, w, h) = Picture(code, width, height, bar, noise);
        Assert.Equal(code.PadLeft(13, '0'), BarcodeImage.Read(gray, w, h)?.PadLeft(13, '0'));
        // Hochkant gehalten.
        var turned = new byte[gray.Length];
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) turned[x * h + h - 1 - y] = gray[y * w + x];
        Assert.Equal(code.PadLeft(13, '0'), BarcodeImage.Read(turned, h, w)?.PadLeft(13, '0'));
    }

    [Fact]
    public void OhneStrichcodeWirdNichtsErfunden()
    {
        var random = new Random(2);
        var gray = new byte[1280 * 720];
        for (var i = 0; i < 5; i++) { random.NextBytes(gray); Assert.Null(BarcodeImage.Read(gray, 1280, 720)); }
        Assert.Null(BarcodeImage.Read(new byte[4], 2, 2));
    }

    [Fact]
    public void QrCodeEnthältDieAdresse()
    {
        const string address = "http://192.168.178.20:51234/abcdefgh2345";
        var fields = BarcodeImage.Qr(address);
        const int size = 6, edge = 24;
        var n = fields.GetLength(0) * size + 2 * edge;
        var gray = Enumerable.Repeat((byte)255, n * n).ToArray();
        for (var y = 0; y < n - 2 * edge; y++) for (var x = 0; x < n - 2 * edge; x++) if (fields[y / size, x / size]) gray[(y + edge) * n + x + edge] = 0;
        Assert.Equal(address, new ZXing.BarcodeReaderGeneric().Decode(new ZXing.RGBLuminanceSource(gray, n, n, ZXing.RGBLuminanceSource.BitmapFormat.Gray8))?.Text);
    }

    [Theory, InlineData("192.168.178.20", true), InlineData("10.0.0.3", true), InlineData("172.20.1.1", true), InlineData("172.32.1.1", false), InlineData("8.8.8.8", false), InlineData("169.254.1.1", false), InlineData("::1", false)]
    public void NurDasEigeneNetz(string address, bool own) => Assert.Equal(own, PhoneScan.IsPrivate(IPAddress.Parse(address)));

    [Fact]
    public async Task HandySeiteNimmtBildUndNummer()
    {
        var taken = new List<string>();
        using var http = new HttpClient();
        string address;
        using (var phone = new PhoneScan(IPAddress.Loopback, file => file is [7, ..] && file.Length == 300_000 ? "724352190201" : null, c => { taken.Add(c); return Task.FromResult("Gefunden"); }))
        {
            address = phone.Address;
            var page = await http.GetAsync(address);
            Assert.Contains("capture=\"environment\"", await page.Content.ReadAsStringAsync());
            Assert.Equal("no-store", page.Headers.CacheControl!.ToString());

            async Task<string> Send(byte[] body, string type)
            {
                var content = new ByteArrayContent(body) { Headers = { ContentType = MediaTypeHeaderValue.Parse(type) } };
                return await (await http.PostAsync(address, content)).Content.ReadAsStringAsync();
            }
            var picture = new byte[300_000];
            picture[0] = 7;
            Assert.Equal("724352190201\nGefunden", await Send(picture, "image/jpeg"));
            Assert.StartsWith("Auf dem Bild ist kein Strichcode", await Send([1], "image/jpeg"));
            Assert.Equal("Gefunden", await Send("7 24352 19020 1"u8.ToArray(), "text/plain;charset=UTF-8"));
            Assert.StartsWith("Das ist kein gültiger Strichcode", await Send("123"u8.ToArray(), "text/plain"));
            Assert.Equal(["724352190201", "724352190201"], taken);

            // Ohne die Adresse aus dem QR-Code gibt es nichts.
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(new Uri(new Uri(address), "/"))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync(address + "x", new StringContent("724352190201"))).StatusCode);
            Assert.Equal(2, taken.Count);

            // Zu große Ansagen und Unsinn beenden nur diese Verbindung.
            foreach (var bad in new[] { "POST " + new Uri(address).AbsolutePath + " HTTP/1.1\r\nContent-Length: 999999999\r\n\r\n", "\r\n\r\n", new string('x', 40_000) })
            {
                using var raw = new TcpClient();
                await raw.ConnectAsync(IPAddress.Loopback, new Uri(address).Port);
                try { await raw.GetStream().WriteAsync(Encoding.ASCII.GetBytes(bad)); await raw.GetStream().ReadAsync(new byte[100]).AsTask().WaitAsync(TimeSpan.FromSeconds(5)); } catch (IOException) { }
            }
            Assert.Equal(HttpStatusCode.OK, (await http.GetAsync(address)).StatusCode);
        }
        await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync(address));
    }
}
