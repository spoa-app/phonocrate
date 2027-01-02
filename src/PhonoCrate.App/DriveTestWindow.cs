using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Prüft, ob sich das Lesen aus mehreren Laufwerken zugleich lohnt. Solange das Fenster offen ist, fasst sonst niemand die Laufwerke an.</summary>
public sealed class DriveTestWindow : JobWindow
{
    private readonly MainModel _model;
    private readonly TimeSpan _duration;
    private readonly SelectableTextBlock _drives = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _look = new() { Content = T("Neu suchen") }, _copy = new() { Content = T("Bericht kopieren") };
    private readonly CheckBox _eject = new() { IsChecked = true, Content = new TextBlock { TextWrapping = TextWrapping.Wrap, Text = T("Danach jede CD einzeln auswerfen und prüfen, ob die anderen Laufwerke zu bleiben") } };
    private readonly SelectableTextBlock _advice = new() { TextWrapping = TextWrapping.Wrap, FontSize = 16, FontWeight = FontWeight.SemiBold };
    private readonly SelectableTextBlock _report = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _result = new() { Spacing = 12, IsVisible = false };
    private List<(IDiscDrive Drive, Toc? Toc)> _found = [];
    private IDisposable? _hold;

    /// <param name="duration">So lange liest jedes Laufwerk, einmal allein und einmal zusammen mit den anderen.</param>
    public DriveTestWindow(MainModel model, TimeSpan? duration = null)
    {
        (_model, _duration) = (model, duration ?? TimeSpan.FromSeconds(30));
        Zugang.Benenne(_report, T("Bericht"));
        Zugang.Meldung(_advice);
        _result.Children.AddRange([_advice, new ScrollViewer { MaxHeight = 260, Content = _report, Padding = new Thickness(0, 0, 12, 0) }, _copy]);
        _copy.Click += async (_, _) => { if (Clipboard is { } c) { await c.SetTextAsync(Texts.Plain(_report.Text ?? "")); Status.Text = T("Der Bericht liegt in der Zwischenablage."); } };
        _look.Click += async (_, _) => await LookAsync();
        Start.Content = T("Test starten");
        Start.Click += async (_, _) => await TestAsync();
        Build(T("Laufwerkstest"), new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Text = T("Leg in jedes Laufwerk eine Musik-CD. Das Programm liest erst aus jedem Laufwerk allein, dann aus allen gleichzeitig, und vergleicht Tempo, Lesefehler und Daten. Danach weißt du, ob gleichzeitiges Lesen sich bei dir lohnt. Gespeichert wird nichts.") },
                new DockPanel { Children = { Right(_look), _drives } }, _eject, _result,
            },
        });
        Opened += async (_, _) =>
        {
            (_hold, var problem) = await _model.HoldDrivesAsync();
            if (_hold == null) { (Status.Text, _look.IsEnabled, _eject.IsEnabled) = (problem, false, false); return; }
            if (!IsVisible) { _hold.Dispose(); return; }
            await LookAsync();
        };
        Closed += (_, _) => _hold?.Dispose();

        static Control Right(Control c) { DockPanel.SetDock(c, Dock.Right); c.VerticalAlignment = VerticalAlignment.Top; c.Margin = new Thickness(12, 0, 0, 0); return c; }
    }

    private bool Ready => _hold != null && _found.Count(f => f.Toc != null) >= 2;

    protected override void Lock(bool busy)
    {
        (_look.IsEnabled, _eject.IsEnabled) = (!busy, !busy);
        if (!busy) Start.IsEnabled = Ready;
    }

    private async Task LookAsync()
    {
        (Status.Text, _look.IsEnabled, Start.IsEnabled) = (T("Laufwerke werden gesucht …"), false, false);
        _found = await _model.LookIntoDrivesAsync();
        _drives.Text = _found.Count == 0 ? T("Kein CD-Laufwerk gefunden.")
            : string.Join('\n', _found.Select(f => $"{f.Drive.Name} " + (f.Toc is { } t ? T($"Musik-CD mit {t.AudioTracks.Count()} Titeln") : T("keine Musik-CD"))));
        Status.Text = Ready ? T($"Bereit. Der Test dauert etwa {Math.Ceiling(_duration.TotalMinutes * (_found.Count(f => f.Toc != null) + 1)):0} Minuten.") : T("Leg in zwei Laufwerke je eine Musik-CD ein und klick auf „Neu suchen“.");
        Lock(false);
    }

    private async Task TestAsync()
    {
        _result.IsVisible = false;
        var discs = _found.Where(f => f.Toc != null).Select(f => (f.Drive, f.Toc!)).ToList();
        var done = false;
        await RunAsync("0 %", T("Der Test ist abgebrochen."), async (progress, ct) =>
        {
            var test = new DriveTest(discs, _model.Settings.ReadSpeed) { Duration = _duration };
            var result = await test.RunAsync(progress, ct);
            void Show(IEnumerable<string> ejected) => (_advice.Text, _report.Text, _result.IsVisible) = (result.Recommendation, DriveTest.Report(result, OnlineData.Version, ejected), true);
            // Das Ergebnis bleibt, auch wenn beim Auswerfen etwas schiefgeht.
            Show([]);
            if (_eject.IsChecked == true) { done = true; Show(await test.EjectAsync(s => Status.Text = s, ct)); }
            Status.Text = T("Fertig.");
        });
        foreach (var (drive, _) in _found) (drive as IDisposable)?.Dispose();
        if (done) { _found = []; Start.IsEnabled = false; }
    }
}
