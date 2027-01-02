using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>
/// Discogs als zweite Quelle für Albumdaten, wenn MusicBrainz nichts Sicheres findet. Verlangt den persönlichen Zugangsschlüssel des Nutzers.
/// Benutzt werden nur die frei lizenzierten Albumdaten (CC0), keine Bilder.
/// </summary>
public sealed partial class OnlineData
{
    /// <summary>Diesen Wortlaut verlangen die Nutzungsbedingungen von Discogs, deshalb bleibt er in jeder Sprache englisch.</summary>
    public static readonly string DiscogsNotice = "This application uses Discogs' API but is not affiliated with, sponsored or endorsed by Discogs.", DiscogsCredit = "Data provided by Discogs.";
    public static readonly string DiscogsTokenPage = "https://www.discogs.com/settings/developers";

    private const string DiscogsServer = "https://api.discogs.com";
    private static readonly SemaphoreSlim DiscogsGate = new(1, 1);
    private static DateTime _lastDiscogsCall = DateTime.MinValue;

    public static bool DiscogsReady(Settings s) => s.UseDiscogs && s.DiscogsToken != "";

    /// <param name="searches">Suchbegriffe, von denen der erste mit Treffern zählt.</param>
    private async Task<(List<AlbumInfo> Fitting, (string Artist, string Title)? Other)> DiscogsAsync(Settings s, IEnumerable<string> searches, Toc toc, ICollection<string> problems, CancellationToken ct)
    {
        var result = new List<AlbumInfo>();
        (string, string)? other = null;
        try
        {
            await Try("Discogs", async () =>
            {
                List<(string Id, string Album)> hits = [];
                foreach (var search in searches)
                {
                    if (await DiscogsCallAsync(s, $"/database/search?type=release&per_page=50&{search}", ct) is not { } json) continue;
                    using var doc = JsonDocument.Parse(json);
                    var found = Items(doc.RootElement, "results").ToList();
                    if (found.Count == 0) continue;
                    if (Str(found[0], "title").Split(" - ", 2) is [var artist, var title]) other = (PlainName(artist), title.Trim());
                    hits = [.. found.Where(r => Items(r, "format").ToList() is var f && (f.Count == 0 || f.Any(x => x.ValueKind == JsonValueKind.String && IsCd(x.GetString()!))))
                        .Select(r => (Id: Number(r, "id"), Master: Number(r, "master_id"))).Where(r => r.Id != "").Select(r => (r.Id, r.Master is "" or "0" ? "r" + r.Id : r.Master))];
                    break;
                }
                // Erst von jedem Album eine Ausgabe, danach weitere: Die Titelzahl kann sich unterscheiden.
                foreach (var id in hits.GroupBy(h => h.Album).SelectMany((g, album) => g.Select((h, edition) => (h.Id, Album: album, Edition: edition))).OrderBy(h => h.Edition).ThenBy(h => h.Album).Select(h => h.Id).Take(6))
                {
                    if (await DiscogsCallAsync(s, $"/releases/{id}", ct) is { } json && ParseDiscogs(json, toc) is { } album) result.Add(album);
                    if (result.Count > 0 && result[^1].Match >= Match.LengthsFit) break;
                }
            }, problems, ct);
        }
        catch (DiscogsKeyException) { problems.Add(T("Discogs nimmt deinen Schlüssel nicht an. Bitte prüf ihn in den Einstellungen unter „Titeldaten“.")); }
        return (result, result.Count > 0 ? null : other);
    }

    private sealed class DiscogsKeyException : Exception;

    private async Task<byte[]?> DiscogsCallAsync(Settings s, string path, CancellationToken ct)
    {
        await DiscogsGate.WaitAsync(ct);
        try
        {
            for (var attempt = 0; ; attempt++)
            {
                // Discogs erlaubt 60 Anfragen in der Minute.
                if (_lastDiscogsCall.AddSeconds(1.1) - DateTime.UtcNow is var wait && wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                _lastDiscogsCall = DateTime.UtcNow;
                try { return await GetAsync(s, DiscogsServer + path, ct, false, $"Discogs token={s.DiscogsToken}"); }
                catch (ServiceException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) { throw new DiscogsKeyException(); }
                catch (ServiceException e) when (attempt == 0 && Busy(e.StatusCode!.Value)) { await Task.Delay(e.Wait is { } w && w > TimeSpan.Zero ? w < LongestPause ? w : LongestPause : TimeSpan.FromSeconds(5), ct); }
            }
        }
        finally { DiscogsGate.Release(); }
    }

    private sealed class DiscogsTrack
    {
        public List<string> Titles { get; } = [];
        public string Artist { get; set; } = "";
        public double Seconds { get; set; }
        public bool Timed { get; set; } = true;
    }

    /// <returns>Die CD dieser Ausgabe, die am besten passt, oder null, wenn keine die richtige Titelzahl hat.</returns>
    public static AlbumInfo? ParseDiscogs(byte[] json, Toc toc)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        var cds = Items(r, "formats").Where(f => IsCd(Str(f, "name"))).Sum(f => int.TryParse(Str(f, "qty"), out var n) ? n : 1);
        if (cds == 0 && Items(r, "formats").Any()) return null;
        var albumArtist = DiscogsArtist(r);
        if (ImportAlbum.Key(albumArtist) == "various") albumArtist = Sampler.Default;

        // Tracks nach CD und Nummer. Unterteilte Titel (3a, 3b) sind auf der CD ein einziger.
        var discs = new SortedDictionary<int, SortedDictionary<int, DiscogsTrack>>();
        var running = 0;
        void Add(JsonElement t, string prefix)
        {
            var position = Str(t, "position").Trim();
            int disc = 1, number;
            if (position == "") number = running + 1;
            else if (Position().Match(position) is { Success: true } p)
            {
                number = int.Parse(p.Groups["track"].Value);
                // „3.1“ heißt bei einer einzelnen CD: erster Teil von Titel 3.
                if (p.Groups["disc"].Success && (cds > 1 || p.Groups["split"].Value != ".")) disc = int.Parse(p.Groups["disc"].Value);
                else if (p.Groups["disc"].Success) number = int.Parse(p.Groups["disc"].Value);
            }
            else return;
            if (disc is < 1 or > 99 || number is < 1 or > 99) return;
            running = number;
            if (!discs.TryGetValue(disc, out var tracks)) discs[disc] = tracks = [];
            if (!tracks.TryGetValue(number, out var track)) tracks[number] = track = new() { Artist = DiscogsArtist(t) };
            track.Titles.Add(prefix + Str(t, "title"));
            if (Length(Str(t, "duration")) is { } seconds) track.Seconds += seconds; else track.Timed = false;
        }
        foreach (var t in Items(r, "tracklist"))
        {
            var kind = Str(t, "type_");
            if (kind == "heading") continue;
            var parts = Items(t, "sub_tracks").ToList();
            // Ein Werk aus mehreren Titeln, etwa eine Sinfonie mit ihren Sätzen.
            if (parts.Count > 0 && Str(t, "position") == "") foreach (var part in parts) Add(part, Str(t, "title") is { Length: > 0 } work ? work + ": " : "");
            else Add(t, "");
        }

        var audio = toc.AudioTracks.ToList();
        var fitting = discs.Where(d => d.Value.Count == audio.Count).Select(d => (Number: d.Key, Tracks: d.Value.Values.ToList()))
            .Select(d => (d.Number, d.Tracks, Off: d.Tracks.Select((t, i) => t.Timed ? Math.Abs(t.Seconds - toc.LengthOf(audio[i]).TotalSeconds) : 0).ToList())).OrderBy(d => d.Off.Sum()).ToList();
        if (fitting.Count == 0) return null;
        var (disc, list, off) = fitting[0];
        // Wie bei der Namenssuche in MusicBrainz genügen hier drei Titel.
        var match = audio.Count >= 3 && list.All(t => t.Timed) && off.Average() <= 2 && off.Max() <= 6 ? Match.LengthsFit : Match.Weak;
        var genres = Items(r, "genres").Concat(Items(r, "styles")).Where(g => g.ValueKind == JsonValueKind.String).Select(g => g.GetString()!).ToList();
        var composer = string.Join(", ", Items(r, "extraartists").Where(a => Str(a, "role").Split(',').Any(x => x.Trim() is "Composed By" or "Composer") && Str(a, "tracks") == "").Select(a => PlainName(Str(a, "name"))).Distinct());
        var album = new AlbumInfo
        {
            Artist = albumArtist, Title = Str(r, "title"), Year = Number(r, "year") is { Length: 4 } year ? year : "", Genre = genres.FirstOrDefault() ?? "",
            OwnArea = genres.Any(g => g is "Soundtrack" or "Score") ? Area.Soundtrack : genres.Contains("Audiobook") ? Area.Audiobook : null,
            DiscNumber = disc, DiscCount = Math.Max(cds, discs.Keys.Max()),
            Source = "Discogs", Match = match, Page = Str(r, "uri") is var uri && uri.StartsWith("https://www.discogs.com/") ? uri : $"https://www.discogs.com/release/{Number(r, "id")}",
        };
        if (album.Area == Area.Classical && composer != "") album.Composer = composer;
        Areas.Current.Agree(album);
        if (album.IsAudiobook && string.Join(", ", Items(r, "extraartists").Where(a => Str(a, "role").Split(',').Any(x => x.Split('[')[0].Trim() is "Read By" or "Narrator")).Select(a => PlainName(Str(a, "name"))).Distinct()) is { Length: > 0 } reader)
            album.Narrator = reader;
        var details = string.Join(", ", new[] { album.Year, Str(r, "country"), album.DiscCount > 1 ? T($"CD {album.DiscNumber} von {album.DiscCount}") : "", match == Match.LengthsFit ? T("Titellängen passen") : T("Titellängen weichen ab"), "Discogs" }.Where(x => x != ""));
        album.Description = $"{album.Artist} – {album.Title} ({details})";
        for (var i = 0; i < audio.Count; i++)
            album.Tracks.Add(new() { Number = audio[i].Number, Title = string.Join(" / ", list[i].Titles.Distinct()), Artist = list[i].Artist != "" ? list[i].Artist : album.Artist });
        Narrator.Take(album);
        return album;
    }

    /// <summary>Gleichnamige Künstler bekommen bei Discogs eine Zahl: „Nirvana (2)“.</summary>
    private static string PlainName(string name) => NameNumber().Replace(name.Trim(), "");

    private static string DiscogsArtist(JsonElement e)
    {
        var text = "";
        var artists = Items(e, "artists").ToList();
        for (var i = 0; i < artists.Count; i++)
        {
            text += PlainName(Str(artists[i], "name"));
            if (i < artists.Count - 1) text += Str(artists[i], "join").Trim() is var join && join is "" or "," ? ", " : $" {join} ";
        }
        return text;
    }

    private static double? Length(string text)
    {
        var parts = text.Split(':');
        if (parts.Length is not (2 or 3) || !parts.All(p => int.TryParse(p, out var n) && n >= 0)) return null;
        var seconds = parts.Aggregate(0, (sum, p) => sum * 60 + int.Parse(p));
        return seconds > 0 ? seconds : null;
    }

    private static string Number(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetRawText() : "";

    [GeneratedRegex(@"^(?:CD\s*-?\s*)?(?:(?<disc>\d{1,2})\s*(?<split>[-.:])\s*)?(?<track>\d{1,3})\s*[a-z]?$", RegexOptions.IgnoreCase)]
    private static partial Regex Position();

    [GeneratedRegex(@"\s*\(\d+\)$|\*$")]
    private static partial Regex NameNumber();
}
