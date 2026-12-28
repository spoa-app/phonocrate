using System.Runtime.InteropServices;

namespace PhonoCrate.App;

/// <summary>Die Fassung aus dem Microsoft Store, siehe Store/. Windows installiert, aktualisiert und entfernt sie selbst.</summary>
public static class StorePackage
{
    private const int NoPackage = 15700;

    /// <summary>Das Programm läuft aus einem Windows-Paket.</summary>
    public static bool Active { get; } = OperatingSystem.IsWindows() && HasPackage();

    private static bool HasPackage()
    {
        uint length = 0;
        return GetCurrentPackageFullName(ref length, 0) != NoPackage;
    }

    [DllImport("kernel32.dll")]
    private static extern int GetCurrentPackageFullName(ref uint length, nint name);
}
