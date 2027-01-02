namespace DvdSicherung.Oberflaeche;

public sealed record Wahl(string Text, object Wert)
{
    /// <summary>So lesen Bildschirmleseprogramme die Auswahl vor.</summary>
    public override string ToString() => Text;
}

/// <summary>Entwurf der Einstellungen im Formular. Erst Speichern macht ihn wirksam.</summary>
public sealed class EinstellungenModell : Beobachtbar
{
    private readonly Func<Einstellungen, string?> _speichern;
    private Einstellungen _gespeichert, _entwurf;
    private string _meldung = "";
    private bool _istFehler;

    public EinstellungenModell(Einstellungen e, Func<Einstellungen, string?> speichern)
    {
        _speichern = speichern;
        (_gespeichert, _entwurf) = (e.Kopie(), e.Kopie());
    }

    public Einstellungen Entwurf => _entwurf;
    public string Meldung { get => _meldung; private set => Setze(ref _meldung, value); }
    public bool IstFehler { get => _istFehler; private set => Setze(ref _istFehler, value); }

    public static IReadOnlyList<Wahl> VorhandenWahl => [
        new(T("Neuen Ordner mit Nummer anlegen"), BeiVorhandenemOrdner.Nummerieren),
        new(T("Überschreiben"), BeiVorhandenemOrdner.Ueberschreiben), new(T("Nicht sichern"), BeiVorhandenemOrdner.Abbrechen), new(T("Fragen"), BeiVorhandenemOrdner.Fragen)];
    public static IReadOnlyList<Wahl> GesichertWahl => [
        new(T("Überspringen"), BeiBereitsGesicherterDisc.Ueberspringen), new(T("Noch einmal sichern"), BeiBereitsGesicherterDisc.ErneutSichern), new(T("Fragen"), BeiBereitsGesicherterDisc.Fragen)];
    public static IReadOnlyList<Wahl> LesefehlerWahl => [
        new(T("Abbrechen"), BeiLesefehler.Abbrechen), new(T("Lücken auffüllen und melden (nur ISO)"), BeiLesefehler.Auffuellen)];
    public static IReadOnlyList<Wahl> AuswerfenWahl => [
        new(T("Nach erfolgreicher Sicherung"), Auswerfen.NachErfolg), new(T("Immer"), Auswerfen.Immer), new(T("Nie"), Auswerfen.Nie)];
    // Werte, die nur in der Datei eingetragen sind, bleiben wählbar und gehen beim Übernehmen nicht verloren.
    public IReadOnlyList<Wahl> TempoWahl => MitEigenem(_entwurf.Mp4Tempo,
        new(T("Gründlich, kleinere Dateien"), "slow"), new(T("Mittel"), "medium"), new(T("Schnell, größere Dateien"), "fast"), new(T("Sehr schnell"), "veryfast"));
    public IReadOnlyList<Wahl> CodecWahl => MitEigenem(_entwurf.Mp4VideoCodec,
        new(T("H.264, läuft überall"), "libx264"), new(T("H.265, kleiner, braucht neuere Geräte"), "libx265"));

    private static IReadOnlyList<Wahl> MitEigenem(string wert, params Wahl[] liste) =>
        liste.Any(w => w.Wert.Equals(wert)) ? liste : [.. liste, new(wert, wert)];

    public object? VorhandenWert { get => _entwurf.BeiVorhandenemOrdner; set { if (value is BeiVorhandenemOrdner w) _entwurf.BeiVorhandenemOrdner = w; } }
    public object? GesichertWert { get => _entwurf.BeiBereitsGesicherterDisc; set { if (value is BeiBereitsGesicherterDisc w) _entwurf.BeiBereitsGesicherterDisc = w; } }
    public object? LesefehlerWert { get => _entwurf.BeiLesefehler; set { if (value is BeiLesefehler w) _entwurf.BeiLesefehler = w; } }
    public object? AuswerfenWert { get => _entwurf.Auswerfen; set { if (value is Auswerfen w) _entwurf.Auswerfen = w; } }
    public object? TempoWert { get => _entwurf.Mp4Tempo; set { if (value is string w) _entwurf.Mp4Tempo = w; } }
    public object? CodecWert { get => _entwurf.Mp4VideoCodec; set { if (value is string w) _entwurf.Mp4VideoCodec = w; } }

    public bool VideoMp4 { get => Hat(_entwurf.FormateVideoDvd, Format.Mp4); set => Waehle(_entwurf.FormateVideoDvd, Format.Mp4, value); }
    public bool VideoMkv { get => Hat(_entwurf.FormateVideoDvd, Format.Mkv); set => Waehle(_entwurf.FormateVideoDvd, Format.Mkv, value); }
    public bool VideoIso { get => Hat(_entwurf.FormateVideoDvd, Format.Iso); set => Waehle(_entwurf.FormateVideoDvd, Format.Iso, value); }
    public bool VideoOrdner { get => Hat(_entwurf.FormateVideoDvd, Format.Ordner); set => Waehle(_entwurf.FormateVideoDvd, Format.Ordner, value); }
    public bool DatenIso { get => Hat(_entwurf.FormateDatenDvd, Format.Iso); set => Waehle(_entwurf.FormateDatenDvd, Format.Iso, value); }
    public bool DatenOrdner { get => Hat(_entwurf.FormateDatenDvd, Format.Ordner); set => Waehle(_entwurf.FormateDatenDvd, Format.Ordner, value); }

    private static bool Hat(List<Format> l, Format f) => l.Contains(f);

    private void Waehle(List<Format> l, Format f, bool an)
    {
        l.RemoveAll(x => x == f);
        if (an) l.Add(f);
        Melde(nameof(Vorschau));
    }

    public string Zielordner { get => _entwurf.Zielordner; set { _entwurf.Zielordner = value ?? ""; Melde(); Melde(nameof(Vorschau)); } }
    public string Ordnermuster { get => _entwurf.Ordnermuster; set { _entwurf.Ordnermuster = value ?? ""; Melde(nameof(Vorschau)); } }
    public string Dateimuster { get => _entwurf.Dateimuster; set { _entwurf.Dateimuster = value ?? ""; Melde(nameof(Vorschau)); } }
    public string Titelmuster { get => _entwurf.Titelmuster; set { _entwurf.Titelmuster = value ?? ""; Melde(nameof(Vorschau)); } }
    public string Laufwerke { get => string.Join(", ", _entwurf.Laufwerke); set => _entwurf.Laufwerke = Liste(value); }
    public string Mp4Zusatz { get => string.Join(", ", _entwurf.Mp4Zusatzargumente); set => _entwurf.Mp4Zusatzargumente = Liste(value); }
    public string MkvZusatz { get => string.Join(", ", _entwurf.MkvZusatzargumente); set => _entwurf.MkvZusatzargumente = Liste(value); }

    private static List<string> Liste(string? text) =>
        [.. (text ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    public double Qualitaet
    {
        get => _entwurf.Mp4Qualitaet;
        set { _entwurf.Mp4Qualitaet = (int)Math.Round(value); Melde(); Melde(nameof(QualitaetText)); }
    }

    public string QualitaetText => $"{_entwurf.Mp4Qualitaet}: " + _entwurf.Mp4Qualitaet switch
    {
        <= 17 => T("sehr gut, große Dateien"),
        <= 20 => T("gut, kaum vom Original zu unterscheiden"),
        <= 23 => T("ordentlich, kleinere Dateien"),
        _ => T("sichtbar schwächer, kleine Dateien"),
    };

    /// <summary>Zeigt an einer Beispiel-Disc, wo die Dateien landen.</summary>
    public string Vorschau
    {
        get
        {
            try
            {
                _entwurf.Pruefen();
                var werte = new Dictionary<string, string>
                {
                    ["label"] = "MEIN_FILM", ["art"] = "Video", ["datum"] = DateTime.Now.ToString("yyyy-MM-dd"), ["zeit"] = "20-15-00", ["titel"] = "01", ["dauer"] = "1-42-10",
                };
                var ordner = Path.Combine(_entwurf.ZielordnerPfad(), Namensmuster.AnwendenAlsPfad(_entwurf.Ordnermuster, werte));
                return string.Join(Environment.NewLine, _entwurf.FormateVideoDvd.Order().Select(f => Path.Combine(ordner, f switch
                {
                    Format.Iso => Namensmuster.Anwenden(_entwurf.Dateimuster, werte) + ".iso",
                    Format.Ordner => Namensmuster.Anwenden(_entwurf.Dateimuster, werte) + Path.DirectorySeparatorChar,
                    _ => Namensmuster.Anwenden(_entwurf.Titelmuster, werte) + "." + f.ToString().ToLowerInvariant(),
                })));
            }
            catch (Exception e) when (e is SicherungsFehler or ArgumentException or IOException) { return e.Message; }
        }
    }

    /// <summary>Hier steht etwas, das noch nicht übernommen ist.</summary>
    public bool Geaendert => _entwurf.AlsJson() != _gespeichert.AlsJson();

    public void SetzeAutomatik(bool an) => _entwurf.AutomatischSichern = _gespeichert.AutomatischSichern = an;

    public void Speichern()
    {
        var fehler = _speichern(_entwurf);
        IstFehler = fehler != null;
        Meldung = fehler ?? T("Übernommen. Gilt ab der nächsten DVD.");
        if (fehler == null) _gespeichert = _entwurf.Kopie();
    }

    public void Verwerfen() { Lade(_gespeichert); Meldung = T("Änderungen verworfen."); }

    public void Vorgaben()
    {
        Lade(new Einstellungen { AutomatischSichern = _gespeichert.AutomatischSichern }, merken: false);
        Meldung = T("Standardwerte eingetragen. Sie gelten, sobald du sie übernimmst.");
    }

    public void Lade(Einstellungen e, bool merken = true)
    {
        _entwurf = e.Kopie();
        if (merken) _gespeichert = e.Kopie();
        IstFehler = false;
        Meldung = "";
        Melde(""); // Alle Felder neu anzeigen.
    }
}
