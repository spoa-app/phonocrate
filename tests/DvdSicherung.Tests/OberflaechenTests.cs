using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DvdSicherung;
using DvdSicherung.Oberflaeche;
using Xunit;

namespace Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestAnwendung>().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public sealed class TestAnwendung : Application
{
    public override void Initialize() => Styles.Add(new Avalonia.Themes.Fluent.FluentTheme());
}

public sealed class TestFenster : Window
{
    public TestFenster(DvdModell modell) => (DataContext, Content, Width, Height) = (modell, new DvdAnsicht(), 860, 700);
}

public sealed class OberflaechenTests : IDisposable
{
    private static readonly HeadlessUnitTestSession Sitzung = HeadlessUnitTestSession.StartNew(typeof(TestApp));
    private static readonly string Beispiele = SicherungsTests.Beispiele;
    private static readonly string? Bilder = Environment.GetEnvironmentVariable("BILDER");
    private readonly string _ordner = Directory.CreateTempSubdirectory("dvdgui").FullName;
    private string Datei => Path.Combine(_ordner, "einstellungen.json");

    public void Dispose() => Directory.Delete(_ordner, true);

    private void Grundlage(Action<Einstellungen>? mehr = null)
    {
        var e = new Einstellungen { Zielordner = Path.Combine(_ordner, "ziel"), AbfrageSekunden = 0.2, FilmMindestlaengeSekunden = 6, Mp4Tempo = "ultrafast" };
        mehr?.Invoke(e);
        e.Speichern(Datei);
    }

    private static async Task WarteAuf(Func<bool> bedingung)
    {
        for (var i = 0; i < 600; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (bedingung()) return;
            await Task.Delay(50);
        }
        Assert.Fail("Zeit abgelaufen");
    }

    private static void Foto(Window f, string name)
    {
        if (Bilder == null) return;
        foreach (var (v, n) in new[] { (ThemeVariant.Light, "hell"), (ThemeVariant.Dark, "dunkel") })
        {
            f.RequestedThemeVariant = v;
            Dispatcher.UIThread.RunJobs();
#pragma warning disable CS0618
            f.CaptureRenderedFrame()!.Save(Path.Combine(Bilder, $"{name}-{n}.png"));
#pragma warning restore CS0618
        }
    }

    private static T Suche<T>(Visual w, Func<T, bool> p) where T : Visual => w.GetVisualDescendants().OfType<T>().First(p);
    private static void Klick(Button b) => b.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    [Fact]
    public Task DvdWirdAutomatischGesichert() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => e.Protokolldatei = Path.Combine(_ordner, "protokoll.txt"));
        var l = new TestLaufwerk(null);
        var m = new DvdModell(Datei, _ => [l]);
        var f = new TestFenster(m);
        f.Show();
        m.Starten();
        await WarteAuf(() => m.Ueberschrift == "Leg eine DVD ein");
        Foto(f, "1-leer");
        l.Iso = Path.Combine(Beispiele, "Video-DVD.iso");
        await WarteAuf(() => m.HatErgebnisse && m.Bereit);
        Assert.Equal("BEISPIELFILM", m.Ueberschrift);
        Assert.Equal([true, false], m.Titel.Select(t => t.WirdGesichert));
        Assert.True(m.Ergebnisse[0].Gut);
        Assert.True(File.Exists(Path.Combine(_ordner, "ziel", "BEISPIELFILM", "BEISPIELFILM - Titel 01.mp4")));
        Assert.Contains("BEISPIELFILM", File.ReadAllText(Path.Combine(_ordner, "protokoll.txt")));
        l.Iso = null;
        await WarteAuf(() => m.Ueberschrift == "Leg eine DVD ein");
        l.MeldetSchutz = true;
        l.Iso = Path.Combine(Beispiele, "Video-DVD.iso");
        await WarteAuf(() => m.Ergebnisse.Count == 2 && m.Bereit);
        Assert.Equal("Kopiergeschützt", m.Ergebnisse[0].Zustand);
        Assert.False(m.KannSichern);
        Foto(f, "2-ergebnisse");
        await m.Beenden();
        return true; // Mit Rückgabewert wartet Dispatch auf das Ende des Tests.
    }, default);

    [Fact]
    public Task OhneAutomatikErstAufKnopfdruckUndAbbrechbar() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => { e.AutomatischSichern = false; e.FormateDatenDvd = [Format.Iso]; });
        var l = new TestLaufwerk(Path.Combine(Beispiele, "Daten-DVD.iso"));
        var m = new DvdModell(Datei, _ => [l]);
        var f = new TestFenster(m);
        f.Show();
        m.Starten();
        await WarteAuf(() => m.KannSichern);
        await Task.Delay(500);
        Dispatcher.UIThread.RunJobs();
        Assert.False(m.HatErgebnisse);

        l.Bremse = 200;
        Klick(Suche<Button>(f, b => b.Content as string == "Jetzt sichern"));
        await WarteAuf(() => m.Laeuft);
        Foto(f, "3-laeuft");
        Klick(Suche<Button>(f, b => b.Content as string == "Abbrechen"));
        await WarteAuf(() => m.Bereit && m.HatErgebnisse);
        Assert.Equal("Abgebrochen", m.Ergebnisse[0].Zustand);

        l.Bremse = 0;
        m.Automatik = true;
        Assert.True(Einstellungen.Laden(Datei).AutomatischSichern);
        m.JetztSichern();
        await WarteAuf(() => m.Ergebnisse.Count == 2 && m.Bereit);
        Assert.True(m.Ergebnisse[0].Gut);
        f.Close();
        await WarteAuf(() => !f.IsVisible);
        return true; // Mit Rückgabewert wartet Dispatch auf das Ende des Tests.
    }, default);

    [Fact]
    public Task AuswerfenNeuEinlesenUndFragen() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => (e.FormateDatenDvd, e.BeiBereitsGesicherterDisc, e.Auswerfen) = ([Format.Iso], BeiBereitsGesicherterDisc.Fragen, Auswerfen.Nie));
        var l = new TestLaufwerk(Path.Combine(Beispiele, "Daten-DVD.iso"));
        var (m, gefragt) = (new DvdModell(Datei, _ => [l]), 0);
        m.FrageGestellt += () => gefragt++;
        var f = new TestFenster(m);
        f.Show();
        m.Starten();
        await WarteAuf(() => m.HatErgebnisse && m.LaufwerkFrei);
        Klick(Suche<Button>(f, b => b.Content as string == "DVD einlesen"));
        await WarteAuf(() => m.HatFrage);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((1, false), (gefragt, m.LaufwerkFrei));
        Foto(f, "7-frage");
        Klick(Suche<Button>(f, b => b.Content as string == "Überspringen" && b.IsEffectivelyVisible));
        await WarteAuf(() => m.Ergebnisse.Count == 2 && m.LaufwerkFrei);
        Assert.Equal(("Schon vorhanden", false), (m.Ergebnisse[0].Zustand, m.HatFrage));
        // Auch eine offene Frage lässt sich abbrechen.
        m.JetztSichern();
        await WarteAuf(() => m.HatFrage);
        m.Abbrechen();
        await WarteAuf(() => m.Ergebnisse.Count == 3 && m.LaufwerkFrei);
        Assert.Equal(("Abgebrochen", false), (m.Ergebnisse[0].Zustand, m.HatFrage));
        Klick(Suche<Button>(f, b => b.Content as string == "Auswerfen"));
        await WarteAuf(() => l.Auswuerfe == 1 && m.LaufwerkFrei);
        // Geschützte DVD: Der Grund steht gleich da, auch ohne Versuch.
        m.Automatik = false;
        l.Iso = null;
        await WarteAuf(() => m.Ueberschrift == "Leg eine DVD ein");
        (l.MeldetSchutz, l.Iso) = (true, Path.Combine(Beispiele, "Video-DVD.iso"));
        await WarteAuf(() => m.Untertitel.Contains("auch nicht als ISO"));
        Foto(f, "8-geschuetzt");
        await m.Beenden();
        return true;
    }, default);

    /// <summary>Die Haken gelten für die Filmdateien, ein eigener Name wird zum Dateinamen.</summary>
    [Fact]
    public Task TitelAuswaehlenUndBenennen() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => (e.FormateVideoDvd, e.AutomatischSichern, e.Auswerfen) = ([Format.Mp4], false, Auswerfen.Nie));
        var m = new DvdModell(Datei, _ => [new TestLaufwerk(Path.Combine(Beispiele, "Video-DVD.iso"))]);
        var f = new TestFenster(m);
        f.Show();
        m.Starten();
        await WarteAuf(() => m.Titel.Count == 2);
        Assert.True(m.KannWaehlen && !m.HatGanzes);
        Klick(Suche<Button>(f, b => b.Content as string == "Keinen auswählen"));
        m.JetztSichern();
        Assert.Equal("Wähle mindestens einen Titel aus.", m.Stoerung);
        m.StoerungSchliessen();
        // Nur der kurze Titel, mit eigenem Namen und Zeichen, die Windows nicht mag.
        Dispatcher.UIThread.RunJobs();
        Suche<CheckBox>(f, c => c.Content as string == "Titel 02").IsChecked = true;
        Suche<TextBox>(f, t => t.DataContext == m.Titel[1]).Text = "Zugabe: live";
        Foto(f, "10-titel");
        m.JetztSichern();
        await WarteAuf(() => m.Ergebnisse.Count == 1 && m.LaufwerkFrei);
        Assert.True(m.Ergebnisse[0].Gut, m.Ergebnisse[0].Meldung);
        var ziel = Path.Combine(_ordner, "ziel");
        string[] Filme() => [.. Directory.EnumerateFiles(ziel, "*.mp4", SearchOption.AllDirectories).Select(p => Path.GetFileNameWithoutExtension(p)).Order()];
        Assert.StartsWith("Zugabe", Assert.Single(Filme()));
        Assert.DoesNotContain(':', Filme()[0]);
        // Die Vorgabe ist eine andere Auswahl und gilt deshalb nicht als gesichert.
        (m.Titel[0].WirdGesichert, m.Titel[1].WirdGesichert, m.Titel[1].EigenerName) = (true, false, "");
        m.JetztSichern();
        await WarteAuf(() => m.Ergebnisse.Count == 2 && m.LaufwerkFrei);
        Assert.Equal("Gesichert", m.Ergebnisse[0].Zustand);
        Assert.Equal(2, Filme().Length);
        // Zweimal derselbe Name verschluckt keinen Film.
        m.WaehleTitel(true);
        m.Titel[0].EigenerName = m.Titel[1].EigenerName = "Gleich";
        m.JetztSichern();
        await WarteAuf(() => m.Ergebnisse.Count == 3 && m.LaufwerkFrei);
        Assert.Equal(["Gleich", "Gleich - 02"], Filme().Where(n => n.StartsWith("Gleich")));
        await m.Beenden();
        return true;
    }, default);

    /// <summary>Ein Laufwerk, das beim Einlesen schweigt, hält weder das Fenster noch die anderen Laufwerke auf.</summary>
    [Fact]
    public Task HaengendesLaufwerk() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => (e.FormateDatenDvd, e.EinlesenSekunden, e.AutomatischSichern) = ([Format.Iso], 3, false));
        var (stumm, gut) = (new TestLaufwerk(Path.Combine(Beispiele, "Video-DVD.iso")) { Buchstabe = "G:" }, new TestLaufwerk(null) { Buchstabe = "F:" });
        stumm.Antwortet.Reset();
        var (log, gemeldet) = (new System.Collections.Concurrent.ConcurrentQueue<string>(), new List<string?>());
        var m = new DvdModell(Datei, _ => [stumm, gut]) { Notiere = log.Enqueue };
        m.DiscGelesen += (_, grund) => gemeldet.Add(grund);
        var f = new TestFenster(m);
        f.Show();
        m.Starten();
        // Abbrechen gilt sofort.
        await WarteAuf(() => m.KannAbbrechen);
        Foto(f, "9-einlesen");
        Klick(Suche<Button>(f, b => b.Content as string == "Abbrechen"));
        await WarteAuf(() => m.Ueberschrift == "Einlesen abgebrochen" && !m.KannAbbrechen);
        Assert.True(m.Haengt("g"));
        Assert.Contains(log, z => z.Contains("Inhaltsverzeichnis lesen") && z.Contains("antwortet weiter nicht"));
        // Solange der alte Zugriff hängt, gibt es keinen zweiten. Das andere Laufwerk geht.
        m.NeuLesen();
        await WarteAuf(() => m.Stoerung?.Contains("G: antwortet noch nicht") == true);
        gut.Iso = Path.Combine(Beispiele, "Daten-DVD.iso");
        await WarteAuf(() => m.Untertitel.Contains("F:"));
        gut.Iso = null;
        // Auswerfen geht trotzdem. Danach ist das Laufwerk wieder wie neu.
        stumm.Antwortet.Set();
        await WarteAuf(() => !m.Haengt("G:"));
        stumm.Antwortet.Reset();
        m.NeuLesen();
        // Ohne Zutun greift die Zeitgrenze, mit Begründung.
        await WarteAuf(() => m.Ueberschrift == "Disc nicht lesbar");
        Assert.Contains("nicht einlesen", m.Untertitel);
        Assert.Contains("im anderen Laufwerk", m.Untertitel);
        Assert.Equal(m.Untertitel, gemeldet[^1]);
        Assert.Contains(log, z => z.Contains("Zeitgrenze"));
        Assert.True(m.LaufwerkFrei);
        Klick(Suche<Button>(f, b => b.Content as string == "Auswerfen"));
        await WarteAuf(() => stumm.Auswuerfe + gut.Auswuerfe == 1 && m.LaufwerkFrei);
        Assert.Equal(1, stumm.Auswuerfe);
        // Auch das Beenden wartet nicht auf das Laufwerk.
        await m.Beenden().WaitAsync(TimeSpan.FromSeconds(3));
        stumm.Antwortet.Set();
        return true;
    }, default);

    [Fact]
    public Task PausiertSolangeCdsDasLaufwerkBrauchen() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => e.FormateDatenDvd = [Format.Iso]);
        var (pause, erkannt) = (true, 0);
        var m = new DvdModell(Datei, _ => [new TestLaufwerk(Path.Combine(Beispiele, "Daten-DVD.iso"))]) { Pausiert = () => pause };
        m.DvdErkannt += () => erkannt++;
        m.Starten();
        await WarteAuf(() => m.Ueberschrift == "DVD-Erkennung pausiert");
        await Task.Delay(1500);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal((0, false), (erkannt, m.HatErgebnisse));
        pause = false;
        await WarteAuf(() => m.HatErgebnisse && m.Bereit);
        Assert.Equal((1, true), (erkannt, m.Ergebnisse[0].Gut));
        await m.Beenden();
        return true;
    }, default);

    [Fact]
    public async Task FehlerImAuswahlfensterBeendetNichts()
    {
        Exception? fehler = null;
        Auswahl.Fehler = e => fehler = e;
        // Zum Beispiel, weil es den gewählten Ordner im selben Moment nicht mehr gibt.
        var r = await Auswahl.FangeAsync(() => throw new ArgumentException("Pfad fehlt"));
        Assert.Equal((null, true), (r.Pfad, r.Problem != ""));
        Assert.IsType<ArgumentException>(fehler);
        Auswahl.Fehler = null;
    }

    [Fact]
    public Task EinstellungenImFenster() => Sitzung.Dispatch(async () =>
    {
        Grundlage(e => e.FfmpegPfad = "gibt-es-nicht");
        var m = new DvdModell(Datei, _ => []);
        var f = new TestFenster(m) { Height = 2300 };
        f.Show();
        m.Starten();
        await WarteAuf(() => m.FfmpegFehlt && m.Ueberschrift == "Kein DVD-Laufwerk gefunden");
        f.Height = 700;
        Foto(f, "5-ffmpeg");
        f.Height = 2300;
        Suche<TabControl>(f, _ => true).SelectedIndex = 1;
        Dispatcher.UIThread.RunJobs();
        Suche<Expander>(f, _ => true).IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        Foto(f, "6-einstellungen");

        // Jedes Feld zeigt den gespeicherten Wert.
        Assert.All(f.GetVisualDescendants().OfType<ComboBox>(), c => Assert.NotNull(c.SelectedItem));
        Assert.Contains(f.GetVisualDescendants().OfType<NumericUpDown>(), n => n.Value == 6);

        Suche<TextBox>(f, t => t.Text == "{label}").Text = "{quatsch}";
        Klick(Suche<Button>(f, b => b.Content as string == "Übernehmen"));
        Assert.True(m.Formular.IstFehler);
        Assert.Contains("quatsch", m.Formular.Meldung);
        Assert.Equal("{label}", Einstellungen.Laden(Datei).Ordnermuster);

        Suche<TextBox>(f, t => t.Text == "{quatsch}").Text = @"{art}\{label}";
        Suche<CheckBox>(f, c => (c.Content as string)!.StartsWith("ISO: vollständige Kopie mit")).IsChecked = true;
        Suche<NumericUpDown>(f, n => n.Value == 6).Value = 45;
        Suche<ComboBox>(f, c => c.SelectedItem is Wahl { Wert: Auswerfen.NachErfolg }).SelectedIndex = 2;
        Suche<Slider>(f, _ => true).Value = 22;
        Assert.Contains(Path.Combine("Video", "MEIN_FILM", "MEIN_FILM.iso"), m.Formular.Vorschau);
        Klick(Suche<Button>(f, b => b.Content as string == "Übernehmen"));
        Assert.False(m.Formular.IstFehler, m.Formular.Meldung);
        var e = Einstellungen.Laden(Datei);
        Assert.Equal((@"{art}\{label}", 45, Auswerfen.Nie, 22), (e.Ordnermuster, e.FilmMindestlaengeSekunden, e.Auswerfen, e.Mp4Qualitaet));
        Assert.Equal([Format.Mp4, Format.Iso], e.FormateVideoDvd);

        Klick(Suche<Button>(f, b => b.Content as string == "Standardwerte"));
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(f.GetVisualDescendants().OfType<TextBox>(), t => t.Text == "{label}");
        Klick(Suche<Button>(f, b => b.Content as string == "Verwerfen"));
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(f.GetVisualDescendants().OfType<TextBox>(), t => t.Text == @"{art}\{label}");
        f.Close();
        await WarteAuf(() => !f.IsVisible);
        return true; // Mit Rückgabewert wartet Dispatch auf das Ende des Tests.
    }, default);
}
