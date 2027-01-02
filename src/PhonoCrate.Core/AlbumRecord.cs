using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

public sealed class RecordedTrack
{
    public int Number { get; set; }
    public int Offset { get; set; }
    public bool IsAudio { get; set; } = true;
    /// <summary>CRC-32 der gelesenen Audiodaten.</summary>
    public string Checksum { get; set; } = "";
    /// <summary>So viele andere Kopien in der CUETools-Datenbank enthalten dieselben Daten.</summary>
    public int Confirmed { get; set; }
    /// <summary>Beim Lesen nicht sicher oder von allen bekannten Kopien abweichend.</summary>
    public bool Unsure { get; set; }
    /// <summary>Die Höhen sind beim Lesen abgesenkt worden. Die Prüfsumme gilt für die Daten davor, also für die CD selbst.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Corrected { get; set; }
    /// <summary>Dateinamen im selben Ordner.</summary>
    public List<string> Files { get; set; } = [];
}

/// <summary>
/// Liegt als cd-info.json im Albumordner. Enthält Kennungen und Inhaltsverzeichnis der CD,
/// damit sich das Album später ohne die CD neu suchen und taggen lässt.
/// </summary>
public sealed class AlbumRecord
{
    public string MusicBrainzDiscId { get; set; } = "";
    public string FreedbId { get; set; } = "";
    /// <summary>Aus alten Dateien übernommen, deren Längen die CD nur ungefähr beschreiben.</summary>
    public bool Approximate { get; set; }
    /// <summary>Der alte Ordner, falls das Album nicht von der CD gelesen wurde.</summary>
    public string ImportedFrom { get; set; } = "";
    public DateTime SavedAt { get; set; }
    public int LeadOut { get; set; }
    public List<RecordedTrack> Tracks { get; set; } = [];
    public AlbumInfo Album { get; set; } = new();
    /// <summary>Musikvideos aus dem Datenteil der CD.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<RecordedVideo>? Videos { get; set; }

    [JsonIgnore] public Toc Toc => new(Tracks.Select(t => new TocTrack(t.Number, t.Offset, t.IsAudio)), LeadOut);

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Gehört die vorhandene Datei zu einer anderen CD im selben Ordner, bekommt diese hier einen eigenen Namen.</summary>
    public static string PathFor(string folder, Toc toc)
    {
        var path = Path.Combine(folder, "cd-info.json");
        if (!File.Exists(path)) return path;
        try { if (Load(path).MusicBrainzDiscId == toc.MusicBrainzId) return path; }
        catch (Exception e) when (e is JsonException or IOException) { }
        return Path.Combine(folder, $"cd-info-{toc.FreedbId}.json");
    }

    public static string LogPathFor(string recordPath) =>
        Path.Combine(Path.GetDirectoryName(recordPath)!, Path.GetFileNameWithoutExtension(recordPath).Replace("cd-info", "protokoll") + ".txt");

    public static AlbumRecord Create(string folder, Toc toc, AlbumInfo album, IEnumerable<TrackResult> results)
    {
        var byNumber = results.ToDictionary(r => r.Track);
        // Beim Nachholen einzelner Titel bleiben die Angaben zu den übrigen erhalten.
        var path = PathFor(folder, toc);
        AlbumRecord? old = null;
        try { if (File.Exists(path)) old = Load(path); } catch (JsonException) { }
        // Der versteckte Titel bleibt bekannt, auch wenn diesmal nicht nach ihm gesucht wurde.
        if (toc.Hidden == null && old?.Toc.Hidden is { } hidden)
        {
            toc = toc.WithHidden(hidden);
            if (album.Tracks.All(t => t.Number != hidden.Number) && old.Album.Tracks.FirstOrDefault(t => t.Number == hidden.Number) is { } known) album.Tracks.Insert(0, known);
        }
        return new AlbumRecord
        {
            MusicBrainzDiscId = toc.MusicBrainzId, FreedbId = toc.FreedbId, SavedAt = DateTime.Now, LeadOut = toc.LeadOut, Album = album,
            Approximate = old?.Approximate ?? false, ImportedFrom = old?.ImportedFrom ?? "", Videos = old?.Videos,
            // Ein versteckter Titel, den niemand speichern wollte, fehlt auch nicht.
            Tracks = toc.AllTracks.Where(t => t.Number != TocTrack.HiddenNumber || results.Any(r => r.Track == t.Number) || old?.Tracks.Any(x => x.Number == t.Number) == true).Select(t =>
            {
                var before = old?.Tracks.FirstOrDefault(x => x.Number == t.Number);
                var now = byNumber.GetValueOrDefault(t.Number);
                var files = (now?.Files ?? []).Where(f => Path.GetDirectoryName(f) == folder).Select(f => Path.GetFileName(f)!);
                return new RecordedTrack
                {
                    Number = t.Number, Offset = t.Offset, IsAudio = t.IsAudio,
                    Checksum = now is { Checksum: not "" } ? now.Checksum : before?.Checksum ?? "",
                    Confirmed = now is { Checksum: not "" } && now.Checksum != before?.Checksum ? now.Confirmed : Math.Max(now?.Confirmed ?? 0, before?.Confirmed ?? 0),
                    Unsure = now is { State: TrackState.Done or TrackState.Suspicious } ? now.State == TrackState.Suspicious : before?.Unsure ?? false,
                    Corrected = now is { Checksum: not "" } ? now.Corrected : before?.Corrected ?? false,
                    Files = files.Union(before?.Files ?? []).Where(f => File.Exists(Path.Combine(folder, f))).ToList(),
                };
            }).ToList(),
        };
    }

    /// <summary>Erst daneben schreiben: Bricht das Netzlaufwerk dabei ab, bleibt die bisherige Datei ganz.</summary>
    public void Save(string path)
    {
        SafeFile.Write(path, ToJson());
    }
    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static AlbumRecord Load(string path) => Parse(File.ReadAllText(path));
    public static AlbumRecord Parse(string json) =>
        JsonSerializer.Deserialize<AlbumRecord>(json, Json) is { Tracks.Count: > 0 } r ? r.Complete() : throw new JsonException(T("Datei ist leer."));

    /// <summary>Eine unvollständige oder fremde Datei darf später nirgends stören: Was fehlt, ist leer, und Dateinamen zeigen nur in den eigenen Ordner.</summary>
    private AlbumRecord Complete()
    {
        Album ??= new();
        (MusicBrainzDiscId, FreedbId, ImportedFrom) = (MusicBrainzDiscId ?? "", FreedbId ?? "", ImportedFrom ?? "");
        (Album.Artist, Album.Title, Album.Year, Album.Genre, Album.Source, Album.Description) = (Album.Artist ?? "", Album.Title ?? "", Album.Year ?? "", Album.Genre ?? "", Album.Source ?? "", Album.Description ?? "");
        Album.Tracks = [.. (Album.Tracks ?? []).Where(t => t != null)];
        foreach (var t in Album.Tracks) (t.Title, t.Artist) = (t.Title ?? "", t.Artist ?? "");
        Tracks = [.. Tracks.Where(t => t != null)];
        if (Tracks.Count == 0) throw new JsonException(T("Datei ist leer."));
        foreach (var t in Tracks) (t.Checksum, t.Files) = (t.Checksum ?? "", Own(t.Files));
        if (Videos != null)
        {
            foreach (var v in Videos.Where(v => v != null)) (v.Title, v.Files) = (v.Title ?? "", [.. Own(v.Files).Where(DiscVideos.IsOurs)]);
            Videos = Videos.Where(v => v is { Files.Count: > 0 }).ToList() is { Count: > 0 } videos ? videos : null;
        }
        return this;

        static List<string> Own(List<string>? files) => [.. (files ?? []).Where(f => f != null).Select(f => f[(f.LastIndexOfAny(['/', '\\']) + 1)..]).Where(f => f is not ("" or "." or "..") && f.IndexOf(':') != 1)];
    }

    public static string[] FindIn(string folder) => Directory.GetFiles(folder, "cd-info*.json").Order().ToArray();
}

/// <summary>Schreibt neue Tags in ein gespeichertes Album und benennt Dateien und Ordner passend um.</summary>
public static class Retagger
{
    /// <summary>Eine Musikdatei des Albums und wohin sie gehört.</summary>
    public sealed record FileMove(RecordedTrack Track, string From, string To);

    /// <returns>Der Ordner, in dem das Album jetzt liegt.</returns>
    public static string Run(string recordPath, AlbumInfo album, Cover? cover, Settings settings) => Path.GetDirectoryName(Write(recordPath, album, cover, settings)[^1])!;

    /// <summary>Berechnet die neuen Dateinamen, ohne etwas zu ändern.</summary>
    /// <param name="taken">Namen, die schon andere Alben derselben Vorschau bekommen.</param>
    public static List<FileMove> Plan(string recordPath, AlbumRecord record, AlbumInfo album, Settings settings, bool rename = true, ISet<string>? taken = null)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var root = Path.GetFullPath(settings.EffectiveTargetFolder);
        // Außerhalb des Zielordners ist die Ordnerstruktur unbekannt, dort ändern sich nur die Dateinamen.
        var inRoot = folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        taken ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var moves = new List<FileMove>();
        var free = new Dictionary<string, string>();
        // Eigene Dateien machen ihren Namen frei, etwa wenn zwei Titel die Nummern tauschen.
        var own = record.Tracks.Where(t => album.Tracks.Any(x => x.Number == t.Number)).SelectMany(t => t.Files)
            .Select(f => Path.Combine(folder, Path.GetFileName(f))).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var t in record.Tracks)
        {
            if (album.Tracks.FirstOrDefault(x => x.Number == t.Number) is not { } info) continue;
            foreach (var file in t.Files)
            {
                // Nur Dateien in diesem Ordner anfassen, auch wenn jemand die JSON-Datei verändert hat.
                var from = Path.Combine(folder, Path.GetFileName(file));
                var ext = Path.GetExtension(from).ToLowerInvariant();
                if (!File.Exists(from) || !AudioFormats.Stored.Contains(ext)) continue;
                var to = from;
                if (rename)
                {
                    var name = NameTemplate.BuildPath(settings, album, info, ext[1..].ToUpperInvariant());
                    var stem = inRoot ? Path.Combine(FreeFolder(Path.GetDirectoryName(Path.Combine(root, name))!), Path.GetFileName(name)) : Path.Combine(folder, Path.GetFileName(name));
                    to = stem + ext;
                    for (var n = 2; !taken.Add(to) || (File.Exists(to) && !own.Contains(to)); n++) to = $"{stem} ({n}){ext}";
                }
                moves.Add(new(t, from, to));
            }
        }
        return moves;

        // Dieselbe CD ein zweites Mal bekommt einen eigenen Ordner, sonst würden sich Musik und Angaben beider Kopien mischen.
        string FreeFolder(string wanted)
        {
            // Unterscheidet sich der Name nur in Groß- und Kleinschreibung, ist es für Windows derselbe Ordner. Ein Umzug würde dann Cover und Protokoll löschen.
            if (wanted.Equals(folder, StringComparison.OrdinalIgnoreCase)) wanted = folder;
            if (free.TryGetValue(wanted, out var found)) return found;
            found = wanted;
            for (var n = 2; IsTaken(found); n++) found = $"{wanted} ({n})";
            taken.Add(Key(found));
            return free[wanted] = found;
        }
        string Key(string f) => $"{f}|{album.DiscNumber}";
        bool IsTaken(string f) => taken.Contains(Key(f)) || (Directory.Exists(f) && AlbumRecord.FindIn(f).Any(r =>
            !Path.GetFullPath(r).Equals(Path.GetFullPath(recordPath), StringComparison.OrdinalIgnoreCase) && IsSameDisc(r)));
        bool IsSameDisc(string path)
        {
            try { return AlbumRecord.Load(path) is var other && (other.MusicBrainzDiscId == record.MusicBrainzDiscId || other.Album.DiscNumber == album.DiscNumber); }
            catch (Exception e) when (e is JsonException or IOException) { return false; }
        }
    }

    /// <param name="rename">Dateien und Ordner nach dem Muster benennen, sonst nur die Tags schreiben.</param>
    /// <param name="journal">Wird das Umbenennen unterbrochen, stellt dieses Protokoll den alten Stand her.</param>
    /// <param name="onlyNames">Nur umbenennen, die Musikdateien selbst bleiben Byte für Byte gleich.</param>
    /// <returns>Die cd-info.json des Albums, bei getrennten Ordnern je Format mehrere.</returns>
    public static IReadOnlyList<string> Write(string recordPath, AlbumInfo album, Cover? cover, Settings settings, bool rename = true, RenameJournal? journal = null, bool onlyNames = false)
    {
        var record = AlbumRecord.Load(recordPath);
        var toc = record.Toc;
        var moves = Plan(recordPath, record, album, settings, rename);
        // Fehlt gerade das Laufwerk, dürfen die Angaben zu den Dateien nicht verloren gehen.
        if (onlyNames && moves.Count < record.Tracks.Sum(t => t.Files.Count)) throw new IOException(T("Es fehlen Musikdateien"));
        // Ist eine Datei gesperrt, soll das auffallen, bevor die ersten geändert sind.
        foreach (var m in moves) File.Open(m.From, FileMode.Open, FileAccess.ReadWrite, FileShare.Read).Dispose();
        if (!onlyNames)
            foreach (var m in moves)
                Tagger.Update(m.From, album, album.Tracks.First(x => x.Number == m.Track.Number), cover, settings, record.Approximate ? null : toc, (record.Album.Composer ?? "") != (album.Composer ?? ""), (record.Album.Narrator ?? "") != (album.Narrator ?? ""));
        return journal != null && moves.Any(m => m.From != m.To) ? journal.Guard(recordPath, moves, Rest) : Rest();

        List<string> Rest() => Move(recordPath, record, album, cover, settings, moves);
    }

    internal static string Parked(string to) => $"{to}.umbenennen";

    /// <param name="home">Wie die cd-info.json nach einem Umzug heißen soll, sonst nach der CD.</param>
    internal static List<string> Move(string recordPath, AlbumRecord record, AlbumInfo album, Cover? cover, Settings settings, List<FileMove> moves, string? home = null)
    {
        var (toc, folder) = (record.Toc, Path.GetDirectoryName(Path.GetFullPath(recordPath))!);
        var waiting = new List<FileMove>();
        var target = folder;
        foreach (var m in moves)
        {
            target = Path.GetDirectoryName(m.To)!;
            Directory.CreateDirectory(target);
            // Belegt noch ein anderer Titel den Namen, wartet die Datei daneben, bis er frei ist.
            if (m.From == m.To) continue;
            var blocked = moves.Any(x => x != m && x.From.Equals(m.To, StringComparison.OrdinalIgnoreCase)) && File.Exists(m.To);
            if (blocked) waiting.Add(m);
            File.Move(m.From, blocked ? Parked(m.To) : m.To);
        }
        foreach (var m in waiting) File.Move(Parked(m.To), m.To);

        var results = moves.GroupBy(m => m.Track).Select(g =>
            new TrackResult(g.Key.Number, g.Key.Unsure ? TrackState.Suspicious : TrackState.Done, g.Select(m => m.To).ToList(), "", g.Key.Checksum, g.Key.Confirmed, g.Key.Corrected)).ToList();
        // Ohne Musikdateien bleiben die Angaben zur CD trotzdem, wo sie sind. Zuletzt steht der Ordner, in dem das Album jetzt liegt.
        var folders = moves.Select(m => Path.GetDirectoryName(m.To)!).DefaultIfEmpty(folder).Where(f => f != target).Append(target).Distinct().ToList();
        var videos = folders.Contains(folder) ? record.Videos : DiscVideos.Move(record.Videos, folder, target);
        if (!folders.Contains(folder)) MoveExtras(recordPath, folder, target, record.FreedbId);
        else UpdatePlaylists(folder, moves.Where(m => Path.GetDirectoryName(m.To) == folder).ToDictionary(m => Path.GetFileName(m.From), m => Path.GetFileName(m.To)));
        var paths = new List<string>();
        foreach (var f in folders)
        {
            var path = f == folder ? recordPath : home != null && Path.GetDirectoryName(home) == f ? home : AlbumRecord.PathFor(f, toc);
            var fresh = AlbumRecord.Create(f, toc, album, results);
            (fresh.Approximate, fresh.ImportedFrom, fresh.SavedAt) = (record.Approximate, record.ImportedFrom, record.SavedAt);
            fresh.Videos = videos?.Where(v => v.Files.Any(x => File.Exists(Path.Combine(f, x)))).ToList() is { Count: > 0 } here ? here : null;
            fresh.Save(path);
            paths.Add(path);
            if (cover != null && settings.SaveCoverFile) SaveCover(f, cover, settings);
        }
        return paths;
    }

    private static void SaveCover(string folder, Cover cover, Settings settings)
    {
        foreach (var name in settings.CoverFileNames)
        {
            SafeFile.Write(Path.Combine(folder, name + cover.Extension), cover.Data);
            // Das bisherige Bild in einem anderen Format würde sonst weiter angezeigt.
            foreach (var other in new[] { ".jpg", ".png", ".gif" }.Where(e => e != cover.Extension)) File.Delete(Path.Combine(folder, name + other));
        }
    }

    internal static void UpdatePlaylists(string folder, Dictionary<string, string> renamed)
    {
        foreach (var file in Directory.GetFiles(folder, "*.m3u8"))
        {
            var lines = File.ReadAllLines(file);
            File.WriteAllLines(file, lines.Select(l => renamed.GetValueOrDefault(l, l)));
        }
    }

    /// <summary>Nimmt Cover und Protokoll mit und entfernt den alten Ordner, falls er danach leer ist.</summary>
    private static void MoveExtras(string recordPath, string from, string to, string discId)
    {
        File.Delete(recordPath);
        // Mehrere CDs in einem Ordner: Gemeinsame Dateien bleiben liegen, solange noch eine andere CD hier ist.
        if (AlbumRecord.FindIn(from).Length > 0)
        {
            foreach (var picture in Directory.GetFiles(from).Where(f => Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".png" or ".gif"))
                if (Path.Combine(to, Path.GetFileName(picture)) is var copy && !File.Exists(copy)) File.Copy(picture, copy);
            return;
        }
        foreach (var file in Directory.GetFiles(from))
        {
            var isExtra = Path.GetExtension(file).ToLowerInvariant() is ".jpg" or ".png" or ".gif"
                          || Path.GetFileName(file).StartsWith("protokoll", StringComparison.OrdinalIgnoreCase);
            var target = Path.Combine(to, Path.GetFileName(file));
            if (isExtra && File.Exists(target))
            {
                // Das Cover hat schon eine andere CD des Albums mitgebracht, das Protokoll gehört nur zu dieser CD.
                if (File.ReadAllBytes(file).AsSpan().SequenceEqual(File.ReadAllBytes(target))) { File.Delete(file); continue; }
                if (Path.GetExtension(file) == ".txt") target = Path.Combine(to, $"protokoll-{discId}.txt");
            }
            if (isExtra && !File.Exists(target)) File.Move(file, target);
            // Playlists enthalten die alten Dateinamen und wären jetzt falsch.
            else if (file.EndsWith(".m3u8", StringComparison.OrdinalIgnoreCase)) File.Delete(file);
        }
        for (var d = from; d != null && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
    }
}
