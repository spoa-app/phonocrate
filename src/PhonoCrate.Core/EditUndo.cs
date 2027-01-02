using TagLib;

namespace PhonoCrate.Core;

/// <summary>Der Stand eines Albums vor einer Änderung: Tags, Namen, Listen und auf Wunsch die Bilder. Die Musik selbst ist darin nicht enthalten, sie ändert sich nie.</summary>
public sealed class EditUndo
{
    private sealed record Tags(string Title, string[] Performers, string[] AlbumArtists, string Album, uint Year, string[] Genres, string[] Composers, uint Track, uint TrackCount, uint Disc, uint DiscCount,
        string DiscId, string ReleaseId, string TrackId, Area? Area, string? Narrator, IPicture[]? Pictures, TagLib.Id3v2.Frame[]? Frames, byte Version);
    private sealed record Old(int Number, string Path, Tags Tags);

    private readonly AlbumInfo _album;
    private readonly List<Old> _files = [];
    /// <summary>Kleine Dateien im Ordner, die beim Ändern neu geschrieben oder gelöscht werden: Abspiellisten und Bilder.</summary>
    private readonly Dictionary<string, byte[]> _extras = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _pictures;
    private List<(string Path, string Text)> _after = [];

    public string RecordPath { get; }
    /// <summary>Wo das Album nach der Änderung liegt.</summary>
    public IReadOnlyList<string> Now => [.. _after.Select(a => a.Path)];
    public string Name => $"{_album.Artist} – {_album.Title}";

    /// <param name="pictures">Auch Bilder merken, weil ein neues Cover kommt.</param>
    public EditUndo(string recordPath, bool pictures, Settings settings)
    {
        (RecordPath, _pictures) = (Path.GetFullPath(recordPath), pictures);
        var (folder, record) = (Path.GetDirectoryName(RecordPath)!, AlbumRecord.Load(recordPath));
        _album = record.Album;
        foreach (var t in record.Tracks)
            foreach (var path in t.Files.Select(f => Path.Combine(folder, f)).Where(f => System.IO.File.Exists(f) && AudioFormats.Stored.Contains(Path.GetExtension(f).ToLowerInvariant())))
                _files.Add(new(t.Number, path, Tagger.Read(path, ReadStyle.None, f => Read(f, pictures))));
        foreach (var list in Directory.GetFiles(folder, "*.m3u8")) _extras[list] = System.IO.File.ReadAllBytes(list);
        if (pictures)
            foreach (var picture in Covers(folder, settings).Where(System.IO.File.Exists)) _extras[picture] = System.IO.File.ReadAllBytes(picture);
    }

    private static IEnumerable<string> Covers(string folder, Settings settings) => settings.CoverFileNames.SelectMany(n => new[] { ".jpg", ".png", ".gif" }.Select(e => Path.Combine(folder, n + e)));

    /// <summary>Merkt sich das Ergebnis. Wird das Album danach noch anders geändert, lässt sich diese Änderung nicht mehr zurücknehmen.</summary>
    /// <param name="paths">Die cd-info.json des Albums nach der Änderung.</param>
    public void Done(IReadOnlyList<string> paths) => _after = [.. paths.Select(p => (p, System.IO.File.ReadAllText(p)))];

    private static Tags Read(TagLib.File file, bool pictures)
    {
        // Bei MP3 die Felder selbst, denn beim Lesen zerfällt „AC/DC“ in zwei Namen.
        var id3 = file.GetTag(TagTypes.Id3v2) as TagLib.Id3v2.Tag;
        var frames = id3?.GetFrames().Where(f => pictures || f is not TagLib.Id3v2.AttachmentFrame).Select(f => f.Clone()).ToArray();
        var t = file.Tag;
        return new(t.Title, t.Performers, t.AlbumArtists, t.Album, t.Year, t.Genres, t.Composers, t.Track, t.TrackCount, t.Disc, t.DiscCount, t.MusicBrainzDiscId, t.MusicBrainzReleaseId, t.MusicBrainzTrackId, Tagger.ReadArea(file), Tagger.ReadText(file, PhonoCrate.Core.Narrator.TagName),
            pictures ? [.. t.Pictures.Select(p => new Picture(new ByteVector(p.Data.Data)) { Type = p.Type, MimeType = p.MimeType, Description = p.Description ?? "" })] : null, frames, id3?.Version ?? 3);
    }

    private static void Write(string path, string extension, Tags old) => Tagger.Read(path, ReadStyle.None, file =>
    {
        if (old.Frames != null && file.GetTag(TagTypes.Id3v2, true) is TagLib.Id3v2.Tag id3)
        {
            foreach (var f in id3.GetFrames().Where(f => old.Pictures != null || f is not TagLib.Id3v2.AttachmentFrame).ToList()) id3.RemoveFrame(f);
            foreach (var f in old.Frames) id3.AddFrame(f.Clone());
            id3.Version = old.Version;
            // Der alte, kurze Anhang am Ende fällt beim Ändern weg. Was nur dort stand, kommt in die heutigen Felder.
            file.RemoveTags(TagTypes.Id3v1);
            if (string.IsNullOrEmpty(id3.Title) && !string.IsNullOrEmpty(old.Title)) id3.Title = old.Title;
            if (string.IsNullOrEmpty(id3.Album) && !string.IsNullOrEmpty(old.Album)) id3.Album = old.Album;
            if (id3.Performers.Length == 0 && old.Performers.Length > 0) id3.Performers = old.Performers;
            if (id3.Genres.Length == 0 && old.Genres.Length > 0) id3.Genres = old.Genres;
            if (id3.Year == 0 && old.Year > 0) id3.Year = old.Year;
            if (id3.Track == 0 && old.Track > 0) id3.Track = old.Track;
            file.Save();
            return true;
        }
        var t = file.Tag;
        (t.Title, t.Performers, t.AlbumArtists, t.Album, t.Year, t.Genres, t.Composers) = (old.Title, old.Performers, old.AlbumArtists, old.Album, old.Year, old.Genres, old.Composers);
        (t.Track, t.TrackCount, t.Disc, t.DiscCount) = (old.Track, old.TrackCount, old.Disc, old.DiscCount);
        (t.MusicBrainzDiscId, t.MusicBrainzReleaseId, t.MusicBrainzTrackId) = (old.DiscId, old.ReleaseId, old.TrackId);
        Tagger.WriteArea(file, old.Area);
        Tagger.WriteText(file, PhonoCrate.Core.Narrator.TagName, old.Narrator ?? "");
        if (old.Pictures != null) t.Pictures = old.Pictures;
        file.Save();
        return true;
    }, extension);

    /// <summary>Stellt Tags, Namen, Ordner und Bilder wieder her. Passt etwas nicht mehr, bleibt alles, wie es ist.</summary>
    /// <returns>Die cd-info.json, die es danach gibt.</returns>
    public IReadOnlyList<string> Run(Settings settings, RenameJournal? journal)
    {
        foreach (var (path, text) in _after)
            if (!System.IO.File.Exists(path)) throw new IOException(T("Das Album liegt nicht mehr dort, wo es nach der Änderung war."));
            else if (System.IO.File.ReadAllText(path) != text) throw new IOException(T("Das Album wurde seither noch einmal geändert."));
        var left = new List<Old>(_files);
        var plans = new List<(string Path, AlbumRecord Record, List<Retagger.FileMove> Moves, List<Old> Files)>();
        foreach (var (path, _) in _after)
        {
            var (folder, record) = (Path.GetDirectoryName(path)!, AlbumRecord.Load(path));
            var (moves, files) = (new List<Retagger.FileMove>(), new List<Old>());
            foreach (var t in record.Tracks)
                foreach (var now in t.Files.Select(f => Path.Combine(folder, f)))
                {
                    if (left.Find(o => o.Number == t.Number && Path.GetExtension(o.Path).Equals(Path.GetExtension(now), StringComparison.OrdinalIgnoreCase)) is not { } old) continue;
                    left.Remove(old);
                    moves.Add(new(t, now, old.Path));
                    files.Add(old);
                }
            plans.Add((path, record, moves, files));
        }
        var mine = plans.SelectMany(p => p.Moves).Select(m => m.From).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (left.Count > 0 || mine.Any(f => !System.IO.File.Exists(f))) throw new IOException(T("Es fehlen Musikdateien"));
        // Was inzwischen den alten Namen trägt, wird nie überschrieben.
        if (_files.Any(o => System.IO.File.Exists(o.Path) && !mine.Contains(o.Path))) throw new IOException(T("Der alte Name ist inzwischen vergeben."));
        foreach (var file in mine) System.IO.File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read).Dispose();

        var home = Path.GetDirectoryName(RecordPath)!;
        foreach (var (path, record, moves, files) in plans)
        {
            for (var i = 0; i < moves.Count; i++) { var old = files[i]; SafeFile.EditMusic(moves[i].From, copy => Write(copy, Path.GetExtension(old.Path).ToLowerInvariant(), old.Tags)); }
            if (moves.Any(m => m.From != m.To) && journal != null) journal.Guard(path, moves, () => Retagger.Move(path, record, _album, null, settings, moves, RecordPath));
            else Retagger.Move(path, record, _album, null, settings, moves, RecordPath);
        }
        if (_pictures) foreach (var picture in Covers(home, settings).Where(p => !_extras.ContainsKey(p) && System.IO.File.Exists(p))) System.IO.File.Delete(picture);
        foreach (var (path, data) in _extras) SafeFile.Write(path, data);
        return [RecordPath];
    }
}
