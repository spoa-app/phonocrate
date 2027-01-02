using System.Diagnostics;

namespace DvdSicherung;

/// <summary>Hält fest, wie weit das Einlesen einer Disc ist. Ein Laufwerk kann bei einer schlechten Disc minutenlang schweigen, deshalb sieht jemand anderes auf die Uhr.</summary>
public sealed class Lesevorgang
{
    private readonly Stopwatch _uhr = Stopwatch.StartNew();
    private long _zuletzt;
    private int _gelesen, _fehler;
    private volatile string _schritt = "";
    private volatile bool _abgebrochen;
    private IDiscQuelle? _quelle;

    public TimeSpan Dauer => _uhr.Elapsed;
    /// <summary>So lange kam nichts mehr von der Disc.</summary>
    public TimeSpan Stille => _uhr.Elapsed - TimeSpan.FromMilliseconds(Interlocked.Read(ref _zuletzt));
    /// <summary>Für das Protokoll: wo es gerade ist.</summary>
    public string Stand => $"Schritt: {(_schritt == "" ? "Laufwerk fragen" : _schritt)}, {_gelesen}-mal gelesen, {_fehler} Lesefehler, {Dauer.TotalSeconds:0} s, davon zuletzt {Stille.TotalSeconds:0} s ohne Daten";

    internal void Beginne(string schritt) { _schritt = schritt; Lebt(); }
    private void Lebt() => Interlocked.Exchange(ref _zuletzt, _uhr.ElapsedMilliseconds);

    /// <summary>Beendet das Einlesen beim nächsten Zugriff. Ein hängender Zugriff wird zurückgenommen, soweit der Treiber das mitmacht.</summary>
    public void Abbrechen()
    {
        _abgebrochen = true;
        Volatile.Read(ref _quelle)?.LesenAbbrechen();
    }

    internal void Pruefe() { if (_abgebrochen) throw new OperationCanceledException(); }

    internal IDiscQuelle Beobachte(IDiscQuelle quelle)
    {
        Volatile.Write(ref _quelle, quelle);
        return new Beobachtet(this, quelle);
    }

    private sealed class Beobachtet(Lesevorgang v, IDiscQuelle q) : IDiscQuelle
    {
        public long Groesse => q.Groesse;
        public string? Bezeichnung => q.Bezeichnung;
        public string? Dateisystempfad => q.Dateisystempfad;
        public bool? LaufwerkMeldetKopierschutz => q.LaufwerkMeldetKopierschutz;

        public void Lesen(long position, Span<byte> puffer)
        {
            v.Pruefe();
            try { q.Lesen(position, puffer); }
            catch (IOException) { v._fehler++; v.Pruefe(); throw; }
            v._gelesen++;
            v.Lebt();
        }

        public void Dispose() { Volatile.Write(ref v._quelle, null); q.Dispose(); }
    }
}
