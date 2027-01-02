using System.Runtime.InteropServices;

namespace PhonoCrate.Core;

/// <summary>
/// Senkt die Höhen wieder ab, die manche CDs aus den achtziger Jahren für die Wiedergabe angehoben enthalten (50/15 Mikrosekunden).
/// Die Kennlinie weicht bis 20 kHz höchstens ein Zehntel Dezibel vom Sollwert ab.
/// </summary>
public sealed class Deemphasis
{
    private static readonly (double B0, double B1, double B2, double A1, double A2) Filter = Shelf(5283, -9.477, 0.4845);
    private readonly double[] _state = new double[4];
    private uint _noise = 1;

    private static (double, double, double, double, double) Shelf(double frequency, double gain, double slope)
    {
        var (sin, cos) = Math.SinCos(2 * Math.PI * frequency / 44100);
        var a = Math.Pow(10, gain / 40);
        var alpha = sin / 2 * Math.Sqrt((a + 1 / a) * (1 / slope - 1) + 2);
        var root = 2 * Math.Sqrt(a) * alpha;
        var a0 = a + 1 - (a - 1) * cos + root;
        return (a * (a + 1 + (a - 1) * cos + root) / a0, -2 * a * (a - 1 + (a + 1) * cos) / a0, a * (a + 1 + (a - 1) * cos - root) / a0, 2 * (a - 1 - (a + 1) * cos) / a0, (a + 1 - (a - 1) * cos - root) / a0);
    }

    /// <summary>Verstärkung in Dezibel bei dieser Frequenz.</summary>
    public static double GainAt(double frequency)
    {
        var w = 2 * Math.PI * frequency / 44100;
        System.Numerics.Complex z1 = System.Numerics.Complex.FromPolarCoordinates(1, -w), z2 = z1 * z1;
        return 20 * Math.Log10(((Filter.B0 + Filter.B1 * z1 + Filter.B2 * z2) / (1 + Filter.A1 * z1 + Filter.A2 * z2)).Magnitude);
    }

    /// <param name="pcm">16 Bit, zwei Kanäle. Aufeinanderfolgende Stücke eines Titels nacheinander übergeben.</param>
    public void Apply(Span<byte> pcm)
    {
        var samples = MemoryMarshal.Cast<byte, short>(pcm);
        for (var i = 0; i < samples.Length; i++)
        {
            var s = i % 2 * 2;
            double x = samples[i], y = Filter.B0 * x + _state[s];
            _state[s] = Filter.B1 * x - Filter.A1 * y + _state[s + 1];
            _state[s + 1] = Filter.B2 * x - Filter.A2 * y;
            // Etwas Rauschen verteilt den Rundungsfehler. Völlige Stille bleibt Stille.
            samples[i] = (short)Math.Clamp(Math.Round(Math.Abs(y) < 0.01 && x == 0 ? 0 : y + Noise() - Noise()), short.MinValue, short.MaxValue);
        }
    }

    private double Noise()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return _noise / 4294967296.0;
    }
}
