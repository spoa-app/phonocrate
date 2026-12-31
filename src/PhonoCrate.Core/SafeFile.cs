using System.Security.Cryptography;

namespace PhonoCrate.Core;

/// <summary>Ändert Dateien so, dass es zu jedem Zeitpunkt eine heile Fassung gibt, auch wenn mittendrin die Platte voll ist, das Laufwerk verschwindet oder das Programm endet.</summary>
public static class SafeFile
{
    /// <summary>Dateien mit dieser Endung übergeht auch die Sicherung.</summary>
    public const string PartSuffix = ".cdripper-teil";

    /// <summary>Bearbeitet eine Musikdatei an einer Kopie. Erst wenn die Musik darin nachweislich dieselbe ist, tritt die Kopie an die Stelle des Originals.</summary>
    /// <param name="edit">Bekommt den Pfad der Kopie.</param>
    public static void EditMusic(string path, Action<string> edit)
    {
        var copy = Path.Combine(Path.GetTempPath(), $"phonocrate-{Guid.NewGuid():N}{Path.GetExtension(path)}");
        var part = path + PartSuffix;
        try
        {
            File.Copy(path, copy);
            File.SetAttributes(copy, FileAttributes.Normal);
            if (new FileInfo(copy).Length != new FileInfo(path).Length) throw Broken(path);
            var (whole, music, seconds) = (Hash(copy), SourceCleanup.AudioHash(copy), Seconds(copy));
            edit(copy);
            if (Hash(copy) == whole) return;
            // Bei Formaten ohne eigene Prüfsumme muss wenigstens die Länge stimmen.
            if (SourceCleanup.AudioHash(copy) != music || Math.Abs(Seconds(copy) - seconds) > 0.5) throw Broken(path);
            File.Delete(part);
            Importer.CopyVerified(copy, part);
            try { File.SetCreationTimeUtc(part, File.GetCreationTimeUtc(path)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
            Replace(part, path);
        }
        finally { Remove(copy); Remove(part); }
    }

    /// <summary>Schreibt erst daneben und wartet, bis alles auf der Platte ist.</summary>
    public static void Write(string path, byte[] data)
    {
        var part = path + PartSuffix;
        try
        {
            Flush(part, data);
            Replace(part, path);
        }
        finally { Remove(part); }
    }

    public static void Write(string path, string text) => Write(path, new System.Text.UTF8Encoding(false).GetBytes(text));

    /// <summary>Kommt erst zurück, wenn alles auf der Platte ist und nicht nur im Speicher.</summary>
    private static void Flush(string path, byte[] data)
    {
        using var f = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        f.Write(data);
        f.Flush(true);
    }

    internal static void Flush(string path, string text) => Flush(path, new System.Text.UTF8Encoding(false).GetBytes(text));

    private static void Replace(string part, string path)
    {
        try { File.Move(part, path, true); }
        // Solange der Player sie offen hat, lässt sich eine Datei nicht überall ersetzen, aber beiseite legen.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(part) && File.Exists(path) && !new FileInfo(path).IsReadOnly)
        {
            var aside = $"{path}.{Guid.NewGuid():N}{PartSuffix}";
            File.Move(path, aside);
            try { File.Move(part, path); }
            catch { File.Move(aside, path); throw; }
            Remove(aside);
        }
    }

    private static string Hash(string path)
    {
        using var f = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(f));
    }

    private static double Seconds(string path) => Tagger.Read(path, TagLib.ReadStyle.Average, f => f.Properties?.Duration.TotalSeconds ?? 0);

    private static void Remove(string file) { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

    private static IOException Broken(string path) => new(T($"Die Musik in {Path.GetFileName(path)} hätte sich beim Schreiben verändert. Die Datei bleibt, wie sie war."));
}
