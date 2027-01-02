using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>Ein kleiner Webserver für Geräte im eigenen Netz. Er hört nur auf einer Adresse dieses PCs und kennt nur, was die Ableitung beantwortet.</summary>
public abstract class LanServer : IDisposable
{
    private const int LargestHead = 16 << 10;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _end = new();
    private readonly SemaphoreSlim _places;
    private readonly string _host;

    public int Port { get; }
    protected string Root { get; }
    protected CancellationToken End => _end.Token;

    /// <param name="Target">Pfad und Parameter, wie sie kamen.</param>
    /// <param name="Rest">Was nach dem Kopf schon gelesen ist.</param>
    protected sealed record Request(string Method, string Target, string[] Lines, byte[] Rest)
    {
        public string Path => Target.Split('?')[0];
        public string Head(string name) => Lines.Skip(1).FirstOrDefault(l => l.StartsWith(name + ":", StringComparison.OrdinalIgnoreCase))?[(name.Length + 1)..].Trim() ?? "";
        public string Query(string name) => Target.Split('?', 2) is [_, var all] ? all.Split('&').FirstOrDefault(p => p.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..] ?? "" : "";
    }

    /// <param name="port">0 heißt: irgendein freier.</param>
    /// <param name="places">So viele Verbindungen gleichzeitig.</param>
    protected LanServer(IPAddress own, int port, int places)
    {
        _places = new(places);
        _listener = new TcpListener(own, port);
        _listener.Start(16);
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _host = $"{own}:{Port}";
        Root = $"http://{_host}";
    }

    /// <summary>Beginnt zu antworten, sobald die Ableitung fertig aufgebaut ist.</summary>
    protected void Begin() => _ = Task.Run(AcceptAsync);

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
                    try { using (client) await ServeAsync(client.GetStream()); }
                    catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException or UnauthorizedAccessException) { }
                    finally { _places.Release(); }
                });
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException) { return; }
            catch (SocketException) { _places.Release(); await Task.Delay(200); }
        }
    }

    private async Task ServeAsync(NetworkStream stream)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(_end.Token);
        patience.CancelAfter(TimeSpan.FromSeconds(30));
        var buffer = new byte[LargestHead];
        int length = 0, end;
        while ((end = buffer.AsSpan(0, length).IndexOf("\r\n\r\n"u8)) < 0)
        {
            if (length == buffer.Length) return;
            var n = await stream.ReadAsync(buffer.AsMemory(length), patience.Token);
            if (n == 0) return;
            length += n;
        }
        var lines = Encoding.Latin1.GetString(buffer, 0, end).Split("\r\n");
        var request = lines[0].Split(' ') is [var method, var target, _] ? new Request(method, target, lines, buffer[(end + 4)..length]) : null;
        // Eine fremde Webseite könnte ihren eigenen Namen auf diesen PC zeigen lassen. Mit dem Namen käme sie hier nicht durch.
        if (request == null || request.Head("Host") is var host && host != _host) { await SendAsync(stream, "404 Not Found", "text/plain", "", patience.Token); return; }
        await AnswerAsync(request, stream, patience);
    }

    /// <param name="patience">Läuft 30 Sekunden nach dem Verbinden ab, wer länger braucht, verlängert.</param>
    protected abstract Task AnswerAsync(Request r, NetworkStream stream, CancellationTokenSource patience);

    protected static Task SendAsync(NetworkStream stream, string status, string type, string text, CancellationToken ct, string more = "") =>
        SendAsync(stream, status, type + "; charset=utf-8", Encoding.UTF8.GetBytes(text), ct, more);

    /// <param name="more">Weitere Kopfzeilen, jede mit Zeilenende.</param>
    protected static async Task SendAsync(NetworkStream stream, string status, string type, byte[] body, CancellationToken ct, string more = "")
    {
        await stream.WriteAsync(Encoding.ASCII.GetBytes(Head(status, type, body.Length) + (more.Contains("Cache-Control:") ? "" : "Cache-Control: no-store\r\n") + more + "\r\n"), ct);
        await stream.WriteAsync(body, ct);
    }

    protected static string Head(string status, string type, long length) => $"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {length}\r\nConnection: close\r\n"
        + "Referrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\n"
        + "Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src 'self' data:; media-src 'self'; form-action 'self'; base-uri 'none'\r\n";

    public virtual void Dispose()
    {
        _end.Cancel();
        _listener.Stop();
    }
}
