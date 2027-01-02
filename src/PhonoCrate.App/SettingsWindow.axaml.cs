using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Platform.Storage;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

public partial class SettingsWindow : Window
{
    private static readonly int[] Sizes = [250, 500, 1200, 0];
    private Settings _settings;
    private readonly Func<Area, bool> _usesArea;

    public SettingsWindow() : this(new Settings()) { }

    /// <param name="usesArea">Sagt, ob Alben zu einem Bereich gehören.</param>
    /// <param name="known">Die neue Version, falls das Programm schon eine gefunden hat.</param>
    public SettingsWindow(Settings settings, bool updates = false, Func<Area, bool>? usesArea = null, AppUpdate.Release? known = null)
    {
        _usesArea = usesArea ?? (_ => false);
        _settings = settings;
        DataContext = settings;
        InitializeComponent();
        AddParts();
        Zugang.Beschrifte(this);
        Help.AddButtons(this);
        Look.Size(this, Width, Height);
        TargetBox.PlaceholderText = new Settings().EffectiveTargetFolder;
        DatabaseBox.PlaceholderText = Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath));
        _databaseFolder = settings.DatabaseFolder;
        VersionText.Text = $"PhonoCrate {OnlineData.Version}";
        PathText.Text = T($"Einstellungen: {Program.SettingsPath}\nFehlerprotokoll: {ErrorLog.FilePath}");
        using (var changes = new StreamReader(typeof(SettingsWindow).Assembly.GetManifestResourceStream("CHANGELOG.md")!))
            Notes.Show(ChangesText, string.Join('\n', changes.ReadToEnd().ReplaceLineEndings("\n").Split('\n').Skip(2)));
        LanguageBox.ItemsSource = Texts.Languages.Select(l => l.Name).Prepend(T("Wie Windows")).ToList();
        Bitrate.ItemsSource = Encoder.Bitrates;
        PlaceholderText.Text = string.Join('\n', NameTemplate.Placeholders.Select(p => $"{{{p.Name}}}  {p.Meaning}"));
        foreach (var box in new[] { FolderPattern, FilePattern, CompilationPattern, Replacement }) box.TextChanged += (_, _) => ShowPreview();
        Spaces.IsCheckedChanged += (_, _) => ShowPreview();
        Discs.SelectionChanged += (_, _) => ShowPreview();
        Rhythm.SelectionChanged += (_, _) => HourRow.IsVisible = Rhythm.SelectedIndex > (int)BackupRhythm.OnConnect;
        AreaBox.SelectionChanged += (_, _) => ShowArea();
        ShowChoices();
        (AutostartBox.IsVisible, AutostartButton.IsVisible) = (!StorePackage.Active, StorePackage.Active);
        ExplorerBox.IsVisible = !StorePackage.Active;
        AutostartBox.IsChecked = Autostart.Enabled;
        Closed += (_, _) => _closed.Cancel();
        _ = ShowFfmpegAsync();
        if (known != null) Mark(known);
        if (updates) UpdatesTab.IsSelected = true;
        void Update() => ShowUpdater();
        Updater.Changed += Update;
        Closed += (_, _) => Updater.Changed -= Update;
        if (StorePackage.Active)
        {
            AppState.Text = T($"Du hast Version {OnlineData.Version}. Neue Versionen kommen über den Microsoft Store.");
            AppCheck.IsVisible = false;
            UpdatesBox.Content = T("Beim Öffnen der Einstellungen nach neuem ffmpeg sehen");
        }
        else if (ShowUpdater()) { }
        else if (_settings.CheckForUpdates) _ = CheckAppAsync();
        else AppState.Text = T($"Du hast Version {OnlineData.Version}. {""}").TrimEnd();
    }

    /// <summary>Öffnet den Laufwerkstest über diesem Fenster.</summary>
    public Func<Window, Task>? OpenDriveTest { get; init; }
    private async void TestDrives(object? s, RoutedEventArgs e) { if (OpenDriveTest is { } open) await open(this); }

    private readonly List<(string Id, CheckBox Box)> _parts = [];

    /// <summary>Ein Häkchen je Teil der Fenster, in Spalten.</summary>
    private void AddParts()
    {
        foreach (var (title, parts) in ViewParts.Groups)
        {
            var boxes = new WrapPanel { ItemWidth = 270 };
            foreach (var (id, name) in parts)
            {
                var box = new CheckBox { Content = new TextBlock { Text = name, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, IsChecked = _settings.Shows(id), Margin = new(0, 0, 12, 0) };
                Zugang.Benenne(box, $"{title}: {name}");
                box.IsCheckedChanged += (_, _) => { _settings.Hidden.Remove(id); if (box.IsChecked != true) _settings.Hidden.Add(id); };
                _parts.Add((id, box));
                boxes.Children.Add(box);
            }
            ViewList.Children.Add(new TextBlock { Text = title, Classes = { "section" } });
            ViewList.Children.Add(boxes);
        }
    }

    private void ShowAllParts(object? s, RoutedEventArgs e) => SetParts(true);
    private void ShowFewParts(object? s, RoutedEventArgs e) => SetParts(false);
    private void SetParts(bool on) { foreach (var (_, box) in _parts) box.IsChecked = on; DjBox.IsChecked = on; }

    /// <summary>Nach dem Schließen soll das Programm neu starten.</summary>
    public bool Restart { get; private set; }
    /// <summary>Danach sollen die Einstellungen für DVDs erscheinen.</summary>
    public bool ShowsDvd { get; private set; }
    private AppUpdate.Release? _release;
    /// <summary>Die neue Version, die beim letzten Nachsehen bereitstand.</summary>
    public AppUpdate.Release? Release => _release;

    /// <summary>Hinterlegt den Reiter „Updates“ farbig, solange eine neue Version bereitsteht. Der Name sagt es auch ohne Farbe.</summary>
    private void Mark(AppUpdate.Release? release)
    {
        _release = release;
        var text = release == null ? T("Updates") : Updater.Installed != null ? Updater.InstalledText : T($"Version {release.Version} ist da.");
        UpdatesMark.Classes.Set("new", release != null);
        Zugang.Benenne(UpdatesTab, release == null ? text : $"{T("Updates")}. {text}");
        ToolTip.SetTip(UpdatesTab, release == null ? null : text);
    }

    private async Task CheckAppAsync()
    {
        (AppInstall.IsVisible, AppNotes.IsVisible, AppCheck.IsEnabled) = (false, false, false);
        AppState.Text = T($"Du hast Version {OnlineData.Version}. Es wird nach einer neueren gesucht …");
        try
        {
            using var http = OnlineData.CreateClient();
            Mark(await new AppUpdate(http).FindNewerAsync(OnlineData.Version, _closed.Token));
            AppState.Text = _release == null ? T($"Du hast Version {OnlineData.Version}. Das ist die neueste.") : T($"Du hast Version {OnlineData.Version}. Version {_release.Version} ist da:");
            if (_release != null)
            {
                Notes.Show(AppNotes, _release.Notes);
                AppNotes.IsVisible = true;
                (AppInstall.Content, AppInstall.IsVisible) = (T($"Auf Version {_release.Version} aktualisieren"), true);
            }
        }
        catch (OperationCanceledException) { }
        catch (IOException e) { AppState.Text = T($"Du hast Version {OnlineData.Version}. {e.Message}"); }
        AppCheck.IsEnabled = true;
        ShowUpdater();
    }

    private async void CheckApp(object? s, RoutedEventArgs e) => await CheckAppAsync();

    private async void InstallApp(object? s, RoutedEventArgs e)
    {
        if (_release is { } release && Environment.ProcessPath is { } exe) await Updater.InstallAsync(release, exe);
    }

    /// <summary>Lädt eine neue Version oder ist sie schon installiert, steht das hier, auch wenn das Fenster zwischendurch zu war.</summary>
    /// <returns>True, wenn es dazu etwas zu sagen gibt.</returns>
    private bool ShowUpdater()
    {
        var (loading, installed) = (Updater.Loading, Updater.Installed);
        (AppBar.IsVisible, AppBar.Value, AppRestart.IsVisible) = (loading != null, Updater.Fraction, installed != null);
        AppInstall.IsEnabled = loading == null;
        AppCheck.IsEnabled = loading == null;
        AppCheck.IsVisible = installed == null;
        if (installed != null) { Mark(installed); AppInstall.IsVisible = false; }
        var text = installed != null ? Updater.InstalledText : loading != null ? T($"Version {loading.Version} wird geladen …") : Updater.Problem;
        if (text == "") return false;
        if (AppState.Text != text) AppState.Text = text;
        return loading != null || installed != null;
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
    private async void OpenDiscogs(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri(OnlineData.DiscogsTokenPage));
    private async void OpenSoundKey(object? s, RoutedEventArgs e) => await Launcher.LaunchUriAsync(new Uri(OnlineData.SoundKeyPage));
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
        Spelling.SelectedIndex = (int)_settings.SpellingRhythm;
        LastBackupText.Text = _settings.LastBackup is { } last ? T($"Letzte vollständige Sicherung: {last:dd.MM.yyyy, HH:mm} Uhr.") : T("Es ist noch keine vollständige Sicherung bekannt.");
        Mp3.SelectedIndex = (int)_settings.Mp3Mode;
        Bitrate.SelectedItem = _settings.Mp3Bitrate;
        Existing.SelectedIndex = (int)_settings.ExistingFiles;
        Id3.SelectedIndex = _settings.Id3Version - 3;
        Size.SelectedIndex = Array.IndexOf(Sizes, _settings.CoverSize);
        Mode.SelectedIndex = (int)_settings.ReadMode;
        VideoBox.SelectedIndex = (int)_settings.Videos;
        Discs.SelectedIndex = _settings.DiscFolders ? 1 : 0;
        (MeterPlace.SelectedIndex, EqualizerPlace.SelectedIndex) = ((int)_settings.MeterPlace, (int)_settings.EqualizerPlace);
        ShowAreas();
        ShowPreview();
    }

    /// <summary>Zeile in der Liste der Bereiche. Der Name ändert sich beim Tippen.</summary>
    private sealed class AreaLine(AreaSettings area) : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public AreaSettings Area => area;
        public string Text => area.Hidden ? T($"{area.DisplayName} (abgeschaltet)") : area.DisplayName;
        public void Changed() => PropertyChanged?.Invoke(this, new(nameof(Text)));
        public override string ToString() => Text;
    }

    private System.Collections.ObjectModel.ObservableCollection<AreaLine> _areas = [];
    private readonly HashSet<AreaSettings> _new = new(ReferenceEqualityComparer.Instance);

    private void ShowAreas()
    {
        _settings.AreaList = AreaSet.Complete(_settings.AreaList);
        _areas = [.. _settings.AreaList.Select(a => new AreaLine(a))];
        AreaBox.ItemTemplate ??= new Avalonia.Controls.Templates.FuncDataTemplate<AreaLine>((_, _) => { var text = new TextBlock(); text.Bind(TextBlock.TextProperty, new Avalonia.Data.Binding(nameof(AreaLine.Text))); return text; });
        AreaBox.ItemsSource = _areas;
        AreaBox.SelectedIndex = 0;
        ShowArea();
    }

    /// <summary>Die Angaben zum gewählten Bereich. Leere Felder zeigen die Vorgabe.</summary>
    private void ShowArea()
    {
        AreaPanel.Children.Clear();
        var at = AreaBox.SelectedIndex;
        (AreaUp.IsEnabled, AreaDown.IsEnabled) = (at > 0, at >= 0 && at < _areas.Count - 1);
        AreaRemove.IsEnabled = false;
        if (at < 0) return;
        var line = _areas[at];
        var area = line.Area;
        AreaRemove.IsEnabled = !area.IsBuiltIn;
        TextBox Field(Panel panel, string label, string value, string normal, Action<string> set)
        {
            var box = new TextBox { Text = value, PlaceholderText = normal };
            Zugang.Benenne(box, label);
            box.TextChanged += (_, _) => { set((box.Text ?? "").Trim()); ShowPreview(); };
            Grid.SetColumn(box, 1);
            panel.Children.Add(new Grid { Classes = { "row" }, ColumnDefinitions = new ColumnDefinitions("260,*"), Children = { new TextBlock { Text = label, Classes = { "label" } }, box } });
            return box;
        }
        var fields = new StackPanel { Spacing = 8, IsEnabled = !area.Hidden };
        var use = new CheckBox { Content = T("Bereich verwenden"), IsChecked = !area.Hidden };
        use.IsCheckedChanged += (_, _) => { area.Hidden = use.IsChecked != true; fields.IsEnabled = !area.Hidden; line.Changed(); ShowPreview(); };
        var places = new StackPanel { Spacing = 8, IsEnabled = area.Separate };
        TextBox? folder = null, genreBox = null;
        Field(fields, T("Name des Bereichs"), area.Name, area.IsBuiltIn ? Areas.BuiltInName(area.Area) : area.Id, v =>
        {
            area.Name = v;
            line.Changed();
            if (folder != null) folder.PlaceholderText = area.DefaultFolder;
            if (genreBox != null) genreBox.PlaceholderText = area.DefaultGenre;
        });
        Field(fields, T("Stichwörter"), area.Keywords, "", v => area.Keywords = v);
        fields.Children.Add(new SelectableTextBlock { Classes = { "hint" }, Text = T("Durch Komma getrennt. Kommt eines im Genre oder als Wort im Albumtitel vor, gehört das Album hierher. Was du von Hand festlegst, bleibt.") });
        var fill = new CheckBox { Content = T("Genre eintragen, wenn du den Bereich auswählst"), IsChecked = area.FillGenre };
        var genre = new StackPanel { IsEnabled = area.FillGenre };
        fill.IsCheckedChanged += (_, _) => area.FillGenre = genre.IsEnabled = fill.IsChecked == true;
        fields.Children.Add(fill);
        genreBox = Field(genre, T("Genre"), area.Genre, area.DefaultGenre, v => area.Genre = v);
        fields.Children.Add(genre);
        fields.Children.Add(new SelectableTextBlock { Classes = { "hint" }, Text = T("Es kommt an die erste Stelle, vorhandene Genres bleiben dahinter. Nichtssagendes wie „misc“ entfällt. Mehrere trennt ein Strichpunkt.") });
        var own = new CheckBox { Content = T("Eigener Ordner"), IsChecked = area.Separate };
        own.IsCheckedChanged += (_, _) => { area.Separate = places.IsEnabled = own.IsChecked == true; ShowPreview(); };
        folder = Field(places, T("Ordner"), area.FolderPattern, area.DefaultFolder, v => area.FolderPattern = v);
        Field(places, T("Dateiname"), area.FilePattern, Areas.DefaultFile, v => area.FilePattern = v);
        fields.Children.Add(own);
        fields.Children.Add(places);
        AreaPanel.Children.Add(use);
        AreaPanel.Children.Add(fields);
        ShowPreview();
    }

    private void AddArea(object? s, RoutedEventArgs e)
    {
        var taken = _areas.SelectMany(a => new[] { a.Area.Id, a.Area.DisplayName }).Append(Area.Music.Id).Append(T("Musik")).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        var name = PlaylistWindow.FreeName(taken, T("Neuer Bereich"));
        var area = new AreaSettings { Id = name, Name = name };
        _new.Add(area);
        _areas.Add(new(area));
        AreaBox.SelectedIndex = _areas.Count - 1;
        // Der Name ist nur ein Platzhalter und gleich zum Überschreiben markiert.
        if (AreaPanel.GetLogicalDescendants().OfType<TextBox>().FirstOrDefault() is { } box) { box.Focus(); box.SelectAll(); }
    }

    private async void RemoveArea(object? s, RoutedEventArgs e)
    {
        var at = AreaBox.SelectedIndex;
        if (at < 0 || _areas[at].Area is not { IsBuiltIn: false } area) return;
        if (!_new.Contains(area) && _usesArea(area.Area))
        {
            var others = _areas.Select(a => a.Area).Where(a => !ReferenceEquals(a, area) && !a.Hidden).ToList();
            var target = new ComboBox { ItemsSource = others.Select(a => a.DisplayName).Prepend(T("Musik")).ToList(), SelectedIndex = 0, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
            Zugang.Benenne(target, T("Bereich"));
            if (!await new AskWindow(T("Entfernen"), T($"Wohin mit den Alben aus „{area.DisplayName}“? Die Dateien bleiben, wo sie sind."), T("Entfernen"), T("Abbrechen"), target).ShowDialog<bool>(this)) return;
            var chosen = target.SelectedIndex > 0 ? others[target.SelectedIndex - 1] : null;
            _settings.MovedAreas[area.Id] = chosen?.Id ?? Area.Music.Id;
            // Auch was nur über Stichwörter hierher kam, soll im neuen Bereich landen.
            if (chosen != null && area.Keywords != "") chosen.Keywords = string.Join(", ", new[] { chosen.Keywords, area.Keywords }.Where(k => k != ""));
        }
        _areas.RemoveAt(at);
        AreaBox.SelectedIndex = Math.Min(at, _areas.Count - 1);
        ShowArea();
    }

    private void RaiseArea(object? s, RoutedEventArgs e) => MoveArea(-1);
    private void LowerArea(object? s, RoutedEventArgs e) => MoveArea(1);
    private void MoveArea(int by)
    {
        var at = AreaBox.SelectedIndex;
        if (at < 0 || at + by < 0 || at + by >= _areas.Count) return;
        _areas.Move(at, at + by);
        AreaBox.SelectedIndex = at + by;
        ShowArea();
    }

    /// <summary>Dieser Ordner für die Datenbank ist schon in Ordnung oder trotz Warnung gewollt.</summary>
    private string _databaseFolder;

    private void Reset(object? s, RoutedEventArgs e)
    {
        DataContext = _settings = new Settings();
        foreach (var (id, box) in _parts) box.IsChecked = _settings.Shows(id);
        ShowChoices();
        Problem.Text = T("Standardwerte eingetragen, noch nicht übernommen.");
    }

    private void Accept(object? s, RoutedEventArgs e)
    {
        _settings.AreaList = [.. _areas.Select(a => a.Area)];
        if (_settings.AreaList.Select(a => a.DisplayName).Append(T("Musik")).GroupBy(n => n, StringComparer.CurrentCultureIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } same) { Problem.Text = T($"Zwei Bereiche heißen „{same.Key}“. Gib einem davon einen anderen Namen."); return; }
        // Neue Bereiche bekommen ihren ersten Namen als Kennung, dann finden Alben auch auf einem anderen PC in einen gleichnamigen Bereich.
        foreach (var area in _settings.AreaList.Where(a => _new.Contains(a)))
            if (_settings.AreaList.All(a => ReferenceEquals(a, area) || !a.Id.Equals(area.DisplayName, StringComparison.OrdinalIgnoreCase)) && !area.DisplayName.Equals(Area.Music.Id, StringComparison.OrdinalIgnoreCase) && Area.Parse(area.DisplayName) is { } id)
            {
                foreach (var old in _settings.MovedAreas.Where(m => m.Value == area.Id).Select(m => m.Key).ToList()) _settings.MovedAreas[old] = id.Id;
                area.Id = id.Id;
            }
        var unknown = new[] { _settings.FolderPattern, _settings.FilePattern, _settings.CompilationFilePattern }
            .Concat(_settings.AreaList.Where(p => p is { Separate: true, Hidden: false }).SelectMany(p => new[] { p.FolderPattern, p.FilePattern }))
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
        _settings.SpellingRhythm = (SpellingRhythm)Spelling.SelectedIndex;
        _settings.Language = LanguageBox.SelectedIndex > 0 ? Texts.Languages[LanguageBox.SelectedIndex - 1].Code : "";
        try { if (!StorePackage.Active && AutostartBox.IsChecked == true != Autostart.Enabled) Autostart.Set(AutostartBox.IsChecked == true); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Problem.Text = T($"Autostart nicht geändert: {x.Message}"); return; }
        _settings.Mp3Mode = (Mp3Mode)Mp3.SelectedIndex;
        _settings.Mp3Bitrate = (int)Bitrate.SelectedItem!;
        _settings.ExistingFiles = (ExistingFiles)Existing.SelectedIndex;
        _settings.Id3Version = Id3.SelectedIndex + 3;
        _settings.CoverSize = Sizes[Size.SelectedIndex];
        _settings.ReadMode = (ReadMode)Mode.SelectedIndex;
        _settings.Videos = (VideoMode)VideoBox.SelectedIndex;
        _settings.DiscFolders = Discs.SelectedIndex == 1;
        (_settings.MeterPlace, _settings.EqualizerPlace) = ((SoundPlace)MeterPlace.SelectedIndex, (SoundPlace)EqualizerPlace.SelectedIndex);
        Close(_settings);
    }

    private void Cancel(object? s, RoutedEventArgs e) => Close(null);

    private void OpenDvd(object? s, RoutedEventArgs e)
    {
        ShowsDvd = true;
        Accept(s, e);
        // Steht noch etwas Ungültiges in den Feldern, bleibt dieses Fenster offen.
        if (IsVisible) ShowsDvd = false;
    }

    private void ShowPreview()
    {
        var s = new Settings
        {
            FolderPattern = FolderPattern.Text ?? "", FilePattern = FilePattern.Text ?? "", CompilationFilePattern = CompilationPattern.Text ?? "",
            InvalidCharReplacement = Replacement.Text ?? "", ReplaceSpaces = Spaces.IsChecked == true, DiscFolders = Discs.SelectedIndex == 1,
            AreaList = [.. _areas.Select(a => a.Area)],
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
        if (AreaBox.SelectedIndex < 0) return;
        // Ein Beispiel für den gewählten Bereich.
        var chosen = _areas[AreaBox.SelectedIndex].Area.Area;
        var (artist, composer, title, track) = chosen.Id switch
        {
            "Classical" => ("Berliner Philharmoniker", "Ludwig van Beethoven", "Symphony No. 5", "Allegro con brio"),
            "Audiobook" => ("Jules Verne", null, "Michel Strogoff", T($"Titel {1:00}")),
            _ => (T("Beispielband"), (string?)null, T("Erstes Album"), T("Sonne")),
        };
        var example = new AlbumInfo { Artist = artist, Composer = composer, Title = title, Year = "1998", OwnArea = chosen, Tracks = [new() { Number = 1, Title = track, Artist = artist }] };
        AreaPreview.Text = $"{NameTemplate.BuildPath(s, example, example.Tracks[0], "FLAC")}.{(chosen == Area.Audiobook ? "mp3" : "flac")}";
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
