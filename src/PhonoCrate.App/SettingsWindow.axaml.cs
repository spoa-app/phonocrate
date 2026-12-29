using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

public partial class SettingsWindow : Window
{
    private static readonly int[] Sizes = [250, 500, 1200, 0];
    private Settings _settings;

    public SettingsWindow() : this(new Settings()) { }

    public SettingsWindow(Settings settings, bool updates = false)
    {
        _settings = settings;
        DataContext = settings;
        InitializeComponent();
        Zugang.Beschrifte(this);
        TargetBox.PlaceholderText = new Settings().EffectiveTargetFolder;
        DatabaseBox.PlaceholderText = Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath));
        _databaseFolder = settings.DatabaseFolder;
        VersionText.Text = $"PhonoCrate {OnlineData.Version}";
        PathText.Text = T($"Einstellungen: {Program.SettingsPath}\nFehlerprotokoll: {ErrorLog.FilePath}");
        using (var changes = new StreamReader(typeof(SettingsWindow).Assembly.GetManifestResourceStream("CHANGELOG.md")!))
            ChangesText.Text = string.Join('\n', changes.ReadToEnd().ReplaceLineEndings("\n").Split('\n').Skip(2)
                .Select(l => l.StartsWith("## ") ? l[3..] : l.StartsWith("- ") ? "•  " + l[2..].Replace("`", "") : l)).Trim();
        LanguageBox.ItemsSource = Texts.Languages.Select(l => l.Name).Prepend(T("Wie Windows")).ToList();
        Bitrate.ItemsSource = Encoder.Bitrates;
        PlaceholderText.Text = string.Join('\n', NameTemplate.Placeholders.Select(p => $"{{{p.Name}}}  {p.Meaning}"));
        foreach (var box in new[] { FolderPattern, FilePattern, CompilationPattern, Replacement }) box.TextChanged += (_, _) => ShowPreview();
        Spaces.IsCheckedChanged += (_, _) => ShowPreview();
        Rhythm.SelectionChanged += (_, _) => HourRow.IsVisible = Rhythm.SelectedIndex > (int)BackupRhythm.OnConnect;
        ShowChoices();
        (AutostartBox.IsVisible, AutostartButton.IsVisible) = (!StorePackage.Active, StorePackage.Active);
        AutostartBox.IsChecked = Autostart.Enabled;
        Closed += (_, _) => _closed.Cancel();
        _ = ShowFfmpegAsync();
        if (updates) UpdatesTab.IsSelected = true;
        if (StorePackage.Active)
        {
            AppState.Text = T($"Du hast Version {OnlineData.Version}. Neue Versionen kommen über den Microsoft Store.");
            AppCheck.IsVisible = false;
            UpdatesBox.Content = T("Beim Öffnen der Einstellungen nach neuem ffmpeg sehen");
        }
        else if (_settings.CheckForUpdates) _ = CheckAppAsync();
        else AppState.Text = T($"Du hast Version {OnlineData.Version}. {""}").TrimEnd();
    }

    /// <summary>Nach dem Schließen soll das Programm neu starten.</summary>
    public bool Restart { get; private set; }
    private AppUpdate.Release? _release;

    private async Task CheckAppAsync()
    {
        (AppInstall.IsVisible, AppNotes.IsVisible, AppCheck.IsEnabled) = (false, false, false);
        AppState.Text = T($"Du hast Version {OnlineData.Version}. Es wird nach einer neueren gesucht …");
        try
        {
            using var http = OnlineData.CreateClient();
            _release = await new AppUpdate(http).FindNewerAsync(OnlineData.Version, _closed.Token);
            AppState.Text = _release == null ? T($"Du hast Version {OnlineData.Version}. Das ist die neueste.") : T($"Du hast Version {OnlineData.Version}. Version {_release.Version} ist da:");
            if (_release != null)
            {
                (AppNotes.Text, AppNotes.IsVisible) = (string.Join('\n', _release.Notes.ReplaceLineEndings("\n").Split('\n').Select(l => l.StartsWith("- ") ? "•  " + l[2..] : l)), true);
                (AppInstall.Content, AppInstall.IsVisible) = (T($"Auf Version {_release.Version} aktualisieren"), true);
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException e) { AppState.Text = T($"Du hast Version {OnlineData.Version}. {e.Message}"); }
        AppCheck.IsEnabled = true;
    }

    private async void CheckApp(object? s, RoutedEventArgs e) => await CheckAppAsync();

    private async void InstallApp(object? s, RoutedEventArgs e)
    {
        if (_release is not { } release || Environment.ProcessPath is not { } exe) return;
        AppInstall.IsEnabled = AppCheck.IsEnabled = false;
        AppBar.IsVisible = true;
        AppState.Text = T($"Version {release.Version} wird geladen …");
        try
        {
            using var http = OnlineData.CreateClient();
            await new AppUpdate(http).InstallAsync(release, exe, new Progress<double>(f => AppBar.Value = f), _closed.Token);
            AppState.Text = T($"Version {release.Version} ist installiert und läuft nach einem Neustart.");
            (AppInstall.IsVisible, AppRestart.IsVisible, AppCheck.IsVisible) = (false, true, false);
        }
        catch (OperationCanceledException) { }
        catch (IOException x) { AppState.Text = x.Message; }
        AppBar.IsVisible = false;
        AppInstall.IsEnabled = AppCheck.IsEnabled = true;
    }

    private void RestartApp(object? s, RoutedEventArgs e)
    {
        Restart = true;
        Accept(s, e);
        // Passt eine Einstellung nicht, bleibt das Fenster mit dem Hinweis offen.
        if (IsVisible) Restart = false;
    }

    /// <summary>Bei der Fassung aus dem Store verwaltet Windows den Autostart.</summary>
    private async void OpenAutostart(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri("ms-settings:startupapps"));
    private async void OpenManual(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri(AppUpdate.ManualUrl));
    private async void OpenProject(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri(AppUpdate.ProjectUrl));

    /// <summary>Öffnet den Ordner für eigene Sprachdateien. Die Vorlage darin ist immer die der laufenden Version.</summary>
    private async void OpenLanguageFiles(object? s, RoutedEventArgs e)
    {
        var folder = Program.LanguageFolder;
        try
        {
            Directory.CreateDirectory(folder);
            Texts.WriteTemplate(Path.Combine(folder, "Vorlage.json"));
            File.WriteAllText(Path.Combine(folder, "Info.txt"), T("Zum Verbessern einer Übersetzung lege hier eine Datei mit dem Kürzel der Sprache an, zum Beispiel mt.json, und schreib nur die Zeilen hinein, die du ändern möchtest. Alle Texte stehen in Vorlage.json: links der deutsche Text, rechts die Übersetzung. Die linke Seite und Platzhalter in geschweiften Klammern müssen so bleiben.\n\nFür eine neue Sprache übersetze die ganze Vorlage und trag bei „@Name“ ihren Namen ein. Die Änderungen gelten nach einem Neustart von PhonoCrate und bleiben bei Updates erhalten.").ReplaceLineEndings());
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Problem.Text = T($"Ordner lässt sich nicht öffnen: {x.Message}"); return; }
        if (!await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(folder))) Problem.Text = T($"Ordner lässt sich nicht öffnen: {folder}");
    }

    private readonly CancellationTokenSource _closed = new();

    /// <summary>Zeigt, welches ffmpeg benutzt wird und ob es ein neueres gibt.</summary>
    private async Task ShowFfmpegAsync()
    {
        FfmpegState.Text = T("ffmpeg wird gesucht …");
        var setting = _settings.FfmpegPath;
        var (path, version) = await Task.Run(() => FfmpegTool.Find(setting) is { } p ? (p, FfmpegTool.Version(p)) : (null, null));
        var own = path == FfmpegTool.OwnPath;
        FfmpegLoad.Content = T("Herunterladen (39 MB)");
        FfmpegLoad.IsVisible = path == null;
        FfmpegState.Text = path == null ? setting == FfmpegTool.Automatic ? T("Auf diesem PC wurde kein passendes ffmpeg gefunden.") : T($"Das eingestellte ffmpeg startet nicht: {setting}")
            : T($"Version {version}, gefunden in {Path.GetDirectoryName(path)}.") + (own ? "" : T(" Updates bekommt es dort, wo es installiert wurde."));
        if (!own) return;
        if (!_settings.CheckForUpdates) { (FfmpegLoad.Content, FfmpegLoad.IsVisible) = (T("Aktualisieren (39 MB)"), true); return; }
        try
        {
            using var http = OnlineData.CreateClient();
            var update = await FfmpegTool.UpdateAvailableAsync(http, _closed.Token);
            FfmpegState.Text += update ? T(" Es gibt eine neuere Fassung.") : T(" Das ist die neueste Fassung.");
            (FfmpegLoad.Content, FfmpegLoad.IsVisible) = (T("Aktualisieren (39 MB)"), update);
        }
        catch (Exception e) when (e is HttpRequestException or IOException or JsonException or OperationCanceledException) { FfmpegState.Text += T(" Ob es eine neuere gibt, ließ sich nicht abfragen."); }
    }

    private async void LoadFfmpeg(object? s, RoutedEventArgs e)
    {
        FfmpegLoad.IsEnabled = false;
        FfmpegBar.IsVisible = true;
        string? problem = null;
        try
        {
            using var http = OnlineData.CreateClient();
            FfmpegState.Text = T("ffmpeg wird geladen …");
            await FfmpegTool.DownloadAsync(http, new Progress<double>(f => FfmpegBar.Value = f), _closed.Token);
            _settings.FfmpegPath = FfmpegTool.Automatic;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or OperationCanceledException) { problem = x.Message; }
        FfmpegBar.IsVisible = false;
        FfmpegLoad.IsEnabled = true;
        await ShowFfmpegAsync();
        if (problem != null) FfmpegState.Text = problem;
    }

    private async void ChooseFileManager(object? s, RoutedEventArgs e)
    {
        var choice = await this.DateiAsync(new FilePickerOpenOptions { Title = T("Dateimanager") });
        Problem.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        _settings.FileManager = path;
        DataContext = null;
        DataContext = _settings;
    }

    private async void ChooseFfmpeg(object? s, RoutedEventArgs e)
    {
        var choice = await this.DateiAsync(new FilePickerOpenOptions { Title = T("ffmpeg.exe wählen") });
        Problem.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        _settings.FfmpegPath = path;
        await ShowFfmpegAsync();
    }

    private async void SearchFfmpeg(object? s, RoutedEventArgs e)
    {
        _settings.FfmpegPath = FfmpegTool.Automatic;
        await ShowFfmpegAsync();
    }

    private void ShowChoices()
    {
        LanguageBox.SelectedIndex = Texts.Languages.ToList().FindIndex(l => l.Code == _settings.Language) + 1;
        Rhythm.SelectedIndex = (int)_settings.BackupRhythm;
        LastBackupText.Text = _settings.LastBackup is { } last ? T($"Letzte vollständige Sicherung: {last:dd.MM.yyyy, HH:mm} Uhr.") : T("Es ist noch keine vollständige Sicherung bekannt.");
        Mp3.SelectedIndex = (int)_settings.Mp3Mode;
        Bitrate.SelectedItem = _settings.Mp3Bitrate;
        Existing.SelectedIndex = (int)_settings.ExistingFiles;
        Id3.SelectedIndex = _settings.Id3Version - 3;
        Size.SelectedIndex = Array.IndexOf(Sizes, _settings.CoverSize);
        Mode.SelectedIndex = (int)_settings.ReadMode;
        ShowAreas();
        ShowPreview();
    }

    /// <summary>Für jeden Bereich ein Schalter und seine Muster. Leere Felder zeigen die Vorgabe.</summary>
    private void ShowAreas()
    {
        AreaPanel.Children.Clear();
        foreach (var area in Areas.Special)
        {
            if (!_settings.AreaPlaces.TryGetValue(area, out var place)) _settings.AreaPlaces[area] = place = new();
            var name = Areas.NameOf(area);
            var own = new CheckBox { Content = T($"{name}: eigener Ordner"), IsChecked = place.Separate };
            var fields = new StackPanel { Spacing = 8, IsEnabled = place.Separate };
            void Field(string label, string value, string normal, Action<string> set)
            {
                var box = new TextBox { Text = value, PlaceholderText = normal };
                Zugang.Benenne(box, $"{name}: {label}");
                box.TextChanged += (_, _) => { set((box.Text ?? "").Trim()); ShowPreview(); };
                Grid.SetColumn(box, 1);
                fields.Children.Add(new Grid { Classes = { "row" }, ColumnDefinitions = new ColumnDefinitions("260,*"), Children = { new TextBlock { Text = label, Classes = { "label" } }, box } });
            }
            Field(T("Ordner"), place.FolderPattern, Areas.DefaultFolder(area), v => place.FolderPattern = v);
            Field(T("Dateiname"), place.FilePattern, Areas.DefaultFile, v => place.FilePattern = v);
            own.IsCheckedChanged += (_, _) => { place.Separate = fields.IsEnabled = own.IsChecked == true; ShowPreview(); };
            AreaPanel.Children.Add(own);
            AreaPanel.Children.Add(fields);
        }
    }

    /// <summary>Dieser Ordner für die Datenbank ist schon in Ordnung oder trotz Warnung gewollt.</summary>
    private string _databaseFolder;

    private void Reset(object? s, RoutedEventArgs e)
    {
        DataContext = _settings = new Settings();
        ShowChoices();
        Problem.Text = T("Standardwerte eingetragen, noch nicht übernommen.");
    }

    private void Accept(object? s, RoutedEventArgs e)
    {
        var unknown = new[] { _settings.FolderPattern, _settings.FilePattern, _settings.CompilationFilePattern }
            .Concat(_settings.AreaPlaces.Values.Where(p => p.Separate).SelectMany(p => new[] { p.FolderPattern, p.FilePattern }))
            .SelectMany(p => NameTemplate.UnknownPlaceholders(p ?? "")).ToArray();
        if (unknown.Length > 0) { Problem.Text = T($"Unbekannter Platzhalter: {{{unknown[0]}}}"); return; }
        if (!_settings.WriteFlac && !_settings.WriteMp3) { Problem.Text = T("Wähle mindestens FLAC oder MP3."); return; }
        if (_settings.CheckFolders() is { Length: > 0 } problem) { Problem.Text = problem; return; }
        _settings.DatabaseFolder = (_settings.DatabaseFolder ?? "").Trim().Trim('"');
        if (_settings.CheckDatabaseFolder() is { Length: > 0 } invalid) { Problem.Text = invalid; return; }
        if (_settings.DatabaseFolder != _databaseFolder && Folders.IsNetwork(_settings.EffectiveDatabaseFolder("")))
        {
            _databaseFolder = _settings.DatabaseFolder;
            Problem.Text = T("Das ist ein Netzlaufwerk. Bricht die Verbindung ab, kann die Datenbank Schaden nehmen oder das Programm stocken. Wenn du das trotzdem möchtest, klick noch einmal auf „Übernehmen“.");
            return;
        }
        _settings.BackupRhythm = (BackupRhythm)Rhythm.SelectedIndex;
        _settings.Language = LanguageBox.SelectedIndex > 0 ? Texts.Languages[LanguageBox.SelectedIndex - 1].Code : "";
        try { if (!StorePackage.Active && AutostartBox.IsChecked == true != Autostart.Enabled) Autostart.Set(AutostartBox.IsChecked == true); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Problem.Text = T($"Autostart nicht geändert: {x.Message}"); return; }
        _settings.Mp3Mode = (Mp3Mode)Mp3.SelectedIndex;
        _settings.Mp3Bitrate = (int)Bitrate.SelectedItem!;
        _settings.ExistingFiles = (ExistingFiles)Existing.SelectedIndex;
        _settings.Id3Version = Id3.SelectedIndex + 3;
        _settings.CoverSize = Sizes[Size.SelectedIndex];
        _settings.ReadMode = (ReadMode)Mode.SelectedIndex;
        Close(_settings);
    }

    private void Cancel(object? s, RoutedEventArgs e) => Close(null);

    private void ShowPreview()
    {
        var s = new Settings
        {
            FolderPattern = FolderPattern.Text ?? "", FilePattern = FilePattern.Text ?? "", CompilationFilePattern = CompilationPattern.Text ?? "",
            InvalidCharReplacement = Replacement.Text ?? "", ReplaceSpaces = Spaces.IsChecked == true,
            AreaPlaces = _settings.AreaPlaces,
        };
        var normal = new AlbumInfo
        {
            Artist = T("Beispielband"), Title = T("Erstes Album"), Year = "1998", Genre = "Rock",
            Tracks = [new() { Number = 1, Title = T("Wohin?"), Artist = T("Beispielband") }],
        };
        var sampler = new AlbumInfo
        {
            Artist = T("Verschiedene Interpreten"), Title = T("Sommerhits"), Year = "2001", Genre = "Pop", DiscNumber = 2, DiscCount = 2,
            Tracks = [new() { Number = 7, Title = T("Sonne"), Artist = T("Gastband") }],
        };
        PreviewText.Text = $"{NameTemplate.BuildPath(s, normal, normal.Tracks[0], "FLAC")}.flac\n{NameTemplate.BuildPath(s, sampler, sampler.Tracks[0], "MP3")}.mp3";
        AreaPreview.Text = string.Join('\n', new (Area Area, string Artist, string? Composer, string Title, string Track, string Extension)[]
        {
            (Area.Classical, "Berliner Philharmoniker", "Ludwig van Beethoven", "Symphony No. 5", "Allegro con brio", "flac"),
            (Area.Soundtrack, T("Beispielband"), null, T("Erstes Album"), T("Sonne"), "flac"), (Area.Audiobook, "Jules Verne", null, "Michel Strogoff", T($"Titel {1:00}"), "mp3"),
        }.Select(x => new AlbumInfo { Artist = x.Artist, Composer = x.Composer, Title = x.Title, Year = "1998", OwnArea = x.Area, Tracks = [new() { Number = 1, Title = x.Track, Artist = x.Artist }] })
            .Select(a => $"{NameTemplate.BuildPath(s, a, a.Tracks[0], "FLAC")}.{(a.IsAudiobook ? "mp3" : "flac")}"));
    }

    private async void ChooseFolder(object? s, RoutedEventArgs e) => await ChooseAsync(T("Ordner für gerippte CDs wählen"), p => _settings.TargetFolder = p);
    private async void ChooseCollection(object? s, RoutedEventArgs e) => await ChooseAsync(T("Ordner der Sammlung wählen"), p => _settings.CollectionFolder = p);

    private async void ChooseDatabase(object? s, RoutedEventArgs e) => await ChooseAsync(T("Ordner für die Datenbank wählen"), p => _settings.DatabaseFolder = p);

    private async void ChooseBackup(object? s, RoutedEventArgs e) => await ChooseAsync(T("Ordner für die Sicherung wählen"), p => _settings.BackupFolder = p, Backup.SuggestTarget);

    private async Task ChooseAsync(string title, Action<string> set, Func<string, string>? adjust = null)
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = title });
        Problem.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        try { set(adjust == null ? path : await Task.Run(() => adjust(path))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Problem.Text = e.Message; return; }
        DataContext = null;
        DataContext = _settings;
    }
}
