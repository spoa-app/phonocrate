namespace DvdSicherung;

/// <summary>Was auf einer Disc ist, zum Anzeigen vor dem Sichern.</summary>
public sealed record DiscAuskunft(MedienArt Art, string Bezeichnung, bool IstVideo, long Groesse, int Dateien, bool Geschuetzt, IReadOnlyList<VideoTitel> Titel)
{
    public static DiscAuskunft Lesen(ILaufwerk laufwerk)
    {
        var art = laufwerk.ErmittleMedienArt();
        if (art != MedienArt.Dvd) return new(art, "", false, 0, 0, false, []);
        using var quelle = laufwerk.Oeffnen();
        var inhalt = DiscInhalt.Lesen(quelle);
        var geschuetzt = Kopierschutz.IstGeschuetzt(quelle, inhalt);
        IReadOnlyList<VideoTitel> titel = [];
        if (inhalt.IstVideo && !geschuetzt)
        {
            // Eine unlesbare Titelliste verhindert nur die Anzeige, ein ISO geht trotzdem.
            try { titel = VideoTitel.Lesen(inhalt); }
            catch (SicherungsFehler) { }
        }
        return new(art, inhalt.Bezeichnung, inhalt.IstVideo, quelle.Groesse, inhalt.Dateien.Count, geschuetzt, titel);
    }
}
