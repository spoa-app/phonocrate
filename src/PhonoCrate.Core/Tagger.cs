using TagLib;

namespace PhonoCrate.Core;

public static class Tagger
{
    /// <param name="newComposer">Auch vorhandene Komponisten ersetzen, die je Titel verschieden sein können.</param>
    /// <param name="extension">Bestimmt das Format, denn path kann noch auf eine Zwischendatei zeigen.</param>
    public static void Write(string path, string extension, AlbumInfo album, TrackInfo track, Cover? cover, Settings s, Toc? toc, bool newComposer = false)
    {
        using var file = TagLib.File.Create(path, "taglib/" + extension.TrimStart('.'), ReadStyle.None);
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
        tag.Genres = album.Genre != "" ? [album.Genre] : [];
        if (album.Composer is { Length: > 0 } composer && (newComposer || tag.Composers.Length == 0)) tag.Composers = [composer];
        WriteArea(file, album.OwnArea);
        tag.Track = (uint)track.ShownNumber;
        tag.TrackCount = (uint)album.Tracks.Count;
        tag.Disc = (uint)album.DiscNumber;
        tag.DiscCount = (uint)album.DiscCount;
        if (toc != null) tag.MusicBrainzDiscId = toc.MusicBrainzId;
        tag.MusicBrainzReleaseId = album.ReleaseId;
        tag.MusicBrainzTrackId = track.RecordingId;
        if (cover != null && s.EmbedCover)
            tag.Pictures = [new Picture(new ByteVector(cover.Data)) { Type = PictureType.FrontCover, MimeType = cover.MimeType, Description = "" }];
        file.Save();
    }

    private const string Vendor = "com.apple.iTunes";

    private static void WriteArea(TagLib.File file, Area? area)
    {
        if (area == null && ReadArea(file) == null) return;
        var value = area?.ToString();
        if (file.GetTag(TagTypes.Xiph) is TagLib.Ogg.XiphComment x) x.SetField(Areas.TagName, value == null ? [] : [value]);
        if (file.GetTag(TagTypes.Apple) is TagLib.Mpeg4.AppleTag a) a.SetDashBox(Vendor, Areas.TagName, value ?? "");
        if (file.GetTag(TagTypes.Id3v2) is TagLib.Id3v2.Tag i)
            if (value != null) TagLib.Id3v2.UserTextInformationFrame.Get(i, Areas.TagName, true).Text = [value];
            else if (TagLib.Id3v2.UserTextInformationFrame.Get(i, Areas.TagName, false) is { } frame) i.RemoveFrame(frame);
    }

    /// <summary>Der ausdrücklich festgelegte Bereich aus einer Musikdatei.</summary>
    public static Area? ReadArea(TagLib.File file)
    {
        var text = (file.GetTag(TagTypes.Xiph) as TagLib.Ogg.XiphComment)?.GetFirstField(Areas.TagName) ?? (file.GetTag(TagTypes.Apple) as TagLib.Mpeg4.AppleTag)?.GetDashBox(Vendor, Areas.TagName)
                   ?? (file.GetTag(TagTypes.Id3v2) is TagLib.Id3v2.Tag i ? TagLib.Id3v2.UserTextInformationFrame.Get(i, Areas.TagName, false)?.Text.FirstOrDefault() : null);
        return Enum.TryParse<Area>(text, out var area) && Enum.IsDefined(area) ? area : null;
    }
}
