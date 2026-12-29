using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Holt neue Versionen dieses Programms von GitHub.</summary>
public sealed class AppUpdate(HttpClient http)
{
    public const string Repository = "spoa-app/phonocrate";
    public const string ProjectUrl = "https://github.com/" + Repository;

    /// <summary>Die Anleitung zur laufenden Version in der eingestellten Sprache, sonst auf Englisch.</summary>
    public static string ManualUrl => $"{ProjectUrl}/blob/v{OnlineData.Version}/{Texts.Language switch { "de" => "LIESMICH", "fr" or "es" or "it" or "mt" or "pt" => "Anleitung/" + Texts.Language, _ => "Anleitung/en" }}.md";
    private const string Api = "https://api.github.com/repos/" + Repository + "/releases/";
    private const string ExeName = "PhonoCrate.exe";

    public sealed record Release(Version Version, string Notes, string Url, string Sha256, long Size);

    private HttpRequestMessage Request(string url, string accept)
    {
        if (!url.StartsWith(Api, StringComparison.OrdinalIgnoreCase)) throw new IOException(T("Die Download-Adresse ist unerwartet. Es wurde nichts geladen."));
        var r = new HttpRequestMessage(HttpMethod.Get, url);
        r.Headers.UserAgent.Add(new ProductInfoHeaderValue("PhonoCrate", OnlineData.Version));
        r.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        return r;
    }

    private static void Check(HttpResponseMessage r)
    {
        if (r.IsSuccessStatusCode) return;
        throw new IOException(r.StatusCode switch
        {
            HttpStatusCode.NotFound => T("Es gibt noch keine fertige Version."),
            HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests => T("GitHub lehnt die Abfrage gerade ab. Versuch es später noch einmal."),
            _ => T($"GitHub antwortet mit Fehler {(int)r.StatusCode}."),
        });
    }

    /// <summary>Die neueste fertige Version, oder null, wenn diese hier schon die neueste ist.</summary>
    public async Task<Release?> FindNewerAsync(string current, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.SendAsync(Request(Api + "latest", "application/vnd.github+json"), ct);
            Check(response);
            using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            var version = Version.Parse(doc.RootElement.GetProperty("tag_name").GetString()!.TrimStart('v'));
            if (version <= Version.Parse(current)) return null;
            foreach (var a in doc.RootElement.GetProperty("assets").EnumerateArray())
                if (a.GetProperty("name").GetString()!.EndsWith("-win-x64.zip"))
                {
                    if (a.GetProperty("digest").GetString() is not { } digest || !digest.StartsWith("sha256:")) throw new IOException(T("Zur neuen Version fehlt die Prüfsumme."));
                    return new(version, doc.RootElement.GetProperty("body").GetString()?.Trim() ?? "", a.GetProperty("url").GetString()!, digest[7..], a.GetProperty("size").GetInt64());
                }
            throw new IOException(T("Zur neuen Version fehlt die Programmdatei."));
        }
        catch (Exception e) when (Unreachable(e, ct)) { throw new IOException(T("GitHub ist nicht erreichbar oder antwortet nicht wie erwartet."), e); }
    }

    private static bool Unreachable(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException or KeyNotFoundException or FormatException or InvalidDataException || e is OperationCanceledException && !ct.IsCancellationRequested;

    /// <summary>Lädt und prüft die Version und tauscht dann die Programmdatei aus. Die bisherige bleibt als „….alt.exe“ stehen, bis die neue gestartet ist.</summary>
    public async Task InstallAsync(Release release, string exe, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(exe))!;
        var (archive, fresh) = (Path.Combine(folder, "phonocrate-update.tmp"), Path.ChangeExtension(exe, ".neu.exe"));
        try
        {
            using (var response = await http.SendAsync(Request(release.Url, "application/octet-stream"), HttpCompletionOption.ResponseHeadersRead, ct))
            {
                Check(response);
                await using var from = await response.Content.ReadAsStreamAsync(ct);
                await using var to = File.Create(archive);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[1 << 17];
                long done = 0;
                int n;
                while ((n = await from.ReadAsync(buffer, ct)) > 0)
                {
                    hash.AppendData(buffer, 0, n);
                    await to.WriteAsync(buffer.AsMemory(0, n), ct);
                    progress?.Report(Math.Min(1, (done += n) / (double)Math.Max(1, release.Size)));
                }
                if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(T("Der Download ist beschädigt. Versuch es noch einmal."));
            }
            await using var zip = await ZipFile.OpenReadAsync(archive, ct);
            var program = zip.Entries.FirstOrDefault(e => e.Name == ExeName) ?? throw new IOException(T("Im Paket fehlt das Programm."));
            await program.ExtractToFileAsync(fresh, true, ct);

            // Eine laufende EXE lässt sich unter Windows umbenennen, aber nicht überschreiben.
            var old = OldPath(exe);
            File.Move(exe, old, true);
            try { File.Move(fresh, exe); }
            catch { File.Move(old, exe); throw; }

            foreach (var text in zip.Entries.Where(e => e.Name.EndsWith(".md") || e.Name.EndsWith(".txt") || e.FullName.Split('/') is [_, "Sprachen", _]))
                try
                {
                    // Nur Anleitung, Changelog und Lizenz neben dem Programm, die Lizenzen der Bausteine und die Sprachen in ihren Ordnern.
                    var place = text.FullName.Split('/') is [_, ("Lizenzen" or "Sprachen") and var inside, _] ? Directory.CreateDirectory(Path.Combine(folder, inside)).FullName : folder;
                    await text.ExtractToFileAsync(Path.Combine(place, text.Name), true, CancellationToken.None);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        catch (UnauthorizedAccessException e) { throw new IOException(T($"In den Programmordner lässt sich nicht schreiben: {folder}. Lade für das Update das Setup-Programm von GitHub."), e); }
        catch (Exception e) when (Unreachable(e, ct)) { throw new IOException(T("Die neue Version ließ sich nicht laden."), e); }
        finally
        {
            foreach (var temp in new[] { archive, fresh }) try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string OldPath(string exe) => Path.ChangeExtension(exe, ".alt.exe");

    /// <summary>Räumt nach einem Update die alte Programmdatei weg, sobald sie beendet ist.</summary>
    public static async Task CleanUpAsync(string exe)
    {
        var old = OldPath(exe);
        for (var i = 0; i < 10 && File.Exists(old); i++)
        {
            try { File.Delete(old); return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { await Task.Delay(2000); }
        }
    }
}
