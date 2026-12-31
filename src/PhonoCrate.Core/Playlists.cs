using System.Text;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <param name="Path">Pfad unterhalb der Sammlung, mit Schrägstrichen.</param>
public sealed record PlaylistEntry(string Path, string Artist, string Title, int Seconds)
{
    public string Name => Artist != "" ? $"{Artist} - {Title}" : Title;
}

/// <summary>Womit sich eine Liste von selbst füllt. Leere Felder gelten nicht.</summary>
public sealed record PlaylistRule(string Text = "", string Genre = "", int? YearFrom = null, int? YearTo = null);

public sealed class Playlist
{
    public required string Name { get; set; }
    /// <summary>Null heißt: von Hand zusammengestellt.</summary>
    public PlaylistRule? Rule { get; set; }
    public List<PlaylistEntry> Entries { get; set; } = [];
    /// <summary>Leer, solange die Liste noch nicht gespeichert ist.</summary>
    public string File { get; internal set; } = "";
}

/// <summary>
/// Wiedergabelisten als M3U8 im Ordner „Playlists“ der Sammlung. Die Pfade sind relativ, deshalb funktionieren sie auch in einer Kopie der Sammlung.
/// Regeln stehen als Kommentar in derselben Datei. Andere Programme übergehen ihn.
/// </summary>
public sealed class Playlists(string root)
{
    public const string FolderName = "Playlists", Extension = ".m3u8";
    private const string RuleMark = "#PHONOCRATE-REGEL:", NameMark = "#PLAYLIST:", InfoMark = "#EXTINF:";
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public string Folder => Path.Combine(root, FolderName);

    public List<Playlist> Load()
    {
        if (!Directory.Exists(Folder)) return [];
        return Directory.GetFiles(Folder, "*" + Extension).Select(Read).OfType<Playlist>().OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private Playlist? Read(string file)
    {
        try
        {
            var list = new Playlist { Name = Path.GetFileNameWithoutExtension(file), File = file };
            var info = (Seconds: 0, Artist: "", Title: "");
            foreach (var line in System.IO.File.ReadAllLines(file).Select(l => l.Trim()))
            {
                if (line.StartsWith(NameMark) && line[NameMark.Length..].Trim() is { Length: > 0 } name) list.Name = name;
                else if (line.StartsWith(RuleMark))
                    try { list.Rule = JsonSerializer.Deserialize<PlaylistRule>(line[RuleMark.Length..]); } catch (JsonException) { }
                else if (line.StartsWith(InfoMark))
                {
                    var parts = line[InfoMark.Length..].Split(',', 2);
                    var names = (parts.Length > 1 ? parts[1] : "").Split(" - ", 2);
                    info = (int.TryParse(parts[0].Split(' ')[0], out var s) ? s : 0, names.Length > 1 ? names[0].Trim() : "", names[^1].Trim());
                }
                else if (line != "" && line[0] != '#')
                {
                    // Was außerhalb der Sammlung liegt, bleibt so stehen, wie es ist.
                    var full = Path.GetFullPath(Path.Combine(Folder, line.Replace('\\', '/').Replace('/', Path.DirectorySeparatorChar)));
                    list.Entries.Add(new(Path.GetRelativePath(root, full).Replace(Path.DirectorySeparatorChar, '/'), info.Artist, info.Title != "" ? info.Title : Path.GetFileNameWithoutExtension(full), info.Seconds));
                    info = (0, "", "");
                }
            }
            return list;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    private static string Render(Playlist p)
    {
        static string Line(string text) => text.ReplaceLineEndings(" ");
        var sb = new StringBuilder("#EXTM3U\n").Append(NameMark).Append(Line(p.Name)).Append('\n');
        if (p.Rule != null) sb.Append(RuleMark).Append(JsonSerializer.Serialize(p.Rule, Json)).Append('\n');
        foreach (var e in p.Entries) sb.Append(InfoMark).Append(e.Seconds).Append(',').Append(Line(e.Name)).Append('\n').Append(Path.IsPathRooted(e.Path) ? e.Path : "../" + e.Path).Append('\n');
        return sb.ToString();
    }

    /// <summary>Schreibt nur, wenn sich etwas geändert hat. Ein neuer Name benennt auch die Datei um.</summary>
    public void Save(Playlist p)
    {
        Directory.CreateDirectory(Folder);
        var stem = NameTemplate.Clean(p.Name, new Settings());
        if (stem.Trim() == "") stem = "Playlist";
        var file = Path.Combine(Folder, stem + Extension);
        for (var n = 2; !file.Equals(p.File, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(file); n++) file = Path.Combine(Folder, $"{stem} ({n}){Extension}");
        var text = Render(p);
        if (file == p.File && System.IO.File.Exists(file) && System.IO.File.ReadAllText(file) == text) return;
        var temp = file + ".neu";
        System.IO.File.WriteAllText(temp, text);
        System.IO.File.Move(temp, file, true);
        if (p.File != "" && !file.Equals(p.File, StringComparison.OrdinalIgnoreCase)) System.IO.File.Delete(p.File);
        p.File = file;
    }

    public void Delete(Playlist p)
    {
        if (p.File != "") System.IO.File.Delete(p.File);
        if (Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
    }

    /// <summary>Der Eintrag für einen Titel. Null, wenn seine Datei fehlt.</summary>
    public PlaylistEntry? Entry(CollectionItem item, int number)
    {
        if (item.Record.Tracks.FirstOrDefault(t => t.Number == number) is not { IsAudio: true } track) return null;
        var files = track.Files.Where(f => item.Formats.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if ((files.FirstOrDefault(f => f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)) ?? files.FirstOrDefault()) is not { } file) return null;
        var info = item.Album.Tracks.FirstOrDefault(t => t.Number == number);
        var toc = item.Record.Toc;
        var seconds = toc.AudioTracks.FirstOrDefault(t => t.Number == number) is { } there ? (int)Math.Round(toc.LengthOf(there).TotalSeconds) : 0;
        return new(Path.GetRelativePath(root, Path.Combine(item.Folder, file)).Replace(Path.DirectorySeparatorChar, '/'),
            info?.Artist is { Length: > 0 } own ? own : item.Album.Artist, info?.Title is { Length: > 0 } title ? title : Path.GetFileNameWithoutExtension(file), seconds);
    }

    /// <summary>Alle Titel, auf die die Regel passt, nach Künstler, Jahr und Album geordnet.</summary>
    public List<PlaylistEntry> Fill(PlaylistRule rule, Collection collection)
    {
        var genre = CollectionDatabase.Fold(rule.Genre.Trim());
        var items = collection.Items.ToDictionary(i => i.RecordPath, StringComparer.OrdinalIgnoreCase);
        return collection.FindTracks(new(rule.Text, rule.YearFrom, rule.YearTo), int.MaxValue)
            .Where(h => items.TryGetValue(h.RecordPath, out var i) && // Kapitel eines Hörbuchs haben zwischen Liedern nichts zu suchen, außer sie sind ausdrücklich gefragt.
                (genre == "" ? !i.Album.IsAudiobook : CollectionDatabase.Fold(i.Album.Genre).Contains(genre)))
            .Select(h => (Item: items[h.RecordPath], h.Number))
            .OrderBy(h => h.Item.Album.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(h => h.Item.Album.Year).ThenBy(h => h.Item.Album.Title, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(h => h.Item.Album.DiscNumber).ThenBy(h => h.Number)
            .Select(h => Entry(h.Item, h.Number)).OfType<PlaylistEntry>().DistinctBy(e => e.Path).ToList();
    }

    /// <summary>
    /// Füllt die Listen mit Regeln neu und zieht Einträge nach, deren Dateien umbenannt oder ersetzt wurden.
    /// Was sich nicht finden lässt, bleibt stehen: Das Laufwerk könnte nur gerade fehlen.
    /// </summary>
    public List<Playlist> Refresh(Collection collection)
    {
        var lists = Load();
        if (lists.Count == 0 || collection.Offline || collection.Items.Count == 0) return lists;
        var all = collection.Items.SelectMany(i => i.Record.Tracks.Select(t => Entry(i, t.Number))).OfType<PlaylistEntry>().ToList();
        static string Stem(string path) => Path.ChangeExtension(path, null);
        static string Song(PlaylistEntry e) => $"{ImportAlbum.Key(e.Artist)}|{ImportAlbum.Key(e.Title)}";
        var byPath = all.DistinctBy(e => e.Path, StringComparer.OrdinalIgnoreCase).ToDictionary(e => e.Path, StringComparer.OrdinalIgnoreCase);
        var byStem = all.DistinctBy(e => Stem(e.Path), StringComparer.OrdinalIgnoreCase).ToDictionary(e => Stem(e.Path), StringComparer.OrdinalIgnoreCase);
        var bySong = all.ToLookup(Song);
        foreach (var p in lists)
        {
            p.Entries = p.Rule != null ? Fill(p.Rule, collection)
                : [.. p.Entries.Select(e => byPath.GetValueOrDefault(e.Path) ?? byStem.GetValueOrDefault(Stem(e.Path)) ?? bySong[Song(e)].FirstOrDefault(s => Math.Abs(s.Seconds - e.Seconds) <= 3) ?? e)];
            Save(p);
        }
        return lists;
    }

    /// <summary>Zieht Einträge nach, deren Dateien gerade umbenannt wurden.</summary>
    /// <param name="files">Volle Pfade, alt zu neu.</param>
    public bool Renamed(IReadOnlyDictionary<string, string> files)
    {
        string Short(string path) => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        var moved = files.ToDictionary(f => Short(f.Key), f => Short(f.Value), StringComparer.OrdinalIgnoreCase);
        var any = false;
        foreach (var p in Load().Where(p => p.Entries.Any(e => moved.ContainsKey(e.Path))))
        {
            p.Entries = [.. p.Entries.Select(e => moved.TryGetValue(e.Path, out var now) ? e with { Path = now } : e)];
            Save(p);
            any = true;
        }
        return any;
    }

    /// <summary>Ob es die Datei zu diesem Eintrag in der Sammlung gibt.</summary>
    public static HashSet<string> Known(Collection collection) =>
        collection.Items.SelectMany(i => i.Record.Tracks.SelectMany(t => t.Files.Where(f => i.Formats.Contains(Path.GetExtension(f).ToLowerInvariant())).Select(f => Path.Combine(i.Folder, f))))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
