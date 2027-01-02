using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

public enum SpellingKind { Artist, Album, Track }

/// <summary>Eine festgelegte Schreibweise. Sie hat Vorrang vor jeder Quelle und gilt auch für neue Alben.</summary>
public sealed class SpellingRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public SpellingKind Kind { get; set; }
    /// <summary>Alben und Titel gelten nur bei diesem Künstler, sonst leer.</summary>
    public string Artist { get; set; } = "";
    public string ArtistKey { get; set; } = "";
    /// <summary>Alles, was unter einen dieser Schlüssel fällt, ist gemeint. „O, Yeah!“ und „Oh Yeah!“ haben verschiedene.</summary>
    public List<string> Keys { get; set; } = [];
    /// <summary>So wird es geschrieben. Null heißt: Die Schreibweisen bleiben absichtlich verschieden.</summary>
    public string? Name { get; set; }
    /// <summary>Welche Schreibweisen zur Wahl standen. Kommt eine neue dazu, wird wieder gefragt.</summary>
    public List<string> Variants { get; set; } = [];
    public DateTime Since { get; set; } = DateTime.Now;
}

public enum SpellingField { Artist, Title, TrackTitle, TrackArtist, Composer }

/// <param name="Number">Stelle des Titels auf der CD, bei Künstler und Album 0.</param>
/// <param name="Rule">Wegen dieser Festlegung.</param>
public sealed record SpellingChange(SpellingField Field, int Number, string Old, string New, string Rule);

/// <summary>Was an einem Album geändert wurde, damit es sich zurücknehmen lässt.</summary>
public sealed class SpellingEntry
{
    public string Record { get; set; } = "";
    public DateTime When { get; set; }
    public List<SpellingChange> Changes { get; set; } = [];
}

/// <summary>Merkt sich festgelegte Schreibweisen und was danach geändert wurde. Darf aus mehreren Fäden benutzt werden.</summary>
public sealed class SpellingBook
{
    private const int MaxHistory = 5000;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() } };

    private sealed class Content
    {
        public List<SpellingRule> Rules { get; set; } = [];
        public List<SpellingEntry> History { get; set; } = [];
        /// <summary>Noch nicht zurückgenommen, etwa weil das Laufwerk weg war.</summary>
        public List<SpellingEntry> Restore { get; set; } = [];
    }

    private readonly Lock _lock = new();
    private readonly string _path;
    private readonly Content _content = new();
    private readonly Exception? _closed;

    /// <summary>Eine unlesbare Datei wird beiseitegelegt statt überschrieben. Ist sie nur gesperrt, wird bis zum nächsten Start nichts gespeichert.</summary>
    public SpellingBook(string path)
    {
        _path = path;
        try { if (File.Exists(path)) _content = JsonSerializer.Deserialize<Content>(File.ReadAllText(path), Json) ?? new(); }
        catch (JsonException) { try { File.Move(path, path + ".defekt", true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _closed = e; } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _closed = e; }
        (_content.Rules, _content.History, _content.Restore) = ([.. (_content.Rules ?? []).Where(r => r is { Keys.Count: > 0 })], _content.History ?? [], _content.Restore ?? []);
    }

    public List<SpellingRule> Rules { get { lock (_lock) return [.. _content.Rules]; } }
    /// <summary>Muss an diesem Album noch etwas zurückgenommen werden?</summary>
    public bool Restoring(string record) { lock (_lock) return _content.Restore.Any(e => Same(e.Record, record)); }

    // ---- Schlüssel ----

    /// <summary>Gleich für „Don't Stop“ und „DONT STOP“ und für „&amp;“ und „and“. „Live“, „Remastered“ oder „Teil 2“ machen einen Unterschied.</summary>
    public static string TitleKey(string title)
    {
        // Zeichen mit eigener Bedeutung: „C#“ ist nicht „C“, und „A+“ nicht „A“.
        var words = Areas.Words(title.Replace("&", " and ").Replace("#", " sharp ").Replace("♯", " sharp ").Replace("♭", " flat ").Replace("+", " plus ")).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return title.Trim().ToUpperInvariant();
        var key = new System.Text.StringBuilder();
        for (var n = 0; n < words.Length; n++)
        {
            var word = n > 0 && n < words.Length - 1 && words[n] is ("and" or "und" or "et" or "n") ? "&" : words[n];
            // „1, 2“ ist nicht „12“.
            if (key.Length > 0 && char.IsDigit(key[^1]) && char.IsDigit(word[0])) key.Append('.');
            key.Append(word);
        }
        return key.ToString();
    }

    private static string KeyOf(SpellingKind kind, string name) => kind == SpellingKind.Artist ? Spellings.Key(name) : TitleKey(name);

    // ---- Festlegen ----

    /// <summary>Legt eine Schreibweise fest oder, ohne Namen, dass alles so bleibt. Eine ältere Festlegung für dasselbe geht darin auf.</summary>
    public SpellingRule Set(SpellingProposal p, string? name)
    {
        lock (_lock)
        {
            var old = _content.Rules.Where(r => r.Kind == p.Kind && r.ArtistKey == p.ArtistKey && r.Keys.Intersect(p.Keys).Any()).ToList();
            var rule = old.FirstOrDefault() ?? new SpellingRule { Kind = p.Kind, Artist = p.Artist, ArtistKey = p.ArtistKey };
            foreach (var other in old.Skip(1))
            {
                _content.Rules.Remove(other);
                rule.Keys.AddRange(other.Keys);
                Reassign(other.Id, rule.Id);
            }
            rule.Keys.AddRange(p.Keys);
            rule.Variants = [.. rule.Variants.Union(p.Names.Select(n => n.Name))];
            if (old.Count == 0) _content.Rules.Add(rule);
            Rename(rule, name);
            return rule;
        }
    }

    /// <summary>Ändert eine Festlegung.</summary>
    public void Change(SpellingRule rule, string name) { lock (_lock) if (_content.Rules.Contains(rule)) Rename(rule, name); }

    private void Rename(SpellingRule rule, string? name)
    {
        name = name?.Trim() is { Length: > 0 } text ? text : null;
        (rule.Name, rule.Since) = (name, DateTime.Now);
        if (name != null) rule.Keys.Add(KeyOf(rule.Kind, name));
        rule.Keys = [.. rule.Keys.Distinct()];
        // Heißt der Künstler ganz anders, gelten seine Alben und Titel weiter.
        if (name != null && rule.Kind == SpellingKind.Artist)
            foreach (var r in _content.Rules.Where(r => r.Kind != SpellingKind.Artist && rule.Keys.Contains(r.ArtistKey))) (r.Artist, r.ArtistKey) = (name, Spellings.Key(name));
        Save();
    }

    private void Reassign(string from, string to)
    {
        foreach (var e in _content.History) e.Changes = [.. e.Changes.Select(c => c.Rule == from ? c with { Rule = to } : c)];
    }

    /// <summary>Vergisst eine Festlegung.</summary>
    /// <param name="restore">Auch die Änderungen zurücknehmen, die sie bewirkt hat.</param>
    public void Remove(SpellingRule rule, bool restore)
    {
        lock (_lock)
        {
            _content.Rules.Remove(rule);
            if (restore)
                _content.Restore.AddRange(_content.History.Select(e => new SpellingEntry { Record = e.Record, When = e.When, Changes = [.. e.Changes.Where(c => c.Rule == rule.Id)] }).Where(e => e.Changes.Count > 0));
            foreach (var e in _content.History) e.Changes.RemoveAll(c => c.Rule == rule.Id);
            _content.History.RemoveAll(e => e.Changes.Count == 0);
            Save();
        }
    }

    /// <summary>In wie vielen Alben sich deswegen etwas geändert hat.</summary>
    public int Changed(SpellingRule rule) { lock (_lock) return _content.History.Where(e => e.Changes.Any(c => c.Rule == rule.Id)).Select(e => e.Record).Distinct(StringComparer.OrdinalIgnoreCase).Count(); }

    /// <summary>Ist für diese Auswahl schon alles entschieden?</summary>
    public bool Settled(SpellingProposal p)
    {
        lock (_lock)
        {
            var rules = _content.Rules.Where(r => r.Kind == p.Kind && r.ArtistKey == p.ArtistKey).ToList();
            var all = p.Keys.Select(k => rules.FirstOrDefault(r => r.Keys.Contains(k))).Distinct().ToList();
            return all is [{ } one] && (one.Name != null || p.Names.All(n => one.Variants.Contains(n.Name)));
        }
    }

    /// <summary>Die Festlegung zu diesem Künstler, auch wenn sie nur sagt, dass alles so bleibt.</summary>
    public SpellingRule? OfArtist(string name)
    {
        var key = Spellings.Key(name);
        lock (_lock) return _content.Rules.FirstOrDefault(r => r.Kind == SpellingKind.Artist && r.Keys.Contains(key));
    }

    // ---- Anwenden ----

    /// <summary>Ein Album, das gerade dazukommt oder von Hand gespeichert wird. Was festgelegt ist, geht vor.</summary>
    public AlbumInfo Fix(AlbumInfo album, Settings settings) => Apply(album).Album is var known && OfArtist(known.Artist)?.Name != null ? known : Sampler.Unify(known, settings);

    /// <summary>In den Einstellungen steht jetzt ein anderer Name für Alben mit verschiedenen Künstlern. Was nach dem alten festgelegt war, gilt nicht mehr.</summary>
    public void VariousRenamed(string before)
    {
        lock (_lock) foreach (var r in _content.Rules.Where(r => r.Kind == SpellingKind.Artist && r.Name == before && r.Variants.Any(Sampler.Is)).ToList()) Remove(r, false);
    }

    /// <summary>Das Album, wie es nach den Festlegungen heißt, und was sich dafür ändert. Ohne Änderung kommt dasselbe Album zurück.</summary>
    public (AlbumInfo Album, List<SpellingChange> Changes) Apply(AlbumInfo album)
    {
        var changes = new List<SpellingChange>();
        lock (_lock)
        {
            if (album.IsUnknown || _content.Rules.All(r => r.Name == null)) return (album, changes);
            string Fix(SpellingKind kind, string artist, string name, SpellingField field, int number)
            {
                if (name.Trim() == "") return name;
                var (by, key) = (kind == SpellingKind.Artist ? "" : Spellings.Key(artist), KeyOf(kind, name));
                if (_content.Rules.FirstOrDefault(r => r.Kind == kind && r.Name != null && r.ArtistKey == by && r.Keys.Contains(key)) is not { Name: { } right } rule || right == name) return name;
                changes.Add(new(field, number, name, right, rule.Id));
                return right;
            }
            var artist = Fix(SpellingKind.Artist, "", album.Artist, SpellingField.Artist, 0);
            var title = Importer.IsLoose(album.Title) ? album.Title : Fix(SpellingKind.Album, artist, album.Title, SpellingField.Title, 0);
            var tracks = album.Tracks.ToDictionary(t => t.Number, t =>
            {
                var by = Fix(SpellingKind.Artist, "", t.Artist, SpellingField.TrackArtist, t.Number);
                return (Fix(SpellingKind.Track, by.Trim() != "" ? by : artist, t.Title, SpellingField.TrackTitle, t.Number), by);
            });
            var composer = Fix(SpellingKind.Artist, "", album.Composer ?? "", SpellingField.Composer, 0);
            return changes.Count == 0 ? (album, changes) : (new TagEdit { Artist = artist, Title = title, Composer = composer != "" ? composer : null }.Apply(album, tracks), changes);
        }
    }

    /// <summary>Was an diesem Album noch zurückzunehmen ist. Von Hand Geändertes bleibt, wie es ist.</summary>
    public AlbumInfo? Restored(string record, AlbumInfo album)
    {
        List<SpellingChange> back;
        lock (_lock) back = [.. _content.Restore.Where(e => Same(e.Record, record)).OrderBy(e => e.When).SelectMany(e => e.Changes).Reverse()];
        if (back.Count == 0) return null;
        var (artist, title, composer, tracks) = (album.Artist, album.Title, album.Composer, album.Tracks.ToDictionary(t => t.Number, t => (t.Title, t.Artist)));
        foreach (var c in back)
            switch (c.Field)
            {
                case SpellingField.Artist when artist == c.New: artist = c.Old; break;
                case SpellingField.Title when title == c.New: title = c.Old; break;
                case SpellingField.Composer when composer == c.New: composer = c.Old; break;
                case SpellingField.TrackTitle when tracks.TryGetValue(c.Number, out var t) && t.Title == c.New: tracks[c.Number] = (c.Old, t.Artist); break;
                case SpellingField.TrackArtist when tracks.TryGetValue(c.Number, out var t) && t.Artist == c.New: tracks[c.Number] = (t.Title, c.Old); break;
            }
        var now = new TagEdit { Artist = artist, Title = title, Composer = composer }.Apply(album, tracks);
        // Genau die alten Künstler der Titel, auch wo sie sonst dem Album folgen würden.
        foreach (var t in now.Tracks) t.Artist = tracks[t.Number].Artist;
        return TagEdit.Changes(album, now).Count > 0 ? now : null;
    }

    public void RestoreDone(string record) { lock (_lock) if (_content.Restore.RemoveAll(e => Same(e.Record, record)) > 0) Save(); }

    public void Log(string record, List<SpellingChange> changes)
    {
        lock (_lock)
        {
            _content.History.Add(new() { Record = record, When = DateTime.Now, Changes = changes });
            if (_content.History.Count > MaxHistory) _content.History.RemoveRange(0, _content.History.Count - MaxHistory);
            Save();
        }
    }

    /// <summary>Das Album ist umgezogen.</summary>
    public void Moved(string from, string to)
    {
        lock (_lock)
        {
            var hits = _content.History.Concat(_content.Restore).Where(e => Same(e.Record, from)).ToList();
            foreach (var e in hits) e.Record = to;
            if (hits.Count > 0) Save();
        }
    }

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);

    private void Save()
    {
        if (_closed != null) throw new IOException(_closed.Message, _closed);
        var text = JsonSerializer.Serialize(_content, Json);
        Patience.Run(_path, () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            SafeFile.Write(_path, text);
        });
    }
}

/// <summary>Eine der Schreibweisen und die Alben, in denen sie steht.</summary>
public sealed record SpellingName(string Name, int Albums, int Tracks, IReadOnlyList<CollectionItem> Items);

/// <summary>Verschiedene Schreibweisen, hinter denen vermutlich dasselbe steckt. Die häufigste steht vorn.</summary>
/// <param name="Artist">Bei Alben und Titeln ihr Künstler, sonst leer.</param>
public sealed record SpellingProposal(SpellingKind Kind, string Artist, string ArtistKey, IReadOnlyList<string> Keys, IReadOnlyList<SpellingName> Names)
{
    /// <summary>So soll es laut den Einstellungen heißen.</summary>
    public string? Wanted { get; init; }

    public string Id => $"{Kind}\n{ArtistKey}\n{string.Join('\n', Keys)}";
    public IEnumerable<CollectionItem> Items => Names.SelectMany(n => n.Items).Distinct();

    /// <summary>Sucht in der ganzen Sammlung. Liest keine Dateien.</summary>
    /// <param name="various">So sollen Alben mit verschiedenen Künstlern heißen.</param>
    public static List<SpellingProposal> Find(IReadOnlyList<CollectionItem> items, string? various = null)
    {
        var artists = new List<(string Name, bool Album, CollectionItem Item)>();
        var titles = new List<(string Artist, string Name, CollectionItem Item)>();
        foreach (var i in items.Where(i => !i.Album.IsUnknown))
        {
            var artist = i.Album.Artist.Trim();
            if (artist != "") artists.Add((artist, true, i));
            if (i.Album.Composer?.Trim() is { Length: > 0 } composer && composer != artist) artists.Add((composer, false, i));
            foreach (var t in i.Album.Tracks)
            {
                var by = t.Artist.Trim();
                if (by != "" && by != artist) artists.Add((by, false, i));
                // Kapitel eines Hörbuchs heißen überall gleich.
                if (t.Title.Trim() is { Length: > 0 } title && !i.Album.IsAudiobook) titles.Add((by != "" ? by : artist, title, i));
            }
        }
        var found = new List<SpellingProposal>();
        var people = artists.GroupBy(a => Spellings.Key(a.Name)).ToDictionary(g => g.Key, g => g.ToList());
        if (various != null)
        {
            // Nur wer als Künstler eines Albums so heißt. Der gewünschte Name selbst gehört dazu, wenn es ihn schon gibt.
            var keys = people.Where(p => p.Value.Any(a => a.Album && Sampler.Is(a.Name))).Select(p => p.Key).ToList();
            if (keys.Count > 0 && people.ContainsKey(Spellings.Key(various))) keys = [.. keys.Append(Spellings.Key(various)).Distinct()];
            if (Collect(keys.SelectMany(k => people[k])) is { Count: > 0 } names && names.Any(n => n.Name != various)) found.Add(new(SpellingKind.Artist, "", "", keys, names) { Wanted = various });
            foreach (var key in keys) people.Remove(key);
        }
        foreach (var keys in Spellings.Cluster(people.Select(p => (p.Key, p.Value[0].Name))))
            if (Collect(keys.SelectMany(k => people[k])) is { Count: > 1 } names) found.Add(new(SpellingKind.Artist, "", "", keys, names));

        var albums = items.Where(i => !i.Album.IsUnknown && i.Album.Title.Trim() != "" && !Importer.IsLoose(i.Album.Title)).ToList();
        foreach (var by in albums.GroupBy(i => Spellings.Key(i.Album.Artist)))
        {
            // „O, Yeah!“ und „Oh Yeah!“ gehören zusammen, wenn es verschiedene CDs desselben Albums sind.
            var done = new HashSet<string>();
            var groups = by.GroupBy(i => SpellingBook.TitleKey(i.Album.Title)).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var (key, all) in groups)
            {
                if (!done.Add(key)) continue;
                var keys = new List<string> { key };
                foreach (var other in all.SelectMany(i => i.OtherTitles).Select(i => SpellingBook.TitleKey(i.Album.Title)).Distinct())
                    if (groups.ContainsKey(other) && done.Add(other)) keys.Add(other);
                if (Collect(keys.SelectMany(k => groups[k]).Select(i => (i.Album.Title.Trim(), true, i))) is { Count: > 1 } names)
                    found.Add(new(SpellingKind.Album, by.First().Album.Artist.Trim(), by.Key, keys, names));
            }
        }
        foreach (var g in titles.GroupBy(t => (Artist: Spellings.Key(t.Artist), Title: SpellingBook.TitleKey(t.Name))))
            // Gerade und geschwungene Anführungszeichen sieht man in einer Titelliste kaum, dafür lohnt keine Frage.
            if (g.Select(t => Plain(t.Name)).Distinct().Count() > 1 && Collect(g.Select(t => (t.Name, false, t.Item))) is { Count: > 1 } names)
                found.Add(new(SpellingKind.Track, g.First().Artist, g.Key.Artist, [g.Key.Title], names));
        return [.. found.OrderBy(p => p.Kind).ThenBy(p => p.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.Names[0].Name, StringComparer.CurrentCultureIgnoreCase)];
    }

    internal static string Plain(string text) => string.Concat(text.Select(c => c switch { '’' or '‘' or '´' or '`' => '\'', '“' or '”' or '„' or '«' or '»' => '"', '‐' or '‑' or '–' or '—' => '-', '\u00a0' => ' ', _ => c })).Replace("...", "…");

    private static List<SpellingName> Collect(IEnumerable<(string Name, bool Album, CollectionItem Item)> uses) =>
        [.. uses.GroupBy(u => u.Name).Select(g => new SpellingName(g.Key, g.Count(u => u.Album), g.Count(u => !u.Album), [.. g.Select(u => u.Item).Distinct()]))
            .OrderByDescending(n => n.Albums).ThenByDescending(n => n.Tracks).ThenBy(n => n.Name, StringComparer.Ordinal)];
}
