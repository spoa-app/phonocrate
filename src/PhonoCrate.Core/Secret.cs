using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>Verschlüsselt Zugangsschlüssel für die Einstellungsdatei. Windows bindet sie an das Benutzerkonto, auf einem anderen PC sind sie neu einzutragen.</summary>
internal static class Secret
{
    public static string? Close(string text)
    {
        if (text == "") return null;
        var data = Encoding.UTF8.GetBytes(text);
        return Convert.ToBase64String(OperatingSystem.IsWindows() ? ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser) : data);
    }

    public static string Open(string? stored)
    {
        if (string.IsNullOrEmpty(stored)) return "";
        try
        {
            var data = Convert.FromBase64String(stored);
            return Encoding.UTF8.GetString(OperatingSystem.IsWindows() ? ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser) : data);
        }
        catch (Exception e) when (e is FormatException or CryptographicException) { return ""; }
    }
}
