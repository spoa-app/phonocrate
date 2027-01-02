using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Alte Musikordner erfassen, Vorschau zeigen und in die Sammlung kopieren.</summary>
public sealed class ImportWindow : Window, IWorking
{
    public bool Working => _work != null;
    private readonly MainModel _model;
    private readonly TextBox _sources = new() { AcceptsReturn = true, MinHeight = 76, PlaceholderText = T(@"Ein Ordner je Zeile, zum Beispiel \\VAULT\Shared\Music") };
    private readonly Button _browse = new() { Content = T("Ordner hinzufügen"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _scan = new() { Content = T("Vorschau erstellen") };
    private readonly TextBox _target = new();
    private readonly Button _browseTarget = new() { Content = T("Wählen") };
    private readonly Button _ripped = new() { Content = T("Gerippte CDs"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly CheckBox _online = new() { Content = T("Fehlende Angaben im Internet suchen"), IsChecked = true };
    private readonly ComboBox _lossy = new() { ItemsSource = new[] { T("M4A, OGG und WMA behalten"), T("M4A, OGG und WMA zu MP3") }, Width = 285 };
    /// <summary>Gilt nur, solange das Fenster offen ist, damit niemand den Schalter vergisst.</summary>
    private readonly CheckBox _clean = new() { Content = T("Quelle nach dem Kopieren löschen") };
    private readonly ComboBox _area = new() { ItemsSource = new[] { T("Bereich selbst erkennen") }.Concat(Areas.All.Select(a => Areas.NameOf(a))).ToArray(), SelectedIndex = 0 };
    private readonly Area[] _areas = Areas.All;
    private readonly Button _install = new() { Content = T("ffmpeg herunterladen (39 MB)") };
    private readonly Button _choose = new() { Content = T("ffmpeg.exe wählen") };
    private readonly StackPanel _missing;
    private readonly ComboBox _filter = new() { ItemsSource = new[] { T("Alle Alben"), T("Bereit"), T("Unklar"), T("Doppelt"), T("Bessere Fassung"), T("Unvollständig"), T("Kopiert"), T("Fehlgeschlagen"), T("Wartet auf ffmpeg") }, SelectedIndex = 0, MinWidth = 170 };
    private readonly ListBox _list = new();
    /// <summary>Steht dort, wo später die Vorschau erscheint.</summary>
    private readonly TextBlock _first = new()
    {
        TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 520, Margin = new Thickness(16), FontSize = 15, IsHitTestVisible = false,
        Text = T("Füge oben deine Musikordner hinzu und klick dann auf „Vorschau erstellen“. Danach siehst du hier, was übernommen wird, und startest es mit „Kopieren“."),
    };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Text = T("Ohne den Haken „Quelle nach dem Kopieren löschen“ werden die alten Ordner nur gelesen.") };
    private readonly ProgressBar _bar = new() { Maximum = 1, IsVisible = false, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button _save = new() { Content = T("Liste speichern") };
    private readonly Button _cancel = new() { Content = T("Abbrechen"), IsVisible = false };
    private readonly Button _copy = new() { Content = T("Kopieren") };
    private ImportPlan? _plan;
    /// <summary>Gehört zur Vorschau, damit beim Kopieren dieselben Einstellungen gelten.</summary>
    private Importer? _importer;
    private CancellationTokenSource? _work;

    /// <summary>Eine Zeile der Vorschau.</summary>
    private sealed class Row(ImportAlbum album, Action changed) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        public ImportAlbum Album => album;
        public bool CanSelect => album.State is ImportState.Ready or ImportState.Better or ImportState.Unclear or ImportState.Failed;
        public bool Selected { get => album.Selected; set { album.Selected = value; PropertyChanged?.Invoke(this, new(nameof(Selected))); changed(); } }
    }

    private static ImportWindow? _open;

    /// <summary>Es gibt nur ein Fenster, damit nie zwei Kopiervorgänge gleichzeitig laufen.</summary>
    public static void Open(MainModel model, Window owner, bool ripped = false, IReadOnlyList<string>? sources = null)
    {
        if (_open != null) _open.Activate();
        else
        {
            _open = new ImportWindow(model);
            _open.Closed += (_, _) => _open = null;
            _open.Show(owner);
        }
        if (ripped) _ = _open.TakeRippedAsync();
        if (sources != null) _ = _open.TakeAsync(sources);
    }

    /// <summary>Trägt diese Ordner ein und zeigt gleich die Vorschau.</summary>
    private async Task TakeAsync(IReadOnlyList<string> sources)
    {
        if (_work != null) return;
        _sources.Text = string.Join(Environment.NewLine, _plan == null ? Sources().Concat(sources).Distinct(StringComparer.OrdinalIgnoreCase) : sources);
        await ScanAsync();
    }

    private ImportWindow(MainModel model)
    {
        _model = model;
        Title = T("Alte Musik übernehmen");
        Width = 860;
        Height = 680;
        MinWidth = 700;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _browse.Click += async (_, _) => await BrowseAsync();
        _ripped.Click += async (_, _) => await TakeRippedAsync();
        ToolTip.SetTip(_ripped, T("Übernimmt die CDs aus dem Ordner, in den das Programm rippt"));
        _target.Text = model.Settings.CollectionFolder;
        ToolTip.SetTip(_target, T("Ordner der Sammlung. Leer lassen, wenn sie im selben Ordner liegen soll wie die gerippten CDs."));
        // Die Vorschau gilt nur für ihr Ziel.
        _target.TextChanged += (_, _) => { if (_plan != null) { _plan = null; Fill(); _status.Text = T("Das Ziel ist geändert. Erstelle die Vorschau neu."); } };
        _target.LostFocus += (_, _) => ApplyTarget();
        _browseTarget.Click += async (_, _) => await BrowseTargetAsync();
        _scan.Click += async (_, _) => await ScanAsync();
        _copy.Click += async (_, _) => await CopyAsync();
        _save.Click += async (_, _) => await SaveAsync();
        _cancel.Click += (_, _) => _work?.Cancel();
        _filter.SelectionChanged += (_, _) => Fill();
        Closing += (_, _) => _work?.Cancel();
        _list.ItemTemplate = new FuncDataTemplate<Row>((row, _) => row == null ? null : View(row));

        CopyText.Enable(_list, o => o is Row { Album: var a }
            ? string.Join(Environment.NewLine, [$"{a.Album.Artist} – {a.Album.Title}", T($"{a.Tracks.Count} Titel, {a.Formats}, {Importer.Describe(a.State)}{(a.Note != "" ? $". {a.Note}" : "")}"), T($"Alt: {a.Folder}"), T($"Neu: {a.TargetFolder}")]) : "");

        var side = new StackPanel { Spacing = 8, MinWidth = 170, Children = { _browse, _ripped } };
        Grid.SetColumn(side, 1);
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { _sources, side } };
        _lossy.SelectedIndex = (int)model.Settings.LossyImport;
        ToolTip.SetTip(_lossy, T("Behalten klingt besser, denn jedes weitere Umwandeln kostet Qualität. Verlustfreie Dateien werden immer zu FLAC."));
        _lossy.SelectionChanged += async (_, _) =>
        {
            var problem = _model.Change(s => s.LossyImport = (LossyImport)_lossy.SelectedIndex);
            // Die Vorschau zeigt die Zielformate, deshalb gilt sie nach der Umstellung nicht mehr.
            if (_plan != null) await ScanAsync();
            if (problem != "") _status.Text = problem;
        };
        ToolTip.SetTip(_area, T("Das Programm erkennt Klassik, Filmmusik und Hörbücher am Genre und an der Dateiart. Enthalten die Ordner nur eines davon, leg es hier fest."));
        _area.SelectionChanged += async (_, _) => { if (_plan != null) await ScanAsync(); };
        Zugang.Benenne(_area, T("Bereich"));
        _install.Click += async (_, _) => await InstallAsync();
        _choose.Click += async (_, _) => await ChooseConverterAsync();
        _missing = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 0, 0, 8), IsVisible = false,
            Children = { new SelectableTextBlock { Text = T("Zum Umwandeln fehlt das kostenlose Programm ffmpeg."), VerticalAlignment = VerticalAlignment.Center }, _install, _choose },
        };
        Grid.SetColumn(_lossy, 1);
        Grid.SetColumn(_filter, 2);
        var options = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 8), Children = { new WrapPanel { ItemSpacing = 16, LineSpacing = 8, Children = { _area, _online, _clean } }, _lossy, _filter } };
        ToolTip.SetTip(_clean, T("Nur Dateien, deren Musik laut Prüfsumme unverändert in der Sammlung steht, und erst nach einer Rückfrage. Auf Netzlaufwerken löscht das Programm nichts."));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _cancel, _save, _copy } };
        Grid.SetColumn(buttons, 1);
        var bottom = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Children = { _status, buttons } }, _bar } };
        var targetLabel = new TextBlock { Text = T("Ziel (Sammlung)"), VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(_target, 1);
        Grid.SetColumn(_browseTarget, 2);
        // Erst Quelle und Ziel, dann die Vorschau.
        Grid.SetColumn(_scan, 3);
        var target = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), ColumnSpacing = 8, Margin = new Thickness(0, 8, 0, 0), Children = { targetLabel, _target, _browseTarget, _scan } };
        var header = new StackPanel { Children = { new TextBlock { Text = T("Alte Musikordner"), Margin = new Thickness(0, 0, 0, 4) }, top, target, options, _missing } };
        _list.Margin = new Thickness(0, 8, 0, 0);
        Zugang.Benenne(_sources, T("Alte Musikordner"));
        Zugang.Benenne(_target, T("Ziel (Sammlung)"));
        Zugang.Benenne(_browseTarget, $"{_browseTarget.Content}: {T("Ziel (Sammlung)")}");
        Zugang.Benenne(_lossy, T("Formate mit Verlust"));
        Zugang.Benenne(_filter, T("Anzeigen"));
        Zugang.Benenne(_list, T("Vorschau"));
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Meldung(_status);
        Zugang.Reihenfolge(header, _list, bottom);
        // Die Leertaste schaltet das Häkchen der gewählten Zeile um, ohne dass der Fokus in die Zeile muss.
        _list.KeyDown += (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Space || e.Source is CheckBox || _list.SelectedItem is not Row { CanSelect: true } row) return;
            row.Selected = !row.Selected;
            e.Handled = true;
        };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { header, bottom, new Panel { Children = { _list, _first } } } };
        SetBusy(false);
    }

    private void SetBusy(bool busy)
    {
        _sources.IsEnabled = _target.IsEnabled = _browseTarget.IsEnabled = _ripped.IsEnabled = _browse.IsEnabled = _scan.IsEnabled = _online.IsEnabled = _clean.IsEnabled = _lossy.IsEnabled = _install.IsEnabled = _choose.IsEnabled = _list.IsEnabled = !busy;
        _cancel.IsVisible = busy;
        _bar.IsVisible = busy;
        _target.PlaceholderText = T($"Wie beim Rippen: {_model.Settings.EffectiveTargetFolder}");
        UpdateButtons();
    }

    private void UpdateButtons()
    {
        var chosen = _plan?.Albums.Where(a => a.Selected).ToList() ?? [];
        _copy.Content = chosen.Count == 0 ? T("Kopieren") : T($"{(chosen.Count == 1 ? T("1 Album") : T($"{chosen.Count} Alben"))} kopieren ({(chosen.Sum(a => a.Size) is var size && size < 1e9 ? T($"{size / 1e6:0} MB") : T($"{size / 1e9:0.0} GB"))})");
        _copy.IsEnabled = _work == null && chosen.Count > 0;
        // Blau ist immer der nächste Schritt.
        _scan.Classes.Set("accent", _plan == null);
        _copy.Classes.Set("accent", _plan != null);
        _first.IsVisible = _plan == null && _work == null;
        _save.IsEnabled = _work == null && _plan is { Albums.Count: > 0 };
    }

    private async Task BrowseAsync()
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = T("Alten Musikordner wählen"), AllowMultiple = true });
        if (choice.Problem != "") _status.Text = choice.Problem;
        var lines = Sources().Concat(choice.Pfade).Distinct(StringComparer.OrdinalIgnoreCase);
        _sources.Text = string.Join(Environment.NewLine, lines);
    }

    private async Task BrowseTargetAsync()
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = T("Ordner der Sammlung wählen") });
        if (choice.Problem != "") _status.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        _target.Text = path;
        ApplyTarget();
    }

    /// <summary>Merkt sich das Ziel als Ordner der Sammlung.</summary>
    private bool ApplyTarget()
    {
        var problem = _model.SetCollectionFolder(_target.Text ?? "");
        if (problem != "") _status.Text = problem;
        return problem == "";
    }

    /// <summary>Trägt den Rip-Ordner als Quelle ein und zeigt gleich die Vorschau.</summary>
    private async Task TakeRippedAsync()
    {
        if (_work != null || !ApplyTarget()) return;
        if (!_model.Settings.HasOwnCollection)
        {
            _status.Text = T("Gerippte CDs liegen schon in der Sammlung. Trag oben ein anderes Ziel ein, zum Beispiel einen Ordner auf dem NAS.");
            return;
        }
        _sources.Text = _model.Settings.EffectiveTargetFolder;
        await ScanAsync();
    }

    private List<string> Sources() => (_sources.Text ?? "").Split('\n').Select(l => l.Trim().Trim('"')).Where(l => l != "").ToList();

    /// <summary>Führt eine längere Arbeit aus und zeigt Fehler in der Statuszeile.</summary>
    private async Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (_work != null) return;
        _work = new CancellationTokenSource();
        SetBusy(true);
        try { await action(_work.Token); }
        catch (OperationCanceledException) { _status.Text = T("Abgebrochen. Fertig kopierte Alben bleiben erhalten."); }
        catch (Exception e) { _status.Text = e is AggregateException { InnerException: { } inner } ? inner.Message : e.Message; }
        finally
        {
            _work = null;
            SetBusy(false);
            Fill();
        }
    }

    private async Task ScanAsync()
    {
        var sources = Sources();
        if (sources.Count == 0) { _status.Text = T("Füge zuerst einen alten Musikordner hinzu."); return; }
        if (!ApplyTarget()) return;
        var target = Path.GetFullPath(_model.Settings.EffectiveCollectionFolder).TrimEnd(Path.DirectorySeparatorChar);
        if (sources.Any(s => Path.GetFullPath(s).TrimEnd(Path.DirectorySeparatorChar).Equals(target, StringComparison.OrdinalIgnoreCase)))
        {
            _status.Text = T("Alter Ordner und Ziel sind gleich. Trag bei „Ziel“ einen anderen Ordner für die Sammlung ein.");
            return;
        }
        _plan = null;
        Fill();
        _bar.IsIndeterminate = true;
        await RunAsync(async ct =>
        {
            _status.Text = T("Die Ordner werden durchsucht …");
            var progress = new Progress<string>(t => { if (_work != null) _status.Text = t; });
            var collection = await _model.GetCollectionAsync();
            _importer = _model.CreateImporter(_area.SelectedIndex > 0 ? _areas[_area.SelectedIndex - 1] : null);
            _plan = await _importer.ScanAsync(sources, collection, _online.IsChecked == true, progress, ct);
            _status.Text = Summary(_plan);
            _missing.IsVisible = _plan.Albums.Any(a => a.State == ImportState.NeedsConverter);
        });
    }

    private async Task InstallAsync()
    {
        _bar.IsIndeterminate = false;
        _bar.Value = 0;
        var done = false;
        await RunAsync(async ct =>
        {
            using var http = OnlineData.CreateClient();
            await FfmpegTool.DownloadAsync(http, new Progress<double>(f => { if (_work != null) (_status.Text, _bar.Value) = (T($"ffmpeg wird geladen, {f * 100:0} % …"), f); }), ct);
            done = true;
        });
        if (done) await CheckConverterAsync(FfmpegTool.Automatic);
    }

    private async Task ChooseConverterAsync()
    {
        var choice = await this.DateiAsync(new FilePickerOpenOptions { Title = T("ffmpeg.exe wählen") });
        if (choice.Problem != "") _status.Text = choice.Problem;
        if (choice.Pfad is { } path) await CheckConverterAsync(path);
    }

    private async Task CheckConverterAsync(string path)
    {
        if (await Task.Run(() => FfmpegTool.Find(path)) == null) { _status.Text = T("ffmpeg wurde nicht gefunden oder startet nicht."); return; }
        _model.Change(s => s.FfmpegPath = path);
        _missing.IsVisible = false;
        await ScanAsync();
    }

    private static string Summary(ImportPlan p)
    {
        int Count(ImportState s) => p.Albums.Count(a => a.State == s);
        var text = T($"Bereit: {Count(ImportState.Ready)}, doppelt: {Count(ImportState.Duplicate)}, unklar: {Count(ImportState.Unclear)}.");
        if (Count(ImportState.Better) is > 0 and var better) text += T($" Besser als in der Sammlung: {better}.");
        if (Count(ImportState.NeedsConverter) is > 0 and var waiting) text += T($" Ohne ffmpeg nicht möglich: {waiting}.");
        if (p.Unreadable.Count > 0) text += T($" {p.Unreadable.Count} Dateien nicht lesbar, siehe Liste.");
        if (p.OtherFormats.Count > 0) text += T($" Nicht unterstützt: {string.Join(", ", p.OtherFormats.Select(f => $"{f.Value} {f.Key[1..].ToUpperInvariant()}"))}.");
        return text;
    }

    private async Task CopyAsync()
    {
        if (_plan is not { } plan || _importer is not { } importer) return;
        var count = plan.Albums.Count(a => a.Selected);
        _bar.IsIndeterminate = false;
        _bar.Value = 0;
        await RunAsync(async ct =>
        {
            var progress = new Progress<(string Text, double Fraction)>(p =>
            {
                if (_work == null) return;
                _status.Text = p.Text;
                _bar.Value = p.Fraction;
            });
            await importer.CopyAsync(plan, _model.OnImported, progress, ct);
            var failed = plan.Albums.Count(a => a.State == ImportState.Failed);
            _status.Text = T($"Fertig. {count - failed} von {count} Alben kopiert und geprüft.")
                           + (failed > 0 ? T($" {failed} fehlgeschlagen, wähle sie noch einmal aus.") : "") + T($" Die Liste liegt in der Sammlung unter „{Path.GetFileName(Importer.LogFolder(importer.Root))}“.");
            if (_clean.IsChecked == true) await CleanAsync(plan, importer, ct);
        });
    }

    /// <summary>Vergleicht alles Kopierte noch einmal mit der Quelle, fragt nach und löscht dann.</summary>
    private async Task CleanAsync(ImportPlan plan, Importer importer, CancellationToken ct)
    {
        var done = _status.Text;
        var progress = new Progress<(string Text, double Fraction)>(p =>
        {
            if (_work == null) return;
            _status.Text = T($"Kopie und Quelle werden verglichen: {p.Text}");
            _bar.Value = p.Fraction;
        });
        CleanupPlan check;
        try { check = await Task.Run(() => SourceCleanup.Check(plan, importer.Root, progress, ct), ct); }
        catch (OperationCanceledException) { _status.Text = $"{done} {T("In der Quelle wurde nichts gelöscht.")}"; return; }
        // Späte Fortschrittsmeldungen dürfen das Ergebnis nicht überschreiben.
        await Task.Delay(50, CancellationToken.None);
        var notes = (check.OnNetwork > 0 ? T($" {check.OnNetwork} Dateien auf Netzlaufwerken bleiben.") : "")
                    + (check.Kept > 0 ? T($" {check.Kept} Dateien bleiben, weil sie umgewandelt wurden oder sich nicht sicher vergleichen lassen.") : "");
        if (check.Files.Count == 0) { _status.Text = $"{done} {T("In der Quelle wurde nichts gelöscht.")}{notes}"; return; }
        var size = check.Size < 1e9 ? T($"{check.Size / 1e6:0} MB") : T($"{check.Size / 1e9:0.0} GB");
        var recycled = check.Files.All(f => SourceCleanup.HasRecycleBin(f.Path));
        var question = T($"Dateien: {check.Files.Count}, Größe: {size}, Ordner: {check.Folders}. Die Musik darin steht laut Prüfsumme unverändert in der Sammlung.") + notes + "\n\n"
                       + string.Join('\n', check.Files.Select(f => Path.GetDirectoryName(f.Path)).Distinct(StringComparer.OrdinalIgnoreCase).Take(6)) + (check.Folders > 6 ? "\n…" : "") + "\n\n"
                       + (recycled ? T("Sie kommen in den Papierkorb, solange er groß genug ist.") : T("Dieses Laufwerk hat keinen Papierkorb. Die Dateien sind danach endgültig weg."));
        if (!await new AskWindow(T("Quelle löschen?"), question, T("Löschen"), T("Behalten")).ShowDialog<bool>(this)) { _status.Text = $"{done} {T("In der Quelle wurde nichts gelöscht.")}"; return; }
        _status.Text = T("Die alten Dateien werden gelöscht …");
        var settings = _model.Settings.Clone();
        var gone = await Task.Run(() => { SourceCleanup.Delete(check, settings, ct); return check.Files.Count(f => !File.Exists(f.Path)); }, CancellationToken.None);
        _status.Text = $"{done} {T($"In der Quelle gelöscht: {gone} von {check.Files.Count} Dateien.")}{notes}";
    }

    private async Task SaveAsync()
    {
        if (_plan is not { } plan) return;
        var choice = await this.SpeichernAsync(new FilePickerSaveOptions { Title = T("Liste speichern"), SuggestedFileName = T("Alte Musik.csv"), DefaultExtension = "csv" });
        if (choice.Problem != "") _status.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        try { await Task.Run(() => Importer.SaveList(plan, path)); _status.Text = T($"Gespeichert: {path}"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = T($"Liste nicht gespeichert: {e.Message}"); }
    }

    private void Fill()
    {
        _list.ItemsSource = _plan?.Albums.Where(a => _filter.SelectedIndex switch
        {
            1 => a.State == ImportState.Ready, 2 => a.State == ImportState.Unclear, 3 => a.State == ImportState.Duplicate,
            4 => a.Replaces != null, 5 => a.State != ImportState.Duplicate && a.Missing.Count > 0, 6 => a.State == ImportState.Copied, 7 => a.State == ImportState.Failed, 8 => a.State == ImportState.NeedsConverter, _ => true,
        }).Select(a => new Row(a, UpdateButtons)).ToList();
        UpdateButtons();
    }

    private static Grid View(Row row)
    {
        var a = row.Album;
        var check = new CheckBox { VerticalAlignment = VerticalAlignment.Top, IsEnabled = row.CanSelect, DataContext = row };
        check.Bind(CheckBox.IsCheckedProperty, new ReflectionBinding(nameof(Row.Selected)) { Mode = BindingMode.TwoWay });
        var name = a.Album.IsUnknown ? T("Unbekanntes Album")
            : $"{a.Album.Artist} – {a.Album.Title}{(a.Album.Year != "" ? $" ({a.Album.Year})" : "")}{(a.Album.DiscCount > 1 ? T($", CD {a.Album.DiscNumber} von {a.Album.DiscCount}") : "")}";
        Zugang.Benenne(check, name);
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        text.Children.Add(new TextBlock { Text = T($"{a.Tracks.Count} Titel, {a.Formats}, {Importer.Describe(a.State)}{(a.Note != "" ? $". {a.Note}" : "")}"), TextWrapping = TextWrapping.Wrap });
        if (a.Quality is { } here) text.Children.Add(new TextBlock { Text = a.Existing is { } there ? T($"Hier: {here.Description}. In der Sammlung: {there.Description}.") : T($"Qualität: {here.Description}"), TextWrapping = TextWrapping.Wrap });
        if (a.Advice != "") text.Children.Add(new TextBlock { Text = a.Advice, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = T($"Alt: {a.Folder}"), Classes = { "hint" } });
        if (a is { State: ImportState.Unclear, RecordPath: null })
            text.Children.Add(new TextBlock { Text = T($"Dateien: {string.Join(", ", a.Tracks.Take(4).Select(t => Path.GetFileName(t.Path)))}{(a.Tracks.Count > 4 ? " …" : "")}"), Classes = { "hint" } });
        if (a.State != ImportState.Duplicate) text.Children.Add(new TextBlock { Text = T($"Neu: {a.TargetFolder}"), Classes = { "hint" } });
        ToolTip.SetTip(text, string.Join("\n", a.Tracks.Take(40).Select(t => $"{Path.GetFileName(t.Path)}  →  {(t.Target != "" ? Path.GetFileName(t.Target) : T("bleibt, wo es ist"))}")));
        Grid.SetColumn(text, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 4, Children = { check, text } };
    }
}
