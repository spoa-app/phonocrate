using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace DvdSicherung.Oberflaeche;

/// <summary>Die ganze DVD-Oberfläche als ein Baustein. Als DataContext wird ein DvdModell erwartet.</summary>
public partial class DvdAnsicht : UserControl
{
    public DvdAnsicht()
    {
        InitializeComponent();
        Zugang.Beschrifte(this);
        Help.AddButtons(this);
    }

    private DvdModell Modell => (DvdModell)DataContext!;
    private TopLevel Fenster => TopLevel.GetTopLevel(this)!;

    private void BeiSichern(object? s, RoutedEventArgs e) => Modell.JetztSichern();
    private void BeiAntwort(object? s, RoutedEventArgs e) => Modell.Antworte(((Wahl)((Button)s!).DataContext!).Wert);
    private void BeiAuswerfen(object? s, RoutedEventArgs e) => Modell.Auswerfen();
    private void BeiNeuLesen(object? s, RoutedEventArgs e) => Modell.NeuLesen();
    public void ZeigeSichern() => Reiter.SelectedIndex = 0;
    public void ZeigeEinstellungen() => Reiter.SelectedIndex = 1;
    private void BeiAlleTitel(object? s, RoutedEventArgs e) => Modell.WaehleTitel(true);
    private void BeiKeineTitel(object? s, RoutedEventArgs e) => Modell.WaehleTitel(false);
    private void BeiAbbrechen(object? s, RoutedEventArgs e) => Modell.Abbrechen();
    private void BeiStoerungSchliessen(object? s, RoutedEventArgs e) => Modell.StoerungSchliessen();
    private void BeiSpeichern(object? s, RoutedEventArgs e) => Modell.Formular.Speichern();
    private void BeiVerwerfen(object? s, RoutedEventArgs e) => Modell.Formular.Verwerfen();
    private void BeiVorgaben(object? s, RoutedEventArgs e) => Modell.Formular.Vorgaben();
    private async void BeiInstallieren(object? s, RoutedEventArgs e) => await Modell.InstalliereFfmpeg();

    private async void BeiIso(object? s, RoutedEventArgs e)
    {
        if (await WaehleDatei(T("ISO-Datei wählen"), T("ISO-Abbild"), "*.iso") is { } pfad) Modell.IsoSichern(pfad);
    }

    private async void BeiFfmpegWaehlen(object? s, RoutedEventArgs e)
    {
        if (await WaehleDatei(T("ffmpeg.exe wählen"), "ffmpeg", "ffmpeg*") is { } pfad) Modell.WaehleFfmpeg(pfad);
    }

    private async Task<string?> WaehleDatei(string titel, string art, string muster)
    {
        var wahl = await Fenster.DateiAsync(new() { Title = titel, FileTypeFilter = [new(art) { Patterns = [muster] }] });
        Modell.MeldeProblem(wahl.Problem);
        return wahl.Pfad;
    }

    private async void BeiZielWaehlen(object? s, RoutedEventArgs e)
    {
        var wahl = await Fenster.OrdnerAsync(new() { Title = T("Zielordner wählen") });
        Modell.MeldeProblem(wahl.Problem);
        if (wahl.Pfad is { } pfad) Modell.Formular.Zielordner = pfad;
    }

    private async void BeiZielordner(object? s, RoutedEventArgs e) => await OeffneOrdner(Modell.Zielordner);
    private async void BeiErgebnisOrdner(object? s, RoutedEventArgs e) => await OeffneOrdner(((ErgebnisZeile)((Button)s!).DataContext!).Ordner!);

    private async Task OeffneOrdner(string pfad)
    {
        try { Directory.CreateDirectory(pfad); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        await TopLevel.GetTopLevel(this)!.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(pfad));
    }
}
