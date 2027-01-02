using System.Diagnostics;

namespace PhonoCrate.Core;

/// <summary>Was ein Deck gerade tut, für die Anzeige.</summary>
/// <param name="Bpm">Tempo, wie es gerade zu hören ist. 0, solange es unbekannt ist.</param>
/// <param name="Reading">Tempo und Wellenform entstehen noch.</param>
/// <param name="InTime">Folgt dem Tempo und dem Takt des anderen Decks.</param>
/// <param name="TooFar">Soll folgen, aber das Tempo liegt zu weit weg.</param>
public sealed record DeckState(PlayItem? Item, bool Loading, bool Reading, bool Playing, double Position, double Length, double Rate, double Bpm, bool InTime, bool TooFar, Waveform? Wave, BeatTrack? Beats, string Problem);

/// <summary>
/// Zwei Stücke, von Hand gemischt. Jedes hat eigenes Tempo und eigene Lautstärke, der Überblendregler verteilt zwischen ihnen.
/// Wie beim <see cref="Player"/> wartet <see cref="Render"/> nie auf ein Laufwerk.
/// </summary>
public sealed class Decks : IDisposable
{
    /// <summary>So weit lässt sich das Tempo von Hand verstellen.</summary>
    public const double MostChange = 0.16;
    private const int Block = 512;

    private sealed class Deck
    {
        public PlayItem? Item;
        public Voice? Voice;
        public CancellationTokenSource? Work;
        public Waveform? Wave;
        public BeatTrack? Beats;
        public bool Loading, Reading, Playing, Sync, TooFar;
        /// <summary>Noch nie bewegt: Dann darf der Einsatz auf den ersten Schlag rücken, sobald er bekannt ist.</summary>
        public bool Untouched;
        public double Rate = 1, Cue;
        /// <summary>So viele Schläge darf das Einpassen in den Takt überspringen, 0 heißt: Es passt schon.</summary>
        public int Align;
        public int Volume = 100;
        public float Gain;
        public string Problem = "";
        public Meter Meter = null!;
        // Für die Anzeige: Stelle am Ende des letzten berechneten Abschnitts, und ab wo sie zu hören war.
        public double Rendered, From;
        public long At;
    }

    private readonly Lock _gate = new();
    private readonly Deck[] _decks = [new(), new()];
    private readonly Func<PlayItem, CancellationToken, ISound> _open;
    private readonly ISoundOutput _output;
    private readonly LoudnessStore? _store;
    private readonly Timer _quiet;
    private float[] _part = [];
    private float _volume = 1, _limit = 1;
    private double _cross, _glide;
    private bool _closed, _running;
    private long _quietSince;
    private string _device = "";

    /// <summary>Ein Deck beginnt zu spielen. Kommt, bevor der erste Ton zu hören ist.</summary>
    public event Action? Started;

    public Decks(Func<PlayItem, CancellationToken, ISound> open, ISoundOutput output, LoudnessStore? store = null)
    {
        (_open, _output, _store) = (open, output, store);
        foreach (var d in _decks) d.Meter = new(() => output.Delay);
        _quiet = new(_ => Rest(), null, 250, 250);
    }

    // ---- Bedienung ----

    /// <summary>Gesamtlautstärke, 0 bis 100.</summary>
    public int Volume { get; set { field = Math.Clamp(value, 0, 100); _volume = field * field / 10000f; } } = 100;
    /// <summary>Klang für beide Decks zusammen. Welcher Bereich gilt, ist bei zwei Stücken nicht eindeutig, deshalb zählen nur die Regler.</summary>
    public EqualizerSettings Tone { set => _equalizer.Set(value.Curve(null)); }
    private readonly Equalizer _equalizer = new();
    /// <summary>Hört einem Deck zu, vor dem Überblendregler.</summary>
    public Meter MeterOf(int side) => _decks[side].Meter;
    /// <summary>Überblendregler: 0 ist ganz links, 1 ganz rechts.</summary>
    public double Cross { get { lock (_gate) return _cross; } set { lock (_gate) (_cross, _glide) = (Math.Clamp(value, 0, 1), 0); } }
    /// <summary>Der Regler wandert gerade von selbst.</summary>
    public bool Gliding { get { lock (_gate) return _glide != 0; } }
    public bool Playing { get { lock (_gate) return _decks.Any(d => d.Playing); } }
    /// <summary>Fehler des Tongeräts.</summary>
    public string Problem { get { lock (_gate) return Playing ? _device : ""; } }

    public DeckState this[int side]
    {
        get
        {
            lock (_gate)
            {
                var d = _decks[side];
                var bpm = d.Beats != null && d.Voice != null ? d.Beats.Bpm(d.Voice.Exact / Sound.Rate) : d.Item?.Beat is { Steady: true } b ? b.Bpm : 0;
                return new(d.Item, d.Loading, d.Reading, d.Playing, Shown(d), (d.Voice?.Length ?? (d.Item?.Seconds ?? 0) * (long)Sound.Rate) / (double)Sound.Rate, d.Rate, bpm * d.Rate, d.Sync, d.Sync && d.TooFar,
                    d.Wave, d.Beats, d.Voice is { Problem: not "" } v ? v.Problem : d.Problem);
            }
        }
    }

    /// <summary>Was in diesem Augenblick zu hören ist. Der Ton ist der Berechnung ein Stück hinterher.</summary>
    private double Shown(Deck d)
    {
        if (d.Voice == null) return 0;
        if (d.At == 0) return d.Voice.Exact / Sound.Rate;
        var heard = d.Rendered + (Stopwatch.GetElapsedTime(d.At).TotalSeconds - _output.Delay) * d.Rate;
        return Math.Clamp(heard, Math.Min(d.From, d.Rendered), d.Rendered);
    }

    /// <summary>Legt ein Stück auf. Auf einem laufenden Deck bleibt das alte.</summary>
    public void Load(int side, PlayItem item)
    {
        CancellationToken ct;
        Voice? old;
        var d = _decks[side];
        lock (_gate)
        {
            if (d.Playing || _closed) return;
            d.Work?.Cancel();
            old = d.Voice;
            d.Work = new();
            ct = d.Work.Token;
            (d.Item, d.Voice, d.Wave, d.Beats, d.Loading, d.Reading, d.Untouched, d.Rate, d.Cue, d.TooFar, d.Problem, d.At) = (item, null, null, null, true, true, true, 1, 0, false, "", 0);
        }
        old?.Dispose();
        new Thread(() => Prepare(d, item, ct)) { IsBackground = true, Name = "Deck laden" }.Start();
    }

    public void PlayPause(int side)
    {
        lock (_gate)
        {
            var d = _decks[side];
            if (d.Voice == null) return;
            if (d.Playing) { d.Playing = false; return; }
            if (d.Voice.Ended) Go(d, d.Cue);
            Begin(d);
        }
        Started?.Invoke();
        _output.Start(Render, p => { lock (_gate) _device = p; });
    }

    private void Begin(Deck d)
    {
        (d.Playing, d.Untouched, d.Align, _running, _quietSince) = (true, false, 4, true, 0);
        (d.From, d.Rendered, d.At) = (d.Voice!.Exact / Sound.Rate, d.Voice.Exact / Sound.Rate, 0);
    }

    public void Pause() { lock (_gate) foreach (var d in _decks) d.Playing = false; }

    public void Seek(int side, double seconds)
    {
        lock (_gate)
            if (_decks[side] is { Voice: { } voice } d)
            {
                d.Untouched = false;
                Go(d, Math.Clamp(seconds, 0, Math.Max(0, voice.Length / (double)Sound.Rate - 1)));
            }
    }

    /// <summary>Zurück zum ersten Schlag.</summary>
    public void Back(int side) { lock (_gate) if (_decks[side] is { Voice: not null } d) Go(d, d.Cue); }

    private static void Go(Deck d, double seconds)
    {
        d.Voice!.Seek((long)(seconds * Sound.Rate));
        (d.From, d.Rendered, d.At, d.Align) = (seconds, seconds, 0, 4);
    }

    /// <summary>1 ist das eigene Tempo. Wer selbst daran dreht, folgt nicht mehr dem anderen Deck.</summary>
    public void SetRate(int side, double rate)
    {
        lock (_gate)
        {
            var d = _decks[side];
            (d.Rate, d.Sync) = (Math.Clamp(rate, 1 - MostChange, 1 + MostChange), false);
            d.Voice?.Hold(d.Rate);
        }
    }

    /// <summary>Folgt dem anderen Deck. Immer nur eines folgt, sonst liefen sie im Kreis.</summary>
    public void SetSync(int side, bool on)
    {
        lock (_gate)
        {
            var d = _decks[side];
            if (d.Sync == on) return;
            // Mitten im Hören nur bis zum nächsten Schlag, ein ganzer Takt fiele auf.
            (d.Sync, d.Align, d.TooFar) = (on, 1, false);
            if (on) _decks[1 - side].Sync = false;
            if (on) Follow(d, _decks[1 - side]);
        }
    }

    public int GetVolume(int side) { lock (_gate) return _decks[side].Volume; }
    public void SetVolume(int side, int volume) { lock (_gate) _decks[side].Volume = Math.Clamp(volume, 0, 100); }

    /// <summary>Lässt den Regler zur anderen Seite wandern und startet das Deck dort, wenn es noch steht.</summary>
    public void Glide(double seconds)
    {
        int to;
        bool start;
        lock (_gate)
        {
            to = _glide != 0 ? _glide > 0 ? 0 : 1 : _cross < 0.5 ? 1 : 0;
            if (_decks[to].Voice is not { Ended: false } && !_decks[to].Playing) return;
            _glide = (to == 1 ? 1 : -1) / (seconds * Sound.Rate);
            start = !_decks[to].Playing;
        }
        if (start) PlayPause(to);
    }

    // ---- Laden ----

    private void Prepare(Deck d, PlayItem item, CancellationToken ct)
    {
        Voice? voice = null;
        try
        {
            voice = new(item, _open(item, ct));
            item.Loudness ??= _store?.Find(item.Path);
            if (item.Loudness is { } known) voice.TargetLevel = Level(item, known);
            while (!voice.Ready && !voice.Failed) { ct.ThrowIfCancellationRequested(); Thread.Sleep(5); }
            if (voice.Failed) throw new IOException(voice.Problem);
            var wave = new Waveform(voice.Length);
            lock (_gate)
            {
                ct.ThrowIfCancellationRequested();
                (d.Voice, d.Loading, d.Wave) = (voice, false, wave);
                if (d.Rate != 1) voice.Hold(d.Rate);
            }
            var mine = voice;
            voice = null;
            var finder = new BeatFinder();
            using var sound = new Tap(_open(item, ct), finder, wave);
            var loudness = Loudness.Measure(sound, ct);
            var beat = finder.Finish(sound.Read(new float[2]) == 0);
            var beats = finder.Track(beat);
            _store?.Add(item.Path, loudness, beat);
            lock (_gate)
            {
                ct.ThrowIfCancellationRequested();
                (item.Loudness, item.Beat) = (loudness, beat);
                mine.TargetLevel = Level(item, loudness);
                (d.Beats, d.Reading, d.Cue) = (beats, false, beats != null ? beat.First : beat.Start);
                if (d.Untouched) Go(d, d.Cue);
            }
            // Bei sehr langen Mitschnitten fehlt noch der Rest der Wellenform.
            for (var data = new float[8192]; sound.Read(data) > 0;) ct.ThrowIfCancellationRequested();
            wave.Complete = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception e)
        {
            // Ist das Stück schon geladen, fehlen nur Tempo und Wellenform.
            lock (_gate) if (!ct.IsCancellationRequested) (d.Problem, d.Loading, d.Reading) = (e.Message, false, false);
        }
        finally { voice?.Dispose(); }
    }

    /// <summary>Beide Decks sollen gleich laut sein, sonst springt die Lautstärke beim Überblenden.</summary>
    private static float Level(PlayItem item, Loudness loudness) => Loudness.GainFor([(loudness, (double)Math.Max(1, item.Seconds))]);

    // ---- Mischen ----

    /// <summary>Gleicht Tempo und Takt an das andere Deck an.</summary>
    private static void Follow(Deck d, Deck other)
    {
        if (d is not { Sync: true, Voice: { } voice, Beats: { } beats } || other is not { Voice: { } lead, Beats: { } grid }) return;
        var (at, there) = (voice.Exact / Sound.Rate, lead.Exact / Sound.Rate);
        var (own, wanted) = (beats.Bpm(at), grid.Bpm(there) * other.Rate);
        // Halbes und doppeltes Tempo passen auch.
        var fold = new[] { 0.5, 1, 2 }.MinBy(f => Math.Abs(Math.Log2(wanted * f / own)));
        var rate = wanted * fold / own;
        d.TooFar = Math.Abs(rate - 1) > MostChange;
        if (d.TooFar) return;
        d.Rate = rate;
        if (d.Playing && other.Playing)
        {
            var now = beats.Count(at);
            var off = grid.Count(there) * fold - now;
            if (d.Align > 0)
            {
                var skip = off - Math.Floor(off / d.Align) * d.Align;
                // Fast genau getroffen: Den Rest holt das Tempo auf.
                if (skip > d.Align - 0.1 || skip < 0.02 || voice.Skip((beats.Time(now + skip) - at) * Sound.Rate)) d.Align = 0;
            }
            else rate *= 1 + Math.Clamp((off - Math.Round(off)) / 8, -0.02, 0.02);
        }
        voice.Hold(rate);
    }

    /// <summary>Der nächste Abschnitt der Musik.</summary>
    public void Render(Span<float> target)
    {
        target.Clear();
        lock (_gate)
        {
            for (var at = 0; at < target.Length; at += Block * 2) RenderBlock(target.Slice(at, Math.Min(Block * 2, target.Length - at)));
            foreach (var d in _decks) if (d is { Playing: true, Voice: { } v }) (d.Rendered, d.At) = (v.Exact / Sound.Rate, Stopwatch.GetTimestamp());
        }
    }

    private void RenderBlock(Span<float> block)
    {
        var frames = block.Length / 2;
        if (_part.Length < block.Length) _part = new float[block.Length];
        var part = _part.AsSpan(0, block.Length);
        if (_glide != 0)
        {
            _cross = Math.Clamp(_cross + _glide * frames, 0, 1);
            if (_cross is 0 or 1) _glide = 0;
        }
        Follow(_decks[0], _decks[1]);
        Follow(_decks[1], _decks[0]);
        for (var side = 0; side < 2; side++)
        {
            var d = _decks[side];
            // Gleiche Leistung: In der Mitte sind beide 3 dB leiser, zusammen bleibt es gleich laut.
            var goal = d.Playing ? (float)(Math.Sin((side == 0 ? 1 - _cross : _cross) * Math.PI / 2) * d.Volume * d.Volume / 10000) * _volume : 0;
            if (d.Voice is not { } voice) { d.Gain = 0; continue; }
            if (!d.Playing && d.Gain == 0) continue;
            part.Clear();
            voice.Mix(part);
            d.Meter.Write(part, d.Volume * d.Volume / 10000f);
            for (var i = 0; i < frames; i++)
            {
                var gain = d.Gain + (goal - d.Gain) * (i + 1) / frames;
                block[2 * i] += part[2 * i] * gain;
                block[2 * i + 1] += part[2 * i + 1] * gain;
            }
            d.Gain = goal;
            if (voice.Ended) d.Playing = false;
        }
        _equalizer.Apply(block);
        for (var i = 0; i < frames; i++)
        {
            var peak = Math.Max(Math.Abs(block[2 * i]), Math.Abs(block[2 * i + 1]));
            _limit = Math.Min(_limit + (1 - _limit) * 0.0002f, peak > 0.98f ? 0.98f / peak : 1);
            (block[2 * i], block[2 * i + 1]) = (block[2 * i] * _limit, block[2 * i + 1] * _limit);
        }
    }

    /// <summary>Ein offenes Tongerät hielte den Rechner wach.</summary>
    private void Rest()
    {
        lock (_gate)
        {
            if (!_running) return;
            if (_decks.Any(d => d.Playing)) { _quietSince = 0; return; }
            if (_quietSince == 0) _quietSince = Environment.TickCount64;
            if (Environment.TickCount64 - _quietSince < 1000) return;
            _running = false;
            _output.Stop();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            foreach (var d in _decks) { d.Work?.Cancel(); d.Playing = false; d.Voice?.Dispose(); d.Voice = null; }
        }
        _quiet.Dispose();
        _output.Stop();
        _store?.Save();
    }
}
