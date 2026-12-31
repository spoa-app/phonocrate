using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class DjTests
{
    /// <summary>Ein Schlagzeug mit Bass und Akkorden, dessen Schläge genau bekannt sind.</summary>
    private sealed class Drums(double bpm, double seconds, double lead = 0.5, double pitch = 110, double quietEnd = 0, bool chords = true) : ISound
    {
        private long _at;
        public long Length => (long)(seconds * Sound.Rate);
        public double Beat => 60 / bpm;
        public int Read(Span<float> target)
        {
            var n = (int)Math.Min(target.Length / 2, Length - _at);
            for (var i = 0; i < n; i++) target[2 * i] = target[2 * i + 1] = Value(_at + i);
            _at += n;
            return n;
        }
        private float Value(long frame)
        {
            var t = (double)frame / Sound.Rate - lead;
            if (t < 0 || t > seconds - lead - quietEnd) return 0;
            var beat = (int)(t / Beat);
            var since = t - beat * Beat;
            var half = t % (Beat / 2);
            var kick = Math.Sin(2 * Math.PI * 55 * since) * Math.Exp(-since * 14) * (beat % 4 == 0 ? 0.6 : 0.35);
            var noise = ((frame * 1103515245 + 12345) >> 8 & 1023) / 512.0 - 1;
            var hat = noise * Math.Exp(-half * 90) * 0.12;
            var snare = beat % 2 == 1 ? noise * Math.Exp(-since * 30) * 0.2 : 0;
            var chord = chords ? 0.06 * (Math.Sin(2 * Math.PI * pitch * 2 * t) + Math.Sin(2 * Math.PI * pitch * 3 * t)) : 0;
            return (float)(kick + hat + snare + chord);
        }
        public void Seek(long frame) => _at = frame;
        public void Dispose() { }
    }

    private static Beat Find(ISound sound)
    {
        var finder = new BeatFinder();
        var buffer = new float[8192];
        while (sound.Read(buffer) is > 0 and var n) finder.Add(buffer.AsSpan(0, 2 * n));
        return finder.Finish();
    }

    /// <summary>Abstand zum nächsten Vielfachen von <paramref name="grid"/>.</summary>
    private static double Off(double value, double grid) => Math.Abs(value - Math.Round(value / grid) * grid);

    [Theory]
    [InlineData(84)]
    [InlineData(100)]
    [InlineData(120)]
    [InlineData(127.5)]
    [InlineData(140)]
    [InlineData(168)]
    public void FindetTempoUndSchläge(double bpm)
    {
        var beat = Find(new Drums(bpm, 90, 0.73));
        Assert.True(beat.Steady, beat.ToString());
        Assert.Equal(bpm, beat.Bpm, 0.15);
        // Der Einsatz liegt auf dem ersten Schlag eines Takts, auf 12 Millisekunden genau.
        Assert.True(Off(beat.First - 0.73, 240 / bpm) < 0.012, beat.ToString());
        Assert.True(Off(beat.Last - 0.73, 240 / bpm) < 0.012, beat.ToString());
    }

    [Fact]
    public void OhneTaktBleibtDasTempoLeer()
    {
        Assert.False(Find(new Hum(40)).Steady);
        Assert.Equal(0, Find(new Drums(120, 2)).Bpm);
    }

    private sealed class Hum(double seconds) : ISound
    {
        private long _at;
        private double _slow;
        private readonly Random _random = new(3);
        public long Length => (long)(seconds * Sound.Rate);
        public int Read(Span<float> target)
        {
            var n = (int)Math.Min(target.Length / 2, Length - _at);
            for (var i = 0; i < n; i++, _at++) { _slow += (_random.NextDouble() - 0.5 - _slow) * 0.02; target[2 * i] = target[2 * i + 1] = (float)_slow; }
            return n;
        }
        public void Seek(long frame) => _at = frame;
        public void Dispose() { }
    }

    [Fact]
    public void StilleAmAnfangUndEndeZähltNicht()
    {
        var beat = Find(new Drums(120, 60, 3, quietEnd: 7));
        Assert.InRange(beat.Start, 2.7, 3.05);
        Assert.InRange(beat.End, 52.5, 54);
        Assert.InRange(beat.First, 2.9, 5.1);
    }

    [Theory]
    [InlineData(1.05)]
    [InlineData(0.94)]
    public void AngleichenÄndertDasTempoAberNichtDieTonhöhe(double rate)
    {
        // Ein Ton von 441 Hz hat 100 Frames je Schwingung.
        var source = new float[20 * Sound.Rate];
        for (var i = 0; i < source.Length / 2; i++) source[2 * i] = source[2 * i + 1] = MathF.Sin(2 * MathF.PI * i / 100);
        bool Copy(long from, float[] to) { if ((from * 2 + to.Length) > source.Length) return false; source.AsSpan((int)from * 2, to.Length).CopyTo(to); return true; }
        var stretch = new TempoStretch(1000, rate, 5 * Sound.Rate, Sound.Rate);
        var result = new float[4 * Sound.Rate * 2];
        Assert.Equal(4 * Sound.Rate, stretch.Read(result, Copy));
        Assert.InRange(stretch.Next - 1000, 4 * Sound.Rate * rate - 2000, 4 * Sound.Rate * rate + 2000);
        var up = Enumerable.Range(1, 4 * Sound.Rate - 1).Count(i => result[2 * i - 2] < 0 && result[2 * i] >= 0);
        Assert.InRange(up, 4 * 441 - 3, 4 * 441 + 3);
        // Keine Knackser und keine Löcher
        Assert.True(Enumerable.Range(1, 4 * Sound.Rate - 1).Max(i => Math.Abs(result[2 * i] - result[2 * i - 2])) < 0.08);
        Assert.InRange(Math.Sqrt(result.Average(v => v * v)), 0.69, 0.72);
    }

    [Fact]
    public void HalbesUndDoppeltesTempoPassen()
    {
        static Beat Of(double bpm, double clear = 0.5) => new(bpm, clear, 0, bpm, 0, bpm, 0, 100);
        Assert.True(Beat.Fits(Of(120), Of(125)));
        Assert.True(Beat.Fits(Of(170), Of(86)));
        Assert.True(Beat.Fits(Of(70), Of(138)));
        Assert.False(Beat.Fits(Of(120), Of(150)));
        Assert.False(Beat.Fits(Of(120), Of(120, 0.05)));
        Assert.False(Beat.Fits(null, Of(120)));
    }

    private sealed class Manual : ISoundOutput
    {
        public void Start(Render render, Action<string> problem) { }
        public void Stop() { }
    }

    private static PlayItem Item(string name, string artist = "") => new($"/musik/{name}.flac", artist == "" ? name : artist, name, "", 60);

    private static Player Create(Dictionary<string, Func<ISound>> sounds, LoudnessStore? store = null) =>
        new(new() { Volume = 100, AutoDj = true, SameLoudness = false }, (i, _) => sounds[i.Title](), new Manual(), store);

    private static void Wait(Func<bool> until) { for (var i = 0; i < 3000 && !until(); i++) Thread.Sleep(10); Assert.True(until()); }

    [Fact]
    public void NimmtAlsNächstesWasZumTempoPasst()
    {
        using var player = Create(new() { ["a"] = () => new Drums(120, 60), ["langsam"] = () => new Drums(92, 60), ["passt"] = () => new Drums(123, 60), ["c"] = () => new Drums(100, 60) });
        player.Play([Item("a"), Item("langsam"), Item("c"), Item("passt")]);
        Wait(() => player.Items.All(i => i.Beat != null) && player.Items[1].Title == "passt");
        Assert.Equal(4, player.Items.Length);
        // Wer selbst etwas nach vorn zieht, behält recht.
        player.Move([player.Items.Single(i => i.Title == "c")], 1);
        Thread.Sleep(200);
        Assert.Equal("c", player.Items[1].Title);
    }

    [Fact]
    public void MischtImTakt()
    {
        // 110 und 220 Hz trennen sich hier nicht, deshalb nur Schlagzeug: Jeder Schlag muss auf einen gemeinsamen fallen.
        using var player = Create(new() { ["a"] = () => new Drums(120, 60, 0.5, chords: false), ["b"] = () => new Drums(126, 60, 1.1, chords: false) });
        player.Play([Item("a"), Item("b")]);
        Wait(() => player.Items.All(i => i.Beat != null));
        var all = new List<float>();
        var buffer = new float[882 * 2];
        Wait(() => { player.Render(buffer); return buffer.Any(v => v != 0) || player.State.Position > 0.1; });
        player.Seek(40);
        Wait(() => player.State.Position >= 40);
        // Das nächste Stück braucht einen Augenblick, bis es bereitsteht.
        Thread.Sleep(1500);
        double changed = -1, from = player.State.Position;
        while (all.Count < (changed < 0 ? 25 : changed + 32) * Sound.Rate)
        {
            if (changed < 0 && player.State.Current!.Title == "b") changed = (double)all.Count / Sound.Rate;
            player.Render(buffer);
            for (var i = 0; i < 882; i++) all.Add(buffer[2 * i]);
            Thread.Sleep(1);
        }
        Assert.InRange(changed, 5, 19);
        // Schläge auf einmal in der Blende: Der Anstieg der Lautstärke darf nur nahe am Raster von a liegen.
        var hits = Onsets(all, changed, changed + 7);
        Assert.InRange(hits.Count, 10, 40);
        Assert.All(hits, t => Assert.True(Off(from + t - 0.5, 0.25) < 0.025, $"Schlag bei {from + t:0.000}, daneben um {Off(from + t - 0.5, 0.25) * 1000:0} ms"));
        // Danach läuft b wieder mit eigenem Tempo weiter.
        var own = Onsets(all, changed + 24, changed + 31);
        Assert.True(own.Count > 4);
        Assert.All(own.Zip(own.Skip(1), (x, y) => y - x), gap => Assert.True(Off(gap, 30 / 126.0) < 0.02, $"Abstand {gap}"));
        Assert.True(all.Max() < 1);
    }

    /// <summary>Wo es im Abstand von 5 ms plötzlich viel lauter wird.</summary>
    private static List<double> Onsets(List<float> sound, double from, double to)
    {
        const int step = 220;
        double Loud(int at) { double sum = 0; for (var i = at; i < at + step; i++) { var d = sound[i] - sound[i - 1]; sum += d * d; } return Math.Sqrt(sum / step); }
        var hits = new List<double>();
        for (var at = (int)(from * Sound.Rate) + 3 * step; at < to * Sound.Rate; at += step)
            if (Loud(at) is var now && now > 0.02 && now > 3 * Math.Max(Loud(at - step), Loud(at - 2 * step)) && (hits.Count == 0 || (double)at / Sound.Rate - hits[^1] > 0.05)) hits.Add((double)at / Sound.Rate);
        return hits;
    }

    [Fact]
    public void DerTaktWirdGemerkt()
    {
        var file = Path.GetTempFileName();
        var music = Path.GetTempFileName();
        try
        {
            var store = new LoudnessStore(file);
            var beat = new Beat(120.25, 0.6, 1, 120, 50, 120.5, 0.4, 58);
            store.Add(music, new(-14, 0.9), beat);
            store.Save();
            var again = new LoudnessStore(file);
            Assert.Equal(beat, again.FindBeat(music));
            Assert.Equal(-14, again.Find(music)!.Lufs);
        }
        finally { File.Delete(file); File.Delete(music); }
    }
}
