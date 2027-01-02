namespace DvdSicherung;

public enum MedienArt { Unbekannt, Cd, Dvd, BluRay }

/// <summary>Verständlicher Fehler, dessen Text dem Benutzer direkt gezeigt werden kann.</summary>
public class SicherungsFehler(string meldung, Exception? ursache = null) : Exception(meldung, ursache);

/// <summary>Ein Laufwerk, in das eine Disc eingelegt werden kann.</summary>
public interface ILaufwerk
{
    string Name { get; }

    /// <summary>Kennung der eingelegten Disc oder null, wenn das Laufwerk leer ist. Ändert sich beim Disc-Wechsel.</summary>
    string? MediumKennung();

    MedienArt ErmittleMedienArt();
    IDiscQuelle Oeffnen();
    void Auswerfen();
}

/// <summary>Sektorweiser Lesezugriff auf eine eingelegte Disc oder ein Abbild.</summary>
public interface IDiscQuelle : IDisposable
{
    /// <summary>Größe in Byte.</summary>
    long Groesse { get; }

    /// <summary>Vom Betriebssystem gemeldete Datenträgerbezeichnung.</summary>
    string? Bezeichnung { get; }

    /// <summary>Pfad, unter dem das Betriebssystem die Dateien zeigt; null bei Abbildern.</summary>
    string? Dateisystempfad { get; }

    /// <summary>Meldung des Laufwerks zum Kopierschutz; null, wenn es dazu nichts sagt.</summary>
    bool? LaufwerkMeldetKopierschutz { get; }

    /// <summary>Füllt den Puffer vollständig. Position und Länge sind Vielfache von 2048. Wirft IOException bei Lesefehlern.</summary>
    void Lesen(long position, Span<byte> puffer);

    /// <summary>Nimmt einen hängenden Lesezugriff zurück, soweit das geht. Darf aus jedem Faden kommen.</summary>
    void LesenAbbrechen() { }
}

public static class Sektor
{
    public const int Groesse = 2048;
}

/// <summary>Liest ein ISO-Abbild so, als wäre es eine Disc.</summary>
public sealed class AbbildQuelle : IDiscQuelle
{
    private readonly FileStream _datei;

    public AbbildQuelle(string pfad)
    {
        _datei = new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.Read);
        Groesse = _datei.Length;
    }

    public long Groesse { get; }
    public string? Bezeichnung => null;
    public string? Dateisystempfad => null;
    public bool? LaufwerkMeldetKopierschutz => null;

    public void Lesen(long position, Span<byte> puffer)
    {
        _datei.Position = position;
        _datei.ReadExactly(puffer);
    }

    public void Dispose() => _datei.Dispose();
}

/// <summary>Simuliertes Laufwerk: Die Disc gilt als eingelegt, solange die ISO-Datei existiert.</summary>
public sealed class SimuliertesLaufwerk(string isoPfad) : ILaufwerk
{
    public string Name => isoPfad;

    public string? MediumKennung()
    {
        try
        {
            // Solange die Datei noch hineinkopiert wird, lässt sie sich nicht öffnen.
            using var datei = new FileStream(isoPfad, FileMode.Open, FileAccess.Read, FileShare.Read);
            return datei.Length == 0 ? null : $"{datei.Length}|{File.GetLastWriteTimeUtc(isoPfad).Ticks}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public MedienArt ErmittleMedienArt() => MedienArt.Dvd;
    public IDiscQuelle Oeffnen() => new AbbildQuelle(isoPfad);
    public void Auswerfen() { }
}
