using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>Findet ein vorhandenes ffmpeg auf dem PC oder lädt auf Wunsch eines herunter und hält es aktuell.</summary>
public static partial class FfmpegTool
{
    /// <summary>Steht so in den Einstellungen, solange niemand eine bestimmte Datei gewählt hat.</summary>
    public const string Automatic = "ffmpeg";
    // Das Paket enthält die Windows-Fassung von gyan.dev. PyPI liefert dazu Prüfsumme und Versionsnummer.
    private const string PackageInfo = "https://pypi.org/pypi/imageio-ffmpeg/json", PackageHost = "files.pythonhosted.org";

    /// <summary>Hier liegt das selbst heruntergeladene ffmpeg.</summary>
    public static string Folder { get; set; } = Path.Combine(Folders.Pick(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhonoCrate", "CdRipper"), "ffmpeg");
    private static string FileName => OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
    public static string OwnPath => Path.Combine(Folder, FileName);
    private static string PackageFile => Path.Combine(Folder, "paket.txt");

    private static (string Path, DateTime Stamp)? _found;

    [GeneratedRegex(@"^ffmpeg version (\S+)")] private static partial Regex VersionLine();

    /// <summary>Liefert den Pfad eines brauchbaren ffmpeg oder null. Sucht nur, wenn kein bestimmtes eingestellt ist.</summary>
    public static string? Find(string setting)
    {
        if (setting != Automatic) return Version(setting) != null ? setting : null;
        if (_found is { } f && File.Exists(f.Path) && File.GetLastWriteTimeUtc(f.Path) == f.Stamp) return f.Path;
        foreach (var path in Candidates().Distinct(StringComparer.OrdinalIgnoreCase))
            if (File.Exists(path) && IsSuitable(path)) { _found = (path, File.GetLastWriteTimeUtc(path)); return path; }
        return null;
    }

    /// <summary>Die Versionsnummer, oder null, wenn die Datei kein lauffähiges ffmpeg ist.</summary>
    public static string? Version(string path) => VersionLine().Match(Run(path, "-version")) is { Success: true } m ? m.Groups[1].Value.Split('-')[0] : null;

    /// <summary>Manche Programme bringen ein abgespecktes ffmpeg mit, dem die nötigen Formate fehlen.</summary>
    private static bool IsSuitable(string path)
    {
        var encoders = Run(path, "-hide_banner -encoders").Split('\n').Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(p => p.Length > 1).Select(p => p[1]).ToHashSet();
        return new[] { "flac", "libmp3lame", "aac", "libx264" }.All(encoders.Contains);
    }

    private static IEnumerable<string> Candidates()
    {
        yield return Path.Combine(AppContext.BaseDirectory, FileName);
        static IEnumerable<string> InPath(EnvironmentVariableTarget target) =>
            (Environment.GetEnvironmentVariable("PATH", target) ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(d => Path.Combine(Environment.ExpandEnvironmentVariables(d.Trim('"')), FileName));
        foreach (var p in InPath(EnvironmentVariableTarget.Process)) yield return p;
        if (OperatingSystem.IsWindows())
        {
            // Nach einer frischen Installation kennt dieses Programm den neuen Suchpfad noch nicht, Windows aber schon.
            foreach (var p in InPath(EnvironmentVariableTarget.User).Concat(InPath(EnvironmentVariableTarget.Machine))) yield return p;
        }
        yield return OwnPath;
        if (!OperatingSystem.IsWindows()) yield break;
        static string Special(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var local = Special(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(local, "Microsoft", "WinGet", "Links", FileName);
        // Ordner direkt unter C:\ fehlen hier mit Absicht: Dort können andere Konten auf diesem PC Programme ablegen.
        yield return Path.Combine(Special(Environment.SpecialFolder.CommonApplicationData), "chocolatey", "bin", FileName);
        yield return Path.Combine(Special(Environment.SpecialFolder.UserProfile), "scoop", "shims", FileName);
        var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true };
        foreach (var root in new[] { Path.Combine(local, "Microsoft", "WinGet", "Packages"), Path.Combine(local, "Programs"), Special(Environment.SpecialFolder.ProgramFiles), Special(Environment.SpecialFolder.ProgramFilesX86) })
            if (Directory.Exists(root))
                foreach (var p in Directory.EnumerateFiles(root, FileName, options)) yield return p;
    }

    private static string Run(string path, string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(path, arguments) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true })!;
            p.ErrorDataReceived += (_, _) => { };
            p.BeginErrorReadLine();
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(15_000)) { p.Kill(true); return ""; }
            return p.ExitCode == 0 ? output.GetAwaiter().GetResult() : "";
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException) { return ""; }
    }

    // ---- Herunterladen und aktualisieren ----

    private sealed record Package(string Version, string Url, string Sha256, long Size);

    private static async Task<Package> LatestAsync(HttpClient http, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(await http.GetByteArrayAsync(PackageInfo, ct));
        var platform = OperatingSystem.IsWindows() ? "-win_amd64.whl" : "_x86_64.whl";
        foreach (var file in doc.RootElement.GetProperty("urls").EnumerateArray())
            if (file.GetProperty("filename").GetString()!.EndsWith(platform) && !file.GetProperty("filename").GetString()!.Contains("macosx") && !file.GetProperty("yanked").GetBoolean())
                return new(doc.RootElement.GetProperty("info").GetProperty("version").GetString()!, file.GetProperty("url").GetString()!,
                    file.GetProperty("digests").GetProperty("sha256").GetString()!, file.GetProperty("size").GetInt64());
        throw new IOException(T("Für diesen PC gibt es gerade kein passendes ffmpeg-Paket."));
    }

    /// <summary>Gibt es für das selbst heruntergeladene ffmpeg etwas Neueres? Fremde Installationen bleiben unberührt.</summary>
    public static async Task<bool> UpdateAvailableAsync(HttpClient http, CancellationToken ct = default) =>
        File.Exists(OwnPath) && (await LatestAsync(http, ct)).Version != (File.Exists(PackageFile) ? await File.ReadAllTextAsync(PackageFile, ct) : "");

    /// <summary>Lädt die neueste Fassung, prüft sie und legt sie erst dann an ihren Platz.</summary>
    public static async Task<string> DownloadAsync(HttpClient http, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Folder);
        var (archive, fresh) = (Path.Combine(Folder, "download.tmp"), Path.Combine(Folder, "neu-" + FileName));
        try
        {
            var package = await LatestAsync(http, ct);
            if (new Uri(package.Url) is not { Scheme: "https", Host: PackageHost }) throw new IOException(T("Die Download-Adresse ist unerwartet. Es wurde nichts geladen."));
            using (var response = await http.GetAsync(package.Url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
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
                    progress?.Report(Math.Min(1, (done += n) / (double)package.Size));
                }
                if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(package.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new IOException(T("Der Download ist beschädigt. Versuch es noch einmal."));
            }
            await using (var zip = await ZipFile.OpenReadAsync(archive, ct))
            {
                var entry = zip.Entries.FirstOrDefault(e => e.FullName.Contains("/binaries/ffmpeg-")) ?? throw new IOException(T("Im Paket fehlt ffmpeg."));
                await entry.ExtractToFileAsync(fresh, true, ct);
            }
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(fresh, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            if (!await Task.Run(() => IsSuitable(fresh), ct)) throw new IOException(T("Das heruntergeladene ffmpeg startet auf diesem PC nicht."));
            File.Move(fresh, OwnPath, true);
            await File.WriteAllTextAsync(PackageFile, package.Version, ct);
            _found = null;
            return OwnPath;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidDataException || e is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new IOException(T($"ffmpeg ließ sich nicht herunterladen: {(e is HttpRequestException ? e.Message : T("Der Server antwortet nicht wie erwartet."))}"), e);
        }
        finally
        {
            foreach (var temp in new[] { archive, fresh }) try { File.Delete(temp); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }
}
