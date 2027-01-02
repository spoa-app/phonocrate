namespace DvdSicherung;

/// <summary>Was auf einer Disc ist, zum Anzeigen vor dem Sichern.</summary>
public sealed record DiscAuskunft(MedienArt Art, string Bezeichnung, bool IstVideo, long Groesse, int Dateien, bool Geschuetzt, IReadOnlyList<VideoTitel> Titel)
{
    public static DiscAuskunft Lesen(ILaufwerk laufwerk, Lesevorgang? vorgang = null)
    {
        vorgang ??= new();
        vorgang.Beginne("Disc-Art erfragen");
        var art = laufwerk.ErmittleMedienArt();
        if (art != MedienArt.Dvd) return new(art, "", false, 0, 0, false, []);
        vorgang.Pruefe();
        vorgang.Beginne("Disc öffnen");
        using var quelle = vorgang.Beobachte(laufwerk.Oeffnen());
        vorgang.Beginne("Inhaltsverzeichnis lesen");
        var inhalt = DiscInhalt.Lesen(quelle);
        vorgang.Beginne("Stichprobe auf Kopierschutz");
        var geschuetzt = Kopierschutz.IstGeschuetzt(quelle, inhalt);
        IReadOnlyList<VideoTitel> titel = [];
        if (inhalt.IstVideo && !geschuetzt)
        {
            vorgang.Beginne("Titelliste lesen");
            // Eine unlesbare Titelliste verhindert nur die Anzeige, ein ISO geht trotzdem.
            try { titel = VideoTitel.Lesen(inhalt); }
            catch (SicherungsFehler) { }
        }
        return new(art, inhalt.Bezeichnung, inhalt.IstVideo, quelle.Groesse, inhalt.Dateien.Count, geschuetzt, titel);
    }
}
