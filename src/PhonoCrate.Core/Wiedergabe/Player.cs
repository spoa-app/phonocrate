namespace PhonoCrate.Core;

/// <summary>Einstellungen des Players. Sie stehen in derselben Datei wie alle übrigen.</summary>
public sealed record PlayerSettings
{
    public const int LongestFade = 12;
    /// <summary>0 bis 100.</summary>
    public int Volume { get; set; } = 80;
    /// <summary>Überblenden in Sekunden. Bei 0 schließen die Stücke ohne Pause aneinander an.</summary>
    public int FadeSeconds { get; set; }
    public bool SameLoudness { get; set; } = true;
    public bool Shuffle { get; set; }
    public RepeatMode Repeat { get; set; }

    public void Normalize()
    {
        Volume = Math.Clamp(Volume, 0, 100);
        FadeSeconds = Math.Clamp(FadeSeconds, 0, LongestFade);
        if (!Enum.IsDefined(Repeat)) Repeat = RepeatMode.Off;
    }
}

/// <summary>Was gerade läuft, für die Anzeige.</summary>
public sealed record PlayerState(PlayItem? Current, bool Playing, double Position, double Length, string Problem);

/// <summary>
/// Spielt die Warteschlange. <see cref="Render"/> läuft im Faden der Tonausgabe und wartet nie auf ein Laufwerk,
/// das Öffnen und Messen geschieht in eigenen Fäden. Ein laufendes Stück und alle, die gerade ausblenden, werden zusammengemischt.
/// </summary>
public sealed class Player : IDisposable
{
    private const int Block = 512;
    private static readonly long Quick = Sound.Rate * 30 / 1000;
    private readonly Lock _gate = new();
    private readonly PlayQueue _queue;
    private readonly Func<PlayItem, CancellationToken, ISound> _open;
    private readonly ISoundOutput _output;
    private readonly LoudnessStore? _store;
    private readonly AutoResetEvent _wake = new(false), _measure = new(false);
    private readonly CancellationTokenSource _closing = new();
    private readonly List<Voice> _fading = [], _gone = [];
    private Voice? _main, _next;
    /// <summary>Dieses Stück soll laufen, ist aber noch nicht offen.</summary>
    private PlayItem? _wanted;
    private CancellationTokenSource? _opening;
    private bool _playing, _changed, _finished;
    private int _failures;
    private float _master, _volume, _limit = 1;
    private int _fadeSeconds;
    private bool _same;
    private string _problem = "", _deviceProblem = "";
    private long _quietSince;

    /// <summary>Warteschlange, laufendes Stück oder Zustand haben sich geändert. Kommt aus einem Hintergrundfaden.</summary>
    public event Action? Changed;

    public Player(PlayerSettings settings, Func<PlayItem, CancellationToken, ISound> open, ISoundOutput output, LoudnessStore? store = null, PlayQueue? queue = null)
    {
        (_queue, _open, _output, _store) = (queue ?? new(), open, output, store);
        _queue.SetShuffle(settings.Shuffle);
        _queue.Repeat = settings.Repeat;
        (Volume, FadeSeconds, SameLoudness) = (settings.Volume, settings.FadeSeconds, settings.SameLoudness);
        new Thread(Direct) { IsBackground = true, Name = "Wiedergabe" }.Start();
        new Thread(MeasureAll) { IsBackground = true, Name = "Lautheit messen", Priority = ThreadPriority.BelowNormal }.Start();
    }

    // ---- Bedienung ----

    /// <summary>0 bis 100. Quadratisch, weil das Ohr gleichmäßige Schritte so empfindet.</summary>
    public int Volume { get; set { field = Math.Clamp(value, 0, 100); _volume = field * field / 10000f; } }
    public int FadeSeconds { get => _fadeSeconds; set => _fadeSeconds = Math.Clamp(value, 0, PlayerSettings.LongestFade); }
    public bool SameLoudness { get => _same; set { lock (_gate) { _same = value; Level(); } _measure.Set(); } }
    public bool Shuffle { get { lock (_gate) return _queue.Shuffle; } set => Edit(() => _queue.SetShuffle(value)); }
    public RepeatMode Repeat { get { lock (_gate) return _queue.Repeat; } set => Edit(() => _queue.Repeat = value); }
    public PlayItem[] Items { get { lock (_gate) return [.. _queue.Items]; } }

    public PlayerState State
    {
        get
        {
            lock (_gate)
            {
                var ours = _main != null && _main.Item == _queue.Current && _wanted == null ? _main : null;
                return new(_queue.Current, _playing, (ours?.Position ?? 0) / (double)Sound.Rate, (ours?.Length ?? (_queue.Current?.Seconds ?? 0) * (long)Sound.Rate) / (double)Sound.Rate,
                    _deviceProblem != "" && _playing ? _deviceProblem : _problem);
            }
        }
    }

    private void Edit(Action change)
    {
        lock (_gate) { change(); _changed = true; Level(); }
        _wake.Set();
        _measure.Set();
    }

    /// <summary>Ersetzt die Warteschlange und spielt sofort.</summary>
    public void Play(IEnumerable<PlayItem> items, PlayItem? start = null) => Edit(() =>
    {
        _queue.Replace(items, start);
        if (_queue.Current is { } first) Jump(first); else Halt();
    });

    /// <summary>Hängt an oder fügt ein. Läuft nichts, bleibt es dabei.</summary>
    public void Add(IEnumerable<PlayItem> items, int? at = null) => Edit(() => _queue.Add(items, at));
    public void Move(IReadOnlyCollection<PlayItem> items, int before) => Edit(() => _queue.Move(items, before));

    public void Remove(IReadOnlyCollection<PlayItem> items) => Edit(() =>
    {
        var running = _queue.Current;
        var last = running != null && !_queue.Items.SkipWhile(i => i != running).Any(i => !items.Contains(i));
        _queue.Remove(items);
        if (_queue.Current == running) return;
        if (_queue.Current is { } other && _playing && !last) Jump(other); else Halt();
    });

    public void Clear() => Remove(Items);

    public void Start(PlayItem item) => Edit(() => { if (_queue.Items.Contains(item)) Jump(item); });

    public void PlayPause() => Edit(() =>
    {
        if (_playing) { _playing = false; return; }
        if (_queue.Current is not { } now) return;
        if (_main != null && _wanted == null) { _playing = true; return; }
        Jump(_finished ? _queue.Items[0] : now);
    });

    public void Next() => Edit(() => { if (_queue.Next(true) is { } n) Go(n); });

    /// <summary>In den ersten Sekunden zum vorigen Stück, danach zum Anfang des laufenden.</summary>
    public void Previous() => Edit(() =>
    {
        if (_main != null && _wanted == null && (_main.Position > 3 * Sound.Rate || _queue.Previous() == null)) { _main.Seek(0); return; }
        if (_queue.Previous() is { } p) Go(p);
    });

    public void Seek(double seconds) => Edit(() => { if (_wanted == null) _main?.Seek((long)(Math.Clamp(seconds, 0, Math.Max(0, _main.Length / (double)Sound.Rate - 1)) * Sound.Rate)); });

    /// <summary>Angehalten bleibt angehalten, auch beim Blättern.</summary>
    private void Go(PlayItem item)
    {
        var playing = _playing;
        Jump(item);
        if (playing) return;
        Halt();
        _queue.Select(item);
    }

    private void Jump(PlayItem item)
    {
        item.Problem = "";
        (_problem, _failures, _finished, _playing) = ("", 0, false, true);
        Want(item);
    }

    private void Want(PlayItem item)
    {
        _queue.Select(item);
        _wanted = item;
        _opening?.Cancel();
    }

    /// <summary>Beendet das laufende Stück, die Warteschlange bleibt.</summary>
    private void Halt()
    {
        (_playing, _wanted) = (false, null);
        _opening?.Cancel();
        if (_main != null) _gone.Add(_main);
        _gone.AddRange(_fading);
        _fading.Clear();
        _main = null;
    }

    // ---- Regie: öffnen, vorbereiten, aufräumen ----

    private void Direct()
    {
        while (!_closing.IsCancellationRequested)
        {
            _wake.WaitOne(100);
            try { Turn(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { }
        }
    }

    private void Turn()
    {
        PlayItem? item;
        bool prepare, start, stop;
        List<Voice> gone;
        lock (_gate)
        {
            for (var i = _fading.Count - 1; i >= 0; i--) if (_fading[i].Silent || _fading[i].Ended) { _gone.Add(_fading[i]); _fading.RemoveAt(i); }
            if (_main is { Failed: true } broken) { Blame(broken.Item, broken.Problem); _gone.Add(broken); _main = null; }
            else if (_main is { Ended: true, Problem: not "" } half) _problem = $"{half.Item.Name}: {half.Problem}";
            if (_next is { Failed: true } bad) { Blame(bad.Item, bad.Problem); _gone.Add(bad); _next = null; }
            // Zu Ende, ohne dass schon etwas bereitstand.
            if (_playing && _wanted == null && (_main == null || _main.Ended) && _next == null)
            {
                if (_failures < 3 && _queue.Next() is { } following) { if (_main != null) _gone.Add(_main); _main = null; Want(following); }
                else { if (_failures == 0) _finished = true; Halt(); }
                _changed = true;
            }
            if (_next != null && _next.Item != (_wanted ?? _queue.Next())) { _gone.Add(_next); _next = null; }
            // Das laufende Stück ging kaputt, das nächste steht schon bereit.
            if (_playing && _wanted == null && _main == null && _next != null) { _queue.Select(_next.Item); Begin(_next); _next = null; }
            item = _wanted;
            prepare = false;
            if (item == null && _playing && _next == null && _failures < 3 && _main != null && _main.Remaining < (_fadeSeconds + 25L) * Sound.Rate) (item, prepare) = (_queue.Next(), true);
            else if (item != null && _next != null) { Begin(_next); (_next, item) = (null, null); }
            _quietSince = _playing || _master > 0 ? 0 : _quietSince == 0 ? Environment.TickCount64 : _quietSince;
            (start, stop) = (_playing, _quietSince != 0 && Environment.TickCount64 - _quietSince > 1000);
            gone = [.. _gone];
            _gone.Clear();
            if (item != null) { _opening?.Dispose(); _opening = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token); }
        }
        foreach (var v in gone) v.Dispose();
        if (start) _output.Start(Render, p => { lock (_gate) (_deviceProblem, _changed) = (p, true); _wake.Set(); });
        // Ein offenes Tongerät hielte den Rechner wach.
        else if (stop) _output.Stop();
        Tell();
        if (item != null) Open(item, prepare, _opening!.Token);
    }

    private void Tell()
    {
        lock (_gate) { if (!_changed) return; _changed = false; }
        Changed?.Invoke();
    }

    private void Blame(PlayItem item, string problem)
    {
        (item.Problem, _problem, _changed) = (problem, $"{item.Name}: {problem}", true);
        _failures++;
    }

    private void Open(PlayItem item, bool prepare, CancellationToken ct)
    {
        Voice? voice = null;
        var problem = "";
        try
        {
            List<PlayItem> run;
            lock (_gate) run = _same ? _queue.AlbumRun(item) : [];
            foreach (var i in run.Where(i => i.Loudness == null)) i.Loudness = _store?.Find(i.Path);
            voice = new(item, _open(item, ct));
            // Erst loslegen, wenn etwas da ist. Sonst stockt der Anfang.
            while (!voice.Ready && !voice.Failed) { ct.ThrowIfCancellationRequested(); Thread.Sleep(5); }
        }
        catch (OperationCanceledException) { voice?.Dispose(); return; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or DllNotFoundException) { problem = e.Message; }
        lock (_gate)
        {
            if (voice is { Failed: true }) { problem = voice.Problem; _gone.Add(voice); voice = null; }
            if (ct.IsCancellationRequested) { if (voice != null) _gone.Add(voice); return; }
            if (voice == null)
            {
                Blame(item, problem);
                if (!prepare)
                {
                    _wanted = null;
                    if (_failures < 3 && _queue.Next(true) is { } other && other != item) Want(other); else Halt();
                }
            }
            else if (prepare) _next = voice;
            else Begin(voice);
            Level();
        }
        _wake.Set();
        _measure.Set();
    }

    /// <summary>Löst das laufende Stück ab, weil jemand gesprungen ist.</summary>
    private void Begin(Voice voice)
    {
        if (_main != null) { _main.FadeOut(Quick); _fading.Add(_main); voice.FadeIn(Quick); }
        (_main, _wanted, _changed) = (voice, null, true);
        Level();
    }

    // ---- Mischen ----

    /// <summary>Der nächste Abschnitt der Musik. Öffentlich, damit sich jede Blende ohne Tongerät nachrechnen lässt.</summary>
    public void Render(Span<float> target)
    {
        target.Clear();
        lock (_gate)
            for (var at = 0; at < target.Length; at += Block * 2) RenderBlock(target[at..Math.Min(target.Length, at + Block * 2)]);
    }

    private void RenderBlock(Span<float> block)
    {
        var goal = _playing ? _volume : 0;
        if (!_playing && _master == 0) return;
        var frames = block.Length / 2;
        if (_playing && _fadeSeconds > 0 && _wanted == null && _main != null && _next is { Ready: true })
        {
            // Kurze Stücke blenden höchstens über ihre halbe Länge, sonst wären sie nie allein zu hören.
            var fade = Math.Min((long)_fadeSeconds * Sound.Rate, Math.Min(_main.Length, _next.Length) / 2);
            if (_main.Remaining is var left && left <= fade && left > 0)
            {
                _main.FadeOut(left);
                _next.FadeIn(left);
                _fading.Add(_main);
                Promote();
            }
        }
        foreach (var v in _fading) v.Mix(block);
        for (var at = 0; at < frames && _main != null;)
        {
            var n = _main.Mix(block[(at * 2)..]);
            at += n;
            if (_main.Ended && _next is { Ready: true } && _wanted == null)
            {
                _gone.Add(_main);
                Promote();
            }
            else if (n == 0) break;
        }
        for (var i = 0; i < frames; i++)
        {
            var volume = _master + (goal - _master) * (i + 1) / frames;
            var (left, right) = (block[2 * i] * volume, block[2 * i + 1] * volume);
            // Zwei laute Stücke zusammen können übersteuern. Dann regelt das hier kurz herunter.
            var peak = Math.Max(Math.Abs(left), Math.Abs(right));
            _limit = Math.Min(_limit + (1 - _limit) * 0.0002f, peak > 0.98f ? 0.98f / peak : 1);
            (block[2 * i], block[2 * i + 1]) = (left * _limit, right * _limit);
        }
        _master = goal;
    }

    private void Promote()
    {
        _main = _next;
        _next = null;
        _queue.Select(_main!.Item);
        (_changed, _failures) = (true, 0);
        Level();
        _wake.Set();
        _measure.Set();
    }

    // ---- Gleiche Lautstärke ----

    private void Level()
    {
        foreach (var v in new[] { _main, _next })
            if (v != null) v.TargetLevel = _same ? Loudness.GainFor(_queue.AlbumRun(v.Item).Where(i => i.Loudness != null).Select(i => (i.Loudness!, (double)Math.Max(1, i.Seconds)))) : 1;
    }

    private void MeasureAll()
    {
        while (!_closing.IsCancellationRequested)
        {
            PlayItem? item = null;
            lock (_gate)
                if (_same && _playing && _queue.Current is { } now)
                {
                    // Zuerst, was läuft und gleich kommt, dann der Rest des Albums und die nächsten Stücke.
                    var at = _queue.Items.ToList().IndexOf(now);
                    IEnumerable<PlayItem?> order = [now, _queue.Next(), .. _queue.AlbumRun(now), .. _queue.Items.Skip(at).Take(5)];
                    item = order.FirstOrDefault(i => i is { Loudness: null, Unmeasurable: false, Problem: "" });
                }
            if (item == null) { _measure.WaitOne(5000); continue; }
            try
            {
                var value = _store?.Find(item.Path);
                if (value == null)
                {
                    using var sound = _open(item, _closing.Token);
                    value = Loudness.Measure(sound, _closing.Token);
                    _store?.Add(item.Path, value);
                }
                lock (_gate) { item.Loudness = value; Level(); }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException or DllNotFoundException) { item.Unmeasurable = true; }
        }
    }

    public void Dispose()
    {
        _closing.Cancel();
        _output.Stop();
        lock (_gate)
        {
            Halt();
            if (_next != null) _gone.Add(_next);
            _next = null;
            foreach (var v in _gone) v.Dispose();
            _gone.Clear();
        }
        _wake.Set();
        _measure.Set();
        _store?.Save();
    }
}
