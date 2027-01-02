using System.Diagnostics;

namespace PhonoCrate.Core;

public enum MeterKind { Needles, Spectrum, Wave }

/// <summary>Hört der Wiedergabe für die Anzeige zu. Die Tonausgabe legt hier nur ab, gerechnet wird erst, wenn ein Fenster danach fragt.</summary>
public sealed class Meter(Func<double>? delay = null)
{
    private const int Window = 4096, Short = 2048, Capacity = 1 << 15;
    /// <summary>Drei Balken je Oktave, von 25 Hz bis 20 kHz.</summary>
    public const int Bands = 30;
    /// <summary>So viele Werte hat die Schwingungskurve, das sind 23 Tausendstelsekunden.</summary>
    public const int WaveLength = 1024;
    public static double Center(double band) => 1000 * Math.Pow(2, (band - 16) / 3);
    /// <summary>So tief reicht die Anzeige, in Dezibel unter Vollaussteuerung.</summary>
    public const double Floor = -60;
    private readonly Lock _gate = new();
    private readonly float[] _ring = new float[Capacity * 2];
    private long _written, _at;
    private readonly double[] _re = new double[Window], _im = new double[Window];
    private readonly float[] _part = new float[Window * 2];
    private static readonly double[] Hann = [.. Enumerable.Range(0, Window).Select(i => 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Window))];
    private static readonly double[] Edges = [.. Enumerable.Range(0, Bands + 1).Select(i => Math.Min(Center(i - 0.5) * Window / Sound.Rate, Window / 2 - 1))];

    /// <summary>Pegel links und rechts und die Balken in Dezibel unter Vollaussteuerung, dazu die Kurve von -1 bis 1. Gerechnet wird nur, was gefragt ist.</summary>
    public readonly record struct Reading(double Left, double Right, double[] Spectrum, float[] Wave);

    public void Write(ReadOnlySpan<float> block, float gain = 1)
    {
        lock (_gate)
        {
            for (var i = 0; i < block.Length; i += 2)
            {
                var at = (int)(_written++ & (Capacity - 1)) * 2;
                (_ring[at], _ring[at + 1]) = (block[i] * gain, block[i + 1] * gain);
            }
            _at = Stopwatch.GetTimestamp();
        }
    }

    /// <summary>Was gerade zu hören ist. Null, wenn nichts läuft. Der Ton ist der Berechnung ein Stück hinterher.</summary>
    public Reading? Read(MeterKind kind)
    {
        lock (_gate)
        {
            if (_at == 0) return null;
            var (behind, age) = (delay?.Invoke() ?? 0, Stopwatch.GetElapsedTime(_at).TotalSeconds);
            if (age > behind + 0.25) return null;
            var end = _written - (long)Math.Clamp((behind - age) * Sound.Rate, 0, Capacity - Window);
            if (end < Window) return null;
            for (var i = 0; i < Window; i++)
            {
                var at = (int)((end - Window + i) & (Capacity - 1)) * 2;
                (_part[2 * i], _part[2 * i + 1]) = (_ring[at], _ring[at + 1]);
            }
        }
        double left = 0, right = 0;
        for (var i = Window - Short; i < Window; i++) { left += (double)_part[2 * i] * _part[2 * i]; right += (double)_part[2 * i + 1] * _part[2 * i + 1]; }
        return new(Decibels(left / Short), Decibels(right / Short), kind == MeterKind.Spectrum ? Spectrum() : [], kind == MeterKind.Wave ? Wave() : []);
    }

    private static double Decibels(double power) => Math.Max(Floor, 10 * Math.Log10(power + 1e-12));

    /// <summary>Beginnt immer dort, wo die Schwingung nach oben durch die Mitte geht. So steht das Bild ruhig.</summary>
    private float[] Wave()
    {
        float At(int i) => (_part[2 * i] + _part[2 * i + 1]) / 2;
        var start = Window - 2 * WaveLength;
        while (start < Window - WaveLength && !(At(start - 1) < 0 && At(start) >= 0)) start++;
        if (start == Window - WaveLength) start = Window - 2 * WaveLength;
        var wave = new float[WaveLength];
        for (var i = 0; i < WaveLength; i++) wave[i] = At(start + i);
        return wave;
    }

    private double[] Spectrum()
    {
        for (var i = 0; i < Window; i++) (_re[i], _im[i]) = ((_part[2 * i] + _part[2 * i + 1]) / 2 * Hann[i], 0);
        Transform(_re, _im);
        var bands = new double[Bands];
        for (var b = 0; b < Bands; b++)
        {
            var (from, to) = (Math.Max(1, (int)Math.Round(Edges[b])), Math.Max(1, (int)Math.Round(Edges[b + 1])));
            var sum = 0.0;
            for (var k = from; k <= Math.Max(from, to - 1); k++) sum += _re[k] * _re[k] + _im[k] * _im[k];
            // Ein voll ausgesteuerter Ton in der Mitte eines Balkens ergibt 0 dB.
            bands[b] = Math.Clamp(10 * Math.Log10(sum * 32 / (3.0 * Window * Window) + 1e-12), Floor, 0);
        }
        return bands;
    }

    internal static void Transform(double[] re, double[] im)
    {
        var n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (var size = 2; size <= n; size <<= 1)
        {
            var (half, angle) = (size / 2, -2 * Math.PI / size);
            for (var k = 0; k < half; k++)
            {
                var (sin, cos) = Math.SinCos(angle * k);
                for (var i = k; i < n; i += size)
                {
                    var j = i + half;
                    var (x, y) = (re[j] * cos - im[j] * sin, re[j] * sin + im[j] * cos);
                    (re[j], im[j], re[i], im[i]) = (re[i] - x, im[i] - y, re[i] + x, im[i] + y);
                }
            }
        }
    }
}
