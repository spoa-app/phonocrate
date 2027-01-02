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
    /// <summary>Sucht das nächste Stück nach dem Tempo aus und mischt im Takt.</summary>
    public bool AutoDj { get; set; }
    public EqualizerSettings Equalizer { get; set; } = new();
    public MeterKind Meter { get; set; }
    /// <summary>Die Anzeige und der Equalizer über der Abspielleiste sind aufgeklappt.</summary>
    public bool MeterOpen { get; set; } = true;
    public bool EqualizerOpen { get; set; }

    public void Normalize()
    {
        Equalizer = (Equalizer ?? new()).Checked();
        if (!Enum.IsDefined(Meter)) Meter = MeterKind.Needles;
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
    private Opening? _opening;
    private bool _playing, _changed, _finished;
    private int _failures;
    private float _master, _volume, _limit = 1;
    private int _fadeSeconds;
    private bool _same, _dj;
    /// <summary>Diese Stücke hat jemand selbst an ihre Stelle gesetzt, dort bleiben sie.</summary>
    private readonly HashSet<PlayItem> _placed = [];
    /// <summary>So viele Schläge lang laufen beim Auto-DJ beide Stücke.</summary>
    private const int MixBeats = 16;
    /// <summary>Blende des Auto-DJ, wenn das Tempo nicht passt und niemand eine eingestellt hat.</summary>
    private const int PlainFade = 6;
    private string _problem = "", _deviceProblem = "";
    private long _quietSince;

    /// <summary>Warteschlange, laufendes Stück oder Zustand haben sich geändert. Kommt aus einem Hintergrundfaden.</summary>
    public event Action? Changed;

    public Player(PlayerSettings settings, Func<PlayItem, CancellationToken, ISound> open, ISoundOutput output, LoudnessStore? store = null, PlayQueue? queue = null)
    {
        (_queue, _open, _output, _store) = (queue ?? new(), open, output, store);
        (Meter, MeterKind, Tone) = (new(() => output.Delay), settings.Meter, settings.Equalizer);
        _queue.SetShuffle(settings.Shuffle);
        _queue.Repeat = settings.Repeat;
        (Volume, FadeSeconds, SameLoudness) = (settings.Volume, settings.FadeSeconds, settings.SameLoudness);
        _dj = settings.AutoDj;
        new Thread(Direct) { IsBackground = true, Name = "Wiedergabe" }.Start();
        new Thread(MeasureAll) { IsBackground = true, Name = "Lautheit messen", Priority = ThreadPriority.BelowNormal }.Start();
    }

    // ---- Bedienung ----

    /// <summary>0 bis 100. Quadratisch, weil das Ohr gleichmäßige Schritte so empfindet.</summary>
    public int Volume { get; set { field = Math.Clamp(value, 0, 100); _volume = field * field / 10000f; } }
    public int FadeSeconds { get => _fadeSeconds; set => _fadeSeconds = Math.Clamp(value, 0, PlayerSettings.LongestFade); }
    /// <summary>Hört für die Aussteuerungsanzeige zu, vor dem Lautstärkeregler: Auch leise gestellt schlägt sie voll aus.</summary>
    public Meter Meter { get; }
    public MeterKind MeterKind { get; set; }
    private readonly Equalizer _equalizer = new();
    /// <summary>Klang, für jedes Stück oder passend zu seinem Bereich.</summary>
    public EqualizerSettings Tone { get; set { field = value; lock (_gate) Tune(); } }
    private void Tune() => _equalizer.Set(Tone.Curve((_main?.Item ?? _queue.Current)?.Area));
    public bool SameLoudness { get => _same; set { lock (_gate) { _same = value; _changed = true; Level(); } _wake.Set(); _measure.Set(); } }
    /// <summary>Wählt das nächste Stück nach dem Tempo aus und mischt es im Takt hinein.</summary>
    public bool AutoDj { get { lock (_gate) return _dj; } set => Edit(() =>
    {
        if (_dj == value) return;
        _dj = value;
        _placed.Clear();
        // Das schon Vorbereitete steht an der falschen Stelle oder ist das falsche Stück.
        if (_next != null && _wanted == null) { _gone.Add(_next); _next = null; }
    }); }
    /// <summary>Der Auto-DJ kennt das Tempo der nächsten Stücke noch nicht alle.</summary>
    public bool Listening { get { lock (_gate) return Dj && _playing && _queue.Current is { } now && _queue.Choices().Take(Ahead).Prepend(now).Any(i => i is { Beat: null, Unmeasurable: false, Problem: "" }); } }
    /// <summary>So viele Stücke hört sich der Auto-DJ im Voraus an.</summary>
    private const int Ahead = 25;
    /// <summary>Ein einzelnes Stück in Dauerschleife braucht keinen DJ.</summary>
    private bool Dj => _dj && _queue.Repeat != RepeatMode.One;
    public bool Shuffle { get { lock (_gate) return _queue.Shuffle; } set => Edit(() => _queue.SetShuffle(value)); }
    public RepeatMode Repeat { get { lock (_gate) return _queue.Repeat; } set => Edit(() => _queue.Repeat = value); }
    /// <summary>Was als Nächstes kommt.</summary>
    public List<PlayItem> Upcoming(int count) { lock (_gate) return _queue.Upcoming(count); }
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
        lock (_gate) { change(); Pick(); _changed = true; Level(); }
        _wake.Set();
        _measure.Set();
    }

    /// <summary>Ersetzt die Warteschlange und spielt sofort.</summary>
    public void Play(IEnumerable<PlayItem> items, PlayItem? start = null) => Edit(() =>
    {
        _placed.Clear();
        _queue.Replace(items, start);
        if (_queue.Current is { } first) Jump(first); else Halt();
    });

    /// <summary>Hängt an oder fügt ein. Läuft nichts, bleibt es dabei.</summary>
    public void Add(IEnumerable<PlayItem> items, int? at = null)
        => Edit(() => { var fresh = items.ToList(); if (at != null) _placed.UnionWith(fresh); _queue.Add(fresh, at); });
    public void Move(IReadOnlyCollection<PlayItem> items, int before) => Edit(() => { _placed.UnionWith(items); _queue.Move(items, before); });

    public void Remove(IReadOnlyCollection<PlayItem> items) => Edit(() =>
    {
        var running = _queue.Current;
        var last = running != null && !_queue.Items.SkipWhile(i => i != running).Any(i => !items.Contains(i));
        _queue.Remove(items);
        if (_queue.Current == running) return;
        if (_queue.Current is { } other && _playing && !last) Jump(other); else Halt();
    });

    public void Clear() => Remove(Items);

    /// <summary>Die Musik ist umgezogen, die Warteschlange zieht mit.</summary>
    public void Renamed(IReadOnlyDictionary<string, string> paths) => Edit(() =>
    {
        foreach (var i in _queue.Items) if (paths.TryGetValue(i.Path, out var now)) (i.Path, i.Problem) = (now, "");
    });

    public void Start(PlayItem item) => Edit(() => { if (_queue.Items.Contains(item)) Jump(item); });

    public void PlayPause() => Edit(() =>
    {
        if (_playing) { _playing = false; return; }
        if (_queue.Current is not { } now) return;
        if (_main != null && _wanted == null) { _playing = true; return; }
        Jump(_finished ? _queue.Items[0] : now);
    });

    public void Pause() => Edit(() => _playing = false);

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
        // Wird es ohnehin gerade geöffnet, genügt das.
        if (_opening is { } running) if (running.Item == item && running.Path == item.Path) running.Prepare = false; else Forget();
    }

    /// <summary>Ein Stück, das gerade in einem eigenen Faden aufgeht. Hängt sein Laufwerk, hängt nur dieser Faden.</summary>
    private sealed class Opening(PlayItem item, bool prepare, CancellationToken closing)
    {
        private readonly CancellationTokenSource _stop = CancellationTokenSource.CreateLinkedTokenSource(closing);
        public PlayItem Item => item;
        public string Path { get; } = item.Path;
        /// <summary>Das Stück ist erst als Nächstes an der Reihe.</summary>
        public bool Prepare { get; set; } = prepare;
        public CancellationToken Token => _stop.Token;
        public void Cancel() => _stop.Cancel();
        public void Close() => _stop.Dispose();
    }

    private void Forget()
    {
        _opening?.Cancel();
        _opening = null;
    }

    /// <summary>Beendet das laufende Stück, die Warteschlange bleibt.</summary>
    private void Halt()
    {
        (_playing, _wanted) = (false, null);
        Forget();
        if (_main != null) _gone.Add(_main);
        _gone.AddRange(_fading);
        _fading.Clear();
        _main = null;
    }

    // ---- Auto-DJ ----

    /// <summary>So viele Stücke stehen beim Auto-DJ im Voraus fest, damit man sieht, was kommt.</summary>
    private const int Planned = 3;

    /// <summary>Stellt die Stücke nach vorn, die am besten aufeinander passen. Solange noch gemessen wird, kann sich das ändern.</summary>
    private void Pick()
    {
        if (!Dj || _wanted != null || _queue.Current is not { } from) return;
        for (var n = 0; n < Planned && from.Beat is { } now; n++)
        {
            var current = from;
            var choices = _queue.Choices(n == 0 ? null : from);
            if (choices.Count == 0) return;
            var best = choices[0];
            // Was schon bereitsteht oder von Hand gesetzt ist, bleibt.
            if (choices.Count > 1 && !(n == 0 && _next != null) && !_placed.Contains(best))
                best = choices.Select((item, at) => (item, Cost: Misfit(now, current, item) + Math.Min(at, 200) * 0.002)).MinBy(c => c.Cost).item;
            if (best != choices[0]) { _queue.Bring(best, from); _changed = true; }
            from = best;
        }
    }

    /// <summary>0 passt genau. Dieselbe Band zweimal hintereinander ist zweite Wahl.</summary>
    private static double Misfit(Beat now, PlayItem current, PlayItem item)
    {
        var again = item.Artist != "" && item.Artist.Equals(current.Artist, StringComparison.CurrentCultureIgnoreCase) ? 0.5 : 0;
        if (item.Beat is not { } next) return 3 + again;
        if (!now.Steady || !next.Steady) return 2 + again;
        var off = Math.Abs(Math.Log2(Beat.Ratio(now, next)));
        return (Beat.Fits(now, next) ? off * 10 : 1.5 + off) + again;
    }

    /// <summary>Wo und wie das bereitstehende Stück beginnt.</summary>
    /// <param name="Wait">Frames bis dahin.</param>
    /// <param name="Rate">0 heißt: einfach überblenden.</param>
    private readonly record struct Mixing(long Wait, long Fade, double Rate);

    private Mixing? Plan()
    {
        if (!Dj || !_playing || _wanted != null || _main is not { } main || _next is not { Ready: true } next || main.Remaining == long.MaxValue) return null;
        var (now, then) = (main.Item.Beat, next.Item.Beat);
        double at = main.Position, length = main.Length;
        var end = now is { End: > 0 } ? Math.Min(length, now.End * Sound.Rate) : length;
        var half = Math.Min(length, next.Length) / 2;
        // Gerade erst hineingemischt: Bis das Tempo wieder das eigene ist, lässt sich nicht danach rechnen.
        if (next.Cued && main.Rate == 1 && Beat.Fits(now, then))
        {
            var beat = 60 / now!.LastBpm * Sound.Rate;
            // Bei langsamen Stücken genügt die Hälfte, sonst zieht es sich.
            var fade = beat * (now.LastBpm < 90 ? MixBeats / 2 : MixBeats);
            if (fade <= half)
            {
                // Am Anfang eines Takts. Ist der verpasst, weil jemand gesprungen ist, dann am nächsten.
                var (grid, bar) = (now.Last * Sound.Rate, beat * 4);
                var start = grid + Math.Floor((end - fade - grid) / bar) * bar;
                if (start < at - 64) start = grid + Math.Ceiling((at - 64 - grid) / bar) * bar;
                fade = Math.Min(fade, length - start);
                if (fade >= 2 * beat) return new((long)Math.Max(0, Math.Round(start - at)), (long)fade, Beat.Ratio(now, then!));
            }
        }
        var plain = Math.Min((_fadeSeconds > 0 ? _fadeSeconds : PlainFade) * (double)Sound.Rate, half);
        var from = Math.Max(at, end - plain);
        plain = Math.Min(plain, length - from);
        return plain < Sound.Rate / 4 ? null : new((long)(from - at), (long)plain, 0);
    }

    private void Mix(Mixing m)
    {
        var (old, fresh) = (_main!, _next!);
        old.FadeOut(m.Fade);
        fresh.FadeIn(m.Fade);
        if (m.Rate > 0)
        {
            old.SwapBass(false, m.Fade);
            fresh.SwapBass(true, m.Fade);
            fresh.Follow(m.Rate, m.Fade, 12 * Sound.Rate);
        }
        _fading.Add(old);
        Promote();
    }

    // ---- Regie: öffnen, vorbereiten, aufräumen ----

    private void Direct()
    {
        while (!_closing.IsCancellationRequested)
        {
            _wake.WaitOne(100);
            try { Turn(); }
            catch (Exception) { }
        }
    }

    private void Turn()
    {
        PlayItem? item;
        Opening? open = null;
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
            if (item == null && _playing && _next == null && _failures < 3 && _main != null && _main.Remaining - Tail() < (Dj ? 45L : _fadeSeconds + 25L) * Sound.Rate) (item, prepare) = (_queue.Next(), true);
            else if (item != null && _next != null) { Begin(_next); (_next, item) = (null, null); }
            _quietSince = _playing || _master > 0 ? 0 : _quietSince == 0 ? Environment.TickCount64 : _quietSince;
            (start, stop) = (_playing, _quietSince != 0 && Environment.TickCount64 - _quietSince > 1000);
            gone = [.. _gone];
            _gone.Clear();
            if (item != null && (_opening == null || _opening.Item != item || _opening.Path != item.Path)) { Forget(); open = _opening = new(item, prepare, _closing.Token); }
        }
        foreach (var v in gone) v.Dispose();
        if (start) _output.Start(Render, p => { lock (_gate) (_deviceProblem, _changed) = (p, true); _wake.Set(); });
        // Ein offenes Tongerät hielte den Rechner wach.
        else if (stop) _output.Stop();
        Tell();
        if (open != null) new Thread(() => Open(open)) { IsBackground = true, Name = "Musik öffnen" }.Start();
    }

    /// <summary>So viel vom Ende lässt der Auto-DJ weg.</summary>
    private long Tail() => Dj && _main!.Item.Beat is { End: > 0 } b ? Math.Max(0, _main.Length - (long)(b.End * Sound.Rate)) : 0;

    /// <summary>Holt, was schon früher gemessen wurde.</summary>
    private void Recall(PlayItem item)
    {
        item.Loudness ??= _store?.Find(item.Path);
        item.Beat ??= _store?.FindBeat(item.Path);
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

    private void Open(Opening opening)
    {
        var (item, ct) = (opening.Item, opening.Token);
        Voice? voice = null;
        var problem = "";
        try
        {
            List<PlayItem> run;
            lock (_gate) run = _same ? _queue.AlbumRun(item) : [];
            foreach (var i in run.Where(i => i.Loudness == null)) Recall(i);
            Recall(item);
            voice = new(item, _open(item, ct));
            bool cue;
            lock (_gate) cue = opening.Prepare && Dj;
            if (cue && item.Beat is { } beat) voice.Cue((long)((beat.Steady ? beat.First : beat.Start) * Sound.Rate));
            // Erst loslegen, wenn etwas da ist. Sonst stockt der Anfang.
            while (!voice.Ready && !voice.Failed) { ct.ThrowIfCancellationRequested(); Thread.Sleep(5); }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) 
        {
            voice?.Dispose();
            lock (_gate) if (_opening != opening) opening.Close();
            return;
        }
        catch (Exception e) { problem = e.Message; }
        lock (_gate)
        {
            // Inzwischen ist etwas anderes an der Reihe.
            if (_opening != opening) { if (voice != null) _gone.Add(voice); opening.Close(); return; }
            _opening = null;
            opening.Close();
            var prepare = opening.Prepare;
            if (voice is { Failed: true }) { problem = voice.Problem; _gone.Add(voice); voice = null; }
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
            for (var at = 0; at < target.Length;)
            {
                var frames = Math.Min(Block, (target.Length - at) / 2);
                // Der Einsatz kommt auf das Sample genau, deshalb endet der Block davor.
                if (Plan() is { } mix) if (mix.Wait == 0) Mix(mix); else frames = (int)Math.Min(frames, mix.Wait);
                RenderBlock(target.Slice(at, frames * 2));
                at += frames * 2;
            }
    }

    private void RenderBlock(Span<float> block)
    {
        var goal = _playing ? _volume : 0;
        if (!_playing && _master == 0) return;
        var frames = block.Length / 2;
        if (_playing && _fadeSeconds > 0 && !Dj && _wanted == null && _main != null && _next is { Ready: true })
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
        _equalizer.Apply(block);
        Meter.Write(block);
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
        Pick();
        Level();
        _wake.Set();
        _measure.Set();
    }

    // ---- Gleiche Lautstärke ----

    private void Level()
    {
        Tune();
        foreach (var v in new[] { _main, _next })
            // Der Auto-DJ stellt die Stücke um, da zählt jedes für sich.
            if (v != null) v.TargetLevel = _same || Dj ? Loudness.GainFor((Dj ? [v.Item] : _queue.AlbumRun(v.Item)).Where(i => i.Loudness != null).Select(i => (i.Loudness!, (double)Math.Max(1, i.Seconds)))) : 1;
    }

    private void MeasureAll()
    {
        while (!_closing.IsCancellationRequested)
        {
            PlayItem? item = null;
            lock (_gate)
                if ((_same || Dj) && _playing && _queue.Current is { } now)
                {
                    // Zuerst, was läuft und gleich kommt, dann der Rest des Albums und die nächsten Stücke.
                    var at = _queue.Items.ToList().IndexOf(now);
                    IEnumerable<PlayItem?> order = [now, _queue.Next(), .. _queue.AlbumRun(now), .. _queue.Items.Skip(at).Take(5)];
                    if (Dj) order = order.Concat(_queue.Choices().Take(Ahead));
                    item = order.FirstOrDefault(i => i is { Unmeasurable: false, Problem: "" } && (i.Loudness == null || Dj && i.Beat == null));
                }
            if (item == null) { _measure.WaitOne(5000); continue; }
            try
            {
                Recall(item);
                bool dj;
                lock (_gate) dj = Dj;
                if (item.Loudness == null || dj && item.Beat == null)
                {
                    var finder = new BeatFinder();
                    using var sound = dj ? new Tap(_open(item, _closing.Token), finder) : _open(item, _closing.Token);
                    var value = Loudness.Measure(sound, _closing.Token);
                    // Hörbücher und lange Mitschnitte sind hier noch nicht zu Ende.
                    var beat = dj ? finder.Finish(sound.Read(new float[2]) == 0) : null;
                    _store?.Add(item.Path, value, beat);
                    lock (_gate) (item.Loudness, item.Beat) = (value, beat);
                }
                lock (_gate) { Pick(); Level(); _changed = true; }
                _wake.Set();
            }
            catch (OperationCanceledException) { return; }
            catch (Exception) { item.Unmeasurable = true; }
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
        // Beim Beenden darf eine hängende Datei nicht aufhalten.
        if (_store != null) try { Patience.Run("Lautheit", _store.Save); } catch (IOException) { }
    }
}
