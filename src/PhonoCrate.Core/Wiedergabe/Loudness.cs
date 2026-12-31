using System.Text.Json;

namespace PhonoCrate.Core;

/// <param name="Lufs">Empfundene Lautheit nach EBU R 128.</param>
/// <param name="Peak">Höchster Ausschlag, 1 ist Vollaussteuerung.</param>
public sealed record Loudness(double Lufs, double Peak)
{
    /// <summary>Auf diese Lautheit bringt der Player alle Stücke.</summary>
    public const double Target = -16;
    /// <summary>Gilt, solange noch nichts gemessen ist. Neuere Aufnahmen liegen meist um -10 LUFS.</summary>
    private const float Unknown = 0.5f;

    /// <summary>Verstärkung für ein Stück oder gemeinsam für mehrere Stücke eines Albums. Übersteuern kann dabei nichts.</summary>
    public static float GainFor(IEnumerable<(Loudness Value, double Seconds)> tracks)
    {
        double energy = 0, seconds = 0, peak = 0;
        foreach (var (value, length) in tracks)
        {
            if (value.Lufs > -70) { energy += length * Math.Pow(10, value.Lufs / 10); seconds += length; }
            peak = Math.Max(peak, value.Peak);
        }
        if (seconds <= 0) return Unknown;
        var gain = Math.Pow(10, Math.Clamp(Target - 10 * Math.Log10(energy / seconds), -24, 12) / 20);
        return (float)(peak > 0 ? Math.Min(gain, 0.95 / peak) : gain);
    }

    /// <summary>Misst nach ITU-R BS.1770: Filter nach dem Gehör, Blöcke von 400 ms, leise Stellen zählen nicht mit.</summary>
    /// <param name="most">Sehr lange Stücke wie Hörbücher werden nur bis hierhin gemessen.</param>
    public static Loudness Measure(ISound sound, CancellationToken ct = default, int most = 20 * 60)
    {
        const double rate = Sound.Rate;
        var k = Math.Tan(Math.PI * 1681.974450955533 / rate);
        const double q1 = 0.7071752369554196, q2 = 0.5003270373238773;
        var high = Math.Pow(10, 3.999843853973347 / 20);
        var band = Math.Pow(high, 0.4996667741545416);
        var a0 = 1 + k / q1 + k * k;
        double[] shelf = [(high + band * k / q1 + k * k) / a0, 2 * (k * k - high) / a0, (high - band * k / q1 + k * k) / a0, 2 * (k * k - 1) / a0, (1 - k / q1 + k * k) / a0];
        k = Math.Tan(Math.PI * 38.13547087602444 / rate);
        a0 = 1 + k / q2 + k * k;
        double[] pass = [1, -2, 1, 2 * (k * k - 1) / a0, (1 - k / q2 + k * k) / a0];
        var state = new double[8];
        static double Step(double x, double[] c, double[] s, int at)
        {
            var y = c[0] * x + s[at];
            s[at] = c[1] * x - c[3] * y + s[at + 1];
            s[at + 1] = c[2] * x - c[4] * y;
            return y;
        }

        const int hop = Sound.Rate / 10;
        var hops = new List<double>();
        var buffer = new float[hop * 2];
        double sum = 0, peak = 0;
        var filled = 0;
        for (long total = 0; total < (long)most * Sound.Rate;)
        {
            ct.ThrowIfCancellationRequested();
            var n = sound.Read(buffer);
            if (n == 0) break;
            total += n;
            for (var i = 0; i < n; i++)
            {
                double left = buffer[2 * i], right = buffer[2 * i + 1];
                peak = Math.Max(peak, Math.Max(Math.Abs(left), Math.Abs(right)));
                left = Step(Step(left, shelf, state, 0), pass, state, 2);
                right = Step(Step(right, shelf, state, 4), pass, state, 6);
                sum += left * left + right * right;
                if (++filled < hop) continue;
                hops.Add(sum / hop);
                (sum, filled) = (0, 0);
            }
        }
        // Sehr kurze Stücke bekommen wenigstens einen Block.
        var blocks = hops.Count >= 4 ? Enumerable.Range(0, hops.Count - 3).Select(i => (hops[i] + hops[i + 1] + hops[i + 2] + hops[i + 3]) / 4).ToList() : hops.Count > 0 ? [hops.Average()] : filled > 0 ? [sum / filled] : new List<double>();
        static double Lufs(double power) => -0.691 + 10 * Math.Log10(Math.Max(power, 1e-12));
        var loud = blocks.Where(b => Lufs(b) > -70).ToList();
        if (loud.Count == 0) return new(-70, peak);
        var gate = Lufs(loud.Average()) - 10;
        return new(Lufs(loud.Where(b => Lufs(b) > gate).Average()), peak);
    }
}

/// <summary>Merkt sich gemessene Lautheiten neben den Einstellungen. Die Musikdateien bleiben unverändert.</summary>
public sealed class LoudnessStore(string file)
{
    private sealed record Entry(long Size, long Changed, double Lufs, double Peak, Beat? Beat = null);
    private readonly Lock _lock = new();
    private Dictionary<string, Entry>? _entries;
    private int _unsaved;

    private Dictionary<string, Entry> Entries()
    {
        if (_entries != null) return _entries;
        try { if (File.Exists(file)) _entries = JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(file)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return _entries = new(_entries ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public Loudness? Find(string path) => Look(path) is { } e ? new(e.Lufs, e.Peak) : null;
    /// <summary>Null, wenn der Takt noch nicht gesucht wurde.</summary>
    public Beat? FindBeat(string path) => Look(path)?.Beat;

    private Entry? Look(string path)
    {
        lock (_lock)
            if (!Entries().ContainsKey(path)) return null;
        var info = new FileInfo(path);
        lock (_lock)
            return info.Exists && Entries().GetValueOrDefault(path) is { } e && (e.Size, e.Changed) == (info.Length, info.LastWriteTimeUtc.Ticks) ? e : null;
    }

    public void Add(string path, Loudness value, Beat? beat = null)
    {
        var info = new FileInfo(path);
        if (!info.Exists || !double.IsFinite(value.Lufs) || !double.IsFinite(value.Peak)) return;
        lock (_lock)
        {
            Entries()[path] = new(info.Length, info.LastWriteTimeUtc.Ticks, Math.Round(value.Lufs, 2), Math.Round(value.Peak, 4), beat);
            if (++_unsaved >= 20) Save();
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            if (_unsaved == 0) return;
            try
            {
                File.WriteAllText(file + ".neu", JsonSerializer.Serialize(_entries));
                File.Move(file + ".neu", file, true);
                _unsaved = 0;
            }
            // Dann wird beim nächsten Mal neu gemessen.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        }
    }
}
