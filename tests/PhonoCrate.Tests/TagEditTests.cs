using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

public sealed class TagEditTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-bearbeiten").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    private static readonly Dictionary<int, (string, string)> None = [];

    private static AlbumInfo Album(string title = "Hits", int disc = 1) => new()
    {
        Artist = "falco", Title = title, Year = "1986", Genre = "Pop", DiscNumber = disc, ReleaseId = "r",
        Tracks = [new() { Number = 1, Title = "Eins", Artist = "falco" }, new() { Number = 2, Title = "Zwei", Artist = "Gast" }],
    };

    [Fact]
    public void NurGeänderteFelderÄndernSich()
    {
        var now = new TagEdit { Artist = "Falco", Genre = "" }.Apply(Album(), new Dictionary<int, (string, string)> { [2] = ("Zwei (Live)", "Gast") });
        Assert.Equal(("Falco", "Hits", "1986", "", "r"), (now.Artist, now.Title, now.Year, now.Genre, now.ReleaseId));
        // Der Titelkünstler geht mit dem Album mit, der Gast bleibt.
        Assert.Equal([("Eins", "Falco"), ("Zwei (Live)", "Gast")], now.Tracks.Select(t => (t.Title, t.Artist)));
        Assert.Equal(["Künstler", "Genre", "Titel 2"], TagEdit.Changes(Album(), now).Select(c => c.Field));
        Assert.Empty(TagEdit.Changes(Album(), new TagEdit().Apply(Album(), None)));
        Assert.Equal((2, 3), new TagEdit { NumberDiscs = true }.Apply(Album(), None, 2, 3) is var d ? (d.DiscNumber, d.DiscCount) : default);
    }

    private async Task<Settings> RipTwoAsync()
    {
        var s = new Settings { TargetFolder = _dir };
        foreach (var (toc, name) in new[] { (Demo.Toc, "Hits (CD 1)"), (Demo.UnknownToc, "Hits (CD 2)") })
            await new Ripper(new SimulatedDrive(toc), toc, s).RunAsync(Album(name), [1, 2], OnlineData.ToCover(Demo.CoverImage(), "x"));
        return s;
    }

    [Fact]
    public async Task ZweiAlbenWerdenEinDoppelalbum()
    {
        var s = await RipTwoAsync();
        var items = Collection.Scan(_dir).Items.OrderBy(i => i.Album.Title).ToList();
        var edit = new TagEdit { Artist = "Falco", Title = "Hits", NumberDiscs = true };
        var taken = new HashSet<string>();
        var planned = items.SelectMany((i, n) => Retagger.Plan(i.RecordPath, i.Record, edit.Apply(i.Album, None, n + 1, 2), s, true, taken)).Select(m => m.To).Order().ToList();
        for (var n = 0; n < 2; n++) Retagger.Write(items[n].RecordPath, edit.Apply(items[n].Album, None, n + 1, 2), null, s);
        var folder = Path.Combine(_dir, "Falco", "Hits (1986)");
        var after = Collection.Scan(_dir).Items;
        Assert.Equal([folder, folder], after.Select(i => i.Folder));
        Assert.All(after, i => Assert.False(i.Incomplete && i.Record.Tracks.Where(t => t.Number < 3).Any(t => t.Files.Count != 2)));
        Assert.Equal(planned, Directory.GetFiles(folder).Where(f => f.EndsWith("flac") || f.EndsWith("mp3")).Order());
        Assert.Equal(["Falco"], Directory.GetDirectories(_dir).Select(Path.GetFileName));
        using var tags = TagLib.File.Create(planned.First(f => Path.GetFileName(f).StartsWith("201") && f.EndsWith(".flac")));
        Assert.Equal(("Falco", 2u, 2u, 1), (tags.Tag.FirstAlbumArtist, tags.Tag.Disc, tags.Tag.DiscCount, tags.Tag.Pictures.Length));
    }

    [Fact]
    public async Task OhneUmbenennenBleibenNamenUndCoverWirdErsetzt()
    {
        var s = await RipTwoAsync();
        var item = Collection.Scan(_dir).Items.First();
        var before = Directory.GetFiles(item.Folder, "0*").Order().ToList();
        var png = new Cover([0x89, 0x50, 0x4E, 0x47, 1, 2, 3], "image/png", ".png", "x");
        var paths = Retagger.Write(item.RecordPath, new TagEdit { Title = "Anders" }.Apply(item.Album, None), png, s, rename: false);
        Assert.Equal([item.RecordPath], paths);
        Assert.Equal(before, Directory.GetFiles(item.Folder, "0*").Order());
        Assert.EndsWith("cover.png", CoverFiles.Find(item.Folder, s));
        Assert.False(File.Exists(Path.Combine(item.Folder, "folder.jpg")));
        using var tags = TagLib.File.Create(before[0]);
        Assert.Equal(("Anders", 7), (tags.Tag.Album, tags.Tag.Pictures[0].Data.Count));
        Assert.Equal(item.Record.SavedAt, AlbumRecord.Load(item.RecordPath).SavedAt);
    }

    [Fact]
    public async Task FehlendeMusikdateienLöschenDieAngabenNicht()
    {
        var s = await RipTwoAsync();
        var item = Collection.Scan(_dir).Items.First();
        foreach (var f in Directory.GetFiles(item.Folder, "0*")) File.Delete(f);
        Assert.Equal([item.RecordPath], Retagger.Write(item.RecordPath, new TagEdit { Title = "Anders" }.Apply(item.Album, None), null, s));
        Assert.Equal("Anders", AlbumRecord.Load(item.RecordPath).Album.Title);
    }

    [Fact]
    public async Task ZweiTitelTauschenIhreNummern()
    {
        var s = await RipTwoAsync();
        var item = Collection.Scan(_dir).Items.First();
        var now = new TagEdit().Apply(item.Album, None, numbers: new Dictionary<int, int> { [1] = 2, [2] = 1 });
        Assert.Equal(["Nummer von Titel 1", "Nummer von Titel 2"], TagEdit.Changes(item.Album, now).Select(c => c.Field));
        var planned = Retagger.Plan(item.RecordPath, item.Record, now, s);
        var path = Retagger.Write(item.RecordPath, now, null, s)[0];
        var folder = Path.GetDirectoryName(path)!;
        Assert.Equal(["01 - Gast - Zwei.flac", "01 - Gast - Zwei.mp3", "02 - falco - Eins.flac", "02 - falco - Eins.mp3"], Directory.GetFiles(folder, "0*").Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(planned.Select(m => m.To).Order(), Directory.GetFiles(folder, "0*").Order());
        using (var tags = TagLib.File.Create(Path.Combine(folder, "01 - Gast - Zwei.flac"))) Assert.Equal((1u, "Zwei"), (tags.Tag.Track, tags.Tag.Title));
        // Die Zuordnung zur CD bleibt, ein zweites Bearbeiten ändert nichts mehr.
        var after = AlbumRecord.Load(path);
        Assert.Equal(["02 - falco - Eins.flac", "02 - falco - Eins.mp3"], after.Tracks[0].Files.Order(StringComparer.Ordinal));
        Assert.Equal(item.Record.Tracks.Select(t => t.Checksum), after.Tracks.Select(t => t.Checksum));
        Assert.All(Retagger.Plan(path, after, new TagEdit().Apply(after.Album, None), s), m => Assert.Equal(m.From, m.To));
    }

    [Fact]
    public async Task BeimTauschGleicherNamenGehtKeineDateiVerloren()
    {
        var s = new Settings { TargetFolder = _dir, FilePattern = "{nr}", CompilationFilePattern = "{nr}", WriteMp3 = false };
        await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, s).RunAsync(Album(), [1, 2], null);
        var item = Collection.Scan(_dir).Items.Single();
        var length = item.Record.Tracks.Take(2).Select(t => TagLib.File.Create(Path.Combine(item.Folder, t.Files[0])).Properties.Duration).ToList();
        var path = Retagger.Write(item.RecordPath, new TagEdit().Apply(item.Album, None, numbers: new Dictionary<int, int> { [1] = 2, [2] = 1 }), null, s)[0];
        var files = Directory.GetFiles(Path.GetDirectoryName(path)!, "*.*").Where(f => !f.EndsWith("json") && !f.EndsWith("txt")).Select(Path.GetFileName).Order();
        Assert.Equal(["01.flac", "02.flac"], files);
        Assert.Equal([length[1], length[0]], files.Select(f => TagLib.File.Create(Path.Combine(Path.GetDirectoryName(path)!, f!)).Properties.Duration));
    }

    [Fact]
    public async Task DieselbeCdEinZweitesMalBekommtEinenEigenenOrdner()
    {
        var s = new Settings { TargetFolder = _dir };
        foreach (var name in new[] { "Hits A", "Hits B" })
            await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, s).RunAsync(Album(name), [1, 2], null);
        var items = Collection.Scan(_dir).Items.OrderBy(i => i.Album.Title).ToList();
        var edit = new TagEdit { Title = "Hits" };
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var planned = items.SelectMany(i => Retagger.Plan(i.RecordPath, i.Record, edit.Apply(i.Album, None), s, true, taken)).Select(m => m.To).Order().ToList();
        foreach (var i in items) Retagger.Write(i.RecordPath, edit.Apply(i.Album, None), null, s);
        var after = Collection.Scan(_dir).Items;
        Assert.Equal(["Hits (1986)", "Hits (1986) (2)"], after.Select(i => Path.GetFileName(i.Folder)).Order());
        Assert.Equal(planned, after.SelectMany(i => Directory.GetFiles(i.Folder, "0*")).Order());
        // Noch einmal gespeichert, bleibt alles, wo es ist.
        Assert.All(after, i => Assert.All(Retagger.Plan(i.RecordPath, i.Record, i.Album, s), m => Assert.Equal(m.From, m.To)));
    }
}
