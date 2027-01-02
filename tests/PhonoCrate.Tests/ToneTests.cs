using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class ToneTests
{
    private static float[] Sine(double hertz, double size, int frames)
    {
        var data = new float[frames * 2];
        for (var i = 0; i < frames; i++) data[2 * i] = data[2 * i + 1] = (float)(size * Math.Sin(2 * Math.PI * hertz * i / Sound.Rate));
        return data;
    }

    private static void Run(Equalizer e, float[] data) { for (var at = 0; at < data.Length; at += 1024) e.Apply(data.AsSpan(at, Math.Min(1024, data.Length - at))); }
    /// <summary>Lautstärke am Ende, wenn alle Regler angekommen sind, in Dezibel gegenüber vorher.</summary>
    private static double Change(double[] bands, double hertz)
    {
        var e = new Equalizer();
        e.Set(new(EqualizerSettings.Usual, bands));
        var (before, after) = (Sine(hertz, 0.9, Sound.Rate), Sine(hertz, 0.9, Sound.Rate));
        Run(e, after);
        static double Power(float[] d) => d.Skip(Sound.Rate).Sum(v => (double)v * v);
        return 10 * Math.Log10(Power(after) / Power(before));
    }

    [Fact]
    public void AusgeschaltetBleibtDerTonGleich()
    {
        var e = new Equalizer();
        e.Set(new EqualizerSettings { Bands = [6, 6, 6, 6, 6, 6, 6, 6, 6, 6] }.Curve(null));
        var (data, was) = (Sine(440, 0.7, 9000), Sine(440, 0.7, 9000));
        Run(e, data);
        Assert.Equal(was, data);
    }

    [Fact]
    public void HebtAnOhneZuÜbersteuern()
    {
        double[] bass = [6, 6, 5, 3, 1, 0, 0, 0, 0, 0];
        // Der Bass liegt danach deutlich über den Höhen, aber nichts wird lauter als vorher.
        var (low, high) = (Change(bass, 50), Change(bass, 8000));
        Assert.InRange(low - high, 5, 9);
        Assert.InRange(low, -1, 0.05);
        foreach (var hertz in new[] { 31, 45, 62, 90, 125, 250, 1000, 4000 }) Assert.True(Change([12, 12, 12, 12, 12, 12, 12, 12, 12, 12], hertz) <= 0.05);
        Assert.InRange(Change([0, 0, 0, 0, 0, -12, 0, 0, 0, 0], 1000), -12.5, -11.5);
    }

    [Fact]
    public void WechseltGleitendAuchDieBänder()
    {
        var e = new Equalizer();
        var data = Sine(200, 0.5, Sound.Rate * 2);
        for (var at = 0; at < data.Length; at += 1024)
        {
            if (at == 1024 * 20) e.Set(new(EqualizerSettings.Usual, [0, 0, 12, 12, 0, 0, 0, 0, 0, 0]));
            if (at == 1024 * 80) e.Set(new([60, 250, 1000, 4000, 14000], [-12, 12, 0, 0, 5]));
            if (at == 1024 * 130) e.Set(new(EqualizerSettings.Usual, new double[10]));
            e.Apply(data.AsSpan(at, Math.Min(1024, data.Length - at)));
        }
        // Ein Knacken wäre ein Sprung, der viel größer ist als die Schritte eines Tons von 200 Hz.
        var most = 0.0;
        for (var i = 2; i < data.Length; i += 2) most = Math.Max(most, Math.Abs(data[i] - data[i - 2]));
        Assert.InRange(most, 0.01, 0.03);
        // Beim Umschalten darf es kurz nachschwingen, dafür gibt es noch die Begrenzung im Player.
        var top = Enumerable.Range(0, data.Length).MaxBy(i => Math.Abs(data[i]));
        Assert.True(Math.Abs(data[top]) < 0.56, $"{data[top]} in Block {top / 1024}");
        // Am Ende wieder unverändert.
        Assert.Equal(Sine(200, 0.5, Sound.Rate * 2)[^200..], data[^200..]);
    }

    [Fact]
    public void VorlagenUndBereiche()
    {
        var tone = new EqualizerSettings { On = true, Bands = [1, 0, 0, 0, 0, 0, 0, 0, 0, 0] };
        Assert.False(new EqualizerSettings().ByArea);
        Assert.False(new EqualizerSettings().On);
        Assert.Equal(tone.Bands, tone.Curve(Area.Audiobook).Bands);
        tone = tone with { ByArea = true };
        Assert.Equal(tone.Find("speech")!.Bands, tone.Curve(Area.Audiobook).Bands);
        Assert.Equal(tone.Bands, tone.Curve(Area.Music).Bands);
        Assert.Equal(tone.Bands, tone.Curve(null).Bands);
        // Mit anderen Bändern bleibt die Kurve dieselbe.
        var few = (tone with { Centers = [62.5, 1000, 16000] }).Find("bass")!;
        Assert.Equal([6, 0, 0], few.Bands);
        var broken = new EqualizerSettings { Centers = [500, 100], Bands = [99, double.NaN], Own = [new("", [1], [1]), new("Meine", [100, 200], [3])], Areas = null! }.Checked();
        Assert.Equal(EqualizerSettings.Usual, broken.Centers);
        Assert.Equal([12, 0, 0, 0, 0, 0, 0, 0, 0, 0], broken.Bands);
        Assert.Equal([3, 0], Assert.Single(broken.Own).Bands);
        // Übersteht Speichern und Laden.
        var file = Path.Combine(Directory.CreateTempSubdirectory("phonocrate-").FullName, "einstellungen.json");
        var s = new Settings();
        s.Player.Equalizer = tone with { Preset = "own:Meine", Own = [new("Meine", EqualizerSettings.Usual, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10])] };
        s.Player.Meter = MeterKind.Wave;
        s.Save(file);
        var back = Settings.Load(file).Player;
        Assert.Equal((MeterKind.Wave, true, "own:Meine", 10.0), (back.Meter, back.Equalizer.ByArea, back.Equalizer.Preset, back.Equalizer.Find("own:Meine")!.Bands[9]));
    }

    [Fact]
    public void AnzeigeMisst()
    {
        var meter = new Meter();
        Assert.Null(meter.Read(MeterKind.Spectrum));
        meter.Write(Sine(1000, 1, 8192));
        var r = meter.Read(MeterKind.Spectrum)!.Value;
        Assert.InRange(r.Left, -3.1, -2.9);
        var loudest = Array.IndexOf(r.Spectrum, r.Spectrum.Max());
        Assert.Equal(1000, Meter.Center(loudest), 1);
        Assert.InRange(r.Spectrum[loudest], -0.5, 0);
        Assert.True(r.Spectrum[loudest + 4] < -45 && r.Spectrum[loudest - 4] < -45);
        var wave = meter.Read(MeterKind.Wave)!.Value.Wave;
        Assert.Equal(Meter.WaveLength, wave.Length);
        Assert.InRange(wave[0], 0, 0.15);
        Assert.InRange(wave.Max(), 0.99, 1.01);
        Thread.Sleep(300);
        Assert.Null(meter.Read(MeterKind.Needles));
    }

    /// <summary>Andere Bänder behalten den Klang, Unbrauchbares wird geordnet oder abgelehnt.</summary>
    [Fact]
    public void AndereBänder()
    {
        var tone = new EqualizerSettings { Bands = [6, 6, 5, 3, 1, 0, 0, 0, 0, 0] };
        foreach (var layout in EqualizerSettings.Layouts)
        {
            var other = tone.With(layout)!;
            Assert.Equal(layout.Length, other.Bands.Length);
            Assert.Equal(other.Centers, other.Checked().Centers);
            Assert.InRange(Equalizer.Response(other.Curve(null) with { }, 4000), -0.5, 0.5);
            Assert.Equal(6, other.Bands[0], 1);
        }
        Assert.Equal([20, 100, 20000], tone.With([99999, 100, 1, 100, double.NaN])!.Centers);
        Assert.Null(tone.With([]));
        Assert.Null(tone.With(Enumerable.Range(1, 40).Select(n => n * 100.0)));
    }
}
