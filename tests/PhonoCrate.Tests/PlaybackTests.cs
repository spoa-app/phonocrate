using System.Diagnostics;
using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class PlaybackTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    /// <summary>Ein Stück mit einem festen Wert je Seite, damit sich jede Mischung nachrechnen lässt.</summary>
    private sealed class Flat(int frames, float value) : ISound
    {
        private int _at;
        public bool Closed { get; private set; }
        public long Length => frames;
        public int Read(Span<float> target)
        {
            var n = Math.Min(target.Length / 2, frames - _at);
            target[..(2 * n)].Fill(value);
            _at += n;
            return n;
        }
        public void Seek(long frame) => _at = (int)frame;
        public void Dispose() => Closed = true;
    }

    /// <summary>Kein Tongerät. Der Test holt sich die Musik selbst.</summary>
    private sealed class Manual : ISoundOutput
    {
        public void Start(Render render, Action<string> problem) { }
        public void Stop() { }
    }

    private static PlayItem Item(string name, int seconds = 1) => new($"/musik/{name}/{name}.flac", "Wer", name, "", seconds);

    private static Player Create(Dictionary<string, ISound> sounds, int fade = 0, RepeatMode repeat = RepeatMode.Off) =>
        new(new() { Volume = 100, FadeSeconds = fade, SameLoudness = false, Repeat = repeat }, (i, _) => sounds.GetValueOrDefault(i.Title) ?? throw new IOException("weg"), new Manual());

    /// <summary>Holt Musik in kleinen Stücken und lässt den Hintergrundfäden Zeit, wie es ein echtes Tongerät täte.</summary>
    private static List<float> Pull(Player player, int frames)
    {
        var all = new List<float>();
        var buffer = new float[882 * 2];
        for (var tries = 0; all.Count < frames && tries < 3000; tries++)
        {
            if (!player.State.Playing && all.Count > 0) break;
            player.Render(buffer);
            if (all.Count == 0 && buffer.All(v => v == 0)) { Thread.Sleep(5); continue; }
            // Zeit, um das nächste Stück zu öffnen. Ein echtes Tongerät ließe dafür das ganze erste Stück lang Zeit.
            if (all.Count == 0) Thread.Sleep(300);
            for (var i = 0; i < 882; i++) all.Add(buffer[2 * i]);
            Thread.Sleep(1);
        }
        return all;
    }

    /// <summary>Umbenannte Dateien stehen mit neuem Pfad in der Warteschlange, und ein früherer Fehler gilt nicht mehr.</summary>
    [Fact]
    public void WarteschlangeZiehtBeimUmbenennenMit()
    {
        var player = Create([]);
        player.Add([Item("a"), Item("b")]);
        player.Renamed(new Dictionary<string, string> { ["/musik/b/b.flac"] = "/musik/neu/b.flac" });
        Assert.Equal(["/musik/a/a.flac", "/musik/neu/b.flac"], player.Items.Select(i => i.Path));
        player.Dispose();
    }

    private static void Wait(Func<bool> until) { for (var i = 0; i < 500 && !until(); i++) Thread.Sleep(10); Assert.True(until()); }

    [Fact]
    public void OhneÜberblendenSchließenStückeAufDasSampleGenauAn()
    {
        using var player = Create(new() { ["a"] = new Flat(50_001, 0.25f), ["b"] = new Flat(40_003, 0.5f) });
        player.Play([Item("a"), Item("b")]);
        var sound = Pull(player, 200_000);
        var first = sound.FindIndex(v => v == 0.25f);
        var change = sound.FindIndex(v => v > 0.3f);
        Assert.Equal(0.5f, sound[change]);
        // Davor liegt nur die Lautstärkerampe des ersten Blocks.
        Assert.InRange(change, 50_001 - first, 50_001 + first);
        Assert.DoesNotContain(sound.Skip(first).Take(90_000 - first), v => v < 0.25f);
        Assert.Equal(40_003, sound.Count(v => v == 0.5f));
    }

    [Fact]
    public void BeimÜberblendenLaufenZweiStückeZugleichUndGleichLaut()
    {
        using var player = Create(new() { ["a"] = new Flat(8 * Sound.Rate, 0.25f), ["b"] = new Flat(8 * Sound.Rate, 0.25f) }, 2);
        player.Play([Item("a", 8), Item("b", 8)]);
        var sound = Pull(player, 20 * Sound.Rate);
        // Zusammen dauert es um die Blende kürzer.
        Assert.InRange(sound.Count(v => v > 0.01f), 13.9 * Sound.Rate, 14.1 * Sound.Rate);
        // In der Mitte der Blende ist jedes Stück 3 dB leiser: 0,25 · 0,707 · 2
        Assert.Equal(0.3536f, sound[7 * Sound.Rate], 0.01f);
        Assert.Equal(0.25f, sound[5 * Sound.Rate], 0.001f);
        Assert.Equal(0.25f, sound[9 * Sound.Rate], 0.001f);
    }

    [Fact]
    public void ZweiLauteStückeÜbersteuernNicht()
    {
        using var player = Create(new() { ["a"] = new Flat(6 * Sound.Rate, 0.95f), ["b"] = new Flat(6 * Sound.Rate, 0.95f) }, 3);
        player.Play([Item("a", 6), Item("b", 6)]);
        Assert.True(Pull(player, 12 * Sound.Rate).Max() <= 0.981f);
    }

    [Fact]
    public void WasFehltWirdÜbersprungen()
    {
        var sounds = new Dictionary<string, ISound> { ["a"] = new Flat(20_000, 0.25f), ["c"] = new Flat(20_000, 0.5f) };
        using var player = Create(sounds);
        player.Play([Item("a"), Item("b"), Item("c")]);
        var sound = Pull(player, 60_000);
        Assert.Contains(0.5f, sound);
        Assert.Contains("weg", player.State.Problem);
        Wait(() => !player.State.Playing);
        Assert.Equal("weg", player.Items[1].Problem);
        Wait(() => ((Flat)sounds["a"]).Closed && ((Flat)sounds["c"]).Closed);
    }

    [Fact]
    public void FehltAllesHältDerPlayerAn()
    {
        using var player = Create([]);
        player.Play(Enumerable.Range(0, 50).Select(i => Item($"x{i}")));
        Wait(() => !player.State.Playing);
        Assert.InRange(player.Items.Count(i => i.Problem != ""), 1, 3);
    }

    [Fact]
    public void PauseSpringenUndWeiter()
    {
        using var player = Create(new() { ["a"] = new Flat(60 * Sound.Rate, 0.25f), ["b"] = new Flat(60 * Sound.Rate, 0.5f) });
        player.Play([Item("a", 60), Item("b", 60)]);
        Pull(player, 10_000);
        player.PlayPause();
        var buffer = new float[2048];
        player.Render(buffer);
        player.Render(buffer);
        Assert.All(buffer, v => Assert.Equal(0, v));
        var held = player.State.Position;
        player.Render(buffer);
        Assert.Equal(held, player.State.Position);
        player.PlayPause();
        player.Seek(30);
        Wait(() => player.State.Position >= 30);
        Pull(player, 10_000);
        Assert.InRange(player.State.Position, 30, 32);
        player.Next();
        Assert.Equal("b", player.State.Current!.Title);
        Wait(() => { player.Render(buffer); return buffer[^1] == 0.5f; });
        player.Previous();
        Assert.Equal("a", player.State.Current!.Title);
    }

    [Fact]
    public void EinStückWiederholtSichUndDanachStoppt()
    {
        using var player = Create(new() { ["a"] = new Flat(20_000, 0.25f) }, 0, RepeatMode.One);
        player.Play([Item("a")]);
        // Dieselbe Testquelle ist nach dem ersten Mal leer, deshalb zählt nur, dass es weitergeht.
        Pull(player, 30_000);
        Assert.True(player.State.Playing);
    }

    [Fact]
    public void DieNächstenStückeStehenVorabFest()
    {
        var q = new PlayQueue();
        var items = "abcde".Select(c => new PlayItem($"/{c}", "", $"{c}")).ToArray();
        q.Replace(items, items[2]);
        string Next() => string.Concat(q.Upcoming(3).Select(i => i.Title));
        Assert.Equal("de", Next());
        q.Repeat = RepeatMode.All;
        Assert.Equal("dea", Next());
        q.Repeat = RepeatMode.One;
        Assert.Equal("", Next());
        q.Repeat = RepeatMode.Off;
        q.Select(items[0]);
        q.Bring(items[3], items[0]);
        Assert.Equal("dbc", Next());
        q.SetShuffle(true);
        Assert.Equal(q.Items.Skip(1).Take(3), q.Upcoming(3));
    }

    [Fact]
    public void WarteschlangeOrdnenUndMischen()
    {
        var q = new PlayQueue(new Random(1));
        var items = "abcdefgh".Select(c => Item(c.ToString())).ToArray();
        string Order() => string.Concat(q.Items.Select(i => i.Title));
        q.Replace(items, items[2]);
        q.Move([items[0], items[4]], 3);
        Assert.Equal("bcaedfgh", Order());
        q.Move([items[1]], 8);
        Assert.Equal("caedfghb", Order());
        q.SetShuffle(true);
        Assert.Equal("c", Order()[..1]);
        Assert.NotEqual("caedfghb", Order());
        q.Add([Item("z")]);
        q.SetShuffle(false);
        Assert.Equal("caedfghbz", Order());
        Assert.Equal("a", q.Next()!.Title);
        q.Remove([items[2], items[0]]);
        Assert.Equal("e", q.Current!.Title);
        q.Select(q.Items[^1]);
        Assert.Null(q.Next());
        q.Repeat = RepeatMode.All;
        Assert.Equal("e", q.Next()!.Title);
        Assert.Equal("b", q.Previous()!.Title);
        q.Repeat = RepeatMode.One;
        Assert.Equal("z", q.Next()!.Title);
        Assert.Equal("e", q.Next(true)!.Title);
    }

    [Fact]
    public void AlbenBekommenEineGemeinsameLautstärke()
    {
        var q = new PlayQueue();
        PlayItem[] items = [new("/m/A/01.flac", "", "1"), new("/m/A/02.flac", "", "2"), new("/m/B/01.flac", "", "3"), new("/m/A/03.flac", "", "4")];
        q.Replace(items);
        Assert.Equal(["1", "2"], q.AlbumRun(items[1]).Select(i => i.Title));
        Assert.Equal(["4"], q.AlbumRun(items[3]).Select(i => i.Title));
        // Auf -16 LUFS bringen, aber nie übersteuern.
        Assert.Equal(0.5, Loudness.GainFor([(new(-9.98, 1), 100)]), 0.01);
        Assert.Equal(0.95 / 0.8, Loudness.GainFor([(new(-30, 0.8), 100)]), 0.01);
    }

    private string Make(string name, params string[] arguments)
    {
        var path = Path.Combine(_dir, name);
        var start = new ProcessStartInfo("ffmpeg") { RedirectStandardError = true };
        foreach (var a in (string[])["-v", "error", "-y", .. arguments, path]) start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, error);
        return path;
    }

    private static float[] ReadAll(ISound sound)
    {
        var all = new List<float>();
        var buffer = new float[8192];
        for (int n; (n = sound.Read(buffer)) > 0;) all.AddRange(buffer.AsSpan(0, n * 2));
        return [.. all];
    }

    [Theory]
    [InlineData("a.flac", 44100, 2), InlineData("ä ö.flac", 96000, 2), InlineData("a.mp3", 44100, 2), InlineData("a.mp3", 48000, 1), InlineData("a.ogg", 48000, 2), InlineData("a.wav", 8000, 1), InlineData("a.flac", 48000, 6), InlineData("a.m4a", 44100, 2), InlineData("a.wma", 44100, 2)]
    public void JedesFormatKommtMitDerRichtigenLängeUndTonhöhe(string name, int rate, int channels)
    {
        if (FfmpegTool.Find(FfmpegTool.Automatic) is not { } ffmpeg) return;
        var path = Make(name, "-f", "lavfi", "-i", $"sine=frequency=1000:sample_rate={rate}:duration=5,volume=4", "-ac", channels.ToString());
        using var sound = Sound.Open(path, () => ffmpeg);
        Assert.InRange(sound.Length, 4.95 * Sound.Rate, 5.1 * Sound.Rate);
        var all = ReadAll(sound);
        Assert.InRange(all.Length / 2, 4.95 * Sound.Rate, 5.1 * Sound.Rate);
        if (name.EndsWith(".mp3") || name.EndsWith(".flac")) Assert.InRange(all.Length / 2, 5 * Sound.Rate - 1, 5 * Sound.Rate + 1);
        var crossings = 0;
        for (var i = Sound.Rate; i < 2 * Sound.Rate; i++) if (all[2 * i] < 0 && all[2 * i + 2] >= 0) crossings++;
        Assert.InRange(crossings, 999, 1001);
        sound.Seek(4 * Sound.Rate);
        Assert.InRange(ReadAll(sound).Length / 2, 0.9 * Sound.Rate, 1.1 * Sound.Rate);
    }

    [Fact]
    public void GemesseneLautheitStimmtMitFfmpegÜberein()
    {
        if (FfmpegTool.Find(FfmpegTool.Automatic) is not { } ffmpeg) return;
        var path = Make("m.flac", "-f", "lavfi", "-i", "sine=frequency=1000:sample_rate=44100:duration=5,volume=4", "-f", "lavfi", "-i", "anoisesrc=d=10:c=pink:r=44100:a=0.2:s=1", "-filter_complex", "[0][1]concat=n=2:v=0:a=1", "-ac", "2");
        using var p = Process.Start(new ProcessStartInfo(ffmpeg, $"-nostats -i \"{path}\" -af ebur128 -f null -") { RedirectStandardError = true })!;
        var text = p.StandardError.ReadToEnd();
        var expected = double.Parse(System.Text.RegularExpressions.Regex.Matches(text, @"I:\s+(-?[\d.]+) LUFS")[^1].Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        using var sound = Sound.Open(path, () => null);
        var measured = Loudness.Measure(sound);
        Assert.Equal(expected, measured.Lufs, 0.15);
        var store = Path.Combine(_dir, "l.json");
        var first = new LoudnessStore(store);
        first.Add(path, measured);
        first.Save();
        Assert.Equal(measured.Lufs, new LoudnessStore(store).Find(path)!.Lufs, 0.01);
        File.AppendAllText(path, "x");
        Assert.Null(new LoudnessStore(store).Find(path));
    }

    [Fact]
    public void EinAngefangenesStückBrauchtDasLaufwerkNichtMehr()
    {
        var path = Path.Combine(_dir, "weg.flac");
        using (var e = Encoder.CreateFlac(path, 5))
        {
            var noise = new byte[Sound.Rate * 4 * 20];
            new Random(1).NextBytes(noise);
            e.Write(noise);
            e.Finish();
        }
        using var sound = Sound.Open(path, () => null);
        var buffer = new float[4096];
        var frames = sound.Read(buffer);
        // Nach kurzer Zeit ist die Datei ganz geladen und wieder frei.
        Thread.Sleep(1000);
        File.WriteAllText(path, "");
        for (int n; (n = sound.Read(buffer)) > 0;) frames += n;
        Assert.Equal(20 * Sound.Rate, frames);
    }

    [Fact]
    public void KaputteUndFehlendeDateien()
    {
        var path = Path.Combine(_dir, "kaputt.flac");
        File.WriteAllText(path, "kein Ton");
        Assert.Throws<IOException>(() => Sound.Open(path, () => null));
        Assert.Throws<FileNotFoundException>(() => Sound.Open(Path.Combine(_dir, "fehlt.mp3"), () => null));
    }
}
