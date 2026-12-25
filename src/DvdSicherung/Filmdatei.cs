using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DvdSicherung;

/// <summary>Schreibt einen Titel einer Video-DVD mit ffmpeg als MP4 (komprimiert) oder MKV (Original unverändert).</summary>
internal sealed class Filmdatei(Einstellungen einstellungen, Format format, string ffmpeg)
{
    /// <summary>Gibt die Länge der geschriebenen Datei zurück.</summary>
    public TimeSpan Schreiben(DiscInhalt inhalt, VideoTitel titel, string ziel, Action<long> gelesen, CancellationToken abbruch)
    {
        var kapiteldatei = ziel + ".kapitel";
        File.WriteAllText(kapiteldatei, Kapitel(titel));
        try
        {
            var start = new ProcessStartInfo(ffmpeg)
            {
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                StandardErrorEncoding = Encoding.UTF8,
            };
            foreach (var a in Argumente(titel, kapiteldatei, ziel)) start.ArgumentList.Add(a);
            using var p = Process.Start(start)!;
            var fehlertext = new Queue<string>();
            p.ErrorDataReceived += (_, e) =>
            {
                if (string.IsNullOrWhiteSpace(e.Data)) return;
                lock (fehlertext) { fehlertext.Enqueue(e.Data); if (fehlertext.Count > 5) fehlertext.Dequeue(); }
            };
            var dauer = TimeSpan.Zero;
            p.OutputDataReceived += (_, e) =>
            {
                if (e.Data?.StartsWith("out_time_us=") == true && long.TryParse(e.Data[12..], out var us)) dauer = TimeSpan.FromMicroseconds(us);
            };
            p.BeginErrorReadLine();
            p.BeginOutputReadLine();
            try
            {
                Einspeisen(inhalt, titel, p.StandardInput.BaseStream, gelesen, abbruch);
                p.StandardInput.Close();
            }
            catch (FfmpegBeendet) { /* ffmpeg hat selbst aufgehört, der Grund steht im Fehlertext. */ }
            catch
            {
                p.Kill(entireProcessTree: true);
                p.WaitForExit();
                throw;
            }
            p.WaitForExit();
            if (p.ExitCode != 0)
                throw new SicherungsFehler(T($"ffmpeg konnte Titel {titel.Nummer} nicht schreiben: {string.Join(" | ", fehlertext)}"));
            return dauer;
        }
        finally { File.Delete(kapiteldatei); }
    }

    // MP4 kann die Bild-Untertitel von DVDs nicht so speichern, dass übliche Player sie zeigen.
    private bool UntertitelUebernehmen => format == Format.Mkv && einstellungen.MkvUntertitel;

    private List<string> Argumente(VideoTitel t, string kapiteldatei, string ziel)
    {
        List<string> a = ["-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-y",
            "-fflags", "+genpts", "-probesize", "200M", "-analyzeduration", "200M", "-f", "mpeg", "-i", "pipe:0",
            "-f", "ffmetadata", "-i", kapiteldatei, "-map", "0:v:0"];
        // Spuren ohne Daten im Film fehlen in der Ausgabe, deshalb das Fragezeichen.
        foreach (var s in t.Tonspuren) a.AddRange(["-map", $"0:i:0x{s.StromId:x}?"]);
        if (UntertitelUebernehmen)
            foreach (var s in t.Untertitel) a.AddRange(["-map", $"0:i:0x{s.StromId:x}?"]);
        a.AddRange(["-map_metadata", "-1", "-map_chapters", "1"]);
        for (var i = 0; i < t.Tonspuren.Count; i++)
            if (t.Tonspuren[i].Sprache is { } s) a.AddRange([$"-metadata:s:a:{i}", $"language={Sprachcode.Dreistellig(s)}"]);
        for (var i = 0; UntertitelUebernehmen && i < t.Untertitel.Count; i++)
            if (t.Untertitel[i].Sprache is { } s) a.AddRange([$"-metadata:s:s:{i}", $"language={Sprachcode.Dreistellig(s)}"]);
        if (format == Format.Mkv)
        {
            a.AddRange(["-c", "copy", .. einstellungen.MkvZusatzargumente, "-f", "matroska", ziel]);
            return a;
        }
        // Quadratische Bildpunkte, damit auch einfache Player das Seitenverhältnis richtig zeigen.
        var filter = "scale=trunc(iw*sar/2+0.5)*2:ih,setsar=1,format=yuv420p";
        if (einstellungen.Mp4Entflechten) filter = "bwdif=mode=send_frame:deint=interlaced," + filter;
        a.AddRange(["-vf", filter, "-c:v", einstellungen.Mp4VideoCodec, "-preset", einstellungen.Mp4Tempo,
            "-crf", einstellungen.Mp4Qualitaet.ToString(CultureInfo.InvariantCulture),
            "-c:a", "aac", "-b:a", $"{einstellungen.Mp4TonKbit}k",
            // Das Verzeichnis am Dateianfang erlaubt das Abspielen, bevor alles geladen ist.
            "-movflags", "+faststart", .. einstellungen.Mp4Zusatzargumente, "-f", "mp4", ziel]);
        return a;
    }

    private static string Kapitel(VideoTitel t)
    {
        var text = new StringBuilder(";FFMETADATA1\n");
        for (var i = 0; i < t.Kapitel.Count; i++)
        {
            var ende = i + 1 < t.Kapitel.Count ? t.Kapitel[i + 1] : t.Dauer;
            text.Append(CultureInfo.InvariantCulture, $"[CHAPTER]\nTIMEBASE=1/1000\nSTART={(long)t.Kapitel[i].TotalMilliseconds}\nEND={(long)ende.TotalMilliseconds}\ntitle={T($"Kapitel {i + 1}")}\n");
        }
        return text.ToString();
    }

    private sealed class FfmpegBeendet : Exception;

    private static void Einspeisen(DiscInhalt inhalt, VideoTitel titel, Stream ziel, Action<long> gelesen, CancellationToken abbruch)
    {
        // Ein Film liegt in bis zu neun VOB-Dateien, die zusammen einen durchgehenden Bereich bilden.
        var teile = Enumerable.Range(1, 9).Select(i => inhalt.Finde($"VIDEO_TS/VTS_{titel.Titelsatz:00}_{i}.VOB")).OfType<DiscDatei>().ToList();
        var puffer = new byte[128 * Sektor.Groesse];
        foreach (var (von, bis) in titel.Zellen)
        {
            long position = von * Sektor.Groesse, ende = (bis + 1) * Sektor.Groesse, beginn = 0;
            foreach (var teil in teile)
            {
                if (position < beginn + teil.Groesse && position < ende)
                {
                    using var strom = inhalt.Oeffnen(teil);
                    strom.Position = position - beginn;
                    while (position < Math.Min(ende, beginn + teil.Groesse))
                    {
                        abbruch.ThrowIfCancellationRequested();
                        var n = (int)Math.Min(puffer.Length, Math.Min(ende, beginn + teil.Groesse) - position);
                        strom.ReadExactly(puffer, 0, n);
                        for (var s = 0; s < n; s += Sektor.Groesse)
                            if (Kopierschutz.IstVerschluesselt(puffer.AsSpan(s, Math.Min(Sektor.Groesse, n - s))))
                                throw new KopierschutzGefunden();
                        try { ziel.Write(puffer, 0, n); }
                        catch (IOException) { throw new FfmpegBeendet(); }
                        position += n;
                        gelesen(n);
                    }
                }
                beginn += teil.Groesse;
            }
            if (position < ende) throw new SicherungsFehler(T($"Titel {titel.Nummer} verweist auf Daten, die auf der Disc fehlen."));
        }
    }
}

internal sealed class KopierschutzGefunden : Exception;

internal static class Sprachcode
{
    /// <summary>MP4 speichert nur dreistellige Sprachkürzel; DVDs haben zweistellige.</summary>
    public static string Dreistellig(string kurz) => kurz switch
    {
        "de" => "ger", "en" => "eng", "fr" => "fre", "it" => "ita", "es" => "spa", "nl" => "dut", "pt" => "por",
        "pl" => "pol", "cs" => "cze", "sk" => "slo", "hu" => "hun", "tr" => "tur", "ru" => "rus", "uk" => "ukr",
        "da" => "dan", "sv" => "swe", "no" => "nor", "fi" => "fin", "is" => "ice", "el" => "gre", "ro" => "rum",
        "bg" => "bul", "hr" => "hrv", "sr" => "srp", "sl" => "slv", "et" => "est", "lv" => "lav", "lt" => "lit",
        "ja" => "jpn", "zh" => "chi", "ko" => "kor", "ar" => "ara", "he" or "iw" => "heb", "hi" => "hin", "th" => "tha",
        _ => "und",
    };
}
