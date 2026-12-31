namespace PhonoCrate.Core;

/// <summary>
/// Spielt etwas schneller oder langsamer, ohne die Tonhöhe zu ändern. Kurze Abschnitte überlappen sich,
/// und jeder neue beginnt dort, wo seine Welle am besten an die vorige anschließt.
/// </summary>
public sealed class TempoStretch
{
    public const int Hop = 1323, Search = 441;
    private const int Coarse = 7;
    private static readonly float[] In = [.. Enumerable.Range(0, Hop).Select(i => (float)(0.5 - 0.5 * Math.Cos(Math.PI * (i + 0.5) / Hop)))];

    private readonly double _change;
    private readonly long _glide;
    private readonly float[] _out = new float[Hop * 2], _old = new float[Hop * 2], _new = new float[(Hop + 2 * Search) * 2];
    private double _aim, _rate;
    private long _place, _hold;
    private int _ready;
    private double _jump;

    /// <param name="hold">So lange bleibt das Tempo, danach gleitet es über <paramref name="glide"/> Frames zum eigenen zurück.</param>
    public TempoStretch(long at, double rate, long hold, long glide)
    {
        (_rate, _change, _hold, _glide) = (rate, rate - 1, hold, glide);
        (_place, _aim, _ready) = (at - Hop, at - Hop * rate, Hop);
    }

    /// <summary>Ab hier ginge es ohne Angleichung nahtlos weiter.</summary>
    public long Next => _place + Hop;
    /// <summary>Alles davor wird nicht mehr gebraucht.</summary>
    public long Place => Math.Max(0, _place);
    public double Rate => _rate;
    /// <summary>Wieder beim eigenen Tempo, und alles Berechnete ist ausgegeben.</summary>
    public bool Done => _rate == 1 && _ready == Hop && _jump == 0;
    /// <summary>Diese Stelle ist gerade zu hören, ohne die kleinen Versätze der einzelnen Abschnitte.</summary>
    public double Now => Math.Max(0, _aim + _ready * _rate + _jump);
    /// <summary>Hält ab jetzt dieses Tempo.</summary>
    public void Steer(double rate) => (_rate, _hold) = (rate, long.MaxValue);
    /// <summary>Springt beim nächsten Abschnitt weiter, ohne dass es knackt.</summary>
    public void Jump(double frames) => _jump += frames;

    /// <param name="read">Kopiert Frames ab einer Stelle. Liefert falsch, wenn sie noch nicht da sind.</param>
    /// <returns>Frames, die fertig sind. Weniger als verlangt, wenn Musik fehlt.</returns>
    public int Read(Span<float> target, Func<long, float[], bool> read)
    {
        var done = 0;
        var frames = target.Length / 2;
        while (done < frames)
        {
            if (_ready == Hop && (_rate == 1 && _jump == 0 || !Prepare(read))) break;
            var n = Math.Min(frames - done, Hop - _ready);
            _out.AsSpan(_ready * 2, n * 2).CopyTo(target[(done * 2)..]);
            _ready += n;
            done += n;
        }
        return done;
    }

    private bool Prepare(Func<long, float[], bool> read)
    {
        var aim = _aim + Hop * _rate + _jump;
        // Ganz am Anfang der Datei gibt es davor nichts zu suchen.
        var from = Math.Max(0, (long)Math.Round(aim) - Search);
        if (!read(_place + Hop, _old) || !read(from, _new)) return false;
        var center = (int)((long)Math.Round(aim) - from);
        double best = double.MinValue;
        var at = center;
        void Try(int d, int step)
        {
            if (d < 0 || d > 2 * Search) return;
            double match = 0, power = 1e-9;
            for (var i = 0; i < Hop; i += step)
            {
                double a = _old[2 * i] + _old[2 * i + 1], b = _new[2 * (i + d)] + _new[2 * (i + d) + 1];
                match += a * b;
                power += b * b;
            }
            match /= Math.Sqrt(power);
            if (match > best) (best, at) = (match, d);
        }
        Try(center, Coarse);
        for (var d = 0; d <= 2 * Search; d += Coarse) Try(d, Coarse);
        var rough = at;
        best = double.MinValue;
        for (var d = rough - Coarse; d <= rough + Coarse; d++) Try(d, 3);
        for (var i = 0; i < Hop; i++)
        {
            var w = In[i];
            _out[2 * i] = _old[2 * i] * (1 - w) + _new[2 * (at + i)] * w;
            _out[2 * i + 1] = _old[2 * i + 1] * (1 - w) + _new[2 * (at + i) + 1] * w;
        }
        (_place, _aim, _ready, _jump) = (from + at, aim, 0, 0);
        if (_hold > 0) _hold -= Hop;
        else
        {
            var step = _change * Hop / Math.Max(Hop, _glide);
            _rate = Math.Abs(_rate - 1) <= Math.Abs(step) * 1.001 ? 1 : _rate - step;
        }
        return true;
    }
}
