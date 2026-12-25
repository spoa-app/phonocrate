using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Hält unerwartete Fehler neben den Einstellungen fest, damit sich ihre Ursache später finden lässt.</summary>
public static class ErrorLog
{
    public static string FilePath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, "fehler.log");

    public static void Write(object error)
    {
        try
        {
            if (File.Exists(FilePath) && new FileInfo(FilePath).Length > 1_000_000) File.Move(FilePath, FilePath + ".alt", true);
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  PhonoCrate {OnlineData.Version}{Environment.NewLine}{error}{Environment.NewLine}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
