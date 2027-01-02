using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

public sealed record Cover(byte[] Data, string MimeType, string Extension, string Source);

/// <summary>Ein Cover zur Auswahl, zunächst nur als kleines Bild.</summary>
/// <param name="Kind">"release" oder "release-group", wie im Cover Art Archive.</param>
/// <param name="Text">Künstler, Album, Jahr und Land der Ausgabe.</param>
public sealed record CoverHit(string Kind, string Id, string Text, byte[] Preview);

/// <summary>Titeldaten von MusicBrainz und GnuDB, Cover vom Cover Art Archive.</summary>
public sealed partial class OnlineData(HttpClient http, Func<Settings> settings)
{
    // Keine Konstante: Sonst fügt der Compiler sie fest in Texte ein, und T() findet dazu keine Übersetzung.
    public static readonly string Version = "0.56.0";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static DateTime _lastMusicBrainzCall = DateTime.MinValue;
    private static DateTime _musicBrainzPause = DateTime.MinValue;
    private static readonly TimeSpan LongestPause = TimeSpan.FromSeconds(30);

    public static HttpClient CreateClient(HttpMessageHandler? handler = null) =>
        new(handler ?? new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, ConnectTimeout = TimeSpan.FromSeconds(10) })
        { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 40 << 20 };

    /// <summary>Beste Treffer zuerst. Fehler einzelner Dienste landen in problems.</summary>
    public async Task<List<AlbumInfo>> FindAlbumsAsync(Toc toc, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        var result = new List<AlbumInfo>();
        if (s.UseMusicBrainz) await Try("MusicBrainz", async () => result = await MusicBrainzAsync(s, toc, ct), problems, ct);
        if (!IsCertain(result) && GnuDbReady(s))
            await Try("GnuDB", async () => result = [.. result.Concat(await GnuDbAsync(s, toc, ct)).OrderByDescending(a => a.Match)], problems, ct);
        return result;
    }

    /// <summary>Kennt MusicBrainz diese CD? Andere Dienste werden nicht gefragt.</summary>
    public async Task<List<AlbumInfo>> AskMusicBrainzAsync(Toc toc, ICollection<string> problems, CancellationToken ct = default)
    {
        var result = new List<AlbumInfo>();
        await Try("MusicBrainz", async () => result = await MusicBrainzAsync(settings(), toc, ct), problems, ct);
        return result;
    }

    /// <summary>GnuDB verlangt bei jeder Abfrage eine E-Mail-Adresse.</summary>
    public static bool GnuDbReady(Settings s) => s.UseGnuDb && s.ContactEmail.Trim().Split('@') is [{ Length: > 0 }, { Length: > 0 }];

    /// <summary>Prüfsummen anderer Kopien. Übertragen wird nur das Inhaltsverzeichnis der CD.</summary>
    public async Task<ChecksumDatabase?> FindChecksumsAsync(Toc toc, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        ChecksumDatabase? found = null;
        await Try(T("CUETools-Datenbank"), async () =>
        {
            var url = $"{s.ChecksumServer.TrimEnd('/')}/lookup2.php?version=3&ctdb=1&fuzzy=1&metadata=none&toc={ChecksumDatabase.TocParameter(toc)}";
            if (await GetAsync(s, url, ct) is { } xml) found = ChecksumDatabase.Parse(xml, toc);
        }, problems, ct);
        return found;
    }

    /// <summary>
    /// Sucht nach Künstler und/oder Album. Es zählen nur Ausgaben mit derselben Titelzahl;
    /// die Titellängen entscheiden, welche davon zur CD passt.
    /// </summary>
    /// <param name="second">Auch Discogs fragen, wenn nichts Sicheres dabei ist.</param>
    public async Task<List<AlbumInfo>> SearchAsync(string artist, string title, Toc toc, ICollection<string> problems, CancellationToken ct = default, bool second = false)
    {
        var s = settings();
        var terms = new List<string>();
        if (artist.Trim() != "") terms.Add($"artist:({Escape(artist)})");
        if (title.Trim() != "") terms.Add($"release:({Escape(title)})");
        if (terms.Count == 0) return [];
        terms.Add($"tracksmedium:{toc.AudioTracks.Count()}");
        var found = (await ReleasesAsync(s, string.Join(" AND ", terms), toc, problems, ct)).Fitting;
        if (!second || IsCertain(found) || !DiscogsReady(s)) return found;
        var search = string.Join('&', new[] { ("artist", artist), ("release_title", title) }.Where(t => t.Item2.Trim() != "").Select(t => $"{t.Item1}={Uri.EscapeDataString(t.Item2.Trim())}"));
        return Better(found, (await DiscogsAsync(s, [search + "&format=CD"], toc, problems, ct)).Fitting);
    }

    /// <summary>Sucht das Album zur Nummer unter dem Strichcode.</summary>
    /// <returns>Ausgaben, die zur Titelzahl der CD passen. Passt keine, steht in Other, welches Album es laut Strichcode ist.</returns>
    public async Task<(List<AlbumInfo> Fitting, (string Artist, string Title)? Other)> FindBarcodeAsync(string barcode, Toc toc, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        // Amerikanische Nummern stehen mal mit, mal ohne die führende Null in der Datenbank.
        var numbers = new[] { barcode, barcode.TrimStart('0'), barcode.TrimStart('0').PadLeft(13, '0') }.Distinct().ToList();
        var (found, other) = await ReleasesAsync(s, $"barcode:({string.Join(" OR ", numbers)})", toc, problems, ct);
        if (IsCertain(found) || !DiscogsReady(s)) return (found, other);
        var (more, known) = await DiscogsAsync(s, numbers.Select(n => "barcode=" + n), toc, problems, ct);
        found = Better(found, more);
        return (found, found.Count > 0 ? null : other ?? known);
    }

    private static List<AlbumInfo> Better(List<AlbumInfo> first, List<AlbumInfo> second) => [.. first.Concat(second).OrderByDescending(a => a.Match)];

    private async Task<(List<AlbumInfo> Fitting, (string Artist, string Title)? Other)> ReleasesAsync(Settings s, string query, Toc toc, ICollection<string> problems, CancellationToken ct)
    {
        var result = new List<AlbumInfo>();
        (string, string)? other = null;
        await Try("MusicBrainz", async () =>
        {
            var server = $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/release";
            var json = await MusicBrainzCallAsync(s, $"{server}?query={Uri.EscapeDataString(query)}&limit=25&fmt=json", ct);
            if (json == null) return;
            using var doc = JsonDocument.Parse(json);
            if (Items(doc.RootElement, "releases").FirstOrDefault() is { ValueKind: JsonValueKind.Object } first) other = (Credit(first), Str(first, "title"));
            var ids = Items(doc.RootElement, "releases")
                .OrderByDescending(r => Str(r, "country").Equals(s.PreferredCountry, StringComparison.OrdinalIgnoreCase))
                .DistinctBy(r => Str(r.TryGetProperty("release-group", out var g) ? g : default, "id") is { Length: > 0 } id ? id : Str(r, "id"))
                .Select(r => Str(r, "id")).Where(id => id != "").Take(6).ToList();
            foreach (var id in ids)
            {
                // Die Suche liefert keine Titel, deshalb wird jede Ausgabe einzeln abgerufen.
                var full = await MusicBrainzCallAsync(s, $"{server}/{id}?inc=artist-credits+recordings+release-groups+genres+discids&fmt=json", ct);
                if (full != null) result.AddRange(ParseMusicBrainz([.. "{\"releases\":["u8, .. full, .. "]}"u8], toc, s.PreferredCountry, 3));
            }
        }, problems, ct);
        return (result.OrderByDescending(a => a.Match).ToList(), result.Count > 0 ? null : other);
    }

    /// <summary>Sucht, an welcher Stelle ein Lied auf dem genannten Album steht. Titel, Album und Länge müssen passen.</summary>
    public async Task<(int Number, int Disc)?> FindTrackAsync(string artist, string title, string album, TimeSpan length, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        if (!s.UseMusicBrainz) return null;
        (int, int)? place = null;
        await Try("MusicBrainz", async () =>
        {
            var query = $"artist:({Escape(artist)}) AND recording:({Escape(title)}) AND release:({Escape(album)})";
            var json = await MusicBrainzCallAsync(s, $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/recording?query={Uri.EscapeDataString(query)}&limit=25&fmt=json", ct);
            if (json != null) place = ParsePlace(json, title, album, length);
        }, problems, ct);
        return place;
    }

    /// <summary>Wie schreiben andere diesen Namen? Nur auf Knopfdruck, übertragen werden Künstler und Name.</summary>
    /// <returns>Je Dienst höchstens eine Schreibweise, die zu den vorhandenen passt.</returns>
    public async Task<List<(string Source, string Name)>> FindSpellingsAsync(SpellingProposal p, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        // Jede vorhandene Schreibweise suchen: Zu „Oh“ findet eine Suche kein „O“.
        var names = p.Names.Select(n => n.Name).Take(4).ToList();
        var result = new List<(string, string)>();
        // Die häufigste passende Schreibweise, bei Gleichstand die am weitesten oben.
        void Take(string source, IEnumerable<string> answers)
        {
            if (answers.Where(n => Fits(p, n)).GroupBy(n => n).OrderByDescending(g => g.Count()).FirstOrDefault() is { } best) result.Add((source, best.Key));
        }
        if (s.UseMusicBrainz)
            await Try("MusicBrainz", async () =>
            {
                var (path, list, field) = p.Kind switch { SpellingKind.Artist => ("artist", "artists", "name"), SpellingKind.Album => ("release-group", "release-groups", "title"), _ => ("recording", "recordings", "title") };
                // Alle Schreibweisen in einer Anfrage: Zu viele hintereinander bremst MusicBrainz aus.
                string Any(string by) => $"({string.Join(" OR ", names.Select(n => $"{by}:({Escape(n)})"))})";
                var query = p.Kind switch
                {
                    SpellingKind.Artist => Any("artist"),
                    SpellingKind.Album => $"artist:({Escape(p.Artist)}) AND {Any("releasegroup")}",
                    _ => $"artist:({Escape(p.Artist)}) AND {Any("recording")}",
                };
                if (await MusicBrainzCallAsync(s, $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/{path}?query={Uri.EscapeDataString(query)}&limit=100&fmt=json", ct) is not { } json) return;
                using var doc = JsonDocument.Parse(json);
                Take("MusicBrainz", Items(doc.RootElement, list).Select(e => Str(e, field)));
            }, problems, ct);
        await Try("Wikidata", async () =>
        {
            var answers = new List<string>();
            foreach (var name in names)
            {
                var search = p.Kind == SpellingKind.Artist ? name : $"{name} {p.Artist}";
                var url = $"{Wikidata}/w/api.php?action=query&generator=search&gsrsearch={Uri.EscapeDataString(search)}&gsrlimit=20&prop=entityterms&wbetterms=label&wbetlanguage=en&format=json";
                if (await GetAsync(s, url, ct, false) is { } json) answers.AddRange(ParseWikidata(json));
            }
            Take("Wikidata", answers);
        }, problems, ct);
        return result;
    }

    /// <summary>Prüft bei MusicBrainz, ob ein Künstler anders geschrieben wird. Die Suche findet auch Tippfehler.</summary>
    /// <returns>Ob es eine Antwort gab, und die andere Schreibweise. Ohne sie stimmt der Name oder ist dort unbekannt.</returns>
    public async Task<(bool Known, string? Name)> CheckArtistAsync(string artist, CancellationToken ct = default)
    {
        var s = settings();
        var words = artist.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Escape).Where(w => w != "").ToList();
        if (!s.UseMusicBrainz || words.Count == 0) return (false, null);
        (bool, string?) result = (false, null);
        await Try("MusicBrainz", async () =>
        {
            // Kurze Wörter mit Ungenauigkeit träfen zu viel.
            var query = string.Join(" AND ", words.Select(w => w.Length < 4 ? w : w + "~"));
            if (await MusicBrainzCallAsync(s, $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/artist?query={Uri.EscapeDataString(query)}&limit=25&fmt=json", ct) is not { } json) return;
            using var doc = JsonDocument.Parse(json);
            result = ParseArtists([.. Items(doc.RootElement, "artists").Select(a => Str(a, "name"))], artist);
        }, [], ct);
        return result;
    }

    public static (bool Known, string? Name) ParseArtists(IReadOnlyList<string> found, string artist)
    {
        static string Plain(string name) => SpellingProposal.Plain(name.Trim());
        if (found.Any(n => Plain(n) == Plain(artist))) return (true, null);
        // Zuerst dieselben Buchstaben, dann ein Tippfehler. Die Liste beginnt mit dem besten Treffer.
        return found.FirstOrDefault(n => Spellings.Key(n) == Spellings.Key(artist)) is { } same ? (true, same) : (found.Count > 0, found.FirstOrDefault(n => Spellings.Near(n, artist)));
    }

    private const string Wikidata = "https://www.wikidata.org";

    internal static List<string> ParseWikidata(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("query", out var query) || !query.TryGetProperty("pages", out var pages) || pages.ValueKind != JsonValueKind.Object) return [];
        return [.. pages.EnumerateObject().Select(p => p.Value).OrderBy(p => p.TryGetProperty("index", out var i) && i.ValueKind == JsonValueKind.Number ? i.GetInt32() : int.MaxValue)
            .SelectMany(p => p.TryGetProperty("entityterms", out var terms) && terms.TryGetProperty("label", out var labels) && labels.ValueKind == JsonValueKind.Array ? labels.EnumerateArray().Select(l => l.GetString() ?? "").ToArray() : [])];
    }

    /// <summary>Gemeint ist derselbe Name, höchstens anders geschrieben.</summary>
    private static bool Fits(SpellingProposal p, string name) => p.Keys.Contains(p.Kind == SpellingKind.Artist ? Spellings.Key(name) : SpellingBook.TitleKey(name));

    internal static (int Number, int Disc)? ParsePlace(byte[] json, string title, string album, TimeSpan length)
    {
        using var doc = JsonDocument.Parse(json);
        var places = new List<(int Number, int Disc)>();
        foreach (var r in Items(doc.RootElement, "recordings").Where(r => ImportAlbum.Key(Str(r, "title")) == ImportAlbum.Key(title)))
            foreach (var release in Items(r, "releases").Where(x => ImportAlbum.Key(Str(x, "title")) == ImportAlbum.Key(album)))
                foreach (var medium in Items(release, "media").Where(m => Str(m, "format") is var f && !f.Contains("Vinyl") && !f.Contains("Cassette") && !f.Contains("DVD")))
                    foreach (var track in Items(medium, "track"))
                    {
                        if (!track.TryGetProperty("length", out var l) || l.ValueKind != JsonValueKind.Number || Math.Abs(l.GetDouble() / 1000 - length.TotalSeconds) > 5) continue;
                        if (medium.TryGetProperty("track-offset", out var offset) && medium.TryGetProperty("position", out var position)) places.Add((offset.GetInt32() + 1, position.GetInt32()));
                    }
        // Ausgaben können sich unterscheiden, die häufigste Stelle gilt.
        return places.Count == 0 ? null : places.GroupBy(p => p).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
    }

    private static string Escape(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.Trim().ToLowerInvariant()) // Kleinschreibung, damit "Not" oder "And" kein Suchbefehl wird
        {
            if ("+-&|!(){}[]^\"~*?:\\/".Contains(c)) sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>Darf ohne Rückfrage gespeichert werden? Nicht, wenn zwei verschiedene Alben gleich gut passen.</summary>
    public static bool IsCertain(IReadOnlyList<AlbumInfo> albums) =>
        albums.Count > 0 && albums[0].Match >= Match.LengthsFit
        && albums.Where(a => a.Match == albums[0].Match).All(a => Same(a.Artist, albums[0].Artist) && Same(a.Title, albums[0].Title));

    public async Task<Cover?> FindCoverAsync(AlbumInfo album, ICollection<string> problems, CancellationToken ct = default)
    {
        var s = settings();
        Cover? cover = null;
        async Task From(string source, string url)
        {
            if (cover == null) await Try(source, async () => cover = await ImageAsync(s, url, source, ct), problems, ct);
        }
        async Task FromArchive(string kind, string id)
        {
            const string source = "Cover Art Archive";
            string Url(string size) => $"https://coverartarchive.org/{kind}/{id}/front{size}";
            if (cover != null) return;
            if (s.CoverSize != 0) await From(source, Url($"-{s.CoverSize}"));
            await From(source, Url(""));
            // Ist das Bild zu groß für manche Player, die nächstkleinere Fassung nehmen.
            foreach (var smaller in new[] { 1200, 500, 250 }.Where(n => s.CoverSize == 0 || n < s.CoverSize))
            {
                if (cover == null || !s.LimitCoverFile || cover.Data.Length <= Settings.MaxCoverBytes) return;
                await Try(source, async () => cover = await ImageAsync(s, Url($"-{smaller}"), source, ct) ?? cover, problems, ct);
            }
        }
        if (album.ReleaseId != null) await FromArchive("release", album.ReleaseId);
        if (album.ReleaseGroupId != null) await FromArchive("release-group", album.ReleaseGroupId);
        return cover;
    }

    /// <summary>Sucht Cover nach Künstler und Album. Gleiche Bilder kommen nur einmal.</summary>
    /// <param name="known">Album mit bekannter Kennung, deren Cover zuerst kommt.</param>
    /// <param name="found">Bekommt jeden Treffer, sobald er da ist.</param>
    public async Task FindCoversAsync(string artist, string title, AlbumInfo? known, Action<CoverHit> found, ICollection<string> problems, CancellationToken ct = default)
    {
        const int limit = 24;
        var s = settings();
        var wanted = new List<(string Kind, string Id, string Text)>();
        var name = known == null ? "" : $"{known.Artist} – {known.Title}{(known.Year != "" ? $", {known.Year}" : "")}";
        if (known?.ReleaseId is { } release) wanted.Add(("release", release, name));
        if (known?.ReleaseGroupId is { } group) wanted.Add(("release-group", group, name));
        // Bei Samplern heißt der Künstler überall anders, dann hilft der Albumtitel allein.
        foreach (var by in new[] { artist, "" }.Distinct())
        {
            var terms = new[] { (Field: "artist", Text: by), (Field: "release", Text: title) }.Where(t => t.Text.Trim() != "").Select(t => $"{t.Field}:({Escape(t.Text)})").ToList();
            if (terms.Count == 0 || by == "" && title.Trim() == "") break;
            List<JsonElement> releases = [];
            var failed = problems.Count;
            await Try("MusicBrainz", async () =>
            {
                var json = await MusicBrainzCallAsync(s, $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/release?query={Uri.EscapeDataString(string.Join(" AND ", terms))}&limit=50&fmt=json", ct);
                if (json == null) return;
                using var doc = JsonDocument.Parse(json);
                releases = [.. Items(doc.RootElement, "releases").Select(r => r.Clone())];
            }, problems, ct);
            // Erst von jedem Album eine Ausgabe, danach die übrigen: Ihre Cover können sich unterscheiden.
            wanted.AddRange(releases.GroupBy(r => Str(r.TryGetProperty("release-group", out var g) ? g : default, "id") is { Length: > 0 } id ? id : Str(r, "id"))
                .SelectMany((g, album) => g.Select((r, n) => (Release: r, Album: album, Edition: n))).OrderBy(x => x.Edition).ThenBy(x => x.Album).Select(x => x.Release).Where(r => Str(r, "id") != "")
                .Select(r => ("release", Str(r, "id"), string.Join(", ", new[] { Credit(r) is { Length: > 0 } credit ? $"{credit} – {Str(r, "title")}" : Str(r, "title"), Left4(Str(r, "date")), Str(r, "country") }.Where(x => x != "")))));
            if (releases.Count > 0 || problems.Count > failed) break;
        }
        var seen = new HashSet<string>();
        foreach (var part in wanted.DistinctBy(w => w.Id).Take(limit).Chunk(4))
        {
            var hits = await Task.WhenAll(part.Select(async w =>
            {
                Cover? small = null;
                await Try("Cover Art Archive", async () => small = await ImageAsync(s, $"https://coverartarchive.org/{w.Kind}/{w.Id}/front-250", "Cover Art Archive", ct), problems, ct);
                return small == null ? null : new CoverHit(w.Kind, w.Id, w.Text, small.Data);
            }));
            foreach (var hit in hits.OfType<CoverHit>())
                if (seen.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(hit.Preview)))) found(hit);
        }
    }

    /// <summary>Lädt das ausgewählte Cover in der eingestellten Größe.</summary>
    public Task<Cover?> LoadCoverAsync(CoverHit hit, ICollection<string> problems, CancellationToken ct = default) =>
        FindCoverAsync(hit.Kind == "release" ? new() { ReleaseId = hit.Id } : new() { ReleaseGroupId = hit.Id }, problems, ct);

    private static bool Same(string a, string b)
    {
        static string Key(string x) => new(x.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return Key(a) == Key(b);
    }

    private static async Task Try(string service, Func<Task> action, ICollection<string> problems, CancellationToken ct)
    {
        try { await action(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException or FormatException
                                      or InvalidOperationException or KeyNotFoundException or IOException)
        {
            var text = e switch
            {
                HttpRequestException { StatusCode: { } code } when Busy(code) => T($"{service} ist gerade überlastet. Bitte versuch es in ein paar Minuten noch einmal."),
                HttpRequestException { StatusCode: { } code } => T($"{service} hat unerwartet geantwortet. Bitte versuch es später noch einmal.") + $" ({(int)code})",
                HttpRequestException or OperationCanceledException or IOException => T($"{service} antwortet nicht. Bitte prüf die Internetverbindung oder versuch es später noch einmal."),
                _ => T($"{service} hat unerwartet geantwortet. Bitte versuch es später noch einmal."),
            };
            if (!problems.Contains(text)) problems.Add(text);
        }
    }

    /// <summary>Der Dienst ist überlastet oder bremst zu viele Anfragen, auch solche anderer Leute.</summary>
    private static bool Busy(HttpStatusCode code) => code is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout;

    /// <summary>Die Antwort eines Dienstes, der gerade nicht liefert, mit der gewünschten Wartezeit.</summary>
    private sealed class ServiceException(HttpStatusCode code, TimeSpan? wait) : HttpRequestException($"HTTP {(int)code}", null, code)
    {
        public TimeSpan? Wait => wait;
    }

    // ---- MusicBrainz ----

    private async Task<List<AlbumInfo>> MusicBrainzAsync(Settings s, Toc toc, CancellationToken ct)
    {
        var url = $"{s.MusicBrainzServer.TrimEnd('/')}/ws/2/discid/{toc.MusicBrainzId}?toc={toc.MusicBrainzToc}" +
                  "&cdstubs=no&inc=artist-credits+recordings+release-groups+genres&fmt=json";
        var json = await MusicBrainzCallAsync(s, url, ct);
        return json == null ? [] : ParseMusicBrainz(json, toc, s.PreferredCountry);
    }

    private async Task<byte[]?> MusicBrainzCallAsync(Settings s, string url, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                // MusicBrainz erlaubt höchstens eine Anfrage pro Sekunde.
                var next = _lastMusicBrainzCall.AddSeconds(attempt == 0 ? 1.1 : 1 << attempt);
                if (_musicBrainzPause > next) next = _musicBrainzPause;
                if (next - DateTime.UtcNow is var wait && wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                _lastMusicBrainzCall = DateTime.UtcNow;
                try { return await GetAsync(s, url, ct); }
                // Überlastung und abgerissene Verbindungen kommen vor und sind meist nach Sekunden vorbei.
                catch (HttpRequestException e) when (e.StatusCode is not { } code || Busy(code))
                {
                    // Die gewünschte Pause gilt für alle Anfragen, auch für die nächste nach einem Abbruch.
                    if (e is ServiceException { Wait: { } pause }) _musicBrainzPause = DateTime.UtcNow + (pause < LongestPause ? pause : LongestPause);
                    if (attempt >= (e.StatusCode is null ? 2 : 4)) throw;
                }
                catch (OperationCanceledException) when (attempt < 2 && !ct.IsCancellationRequested) { }
            }
        }
        finally { Gate.Release(); }
    }

    public static List<AlbumInfo> ParseMusicBrainz(byte[] json, Toc toc, string preferredCountry, int minTracks = 6)
    {
        using var doc = JsonDocument.Parse(json);
        var found = new List<(AlbumInfo Album, int Score, string Date)>();
        if (!doc.RootElement.TryGetProperty("releases", out var releases)) return [];
        foreach (var r in releases.EnumerateArray())
        {
            var media = Items(r, "media").ToList();
            var exact = media.FindIndex(m => Items(m, "discs").Any(d => Str(d, "id") == toc.MusicBrainzId));
            var index = exact >= 0 ? exact : ClosestMedium(media, toc);
            if (index < 0) continue;
            var medium = media[index];
            // Eine Bonus-DVD macht aus dem Album keine Mehrfach-CD. Gezählt werden nur CDs, in ihrer Reihenfolge.
            var cds = media.Where((m, i) => i == index || IsCd(Str(m, "format"))).ToList();
            var number = media.Take(index).Count(m => IsCd(Str(m, "format"))) + 1;
            var match = exact >= 0 ? Match.DiscId : LengthsFit(medium, toc, minTracks) ? Match.LengthsFit : Match.Weak;
            var group = r.TryGetProperty("release-group", out var g) ? g : default;
            var firstDate = Str(group, "first-release-date");
            var date = Str(r, "date");
            var country = Str(r, "country");
            var artist = Credit(r);
            var album = new AlbumInfo
            {
                Artist = artist,
                Title = Str(r, "title"),
                Year = Left4(date != "" ? date : firstDate),
                Genre = Items(r, "genres").Concat(Items(group, "genres"))
                    .OrderByDescending(x => x.TryGetProperty("count", out var c) ? c.GetInt32() : 0).Select(x => Str(x, "name"))
                    .Select(n => n == "" ? n : char.ToUpperInvariant(n[0]) + n[1..]).FirstOrDefault() ?? "",
                OwnArea = Items(group, "secondary-types").Select(t => t.GetString() switch { "Audiobook" or "Audio drama" => Area.Audiobook, "Soundtrack" => Area.Soundtrack, _ => (Area?)null }).FirstOrDefault(t => t != null),
                DiscNumber = number,
                DiscCount = cds.Count,
                ReleaseId = Str(r, "id"),
                ReleaseGroupId = Str(group, "id") is { Length: > 0 } id ? id : null,
                Source = "MusicBrainz",
                Match = match,
                DataTitles = [.. Items(medium, "data-tracks").Select(t => Str(t, "title"))],
            };
            // Bei Klassik nennt MusicBrainz zuerst die Komponisten, dann nach einem Strichpunkt die Ausführenden.
            if ((album.Area == Area.Classical || album is { OwnArea: null, Genre: "" }) && artist.Split(';', 2) is [var composer, _])
            {
                album.Composer = composer.Trim();
                if (album.Area == Area.Music) album.OwnArea = Area.Classical;
            }
            var details = string.Join(", ", new[] { Left4(date), country, Str(r, "disambiguation"),
                cds.Count > 1 ? T($"CD {album.DiscNumber} von {cds.Count}") : "", match switch { Match.DiscId => "", Match.LengthsFit => T("Titellängen passen"), _ => T("Titellängen weichen ab") } }.Where(x => x != ""));
            Areas.Current.Agree(album);
            album.Description = $"{artist} – {album.Title}" + (details != "" ? $" ({details})" : "");
            var tracks = Items(medium, "tracks").ToDictionary(t => t.GetProperty("position").GetInt32());
            foreach (var t in toc.AudioTracks)
            {
                var has = tracks.TryGetValue(t.Number, out var x);
                album.Tracks.Add(new TrackInfo
                {
                    Number = t.Number,
                    Title = has ? Str(x, "title") : T($"Titel {t.Number:00}"),
                    Artist = has && Credit(x) is { Length: > 0 } c ? c : artist,
                    RecordingId = has && x.TryGetProperty("recording", out var rec) ? Str(rec, "id") : null,
                });
            }
            Narrator.Take(album);
            var hasCover = r.TryGetProperty("cover-art-archive", out var caa) && caa.TryGetProperty("front", out var f) && f.ValueKind == JsonValueKind.True;
            var score = (int)match * 100 + (country.Equals(preferredCountry, StringComparison.OrdinalIgnoreCase) ? 10 : 0)
                        + (hasCover ? 5 : 0) + (Str(r, "status") == "Official" ? 20 : 0);
            found.Add((album, score, date == "" ? "9999" : date));
        }
        return found.OrderByDescending(x => x.Score).ThenBy(x => x.Date, StringComparer.Ordinal).Select(x => x.Album).ToList();
    }

    /// <summary>Formatnamen bei MusicBrainz, etwa "CD", "Enhanced CD", "HDCD" oder "Hybrid SACD". Ohne Angabe gilt es als CD.</summary>
    private static bool IsCd(string format) =>
        format == "" || format.StartsWith("DualDisc") || (format.Contains("CD") && !format.Contains("VCD") && !format.StartsWith("CDV"));

    private static int ClosestMedium(List<JsonElement> media, Toc toc)
    {
        var best = -1;
        var bestDifference = double.MaxValue;
        var audio = toc.AudioTracks.ToList();
        for (var i = 0; i < media.Count; i++)
        {
            var lengths = Items(media[i], "tracks").Select(t => t.TryGetProperty("length", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetDouble() : -1).ToList();
            if (lengths.Count != audio.Count) continue;
            var difference = lengths.Select((l, n) => l < 0 ? 0 : Math.Abs(l - toc.LengthOf(audio[n]).TotalMilliseconds)).Sum();
            if (difference < bestDifference) (best, bestDifference) = (i, difference);
        }
        return best;
    }

    /// <summary>Pressungen unterscheiden sich um ein bis zwei Sekunden, andere Alben um deutlich mehr.</summary>
    private static bool LengthsFit(JsonElement medium, Toc toc, int minTracks)
    {
        var audio = toc.AudioTracks.ToList();
        var lengths = Items(medium, "tracks").Select(t => t.TryGetProperty("length", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetDouble() : -1).ToList();
        if (lengths.Count != audio.Count || lengths.Any(l => l <= 0)) return false;
        var differences = lengths.Select((l, i) => Math.Abs(l / 1000 - toc.LengthOf(audio[i]).TotalSeconds)).ToList();
        // Bei wenigen Titeln passen auch fremde CDs zufällig. Hat jemand nach dem Namen gesucht, genügen weniger.
        return audio.Count >= minTracks && differences.Average() <= 2 && differences.Max() <= 6;
    }

    private static string Credit(JsonElement e) =>
        string.Concat(Items(e, "artist-credit").Select(c => Str(c, "name") + Str(c, "joinphrase")));

    private static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : [];

    private static string Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    private static string Left4(string date) => date.Length >= 4 ? date[..4] : date;

    // ---- GnuDB (CDDB-Protokoll) ----

    private async Task<List<AlbumInfo>> GnuDbAsync(Settings s, Toc toc, CancellationToken ct)
    {
        var query = await CddbAsync(s, $"cddb query {toc.FreedbId} {toc.Tracks.Count} {string.Join(' ', toc.Tracks.Select(t => t.Offset))} {toc.TotalSeconds}", ct);
        var hits = query[0].StartsWith("200") ? [query[0][4..]]
            : query[0].StartsWith("210") || query[0].StartsWith("211") ? query.Skip(1).ToList()
            : query[0].StartsWith("202") ? new List<string>()
            : throw new FormatException(query[0]);
        var result = new List<AlbumInfo>();
        foreach (var hit in hits.Take(5))
        {
            var parts = hit.Split(' ', 3);
            if (parts.Length < 3) continue;
            var entry = await CddbAsync(s, $"cddb read {parts[0]} {parts[1]}", ct);
            if (entry[0].StartsWith("210")) 
            {
                var album = ParseCddb(entry.Skip(1), toc);
                // Auch bei "exakten" Treffern liefert der Dienst ähnliche CDs mit. Entscheidend ist die Kennung im Eintrag.
                var ids = entry.Where(l => l.StartsWith("DISCID=")).SelectMany(l => l[7..].Split(',')).Append(parts[1]);
                // Die Kennung besteht fast nur aus der Länge. Bei wenigen Titeln haben ganz verschiedene CDs dieselbe.
                album.Match = toc.AudioTracks.Count() < 4 ? Match.None : ids.Contains(toc.FreedbId, StringComparer.OrdinalIgnoreCase) ? Match.LengthsFit : Match.Weak;
                result.Add(album);
            }
        }
        return result;
    }

    private async Task<List<string>> CddbAsync(Settings s, string command, CancellationToken ct)
    {
        var mail = s.ContactEmail.Split('@', 2);
        var hello = $"{mail[0].Trim()} {mail[1].Trim()} PhonoCrate {Version}";
        var url = $"{s.GnuDbServer.TrimEnd('/')}/~cddb/cddb.cgi?cmd={WebUtility.UrlEncode(command)}&hello={WebUtility.UrlEncode(hello)}&proto=6";
        var text = Encoding.UTF8.GetString(await GetAsync(s, url, ct) ?? throw new IOException(T("Adresse nicht gefunden")));
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).TakeWhile(l => l != ".").Where(l => l != "").ToList();
        return lines.Count > 0 ? lines : throw new FormatException(T("leere Antwort"));
    }

    [GeneratedRegex(@"[\s\-:,]*[\(\[]?\s*\b(?:CD|Disc|Disk)\s*([1-9]\d?)(?:\s*(?:/|of|von)\s*([1-9]\d?))?\s*[\)\]]?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex DiscSuffix();

    /// <summary>Trennt Zusätze wie „(CD 2)“ vom Albumtitel. Nummer 0 heißt: kein Zusatz.</summary>
    public static (string Title, int Number, int Count) SplitDisc(string title) =>
        DiscSuffix().Match(title) is { Success: true, Index: > 0 } m
            ? (title[..m.Index].Trim(), int.Parse(m.Groups[1].Value), m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0) : (title, 0, 0);

    public static AlbumInfo ParseCddb(IEnumerable<string> lines, Toc toc)
    {
        var fields = new Dictionary<string, string>();
        foreach (var l in lines.Where(l => !l.StartsWith('#') && l.Contains('=')))
        {
            // Lange Werte sind auf mehrere Zeilen mit demselben Schlüssel verteilt.
            var kv = l.Split('=', 2);
            fields[kv[0]] = fields.GetValueOrDefault(kv[0], "") + kv[1];
        }
        static (string Artist, string Title) SplitName(string text, string artist)
        {
            var p = text.Split(" / ", 2);
            return p.Length == 2 ? (p[0].Trim(), p[1].Trim()) : (artist, text.Trim());
        }
        var (albumArtist, title) = SplitName(fields.GetValueOrDefault("DTITLE", ""), T("Unbekannter Künstler"));
        // Die CD-Nummer steht dort nur im Albumtitel, etwa "Hoch wie nie (Disc 1)" oder "Hoch wie nie - CD 1".
        var (number, count) = (1, 1);
        if (DiscSuffix().Match(title) is { Success: true, Index: > 0 } suffix)
        {
            number = int.Parse(suffix.Groups[1].Value);
            count = Math.Max(Math.Max(2, number), suffix.Groups[2].Success ? int.Parse(suffix.Groups[2].Value) : 0);
            title = title[..suffix.Index];
        }
        var album = new AlbumInfo
        {
            DiscNumber = number, DiscCount = count,
            Artist = albumArtist, Title = title, Year = fields.GetValueOrDefault("DYEAR", ""), Genre = fields.GetValueOrDefault("DGENRE", ""),
            Source = "GnuDB", Description = $"{albumArtist} – {title} ({(count > 1 ? $"CD {number}, " : "")}GnuDB)",
            Tracks = toc.Tracks.Select((t, i) => (t, i)).Where(x => x.t.IsAudio).Select(x =>
            {
                var (a, n) = SplitName(fields.GetValueOrDefault($"TTITLE{x.i}", ""), albumArtist);
                return new TrackInfo { Number = x.t.Number, Artist = a, Title = n != "" ? n : T($"Titel {x.t.Number:00}") };
            }).ToList(),
        };
        Areas.Current.Agree(album);
        Narrator.Take(album);
        return album;
    }

    // ---- Abrufe ----

    private async Task<Cover?> ImageAsync(Settings s, string url, string source, CancellationToken ct)
    {
        byte[]? data;
        try { data = await GetAsync(s, url, ct); }
        catch (ServiceException e) when (Busy(e.StatusCode!.Value))
        {
            // Einmal nachfragen genügt, ein Cover lässt sich später noch holen.
            var wait = e.Wait is { } w && w > TimeSpan.Zero ? w : TimeSpan.FromSeconds(2);
            await Task.Delay(wait < LongestPause ? wait : LongestPause, ct);
            data = await GetAsync(s, url, ct);
        }
        return data == null ? null : ToCover(data, source);
    }

    /// <summary>Erkennt das Bildformat am Inhalt. Alles andere (etwa eine Fehlerseite) wird verworfen.</summary>
    public static Cover? ToCover(byte[] d, string source) =>
        d.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? new(d, "image/jpeg", ".jpg", source)
        : d.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]) ? new(d, "image/png", ".png", source)
        : d.AsSpan().StartsWith("GIF8"u8) ? new(d, "image/gif", ".gif", source)
        : null;

    private async Task<byte[]?> GetAsync(Settings s, string url, CancellationToken ct, bool mail = true, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (key != null) request.Headers.TryAddWithoutValidation("Authorization", key);
        var contact = mail && s.ContactEmail.Contains('@') ? $" ( {s.ContactEmail.Trim()} )" : $" ( {AppUpdate.ProjectUrl} )";
        request.Headers.TryAddWithoutValidation("User-Agent", $"PhonoCrate/{Version}{contact}");
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode)
        {
            var after = response.Headers.RetryAfter;
            throw new ServiceException(response.StatusCode, after?.Delta ?? after?.Date - DateTimeOffset.UtcNow);
        }
        return await response.Content.ReadAsByteArrayAsync(ct);
    }
}
