using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Hält eine geprüfte Kopie der Sammlung auf einer anderen Festplatte oder einem Player aktuell.</summary>
public sealed class BackupWindow : Window, IWorking
{
    public bool Working => _work != null;
    private readonly MainModel _model;
    private readonly bool _player;
    private readonly TextBox _target = new();
    private readonly Button _browse = new() { Content = T("Ordner wählen") };
    private readonly Button _scan = new() { Content = T("Vergleichen") };
    private readonly SelectableTextBlock _source = new() { TextWrapping = TextWrapping.Wrap };
    private readonly SelectableTextBlock _warning = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 8, 0, 0), IsVisible = false };
    private readonly ListBox _list = new() { Margin = new Thickness(0, 8, 0, 0) };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ProgressBar _bar = new() { Maximum = 1, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _cancel = new() { Content = T("Abbrechen"), IsVisible = false };
    private readonly Button _verify = new() { Content = T("Sicherung prüfen") };
    private readonly Button _run = new() { Content = T("Jetzt sichern"), Classes = { "accent" } };
    private BackupPlan? _plan;
    private CancellationTokenSource? _work;
    private static readonly Dictionary<bool, BackupWindow> Windows = [];

    /// <summary>Je Zweck gibt es nur ein Fenster, damit nie zwei Übertragungen zum selben Ziel laufen.</summary>
    public static void Open(MainModel model, Window owner, bool player)
    {
        if (Windows.TryGetValue(player, out var open)) { open.Activate(); return; }
        open = Windows[player] = new BackupWindow(model, player);
        open.Closed += (_, _) => Windows.Remove(player);
        open.Show(owner);
    }

    private BackupWindow(MainModel model, bool player)
    {
        (_model, _player) = (model, player);
        Title = player ? T("Auf Player übertragen") : T("Sammlung sichern");
        _target.PlaceholderText = player ? T(@"Zum Beispiel \\VAULT\Music") : T(@"Zum Beispiel E:\Musik-Sicherung");
        if (player) (_verify.Content, _run.Content) = (T("Kopie prüfen"), T("Jetzt übertragen"));
        Width = 800;
        Height = 600;
        MinWidth = 640;
        MinHeight = 400;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _target.Text = player ? model.Settings.PlayerFolder : model.Settings.BackupFolder;
        _target.TextChanged += (_, _) => { _plan = null; Show(null); };
        _browse.Click += async (_, _) => await BrowseAsync();
        _scan.Click += async (_, _) => await ScanAsync();
        _run.Click += async (_, _) => await RunAsync();
        _verify.Click += async (_, _) => await VerifyAsync();
        _cancel.Click += (_, _) => _work?.Cancel();
        Closing += (_, _) => _work?.Cancel();
        Opened += async (_, _) => await OpenedAsync();
        ToolTip.SetTip(_verify, T("Liest alle Kopien und vergleicht sie mit den gespeicherten Prüfsummen. Das dauert bei großen Sammlungen Stunden."));
        CopyText.Enable(_list, o => o is BackupStep s ? s.Error != "" ? $"{s.Path}: {s.Error}" : s.Path : "");
        _list.ItemTemplate = new FuncDataTemplate<BackupStep>((s, _) => s == null ? null : View(s));

        Grid.SetColumn(_browse, 1);
        Grid.SetColumn(_scan, 2);
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 4, 0, 0), Children = { _target, _browse, _scan } };
        var header = new StackPanel { Children = { _source, new TextBlock { Text = player ? T("Musikordner des Players") : T("Sicherung in diesem Ordner"), Margin = new Thickness(0, 12, 0, 0) }, top, _warning } };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _cancel, _verify, _run } };
        Grid.SetColumn(buttons, 1);
        var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { _status, buttons } }, _bar } };
        Zugang.Benenne(_target, player ? T("Musikordner des Players") : T("Sicherung in diesem Ordner"));
        Zugang.Benenne(_list, T("Vorschau"));
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Meldung(_status);
        Zugang.Meldung(_warning);
        Zugang.Reihenfolge(header, _list, bottom);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { header, bottom, _list } };
        _status.Text = player ? T("Übertragen werden Musik und Cover. Liegt ein Titel als FLAC und MP3 vor, kommt nur FLAC mit.")
            : T("Wähle einen Ordner auf der anderen Festplatte. Gelöscht wird dort nie etwas.");
        SetBusy(false);
    }

    private async Task OpenedAsync()
    {
        if (_target.Text is not { Length: > 0 } saved) return;
        // Im Hintergrund, denn ein Laufwerk, das nicht antwortet, darf das Fenster nicht aufhalten.
        var source = _model.Settings.EffectiveCollectionFolder;
        if (!_player && await Task.Run(() => Backup.Locate(saved, source)) is { } found && _target.Text == saved) _target.Text = found;
        await ScanAsync();
    }

    private Backup Create() => new(_model.Settings.EffectiveCollectionFolder, _target.Text!.Trim().Trim('"'), _player);

    private void SetBusy(bool busy)
    {
        _target.IsEnabled = _browse.IsEnabled = _scan.IsEnabled = !busy;
        _cancel.IsVisible = _bar.IsVisible = busy;
        _source.Text = T($"Sammlung: {_model.Settings.EffectiveCollectionFolder}");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var ready = _work == null && !string.IsNullOrWhiteSpace(_target.Text);
        _scan.IsEnabled = _verify.IsEnabled = ready;
        _run.IsEnabled = ready && _plan is { Steps.Count: > 0 };
    }

    private void Show(BackupPlan? plan)
    {
        _list.ItemsSource = plan?.Steps;
        _warning.Text = plan?.Warning;
        _warning.IsVisible = !string.IsNullOrEmpty(plan?.Warning);
        UpdateButtons();
    }

    private async Task WorkAsync(string text, bool unknownLength, Func<IProgress<(string Text, double Fraction)>, CancellationToken, Task> action)
    {
        if (_work != null || string.IsNullOrWhiteSpace(_target.Text)) return;
        if (!await _model.ClaimBackupAsync()) { _status.Text = T("Gerade läuft eine andere Übertragung. Versuch es danach noch einmal."); return; }
        if (_work != null) { _model.ReleaseBackup(); return; }
        _work = new CancellationTokenSource();
        (_status.Text, _bar.IsIndeterminate, _bar.Value) = (text, unknownLength, 0);
        SetBusy(true);
        try
        {
            await action(new Progress<(string Text, double Fraction)>(p =>
            {
                if (_work == null) return;
                (_status.Text, _bar.Value) = (p.Text, p.Fraction);
            }), _work.Token);
        }
        catch (OperationCanceledException) { _status.Text = T("Abgebrochen. Fertig kopierte Dateien bleiben erhalten, beim nächsten Mal geht es dort weiter."); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { _status.Text = e.Message; }
        finally
        {
            _work = null;
            _model.ReleaseBackup();
            SetBusy(false);
        }
    }

    private async Task BrowseAsync()
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = _player ? T("Musikordner des Players wählen") : T("Ordner für die Sicherung wählen") }, _target.Text);
        if (choice.Problem != "") _status.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        try { _target.Text = _player ? path : await Task.Run(() => Backup.SuggestTarget(path)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = e.Message; return; }
        await ScanAsync();
    }

    private Task ScanAsync() => WorkAsync(T("Sammlung und Ziel werden verglichen …"), true, async (_, ct) =>
    {
        _plan = null;
        Show(null);
        await _model.RefreshPlaylistsAsync();
        var backup = Create();
        _plan = await Task.Run(() => backup.Scan(ct), ct);
        Show(_plan);
        _status.Text = Summary(_plan);
    });

    private static string Summary(BackupPlan p)
    {
        int Count(BackupAction a) => p.Steps.Count(s => s.Action == a);
        var last = p.Last is { } l ? T($" Zuletzt vollständig übertragen am {l:dd.MM.yyyy} um {l:HH:mm}.") : "";
        if (p.Steps.Count == 0) return T($"Alles auf dem neuesten Stand, {p.Unchanged} Dateien.{last}");
        return T($"Neu: {Count(BackupAction.New)}, geändert: {Count(BackupAction.Changed)}, entfallen: {Count(BackupAction.Removed)}, zu kopieren: {(p.BytesToCopy < 1e9 ? T($"{p.BytesToCopy / 1e6:0} MB") : T($"{p.BytesToCopy / 1e9:0.0} GB"))}.{(Count(BackupAction.Renamed) is > 0 and var renamed ? T($" Umbenannt: {renamed}.") : "")}{last}");
    }

    private Task RunAsync() => WorkAsync(T("Die Übertragung beginnt …"), false, async (progress, ct) =>
    {
        if (_plan is not { } plan) return;
        var backup = Create();
        var problem = _model.Change(s =>
        {
            var folder = _target.Text!.Trim().Trim('"');
            if (_player) s.PlayerFolder = folder;
            else s.BackupFolder = folder;
        });
        // Danach muss neu verglichen werden, auch nach einem Abbruch.
        _plan = null;
        await Task.Run(() => backup.Run(plan, progress, ct), ct);
        var failed = plan.Steps.Where(s => s.Error != "").ToList();
        if (!_player && failed.Count == 0) _model.BackupFinished(_model.Settings.BackupFolder);
        _list.ItemsSource = failed;
        _warning.IsVisible = false;
        _status.Text = (failed.Count == 0 ? T("Fertig. Alle Dateien sind übertragen und geprüft.") + (_player ? T(" Lass jetzt den Player seine Musiksammlung neu einlesen, beim Vault in der BluOS-App mit „Reindex music collection“.") : "") : T($"{plan.Steps.Count - failed.Count} von {plan.Steps.Count} Dateien erledigt. Die Liste zeigt, was nicht ging.")) + (problem != "" ? " " + problem : "");
    });

    private Task VerifyAsync() => WorkAsync(T("Die Kopien werden gelesen …"), false, async (progress, ct) =>
    {
        var backup = Create();
        var (good, bad) = await Task.Run(() => backup.Verify(progress, ct), ct);
        if (bad.Count == 0) { _status.Text = T($"Alle {good} Dateien am Ziel sind unversehrt."); return; }
        _plan = null;
        _warning.IsVisible = false;
        _list.ItemsSource = bad.Select(b => new BackupStep(BackupAction.Changed, b, 0) { Error = T("fehlt oder ist beschädigt") }).ToList();
        _status.Text = T($"{bad.Count} Dateien am Ziel fehlen oder sind beschädigt. Klicke auf „Vergleichen“ und dann auf „{_run.Content}“, um sie zu erneuern.");
        UpdateButtons();
    });

    private StackPanel View(BackupStep s)
    {
        var text = s.Error != "" ? s.Error : s.Action switch
        {
            BackupAction.New => T("neu"),
            BackupAction.Renamed => T("umbenannt"),
            BackupAction.Changed => _player ? T("geändert, wird ersetzt") : T("geändert, die alte Fassung bleibt erhalten"),
            _ => _player ? T("entfallen, die Kopie wird vom Player entfernt") : T($"nicht mehr in der Sammlung, kommt in den Ordner „{Backup.OldFolder}“"),
        };
        return new() { Spacing = 2, Children = { new TextBlock { Text = s.Path, TextTrimming = TextTrimming.CharacterEllipsis }, new TextBlock { Text = text, Classes = { "hint" } } } };
    }
}
