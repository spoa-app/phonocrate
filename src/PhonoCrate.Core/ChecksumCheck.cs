using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace PhonoCrate.Core;

/// <summary>Prüfsummen anderer Leute zu dieser CD, aus der CUETools-Datenbank (CTDB).</summary>
public sealed class ChecksumDatabase
{
    /// <summary>Je Audiotitel: Prüfsumme und wie viele Kopien sie geliefert haben.</summary>
    public IReadOnlyList<IReadOnlyDictionary<uint, int>> Tracks { get; }
    public int Copies { get; }

    private ChecksumDatabase(IReadOnlyList<Dictionary<uint, int>> tracks, int copies) => (Tracks, Copies) = (tracks, copies);

    /// <summary>Schreibweise der Datenbank: Anfang jedes Titels ohne Vorlauf, Datentitel mit Minus, am Ende das Ende der CD.</summary>
    public static string TocParameter(Toc toc) =>
        string.Join(':', toc.Tracks.Select(t => (t.IsAudio ? "" : "-") + (t.Offset - 150)).Append((toc.LeadOut - 150).ToString()));

    /// <returns>Null, wenn die Datenbank die CD nicht kennt.</returns>
    public static ChecksumDatabase? Parse(byte[] xml, Toc toc)
    {
        XDocument doc;
        try
        {
            using var reader = XmlReader.Create(new MemoryStream(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
            doc = XDocument.Load(reader);
        }
        catch (XmlException e) { throw new FormatException(e.Message, e); }
        var count = toc.AudioTracks.Count();
        var tracks = Enumerable.Range(0, count).Select(_ => new Dictionary<uint, int>()).ToList();
        var copies = 0;
        foreach (var entry in doc.Descendants().Where(e => e.Name.LocalName == "entry"))
        {
            var values = ((string?)entry.Attribute("trackcrcs") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (values.Length != count || !int.TryParse((string?)entry.Attribute("confidence"), out var confidence) || confidence < 1) continue;
            copies += confidence;
            for (var i = 0; i < count; i++)
                if (uint.TryParse(values[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var crc) && crc != 0)
                    tracks[i][crc] = tracks[i].GetValueOrDefault(crc) + confidence;
        }
        return copies == 0 ? null : new ChecksumDatabase(tracks, copies);
    }
}

/// <summary>
/// Zwischenstände der Prüfsumme am Anfang und Ende eines Titels. Damit lässt sich die Prüfsumme auch für einen
/// verschobenen Ausschnitt berechnen, ohne die Audiodaten zu behalten.
/// </summary>
public sealed class TrackPrint
{
    private const int Window = 15000;
    private readonly uint[] _head, _tail;
    private uint _state;
    private int _position;

    public int Samples { get; }

    public TrackPrint(int samples)
    {
        Samples = samples;
        _head = new uint[Math.Min(Window, samples) + 1];
        _tail = new uint[Math.Min(Window, samples) + 1];
    }

    public bool Complete => _position == Samples;

    public void Add(ReadOnlySpan<byte> pcm)
    {
        for (var i = 0; i + 4 <= pcm.Length && _position < Samples; i += 4)
        {
            for (var k = 0; k < 4; k++) _state = Crc32.Table[(_state ^ pcm[i + k]) & 0xFF] ^ _state >> 8;
            _position++;
            if (_position < _head.Length) _head[_position] = _state;
            var t = _position - (Samples - _tail.Length + 1);
            if (t >= 0) _tail[t] = _state;
        }
    }

    private uint? State(int position)
    {
        if (position < 0 || position > Samples) return null;
        if (position < _head.Length) return _head[position];
        var t = position - (Samples - _tail.Length + 1);
        return t >= 0 ? _tail[t] : null;
    }

    /// <summary>Prüfsumme von from bis to ohne Anfangswert, sodass sich Stücke zusammensetzen lassen.</summary>
    private uint? Raw(int from, int to) =>
        State(from) is { } a && State(to) is { } b ? b ^ Crc32.Shift(a, (to - from) * 4L) : null;

    /// <summary>Prüfsumme eines Ausschnitts, der auch in den Nachbartitel reichen darf. Null, wenn dessen Daten fehlen.</summary>
    public static uint? Range(TrackPrint? previous, TrackPrint current, TrackPrint? next, int from, int to)
    {
        uint raw = 0;
        long samples = 0;
        bool Append(TrackPrint? p, int a, int b)
        {
            if (b <= a) return true;
            if (p?.Raw(a, b) is not { } part) return false;
            raw = Crc32.Shift(raw, (b - a) * 4L) ^ part;
            samples += b - a;
            return true;
        }
        if (from < 0 && (previous == null || !Append(previous, previous.Samples + from, previous.Samples))) return null;
        if (!Append(current, Math.Max(from, 0), Math.Min(to, current.Samples))) return null;
        if (to > current.Samples && !Append(next, 0, to - current.Samples)) return null;
        return ~(Crc32.Shift(0xFFFFFFFF, samples * 4) ^ raw);
    }
}

public static class Crc32
{
    public static readonly uint[] Table = Enumerable.Range(0, 256).Select(i =>
    {
        var c = (uint)i;
        for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1;
        return c;
    }).ToArray();

    public static uint Update(uint crc, ReadOnlySpan<byte> data)
    {
        foreach (var b in data) crc = Table[(crc ^ b) & 0xFF] ^ crc >> 8;
        return crc;
    }

    // Powers[n] schiebt den Stand um 2^n Nullbytes weiter.
    private static readonly uint[][] Powers = BuildPowers();

    private static uint[][] BuildPowers()
    {
        var m = new uint[32];
        for (var i = 0; i < 32; i++) { var c = 1u << i; m[i] = Table[c & 0xFF] ^ c >> 8; }
        var all = new uint[34][];
        for (var n = 0; n < all.Length; n++) { all[n] = m; m = m.Select(x => Multiply(all[n], x)).ToArray(); }
        return all;
    }

    private static uint Multiply(uint[] matrix, uint vector)
    {
        uint sum = 0;
        for (var i = 0; vector != 0; i++, vector >>= 1) if ((vector & 1) != 0) sum ^= matrix[i];
        return sum;
    }

    public static uint Shift(uint state, long bytes)
    {
        for (var n = 0; bytes != 0 && state != 0; n++, bytes >>= 1) if ((bytes & 1) != 0) state = Multiply(Powers[n], state);
        return state;
    }
}

public static class ChecksumCheck
{
    /// <summary>Laufwerke und Pressungen sind um bis zu 5 Sektoren gegeneinander verschoben. So weit sucht auch CUETools.</summary>
    private const int MaxOffset = 5 * 588 - 1;
    private const int Edge = 5880;

    /// <summary>Je Audiotitel, wie viele andere Kopien dieselben Daten enthalten. Null, wenn der Titel nicht prüfbar war.</summary>
    public static int?[] Run(Toc toc, IReadOnlyDictionary<int, TrackPrint> prints, ChecksumDatabase database)
    {
        var audio = toc.AudioTracks.ToList();
        var total = audio.Sum(t => (long)toc.SectorsOf(t)) * 588;
        var result = new int?[audio.Count];
        Parallel.For(0, audio.Count, i =>
        {
            TrackPrint? Print(int n) => n >= 0 && n < audio.Count && prints.TryGetValue(audio[n].Number, out var p) && p.Complete
                                        && p.Samples == toc.SectorsOf(audio[n]) * 588 ? p : null;
            if (Print(i) is not { } current) return;
            var (previous, next) = (Print(i - 1), Print(i + 1));
            var wanted = database.Tracks[i];
            var matched = new HashSet<uint>();
            for (var offset = -MaxOffset; offset <= MaxOffset; offset++)
            {
                // Am Anfang und Ende der CD lesen viele Laufwerke ungenau. Die Datenbank lässt diese Ränder weg.
                var from = offset + (i == 0 ? Edge : 0);
                var to = current.Samples + offset - (i == audio.Count - 1 ? Edge + (int)(total % Edge) : 0);
                if (to <= from) return;
                if (TrackPrint.Range(previous, current, next, from, to) is { } crc && wanted.ContainsKey(crc)) matched.Add(crc);
            }
            result[i] = matched.Sum(c => wanted[c]);
        });
        return result;
    }

    /// <summary>Übernimmt das Ergebnis in Stand und Meldung der Titel.</summary>
    public static List<TrackResult> Apply(Toc toc, IReadOnlyList<TrackResult> results, int?[] confirmed, ChecksumDatabase database)
    {
        var numbers = toc.AudioTracks.Select(t => t.Number).ToList();
        var known = confirmed.Count(c => c > 0);
        // Passt der größte Teil der CD, ist die Pressung bekannt. Dann ist ein abweichender Titel ein Lesefehler.
        var samePressing = database.Copies >= 3 && known * 2 > confirmed.Count(c => c != null);
        return results.Select(r =>
        {
            if (r.State is not (TrackState.Done or TrackState.Suspicious) || numbers.IndexOf(r.Track) is not (>= 0 and var at) || confirmed[at] is not { } n) return r;
            if (n > 0) return r with { State = TrackState.Done, Confirmed = n, Message = T($"Bestätigt durch {n} andere {(n == 1 ? T("Kopie") : T("Kopien"))}. Prüfsumme {r.Checksum}") + r.Note };
            return samePressing
                ? r with { State = TrackState.Suspicious, Message = T($"Weicht von allen bekannten Kopien ab. {r.Message}") }
                : r with { Message = T($"Nicht bestätigt, in der Datenbank fehlt eine passende Kopie. {r.Message}") };
        }).ToList();
    }

    public static string Summary(IReadOnlyList<TrackResult> results)
    {
        // Zum versteckten Titel gibt es keine Vergleichswerte.
        results = [.. results.Where(r => r.Track != TocTrack.HiddenNumber)];
        var confirmed = results.Where(r => r.Confirmed > 0).ToList();
        return confirmed.Count == 0 ? T("Kein Titel durch andere Kopien bestätigt.")
            : confirmed.Count == results.Count ? T($"Alle Titel durch mindestens {confirmed.Min(r => r.Confirmed)} andere Kopien bestätigt.")
            : T($"{confirmed.Count} von {results.Count} Titeln durch andere Kopien bestätigt.");
    }

    /// <summary>Prüft ein gespeichertes Album anhand seiner FLAC-Dateien, ohne die CD.</summary>
    public static List<TrackResult> CheckAlbum(string recordPath, ChecksumDatabase database, IProgress<Progress>? progress = null)
    {
        var record = AlbumRecord.Load(recordPath);
        var toc = record.Toc;
        var folder = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var prints = new Dictionary<int, TrackPrint>();
        var results = new List<TrackResult>();
        foreach (var t in toc.AudioTracks)
        {
            progress?.Report(new(t.Number, TrackState.Verifying, 0));
            var files = record.Tracks.First(x => x.Number == t.Number).Files.Select(f => Path.Combine(folder, Path.GetFileName(f))).ToList();
            var flac = files.FirstOrDefault(f => f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase) && File.Exists(f));
            if (record.Tracks.First(x => x.Number == t.Number) is { Corrected: true } corrected)
            {
                // Die Dateien weichen absichtlich von der CD ab. Es gilt der Vergleich beim Lesen.
                results.Add(new(t.Number, TrackState.Skipped, files, T("Höhen korrigiert, Vergleich deshalb nicht mehr möglich. Es gilt das Ergebnis vom Einlesen."), "", corrected.Confirmed, true));
                continue;
            }
            if (flac == null) { results.Add(new(t.Number, TrackState.Skipped, files, T("Ohne FLAC-Datei nicht prüfbar"))); continue; }
            try
            {
                var print = new TrackPrint(toc.SectorsOf(t) * 588);
                var crc = 0xFFFFFFFFu;
                FlacReader.Read(flac, pcm => { print.Add(pcm); crc = Crc32.Update(crc, pcm); });
                prints[t.Number] = print;
                results.Add(new(t.Number, TrackState.Done, files, T($"Prüfsumme {~crc:X8}"), (~crc).ToString("X8")));
            }
            catch (IOException e) { results.Add(new(t.Number, TrackState.Failed, files, e.Message)); }
        }
        results = Apply(toc, results, Run(toc, prints, database), database);
        foreach (var r in results)
        {
            progress?.Report(new(r.Track, r.State, 1, r.Message, r.Confirmed));
            var track = record.Tracks.First(x => x.Number == r.Track);
            if (r.Confirmed > 0) (track.Confirmed, track.Unsure) = (r.Confirmed, false);
            else if (r.State == TrackState.Suspicious) track.Unsure = true;
        }
        record.Save(recordPath);
        var lines = results.Select(r => T($"Titel {r.Track:00}: {r.Message}"));
        File.AppendAllLines(AlbumRecord.LogPathFor(recordPath), [$"", T($"Nachgeprüft am {DateTime.Now:dd.MM.yyyy HH:mm}. {Summary(results)}"), .. lines]);
        return results;
    }
}
