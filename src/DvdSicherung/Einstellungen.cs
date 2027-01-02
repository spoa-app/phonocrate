using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace DvdSicherung;

public enum Format { Iso, Ordner, Mp4, Mkv }
public enum BeiVorhandenemOrdner { Nummerieren, Ueberschreiben, Abbrechen, Fragen }
public enum BeiBereitsGesicherterDisc { Ueberspringen, ErneutSichern, Fragen }
public enum BeiLesefehler { Abbrechen, Auffuellen }
public enum Auswerfen { Nie, NachErfolg, Immer }

public sealed class Einstellungen
{
    /// <summary>Überwachte Laufwerke, zum Beispiel "E:". Leer bedeutet alle.</summary>
    public List<string> Laufwerke { get; set; } = [];
    /// <summary>In der Oberfläche: neue DVDs sofort sichern oder erst auf Knopfdruck.</summary>
    public bool AutomatischSichern { get; set; } = true;
    public double AbfrageSekunden { get; set; } = 2;
    /// <summary>So lange darf beim Einlesen nichts mehr von der Disc kommen.</summary>
    public double EinlesenSekunden { get; set; } = 60;

    public string Zielordner { get; set; } = OperatingSystem.IsWindows() ? @"%USERPROFILE%\Videos\DVD-Sicherungen" : "DVD-Sicherungen";
    public string Ordnermuster { get; set; } = "{label}";
    public string Dateimuster { get; set; } = "{label}";
    public string Titelmuster { get; set; } = "{label} - Titel {titel}";

    public List<Format> FormateVideoDvd { get; set; } = [Format.Mp4];
    public List<Format> FormateDatenDvd { get; set; } = [Format.Iso];

    public BeiVorhandenemOrdner BeiVorhandenemOrdner { get; set; }
    public BeiBereitsGesicherterDisc BeiBereitsGesicherterDisc { get; set; }
    public BeiLesefehler BeiLesefehler { get; set; }
    public int LesefehlerWiederholungen { get; set; } = 3;

    public bool NachpruefenNachSchreiben { get; set; } = true;
    public bool PruefsummeSpeichern { get; set; } = true;
    public Auswerfen Auswerfen { get; set; } = Auswerfen.NachErfolg;
    public string Protokolldatei { get; set; } = "";

    public string FfmpegPfad { get; set; } = "ffmpeg";
    public int FilmMindestlaengeSekunden { get; set; } = 120;

    /// <summary>Qualität des MP4-Bilds (CRF): kleiner ist besser und größer. Üblich sind 17 bis 24.</summary>
    public int Mp4Qualitaet { get; set; } = 19;
    /// <summary>Gründlichkeit der Kompression, zum Beispiel "fast", "medium" oder "slow".</summary>
    public string Mp4Tempo { get; set; } = "slow";
    public string Mp4VideoCodec { get; set; } = "libx264";
    public int Mp4TonKbit { get; set; } = 256;
    /// <summary>Entfernt die Streifen, die Fernsehmaterial auf Computerbildschirmen zeigt.</summary>
    public bool Mp4Entflechten { get; set; } = true;
    /// <summary>Macht aus jedem Halbbild ein Bild, also 50 statt 25 in der Sekunde. Gilt nur, wenn wirklich Halbbilder auf der DVD sind.</summary>
    public bool Mp4FluessigeBewegung { get; set; } = true;
    /// <summary>Übernimmt den Ton der DVD unverändert als zweite Spur neben Stereo.</summary>
    public bool Mp4Originalton { get; set; } = true;
    public List<string> Mp4Zusatzargumente { get; set; } = [];

    public bool MkvUntertitel { get; set; } = true;
    public List<string> MkvZusatzargumente { get; set; } = [];

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false) },
    };

    public string AlsJson() => JsonSerializer.Serialize(this, Json);

    public static Einstellungen Laden(string pfad)
    {
        if (!File.Exists(pfad)) return new Einstellungen();
        return AusJson(File.ReadAllText(pfad), pfad);
    }

    public void Speichern(string pfad)
    {
        Pruefen();
        PhonoCrate.Core.SafeFile.Write(pfad, AlsJson() + Environment.NewLine);
    }

    public Einstellungen Kopie() => JsonSerializer.Deserialize<Einstellungen>(AlsJson(), Json)!;

    /// <summary>Der Zielordner als vollständiger Pfad.</summary>
    public string ZielordnerPfad() => Path.GetFullPath(Environment.ExpandEnvironmentVariables(Zielordner));

    /// <summary>Gibt eine Kopie mit einem geänderten Wert zurück. Listen werden mit Komma getrennt.</summary>
    public Einstellungen Mit(string name, string wert)
    {
        var objekt = JsonNode.Parse(AlsJson())!.AsObject();
        var schluessel = objekt.Select(p => p.Key).FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new SicherungsFehler(T($"Die Einstellung \"{name}\" gibt es nicht. Vorhanden sind: {string.Join(", ", objekt.Select(p => p.Key))}"));
        objekt[schluessel] = objekt[schluessel]!.GetValueKind() switch
        {
            JsonValueKind.Array => new JsonArray(wert.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(t => (JsonNode)JsonValue.Create(t)).ToArray()),
            JsonValueKind.True or JsonValueKind.False => wert.ToLowerInvariant() switch
            {
                "ja" or "true" => true,
                "nein" or "false" => false,
                _ => throw new SicherungsFehler(T($"\"{schluessel}\" erwartet ja oder nein, nicht \"{wert}\".")),
            },
            JsonValueKind.Number => double.TryParse(wert.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var zahl)
                ? (zahl == Math.Floor(zahl) && Math.Abs(zahl) < int.MaxValue ? JsonValue.Create((int)zahl) : JsonValue.Create(zahl))
                : throw new SicherungsFehler(T($"\"{schluessel}\" erwartet eine Zahl, nicht \"{wert}\".")),
            _ => wert,
        };
        return AusJson(objekt.ToJsonString(), $"{schluessel}={wert}");
    }

    private static Einstellungen AusJson(string text, string herkunft)
    {
        try
        {
            var e = JsonSerializer.Deserialize<Einstellungen>(text, Json) ?? throw new JsonException("leer");
            e.Pruefen();
            return e;
        }
        catch (JsonException e)
        {
            throw new SicherungsFehler(T($"Ungültige Einstellung in \"{herkunft}\"{(e.Path is { } p ? T($" bei {p}") : "")}: {e.Message}"), e);
        }
    }

    public void Pruefen()
    {
        static void Verlange(bool ok, string meldung) { if (!ok) throw new SicherungsFehler(T("Einstellungen: ") + meldung); }
        Verlange(AbfrageSekunden is >= 0.2 and <= 3600, T("AbfrageSekunden muss zwischen 0,2 und 3600 liegen."));
        Verlange(EinlesenSekunden is >= 1 and <= 3600, T("EinlesenSekunden muss zwischen 1 und 3600 liegen."));
        Verlange(Zielordner.Trim() != "", T("Zielordner darf nicht leer sein."));
        Verlange(FormateVideoDvd.Count > 0 && FormateDatenDvd.Count > 0, T("Für Video- und Daten-DVDs muss je mindestens ein Format gewählt sein."));
        Verlange(!FormateDatenDvd.Any(f => f is Format.Mp4 or Format.Mkv), T("Mp4 und Mkv gibt es nur für Video-DVDs, nicht in FormateDatenDvd."));
        Verlange(LesefehlerWiederholungen is >= 0 and <= 100, T("LesefehlerWiederholungen muss zwischen 0 und 100 liegen."));
        Verlange(FilmMindestlaengeSekunden >= 0, T("FilmMindestlaengeSekunden darf nicht negativ sein."));
        Verlange(Mp4Qualitaet is >= 0 and <= 51, T("Mp4Qualitaet muss zwischen 0 und 51 liegen."));
        Verlange(Mp4TonKbit is >= 64 and <= 640, T("Mp4TonKbit muss zwischen 64 und 640 liegen."));
        Verlange(Titelmuster.Contains("{titel}"), T("Titelmuster muss {titel} enthalten, sonst überschreiben sich die Filme."));
        Namensmuster.Pruefen(nameof(Ordnermuster), Ordnermuster, false);
        Namensmuster.Pruefen(nameof(Dateimuster), Dateimuster, false);
        Namensmuster.Pruefen(nameof(Titelmuster), Titelmuster, true);
    }
}

/// <summary>Setzt Platzhalter ein und macht daraus gültige Windows-Namen.</summary>
public static class Namensmuster
{
    private static readonly string[] Allgemein = ["label", "art", "datum", "zeit"];
    private static readonly string[] NurTitel = ["titel", "dauer"];
    private static readonly HashSet<string> Reserviert = new(
        new[] { "CON", "PRN", "AUX", "NUL" }.Concat(Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })),
        StringComparer.OrdinalIgnoreCase);

    public static void Pruefen(string einstellung, string muster, bool fuerTitel)
    {
        if (muster.Trim() == "") throw new SicherungsFehler(T($"Einstellungen: {einstellung} darf nicht leer sein."));
        var erlaubt = fuerTitel ? Allgemein.Concat(NurTitel).ToArray() : Allgemein;
        Einsetzen(muster, name => erlaubt.Contains(name) ? "x" : throw new SicherungsFehler(
            T($"Einstellungen: {einstellung} enthält den unbekannten Platzhalter {{{name}}}. Erlaubt sind: {string.Join(", ", erlaubt.Select(a => $"{{{a}}}"))}")));
    }

    public static string Anwenden(string muster, IReadOnlyDictionary<string, string> werte) =>
        Bereinigen(Einsetzen(muster, name => werte[name]));

    /// <summary>Wie Anwenden, aber \ und / im Muster selbst legen Unterordner an.</summary>
    public static string AnwendenAlsPfad(string muster, IReadOnlyDictionary<string, string> werte) =>
        Path.Combine(muster.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries).Select(t => Anwenden(t, werte)).ToArray());

    public static string Bereinigen(string name)
    {
        var sauber = new string(name.Select(c => c < 32 || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.', ' ');
        if (sauber.Length > 120) sauber = sauber[..120].TrimEnd('.', ' ');
        if (sauber == "") return "_";
        return Reserviert.Contains(sauber.Split('.')[0].TrimEnd()) ? "_" + sauber : sauber;
    }

    private static string Einsetzen(string muster, Func<string, string> wert) =>
        System.Text.RegularExpressions.Regex.Replace(muster, @"\{([^{}]*)\}", m => wert(m.Groups[1].Value));
}
