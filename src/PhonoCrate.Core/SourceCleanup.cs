using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace PhonoCrate.Core;

/// <summary>Was nach dem Übernehmen in den alten Ordnern gelöscht werden kann und was bleibt.</summary>
/// <param name="Files">Die Musik darin ist in der Sammlung angekommen, Byte für Byte.</param>
/// <param name="Kept">Kopierte Dateien, bei denen sich das nicht beweisen ließ, zum Beispiel umgewandelte.</param>
/// <param name="OnNetwork">Kopierte Dateien auf Netzlaufwerken. Dort löscht das Programm nichts.</param>
public sealed record CleanupPlan(IReadOnlyList<(string Path, long Size)> Files, int Kept, int OnNetwork)
{
    public long Size => Files.Sum(f => f.Size);
    public int Folders => Files.Select(f => Path.GetDirectoryName(f.Path)).Distinct(StringComparer.OrdinalIgnoreCase).Count();
}

/// <summary>Löscht alte Dateien erst, wenn die Musik daraus nachweislich in der Sammlung steht.</summary>
public static partial class SourceCleanup
{
    /// <summary>
    /// Liest Quelle und Kopie noch einmal und vergleicht die Prüfsummen der Audiodaten. Tags und Cover dürfen sich unterscheiden, die schreibt das Programm ja neu.
    /// </summary>
    /// <param name="isNetwork">Nur für Tests.</param>
    public static CleanupPlan Check(ImportPlan plan, string root, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default, Func<string, bool>? isNetwork = null)
    {
        isNetwork ??= IsNetwork;
        root = Path.GetFullPath(root);
        var copied = plan.Albums.Where(a => a.State == ImportState.Copied).SelectMany(a => a.ToCopy).DistinctBy(t => Path.GetFullPath(t.Path), StringComparer.OrdinalIgnoreCase).ToList();
        var files = new List<(string, long)>();
        var (kept, network) = (0, 0);
        for (var i = 0; i < copied.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var (from, to) = (Path.GetFullPath(copied[i].Path), Path.Combine(root, copied[i].Target));
            progress?.Report((Path.GetFileName(from), i / (double)copied.Count));
            try
            {
                if (isNetwork(from)) network++;
                // Die Sammlung selbst ist nie eine Quelle zum Aufräumen.
                else if (Importer.IsBelow(from, root) || copied[i].Convert || AudioHash(from, ct) is not { } hash || AudioHash(to, ct) != hash || SameFile(from, to)) kept++;
                else files.Add((from, new FileInfo(from).Length));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { kept++; }
        }
        return new(files, kept, network);
    }

    /// <summary>
    /// Führen zwei Pfade zur selben Datei, etwa über eine Verknüpfung oder eine eigene Freigabe, wäre mit der Quelle auch die Kopie weg.
    /// Eine gesperrte Datei lässt sich über keinen anderen Weg öffnen, das deckt jeden solchen Fall auf.
    /// </summary>
    internal static bool SameFile(string from, string to)
    {
        using var locked = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.None);
        try { using var other = new FileStream(to, FileMode.Open, FileAccess.Read, FileShare.ReadWrite); return false; }
        catch (IOException) { return true; }
    }

    /// <summary>Löscht die geprüften Dateien und danach leere Ordner. Was in den Ordnern sonst noch liegt, bleibt.</summary>
    /// <param name="recycle">Nur für Tests.</param>
    /// <returns>Dateien, die sich nicht löschen ließen.</returns>
    public static List<string> Delete(CleanupPlan plan, Settings settings, CancellationToken ct = default, Func<string, bool>? recycle = null)
    {
        recycle ??= Recycle;
        var failed = new List<string>();
        foreach (var (path, size) in plan.Files)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                // Seit der Prüfung geändert: lieber behalten.
                if (new FileInfo(path) is not { Exists: true } f || f.Length != size || !recycle(path)) failed.Add(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failed.Add(path); }
        }
        foreach (var folder in plan.Files.Select(f => Path.GetDirectoryName(f.Path)!).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try { foreach (var file in OwnRemains(folder, settings)) recycle(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            try { if (Directory.Exists(folder) && Path.GetPathRoot(folder) != folder && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        return failed;
    }

    /// <summary>Was das Programm neben einer gerippten CD angelegt hat, nützt ohne die Musik nichts mehr. In fremden Ordnern ist es leer.</summary>
    internal static List<string> OwnRemains(string folder, Settings settings)
    {
        if (!Directory.Exists(folder)) return [];
        var all = Directory.GetFiles(folder);
        var records = all.Where(f => Path.GetFileName(f).StartsWith("cd-info", StringComparison.OrdinalIgnoreCase) && f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)).ToList();
        if (records.Count == 0 || all.Any(f => AudioFormats.Readable.Contains(Path.GetExtension(f).ToLowerInvariant()))) return [];
        var logs = records.Select(AlbumRecord.LogPathFor).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var covers = settings.CoverFileNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return all.Where(f => records.Contains(f) || logs.Contains(f) || f.EndsWith(Playlists.Extension, StringComparison.OrdinalIgnoreCase)
                              || covers.Contains(Path.GetFileNameWithoutExtension(f)) && Path.GetExtension(f).ToLowerInvariant() is ".jpg" or ".png" or ".gif").ToList();
    }

    // ---- Vergleichen ----

    /// <summary>SHA-256 der Audiodaten ohne Tags. Null bei Formaten, in denen sich beides nicht sicher trennen lässt.</summary>
    public static string? AudioHash(string path, CancellationToken ct = default)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        var range = Path.GetExtension(path).ToLowerInvariant() switch { ".flac" => Flac(f), ".mp3" => Mp3(f), ".m4a" or ".m4b" => Mp4(f), _ => null };
        if (range is not var (start, end) || end - start < 1024) return null;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        f.Position = start;
        for (var left = end - start; left > 0;)
        {
            ct.ThrowIfCancellationRequested();
            var n = f.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (n <= 0) return null;
            hash.AppendData(buffer, 0, n);
            left -= n;
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static byte[]? At(FileStream f, long position, int count)
    {
        if (position < 0 || position + count > f.Length) return null;
        var b = new byte[count];
        f.Position = position;
        f.ReadExactly(b);
        return b;
    }

    private static long AfterId3(FileStream f)
    {
        long start = 0;
        while (At(f, start, 10) is { } h && h.AsSpan().StartsWith("ID3"u8)) start += 10 + ((h[6] & 127) << 21 | (h[7] & 127) << 14 | (h[8] & 127) << 7 | h[9] & 127) + ((h[5] & 0x10) != 0 ? 10 : 0);
        return start;
    }

    /// <summary>Am Ende können APE- und ID3v1-Tags stehen.</summary>
    private static long BeforeTags(FileStream f)
    {
        var end = f.Length;
        if (At(f, end - 128, 3) is { } v1 && v1.AsSpan().SequenceEqual("TAG"u8)) end -= 128;
        if (At(f, end - 32, 32) is { } ape && ape.AsSpan().StartsWith("APETAGEX"u8))
            end -= BinaryPrimitives.ReadUInt32LittleEndian(ape.AsSpan(12)) + ((BinaryPrimitives.ReadUInt32LittleEndian(ape.AsSpan(20)) & 0x80000000) != 0 ? 32 : 0);
        return end;
    }

    private static (long, long)? Mp3(FileStream f)
    {
        var (start, end) = (AfterId3(f), BeforeTags(f));
        // Füllbytes zwischen Tag und Musik gehören nicht zur Musik.
        while (At(f, start, 4096) is { } b)
        {
            var n = b.AsSpan().IndexOfAnyExcept((byte)0);
            if (n >= 0) { start += n; break; }
            start += b.Length;
        }
        return (start, end);
    }

    private static (long, long)? Flac(FileStream f)
    {
        var position = AfterId3(f);
        if (At(f, position, 4) is not { } mark || !mark.AsSpan().SequenceEqual("fLaC"u8)) return null;
        for (position += 4; At(f, position, 4) is { } h;)
        {
            position += 4 + (h[1] << 16 | h[2] << 8 | h[3]);
            if ((h[0] & 0x80) != 0) return (position, BeforeTags(f));
        }
        return null;
    }

    private static (long, long)? Mp4(FileStream f)
    {
        (long, long)? data = null;
        for (long position = 0; At(f, position, 8) is { } h;)
        {
            long size = BinaryPrimitives.ReadUInt32BigEndian(h);
            var head = 8;
            if (size == 1 && At(f, position + 8, 8) is { } wide) (size, head) = (BinaryPrimitives.ReadInt64BigEndian(wide), 16);
            else if (size == 0) size = f.Length - position;
            if (size < head || position + size > f.Length) return null;
            if (h.AsSpan(4).SequenceEqual("mdat"u8))
            {
                if (data != null) return null;
                data = (position + head, position + size);
            }
            position += size;
        }
        return data;
    }

    // ---- Windows ----

    /// <summary>Im Zweifel gilt ein Ordner als Netzlaufwerk, denn dort gibt es meist keinen Papierkorb.</summary>
    public static bool IsNetwork(string path)
    {
        if (!OperatingSystem.IsWindows()) return false;
        try
        {
            if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).DriveType is not (DriveType.Fixed or DriveType.Removable)) return true;
            // Ein Ordner auf C: kann eine Verknüpfung ins Netz sein. Der endgültige Pfad verrät es.
            using var handle = CreateFileW(path, 0, 7, 0, 3, 0x02000000, 0);
            if (handle.IsInvalid) return true;
            var buffer = new char[2048];
            uint length;
            unsafe { fixed (char* p = buffer) length = GetFinalPathNameByHandleW(handle, p, (uint)buffer.Length, 0); }
            return length == 0 || length >= buffer.Length || new string(buffer, 0, (int)length).StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return true; }
    }

    /// <summary>USB-Sticks und Speicherkarten haben keinen Papierkorb.</summary>
    public static bool HasRecycleBin(string path)
    {
        try { return OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(Path.GetFullPath(path))!).DriveType == DriveType.Fixed; }
        catch (ArgumentException) { return false; }
    }

    internal static bool Recycle(string path)
    {
        if (!OperatingSystem.IsWindows()) { File.Delete(path); return true; }
        var from = Marshal.StringToHGlobalUni(path + "\0");
        try
        {
            // FO_DELETE mit Papierkorb, ohne Fenster. Passt eine Datei nicht hinein, fragt Windows vor dem endgültigen Löschen.
            var o = new FileOperation { Function = 3, From = from, Flags = 0x0040 | 0x0010 | 0x0004 | 0x0400 | 0x4000 };
            return SHFileOperationW(ref o) == 0 && o.Aborted == 0 && !File.Exists(path);
        }
        finally { Marshal.FreeHGlobal(from); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileOperation
    {
        public nint Window;
        public uint Function;
        public nint From, To;
        public ushort Flags;
        public int Aborted;
        public nint Mappings, Title;
    }

    [LibraryImport("shell32.dll")] private static partial int SHFileOperationW(ref FileOperation o);
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string path, uint access, uint share, nint security, uint mode, uint flags, nint template);
    [LibraryImport("kernel32.dll")] private static unsafe partial uint GetFinalPathNameByHandleW(Microsoft.Win32.SafeHandles.SafeFileHandle handle, char* path, uint length, uint flags);
}
