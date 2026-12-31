using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PhonoCrate.Core;

/// <summary>Ein geöffnetes Stück, gelesen als Stereo mit 44,1 kHz. Ein Frame sind zwei Werte, links und rechts.</summary>
public interface ISound : IDisposable
{
    /// <summary>Länge in Frames, 0 wenn unbekannt.</summary>
    long Length { get; }
    /// <returns>Gelesene Frames, 0 am Ende.</returns>
    int Read(Span<float> target);
    void Seek(long frame);
}

public static class Sound
{
    public const int Rate = 44100;
    /// <summary>Beschädigte Dateien enthalten mitunter Werte, die keine Zahlen oder viel zu groß sind. Sie würden alles stören, was danach gerechnet wird.</summary>
    public static float Valid(float value) => Math.Abs(value) <= 16 ? value : 0;
    /// <summary>Das liest libsndfile selbst, alles andere geht über ffmpeg.</summary>
    private static readonly string[] Direct = [".flac", ".mp3", ".ogg", ".opus", ".wav", ".aif", ".aiff", ".aifc"];

    /// <summary>Wirft eine IOException, wenn sich eine Datei nicht lesen lässt. Bei FLAC fällt auch ein fehlendes Ende auf.</summary>
    public static void Check(string path)
    {
        var ending = Path.GetExtension(path).ToLowerInvariant();
        if (!Direct.Contains(ending) || ending is ".wav" or ".aif" or ".aiff" or ".aifc" or ".mp3" && !PlainAudio.Is(path))
        {
            if (Tagger.Read(path, TagLib.ReadStyle.Average, f => f.Properties?.Duration.TotalSeconds ?? 0) <= 0) throw new IOException(T($"Datei nicht lesbar: {path}"));
            return;
        }
        using var sound = new FileSound(path, default);
        // Bei MP3 ist die Länge mitunter nur geschätzt.
        if (sound.Length > 0 && path.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)) sound.Seek(Math.Max(0, sound.Length - 4096));
        if (sound.Read(new float[4096]) == 0) throw new IOException(T($"Datei nicht lesbar: {path}"));
    }

    /// <param name="ffmpeg">Pfad oder null. Wird nur gefragt, wenn es ohne ffmpeg nicht geht.</param>
    /// <param name="ct">Bricht auch das Warten auf ein getrenntes Netzlaufwerk ab.</param>
    public static ISound Open(string path, Func<string?> ffmpeg, CancellationToken ct = default)
    {
        if (!File.Exists(path))
            // Abgezogene Festplatte oder NAS nicht verbunden: Dann ist nicht die Datei das Problem.
            throw new FileNotFoundException(Path.GetPathRoot(path) is { Length: > 0 } drive && !Directory.Exists(drive) ? T($"Laufwerk {drive} ist nicht erreichbar") : T("Datei fehlt"));
        IOException? problem = null;
        if (Direct.Contains(Path.GetExtension(path).ToLowerInvariant()))
            try { return Resampled.IfNeeded(new FileSound(path, ct)); }
            // Manche MP3 mit ungewöhnlichem Anfang liest nur ffmpeg.
            catch (IOException e) when (!ct.IsCancellationRequested) { problem = e; }
        return ffmpeg() is { } program ? new FfmpegSound(program, path) : throw problem ?? new IOException(T("Dieses Format spielt PhonoCrate nur mit ffmpeg ab. Du richtest es in den Einstellungen unter „Updates“ ein."));
    }
}

/// <summary>Holt eine Datei im Hintergrund in den Arbeitsspeicher und gibt sie danach frei. So überbrückt die Musik kurze Aussetzer eines Netzlaufwerks, und die Datei lässt sich beim Hören umbenennen.</summary>
internal sealed class CachedFile : IDisposable
{
    private const int Part = 1 << 18;
    /// <summary>Was größer ist, bleibt offen und wird nur stückweise gelesen.</summary>
    private const long Limit = 400L << 20;
    private readonly string _path;
    private readonly byte[]?[] _parts;
    private readonly Lock _lock = new();
    private readonly CancellationTokenSource _stop = new();
    private FileStream? _file;
    private int _loaded;

    public long Length { get; }

    public CachedFile(string path)
    {
        (_path, _file) = (path, Open(path));
        Length = _file.Length;
        _parts = new byte[(Length + Part - 1) / Part][];
        if (Length <= Limit) new Thread(LoadAll) { IsBackground = true, Name = "Musik laden", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1);

    private void LoadAll()
    {
        try { for (var i = 0; i < _parts.Length; i++) Get(i); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException or ObjectDisposedException) { }
    }

    private byte[] Get(int index)
    {
        for (var attempt = 0; ; attempt++)
        {
            _stop.Token.ThrowIfCancellationRequested();
            try
            {
                lock (_lock)
                {
                    if (_parts[index] is { } there) return there;
                    _file ??= Open(_path);
                    var data = new byte[(int)Math.Min(Part, Length - (long)index * Part)];
                    _file.Position = (long)index * Part;
                    _file.ReadExactly(data);
                    if (Length > Limit) { if (index > 1) _parts[index - 2] = null; }
                    else if (++_loaded == _parts.Length) { _file.Dispose(); _file = null; }
                    return _parts[index] = data;
                }
            }
            // Ein getrenntes Netzlaufwerk ist oft nach Sekunden wieder da.
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && attempt < 20)
            {
                lock (_lock) { _file?.Dispose(); _file = null; }
                _stop.Token.WaitHandle.WaitOne(1000);
            }
        }
    }

    public int Read(long position, Span<byte> target)
    {
        var done = 0;
        while (done < target.Length && position < Length)
        {
            var part = Get((int)(position / Part)).AsSpan((int)(position % Part));
            var n = Math.Min(part.Length, target.Length - done);
            part[..n].CopyTo(target[done..]);
            (done, position) = (done + n, position + n);
        }
        return done;
    }

    /// <summary>Bricht das Warten auf ein getrenntes Laufwerk ab.</summary>
    public void Stop() => _stop.Cancel();

    public void Dispose()
    {
        Stop();
        lock (_lock) { _file?.Dispose(); _file = null; }
    }
}

/// <summary>FLAC, MP3, Ogg, Opus, WAV und AIFF über libsndfile, noch mit der eigenen Abtastrate.</summary>
internal sealed unsafe partial class FileSound : ISound
{
    private readonly CachedFile _file;
    private readonly GCHandle _self;
    private readonly int _channels;
    private float[] _raw = [];
    private long _position;
    private nint _handle;
    private Exception? _problem;

    public long Length { get; }
    public int SampleRate { get; }

    public FileSound(string path, CancellationToken ct)
    {
        _file = new(path);
        // Nur das Öffnen lässt sich abbrechen. Danach gehört die Datei dem laufenden Stück.
        using var cancel = ct.Register(_file.Stop);
        try { if (!PlainAudio.Is(_file.Length, _file.Read)) throw new IOException(T("Dieses Format spielt PhonoCrate nur mit ffmpeg ab. Du richtest es in den Einstellungen unter „Updates“ ein.")); }
        catch { _file.Dispose(); throw; }
        _self = GCHandle.Alloc(this);
        var access = new Access { Length = &GetLength, Seek = &SeekTo, Read = &ReadBytes, Write = &WriteBytes, Tell = &Tell };
        var info = new Info();
        _handle = sf_open_virtual(&access, 0x10, &info, GCHandle.ToIntPtr(_self));
        if (_handle == 0 || info.Channels is < 1 or > 8 || info.SampleRate is < 4000 or > 768000)
        {
            var reason = Marshal.PtrToStringUTF8(sf_strerror(0));
            Dispose();
            ct.ThrowIfCancellationRequested();
            throw new IOException(T($"Datei nicht lesbar: {path}") + $" ({_problem?.Message ?? reason})");
        }
        (Length, SampleRate, _channels) = (info.Frames is > 0 and < long.MaxValue / 2 ? info.Frames : 0, info.SampleRate, info.Channels);
    }

    public int Read(Span<float> target)
    {
        var frames = target.Length / 2;
        if (_raw.Length < frames * _channels) _raw = new float[frames * _channels];
        int n;
        fixed (float* p = _raw) n = (int)sf_readf_float(_handle, p, frames);
        if (_problem != null) throw new IOException(_problem.Message, _problem);
        for (var i = 0; i < n; i++)
        {
            var from = i * _channels;
            var (left, right) = _channels == 1 ? (_raw[from], _raw[from]) : (_raw[from], _raw[from + 1]);
            // Bei Mehrkanalton gehen Mitte und Rückkanäle leiser in beide Seiten ein, der Tiefbass entfällt.
            if (_channels > 2)
            {
                if (_channels is 3 or > 4) { left += 0.7f * _raw[from + 2]; right += 0.7f * _raw[from + 2]; }
                for (var c = _channels > 5 ? 4 : _channels == 4 ? 2 : 3; c < _channels; c++) if (c % 2 == 0) left += 0.7f * _raw[from + c]; else right += 0.7f * _raw[from + c];
                (left, right) = (left * 0.5f, right * 0.5f);
            }
            (target[2 * i], target[2 * i + 1]) = (Sound.Valid(left), Sound.Valid(right));
        }
        return n;
    }

    public void Seek(long frame) { if (sf_seek(_handle, Length > 0 ? Math.Clamp(frame, 0, Length) : Math.Max(0, frame), 0) < 0) throw new IOException(T($"Datei nicht lesbar: {Marshal.PtrToStringUTF8(sf_strerror(_handle))}")); }

    public void Dispose()
    {
        _file.Dispose();
        if (_handle != 0) sf_close(_handle);
        _handle = 0;
        if (_self.IsAllocated) _self.Free();
    }

    private static FileSound Of(nint user) => (FileSound)GCHandle.FromIntPtr(user).Target!;
    [UnmanagedCallersOnly] private static long GetLength(nint user) => Of(user)._file.Length;
    [UnmanagedCallersOnly] private static long Tell(nint user) => Of(user)._position;
    [UnmanagedCallersOnly] private static long WriteBytes(void* data, long count, nint user) => 0;
    [UnmanagedCallersOnly] private static long SeekTo(long offset, int origin, nint user)
    {
        var s = Of(user);
        return s._position = Math.Clamp(offset + (origin == 1 ? s._position : origin == 2 ? s._file.Length : 0), 0, s._file.Length);
    }
    [UnmanagedCallersOnly] private static long ReadBytes(void* data, long count, nint user)
    {
        var s = Of(user);
        // Eine Ausnahme darf nicht durch die fremde Bibliothek laufen.
        try
        {
            var n = s._file.Read(s._position, new Span<byte>(data, (int)Math.Min(count, int.MaxValue)));
            s._position += n;
            return n;
        }
        catch (Exception e) { s._problem = e; return 0; }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Info { public long Frames; public int SampleRate, Channels, Format, Sections, Seekable; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Access
    {
        public delegate* unmanaged<nint, long> Length;
        public delegate* unmanaged<long, int, nint, long> Seek;
        public delegate* unmanaged<void*, long, nint, long> Read;
        public delegate* unmanaged<void*, long, nint, long> Write;
        public delegate* unmanaged<nint, long> Tell;
    }

    [LibraryImport("sndfile")] private static partial nint sf_open_virtual(Access* access, int mode, Info* info, nint user);
    [LibraryImport("sndfile")] private static partial long sf_readf_float(nint file, float* data, long frames);
    [LibraryImport("sndfile")] private static partial long sf_seek(nint file, long frames, int whence);
    [LibraryImport("sndfile")] private static partial int sf_close(nint file);
    [LibraryImport("sndfile")] private static partial nint sf_strerror(nint file);
}

/// <summary>Rechnet andere Abtastraten auf 44,1 kHz um, mit einem gefensterten Sinc-Filter.</summary>
internal sealed class Resampled : ISound
{
    private const int Phases = 512, Crossings = 24;
    private readonly ISound _source;
    private readonly double _step;
    private readonly int _half;
    private readonly float[] _filter;
    /// <summary>Eingangsdaten ab Frame <see cref="_start"/>.</summary>
    private float[] _input = new float[1 << 15];
    private int _count;
    private long _start, _output, _end;

    public static ISound IfNeeded(FileSound source) => source.SampleRate == Sound.Rate ? source : new Resampled(source, source.SampleRate);

    internal Resampled(ISound source, int rate)
    {
        _source = source;
        _step = rate / (double)Sound.Rate;
        var cutoff = Math.Min(1, 1 / _step) * 0.96;
        _half = (int)Math.Ceiling(Crossings / cutoff);
        _filter = new float[2 * _half * (Phases + 1)];
        for (var p = 0; p <= Phases; p++)
        {
            var sum = 0.0;
            for (var i = 0; i < 2 * _half; i++)
            {
                var x = i - _half + 1 - p / (double)Phases;
                var window = Math.Abs(x) >= _half ? 0 : 0.42 + 0.5 * Math.Cos(Math.PI * x / _half) + 0.08 * Math.Cos(2 * Math.PI * x / _half);
                var value = window * cutoff * (x == 0 ? 1 : Math.Sin(Math.PI * x * cutoff) / (Math.PI * x * cutoff));
                sum += _filter[p * 2 * _half + i] = (float)value;
            }
            for (var i = 0; i < 2 * _half; i++) _filter[p * 2 * _half + i] /= (float)sum;
        }
        Restart(0);
    }

    public long Length => _source.Length == 0 ? 0 : (long)(_source.Length / _step);

    private void Restart(long output)
    {
        (_output, _end, _count) = (output, long.MaxValue, 0);
        _start = Math.Max(0, (long)(output * _step) - _half);
    }

    public void Seek(long frame)
    {
        Restart(Math.Max(0, frame));
        _source.Seek(_start);
    }

    public int Read(Span<float> target)
    {
        for (var n = 0; n < target.Length / 2; n++, _output++)
        {
            var exact = _output * _step;
            var whole = (long)exact;
            if (whole >= _end) return n;
            Fill(whole + _half + 1);
            if (whole >= _end) return n;
            var phase = (exact - whole) * Phases;
            var row = (int)phase;
            var part = (float)(phase - row);
            var a = _filter.AsSpan(row * 2 * _half, 2 * _half);
            var b = _filter.AsSpan((row + 1) * 2 * _half, 2 * _half);
            float left = 0, right = 0;
            var first = whole - _half + 1 - _start;
            for (var i = 0; i < a.Length; i++)
            {
                var at = first + i;
                if (at < 0 || at >= _count) continue;
                var weight = a[i] + (b[i] - a[i]) * part;
                left += weight * _input[2 * at];
                right += weight * _input[2 * at + 1];
            }
            target[2 * n] = left;
            target[2 * n + 1] = right;
        }
        return target.Length / 2;
    }

    /// <summary>Sorgt dafür, dass alles bis zu diesem Eingangsframe da ist.</summary>
    private void Fill(long until)
    {
        while (_start + _count < until && _end == long.MaxValue)
        {
            var old = (int)Math.Clamp(until - 2 * _half - 2 - _start, 0, _count);
            if (old > 4096 || _count * 2 + 4096 > _input.Length)
            {
                Array.Copy(_input, old * 2, _input, 0, (_count - old) * 2);
                (_start, _count) = (_start + old, _count - old);
                if (_count * 2 + 4096 > _input.Length) Array.Resize(ref _input, _input.Length * 2);
            }
            var got = _source.Read(_input.AsSpan(_count * 2, 4096));
            _count += got;
            if (got == 0) _end = _start + _count;
        }
    }

    public void Dispose() => _source.Dispose();
}

/// <summary>Alle übrigen Formate, zum Beispiel M4A, WMA und Hörbücher als M4B.</summary>
internal sealed class FfmpegSound : ISound
{
    private readonly string _ffmpeg, _path;
    private readonly byte[] _bytes = new byte[1 << 15];
    private Process? _process;
    private string _error = "";
    private bool _any;

    public long Length { get; }

    public FfmpegSound(string ffmpeg, string path)
    {
        (_ffmpeg, _path) = (ffmpeg, path);
        try { Length = Tagger.Read(path, TagLib.ReadStyle.Average, f => (long)(f.Properties.Duration.TotalSeconds * Sound.Rate)); }
        catch (Exception e) when (e is TagLib.CorruptFileException or TagLib.UnsupportedFormatException or IOException or UnauthorizedAccessException) { }
        Start(0);
    }

    private void Start(long frame)
    {
        Stop();
        var p = new Process { StartInfo = new ProcessStartInfo(_ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true } };
        foreach (var a in new[] { "-v", "error", "-nostdin", "-ss", (frame / (double)Sound.Rate).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture), "-i", _path, "-map", "0:a:0", "-ac", "2", "-ar", Sound.Rate.ToString(), "-f", "f32le", "-" }) p.StartInfo.ArgumentList.Add(a);
        (_error, _any) = ("", frame > 0);
        p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) _error = e.Data.Trim(); };
        try { p.Start(); }
        catch (System.ComponentModel.Win32Exception e) { p.Dispose(); throw new IOException(T($"ffmpeg meldet: {e.Message}"), e); }
        p.BeginErrorReadLine();
        _process = p;
    }

    public int Read(Span<float> target)
    {
        if (_process == null) return 0;
        var wanted = Math.Min(target.Length / 2 * 8, _bytes.Length);
        var n = _process.StandardOutput.BaseStream.ReadAtLeast(_bytes.AsSpan(0, wanted), wanted, false) / 8;
        if (n == 0 && !_any)
        {
            _process.WaitForExit(2000);
            throw new IOException(T($"ffmpeg meldet: {_error}"));
        }
        _any = true;
        MemoryMarshal.Cast<byte, float>(_bytes.AsSpan(0, n * 8)).CopyTo(target);
        for (var i = 0; i < n * 2; i++) target[i] = Sound.Valid(target[i]);
        return n;
    }

    public void Seek(long frame) => Start(Math.Max(0, frame));

    private void Stop()
    {
        if (_process is not { } p) return;
        _process = null;
        try { p.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        p.Dispose();
    }

    public void Dispose() => Stop();
}
