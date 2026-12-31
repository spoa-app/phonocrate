namespace PhonoCrate.Core;

/// <summary>Die Höhen der Wellenform, getrennt nach Bass und dem Rest. Wächst, während das Stück gelesen wird, und lässt sich dabei schon zeichnen.</summary>
public sealed class Waveform
{
    /// <summary>So viele Werte je Sekunde.</summary>
    public const int PerSecond = 150;
    private const int Step = Sound.Rate / PerSecond;

    /// <summary>Beides zusammen, damit beim Zeichnen nie ein altes und ein neues Feld gemischt werden.</summary>
    private volatile Data _data;
    private sealed record Data(byte[] Low, byte[] High);
    private volatile int _count;
    private double _l1, _l2;
    private float _low, _high;
    private int _filled;

    /// <param name="frames">Länge des Stücks, 0 wenn unbekannt.</param>
    public Waveform(long frames) => _data = new(new byte[Math.Max(1024, frames / Step + 2)], new byte[Math.Max(1024, frames / Step + 2)]);

    public int Count => _count;
    /// <summary>Ganz gelesen.</summary>
    public bool Complete { get; internal set; }
    /// <summary>Der größte Wert bisher. Danach richtet sich die Höhe der Zeichnung, sonst wären leise Stücke nur ein Strich.</summary>
    public byte Peak { get; private set; }

    public void Add(ReadOnlySpan<float> stereo)
    {
        for (var i = 0; i + 1 < stereo.Length; i += 2)
        {
            var value = (stereo[i] + stereo[i + 1]) / 2;
            // Unterhalb von etwa 180 Hz
            const double soft = 0.0253;
            _l1 += (value - _l1) * soft; _l2 += (_l1 - _l2) * soft;
            _low = Math.Max(_low, (float)Math.Abs(_l2));
            _high = Math.Max(_high, (float)Math.Abs(value - _l2));
            if (++_filled < Step) continue;
            var (data, at) = (_data, _count);
            if (at == data.Low.Length)
            {
                var (low, high) = (data.Low, data.High);
                Array.Resize(ref low, at * 2);
                Array.Resize(ref high, at * 2);
                _data = data = new(low, high);
            }
            (data.Low[at], data.High[at]) = ((byte)Math.Min(255, _low * 255), (byte)Math.Min(255, _high * 255));
            Peak = Math.Max(Peak, Math.Max(data.Low[at], data.High[at]));
            _count = at + 1;
            (_low, _high, _filled) = (0, 0, 0);
        }
    }

    /// <summary>Die größten Werte eines Abschnitts, von 0 bis 1.</summary>
    public (double Low, double High) Max(int from, int to)
    {
        var data = _data;
        byte low = 0, high = 0;
        for (var i = Math.Max(0, from); i < Math.Min(Math.Min(_count, data.Low.Length), Math.Max(to, from + 1)); i++) (low, high) = (Math.Max(low, data.Low[i]), Math.Max(high, data.High[i]));
        var most = Math.Max((byte)25, Peak);
        return ((double)low / most, (double)high / most);
    }
}
