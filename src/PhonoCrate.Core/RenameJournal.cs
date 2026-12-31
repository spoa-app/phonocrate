using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>
/// Merkt sich auf der eigenen Festplatte, was beim Umbenennen eines Albums gerade geschieht. Verschwindet mittendrin das Laufwerk
/// oder endet das Programm, stellt <see cref="Restore"/> später den alten Stand her, statt ein halb umbenanntes Album zurückzulassen.
/// </summary>
public sealed class RenameJournal(string file)
{
    public sealed record Step(string From, string To);
    private sealed record Entry(string RecordPath, List<Step> Moves, Dictionary<string, string> Texts);

    private readonly Lock _busy = new();

    /// <summary>Liegt noch etwas Unterbrochenes, dessen Laufwerk fehlt?</summary>
    public bool Waiting => File.Exists(file);

    internal T Guard<T>(string recordPath, IEnumerable<Retagger.FileMove> moves, Func<T> move)
    {
        lock (_busy)
        {
            Begin(recordPath, moves);
            try
            {
                var result = move();
                Done();
                return result;
            }
            catch
            {
                // Gelingt das jetzt nicht, etwa weil das Laufwerk weg ist, wird es später nachgeholt.
                try { Restore(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
                throw;
            }
        }
    }

    public void Begin(string recordPath, IEnumerable<Retagger.FileMove> moves)
    {
        // Angaben und Listen im Ordner werden neu geschrieben oder gelöscht, deshalb ihr alter Inhalt.
        var texts = Directory.GetFiles(Path.GetDirectoryName(recordPath)!, "*.m3u8").Append(recordPath).ToDictionary(f => f, File.ReadAllText);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        SafeFile.Write(file, JsonSerializer.Serialize(new Entry(recordPath, [.. moves.Select(m => new Step(m.From, m.To))], texts)));
    }

    internal void Done() => File.Delete(file);

    /// <summary>Bringt ein unterbrochenes Umbenennen in Ordnung. Ohne Unterbrechung oder solange das Laufwerk fehlt, geschieht nichts.</summary>
    /// <returns>Die cd-info.json des betroffenen Albums, sonst null.</returns>
    public string? Restore()
    {
        // Was gerade läuft, ist nicht unterbrochen.
        if (!_busy.TryEnter()) return null;
        try { return RestoreNow(); }
        finally { _busy.Exit(); }
    }

    private string? RestoreNow()
    {
        if (!File.Exists(file)) return null;
        Entry? e;
        try { e = JsonSerializer.Deserialize<Entry>(File.ReadAllText(file)); }
        catch (JsonException) { e = null; }
        if (e == null || e.Moves.Count == 0) { Done(); return null; }
        var home = Path.GetDirectoryName(e.RecordPath)!;
        // Fehlt das Laufwerk, gibt es weder den alten noch den neuen Ordner.
        var folders = e.Moves.Select(m => Path.GetDirectoryName(m.To)!).Distinct(StringComparer.OrdinalIgnoreCase).Where(Directory.Exists).ToList();
        if (folders.Count == 0 && !Directory.Exists(home)) return null;
        if (IsComplete(e, folders)) { Done(); return null; }

        Directory.CreateDirectory(home);
        foreach (var m in e.Moves)
        {
            if (File.Exists(m.From)) continue;
            var parked = Retagger.Parked(m.To);
            // Tauschen Titel ihre Namen, ist nicht mehr zu erkennen, wer wer war. Dann bleibt die Musik, wo sie ist.
            if (File.Exists(parked)) File.Move(parked, m.From);
            else if (File.Exists(m.To) && !e.Moves.Any(x => x.From.Equals(m.To, StringComparison.OrdinalIgnoreCase))) File.Move(m.To, m.From);
        }
        foreach (var f in folders.Where(f => !f.Equals(home, StringComparison.OrdinalIgnoreCase)))
        {
            foreach (var record in AlbumRecord.FindIn(f).Where(r => Path.GetFileName(r) == Path.GetFileName(e.RecordPath)))
                if (AlbumRecord.Load(record).Tracks.All(t => t.Files.All(x => !File.Exists(Path.Combine(f, x))))) File.Delete(record);
            // Cover und Protokoll waren schon umgezogen, wenn dort sonst nichts liegt.
            if (Directory.GetFileSystemEntries(f).All(x => File.Exists(x) && Path.GetExtension(x).ToLowerInvariant() is ".jpg" or ".png" or ".gif" or ".txt"))
                foreach (var extra in Directory.GetFiles(f))
                    if (Path.Combine(home, Path.GetFileName(extra)) is var back && !File.Exists(back)) File.Move(extra, back);
                    else if (File.ReadAllBytes(extra).AsSpan().SequenceEqual(File.ReadAllBytes(back))) File.Delete(extra);
            for (var d = f; d != null && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
        }
        foreach (var (path, text) in e.Texts) if (!File.Exists(path) || File.ReadAllText(path) != text) File.WriteAllText(path, text);
        Done();
        return e.RecordPath;
    }

    /// <summary>Alles liegt am neuen Platz und ist dort eingetragen.</summary>
    private static bool IsComplete(Entry e, List<string> folders)
    {
        if (e.Moves.Any(m => !File.Exists(m.To))) return false;
        var listed = folders.SelectMany(f => AlbumRecord.FindIn(f).SelectMany(r =>
        {
            try { return AlbumRecord.Load(r).Tracks.SelectMany(t => t.Files).Select(x => Path.Combine(f, x)).ToList(); }
            catch (JsonException) { return []; }
        })).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return e.Moves.All(m => listed.Contains(m.To));
    }
}
