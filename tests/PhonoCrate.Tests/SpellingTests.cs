using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class SpellingTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-schreibweise").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    private string BookPath => Path.Combine(_dir, "..", Path.GetFileName(_dir) + "-schreibweisen.json");
    private SpellingBook Book() => new(BookPath);

    private CollectionItem Album(string artist, string title, int disc = 1, params string[] tracks)
    {
        var record = new AlbumRecord
        {
            MusicBrainzDiscId = Guid.NewGuid().ToString(), LeadOut = 90000,
            Tracks = [.. Enumerable.Range(1, Math.Max(1, tracks.Length)).Select(n => new RecordedTrack { Number = n, Offset = 150 + n * 9000 })],
            Album = new() { Artist = artist, Title = title, Year = "2002", DiscNumber = disc, DiscCount = 2, Tracks = [.. tracks.Select((t, n) => new TrackInfo { Number = n + 1, Title = t, Artist = artist })] },
        };
        var folder = Directory.CreateDirectory(Path.Combine(_dir, Guid.NewGuid().ToString("N"))).FullName;
        record.Save(Path.Combine(folder, "cd-info.json"));
        return CollectionItem.Read(Path.Combine(folder, "cd-info.json"))!;
    }

    private List<SpellingProposal> Find() => SpellingProposal.Find(Collection.Scan(_dir).Items);

    [Theory]
    [InlineData("Don't Stop", "DONT STOP", true)]
    [InlineData("Rock & Roll", "Rock and Roll", true)]
    [InlineData("Song", "Song (Live)", false)]
    [InlineData("Song", "Song (Remastered)", false)]
    [InlineData("Teil 1", "Teil 2", false)]
    [InlineData("1, 2", "12", false)]
    [InlineData("C", "C#", false)]
    [InlineData("A", "A+", false)]
    [InlineData("Hits", "Hits (Deluxe Edition)", false)]
    public void GleicheTitel(string a, string b, bool same) => Assert.Equal(same, SpellingBook.TitleKey(a) == SpellingBook.TitleKey(b));

    [Theory]
    [InlineData("Alanis Morissette", "Alanis Morrisette", true)]
    [InlineData("Peter Maffay", "Peter Maffey", true)]
    [InlineData("Depeche Mode", "Depeche Mdoe", false)] // zu kurz, um sicher zu sein
    [InlineData("Metallica", "Metalica", true)]
    [InlineData("Tom Jones", "Tim Jones", false)]
    [InlineData("Johann Strauss", "Johanna Strauss", false)]
    [InlineData("Ali Farka Touré", "Ali Farka Touré with Ry Cooder", false)]
    [InlineData("Johann Christian Bach", "Johann Christoph Bach", false)]
    [InlineData("Apollo 440", "Apollo 441", false)]
    public void Tippfehler(string a, string b, bool near) => Assert.Equal((near, near), (Spellings.Near(a, b), Spellings.Near(b, a)));

    [Fact]
    public void TippfehlerUndKomponistenWerdenGefundenUndAngeglichen()
    {
        Album("Alanis Morissette", "Jagged Little Pill", 1, "Ironic");
        Album("Alanis Morrisette", "Supposed Former Infatuation Junkie", 1, "Baba");
        Album("Ali Farka Touré", "Niafunké", 1, "Ali's Here");
        var composed = Album("Ali Farka Touré", "Talking Timbuktu", 1, "Bonde");
        composed.Record.Album.Composer = "Ali Farka Toure";
        composed.Record.Save(composed.RecordPath);

        var open = Find();
        Assert.Equal(["Alanis Morissette, Alanis Morrisette", "Ali Farka Touré, Ali Farka Toure"], open.Select(p => string.Join(", ", p.Names.Select(n => n.Name))));
        Assert.All(open, p => Assert.Equal(SpellingKind.Artist, p.Kind));
        var book = Book();
        book.Set(open[0], "Alanis Morissette");
        var rule = book.Set(open[1], "Ali Farka Touré");
        Assert.All(open, p => Assert.True(book.Settled(p)));
        Assert.Equal("Alanis Morissette", book.OfArtist("alanis morrisette")!.Name);
        var (fixedOne, changes) = book.Apply(composed.Record.Album);
        Assert.Equal(("Ali Farka Touré", SpellingField.Composer), (fixedOne.Composer, Assert.Single(changes).Field));
        // Auch das lässt sich zurücknehmen.
        book.Log(composed.RecordPath, changes);
        book.Remove(rule, true);
        Assert.Equal("Ali Farka Toure", book.Restored(composed.RecordPath, fixedOne)!.Composer);
        // Ein Album ohne Komponist bleibt ohne.
        Assert.Null(book.Apply(new() { Artist = "Alanis Morrisette", Title = "Neu" }).Album.Composer);
    }

    [Fact]
    public void VorschlagNurBeiAndererSchreibweise()
    {
        Assert.Equal((true, "Alanis Morissette"), OnlineData.ParseArtists(["Alanis Morissette", "Alanish"], "Alanis Morrisette"));
        Assert.Equal((true, null), OnlineData.ParseArtists(["Alanish", "Alanis Morissette"], "Alanis Morissette"));
        Assert.Equal((true, "AC/DC"), OnlineData.ParseArtists(["AC/DC"], "ACDC"));
        // Andere Anführungszeichen sind kein Fehler.
        Assert.Equal((true, null), OnlineData.ParseArtists(["Guns N’ Roses"], "Guns N' Roses"));
        Assert.Equal((true, null), OnlineData.ParseArtists(["Ganz Andere"], "Unbekannte Band"));
        Assert.Equal((false, null), OnlineData.ParseArtists([], "Unbekannte Band"));
    }

    [Fact]
    public void ZweiCdsEinesAlbumsMitVerschiedenenTiteln()
    {
        Album("Aerosmith", "O, Yeah! Ultimate Aerosmith Hits", 2, "Eins");
        Album("Aerosmith", "Oh Yeah! Ultimate Aerosmith Hits", 1, "Zwei");
        Album("Aerosmith", "Live!", 1, "Drei");
        var p = Assert.Single(Find());
        Assert.Equal((SpellingKind.Album, "Aerosmith", 2), (p.Kind, p.Artist, p.Names.Count));
        var book = Book();
        Assert.False(book.Settled(p));
        book.Set(p, "O, Yeah! Ultimate Aerosmith Hits");
        // Gilt auch nach einem Neustart und für ein neues Album, das noch einmal anders heißt.
        book = Book();
        Assert.True(book.Settled(p));
        var fresh = new AlbumInfo { Artist = "AEROSMITH", Title = "oh yeah ultimate aerosmith hits" };
        Assert.Equal("O, Yeah! Ultimate Aerosmith Hits", book.Apply(fresh).Album.Title);
        // Bei einer anderen Band bleibt derselbe Titel unberührt.
        var other = new AlbumInfo { Artist = "Queen", Title = "Oh Yeah! Ultimate Aerosmith Hits" };
        Assert.Same(other, book.Apply(other).Album);
    }

    [Fact]
    public void KünstlerWerdenAuchBeiTitelnAngeglichenUndLassenSichZurücknehmen()
    {
        var one = Album("AC-DC", "Power", 1, "Thunderstruck");
        Album("ACDC", "Live", 1, "Thunder Struck", "Hells Bells");
        var found = Find();
        Assert.Equal([SpellingKind.Artist, SpellingKind.Track], found.Select(p => p.Kind));
        var book = Book();
        var artist = book.Set(found[0], "AC/DC");
        var title = book.Set(found[1], "Thunderstruck");
        var (album, changes) = book.Apply(one.Album);
        Assert.Equal(("AC/DC", "AC/DC", "Thunderstruck"), (album.Artist, album.Tracks[0].Artist, album.Tracks[0].Title));
        Assert.Equal([SpellingField.Artist, SpellingField.TrackArtist], changes.Select(c => c.Field));
        Assert.Empty(book.Apply(album).Changes);
        Assert.Equal("AC-DC", one.Album.Artist);

        book.Log(one.RecordPath, changes);
        book.Moved(one.RecordPath, "/neu/cd-info.json");
        Assert.Equal((1, 0), (book.Changed(artist), book.Changed(title)));
        // Später noch einmal anders festgelegt.
        book.Change(artist, "Ac/Dc");
        var again = book.Apply(album);
        book.Log("/neu/cd-info.json", again.Changes);
        Assert.Equal("Thunderstruck", book.Apply(new() { Artist = "ACDC", Title = "x", Tracks = [new() { Number = 1, Title = "THUNDERSTRUCK" }] }).Album.Tracks[0].Title);
        book.Remove(artist, true);
        book = Book();
        Assert.True(book.Restoring("/neu/cd-info.json"));
        var back = book.Restored("/neu/cd-info.json", again.Album)!;
        Assert.Equal(("AC-DC", "AC-DC"), (back.Artist, back.Tracks[0].Artist));
        // Was inzwischen von Hand geändert wurde, bleibt.
        Assert.Null(book.Restored("/neu/cd-info.json", new() { Artist = "Anders", Title = "Power", Tracks = [new() { Number = 1, Title = "x", Artist = "Anders" }] }));
        book.RestoreDone("/neu/cd-info.json");
        Assert.False(Book().Restoring("/neu/cd-info.json"));
        Assert.Equal("Thunderstruck", Assert.Single(Book().Rules).Name);
    }

    [Fact]
    public void SoLassenGiltBisEtwasNeuesDazukommt()
    {
        Album("Sting", "Eins", 1, "a");
        Album("STING", "Zwei", 1, "b");
        var book = Book();
        book.Set(Assert.Single(Find()), null);
        Assert.True(book.Settled(Assert.Single(Find())));
        Assert.Empty(book.Apply(new() { Artist = "STING", Title = "x" }).Changes);
        Album("sting", "Drei", 1, "c");
        var p = Assert.Single(Find());
        Assert.False(book.Settled(p));
        book.Set(p, "Sting");
        Assert.True(book.Settled(p));
        Assert.Equal("Sting", Assert.Single(book.Rules).Name);
    }

    [Fact]
    public void EineBeschädigteDateiWirdBeiseitegelegt()
    {
        File.WriteAllText(BookPath, "{ kaputt");
        Assert.Empty(Book().Rules);
        Assert.True(File.Exists(BookPath + ".defekt"));
    }

    [Fact]
    public void DerRhythmusBestimmtDiePrüfung()
    {
        var now = new DateTime(2026, 12, 31);
        Assert.True(new Settings().SpellingCheckDue(now));
        Assert.False(new Settings { SpellingRhythm = SpellingRhythm.Off }.SpellingCheckDue(now));
        foreach (var (rhythm, days) in new[] { (SpellingRhythm.Daily, 1), (SpellingRhythm.Weekly, 7), (SpellingRhythm.Monthly, 31) })
        {
            Assert.False(new Settings { SpellingRhythm = rhythm, LastSpellingCheck = now.AddDays(-days * 0.9) }.SpellingCheckDue(now));
            Assert.True(new Settings { SpellingRhythm = rhythm, LastSpellingCheck = now.AddDays(-days) }.SpellingCheckDue(now));
        }
    }

    [Fact]
    public async Task NachsehenNimmtNurPassendeNamenUndSchicktKeineMailAnWikidata()
    {
        Album("Aerosmith", "O, Yeah! Ultimate Aerosmith Hits", 2, "Eins");
        Album("Aerosmith", "Oh Yeah! Ultimate Aerosmith Hits", 1, "Zwei");
        var server = new Answers();
        var online = new OnlineData(OnlineData.CreateClient(server), () => new Settings { ContactEmail = "a@example.com" });
        var problems = new List<string>();
        var found = await online.FindSpellingsAsync(Assert.Single(Find()), problems);
        Assert.Empty(problems);
        Assert.Equal([("MusicBrainz", "O, Yeah! Ultimate Aerosmith Hits"), ("Wikidata", "O, Yeah! Ultimate Aerosmith Hits")], found);
        Assert.Single(server.Seen, r => r.Host == "musicbrainz.org");
        Assert.All(server.Seen, r => Assert.Equal(r.Host != "www.wikidata.org", r.Agent.Contains("a@example.com")));
    }

    private sealed class Answers : HttpMessageHandler
    {
        public List<(string Host, string Agent)> Seen { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            Seen.Add((r.RequestUri!.Host, string.Join(" ", r.Headers.GetValues("User-Agent"))));
            return Task.FromResult(new HttpResponseMessage { Content = new StringContent(r.RequestUri.Host == "www.wikidata.org"
                ? """{"query":{"pages":{"1":{"index":2,"entityterms":{"label":["O, Yeah! Ultimate Aerosmith Hits"]}},"2":{"index":1,"entityterms":{"label":["Aerosmith"]}},"3":{"index":3}}}}"""
                : """{"release-groups":[{"title":"Big Ones"},{"title":"O, Yeah! Ultimate Aerosmith Hits"}]}""") });
        }
    }

    [Theory]
    [InlineData("Various", true)]
    [InlineData("V.A.", true)]
    [InlineData("VA", true)]
    [InlineData("diverse", true)]
    [InlineData("Verschiedene Interpreten", true)]
    [InlineData("various artists", true)]
    [InlineData("Van Halen", false)]
    [InlineData("Various Production", false)]
    [InlineData("", false)]
    public void ErkenntSampler(string name, bool is_) => Assert.Equal(is_, Sampler.Is(name));

    [Fact]
    public void SamplerBekommenEinenNamen()
    {
        var (book, s) = (Book(), new Settings());
        AlbumInfo Hits() => new() { Artist = "VA", Title = "Hits", Tracks = [new() { Number = 1, Title = "Eins", Artist = "Band 1" }, new() { Number = 2, Title = "Zwei", Artist = "Diverse" }] };
        var now = book.Fix(Hits(), s);
        // Die Künstler der Titel bleiben.
        Assert.Equal(("Various Artists", "Band 1", "Diverse"), (now.Artist, now.Tracks[0].Artist, now.Tracks[1].Artist));
        Assert.Equal("VA", book.Fix(Hits(), new() { UnifyVarious = false }).Artist);
        s.VariousName = " Sampler ";
        Assert.Equal("Sampler", book.Fix(Hits(), s).Artist);
        Assert.Equal("Various Artists", Sampler.ForMusicBrainz(book.Fix(Hits(), s), s).Artist);
        Assert.Equal("Band", book.Fix(new() { Artist = "Band", Title = "X" }, s).Artist);
        s.VariousName = "";
        Assert.Equal("Various Artists", book.Fix(Hits(), s).Artist);
    }

    [Fact]
    public void VorhandeneSamplerWerdenNurVorgeschlagen()
    {
        Album("Various", "Hits 1", 1, "Eins");
        Album("Diverse", "Hits 2", 1, "Eins");
        Album("Band", "Platte", 1, "Lied");
        var items = Collection.Scan(_dir).Items;
        Assert.Empty(SpellingProposal.Find(items));
        var (p, book) = (Assert.Single(SpellingProposal.Find(items, "Various Artists")), Book());
        Assert.Equal(("Various Artists", 2, 2), (p.Wanted, p.Names.Count, p.Items.Count()));
        // Von selbst ändert sich an ihnen nichts.
        Assert.All(items, i => Assert.Empty(book.Apply(i.Album).Changes));
        book.Set(p, "Various Artists");
        Assert.True(book.Settled(p));
        Assert.Equal(2, items.Count(i => book.Apply(i.Album).Changes.Count > 0));
        // Gilt in den Einstellungen ein anderer Name, zählt die alte Festlegung nicht mehr.
        book.VariousRenamed("Various Artists");
        Assert.Empty(book.Rules);
        Album("Various Artists", "Hits 3", 1, "Eins");
        Assert.Equal(3, Assert.Single(SpellingProposal.Find(Collection.Scan(_dir).Items, "Sampler")).Names.Count);
    }

    [Fact]
    public void EinheitlicheSamplerBrauchenKeinenVorschlag()
    {
        Album("Various Artists", "Hits", 1, "Eins");
        Assert.Empty(SpellingProposal.Find(Collection.Scan(_dir).Items, "Various Artists"));
    }
}
