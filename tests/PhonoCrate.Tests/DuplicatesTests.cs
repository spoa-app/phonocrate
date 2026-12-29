using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class DuplicatesTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-doppelt").FullName;
    private string Root => Path.Combine(_dir, "Musik");
    private string Away => Path.Combine(_dir, "Aussortiert");
    private Settings Settings => new() { TargetFolder = Root };

    /// <summary>Kurze echte Dateien, denn die Qualität steht im Kopf der Datei.</summary>
    private string Album(string folder, string artist, string title, string extension, int confirmed, params (string Title, int Seconds)[] tracks)
    {
        var path = Directory.CreateDirectory(Path.Combine(Root, folder)).FullName;
        var toc = Demo.MakeToc(tracks.Select(t => t.Seconds).ToArray());
        var results = tracks.Select((t, i) => new TrackResult(i + 1, TrackState.Done, [Path.Combine(path, $"{i + 1:00} {t.Title}{extension}")], "", "", confirmed)).ToList();
        foreach (var r in results) Write(r.Files[0], extension);
        File.WriteAllBytes(Path.Combine(path, "cover.jpg"), Demo.CoverImage());
        var record = AlbumRecord.Create(path, toc, new AlbumInfo { Artist = artist, Title = title, Tracks = tracks.Select((t, i) => new TrackInfo { Number = i + 1, Title = t.Title }).ToList() }, results);
        for (var i = 0; i < tracks.Length; i++) record.Tracks[i].Confirmed = confirmed;
        record.MusicBrainzDiscId = folder;
        record.Save(Path.Combine(path, "cd-info.json"));
        return path;
    }

    private static void Write(string file, string extension)
    {
        using var encoder = extension == ".flac" ? Encoder.CreateFlac(file, 5) : Encoder.CreateMp3(file, Mp3Mode.Cbr, 0, 128);
        encoder.Write(new byte[44100 * 4]);
        encoder.Finish();
    }

    private List<DuplicateGroup> Find(bool songs = false, bool network = false) => Duplicates.Find(Collection.Scan(Root), songs, default, _ => network);
    private DuplicateResult Apply(List<DuplicateGroup> groups, bool network = false) =>
        Duplicates.Apply(groups, Root, Away, Settings, null, default, f => { File.Delete(f); return true; }, _ => network);
    private static DuplicateCopy In(DuplicateGroup g, string folder) => g.Copies.Single(c => c.Item.Folder == folder);

    private static readonly (string, int)[] Two = [("Eins", 200), ("Zwei", 180)];

    [Fact]
    public void BessereFassungWirdEmpfohlenAberNichtsAusgewählt()
    {
        var mp3 = Album("A/X", "A", "X", ".mp3", 0, Two);
        var flac = Album("A/X neu", "A", "X", ".flac", 5, Two);
        // Nur MP3 und nur FLAC gehören nebeneinander, das ist nicht doppelt.
        Assert.Empty(Find());
        var both = Album("A/X beide", "A", "X", ".flac", 5, Two);
        Write(Path.Combine(both, "01 Eins.mp3"), ".mp3");
        var path = Path.Combine(both, "cd-info.json");
        var record = AlbumRecord.Load(path);
        record.Tracks[0].Files.Add("01 Eins.mp3");
        record.Save(path);

        var g = Assert.Single(Find());
        Assert.Equal(3, g.Copies.Count);
        Assert.All(g.Copies, c => Assert.Equal(DuplicateAction.Keep, c.Action));
        // Zwei gleich gute FLAC-Fassungen: keine sticht heraus.
        Assert.DoesNotContain(g.Copies, c => c.Recommended);
        Directory.Delete(flac, true);
        g = Assert.Single(Find());
        Assert.True(In(g, both).Recommended);
        Assert.False(In(g, mp3).Recommended);
    }

    [Fact]
    public void AndereAusgabeBekommtKeineEmpfehlung()
    {
        Album("A/X", "A", "X", ".flac", 0, Two);
        Album("A/X lang", "A", "X", ".flac", 9, [.. Two, ("Zugabe", 90)]);
        var g = Assert.Single(Find());
        Assert.DoesNotContain(g.Copies, c => c.Recommended);
        Assert.Contains("andere Ausgaben", g.Advice);
    }

    [Fact]
    public void AlbumWirdMitAllemVerschobenUndDieAndereFassungBleibt()
    {
        var one = Album("A/X", "A", "X", ".flac", 0, Two);
        var two = Album("A/X (2)", "A", "X", ".flac", 3, Two);
        File.WriteAllText(Path.Combine(one, "Booklet.pdf"), "pdf");
        var g = Find();
        Assert.True(In(g[0], two).Recommended);
        In(g[0], one).Action = DuplicateAction.Move;
        var r = Apply(g, network: true);
        Assert.Empty(r.Failed);
        Assert.Equal((1, 0), (r.Moved, r.Deleted));
        Assert.False(Directory.Exists(one));
        Assert.Equal(["01 Eins.flac", "02 Zwei.flac", "Booklet.pdf", "cd-info.json", "cover.jpg"], Directory.GetFiles(Path.Combine(Away, "A", "X")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(two, Assert.Single(Collection.Scan(Root).Items).Folder);
        Assert.Contains("01 Eins.flac", File.ReadAllText(Assert.Single(Directory.GetFiles(Importer.LogFolder(Root)))));
    }

    [Fact]
    public void LöschenLässtFremdesLiegenUndGehtNieAufNetzlaufwerken()
    {
        var one = Album("A/X", "A", "X", ".flac", 0, Two);
        var two = Album("A/X (2)", "A", "X", ".flac", 3, Two);
        File.WriteAllText(Path.Combine(one, "Booklet.pdf"), "pdf");
        var g = Find();
        In(g[0], one).Action = DuplicateAction.Delete;
        Assert.Single(Apply(g, network: true).Failed);
        Assert.Equal(5, Directory.GetFiles(one).Length);
        Assert.False(Find(network: true)[0].Copies[0].CanDelete);

        Assert.Equal(1, Apply(g).Deleted);
        Assert.Equal(["Booklet.pdf"], Directory.GetFiles(one).Select(Path.GetFileName));
        Assert.Equal(4, Directory.GetFiles(two).Length);
    }

    [Fact]
    public void EineFassungBleibtImmer()
    {
        var one = Album("A/X", "A", "X", ".flac", 0, Two);
        var two = Album("A/X (2)", "A", "X", ".flac", 3, Two);
        var g = Find();
        foreach (var c in g[0].Copies) c.Action = DuplicateAction.Move;
        Assert.Single(Duplicates.WithoutSurvivor(g));
        Assert.Equal(2, Apply(g).Failed.Count);
        Assert.True(File.Exists(Path.Combine(one, "01 Eins.flac")));

        // Die behaltene Fassung verschwindet, während das Fenster offen ist.
        In(g[0], two).Action = DuplicateAction.Keep;
        File.Delete(Path.Combine(two, "02 Zwei.flac"));
        Assert.Contains("fehlt", Assert.Single(Apply(g).Failed));
        Assert.True(File.Exists(Path.Combine(one, "02 Zwei.flac")));
    }

    [Fact]
    public void ZweiWegeZuDenselbenDateienWerdenErkannt()
    {
        var one = Album("A/X", "A", "X", ".flac", 0, Two);
        Directory.CreateSymbolicLink(Path.Combine(Root, "B"), Path.Combine(Root, "A"));
        var g = Find();
        Assert.Equal(2, Assert.Single(g).Copies.Count);
        g[0].Copies[1].Action = DuplicateAction.Delete;
        Assert.Contains("denselben Dateien", Assert.Single(Apply(g).Failed));
        Assert.Equal(4, Directory.GetFiles(one).Length);
    }

    [Fact]
    public void LiedAufAlbumUndBestOfNurMitSchalter()
    {
        var album = Album("A/X", "A", "X", ".flac", 3, Two);
        var best = Album("A/Best of", "A", "Best of", ".flac", 0, ("Anderes", 100), ("Eins", 201), ("Zwei", 300));
        Assert.Empty(Find());
        var c = Collection.Scan(Root);
        Assert.DoesNotContain(c.Items, i => i.Duplicate);
        c.CountSongs = true;
        Assert.Equal([1], c.Items.Single(i => i.Folder == album).DuplicateTracks);
        Assert.Equal([2], c.Items.Single(i => i.Folder == best).DuplicateTracks);

        // „Zwei“ ist auf dem Best-of viel länger, also eine andere Aufnahme.
        var g = Find(songs: true);
        Assert.Equal("A – Eins", Assert.Single(g).Name);
        Assert.True(In(g[0], album).Recommended);
        In(g[0], best).Action = DuplicateAction.Move;
        Assert.Empty(Apply(g).Failed);
        Assert.True(File.Exists(Path.Combine(Away, "A", "Best of", "02 Eins.flac")));
        Assert.Equal(["01 Anderes.flac", "03 Zwei.flac", "cd-info.json", "cover.jpg"], Directory.GetFiles(best).Select(Path.GetFileName).Order());
        Assert.Empty(Find(songs: true));
    }

    [Fact]
    public void LoseLiederVerschwindenAusDerListe()
    {
        Album("A/X", "A", "X", ".flac", 3, Two);
        var loose = Album("A/Einzeltitel", "A", "Einzeltitel", ".flac", 0, ("Eins", 200), ("Solo", 100));
        var g = Find(songs: true);
        In(g[0], loose).Action = DuplicateAction.Delete;
        Assert.Equal(1, Apply(g).Deleted);
        Assert.Equal([2], AlbumRecord.Load(Path.Combine(loose, "cd-info.json")).Tracks.Select(t => t.Number));
        Assert.False(Collection.Scan(Root).Items.Single(i => i.Folder == loose).Incomplete);
    }

    [Fact]
    public void ZielLiegtNichtInDerSammlung()
    {
        Assert.NotEqual("", Duplicates.CheckTarget("", Settings));
        Assert.NotEqual("", Duplicates.CheckTarget(Path.Combine(Root, "weg"), Settings));
        Assert.NotEqual("", Duplicates.CheckTarget("weg", Settings));
        Assert.Equal("", Duplicates.CheckTarget(Away, Settings));
    }
}
