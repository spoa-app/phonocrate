using PhonoCrate.Core;

namespace PhonoCrate.Tests;

public sealed class AutoBackupTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("autosicherung").FullName;
    private readonly Settings _s;
    private readonly AutoBackup _auto;
    private readonly DateTime _now = DateTime.Now;
    public void Dispose() => Directory.Delete(_dir, true);

    public AutoBackupTests()
    {
        _s = new Settings { TargetFolder = Path.Combine(_dir, "Sammlung"), BackupFolder = Path.Combine(_dir, "Platte", "Sicherung"), BackupRhythm = BackupRhythm.Weekly };
        _auto = new AutoBackup(() => _s);
        for (var i = 0; i < 30; i++) Write($"a/{i}.flac");
    }

    private void Write(string path)
    {
        var file = Path.Combine(_s.TargetFolder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, path);
    }

    private void First()
    {
        var b = new Backup(_s.TargetFolder, _s.BackupFolder);
        b.Run(b.Scan());
        _s.LastBackup = Backup.LastFinished(_s.BackupFolder);
    }

    private AutoBackupState Check(double days) => _auto.Check(_now.AddDays(days)).State;
    private bool Copied(string path) => File.Exists(Path.Combine(_s.BackupFolder, path));
    private void Unplug() => Directory.Move(Path.Combine(_dir, "Platte"), Path.Combine(_dir, "weg"));
    private void Plug() => Directory.Move(Path.Combine(_dir, "weg"), Path.Combine(_dir, "Platte"));

    [Theory]
    [InlineData(BackupRhythm.Daily, 0, "2026-12-25 23:00", "2026-12-26 00:00", true)]
    [InlineData(BackupRhythm.Daily, 20, "2026-12-25 23:00", "2026-12-26 19:59", false)]
    [InlineData(BackupRhythm.Daily, 20, "2026-12-25 23:00", "2026-12-26 20:00", true)]
    [InlineData(BackupRhythm.Weekly, 0, "2026-12-25 23:00", "2026-12-31 23:59", false)]
    [InlineData(BackupRhythm.Weekly, 0, "2026-12-25 23:00", "2027-01-01 00:00", true)]
    [InlineData(BackupRhythm.Monthly, 0, "2027-01-31 08:00", "2027-02-27 23:00", false)]
    [InlineData(BackupRhythm.Monthly, 0, "2027-01-31 08:00", "2027-02-28 00:00", true)]
    public void Zeitplan(BackupRhythm rhythm, int hour, string last, string now, bool due) =>
        Assert.Equal(due, AutoBackup.IsDue(rhythm, hour, DateTime.Parse(last), DateTime.Parse(now)));

    [Fact]
    public void OhneErsteSicherungPassiertNichts()
    {
        Directory.CreateDirectory(_s.BackupFolder);
        Assert.Equal(AutoBackupState.NeedsFirst, Check(0));
        Assert.Equal(AutoBackupState.Idle, Check(0.5));
        Assert.Empty(Directory.GetFileSystemEntries(_s.BackupFolder));
        _s.BackupFolder = "";
        Assert.Equal(AutoBackupState.Idle, Check(3));
    }

    [Fact]
    public void HoltNachSobaldDiePlatteKommtUndErinnert()
    {
        First();
        Write("b/neu.flac");
        Assert.Equal(AutoBackupState.Idle, Check(1));
        Unplug();
        Assert.Equal(AutoBackupState.Idle, Check(8));
        Assert.Equal(AutoBackupState.Overdue, Check(15));
        Assert.Equal(AutoBackupState.Idle, Check(15.5));
        Plug();
        var r = _auto.Check(_now.AddDays(15.6));
        Assert.Equal((AutoBackupState.Done, "1 Datei gesichert und geprüft."), (r.State, r.Text));
        Assert.NotNull(r.Finished);
        Assert.True(Copied("b/neu.flac"));
    }

    [Fact]
    public void BeimAnsteckenGenauEinmal()
    {
        First();
        _s.BackupRhythm = BackupRhythm.OnConnect;
        Write("b/neu.flac");
        Assert.Equal(AutoBackupState.Idle, Check(0)); // Gerade erst gesichert.
        Unplug();
        Assert.Equal(AutoBackupState.Idle, Check(1));
        Plug();
        Assert.Equal(AutoBackupState.Done, Check(1.1));
        Assert.True(Copied("b/neu.flac"));
        Assert.Equal(AutoBackupState.Idle, Check(1.2));
    }

    [Fact]
    public void FehltVielWirdErstGefragt()
    {
        First();
        for (var i = 0; i < 25; i++) File.Delete(Path.Combine(_s.TargetFolder, $"a/{i}.flac"));
        Assert.Equal(AutoBackupState.Question, Check(8));
        Assert.True(Copied("a/0.flac"));
        Assert.False(Directory.Exists(Path.Combine(_s.BackupFolder, Backup.OldFolder)));
    }

    [Fact]
    public void NichtErreichbareSammlungLässtDieSicherungInRuhe()
    {
        First();
        Directory.Move(_s.TargetFolder, _s.TargetFolder + "-weg");
        Assert.Equal(AutoBackupState.Idle, Check(8));
        Directory.Move(_s.TargetFolder + "-weg", _s.TargetFolder);
        Assert.Equal(AutoBackupState.Done, Check(8.1));
    }

    [Fact]
    public void AbbruchWartetBisZumNächstenTag()
    {
        First();
        Write("b/neu.flac");
        Assert.ThrowsAny<OperationCanceledException>(() => _auto.Check(_now.AddDays(8), null, new CancellationToken(true)));
        Assert.Equal(AutoBackupState.Idle, Check(8.1));
        Assert.Equal(AutoBackupState.Done, Check(9));
    }

    [Fact]
    public void FindetDiePlatteUnterAnderemBuchstaben()
    {
        First();
        // Unter Linux ist „/“ die einzige Wurzel, deshalb steht der Pfad hier unter zwei nachgestellten Laufwerken.
        var (e, f) = (Path.Combine(_dir, "E"), Path.Combine(_dir, "F"));
        var relative = _s.BackupFolder[1..];
        Directory.CreateDirectory(Path.Combine(e, relative));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(f, relative))!);
        Directory.Move(_s.BackupFolder, Path.Combine(f, relative));
        Assert.Equal(Path.Combine(f, relative), Backup.Locate(_s.BackupFolder, _s.TargetFolder, [e, f]));
        Assert.Null(Backup.Locate(_s.BackupFolder, _s.TargetFolder + "2", [e, f]));
        Assert.Null(Backup.Locate(_s.BackupFolder, _s.TargetFolder, [e]));
    }
}
