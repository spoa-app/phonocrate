using System.Net;
using System.Text;
using PhonoCrate.Core;
using Xunit;
using Match = PhonoCrate.Core.Match;

namespace PhonoCrate.Tests;

public class DiscogsTests
{
    private sealed class Server(Func<HttpRequestMessage, (HttpStatusCode, string)> answer) : HttpMessageHandler
    {
        public List<(string Host, string Path, string? Key)> Calls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls.Add((request.RequestUri!.Host, Uri.UnescapeDataString(request.RequestUri.PathAndQuery), request.Headers.TryGetValues("Authorization", out var k) ? k.Single() : null));
            var (code, text) = answer(request);
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(text, Encoding.UTF8, "application/json") });
        }
    }

    private static string Time(TocTrack t) => $"{(int)Demo.UnknownToc.LengthOf(t).TotalMinutes}:{Demo.UnknownToc.LengthOf(t).Seconds:00}";

    /// <summary>Eine Ausgabe, deren Titel so lang sind wie auf der unbekannten Demo-CD.</summary>
    private static string Release(string prefix = "", string formats = """[{"name":"CD","qty":"1"}]""") => $$"""
        {"id":77,"uri":"https://www.discogs.com/release/77-Jemand-Etwas","title":"Etwas","year":1994,"country":"Germany","genres":["Rock"],"styles":["Pop Rock"],"formats":{{formats}},
         "artists":[{"name":"Jemand (2)","anv":"","join":"&"},{"name":"Andere*","anv":"","join":""}],
         "tracklist":[{"position":"","type_":"heading","title":"Studio","duration":""},{{string.Join(",", Demo.UnknownToc.AudioTracks.Select(t => $$"""{"position":"{{prefix}}{{t.Number}}","type_":"track","title":"Lied {{t.Number}}","duration":"{{Time(t)}}"}"""))}}]}
        """;

    private static (OnlineData Online, Server Server) Start(Func<HttpRequestMessage, (HttpStatusCode, string)> discogs, string token = "geheim")
    {
        var server = new Server(r => r.RequestUri!.Host == "api.discogs.com" ? discogs(r) : (HttpStatusCode.OK, """{"releases":[]}"""));
        return (new OnlineData(OnlineData.CreateClient(server), () => new Settings { DiscogsToken = token, ContactEmail = "ich@example.org" }), server);
    }

    private const string Hits = """{"results":[{"id":70,"master_id":5,"title":"Jemand - Etwas","format":["Vinyl","LP"]},{"id":77,"master_id":5,"title":"Jemand - Etwas","format":["CD","Album"]}]}""";

    [Fact]
    public async Task StrichcodeBeiDiscogsWennMusicBrainzIhnNichtKennt()
    {
        var (online, server) = Start(r => (HttpStatusCode.OK, r.RequestUri!.AbsolutePath == "/releases/77" ? Release() : r.RequestUri.Query.EndsWith("barcode=0724352190201") ? Hits : """{"results":[]}"""));
        var problems = new List<string>();
        var (found, other) = await online.FindBarcodeAsync("724352190201", Demo.UnknownToc, problems);
        Assert.Empty(problems);
        Assert.Null(other);
        var a = Assert.Single(found);
        Assert.Equal(("Jemand & Andere", "Etwas", "1994", "Rock", Match.LengthsFit, "Discogs"), (a.Artist, a.Title, a.Year, a.Genre, a.Match, a.Source));
        Assert.Equal("https://www.discogs.com/release/77-Jemand-Etwas", a.Page);
        Assert.Equal(["Lied 1", "Lied 2", "Lied 3", "Lied 4"], a.Tracks.Select(t => t.Title));
        Assert.Null(a.ReleaseId);
        // Der Schlüssel geht nur an Discogs, und die Mail-Adresse nicht dorthin.
        Assert.All(server.Calls, c => Assert.Equal(c.Host == "api.discogs.com" ? "Discogs token=geheim" : null, c.Key));
        Assert.DoesNotContain(server.Calls, c => c.Path.Contains("geheim"));
    }

    [Fact]
    public async Task OhneSchlüsselBleibtDiscogsAus()
    {
        var (online, server) = Start(_ => throw new InvalidOperationException(), "");
        await online.FindBarcodeAsync("724352190201", Demo.UnknownToc, []);
        await online.SearchAsync("Jemand", "Etwas", Demo.UnknownToc, [], second: true);
        Assert.All(server.Calls, c => Assert.NotEqual("api.discogs.com", c.Host));
    }

    [Fact]
    public async Task FalscherSchlüsselWirdGemeldet()
    {
        var (online, _) = Start(_ => (HttpStatusCode.Unauthorized, """{"message":"Invalid consumer token"}"""));
        var problems = new List<string>();
        Assert.Empty(await online.SearchAsync("Jemand", "Etwas", Demo.UnknownToc, problems, second: true));
        Assert.StartsWith("Discogs nimmt deinen Schlüssel nicht an", Assert.Single(problems));
    }

    [Fact]
    public async Task NamenssucheNurFürDieCdImLaufwerk()
    {
        var (online, server) = Start(r => (HttpStatusCode.OK, r.RequestUri!.AbsolutePath == "/releases/77" ? Release() : Hits));
        Assert.Empty(await online.SearchAsync("Jemand", "Et & was", Demo.UnknownToc, []));
        Assert.Single(await online.SearchAsync("Jemand", "Et & was", Demo.UnknownToc, [], second: true));
        Assert.Contains(server.Calls, c => c.Path == "/database/search?type=release&per_page=50&artist=Jemand&release_title=Et & was&format=CD");
        Assert.DoesNotContain(server.Calls, c => c.Path == "/releases/70");
    }

    private static AlbumInfo? Parse(string json) => OnlineData.ParseDiscogs(Encoding.UTF8.GetBytes(json), Demo.UnknownToc);

    [Theory, InlineData("2-"), InlineData("2."), InlineData("CD2-")]
    public void ZweiteCdAusEinemSet(string prefix)
    {
        var set = Release(prefix, """[{"name":"CD","qty":"2"}]""").Replace("""{"position":"","type_":"heading","title":"Studio","duration":""},""", """{"position":"1-1","type_":"track","title":"Vorher","duration":"3:00"},{"position":"DVD-1","type_":"track","title":"Film","duration":"90:00"},""");
        var a = Parse(set)!;
        Assert.Equal((2, 2, Match.LengthsFit), (a.DiscNumber, a.DiscCount, a.Match));
    }

    [Fact]
    public void SätzeUndTeileEinesTitels()
    {
        var length = Demo.UnknownToc.AudioTracks.Select(Time).ToList();
        var a = Parse($$"""
            {"id":1,"title":"Sinfonien","year":0,"genres":["Classical"],"formats":[{"name":"CD","qty":"1"}],"artists":[{"name":"Orchester"}],"extraartists":[{"name":"Mozart (3)","role":"Composed By","tracks":""}],
             "tracklist":[{"position":"","type_":"index","title":"Sinfonie 1","sub_tracks":[{"position":"1","type_":"track","title":"Allegro","duration":"{{length[0]}}"},{"position":"2","type_":"track","title":"Andante","duration":"{{length[1]}}"}]},
              {"position":"3a","type_":"track","title":"Vorspiel","duration":"0:01"},{"position":"3b","type_":"track","title":"Tanz","duration":""},{"position":"4","type_":"track","title":"Ende","duration":"{{length[3]}}"}]}
            """)!;
        Assert.Equal(["Sinfonie 1: Allegro", "Sinfonie 1: Andante", "Vorspiel / Tanz", "Ende"], a.Tracks.Select(t => t.Title));
        Assert.Equal(("Mozart", "", Match.Weak), (a.Composer, a.Year, a.Match));
    }

    [Fact]
    public void FalscheTitelzahlUndSchallplattenZählenNicht()
    {
        Assert.Null(OnlineData.ParseDiscogs(Encoding.UTF8.GetBytes(Release()), Demo.Toc.AudioTracks.Count() == 4 ? new Toc([.. Demo.Toc.Tracks.Take(3)], Demo.Toc.Tracks[3].Offset) : Demo.Toc));
        Assert.Null(Parse(Release("", """[{"name":"Vinyl","qty":"1"}]""")));
        Assert.Null(Parse("{}"));
    }

    [Fact]
    public void SchlüsselStehtNichtLesbarInDenEinstellungen()
    {
        var s = new Settings { DiscogsToken = " abcDEF123 " };
        // Ein Schlüssel aus der Zeit vor dem Häkchen wirkt weiter.
        Assert.True(OnlineData.DiscogsReady(s));
        Assert.False(OnlineData.DiscogsReady(new Settings { DiscogsToken = "abc", UseDiscogs = false }));
        Assert.Equal("abcDEF123", s.Clone().DiscogsToken);
        Assert.DoesNotContain("abcDEF123", System.Text.Json.JsonSerializer.Serialize(s));
        s.DiscogsToken = "";
        Assert.Null(s.DiscogsSecret);
        Assert.Equal("", new Settings { DiscogsSecret = "kein base64!" }.DiscogsToken);
    }
}
