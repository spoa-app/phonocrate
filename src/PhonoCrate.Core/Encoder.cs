using System.Runtime.InteropServices;

namespace PhonoCrate.Core;

/// <summary>Schreibt CD-Daten (44,1 kHz, 16 Bit, Stereo) mit libsndfile als FLAC oder MP3.</summary>
public sealed unsafe partial class Encoder : IDisposable
{
    public static readonly int[] Bitrates = [128, 160, 192, 224, 256, 320];

    private const int Flac = 0x170000 | 0x0002, Mp3 = 0x230000 | 0x0082;
    private const int ModeWrite = 0x20, SetCompression = 0x1301, SetBitrateMode = 0x1305, GetBitrateMode = 0x1304;
    private nint _file;
    private readonly string _path;
    private readonly bool _mp3;
    private long _frames;

    private Encoder(nint file, string path, bool mp3) => (_file, _path, _mp3) = (file, path, mp3);

    public static Encoder CreateFlac(string path, int compression)
    {
        var e = Open(path, Flac);
        e.Set(SetCompression, compression / 8.0);
        return e;
    }

    public static Encoder CreateMp3(string path, Mp3Mode mode, int vbrQuality, int bitrate)
    {
        var e = Open(path, Mp3);
        int m = mode == Mp3Mode.Cbr ? 0 : 2;
        // Der Rückgabewert ist hier auch bei Erfolg 0, deshalb wird der Modus zurückgelesen.
        sf_command(e._file, SetBitrateMode, &m, sizeof(int));
        if (sf_command(e._file, GetBitrateMode, null, 0) != m) { e.Dispose(); throw new IOException(T("MP3-Modus wird nicht unterstützt.")); }
        // libsndfile rechnet beides aus einem Wert von 0 bis 1 zurück: VBR V0 bis V9, CBR 320 bis 32 kBit/s.
        e.Set(SetCompression, mode == Mp3Mode.Cbr ? (320 - bitrate) / 288.0 : vbrQuality / 10.0);
        return e;
    }

    public void Write(ReadOnlySpan<byte> pcm)
    {
        fixed (byte* p = pcm)
            if (sf_writef_short(_file, (short*)p, pcm.Length / 4) != pcm.Length / 4 || sf_error(_file) != 0) throw Failure();
        _frames += pcm.Length / 4;
    }

    /// <summary>Schreibt die Datei zu Ende. Ohne diesen Aufruf ist sie unvollständig.</summary>
    public void Finish()
    {
        var file = _file;
        _file = 0;
        if (file == 0) return;
        var failed = sf_error(file) != 0;
        // Eine volle Platte meldet libsndfile bei MP3 nicht zuverlässig, deshalb wird nachgezählt.
        if (sf_close(file) != 0 || failed || _mp3 && !IsWholeMp3(_path, _frames)) throw new IOException(T("Die Audiodatei konnte nicht abgeschlossen werden."));
    }

    /// <summary>Endet die Datei mit einem ganzen Block, und ist sie lang genug?</summary>
    public static bool IsWholeMp3(string path, long samples)
    {
        ReadOnlySpan<int> rates = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16);
        Span<byte> h = stackalloc byte[4];
        long blocks = 0, at = 0;
        for (; at < f.Length; blocks++)
        {
            f.Position = at;
            // MPEG 1, Layer III, 44,1 kHz
            if (f.ReadAtLeast(h, 4, false) < 4 || h[0] != 0xFF || (h[1] & 0xFE) != 0xFA || (h[2] & 0x0C) != 0 || rates[h[2] >> 4] == 0) return false;
            at += 144_000 * rates[h[2] >> 4] / 44100 + (h[2] >> 1 & 1);
        }
        return at == f.Length && blocks * 1152 >= samples;
    }

    public void Dispose() { if (_file != 0) sf_close(_file); _file = 0; }

    private void Set(int command, double value)
    {
        if (sf_command(_file, command, &value, sizeof(double)) != 1) throw Failure();
    }

    private static Encoder Open(string path, int format)
    {
        var info = new Info { SampleRate = 44100, Channels = 2, Format = format };
        var f = OperatingSystem.IsWindows() ? sf_wchar_open(path, ModeWrite, &info) : sf_open(path, ModeWrite, &info);
        return f != 0 ? new Encoder(f, path, format == Mp3) : throw new IOException(T($"Datei kann nicht geschrieben werden: {path} ({Message(0)})"));
    }

    private IOException Failure() => new(T($"Fehler beim Schreiben der Audiodatei: {Message(_file)}"));
    private static string Message(nint file) => Marshal.PtrToStringUTF8(sf_strerror(file)) ?? "";

    [StructLayout(LayoutKind.Sequential)]
    private struct Info { public long Frames; public int SampleRate, Channels, Format, Sections, Seekable; }

    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf16)] private static partial nint sf_wchar_open(string path, int mode, Info* info);
    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf8)] private static partial nint sf_open(string path, int mode, Info* info);
    [LibraryImport("sndfile")] private static partial long sf_writef_short(nint file, short* data, long frames);
    [LibraryImport("sndfile")] private static partial int sf_command(nint file, int command, void* data, int size);
    [LibraryImport("sndfile")] private static partial int sf_close(nint file);
    [LibraryImport("sndfile")] private static partial int sf_error(nint file);
    [LibraryImport("sndfile")] private static partial nint sf_strerror(nint file);
}

/// <summary>Liest FLAC-Dateien wieder als CD-Daten ein.</summary>
public static unsafe partial class FlacReader
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Info { public long Frames; public int SampleRate, Channels, Format, Sections, Seekable; }

    public delegate void Block(ReadOnlySpan<byte> pcm);

    public static void Read(string path, Block block)
    {
        if (!PlainAudio.Is(path)) throw new IOException(T($"Datei nicht lesbar: {path}"));
        var info = new Info();
        var file = OperatingSystem.IsWindows() ? sf_wchar_open(path, 0x10, &info) : sf_open(path, 0x10, &info);
        if (file == 0) throw new IOException(T($"Datei nicht lesbar: {path}"));
        try
        {
            if (info.SampleRate != 44100 || info.Channels != 2) throw new IOException(T("Die Datei hat kein CD-Format."));
            var buffer = new byte[44100 * 4];
            fixed (byte* p = buffer)
            {
                long n;
                while ((n = sf_readf_short(file, (short*)p, 44100)) > 0) block(buffer.AsSpan(0, (int)n * 4));
            }
        }
        finally { sf_close(file); }
    }

    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf16)] private static partial nint sf_wchar_open(string path, int mode, Info* info);
    [LibraryImport("sndfile", StringMarshalling = StringMarshalling.Utf8)] private static partial nint sf_open(string path, int mode, Info* info);
    [LibraryImport("sndfile")] private static partial long sf_readf_short(nint file, short* data, long frames);
    [LibraryImport("sndfile")] private static partial int sf_close(nint file);
}
