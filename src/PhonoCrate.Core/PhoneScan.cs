using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>
/// Eine kleine Seite im eigenen Netz, mit der das Handy den Strichcode fotografiert. Es gibt sie nur, solange das Fenster offen ist,
/// und nur unter der zufälligen Adresse aus dem QR-Code. Bilder bleiben im Arbeitsspeicher.
/// </summary>
public sealed class PhoneScan : IDisposable
{
    private const int LargestPicture = 15 << 20, LargestHead = 16 << 10;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _end = new();
    private readonly SemaphoreSlim _places = new(8);
    // Ein Bild nach dem anderen, sonst kostet das Entpacken viel Speicher.
    private readonly SemaphoreSlim _one = new(1);
    private readonly string _key = RandomNumberGenerator.GetString("abcdefghjkmnpqrstuvwxyz23456789", 12);
    private readonly Func<byte[], string?> _read;
    private readonly Func<string, Task<string>> _take;

    public string Address { get; }

    /// <param name="read">Findet den Strichcode in einer Bilddatei.</param>
    /// <param name="take">Übernimmt die Nummer und liefert, was das Handy anzeigen soll.</param>
    public PhoneScan(IPAddress own, Func<byte[], string?> read, Func<string, Task<string>> take)
    {
        (_read, _take) = (read, take);
        _listener = new TcpListener(own, 0);
        _listener.Start(16);
        Address = $"http://{own}:{((IPEndPoint)_listener.LocalEndpoint).Port}/{_key}";
        _ = Task.Run(AcceptAsync);
    }

    /// <summary>Die Adressen dieses PCs im eigenen Netz, die wahrscheinlichste zuerst.</summary>
    public static List<IPAddress> OwnAddresses() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp))
        .Select(n => (Card: n, Data: n.GetIPProperties()))
        // Ohne Router ist es meist das Netz einer virtuellen Maschine.
        .OrderByDescending(n => n.Data.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
        .ThenBy(n => n.Card.Description.Contains("virtual", StringComparison.OrdinalIgnoreCase) || n.Card.Description.Contains("vpn", StringComparison.OrdinalIgnoreCase))
        .SelectMany(n => n.Data.UnicastAddresses).Select(a => a.Address).Where(IsPrivate).Distinct().ToList();

    /// <summary>Nur Adressen, die aus dem Internet nicht zu erreichen sind.</summary>
    public static bool IsPrivate(IPAddress a) => a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes() is var b
        && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and < 32);

    private async Task AcceptAsync()
    {
        while (!_end.IsCancellationRequested)
        {
            try
            {
                await _places.WaitAsync(_end.Token);
                var client = await _listener.AcceptTcpClientAsync(_end.Token);
                _ = Task.Run(async () =>
                {
                    try { using (client) await AnswerAsync(client.GetStream()); }
                    catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException) { }
                    finally { _places.Release(); }
                });
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException) { _places.Release(); await Task.Delay(200); }
        }
    }

    private async Task AnswerAsync(NetworkStream stream)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        patience.CancelAfter(TimeSpan.FromSeconds(30));
        var ct = patience.Token;
        var buffer = new byte[LargestHead];
        int length = 0, end;
        while ((end = buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (length == buffer.Length) return;
            var n = await stream.ReadAsync(buffer.AsMemory(length), ct);
            if (n == 0) return;
            length += n;
        }
        var lines = Encoding.Latin1.GetString(buffer, 0, end).Split("\r\n");
        string Head(string name) => lines.Skip(1).FirstOrDefault(l => l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))?[(name.Length + 1)..].Trim() ?? "";
        var request = lines[0].Split(' ');
        if (request.Length != 3 || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(request[1]), Encoding.UTF8.GetBytes("/" + _key))) { await SendAsync(stream, "404 Not Found", "text/plain", "", ct); return; }
        if (request[0] == "GET") { await SendAsync(stream, "200 OK", "text/html", Page(), ct); return; }
        if (request[0] != "POST" || !int.TryParse(Head("Content-Length"), out var size) || size is < 0 or > LargestPicture) { await SendAsync(stream, "400 Bad Request", "text/plain", "", ct); return; }

        var body = new byte[size];
        var there = Math.Min(length - end - 4, size);
        buffer.AsSpan(end + 4, there).CopyTo(body);
        await stream.ReadExactlyAsync(body.AsMemory(there), ct);

        // Das Suchen darf länger dauern als die Übertragung.
        patience.CancelAfter(TimeSpan.FromSeconds(60));
        string answer;
        if (Head("Content-Type").StartsWith("text/plain"))
            answer = Barcode.Parse(Encoding.UTF8.GetString(body)) is { } typed ? await _take(typed) : T("Das ist kein gültiger Strichcode. Er hat 12 oder 13 Ziffern, bitte prüfe sie.");
        else
        {
            string? code;
            await _one.WaitAsync(ct);
            try { code = _read(body); } finally { _one.Release(); }
            answer = code != null ? $"{code}\n{await _take(code)}" : T("Auf dem Bild ist kein Strichcode zu erkennen. Geh näher heran und halte das Handy ruhig.");
        }
        await SendAsync(stream, "200 OK", "text/plain", answer, ct);
    }

    private static async Task SendAsync(NetworkStream stream, string status, string type, string text, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(text);
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\nCache-Control: no-store\r\n"
            + "Referrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src data:\r\n\r\n"), ct);
        await stream.WriteAsync(body, ct);
    }

    private static string Page()
    {
        static string H(string text) => WebUtility.HtmlEncode(text);
        static string J(string text) => System.Text.Json.JsonSerializer.Serialize(text);
        var (code, right) = (Texts.Language, Texts.RightToLeft);
        return $$"""
            <!DOCTYPE html>
            <html lang="{{code}}" dir="{{(right ? "rtl" : "ltr")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>PhonoCrate</title><link rel="icon" href="data:,">
            <style>
            :root{color-scheme:light dark}
            body{font:1.15rem/1.45 system-ui,sans-serif;margin:0 auto;padding:1.25rem;max-width:32rem}
            h1{font-size:1.4rem;margin:0 0 1rem}
            label.photo,button{display:block;box-sizing:border-box;width:100%;padding:1.1rem;border:0;border-radius:.6rem;background:#0057b8;color:#fff;font:inherit;font-weight:600;text-align:center;cursor:pointer}
            label.photo{padding:2.2rem 1.1rem;font-size:1.3rem}
            #photo{position:absolute;opacity:0;width:1px;height:1px}
            #photo:focus-visible+label,button:focus-visible{outline:3px solid #ff9d00;outline-offset:3px}
            #answer{min-height:5rem;margin:1.25rem 0;font-size:1.25rem;white-space:pre-line;overflow-wrap:anywhere}
            form label{display:block;margin-bottom:.4rem}
            input[type=text]{box-sizing:border-box;width:100%;padding:.8rem;margin-bottom:.8rem;font:inherit;border:1px solid #767676;border-radius:.6rem}
            </style></head><body><main>
            <h1>{{H(T("Strichcode scannen"))}}</h1>
            <input type="file" id="photo" accept="image/*" capture="environment"><label class="photo" for="photo">{{H(T("Strichcode fotografieren"))}}</label>
            <p id="answer" role="status"></p>
            <form id="typed"><label for="number">{{H(T("Oder die Nummer eintippen"))}}</label><input type="text" id="number" inputmode="numeric" autocomplete="off" maxlength="20"><button>{{H(T("Im Internet suchen"))}}</button></form>
            </main><script>
            const answer = document.getElementById('answer'), photo = document.getElementById('photo'), number = document.getElementById('number');
            async function send(body, type) {
              try {
                const r = await fetch(location.pathname, { method: 'POST', headers: { 'Content-Type': type }, body });
                answer.textContent = r.ok ? await r.text() : {{J(T("Der PC antwortet nicht. Ist das Fenster dort noch offen?"))}};
              } catch { answer.textContent = {{J(T("Der PC antwortet nicht. Ist das Fenster dort noch offen?"))}}; }
            }
            // Verkleinert ist das Bild schnell übertragen, und jedes Format wird zu JPEG.
            function small(file) {
              return new Promise((done, failed) => {
                const reader = new FileReader(), image = new Image();
                reader.onerror = image.onerror = failed;
                reader.onload = () => image.src = reader.result;
                image.onload = () => {
                  const k = Math.min(1, 2000 / Math.max(image.naturalWidth, image.naturalHeight)), c = document.createElement('canvas');
                  c.width = image.naturalWidth * k; c.height = image.naturalHeight * k;
                  c.getContext('2d').drawImage(image, 0, 0, c.width, c.height);
                  c.toBlob(b => b ? done(b) : failed(), 'image/jpeg', .9);
                };
                reader.readAsDataURL(file);
              });
            }
            photo.addEventListener('change', async () => {
              const file = photo.files[0];
              if (!file) return;
              answer.textContent = '…';
              let body = file;
              try { body = await small(file); } catch { }
              photo.value = '';
              await send(body, 'image/jpeg');
            });
            document.getElementById('typed').addEventListener('submit', async e => {
              e.preventDefault();
              answer.textContent = '…';
              await send(number.value, 'text/plain');
            });
            </script></body></html>
            """;
    }

    public void Dispose()
    {
        _end.Cancel();
        _listener.Stop();
    }
}
