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
    /// <summary>Ob die Musik an dieser Stelle laut den begleitenden Daten angehobene Höhen hat. Null, wenn das Laufwerk es nicht verrät.</summary>
    bool? ReadEmphasis(int sector) => null;
    void SetSpeed(int factor);
    void Eject();
    /// <summary>Modell und Anschluss. Null, wenn das Laufwerk nichts verrät.</summary>
    DriveDetails? Details() => null;
    /// <summary>Hier zeigt Windows die Dateien im Datenteil der CD. Null, wenn es so etwas nicht gibt.</summary>
    string? DataFolder => null;
}

/// <summary>Zugriff auf ein echtes Laufwerk über die Windows-Schnittstelle. Braucht keine Administratorrechte.</summary>
public sealed unsafe partial class WindowsDrive(string letter) : IDiscDrive, IDisposable
{
    private const uint CheckVerify2 = 0x2D0800, ReadTocCode = 0x24000, RawRead = 0x2403E, SetSpeedCode = 0x24060, EjectMedia = 0x2D4808, QueryProperty = 0x2D1400, ScsiAddress = 0x41018;
    private const uint GenericRead = 0x80000000;
    private SafeFileHandle? _reader;

    /// <summary>Zum Beispiel "D:".</summary>
    public string Name { get; } = letter.TrimEnd('\\');

    public string DataFolder => Name + "\\";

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
            else tracks.Add(new TocTrack(d[2], position, (d[1] & 0x04) == 0, (d[1] & 0x05) == 1));
        }
        return new Toc(tracks, leadOut);
    }

    public void ReadSectors(int sector, int count, Span<byte> target)
    {
        var info = new RawReadInfo { DiskOffset = (sector - 150) * 2048L, SectorCount = (uint)count, TrackMode = 2 };
        fixed (byte* p = target)
            Control(Reader(), RawRead, &info, (uint)sizeof(RawReadInfo), p, (uint)(count * 2352));
    }

    private bool _noSubcode;

    public bool? ReadEmphasis(int sector)
    {
        if (_noSubcode) return null;
        const int count = 10, size = 2352 + Subcode.Bytes;
        var info = new RawReadInfo { DiskOffset = (sector - 150) * 2048L, SectorCount = count, TrackMode = 5 };
        var data = new byte[count * size];
        try
        {
            fixed (byte* p = data) Control(Reader(), RawRead, &info, (uint)sizeof(RawReadInfo), p, (uint)data.Length);
        }
        // Nicht jedes Laufwerk liefert diese Daten. Dann gilt das Inhaltsverzeichnis.
        catch (IOException) { _noSubcode = true; return null; }
        return Subcode.Emphasis(Enumerable.Range(0, count).Select(i => (ReadOnlyMemory<byte>)data.AsMemory(i * size + 2352, Subcode.Bytes)));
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

    public DriveDetails? Details()
    {
        using var h = CreateFileW($@"\\.\{Name}", 0, 3, 0, 3, 0, 0);
        if (h.IsInvalid) return null;
        // Zwei Nullen fragen nach der Beschreibung des Geräts.
        var query = stackalloc byte[12];
        new Span<byte>(query, 12).Clear();
        var buffer = stackalloc byte[1024];
        if (!DeviceIoControl(h, QueryProperty, query, 12, buffer, 1024, out var size, 0)) return null;
        var address = stackalloc byte[8];
        var place = DeviceIoControl(h, ScsiAddress, null, 0, address, 8, out var got, 0) && got == 8 ? $"{address[4]}.{address[5]}" : "";
        return ParseDetails(new ReadOnlySpan<byte>(buffer, (int)size), place);
    }

    /// <summary>Aufbau: ab Byte 12 die Stellen von Hersteller, Modell und Firmware, ab Byte 28 die Art des Anschlusses. Die Seriennummer bleibt außen vor.</summary>
    /// <param name="place">Anschluss und Kanal. Zwei Laufwerke an derselben Stelle hängen bei IDE am selben Kabel.</param>
    public static DriveDetails? ParseDetails(ReadOnlySpan<byte> data, string place)
    {
        if (data.Length < 32) return null;
        var parts = new List<string>();
        for (var i = 12; i <= 20; i += 4)
        {
            var at = BitConverter.ToInt32(data[i..]);
            if (at <= 0 || at >= data.Length) continue;
            var rest = data[at..];
            var end = rest.IndexOf((byte)0);
            if (System.Text.Encoding.ASCII.GetString(end < 0 ? rest : rest[..end]).Trim() is { Length: > 0 } part) parts.Add(part);
        }
        var bus = BitConverter.ToInt32(data[28..]);
        var connection = bus switch { 1 => "SCSI", 2 or 3 => "IDE/ATAPI", 4 => "FireWire", 7 => "USB", 8 => "RAID", 11 => "SATA", _ => T("Anschluss unbekannt") };
        return new(string.Join(' ', parts), connection, bus is 2 or 3 ? place : "");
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

/// <summary>Die Daten, die auf jeder CD neben der Musik laufen.</summary>
public static class Subcode
{
    public const int Bytes = 96;

    /// <param name="sectors">Je Sektor 96 Byte, darin steckt in Bit 6 der Kanal Q.</param>
    /// <returns>Null, wenn kein Sektor lesbar ist.</returns>
    public static bool? Emphasis(IEnumerable<ReadOnlyMemory<byte>> sectors)
    {
        var (with, without) = (0, 0);
        foreach (var s in sectors)
        {
            var q = new byte[12];
            for (var i = 0; i < Bytes; i++) if ((s.Span[i] & 0x40) != 0) q[i / 8] |= (byte)(0x80 >> i % 8);
            // Nur die Zeitangabe, und nur wenn die Prüfsumme stimmt. Ein Datentitel hat keine Höhen.
            if ((q[0] & 0x0F) != 1 || (q[0] & 0x40) != 0 || Crc(q.AsSpan(0, 10)) != (q[10] << 8 | q[11])) continue;
            if ((q[0] & 0x10) != 0) with++; else without++;
        }
        return with + without == 0 ? null : with > without;
    }

    public static int Crc(ReadOnlySpan<byte> data)
    {
        var crc = 0;
        foreach (var b in data)
        {
            crc ^= b << 8;
            for (var i = 0; i < 8; i++) crc = ((crc & 0x8000) != 0 ? crc << 1 ^ 0x1021 : crc << 1) & 0xFFFF;
        }
        return ~crc & 0xFFFF;
    }
}

/// <summary>Sucht Musik vor dem ersten Lied.</summary>
public static class HiddenTrack
{
    /// <summary>Kürzere Abstände sind bei vielen CDs nur Stille.</summary>
    public const int MinSectors = 5 * Toc.SectorsPerSecond;
    private const int Places = 12, Block = 20, Loud = 64;

    public enum Found { None, Music, Silent }

    /// <summary>Hört an mehreren Stellen kurz hinein. Silent heißt: Der Bereich ist da, aber das Laufwerk liefert dort keinen Ton.</summary>
    public static Found Look(IDiscDrive drive, Toc toc)
    {
        if (toc.IsContradictory || toc.SectorsBefore < MinSectors) return Found.None;
        var buffer = new byte[Block * 2352];
        for (int i = 0, failed = 0; i < Places && failed < 3; i++)
        {
            try { drive.ReadSectors(150 + (int)((toc.SectorsBefore - Block) * (i + 0.5) / Places), Block, buffer); }
            catch (IOException) { failed++; continue; }
            foreach (var s in MemoryMarshal.Cast<byte, short>(buffer)) if (s is > Loud or < -Loud) return Found.Music;
        }
        return Found.Silent;
    }

    public static Toc Find(IDiscDrive drive, Toc toc) => Look(drive, toc) switch
    {
        Found.Music => Add(toc),
        Found.Silent => new Toc(toc.Tracks, toc.LeadOut) { SilentBefore = true },
        _ => toc,
    };

    public static Toc Add(Toc toc) => toc.WithHidden(new(TocTrack.HiddenNumber, 150, true, toc.Tracks[0].Emphasis));
}

/// <summary>Meldet, wenn in einem der Laufwerke eine CD eingelegt oder entnommen wurde.</summary>
/// <param name="findHidden">Ob auch vor dem ersten Lied nach Musik gesucht wird.</param>
public sealed class DiscWatcher(Func<IEnumerable<IDiscDrive>> drives, Func<bool>? findHidden = null)
{
    private readonly Dictionary<string, uint?> _known = [];
    private readonly Dictionary<string, Toc> _read = [];
    private readonly Dictionary<string, Task<uint?>> _open = [];
    private readonly HashSet<string> _late = [];
    private volatile bool _again, _fresh;
    /// <summary>So lange wartet eine Runde höchstens auf ein Laufwerk.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(5);

    public event Action<IDiscDrive, Toc>? Inserted;
    public event Action<IDiscDrive>? Removed;
    /// <summary>Medium ohne Musik oder nicht lesbar, mit Begründung.</summary>
    public event Action<IDiscDrive, string>? Ignored;
    /// <summary>Die Disc ließ sich nicht lesen, mit Begründung. True heißt, dass sie bestimmt eine CD ist, sonst kann es noch eine DVD sein.</summary>
    public event Action<IDiscDrive, string, bool>? Unreadable;

    /// <summary>Prüft einmal alle Laufwerke. Das Programm ruft das regelmäßig auf.</summary>
    public void Check()
    {
        var again = _again;
        _again = false;
        if (_fresh) { _fresh = false; _read.Clear(); }
        foreach (var drive in drives())
        {
            // Ein Laufwerk, das nicht antwortet, soll die anderen nicht aufhalten.
            if (!_open.TryGetValue(drive.Name, out var ask)) _open[drive.Name] = ask = Task.Run(drive.MediaState);
            if (Task.WaitAny([ask], Patience) < 0) { if (again) _late.Add(drive.Name); continue; }
            _open.Remove(drive.Name);
            var state = ask.GetAwaiter().GetResult();
            var before = _known.GetValueOrDefault(drive.Name);
            if (!_late.Remove(drive.Name) && state == before && !again) continue;
            _known[drive.Name] = state;
            if (before != null && state != before) Removed?.Invoke(drive);
            // Eine CD, die nur noch einmal gemeldet wird, stört niemanden, der gerade selbst von ihr liest.
            if (state != null && state == before && _read.TryGetValue(drive.Name, out var same)) { Inserted?.Invoke(drive, same); continue; }
            _read.Remove(drive.Name);
            if (state == null) continue;
            Toc toc;
            try { toc = drive.ReadToc(); }
            catch (IOException e) { Ignored?.Invoke(drive, e.Message); Unreadable?.Invoke(drive, e.Message, false); continue; }
            if (toc.HasAudio && toc.IsContradictory) { Ignored?.Invoke(drive, Toc.ContradictoryText); Unreadable?.Invoke(drive, Toc.ContradictoryText, true); }
            else if (toc.HasAudio)
            {
                if (findHidden?.Invoke() == true) toc = HiddenTrack.Find(drive, toc);
                _read[drive.Name] = toc;
                Inserted?.Invoke(drive, toc);
            }
            else Ignored?.Invoke(drive, T("Das ist keine Audio-CD."));
        }
    }

    /// <summary>Meldet in der nächsten Runde auch die CDs noch einmal, die schon liegen. Entnommene gehen dabei nicht verloren.</summary>
    /// <param name="fresh">Liest auch das Inhaltsverzeichnis neu.</param>
    public void Reset(bool fresh = false)
    {
        if (fresh) _fresh = true;
        _again = true;
    }
}
