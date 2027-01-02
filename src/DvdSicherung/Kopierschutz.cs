namespace DvdSicherung;

/// <summary>Erkennt kopiergeschützte Video-DVDs. Der Schutz wird nur gemeldet, nie umgangen.</summary>
public static class Kopierschutz
{
    public static string Meldung =>
        T("Diese DVD ist kopiergeschützt und lässt sich nicht sichern, auch nicht als ISO oder Ordner. PhonoCrate umgeht keinen Kopierschutz.");

    /// <summary>True, wenn ein Sektor einer VOB-Datei als verschlüsselt gekennzeichnet ist.</summary>
    public static bool IstVerschluesselt(ReadOnlySpan<byte> s)
    {
        // Aufbau: Pack-Kopf (14 Byte plus Füllbytes), danach ein PES-Paket mit zwei Verschlüsselungs-Bits.
        if (s.Length < 28 || s[0] != 0 || s[1] != 0 || s[2] != 1 || s[3] != 0xBA) return false;
        var p = 14 + (s[13] & 7);
        if (s[p] != 0 || s[p + 1] != 0 || s[p + 2] != 1) return false;
        var strom = s[p + 3];
        return (strom == 0xBD || strom is >= 0xC0 and <= 0xEF) && (s[p + 6] & 0xC0) == 0x80 && (s[p + 6] & 0x30) != 0;
    }

    public static bool IstGeschuetzt(IDiscQuelle quelle, DiscInhalt inhalt)
    {
        if (!inhalt.IstVideo) return false;
        if (quelle.LaufwerkMeldetKopierschutz == true) return true;
        int gelesen = 0, fehler = 0;
        var sektor = new byte[Sektor.Groesse];
        foreach (var vob in inhalt.Dateien.Where(IstVob))
        {
            // Kam nach so vielen Versuchen noch nichts, kostet jeder weitere nur Minuten.
            if (gelesen == 0 && fehler >= 6) break;
            using var strom = inhalt.Oeffnen(vob);
            var anzahl = vob.Groesse / Sektor.Groesse;
            // Stichprobe: höchstens 100 gleichmäßig verteilte Sektoren pro Datei. Beim Kopieren wird jeder Sektor geprüft.
            var schritt = Math.Max(1, anzahl / 100);
            for (long i = 0, fehlerHier = 0; i < anzahl && fehlerHier < 3; i += schritt)
            {
                try
                {
                    strom.Position = i * Sektor.Groesse;
                    strom.ReadExactly(sektor);
                    gelesen++;
                }
                catch (IOException) { fehler++; fehlerHier++; continue; }
                if (IstVerschluesselt(sektor)) return true;
            }
        }
        if (gelesen == 0 && fehler > 0)
            throw new SicherungsFehler(T("Die Filme auf dieser DVD sind nicht lesbar. Die Disc ist entweder stark beschädigt oder kopiergeschützt. Es wurde nichts gespeichert."));
        return false;
    }

    public static bool IstVob(DiscDatei d) =>
        d.Pfad.StartsWith("VIDEO_TS/", StringComparison.OrdinalIgnoreCase) && d.Pfad.EndsWith(".VOB", StringComparison.OrdinalIgnoreCase);
}
