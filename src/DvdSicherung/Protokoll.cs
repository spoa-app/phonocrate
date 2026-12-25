namespace DvdSicherung;

public static class Protokoll
{
    /// <summary>Hängt Zeilen an die Protokolldatei an, falls eine eingestellt ist. Gibt bei Problemen den Fehlertext zurück.</summary>
    public static string? Schreiben(Einstellungen e, params IEnumerable<string> zeilen)
    {
        if (e.Protokolldatei.Trim() == "") return null;
        try
        {
            File.AppendAllLines(Environment.ExpandEnvironmentVariables(e.Protokolldatei), zeilen.Select(z => $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {z}"));
            return null;
        }
        catch (Exception f) when (f is IOException or UnauthorizedAccessException) { return T($"Protokoll nicht schreibbar: {f.Message}"); }
    }
}
