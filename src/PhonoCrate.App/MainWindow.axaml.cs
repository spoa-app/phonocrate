using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

public partial class MainWindow : Window
{
    private readonly MainModel _model = new();

    public MainWindow()
    {
        DataContext = _model;
        Startup.Step("Fensterinhalt laden");
        InitializeComponent();
        Look.Size(this, Width, Height);
        Startup.Step("DVD-Teil vorbereiten");
        DockPanel.SetDock(_bar = new PlayerBar(_model, false), Dock.Bottom);
        Root.Children.Insert(Root.Children.Count - 1, _bar);
        Program.ErrorShown = t => _model.Status = t;
        AlbumDrop.Enable(this, _model, t => _model.Status = t);
        CoverDrop.Enable(this, CoverPlace, () => _model.HasDisc, over => CoverHere.IsVisible = over, _model.UseCover, t => _model.Status = t);
        _model.AttentionNeeded += () =>
        {
            ShowMain();
            Sound(0x30);
            // Wer gerade woanders tippt oder bei den DVDs ist, soll nicht plötzlich hier landen.
            if (Tabs.SelectedItem != CdTab || FocusManager?.GetFocusedElement() is TextBox { IsEffectivelyVisible: true } busy && busy != ArtistBox) return;
            ArtistBox.Focus();
            // Getippt oder gescannt ersetzt das Neue, was dort steht.
            ArtistBox.SelectAll();
        };
        _model.AttentionSound += () => Sound(0x30);
        _model.Finished += () => Sound(0x40);
        _dvd = new DvdModell(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, "dvd-einstellungen.json"), Program.DemoMode ? _ => [] : null)
        {
            // Beide Reiter teilen sich die Laufwerke. Beim Lesen einer CD und im Stapelbetrieb hat die CD Vorrang.
            Pausiert = () => _model.NeedsDrive,
            Notiere = ErrorLog.Write,
        };
        _model.DriveInUse = () => _dvd.Laeuft;
        _model.DvdDrive = () => _dvd.Sichert;
        _model.IsStuck = _dvd.Haengt;
        _dvd.DvdErkannt += () => { DvdTab.IsVisible = true; Follow(DvdTab); ComeBack(); };
        _dvd.FrageGestellt += () => { ShowDvd(); DvdView.ZeigeSichern(); Sound(0x30); };
        _model.DiscFound += () => { Follow(CdTab); ComeBack(); };
        void AskArtist() => Hint.Ask(_model, _model is { HasView: true, IsLocked: false, BatchMode: false } ? _model.Artist : "", _model.ArtistIsSure);
        Hint.Take = name => _model.Artist = name;
        _model.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(MainModel.Artist) or nameof(MainModel.HasView) or nameof(MainModel.IsLocked)) AskArtist(); };
        _model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(MainModel.BackupNeedsLook) && _model.BackupNeedsLook) ComeBack(); };
        _problems = new(() => _model.Settings.ShowDiscProblems, name => _model.EjectAsync(name), ShowDiscProblem);
        _model.DiscProblem += (drive, text, sure) => _ = _problems.TellAsync(drive, text, sure);
        _model.DiscGone += _problems.Forget;
        _dvd.DiscEntnommen += _problems.Forget;
        _dvd.DiscGelesen += (drive, problem) => { if (problem != null) _ = _problems.TellAsync(drive, problem, true); else _problems.Recognized(drive); };
        DvdView.DataContext = _dvd;
        _dvd.Starten();
        Updater.Changed += ShowUpdater;
        Closed += (_, _) => { Updater.Changed -= ShowUpdater; _restart?.Stop(); };
        if (!Program.DemoMode || Program.ForceBackup) _model.StartAutoBackup();
        if (_model.Settings.WebPlayer) _ = _model.Web.RefreshAsync();
        if (Program.Minimized) WindowState = WindowState.Minimized;
        // Der Explorer startet je markierter Datei ein Programm, deshalb wird kurz gesammelt.
        _orders.Tick += async (_, _) => { _orders.Stop(); await TakeOrdersAsync(false); };
        SingleInstance.OnSecondStart(() => Avalonia.Threading.Dispatcher.UIThread.Post(() => { _orders.Stop(); _orders.Start(); }));
        Opened += async (_, _) =>
        {
            if (_opened) return;
            _opened = true;
            if (_model.Settings.CollectionAtStart && !Program.Minimized && Program.RetagFolder == null) OpenCollection(null, new());
            if (!Program.DemoMode) await TakeOrdersAsync(true);
            await LookForUpdateAsync();
        };
        _model.ViewChanged += ShowParts;
        ShowParts();
        Closing += async (_, e) =>
        {
            if (_closing) return;
            e.Cancel = true;
            if (!_ending && !_dvd.Laeuft && !_model.Busy && _collection is { Owner: null } && e.CloseReason is not (WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown)) { GoAway(); return; }
            var running = _dvd.Laeuft ? T("Es wird noch eine DVD gesichert.") : _model.Busy ? T("Es wird noch eine CD gelesen oder ein Album bearbeitet.")
                : _model.Aligning ? T("Die Schreibweisen der Sammlung werden noch angeglichen.") : _model.Renaming ? T("Die Dateien der Sammlung werden noch umbenannt.") : _model.BackupRunning ? T("Die Sammlung wird noch gesichert.") : "";
            if (running != "") { (CloseText.Text, CloseQuestion.IsVisible) = (running, true); ComeBack(); return; }
            await CloseAsync();
        };
    }

    /// <summary>Steht die Sammlung für sich, bleibt das Programm offen, bis auch sie zu ist. Das Hauptfenster verschwindet nur.</summary>
    private void GoAway()
    {
        if (OwnedWindows.FirstOrDefault(w => w is IWorking { Working: true }) is { } working) { working.Activate(); return; }
        foreach (var w in OwnedWindows.ToList()) w.Close();
        Hide();
    }

    /// <summary>Blendet aus, was in den Einstellungen unter „Ansicht“ abgewählt ist.</summary>
    private void ShowParts()
    {
        foreach (var (part, controls) in new (string, Control[])[] { ("cover", [CoverPart]), ("batch", [BatchPart]), ("numbering", [NumberingLabel, NumberingPart]), ("details", [DetailsPart]), ("barcode", [BarcodeLabel, BarcodePart]),
            ("genre", [GenreLabel, GenrePart]), ("year", [YearLabel, YearPart]), ("discs", [DiscsPart]), ("area", [AreaLabel, AreaPart, ComposerPart]), ("narrator", [NarratorPart]), ("folder", [FolderPart]), ("retag", [RetagPart]), ("read", [ReadPart]) })
            foreach (var c in controls) c.IsVisible = _model.Settings.Shows("main." + part);
        // Liegt gerade eine DVD im Laufwerk, bleibt ihr Reiter bis zum Wechsel.
        DvdTab.IsVisible = _model.Settings.Shows("main.dvd") || Tabs.SelectedItem == DvdTab;
    }

    /// <summary>Zeigt den Reiter zur eingelegten Disc, außer jemand ist gerade mit etwas anderem beschäftigt.</summary>
    private void Follow(TabItem tab)
    {
        if (!_model.Settings.FollowDisc || _dvd.Formular.Geaendert && Tabs.SelectedItem == DvdTab) return;
        if (tab == DvdTab ? _model.Busy : _dvd.Laeuft) return;
        Tabs.SelectedItem = tab;
        if (tab == DvdTab) DvdView.ZeigeSichern();
    }

    private readonly Avalonia.Threading.DispatcherTimer _orders = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private long _ordered = -10_000;

    /// <summary>Führt aus, was im Kontextmenü des Explorers gewählt wurde. Ohne Auftrag wollte jemand nur das Fenster sehen.</summary>
    private async Task TakeOrdersAsync(bool starting)
    {
        var orders = await Task.Run(ExplorerMenu.Collect);
        if (orders.Count == 0)
        {
            // Nachzügler, deren Auftrag schon mit den anderen abgeholt ist.
            if (!starting && Environment.TickCount64 - _ordered > 5_000) ShowMain();
            return;
        }
        _ordered = Environment.TickCount64;
        Window window = _collection ?? (Window)this;
        if (_collection == null) ShowMain();
        else
        {
            if (_collection.WindowState == WindowState.Minimized) _collection.WindowState = WindowState.Normal;
            _collection.Activate();
        }
        try { await ExplorerMenu.RunAsync(_model, window, orders, t => { if (_collection != null) _collection.Say(t); else _model.Status = t; }); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _model.Status = e.Message; }
    }

    private void UpdateExplorerMenu()
    {
        // Das Store-Paket darf nichts in die Registrierung des Explorers schreiben.
        if (StorePackage.Active) return;
        if (Program.DemoMode || Environment.ProcessPath is not { } exe) return;
        var on = _model.Settings.ExplorerMenu;
        _ = Task.Run(() =>
        {
            try { ExplorerMenu.Set(on, exe); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(e); }
        });
    }

    private void ShowDvd()
    {
        DvdTab.IsVisible = true;
        Tabs.SelectedItem = DvdTab;
        ShowMain();
    }

    /// <summary>Holt das geschlossene Hauptfenster zurück, wenn es etwas zu sehen gibt.</summary>
    private void ComeBack() { if (_opened && !IsVisible && !_closing) Show(); }

    private void ShowMain()
    {
        ComeBack();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private readonly DvdModell _dvd;
    private readonly PlayerBar _bar;
    private bool _opened, _closing, _ending;

    private void KeepRunning(object? s, RoutedEventArgs e) => CloseQuestion.IsVisible = false;
    private async void CloseAnyway(object? s, RoutedEventArgs e) => await CloseAsync();

    private async Task CloseAsync()
    {
        if (_ending) return;
        (_ending, IsEnabled) = (true, false);
        if (_collection != null) _collection.IsEnabled = false;
        _model.Cancel();
        _model.ClosePlayer();
        // Wartet, bis unfertige Dateien gelöscht sind. Antwortet ein Laufwerk gar nicht mehr, geht es trotzdem zu.
        var patience = _dvd.Laeuft || _model.BackupRunning ? 30_000 : 5_000;
        await Task.WhenAny(Task.WhenAll(_dvd.Beenden(), _model.StopAutoBackupAsync()), Task.Delay(patience));
        _closing = true;
        if (!Program.DemoMode) SingleInstance.EndSoon();
        _collection?.Close();
        Close();
    }

    private async void Rip(object? s, RoutedEventArgs e) => await _model.RipAsync();
    private readonly DiscProblems _problems;

    /// <summary>Ist gerade ein anderes Programm vorn, erscheint der Hinweis, ohne dort die Tastatur wegzunehmen.</summary>
    private void ShowDiscProblem(Window window)
    {
        var inFront = IsActive || OwnedWindows.Any(w => w.IsActive) || _collection is { IsActive: true };
        // Wer gerade in einem anderen Fenster des Programms tippt, soll es auch weiter können.
        window.ShowActivated = IsActive;
        if (IsVisible && WindowState != WindowState.Minimized)
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Show(this);
        }
        else
        {
            window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            window.Show();
        }
        if (!inFront) Flash(window);
        if (!_model.BatchMode) Sound(0x30);
    }

    /// <summary>Lässt das Fenster in der Taskleiste blinken, bis es nach vorn geholt wird.</summary>
    private static void Flash(Window window)
    {
        if (!OperatingSystem.IsWindows() || window.TryGetPlatformHandle() is not { } handle) return;
        var info = new FlashInfo { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<FlashInfo>(), Window = handle.Handle, Flags = 3 | 12, Count = uint.MaxValue };
        FlashWindowEx(ref info);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct FlashInfo { public uint Size; public nint Window; public uint Flags; public uint Count; public uint Timeout; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FlashInfo info);

    private void Sound(uint type)
    {
        if (_model.Settings.PlaySound && OperatingSystem.IsWindows()) MessageBeep(type);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool MessageBeep(uint type);

    private async void Search(object? s, RoutedEventArgs e) => await _model.SearchAsync();

    private async void SearchOnEnter(object? s, Avalonia.Input.KeyEventArgs e)
    {
        if (e.Key == Avalonia.Input.Key.Enter) await _model.SearchAsync();
    }

    private async void OpenDataPage(object? s, RoutedEventArgs e)
    {
        if (_model.DataPage is { } page) await Launcher.LaunchUriAsync(new Uri(page));
    }

    private ScanWindow? _scan;

    /// <summary>Bleibt neben dem Hauptfenster offen, damit das Handy auch die nächsten CDs scannen kann.</summary>
    private void Scan(object? s, RoutedEventArgs e)
    {
        if (_scan != null) { _scan.Activate(); return; }
        _scan = new ScanWindow(_model);
        _scan.Closed += (_, _) => _scan = null;
        _scan.Show(this);
    }

    private async void Submit(object? s, RoutedEventArgs e)
    {
        if (_model.ToSubmit() is not { } disc) return;
        await new SubmitWindow(Sampler.ForMusicBrainz(disc.Album, _model.Settings), disc.Toc, disc.Barcode, async page =>
        {
            if (page.StartsWith("https://", StringComparison.Ordinal)) await Launcher.LaunchUriAsync(new Uri(page));
            else await Task.Run(() => _model.OpenFile(page));
        }, _model.LookFailed ? _model.LookAgainAsync : null).ShowDialog(this);
    }

    private async void SearchBarcode(object? s, Avalonia.Input.KeyEventArgs e)
    {
        // Manche Handscanner schicken am Ende einen Tabulator statt Enter.
        if (e.Key == Avalonia.Input.Key.Enter || e.Key == Avalonia.Input.Key.Tab && e.KeyModifiers == 0 && _model.BarcodeReady) await _model.SearchAsync(true);
    }

    private async void OpenRecord(object? s, RoutedEventArgs e)
    {
        // Meist geht es um das zuletzt gespeicherte Album.
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions
        {
            Title = T("Albumordner wählen"),
        }, string.IsNullOrEmpty(_model.LastFolder) ? _model.Settings.EffectiveTargetFolder : _model.LastFolder);
        if (choice.Problem != "") _model.Status = choice.Problem;
        if (choice.Pfad is not { } folder) return;
        var files = AlbumRecord.FindIn(folder);
        if (files.Length == 0) { _model.Status = T("In diesem Ordner liegt keine cd-info.json."); return; }
        var file = files.Length == 1 ? files[0] : await new ChooseDiscWindow(files).ShowDialog<string?>(this);
        if (file != null) await _model.OpenRecordAsync(file);
    }

    private CollectionWindow? _collection;

    private void OpenCollection(object? s, RoutedEventArgs e)
    {
        _model.ScanCollection();
        if (_collection != null)
        {
            if (_collection.WindowState == WindowState.Minimized) _collection.WindowState = WindowState.Normal;
            _collection.Activate();
            return;
        }
        var apart = _model.Settings.CollectionApart;
        _collection = new CollectionWindow(_model, apart ? ShowMain : null);
        _collection.Settings.Mark(_newVersion);
        _collection.Settings.Click += async (_, _) =>
        {
            if (_collection is not { } from) return;
            var before = _model.Status;
            await OpenSettingsAsync(false, from);
            // Ohne Hauptfenster stünde die Antwort sonst nirgends.
            if (_model.Status != before) from.Say(_model.Status);
        };
        // Die Leiste steht immer nur in einem Fenster: in der Sammlung, solange sie zu sehen ist.
        _collection.Closed += (_, _) =>
        {
            _collection = null;
            _bar.Elsewhere = false;
            // Das letzte sichtbare Fenster ist zu, also endet das Programm.
            if (!IsVisible && !_ending) Close();
        };
        _collection.PropertyChanged += (_, change) => { if (change.Property == WindowStateProperty && _collection != null) _bar.Elsewhere = _collection.WindowState != WindowState.Minimized; };
        _bar.Elsewhere = true;
        if (apart) _collection.Show(); else _collection.Show(this);
    }

    private async void OpenRework(object? s, RoutedEventArgs e)
    {
        var file = await new ReworkWindow(_model.Rework).ShowDialog<string?>(this);
        _model.ReworkChanged();
        if (file != null) await _model.OpenRecordAsync(file);
    }

    private async void CopyDetails(object? s, RoutedEventArgs e)
    {
        if (Clipboard is { } clipboard) await clipboard.SetTextAsync(Texts.Plain(_model.Details()));
    }

    private async void CheckStored(object? s, RoutedEventArgs e) => await _model.CheckStoredAsync();

    private void Cancel(object? s, RoutedEventArgs e) => _model.Cancel();
    private void ReadAgain(object? s, RoutedEventArgs e) => _model.ReadAgain();
    private async void Eject(object? s, RoutedEventArgs e) => await _model.EjectAsync();

    private void ToggleAll(object? s, RoutedEventArgs e)
    {
        foreach (var t in _model.Tracks) t.Selected = AllTracks.IsChecked == true;
    }

    private void ShowBackup(object? s, RoutedEventArgs e)
    {
        _model.HideBackupText();
        BackupWindow.Open(_model, this, false);
    }
    private void CancelBackup(object? s, RoutedEventArgs e) => _model.CancelBackup();
    private void HideBackup(object? s, RoutedEventArgs e) => _model.HideBackupText();

    private async void OpenSettings(object? s, RoutedEventArgs e) => await OpenSettingsAsync(false);

    private SettingsWindow? _settings;

    /// <param name="from">Das Fenster, aus dem der Klick kam. Das Hauptfenster kann gerade geschlossen sein.</param>
    private async Task OpenSettingsAsync(bool updates, Window? from = null)
    {
        // Zwei offene Fassungen würden sich gegenseitig überschreiben.
        if (_settings != null) { _settings.Activate(); return; }
        var owner = from ?? this;
        var window = _settings = new SettingsWindow(_model.Settings.Clone(), updates, _model.UsesArea, _newVersion) { OpenDriveTest = w => new DriveTestWindow(_model).ShowDialog(w) };
        Settings? changed;
        try { changed = await window.ShowDialog<Settings?>(owner); }
        finally { _settings = null; }
        if (_ending) return;
        if (window.ShowsDvd) { ShowDvd(); DvdView.ZeigeEinstellungen(); }
        var databaseFolder = _model.DatabaseFolder;
        var renumber = changed != null && changed.DiscFolders != _model.Settings.DiscFolders;
        if (changed != null) { _model.Apply(changed); UpdateExplorerMenu(); }
        ShowNewVersion(_model.Settings.CheckForUpdates ? window.Release : null, false);
        if (renumber) await RenumberAsync(_model, owner, true);
        var moving = !Folders.Same(databaseFolder, _model.DatabaseFolder);
        var newLanguage = changed != null && Texts.Find(changed.Language) != Texts.Language;
        if (!window.Restart && !newLanguage && !moving) return;
        if (window.Restart) { await RestartAsync(); return; }
        // Inzwischen kann eine Disc eingelegt worden sein.
        if (Working)
        {
            _model.Status = moving ? T("Die Datenbank zieht um, wenn du das Programm das nächste Mal öffnest.") : T("Die neue Sprache gilt, wenn du das Programm das nächste Mal öffnest.");
            return;
        }
        Updater.Restart();
        await CloseAsync();
    }

    private bool Working => _model.Busy || _model.BackupRunning || _model.Renaming || _model.Aligning || _dvd.Laeuft;

    // ---- Neustart nach einem Update ----

    private Avalonia.Threading.DispatcherTimer? _restart;

    private async void RestartNow(object? s, RoutedEventArgs e) => await RestartAsync();

    /// <summary>Startet neu. Läuft noch etwas, wartet das Programm, bis es fertig ist. Abgebrochen wird nichts.</summary>
    private async Task RestartAsync()
    {
        if (_ending) return;
        if (!Working) { _restart?.Stop(); Updater.Restart(); await CloseAsync(); return; }
        if (_restart is { IsEnabled: true }) return;
        var quiet = 0;
        _restart = new() { Interval = TimeSpan.FromSeconds(1) };
        _restart.Tick += async (_, _) =>
        {
            // Auch wer gerade etwas eintippt, ein Fenster offen hat oder CDs im Stapel liest, wird nicht unterbrochen.
            var free = !Working && !_model.NeedsDrive && !_model.NeedsAnswer && OwnedWindows.Count == 0 && _collection is not { OwnedWindows.Count: > 0 };
            quiet = free ? quiet + 1 : 0;
            if (quiet >= 3) await RestartAsync();
        };
        _restart.Start();
        ShowUpdater();
    }

    /// <summary>Ist die neue Version installiert, bleibt das mit dem Knopf stehen, egal was sonst läuft.</summary>
    private void ShowUpdater()
    {
        if (Updater.Installed is not { } release) return;
        var waiting = _restart is { IsEnabled: true };
        (UpdateLook.IsVisible, UpdateRestart.IsVisible, UpdateNote.IsVisible) = (false, !waiting, true);
        UpdateText.Text = waiting ? T("PhonoCrate startet von selbst neu, sobald alles fertig ist.") : Updater.InstalledText;
        _newVersion = release;
        SettingsButton.Mark(release);
        _collection?.Settings.Mark(release);
    }

    /// <summary>Bietet an, vorhandene Alben mit mehreren CDs so zu benennen, wie es eingestellt ist. Ohne Zustimmung bleibt alles, wie es ist.</summary>
    /// <param name="quiet">Nichts sagen, wenn schon alles stimmt.</param>
    public static async Task RenumberAsync(MainModel model, Window owner, bool quiet)
    {
        var albums = await model.FindUnnumberedAsync();
        if (albums.Count == 0)
        {
            if (!quiet) await new AskWindow(T("Nummerierung angleichen"), model.Collection is { Offline: true } ? T("Das Laufwerk ist nicht erreichbar.") : T("Alle Alben mit mehreren CDs sind schon so benannt, wie es eingestellt ist."), "", T("Schließen")).ShowDialog<bool>(owner);
            return;
        }
        if (await new AskWindow(T("Nummerierung angleichen"), T($"Alben mit mehreren CDs, die noch anders benannt sind: {albums.Count}. Soll das Programm sie umbenennen? Vorher siehst du eine Vorschau."), T("Vorschau"), T("So lassen")).ShowDialog<bool>(owner))
            await new EditWindow(model, [.. albums.SelectMany(a => a)], true, () => model.StartRenamingAsync(albums)).ShowDialog(owner);
    }

    /// <summary>Räumt nach einem Update auf und sieht leise nach, ob es eine neue Version gibt.</summary>
    private async Task LookForUpdateAsync()
    {
        if (Program.DemoMode || StorePackage.Active || Environment.ProcessPath is not { } exe) return;
        // Im Hintergrund, denn auch Registrierung und Dateien können auf sich warten lassen.
        UpdateExplorerMenu();
        var databaseFolder = _model.DatabaseFolder;
        _ = Task.Run(async () =>
        {
            try { Autostart.TakeOver(); Autostart.Repair(); Installation.Remember(exe, databaseFolder); RemoveLeftovers(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(e); }
            await Task.WhenAll(AppUpdate.CleanUpAsync(exe), ExeName.CleanUpAsync(exe));
        });
        await LookForVersionAsync();
        // Manche lassen das Programm tagelang offen.
        var again = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        again.Tick += async (_, _) => await LookForVersionAsync();
        again.Start();
        Closed += (_, _) => again.Stop();
    }

    private async Task LookForVersionAsync()
    {
        if (!_model.Settings.CheckForUpdates) return;
        try
        {
            using var http = OnlineData.CreateClient();
            ShowNewVersion(await new AppUpdate(http).FindNewerAsync(OnlineData.Version), true);
        }
        // Ohne Internet nicht stören. Unter Einstellungen, Updates, steht der Grund.
        catch (IOException) { }
    }

    private AppUpdate.Release? _newVersion;

    /// <summary>Das Zahnrad bleibt farbig, solange eine neue Version bereitsteht. Die Zeile oben kommt je Version nur einmal.</summary>
    /// <param name="tell">Auch die Zeile oben zeigen.</param>
    public void ShowNewVersion(AppUpdate.Release? release, bool tell)
    {
        // Erst neu starten, dann gegebenenfalls noch eine neuere holen.
        if (Updater.Installed != null) return;
        var text = release == null ? "" : T($"Version {release.Version} ist da.");
        if (release == null) UpdateNote.IsVisible = false;
        else if (tell && release.Version != _newVersion?.Version) (UpdateText.Text, UpdateNote.IsVisible) = (text, true);
        _newVersion = release;
        SettingsButton.Mark(release);
        _collection?.Settings.Mark(release);
    }

    /// <summary>Der Zugangsschlüssel stammt aus der Zeit, als das Projekt privat war, die Grafikdatei aus 0.15.3.</summary>
    private static void RemoveLeftovers()
    {
        foreach (var name in new[] { "github-zugang.dat", "einfache-grafik.txt" })
            if (Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, name) is var file && File.Exists(file)) File.Delete(file);
    }

    private async void ShowUpdate(object? s, RoutedEventArgs e)
    {
        UpdateNote.IsVisible = false;
        await OpenSettingsAsync(true);
    }

    private void HideUpdate(object? s, RoutedEventArgs e)
    {
        _restart?.Stop();
        UpdateNote.IsVisible = false;
    }

    private async void SaveVideos(object? s, RoutedEventArgs e) => await _model.SaveVideosAsync();

    private async void OpenFolder(object? s, RoutedEventArgs e)
    {
        try
        {
            var (last, target) = (_model.LastFolder, _model.Settings.EffectiveTargetFolder);
            // Im Hintergrund, denn auf ein getrenntes Netzlaufwerk wartet Windows lange.
            var folder = await Task.Run(() => Directory.Exists(last) ? last : Directory.CreateDirectory(target).FullName);
            _model.ShowFolder(folder);
        }
        catch (Exception x) { _model.Status = T($"Ordner lässt sich nicht öffnen: {x.Message}"); }
    }

    private void ReopenEdition(object? s, RoutedEventArgs e)
    {
        _model.ReopenEdition();
        EditionBox.Focus();
    }

    private async void SearchCover(object? s, RoutedEventArgs e)
    {
        if (await new CoverWindow(_model, new AlbumInfo { Artist = _model.Artist.Trim(), Title = _model.Title.Trim() }).ShowDialog<Cover?>(this) is { } cover) _model.UseCover(cover);
    }

    private async void CropCover(object? s, RoutedEventArgs e)
    {
        if (_model.CurrentCover is not { } before) return;
        var (cover, problem) = await CropWindow.AskAsync(this, before);
        if (problem != "") _model.Status = problem;
        // Inzwischen kann eine andere CD da sein.
        if (cover != null && _model.CurrentCover == before) _model.UseCover(cover);
    }

    private async void ChooseCover(object? s, RoutedEventArgs e)
    {
        var choice = await this.DateiAsync(new FilePickerOpenOptions
        {
            Title = T("Cover wählen"),
            FileTypeFilter = [CoverFile.Types],
        });
        if (choice.Problem != "") _model.Status = choice.Problem;
        if (choice.Pfad is not { } path) return;
        try
        {
            await using var stream = File.OpenRead(path);
            var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            if (CoverFile.Read(memory.ToArray()) is { } cover) _model.UseCover(cover);
            else _model.Status = T("Bitte ein Bild im Format JPG, PNG, GIF oder WebP wählen.");
        }
        catch (IOException x) { _model.Status = T($"Bild nicht lesbar: {x.Message}"); }
    }
}
