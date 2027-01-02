using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

public enum VideoMode { Off, Original, Mp4, Both }

/// <summary>Ein Musikvideo im Datenteil einer Musik-CD.</summary>
public sealed record DiscVideo(string Path, long Size);

/// <summary>Steht in der cd-info.json. Die Dateien liegen im selben Ordner.</summary>
public sealed class RecordedVideo
{
    public string Title { get; set; } = "";
    public List<string> Files { get; set; } = [];
}

/// <summary>Findet und speichert Musikvideos, die auf Musik-CDs als normale Dateien liegen. Programme auf der CD bleiben unberührt.</summary>
public static partial class DiscVideos
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
        { ".f4v", ".flv", ".mpg", ".mpeg", ".m1v", ".m2v", ".avi", ".mov", ".qt", ".mp4", ".m4v", ".wmv", ".asf", ".mkv", ".webm", ".ogv", ".divx", ".rm", ".rmvb" };
    /// <summary>Kleinere Dateien sind Knöpfe und Vorspänne aus dem Menü der CD.</summary>
    private const long MinSize = 1_000_000;
    /// <summary>Daran erkennt das Programm die eigenen Videos wieder, in jeder Sprache gleich.</summary>
    private const string Mark = " [Video]";

    public static bool IsOurs(string file) => Extensions.Contains(Path.GetExtension(file)) && OursName().IsMatch(Path.GetFileNameWithoutExtension(file));
    [GeneratedRegex(@" \[Video\]( \(\d+\))?$")] private static partial Regex OursName();

    public static List<DiscVideo> Find(string folder) =>
        [.. new DirectoryInfo(folder).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 5, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .Where(f => Extensions.Contains(f.Extension) && f.Length >= MinSize).OrderBy(f => f.FullName, StringComparer.OrdinalIgnoreCase).Take(50).Select(f => new DiscVideo(f.FullName, f.Length))];

    /// <summary>Vorschläge für die Namen. Der Dateiname auf der CD ist oft nur eine Abkürzung und kommt zuletzt.</summary>
    public static List<string> Titles(IReadOnlyList<DiscVideo> videos, AlbumInfo? album)
    {
        var known = (album?.DataTitles ?? []).Where(t => t != "").ToList();
        if (known.Count == videos.Count) return known;
        if (videos.Count == 1 && album is { IsUnknown: false, Title: not "" }) return [album.Title];
        return [.. videos.Select(v => Path.GetFileNameWithoutExtension(v.Path).Replace('_', ' ').Trim())];
    }

    public sealed record Saved(List<string> Files, string Note);

    /// <summary>Kopiert das Video von der CD und macht auf Wunsch eine MP4-Datei daraus.</summary>
    /// <param name="ffmpeg">Null, wenn keines da ist. Dann wird das Original gespeichert.</param>
    public static Saved Save(DiscVideo video, string folder, string title, AlbumInfo album, Settings settings, string? ffmpeg, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        using var awake = new Awake();
        var mode = settings.Videos;
        var extension = Path.GetExtension(video.Path).ToLowerInvariant();
        // Eine MP4-Datei noch einmal als MP4 zu speichern, bringt nichts.
        if (extension == ".mp4") mode = VideoMode.Original;
        var note = "";
        if (mode is VideoMode.Mp4 or VideoMode.Both && ffmpeg == null) (mode, note) = (VideoMode.Original, T("Für MP4 fehlt das Programm ffmpeg. Gespeichert ist das Original."));
        var name = NameTemplate.Clean(title, settings);
        var stem = Path.Combine(folder, (name == "" ? "Video" : name) + Mark);
        List<string> Wanted(string s) => [.. new[] { mode != VideoMode.Mp4 ? s + extension : "", mode != VideoMode.Original ? s + ".mp4" : "" }.Where(f => f != "")];
        var files = Wanted(stem);
        if (settings.ExistingFiles == ExistingFiles.Skip && files.All(File.Exists) && (mode == VideoMode.Mp4 || new FileInfo(files[0]).Length == video.Size)) return new(files, T("Datei war schon vorhanden"));
        if (settings.ExistingFiles != ExistingFiles.Overwrite)
            for (var n = 2; files.Any(File.Exists); n++) files = Wanted($"{stem} ({n})");
        if (Importer.FreeSpace(folder) is { } free && free < video.Size * files.Count * 1.1 + (20 << 20)) throw new IOException(T($"Auf dem Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {video.Size * files.Count * 1.1 / 1e9:0.0} GB."));

        // Erst von der CD holen, dann umwandeln: Sonst müsste das Laufwerk ständig hin und her springen.
        var original = mode == VideoMode.Mp4 ? Path.Combine(Path.GetTempPath(), $"phonocrate-{Guid.NewGuid():N}{extension}") : files[0] + ".teil";
        var mp4 = mode == VideoMode.Original ? null : files[^1] + ".teil";
        var share = mp4 == null ? 1 : 0.5;
        try
        {
            Copy(video, original, p => progress?.Report(p * share), ct);
            if (mp4 != null)
                try { Convert(ffmpeg!, original, mp4, title, album, p => progress?.Report(share + p * (1 - share)), ct); }
                catch (IOException e)
                {
                    note = T($"MP4 ging nicht, gespeichert ist das Original. {e.Message}");
                    File.Delete(mp4);
                    if (mode == VideoMode.Mp4)
                    {
                        // Was von der CD kam, soll nicht verloren gehen.
                        files = [Path.ChangeExtension(files[0], extension)];
                        File.Copy(original, files[0] + ".teil", true);
                        File.Move(files[0] + ".teil", files[0], settings.ExistingFiles == ExistingFiles.Overwrite);
                        return new(files, note);
                    }
                    files = [files[0]];
                    mp4 = null;
                }
            if (mode != VideoMode.Mp4) File.Move(original, files[0], settings.ExistingFiles == ExistingFiles.Overwrite);
            if (mp4 != null) File.Move(mp4, files[^1], settings.ExistingFiles == ExistingFiles.Overwrite);
            return new(files, note);
        }
        finally
        {
            foreach (var rest in new[] { original, mp4 }.OfType<string>())
                try { File.Delete(rest); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private static void Copy(DiscVideo video, string to, Action<double> progress, CancellationToken ct)
    {
        using var from = new FileStream(video.Path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, FileOptions.SequentialScan);
        using var target = File.Create(to);
        var buffer = new byte[1 << 18];
        long done = 0;
        for (int n; (n = from.Read(buffer)) > 0;)
        {
            ct.ThrowIfCancellationRequested();
            target.Write(buffer, 0, n);
            progress(Math.Min(1, (done += n) / (double)Math.Max(1, video.Size)));
        }
    }

    // ---- Umwandeln ----

    internal sealed record Probe(string Video, string Audio, TimeSpan Length)
    {
        /// <summary>Diese Formate passen unverändert in eine MP4-Datei, die überall läuft.</summary>
        public bool KeepsVideo => Video.StartsWith("h264", StringComparison.Ordinal) && Video.Contains("yuv420p") && !Video.Contains("yuv420p10");
        public bool KeepsAudio => Audio == "" || Audio.StartsWith("aac", StringComparison.Ordinal) || Audio.StartsWith("mp3", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"Duration: (\d+):(\d+):(\d+(?:\.\d+)?)")] private static partial Regex DurationLine();
    [GeneratedRegex(@"Stream #0:\d+.*?: Video: (.+)")] private static partial Regex VideoLine();
    [GeneratedRegex(@"Stream #0:\d+.*?: Audio: (.+)")] private static partial Regex AudioLine();

    internal static Probe Parse(string text)
    {
        var d = DurationLine().Match(text);
        static double Number(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        return new(VideoLine().Match(text) is { Success: true } v ? v.Groups[1].Value : "", AudioLine().Match(text) is { Success: true } a ? a.Groups[1].Value : "",
            d.Success ? TimeSpan.FromSeconds(Number(d.Groups[1].Value) * 3600 + Number(d.Groups[2].Value) * 60 + Number(d.Groups[3].Value)) : TimeSpan.Zero);
    }

    private static void Convert(string ffmpeg, string from, string to, string title, AlbumInfo album, Action<double> progress, CancellationToken ct)
    {
        // Fremde Dateien dürfen ffmpeg nur auf sich selbst verweisen, nicht ins Netz.
        string[] input = ["-hide_banner", "-nostdin", "-protocol_whitelist", "file", "-i", from];
        var about = Parse(Run(ffmpeg, input, null, ct).Errors);
        if (about.Video == "") throw new IOException(T("In der Datei ist kein lesbares Video."));
        List<string> arguments = [.. input, "-y", "-map", "0:v:0", "-map", "0:a:0?", "-map_metadata", "-1"];
        arguments.AddRange(about.KeepsVideo ? ["-c:v", "copy"] : ["-vf", "yadif=deint=interlaced,scale=trunc(iw/2)*2:trunc(ih/2)*2", "-c:v", "libx264", "-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p"]);
        arguments.AddRange(about.KeepsAudio ? ["-c:a", "copy"] : ["-c:a", "aac", "-b:a", "192k"]);
        foreach (var (key, value) in new[] { ("title", title), ("artist", album.Artist), ("album", album.Title), ("date", album.Year) })
            if (value != "") arguments.AddRange(["-metadata", $"{key}={value}"]);
        arguments.AddRange(["-movflags", "+faststart", "-progress", "pipe:1", "-nostats", "-f", "mp4", to]);
        var (code, errors) = Run(ffmpeg, arguments, line =>
        {
            if (about.Length > TimeSpan.Zero && line.StartsWith("out_time_us=", StringComparison.Ordinal) && long.TryParse(line[12..], out var us)) progress(Math.Clamp(us / about.Length.TotalMicroseconds, 0, 1));
        }, ct);
        if (code != 0 || !File.Exists(to) || new FileInfo(to).Length == 0)
            throw new IOException(T($"ffmpeg meldet: {errors.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault() ?? "?"}"));
    }

    private static (int Code, string Errors) Run(string ffmpeg, IEnumerable<string> arguments, Action<string>? output, CancellationToken ct)
    {
        var start = new ProcessStartInfo(ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true, StandardErrorEncoding = Encoding.UTF8 };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        Process? process;
        try { process = Process.Start(start); }
        catch (System.ComponentModel.Win32Exception e) { throw new IOException(e.Message, e); }
        using var p = process!;
        var errors = new StringBuilder();
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (errors) if (errors.Length < 50_000) errors.AppendLine(e.Data); };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) output?.Invoke(e.Data); };
        p.BeginErrorReadLine();
        p.BeginOutputReadLine();
        using (ct.Register(() => { try { p.Kill(true); } catch (InvalidOperationException) { } })) p.WaitForExit();
        ct.ThrowIfCancellationRequested();
        lock (errors) return (p.ExitCode, errors.ToString());
    }

    // ---- Angaben zum Album ----

    /// <summary>Trägt das gespeicherte Video in die cd-info.json ein.</summary>
    public static void Add(string recordPath, string title, IReadOnlyList<string> files)
    {
        var record = AlbumRecord.Load(recordPath);
        var names = files.Select(f => Path.GetFileName(f)!).ToList();
        record.Videos = [.. (record.Videos ?? []).Where(v => !v.Files.Intersect(names, StringComparer.OrdinalIgnoreCase).Any()), new() { Title = title, Files = names }];
        record.Save(recordPath);
    }

    /// <summary>Nimmt die Videos mit in die Sammlung. Jede Kopie wird geprüft.</summary>
    /// <returns>Die neuen Dateien.</returns>
    internal static List<string> CopyAll(string recordPath, AlbumRecord to, string folder, CancellationToken ct)
    {
        var (from, made) = (Path.GetDirectoryName(recordPath)!, new List<string>());
        if (AlbumRecord.Load(recordPath).Videos is not { } videos || from.Equals(folder, StringComparison.OrdinalIgnoreCase)) return made;
        foreach (var v in videos)
            foreach (var name in v.Files.Where(f => File.Exists(Path.Combine(from, f))))
                if (Path.Combine(folder, name) is var target && !File.Exists(target)) { Importer.CopyVerified(Path.Combine(from, name), target, null, ct); made.Add(target); }
        to.Videos = [.. videos.Where(v => v.Files.Any(f => File.Exists(Path.Combine(folder, f))))];
        if (to.Videos.Count == 0) to.Videos = null;
        return made;
    }

    /// <summary>Zieht das Album in einen anderen Ordner, kommen seine Videos mit.</summary>
    internal static List<RecordedVideo>? Move(List<RecordedVideo>? videos, string from, string to)
    {
        if (videos == null || from.Equals(to, StringComparison.OrdinalIgnoreCase)) return videos;
        foreach (var v in videos)
            for (var i = 0; i < v.Files.Count; i++)
            {
                var (source, name) = (Path.Combine(from, v.Files[i]), v.Files[i]);
                if (!File.Exists(source)) continue;
                for (var n = 2; File.Exists(Path.Combine(to, name)); n++) name = $"{Path.GetFileNameWithoutExtension(v.Files[i])} ({n}){Path.GetExtension(name)}";
                File.Move(source, Path.Combine(to, name));
                v.Files[i] = name;
            }
        return videos;
    }
}
