using System.Runtime.InteropServices;

namespace PhonoCrate.Core;

/// <summary>Solange das gilt, geht Windows nicht von selbst in den Ruhezustand. Gilt für den Faden, der es anlegt und entsorgt.</summary>
public sealed partial class Awake : IDisposable
{
    private const uint Continuous = 0x80000000, System = 1;
    public Awake() => Set(Continuous | System);
    public void Dispose() => Set(Continuous);

    private static void Set(uint state) { if (OperatingSystem.IsWindows()) _ = SetThreadExecutionState(state); }
    [LibraryImport("kernel32.dll")] private static partial uint SetThreadExecutionState(uint state);
}
