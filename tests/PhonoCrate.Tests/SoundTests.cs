using System.Net;
using System.Text;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

public class SoundTests
{
    /// <summary>Vier wechselnde Töne mit Obertönen, 15 Sekunden mit 11025 Werten je Sekunde, gerundet wie in einer Datei.</summary>
    private static float[] Music(int rate)
    {
        var (f, seed) = (new double[4], 7u);
        var result = new float[rate * 15];
        var phase = new double[24];
        for (var i = 0; i < result.Length; i++)
        {
            if (i % (rate / 2) == 0) for (var k = 0; k < 4; k++) f[k] = 110 * Math.Pow(2, (seed = seed * 1103515245 + 12345) % 360 / 10 / 12.0);
            double v = 0;
            for (var q = 0; q < 24; q++) v += Math.Sin(phase[q] += 2 * Math.PI * f[q / 6] * (q % 6 + 1) / rate) / (q % 6 + 1) * 0.08;
            result[i] = (short)Math.Round(v * 32767) / 32767f;
        }
        return result;
    }

    /// <summary>Der Vergleichswert stammt vom Original (ffmpeg mit Chromaprint) für dieselben Töne.</summary>
    [Fact]
    public void AbdruckWieDasOriginal() => Assert.Equal(Original, SoundPrint.Pack(SoundPrint.Calculate(Music(SoundPrint.Rate))));
    private const string Original = "AQAAZAqXSNIlfAnxBucPRvITeE-OPhLyHz_2HPpRRkmMe_iDdxFORsTeIyQJTkpw_LB0GcfFD3m6Q3lCIZ0qPBMu4oyDpj766Mf74UeOZ1CZ3Pg5pMtyXIqmGPuFbDkUUkSeR8ftGM9x-kPIRF-gxUec6TL-5nhO7PIWJI9yhJkcoZeOH03kB1WUhDlY6cHeIXw-JMsfPGyGJzJ-Y8qSGH2E6zHCiwl0ZeGhhz1YXsgjRjk-OEeexYOOWLKW4-GGmTSJPsPxD1ewHzx-TCIeHq6O4xP64ZEQJ_oGdUp-hNTRXMELICwTgAACmAHMOAKEdMoRIJBhygXBhCCUEWAAEhBqQIgwjBGAAECMEUGYAEgwIIAQRgIBlBFCAcYIEIgoQgAwClgBhGCaFMGUYAwDiqhVZBDBCAU";

    [Fact]
    public void AbdruckHältEineAndereAbtastrateAus()
    {
        var (low, high) = (SoundPrint.Calculate(Music(SoundPrint.Rate)), SoundPrint.Calculate(SoundPrint.Quarter(Music(Sound.Rate))));
        Assert.Equal(low.Length, high.Length);
        // Fremde Stücke unterscheiden sich in etwa der Hälfte der Bits. In den reinen Tönen entscheidet mitunter schon die Rundung.
        Assert.InRange(low.Zip(high).Sum(p => System.Numerics.BitOperations.PopCount(p.First ^ p.Second)) / (32.0 * low.Length), 0, 0.15);
        Assert.Equal("", SoundPrint.Pack(SoundPrint.Calculate(new float[5000])));
        Assert.NotEmpty(SoundPrint.Calculate(new float[SoundPrint.Rate * 10]));
    }

    private sealed class Server(Func<int, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<(string Address, string Body, string App, string User, string Agent)> Calls { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Calls.Add((r.RequestUri!.ToString(), await r.Content!.ReadAsStringAsync(ct), r.Headers.GetValues("Acoustid-App-Key").Single(), r.Headers.GetValues("Acoustid-User-Key").Single(), r.Headers.UserAgent.ToString()));
            var (code, text) = answer(Calls.Count);
            return new(code) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
        }
    }

    private const string Answer = """
        {"status":"ok","results":[
          {"id":"a","score":0.4,"recordings":[{"id":"r3","title":"Ganz anders","artists":[{"name":"Wer"}]}]},
          {"id":"b","score":0.97,"recordings":[
            {"id":"r0","sources":900},
            {"id":"r1","title":"Lied","sources":3,"artists":[{"name":"Jemand","joinphrase":" feat. "},{"name":"Andere"}],"releasegroups":[{"id":"g1","title":"Etwas","type":"Album","artists":[{"name":"Jemand"}]}]},
            {"id":"r2","title":"Lied (live)","sources":40,"artists":[{"name":"Jemand"}],"releasegroups":[{"id":"g2","title":"Hits","type":"Album","secondarytypes":["Compilation"],"artists":[{"name":"Viele"}]}]}]}]}
        """;

    private static (OnlineData Online, Server Server) Start(Func<int, (HttpStatusCode, string)> answer)
    {
        OnlineData.SoundPause = TimeSpan.Zero;
        var server = new Server(answer);
        return (new OnlineData(OnlineData.CreateClient(server), () => new Settings { SoundToken = "nutzer", ContactEmail = "ich@example.org" }), server);
    }

    [Fact]
    public async Task AbfrageUndAntwort()
    {
        var (online, server) = Start(_ => (HttpStatusCode.OK, Answer));
        var problems = new List<string>();
        var found = await online.FindBySoundAsync("AQAB", 201.6, problems, default);
        Assert.Empty(problems);
        Assert.Equal(["r2", "r1", "r3"], found.Select(f => f.RecordingId));
        Assert.Equal(("Lied", "Jemand feat. Andere", true), (found[1].Title, found[1].Artist, found[1].Sure));
        Assert.Equal(new SoundAlbum("g1", "Etwas", "Jemand", true), found[1].Albums.Single());
        Assert.False(found[0].Albums.Single().Plain || found[2].Sure);
        var call = Assert.Single(server.Calls);
        Assert.Equal("nutzer", call.User);
        // Weder Schlüssel noch Mail-Adresse gehören in die Adresse oder in die übrigen Angaben.
        Assert.Equal("https://api.acoustid.org/v2/lookup", call.Address);
        Assert.Contains("duration=202&fingerprint=AQAB", call.Body);
        Assert.DoesNotContain("nutzer", call.Body);
        Assert.DoesNotContain("example.org", call.Body + call.Agent);
        Assert.Empty(await online.FindBySoundAsync("", 3, problems, default));
        Assert.Single(server.Calls);
    }

    [Fact]
    public async Task BremseUndSchlüssel()
    {
        var (online, server) = Start(n => n < 3 ? (HttpStatusCode.TooManyRequests, """{"status":"error","error":{"code":14}}""") : (HttpStatusCode.OK, Answer));
        var problems = new List<string>();
        Assert.Equal(3, (await online.FindBySoundAsync("AQAB", 200, problems, default)).Count);
        Assert.Equal((3, 0), (server.Calls.Count, problems.Count));
        (online, server) = Start(_ => (HttpStatusCode.ServiceUnavailable, ""));
        Assert.Empty(await online.FindBySoundAsync("AQAB", 200, problems, default));
        Assert.Equal((4, 1), (server.Calls.Count, problems.Count));
        foreach (var code in new[] { 6, 21 })
            await Assert.ThrowsAsync<OnlineData.SoundKeyException>(() => Start(_ => (HttpStatusCode.BadRequest, $$$"""{"status":"error","error":{"code":{{{code}}}}}""")).Online.FindBySoundAsync("AQAB", 200, problems, default));
    }

    [Fact]
    public void DasGemeinsameAlbumZählt()
    {
        static SoundMatch M(string title, double score, int sources, params string[] albums) => new(title, title, "Jemand", score, sources, [.. albums.Select(a => new SoundAlbum(a, a, "Jemand", a != "Hits"))]);
        var (best, album) = OnlineData.ChooseSound([[M("A live", 0.95, 90, "Hits"), M("A", 0.95, 5, "Album")], [M("B", 0.99, 5, "Album", "Hits")], [], [M("X", 0.5, 1, "Hits")]]);
        Assert.Equal("Album", album!.Title);
        Assert.Equal(["A", "B", null, "X"], best.Select(b => b?.Title));
        // Ein einzelnes Stück sagt nichts über das Album.
        Assert.Null(OnlineData.ChooseSound([[M("A", 1, 1, "Album")]]).Album);
        Assert.Null(OnlineData.ChooseSound([[M("A", 1, 1, "Album")], [M("B", 1, 1, "Hits")]]).Album);
    }

    [Fact]
    public void SchlüsselStehtNichtImKlartext()
    {
        var s = new Settings { SoundToken = " geheim " };
        Assert.Equal("geheim", s.SoundToken);
        Assert.NotEqual("geheim", s.SoundSecret);
    }
}
