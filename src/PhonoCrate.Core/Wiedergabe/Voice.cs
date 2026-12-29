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
        lock (_lock) _seek = Math.Max(0, frame);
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
            frames = (int)Math.Min(frames, _written - _read);
            var at = (int)(_read % Capacity);
            var one = Math.Min(frames, Capacity - at);
            _store.AsSpan(at * 2, one * 2).CopyTo(_part);
            _store.AsSpan(0, (frames - one) * 2).CopyTo(_part.AsSpan(one * 2));
            _read += frames;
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
            target[2 * i] += _part[2 * i] * gain;
            target[2 * i + 1] += _part[2 * i + 1] * gain;
        }
        return frames;
    }

    public void Dispose()
    {
        _closed = true;
        _wake.Release();
    }
}
