using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class SubmissionTests
{
    private static AlbumInfo Album(params string[] titles) => new() { Artist = "Die Demoband", Title = "A & \"B\"", Year = "1999", Tracks = [.. titles.Select((t, i) => new TrackInfo { Number = i + 1, Title = t })] };

    [Fact]
    public void FormularIstAusgefüllt()
    {
        var toc = Demo.MakeToc([20, 8]);
        var album = Album("Eins", "<Zwei>");
        (album.DiscNumber, album.DiscCount, album.Tracks[1].Artist) = (2, 2, "Gast");
        var fields = Submission.Fields(album, toc, "7 24352 19020 1").ToDictionary(f => f.Name, f => f.Value);
        Assert.Equal(("A & \"B\"", "Die Demoband", "724352190201", "1999"), (fields["name"], fields["artist_credit.names.0.name"], fields["barcode"].TrimStart('0'), fields["events.0.date.year"]));
        // Die erste CD bleibt leer, die zweite trägt Titel und Inhaltsverzeichnis.
        Assert.Equal(("CD", "CD"), (fields["mediums.0.format"], fields["mediums.1.format"]));
        Assert.Equal($"1 2 {toc.LeadOut} {toc.Tracks[0].Offset} {toc.Tracks[1].Offset}", fields["mediums.1.toc"]);
        Assert.Equal(("Eins", "<Zwei>", "Gast"), (fields["mediums.1.track.0.name"], fields["mediums.1.track.1.name"], fields["mediums.1.track.1.artist_credit.names.0.name"]));
        Assert.False(fields.ContainsKey("mediums.1.track.0.artist_credit.names.0.name") || fields.ContainsKey("mediums.0.toc"));
        var page = Submission.Page(album, toc, "");
        Assert.Contains("value=\"A &amp; &quot;B&quot;\"", page);
        Assert.Contains("&lt;Zwei&gt;", page);
        Assert.DoesNotContain("name=\"barcode\"", page);
        Assert.Equal($"https://musicbrainz.org/cdtoc/attach?id={toc.MusicBrainzId}&tracks=2&toc=1+2+{toc.LeadOut}+{toc.Tracks[0].Offset}+{toc.Tracks[1].Offset}", Submission.AttachPage(toc));
    }

    [Fact]
    public void NurVollständigesWirdEingetragen()
    {
        Assert.True(Submission.IsComplete(Album("Eins", "Zwei")));
        Assert.False(Submission.IsComplete(Album("Eins", "Titel 02")));
        Assert.False(Submission.IsComplete(Album("Eins", " ")));
        Assert.False(Submission.IsComplete(AlbumInfo.Unknown(Demo.MakeToc([20]))));
        Assert.True(Submission.Fits(Demo.MakeToc([20])));
        Assert.False(Submission.Fits(new Toc([new(2, 150, true)], 9000)));
    }

    [Fact]
    public void VerschiedeneKünstler()
    {
        var album = Album("Eins");
        album.Artist = "Various Artists";
        var fields = Submission.Fields(album, Demo.MakeToc([20]), "");
        Assert.Contains(fields, f => f == ("artist_credit.names.0.mbid", "89ad4ac3-39f7-470e-963a-56509c546377"));
        Assert.DoesNotContain(fields, f => f.Name == "artist_credit.names.0.artist.name");
    }
}
