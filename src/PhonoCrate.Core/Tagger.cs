using TagLib;

namespace PhonoCrate.Core;

public static class Tagger
{
    /// <param name="extension">Bestimmt das Format, denn path kann noch auf eine Zwischendatei zeigen.</param>
    public static void Write(string path, string extension, AlbumInfo album, TrackInfo track, Cover? cover, Settings s, Toc? toc)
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
}
