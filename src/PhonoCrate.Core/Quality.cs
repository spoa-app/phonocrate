using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

/// <summary>Von schlecht nach gut.</summary>
public enum QualityGrade { Weak, Good, VeryGood, Lossless, Confirmed }

/// <summary>
/// Was sich über den Klang einer Datei aus ihren technischen Angaben sagen lässt.
/// Ob eine FLAC-Datei früher einmal ein MP3 war, steht nicht darin. Sicher ist die Herkunft nur bei bestätigten Kopien von einer CD.
/// </summary>
/// <param name="Bitrate">In kBit pro Sekunde.</param>
/// <param name="Confirmed">Andere haben von derselben CD dieselben Daten gelesen.</param>
public sealed record Quality(string Format, bool Lossless, int Bitrate, int SampleRate, int Bits, int Channels, bool Confirmed)
{
    /// <summary>Ab dieser Bitrate ist bei Stereo kaum noch ein Unterschied zum Original zu hören. Neuere Verfahren brauchen weniger.</summary>
    private int Transparent => Format switch { "OPUS" => 130, "M4A" or "M4B" or "AAC" or "OGG" => 180, _ => 220 };

    /// <summary>Bitrate im Verhältnis zu dem, was dieses Format für sehr guten Klang braucht. Macht verschiedene Formate vergleichbar.</summary>
    private double Score => Bitrate * (Channels == 1 ? 1.7 : 1) / Transparent * (SampleRate is > 0 and < 32000 ? 0.5 : 1);

    [JsonIgnore] public QualityGrade Grade => Lossless ? Confirmed ? QualityGrade.Confirmed : QualityGrade.Lossless : Score >= 1 ? QualityGrade.VeryGood : Score >= 0.7 ? QualityGrade.Good : QualityGrade.Weak;
    [JsonIgnore] public string Name => NameOf(Grade);

    /// <summary>Zum Beispiel „FLAC, 16 Bit, 44,1 kHz“ oder „MP3, 192 kBit/s“.</summary>
    [JsonIgnore] public string Facts => !Lossless ? Bitrate > 0 ? T($"{Format}, {Bitrate} kBit/s") : Format : Bits > 0 && SampleRate > 0 ? T($"{Format}, {Bits} Bit, {SampleRate / 1000.0:0.#} kHz") : Format;
    [JsonIgnore] public string Description => $"{Name} ({Facts})";

    public static string NameOf(QualityGrade g) => g switch
    {
        QualityGrade.Confirmed => T("bestätigtes Original"), QualityGrade.Lossless => T("verlustfrei"), QualityGrade.VeryGood => T("sehr gut"), QualityGrade.Good => T("gut"), _ => T("schwach"),
    };

    /// <summary>Lohnt es sich, die andere Fassung durch diese zu ersetzen? Kleine Unterschiede zählen nicht.</summary>
    public bool IsClearlyBetterThan(Quality other)
    {
        if (Lossless != other.Lossless) return Lossless;
        if (!Lossless) return Score >= other.Score * 1.2;
        // Eine bestätigte CD-Kopie ist mehr wert als eine Datei unbekannter Herkunft, auch wenn die mehr Bits hat.
        if (Confirmed != other.Confirmed) return Confirmed;
        return Bits >= other.Bits && SampleRate >= other.SampleRate && (Bits > other.Bits || SampleRate > other.SampleRate);
    }

    /// <summary>Ein Album ist so gut wie sein schwächster Titel, die Bitrate ist der Durchschnitt.</summary>
    public static Quality? OfAlbum(IEnumerable<Quality> tracks)
    {
        var all = tracks.ToList();
        if (all.MinBy(q => (q.Grade, q.Score)) is not { } worst) return null;
        if (worst.Lossless) return worst;
        var same = all.Where(q => q.Format == worst.Format && q.Grade == worst.Grade).ToList();
        return worst with { Bitrate = (int)Math.Round(same.Average(q => q.Bitrate)) };
    }

    /// <summary>Liest nur den Kopf der Datei. Null, wenn sie nicht lesbar ist.</summary>
    public static Quality? Read(string path, bool confirmed = false)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        try
        {
            if (extension == ".flac" && FlacInfo.Read(path) is { } f) return new("FLAC", true, 0, f.SampleRate, f.Bits, f.Channels, confirmed);
            using var file = TagLib.File.Create(path, "taglib/" + extension[1..], TagLib.ReadStyle.Average);
            return file.Properties is { } p ? From(extension, p, confirmed) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException
                                      or ArgumentException or IndexOutOfRangeException or OverflowException or NullReferenceException) { return null; }
    }

    internal static Quality From(string extension, TagLib.Properties p, bool confirmed = false)
    {
        var lossless = AudioFormats.IsLossless(extension, string.Join(' ', p.Codecs.Where(c => c != null).Select(c => c.Description)));
        return new(extension[1..].ToUpperInvariant(), lossless, p.AudioBitrate, p.AudioSampleRate, p.BitsPerSample, p.AudioChannels, lossless && confirmed);
    }
}

/// <summary>Bessere Dateien für Titel, die schon in der Sammlung stehen.</summary>
/// <param name="Tracks">Nummer in der Quelle und Nummer im vorhandenen Album. Nur diese Titel werden ersetzt.</param>
public sealed record Replacement(CollectionItem Item, IReadOnlyDictionary<int, int> Tracks);
