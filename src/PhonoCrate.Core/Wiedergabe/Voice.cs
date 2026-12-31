namespace PhonoCrate.Core;

/// <summary>Ein laufendes Stück mit eigenem Vorrat, eigener Lautstärke und eigener Blende. Davon können beliebig viele gleichzeitig laufen.</summary>
internal sealed class Voice : IDisposable
{
    private const int Capacity = Sound.Rate * 10, Portion = 4096;
    private readonly ISound _sound;
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _wake = new(0);
    private readonly float[] _store = new float[Capacity * 2];
    private long _written, _read, _first, _seek = -1;
    private bool _finished;
    private volatile bool _closed;
    private float[] _part = [];
    private double _fade = 1, _fadeStep;
    private float _level = -1;
    private TempoStretch? _stretch;
    /// <summary>Anteil der Bässe. Zwei Bassläufe zugleich klingen matschig, deshalb gehört der Bass immer nur einem Stück.</summary>
    private double _bass = 1, _bassStep;
    private long _bassWait;
    private bool _split;
    private double _l1, _l2, _r1, _r2;

    public PlayItem Item { get; }
    /// <summary>Verstärkung für gleiche Lautstärke. Ändert sie sich beim Hören, gleitet die Lautstärke dorthin.</summary>
    public float TargetLevel { get; set; } = 1;
    public string Problem { get; private set; } = "";

    public Voice(PlayItem item, ISound sound)
    {
        (Item, _sound) = (item, sound);
        new Thread(Fill) { IsBackground = true, Name = "Musik lesen", Priority = ThreadPriority.AboveNormal }.Start();
    }

    private void Fill()
    {
        var data = new float[Portion * 2];
        try
        {
            while (!_closed)
            {
                long seek;
                bool wait;
                lock (_lock) (seek, wait) = (_seek, _seek < 0 && (_finished || _written - _read > Capacity - Portion));
                if (wait) { _wake.Wait(200); continue; }
                if (seek >= 0)
                {
                    _sound.Seek(seek);
                    lock (_lock)
                    {
                        if (_seek != seek) continue;
                        (_first, _written, _read, _seek, _finished) = (seek, 0, 0, -1, false);
                    }
                }
                var n = _sound.Read(data);
                lock (_lock)
                {
                    if (_seek >= 0) continue;
                    if (n == 0) { _finished = true; continue; }
                    var at = (int)(_written % Capacity);
                    var one = Math.Min(n, Capacity - at);
                    data.AsSpan(0, one * 2).CopyTo(_store.AsSpan(at * 2));
                    data.AsSpan(one * 2, (n - one) * 2).CopyTo(_store);
                    _written += n;
                }
            }
        }
        catch (Exception e)
        {
            // Was schon im Vorrat ist, läuft noch zu Ende.
            lock (_lock) { if (!_closed) Problem = e.Message; (_finished, _seek) = (true, -1); }
        }
        finally { _sound.Dispose(); }
    }

    /// <summary>Beim Auto-DJ steht das Stück schon auf seinem ersten Schlag bereit.</summary>
    public bool Cued { get; private set; }
    public void Cue(long frame) { Seek(frame); Cued = true; }
    /// <summary>Wie schnell das Stück gerade läuft, 1 ist sein eigenes Tempo.</summary>
    public double Rate { get { lock (_lock) return _stretch?.Rate ?? 1; } }

    /// <summary>Gleicht das Tempo an und geht danach langsam zum eigenen zurück.</summary>
    public void Follow(double rate, long hold, long glide) { lock (_lock) if (_seek < 0 && Math.Abs(rate - 1) > 0.0005) _stretch = new(_read, rate, hold, glide); }

    private double _held = 1;
    /// <summary>Bleibt bei diesem Tempo, auch nach einem Sprung.</summary>
    public void Hold(double rate) { lock (_lock) { _held = rate; if (rate != 1) _stretch ??= new(_read, rate, long.MaxValue, 1); _stretch?.Steer(rate); } }
    /// <summary>Lässt ein kurzes Stück aus, ohne Knacken. Nur so weit, wie der Vorrat reicht.</summary>
    public bool Skip(double frames)
    {
        lock (_lock)
        {
            if (_seek >= 0 || _written - _read < frames + Sound.Rate / 4) return false;
            (_stretch ??= new(_read, _held, long.MaxValue, 1)).Jump(frames);
            return true;
        }
    }
    /// <summary>Genaue Stelle in Frames, auch bei geändertem Tempo.</summary>
    public double Exact { get { lock (_lock) return _seek >= 0 ? _seek : _first + (_stretch?.Now ?? _read); } }

    /// <summary>In der Mitte der Blende wechselt der Bass vom alten zum neuen Stück.</summary>
    public void SwapBass(bool take, long fade)
    {
        (_split, _bass, _bassStep) = (true, take ? 0 : 1, (take ? 1 : -1) / (fade / 16.0));
        _bassWait = fade / 2 - fade / 32;
    }

    private bool Copy(long from, float[] to)
    {
        var frames = to.Length / 2;
        if (from + frames > _written) return false;
        var at = (int)(from % Capacity);
        var one = Math.Min(frames, Capacity - at);
        _store.AsSpan(at * 2, one * 2).CopyTo(to);
        _store.AsSpan(0, (frames - one) * 2).CopyTo(to.AsSpan(one * 2));
        return true;
    }

    /// <summary>Gelesene Frames seit dem Anfang des Stücks.</summary>
    public long Position { get { lock (_lock) return _seek >= 0 ? _seek : _first + _read; } }
    public long Length { get { lock (_lock) return Math.Max(_finished ? _first + _written : _sound.Length > 0 ? _sound.Length : (long)Item.Seconds * Sound.Rate, _first + _written); } }
    public long Remaining { get { lock (_lock) return _seek >= 0 ? long.MaxValue : _finished ? _written - _read : Math.Max(_written, (_sound.Length > 0 ? _sound.Length : (long)Item.Seconds * Sound.Rate) - _first) - _read; } }
    public bool Ended { get { lock (_lock) return _finished && _seek < 0 && _read == _written; } }
    /// <summary>Genug im Vorrat, um ohne Stocken zu beginnen.</summary>
    public bool Ready { get { lock (_lock) return _seek < 0 && (_finished || _written - _read >= Sound.Rate / 2); } }
    /// <summary>Lief nichts, weil gleich ein Fehler kam?</summary>
    public bool Failed { get { lock (_lock) return Problem != "" && _written == 0; } }
    public bool Silent => _fadeStep < 0 && _fade <= 0;

    public void Seek(long frame)
    {
        lock (_lock) (_seek, _stretch, Cued) = (Math.Max(0, frame), null, false);
        _split = false;
        FadeIn(Sound.Rate / 100);
        _wake.Release();
    }

    public void FadeIn(long frames) => (_fade, _fadeStep) = (0, 1.0 / Math.Max(1, frames));
    /// <summary>Beginnt bei der jetzigen Lautstärke, auch mitten im Einblenden.</summary>
    public void FadeOut(long frames) { if (_fadeStep >= 0) _fadeStep = -Math.Max(0.001, _fade) / Math.Max(1, frames); }

    /// <summary>Mischt dazu und liefert, wie viele Frames da waren.</summary>
    public int Mix(Span<float> target)
    {
        var frames = target.Length / 2;
        if (_part.Length < target.Length) _part = new float[target.Length];
        lock (_lock)
        {
            if (_seek >= 0) return 0;
            var bent = 0;
            if (_held != 1) _stretch ??= new(_read, _held, long.MaxValue, 1);
            if (_stretch is { } stretch)
            {
                bent = stretch.Read(_part.AsSpan(0, frames * 2), Copy);
                _read = Math.Max(_read, Math.Min(stretch.Place, _written));
                // Beim eigenen Tempo angekommen oder am Ende der Datei: Ab hier geht es unverändert weiter.
                if (stretch.Done || bent < frames && _finished) (_read, _stretch) = (Math.Min(stretch.Next, _written), null);
            }
            if (_stretch != null) frames = bent;
            else
            {
                var plain = (int)Math.Min(frames - bent, _written - _read);
                var at = (int)(_read % Capacity);
                var one = Math.Min(plain, Capacity - at);
                _store.AsSpan(at * 2, one * 2).CopyTo(_part.AsSpan(bent * 2));
                _store.AsSpan(0, (plain - one) * 2).CopyTo(_part.AsSpan((bent + one) * 2));
                _read += plain;
                frames = bent + plain;
            }
        }
        if (_wake.CurrentCount == 0) _wake.Release();
        if (_level < 0) _level = TargetLevel;
        // Höchstens 4 dB in der Sekunde.
        const float glide = 1.0000104f;
        for (var i = 0; i < frames; i++)
        {
            if (_level < TargetLevel) _level = Math.Min(TargetLevel, _level * glide); else if (_level > TargetLevel) _level = Math.Max(TargetLevel, _level / glide);
            var gain = _level;
            if (_fadeStep != 0)
            {
                _fade = Math.Clamp(_fade + _fadeStep, 0, 1);
                if (_fade >= 1 && _fadeStep > 0) _fadeStep = 0;
                // Gleiche Leistung: In der Mitte sind beide Stücke 3 dB leiser, zusammen bleibt es gleich laut.
                gain *= (float)Math.Sin(_fade * Math.PI / 2);
            }
            var (left, right) = (_part[2 * i], _part[2 * i + 1]);
            if (_split)
            {
                // Unterhalb von etwa 180 Hz
                const double soft = 0.0253;
                _l1 += (left - _l1) * soft; _l2 += (_l1 - _l2) * soft;
                _r1 += (right - _r1) * soft; _r2 += (_r1 - _r2) * soft;
                if (_bassWait > 0) _bassWait--; else _bass = Math.Clamp(_bass + _bassStep, 0, 1);
                left -= (float)(_l2 * (1 - _bass));
                right -= (float)(_r2 * (1 - _bass));
                if (_bassStep > 0 && _bass >= 1) _split = false;
            }
            target[2 * i] += left * gain;
            target[2 * i + 1] += right * gain;
        }
        return frames;
    }

    public void Dispose()
    {
        _closed = true;
        _wake.Release();
    }
}
