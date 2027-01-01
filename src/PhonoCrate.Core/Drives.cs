using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace PhonoCrate.Core;

public interface IDiscDrive
{
    string Name { get; }
    /// <summary>Ändert sich bei jedem Einlegen. Null, wenn keine CD bereit ist.</summary>
    uint? MediaState();
    Toc ReadToc();
    /// <summary>Liest Audiosektoren zu je 2352 Byte. sector ist die absolute Position mit 150 Sektoren Vorlauf.</summary>
    void ReadSectors(int sector, int count, Span<byte> target);
    void SetSpeed(int factor);
    void Eject();
}

/// <summary>Zugriff auf ein echtes Laufwerk über die Windows-Schnittstelle. Braucht keine Administratorrechte.</summary>
public sealed unsafe partial class WindowsDrive(string letter) : IDiscDrive, IDisposable
{
    private const uint CheckVerify2 = 0x2D0800, ReadTocCode = 0x24000, RawRead = 0x2403E, SetSpeedCode = 0x24060, EjectMedia = 0x2D4808;
    private const uint GenericRead = 0x80000000;
    private SafeFileHandle? _reader;

    /// <summary>Zum Beispiel "D:".</summary>
    public string Name { get; } = letter.TrimEnd('\\');

    public static IEnumerable<IDiscDrive> FindAll() => !OperatingSystem.IsWindows() ? [] :
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).Select(d => new WindowsDrive(d.Name));

    public uint? MediaState()
    {
        using var h = CreateFileW($@"\\.\{Name}", 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid) return null;
        uint count = 0;
        return DeviceIoControl(h, CheckVerify2, null, 0, &count, 4, out _, 0) ? count : null;
    }

    public Toc ReadToc()
    {
        CloseReader();
        using var h = Open();
        var buffer = stackalloc byte[804];
        Control(h, ReadTocCode, null, 0, buffer, 804);
        return ParseToc(new ReadOnlySpan<byte>(buffer, 804));
    }

    /// <summary>Aufbau: Länge (2), erster Titel, letzter Titel, dann je 8 Byte pro Titel; 0xAA ist das Ende der CD.</summary>
    public static Toc ParseToc(ReadOnlySpan<byte> data)
    {
        int first = data[2], last = data[3], leadOut = 0;
        var tracks = new List<TocTrack>();
        for (var i = 0; i <= last - first + 1; i++)
        {
            var d = data.Slice(4 + i * 8, 8);
            var position = (d[5] * 60 + d[6]) * 75 + d[7];
            if (d[2] == 0xAA) leadOut = position;
            else tracks.Add(new TocTrack(d[2], position, (d[1] & 0x04) == 0));
        }
        return new Toc(tracks, leadOut);
    }

    public void ReadSectors(int sector, int count, Span<byte> target)
    {
        var info = new RawReadInfo { DiskOffset = (sector - 150) * 2048L, SectorCount = (uint)count, TrackMode = 2 };
        fixed (byte* p = target)
            Control(Reader(), RawRead, &info, (uint)sizeof(RawReadInfo), p, (uint)(count * 2352));
    }

    public void SetSpeed(int factor)
    {
        // Nicht jedes Laufwerk unterstützt das. Dann bleibt es bei der eigenen Geschwindigkeit.
        var speed = factor == 0 ? (ushort)0xFFFF : (ushort)Math.Min(factor * 177, 0xFFFE);
        var request = new SpeedRequest { ReadSpeed = speed, WriteSpeed = 0xFFFF };
        DeviceIoControl(Reader(), SetSpeedCode, &request, (uint)sizeof(SpeedRequest), null, 0, out _, 0);
    }

    public void Eject()
    {
        CloseReader();
        using var h = Open();
        Control(h, EjectMedia, null, 0, null, 0);
    }

    public void Dispose() => CloseReader();

    private void CloseReader() { _reader?.Dispose(); _reader = null; }
    private SafeFileHandle Reader() => _reader ??= Open();

    private SafeFileHandle Open()
    {
        var h = CreateFileW($@"\\.\{Name}", GenericRead, 3, 0, 3, 0, 0);
        return h.IsInvalid ? throw Error() : h;
    }

    private void Control(SafeFileHandle h, uint code, void* input, uint inputSize, void* output, uint outputSize)
    {
        if (!DeviceIoControl(h, code, input, inputSize, output, outputSize, out var returned, 0)) throw Error();
        if (code == RawRead && returned != outputSize) throw new IOException(T($"Laufwerk {Name} hat zu wenig Daten geliefert."));
    }

    private IOException Error()
    {
        var e = new Win32Exception(Marshal.GetLastPInvokeError());
        return new IOException(T($"Laufwerk {Name}: {e.Message}"), e);
    }

    [StructLayout(LayoutKind.Sequential)] private struct RawReadInfo { public long DiskOffset; public uint SectorCount; public int TrackMode; }
    [StructLayout(LayoutKind.Sequential)] private struct SpeedRequest { public int RequestType; public ushort ReadSpeed, WriteSpeed; public int RotationControl; }

    [LibraryImport("kernel32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint creation, uint flags, nint template);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DeviceIoControl(SafeFileHandle device, uint code, void* input, uint inputSize, void* output, uint outputSize, out uint returned, nint overlapped);
}

/// <summary>Meldet, wenn in einem der Laufwerke eine CD eingelegt oder entnommen wurde.</summary>
public sealed class DiscWatcher(Func<IEnumerable<IDiscDrive>> drives)
{
    private readonly Dictionary<string, uint?> _known = [];

    public event Action<IDiscDrive, Toc>? Inserted;
    public event Action<IDiscDrive>? Removed;
    /// <summary>Medium ohne Musik oder nicht lesbar, mit Begründung.</summary>
    public event Action<IDiscDrive, string>? Ignored;

    /// <summary>Prüft einmal alle Laufwerke. Das Programm ruft das regelmäßig auf.</summary>
    public void Check()
    {
        foreach (var drive in drives())
        {
            var state = drive.MediaState();
            var before = _known.GetValueOrDefault(drive.Name);
            if (state == before) continue;
            _known[drive.Name] = state;
            if (before != null) Removed?.Invoke(drive);
            if (state == null) continue;
            Toc toc;
            try { toc = drive.ReadToc(); }
            catch (IOException e) { Ignored?.Invoke(drive, e.Message); continue; }
            if (toc.HasAudio && toc.IsContradictory) Ignored?.Invoke(drive, Toc.ContradictoryText);
            else if (toc.HasAudio) Inserted?.Invoke(drive, toc);
            else Ignored?.Invoke(drive, T("Das ist keine Audio-CD."));
        }
    }

    /// <summary>Vergisst den Stand, damit eine liegende CD neu erkannt wird.</summary>
    public void Reset() => _known.Clear();
}
