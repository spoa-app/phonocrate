using System.Diagnostics;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>Umgang mit alten Dateien, die schon verlustbehaftet, aber kein MP3 sind.</summary>
public enum LossyImport { Keep, Mp3 }

public static class AudioFormats
{
    /// <summary>Diese Formate dürfen in der Sammlung liegen.</summary>
    public static readonly string[] Stored = [".flac", ".mp3", ".m4a", ".m4b", ".ogg", ".wma"];
    /// <summary>Diese Formate kann das Programm einlesen und umwandeln.</summary>
    public static readonly string[] Readable = [.. Stored, ".aac", ".opus", ".mpc", ".wav", ".aif", ".aiff", ".aifc", ".ape", ".wv", ".dsf"];
    /// <summary>Musik, die auch mit ffmpeg nicht übernommen wird: kopiergeschützt oder ohne lesbare Tags.</summary>
    public static readonly string[] Unsupported = [".m4p", ".dff", ".tta", ".tak", ".ra", ".mid"];

    /// <summary>Verlustfrei nach Endung. Bei M4A, M4B und WMA entscheidet der Codec.</summary>
    public static bool IsLossless(string extension, string codec) =>
        extension is ".flac" or ".wav" or ".aif" or ".aiff" or ".aifc" or ".ape" or ".wv" or ".dsf"
        || extension is ".m4a" or ".m4b" or ".wma" && (codec.Contains("lossless", StringComparison.OrdinalIgnoreCase) || codec.Contains("alac", StringComparison.OrdinalIgnoreCase));

    /// <summary>Verlustfreies wird zu FLAC. Ein zweites verlustbehaftetes Kodieren kostet Klang und geschieht nur, wenn nötig oder gewünscht.</summary>
    public static string TargetFor(string extension, bool lossless, LossyImport lossy) =>
        // In einem Hörbuch stecken Kapitelmarken, die beim Umwandeln verloren gingen.
        extension == ".m4b" ? ".m4b" : lossless ? ".flac" : lossy == LossyImport.Mp3 ? ".mp3" : extension switch { ".m4a" or ".ogg" or ".wma" => extension, ".aac" => ".m4a", _ => ".mp3" };
}

/// <summary>Wandelt alte Dateien mit dem kostenlosen Programm ffmpeg um.</summary>
public sealed class Converter(string ffmpeg)
{
    private static string Run(string ffmpeg, IEnumerable<string> arguments, CancellationToken ct)
    {
        using var p = new Process { StartInfo = new ProcessStartInfo(ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
        foreach (var a in arguments) p.StartInfo.ArgumentList.Add(a);
        var errors = new StringBuilder();
        p.ErrorDataReceived += (_, e) => { if (e.Data != null && errors.Length < 2000) errors.AppendLine(e.Data); };
        p.Start();
        p.BeginErrorReadLine();
        using (ct.Register(() => { try { p.Kill(true); } catch (InvalidOperationException) { } }))
        {
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            ct.ThrowIfCancellationRequested();
            return p.ExitCode == 0 ? output : throw new IOException(T($"ffmpeg meldet: {errors.ToString().Trim().Split('\n').LastOrDefault(l => l.Trim() != "")?.Trim()}"));
        }
    }

    /// <param name="bits">Auflösung der Quelle, für FLAC höchstens 24.</param>
    public void Convert(string from, string to, int bits, Settings s, CancellationToken ct)
    {
        // Ab dem ersten Fehler abbrechen, damit aus einer beschädigten Datei keine scheinbar heile wird.
        string[] input = ["-v", "error", "-nostdin", "-xerror", "-i", from, "-map", "0:a:0", "-map_metadata", "0"];
        var dsd = from.EndsWith(".dsf", StringComparison.OrdinalIgnoreCase);
        var target = Path.GetExtension(to).ToLowerInvariant();
        string[] output = target switch
        {
            ".flac" => ["-c:a", "flac", "-compression_level", s.FlacCompression.ToString(), .. bits == 16 && !dsd ? new[] { "-sample_fmt", "s16" } : ["-sample_fmt", "s32", "-bits_per_raw_sample", "24"], .. dsd ? new[] { "-ar", "88200" } : []],
            ".m4a" => ["-c:a", "copy"],
            _ => ["-c:a", "libmp3lame", "-ac", "2", .. s.Mp3Mode == Mp3Mode.Cbr ? new[] { "-b:a", $"{s.Mp3Bitrate}k" } : ["-q:a", s.Mp3VbrQuality.ToString()]],
        };
        Run(ffmpeg, [.. input, .. output, "-y", to], ct);
        // Eine verlustfreie Umwandlung muss auf das Bit genau dieselben Töne ergeben.
        if (target == ".flac" && !dsd && bits is 16 or 24)
            if (Hash(from) != Hash(to)) throw new IOException(T($"{Path.GetFileName(from)} ließ sich nicht verlustfrei umwandeln."));

        string Hash(string path) => Run(ffmpeg, ["-v", "error", "-nostdin", "-i", path, "-map", "0:a:0", "-c:a", bits == 16 ? "pcm_s16le" : "pcm_s24le", "-f", "md5", "-"], ct).Trim();
    }
}
