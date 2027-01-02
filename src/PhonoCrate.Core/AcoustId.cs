using System.Net;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Ein Album, auf dem eine erkannte Aufnahme zu finden ist.</summary>
public sealed record SoundAlbum(string Id, string Title, string Artist, bool Plain);

/// <summary>Eine Aufnahme, die so klingt wie die Datei.</summary>
/// <param name="Score">0 bis 1, wie gut der Klang passt.</param>
/// <param name="Sources">So oft wurde die Aufnahme mit diesem Klang gemeldet.</param>
public sealed record SoundMatch(string RecordingId, string Title, string Artist, double Score, int Sources, IReadOnlyList<SoundAlbum> Albums)
{
    /// <summary>Darunter kann es auch ein anderes Stück sein.</summary>
    public bool Sure => Score >= 0.85;
}

/// <summary>AcoustID erkennt Stücke an ihrem Klangabdruck. Seit 2027 braucht dafür jeder Nutzer einen eigenen kostenlosen Schlüssel.</summary>
public sealed partial class OnlineData
{
    public static readonly string SoundKeyPage = "https://acoustid.org/api-key";
    /// <summary>Kennung des Programms bei AcoustID. Sie ist nicht geheim. Ohne sie ist die Klangerkennung ausgeblendet.</summary>
    public static string SoundAppKey { get; set; } = "axa9hv1n5w";
    public static bool KnowsSound => SoundAppKey != "";

    private const string SoundServer = "https://api.acoustid.org/v2/lookup";
    private static readonly SemaphoreSlim SoundGate = new(1, 1);
    private static DateTime _lastSoundCall = DateTime.MinValue;
    /// <summary>Erste Pause, wenn der Dienst bremst. Danach wird sie jedes Mal doppelt so lang.</summary>
    public static TimeSpan SoundPause { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Der persönliche Schlüssel fehlt oder wird nicht angenommen.</summary>
    public sealed class SoundKeyException : Exception;

    /// <param name="seconds">Länge des ganzen Stücks.</param>
    public async Task<List<SoundMatch>> FindBySoundAsync(string print, double seconds, ICollection<string> problems, CancellationToken ct)
    {
        List<SoundMatch> found = [];
        if (print == "") return found;
        await Try("AcoustID", async () =>
        {
            await SoundGate.WaitAsync(ct);
            try
            {
                for (var attempt = 0; ; attempt++)
                {
                    // Erlaubt sind drei Anfragen in der Sekunde.
                    if (_lastSoundCall.AddMilliseconds(400) - DateTime.UtcNow is var wait && wait > TimeSpan.Zero) await Task.Delay(wait, ct);
                    _lastSoundCall = DateTime.UtcNow;
                    // Die Schlüssel stehen in Kopfzeilen, Adressen landen leichter in Protokollen.
                    using var request = new HttpRequestMessage(HttpMethod.Post, SoundServer)
                    {
                        Content = new FormUrlEncodedContent([new("format", "json"), new("duration", ((int)Math.Round(seconds)).ToString()), new("fingerprint", print), new("meta", "recordings releasegroups sources")]),
                    };
                    request.Headers.TryAddWithoutValidation("Acoustid-App-Key", SoundAppKey);
                    request.Headers.TryAddWithoutValidation("Acoustid-User-Key", settings().SoundToken);
                    request.Headers.TryAddWithoutValidation("User-Agent", $"PhonoCrate/{Version} ( {AppUpdate.ProjectUrl} )");
                    using var response = await http.SendAsync(request, ct);
                    if (Busy(response.StatusCode) && attempt < 3) { await Task.Delay(SoundPause * (1 << attempt), ct); continue; }
                    var json = await response.Content.ReadAsByteArrayAsync(ct);
                    if (!response.IsSuccessStatusCode && SoundError(json) is 6 or 21) throw new SoundKeyException();
                    response.EnsureSuccessStatusCode();
                    found = ParseSound(json);
                    return;
                }
            }
            finally { SoundGate.Release(); }
        }, problems, ct);
        return found;
    }

    private static int SoundError(byte[] json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.TryGetProperty("error", out var e) && e.TryGetProperty("code", out var c) && c.TryGetInt32(out var n) ? n : 0;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return 0; }
    }

    public static List<SoundMatch> ParseSound(byte[] json)
    {
        using var doc = JsonDocument.Parse(json);
        return
        [
            .. Items(doc.RootElement, "results").SelectMany(r => Items(r, "recordings").Select(a => new SoundMatch(Str(a, "id"), Str(a, "title"), Names(a), Share(r),
                    int.TryParse(Number(a, "sources"), out var n) ? n : 1,
                    [.. Items(a, "releasegroups").Select(g => new SoundAlbum(Str(g, "id"), Str(g, "title"), Names(g), Str(g, "type") == "Album" && !Items(g, "secondarytypes").Any()))])))
                .Where(m => m.Title != "" && m.Artist != "").OrderByDescending(m => m.Score).ThenByDescending(m => m.Sources),
        ];

        static double Share(JsonElement r) => r.TryGetProperty("score", out var s) && s.TryGetDouble(out var d) ? d : 0;
        static string Names(JsonElement e) => string.Concat(Items(e, "artists").Select(a => Str(a, "name") + (a.TryGetProperty("joinphrase", out var j) ? j.GetString() : ""))).Trim();
    }

    /// <summary>
    /// Wählt zu jedem Stück die wahrscheinlichste Aufnahme. Dieselbe Aufnahme steht meist auf mehreren Alben, deshalb zählt das Album, auf dem die meisten Stücke zusammen stehen.
    /// </summary>
    /// <param name="matches">Je Stück die Treffer, leer wenn nichts gefunden wurde.</param>
    /// <returns>Je Stück eine Aufnahme oder null, und das Album, falls mindestens die Hälfte und wenigstens zwei Stücke darauf stehen.</returns>
    public static (List<SoundMatch?> Best, SoundAlbum? Album) ChooseSound(IReadOnlyList<List<SoundMatch>> matches)
    {
        var album = matches.SelectMany((m, i) => m.Where(x => x.Sure).SelectMany(x => x.Albums).DistinctBy(a => a.Id).Select(a => (Album: a, Track: i)))
            .GroupBy(x => x.Album.Id).OrderByDescending(g => g.Count()).ThenByDescending(g => g.First().Album.Plain).FirstOrDefault(g => g.Count() >= Math.Max(2, (matches.Count + 1) / 2))?.First().Album;
        return ([.. matches.Select(m => m.FirstOrDefault(x => x.Sure && album != null && x.Albums.Any(a => a.Id == album.Id)) ?? m.FirstOrDefault())], album);
    }
}
