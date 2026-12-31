using System.Runtime.InteropServices;

namespace PhonoCrate.Core;

/// <summary>Füllt einen Puffer aus Stereowerten mit 44,1 kHz.</summary>
public delegate void Render(Span<float> target);

public interface ISoundOutput
{
    /// <summary>Beginnt oder läuft weiter. Meldet Schwierigkeiten mit dem Tongerät als Text, leer heißt: Es läuft wieder.</summary>
    void Start(Render render, Action<string> problem);
    void Stop();
    /// <summary>So viele Sekunden nach dem Berechnen ist das Ende eines Abschnitts zu hören.</summary>
    double Delay => 0;
}

/// <summary>Verbraucht den Ton im richtigen Tempo, ohne ihn auszugeben. Für die Demo und Rechner ohne Windows.</summary>
public sealed class SilentOutput : ISoundOutput
{
    private Timer? _timer;

    public void Start(Render render, Action<string> problem)
    {
        var buffer = new float[Sound.Rate / 10 * 2];
        var busy = 0;
        _timer ??= new(_ =>
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            render(buffer);
            Volatile.Write(ref busy, 0);
        }, null, 0, 100);
    }

    public void Stop() { _timer?.Dispose(); _timer = null; }
}

/// <summary>Ausgabe über die WAVE-Schnittstelle von Windows. Sie folgt von selbst, wenn jemand Kopfhörer einsteckt oder das Standardgerät wechselt.</summary>
public sealed unsafe partial class WaveOutput : ISoundOutput
{
    private const int Buffers = 5, Frames = Sound.Rate / 25, Done = 1;
    private readonly Lock _lock = new();
    private Thread? _thread;
    private volatile bool _stop;

    public void Start(Render render, Action<string> problem)
    {
        lock (_lock)
        {
            if (_thread is { IsAlive: true } && !_stop) return;
            _thread?.Join();
            _stop = false;
            _thread = new Thread(() => Run(render, problem)) { IsBackground = true, Name = "Tonausgabe", Priority = ThreadPriority.Highest };
            _thread.Start();
        }
    }

    public void Stop() => _stop = true;
    public double Delay => Buffers * Frames / (double)Sound.Rate;

    private void Run(Render render, Action<string> problem)
    {
        var told = false;
        while (!_stop)
        {
            var code = Play(render, () => { if (told) problem(""); told = false; });
            if (_stop) return;
            if (!told) problem(T($"Es ist kein Tongerät bereit (Meldung {code} von Windows)."));
            told = true;
            // Vielleicht wird gerade ein Gerät angeschlossen.
            for (var i = 0; i < 10 && !_stop; i++) Thread.Sleep(100);
        }
    }

    /// <summary>Spielt, bis es zu Ende ist oder das Gerät verschwindet.</summary>
    private uint Play(Render render, Action working)
    {
        using var ready = new AutoResetEvent(false);
        // Fließkomma, 32 Bit, Stereo
        var format = new Format { Tag = 3, Channels = 2, Rate = Sound.Rate, Bytes = Sound.Rate * 8, Block = 8, Bits = 32 };
        nint device;
        if (waveOutOpen(&device, unchecked((uint)-1), &format, ready.SafeWaitHandle.DangerousGetHandle(), 0, 0x50000) is not 0 and var failed) return failed;
        var size = (uint)sizeof(Header);
        var memory = (byte*)NativeMemory.AllocZeroed(Buffers, size + Frames * 8);
        var headers = (Header*)memory;
        uint code = 0;
        try
        {
            for (var i = 0; i < Buffers; i++)
            {
                headers[i] = new Header { Data = memory + Buffers * size + i * Frames * 8, Length = Frames * 8 };
                if ((code = waveOutPrepareHeader(device, headers + i, size)) != 0) return code;
                headers[i].Flags |= Done;
            }
            while (!_stop)
            {
                var wrote = false;
                for (var i = 0; i < Buffers; i++)
                {
                    if ((Volatile.Read(ref headers[i].Flags) & Done) == 0) continue;
                    render(new Span<float>(headers[i].Data, Frames * 2));
                    if ((code = waveOutWrite(device, headers + i, size)) != 0) return code;
                    wrote = true;
                }
                if (wrote) working();
                // Kommt zwei Sekunden lang nichts zurück, ist das Gerät weg.
                else if (!ready.WaitOne(2000)) return 6;
            }
            return 0;
        }
        finally
        {
            waveOutReset(device);
            for (var i = 0; i < Buffers; i++) waveOutUnprepareHeader(device, headers + i, size);
            if (waveOutClose(device) == 0) NativeMemory.Free(memory);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Format { public ushort Tag, Channels; public uint Rate, Bytes; public ushort Block, Bits, Extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Header { public byte* Data; public uint Length, Recorded; public nint User; public uint Flags, Loops; public nint Next, Reserved; }

    [LibraryImport("winmm.dll")] private static partial uint waveOutOpen(nint* device, uint id, Format* format, nint callback, nint data, uint flags);
    [LibraryImport("winmm.dll")] private static partial uint waveOutPrepareHeader(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutUnprepareHeader(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutWrite(nint device, Header* header, uint size);
    [LibraryImport("winmm.dll")] private static partial uint waveOutReset(nint device);
    [LibraryImport("winmm.dll")] private static partial uint waveOutClose(nint device);
}
