using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

/// <summary>Tempo und Takt eines Stücks. Alle Stellen in Sekunden ab dem Anfang der Datei.</summary>
/// <param name="Bpm">Schläge in der Minute, 0 ohne erkennbares Tempo.</param>
/// <param name="Clarity">Wie deutlich der Takt ist, von 0 bis 1.</param>
/// <param name="First">Ein betonter Schlag am Anfang, hier setzt das Stück beim Mischen ein.</param>
/// <param name="FirstBpm">Tempo am Anfang. Gespielte Musik wird im Lauf eines Stücks oft schneller.</param>
/// <param name="Last">Ein betonter Schlag gegen Ende.</param>
/// <param name="LastBpm">Tempo gegen Ende.</param>
/// <param name="Start">Hier beginnt die Musik, davor ist Stille.</param>
/// <param name="End">Danach ist das Stück nur noch leise, etwa weil es ausgeblendet wird. 0 heißt unbekannt.</param>
public sealed record Beat(double Bpm, double Clarity, double First, double FirstBpm, double Last, double LastBpm, double Start, double End)
{
    /// <summary>So weit darf das Tempo angeglichen werden. Mehr fällt auf.</summary>
    public const double MostChange = 0.08;
    private const double Clear = 0.15;

    /// <summary>Der Takt ist deutlich genug, um danach zu mischen.</summary>
    [JsonIgnore] public bool Steady => Bpm > 0 && Clarity >= Clear;

    /// <summary>Um wie viel <paramref name="next"/> schneller laufen muss, damit seine Schläge auf die von <paramref name="now"/> fallen. Halbes und doppeltes Tempo passen auch.</summary>
    public static double Ratio(Beat now, Beat next) => new[] { 0.5, 1, 2 }.Select(f => now.LastBpm * f / next.FirstBpm).MinBy(r => Math.Abs(Math.Log2(r)));

    public static bool Fits(Beat? now, Beat? next) => now is { Steady: true } && next is { Steady: true } && Math.Abs(Ratio(now, next) - 1) <= MostChange;
}

/// <summary>Hört mit, während ein Stück gelesen wird, und findet danach Tempo und Takt.</summary>
public sealed class BeatFinder
{
    private const int Size = 1024, Hop = 256;
    private const double PerSecond = (double)Sound.Rate / Hop;
    private static readonly float[] Window = [.. Enumerable.Range(0, Size).Select(i => (float)(0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Size)))];
    private static readonly double[] Cos = [.. Enumerable.Range(0, Size / 2).Select(i => Math.Cos(2 * Math.PI * i / Size))], Sin = [.. Enumerable.Range(0, Size / 2).Select(i => Math.Sin(2 * Math.PI * i / Size))];
    private static readonly int[] Turned = [.. Enumerable.Range(0, Size).Select(i => { var r = 0; for (var b = 1; b < Size; b <<= 1) r = r << 1 | ((i & b) != 0 ? 1 : 0); return r; })];

    private readonly float[] _last = new float[Size];
    private readonly double[] _re = new double[Size], _im = new double[Size];
    // Verglichen wird mit dem vorletzten Bild, benachbarte überlappen sich zu weit.
    private readonly float[][] _before = [new float[Size / 2], new float[Size / 2]], _deep = [new float[4], new float[4]];
    private readonly List<float> _hits = [], _low = [], _power = [];
    private int _filled;

    public void Add(ReadOnlySpan<float> stereo)
    {
        for (var i = 0; i + 1 < stereo.Length; i += 2)
        {
            _last[Size - Hop + _filled] = (stereo[i] + stereo[i + 1]) / 2;
            if (++_filled < Hop) continue;
            Analyse();
            Array.Copy(_last, Hop, _last, 0, Size - Hop);
            _filled = 0;
        }
    }

    /// <summary>Ein neuer Ton zeigt sich daran, dass Frequenzen plötzlich lauter werden.</summary>
    private void Analyse()
    {
        double power = 0;
        for (var i = 0; i < Size; i++)
        {
            (_re[Turned[i]], _im[Turned[i]]) = (_last[i] * Window[i], 0);
            if (i >= Size - Hop) power += _last[i] * _last[i];
        }
        for (var half = 1; half < Size; half <<= 1)
        {
            var step = Size / 2 / half;
            for (var from = 0; from < Size; from += 2 * half)
                for (var k = 0; k < half; k++)
                {
                    var (c, s) = (Cos[k * step], -Sin[k * step]);
                    var (a, b) = (from + k, from + k + half);
                    var (x, y) = (_re[b] * c - _im[b] * s, _re[b] * s + _im[b] * c);
                    (_re[b], _im[b], _re[a], _im[a]) = (_re[a] - x, _im[a] - y, _re[a] + x, _im[a] + y);
                }
        }
        var old = _before[_hits.Count % 2];
        var deep = _deep[_hits.Count % 2];
        double all = 0, low = 0, kick = 0;
        for (var i = 1; i < Size / 2; i++)
        {
            var size = (float)Math.Sqrt(_re[i] * _re[i] + _im[i] * _im[i]);
            var loud = (float)Math.Log(1 + 10 * size);
            var more = Math.Max(0, loud - old[i]);
            old[i] = loud;
            // Bis etwa 170 Hz: Bassdrum und Bass tragen den Takt.
            if (i <= 4) low += more; else all += more;
            if (i < 4) { kick += Math.Max(0, size - deep[i]); deep[i] = size; }
        }
        _hits.Add((float)(all / 60 + low));
        _low.Add((float)kick);
        _power.Add((float)(power / Hop));
    }

    /// <param name="complete">Falsch, wenn nur der Anfang eines sehr langen Stücks gelesen ist.</param>
    public Beat Finish(bool complete = true)
    {
        var nothing = new Beat(0, 0, 0, 0, 0, 0, 0, 0);
        var count = _hits.Count;
        if (!complete || count < 4 * PerSecond) return nothing;

        // Wo die Musik beginnt und wo sie im Wesentlichen vorbei ist.
        var whole = _power.Average(p => (double)p);
        if (whole < 1e-9) return nothing;
        double Loud(int at, int width) { double sum = 0; var n = 0; for (var i = Math.Max(0, at); i < Math.Min(count, at + width); i++, n++) sum += _power[i]; return n == 0 ? 0 : sum / n; }
        var (quarter, second) = ((int)(PerSecond / 4), (int)PerSecond);
        var from = 0;
        while (from < count - second && Loud(from, quarter) < whole * 0.01) from += 8;
        var to = count;
        while (to > from + second && Loud(to - second, second) < whole * 0.08) to -= 16;
        // Ein Bild gehört zu der Stelle in der Mitte seines Fensters.
        static double Time(double frame) => (frame * Hop + Hop - Size / 2.0) / Sound.Rate;
        var (start, end) = (Math.Max(0, Time(from)), Time(to));
        nothing = nothing with { Start = start, End = end };
        if (to - from < 8 * PerSecond) return nothing;

        var hits = Sharpen(_hits, 4);
        var low = Sharpen(_low, 20);

        // Wiederholt sich etwas regelmäßig? Lücken von 60 bis 200 Schlägen in der Minute und ihre Vielfachen.
        var longest = (int)(PerSecond * 4) + 2;
        var same = new double[longest];
        for (var lag = 0; lag < longest; lag++)
        {
            double sum = 0;
            for (var i = from; i + lag < to; i++) sum += hits[i] * hits[i + lag];
            same[lag] = sum / (to - from - lag);
        }
        if (same[0] <= 0) return nothing;
        double At(double lag) { var i = (int)lag; return i + 1 >= longest ? 0 : same[i] + (same[i + 1] - same[i]) * (lag - i); }
        // Der Durchschnitt ist nicht null, deshalb zählt nur, was darüber liegt.
        double mean = 0;
        for (var i = from; i < to; i++) mean += hits[i];
        mean = Math.Pow(mean / (to - from), 2);
        double best = 0, bpm = 0, clarity = 0;
        double Peak(double lag) => Math.Max(At(lag), Math.Max(At(lag - 1), At(lag + 1)));
        double Value(double b) => Enumerable.Range(1, 4).Average(n => Peak(n * PerSecond * 60 / b)) - mean;
        for (var b = 60.0; b <= 200; b *= 1.004)
        {
            var value = Value(b);
            // Die meisten Menschen klatschen in der Nähe von 120.
            var weighed = value * Math.Exp(-0.5 * Math.Pow(Math.Log2(b / 120), 2));
            if (weighed > best) (best, bpm, clarity) = (weighed, b, value / (same[0] - mean));
        }
        if (bpm == 0) return nothing;
        // Halb und doppelt zu verwechseln schadet beim Mischen nicht, aber 65 zeigt niemand gern an, wo alle 130 zählen.
        if (bpm < 78 && Value(2 * bpm) > 0.5 * Value(bpm)) (bpm, clarity) = (2 * bpm, Value(2 * bpm) / (same[0] - mean));

        // Etwas weicher, damit die Mitte jedes Schlags zählt und nicht das einzelne Bild.
        var soft = new float[count];
        for (var i = 2; i < count - 2; i++) soft[i] = (hits[i - 2] + 3 * hits[i - 1] + 4 * hits[i] + 3 * hits[i + 1] + hits[i + 2]) / 12;
        var part = (int)Math.Min(30 * PerSecond, to - from);
        var (firstBpm, first) = Grid(soft, low, from, from + part, bpm);
        var (lastBpm, last) = Grid(soft, low, to - part, to, bpm);
        return new(Math.Round(bpm = (firstBpm + lastBpm) / 2, 2), Math.Round(Math.Clamp(clarity, 0, 1), 3), Math.Max(0, Time(first)), firstBpm, Time(last), lastBpm, start, end);
    }

    /// <summary>Zieht die Umgebung ab, damit laute Stellen nicht mehr zählen als leise.</summary>
    private static float[] Sharpen(List<float> raw, float most)
    {
        var width = (int)(PerSecond / 2);
        var result = new float[raw.Count];
        double sum = 0, power = 0;
        for (var i = 0; i < Math.Min(width, raw.Count); i++) sum += raw[i];
        for (var i = 0; i < raw.Count; i++)
        {
            if (i + width < raw.Count) sum += raw[i + width];
            if (i - width - 1 >= 0) sum -= raw[i - width - 1];
            var around = sum / (Math.Min(raw.Count, i + width + 1) - Math.Max(0, i - width));
            result[i] = (float)Math.Max(0, raw[i] - around);
            power += result[i] * result[i];
        }
        var scale = (float)(1 / Math.Sqrt(Math.Max(1e-12, power / Math.Max(1, raw.Count))));
        for (var i = 0; i < result.Length; i++) result[i] = Math.Min(most, result[i] * scale);
        return result;
    }

    /// <summary>Legt ein gleichmäßiges Raster über einen Abschnitt, bis möglichst viele Schläge getroffen sind.</summary>
    private static (double Bpm, double Beat) Grid(float[] hits, float[] low, int from, int to, double around)
    {
        static double Near(float[] x, double at) { var i = (int)at; return i + 1 >= x.Length ? 0 : x[i] + (x[i + 1] - x[i]) * (at - i); }
        double best = -1, gap = PerSecond * 60 / around, phase = 0;
        void Search(double least, double most, double step, double first, double last, double move)
        {
            for (var g = least; g <= most; g += step)
                for (var p = first; p < (last < 0 ? g : last); p += move)
                {
                    double sum = 0;
                    var n = 0;
                    for (var at = from + p; at < to - 1; at += g, n++) sum += Near(hits, at);
                    if (n > 0 && sum / n > best) (best, gap, phase) = (sum / n, g, p);
                }
        }
        var (guess, frames) = (gap, to - from);
        // Ein Schritt verschiebt den letzten Schlag des Abschnitts um zwei Bilder.
        Search(guess * 0.97, guess * 1.03, 2 * guess / frames, 0, -1, 1);
        (guess, var rough) = (gap, phase);
        Search(guess * (1 - 3.0 / frames), guess * (1 + 3.0 / frames), 0.25 * guess / frames, Math.Max(0, rough - 3), rough + 3, 0.25);
        // Von je vier Schlägen ist meist der mit dem kräftigsten Bass der erste im Takt.
        var bars = new double[4];
        var k = 0;
        for (var at = from + phase; at < to - 1; at += gap, k++) bars[k % 4] += Near(low, at) + 0.3 * Near(hits, at);
        return (PerSecond * 60 / gap, from + phase + Array.IndexOf(bars, bars.Max()) * gap);
    }
}

/// <summary>Gibt alles weiter, was gelesen wird. So genügt einmal lesen für Lautheit und Takt.</summary>
internal sealed class Tap(ISound sound, BeatFinder listener) : ISound
{
    public long Length => sound.Length;
    public int Read(Span<float> target)
    {
        var n = sound.Read(target);
        listener.Add(target[..(2 * n)]);
        return n;
    }
    public void Seek(long frame) => sound.Seek(frame);
    public void Dispose() => sound.Dispose();
}
