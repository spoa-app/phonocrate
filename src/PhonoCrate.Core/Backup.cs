using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PhonoCrate.Core;

public enum BackupAction { New, Changed, Removed, Renamed }

public sealed class BackupStep(BackupAction action, string path, long size)
{
    public BackupAction Action => action;
    /// <summary>Pfad unterhalb der Sammlung, mit Schrägstrichen.</summary>
    public string Path => path;
    public long Size => size;
    /// <summary>Unter diesem Pfad liegt dieselbe Datei schon am Ziel, nur mit altem Namen.</summary>
    public string From { get; init; } = "";
    public string Error { get; set; } = "";
}

public sealed class BackupPlan
{
    public required List<BackupStep> Steps { get; init; }
    public int Unchanged { get; init; }
    public DateTime? Last { get; init; }
    /// <summary>Etwas Ungewöhnliches, das man vor dem Sichern lesen sollte.</summary>
    public string Warning { get; init; } = "";
    public long BytesToCopy => Steps.Where(s => s.Action is BackupAction.New or BackupAction.Changed).Sum(s => s.Size);
}

/// <summary>
/// Hält eine geprüfte Kopie der Sammlung auf einem anderen Datenträger aktuell. In einer Sicherung wird nie etwas gelöscht:
/// Ersetzte und entfallene Dateien wandern dort in den Ordner „Alte Fassungen“.
/// Ein Player würde alte Fassungen mit abspielen. Dort ersetzt und entfernt das Programm deshalb seine eigenen Kopien, fremde Dateien nie.
/// </summary>
/// <param name="player">Nur Musik und Cover übertragen, von jedem Titel die beste Fassung.</param>
public sealed class Backup(string source, string target, bool player = false)
{
    public const string ManifestName = "phonocrate-sicherung.json", OldManifestName = "cd-ripper-sicherung.json";
    public const string DefaultName = "Musik-Sicherung";
    // Keine Konstante, damit T() Texte mit diesem Namen übersetzen kann.
    public static readonly string OldFolder = "Alte Fassungen";
    private const string PartSuffix = SafeFile.PartSuffix;
    private static readonly string[] Skipped = ["@eaDir", "#recycle", "$RECYCLE.BIN", "Thumbs.db", "desktop.ini"];

    private sealed record Entry(long Size, DateTime Modified, string Sha256);

    private sealed class Manifest
    {
        public string Source { get; set; } = "";
        public DateTime? Finished { get; set; }
        public Dictionary<string, Entry> Files { get; set; } = [];
    }

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
    private readonly string _target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
    private string ManifestPath => ManifestIn(_target) ?? Path.Combine(_target, ManifestName);

    /// <summary>Sicherungen aus der Zeit als „CD-Ripper“ behalten ihre Datei.</summary>
    private static string? ManifestIn(string folder) => new[] { ManifestName, OldManifestName }.Select(n => Path.Combine(folder, n)).FirstOrDefault(File.Exists);
    private static bool IsInside(string path) => !path.Contains(':') && !path.Contains('\\') && path.Split('/').All(p => p.Trim(' ', '.') != "");

    /// <summary>Der Platz einer Datei am Ziel, bevor dort etwas geändert wird. Eine Verknüpfung könnte auf einen anderen Datenträger führen.</summary>
    private string ToChange(string path)
    {
        var full = At(_target, path);
        for (var d = Path.GetDirectoryName(full); d != null && d.Length > _target.Length; d = Path.GetDirectoryName(d))
            if (new DirectoryInfo(d) is { Exists: true, LinkTarget: not null }) throw new IOException(T($"{d} ist eine Verknüpfung zu einem anderen Ordner. Dort wird nichts geändert."));
        return full;
    }

    private static bool IsBackup(string folder) => ManifestIn(folder) != null;
    private string At(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Ein gewählter Ordner mit fremdem Inhalt bekommt einen Unterordner, damit sich nichts vermischt.</summary>
    public static string SuggestTarget(string folder) =>
        IsBackup(folder) || Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any() ? folder : Path.Combine(folder, DefaultName);

    /// <summary>Findet eine vorhandene Sicherung. Windows gibt einer Platte beim Anstecken manchmal einen anderen Buchstaben, deshalb wird sie auch auf anderen Laufwerken gesucht.</summary>
    /// <param name="roots">Laufwerke wie „E:\“, ohne Angabe alle angeschlossenen.</param>
    public static string? Locate(string folder, string source, IEnumerable<string>? roots = null)
    {
        try
        {
            if (IsBackup(folder)) return folder;
            if (Path.GetPathRoot(folder) is not { Length: > 0 } root || root.StartsWith(@"\\")) return null;
            roots ??= OperatingSystem.IsWindows() ? DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady).Select(d => d.Name) : [];
            var wanted = Path.TrimEndingDirectorySeparator(Path.GetFullPath(source));
            return roots.Select(r => Path.Combine(r, folder[root.Length..]))
                .FirstOrDefault(f => IsBackup(f) && new Backup(source, f).Load().Source.Equals(wanted, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }

    /// <summary>Wann diese Sicherung zuletzt vollständig war.</summary>
    public static DateTime? LastFinished(string target)
    {
        try { return new Backup(target, target).Load().Finished; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Vergleicht Sammlung und Sicherung, ohne etwas zu ändern.</summary>
    public BackupPlan Scan(CancellationToken ct = default)
    {
        Check();
        var known = Load();
        var files = List(_source, ct);
        if (player) files = ForPlayer(files);
        var copies = List(_target, ct);
        if (files.Count == 0) throw new IOException(T($"In {_source} liegen keine Dateien. Es wird nichts übertragen, damit eine vorhandene Kopie erhalten bleibt."));
        var steps = new List<BackupStep>();
        foreach (var (path, file) in files.OrderBy(f => f.Key, StringComparer.CurrentCultureIgnoreCase))
        {
            var there = copies.TryGetValue(path, out var copy);
            if (!there) steps.Add(new(BackupAction.New, path, file.Size));
            else if (!(known.Files.TryGetValue(path, out var e) && e.Sha256 != "" && e.Size == file.Size && e.Modified == file.Modified && copy.Size == file.Size)) steps.Add(new(BackupAction.Changed, path, file.Size));
        }
        var unchanged = files.Count - steps.Count;
        // Nur was diese Sicherung selbst angelegt hat, gilt als entfallen. Fremde Dateien bleiben unberührt.
        var removed = known.Files.Where(f => !files.ContainsKey(f.Key)).Select(f => new BackupStep(BackupAction.Removed, f.Key, f.Value.Size)).ToList();
        // Umbenannte Dateien werden am Ziel ebenfalls umbenannt, statt neu kopiert und alt aufgehoben.
        var gone = removed.Where(r => known.Files[r.Path].Sha256 != "" && copies.TryGetValue(r.Path, out var c) && c.Size == r.Size).ToLookup(r => (r.Size, known.Files[r.Path].Modified, Path.GetExtension(r.Path).ToLowerInvariant()));
        for (var i = 0; i < steps.Count; i++)
            if (steps[i] is { Action: BackupAction.New } s && files[s.Path] is var f && gone[(f.Size, f.Modified, Path.GetExtension(s.Path).ToLowerInvariant())].FirstOrDefault(removed.Contains) is { } old)
            {
                steps[i] = new(BackupAction.Renamed, s.Path, s.Size) { From = old.Path };
                removed.Remove(old);
            }
        steps.AddRange(removed.OrderBy(s => s.Path, StringComparer.CurrentCultureIgnoreCase));

        var warnings = new List<string>();
        if (known.Source != "" && !known.Source.Equals(_source, StringComparison.OrdinalIgnoreCase)) warnings.Add(T($"Diese Kopie gehörte bisher zu {known.Source}."));
        if (removed.Count >= 20 && removed.Count * 10 >= known.Files.Count) warnings.Add(T($"{removed.Count} von {known.Files.Count} gesicherten Dateien gibt es in der Sammlung nicht mehr. Prüfe, ob das stimmt."));
        return new() { Steps = steps, Unchanged = unchanged, Last = known.Finished, Warning = string.Join(' ', warnings) };
    }

    /// <summary>Kopiert Neues und Geändertes, liest jede Kopie zur Kontrolle zurück und legt Altes beiseite.</summary>
    public void Run(BackupPlan plan, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        Check();
        Directory.CreateDirectory(_target);
        long done = 0;
        var total = Math.Max(1, plan.BytesToCopy);
        if (Importer.FreeSpace(_target) is { } free && free < total + (200L << 20))
            throw new IOException(T($"Auf dem Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {total / 1e9:0.0} GB."));
        var known = Load();
        known.Source = _source;
        Save(known);
        var old = Path.Combine(_target, OldFolder, DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
        var saved = Environment.TickCount64;
        try
        {
            foreach (var step in plan.Steps)
            {
                ct.ThrowIfCancellationRequested();
                step.Error = "";
                var before = done;
                try
                {
                    if (step.Action == BackupAction.Removed) Retire(step.Path, old, known);
                    else if (step.Action != BackupAction.Renamed || !Rename(step, known, ct)) Copy(step.Path, old, known, bytes => progress?.Report((step.Path, (before + bytes) / (double)total)), ct);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    step.Error = e.Message;
                    // Ist ein Datenträger weg, scheitert sonst jede weitere Datei einzeln.
                    if (!Directory.Exists(_source)) throw new IOException(T("Die Sammlung ist nicht mehr erreichbar. Die Übertragung wurde angehalten."), e);
                    if (!File.Exists(ManifestPath)) throw new IOException(T("Das Ziel ist nicht mehr erreichbar. Die Übertragung wurde angehalten."), e);
                    if (Importer.FreeSpace(_target) < 20L << 20) throw new IOException(T("Das Ziel ist voll. Die Übertragung wurde angehalten."), e);
                }
                if (step.Action == BackupAction.Renamed && step.Error == "" && known.Files.ContainsKey(step.From)) Retire(step.From, old, known);
                if (step.Action is BackupAction.New or BackupAction.Changed) done += step.Size;
                if (Environment.TickCount64 - saved > 30_000) { Save(known); saved = Environment.TickCount64; }
            }
            if (plan.Steps.All(s => s.Error == "")) known.Finished = DateTime.Now;
        }
        // Auch nach einem Abbruch merken, was schon fertig ist. Ist das Ziel weg, erkennt der nächste Lauf fertige Kopien an ihrem Inhalt.
        finally { if (File.Exists(ManifestPath)) try { Save(known); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>Liest die ganze Sicherung und vergleicht sie mit den gemerkten Prüfsummen. Beschädigtes wird beim nächsten Sichern neu kopiert.</summary>
    public (int Good, List<string> Bad) Verify(IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        if (!File.Exists(ManifestPath)) throw new IOException(T($"In {_target} hat das Programm noch nichts abgelegt."));
        var known = Load();
        long done = 0;
        var total = Math.Max(1, known.Files.Sum(f => f.Value.Size));
        var (good, bad) = (0, new List<string>());
        var buffer = new byte[1 << 20];
        try
        {
            foreach (var (path, entry) in known.Files.ToList())
            {
                var hash = "";
                var before = done;
                try { hash = Hash(At(_target, path), buffer, n => progress?.Report((path, (before + n) / (double)total)), ct); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    if (!File.Exists(ManifestPath)) throw new IOException(T("Das Ziel ist nicht mehr erreichbar. Die Prüfung wurde angehalten."), e);
                }
                done += entry.Size;
                if (entry.Sha256 != "" && hash == entry.Sha256) { good++; continue; }
                bad.Add(path);
                known.Files[path] = entry with { Sha256 = "" };
            }
        }
        finally { if (bad.Count > 0 && File.Exists(ManifestPath)) Save(known); }
        return (good, bad);
    }

    private void Check()
    {
        if (!Directory.Exists(_source)) throw new IOException(T($"Die Sammlung ist nicht erreichbar: {_source}"));
        if (Importer.IsBelow(_target, _source) || Importer.IsBelow(_source, _target)) throw new IOException(T("Sammlung und Ziel dürfen nicht ineinander liegen."));
        if (Path.GetPathRoot(_target) is { Length: > 0 } root && !Directory.Exists(root)) throw new IOException(T($"Das Ziel ist nicht erreichbar: {_target}"));
        if (Directory.Exists(_target) && !File.Exists(ManifestPath) && Directory.EnumerateFileSystemEntries(_target).Any())
            throw new IOException(T($"In {_target} liegen schon andere Dateien. ") + (player
                ? T("Wähle zum Ausprobieren einen leeren Unterordner, oder leere den Ordner, sobald alles daraus in der Sammlung und gesichert ist.")
                : T("Wähle einen leeren Ordner.")));
    }

    private void Copy(string path, string old, Manifest known, Action<long> report, CancellationToken ct)
    {
        var (from, to) = (new FileInfo(SourceOf(path)), ToChange(path));
        var (size, modified) = (from.Length, from.LastWriteTimeUtc);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        var part = to + PartSuffix;
        File.Delete(part);
        try
        {
            long bytes = 0;
            var hash = Importer.CopyVerified(from.FullName, part, n => report(bytes += n), ct);
            from.Refresh();
            if (!from.Exists || from.Length != size || from.LastWriteTimeUtc != modified) throw new IOException(T("Die Datei wurde währenddessen geändert. Übertrage sie noch einmal."));
            try { File.SetLastWriteTimeUtc(part, modified); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            // Nur eine Kopie mit anderem Inhalt ist eine alte Fassung.
            if (File.Exists(to) && (new FileInfo(to).Length != size || Hash(to, new byte[1 << 20], null, ct) != hash))
            {
                if (!player) MoveAside(path, old);
                else if (!known.Files.ContainsKey(path)) throw new IOException(T("Am Ziel liegt schon eine andere Datei mit diesem Namen. Sie bleibt unverändert."));
            }
            File.Move(part, to, true);
            known.Files[path] = new(size, modified, hash);
        }
        catch
        {
            try { File.Delete(part); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }

    /// <summary>Benennt die Kopie um, wenn der Inhalt nachweislich derselbe ist.</summary>
    private bool Rename(BackupStep step, Manifest known, CancellationToken ct)
    {
        var (from, to) = (ToChange(step.From), ToChange(step.Path));
        if (!known.Files.TryGetValue(step.From, out var entry) || !File.Exists(from) || File.Exists(to) || Hash(SourceOf(step.Path), new byte[1 << 20], null, ct) != entry.Sha256) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(from, to);
        known.Files.Remove(step.From);
        known.Files[step.Path] = entry;
        RemoveEmpty(from);
        return true;
    }

    private void Retire(string path, string old, Manifest known)
    {
        if (!Directory.Exists(_source)) throw new IOException(T("Die Sammlung ist nicht erreichbar."));
        // Auf dem Player kann auch eine Datei entfallen, die es in der Sammlung noch gibt, etwa das MP3 zu einem neuen FLAC.
        if (!player && File.Exists(At(_source, path))) return;
        var there = ToChange(path);
        if (File.Exists(there))
            if (player) File.Delete(there);
            else MoveAside(path, old);
        known.Files.Remove(path);
        RemoveEmpty(there);
    }

    private void RemoveEmpty(string file)
    {
        for (var d = Path.GetDirectoryName(file); d != null && d != _target && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
    }

    /// <summary>Musik, Cover und Wiedergabelisten. Liegt ein Titel als FLAC und MP3 vor, gleich im selben Ordner oder in Ordnern je Format, kommt nur FLAC mit.</summary>
    private static Dictionary<string, (long Size, DateTime Modified)> ForPlayer(Dictionary<string, (long Size, DateTime Modified)> files)
    {
        static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();
        static string Song(string path)
        {
            var format = Extension(path)[1..];
            return string.Join('/', Path.ChangeExtension(path, null).Split('/').Where(p => !p.Equals(format, StringComparison.OrdinalIgnoreCase)));
        }
        var lossless = files.Keys.Where(f => Extension(f) == ".flac").Select(Song).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return files.Where(f => !f.Key.StartsWith(Importer.ReplacedFolder + "/", StringComparison.OrdinalIgnoreCase) && Extension(f.Key) is var e && (e is ".flac" or ".jpg" or ".jpeg" or ".png" || IsList(f.Key, Playlists.Extension) || AudioFormats.Stored.Contains(e) && !lossless.Contains(Song(f.Key))))
            .ToDictionary(f => IsList(f.Key, Playlists.Extension) ? Path.ChangeExtension(f.Key, PlayerList) : f.Key, f => f.Value, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Bluesound nennt für Wiedergabelisten nur die Endung M3U. Der Inhalt ist derselbe.</summary>
    private const string PlayerList = ".m3u";
    private static bool IsList(string path, string extension) => path.StartsWith(Playlists.FolderName + "/", StringComparison.OrdinalIgnoreCase) && path.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
    private string SourceOf(string path) => At(_source, player && IsList(path, PlayerList) ? Path.ChangeExtension(path, Playlists.Extension) : path);

    private void MoveAside(string path, string old)
    {
        var to = At(old, path);
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Move(ToChange(path), to);
    }

    /// <summary>Unlesbare Ordner lösen einen Fehler aus. Würden sie übergangen, sähen ihre Dateien wie gelöscht aus.</summary>
    private static Dictionary<string, (long Size, DateTime Modified)> List(string root, CancellationToken ct)
    {
        var result = new Dictionary<string, (long, DateTime)>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(root)) return result;
        var options = new EnumerationOptions { AttributesToSkip = FileAttributes.System, IgnoreInaccessible = false };
        var open = new Stack<DirectoryInfo>([new(root)]);
        while (open.TryPop(out var folder))
            foreach (var e in folder.EnumerateFileSystemInfos("*", options))
            {
                ct.ThrowIfCancellationRequested();
                if (Skipped.Contains(e.Name, StringComparer.OrdinalIgnoreCase) || e.Name.StartsWith(Importer.StagingPrefix) || e.Name.EndsWith(PartSuffix)) continue;
                var path = Path.GetRelativePath(root, e.FullName).Replace(Path.DirectorySeparatorChar, '/');
                if (path == OldFolder || path is ManifestName or OldManifestName) continue;
                if (e is DirectoryInfo d) open.Push(d);
                else if (e is FileInfo f) result[path] = (f.Length, f.LastWriteTimeUtc);
            }
        return result;
    }

    private static string Hash(string file, byte[] buffer, Action<long>? report, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1);
        long bytes = 0;
        int n;
        while ((n = stream.Read(buffer)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            hash.AppendData(buffer, 0, n);
            report?.Invoke(bytes += n);
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private Manifest Load()
    {
        if (!File.Exists(ManifestPath)) return new();
        try
        {
            var m = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(ManifestPath), Json) ?? new();
            // Das Verzeichnis liegt auf einem fremden Datenträger. Es gilt nur für Dateien, die auch dort liegen.
            var files = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, entry) in m.Files ?? []) if (entry != null && IsInside(path)) files.TryAdd(path, entry with { Sha256 = entry.Sha256 ?? "" });
            m.Files = files;
            m.Source = Folders.Current(m.Source ?? "");
            return m;
        }
        // Unlesbar: Das nächste Sichern vergleicht dann alle Inhalte und legt das Verzeichnis neu an.
        catch (JsonException) { return new() { Files = new(StringComparer.OrdinalIgnoreCase) }; }
    }

    private void Save(Manifest m)
    {
        var temp = ManifestPath + PartSuffix;
        File.WriteAllText(temp, JsonSerializer.Serialize(m, Json));
        File.Move(temp, ManifestPath, true);
    }
}
