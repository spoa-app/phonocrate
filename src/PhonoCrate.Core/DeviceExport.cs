using System.Text.Encodings.Web;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Eine Datei, die auf den Stick, die Speicherkarte oder das Gerät soll.</summary>
public sealed class ExportStep
{
    public required string Source { get; init; }
    /// <summary>Pfad unterhalb des Ziels, mit Schrägstrichen.</summary>
    public required string Path { get; init; }
    /// <summary>Null bei einem Coverbild.</summary>
    public CollectionItem? Item { get; init; }
    public int Number { get; init; }
    public bool Convert { get; init; }
    /// <summary>Bei umzuwandelnden Titeln geschätzt.</summary>
    public long Size { get; init; }
    public string Error { get; set; } = "";
}

/// <summary>
/// Kopiert ausgewählte Musik auf einen USB-Stick, eine Speicherkarte oder einen MP3-Player und wandelt sie auf Wunsch in MP3 um.
/// Am Ziel wird nichts gelöscht, und ersetzt werden nur Dateien, die das Programm dort selbst abgelegt hat.
/// </summary>
/// <param name="mp3">Nur MP3. Vorhandene werden kopiert, alles andere umgewandelt. Sonst kommt jeder Titel so mit, wie er in der Sammlung liegt.</param>
public sealed class DeviceExport(Settings settings, string target, bool mp3, Func<string?> ffmpeg)
{
    public const string ListName = "phonocrate-export.json";

    /// <param name="Source">Größe der Quelle.</param>
    /// <param name="Kind">Wie daraus die Datei am Ziel wurde.</param>
    private sealed record Entry(long Source, DateTime Modified, string Kind, long Size);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly string _root = Path.GetFullPath(settings.EffectiveCollectionFolder);
    private readonly string _target = target.Trim() == "" ? "" : Path.GetFullPath(target);
    private readonly Mp3Maker _maker = new(settings, ffmpeg);
    private string ListPath => Path.Combine(_target, ListName);

    private string KindOf(ExportStep s) => s.Convert ? "MP3 " + Mp3Maker.Describe(settings) : "";
    private string At(string path) => Path.Combine(_target, path.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Sucht zu jedem Titel die passende Datei. Das Ziel wird dafür nicht gebraucht.</summary>
    public List<ExportStep> Plan(IEnumerable<(CollectionItem Item, int? Number)> chosen, CancellationToken ct = default)
    {
        var steps = new List<ExportStep>();
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var covers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (item, number) in Mp3Maker.Expand(chosen))
        {
            ct.ThrowIfCancellationRequested();
            var files = Mp3Maker.FilesOf(item, number);
            var best = files.FirstOrDefault(f => Mp3Maker.Is(f, ".flac")) ?? files.FirstOrDefault(f => !Mp3Maker.Is(f, ".mp3")) ?? files.FirstOrDefault();
            if ((mp3 ? files.FirstOrDefault(f => Mp3Maker.Is(f, ".mp3")) ?? best : best) is not { } source) continue;
            var convert = mp3 && !Mp3Maker.Is(source, ".mp3");
            var place = Path.GetRelativePath(_root, source).Replace(Path.DirectorySeparatorChar, '/');
            if (place.StartsWith("../") || Path.IsPathRooted(place)) place = Path.GetFileName(source);
            // Ordner je Format heißen am Ziel nach dem, was wirklich darin liegt.
            if (mp3) place = string.Join('/', Path.ChangeExtension(place, ".mp3").Split('/').Select(p => p.Equals("FLAC", StringComparison.OrdinalIgnoreCase) ? "MP3" : p));
            var free = place;
            for (var n = 2; !taken.Add(free); n++) free = $"{place[..^Path.GetExtension(place).Length]} ({n}){Path.GetExtension(place)}";
            // Viele Geräte spielen in der Reihenfolge ab, in der kopiert wurde. Das Bild kommt deshalb vor die Titel.
            if (covers.Add(item.Folder) && CoverFiles.Find(item.Folder, settings) is { } cover)
            {
                var beside = place[..(place.LastIndexOf('/') + 1)] + Path.GetFileName(cover);
                if (taken.Add(beside)) steps.Add(new() { Source = cover, Path = beside, Size = new FileInfo(cover).Length });
            }
            steps.Add(new() { Source = source, Path = free, Item = item, Number = number, Convert = convert, Size = convert ? Mp3Maker.Estimate(Mp3Maker.Seconds(item, number), settings) : new FileInfo(source).Length });
        }
        return steps;
    }

    /// <param name="playlist">Legt zu den Titeln eine Wiedergabeliste mit diesem Namen an.</param>
    /// <returns>Wie viele Dateien neu übertragen wurden. Was schon aktuell war, zählt nicht.</returns>
    public int Run(IReadOnlyList<ExportStep> steps, string playlist = "", IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        if (_target == "" || Path.GetPathRoot(_target) is { Length: > 0 } drive && !Directory.Exists(drive)) throw new IOException(T($"Das Ziel ist nicht erreichbar: {_target}"));
        if (Importer.IsBelow(_target, _root) || Importer.IsBelow(_root, _target)) throw new IOException(T("Sammlung und Ziel dürfen nicht ineinander liegen."));
        Directory.CreateDirectory(_target);
        var known = Load();
        foreach (var s in steps) s.Error = "";
        var open = steps.Where(s => !IsCurrent(s, known)).ToList();
        var total = Math.Max(1, open.Sum(s => s.Size));
        if (Importer.FreeSpace(_target) is { } free && free < total + (20L << 20)) throw new IOException(T($"Auf dem Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {total / 1e9:0.0} GB."));
        Save(known);
        // Umgewandelt wird auf dem PC voraus, geschrieben schön der Reihe nach.
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var ahead = new Queue<(ExportStep Step, Task<string> File)>();
        using var waiting = open.Where(s => s.Convert).GetEnumerator();
        void Prepare()
        {
            while (ahead.Count < Mp3Maker.Parallel && waiting.MoveNext())
            {
                var s = waiting.Current;
                ahead.Enqueue((s, Task.Run(() => _maker.Convert(s.Item!, s.Number, s.Source, stop.Token))));
            }
        }
        var (done, count, saved) = (0L, 0, Environment.TickCount64);
        try
        {
            foreach (var step in open)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report((step.Path, done / (double)total));
                Prepare();
                string? temp = null;
                try
                {
                    if (step.Convert) temp = ahead.Dequeue().File.GetAwaiter().GetResult();
                    var (size, modified) = State(step.Source);
                    var before = done;
                    Put(temp ?? step.Source, step.Path, known, bytes => progress?.Report((step.Path, (before + Math.Min(bytes, step.Size)) / (double)total)), ct);
                    known[step.Path] = new(size, modified, KindOf(step), new FileInfo(At(step.Path)).Length);
                    count++;
                }
                catch (Exception e) when (Mp3Maker.IsExpected(e))
                {
                    step.Error = e.Message;
                    if (!File.Exists(ListPath)) throw new IOException(T("Das Ziel ist nicht mehr erreichbar. Die Übertragung wurde angehalten."), e);
                    if (!Directory.Exists(_root)) throw new IOException(T("Die Sammlung ist nicht mehr erreichbar. Die Übertragung wurde angehalten."), e);
                    if (Importer.FreeSpace(_target) < 5L << 20) throw new IOException(T("Das Ziel ist voll. Die Übertragung wurde angehalten."), e);
                }
                finally { if (temp != null) Mp3Maker.Remove(temp); }
                done += step.Size;
                if (Environment.TickCount64 - saved > 30_000) { Save(known); saved = Environment.TickCount64; }
            }
            if (playlist != "") WriteList(playlist, steps, known);
        }
        finally
        {
            stop.Cancel();
            foreach (var (_, file) in ahead) try { Mp3Maker.Remove(file.GetAwaiter().GetResult()); } catch (Exception) { }
            if (File.Exists(ListPath)) try { Save(known); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return count;
    }

    private static (long Size, DateTime Modified) State(string file) => new FileInfo(file) is var f ? (f.Length, f.LastWriteTimeUtc) : default;

    private bool IsCurrent(ExportStep s, Dictionary<string, Entry> known)
    {
        try { return known.TryGetValue(s.Path, out var e) && e.Kind == KindOf(s) && (e.Source, e.Modified) == State(s.Source) && IsOwn(s.Path, known); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    private bool IsOwn(string path, Dictionary<string, Entry> known) => new FileInfo(At(path)) is { Exists: true } f && known.TryGetValue(path, out var e) && f.Length == e.Size;

    private void Put(string from, string path, Dictionary<string, Entry> known, Action<long>? report, CancellationToken ct)
    {
        var to = At(path);
        if (File.Exists(to) && !IsOwn(path, known)) throw new IOException(T("Am Ziel liegt schon eine andere Datei mit diesem Namen. Sie bleibt unverändert."));
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        var part = to + SafeFile.PartSuffix;
        try
        {
            File.Delete(part);
            long bytes = 0;
            Importer.CopyVerified(from, part, n => report?.Invoke(bytes += n), ct);
            File.Move(part, to, true);
        }
        finally { Mp3Maker.Remove(part); }
    }

    private void WriteList(string name, IReadOnlyList<ExportStep> steps, Dictionary<string, Entry> known)
    {
        var songs = steps.Where(s => s is { Item: not null, Error: "" }).ToList();
        if (songs.Count == 0) return;
        var path = (NameTemplate.Clean(name, settings) is { Length: > 0 } clean ? clean : "Playlist") + Playlists.Extension;
        var temp = Path.Combine(Path.GetTempPath(), $"phonocrate-{Guid.NewGuid():N}.m3u8");
        try
        {
            File.WriteAllLines(temp, songs.SelectMany(s =>
            {
                var info = s.Item!.Album.Tracks.FirstOrDefault(t => t.Number == s.Number);
                var title = info?.Title is { Length: > 0 } t ? t : Path.GetFileNameWithoutExtension(s.Path);
                return new[] { $"#EXTINF:{Mp3Maker.Seconds(s.Item, s.Number):0},{(info?.Artist is { Length: > 0 } a ? a : s.Item.Album.Artist)} - {title}".ReplaceLineEndings(" "), s.Path };
            }).Prepend("#EXTM3U"));
            Put(temp, path, known, null, default);
            known[path] = new(0, default, "", new FileInfo(At(path)).Length);
        }
        finally { Mp3Maker.Remove(temp); }
    }

    private Dictionary<string, Entry> Load()
    {
        var result = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(ListPath)) return result;
        try { foreach (var (path, e) in JsonSerializer.Deserialize<Dictionary<string, Entry>>(File.ReadAllText(ListPath), Json) ?? []) if (e != null) result.TryAdd(path, e); }
        // Ohne das Verzeichnis gelten alle Dateien am Ziel als fremd und bleiben unberührt.
        catch (JsonException) { }
        return result;
    }

    private void Save(Dictionary<string, Entry> known) => SafeFile.Write(ListPath, JsonSerializer.Serialize(known, Json));
}
