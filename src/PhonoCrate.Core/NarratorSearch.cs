using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace PhonoCrate.Core;

/// <summary>Ein Sprecher, den ein Dienst zu einem Hörbuch nennt.</summary>
/// <param name="Edition">Zu welcher Ausgabe, denn vom selben Buch gibt es oft mehrere Lesungen.</param>
/// <param name="Page">Die Seite dazu, zum Nachsehen im Browser.</param>
public sealed record NarratorHit(string Name, string Source, string Edition, string? Page);

public sealed partial class OnlineData
{
    private const string LibraryName = "Deutsche Nationalbibliothek";
    private const string Library = "https://services.dnb.de/sru/dnb";
    private static readonly XNamespace Marc = "http://www.loc.gov/MARC21/slim";

    /// <summary>Sucht zu einem Hörbuch den Sprecher. Nur auf Knopfdruck, übertragen werden Autor und Titel.</summary>
    public async Task<List<NarratorHit>> FindNarratorsAsync(AlbumInfo book, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        var author = Sampler.Is(book.Artist) || book.IsUnknown ? "" : Narrator.Split(book.Artist).Author;
        var title = Narrator.PlainTitle(book.Title);
        if (title == "") return [];
        // Alle Dienste zugleich, sonst hielte ein überlasteter die anderen auf.
        var answers = await Task.WhenAll(
            Ask("MusicBrainz", s.UseMusicBrainz, () => MusicBrainzNarratorsAsync(s, author, title, book.ReleaseId, ct)),
            Ask(LibraryName, s.UseLibrary, () => LibraryNarratorsAsync(s, author, title, ct)),
            Ask("Discogs", DiscogsReady(s), () => DiscogsNarratorsAsync(s, author, title, ct)));
        foreach (var problem in answers.SelectMany(a => a.Problems)) problems.Add(problem);
        return [.. answers.SelectMany(a => a.Found).DistinctBy(h => (Spellings.Key(h.Name), h.Source, h.Edition))];

        async Task<(List<NarratorHit> Found, List<string> Problems)> Ask(string service, bool on, Func<Task<List<NarratorHit>>> ask)
        {
            var (found, own) = (new List<NarratorHit>(), new List<string>());
            if (!on) return (found, own);
            try { await Try(service, async () => found = await ask(), own, ct); }
            catch (DiscogsKeyException) { own.Add(T("Discogs nimmt deinen Schlüssel nicht an. Bitte prüf ihn in den Einstellungen unter „Titeldaten“.")); }
            return (found, own);
        }
    }

    private async Task<List<NarratorHit>> LibraryNarratorsAsync(Settings s, string author, string title, CancellationToken ct)
    {
        var terms = Words(title).Select(w => $"TIT=\"{w}\"").ToList();
        if (Words(author).LastOrDefault() is { } name) terms.Add($"WOE=\"{name}\"");
        var query = string.Join(" and ", terms) + " and (WOE=Erzähler or WOE=Sprecher or WOE=gelesen)";
        return await LibraryCallAsync(s, $"{Library}?version=1.1&operation=searchRetrieve&maximumRecords=50&recordSchema=MARC21-xml&query={Uri.EscapeDataString(query)}", ct) is { } xml ? ParseLibrary(xml, title) : [];
    }

    private async Task<List<NarratorHit>> DiscogsNarratorsAsync(Settings s, string author, string title, CancellationToken ct)
    {
        var result = new List<NarratorHit>();
        var search = string.Join('&', new[] { ("artist", author), ("release_title", title) }.Where(t => t.Item2 != "").Select(t => $"{t.Item1}={Uri.EscapeDataString(t.Item2)}"));
        if (await DiscogsCallAsync(s, $"/database/search?type=release&per_page=50&{search}", ct) is not { } json) return result;
        using var doc = JsonDocument.Parse(json);
        var ids = Items(doc.RootElement, "results").Where(r => Narrator.SameTitle(Str(r, "title").Split(" - ", 2)[^1], title)).Select(r => Number(r, "id")).Where(id => id != "").Take(6).ToList();
        foreach (var id in ids)
            if (await DiscogsCallAsync(s, $"/releases/{id}", ct) is { } release && ParseDiscogsNarrator(release) is { } hit) result.Add(hit);
        return result;
    }

    private static readonly SemaphoreSlim LibraryGate = new(1, 1);
    private static DateTime _lastLibraryCall;

    /// <summary>Der Katalog lehnt zu viele Anfragen kurz hintereinander ab.</summary>
    private async Task<byte[]?> LibraryCallAsync(Settings s, string url, CancellationToken ct)
    {
        await LibraryGate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                if (_lastLibraryCall.AddSeconds(attempt == 0 ? 2 : 5 * attempt) - DateTime.UtcNow is var wait && wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                _lastLibraryCall = DateTime.UtcNow;
                try { return await GetAsync(s, url, ct, false); }
                catch (ServiceException e) when (attempt < 2 && Busy(e.StatusCode!.Value)) { }
            }
        }
        finally { LibraryGate.Release(); }
    }

    private async Task<List<NarratorHit>> MusicBrainzNarratorsAsync(Settings s, string author, string title, string? known, CancellationToken ct)
    {
        var server = $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/release";
        var query = $"release:({Escape(title)})" + (author != "" ? $" AND artist:({Escape(author)})" : "");
        List<string> ids = [];
        if (await MusicBrainzCallAsync(s, $"{server}?query={Uri.EscapeDataString(query)}&limit=25&fmt=json", ct) is { } json)
        {
            using var doc = JsonDocument.Parse(json);
            ids = [.. Items(doc.RootElement, "releases").Where(r => Narrator.SameTitle(Str(r, "title"), title)).Select(r => Str(r, "id")).Where(id => id != "")];
        }
        // Die schon erkannte Ausgabe zuerst.
        if (known is { Length: > 0 }) ids = [known, .. ids.Where(id => id != known)];
        var result = new List<NarratorHit>();
        foreach (var id in ids.Take(4))
            if (await MusicBrainzCallAsync(s, $"{server}/{id}?inc=artist-credits+artist-rels+recordings+recording-level-rels+labels&fmt=json", ct) is { } release && ParseMusicBrainzNarrator(release) is { } hit)
                result.Add(hit);
        return result;
    }

    public static NarratorHit? ParseMusicBrainzNarrator(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        static IEnumerable<string> Spoken(JsonElement e) => Items(e, "relations")
            .Where(x => Str(x, "type") == "vocal" && Items(x, "attributes").Any(a => a.ValueKind == JsonValueKind.String && a.GetString() == "spoken vocals") && x.TryGetProperty("artist", out _))
            .Select(x => Str(x.GetProperty("artist"), "name")).Distinct();
        var names = Spoken(r).ToList();
        if (names.Count == 0)
        {
            // Nur wer den größten Teil liest, nicht wer einmal zu Wort kommt.
            var tracks = Items(r, "media").SelectMany(m => Items(m, "tracks")).Select(t => t.TryGetProperty("recording", out var x) ? Spoken(x).ToList() : []).ToList();
            names = [.. tracks.SelectMany(t => t).GroupBy(n => n).Where(g => g.Count() * 2 > tracks.Count).OrderByDescending(g => g.Count()).Select(g => g.Key)];
        }
        var name = names.Count is > 0 and <= 4 ? string.Join(", ", names) : Narrator.Split(Credit(r)).Narrator ?? Narrator.Find(Str(r, "title")) ?? Narrator.Find(Str(r, "disambiguation"));
        if (name == null) return null;
        var label = Items(r, "label-info").Select(l => l.TryGetProperty("label", out var x) ? Str(x, "name") : "").FirstOrDefault(l => l != "") ?? "";
        return new(name, "MusicBrainz", Edition(Str(r, "title"), label, Left4(Str(r, "date"))), $"https://musicbrainz.org/release/{Str(r, "id")}");
    }

    public static NarratorHit? ParseDiscogsNarrator(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        var names = Items(r, "extraartists").Concat(Items(r, "tracklist").SelectMany(t => Items(t, "extraartists"))).Where(Reads).Select(a => PlainName(Str(a, "name"))).Where(n => n != "").Distinct().ToList();
        if (names.Count is 0 or > 4) return null;
        return new(string.Join(", ", names), "Discogs", Edition(Str(r, "title"), Items(r, "labels").Select(l => PlainName(Str(l, "name"))).FirstOrDefault() ?? "", Number(r, "year") is { Length: 4 } year ? year : ""), $"https://www.discogs.com/release/{Number(r, "id")}");
    }

    private static bool Reads(JsonElement artist) => Str(artist, "role").Split(',').Any(x => x.Split('[')[0].Trim() is "Read By" or "Narrator");

    /// <summary>Katalog der Nationalbibliothek. Der Sprecher steht als Beteiligter mit dem Kürzel „nrt“ oder ausgeschrieben beim Titel.</summary>
    public static List<NarratorHit> ParseLibrary(byte[] xml, string title)
    {
        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml), new() { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            doc = XDocument.Load(reader);
        }
        catch (XmlException e) { throw new FormatException(e.Message, e); }
        var result = new List<NarratorHit>();
        foreach (var r in doc.Descendants(Marc + "record"))
        {
            IEnumerable<XElement> Fields(params string[] tags) => r.Elements(Marc + "datafield").Where(f => tags.Contains((string?)f.Attribute("tag")));
            // Steuerzeichen markieren im Katalog Artikel, die beim Sortieren nicht zählen.
            static string[] Subs(XElement f, string code) => [.. f.Elements(Marc + "subfield").Where(x => (string?)x.Attribute("code") == code).Select(x => string.Concat(x.Value.Where(c => !char.IsControl(c))).Trim()).Where(x => x != "")];
            string First(string code, params string[] tags) => Fields(tags).SelectMany(f => Subs(f, code)).FirstOrDefault() ?? "";
            // Bei Reihen steht der eigentliche Titel im Zusatz: „Harry Potter“, Teil 1, „… und der Stein der Weisen“.
            var (name, part) = (First("a", "245"), First("p", "245"));
            if (!Narrator.SameTitle(part == "" ? name : $"{name} {part}", title) && (part == "" || !Narrator.SameTitle(part, title))) continue;
            if (part == "" && First("n", "245") != "" && Narrator.PlainTitle(name).Length < title.Length) continue;
            var publisher = First("b", "264", "260");
            if (publisher == LibraryName) publisher = "";
            var readers = Fields("100", "700").Where(f => Subs(f, "4").Any(c => c.EndsWith("nrt", StringComparison.Ordinal)) || Subs(f, "e").Any(e => Role().IsMatch(e)))
                .SelectMany(f => Subs(f, "a").Take(1)).Select(n => n.Split(", ", 2) is [var last, var first] ? $"{first} {last}" : n).Distinct().ToList();
            var who = readers.Count is > 0 and <= 4 ? string.Join(", ", readers) : readers.Count == 0 ? Narrator.Find(First("c", "245")) ?? Narrator.Find(First("b", "245")) : null;
            if (who == null) continue;
            var id = r.Elements(Marc + "controlfield").FirstOrDefault(f => (string?)f.Attribute("tag") == "001")?.Value.Trim() ?? "";
            result.Add(new(who, LibraryName, Edition(part == "" ? name : $"{name}. {part}", publisher, Year().Match(First("c", "264", "260")).Value), id != "" && id.All(char.IsLetterOrDigit) ? $"https://d-nb.info/{id}" : null));
        }
        return result;
    }

    private static string Edition(string title, string publisher, string year) => string.Join(", ", new[] { title, publisher, year }.Where(t => t != ""));
    private static IEnumerable<string> Words(string text) => new string([.. text.Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    [GeneratedRegex(@"^(?:Erzähler|Sprecher|Vorleser|Narrator)", RegexOptions.IgnoreCase)]
    private static partial Regex Role();
    [GeneratedRegex(@"\b(?:19|20)\d\d\b")]
    private static partial Regex Year();
}
