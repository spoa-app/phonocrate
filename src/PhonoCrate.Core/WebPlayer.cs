using System.Collections.Concurrent;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Ein Gerät, das die Sammlung im Browser hören darf.</summary>
public sealed class WebDevice
{
    public string Name { get; set; } = "";
    /// <summary>Prüfsumme des Schlüssels. Der Schlüssel selbst liegt nur auf dem Gerät.</summary>
    public string Key { get; set; } = "";
    public DateTime Since { get; set; } = DateTime.Now;
}

/// <summary>Was die Seite von der Sammlung braucht. Alles wird nur gelesen.</summary>
/// <param name="Items">Die Alben, oder null, solange noch gesucht wird.</param>
/// <param name="Picture">Ein Cover als JPG in dieser Breite, oder null.</param>
/// <param name="Convert">Macht aus einer Datei ein MP3 im Ordner für vorübergehende Dateien.</param>
/// <param name="Allowed">Die verbundenen Geräte.</param>
/// <param name="Joined">Ein Gerät ist dazugekommen.</param>
/// <param name="Active">Es wird gerade gehört, der PC soll nicht einschlafen.</param>
public sealed record WebSource(Func<Task<IReadOnlyList<CollectionItem>?>> Items, Func<CollectionItem, int, byte[]?> Picture, Func<CollectionItem, int, string, CancellationToken, string> Convert,
    Func<IReadOnlyList<WebDevice>> Allowed, Action<WebDevice> Joined, Action Active);

/// <summary>
/// Die Sammlung als Webseite für Handy, Tablet und iPod im eigenen Netz. Hinein kommt nur ein Gerät, das den QR-Code gelesen hat,
/// solange er angezeigt wird. Die Seite kann nichts ändern.
/// </summary>
public sealed class WebPlayer : LanServer
{
    private const string Cookie = "phonocrate", Letters = "abcdefghjkmnpqrstuvwxyz23456789";
    private const int Kept = 20;
    private static readonly Dictionary<string, string> Types = new() { [".flac"] = "audio/flac", [".mp3"] = "audio/mpeg", [".m4a"] = "audio/mp4", [".m4b"] = "audio/mp4", [".ogg"] = "audio/ogg" };
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.Default };

    private readonly WebSource _source;
    private readonly SemaphoreSlim _pictures = new(2), _converter = new(1);
    private readonly ConcurrentDictionary<(string Id, int Width), byte[]> _small = new();
    private readonly Dictionary<string, (Task<string> File, long Used)> _converted = [];
    private Dictionary<string, CollectionItem> _items = [];
    private string? _invitation;

    public WebPlayer(IPAddress own, int port, WebSource source) : base(own, port, 32)
    {
        _source = source;
        Begin();
    }

    /// <summary>Mit dieser Adresse kommt ein neues Gerät dazu, einmal und nur, solange sie angezeigt wird.</summary>
    public string Invite()
    {
        var invitation = _invitation ??= RandomNumberGenerator.GetString(Letters, 16);
        return $"{Root}/neu/{invitation}";
    }

    public void StopInviting() => _invitation = null;

    /// <summary>Die Einladung ist verbraucht.</summary>
    public event Action? Used;

    private static bool Same(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
    private static string Hash(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

    private bool Knows(Request r)
    {
        var key = r.Head("Cookie").Split(';', StringSplitOptions.TrimEntries).FirstOrDefault(c => c.StartsWith(Cookie + "=", StringComparison.Ordinal))?[(Cookie.Length + 1)..];
        if (string.IsNullOrEmpty(key)) return false;
        var hash = Hash(key);
        return _source.Allowed().Any(d => Same(d.Key, hash));
    }

    protected override async Task AnswerAsync(Request r, NetworkStream stream, CancellationTokenSource patience)
    {
        var ct = patience.Token;
        if (r.Path.StartsWith("/neu/", StringComparison.Ordinal)) { await JoinAsync(r, stream, ct); return; }
        if (r.Method is not ("GET" or "HEAD")) { await SendAsync(stream, "405 Method Not Allowed", "text/plain", "", ct); return; }
        if (!Knows(r)) { await SendAsync(stream, "403 Forbidden", "text/html", Plain(T("Dieses Gerät ist nicht verbunden. Scanne in PhonoCrate unter „Im Browser hören“ den QR-Code."), false), ct); return; }
        switch (r.Path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            case []: await SendAsync(stream, "200 OK", "text/html", Page(), ct); break;
            case ["liste"]:
                using (var packed = new MemoryStream())
                {
                    await using (var zip = new GZipStream(packed, CompressionLevel.Fastest, true)) await JsonSerializer.SerializeAsync(zip, await ListAsync(), Json, ct);
                    await SendAsync(stream, "200 OK", "application/json; charset=utf-8", packed.ToArray(), ct, "Content-Encoding: gzip\r\n");
                }
                break;
            case ["bild", var id]: await PictureAsync(id, r.Query("g") == "1" ? 800 : 260, stream, ct); break;
            case ["lied", var id, var number] when int.TryParse(number, out var n): await SongAsync(r, id, n, stream, patience); break;
            default: await SendAsync(stream, "404 Not Found", "text/plain", "", ct); break;
        }
    }

    /// <summary>Erst ein Klick oder das Skript der Seite verbraucht die Einladung. Manche Kamera-Apps rufen die Adresse für eine Vorschau schon vorher ab.</summary>
    private async Task JoinAsync(Request r, NetworkStream stream, CancellationToken ct)
    {
        var (given, wanted) = (r.Path["/neu/".Length..], _invitation);
        var known = Knows(r);
        if (!known && (wanted == null || !Same(given, wanted))) { await SendAsync(stream, "403 Forbidden", "text/html", Plain(T("Dieses Gerät ist nicht verbunden. Scanne in PhonoCrate unter „Im Browser hören“ den QR-Code."), false), ct); return; }
        if (r.Method != "POST" && !known) { await SendAsync(stream, "200 OK", "text/html", Plain("", true), ct); return; }
        var cookie = "";
        if (!known)
        {
            // Zwei gleichzeitige Versuche ergeben nur ein Gerät.
            if (Interlocked.CompareExchange(ref _invitation, null, wanted) != wanted) { await SendAsync(stream, "403 Forbidden", "text/plain", "", ct); return; }
            var key = RandomNumberGenerator.GetString(Letters, 32);
            _source.Joined(new() { Name = NameOf(r.Head("User-Agent")), Key = Hash(key) });
            cookie = $"Set-Cookie: {Cookie}={key}; Path=/; Max-Age=34560000; HttpOnly; SameSite=Lax\r\n";
            Used?.Invoke();
        }
        await SendAsync(stream, "303 See Other", "text/plain", "", ct, $"Location: /\r\n{cookie}");
    }

    /// <summary>Nur was sicher zu erkennen ist. Den Namen, den jemand dem Gerät gab, verrät der Browser nicht.</summary>
    public static string NameOf(string agent) => new[] { ("iPod", "iPod"), ("iPhone", "iPhone"), ("iPad", "iPad"), ("Android", "Android"), ("Windows", "Windows"), ("Macintosh", "Mac"), ("Linux", "Linux") }.FirstOrDefault(n => agent.Contains(n.Item1, StringComparison.Ordinal)).Item2 ?? "Browser";

    private static string IdOf(CollectionItem item) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(item.RecordPath)), 0, 8);

    private async Task<IReadOnlyList<CollectionItem>?> RefreshAsync()
    {
        var items = await _source.Items();
        if (items != null) _items = items.DistinctBy(i => i.RecordPath).ToDictionary(IdOf);
        return items;
    }

    private async Task<CollectionItem?> FindAsync(string id, bool again = false)
    {
        if (again || !_items.ContainsKey(id)) await RefreshAsync();
        return _items.GetValueOrDefault(id);
    }

    private async Task<object> ListAsync()
    {
        if (await RefreshAsync() is not { } items) return new { fertig = false };
        // Die Seite zeigt Alben wie die Sammlung: mehrere CDs zusammen, geordnet nach Interpret und Jahr.
        var ordered = items.OrderBy(i => i.Album.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.Year).ThenBy(i => i.Album.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.DiscNumber);
        return new
        {
            fertig = true,
            bereiche = items.Select(i => Areas.NameOf(i.Album.Area)).Distinct().Order(StringComparer.CurrentCultureIgnoreCase),
            alben = AlbumSets.Discs(ordered).Select(discs => new
            {
                id = IdOf(discs[0]), bild = IdOf(discs.FirstOrDefault(d => d.HasCover == true) ?? discs[0]), mitBild = discs.Any(d => d.HasCover != false),
                wer = discs[0].Album.Artist, name = discs[0].Album.Title, jahr = discs[0].Album.Year, genre = discs[0].Album.Genre, bereich = Areas.NameOf(discs[0].Album.Area),
                lieder = discs.SelectMany(d => d.Record.Tracks.Where(t => t.IsAudio && t.Files.Count > 0).Select(t => (Info: d.Album.Tracks.FirstOrDefault(x => x.Number == t.Number), t.Number))
                    .OrderBy(t => t.Info?.ShownNumber ?? t.Number).Select(t => new
                    {
                        cd = IdOf(d), nr = t.Number, zeigt = (discs.Count > 1 ? $"{d.Album.DiscNumber}." : "") + (t.Info?.ShownNumber ?? t.Number),
                        name = t.Info?.Title is { Length: > 0 } title ? title : T($"Titel {t.Number:00}"), wer = t.Info?.Artist is { Length: > 0 } by && by != d.Album.Artist ? by : "", dauer = (int)Math.Round(Mp3Maker.Seconds(d, t.Number)),
                    })),
            }),
        };
    }

    private async Task PictureAsync(string id, int width, NetworkStream stream, CancellationToken ct)
    {
        if (!_small.TryGetValue((id, width), out var data))
        {
            await _pictures.WaitAsync(ct);
            try { data = await FindAsync(id) is { } item ? _source.Picture(item, width) : null; }
            finally { _pictures.Release(); }
            if (_small.Count > 300) _small.Clear();
            if (data != null) _small[(id, width)] = data;
        }
        if (data == null) await SendAsync(stream, "404 Not Found", "text/plain", "", ct);
        else await SendAsync(stream, "200 OK", "image/jpeg", data, ct, "Cache-Control: private, max-age=3600\r\n");
    }

    // ---- Musik ----

    private async Task SongAsync(Request r, string id, int number, NetworkStream stream, CancellationTokenSource patience)
    {
        // Das Umwandeln und ein Netzlaufwerk, das erst aufwacht, brauchen ihre Zeit.
        patience.CancelAfter(TimeSpan.FromMinutes(3));
        // Der Browser nennt, was er außer MP3 abspielen kann.
        var can = r.Query("k").Split(',').Select(e => "." + e).Append(".mp3").Where(Types.ContainsKey).ToHashSet();
        string? file = null;
        try
        {
            if (await FindAsync(id) is { } item)
            {
                var files = Mp3Maker.FilesOf(item, number);
                // Nach einem Umbenennen stimmt der alte Ort nicht mehr.
                if (files.Count == 0 && await FindAsync(id, true) is { } moved) files = Mp3Maker.FilesOf(item = moved, number);
                file = new[] { ".flac", ".m4a", ".m4b", ".mp3", ".ogg" }.Where(can.Contains).Select(e => files.FirstOrDefault(f => Mp3Maker.Is(f, e))).FirstOrDefault(f => f != null)
                    ?? (files.Count > 0 ? await ConvertAsync(item, number, files[0], patience.Token) : null);
            }
        }
        catch (Exception e) when (Mp3Maker.IsExpected(e)) { }
        if (file == null) { await SendAsync(stream, "404 Not Found", "text/plain", "", patience.Token); return; }
        await SendFileAsync(r, file, stream, patience);
    }

    private async Task<string> ConvertAsync(CollectionItem item, int number, string source, CancellationToken ct)
    {
        var key = $"{source}\n{File.GetLastWriteTimeUtc(source).Ticks}";
        Task<string> work;
        lock (_converted)
        {
            if (!_converted.TryGetValue(key, out var there) || there.File.IsFaulted || there.File.IsCanceled)
            {
                there.File = Task.Run(async () =>
                {
                    await _converter.WaitAsync(End);
                    try { return _source.Convert(item, number, source, End); }
                    finally { _converter.Release(); }
                });
                // Nur die zuletzt gehörten bleiben, sonst füllt sich die Platte.
                foreach (var old in _converted.Where(c => c.Value.File.IsCompleted).OrderByDescending(c => c.Value.Used).Skip(Kept - 1).ToList()) { _converted.Remove(old.Key); Remove(old.Value.File); }
            }
            _converted[key] = (there.File, Environment.TickCount64);
            work = there.File;
        }
        return await work.WaitAsync(ct);
    }

    private static void Remove(Task<string> file)
    {
        if (!file.IsCompletedSuccessfully) return;
        try { File.Delete(file.Result); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private async Task SendFileAsync(Request r, string path, NetworkStream stream, CancellationTokenSource patience)
    {
        await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var (size, type) = (file.Length, Types[Path.GetExtension(path).ToLowerInvariant()]);
        var (from, to, part) = Range(r.Head("Range"), size);
        if (from < 0) { await SendAsync(stream, "416 Range Not Satisfiable", "text/plain", "", patience.Token, $"Content-Range: bytes */{size}\r\n"); return; }
        await stream.WriteAsync(Encoding.ASCII.GetBytes(Head(part ? "206 Partial Content" : "200 OK", type, to - from + 1) + $"Accept-Ranges: bytes\r\nCache-Control: private, max-age=3600\r\n{(part ? $"Content-Range: bytes {from}-{to}/{size}\r\n" : "")}\r\n"), patience.Token);
        if (r.Method == "HEAD") return;
        file.Position = from;
        var buffer = new byte[128 << 10];
        for (var left = to - from + 1; left > 0;)
        {
            // Beim Anhalten nimmt der Browser nichts mehr ab. Nach einer Weile holt er sich den Rest neu.
            patience.CancelAfter(TimeSpan.FromMinutes(2));
            var n = await file.ReadAsync(buffer.AsMemory(0, (int)Math.Min(left, buffer.Length)), patience.Token);
            if (n == 0) return;
            await stream.WriteAsync(buffer.AsMemory(0, n), patience.Token);
            left -= n;
            _source.Active();
        }
    }

    /// <summary>Welcher Teil der Datei gemeint ist. From ist -1, wenn es ihn nicht gibt.</summary>
    public static (long From, long To, bool Part) Range(string head, long size)
    {
        if (!head.StartsWith("bytes=", StringComparison.Ordinal) || head.Contains(',') || head[6..].Split('-') is not [var a, var b]) return (0, size - 1, false);
        if (a == "") return long.TryParse(b, out var last) && last > 0 && size > 0 ? (Math.Max(0, size - last), size - 1, true) : (-1, 0, true);
        if (!long.TryParse(a, out var from) || b != "" && !long.TryParse(b, out _)) return (0, size - 1, false);
        var to = b == "" ? size - 1 : Math.Min(long.Parse(b), size - 1);
        return from > to ? (-1, 0, true) : (from, to, true);
    }

    // ---- Seiten ----

    private static string Plain(string text, bool join) => $$"""
        <!DOCTYPE html>
        <html lang="{{Texts.Language}}" dir="{{(Texts.RightToLeft ? "rtl" : "ltr")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>PhonoCrate</title><link rel="icon" href="data:,">
        <style>:root{color-scheme:light dark}body{font:1.15rem/1.5 system-ui,sans-serif;margin:0 auto;padding:1.5rem;max-width:32rem}button{width:100%;padding:1.1rem;border:0;border-radius:.6rem;background:#0057b8;color:#fff;font:inherit;font-weight:600}</style></head>
        <body><main><h1>PhonoCrate</h1>{{(join ? $"<form method=\"post\"><button>{WebUtility.HtmlEncode(T("Verbinden"))}</button></form><script>document.forms[0].submit()</script>" : $"<p>{WebUtility.HtmlEncode(text)}</p>")}}</main></body></html>
        """;

    private static readonly Lazy<string> Template = new(() =>
    {
        using var reader = new StreamReader(typeof(WebPlayer).Assembly.GetManifestResourceStream("player.html")!);
        return reader.ReadToEnd();
    });

    private static string Page()
    {
        var texts = new Dictionary<string, string>
        {
            ["suchen"] = T("Suchen, auch Wortteile: Titel, Künstler, Album, Genre, Jahr"), ["alle"] = T("Alle Bereiche"), ["bereich"] = T("Bereich"), ["alben"] = T("Alben"), ["titel"] = T("Titel"), ["zurueck"] = T("Zurück"),
            ["nichts"] = T("Nichts Passendes gefunden."), ["laedt"] = T("Die Sammlung wird durchsucht …"), ["weg"] = T("Der PC antwortet nicht. Läuft PhonoCrate dort noch?"), ["geht"] = T("Dieses Stück lässt sich hier nicht abspielen."),
            ["spielen"] = T("Abspielen"), ["pause"] = T("Pause"), ["voriges"] = T("Voriges Stück"), ["naechstes"] = T("Nächstes Stück"), ["zufall"] = T("Zufall"), ["stelle"] = T("Stelle im Stück"),
        };
        // Der Standard schreibt < und & verschlüsselt, der Text kann das Skript nicht verlassen.
        return Template.Value.Replace("{{lang}}", Texts.Language).Replace("{{dir}}", Texts.RightToLeft ? "rtl" : "ltr").Replace("\"{{texte}}\"", JsonSerializer.Serialize(texts, Json));
    }

    public override void Dispose()
    {
        base.Dispose();
        lock (_converted) { foreach (var c in _converted.Values) Remove(c.File); _converted.Clear(); }
    }
}
