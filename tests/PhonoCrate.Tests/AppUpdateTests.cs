using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using PhonoCrate.Core;
using Xunit;

namespace PhonoCrate.Tests;

public sealed class AppUpdateTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("update").FullName;
    private string Exe => Path.Combine(_dir, "PhonoCrate.exe");
    public AppUpdateTests() => File.WriteAllText(Exe, "alt");
    public void Dispose() => Directory.Delete(_dir, true);

    private const string Asset = "https://api.github.com/repos/spoa-app/phonocrate/releases/assets/7";

    private sealed class GitHub(byte[] file, string? hash = null, string url = Asset, HttpStatusCode code = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken ct)
        {
            HttpContent content = r.RequestUri!.AbsolutePath.EndsWith("/latest")
                ? new StringContent($$"""{ "tag_name": "v0.10.0", "body": "- Neu: Dies\n", "assets": [ { "name": "PhonoCrate-0.10.0-win-x64.zip", "url": "{{url}}", "size": {{file.Length}}, "digest": "sha256:{{hash ?? Convert.ToHexStringLower(SHA256.HashData(file))}}" } ] }""")
                : new ByteArrayContent(file);
            return Task.FromResult(new HttpResponseMessage(code) { Content = content });
        }
    }

    private static byte[] Package(params string[] names)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create))
            foreach (var n in names)
                using (var w = new StreamWriter(zip.CreateEntry("PhonoCrate/" + n).Open())) w.Write("neu");
        return ms.ToArray();
    }

    [Fact]
    public async Task TauschtDasProgrammAusUndRäumtAuf()
    {
        var server = new GitHub(Package("PhonoCrate.exe", "Changelog.md"));
        using var http = new HttpClient(server);
        var update = new AppUpdate(http);
        Assert.Null(await update.FindNewerAsync("0.10.0"));
        Assert.Null(await update.FindNewerAsync("1.0.0"));
        var release = (await update.FindNewerAsync("0.9.0"))!; // 0.10 ist neuer als 0.9.
        Assert.Equal((new Version(0, 10, 0), "- Neu: Dies"), (release.Version, release.Notes));
        await update.InstallAsync(release, Exe);
        Assert.Equal(("neu", "alt", "neu"), (File.ReadAllText(Exe), File.ReadAllText(Path.Combine(_dir, "PhonoCrate.alt.exe")), File.ReadAllText(Path.Combine(_dir, "Changelog.md"))));
        await AppUpdate.CleanUpAsync(Exe);
        Assert.Equal(["Changelog.md", "PhonoCrate.exe"], Directory.GetFiles(_dir).Select(Path.GetFileName).Order());
    }

    [Theory]
    [InlineData("hash", "beschädigt")]
    [InlineData("adresse", "unerwartet")]
    [InlineData("leer", "fehlt das Programm")]
    public async Task FehlerLassenDasProgrammStehen(string fault, string message)
    {
        var server = new GitHub(Package(fault == "leer" ? "x.txt" : "PhonoCrate.exe"), fault == "hash" ? "00" : null, fault == "adresse" ? "https://example.org/x" : Asset);
        using var http = new HttpClient(server);
        var update = new AppUpdate(http);
        var release = (await update.FindNewerAsync("0.9.0"))!;
        Assert.Contains(message, (await Assert.ThrowsAsync<IOException>(() => update.InstallAsync(release, Exe))).Message);
        Assert.Equal("alt", File.ReadAllText(Assert.Single(Directory.GetFiles(_dir))));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "noch keine")]
    [InlineData(HttpStatusCode.Forbidden, "später")]
    public async Task ErklärtFehlschläge(HttpStatusCode code, string message)
    {
        using var http = new HttpClient(new GitHub([], code: code));
        Assert.Contains(message, (await Assert.ThrowsAsync<IOException>(() => new AppUpdate(http).FindNewerAsync("0.9.0"))).Message);
    }

    /// <summary>Wer von „CD-Ripper“ kommt, behält den Dateinamen, damit Verknüpfungen weiter stimmen.</summary>
    [Fact]
    public async Task TauschtAuchDieExeMitAltemNamen()
    {
        var exe = Path.Combine(_dir, "CD-Ripper.exe");
        File.Move(Exe, exe);
        using var http = new HttpClient(new GitHub(Package("PhonoCrate.exe", "LICENSE.txt", "Lizenzen/LGPL-2.1.txt")));
        var update = new AppUpdate(http);
        await update.InstallAsync((await update.FindNewerAsync("0.9.0"))!, exe);
        await AppUpdate.CleanUpAsync(exe);
        Assert.Equal("neu", File.ReadAllText(exe));
        Assert.Equal(["CD-Ripper.exe", "LICENSE.txt", "Lizenzen/LGPL-2.1.txt"], Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_dir, f).Replace('\\', '/')).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AlteOrdnerWerdenWeiterBenutzt()
    {
        string Pick() => Path.GetFileName(Folders.Pick(_dir, "PhonoCrate", "CdRipper"));
        Assert.Equal("PhonoCrate", Pick());
        Directory.CreateDirectory(Path.Combine(_dir, "CdRipper"));
        Assert.Equal("CdRipper", Pick());
        Directory.CreateDirectory(Path.Combine(_dir, "PhonoCrate"));
        Assert.Equal("PhonoCrate", Pick());
    }

    [Fact]
    public void AlteOrdnerBekommenDenNeuenNamen()
    {
        var (old, current) = (Path.Combine(_dir, "CD-Ripper"), Path.Combine(_dir, "PhonoCrate"));
        var file = Path.Combine(old, "Album", "cd-info.json");
        string Now(string path) => Folders.Current(path, [(old, current)]);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "x");
        Assert.Equal(file, Now(file));
        // Ein leerer neuer Ordner ist kein Hindernis.
        Directory.CreateDirectory(current);
        Assert.True(Folders.Rename(old, current));
        Assert.Equal("x", File.ReadAllText(Now(file)));
        Assert.Equal(current, Now(old));
        Assert.Equal(old + " alt", Now(old + " alt"));
        // Liegt unter beiden Namen etwas, bleibt beides unberührt.
        Directory.CreateDirectory(old);
        Assert.False(Folders.Rename(old, current));
        Assert.Equal(file, Now(file));
    }

    /// <summary>GitHub baut die Version nach der Projektdatei. Das Programm muss dieselbe Nummer nennen, sonst bietet es sich selbst als Update an.</summary>
    [Fact]
    public void VersionsnummernStimmenÜberein()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "CHANGELOG.md"))) root = Path.GetDirectoryName(root)!;
        Assert.Contains($"<Version>{OnlineData.Version}</Version>", File.ReadAllText(Path.Combine(root, "src/PhonoCrate.App/PhonoCrate.App.csproj")));
        Assert.Equal(OnlineData.Version, Regex.Match(File.ReadAllText(Path.Combine(root, "CHANGELOG.md")), @"^## (\S+)", RegexOptions.Multiline).Groups[1].Value);
        Assert.StartsWith($"# PhonoCrate {OnlineData.Version}", File.ReadAllText(Path.Combine(root, "LIESMICH.md")));
    }
}
