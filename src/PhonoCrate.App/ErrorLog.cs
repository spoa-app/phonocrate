using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Hält unerwartete Fehler neben den Einstellungen fest, damit sich ihre Ursache später finden lässt.</summary>
public static class ErrorLog
{
    public static string FilePath => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, "fehler.log");

    public static void Write(object error)
    {
        var text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  PhonoCrate {OnlineData.Version}{Environment.NewLine}{error}{Environment.NewLine}{Environment.NewLine}";
        Append(FilePath, text, 1_000_000);
    }

    /// <summary>Hängt an ein Protokoll an, ohne das Programm je aufzuhalten.</summary>
    public static void Append(string path, string text, long limit)
    {
        try
        {
            Patience.Run(path, () =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                if (File.Exists(path) && new FileInfo(path).Length > limit) File.Move(path, path + ".alt", true);
                File.AppendAllText(path, text);
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
