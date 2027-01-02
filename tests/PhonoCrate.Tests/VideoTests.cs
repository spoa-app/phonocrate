using System.Diagnostics;
using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class VideoTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-video").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static string Ffmpeg => FfmpegTool.Find(FfmpegTool.Automatic) ?? throw new InvalidOperationException("ffmpeg fehlt");
    private string Cd => Path.Combine(_dir, "cd");
    private string Album => Path.Combine(_dir, "album");
    private static AlbumInfo Info => new() { Artist = "Wer", Title = "Ein Lied", Year = "2015" };

    private string Make(string name, params string[] codec)
    {
        var path = Path.Combine(Cd, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string[] all = ["-v", "error", "-y", "-f", "lavfi", "-i", "testsrc2=s=320x240:r=25:d=2", "-f", "lavfi", "-i", "sine=d=2", "-shortest", .. codec, path];
        using var p = Process.Start(new ProcessStartInfo(Ffmpeg, all) { RedirectStandardError = true })!;
        var error = p.StandardError.ReadToEnd();
        p.WaitForExit();
        Assert.True(p.ExitCode == 0, error);
        // Auffüllen bis zur Mindestgröße, das stört keinen Player.
        using var f = File.OpenWrite(path);
        if (f.Length < 1_100_000) { f.Position = 1_100_000; f.WriteByte(0); }
        return path;
    }
    private static string About(string file)
    {
        using var p = Process.Start(new ProcessStartInfo(Ffmpeg, ["-hide_banner", "-i", file]) { RedirectStandardError = true })!;
        return p.StandardError.ReadToEnd();
    }

    [Fact]
    public void NurVideosWerdenGefunden()
    {
        Directory.CreateDirectory(Path.Combine(Cd, "data"));
        void Put(string name, int size) => File.WriteAllBytes(Path.Combine(Cd, name), new byte[size]);
        Put("Rihanna.exe", 2_000_000); Put("control.swf", 2_000_000); Put("data/Lied.F4V", 2_000_000); Put("knopf.avi", 5000); Put("autorun.inf", 10);
        var found = Assert.Single(DiscVideos.Find(Cd));
        Assert.Equal(("Lied.F4V", 2_000_000L), (Path.GetFileName(found.Path), found.Size));
        Assert.Equal(["Ein Lied"], DiscVideos.Titles([found], Info));
        Assert.Equal(["Der Clip"], DiscVideos.Titles([found], new() { Title = "Ein Lied", DataTitles = ["Der Clip"] }));
        Assert.Equal(["Lied", "Lied"], DiscVideos.Titles([found, found], Info));
        Assert.Equal(["Lied"], DiscVideos.Titles([found], null));
    }

    [Fact]
    public void FlashVideoWirdOhneVerlustZuMp4()
    {
        var video = new DiscVideo(Make("clip.f4v", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-c:a", "aac", "-f", "f4v"), 1_100_001);
        Directory.CreateDirectory(Album);
        var steps = new List<double>();
        var saved = DiscVideos.Save(video, Album, "Ein/Lied", Info, new Settings { Videos = VideoMode.Both }, Ffmpeg, new Steps(steps));
        Assert.Equal("", saved.Note);
        Assert.Equal(["EinLied [Video].f4v", "EinLied [Video].mp4"], saved.Files.Select(f => Path.GetFileName(f)!.Replace("_", "").Replace("-", "")));
        Assert.Equal(File.ReadAllBytes(video.Path), File.ReadAllBytes(saved.Files[0]));
        var about = About(saved.Files[1]);
        Assert.Contains("h264", about);
        Assert.Matches(@"title\s+: Ein/Lied", about);
        Assert.Matches(@"artist\s+: Wer", about);
        Assert.Equal(2, Directory.GetFiles(Album).Length);
        Assert.True(steps.Count > 1 && steps.Zip(steps.Skip(1)).All(p => p.Second >= p.First) && steps[^1] <= 1);

        // Ein zweites Mal ist nichts zu tun, mit „Umbenennen“ kommt eine zweite Fassung daneben.
        Assert.NotEqual("", DiscVideos.Save(video, Album, "Ein/Lied", Info, new Settings(), Ffmpeg).Note);
        Assert.Equal(2, Directory.GetFiles(Album).Length);
        var second = DiscVideos.Save(video, Album, "Ein/Lied", Info, new Settings { Videos = VideoMode.Original, ExistingFiles = ExistingFiles.Rename }, Ffmpeg);
        Assert.EndsWith(" [Video] (2).f4v", Assert.Single(second.Files));
        Assert.All(Directory.GetFiles(Album), f => Assert.True(DiscVideos.IsOurs(f)));
    }

    [Fact]
    public void AltesMpegWirdUmgewandelt()
    {
        var video = new DiscVideo(Make("clip.mpg", "-c:v", "mpeg1video", "-c:a", "mp2"), 1_100_001);
        Directory.CreateDirectory(Album);
        var saved = DiscVideos.Save(video, Album, "Lied", Info, new Settings { Videos = VideoMode.Mp4 }, Ffmpeg);
        Assert.Equal(["Lied [Video].mp4"], Directory.GetFiles(Album).Select(Path.GetFileName));
        var about = About(saved.Files[0]);
        Assert.True(about.Contains("h264") && about.Contains("aac"), about);
    }

    /// <summary>Was sich nicht umwandeln lässt, geht nicht verloren, und halbe Dateien bleiben nicht liegen.</summary>
    [Fact]
    public void OhneUmwandlungBleibtDasOriginal()
    {
        Directory.CreateDirectory(Cd); Directory.CreateDirectory(Album);
        var path = Path.Combine(Cd, "kaputt.avi");
        File.WriteAllBytes(path, new byte[1_200_000]);
        var video = new DiscVideo(path, 1_200_000);
        foreach (var (mode, tool) in new[] { (VideoMode.Mp4, Ffmpeg), (VideoMode.Both, Ffmpeg), (VideoMode.Mp4, null) })
        {
            var saved = DiscVideos.Save(video, Album, "Lied", Info, new Settings { Videos = mode }, tool);
            Assert.NotEqual("", saved.Note);
            Assert.Equal([Path.Combine(Album, "Lied [Video].avi")], saved.Files);
            Assert.Equal(saved.Files, Directory.GetFiles(Album));
            File.Delete(saved.Files[0]);
        }
        using var stop = new CancellationTokenSource();
        Assert.ThrowsAny<OperationCanceledException>(() => DiscVideos.Save(video, Album, "Lied", Info, new Settings(), Ffmpeg, new Steps([], stop.Cancel), stop.Token));
        Assert.Empty(Directory.GetFiles(Album));
    }

    /// <summary>Beim Umbenennen und beim Übernehmen in die Sammlung bleibt das Video beim Album.</summary>
    [Fact]
    public async Task VideoGehörtZumAlbum()
    {
        var settings = new Settings { TargetFolder = Path.Combine(_dir, "ziel"), WriteMp3 = false };
        var info = AlbumInfo.Unknown(Demo.Toc);
        (info.Artist, info.Title) = ("Wer", "Alt");
        var result = await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, settings).RunAsync(info, [1, 2, 3, 4], null);
        var path = AlbumRecord.PathFor(result.Folders[0], Demo.Toc);
        var file = Path.Combine(result.Folders[0], "Lied [Video].avi");
        File.WriteAllText(file, "x");
        DiscVideos.Add(path, "Lied", [file]);
        DiscVideos.Add(path, "Lied", [file]);
        Assert.Equal("Lied", Assert.Single(AlbumRecord.Load(path).Videos!).Title);

        info.Title = "Neu";
        var now = Retagger.Write(path, info, null, settings)[^1];
        Assert.False(Directory.Exists(result.Folders[0]));
        var moved = Assert.Single(AlbumRecord.Load(now).Videos!).Files;
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(now)!, moved[0])));

        // Fremde Namen in der Datei zeigen nie auf etwas anderes als eigene Videos.
        var record = AlbumRecord.Load(now);
        record.Videos![0].Files = ["../../geheim.txt", "x.mp4", @"C:\a [Video].mp4"];
        record.Save(now);
        Assert.Equal(["a [Video].mp4"], AlbumRecord.Load(now).Videos![0].Files);
    }

    private sealed class Steps(List<double> steps, Action? then = null) : IProgress<double>
    {
        public void Report(double value) { lock (steps) steps.Add(value); then?.Invoke(); }
    }
}
