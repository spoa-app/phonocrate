using Avalonia.Controls;
using Avalonia.Media;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Erstellt zu FLAC-Dateien der Sammlung MP3 und legt sie daneben.</summary>
public sealed class Mp3Window : JobWindow
{
    public static string What => T("Die MP3-Dateien kommen mit Tags und Cover neben die FLAC-Dateien in die Sammlung. Die FLAC-Dateien bleiben unverändert.");
    private readonly MainModel _model;
    private readonly IReadOnlyList<(CollectionItem Item, int? Number)> _chosen;
    private Mp3Plan? _plan;
    private static Mp3Window? _open;

    public static void Open(MainModel model, Window owner, IReadOnlyList<(CollectionItem Item, int? Number)> chosen)
    {
        // Läuft schon etwas, zeigt ein zweiter Klick das laufende Fenster.
        if (_open is { Working: true }) { _open.Activate(); return; }
        _open?.Close();
        var window = _open = new Mp3Window(model, chosen);
        window.Closed += (_, _) => { if (_open == window) _open = null; };
        window.Show(owner);
    }

    private Mp3Window(MainModel model, IReadOnlyList<(CollectionItem Item, int? Number)> chosen)
    {
        (_model, _chosen) = (model, chosen);
        Start.Content = T("MP3 erstellen");
        Start.Click += async (_, _) => await CreateAsync();
        Build(T("MP3 erstellen"), new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Text = What + " " + T($"Qualität: {Mp3Maker.Describe(model.Settings)}, einstellbar unter Einstellungen, Ausgabe."),
        });
        Opened += async (_, _) => await PlanAsync();
    }

    protected override void Lock(bool busy) { if (!busy) Start.IsEnabled = _plan is { Songs.Count: > 0 }; }

    private async Task PlanAsync()
    {
        Status.Text = T("Die Dateien werden angesehen …");
        try { _plan = await Task.Run(() => Mp3Maker.Plan(_chosen)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status.Text = e.Message; return; }
        var text = T($"{Songs(_plan.Songs.Count)}, ungefähr {Size(_plan.Songs.Sum(s => Mp3Maker.Estimate(s.Seconds, _model.Settings)))}.");
        if (_plan.Done > 0) text += " " + T($"Schon als MP3 vorhanden: {_plan.Done}.");
        if (_plan.Other > 0) text += " " + T($"Nicht als FLAC vorhanden und deshalb ausgelassen: {_plan.Other}.");
        Status.Text = text;
        Lock(false);
    }

    private Task CreateAsync() => RunAsync("0 %", T("Abgebrochen. Fertige Titel bleiben erhalten."), async (progress, ct) =>
    {
        if (_plan is not { } plan) return;
        // Danach muss neu nachgesehen werden, auch nach einem Abbruch.
        _plan = null;
        if (await _model.CreateMp3Async(plan.Songs, progress, ct) is not { } problems)
        {
            _plan = plan;
            Status.Text = T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.");
            return;
        }
        Status.Text = T($"Fertig. Erstellt: {Songs(plan.Songs.Count - problems.Count)}.") + (problems.Count > 0 ? $" {T("Was nicht ging")}:" : "");
        ShowProblems(problems.Select(p => $"{p.Song.Name}: {p.Problem}"));
    });
}
