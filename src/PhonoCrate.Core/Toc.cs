using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.Core;

/// <param name="Offset">Absolute Startposition in Sektoren, einschließlich der 150 Sektoren Vorlauf.</param>
/// <param name="Emphasis">Laut Inhaltsverzeichnis mit angehobenen Höhen aufgenommen. Manche CDs sagen es nur in den Daten selbst.</param>
public sealed record TocTrack(int Number, int Offset, bool IsAudio, bool Emphasis = false)
{
    /// <summary>Titel 0 ist Musik vor dem ersten Lied, zu der man auf alten Playern nur mit Zurückspulen kommt.</summary>
    public const int HiddenNumber = 0;
    public static string NameOf(int number) => number == HiddenNumber ? T("Versteckter Titel") : T($"Titel {number:00}");
}

/// <summary>Inhaltsverzeichnis einer CD samt der daraus berechneten Kennungen.</summary>
public sealed class Toc
{
    public const int SectorsPerSecond = 75;
    /// <summary>Abstand zwischen Audio- und Datenteil bei Enhanced CDs (Lead-out, Lead-in, Vorlauf).</summary>
    private const int SessionGap = 11400;

    /// <summary>Die Titel aus dem Inhaltsverzeichnis. Nur sie zählen für die Kennungen.</summary>
    public IReadOnlyList<TocTrack> Tracks { get; }
    /// <summary>Musik vor dem ersten Lied, falls es dort welche gibt.</summary>
    public TocTrack? Hidden { get; }
    public int LeadOut { get; }

    public Toc(IEnumerable<TocTrack> tracks, int leadOut)
    {
        var all = tracks.OrderBy(t => t.Number).ToList();
        Hidden = all.FirstOrDefault(t => t.Number == TocTrack.HiddenNumber);
        Tracks = all.Where(t => t.Number != TocTrack.HiddenNumber).ToArray();
        LeadOut = leadOut;
        if (Tracks.Count == 0) throw new ArgumentException(T("Inhaltsverzeichnis ohne Titel."));
    }

    public IEnumerable<TocTrack> AudioTracks => Tracks.Where(t => t.IsAudio);
    /// <summary>Alle Titel samt dem versteckten.</summary>
    public IEnumerable<TocTrack> AllTracks => Hidden == null ? Tracks : Tracks.Prepend(Hidden);
    public IEnumerable<TocTrack> AllAudio => AllTracks.Where(t => t.IsAudio);

    /// <summary>Sektoren vor dem ersten Lied, ohne den üblichen Vorlauf.</summary>
    public int SectorsBefore => Tracks[0] is { IsAudio: true, Number: 1 } first ? first.Offset - 150 : 0;
    /// <summary>Vor dem ersten Lied ist Platz, aber dort war nichts zu hören.</summary>
    public bool SilentBefore { get; init; }
    public Toc WithHidden(TocTrack? hidden) => hidden == null ? this : new(Tracks.Prepend(hidden), LeadOut);
    /// <summary>Endet die CD laut Verzeichnis, bevor ihr letzter Titel beginnt, oder stehen die Titel nicht der Reihe nach? Das kommt bei CDs mit Kopierschutz vor. Sie werden nur gemeldet, nie gelesen.</summary>
    public bool IsContradictory => LeadOut <= Tracks[^1].Offset || Tracks.Zip(Tracks.Skip(1)).Any(p => p.Second.Offset <= p.First.Offset);
    public static string ContradictoryText => T("Diese CD lässt sich nicht einlesen. Laut ihrem Inhaltsverzeichnis endet sie, bevor der letzte Titel beginnt. So sehen CDs mit Kopierschutz aus, die es ab dem Jahr 2000 gab. Das Programm umgeht keinen Kopierschutz.");

    public bool HasAudio => Tracks.Any(t => t.IsAudio);

    /// <summary>Alle Titel ohne die Datentitel am Ende. So rechnet auch MusicBrainz.</summary>
    private int MusicTrackCount
    {
        get
        {
            var n = Tracks.Count;
            while (n > 1 && !Tracks[n - 1].IsAudio) n--;
            return n;
        }
    }

    private int MusicLeadOut =>
        MusicTrackCount < Tracks.Count ? Tracks[MusicTrackCount].Offset - SessionGap : LeadOut;

    public int EndOf(TocTrack track)
    {
        var i = Tracks.ToList().IndexOf(track);
        return i + 1 >= MusicTrackCount ? MusicLeadOut : Tracks[i + 1].Offset;
    }

    public int SectorsOf(TocTrack track) => EndOf(track) - track.Offset;
    public TimeSpan LengthOf(TocTrack track) => TimeSpan.FromSeconds(SectorsOf(track) / (double)SectorsPerSecond);

    public string MusicBrainzId
    {
        get
        {
            var n = MusicTrackCount;
            var s = new StringBuilder();
            s.Append(Tracks[0].Number.ToString("X2")).Append(Tracks[n - 1].Number.ToString("X2"));
            s.Append(MusicLeadOut.ToString("X8"));
            for (var i = 1; i <= 99; i++)
                s.Append((Tracks.Take(n).FirstOrDefault(t => t.Number == i)?.Offset ?? 0).ToString("X8"));
            var hash = SHA1.HashData(Encoding.ASCII.GetBytes(s.ToString()));
            return Convert.ToBase64String(hash).Replace('+', '.').Replace('/', '_').Replace('=', '-');
        }
    }

    public string MusicBrainzToc =>
        string.Join('+', new[] { Tracks[0].Number, Tracks[MusicTrackCount - 1].Number, MusicLeadOut }
            .Concat(Tracks.Take(MusicTrackCount).Select(t => t.Offset)));

    public int TotalSeconds => LeadOut / SectorsPerSecond;

    public string FreedbId
    {
        get
        {
            var sum = Tracks.Sum(t => (t.Offset / SectorsPerSecond).ToString(CultureInfo.InvariantCulture).Sum(c => c - '0'));
            var length = TotalSeconds - Tracks[0].Offset / SectorsPerSecond;
            return ((uint)(sum % 255) << 24 | (uint)length << 8 | (uint)Tracks.Count).ToString("x8");
        }
    }
}
