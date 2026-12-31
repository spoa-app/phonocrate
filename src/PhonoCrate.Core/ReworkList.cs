using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

/// <summary>Ein gespeichertes Album, bei dem noch etwas zu tun ist.</summary>
public sealed class ReworkEntry
{
    public string DiscId { get; set; } = "";
    /// <summary>Die cd-info.json des Albums.</summary>
    public string RecordPath { get; set; } = "";
    public string Artist { get; set; } = "";
    public string Title { get; set; } = "";
    public DateTime AddedAt { get; set; }
    /// <summary>Künstler und Titel fehlen noch. Die CD wird dafür nicht gebraucht.</summary>
    public bool MissingData { get; set; }
    /// <summary>Diese Titel sind unsicher und werden beim nächsten Einlegen der CD neu gelesen.</summary>
    public List<int> BadTracks { get; set; } = [];

    [JsonIgnore] public bool Exists => File.Exists(RecordPath);
}

/// <summary>Alben zum Nacharbeiten. Bleibt als Datei erhalten, auch wenn das Programm beendet wird.</summary>
public sealed class ReworkList
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly string _path;
    private readonly List<ReworkEntry> _entries = [];

    public IReadOnlyList<ReworkEntry> Entries => _entries;

    /// <summary>Eine unlesbare Liste wird beiseitegelegt statt überschrieben.</summary>
    public ReworkList(string path)
    {
        _path = path;
        try { if (File.Exists(path)) _entries = JsonSerializer.Deserialize<List<ReworkEntry>>(File.ReadAllText(path), Json) ?? []; }
        catch (JsonException) { File.Move(path, path + ".defekt", true); }
        foreach (var e in _entries) e.RecordPath = Folders.Current(e.RecordPath);
    }

    public ReworkEntry? Find(string discId) => _entries.FirstOrDefault(e => e.DiscId == discId && e.Exists);

    /// <summary>Titel dieser CD, die neu gelesen werden sollen.</summary>
    public List<int> BadTracksOf(string discId) =>
        _entries.Where(e => e.DiscId == discId && e.Exists).SelectMany(e => e.BadTracks).Distinct().Order().ToList();

    /// <summary>Die Alben, in denen diese Titel liegen.</summary>
    public List<string> RecordsOf(string discId) =>
        _entries.Where(e => e.DiscId == discId && e.Exists && e.BadTracks.Count > 0).Select(e => e.RecordPath).ToList();

    /// <summary>Trägt das Ergebnis eines Einlesens ein. Was erledigt ist, verschwindet von der Liste.</summary>
    public void AfterRip(Toc toc, AlbumInfo album, RipResult result)
    {
        foreach (var folder in result.Folders) Merge(AlbumRecord.PathFor(folder, toc), toc, album, result.Tracks, t => t.State == TrackState.Done);
        Save();
    }

    /// <summary>Trägt das Ergebnis von „Kopie prüfen“ ein. Erledigt ist ein Titel hier nur, wenn andere Kopien ihn bestätigen.</summary>
    public void AfterCheck(string recordPath, Toc toc, AlbumInfo album, IReadOnlyList<TrackResult> results)
    {
        Merge(recordPath, toc, album, results, t => t.Confirmed > 0);
        Save();
    }

    private void Merge(string path, Toc toc, AlbumInfo album, IReadOnlyList<TrackResult> results, Func<TrackResult, bool> solved)
    {
        var before = _entries.FirstOrDefault(e => Same(e.RecordPath, path))?.BadTracks ?? [];
        var bad = results.Where(t => t.State == TrackState.Suspicious).Select(t => t.Track)
            .Union(before.Where(n => !results.Any(t => t.Track == n && solved(t))));
        Put(path, path, toc.MusicBrainzId, album, bad);
    }

    /// <summary>Trägt ein neu getaggtes Album ein, das dabei meist in einen anderen Ordner umgezogen ist.</summary>
    public void AfterRetag(string oldPath, string newPath, Toc toc, AlbumInfo album)
    {
        var before = _entries.FirstOrDefault(e => Same(e.RecordPath, oldPath));
        if (before == null) return;
        Put(oldPath, newPath, toc.MusicBrainzId, album, before.BadTracks);
        Save();
    }

    public void Remove(ReworkEntry entry)
    {
        _entries.Remove(entry);
        Save();
    }

    private void Put(string oldPath, string path, string discId, AlbumInfo album, IEnumerable<int> bad)
    {
        var tracks = bad.Order().ToList();
        var added = _entries.FirstOrDefault(e => Same(e.RecordPath, oldPath))?.AddedAt ?? DateTime.Now;
        _entries.RemoveAll(e => Same(e.RecordPath, oldPath) || Same(e.RecordPath, path));
        if (tracks.Count == 0 && !album.IsUnknown) return;
        _entries.Add(new ReworkEntry
        {
            DiscId = discId, RecordPath = path, Artist = album.Artist, Title = album.Title, AddedAt = added,
            MissingData = album.IsUnknown, BadTracks = tracks,
        });
    }

    private void Save()
    {
        var text = JsonSerializer.Serialize(_entries, Json);
        Patience.Run(_path, () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_path))!);
            var temp = _path + ".neu";
            File.WriteAllText(temp, text);
            File.Move(temp, _path, true);
        });
    }

    private static bool Same(string a, string b) => a.Equals(b, StringComparison.OrdinalIgnoreCase);
}
