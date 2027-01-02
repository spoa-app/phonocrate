namespace PhonoCrate.Core;

/// <summary>
/// Der Klangabdruck eines Stücks, wie ihn AcoustID versteht. Nach Chromaprint von Lukas Lalinsky (MIT-Lizenz, https://acoustid.org/chromaprint), Verfahren 2.
/// Aus dem Abdruck lässt sich die Musik nicht zurückgewinnen.
/// </summary>
public static class SoundPrint
{
    public const int Rate = 11025;
    /// <summary>So viel hört auch AcoustID selbst an.</summary>
    public const int Seconds = 120;
    private const int Frame = 4096, Step = Frame / 3, Widest = 16;
    private static readonly double[] Smooth = [0.25, 0.75, 1, 0.75, 0.25];

    /// <summary>Form, erste Tonstufe, Höhe und Breite eines Musters, dazu drei Schwellen.</summary>
    private static readonly (int Kind, int Y, int Height, int Width, double A, double B, double C)[] Patterns =
    [
        (0, 4, 3, 15, 1.98215, 2.35817, 2.63523), (4, 4, 6, 15, -1.03809, -0.651211, -0.282167), (1, 0, 4, 16, -0.298702, 0.119262, 0.558497), (3, 8, 2, 12, -0.105439, 0.0153946, 0.135898),
        (3, 4, 4, 8, -0.142891, 0.0258736, 0.200632), (4, 0, 3, 5, -0.826319, -0.590612, -0.368214), (1, 2, 2, 9, -0.557409, -0.233035, 0.0534525), (2, 7, 3, 4, -0.0646826, 0.00620476, 0.0784847),
        (2, 6, 2, 16, -0.192387, -0.029699, 0.215855), (2, 1, 3, 2, -0.0397818, -0.00568076, 0.0292026), (5, 10, 1, 15, -0.53823, -0.369934, -0.190235), (3, 6, 2, 10, -0.124877, 0.0296483, 0.139239),
        (2, 1, 1, 14, -0.101475, 0.0225617, 0.231971), (3, 5, 6, 4, -0.0799915, -0.00729616, 0.063262), (1, 9, 2, 12, -0.272556, 0.019424, 0.302559), (3, 4, 2, 14, -0.164292, -0.0321188, 0.0846339),
    ];

    /// <summary>Hört den Anfang eines Stücks an. Leer, wenn es dafür zu kurz ist.</summary>
    public static string Of(ISound sound, CancellationToken ct)
    {
        var mono = new List<float>(Sound.Rate * Seconds);
        var block = new float[8192];
        while (mono.Count < Sound.Rate * Seconds && sound.Read(block) is > 0 and var frames)
        {
            ct.ThrowIfCancellationRequested();
            for (var i = 0; i < frames; i++) mono.Add((Sound.Valid(block[2 * i]) + Sound.Valid(block[2 * i + 1])) / 2);
        }
        if (mono.Count > Sound.Rate * Seconds) mono.RemoveRange(Sound.Rate * Seconds, mono.Count - Sound.Rate * Seconds);
        return Pack(Calculate(Quarter([.. mono])));
    }

    /// <summary>Ein Viertel der Abtastrate. Höhere Töne fallen vorher weg, sonst würden sie als falsche tiefe wiederkehren.</summary>
    public static float[] Quarter(float[] samples)
    {
        const int half = 64;
        var taps = new double[2 * half + 1];
        for (var i = -half; i <= half; i++)
        {
            var x = i * 0.23;
            taps[i + half] = (i == 0 ? 1 : Math.Sin(Math.PI * x) / (Math.PI * x)) * 0.23 * (0.42 + 0.5 * Math.Cos(Math.PI * i / half) + 0.08 * Math.Cos(2 * Math.PI * i / half));
        }
        var result = new float[samples.Length / 4];
        for (var n = 0; n < result.Length; n++)
        {
            double sum = 0;
            for (int i = Math.Max(0, n * 4 - half), end = Math.Min(samples.Length - 1, n * 4 + half); i <= end; i++) sum += samples[i] * taps[i - n * 4 + half];
            result[n] = (float)Math.Clamp(sum, -1, 1);
        }
        return result;
    }

    /// <param name="samples">Ein Kanal mit 11025 Werten je Sekunde.</param>
    public static uint[] Calculate(float[] samples)
    {
        // Je Frequenz die Tonstufe, die Oktave zählt nicht.
        int from = (int)Math.Round(Frame * 28.0 / Rate), to = (int)Math.Round(Frame * 3520.0 / Rate);
        var notes = new int[to];
        for (var i = from; i < to; i++) { var octave = Math.Log2((double)i * Rate / Frame / 27.5); notes[i] = (int)(12 * (octave - Math.Floor(octave))); }
        var window = new double[Frame];
        for (var i = 0; i < Frame; i++) window[i] = 0.54 - 0.46 * Math.Cos(2 * Math.PI * i / (Frame - 1));

        var (re, im) = (new double[Frame], new double[Frame]);
        var steps = new List<double[]>();
        for (var at = 0; at + Frame <= samples.Length; at += Step)
        {
            for (var i = 0; i < Frame; i++) (re[i], im[i]) = (samples[at + i] * window[i], 0);
            Meter.Transform(re, im);
            var row = new double[12];
            for (var i = from; i < to; i++) row[notes[i]] += re[i] * re[i] + im[i] * im[i];
            steps.Add(row);
        }

        // Aufsummiert nach Zeit und Tonstufe, dann kostet jede Fläche nur vier Zugriffe.
        var sums = new List<double[]> { new double[13] };
        for (var n = 0; n + Smooth.Length <= steps.Count; n++)
        {
            var row = new double[12];
            for (var j = 0; j < Smooth.Length; j++) for (var i = 0; i < 12; i++) row[i] += steps[n + j][i] * Smooth[j];
            var norm = Math.Sqrt(row.Sum(v => v * v));
            var (last, next) = (sums[^1], new double[13]);
            var line = 0.0;
            for (var i = 0; i < 12; i++) next[i + 1] = last[i + 1] + (line += norm < 0.01 ? 0 : row[i] / norm);
            sums.Add(next);
        }

        var result = new uint[Math.Max(0, sums.Count - Widest)];
        for (var n = 0; n < result.Length; n++)
            foreach (var (kind, y, h, w, a, b, c) in Patterns)
            {
                var value = Value(n, kind, y, h, w);
                result[n] = result[n] << 2 | (value < b ? value < a ? 0u : 1u : value < c ? 3u : 2u);
            }
        return result;

        double Area(int x1, int y1, int x2, int y2) => sums[x2][y2] - sums[x1][y2] - sums[x2][y1] + sums[x1][y1];
        double Value(int x, int kind, int y, int h, int w)
        {
            var (plus, minus) = kind switch
            {
                0 => (Area(x, y, x + w, y + h), 0),
                1 => (Area(x, y + h / 2, x + w, y + h), Area(x, y, x + w, y + h / 2)),
                2 => (Area(x + w / 2, y, x + w, y + h), Area(x, y, x + w / 2, y + h)),
                3 => (Area(x, y + h / 2, x + w / 2, y + h) + Area(x + w / 2, y, x + w, y + h / 2), Area(x, y, x + w / 2, y + h / 2) + Area(x + w / 2, y + h / 2, x + w, y + h)),
                4 => (Area(x, y + h / 3, x + w, y + 2 * (h / 3)), Area(x, y, x + w, y + h / 3) + Area(x, y + 2 * (h / 3), x + w, y + h)),
                _ => (Area(x + w / 3, y, x + 2 * (w / 3), y + h), Area(x, y, x + w / 3, y + h) + Area(x + 2 * (w / 3), y, x + w, y + h)),
            };
            return Math.Log((1 + plus) / (1 + minus));
        }
    }

    /// <summary>Gespeichert werden nur die Abstände der Bits, die sich von Schritt zu Schritt ändern.</summary>
    public static string Pack(uint[] print)
    {
        if (print.Length == 0) return "";
        var (small, large) = (new List<int>(), new List<int>());
        var last = 0u;
        foreach (var p in print)
        {
            var (change, before) = (p ^ last, 0);
            for (var bit = 1; change != 0; bit++, change >>= 1)
            {
                if ((change & 1) == 0) continue;
                var gap = bit - before;
                small.Add(Math.Min(gap, 7));
                if (gap >= 7) large.Add(gap - 7);
                before = bit;
            }
            small.Add(0);
            last = p;
        }
        List<byte> bytes = [1, (byte)(print.Length >> 16), (byte)(print.Length >> 8), (byte)print.Length];
        foreach (var (values, width) in new[] { (small, 3), (large, 5) })
        {
            var (hold, used) = (0, 0);
            foreach (var v in values) for (hold |= v << used, used += width; used >= 8; hold >>= 8, used -= 8) bytes.Add((byte)hold);
            if (used > 0) bytes.Add((byte)hold);
        }
        return Convert.ToBase64String([.. bytes]).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
