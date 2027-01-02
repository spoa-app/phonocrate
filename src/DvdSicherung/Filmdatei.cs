using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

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
            var fluessig = format == Format.Mp4 && einstellungen is { Mp4Entflechten: true, Mp4FluessigeBewegung: true } && HatHalbbilder(inhalt, titel, abbruch);
            var vorhanden = format == Format.Mp4 && einstellungen.Mp4Originalton ? TonAmAnfang(inhalt, titel, abbruch) : [];
            var fehlertext = new Queue<string>();
            var dauer = TimeSpan.Zero;
            var ende = Ausfuehren(Argumente(titel, kapiteldatei, ziel, fluessig, vorhanden), inhalt, titel, gelesen,
                aus => { if (aus.StartsWith("out_time_us=") && long.TryParse(aus[12..], out var us)) dauer = TimeSpan.FromMicroseconds(us); },
                fehler => { fehlertext.Enqueue(fehler); if (fehlertext.Count > 5) fehlertext.Dequeue(); }, abbruch);
            if (ende != 0)
                throw new SicherungsFehler(T($"ffmpeg konnte Titel {titel.Nummer} nicht schreiben: {string.Join(" | ", fehlertext)}"));
            return dauer;
        }
        finally { File.Delete(kapiteldatei); }
    }

    /// <summary>Startet ffmpeg, gibt ihm die Daten des Titels und wartet auf das Ende.</summary>
    private int Ausfuehren(IEnumerable<string> argumente, DiscInhalt inhalt, VideoTitel titel, Action<long> gelesen, Action<string> ausgabe, Action<string> fehler, CancellationToken abbruch)
    {
        var start = new ProcessStartInfo(ffmpeg)
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in argumente) start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) fehler(e.Data); };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) ausgabe(e.Data); };
        p.BeginErrorReadLine();
        p.BeginOutputReadLine();
        try
        {
            Einspeisen(inhalt, titel, (puffer, n) =>
            {
                try { p.StandardInput.BaseStream.Write(puffer, 0, n); }
                catch (IOException) { throw new FfmpegBeendet(); }
                gelesen(n);
            }, abbruch);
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
        return p.ExitCode;
    }

    private const int Proben = 8, ProbeSektoren = 1536;

    /// <summary>
    /// Sieht sich Proben aus dem ganzen Titel an. Was auf der DVD angekreuzt ist, zählt nicht: Auch Kinofilme sind oft als Halbbilder gekennzeichnet.
    /// Echte Halbbilder haben immer dieselbe Reihenfolge. Für 60 Halbbilder umgerechnete Kinofilme wiederholen in zwei von fünf Bildern ein Halbbild, auch sie bleiben, wie sie sind.
    /// </summary>
    internal bool HatHalbbilder(DiscInhalt inhalt, VideoTitel titel, CancellationToken abbruch)
    {
        var gesamt = titel.Zellen.Sum(z => z.Bis - z.Von + 1);
        var proben = gesamt <= Proben * ProbeSektoren ? titel.Zellen
            : Enumerable.Range(0, Proben).SelectMany(i => Ausschnitt(titel.Zellen, (gesamt - ProbeSektoren) * i / (Proben - 1), ProbeSektoren)).ToList();
        long oben = 0, unten = 0, voll = 0, einmalig = 0, wiederholt = 0;
        try
        {
            Ausfuehren(["-hide_banner", "-nostats", "-f", "mpeg", "-i", "pipe:0", "-map", "0:v:0", "-vf", "idet", "-f", "null", "-"], inhalt, titel with { Zellen = proben }, _ => { }, _ => { },
                zeile =>
                {
                    if (Regex.Match(zeile, @"(Multi frame detection|Repeated Fields):\s*(?:TFF|Neither):\s*(\d+)\s*(?:BFF|Top):\s*(\d+)\s*(?:Progressive|Bottom):\s*(\d+)") is not { Success: true } m) return;
                    long Zahl(int i) => long.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
                    if (m.Groups[1].Value.StartsWith('M')) (oben, unten, voll) = (Zahl(2), Zahl(3), Zahl(4));
                    else (einmalig, wiederholt) = (Zahl(2), Zahl(3) + Zahl(4));
                }, abbruch);
        }
        // Unlesbares meldet erst die Sicherung selbst.
        catch (Exception e) when (e is IOException or SicherungsFehler) { return false; }
        return Math.Max(oben, unten) >= 10 && Math.Max(oben, unten) > 2 * (Math.Min(oben, unten) + voll) && wiederholt * 6 < einmalig + wiederholt;
    }

    internal static List<(long Von, long Bis)> Ausschnitt(IReadOnlyList<(long Von, long Bis)> zellen, long ab, long anzahl)
    {
        var liste = new List<(long, long)>();
        foreach (var (von, bis) in zellen)
        {
            var laenge = bis - von + 1;
            if (ab < laenge && anzahl > 0)
            {
                var n = Math.Min(anzahl, laenge - ab);
                liste.Add((von + ab, von + ab + n - 1));
                (ab, anzahl) = (0, anzahl - n);
            }
            else ab -= laenge;
            if (ab < 0) ab = 0;
        }
        return liste;
    }

    /// <summary>Welche der angekündigten Tonspuren gleich am Anfang Daten haben. Nur diese findet ffmpeg sicher.</summary>
    private static HashSet<int> TonAmAnfang(DiscInhalt inhalt, VideoTitel titel, CancellationToken abbruch)
    {
        var da = new HashSet<int>();
        try
        {
            Einspeisen(inhalt, titel with { Zellen = Ausschnitt(titel.Zellen, 0, 8192) }, (puffer, n) =>
            {
                for (var s = 0; s + Sektor.Groesse <= n; s += Sektor.Groesse)
                    if (Strom(puffer.AsSpan(s, Sektor.Groesse)) is { } id) da.Add(id);
            }, abbruch);
        }
        catch (Exception e) when (e is IOException or SicherungsFehler) { }
        return da;
    }

    /// <summary>Zu welchem Strom ein Sektor gehört, mit denselben Nummern wie in der Titelliste.</summary>
    private static int? Strom(ReadOnlySpan<byte> sektor)
    {
        if (!sektor.StartsWith((ReadOnlySpan<byte>)[0, 0, 1, 0xBA])) return null;
        var p = 14 + (sektor[13] & 7);
        if (!sektor[p..].StartsWith((ReadOnlySpan<byte>)[0, 0, 1])) return null;
        return sektor[p + 3] == 0xBD ? sektor[p + 9 + sektor[p + 8]] : 0x100 + sektor[p + 3];
    }

    // MP4 kann die Bild-Untertitel von DVDs nicht so speichern, dass übliche Player sie zeigen.
    private bool UntertitelUebernehmen => format == Format.Mkv && einstellungen.MkvUntertitel;

    private List<string> Argumente(VideoTitel t, string kapiteldatei, string ziel, bool fluessig, HashSet<int> vorhanden)
    {
        List<string> a = ["-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-y",
            "-fflags", "+genpts", "-probesize", "200M", "-analyzeduration", "200M", "-f", "mpeg", "-i", "pipe:0",
            "-f", "ffmetadata", "-i", kapiteldatei, "-map", "0:v:0"];
        // Spuren ohne Daten im Film fehlen in der Ausgabe, deshalb das Fragezeichen. Sie stehen am Ende, damit sie die Zählung der anderen nicht verschieben.
        // Zuerst kommt Stereo als AAC, das spielt jedes Gerät und jeder Browser. Das Original folgt als zweite Spur.
        var ton = (format == Format.Mp4 && einstellungen.Mp4Originalton
            ? t.Tonspuren.Where(s => vorhanden.Contains(s.StromId)).SelectMany(s => new[] { (Spur: s, Art: TonArt.Stereo), (Spur: s, Art: TonArt.Original) })
                .Concat(t.Tonspuren.Where(s => !vorhanden.Contains(s.StromId)).Select(s => (Spur: s, Art: TonArt.Umgewandelt)))
            : t.Tonspuren.Select(s => (Spur: s, Art: TonArt.Umgewandelt))).ToList();
        foreach (var (s, _) in ton) a.AddRange(["-map", $"0:i:0x{s.StromId:x}?"]);
        if (UntertitelUebernehmen)
            foreach (var s in t.Untertitel) a.AddRange(["-map", $"0:i:0x{s.StromId:x}?"]);
        a.AddRange(["-map_metadata", "-1", "-map_chapters", "1"]);
        for (var i = 0; i < ton.Count; i++)
            if (ton[i].Spur.Sprache is { } s) a.AddRange([$"-metadata:s:a:{i}", $"language={Sprachcode.Dreistellig(s)}"]);
        for (var i = 0; UntertitelUebernehmen && i < t.Untertitel.Count; i++)
            if (t.Untertitel[i].Sprache is { } s) a.AddRange([$"-metadata:s:s:{i}", $"language={Sprachcode.Dreistellig(s)}"]);
        if (format == Format.Mkv)
        {
            a.AddRange(["-c", "copy", .. einstellungen.MkvZusatzargumente, "-f", "matroska", ziel]);
            return a;
        }
        // Quadratische Bildpunkte, damit auch einfache Player das Seitenverhältnis richtig zeigen.
        var filter = "scale=trunc(iw*sar/2+0.5)*2:ih,setsar=1,format=yuv420p";
        // Ein Halbbild ergibt ein Bild: 50 statt 25 in der Sekunde.
        if (fluessig) filter = "bwdif=mode=send_field:deint=all," + filter;
        else if (einstellungen.Mp4Entflechten) filter = "bwdif=mode=send_frame:deint=interlaced," + filter;
        a.AddRange(["-vf", filter, "-c:v", einstellungen.Mp4VideoCodec, "-preset", einstellungen.Mp4Tempo,
            "-crf", einstellungen.Mp4Qualitaet.ToString(CultureInfo.InvariantCulture),
            "-c:a", "aac", "-b:a", $"{einstellungen.Mp4TonKbit}k"]);
        for (var i = 0; i < ton.Count; i++)
        {
            if (ton[i].Art == TonArt.Umgewandelt) continue;
            var original = ton[i].Art == TonArt.Original;
            // Unkomprimierten Ton (LPCM) spielt in MP4 kaum ein Gerät. ALAC verkleinert ihn ohne Verlust.
            a.AddRange(original ? [$"-c:a:{i}", ton[i].Spur.StromId is >= 0xA0 and <= 0xA7 ? "alac" : "copy"] : [$"-ac:a:{i}", "2"]);
            a.AddRange([$"-metadata:s:a:{i}", $"handler_name={(original ? "Original" : "Stereo")}", $"-disposition:a:{i}", i == 0 ? "default" : "0"]);
        }
        a.AddRange([
            // Das Verzeichnis am Dateianfang erlaubt das Abspielen, bevor alles geladen ist.
            "-movflags", "+faststart", .. einstellungen.Mp4Zusatzargumente, "-f", "mp4", ziel]);
        return a;
    }

    private enum TonArt { Umgewandelt, Stereo, Original }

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

    private static void Einspeisen(DiscInhalt inhalt, VideoTitel titel, Action<byte[], int> nehmen, CancellationToken abbruch)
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
                        nehmen(puffer, n);
                        position += n;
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
