using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace DvdSicherung;

public enum Status { Gesichert, TeilweiseGesichert, MitLesefehlernGesichert, BereitsGesichert, Kopiergeschuetzt, KeineDvd, Fehlgeschlagen, Abgebrochen }

public sealed record Ergebnis(Status Status, string Meldung, IReadOnlyList<string> Pfade, IReadOnlyList<string> Hinweise)
{
    public bool Erfolgreich => Status is Status.Gesichert or Status.BereitsGesichert or Status.MitLesefehlernGesichert;
}

public sealed record Fortschritt(string Schritt, double Anteil);

/// <summary>Eine Entscheidung, für die in den Einstellungen „Fragen“ steht.</summary>
/// <param name="Antworten">Mögliche Werte von BeiVorhandenemOrdner oder BeiBereitsGesicherterDisc. Der erste ist der vorsichtige.</param>
public sealed record Rueckfrage(string Text, IReadOnlyList<Enum> Antworten);

/// <summary>Sichert eine eingelegte DVD nach den Einstellungen.</summary>
public sealed class Sicherer(Einstellungen einstellungen, IProgress<Fortschritt>? fortschritt = null)
{
    /// <summary>Wartet auf die Antwort. Fehlt jemand zum Fragen, gilt die erste Antwort.</summary>
    public Func<Rueckfrage, CancellationToken, Enum>? Fragen { get; init; }
    /// <summary>Nummern der gewünschten Titel, dazu ein eigener Dateiname oder leer. Null heißt: alle ab der Mindestlänge. ISO und Ordner enthalten immer alles.</summary>
    public IReadOnlyDictionary<int, string>? Auswahl { get; init; }
    /// <summary>Beim Einlegen, ohne Zutun. Dann genügt auch eine frühere Sicherung einzelner Titel.</summary>
    public bool VonSelbst { get; init; }
    private CancellationToken _abbruch;

    private W Frage<W>(string text, params Enum[] antworten) where W : Enum
    {
        Melde(T("Wartet auf deine Antwort"), 0);
        return (W)(Fragen?.Invoke(new(text, antworten), _abbruch) ?? antworten[0]);
    }

    private const string VerlaufName = ".dvdsicherung-verlauf.json";
    private const int BlockSektoren = 512;

    private readonly List<string> _hinweise = [];
    private readonly List<string> _pfade = [];
    private readonly HashSet<long> _defekt = [];

    public Ergebnis Sichern(ILaufwerk laufwerk, CancellationToken abbruch = default)
    {
        _hinweise.Clear();
        _pfade.Clear();
        _defekt.Clear();
        _abbruch = abbruch;
        Ergebnis ergebnis;
        try
        {
            einstellungen.Pruefen();
            using var wach = new Wachhalten();
            ergebnis = SichernIntern(laufwerk, abbruch);
        }
        catch (KopierschutzGefunden) { ergebnis = Bilde(Status.Kopiergeschuetzt, Kopierschutz.Meldung); }
        catch (OperationCanceledException) { ergebnis = Bilde(Status.Abgebrochen, T("Die Sicherung wurde abgebrochen. Unfertige Dateien sind gelöscht.")); }
        catch (SicherungsFehler e) { ergebnis = Bilde(Status.Fehlgeschlagen, e.Message); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ergebnis = Bilde(Status.Fehlgeschlagen, e.Message); }

        if (einstellungen.Auswerfen == Auswerfen.Immer && ergebnis.Status != Status.KeineDvd
            || einstellungen.Auswerfen == Auswerfen.NachErfolg && ergebnis.Erfolgreich)
        {
            try { laufwerk.Auswerfen(); }
            catch (IOException e) { ergebnis = ergebnis with { Hinweise = [.. ergebnis.Hinweise, T($"Auswerfen hat nicht geklappt: {e.Message}")] }; }
        }
        return ergebnis;
    }

    private Ergebnis Bilde(Status status, string meldung) => new(status, meldung, [.. _pfade], [.. _hinweise]);

    private Ergebnis SichernIntern(ILaufwerk laufwerk, CancellationToken abbruch)
    {
        switch (laufwerk.ErmittleMedienArt())
        {
            case MedienArt.Cd: return Bilde(Status.KeineDvd, T("Eingelegt ist eine CD. Dieser Teil sichert nur DVDs."));
            case MedienArt.BluRay: return Bilde(Status.KeineDvd, T("Eingelegt ist eine Blu-ray. Dieser Teil sichert nur DVDs."));
            case MedienArt.Unbekannt: return Bilde(Status.KeineDvd, T("Die Disc-Art ist nicht erkennbar. Es wurde nichts gesichert."));
        }

        using var quelle = laufwerk.Oeffnen();
        // Sonst wartet das Abbrechen, bis das Laufwerk eine schlechte Stelle aufgibt.
        using var zurueck = abbruch.Register(quelle.LesenAbbrechen);
        Melde(T("Disc lesen"), 0);
        var inhalt = DiscInhalt.Lesen(quelle);
        if (!inhalt.HatIso9660 && !inhalt.HatUdf)
            throw new SicherungsFehler(T("Auf der Disc ist kein lesbares DVD-Dateisystem. Vielleicht ist sie leer oder nicht abgeschlossen."));
        if (Kopierschutz.IstGeschuetzt(quelle, inhalt)) throw new KopierschutzGefunden();

        var formate = (inhalt.IstVideo ? einstellungen.FormateVideoDvd : einstellungen.FormateDatenDvd).Distinct().Order().ToList();
        if (Auswahl is { Count: 0 }) formate.RemoveAll(IstFilmformat);
        if (formate.Count == 0) throw new SicherungsFehler(T("Wähle mindestens einen Titel aus."));
        var ziel = einstellungen.ZielordnerPfad();
        Directory.CreateDirectory(ziel);

        var kennung = BerechneKennung(quelle, abbruch);
        var verlaufPfad = Path.Combine(ziel, VerlaufName);
        var verlauf = LiesVerlauf(verlaufPfad);
        if (einstellungen.BeiBereitsGesicherterDisc != BeiBereitsGesicherterDisc.ErneutSichern
            && verlauf.LastOrDefault(v => v.Kennung == kennung && formate.All(v.Formate.Contains) && v.Pfade.All(p => Path.Exists(Path.Combine(ziel, p))) && Deckt(v)) is { } alt
            && (einstellungen.BeiBereitsGesicherterDisc == BeiBereitsGesicherterDisc.Ueberspringen || Frage<BeiBereitsGesicherterDisc>(
                T($"„{inhalt.Bezeichnung}“ ist schon gesichert. Was soll mit dieser DVD geschehen?"), BeiBereitsGesicherterDisc.Ueberspringen, BeiBereitsGesicherterDisc.ErneutSichern) == BeiBereitsGesicherterDisc.Ueberspringen))
        {
            _pfade.AddRange(alt.Pfade.Select(p => Path.Combine(ziel, p)));
            return Bilde(Status.BereitsGesichert, T($"\"{inhalt.Bezeichnung}\" ist schon gesichert."));
        }

        var ffmpeg = formate.Any(IstFilmformat) ? PhonoCrate.Core.FfmpegTool.Find(einstellungen.FfmpegPfad) : null;
        var ohneFfmpeg = formate.Any(IstFilmformat) && ffmpeg == null;
        var ffmpegFehlt = T("Für MP4 und MKV fehlt das Programm ffmpeg. Lade es im Reiter „DVD“ herunter oder wähle dort eine vorhandene ffmpeg.exe aus.");
        if (ohneFfmpeg)
        {
            formate.RemoveAll(IstFilmformat);
            if (formate.Count == 0) throw new SicherungsFehler(ffmpegFehlt);
            _hinweise.Add(ffmpegFehlt);
        }

        PruefePlatz(ziel, quelle.Groesse, formate);
        var jetzt = DateTime.Now;
        var werte = new Dictionary<string, string>
        {
            ["label"] = inhalt.Bezeichnung,
            ["art"] = inhalt.IstVideo ? "Video" : "Daten",
            ["datum"] = jetzt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ["zeit"] = jetzt.ToString("HH-mm-ss", CultureInfo.InvariantCulture),
        };
        var ordner = WaehleOrdner(Path.Combine(ziel, Namensmuster.AnwendenAlsPfad(einstellungen.Ordnermuster, werte)));
        var name = Namensmuster.Anwenden(einstellungen.Dateimuster, werte);
        Directory.CreateDirectory(ordner);

        var fertig = new List<Format>();
        var fehler = new List<string>();
        try
        {
            var isoPfad = Path.Combine(ordner, name + ".iso");
            foreach (var format in formate)
            {
                try
                {
                    // Liegt schon ein ISO vor, muss die Disc für weitere Formate nicht noch einmal gelesen werden.
                    var ausIso = format != Format.Iso && fertig.Contains(Format.Iso) && inhalt.HatIso9660 && (!inhalt.HatUdf || inhalt.IstVideo);
                    using var abbild = ausIso ? new AbbildQuelle(isoPfad) : null;
                    var von = abbild == null ? inhalt : DiscInhalt.Lesen(abbild);
                    switch (format)
                    {
                        case Format.Iso: SchreibeIso(quelle, inhalt, isoPfad, abbruch); break;
                        case Format.Ordner: SchreibeOrdner(von, Path.Combine(ordner, name), abbruch); break;
                        case Format.Mp4 or Format.Mkv: SchreibeFilme(von, format, ffmpeg!, ordner, werte, abbruch); break;
                    }
                    fertig.Add(format);
                }
                catch (Exception e) when (e is SicherungsFehler or IOException or UnauthorizedAccessException)
                {
                    fehler.Add($"{format}: {e.Message}");
                }
            }
        }
        catch (KopierschutzGefunden)
        {
            // Der Schutz kann erst mitten im Film auffallen. Dann bleibt auch von anderen Formaten nichts liegen.
            foreach (var p in _pfade) Loesche(p);
            _pfade.Clear();
            throw;
        }
        finally { LoescheWennLeer(ordner, ziel); }

        if (fertig.Count == 0) throw new SicherungsFehler(string.Join(Environment.NewLine, fehler));
        _hinweise.AddRange(fehler);
        var neuePfade = _pfade.Select(p => Path.GetRelativePath(ziel, p)).ToList();
        // Ältere Einträge zu denselben Pfaden gelten nicht mehr, dort liegen jetzt andere Dateien.
        verlauf.RemoveAll(v => v.Pfade.Intersect(neuePfade, StringComparer.OrdinalIgnoreCase).Any());
        if (_defekt.Count == 0) verlauf.Add(new(kennung, inhalt.Bezeichnung, jetzt, fertig, neuePfade, Auswahl is { } wahl && fertig.Any(IstFilmformat) ? [.. wahl.Keys] : null));
        SchreibeVerlauf(verlaufPfad, verlauf);
        if (fehler.Count > 0 || ohneFfmpeg)
            return Bilde(Status.TeilweiseGesichert, T($"\"{inhalt.Bezeichnung}\" ist nur teilweise gesichert, siehe Hinweise."));
        return _defekt.Count > 0
            ? Bilde(Status.MitLesefehlernGesichert, T($"\"{inhalt.Bezeichnung}\" ist gesichert, aber {_defekt.Count} Sektoren waren unlesbar und wurden mit Nullen gefüllt."))
            : Bilde(Status.Gesichert, T($"\"{inhalt.Bezeichnung}\" ist gesichert."));
    }

    // ---- ISO ----

    private void SchreibeIso(IDiscQuelle quelle, DiscInhalt inhalt, string ziel, CancellationToken abbruch)
    {
        // Bereiche der Filme, in denen jeder Sektor auf Kopierschutz geprüft wird.
        var vobs = inhalt.IstVideo ? inhalt.Dateien.Where(Kopierschutz.IstVob).SelectMany(d => d.Abschnitte).OrderBy(a => a.Position).ToArray() : [];
        bool InVob(long p)
        {
            foreach (var (start, laenge) in vobs)
            {
                if (p < start) return false;
                if (p < start + laenge) return true;
            }
            return false;
        }

        var teil = ziel + ".teil";
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using (var aus = new FileStream(teil, FileMode.Create, FileAccess.Write, FileShare.None, 1))
            {
                var puffer = new byte[BlockSektoren * Sektor.Groesse];
                for (long p = 0; p < quelle.Groesse;)
                {
                    abbruch.ThrowIfCancellationRequested();
                    var block = puffer.AsSpan(0, (int)Math.Min(puffer.Length, quelle.Groesse - p));
                    LiesRobust(quelle, p, block, abbruch);
                    if (vobs.Length > 0)
                        for (var s = 0; s + Sektor.Groesse <= block.Length; s += Sektor.Groesse)
                            if (Kopierschutz.IstVerschluesselt(block.Slice(s, Sektor.Groesse)) && InVob(p + s))
                                throw new KopierschutzGefunden();
                    aus.Write(block);
                    hash.AppendData(block);
                    p += block.Length;
                    Melde(T("ISO schreiben"), (double)p / quelle.Groesse);
                }
                aus.Flush(flushToDisk: true);
            }
            var summe = hash.GetHashAndReset();
            if (einstellungen.NachpruefenNachSchreiben && !summe.AsSpan().SequenceEqual(Pruefsumme(teil, quelle.Groesse, abbruch)))
                throw new SicherungsFehler(T("Die geschriebene ISO-Datei weicht von den gelesenen Daten ab. Prüfe das Ziellaufwerk."));
            File.Move(teil, ziel, overwrite: true);
            _pfade.Add(ziel);
            var summenPfad = ziel + ".sha256";
            if (einstellungen.PruefsummeSpeichern)
            {
                File.WriteAllText(summenPfad, $"{Convert.ToHexStringLower(summe)}  {Path.GetFileName(ziel)}\n");
                _pfade.Add(summenPfad);
            }
            else File.Delete(summenPfad); // Eine alte Prüfsumme würde nach dem Überschreiben nicht mehr passen.
        }
        finally { File.Delete(teil); }
    }

    private byte[] Pruefsumme(string pfad, long groesse, CancellationToken abbruch)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var ein = new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.Read, 1);
        var puffer = new byte[1 << 20];
        long summe = 0;
        for (int n; (n = ein.Read(puffer)) > 0;)
        {
            abbruch.ThrowIfCancellationRequested();
            hash.AppendData(puffer, 0, n);
            Melde(T("ISO nachprüfen"), (double)(summe += n) / groesse);
        }
        return hash.GetHashAndReset();
    }

    /// <summary>Liest einen Block. Bei Fehlern werden die Sektoren einzeln und mehrfach versucht.</summary>
    private void LiesRobust(IDiscQuelle quelle, long position, Span<byte> block, CancellationToken abbruch)
    {
        try { quelle.Lesen(position, block); return; }
        catch (IOException) { }
        for (var s = 0; s < block.Length; s += Sektor.Groesse)
        {
            var sektor = block.Slice(s, Math.Min(Sektor.Groesse, block.Length - s));
            for (var versuch = 0; ; versuch++)
            {
                abbruch.ThrowIfCancellationRequested();
                try { quelle.Lesen(position + s, sektor); break; }
                catch (IOException e)
                {
                    if (versuch < einstellungen.LesefehlerWiederholungen) continue;
                    var nummer = (position + s) / Sektor.Groesse;
                    if (einstellungen.BeiLesefehler == BeiLesefehler.Abbrechen)
                        throw new SicherungsFehler(
                            T($"Sektor {nummer} ist nicht lesbar ({e.Message}). Reinige die Disc, oder stelle BeiLesefehler auf Auffuellen, um den lesbaren Rest zu sichern."), e);
                    sektor.Clear();
                    _defekt.Add(nummer);
                    break;
                }
            }
        }
    }

    // ---- Ordner ----

    private void SchreibeOrdner(DiscInhalt inhalt, string ziel, CancellationToken abbruch)
    {
        if (inhalt.Dateien.Count == 0 && inhalt.HatUdf && !inhalt.HatIso9660)
            throw new SicherungsFehler(T("Dieses Abbild enthält nur ein UDF-Dateisystem. Einzelne Dateien liest das Programm daraus nur im echten Laufwerk. Sichere es als ISO."));
        var teil = ziel + ".teil";
        Loesche(teil);
        try
        {
            Directory.CreateDirectory(teil);
            foreach (var v in inhalt.Verzeichnisse) Directory.CreateDirectory(Path.Combine(teil, AlsZielpfad(v)));
            long gesamt = Math.Max(1, inhalt.Dateien.Sum(d => d.Groesse)), kopiert = 0;
            var vergeben = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var puffer = new byte[64 * Sektor.Groesse];
            foreach (var datei in inhalt.Dateien)
            {
                var relativ = AlsZielpfad(datei.Pfad);
                if (!vergeben.Add(relativ))
                    throw new SicherungsFehler(T($"Zwei Dateien der Disc hätten denselben Namen \"{relativ}\". Sichere diese Disc als ISO."));
                var pfad = Path.Combine(teil, relativ);
                Directory.CreateDirectory(Path.GetDirectoryName(pfad)!);
                var pruefeSchutz = inhalt.IstVideo && Kopierschutz.IstVob(datei);
                try
                {
                    using var ein = inhalt.Oeffnen(datei);
                    using var aus = new FileStream(pfad, FileMode.CreateNew, FileAccess.Write);
                    for (int n; (n = ein.ReadAtLeast(puffer, puffer.Length, throwOnEndOfStream: false)) > 0;)
                    {
                        abbruch.ThrowIfCancellationRequested();
                        for (var s = 0; pruefeSchutz && s + Sektor.Groesse <= n; s += Sektor.Groesse)
                            if (Kopierschutz.IstVerschluesselt(puffer.AsSpan(s, Sektor.Groesse))) throw new KopierschutzGefunden();
                        aus.Write(puffer, 0, n);
                        Melde(T("Dateien kopieren"), (double)(kopiert += n) / gesamt);
                    }
                    if (aus.Length != datei.Groesse) throw new IOException(T("Die Datei ist unvollständig."));
                }
                catch (IOException e) { throw new SicherungsFehler(T($"\"{datei.Pfad}\" lässt sich nicht kopieren: {e.Message}"), e); }
            }
            // Die bisherige Kopie verschwindet erst, wenn die neue an ihrem Platz ist.
            var alt = ziel + ".alt";
            if (Path.Exists(ziel)) { Loesche(alt); Umbenennen(ziel, alt); }
            try { Directory.Move(teil, ziel); }
            catch { if (Path.Exists(alt) && !Path.Exists(ziel)) Umbenennen(alt, ziel); throw; }
            Loesche(alt);
            _pfade.Add(ziel);
        }
        finally { Loesche(teil); }
    }

    private static string AlsZielpfad(string discPfad) =>
        Path.Combine(discPfad.Split('/').Select(Namensmuster.Bereinigen).ToArray());

    // ---- Filme ----

    private static bool IstFilmformat(Format f) => f is Format.Mp4 or Format.Mkv;

    private void SchreibeFilme(DiscInhalt inhalt, Format format, string ffmpeg, string ordner, Dictionary<string, string> werte, CancellationToken abbruch)
    {
        var alle = VideoTitel.Lesen(inhalt).Where(t => t.Zellen.Count > 0 && Auswahl?.ContainsKey(t.Nummer) != false)
            .DistinctBy(t => $"{t.Titelsatz}:{string.Join(",", t.Zellen)}").ToList();
        if (alle.Count == 0) throw new SicherungsFehler(T("Auf der Video-DVD ist kein Film gefunden worden."));
        var titel = alle.Where(t => Auswahl != null || t.Dauer.TotalSeconds >= einstellungen.FilmMindestlaengeSekunden).ToList();
        if (titel.Count == 0)
        {
            titel = [alle.MaxBy(t => t.Dauer)!];
            _hinweise.Add(T($"Kein Film erreicht die Mindestlänge von {einstellungen.FilmMindestlaengeSekunden} Sekunden, deshalb ist nur der längste gespeichert."));
        }
        long gesamt = titel.Sum(t => t.Zellen.Sum(z => z.Bis - z.Von + 1)) * Sektor.Groesse, gelesen = 0;
        var film = new Filmdatei(einstellungen, format, ffmpeg);
        var art = format.ToString().ToUpperInvariant();
        var neu = new List<string>();
        try
        {
            foreach (var t in titel)
            {
                werte["titel"] = t.Nummer.ToString("00", CultureInfo.InvariantCulture);
                werte["dauer"] = t.Dauer.ToString(@"h\-mm\-ss", CultureInfo.InvariantCulture);
                var eigen = Auswahl?.GetValueOrDefault(t.Nummer) ?? "";
                var name = eigen == "" ? Namensmuster.Anwenden(einstellungen.Titelmuster, werte) : Namensmuster.Anwenden("{titel}", new Dictionary<string, string>(werte) { ["titel"] = eigen });
                var endung = "." + format.ToString().ToLowerInvariant();
                var ziel = Path.Combine(ordner, name + endung);
                // Zweimal derselbe Name darf keinen Film verschlucken.
                if (neu.Contains(ziel, StringComparer.OrdinalIgnoreCase)) ziel = Path.Combine(ordner, $"{name} - {werte["titel"]}{endung}");
                var teil = ziel + ".teil";
                try
                {
                    var dauer = film.Schreiben(inhalt, t, teil, n => Melde(T($"{art} schreiben"), (double)(gelesen += n) / gesamt), abbruch);
                    File.Move(teil, ziel, overwrite: true);
                    neu.Add(ziel);
                    if (Math.Abs((dauer - t.Dauer).TotalSeconds) > 2 + t.Dauer.TotalSeconds * 0.02)
                        _hinweise.Add(T($"Titel {t.Nummer} ist laut DVD {t.Dauer:h\\:mm\\:ss} lang, die {art}-Datei aber {dauer:h\\:mm\\:ss}. Bitte prüfe sie."));
                    if (format == Format.Mp4 && t.Untertitel.Count > 0)
                        _hinweise.Add(T($"Titel {t.Nummer} hat Untertitel. MP4 kann sie nicht aufnehmen, ISO und MKV enthalten sie."));
                    if (t.Blickwinkel > 1)
                        _hinweise.Add(T($"Titel {t.Nummer} hat {t.Blickwinkel} Blickwinkel. Die {art}-Datei kann dort Sprünge enthalten, das ISO nicht."));
                }
                finally { File.Delete(teil); }
            }
            _pfade.AddRange(neu);
        }
        catch
        {
            foreach (var p in neu) File.Delete(p);
            throw;
        }
    }

    // ---- Hilfen ----

    private void Melde(string schritt, double anteil) => fortschritt?.Report(new(schritt, Math.Min(1, anteil)));

    private string WaehleOrdner(string wunsch)
    {
        static bool Belegt(string p) => File.Exists(p) || Directory.Exists(p) && Directory.EnumerateFileSystemEntries(p).Any();
        if (!Belegt(wunsch)) return wunsch;
        var wahl = einstellungen.BeiVorhandenemOrdner;
        if (wahl == BeiVorhandenemOrdner.Fragen)
            wahl = Frage<BeiVorhandenemOrdner>(T($"Den Ordner „{wunsch}“ gibt es schon, und er ist nicht leer. Wohin mit dieser DVD?"), BeiVorhandenemOrdner.Nummerieren, BeiVorhandenemOrdner.Ueberschreiben, BeiVorhandenemOrdner.Abbrechen);
        switch (wahl)
        {
            case BeiVorhandenemOrdner.Ueberschreiben: return wunsch;
            case BeiVorhandenemOrdner.Abbrechen: throw new SicherungsFehler(T($"Der Ordner \"{wunsch}\" ist schon belegt."));
        }
        for (var i = 2; ; i++)
            if (!Belegt($"{wunsch} ({i})")) return $"{wunsch} ({i})";
    }

    private static void PruefePlatz(string ziel, long groesse, List<Format> formate)
    {
        DriveInfo info;
        long frei;
        string dateisystem;
        try
        {
            info = new DriveInfo(ziel);
            (frei, dateisystem) = (info.AvailableFreeSpace, info.DriveFormat);
        }
        catch (Exception e) when (e is ArgumentException or IOException or UnauthorizedAccessException) { return; } // Netzwerkpfade
        var bedarf = groesse * formate.Count;
        if (frei < bedarf)
            throw new SicherungsFehler(T($"Im Zielordner sind nur {frei / 1e9:0.0} GB frei, gebraucht werden bis zu {bedarf / 1e9:0.0} GB."));
        if (dateisystem.StartsWith("FAT", StringComparison.OrdinalIgnoreCase) && groesse > uint.MaxValue && formate.Contains(Format.Iso))
            throw new SicherungsFehler(T("Das Ziellaufwerk ist mit FAT32 formatiert und kann keine Dateien über 4 GB speichern. Wähle ein Laufwerk mit NTFS oder exFAT."));
    }

    private static string BerechneKennung(IDiscQuelle quelle, CancellationToken abbruch)
    {
        var anfang = new byte[Math.Min(quelle.Groesse / Sektor.Groesse, 512) * Sektor.Groesse];
        try { quelle.Lesen(0, anfang); }
        catch (IOException)
        {
            // Unlesbare Sektoren zählen als leer, damit auch eine beschädigte Disc eine Kennung hat.
            for (var p = 0; p < anfang.Length; p += Sektor.Groesse)
            {
                abbruch.ThrowIfCancellationRequested();
                try { quelle.Lesen(p, anfang.AsSpan(p, Sektor.Groesse)); }
                catch (IOException) { anfang.AsSpan(p, Sektor.Groesse).Clear(); }
            }
        }
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(BitConverter.GetBytes(quelle.Groesse));
        hash.AppendData(anfang);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private sealed record Eintrag(string Kennung, string Bezeichnung, DateTime Zeitpunkt, List<Format> Formate, List<string> Pfade, List<int>? Titel = null);

    /// <summary>Ist mit dieser früheren Sicherung schon alles da, was jetzt gewünscht ist? Eigene Auswahl und eigene Namen gelten nur als gesichert, wenn es dieselben Titel sind.</summary>
    private bool Deckt(Eintrag v) => Auswahl == null ? VonSelbst || v.Titel == null : Auswahl.Count == 0 || v.Titel != null && Auswahl.Keys.All(v.Titel.Contains) && Auswahl.Values.All(n => n == "");

    private List<Eintrag> LiesVerlauf(string pfad)
    {
        try { return File.Exists(pfad) ? JsonSerializer.Deserialize<List<Eintrag>>(File.ReadAllText(pfad)) ?? [] : []; }
        catch (JsonException)
        {
            File.Move(pfad, pfad + ".defekt", overwrite: true);
            _hinweise.Add(T("Der Verlauf früherer Sicherungen war beschädigt und beginnt neu."));
            return [];
        }
    }

    private static void SchreibeVerlauf(string pfad, List<Eintrag> verlauf) => PhonoCrate.Core.SafeFile.Write(pfad, JsonSerializer.Serialize(verlauf));

    private static void Umbenennen(string von, string nach) { if (Directory.Exists(von)) Directory.Move(von, nach); else File.Move(von, nach); }

    private static void Loesche(string pfad)
    {
        if (Directory.Exists(pfad)) Directory.Delete(pfad, recursive: true);
        else File.Delete(pfad);
    }

    private static void LoescheWennLeer(string ordner, string wurzel)
    {
        while (ordner.Length > wurzel.Length && Directory.Exists(ordner) && !Directory.EnumerateFileSystemEntries(ordner).Any())
        {
            Directory.Delete(ordner);
            ordner = Path.GetDirectoryName(ordner)!;
        }
    }
}
