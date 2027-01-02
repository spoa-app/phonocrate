using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Threading;
using PhonoCrate.Core;

namespace DvdSicherung.Oberflaeche;

public abstract class Beobachtbar : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Melde([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));

    protected bool Setze<T>(ref T feld, T wert, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(feld, wert)) return false;
        feld = wert;
        Melde(name);
        return true;
    }
}

public sealed class TitelZeile(int nummer, string name, string dauer, string kapitel, string sprachen, bool vorgabe) : Beobachtbar
{
    private bool _wirdGesichert = vorgabe;
    private string _eigenerName = "";

    public int Nummer => nummer;
    public string Name => name;
    public string Dauer => dauer;
    public string Kapitel => kapitel;
    public string Sprachen => sprachen;
    /// <summary>So stünde der Haken ohne Zutun.</summary>
    public bool Vorgabe { get; } = vorgabe;
    public bool WirdGesichert { get => _wirdGesichert; set { if (Setze(ref _wirdGesichert, value)) Melde(nameof(Deckkraft)); } }
    /// <summary>Name der Filmdatei. Leer heißt: nach dem Muster aus den Einstellungen.</summary>
    public string EigenerName { get => _eigenerName; set => Setze(ref _eigenerName, value ?? ""); }
    public string NameFuer => T($"Dateiname für {name}");
    public double Deckkraft => WirdGesichert ? 1 : 0.55;
}

public sealed record ErgebnisZeile(string Name, string Zeit, string Zustand, bool Gut, string Meldung, IReadOnlyList<string> Hinweise, string? Ordner)
{
    public bool HatOrdner => Ordner != null;
}

/// <summary>Zustand der Oberfläche. Ein Hintergrundfaden beobachtet die Laufwerke und sichert nacheinander.</summary>
public sealed class DvdModell : Beobachtbar
{
    private readonly string _einstellungsdatei;
    private readonly Func<Einstellungen, IEnumerable<ILaufwerk>> _laufwerke;
    private readonly CancellationTokenSource _ende = new();
    private readonly AutoResetEvent _wecker = new(false);
    private readonly Lock _sperre = new();
    private CancellationTokenSource? _abbruch;
    private ILaufwerk? _auftrag, _eingelegt, _zuletzt;
    private Task _arbeit = Task.CompletedTask;
    private volatile Einstellungen _einstellungen;

    public DvdModell(string einstellungsdatei, Func<Einstellungen, IEnumerable<ILaufwerk>>? laufwerke = null)
    {
        _einstellungsdatei = einstellungsdatei;
        _laufwerke = laufwerke ?? (e => OperatingSystem.IsWindows() ? Waechter.EchteLaufwerke(e) : []);
        try { _einstellungen = Einstellungen.Laden(einstellungsdatei); }
        catch (Exception e) when (e is SicherungsFehler or IOException or UnauthorizedAccessException)
        {
            _einstellungen = new Einstellungen();
            _stoerung = T($"Die gespeicherten Einstellungen sind nicht lesbar, es gelten die Vorgaben. {e.Message}");
        }
        Formular = new EinstellungenModell(_einstellungen, Uebernehmen);
    }

    public EinstellungenModell Formular { get; }
    public ObservableCollection<TitelZeile> Titel { get; } = [];
    public ObservableCollection<ErgebnisZeile> Ergebnisse { get; } = [];

    private string _ueberschrift = T("Laufwerke werden gesucht …"), _untertitel = "", _schritt = "", _restzeit = "";
    private string? _stoerung;
    private double _anteil;
    private bool _laeuft, _kannSichern, _ffmpegFehlt, _wirdInstalliert;

    public string Ueberschrift { get => _ueberschrift; private set => Setze(ref _ueberschrift, value); }
    public string Untertitel { get => _untertitel; private set => Setze(ref _untertitel, value); }
    public string Schritt { get => _schritt; private set => Setze(ref _schritt, value); }
    public string Restzeit { get => _restzeit; private set => Setze(ref _restzeit, value); }
    public double Prozent { get => _anteil; private set => Setze(ref _anteil, value); }
    public bool KannSichern { get => _kannSichern; private set => Setze(ref _kannSichern, value); }
    public bool FfmpegFehlt { get => _ffmpegFehlt; private set => Setze(ref _ffmpegFehlt, value); }
    public string? Stoerung { get => _stoerung; private set { if (Setze(ref _stoerung, value)) Melde(nameof(HatStoerung)); } }
    public bool HatStoerung => Stoerung != null;
    public bool HatTitel => Titel.Count > 0;
    private static bool IstFilm(Format f) => f is Format.Mp4 or Format.Mkv;
    /// <summary>Die Haken gelten nur, wenn Filmdateien entstehen.</summary>
    public bool KannWaehlen => HatTitel && Bereit && _einstellungen.FormateVideoDvd.Any(IstFilm);
    public bool HatGanzes => HatTitel && _einstellungen.FormateVideoDvd.Any(f => !IstFilm(f));
    public void WaehleTitel(bool alle) { foreach (var t in Titel) t.WirdGesichert = alle; }

    /// <summary>Was von der Vorgabe abweicht, gilt als eigene Auswahl. Null heißt: wie vorgegeben.</summary>
    private IReadOnlyDictionary<int, string>? Auswahl() => !HatTitel || Titel.All(t => t.WirdGesichert == t.Vorgabe && t.EigenerName.Trim() == "") ? null
        : Titel.Where(t => t.WirdGesichert).ToDictionary(t => t.Nummer, t => t.EigenerName.Trim());

    private void MeldeTitel() { foreach (var name in new[] { nameof(HatTitel), nameof(KannWaehlen), nameof(HatGanzes) }) Melde(name); }
    public bool HatErgebnisse => Ergebnisse.Count > 0;
    public bool Bereit => !Laeuft;
    public bool KannInstallieren => !_wirdInstalliert;
    private static string InstallVorgabe => T("ffmpeg herunterladen (39 MB)");
    private string _installText = InstallVorgabe;
    public string InstallText { get => _installText; private set => Setze(ref _installText, value); }
    /// <summary>Solange das Hauptprogramm die Laufwerke selbst braucht, sieht die Überwachung nicht nach.</summary>
    public Func<bool> Pausiert { get; init; } = () => false;
    /// <summary>Eine DVD wurde eingelegt.</summary>
    public event Action? DvdErkannt;
    /// <summary>Name des Laufwerks und warum sich die Disc nicht lesen oder sichern lässt. Null heißt: erkannt, alles in Ordnung.</summary>
    public event Action<string, string?>? DiscGelesen;
    public event Action<string>? DiscEntnommen;
    public string Zielordner => _einstellungen.ZielordnerPfad();

    /// <summary>Name des Laufwerks, aus dem gerade gesichert wird. Gilt schon, bevor das Fenster davon weiß.</summary>
    public string? Sichert => _sichert;
    private volatile string? _sichert;

    public bool Laeuft
    {
        get => _laeuft;
        private set { if (Setze(ref _laeuft, value)) { Melde(nameof(Bereit)); Melde(nameof(LaufwerkFrei)); Melde(nameof(KannAbbrechen)); Melde(nameof(KannWaehlen)); } }
    }

    private bool _liest;
    /// <summary>Eine Disc wird eingelesen, und das dauert schon etwas.</summary>
    private bool Liest { set { if (Setze(ref _liest, value)) Melde(nameof(KannAbbrechen)); } }
    public bool KannAbbrechen => Laeuft || _liest;

    /// <summary>Der Schalter auf der Startseite wirkt sofort und wird gleich gespeichert.</summary>
    public bool Automatik
    {
        get => _einstellungen.AutomatischSichern;
        set
        {
            if (value == _einstellungen.AutomatischSichern) return;
            var neu = _einstellungen.Kopie();
            neu.AutomatischSichern = value;
            try { neu.Speichern(_einstellungsdatei); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Stoerung = T($"Einstellung nicht gespeichert: {e.Message}"); }
            _einstellungen = neu;
            Formular.SetzeAutomatik(value);
            Melde();
        }
    }

    // ---- Aktionen aus der Oberfläche ----

    public void Starten()
    {
        _arbeit = Task.Factory.StartNew(Arbeite, TaskCreationOptions.LongRunning);
        PruefeFfmpeg();
    }

    public void JetztSichern()
    {
        if (Pausiert()) Stoerung = PauseText;
        else if (Auswahl() is { } wahl)
        {
            if (wahl.Count == 0 && _einstellungen.FormateVideoDvd.All(IstFilm)) Stoerung = T("Wähle mindestens einen Titel aus.");
            else Beauftrage(_eingelegt, wahl);
        }
        else Beauftrage(_eingelegt);
    }
    private static string PauseText => T("Das Laufwerk wird gerade für CDs gebraucht.");

    // ---- Rückfragen ----

    private TaskCompletionSource<Enum>? _antwort;
    public Rueckfrage? Frage { get; private set; }
    public string FrageText => Frage?.Text ?? "";
    public bool HatFrage => Frage != null;
    public IReadOnlyList<Wahl> Antworten => Frage == null ? [] : [.. Frage.Antworten.Select(a => EinstellungenModell.VorhandenWahl.Concat(EinstellungenModell.GesichertWahl).First(w => w.Wert.Equals(a)))];
    /// <summary>Die Sicherung wartet auf eine Antwort.</summary>
    public event Action? FrageGestellt;

    public void Antworte(object wert) => _antwort?.TrySetResult((Enum)wert);

    private Enum StelleFrage(Rueckfrage frage, CancellationToken abbruch)
    {
        var antwort = _antwort = new(TaskCreationOptions.RunContinuationsAsynchronously);
        void Zeigen(Rueckfrage? f) => Zeige(() =>
        {
            Frage = f;
            foreach (var name in new[] { nameof(FrageText), nameof(HatFrage), nameof(Antworten) }) Melde(name);
            if (f != null) FrageGestellt?.Invoke();
        });
        Zeigen(frage);
        try { antwort.Task.Wait(abbruch); return antwort.Task.Result; }
        finally { Zeigen(null); }
    }

    // ---- Auswerfen und neu einlesen ----

    private bool _auswerfen, _neuLesen, _beschaeftigt;
    public bool LaufwerkFrei => !Laeuft && !_beschaeftigt;

    public void Auswerfen() => Laufwerksbefehl(ref _auswerfen);
    public void NeuLesen() => Laufwerksbefehl(ref _neuLesen);

    private void Laufwerksbefehl(ref bool befehl)
    {
        if (!LaufwerkFrei) return;
        if (Pausiert()) { Stoerung = PauseText; return; }
        lock (_sperre) befehl = true;
        _beschaeftigt = true;
        Melde(nameof(LaufwerkFrei));
        _wecker.Set();
    }

    // ---- Laufwerke, die nicht antworten ----

    /// <summary>Schreibt ins Fehlerprotokoll des Programms.</summary>
    public Action<string> Notiere { get; init; } = _ => { };
    /// <summary>Hier läuft noch ein Zugriff, auf den niemand mehr wartet.</summary>
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Task> _haengt = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool _leseAbbruch;
    /// <summary>Die Überschrift gehört einem Laufwerk, das auf sich warten ließ.</summary>
    private bool _verdraengt;

    /// <summary>Antwortet dieses Laufwerk gerade nicht? Andere Teile des Programms lassen es dann in Ruhe.</summary>
    public bool Haengt(string name)
    {
        var treffer = _haengt.FirstOrDefault(h => h.Key.TrimEnd(':', '\\').Equals(name.TrimEnd(':', '\\'), StringComparison.OrdinalIgnoreCase));
        if (treffer.Value == null) return false;
        if (!treffer.Value.IsCompleted) return true;
        _haengt.TryRemove(treffer);
        return false;
    }

    private string? Kennung(ILaufwerk laufwerk) => Warte(laufwerk, new(), _ => laufwerk.MediumKennung(), _eingelegt == null);

    /// <summary>Fragt das Laufwerk in einem eigenen Faden. So bleibt alles andere bedienbar, auch wenn es nie antwortet.</summary>
    private W Warte<W>(ILaufwerk laufwerk, Lesevorgang vorgang, Func<Lesevorgang, W> frage, bool zeigt = true)
    {
        var aufgabe = Task.Factory.StartNew(() => frage(vorgang), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var grenze = TimeSpan.FromSeconds(_einstellungen.EinlesenSekunden);
        var (gezeigt, lange, gestoert) = (false, false, false);
        _leseAbbruch = false;
        try
        {
            while (Task.WaitAny([aufgabe], 50) < 0)
            {
                if (!gezeigt && vorgang.Dauer.TotalSeconds > 1) { gezeigt = true; Zeige(() => Liest = true); }
                if (!lange && vorgang.Dauer.TotalSeconds > 10)
                {
                    lange = true;
                    if (!zeigt) continue;
                    (_zuletzt, _verdraengt) = (laufwerk, true);
                    Zeige(() => (Ueberschrift, Untertitel) = (T("Disc wird gelesen …"), T($"{laufwerk.Name}: Das dauert länger als üblich. Du kannst warten, abbrechen oder die Disc auswerfen.")));
                }
                lock (_sperre)
                {
                    gestoert = _leseAbbruch || _auswerfen || _neuLesen || _auftrag != null || _ende.IsCancellationRequested;
                    // Nach der ISO-Datei ist die Disc wieder dran.
                    if (_auftrag != null) _neuLesen = true;
                }
                // Liest es zwar, kommt aber trotzdem nie ans Ziel, ist irgendwann auch Schluss.
                if (!gestoert && vorgang.Stille < grenze && vorgang.Dauer < 5 * grenze) continue;
                var stand = vorgang.Stand;
                vorgang.Abbrechen();
                if (Task.WaitAny([aufgabe], 1000) < 0) _haengt[laufwerk.Name] = aufgabe;
                _ = aufgabe.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
                Notiere($"{laufwerk.Name} {(gestoert ? "Einlesen abgebrochen" : "Zeitgrenze beim Einlesen")}. {stand}{(Haengt(laufwerk.Name) ? ". Das Laufwerk antwortet weiter nicht." : "")}");
                if (gestoert) throw new OperationCanceledException();
                throw new SicherungsFehler(T($"Die Disc in {laufwerk.Name} ließ sich in {vorgang.Dauer.TotalSeconds:0} Sekunden nicht einlesen. Vielleicht ist sie verschmutzt, beschädigt oder kopiergeschützt. Wirf sie aus, wisch sie ab und versuch es noch einmal.")
                    + (_laufwerke(_einstellungen).Skip(1).Any() ? " " + T("Hilft das nicht, probier die Disc im anderen Laufwerk.") : ""));
            }
            if (lange) Notiere($"{laufwerk.Name} Einlesen dauerte lange. {vorgang.Stand}");
            return aufgabe.GetAwaiter().GetResult();
        }
        finally { if (gezeigt) Zeige(() => Liest = false); }
    }

    private void WirfAus(ILaufwerk laufwerk)
    {
        var aufgabe = Task.Factory.StartNew(laufwerk.Auswerfen, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        if (Task.WaitAny([aufgabe], 20_000) == 0) { aufgabe.GetAwaiter().GetResult(); return; }
        _ = aufgabe.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
        Notiere($"{laufwerk.Name} Auswerfen: keine Antwort in 20 s");
        throw new IOException(T("Das Laufwerk antwortet nicht. Drück die Taste am Laufwerk. Hilft das nicht, starte den PC neu."));
    }

    /// <summary>Im Hintergrundfaden, denn ein Laufwerk kann auf sich warten lassen.</summary>
    private void FuehreAus(Waechter waechter)
    {
        bool auswerfen, neuLesen;
        lock (_sperre) (auswerfen, neuLesen, _auswerfen, _neuLesen) = (_auswerfen, _neuLesen, false, false);
        if (!auswerfen && !neuLesen) return;
        try
        {
            if (neuLesen && _laufwerke(_einstellungen).FirstOrDefault(l => Haengt(l.Name)) is { } stumm) Zeige(() => Stoerung = T($"Das Laufwerk {stumm.Name} antwortet noch nicht. Wirf die Disc aus oder warte einen Moment."));
            else if (neuLesen) { waechter.Vergessen(); _eingelegt = null; }
            else if ((_eingelegt ?? _zuletzt ?? _laufwerke(_einstellungen).FirstOrDefault()) is { } laufwerk) WirfAus(laufwerk);
            else Zeige(() => Stoerung = T("Kein DVD-Laufwerk gefunden"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SicherungsFehler) { Zeige(() => Stoerung = T($"Auswerfen hat nicht geklappt: {e.Message}")); }
        finally { Zeige(() => { _beschaeftigt = false; Melde(nameof(LaufwerkFrei)); }); }
    }

    public void IsoSichern(string pfad) => Beauftrage(new SimuliertesLaufwerk(pfad));
    public void MeldeProblem(string text) { if (text != "") Stoerung = text; }
    public void StoerungSchliessen() => Stoerung = null;

    private IReadOnlyDictionary<int, string>? _wahl;

    private void Beauftrage(ILaufwerk? laufwerk, IReadOnlyDictionary<int, string>? wahl = null)
    {
        if (Laeuft || laufwerk == null) return;
        lock (_sperre) (_auftrag, _wahl) = (laufwerk, wahl);
        _wecker.Set();
    }

    public void Abbrechen()
    {
        _leseAbbruch = true;
        lock (_sperre) _abbruch?.Cancel();
        if (Laeuft) Schritt = T("Wird abgebrochen …");
    }

    public async Task Beenden()
    {
        _ende.Cancel();
        _wecker.Set();
        Abbrechen();
        await _arbeit;
    }

    public async Task InstalliereFfmpeg()
    {
        if (!KannInstallieren) return;
        _wirdInstalliert = true;
        Melde(nameof(KannInstallieren));
        try
        {
            using var http = OnlineData.CreateClient();
            await FfmpegTool.DownloadAsync(http, new Progress<double>(a => { if (_wirdInstalliert) InstallText = T($"Wird geladen, {a * 100:0} %"); }), _ende.Token);
            if (_einstellungen.FfmpegPfad != FfmpegTool.Automatic) WaehleFfmpeg(FfmpegTool.Automatic);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or OperationCanceledException) { Stoerung = e.Message; }
        _wirdInstalliert = false;
        InstallText = InstallVorgabe;
        Melde(nameof(KannInstallieren));
        PruefeFfmpeg();
    }

    public void WaehleFfmpeg(string pfad)
    {
        var neu = _einstellungen.Kopie();
        neu.FfmpegPfad = pfad;
        if (Uebernehmen(neu) is { } fehler) Stoerung = fehler;
        else Formular.Lade(neu);
    }

    /// <summary>Speichert neue Einstellungen. Gibt bei Problemen den Fehlertext zurück.</summary>
    private string? Uebernehmen(Einstellungen neu)
    {
        try { neu.Speichern(_einstellungsdatei); }
        catch (Exception e) when (e is SicherungsFehler or IOException or UnauthorizedAccessException) { return e.Message; }
        _einstellungen = neu.Kopie();
        Melde(nameof(Automatik));
        Melde(nameof(Zielordner));
        MeldeTitel();
        PruefeFfmpeg();
        _wecker.Set();
        return null;
    }

    private void PruefeFfmpeg()
    {
        var e = _einstellungen;
        var noetig = e.FormateVideoDvd.Any(f => f is Format.Mp4 or Format.Mkv);
        Task.Run(() => noetig && FfmpegTool.Find(e.FfmpegPfad) == null).ContinueWith(t => Zeige(() => FfmpegFehlt = t.Result));
    }

    // ---- Hintergrund ----

    private static void Zeige(Action aktion) => Dispatcher.UIThread.Post(aktion);

    private void Arbeite()
    {
        var waechter = new Waechter(() => _laufwerke(_einstellungen).Where(l => !Haengt(l.Name)), BeiNeuerDisc, t => Zeige(() => Stoerung = t), Kennung);
        var war = "";
        while (!_ende.IsCancellationRequested)
        {
            ILaufwerk? auftrag;
            IReadOnlyDictionary<int, string>? wahl;
            lock (_sperre) (auftrag, wahl, _auftrag) = (_auftrag, _wahl, null);
            try
            {
                if (auftrag != null) Sichere(auftrag, wahl);
                FuehreAus(waechter);
                if (Pausiert())
                {
                    if (_eingelegt == null && war != PauseText)
                    {
                        war = PauseText;
                        Zeige(() => (Ueberschrift, Untertitel) = (T("DVD-Erkennung pausiert"), PauseText));
                    }
                    _wecker.WaitOne(TimeSpan.FromSeconds(1));
                    continue;
                }
                waechter.Runde(_ende.Token);
                if (_eingelegt is { } weg && !Haengt(weg.Name) && Kennung(weg) == null) { Zeige(() => DiscEntnommen?.Invoke(weg.Name)); _eingelegt = null; war = ""; }
                if (_eingelegt == null)
                {
                    if (_verdraengt) (_verdraengt, war) = (false, "");
                    var namen = string.Join(", ", _laufwerke(_einstellungen).Select(l => l.Name));
                    if (namen != war || war == "") ZeigeLeer(namen);
                    war = namen;
                }
                else war = "";
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                // Der Faden muss weiterlaufen, sonst würde keine DVD mehr erkannt.
                Zeige(() => Stoerung = e.Message);
            }
            _wecker.WaitOne(TimeSpan.FromSeconds(_einstellungen.AbfrageSekunden));
        }
    }

    private void ZeigeLeer(string namen) => Zeige(() =>
    {
        Titel.Clear();
        MeldeTitel();
        KannSichern = false;
        Ueberschrift = namen == "" ? T("Kein DVD-Laufwerk gefunden") : T("Leg eine DVD ein");
        Untertitel = namen == "" ? T("Schließ ein Laufwerk an oder sichere eine ISO-Datei.") : T($"Beobachtet: {namen}");
    });

    private void BeiNeuerDisc(ILaufwerk laufwerk)
    {
        _eingelegt = _zuletzt = laufwerk;
        Zeige(() => { Ueberschrift = T("Disc wird gelesen …"); Untertitel = laufwerk.Name; KannSichern = false; Titel.Clear(); MeldeTitel(); });
        DiscAuskunft a;
        var vorgang = new Lesevorgang();
        try { a = Warte(laufwerk, vorgang, v => DiscAuskunft.Lesen(laufwerk, v)); }
        catch (OperationCanceledException)
        {
            Zeige(() => { Ueberschrift = T("Einlesen abgebrochen"); Untertitel = T("„DVD einlesen“ startet einen neuen Versuch."); });
            return;
        }
        // Was auch immer es ist: Die Überschrift darf nicht bei „Disc wird gelesen“ stehen bleiben.
        catch (Exception e)
        {
            Notiere($"{laufwerk.Name} Disc nicht lesbar: {e.Message} ({e.GetType().Name}). {vorgang.Stand}");
            Zeige(() => { Ueberschrift = T("Disc nicht lesbar"); Untertitel = e.Message; DiscGelesen?.Invoke(laufwerk.Name, e.Message); });
            return;
        }
        var dvd = a.Art == MedienArt.Dvd;
        Zeige(() => ZeigeDisc(laufwerk, a));
        if (dvd && _einstellungen.AutomatischSichern && !_ende.IsCancellationRequested) Sichere(laufwerk, vonSelbst: true);
    }

    private void ZeigeDisc(ILaufwerk laufwerk, DiscAuskunft a)
    {
        // Ob eine CD lesbar ist, weiß der Reiter „CD“.
        if (a.Art is MedienArt.Dvd or MedienArt.BluRay) DiscGelesen?.Invoke(laufwerk.Name, a.Geschuetzt ? Kopierschutz.Meldung : null);
        if (a.Art != MedienArt.Dvd)
        {
            Ueberschrift = a.Art switch { MedienArt.Cd => T("Das ist eine CD"), MedienArt.BluRay => T("Das ist eine Blu-ray"), _ => T("Disc nicht erkannt") };
            Untertitel = a.Art == MedienArt.Cd ? T("Audio-CDs liest der Reiter „CD“.") : T("Hier lassen sich nur DVDs sichern.");
            return;
        }
        Ueberschrift = a.Bezeichnung;
        Untertitel = T($"{(a.IstVideo ? T("Film-DVD") : T("Daten-DVD"))} in {laufwerk.Name}, {Groesse(a.Groesse)}")
            + (a.Geschuetzt ? ". " + Kopierschutz.Meldung : a.IstVideo ? "" : T($", {a.Dateien} Dateien"));
        KannSichern = !a.Geschuetzt;
        DvdErkannt?.Invoke();
        // Die Mindestlänge gilt nur für Filmdateien. Sind alle Titel kürzer, wird der längste gesichert.
        var filme = _einstellungen.FormateVideoDvd.Any(f => f is Format.Mp4 or Format.Mkv);
        var grenze = Math.Min(_einstellungen.FilmMindestlaengeSekunden, a.Titel.Select(t => t.Dauer.TotalSeconds).DefaultIfEmpty().Max());
        foreach (var t in a.Titel)
            // D2 statt 00, damit der DVD-Titel anders übersetzt werden kann als ein CD-Titel.
            Titel.Add(new(t.Nummer, T($"Titel {t.Nummer:D2}"), $"{t.Dauer:h\\:mm\\:ss}", t.Kapitel.Count == 1 ? T("1 Kapitel") : T($"{t.Kapitel.Count} Kapitel"),
                string.Join(", ", t.Tonspuren.Select(s => s.Sprache ?? "?").Distinct()), !filme || t.Dauer.TotalSeconds >= grenze));
        MeldeTitel();
    }

    private void Sichere(ILaufwerk laufwerk, IReadOnlyDictionary<int, string>? wahl = null, bool vonSelbst = false)
    {
        using var abbruch = CancellationTokenSource.CreateLinkedTokenSource(_ende.Token);
        lock (_sperre) _abbruch = abbruch;
        _sichert = laufwerk.Name;
        Zeige(() => { Laeuft = true; Prozent = 0; Schritt = T("Vorbereiten"); Restzeit = ""; });
        try
        {
            var ergebnis = new Sicherer(_einstellungen, new Melder(this)) { Fragen = StelleFrage, Auswahl = wahl, VonSelbst = vonSelbst }.Sichern(laufwerk, abbruch.Token);
            Zeige(() => Eintragen(laufwerk, ergebnis));
            string[] zeilen = [$"{laufwerk.Name}: {ergebnis.Status}: {ergebnis.Meldung}", .. ergebnis.Hinweise.Select(h => T("  Hinweis: ") + h), .. ergebnis.Pfade.Select(p => "  " + p)];
            if (Protokoll.Schreiben(_einstellungen, zeilen) is { } fehler) Zeige(() => Stoerung = fehler);
        }
        finally
        {
            _sichert = null;
            lock (_sperre) _abbruch = null;
            Zeige(() => { Laeuft = false; Schritt = ""; Restzeit = ""; });
        }
    }

    private void Eintragen(ILaufwerk laufwerk, Ergebnis e)
    {
        var erster = e.Pfade.FirstOrDefault();
        var name = erster != null ? Path.GetFileName(Path.GetDirectoryName(erster))! : laufwerk == _eingelegt ? Ueberschrift : Path.GetFileName(laufwerk.Name);
        Ergebnisse.Insert(0, new(name, T($"{DateTime.Now:HH:mm} Uhr"), Zustand(e.Status), e.Erfolgreich, e.Meldung, e.Hinweise,
            erster != null ? Path.GetDirectoryName(erster) : null));
        Melde(nameof(HatErgebnisse));
    }

    private static string Zustand(Status s) => s switch
    {
        Status.Gesichert => T("Gesichert"),
        Status.TeilweiseGesichert => T("Teilweise gesichert"),
        Status.MitLesefehlernGesichert => T("Mit Lesefehlern gesichert"),
        Status.BereitsGesichert => T("Schon vorhanden"),
        Status.Kopiergeschuetzt => T("Kopiergeschützt"),
        Status.KeineDvd => T("Keine DVD"),
        Status.Abgebrochen => T("Abgebrochen"),
        _ => T("Fehlgeschlagen"),
    };

    private static string Groesse(long b) => b >= 1_000_000_000 ? T($"{b / 1e9:0.0} GB") : T($"{b / 1e6:0.0} MB");

    /// <summary>Gibt den Fortschritt höchstens zehnmal je Sekunde weiter und schätzt die Restzeit.</summary>
    private sealed class Melder(DvdModell modell) : IProgress<Fortschritt>
    {
        private readonly Stopwatch _uhr = new();
        private string _schritt = "";
        private TimeSpan _letzte;

        public void Report(Fortschritt f)
        {
            if (f.Schritt != _schritt) { _schritt = f.Schritt; _uhr.Restart(); _letzte = TimeSpan.FromSeconds(-1); }
            var jetzt = _uhr.Elapsed;
            if (jetzt - _letzte < TimeSpan.FromMilliseconds(100) && f.Anteil < 1) return;
            _letzte = jetzt;
            var rest = f.Anteil > 0.01 && jetzt.TotalSeconds > 5 ? jetzt * ((1 - f.Anteil) / f.Anteil) : (TimeSpan?)null;
            var text = rest switch
            {
                null => "",
                { TotalMinutes: < 1 } => T("noch unter 1 Minute"),
                { TotalMinutes: < 1.5 } => T("noch etwa 1 Minute"),
                { TotalMinutes: < 90 } r => T($"noch etwa {r.TotalMinutes:0} Minuten"),
                { } r => T($"noch etwa {r.TotalHours:0.0} Stunden"),
            };
            Zeige(() =>
            {
                if (modell._abbruch?.IsCancellationRequested == true) return;
                modell.Schritt = f.Schritt; modell.Prozent = f.Anteil * 100; modell.Restzeit = text;
            });
        }
    }
}
