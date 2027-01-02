using System.Buffers.Binary;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;

namespace DvdSicherung;

/// <summary>Echtes optisches Laufwerk unter Windows.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsLaufwerk : ILaufwerk
{
    private const uint IoctlCdromGetConfiguration = 0x00024058;
    private const uint IoctlStorageEjectMedia = 0x002D4808;

    private readonly DriveInfo _info;

    public WindowsLaufwerk(string buchstabe)
    {
        var b = buchstabe.TrimEnd('\\', '/', ':').ToUpperInvariant();
        if (b.Length != 1 || !char.IsAsciiLetterUpper(b[0]))
            throw new SicherungsFehler(T($"\"{buchstabe}\" ist kein Laufwerksbuchstabe, erwartet wird zum Beispiel \"E:\"."));
        Name = b + ":";
        _info = new DriveInfo(Name + "\\");
    }

    public string Name { get; }

    public static IEnumerable<WindowsLaufwerk> Alle() =>
        DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom).Select(d => new WindowsLaufwerk(d.Name));

    /// <summary>Die genannten Laufwerke oder, wenn keine genannt sind, alle optischen.</summary>
    public static IEnumerable<ILaufwerk> Auswahl(IReadOnlyCollection<string> buchstaben) =>
        buchstaben.Count > 0 ? buchstaben.Select(b => new WindowsLaufwerk(b)) : Alle();

    public string? MediumKennung()
    {
        var bezeichnung = new char[261];
        return GetVolumeInformationW(Name + "\\", bezeichnung, bezeichnung.Length, out var seriennummer, out _, out _, null, 0)
            ? $"{seriennummer:X8}|{Text(bezeichnung)}"
            : null;
    }

    public MedienArt ErmittleMedienArt()
    {
        using var handle = OeffneGeraet(Name);
        // GET_CONFIGURATION_IOCTL_INPUT: Feature, RequestType (1 = aktuelles Profil), zwei reservierte Zeiger.
        var eingabe = new byte[8 + 2 * IntPtr.Size];
        BinaryPrimitives.WriteInt32LittleEndian(eingabe.AsSpan(4), 1);
        var ausgabe = new byte[512];
        if (DeviceIoControl(handle, IoctlCdromGetConfiguration, eingabe, eingabe.Length, ausgabe, ausgabe.Length, out var n, 0) && n >= 8)
        {
            var art = ArtAusProfil(BinaryPrimitives.ReadUInt16BigEndian(ausgabe.AsSpan(6)));
            if (art != MedienArt.Unbekannt) return art;
        }
        // Ohne Auskunft des Laufwerks entscheidet die Größe: Eine CD fasst höchstens rund 900 MB.
        return _info.IsReady && _info.TotalSize > 900_000_000 ? MedienArt.Dvd : MedienArt.Unbekannt;
    }

    public static MedienArt ArtAusProfil(int profil) => profil switch
    {
        >= 0x08 and <= 0x0A => MedienArt.Cd,
        >= 0x10 and <= 0x2B => MedienArt.Dvd,
        >= 0x40 and <= 0x43 => MedienArt.BluRay,
        _ => MedienArt.Unbekannt,
    };

    public IDiscQuelle Oeffnen() => new WindowsDiscQuelle(Name, _info);

    public void Auswerfen()
    {
        using var handle = OeffneGeraet(Name);
        if (!DeviceIoControl(handle, IoctlStorageEjectMedia, null, 0, null, 0, out _, 0))
            throw new IOException(new Win32Exception().Message);
    }

    private static string Text(char[] puffer) => new string(puffer, 0, Math.Max(0, Array.IndexOf(puffer, '\0')));

    internal static SafeFileHandle OeffneGeraet(string name)
    {
        const uint genericRead = 0x80000000;
        var handle = CreateFileW(@"\\.\" + name, genericRead, 3 /* gemeinsam lesen und schreiben */, 0, 3 /* vorhandenes */, 0, 0);
        if (handle.IsInvalid)
            throw new IOException(T($"Laufwerk {name} lässt sich nicht öffnen: {new Win32Exception().Message}"));
        return handle;
    }

    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFileW(string name, uint zugriff, uint freigabe, nint sicherheit, uint modus, uint attribute, nint vorlage);

    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool GetVolumeInformationW(string pfad, [Out] char[] name, int nameLaenge, out uint seriennummer, out uint maxLaenge, out uint merkmale, char[]? dateisystem, int dateisystemLaenge);

    [DllImport("kernel32", SetLastError = true)]
    internal static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[]? ein, int einLaenge, byte[]? aus, int ausLaenge, out int gelesen, nint overlapped);
}

[SupportedOSPlatform("windows")]
internal sealed unsafe class WindowsDiscQuelle : IDiscQuelle
{
    private const uint IoctlDiskGetLengthInfo = 0x0007405C;
    private const uint IoctlDvdReadStructure = 0x00335140;
    private const uint FsctlAllowExtendedDasdIo = 0x00090083;
    private const int PufferGroesse = 1 << 20;

    private readonly SafeFileHandle _handle;
    private readonly byte* _puffer;

    public WindowsDiscQuelle(string name, DriveInfo info)
    {
        _handle = WindowsLaufwerk.OeffneGeraet(name);
        // Erlaubt das Lesen bis zum Ende der Disc; ohne Unterstützung bleibt es beim normalen Zugriff.
        WindowsLaufwerk.DeviceIoControl(_handle, FsctlAllowExtendedDasdIo, null, 0, null, 0, out _, 0);
        _puffer = (byte*)NativeMemory.AlignedAlloc(PufferGroesse, 4096);
        var laenge = new byte[8];
        if (WindowsLaufwerk.DeviceIoControl(_handle, IoctlDiskGetLengthInfo, null, 0, laenge, 8, out _, 0))
            Groesse = BinaryPrimitives.ReadInt64LittleEndian(laenge);
        else
            Groesse = GroesseLautIso9660() ?? info.TotalSize;
        Bezeichnung = info.VolumeLabel;
        Dateisystempfad = info.Name;
        LaufwerkMeldetKopierschutz = FrageKopierschutz();
    }

    public long Groesse { get; }
    public string? Bezeichnung { get; }
    public string? Dateisystempfad { get; }
    public bool? LaufwerkMeldetKopierschutz { get; }

    /// <summary>Ersatz, falls das Laufwerk seine Länge nicht nennt: die Größe aus dem Kopf des Dateisystems.</summary>
    private long? GroesseLautIso9660()
    {
        var kopf = new byte[Sektor.Groesse];
        try { Lesen(16 * Sektor.Groesse, kopf); }
        catch (IOException) { return null; }
        return kopf[0] == 1 && kopf.AsSpan(1, 5).SequenceEqual("CD001"u8)
            ? BinaryPrimitives.ReadUInt32LittleEndian(kopf.AsSpan(80)) * (long)Sektor.Groesse
            : null;
    }

    /// <summary>Fragt nur ab, ob die Disc als geschützt gekennzeichnet ist. Es findet keine Entschlüsselung statt.</summary>
    private bool? FrageKopierschutz()
    {
        var eingabe = new byte[24]; // DVD_READ_STRUCTURE
        eingabe[8] = 1;             // DvdCopyrightDescriptor
        var ausgabe = new byte[8];  // DVD_DESCRIPTOR_HEADER und DVD_COPYRIGHT_DESCRIPTOR
        return WindowsLaufwerk.DeviceIoControl(_handle, IoctlDvdReadStructure, eingabe, eingabe.Length, ausgabe, ausgabe.Length, out var n, 0) && n >= 5
            ? ausgabe[4] != 0
            : null;
    }

    public void Lesen(long position, Span<byte> puffer)
    {
        while (puffer.Length > 0)
        {
            var anzahl = Math.Min(puffer.Length, PufferGroesse);
            if (!SetFilePointerEx(_handle, position, 0, 0) || !ReadFile(_handle, _puffer, anzahl, out var gelesen, 0))
                throw new IOException(new Win32Exception().Message);
            if (gelesen == 0) throw new EndOfStreamException(T("Unerwartetes Ende der Disc."));
            new ReadOnlySpan<byte>(_puffer, gelesen).CopyTo(puffer);
            puffer = puffer[gelesen..];
            position += gelesen;
        }
    }

    public void LesenAbbrechen()
    {
        try { CancelIoEx(_handle, 0); }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        _handle.Dispose();
        NativeMemory.AlignedFree(_puffer);
    }

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool SetFilePointerEx(SafeFileHandle handle, long position, nint neu, uint methode);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool CancelIoEx(SafeFileHandle handle, nint overlapped);

    [DllImport("kernel32", SetLastError = true)]
    private static extern bool ReadFile(SafeFileHandle handle, byte* puffer, int laenge, out int gelesen, nint overlapped);
}

/// <summary>Verhindert, dass Windows während einer Sicherung in den Ruhezustand geht.</summary>
internal sealed class Wachhalten : IDisposable
{
    public Wachhalten() => Setze(0x80000001);
    public void Dispose() => Setze(0x80000000);

    private static void Setze(uint zustand)
    {
        if (OperatingSystem.IsWindows()) SetThreadExecutionState(zustand);
    }

    [DllImport("kernel32")]
    private static extern uint SetThreadExecutionState(uint zustand);
}
