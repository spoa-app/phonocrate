namespace DvdSicherung;

/// <summary>Beobachtet Laufwerke und meldet jede neu eingelegte Disc genau einmal.</summary>
public sealed class Waechter(Func<IEnumerable<ILaufwerk>> laufwerke, Action<ILaufwerk> beiNeuerDisc, Action<string> melde, Func<ILaufwerk, string?>? frage = null)
{
    private readonly Dictionary<string, string> _bekannt = [];

    /// <summary>Alle Laufwerke laut Einstellungen. Außerhalb von Windows gibt es nur simulierte Laufwerke.</summary>
    public static IEnumerable<ILaufwerk> EchteLaufwerke(Einstellungen e)
    {
        if (!OperatingSystem.IsWindows())
            throw new SicherungsFehler(T("Echte Laufwerke werden nur unter Windows unterstützt."));
        return WindowsLaufwerk.Auswahl(e.Laufwerke);
    }

    /// <summary>Meldet auch die schon eingelegte Disc noch einmal.</summary>
    public void Vergessen() => _bekannt.Clear();

    public void Laufen(TimeSpan abstand, CancellationToken abbruch)
    {
        while (!abbruch.IsCancellationRequested)
        {
            Runde(abbruch);
            abbruch.WaitHandle.WaitOne(abstand);
        }
    }

    public void Runde(CancellationToken abbruch = default)
    {
        foreach (var laufwerk in laufwerke())
        {
            if (abbruch.IsCancellationRequested) return;
            var kennung = frage != null ? frage(laufwerk) : laufwerk.MediumKennung();
            if (kennung == null) { _bekannt.Remove(laufwerk.Name); continue; }
            if (_bekannt.TryGetValue(laufwerk.Name, out var alt) && alt == kennung) continue;
            _bekannt[laufwerk.Name] = kennung;
            try { beiNeuerDisc(laufwerk); }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                // Ein Problem mit einer Disc darf die Überwachung nicht beenden.
                melde($"{laufwerk.Name}: {e.Message}");
            }
        }
    }
}
