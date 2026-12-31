using PhonoCrate.App;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    [Fact]
    public Task ListeAlsPdf() => _stage.Session.Dispatch(async () =>
    {
        var model = (MainModel)(await StartAsync()).DataContext!;
        var item = model.Collection!.Items[0];
        // Genug für mehrere Seiten, mit Schrift, die nicht jede Schriftart kennt.
        var items = Enumerable.Range(1, 40).Select(n =>
        {
            var record = AlbumRecord.Parse(item.Record.ToJson());
            record.Album.Title = n == 2 ? "日本語のアルバム" : n == 3 ? "أغاني" : $"Album {n} mit einem ziemlich langen Titel, der nicht in eine einzige Zeile passt, sondern umbrochen werden muss ÄÖÜß";
            return new CollectionItem { RecordPath = Path.Combine(_stage.Folder, $"{n}", "cd-info.json"), Record = record, Formats = item.Formats, CompleteFormats = item.CompleteFormats, Qualities = item.Qualities };
        }).ToList();
        var path = Environment.GetEnvironmentVariable("PHONOCRATE_PDF") ?? Path.Combine(_stage.Folder, "liste.pdf");
        await ListPdf.SaveAsync(path, items, new(true, true, true), new(2026, 12, 29));
        var bytes = await File.ReadAllBytesAsync(path);
        Assert.True(bytes.AsSpan().StartsWith("%PDF"u8));
        Assert.True(System.Text.Encoding.Latin1.GetString(bytes).Split("/Type /Page\n").Length > 3);
        return true;
    }, CancellationToken.None);

    [Fact]
    public void EinRiesigesBildWirdNichtGeöffnet()
    {
        byte[] Picture(int width, int height)
        {
            using var b = new SkiaSharp.SKBitmap(width, height, SkiaSharp.SKColorType.Gray8, SkiaSharp.SKAlphaType.Opaque);
            using var png = b.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        Assert.True(Pictures.Fits(Picture(3000, 3000)) && Pictures.Fits([1, 2, 3]));
        var big = Picture(12000, 9000);
        Assert.False(Pictures.Fits(big));
        Assert.Null(CoverFile.Read(big));
        Assert.Throws<ArgumentException>(() => Pictures.Decode(big));
    }
}
