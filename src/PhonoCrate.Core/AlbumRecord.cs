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
        return new AlbumRecord
        {
            MusicBrainzDiscId = toc.MusicBrainzId, FreedbId = toc.FreedbId, SavedAt = DateTime.Now, LeadOut = toc.LeadOut, Album = album,
            Approximate = old?.Approximate ?? false, ImportedFrom = old?.ImportedFrom ?? "",
            Tracks = toc.Tracks.Select(t =>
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
                    Files = files.Union(before?.Files ?? []).Where(f => File.Exists(Path.Combine(folder, f))).ToList(),
                };
            }).ToList(),
        };
    }

    public void Save(string path) => File.WriteAllText(path, ToJson());
    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static AlbumRecord Load(string path) => Parse(File.ReadAllText(path));
    public static AlbumRecord Parse(string json) =>
        JsonSerializer.Deserialize<AlbumRecord>(json, Json) is { Tracks.Count: > 0 } r ? r : throw new JsonException(T("Datei ist leer."));

    public static string[] FindIn(string folder) => Directory.GetFiles(folder, "cd-info*.json").Order().ToArray();
}

/// <summary>Schreibt neue Tags in ein gespeichertes Album und benennt Dateien und Ordner passend um.</summary>
public static class Retagger
{
    /// <returns>Der Ordner, in dem das Album jetzt liegt.</returns>
    public static string Run(string recordPath, AlbumInfo album, Cover? cover, Settings settings)
    {
        var record = AlbumRecord.Load(recordPath);
        var toc = record.Toc;
        var folder = Path.GetDirectoryName(Path.GetFullPath(recordPath))!;
        var root = Path.GetFullPath(settings.EffectiveTargetFolder);
        // Außerhalb des Zielordners ist die Ordnerstruktur unbekannt, dort ändern sich nur die Dateinamen.
        var inRoot = folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        var moves = new List<(RecordedTrack Track, int Index, string From, string To)>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in record.Tracks)
        {
            var info = album.Tracks.FirstOrDefault(x => x.Number == t.Number);
            if (info == null) continue;
            for (var i = 0; i < t.Files.Count; i++)
            {
                // Nur Dateien in diesem Ordner anfassen, auch wenn jemand die JSON-Datei verändert hat.
                var from = Path.Combine(folder, Path.GetFileName(t.Files[i]));
                if (!File.Exists(from)) continue;
                var ext = Path.GetExtension(from).ToLowerInvariant();
                if (!AudioFormats.Stored.Contains(ext)) continue;
                Tagger.Write(from, ext, album, info, cover, settings, record.Approximate ? null : toc);
                var name = NameTemplate.BuildPath(settings, album, info, ext[1..].ToUpperInvariant());
                var stem = inRoot ? Path.Combine(root, name) : Path.Combine(folder, Path.GetFileName(name));
                var to = stem + ext;
                for (var n = 2; !taken.Add(to) || (File.Exists(to) && !to.Equals(from, StringComparison.OrdinalIgnoreCase)); n++) to = $"{stem} ({n}){ext}";
                moves.Add((t, i, from, to));
            }
        }

        var target = folder;
        foreach (var m in moves)
        {
            target = Path.GetDirectoryName(m.To)!;
            Directory.CreateDirectory(target);
            if (m.From != m.To) File.Move(m.From, m.To);
        }

        var results = moves.GroupBy(m => m.Track).Select(g =>
            new TrackResult(g.Key.Number, g.Key.Unsure ? TrackState.Suspicious : TrackState.Done, g.Select(m => m.To).ToList(), "", g.Key.Checksum, g.Key.Confirmed)).ToList();
        var folders = moves.Select(m => Path.GetDirectoryName(m.To)!).Distinct().ToList();
        if (!folders.Contains(folder)) MoveExtras(recordPath, folder, target, record.FreedbId);
        else UpdatePlaylists(folder, moves.Where(m => Path.GetDirectoryName(m.To) == folder).ToDictionary(m => Path.GetFileName(m.From), m => Path.GetFileName(m.To)));
        foreach (var f in folders)
        {
            var path = f == folder ? recordPath : AlbumRecord.PathFor(f, toc);
            var fresh = AlbumRecord.Create(f, toc, album, results);
            (fresh.Approximate, fresh.ImportedFrom) = (record.Approximate, record.ImportedFrom);
            fresh.Save(path);
            if (cover != null && settings.SaveCoverFile) SaveCover(f, cover, settings);
        }
        return target;
    }

    private static void SaveCover(string folder, Cover cover, Settings settings)
    {
        foreach (var name in settings.CoverFileNames) File.WriteAllBytes(Path.Combine(folder, name + cover.Extension), cover.Data);
    }

    private static void UpdatePlaylists(string folder, Dictionary<string, string> renamed)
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
        if (AlbumRecord.FindIn(from).Length > 0) return;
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
