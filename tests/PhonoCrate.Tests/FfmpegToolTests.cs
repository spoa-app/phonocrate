using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

/// <summary>Suche und Download von ffmpeg gegen einen nachgestellten Server.</summary>
public sealed class FfmpegToolTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("ffmpegtool").FullName;
    private readonly string _before = FfmpegTool.Folder;
    public FfmpegToolTests() => FfmpegTool.Folder = Path.Combine(_dir, "ffmpeg");
    public void Dispose() { FfmpegTool.Folder = _before; Directory.Delete(_dir, true); }

    private const string Good = "#!/bin/sh\nif [ \"$1\" = -version ]; then echo 'ffmpeg version 9.0.2-essentials_build Copyright'; else printf ' A..... flac x\\n A..... libmp3lame x\\n A..... aac x\\n V..... libx264 x\\n'; fi\n";

    private sealed class Server(string version, byte[] file, string? hash = null, string host = "files.pythonhosted.org") : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            HttpContent content = r.RequestUri!.Host == "pypi.org"
                ? new StringContent($$"""
                    { "info": { "version": "{{version}}" }, "urls": [
                      { "filename": "x-py3-none-macosx_11_0_arm64.whl", "url": "https://{{host}}/falsch", "size": 1, "yanked": false, "digests": { "sha256": "00" } },
                      { "filename": "x-py3-none-manylinux2014_x86_64.whl", "url": "https://{{host}}/x.whl", "size": {{file.Length}}, "yanked": false, "digests": { "sha256": "{{hash ?? Convert.ToHexStringLower(SHA256.HashData(file))}}" } } ] }
                    """)
                : new ByteArrayContent(file);
            return Task.FromResult(new HttpResponseMessage(r.RequestUri.AbsolutePath == "/falsch" ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = content });
        }
    }

    private static byte[] Package(string script)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create))
        {
            using (var w = new StreamWriter(zip.CreateEntry("imageio_ffmpeg/__init__.py").Open())) w.Write("x");
            using (var w = new StreamWriter(zip.CreateEntry("imageio_ffmpeg/binaries/ffmpeg-linux-x86_64-v9.0.2").Open())) w.Write(script);
        }
        return ms.ToArray();
    }

    [Fact]
    public async Task LädtPrüftUndErkenntNeuereFassung()
    {
        using var http = new HttpClient(new Server("1.0", Package(Good)));
        Assert.False(await FfmpegTool.UpdateAvailableAsync(http)); // Ohne eigenes ffmpeg gibt es nichts zu aktualisieren.
        Assert.Equal(FfmpegTool.OwnPath, await FfmpegTool.DownloadAsync(http));
        Assert.Equal("9.0.2", FfmpegTool.Version(FfmpegTool.OwnPath));
        Assert.False(await FfmpegTool.UpdateAvailableAsync(http));
        using var newer = new HttpClient(new Server("1.1", Package(Good)));
        Assert.True(await FfmpegTool.UpdateAvailableAsync(newer));
        await FfmpegTool.DownloadAsync(newer);
        Assert.False(await FfmpegTool.UpdateAvailableAsync(newer));
        Assert.Equal(2, Directory.GetFiles(FfmpegTool.Folder).Length);
    }

    [Theory]
    [InlineData("hash", "beschädigt")]
    [InlineData("host", "unerwartet")]
    [InlineData("kaputt", "startet")]
    [InlineData("kein zip", "")]
    public async Task FehlerLassenDasAlteStehen(string fault, string message)
    {
        using (var http = new HttpClient(new Server("1.0", Package(Good)))) await FfmpegTool.DownloadAsync(http);
        var before = File.ReadAllBytes(FfmpegTool.OwnPath);
        using var bad = new HttpClient(new Server("2.0", fault == "kein zip" ? [1, 2, 3] : Package(fault == "kaputt" ? "#!/bin/sh\nexit 1\n" : Good), fault == "hash" ? "00" : null, fault == "host" ? "example.org" : "files.pythonhosted.org"));
        Assert.Contains(message, (await Assert.ThrowsAnyAsync<IOException>(() => FfmpegTool.DownloadAsync(bad))).Message);
        Assert.Equal(before, File.ReadAllBytes(FfmpegTool.OwnPath));
        Assert.True(await FfmpegTool.UpdateAvailableAsync(bad));
        Assert.Equal(2, Directory.GetFiles(FfmpegTool.Folder).Length);
    }

    [Fact]
    public void EingestellterPfadWirdNichtErsetzt() => Assert.Null(FfmpegTool.Find(Path.Combine(_dir, "gibt-es-nicht")));
}

/// <summary>Rippen in einen Ordner, Sammeln in einem anderen.</summary>
public sealed class TwoFoldersTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("zweiordner").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task GerippteCdWartetBisSieÜbernommenIst()
    {
        var s = new Settings { TargetFolder = Path.Combine(_dir, "rip"), CollectionFolder = Path.Combine(_dir, "nas"), UseMusicBrainz = false, UseGnuDb = false, DownloadCover = false };
        Assert.True(s.HasOwnCollection);
        Assert.Equal("", s.CheckFolders());
        var album = OnlineData.ParseMusicBrainz(Demo.MusicBrainzAnswer(), Demo.Toc, "DE")[0];
        await new Ripper(new SimulatedDrive(Demo.Toc), Demo.Toc, s).RunAsync(album, [1, 2, 3, 4], null, null, default);
        var (ripped, collection) = (Collection.Scan(s.EffectiveTargetFolder), Collection.Scan(s.EffectiveCollectionFolder));
        Assert.Single(collection.MissingFrom(ripped));
        var target = s.ForCollection();
        using var http = OnlineData.CreateClient(new Demo.Handler());
        var importer = new Importer(new OnlineData(http, () => target), target);
        await importer.CopyAsync(await importer.ScanAsync([s.EffectiveTargetFolder], collection, false), _ => { });
        collection = Collection.Scan(s.EffectiveCollectionFolder);
        Assert.Empty(collection.MissingFrom(ripped));
        var item = Assert.Single(collection.Items);
        Assert.True(s.IsInCollection(item.RecordPath));
        Assert.False(s.IsInCollection(ripped.Items[0].RecordPath));
        Assert.True(File.Exists(ripped.Items[0].RecordPath));
        // Eine Umbenennung in der Sammlung bleibt in der Sammlung.
        album.Title = "Anders";
        Assert.StartsWith(s.EffectiveCollectionFolder, Retagger.Run(item.RecordPath, album, null, target));
    }

    [Fact]
    public void OrdnerDürfenNichtIneinanderLiegen()
    {
        var s = new Settings { TargetFolder = Path.Combine(_dir, "Musik") };
        Assert.False(s.HasOwnCollection);
        Assert.Equal(("", s.EffectiveTargetFolder), (s.CheckFolders(), s.EffectiveCollectionFolder));
        s.CollectionFolder = s.TargetFolder + Path.DirectorySeparatorChar;
        Assert.False(s.HasOwnCollection);
        Assert.Equal("", s.CheckFolders());
        s.CollectionFolder = Path.Combine(s.TargetFolder, "Sammlung");
        Assert.NotEqual("", s.CheckFolders());
        s.CollectionFolder = _dir;
        Assert.NotEqual("", s.CheckFolders());
        s.CollectionFolder = Path.Combine(_dir, "Musik 2");
        Assert.Equal("", s.CheckFolders());
    }
}
