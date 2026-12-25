using System.Buffers.Binary;
using System.Text;

namespace DvdSicherung;

public sealed record Tonspur(int StromId, string? Sprache);

/// <summary>Ein Film oder eine Folge auf einer Video-DVD.</summary>
public sealed record VideoTitel(
    int Nummer, int Titelsatz, TimeSpan Dauer, int Blickwinkel,
    IReadOnlyList<(long Von, long Bis)> Zellen, IReadOnlyList<TimeSpan> Kapitel,
    IReadOnlyList<Tonspur> Tonspuren, IReadOnlyList<Tonspur> Untertitel)
{
    /// <summary>Liest die Titelliste aus den IFO-Dateien. Aufbau siehe dvd.sourceforge.net/dvdinfo.</summary>
    public static List<VideoTitel> Lesen(DiscInhalt inhalt)
    {
        try
        {
            var vmg = LiesDatei(inhalt, "VIDEO_TS/VIDEO_TS.IFO");
            if (Encoding.ASCII.GetString(vmg, 0, 12) != "DVDVIDEO-VMG") throw new InvalidDataException();
            var tabelle = (int)U32(vmg, 0xC4) * Sektor.Groesse;
            var saetze = new Dictionary<int, byte[]>();
            var titel = new List<VideoTitel>();
            for (var i = 0; i < U16(vmg, tabelle); i++)
            {
                var e = tabelle + 8 + i * 12;
                int satz = vmg[e + 6], nummerImSatz = vmg[e + 7];
                if (!saetze.TryGetValue(satz, out var vts))
                    saetze[satz] = vts = LiesDatei(inhalt, $"VIDEO_TS/VTS_{satz:00}_0.IFO");
                titel.Add(LiesTitel(vts, i + 1, satz, nummerImSatz, vmg[e + 1]));
            }
            return titel;
        }
        catch (Exception e) when (e is IndexOutOfRangeException or ArgumentException or InvalidDataException or IOException)
        {
            throw new SicherungsFehler(T("Die Titelliste der Video-DVD ist nicht lesbar. Als ISO lässt sich die Disc trotzdem sichern."), e);
        }
    }

    private static VideoTitel LiesTitel(byte[] vts, int nummer, int satz, int nummerImSatz, int blickwinkel)
    {
        int ptt = (int)U32(vts, 0xC8) * Sektor.Groesse, pgci = (int)U32(vts, 0xCC) * Sektor.Groesse;
        var anzahlTitel = U16(vts, ptt);
        var von = (int)U32(vts, ptt + 8 + (nummerImSatz - 1) * 4);
        var bis = nummerImSatz < anzahlTitel ? (int)U32(vts, ptt + 8 + nummerImSatz * 4) : (int)U32(vts, ptt + 4) + 1;

        var ketten = new List<int>();
        var kapitelStarts = new HashSet<(int Kette, int Programm)>();
        for (var p = ptt + von; p + 4 <= ptt + bis; p += 4)
        {
            int kette = U16(vts, p), programm = U16(vts, p + 2);
            if (kette == 0) continue;
            if (!ketten.Contains(kette)) ketten.Add(kette);
            kapitelStarts.Add((kette, programm));
        }

        var zellen = new List<(long, long)>();
        var kapitel = new List<TimeSpan>();
        var ton = new List<Tonspur>();
        var untertitel = new List<Tonspur>();
        var zeit = TimeSpan.Zero;
        foreach (var kette in ketten)
        {
            var pgc = pgci + (int)U32(vts, pgci + 8 + (kette - 1) * 8 + 4);
            int programme = vts[pgc + 2], anzahlZellen = vts[pgc + 3];
            int karte = pgc + U16(vts, pgc + 0xE6), wiedergabe = pgc + U16(vts, pgc + 0xE8);
            if (ton.Count == 0) LiesSpuren(vts, pgc, ton, untertitel);
            for (var z = 0; z < anzahlZellen; z++)
            {
                for (var p = 1; p <= programme; p++)
                    if (vts[karte + p - 1] == z + 1 && kapitelStarts.Contains((kette, p))) kapitel.Add(zeit);
                var c = wiedergabe + z * 24;
                // Von mehreren Blickwinkeln zählt nur der erste.
                if ((vts[c] >> 4 & 3) == 1 && vts[c] >> 6 != 1) continue;
                zellen.Add((U32(vts, c + 8), U32(vts, c + 20)));
                zeit += Zeit(vts, c + 4);
            }
        }
        return new VideoTitel(nummer, satz, zeit, blickwinkel, zellen, kapitel, ton, untertitel);
    }

    private static void LiesSpuren(byte[] vts, int pgc, List<Tonspur> ton, List<Tonspur> untertitel)
    {
        for (var i = 0; i < Math.Min((int)U16(vts, 0x202), 8); i++)
        {
            var steuerung = vts[pgc + 0x0C + i * 2];
            if ((steuerung & 0x80) == 0) continue;
            var a = 0x204 + i * 8;
            int? basis = (vts[a] >> 5) switch { 0 => 0x80, 2 or 3 => 0x1C0, 4 => 0xA0, 6 => 0x88, _ => null };
            if (basis is { } b) ton.Add(new(b + (steuerung & 7), Sprache(vts, a + 2)));
        }
        var breitbild = (vts[0x200] >> 2 & 3) == 3;
        for (var i = 0; i < Math.Min((int)U16(vts, 0x254), 32); i++)
        {
            var s = pgc + 0x1C + i * 4;
            if ((vts[s] & 0x80) == 0) continue;
            untertitel.Add(new(0x20 + (vts[breitbild ? s + 1 : s] & 0x1F), Sprache(vts, 0x256 + i * 6 + 2)));
        }
    }

    private static string? Sprache(byte[] d, int p) =>
        char.IsAsciiLetter((char)d[p]) && char.IsAsciiLetter((char)d[p + 1]) ? $"{(char)d[p]}{(char)d[p + 1]}".ToLowerInvariant() : null;

    private static TimeSpan Zeit(byte[] d, int p)
    {
        static int Bcd(int b) => (b >> 4) * 10 + (b & 15);
        var bilder = Bcd(d[p + 3] & 0x3F);
        var rate = d[p + 3] >> 6 == 3 ? 30000 / 1001.0 : 25.0;
        return new TimeSpan(Bcd(d[p]), Bcd(d[p + 1]), Bcd(d[p + 2])) + TimeSpan.FromSeconds(bilder / rate);
    }

    private static byte[] LiesDatei(DiscInhalt inhalt, string pfad)
    {
        // Zu jeder IFO-Datei gibt es eine Sicherungskopie mit der Endung BUP.
        Exception? letzter = null;
        foreach (var name in new[] { pfad, Path.ChangeExtension(pfad, ".BUP") })
        {
            if (inhalt.Finde(name) is not { } datei || datei.Groesse > 32 << 20) continue;
            try
            {
                using var strom = inhalt.Oeffnen(datei);
                var daten = new byte[datei.Groesse];
                strom.ReadExactly(daten);
                return daten;
            }
            catch (IOException e) { letzter = e; }
        }
        throw new InvalidDataException(pfad, letzter);
    }

    private static uint U32(byte[] d, int p) => BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(p));
    private static ushort U16(byte[] d, int p) => BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(p));
}
