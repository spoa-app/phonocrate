namespace PhonoCrate.Core;

public enum DuplicateAction { Keep, Move, Delete }

/// <summary>Eine von mehreren Fassungen desselben Albums oder Liedes.</summary>
public sealed class DuplicateCopy
{
    public required CollectionItem Item { get; init; }
    /// <summary>Null heißt: das ganze Album.</summary>
    public int? Track { get; init; }
    /// <summary>Die vorhandenen Musikdateien mit vollem Pfad.</summary>
    public required IReadOnlyList<string> Files { get; init; }
    public long Size { get; init; }
    public Quality? Quality => Track is { } n ? Item.Qualities?.GetValueOrDefault(n) : Item.Quality;
    /// <summary>Auf Netzlaufwerken hat Windows keinen Papierkorb. Darauf weist die Rückfrage vor dem Löschen hin.</summary>
    public bool OnNetwork { get; init; }
    public bool Recommended { get; internal set; }
    public DuplicateAction Action { get; set; }

    internal IEnumerable<int> Numbers => Track is { } n ? [n] : Item.Record.Tracks.Where(t => t.IsAudio).Select(t => t.Number);
}

public sealed record DuplicateGroup(string Name, IReadOnlyList<DuplicateCopy> Copies)
{
    public bool IsSong => Copies[0].Track != null;
    /// <summary>Warum eine Fassung empfohlen wird oder warum keine.</summary>
    public string Advice { get; internal set; } = "";
}

/// <param name="Failed">Alben und Lieder, bei denen es nicht ging, mit Begründung.</param>
/// <param name="Touched">cd-info.json der betroffenen Alben, auch wenn es sie nicht mehr gibt.</param>
public sealed record DuplicateResult(int Moved, int Deleted, IReadOnlyList<string> Failed, IReadOnlyList<string> Touched);

/// <summary>Findet mehrfach Gespeichertes und räumt auf, was die Person ausgewählt hat. Von allem bleibt mindestens eine Fassung.</summary>
public static class Duplicates
{
    // ---- Finden ----

    /// <summary>Dieselbe CD oder dasselbe Album in einem gemeinsamen Format, auch wenn der Name etwas anders geschrieben ist. FLAC in einem und MP3 im anderen Ordner ist nicht doppelt.</summary>
    internal static List<List<CollectionItem>> Albums(IReadOnlyList<CollectionItem> items)
    {
        var sets = new Sets<CollectionItem>(items);
        foreach (var group in items.Where(i => i.Record.MusicBrainzDiscId != "").GroupBy(i => i.Record.MusicBrainzDiscId)
                     .Concat(items.Where(i => !i.Album.IsUnknown && !Importer.IsLoose(i.Album.Title)).GroupBy(i => $"{Spellings.Key(i.Album.Artist)}\n{ImportAlbum.Key(CollectionDatabase.Fold(i.Album.Title))}\n{i.Album.DiscNumber}")))
            sets.Join([.. group], (a, b) => a.Formats.Overlaps(b.Formats) && !AlbumSets.AreParts(a, b));
        return sets.Groups();
    }

    /// <summary>Dasselbe Lied auf verschiedenen Alben: gleicher Künstler, gleicher Titel, gleiche Länge. Eine Liveaufnahme ist meist anders lang.</summary>
    internal static List<List<(CollectionItem Item, int Number)>> Songs(IReadOnlyList<CollectionItem> items, List<List<CollectionItem>> albums)
    {
        // Was schon als ganzes Album doppelt ist, zählt hier nicht noch einmal.
        var home = items.ToDictionary(i => i, i => i);
        foreach (var g in albums) foreach (var i in g) home[i] = g[0];
        var all = new List<(CollectionItem Item, int Number, string Song, double Seconds, HashSet<string> Formats)>();
        foreach (var i in items.Where(i => i.Album is { IsUnknown: false, IsAudiobook: false }))
        {
            var toc = i.Record.Toc;
            var names = i.Album.Tracks.DistinctBy(t => t.Number).ToDictionary(t => t.Number);
            foreach (var t in toc.AudioTracks)
            {
                if (names.GetValueOrDefault(t.Number) is not { } name || ImportAlbum.Key(name.Title) is not { Length: > 0 } title || i.Qualities?.ContainsKey(t.Number) == false) continue;
                var artist = ImportAlbum.Key(Importer.WithoutGuests(name.Artist is { Length: > 0 } own ? own : i.Album.Artist));
                var formats = i.Record.Tracks.First(x => x.Number == t.Number).Files.Select(f => Path.GetExtension(f).ToLowerInvariant()).Where(i.Formats.Contains).ToHashSet();
                if (artist != "" && formats.Count > 0) all.Add((i, t.Number, $"{artist}|{title}", toc.LengthOf(t).TotalSeconds, formats));
            }
        }
        var result = new List<List<(CollectionItem, int)>>();
        foreach (var song in all.GroupBy(t => t.Song).Where(g => g.Count() > 1))
        {
            var list = song.ToList();
            var sets = new Sets<int>([.. Enumerable.Range(0, list.Count)]);
            sets.Join([.. Enumerable.Range(0, list.Count)], (a, b) => Math.Abs(list[a].Seconds - list[b].Seconds) <= 3 && list[a].Formats.Overlaps(list[b].Formats)
                                                                       && (home[list[a].Item] != home[list[b].Item] || list[a].Item == list[b].Item && Importer.IsLoose(list[a].Item.Album.Title)));
            result.AddRange(sets.Groups().Select(g => g.Select(n => (list[n].Item, list[n].Number)).ToList()));
        }
        return result;
    }

    /// <summary>Alle Funde mit Größe und Empfehlung. Nichts davon ist ausgewählt.</summary>
    /// <param name="isNetwork">Nur für Tests.</param>
    public static List<DuplicateGroup> Find(Collection collection, bool songs, CancellationToken ct = default, Func<string, bool>? isNetwork = null)
    {
        isNetwork ??= SourceCleanup.IsNetwork;
        var network = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        var albums = Albums(collection.Items);
        var groups = albums.Select(g => new DuplicateGroup(NameOf(g[0]), [.. g.Select(i => Copy(i, null))])).ToList();
        if (songs)
            groups.AddRange(Songs(collection.Items, albums).Select(g => (Group: g, Info: g[0].Item.Album.Tracks.First(t => t.Number == g[0].Number)))
                .Select(g => new DuplicateGroup($"{(g.Info.Artist != "" ? g.Info.Artist : g.Group[0].Item.Album.Artist)} – {g.Info.Title}", [.. g.Group.Select(t => Copy(t.Item, t.Number))])));
        foreach (var g in groups) Recommend(g);
        return [.. groups.OrderBy(g => g.IsSong).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)];

        DuplicateCopy Copy(CollectionItem i, int? number)
        {
            ct.ThrowIfCancellationRequested();
            var files = i.Record.Tracks.Where(t => t.IsAudio && (number == null || t.Number == number)).SelectMany(t => t.Files).Select(f => new FileInfo(Path.Combine(i.Folder, Path.GetFileName(f)))).Where(f => f.Exists).ToList();
            if (!network.TryGetValue(i.Folder, out var there)) network[i.Folder] = there = isNetwork(i.Folder);
            return new() { Item = i, Track = number, Files = [.. files.Select(f => f.FullName)], Size = files.Sum(f => f.Length), OnNetwork = there };
        }
    }

    public static string NameOf(CollectionItem i) =>
        $"{i.Album.Artist} – {i.Album.Title}{(i.Album.DiscCount > 1 ? T($", CD {i.Album.DiscNumber}") : "")}";

    /// <summary>Empfiehlt nur dann eine Fassung, wenn sie wirklich besser ist und beide dieselbe Musik enthalten.</summary>
    private static void Recommend(DuplicateGroup group)
    {
        var copies = group.Copies;
        if (!group.IsSong && !copies.Skip(1).All(c => SameMusic(copies[0].Item, c.Item)))
        {
            group.Advice = T("Die Titel sind verschieden lang oder verschieden viele. Vielleicht sind es andere Ausgaben, deshalb gibt es keine Empfehlung.");
            return;
        }
        foreach (var (reason, better) in new (string, Func<DuplicateCopy, DuplicateCopy, bool>)[]
                 {
                     (T("Empfehlung: die vollständige Fassung behalten."), (a, b) => Missing(a) < Missing(b)),
                     (T("Empfehlung: die Fassung mit der besten Qualität behalten."), (a, b) => a.Quality is { } x && (b.Quality is not { } y || x.IsClearlyBetterThan(y))),
                     (T("Empfehlung: die Fassung mit mehr bestätigten Titeln behalten."), (a, b) => Confirmed(a) > Confirmed(b)),
                     (T("Empfehlung: die Fassung behalten, die es in mehr Formaten gibt."), (a, b) => a.Item.Formats.IsProperSupersetOf(b.Item.Formats)),
                 })
        {
            // Ist eine andere in diesem Punkt besser, zählen die späteren Punkte nicht mehr.
            if (copies.FirstOrDefault(c => copies.All(o => o == c || better(c, o))) is { } best) { (best.Recommended, group.Advice) = (true, reason); return; }
            if (copies.Any(c => copies.Any(o => better(c, o)))) break;
        }
        group.Advice = T("Mehrere Fassungen sind gleich gut. Behalte die, deren Ordner dir besser passt.");

        static int Missing(DuplicateCopy c) => c.Track != null ? 0 : c.Item.Record.Tracks.Count(t => t.IsAudio && c.Item.Qualities?.ContainsKey(t.Number) == false);
        static int Confirmed(DuplicateCopy c) => c.Item.Record.Tracks.Count(t => t.IsAudio && t is { Confirmed: > 0, Unsure: false } && (c.Track == null || c.Track == t.Number));
    }

    private static bool SameMusic(CollectionItem a, CollectionItem b)
    {
        var (x, y) = (a.Record.Toc, b.Record.Toc);
        var (tracks, others) = (x.AudioTracks.ToList(), y.AudioTracks.ToList());
        return tracks.Count == others.Count && tracks.Zip(others).All(p => p.First.Number == p.Second.Number && Math.Abs(x.LengthOf(p.First).TotalSeconds - y.LengthOf(p.Second).TotalSeconds) <= 3);
    }

    // ---- Prüfen ----

    /// <summary>Was wirklich zu tun ist. Verschwindet ein ganzes Album, zählen seine einzelnen Lieder nicht extra.</summary>
    public static List<DuplicateCopy> Chosen(IReadOnlyList<DuplicateGroup> groups)
    {
        var gone = groups.Where(g => !g.IsSong).SelectMany(g => g.Copies).Where(c => c.Action != DuplicateAction.Keep).Select(c => c.Item).ToHashSet();
        return [.. groups.SelectMany(g => g.Copies).Where(c => c.Action != DuplicateAction.Keep && (c.Track == null || !gone.Contains(c.Item)))];
    }

    private static List<DuplicateCopy> Survivors(DuplicateGroup g, List<DuplicateCopy> chosen)
    {
        var gone = chosen.Where(c => c.Track == null).Select(c => c.Item).ToHashSet();
        return [.. g.Copies.Where(c => !chosen.Contains(c) && !gone.Contains(c.Item))];
    }

    /// <summary>Funde, von denen keine Fassung übrig bliebe.</summary>
    public static List<DuplicateGroup> WithoutSurvivor(IReadOnlyList<DuplicateGroup> groups)
    {
        var chosen = Chosen(groups);
        var gone = chosen.Select(c => c.Item).ToHashSet();
        return [.. groups.Where(g => (g.Copies.Any(c => c.Action != DuplicateAction.Keep) || g.IsSong && g.Copies.Any(c => gone.Contains(c.Item))) && Survivors(g, chosen).Count == 0)];
    }

    /// <returns>Was gegen diesen Ordner spricht, oder ein leerer Text.</returns>
    public static string CheckTarget(string target, Settings settings)
    {
        if (target.Trim() == "") return Example();
        try
        {
            if (!Path.IsPathFullyQualified(target)) return Example();
            // Dort würde das Programm die Fassungen gleich wieder finden.
            return new[] { settings.EffectiveCollectionFolder, settings.EffectiveTargetFolder }.Any(f => Importer.IsBelow(target, Path.GetFullPath(f)))
                ? T("Der Ordner darf nicht in der Sammlung oder im Ordner für gerippte CDs liegen.") : "";
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException) { return T($"Der Ordner ist ungültig: {e.Message}"); }

        static string Example() => T("Gib einen vollständigen Ordner an, zum Beispiel „D:\\Aussortiert“.");
    }

    // ---- Aufräumen ----

    /// <summary>
    /// Verschiebt und löscht das Ausgewählte. Vor jedem Schritt muss die behaltene Fassung noch da und wirklich eine andere Datei sein.
    /// Zwischen Laufwerken wird erst kopiert und geprüft, dann das Original entfernt.
    /// </summary>
    /// <param name="recycle">Nur für Tests.</param>
    public static DuplicateResult Apply(IReadOnlyList<DuplicateGroup> groups, string root, string target, Settings settings, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default,
        Func<string, bool>? recycle = null)
    {
        recycle ??= SourceCleanup.Recycle;
        root = Path.GetFullPath(root);
        var chosen = Chosen(groups);
        var (failed, touched, log) = (new List<string>(), new List<string>(), new List<string[]>());
        var (moved, deleted, done) = (0, 0, 0);
        var blocked = WithoutSurvivor(groups);
        var readable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in chosen)
        {
            if (ct.IsCancellationRequested) break;
            var mine = groups.Where(g => g.Copies.Contains(c)).ToList();
            var name = c.Track == null ? NameOf(c.Item) : mine[0].Name;
            progress?.Report((name, done++ / (double)chosen.Count));
            try
            {
                // Verschwindet das ganze Album, muss auch jedes seiner Lieder, das in einem anderen Fund steht, dort erhalten bleiben.
                var concerned = c.Track == null ? groups.Where(g => g.Copies.Any(x => x.Item == c.Item && (x == c || g.IsSong && g.Copies.Any(o => o.Action != DuplicateAction.Keep && o.Item != c.Item)))).ToList() : mine;
                if (concerned.Any(blocked.Contains)) throw new IOException(T("Eine Fassung muss bleiben."));
                foreach (var g in concerned)
                    foreach (var kept in Survivors(g, chosen))
                    {
                        if (kept.Files.Count == 0 || !kept.Files.All(File.Exists)) throw new IOException(T($"Die andere Fassung fehlt: {kept.Item.Folder}"));
                        // Da sein genügt nicht, sie muss sich auch lesen lassen.
                        foreach (var f in kept.Files.Where(f => !readable.Contains(f))) { Sound.Check(f); readable.Add(f); }
                        if (c.Files.Count > 0 && kept.Files.Any(f => Path.GetFileName(f).Equals(Path.GetFileName(c.Files[0]), StringComparison.OrdinalIgnoreCase) && SourceCleanup.SameFile(c.Files[0], f)))
                            throw new IOException(T($"Beide Ordner führen zu denselben Dateien: {kept.Item.Folder}"));
                    }
                touched.Add(c.Item.RecordPath);
                var steps = new List<(string From, string To)>();
                // Auch was vor einem Fehler schon geschehen ist, steht im Protokoll.
                try { Remove(c, root, c.Action == DuplicateAction.Move ? target : null, settings, recycle, steps, ct); }
                finally { log.AddRange(steps.Select(s => new[] { c.Action == DuplicateAction.Move ? T("Verschieben") : T("Löschen"), c.Item.Album.Artist, c.Item.Album.Title, s.From, s.To })); }
                if (c.Action == DuplicateAction.Move) moved++; else deleted++;
            }
            catch (OperationCanceledException) { break; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { failed.Add($"{name}: {e.Message}"); }
        }
        if (log.Count > 0)
            try
            {
                var folder = Importer.LogFolder(root);
                Directory.CreateDirectory(folder);
                Csv.Write(Path.Combine(folder, $"Doppelte {DateTime.Now:yyyy-MM-dd HH-mm-ss}.csv"), [[T("Stand"), T("Künstler"), T("Album"), T("Alte Datei"), T("Neue Datei")], .. log]);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new(moved, deleted, failed, touched);
    }

    private static void Remove(DuplicateCopy c, string root, string? target, Settings settings, Func<string, bool> recycle, List<(string From, string To)> steps, CancellationToken ct)
    {
        var (folder, path) = (c.Item.Folder, c.Item.RecordPath);
        var record = AlbumRecord.Load(path);
        var loose = Importer.IsLoose(record.Album.Title);
        // Mit seinem letzten Lied verschwindet das Album ganz.
        var whole = c.Track == null || record.Tracks.Where(t => t.IsAudio && t.Number != c.Track).All(t => t.Files.All(f => !File.Exists(Path.Combine(folder, Path.GetFileName(f)))));
        var music = c.Files.Where(File.Exists).ToList();
        if (music.Count == 0 && c.Track != null) throw new IOException(T("Datei fehlt"));
        var alone = whole && AlbumRecord.FindIn(folder).Length == 1 && !Directory.GetFiles(folder).Except(music, StringComparer.OrdinalIgnoreCase).Any(f => AudioFormats.Readable.Contains(Path.GetExtension(f).ToLowerInvariant()));
        var log = AlbumRecord.LogPathFor(path);

        if (target != null)
        {
            var files = alone ? Directory.GetFiles(folder).ToList() : [.. music, .. whole ? new[] { path, log }.Where(File.Exists) : []];
            var wanted = Path.Combine(Path.GetFullPath(target), Path.GetRelativePath(root, folder));
            var to = wanted;
            for (var n = 2; files.Any(f => File.Exists(Path.Combine(to, Path.GetFileName(f)))); n++) to = $"{wanted} ({n})";
            Move(files, to, steps, ct);
        }
        else
        {
            foreach (var file in music)
            {
                if (!recycle(file)) throw new IOException(T($"{Path.GetFileName(file)} ließ sich nicht löschen."));
                steps.Add((file, ""));
            }
            if (whole)
            {
                // Erst ohne Musik gelten Cover und Protokoll als übrig.
                var remains = alone ? SourceCleanup.OwnRemains(folder, settings) : [.. new[] { path, log }.Where(File.Exists)];
                foreach (var file in remains) if (recycle(file)) steps.Add((file, ""));
            }
        }
        if (whole)
        {
            if (!alone) DropFromPlaylists(folder, music);
            RemoveEmpty(folder, root);
            return;
        }
        DropFromPlaylists(folder, music);
        if (loose)
        {
            record.Tracks.RemoveAll(t => t.Number == c.Track);
            record.Album.Tracks.RemoveAll(t => t.Number == c.Track);
        }
        else record.Tracks.First(t => t.Number == c.Track).Files.Clear();
        record.Save(path);
    }

    /// <summary>Erst wenn alle Kopien geprüft sind, verschwinden die Originale.</summary>
    private static void Move(List<string> files, string to, List<(string From, string To)> steps, CancellationToken ct)
    {
        var (made, renamed) = (new List<string>(), new List<(string From, string To)>());
        var created = !Directory.Exists(to);
        Directory.CreateDirectory(to);
        try
        {
            if (Importer.FreeSpace(to) is { } free && !SameDrive(files[0], to) && files.Sum(f => new FileInfo(f).Length) + (50L << 20) is var need && free < need) throw new IOException(T($"Am Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {need / 1e9:0.0} GB."));
            // Lässt sich eine Datei nicht ändern, soll das auffallen, bevor die ersten weg sind.
            foreach (var f in files) File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.Read).Dispose();
            if (!SameDrive(files[0], to))
            {
                foreach (var f in files)
                {
                    var copy = Path.Combine(to, Path.GetFileName(f));
                    made.Add(copy);
                    Importer.CopyVerified(f, copy, null, ct);
                }
                made.Clear();
                foreach (var f in files) { File.Delete(f); steps.Add((f, Path.Combine(to, Path.GetFileName(f)))); }
            }
            else
                foreach (var f in files) { File.Move(f, Path.Combine(to, Path.GetFileName(f))); renamed.Add((f, Path.Combine(to, Path.GetFileName(f)))); }
            steps.AddRange(renamed);
        }
        catch
        {
            // Ein halb verschobenes Album hilft niemandem.
            foreach (var (from, there) in renamed) try { File.Move(there, from); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { steps.Add((from, there)); }
            foreach (var f in made) try { File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            if (created) try { RemoveEmpty(to, Path.GetPathRoot(to)!); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    private static bool SameDrive(string a, string b) => OperatingSystem.IsWindows() && string.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    private static void DropFromPlaylists(string folder, List<string> music)
    {
        var names = music.Select(f => Path.GetFileName(f)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.GetFiles(folder, "*" + Playlists.Extension))
            try
            {
                var lines = File.ReadAllLines(file);
                var kept = lines.Where((l, n) => !names.Contains(l) && !(l.StartsWith("#EXTINF") && n + 1 < lines.Length && names.Contains(lines[n + 1]))).ToArray();
                if (kept.Length < lines.Length) File.WriteAllLines(file, kept);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static void RemoveEmpty(string folder, string root)
    {
        try
        {
            for (var d = folder; d != null && Importer.IsBelow(d, root) && !Path.TrimEndingDirectorySeparator(d).Equals(Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase)
                                 && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
        }
        // Windows hält einen Ordner manchmal noch kurz fest. Ein leerer Ordner schadet nicht.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Verbindet, was zusammengehört, auch über mehrere Merkmale hinweg.</summary>
    private sealed class Sets<TItem>(IReadOnlyList<TItem> items) where TItem : notnull
    {
        private readonly Dictionary<TItem, TItem> _parent = items.ToDictionary(i => i, i => i);

        private TItem Top(TItem i)
        {
            while (!_parent[i].Equals(i)) i = _parent[i] = _parent[_parent[i]];
            return i;
        }

        public void Join(List<TItem> group, Func<TItem, TItem, bool> together)
        {
            for (var a = 0; a < group.Count; a++)
                for (var b = a + 1; b < group.Count; b++)
                    if (together(group[a], group[b])) _parent[Top(group[b])] = Top(group[a]);
        }

        public List<List<TItem>> Groups() => [.. items.GroupBy(Top).Where(g => g.Count() > 1).Select(g => g.ToList())];
    }
}
