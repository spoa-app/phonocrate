using System.Diagnostics;
using DvdSicherung;
using Xunit;

namespace Tests;

/// <summary>Bild und Ton der MP4-Dateien, mit selbst erzeugten DVD-Filmen.</summary>
public sealed class FilmdateiTests : IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("film").FullName;
    public void Dispose() => Directory.Delete(_ordner, true);

    /// <summary>Eine Disc ohne ISO-Teil, deren Dateien im Ordner liegen.</summary>
    private sealed class Ordnerquelle(string ordner) : IDiscQuelle
    {
        public long Groesse => 0;
        public string? Bezeichnung => "Test";
        public string? Dateisystempfad => ordner;
        public bool? LaufwerkMeldetKopierschutz => false;
        public void Lesen(long position, Span<byte> puffer) => throw new NotSupportedException();
        public void Dispose() { }
    }

    private static string Starte(string programm, params string[] argumente)
    {
        var start = new ProcessStartInfo(programm) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in argumente) start.ArgumentList.Add(a);
        using var p = Process.Start(start)!;
        var fehler = p.StandardError.ReadToEndAsync();
        var text = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, fehler.Result);
        return text + fehler.Result;
    }

    /// <summary>Bewegtes Bild, auf Wunsch als Halbbilder oder nur so gekennzeichnet, mit Surround-, Stereo- und einer angekündigten Spur ohne Daten.</summary>
    private (DiscInhalt Inhalt, VideoTitel Titel) Film(string bild, params string[] kennzeichen)
    {
        var vob = Path.Combine(_ordner, "disc", "VIDEO_TS", "VTS_01_1.VOB");
        Directory.CreateDirectory(Path.GetDirectoryName(vob)!);
        string[] args = ["-y", "-f", "lavfi", "-i", bild, "-f", "lavfi", "-i", "sine=440:r=48000", "-map", "0:v", "-map", "1:a", "-map", "1:a", "-t", "6",
            "-c:v", "mpeg2video", "-b:v", "6M", .. kennzeichen, "-pix_fmt", "yuv420p", "-aspect", "16:9", "-c:a:0", "ac3", "-ac:a:0", "6", "-b:a:0", "448k", "-c:a:1", "pcm_dvd", "-ac:a:1", "2",
            "-f", "vob", "-packetsize", "2048", vob];
        Starte("ffmpeg", args);
        // Die angekündigte Spur ohne Daten steht vorn: Sie darf die anderen nicht verschieben.
        var titel = new VideoTitel(1, 1, TimeSpan.FromSeconds(6), 1, [(0, new FileInfo(vob).Length / 2048 - 1)], [TimeSpan.Zero], [new(0x85, "fr"), new(0x80, "de"), new(0xA0, "en")], []);
        return (DiscInhalt.Lesen(new Ordnerquelle(Path.Combine(_ordner, "disc"))), titel);
    }

    private const string Bewegt = "mandelbrot=s=720x576:r=50,tinterlace=interleave_top";

    private string Schreibe((DiscInhalt Inhalt, VideoTitel Titel) film, Action<Einstellungen>? mehr = null)
    {
        var e = new Einstellungen { Mp4Tempo = "ultrafast" };
        mehr?.Invoke(e);
        var ziel = Path.Combine(_ordner, "film.mp4");
        var dauer = new Filmdatei(e, Format.Mp4, "ffmpeg").Schreiben(film.Inhalt, film.Titel, ziel, _ => { }, CancellationToken.None);
        Assert.Equal(6, dauer.TotalSeconds, 0.3);
        return Starte("ffprobe", "-v", "error", "-show_entries", "stream=codec_name,channels,avg_frame_rate,nb_frames:stream_tags=language:stream_disposition=default", "-of", "compact", ziel);
    }

    [Fact]
    public void HalbbilderWerdenZuBildernUndDerOriginaltonBleibt()
    {
        var film = Film(Bewegt, "-flags", "+ilme+ildct", "-top", "1");
        var text = Schreibe(film);
        var spuren = text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(z => z.StartsWith("stream|") && !z.Contains("bin_data")).ToArray();
        Assert.Contains("avg_frame_rate=50/1", spuren[0]);
        Assert.Equal(5, spuren.Length);
        void Spur(int i, string codec, int kanaele, string sprache, int vorgabe)
        {
            Assert.Contains($"codec_name={codec}|channels={kanaele}|", spuren[i]);
            Assert.Contains($"default={vorgabe}", spuren[i]);
            Assert.Contains($"language={sprache}", spuren[i]);
        }
        Spur(1, "aac", 2, "ger", 1);
        Spur(2, "ac3", 6, "ger", 0);
        Spur(3, "aac", 2, "eng", 0);
        Spur(4, "alac", 2, "eng", 0);

        text = Schreibe(film, e => (e.Mp4FluessigeBewegung, e.Mp4Originalton) = (false, false));
        Assert.Contains("avg_frame_rate=25/1", text);
        Assert.DoesNotContain("ac3", text);
        Assert.Contains("codec_name=aac|channels=6", text);
    }

    [Theory]
    [InlineData("testsrc2=s=720x576:r=25")]
    [InlineData("testsrc2=s=720x576:r=25,gblur=1")]
    [InlineData("testsrc2=s=1600x480:r=24000/1001,gblur=2,crop=720:480:'200+150*sin(t*2)':0,telecine")]
    public void KinofilmeBehaltenIhreBilder(string bild)
    {
        // Gekennzeichnet sind sie trotzdem als Halbbilder.
        var (inhalt, titel) = Film(bild, "-flags", "+ilme+ildct", "-top", "1");
        Assert.False(new Filmdatei(new(), Format.Mp4, "ffmpeg").HatHalbbilder(inhalt, titel, CancellationToken.None));
    }

    [Fact]
    public void ProbenBleibenInDenZellen()
    {
        (long, long)[] zellen = [(10, 19), (100, 104), (200, 299)];
        Assert.Equal([(18, 19), (100, 104), (200, 202)], Filmdatei.Ausschnitt(zellen, 8, 10));
        Assert.Equal([(290, 299)], Filmdatei.Ausschnitt(zellen, 105, 10));
        Assert.Equal([(10, 12)], Filmdatei.Ausschnitt(zellen, 0, 3));
    }
}
