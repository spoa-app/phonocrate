using TagLib;

namespace PhonoCrate.Core;

public static class Tagger
{
    /// <summary>Liest eine Musikdatei. Was TagLib an einer beschädigten Datei stört, kommt immer als CorruptFileException an.</summary>
    /// <param name="extension">Bestimmt das Format, ohne Angabe die Endung der Datei.</param>
    public static T Read<T>(string path, ReadStyle style, Func<TagLib.File, T> read, string? extension = null)
    {
        try
        {
            using var file = TagLib.File.Create(path, "taglib/" + (extension ?? Path.GetExtension(path)).TrimStart('.').ToLowerInvariant(), style);
            return read(file);
        }
        catch (Exception e) when (e is not (IOException or UnauthorizedAccessException or CorruptFileException or UnsupportedFormatException)) { throw new CorruptFileException(e.Message, e); }
    }

    /// <summary>Wie Write für Dateien, die schon in der Sammlung liegen: Das Original bleibt heil, bis die neue Fassung geprüft daneben liegt.</summary>
    public static void Update(string path, AlbumInfo album, TrackInfo track, Cover? cover, Settings s, Toc? toc, bool newComposer = false, bool newNarrator = false) =>
        SafeFile.EditMusic(path, copy => Write(copy, Path.GetExtension(path).ToLowerInvariant(), album, track, cover, s, toc, newComposer, newNarrator));

    /// <param name="newComposer">Auch vorhandene Komponisten ersetzen, die je Titel verschieden sein können.</param>
    /// <param name="newNarrator">Auch einen vorhandenen Sprecher ersetzen oder entfernen.</param>
    /// <param name="extension">Bestimmt das Format, denn path kann noch auf eine Zwischendatei zeigen.</param>
    public static void Write(string path, string extension, AlbumInfo album, TrackInfo track, Cover? cover, Settings s, Toc? toc, bool newComposer = false, bool newNarrator = false) => Read(path, ReadStyle.None, file =>
    {
        if (extension == ".mp3")
        {
            var id3 = (TagLib.Id3v2.Tag)file.GetTag(TagTypes.Id3v2, true);
            id3.Version = (byte)s.Id3Version;
            file.RemoveTags(TagTypes.Id3v1);
        }
        var tag = file.Tag;
        tag.Title = track.Title;
        tag.Performers = [track.Artist != "" ? track.Artist : album.Artist];
        tag.AlbumArtists = [album.Artist];
        tag.Album = album.Title;
        tag.Year = album.Year.Length >= 4 && uint.TryParse(album.Year[..4], out var year) ? year : 0;
        // In MP3 versteht längst nicht jedes Gerät mehrere Einträge, dort steht alles in einem.
        tag.Genres = album.Genre == "" ? [] : extension == ".mp3" ? [album.Genre] : [.. Areas.Genres(album.Genre)];
        if (album.Composer is { Length: > 0 } composer && (newComposer || tag.Composers.Length == 0)) tag.Composers = [composer];
        if (newNarrator || album.Narrator is { Length: > 0 })
        {
            var (before, now) = (ReadText(file, Narrator.TagName) ?? "", album.Narrator ?? "");
            WriteText(file, Narrator.TagName, now);
            var listed = string.Join(", ", tag.Composers);
            if (album.Composer is not { Length: > 0 } && (listed == "" || listed == before)) tag.Composers = now == "" ? [] : [now];
        }
        WriteArea(file, album.OwnArea);
        tag.Track = (uint)track.ShownNumber;
        tag.TrackCount = (uint)album.Tracks.Count(t => t.Number != TocTrack.HiddenNumber);
        tag.Disc = (uint)album.DiscNumber;
        tag.DiscCount = (uint)album.DiscCount;
        if (toc != null) tag.MusicBrainzDiscId = toc.MusicBrainzId;
        tag.MusicBrainzReleaseId = album.ReleaseId;
        tag.MusicBrainzTrackId = track.RecordingId;
        if (cover != null && s.EmbedCover)
            tag.Pictures = [new Picture(new ByteVector(cover.Data)) { Type = PictureType.FrontCover, MimeType = cover.MimeType, Description = "" }];
        file.Save();
        return true;
    }, extension);

    private const string Vendor = "com.apple.iTunes";

    internal static void WriteArea(TagLib.File file, Area? area)
    {
        if (area == null && ReadArea(file) == null) return;
        WriteText(file, Areas.TagName, area?.Id ?? "");
    }

    /// <summary>Ein Feld, das TagLib nicht selbst kennt. Leer entfernt es.</summary>
    internal static void WriteText(TagLib.File file, string name, string value)
    {
        if (file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment x) x.SetField(name, value == "" ? [] : [value]);
        if (file.GetTag(TagTypes.Apple) is TagLib.Mpeg4.AppleTag a) a.SetDashBox(Vendor, name, value);
        if (file.GetTag(TagTypes.Id3v2) is TagLib.Id3v2.Tag i)
            if (value != "") TagLib.Id3v2.UserTextInformationFrame.Get(i, name, true).Text = [value];
            else if (TagLib.Id3v2.UserTextInformationFrame.Get(i, name, false) is { } frame) i.RemoveFrame(frame);
    }

    public static string? ReadText(TagLib.File file, string name)
    {
        var text = file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment x && x.GetField(name) is { Length: > 0 } fields ? string.Join(", ", fields)
            : (file.GetTag(TagTypes.Apple) as TagLib.Mpeg4.AppleTag)?.GetDashBox(Vendor, name)
              ?? (file.GetTag(TagTypes.Id3v2) is TagLib.Id3v2.Tag i && TagLib.Id3v2.UserTextInformationFrame.Get(i, name, false) is { } frame ? string.Join(", ", frame.Text) : null);
        return text?.Trim() is { Length: > 0 } found ? found : null;
    }

    /// <summary>Der ausdrücklich festgelegte Bereich aus einer Musikdatei.</summary>
    public static Area? ReadArea(TagLib.File file)
    {
        return Area.Parse(ReadText(file, Areas.TagName));
    }
}
