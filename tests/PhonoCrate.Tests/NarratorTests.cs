using System.Net;
using System.Text;
using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class NarratorTests
{
    [Theory]
    [InlineData("Ungekürzte Lesung. Gelesen von Gert Westphal. Regie: Otto Muster", "Gert Westphal")]
    [InlineData("GELESEN VON\nEVA BEISPIEL", "EVA BEISPIEL")]
    [InlineData("gelesen von Eva Beispiel und Otto von der Heide, Hamburg", "Eva Beispiel, Otto von der Heide")]
    [InlineData("Thomas Mann ; Lesung mit Gert Westphal", "Gert Westphal")]
    [InlineData("Read by Stephen Fry", "Stephen Fry")]
    [InlineData("Sprecher: Anna-Lena O'Hara", "Anna-Lena O'Hara")]
    [InlineData("Gelesen von den besten", null)]
    [InlineData("Ein Roman", null)]
    public void FindetDenSprecherImText(string text, string? name) => Assert.Equal(name, Narrator.Find(text));

    [Theory]
    [InlineData("Buddenbrooks (Ungekürzte Lesung)", "Buddenbrooks", true)]
    [InlineData("Buddenbrooks: Verfall einer Familie", "buddenbrooks", true)]
    [InlineData("Der Zauberberg (CD 2)", "Der Zauberberg", true)]
    [InlineData("Emma", "Emmanuelle", false)]
    [InlineData("Tonio Kröger", "Der Tod in Venedig", false)]
    public void ErkenntDasselbeBuch(string a, string b, bool same) => Assert.Equal(same, Narrator.SameTitle(a, b));

    [Fact]
    public void LiestDenKatalogDerNationalbibliothek()
    {
        static string Record(string id, string title, string rest) => $"""<record><recordData><record xmlns="http://www.loc.gov/MARC21/slim"><controlfield tag="001">{id}</controlfield><datafield tag="245"><subfield code="a">{title}</subfield></datafield>{rest}</record></recordData></record>""";
        const string reader = """<datafield tag="700"><subfield code="a">Westphal, Gert</subfield><subfield code="4">nrt</subfield></datafield>""";
        var xml = $"""<?xml version="1.0"?><searchRetrieveResponse xmlns="http://www.loc.gov/zing/srw/"><records>{Record("1", "Buddenbrooks", reader + """<datafield tag="264"><subfield code="b">Hörverlag</subfield><subfield code="c">[2009]</subfield></datafield>""")}{Record("2", "Ganz anderes Buch", reader)}{Record("3", "Buddenbrooks", """<datafield tag="700"><subfield code="a">Muster, Otto</subfield><subfield code="e">Regisseur</subfield></datafield>""")}</records></searchRetrieveResponse>""";
        Assert.Equal([new("Gert Westphal", "Deutsche Nationalbibliothek", "Buddenbrooks, Hörverlag, 2009", "https://d-nb.info/1")], OnlineData.ParseLibrary(Encoding.UTF8.GetBytes(xml), "Buddenbrooks"));
        // Ein anderer Band derselben Reihe ist ein anderes Buch.
        static string Part(string part) => $"""<record xmlns="http://www.loc.gov/MARC21/slim"><datafield tag="245"><subfield code="a">Reihe</subfield><subfield code="n">1</subfield>{part}</datafield>{reader}</record>""";
        string? Of(string part) => OnlineData.ParseLibrary(Encoding.UTF8.GetBytes(Part(part)), "Reihe und der rote Stein").SingleOrDefault()?.Edition;
        Assert.Equal(("Reihe. Reihe und der rote Stein", null, null), (Of("""<subfield code="p">Reihe und der rote Stein</subfield>"""), Of("""<subfield code="p">Reihe und der blaue Stein</subfield>"""), Of("")));
        Assert.Throws<FormatException>(() => OnlineData.ParseLibrary("<html>"u8.ToArray(), "x"));
        // Eine fremde Datei darf nichts nachladen.
        Assert.Throws<FormatException>(() => OnlineData.ParseLibrary("<!DOCTYPE a [<!ENTITY b SYSTEM \"file:///etc/passwd\">]><a>&b;</a>"u8.ToArray(), "x"));
    }

    [Fact]
    public void LiestMusicBrainzUndDiscogs()
    {
        static string Track(string by) => $$$"""{"recording":{"relations":[{"type":"vocal","attributes":["spoken vocals"],"artist":{"name":"{{{by}}}"}},{"type":"producer","attributes":[],"artist":{"name":"Regie"}}]}}""";
        static string Release(string tracks, string extra = "") => $$$"""{"id":"r","title":"Buch","date":"2007-09","label-info":[{"label":{"name":"Verlag"}}],"artist-credit":[{"name":"Autor","joinphrase":""}],"media":[{"tracks":[{{{tracks}}}]}]{{{extra}}}}""";
        static NarratorHit? Read(string json) => OnlineData.ParseMusicBrainzNarrator(Encoding.UTF8.GetBytes(json));
        // Wer nur einmal zu Wort kommt, ist nicht der Sprecher des Buchs.
        Assert.Equal(new("Eva", "MusicBrainz", "Buch, Verlag, 2007", "https://musicbrainz.org/release/r"), Read(Release($"{Track("Eva")},{Track("Eva")},{Track("Otto")}")));
        Assert.Null(Read(Release("")));
        Assert.Equal("Eva Beispiel", Read(Release("", ""","disambiguation":"gelesen von Eva Beispiel" """))?.Name);
        Assert.Equal("Eva Beispiel", Read(Release("").Replace("\"Autor\",\"joinphrase\":\"\"}", "\"Autor\",\"joinphrase\":\" gelesen von \"},{\"name\":\"Eva Beispiel\"}"))?.Name);
        Assert.Equal(new("Eva", "Discogs", "Buch, Verlag, 2001", "https://www.discogs.com/release/5"), OnlineData.ParseDiscogsNarrator("""{"id":5,"title":"Buch","year":2001,"labels":[{"name":"Verlag (2)"}],"extraartists":[{"name":"Eva (3)","role":"Read By [Sprecherin]"},{"name":"Otto","role":"Producer"}]}"""u8.ToArray()));
    }

    private sealed class Fake(List<string> asked) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            asked.Add(Uri.UnescapeDataString(r.RequestUri!.ToString()));
            return Task.FromResult(new HttpResponseMessage(r.RequestUri.Host == "services.dnb.de" ? HttpStatusCode.InternalServerError : HttpStatusCode.NotFound));
        }
    }

    [Fact]
    public async Task FragtNurEingeschalteteDiensteNachAutorUndTitel()
    {
        var (asked, problems) = (new List<string>(), new List<string>());
        var s = new Settings { UseMusicBrainz = false, UseLibrary = false };
        var online = new OnlineData(OnlineData.CreateClient(new Fake(asked)), () => s);
        var book = new AlbumInfo { Artist = "Thomas Mann", Title = "Buddenbrooks (Ungekürzte Lesung)" };
        Assert.Empty(await online.FindNarratorsAsync(book, problems));
        Assert.Empty(asked);
        s.UseLibrary = true;
        Assert.Empty(await online.FindNarratorsAsync(book, problems));
        Assert.EndsWith("query=TIT=\"Buddenbrooks\" and WOE=\"Mann\" and (WOE=Erzähler or WOE=Sprecher or WOE=gelesen)", Assert.Single(asked));
        Assert.Contains("Nationalbibliothek", Assert.Single(problems));
    }
}
