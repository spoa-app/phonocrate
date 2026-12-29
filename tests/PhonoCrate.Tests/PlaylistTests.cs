using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class PlaylistTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-listen").FullName;
    private string Root => Path.Combine(_dir, "Musik");
    private Collection Scan() => Collection.Scan(Root);

    private string Album(string artist, string title, string year, string genre, string extension, params string[] titles)
    {
        var folder = Directory.CreateDirectory(Path.Combine(Root, artist, title)).FullName;
        var toc = Demo.MakeToc(titles.Select((_, i) => 100 + i * 9 + title.Length).ToArray());
        var results = titles.Select((t, i) => new TrackResult(i + 1, TrackState.Done, [Path.Combine(folder, $"{i + 1:00} {t}{extension}")], "")).ToList();
        foreach (var r in results) File.WriteAllText(r.Files[0], "");
        AlbumRecord.Create(folder, toc, new AlbumInfo
        {
            Artist = artist, Title = title, Year = year, Genre = genre, Tracks = titles.Select((t, i) => new TrackInfo { Number = i + 1, Title = t }).ToList(),
        }, results).Save(Path.Combine(folder, "cd-info.json"));
        return folder;
    }

    [Fact]
    public void RegelFülltDieListeUndHältSieAktuell()
    {
        Album("Falco", "Falco 3", "1985", "Pop Rock", ".flac", "Rock Me Amadeus", "Vienna Calling");
        Album("Björk", "Debut", "1993", "Pop", ".flac", "Human Behaviour");
        Album("Anders", "Rockiges", "1986", "Pop", ".mp3", "Rock");
        var store = new Playlists(Root);
        store.Save(new() { Name = "Rock: 80er", Rule = new("", "rock", 1980, 1989) });
        var list = Assert.Single(store.Refresh(Scan()));
        // „Rock“ im Titel genügt nicht, gefragt ist das Genre.
        Assert.Equal(["Falco/Falco 3/01 Rock Me Amadeus.flac", "Falco/Falco 3/02 Vienna Calling.flac"], list.Entries.Select(e => e.Path));
        var lines = File.ReadAllLines(list.File);
        Assert.Equal("#EXTM3U", lines[0]);
        Assert.Contains("../Falco/Falco 3/01 Rock Me Amadeus.flac", lines);
        Assert.Contains("#EXTINF:107,Falco - Rock Me Amadeus", lines);
        Assert.True(File.Exists(Path.GetFullPath(Path.Combine(store.Folder, "../Falco/Falco 3/01 Rock Me Amadeus.flac"))));

        Album("Queen", "Works", "1984", "Rock", ".flac", "Radio Ga Ga");
        Assert.Equal(3, Assert.Single(store.Refresh(Scan())).Entries.Count);
        var loaded = Assert.Single(store.Load());
        Assert.Equal(("Rock: 80er", new PlaylistRule("", "rock", 1980, 1989), 3), (loaded.Name, loaded.Rule, loaded.Entries.Count));
    }

    [Fact]
    public void EintragFolgtDerDateiUndNichtsGehtVerloren()
    {
        var folder = Album("Falco", "Falco 3", "1985", "Pop", ".mp3", "Rock Me Amadeus", "Vienna Calling", "Jeanny");
        var store = new Playlists(Root);
        var item = Assert.Single(Scan().Items);
        store.Save(new() { Name = "Meine", Entries = [store.Entry(item, 3)!, store.Entry(item, 1)!, store.Entry(item, 2)!, new("Weg/Lied.mp3", "Weg", "Lied", 60)] });
        // Titel 1 wird durch FLAC ersetzt, das ganze Album zieht um, Titel 2 bekommt einen anderen Namen.
        var record = AlbumRecord.Load(item.RecordPath);
        File.Move(Path.Combine(folder, "01 Rock Me Amadeus.mp3"), Path.Combine(folder, "01 Rock Me Amadeus.flac"));
        File.Move(Path.Combine(folder, "02 Vienna Calling.mp3"), Path.Combine(folder, "102.mp3"));
        record.Tracks[0].Files = ["01 Rock Me Amadeus.flac"];
        record.Tracks[1].Files = ["102.mp3"];
        record.Save(item.RecordPath);
        Directory.Move(folder, Path.Combine(Root, "Falco", "Dritte"));
        string[] expected = ["Falco/Dritte/03 Jeanny.mp3", "Falco/Dritte/01 Rock Me Amadeus.flac", "Falco/Dritte/102.mp3", "Weg/Lied.mp3"];
        Assert.Equal(expected, Assert.Single(store.Refresh(Scan())).Entries.Select(e => e.Path));
        Assert.Equal(expected, Assert.Single(store.Load()).Entries.Select(e => e.Path));
        // Ist die Sammlung nicht erreichbar, bleibt alles, wie es ist.
        Assert.Equal(expected, Assert.Single(store.Refresh(Collection.Scan(Path.Combine(_dir, "leer")))).Entries.Select(e => e.Path));
    }

    [Fact]
    public void UmbenennenUndLöschen()
    {
        var store = new Playlists(Root);
        var (a, b) = (new Playlist { Name = "Eins" }, new Playlist { Name = "eins?" });
        store.Save(a);
        store.Save(b);
        Assert.Equal(2, store.Load().Count);
        a.Name = "Zwei";
        store.Save(a);
        Assert.Equal(["eins?", "Zwei"], store.Load().Select(p => p.Name));
        Assert.Equal(2, Directory.GetFiles(store.Folder).Length);
        store.Delete(a);
        store.Delete(b);
        Assert.False(Directory.Exists(store.Folder));
    }

    [Fact]
    public void PlayerBekommtDieListenAlsM3u()
    {
        Album("Falco", "Falco 3", "1985", "Pop", ".flac", "Jeanny");
        var store = new Playlists(Root);
        store.Save(new() { Name = "Alle", Rule = new() });
        store.Refresh(Scan());
        File.WriteAllText(Path.Combine(Root, "Falco", "Falco 3", "Album.m3u8"), "");
        var target = Path.Combine(_dir, "Vault");
        for (var i = 0; i < 2; i++) { var b = new Backup(Root, target, true); b.Run(b.Scan()); }
        Assert.Empty(new Backup(Root, target, true).Scan().Steps);
        Assert.Empty(Directory.GetFiles(target, "*.m3u8", SearchOption.AllDirectories));
        var line = File.ReadAllLines(Path.Combine(target, "Playlists", "Alle.m3u")).Last();
        Assert.True(File.Exists(Path.GetFullPath(Path.Combine(target, "Playlists", line))));
    }

    [Fact]
    public void ListeZumVerschickenEnthältKeineOrdner()
    {
        Album("Falco", "Falco 3", "1985", "Pop", ".flac", "Rock Me Amadeus", "Jeanny");
        var file = Path.Combine(_dir, "liste.csv");
        string[] Save(ListOptions o) { ListExport.SaveCsv(file, Scan().Items, o); return File.ReadAllLines(file); }
        var albums = Save(new(false, true, false));
        Assert.Equal(["Künstler;Album;Jahr;Genre;CD;CDs;Zahl der Titel;Länge;Formate;Qualität", "Falco;Falco 3;1985;Pop;1;1;2;3:43;FLAC;"], albums);
        var tracks = Save(new(true, false, true));
        Assert.Equal(3, tracks.Length);
        Assert.Contains(Root, tracks[1]);
        Assert.DoesNotContain(Root, string.Join('\n', Save(new(true, true, false))));
    }
}
