using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;

namespace PhonoCrate.Core;

/// <summary>Kurze Dateizugriffe, auf die niemand ewig wartet. Windows gibt einen Aufruf manchmal nie zurück, etwa wenn ein Virenscanner oder ein Laufwerk hängt. Dann hängt nur der eigene Faden, nicht das Fenster.</summary>
public static class Patience
{
    private static readonly ConcurrentDictionary<string, int> Hanging = new();

    /// <summary>Hängt hier noch ein früherer Zugriff?</summary>
    public static bool Hangs(string name) => Hanging.ContainsKey(name);

    /// <summary>Wirft eine IOException, wenn es zu lange dauert. Solange ein Zugriff mit diesem Namen hängt, kommt sie sofort.</summary>
    public static void Run(string name, Action action, int limit = 2000)
    {
        if (Hangs(name)) throw Late();
        ExceptionDispatchInfo? error = null;
        // 0 = läuft, 1 = fertig, 2 = zu spät
        var state = 0;
        var done = new ManualResetEventSlim();
        new Thread(() =>
        {
            try { action(); }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
            if (Interlocked.CompareExchange(ref state, 1, 0) == 2) Hanging.TryRemove(name, out _);
            done.Set();
        }) { IsBackground = true, Name = "Datei" }.Start();
        if (!done.Wait(limit))
        {
            Hanging[name] = 1;
            if (Interlocked.CompareExchange(ref state, 2, 0) == 0) throw Late();
            Hanging.TryRemove(name, out _);
        }
        error?.Throw();
    }

    private static IOException Late() => new(T("Das Laufwerk antwortet nicht."));
}
