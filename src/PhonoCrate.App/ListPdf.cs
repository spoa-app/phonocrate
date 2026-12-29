using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Skia.Helpers;
using PhonoCrate.Core;
using SkiaSharp;

namespace PhonoCrate.App;

/// <summary>Die Sammlung als PDF auf DIN A4. Der Text bleibt durchsuchbar und lässt sich kopieren.</summary>
public static class ListPdf
{
    private const double PageWidth = 595, PageHeight = 842, Edge = 42, Footer = 24, Gap = 10;

    /// <summary>Eine Zeile: mehrere Texte nebeneinander, eingerückt oder am rechten Rand.</summary>
    private sealed record Line(double Height, List<(TextLayout Text, double X, double Y)> Parts, bool KeepWithNext = false);

    private sealed class Page(List<Line> lines, string footer) : Control
    {
        public override void Render(DrawingContext context)
        {
            var y = Edge;
            foreach (var line in lines)
            {
                foreach (var (text, x, dy) in line.Parts) text.Draw(context, new Point(x, y + dy));
                y += line.Height;
            }
            var end = Layout(footer, 8, Brushes.Gray, PageWidth - 2 * Edge, align: TextAlignment.End);
            end.Draw(context, new Point(Edge, PageHeight - Edge + 4));
        }
    }

    /// <summary>Inter tauscht sonst Doppelpunkt und Klammern gegen Formen, die beim Suchen und Kopieren im PDF fehlen.</summary>
    private static readonly FontFeatureCollection Plain = [FontFeature.Parse("calt=0"), FontFeature.Parse("case=0")];

    private static TextLayout Layout(string text, double size, IBrush brush, double width, FontWeight weight = FontWeight.Normal, TextAlignment align = TextAlignment.Start) =>
        new(text, new Typeface(FontFamily.Default, FontStyle.Normal, weight), size, brush, align, TextWrapping.Wrap, flowDirection: Texts.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, maxWidth: Math.Max(20, width), fontFeatures: Plain);

    /// <summary>Muss im Oberflächenfaden laufen, weil Avalonia die Schriften dort setzt.</summary>
    public static async Task SaveAsync(string path, IReadOnlyList<CollectionItem> items, ListOptions o, DateTime now)
    {
        var sorted = ListExport.Sort(items);
        const double width = PageWidth - 2 * Edge;
        var lines = new List<Line>();
        void Add(string text, double size, IBrush brush, double indent = 0, FontWeight weight = FontWeight.Normal, double after = 1, bool keep = false, string right = "")
        {
            var end = right == "" ? null : Layout(right, size, brush, width, align: Texts.RightToLeft ? TextAlignment.End : TextAlignment.Start);
            var room = width - indent - (end == null ? 0 : end.WidthIncludingTrailingWhitespace + Gap);
            var main = Layout(text, size, brush, room, weight);
            var parts = new List<(TextLayout, double, double)> { (main, Texts.RightToLeft ? PageWidth - Edge - indent - Math.Max(20, room) : Edge + indent, 0) };
            if (end != null) parts.Add((end, Texts.RightToLeft ? Edge : PageWidth - Edge - end.WidthIncludingTrailingWhitespace, 0));
            lines.Add(new(Math.Max(main.Height, end?.Height ?? 0) + after, parts, keep));
        }
        static string Join(params IEnumerable<string> parts) => string.Join(" · ", parts.Where(p => p != "").Select(Texts.Isolate));

        var albums = sorted.Count == 1 ? T("1 Album") : T($"{sorted.Count} Alben");
        Add(T("Musiksammlung"), 20, Brushes.Black, weight: FontWeight.SemiBold);
        Add(Join(albums, sorted.Sum(i => i.TrackCount) is var n && n == 1 ? T("1 Titel") : T($"{n} Titel"), $"{now:d}"), 10, Brushes.DimGray, after: 14);
        foreach (var i in sorted)
        {
            // Ein paar tausend Alben setzen dauert. Zwischendurch bleibt das Fenster bedienbar.
            if (lines.Count % 200 < 3) await Task.Delay(1);
            var a = i.Album;
            var name = a.IsUnknown ? a.Title : $"{a.Artist} – {a.Title}{(a.Year != "" ? $" ({a.Year})" : "")}{(a.DiscCount > 1 ? T($", CD {a.DiscNumber} von {a.DiscCount}") : "")}";
            var details = Join(a.Genre, i.TrackCount == 1 ? T("1 Titel") : T($"{i.TrackCount} Titel"), ListExport.Time(ListExport.LengthOf(i)), ListExport.Formats(i));
            if (o.Quality && i.Quality is { } q) details = Join(details, T($"Qualität: {q.Description}"));
            Add(Texts.Isolate(name), 10.5, Brushes.Black, weight: FontWeight.SemiBold, keep: true);
            Add(details, 8.5, Brushes.DimGray, after: o.Folders || o.Tracks ? 2 : 7, keep: o.Folders || o.Tracks);
            if (o.Folders) Add(Texts.Isolate(i.Folder), 8.5, Brushes.DimGray, after: o.Tracks ? 2 : 7, keep: o.Tracks);
            if (!o.Tracks) continue;
            var toc = i.Record.Toc;
            var tracks = toc.AudioTracks.ToList();
            foreach (var t in tracks)
            {
                var info = a.Tracks.FirstOrDefault(x => x.Number == t.Number);
                var title = $"{info?.ShownNumber ?? t.Number:00}  {Texts.Isolate($"{info?.Title}{(info?.Artist is { Length: > 0 } own && own != a.Artist ? $" – {own}" : "")}")}";
                // Haben alle Titel dieselbe Qualität, steht sie schon beim Album.
                var quality = o.Quality && i.Qualities?.Values.Distinct().Count() > 1 ? i.Qualities.GetValueOrDefault(t.Number)?.Description ?? "" : "";
                Add(title, 9, Brushes.Black, indent: 12, after: t == tracks[^1] ? 9 : 1, right: Join(quality, ListExport.Time(toc.LengthOf(t))));
            }
        }

        // Umbrechen: Die Überschrift eines Albums steht nie allein unten auf der Seite.
        var pages = new List<List<Line>> { new() };
        double used = 0;
        const double room = PageHeight - 2 * Edge - Footer;
        for (var k = 0; k < lines.Count; k++)
        {
            var needed = lines[k].Height;
            for (var m = k; lines[m].KeepWithNext && m + 1 < lines.Count; m++) needed += lines[m + 1].Height;
            if (used > 0 && used + (k > 0 && lines[k - 1].KeepWithNext ? lines[k].Height : needed) > room) { pages.Add([]); used = 0; }
            pages[^1].Add(lines[k]);
            used += lines[k].Height;
        }

        var temp = path + ".neu";
        try
        {
            await using (var stream = File.Create(temp))
            using (var document = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = T("Musiksammlung"), Creator = "PhonoCrate", Creation = now, Modified = now }))
            {
                for (var p = 0; p < pages.Count; p++)
                {
                    var page = new Page(pages[p], T($"Seite {p + 1} von {pages.Count}")) { Width = PageWidth, Height = PageHeight };
                    page.Measure(new Size(PageWidth, PageHeight));
                    page.Arrange(new Rect(0, 0, PageWidth, PageHeight));
                    await DrawingContextHelper.RenderAsync(document.BeginPage((float)PageWidth, (float)PageHeight), page, new Rect(0, 0, PageWidth, PageHeight), new Vector(96, 96));
                    document.EndPage();
                }
                document.Close();
            }
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
