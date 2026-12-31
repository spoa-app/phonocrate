using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public class BackupTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-sicherung").FullName;
    private string Source => Path.Combine(_dir, "Sammlung");
    private string Target => Path.Combine(_dir, "Platte", "Sicherung");
    private Backup Create() => new(Source, Target);

    private void Write(string path, string text)
    {
        var file = Path.Combine(Source, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private static string[] Files(string root) => Directory.GetFiles(root, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(root, f)).Order(StringComparer.Ordinal).ToArray();
    private BackupPlan RunOnce() { var p = Create().Scan(); Create().Run(p); return p; }
    private string[] Old() => Files(Path.Combine(Target, Backup.OldFolder)).Select(f => f[(f.IndexOf('/') + 1)..]).ToArray();

    [Fact]
    public void SicherungFolgtDerSammlungUndBehältAltes()
    {
        Write("ABBA/Gold (1992)/01 - Dancing Queen.flac", "eins");
        Write("ABBA/Gold (1992)/02 - Müßig.flac", "zwei");
        Write("...And Justice/01.mp3", "drei");
        Write(".cdripper-import-x/rest.flac", "halb");
        var first = RunOnce();
        Assert.Equal((3, 12L), (first.Steps.Count, first.BytesToCopy));
        Assert.Equal(["...And Justice/01.mp3", "ABBA/Gold (1992)/01 - Dancing Queen.flac", "ABBA/Gold (1992)/02 - Müßig.flac", Backup.ManifestName], Files(Target));
        var again = Create().Scan();
        Assert.Empty(again.Steps);
        Assert.Equal(3, again.Unchanged);
        Assert.NotNull(again.Last);

        Write("ABBA/Gold (1992)/01 - Dancing Queen.flac", "neue Tags");
        File.Delete(Path.Combine(Source, "...And Justice/01.mp3"));
        Write("Falco/01.flac", "vier");
        File.WriteAllText(Path.Combine(Target, "eigene Notiz.txt"), "fremd");
        var second = RunOnce();
        Assert.Equal([BackupAction.Changed, BackupAction.New, BackupAction.Removed], second.Steps.Select(s => s.Action));
        Assert.Equal(["...And Justice/01.mp3", "ABBA/Gold (1992)/01 - Dancing Queen.flac"], Old());
        Assert.False(Directory.Exists(Path.Combine(Target, "...And Justice")));
        Assert.Equal("neue Tags", File.ReadAllText(Path.Combine(Target, "ABBA/Gold (1992)/01 - Dancing Queen.flac")));
        Assert.Equal("fremd", File.ReadAllText(Path.Combine(Target, "eigene Notiz.txt")));
        Assert.Empty(Create().Scan().Steps);
    }

    [Fact]
    public void UmbenanntesWirdNichtNeuKopiert()
    {
        for (var i = 1; i <= 30; i++) Write($"A/{100 + i}.flac", $"Lied {i:00}");
        RunOnce();
        Directory.CreateDirectory(Path.Combine(Source, "A/CD 1"));
        for (var i = 1; i <= 30; i++) File.Move(Path.Combine(Source, $"A/{100 + i}.flac"), Path.Combine(Source, $"A/CD 1/{i:00}.flac"));
        // Gleich groß und gleich alt, aber anderer Inhalt.
        var time = File.GetLastWriteTimeUtc(Path.Combine(Source, "A/CD 1/30.flac"));
        File.WriteAllText(Path.Combine(Source, "A/CD 1/30.flac"), "Lied XX");
        File.SetLastWriteTimeUtc(Path.Combine(Source, "A/CD 1/30.flac"), time);
        var plan = RunOnce();
        // Kein Hinweis auf 30 fehlende Dateien, denn es fehlt keine.
        Assert.Equal((30, 30, 0L, ""), (plan.Steps.Count, plan.Steps.Count(s => s.Action == BackupAction.Renamed), plan.BytesToCopy, plan.Warning));
        Assert.Equal(["A/130.flac"], Old());
        for (var i = 1; i <= 30; i++) Assert.Equal(File.ReadAllText(Path.Combine(Source, $"A/CD 1/{i:00}.flac")), File.ReadAllText(Path.Combine(Target, $"A/CD 1/{i:00}.flac")));
        Assert.Empty(Create().Scan().Steps);
        Assert.Empty(Create().Verify().Bad);
    }

    [Fact]
    public void SicherungAusDerZeitAlsCdRipperLäuftWeiter()
    {
        Write("a/1.flac", "1111");
        RunOnce();
        var old = Path.Combine(Target, "cd-ripper-sicherung.json");
        File.Move(Path.Combine(Target, Backup.ManifestName), old);
        Assert.Equal(Target, Backup.SuggestTarget(Target));
        Assert.Empty(Create().Scan().Steps);
        Write("a/2.flac", "2222");
        RunOnce();
        Assert.Equal(["a/1.flac", "a/2.flac", "cd-ripper-sicherung.json"], Files(Target));
        Assert.Equal(2, Create().Verify().Good);
    }

    [Fact]
    public void PrüfungFindetSchädenUndDasNächsteSichernBehebtSie()
    {
        Write("a/1.flac", "1111");
        Write("a/2.flac", "2222");
        Write("a/3.flac", "3333");
        RunOnce();
        Assert.Equal(3, Create().Verify().Good);
        var broken = Path.Combine(Target, "a/2.flac");
        var time = File.GetLastWriteTimeUtc(broken);
        File.WriteAllText(broken, "2x22");
        File.SetLastWriteTimeUtc(broken, time);
        File.Delete(Path.Combine(Target, "a/3.flac"));
        var (good, bad) = Create().Verify();
        Assert.Equal(1, good);
        Assert.Equal(["a/2.flac", "a/3.flac"], bad.Order());
        RunOnce();
        Assert.Equal((3, 0), (Create().Verify().Good, Create().Verify().Bad.Count));
        Assert.Equal(["a/2.flac"], Old());
    }

    [Fact]
    public void AbgebrocheneSicherungGehtWeiter()
    {
        for (var i = 0; i < 5; i++) Write($"a/{i}.flac", $"Titel {i}");
        using var stop = new CancellationTokenSource();
        var plan = Create().Scan();
        Assert.Throws<OperationCanceledException>(() => Create().Run(plan, new Stop(stop, "a/2.flac"), stop.Token));
        Assert.DoesNotContain(Files(Target), f => f.EndsWith("teil"));
        var rest = Create().Scan();
        Assert.InRange(rest.Steps.Count, 2, 3);
        Assert.Null(rest.Last);

        // Verzeichnis verloren: Vorhandene Kopien gelten nach dem Vergleich des Inhalts wieder, ohne alte Fassungen anzulegen.
        File.WriteAllText(Path.Combine(Target, Backup.ManifestName), "{ kaputt");
        RunOnce();
        Assert.False(Directory.Exists(Path.Combine(Target, Backup.OldFolder)));
        Assert.Equal(5, Create().Verify().Good);
    }

    private sealed class Stop(CancellationTokenSource source, string at) : IProgress<(string Text, double Fraction)>
    {
        public void Report((string Text, double Fraction) value) { if (value.Text == at) source.Cancel(); }
    }

    [Fact]
    public void GefährlicheFälleWerdenAbgelehnt()
    {
        Write("a/1.flac", "1");
        Directory.CreateDirectory(Target);
        File.WriteAllText(Path.Combine(Target, "Urlaub.jpg"), "fremd");
        Assert.Contains("andere Dateien", Assert.Throws<IOException>(() => Create().Scan()).Message);
        Assert.Equal(Path.Combine(Target, Backup.DefaultName), Backup.SuggestTarget(Target));
        Assert.Throws<IOException>(() => new Backup(Source, Path.Combine(Source, "x")).Scan());
        Assert.Throws<IOException>(() => new Backup(Path.Combine(Source, "a"), Source).Scan());
        File.Delete(Path.Combine(Target, "Urlaub.jpg"));
        for (var i = 0; i < 40; i++) Write($"b/{i}.flac", $"{i}");
        RunOnce();

        // Die Sammlung ist plötzlich fast leer, dann ganz leer, dann weg.
        Directory.Delete(Path.Combine(Source, "b"), true);
        Assert.Contains("40 von 41", Create().Scan().Warning);
        var plan = Create().Scan();
        File.Delete(Path.Combine(Source, "a/1.flac"));
        Assert.Throws<IOException>(() => Create().Scan());
        Directory.Delete(Source, true);
        Assert.Throws<IOException>(() => Create().Scan());
        Assert.Throws<IOException>(() => Create().Run(plan));
        Assert.Equal(42, Files(Target).Length);
    }

    [Fact]
    public void EinzelneFehlerHaltenDenRestNichtAuf()
    {
        Write("a/1.flac", "1");
        Write("a/2.flac", "2");
        var plan = Create().Scan();
        File.Delete(Path.Combine(Source, "a/1.flac"));
        Create().Run(plan);
        Assert.Single(plan.Steps, s => s.Error != "");
        Assert.True(File.Exists(Path.Combine(Target, "a/2.flac")));
        Assert.Null(Create().Scan().Last);
    }
}

public class PlayerTests
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonocrate-player").FullName;
    private string Source => Path.Combine(_dir, "Sammlung");
    private string Target => Path.Combine(_dir, "Vault");
    private Backup Create() => new(Source, Target, true);
    private void Write(string path, string text)
    {
        var file = Path.Combine(Source, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }
    private string[] Files() => Directory.GetFiles(Target, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Target, f)).Where(f => f != Backup.ManifestName).Order(StringComparer.Ordinal).ToArray();
    private BackupPlan RunOnce() { var p = Create().Scan(); Create().Run(p); return p; }

    [Fact]
    public void PlayerBekommtNurMusikInDerBestenFassung()
    {
        Write("A/X/01 - a.b.flac", "f");
        Write("A/X/01 - a.b.mp3", "m");
        Write("A/X/02 - nur mp3.mp3", "m");
        Write("A/X/03 - alt.m4a", "a");
        Write("A/X/cover.jpg", "c");
        Write("A/X/cd-info.json", "{}");
        Write("PhonoCrate-Protokolle/x.csv", "x");
        Write("FLAC/B/01.flac", "f");
        Write("MP3/B/01.mp3", "m");
        RunOnce();
        Assert.Equal(["A/X/01 - a.b.flac", "A/X/02 - nur mp3.mp3", "A/X/03 - alt.m4a", "A/X/cover.jpg", "FLAC/B/01.flac"], Files());
    }

    [Fact]
    public void PlayerBehältKeineAltenFassungenAberFremdeDateien()
    {
        Write("A/01.mp3", "m");
        Write("A/02.mp3", "m");
        Write("B/01.flac", "b");
        RunOnce();
        // Neue Tags, ein FLAC statt des MP3, ein Album weg, dazu eine fremde Datei mit demselben Namen wie ein neuer Titel.
        Write("A/02.mp3", "neue Tags");
        Write("A/01.flac", "f");
        Directory.Delete(Path.Combine(Source, "B"), true);
        Write("C/01.flac", "unser");
        Directory.CreateDirectory(Path.Combine(Target, "C"));
        File.WriteAllText(Path.Combine(Target, "C/01.flac"), "fremd");
        File.WriteAllText(Path.Combine(Target, "eigenes.flac"), "fremd");
        var plan = RunOnce();
        Assert.Equal(["C/01.flac"], plan.Steps.Where(s => s.Error != "").Select(s => s.Path));
        Assert.Equal(["A/01.flac", "A/02.mp3", "C/01.flac", "eigenes.flac"], Files());
        Assert.Equal("neue Tags", File.ReadAllText(Path.Combine(Target, "A/02.mp3")));
        Assert.Equal("fremd", File.ReadAllText(Path.Combine(Target, "C/01.flac")));
        // Die Sammlung selbst bleibt unberührt.
        Assert.True(File.Exists(Path.Combine(Source, "A/01.mp3")));
    }

    [Fact]
    public void VollerPlayerWirdNichtAngefasst()
    {
        Write("A/01.flac", "f");
        Directory.CreateDirectory(Target);
        File.WriteAllText(Path.Combine(Target, "alt.flac"), "alt");
        Assert.Contains("leere den Ordner", Assert.Throws<IOException>(() => Create().Scan()).Message);
        Assert.Equal(["alt.flac"], Files());
    }
}
