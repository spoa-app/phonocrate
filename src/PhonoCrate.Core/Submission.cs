using System.Net;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>Bereitet vor, dass der Nutzer eine CD selbst bei MusicBrainz einträgt. Von hier aus wird nichts verschickt.</summary>
public static class Submission
{
    private const string Server = "https://musicbrainz.org";
    /// <summary>Unter dieser Kennung führt MusicBrainz Alben mit verschiedenen Künstlern.</summary>
    private const string VariousArtists = "89ad4ac3-39f7-470e-963a-56509c546377";

    /// <summary>MusicBrainz zählt ab Titel 1. Andere CDs gibt es, sie lassen sich so nicht beschreiben.</summary>
    public static bool Fits(Toc toc) => !toc.IsContradictory && toc.HasAudio && toc.Tracks[0].Number == 1;

    /// <summary>Künstler, Album und jeder Titel müssen echte Namen haben.</summary>
    public static bool IsComplete(AlbumInfo album) => !string.IsNullOrWhiteSpace(album.Artist) && !string.IsNullOrWhiteSpace(album.Title) && !album.IsUnknown
        && album.Tracks.Count > 0 && album.Tracks.All(t => !string.IsNullOrWhiteSpace(t.Title) && t.Title != T($"Titel {t.Number:00}"));

    /// <summary>Die Seite, auf der man ein vorhandenes Album sucht und ihm diese CD zuordnet.</summary>
    public static string AttachPage(Toc toc) => $"{Server}/cdtoc/attach?id={toc.MusicBrainzId}&tracks={toc.MusicBrainzToc.Split('+')[1]}&toc={toc.MusicBrainzToc}";

    /// <summary>Die Felder des Formulars nach https://wiki.musicbrainz.org/Development/Release_Editor_Seeding.</summary>
    public static List<(string Name, string Value)> Fields(AlbumInfo album, Toc toc, string barcode)
    {
        var fields = new List<(string, string)>();
        void Add(string name, string? value) { if (!string.IsNullOrWhiteSpace(value)) fields.Add((name, value.Trim())); }
        void Artist(string prefix, string name)
        {
            Add(prefix + "artist_credit.names.0.name", name);
            if (name.Trim().ToLowerInvariant() is "various artists" or "various" or "diverse" or "verschiedene" or "verschiedene interpreten") Add(prefix + "artist_credit.names.0.mbid", VariousArtists);
            else Add(prefix + "artist_credit.names.0.artist.name", name);
        }
        Add("name", album.Title);
        Artist("", album.Artist);
        if (Barcode.Parse(barcode) is { } code) Add("barcode", code);
        if (album.Year.Trim() is { Length: 4 } year && year.All(char.IsAsciiDigit)) Add("events.0.date.year", year);
        for (var disc = 0; disc < Math.Clamp(album.DiscCount, album.DiscNumber, 99); disc++) Add($"mediums.{disc}.format", "CD");
        var medium = $"mediums.{Math.Max(1, album.DiscNumber) - 1}.";
        Add(medium + "toc", toc.MusicBrainzToc.Replace('+', ' '));
        foreach (var t in toc.Tracks.Take(int.Parse(toc.MusicBrainzToc.Split('+')[1])))
        {
            var (info, track) = (album.Tracks.FirstOrDefault(x => x.Number == t.Number), $"{medium}track.{t.Number - 1}.");
            Add(track + "name", info?.Title ?? "[data track]");
            if (info is { Artist: var by } && by.Trim() != "" && by.Trim() != album.Artist.Trim()) Artist(track, by);
        }
        Add("edit_note", $"Prepared with PhonoCrate {OnlineData.Version} ({AppUpdate.ProjectUrl}). The disc ID was read from the CD.");
        return fields;
    }

    /// <summary>Eine Seite, die das Formular im Browser ausgefüllt öffnet. Der Browser muss die Felder senden, in eine Adresse passen sie nicht.</summary>
    public static string Page(AlbumInfo album, Toc toc, string barcode)
    {
        static string H(string text) => WebUtility.HtmlEncode(text);
        var html = new StringBuilder($$"""
            <!DOCTYPE html>
            <html lang="{{Texts.Language}}" dir="{{(Texts.RightToLeft ? "rtl" : "ltr")}}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>PhonoCrate</title>
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; form-action https:">
            <style>:root{color-scheme:light dark}body{font:1.15rem/1.5 system-ui,sans-serif;margin:3rem auto;padding:0 1.5rem;max-width:32rem}button{padding:.8rem 1.4rem;border:0;border-radius:.5rem;background:#0057b8;color:#fff;font:inherit;font-weight:600}</style></head>
            <body><main><h1>PhonoCrate</h1><form method="post" action="{{Server}}/release/add">

            """);
        foreach (var (name, value) in Fields(album, toc, barcode)) html.Append($"<input type=\"hidden\" name=\"{H(name)}\" value=\"{H(value)}\">\n");
        return html.Append($"<button>{H(T("Neues Album eintragen"))}</button></form></main><script>document.forms[0].submit()</script></body></html>\n").ToString();
    }
}
