using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using PhonoCrate.Core;

namespace PhonoCrate.App;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Changed(name);
        return true;
    }
}

public sealed class TrackRow(int number, string length) : Observable
{
    private bool _selected = true;
    private string _title = "", _artist = "", _state = "";
    private double _fraction;
    public int Number => number;
    public string Length => length;
    // Für Bildschirmleseprogramme, denn die Überschriften der Spalten gehören nicht zum Feld.
    public string SelectName => T($"Titel {number} speichern");
    public string TitleName => T($"Titel {number}");
    public string ArtistName => T($"Künstler von Titel {number}");
    public string ProgressName => T($"Fortschritt von Titel {number}");
    public string? RecordingId { get; set; }
    public int? OwnNumber { get; set; }
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
    public string Title { get => _title; set => Set(ref _title, value); }
    public string Artist { get => _artist; set { Set(ref _artist, value); Follows = Spellings.Follows(value, AlbumArtist()); } }
    /// <summary>Ändert sich der Künstler oben, geht dieser Titel mit.</summary>
    public bool Follows { get; private set; } = true;
    public required Func<string> AlbumArtist { get; init; }
    public void Follow(string artist) { if (Follows) Set(ref _artist, artist, nameof(Artist)); }
    public string State { get => _state; set => Set(ref _state, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
}

public sealed partial class MainModel : Observable
{
    private readonly HttpClient _http = OnlineData.CreateClient(Program.DemoMode ? new Demo.Handler() : null);
    private readonly SimulatedDrive _demoDrive = new(Program.DemoUnknown ? Demo.UnknownToc : Demo.Toc);
    private readonly DiscWatcher _watcher;
    private readonly OnlineData _online;
    private readonly DispatcherTimer _timer;
    private IDiscDrive? _drive;
    private Toc? _toc;
    /// <summary>Die Anzeige gehört noch zur zuletzt gelesenen CD, die nicht mehr im Laufwerk liegt.</summary>
    private Toc? _last;
    private bool _ripped;
    private bool _checking;
    private CancellationTokenSource? _loading, _ripping;
    private Cover? _cover;
    private Task _coverTask = Task.CompletedTask;
    /// <summary>Gesetzt, wenn statt einer CD ein gespeichertes Album zum Taggen geöffnet ist.</summary>
    private string? _recordPath;
    /// <summary>Die Angaben der CD, die zuletzt gelesen wurde. Bei getrennten Ordnern je Format sind es mehrere, die mit FLAC zuerst.</summary>
    private List<string> _records = [];
    /// <summary>Was zu dieser CD gespeichert ist. Weicht das Eingegebene ab, geht es beim Einlegen der nächsten nicht verloren.</summary>
    private string _stored = "";
    private bool _waiting;
    private bool _searching;
    private Task<ChecksumDatabase?> _checksums = Task.FromResult<ChecksumDatabase?>(null);
    private string _checksumProblem = "";
    private bool _checksumsUnreachable;
    private int _numbering;
    /// <summary>Beim Nachholen einzelner Titel gilt die Nummerierung, mit der das Album gespeichert wurde.</summary>
    private Numbering? _storedNumbering;
    private int _batchCount;
    public ReworkList Rework { get; }

    /// <summary>Jede CD wird ohne Rückfrage gelesen und ausgeworfen.</summary>
    public bool BatchMode
    {
        get => Settings.BatchMode;
        set
        {
            if (Settings.BatchMode == value) return;
            Settings.BatchMode = value;
            _batchCount = 0;
            Changed();
            if (_toc == null) Status = IdleText();
            try { Settings.Save(Program.SettingsPath); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status = T($"Einstellung nicht gespeichert: {e.Message}"); }
            if (value) _ = OpenTrayAsync();
        }
    }

    /// <summary>Alle gespeicherten CDs, null solange noch gesucht wird.</summary>
    public Collection? Collection { get; private set; }
    /// <summary>Gerippte CDs, wenn sie in einem anderen Ordner liegen als die Sammlung, sonst null.</summary>
    public Collection? Ripped { get; private set; }
    /// <summary>Gerippte CDs, die noch nicht in der Sammlung sind.</summary>
    public int Waiting => Collection != null && Ripped != null ? Collection.MissingFrom(Ripped).Count : 0;
    public event Action? CollectionChanged;
    private (Collection? Of, List<string> Genres) _genres = (null, []);
    /// <summary>Alle Genres der Sammlung als Vorschläge, die häufigsten zuerst.</summary>
    public IReadOnlyList<string> KnownGenres
    {
        get
        {
            if (_genres.Of != Collection) _genres = (Collection, GenreTags.Of(Collection));
            return _genres.Genres;
        }
    }
    private Task _scan = Task.CompletedTask;
    /// <summary>Öffnet sich erst beim Durchsuchen im Hintergrund, damit sie den Start nie aufhält.</summary>
    private Lazy<CollectionDatabase> _database;
    private string _databaseProblem = "";
    private static string SettingsFolder => Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!;
    /// <summary>Hier soll die Datenbank der Sammlung liegen.</summary>
    public string DatabaseFolder => Settings.EffectiveDatabaseFolder(SettingsFolder);

    private CollectionDatabase OpenDatabase(string wanted, string current)
    {
        Startup.Step("Datenbank öffnen");
        var opened = DatabasePlace.OpenInTime(SettingsFolder, wanted, current, TimeSpan.FromSeconds(45));
        Startup.Step(opened.Problem == "" ? "Datenbank offen" : $"Datenbank: {opened.Problem}");
        _databaseProblem = opened.Problem;
        if (opened.Leftover is { } leftover)
            Dispatcher.UIThread.Post(() =>
            {
                if (Change(s => s.DatabaseCurrent = Folders.Same(opened.Folder, SettingsFolder) ? "" : opened.Folder) is { Length: > 0 } problem) { ErrorLog.Write(problem); return; }
                try { Patience.Run(leftover, () => File.Delete(leftover)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
            });
        return opened.Database;
    }

    /// <summary>Übernimmt die Sprache aus dem Setup. Ist es die von Windows, bleibt es bei „Wie Windows“.</summary>
    private void TakeChosenLanguage()
    {
        if (Program.DemoMode || Program.SettingsPath != Settings.DefaultPath || _settingsProblem != null || Installation.ChosenLanguage is not { } chosen) return;
        Settings.Language = Texts.Find("") == chosen ? "" : chosen;
        try
        {
            Settings.Save(Program.SettingsPath);
            Installation.ForgetChosenLanguage();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
    }

    /// <summary>Übernimmt den Ordner für die Datenbank, der im Setup gewählt wurde.</summary>
    private void TakeChosenDatabaseFolder()
    {
        if (Program.DemoMode || StorePackage.Active || Program.SettingsPath != Settings.DefaultPath || _settingsProblem != null || Installation.ChosenDatabaseFolder is not { } chosen) return;
        if (Change(s => s.DatabaseFolder = Folders.Same(chosen, SettingsFolder) ? "" : chosen) == "") Installation.ForgetChosenDatabaseFolder();
    }

    /// <summary>Durchsucht die Sammlung und den Ordner der gerippten CDs im Hintergrund.</summary>
    public void ScanCollection()
    {
        // Antwortet ein Laufwerk nicht, sollen sich dort keine weiteren Zugriffe anstauen.
        var folders = (Settings.EffectiveCollectionFolder, Settings.EffectiveTargetFolder);
        if (!_scan.IsCompleted && folders == _scanning) return;
        _scanning = folders;
        _scan = Scan();
    }

    private (string, string) _scanning;

    private async Task Scan()
    {
        var (root, rips, separate) = (Settings.EffectiveCollectionFolder, Settings.EffectiveTargetFolder, Settings.HasOwnCollection);
        (Collection, Collection?) Search(CollectionDatabase database) =>
            (PhonoCrate.Core.Collection.Scan(root, database), separate ? PhonoCrate.Core.Collection.Scan(rips, database) : null);
        var search = Task.Run(() =>
        {
            // Nur beim ersten Durchsuchen kann noch ein Album halb umbenannt sein, danach räumt der laufende Vorgang selbst auf.
            if (!Renaming) try { _journal.Restore(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { ErrorLog.Write(e); }
            var database = _database;
            try { return Search(database.Value); }
            // Zum Beispiel ein Laufwerk, das mittendrin verschwindet: ohne die Datei weiterarbeiten.
            catch (Microsoft.Data.Sqlite.SqliteException e)
            {
                ErrorLog.Write(e);
                _databaseProblem = T($"Die Datenbank der Sammlung ist ausgefallen: {e.Message} Bis zum nächsten Start arbeitet PhonoCrate ohne sie.");
                var spare = new CollectionDatabase();
                _database = new(() => spare);
                return Search(spare);
            }
        });
        if (await Task.WhenAny(search, Task.Delay(20_000)) != search && !await Task.Run(() => Folders.Reachable(root)))
            Hint(T($"Der Ordner der Sammlung antwortet nicht: {root}. Ist das Laufwerk verbunden?"));
        var (found, ripped) = await search;
        if (root != Settings.EffectiveCollectionFolder || rips != Settings.EffectiveTargetFolder) return;
        found.CountSongs = Settings.DuplicateSongs;
        (Collection, Ripped) = (found, ripped);
        if (found.Unreadable.Count > 0)
        {
            var which = string.Join(", ", found.Unreadable.Take(3)) + (found.Unreadable.Count > 3 ? " …" : "");
            Hint(T($"Album nicht lesbar: {which}"));
        }
        if (found.Offline) Hint(T($"Der Ordner der Sammlung ist nicht erreichbar: {root}. Es gilt der letzte bekannte Stand."));
        else if (_databaseProblem != "") Hint(_databaseProblem);
        CollectionChanged?.Invoke(); Changed(nameof(KnownGenres));
        _ = RefreshPlaylistsAsync();
        _ = RefreshSpellingsAsync();
    }

    /// <summary>Ein Hinweis, der nichts Wichtigeres verdrängt.</summary>
    private void Hint(string text)
    {
        if (_toc == null && !Busy) Status = text;
    }

    /// <summary>Nimmt neue und geänderte Alben auf.</summary>
    private async Task UpdateCollectionAsync(params string[] recordPaths)
    {
        // Eine laufende Suche könnte sonst den alten Stand zurückbringen.
        await _scan;
        // Ein Album von anderswo, zum Beispiel von einem Stick, gehört nicht in die Liste.
        foreach (var group in recordPaths.Where(p => Settings.IsInCollection(p) || Settings.IsInTarget(p)).GroupBy(p => Ripped == null || Settings.IsInCollection(p)))
            if ((group.Key ? Collection : Ripped) is { } c) await c.UpdateAsync(group);
        CollectionChanged?.Invoke(); Changed(nameof(KnownGenres));
        _ = RefreshPlaylistsAsync(TimeSpan.FromSeconds(3));
        _ = RefreshSpellingsAsync();
    }

    // ---- Wiedergabelisten ----

    public event Action? PlaylistsChanged;
    /// <summary>Immer nur ein Zugriff auf die Dateien der Listen, damit sich Fenster und Auffrischen nicht überschreiben.</summary>
    private readonly SemaphoreSlim _playlists = new(1);
    private int _playlistRound;
    public void NotifyPlaylists() => PlaylistsChanged?.Invoke();

    public async Task<T> WithPlaylistsAsync<T>(Func<Playlists, T> action)
    {
        var root = Settings.EffectiveCollectionFolder;
        await _playlists.WaitAsync();
        try { return await Task.Run(() => action(new(root))); }
        finally { _playlists.Release(); }
    }

    /// <summary>Hält Listen mit Regeln und umbenannte Dateien aktuell.</summary>
    /// <param name="delay">Fasst viele Änderungen kurz hintereinander zusammen, etwa beim Übernehmen.</param>
    public async Task RefreshPlaylistsAsync(TimeSpan delay = default)
    {
        var round = ++_playlistRound;
        if (delay > TimeSpan.Zero) await Task.Delay(delay);
        if (round != _playlistRound || Collection is not { Offline: false } collection) return;
        // Die Liste der Alben darf sich währenddessen nicht ändern.
        var frozen = collection.Snapshot();
        try { if ((await WithPlaylistsAsync(s => s.Refresh(frozen))).Count > 0) PlaylistsChanged?.Invoke(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); }
    }

    public async Task<Collection> GetCollectionAsync()
    {
        await _scan;
        return Collection ?? PhonoCrate.Core.Collection.Scan("");
    }

    /// <summary>Nach einem Wechsel der Ordner von vorn durchsuchen.</summary>
    private void RescanCollection()
    {
        (Collection, Ripped) = (null, null);
        ScanCollection();
        CollectionChanged?.Invoke(); Changed(nameof(KnownGenres));
    }

    /// <summary>Stellt den Ordner der Sammlung um. Leer heißt: im selben Ordner wie die gerippten CDs.</summary>
    /// <returns>Das Problem oder ein leerer Text.</returns>
    public string SetCollectionFolder(string folder)
    {
        folder = folder.Trim().Trim('"');
        if (folder == Settings.CollectionFolder) return "";
        var trial = Settings.Clone();
        trial.CollectionFolder = folder;
        if (trial.CheckFolders() is { Length: > 0 } problem) return problem;
        problem = Change(s => s.CollectionFolder = folder);
        RescanCollection();
        return problem;
    }

    /// <summary>Ändert einzelne Einstellungen außerhalb des Einstellungsfensters.</summary>
    public string Change(Action<Settings> change)
    {
        change(Settings);
        try { Settings.Save(Program.SettingsPath); return ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return T($"Einstellung nicht gespeichert: {e.Message}"); }
    }

    // ---- Wiedergabe ----

    private WebHost? _web;
    /// <summary>Die Seite zum Hören auf Handy und Tablet.</summary>
    public WebHost Web => _web ??= new(this);
    private Player? _player;
    private Decks? _decks;
    private LoudnessStore? _loudness;
    private LoudnessStore Loudnesses => _loudness ??= new(Path.Combine(SettingsFolder, "lautheit.json"));
    private ISound OpenSound(PlayItem i, CancellationToken ct) => Folders.IsForeignServer(i.Path, Settings.EffectiveCollectionFolder, Settings.EffectiveTargetFolder)
        ? throw new IOException(T("Diese Datei liegt auf einem fremden Server und wird deshalb nicht geöffnet."))
        : Sound.Open(i.Path, () => FfmpegTool.Find(Settings.FfmpegPath), ct);
    private static ISoundOutput NewOutput() => OperatingSystem.IsWindows() ? new WaveOutput() : new SilentOutput();
    private DispatcherTimer? _playerSave;
    /// <summary>Warteschlange, laufendes Stück oder Zustand haben sich geändert.</summary>
    public event Action? PlayerChanged;

    public Player Player
    {
        get
        {
            if (_player != null) return _player;
            // Beim Öffnen gelten immer die neuesten Einstellungen.
            _player = new(Settings.Player, OpenSound, NewOutput(), Loudnesses);
            if (!Settings.DjMode) _player.AutoDj = false;
            _player.Changed += () => Dispatcher.UIThread.Post(() =>
            {
                // Player und Decks lösen sich ab, statt durcheinander zu spielen.
                if (_decks != null && _player.State.Playing) _decks.Pause();
                PlayerChanged?.Invoke();
            });
            return _player;
        }
    }

    public Decks OpenDecks()
    {
        if (_decks != null) return _decks;
        _decks = new(OpenSound, NewOutput(), Loudnesses) { Volume = Player.Volume, Tone = Player.Tone };
        _decks.Started += Player.Pause;
        return _decks;
    }

    /// <summary>Was über der Abspielleiste aufgeklappt ist.</summary>
    public bool MeterOpen { get => Settings.Player.MeterOpen; set { Settings.Player.MeterOpen = value; SavePlayer(); } }
    public bool EqualizerOpen { get => Settings.Player.EqualizerOpen; set { Settings.Player.EqualizerOpen = value; SavePlayer(); } }

    /// <summary>Gilt sofort für Player und Decks.</summary>
    public void SetTone(EqualizerSettings tone)
    {
        Player.Tone = tone;
        if (_decks != null) _decks.Tone = tone;
        SavePlayer();
    }

    private (Collection? Of, Dictionary<string, Area> Places) _areas = (null, []);
    /// <summary>Bereich des Albums, in dessen Ordner ein Listeneintrag liegt.</summary>
    private Area? AreaAt(string path)
    {
        if (Collection is not { } all) return null;
        if (_areas.Of != all)
        {
            var places = new Dictionary<string, Area>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in all.Items) places.TryAdd(Path.GetRelativePath(Settings.EffectiveCollectionFolder, i.Folder).Replace(Path.DirectorySeparatorChar, '/'), i.Album.Area);
            _areas = (all, places);
        }
        for (var at = path.LastIndexOf('/'); at > 0; at = path.LastIndexOf('/', at - 1))
            if (_areas.Places.TryGetValue(path[..at], out var area)) return area;
        return null;
    }

    public void CloseDecks()
    {
        _decks?.Dispose();
        _decks = null;
    }

    /// <summary>Hängt an die Warteschlange an. Steht die Wiedergabe noch ganz am Anfang, beginnt sie nicht von selbst.</summary>
    public void Enqueue(IReadOnlyList<PlayItem> items, int? at = null) => Player.Add(items, at);

    /// <summary>Alle Titel eines Albums oder nur einer, soweit ihre Dateien bekannt sind.</summary>
    public IEnumerable<PlayItem> PlayItems(CollectionItem item, int? number = null)
    {
        var root = Settings.EffectiveCollectionFolder;
        var lists = new Playlists(root);
        var numbers = number is { } one ? [one] : item.Album.Tracks.OrderBy(t => t.ShownNumber).Select(t => t.Number);
        return numbers.Select(n => lists.Entry(item, n)).OfType<PlaylistEntry>().DistinctBy(e => e.Path).Select(e => PlayItem(e, item.Album.Title, item.Album.Area));
    }

    public PlayItem PlayItem(PlaylistEntry e, string album = "", Area? area = null) =>
        new(Path.GetFullPath(Path.Combine(Settings.EffectiveCollectionFolder, e.Path.Replace('/', Path.DirectorySeparatorChar))), e.Artist, e.Title, album, e.Seconds) { Area = area ?? AreaAt(e.Path) };

    /// <summary>Speichert Lautstärke, Überblenden und Schalter, sobald eine Sekunde lang nichts mehr daran gedreht wurde.</summary>
    public void SavePlayer()
    {
        if (_playerSave == null)
        {
            _playerSave = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _playerSave.Tick += (_, _) => StorePlayer();
        }
        _playerSave.Stop();
        _playerSave.Start();
    }

    /// <param name="wait">Beim Beenden muss es fertig sein.</param>
    private async void StorePlayer(bool wait = false)
    {
        _playerSave?.Stop();
        var p = Player;
        Settings.Player = Settings.Player with { Volume = p.Volume, FadeSeconds = p.FadeSeconds, SameLoudness = p.SameLoudness, Shuffle = p.Shuffle, Repeat = p.Repeat, AutoDj = p.AutoDj, Equalizer = p.Tone, Meter = p.MeterKind };
        var save = Settings.Snapshot(Program.SettingsPath);
        try { if (wait) save(); else await Task.Run(save); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status = T($"Einstellung nicht gespeichert: {e.Message}"); }
    }

    public void ClosePlayer()
    {
        if (_playerSave is { IsEnabled: true }) StorePlayer(true);
        CloseDecks();
        _player?.Dispose();
        _web?.Close();
    }

    public Importer CreateImporter(Area? area) => new(_online, Settings.ForCollection()) { AllArea = area, Fix = a => Book.Fix(a, Settings), Journal = _journal };

    /// <summary>Ein altes Album ist kopiert. Ohne Titeldaten kommt es auf die Liste zum Nacharbeiten.</summary>
    public void OnImported(Importer.Copied c)
    {
        var problem = c.Album is { Loose: true, Replaces: not null } ? "" : UpdateRework(() => Rework.AfterRip(c.Album.Toc, c.Album.Album, c.Result));
        if (problem != "") Status = problem.Trim();
        _spellingWanted = true;
        _ = UpdateCollectionAsync(c.Album.Replaces != null ? [c.RecordPath] : c.Result.Folders.Select(f => AlbumRecord.PathFor(f, c.Album.Toc)).ToArray());
    }

    public void OpenFile(string path) => Start(new(path) { UseShellExecute = true });

    /// <summary>Öffnet den Ordner im eingestellten Dateimanager. Der Explorer markiert dabei auf Wunsch eine Datei.</summary>
    public async void ShowFolder(string folder, string? file = null)
    {
        if (Settings.FileManager is { } own && own.Trim().Trim('"') is { Length: > 0 } manager) Start(new(manager) { ArgumentList = { folder } });
        // Im Hintergrund, denn auf ein getrenntes Netzlaufwerk wartet Windows lange.
        else if (file != null && OperatingSystem.IsWindows() && await Task.Run(() => File.Exists(file))) Start(new("explorer.exe", $"/select,\"{file}\""));
        else OpenFile(folder);
    }

    private void Start(System.Diagnostics.ProcessStartInfo start)
    {
        try { System.Diagnostics.Process.Start(start); }
        catch (Exception e) { Status = T($"Ordner lässt sich nicht öffnen: {e.Message}"); }
    }

    /// <summary>Öffnet die Schublade für die erste CD des Stapels. Liegt schon eine CD im Laufwerk, bleibt sie zu.</summary>
    private async Task OpenTrayAsync()
    {
        // Die regelmäßige Abfrage der Laufwerke erst zu Ende laufen lassen.
        while (_checking) await Task.Delay(100);
        if (_toc != null || Busy || !BatchMode) return;
        try
        {
            await Task.Run(() =>
            {
                var drives = FindDrives().ToList();
                if (drives.All(d => d.MediaState() == null)) drives.Find(IsFree)?.Eject();
            });
        }
        // Nicht jedes Laufwerk kann das, zum Beispiel ohne Schublade. Einlegen geht trotzdem.
        catch (IOException) { }
    }

    /// <summary>Ergänzt fehlende Coverdateien in allen gespeicherten Alben.</summary>
    public async Task<string> CompleteCoversAsync()
    {
        if (Collection == null) return "";
        var (folders, settings) = (Collection.Items.Concat(Ripped?.Items ?? []).Select(i => i.Folder).ToList(), Settings.Clone());
        var (added, failed) = await Task.Run(() => CoverFiles.Complete(folders, settings));
        return (added == 0 ? T("Keine Cover zu ergänzen.") : added == 1 ? T("Cover in 1 Ordner ergänzt.") : T($"Cover in {added} Ordnern ergänzt."))
               + (failed > 0 ? T($" In {failed} Ordnern ging es nicht.") : "");
    }

    public string ReworkText => T($"Nacharbeiten ({Rework.Entries.Count})");
    public bool HasRework => Rework.Entries.Count > 0;
    public void ReworkChanged() { Changed(nameof(ReworkText)); Changed(nameof(HasRework)); }

    /// <summary>0 automatisch, 1 ohne CD-Nummer, 2 mit CD-Nummer. Gilt, bis du es änderst oder das Programm beendest.</summary>
    public int NumberingIndex { get => _numbering; set { if (value >= 0) Set(ref _numbering, value); } }
    public bool IsStored => _recordPath != null;

    /// <summary>Das Programm braucht eine Entscheidung oder ist mit Problemen fertig.</summary>
    public event Action? AttentionNeeded;
    /// <summary>Eine CD liegt ein und wird gleich gelesen.</summary>
    public event Action? DiscFound;
    public event Action? Finished;
    /// <summary>Nur ein Warnton, ohne das Fenster nach vorn zu holen.</summary>
    public event Action? AttentionSound;
    public string SaveText => _recordPath != null ? T("Tags schreiben") : T("Speichern");

    private string _status = "", _discText = "", _artist = "", _title = "", _year = "", _genre = "", _discNumber = "1", _discCount = "1";
    private AlbumInfo? _selected;
    private Bitmap? _coverImage;
    private bool _busy;

    public Settings Settings { get; private set; }
    public ObservableCollection<TrackRow> Tracks { get; } = [];
    public ObservableCollection<AlbumInfo> Albums { get; } = [];
    public string WindowTitle => $"PhonoCrate {OnlineData.Version}{(Program.DemoMode ? T(" (Demo)") : "")}";
    public string Status
    {
        get => _status;
        set
        {
            // Angehängtes gehört noch zur Meldung davor.
            if (_status == "" || !value.StartsWith(_status)) _keepStatus = false;
            Set(ref _status, value);
        }
    }
    /// <summary>Das Ergebnis bleibt stehen, auch wenn die CD schon draußen ist.</summary>
    private bool _keepStatus;
    private void ShowResult(string text) => (Status, _keepStatus) = (text, true);
    public string DiscText { get => _discText; set => Set(ref _discText, value); }
    public string Artist
    {
        get => _artist;
        set
        {
            if (_artist == value) return;
            Set(ref _artist, value);
            foreach (var row in Tracks) row.Follow(value);
            CheckOwn();
        }
    }

    /// <summary>Kommt der Künstler aus einer sicheren Quelle, muss niemand noch einmal nachsehen.</summary>
    public bool ArtistIsSure => _selected is { ReleaseId: not null } a && a.Artist == Artist;
    public string Title { get => _title; set
    {
        var before = _area;
        FollowArea(() => Set(ref _title, value));
        // Verrät erst der Titel den Bereich, kommt dessen Genre genauso dazu wie bei einer Wahl von Hand.
        if (_area != before) Set(ref _genre, _areaGenre.Choose(_genre, before, _area), nameof(Genre));
        CheckOwn();
    } }

    public string Year { get => _year; set => Set(ref _year, value); }
    private string _barcode = "", _barcodeTried = "";
    private string? _barcodeAlbum;
    /// <summary>Nur zum Suchen, wird nicht gespeichert.</summary>
    public string Barcode { get => _barcode; set => Set(ref _barcode, value); }
    /// <summary>Die Nummer steht da und ist noch nicht gesucht.</summary>
    public bool BarcodeReady => PhonoCrate.Core.Barcode.Parse(Barcode) is { } code && code != _barcodeTried;
    public string DiscNumber { get => _discNumber; set => Set(ref _discNumber, value); }
    public string DiscCount { get => _discCount; set => Set(ref _discCount, value); }
    public string Genre
    {
        get => _genre;
        set
        {
            FollowArea(() => Set(ref _genre, value));
        }
    }
    /// <summary>Solange niemand den Bereich von Hand anders gewählt hat, entscheiden Genre und Titel.</summary>
    private void FollowArea(Action change)
    {
        var follows = _area == Areas.Current.Recognize(_genre, _title);
        change();
        if (follows) ChooseArea(Areas.Current.Recognize(_genre, _title));
    }
    private Area _area = Area.Music;
    private void ChooseArea(Area area)
    {
        _area = area;
        Changed(nameof(AreaIndex));
        Changed(nameof(IsClassical));
        Changed(nameof(IsAudiobook));
    }
    public int AreaIndex { get => Math.Max(0, Array.IndexOf(Areas.All, _area)); set { if (value >= 0 && value < Areas.All.Length && value != AreaIndex && !_areaNamesChange) PickArea(Areas.All[value]); } }
    private AreaGenre _areaGenre = new();
    private bool _areaNamesChange;
    /// <summary>Von Hand gewählt. Dann kommt das Genre des Bereichs nach vorn.</summary>
    private void PickArea(Area area)
    {
        var before = _area;
        ChooseArea(area);
        var genre = _areaGenre.Choose(_genre, before, area);
        Set(ref _genre, genre, nameof(Genre));
    }
    public bool IsClassical => _area == Area.Classical;
    public bool IsAudiobook => _area == Area.Audiobook;
    public string[] AreaNames => [.. Areas.All.Select(Areas.NameOf)];
    /// <summary>Nach einer Änderung der Bereiche.</summary>
    public event Action? AreasChanged;
    /// <summary>Gehören Alben zu diesem Bereich? Ja auch, solange die Sammlung noch nicht durchsucht ist.</summary>
    public bool UsesArea(Area area) => Collection == null || new[] { Collection, Ripped }.OfType<Collection>().SelectMany(c => c.Items).Any(i => i.Album.Area == area || i.Album.OwnArea == area);
    private void UseAreas()
    {
        var before = AreaNames;
        var follows = _area == Areas.Current.Recognize(_genre, _title);
        Areas.Use(Settings);
        if (follows || !Areas.Current.Knows(_area)) _area = Areas.Current.Recognize(_genre, _title);
        // Die Auswahlliste meldet beim Austausch ihrer Namen kurz eine falsche Stelle.
        _areaNamesChange = true;
        if (!before.SequenceEqual(AreaNames)) Changed(nameof(AreaNames));
        _areaNamesChange = false;
        ChooseArea(_area);
        AreasChanged?.Invoke();
    }
    private string _composer = "";
    public string Composer { get => _composer; set => Set(ref _composer, value); }
    private string _narrator = "";
    public string Narrator { get => _narrator; set => Set(ref _narrator, value); }
    public Bitmap? CoverImage { get => _coverImage; private set { Set(ref _coverImage, value); Changed(nameof(NoCover)); } }
    public Cover? CurrentCover => _cover;
    public bool NoCover => _coverImage == null;
    public bool Busy
    {
        get => _busy;
        private set { Set(ref _busy, value); Changed(nameof(CanSaveVideos)); Changed(nameof(CanEdit)); Changed(nameof(CanChange)); Changed(nameof(HasDisc)); Changed(nameof(HasView)); Changed(nameof(CanRead)); Changed(nameof(CanEject)); }
    }
    public bool CanEdit => !_busy;
    /// <summary>Auch während eine CD gelesen wird. Das Lesen bricht dann ab.</summary>
    public bool CanEject => !_busy || _reading;
    /// <summary>Dürfen sich Alben der Sammlung ändern? Beim Umbenennen im Hintergrund nicht, eine CD lesen geht dann trotzdem.</summary>
    public bool CanChange => !_busy && !Renaming;
    /// <summary>Wird gerade eine DVD gelesen? Dann bleibt das Laufwerk in Ruhe.</summary>
    public Func<bool> DriveInUse { get; set; } = () => false;
    /// <summary>Aus diesem Laufwerk wird gerade eine DVD gesichert. Es bleibt auf jeden Fall zu.</summary>
    public Func<string?> DvdDrive { get; set; } = () => null;
    /// <summary>Dieses Laufwerk antwortet dem DVD-Teil nicht. Wer es fragt, hinge selbst fest.</summary>
    public Func<string, bool> IsStuck { get; set; } = _ => false;
    private bool IsFree(IDiscDrive d) => DvdDrive() is not { } busy || !Same(d.Name, busy);
    private static bool Same(string a, string b) => a.TrimEnd(':', '\\').Equals(b.TrimEnd(':', '\\'), StringComparison.OrdinalIgnoreCase);
    /// <summary>Hier lag schon eine CD, während eine andere gelesen wurde.</summary>
    private readonly HashSet<string> _waited = [];
    private string _lastDrive = "";
    /// <summary>Solange gelesen wird, sieht niemand nach den anderen Laufwerken. Was dort in der Runde danach auftaucht, lag schon.</summary>
    private volatile bool _afterWork;
    private bool _worked, _asked;
    /// <summary>Wird aus dem Hintergrund abgefragt.</summary>
    public bool NeedsDrive => _busy || Settings.BatchMode;
    public bool CanRead => !_busy;
    public bool HasDisc => !_busy && (_toc != null || _last != null && _recordPath != null);
    /// <summary>Nur zum Nachlesen: Zu dieser CD ist nichts gespeichert, was sich ändern ließe.</summary>
    public bool IsLocked => _last != null && _recordPath == null;
    public bool NoDisc => _toc == null && _last == null;
    /// <summary>Die gezeigte CD ist gespeichert und liegt nicht mehr im Laufwerk.</summary>
    public bool IsLast => _last != null;
    public bool HasView => !_busy && !NoDisc;
    public bool HasChoice => Albums.Count > 1;

    /// <summary>So standen die Felder da, als zuletzt ein Treffer gewählt oder gesucht wurde.</summary>
    private string? _shown;
    private bool _edited, _reopened;
    /// <summary>Wer unten etwas ändert, braucht die Liste der Treffer nicht mehr.</summary>
    public bool EditionShown => HasChoice && (!_edited || _reopened);
    public bool EditionHidden => HasChoice && _edited && !_reopened;
    public bool EditionReopened => HasChoice && _edited && _reopened;

    private void ShowEdition(bool edited, bool reopened)
    {
        (_edited, _reopened) = (edited, reopened);
        foreach (var name in new[] { nameof(EditionShown), nameof(EditionHidden), nameof(EditionReopened) }) Changed(name);
    }

    private void RememberShown() { _shown = Fields(); ShowEdition(false, false); }

    private void CheckEdited()
    {
        if (_filling || _shown == null) return;
        var edited = Fields() != _shown;
        if (edited != _edited || _reopened) ShowEdition(edited, false);
    }

    /// <summary>Zeigt die Treffer wieder. Die Eingaben stehen dann als „Eigene Angaben“ in der Liste, ein Treffer verdrängt sie also nicht endgültig.</summary>
    public void ReopenEdition()
    {
        var hit = _selected;
        if (_own == null) Albums.Add(_own = new() { Description = T("Eigene Angaben"), Source = T("von Hand eingetragen"), Match = Match.None });
        if (hit != _own)
        {
            // Nach einer kleinen Korrektur ist es immer noch dieselbe Ausgabe.
            var same = hit != null && Spellings.Alike(Artist, hit.Artist) && Spellings.Alike(Title, hit.Title);
            (_own.ReleaseId, _own.ReleaseGroupId, _own.Page, _own.Source) = same ? (hit!.ReleaseId, hit.ReleaseGroupId, hit.Page, hit.Source) : (null, null, null, T("von Hand eingetragen"));
        }
        Remember(_own);
        _selected = _own;
        foreach (var name in new[] { nameof(HasChoice), nameof(SelectedAlbum), nameof(DataPage), nameof(CanSubmit) }) Changed(name);
        ShowEdition(true, true);
    }
    public string LastFolder { get; private set; } = "";

    public AlbumInfo? SelectedAlbum
    {
        get => _selected;
        set
        {
            // Wer sich nur einen Treffer ansieht, findet seine eigenen Angaben danach wieder.
            if (value != null && value != _selected && _own is { } own && _selected == own) Remember(own);
            if (!Set(ref _selected, value)) return;
            Changed(nameof(DataPage)); Changed(nameof(CanSubmit));
            if (value != null) Show(value);
        }
    }

    // ---- Eigene Angaben ----

    /// <summary>Der Eintrag „Eigene Angaben“ am Ende der Editionen.</summary>
    private AlbumInfo? _own;
    private bool _filling;

    private void Remember(AlbumInfo own)
    {
        (own.Artist, own.Title, own.Year, own.Genre, own.Composer, own.Narrator, own.OwnArea) = (Artist, Title, Year, Genre, Composer, Narrator, _area);
        (own.DiscNumber, own.DiscCount) = (int.TryParse(DiscNumber, out var n) ? n : 1, int.TryParse(DiscCount, out var c) ? c : 1);
        own.Tracks = [.. Tracks.Select(t => new TrackInfo { Number = t.Number, OwnNumber = t.OwnNumber, Title = t.Title, Artist = t.Artist, RecordingId = t.RecordingId })];
    }

    /// <summary>Ob in den Titeln etwas steht, das nicht vom gewählten Treffer stammt.</summary>
    private bool OwnTitles => Tracks.Any(row => row.Title.Trim() != "" && row.Title != TocTrack.NameOf(row.Number) && (_selected == null || _selected == _own || _selected.Tracks.FirstOrDefault(t => t.Number == row.Number)?.Title != row.Title));

    /// <summary>Steht ein anderer Künstler oder ein anderes Album da als im gewählten Treffer, sind es eigene Angaben.</summary>
    private void CheckOwn()
    {
        if (_filling || _own == null || _selected is not { } hit || hit == _own && hit.ReleaseId == null || hit.IsUnknown || _recordPath != null || Artist.Trim() == "" || Title.Trim() == "") return;
        var (artist, title) = (Spellings.Alike(Artist, hit.Artist), Spellings.Alike(Title, hit.Title));
        if (artist && title) return;
        // Ist beides anders und war der Treffer unsicher, passen auch dessen Titel und Bild nicht.
        if (hit == _own)
        {
            if (artist || title) return;
            (_own.ReleaseId, _own.ReleaseGroupId, _own.Page, _own.Source) = (null, null, null, T("von Hand eingetragen"));
        }
        else if (!artist && !title && hit.Match <= Match.Weak)
        {
            foreach (var row in Tracks)
                if (row.Number != TocTrack.HiddenNumber && hit.Tracks.Any(t => t.Number == row.Number && t.Title == row.Title)) (row.Title, row.RecordingId) = (TocTrack.NameOf(row.Number), null);
            if (_cover != null && _cover == _foundCover) (_cover, CoverImage) = (null, null);
        }
        // Solange nur eines anders ist, kann es noch eine Korrektur sein.
        else if (artist || title) return;
        _selected = _own;
        foreach (var name in new[] { nameof(SelectedAlbum), nameof(DataPage), nameof(CanSubmit) }) Changed(name);
    }

    public MainModel()
    {
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Artist) or nameof(Title) or nameof(Year) or nameof(Genre) or nameof(Composer) or nameof(Narrator) or nameof(DiscNumber) or nameof(DiscCount) or nameof(AreaIndex)) CheckEdited();
        };
        Startup.Step("Einstellungen lesen");
        try { Settings = Settings.Load(Program.SettingsPath); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Settings = new Settings();
            _settingsProblem = T($"Einstellungen nicht lesbar, es gelten die Standardwerte: {e.Message}");
        }
        TakeChosenLanguage();
        Texts.Use(Settings.Language);
        Areas.Use(Settings);
        Rework = new ReworkList(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Program.SettingsPath))!, "nacharbeiten.json"));
        Startup.Step("Laufwerke vorbereiten");
        _online = new OnlineData(_http, () => Settings);
        _watcher = new DiscWatcher(() => FindDrives().Where(d => !IsStuck(d.Name)), () => Settings.FindHiddenTrack);
        _watcher.Inserted += (d, t) =>
        {
            var late = _afterWork;
            Dispatcher.UIThread.Post(() => { if (late && d.Name != _lastDrive) _waited.Add(d.Name); OnInserted(d, t); });
        };
        _watcher.Removed += d => Dispatcher.UIThread.Post(() => OnRemoved(d));
        _watcher.Unreadable += (d, m, sure) => Dispatcher.UIThread.Post(() => DiscProblem?.Invoke(d.Name, m, sure));
        _watcher.Removed += d => Dispatcher.UIThread.Post(() => DiscGone?.Invoke(d.Name));
        _watcher.Ignored += (d, m) => Dispatcher.UIThread.Post(() =>
        {
            if (_toc != null) return;
            if (_last != null) Clear();
            Status = T($"Laufwerk {d.Name.TrimEnd(':')}: {m}");
            if (BatchMode) AttentionNeeded?.Invoke();
        });
        _timer = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) => { ShowWaiting(); if (Settings.WatchDrives || BatchMode) Check(); });
        Status = _settingsProblem ?? IdleText();
        if (Settings.Migrated)
        {
            Status = T("Deine Dateinamen sind auf das neue Muster umgestellt: Album (Jahr) in einem Ordner, bei mehreren CDs 101, 201. ") + Status;
            try { Settings.Save(Program.SettingsPath); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        TakeChosenDatabaseFolder();
        var (wanted, current) = (DatabaseFolder, Settings.DatabaseCurrent is { Length: > 0 } place ? place : SettingsFolder);
        _database = new(() => OpenDatabase(wanted, current));
        ScanCollection();
        _timer.Start();
        if (Program.RetagFolder is { } folder && Directory.Exists(folder) && AlbumRecord.FindIn(folder) is [var first, ..]) _ = OpenRecordAsync(first);
        else if (Settings.WatchDrives || BatchMode) Check();
    }

    private readonly string? _settingsProblem;

    // ---- Automatisches Sichern ----

    private AutoBackup? _autoBackup;
    private DispatcherTimer? _backupTimer;
    private CancellationTokenSource? _backupStop;
    private Task _backupRun = Task.CompletedTask;

    /// <summary>Es darf immer nur eine Übertragung laufen, von Hand oder automatisch.</summary>
    private bool _backupInUse;
    /// <summary>Reserviert die Übertragung für ein Fenster. Das kurze Nachsehen, ob etwas fällig ist, wartet es ab.</summary>
    public async Task<bool> ClaimBackupAsync()
    {
        for (var i = 0; i < 100 && _backupInUse && !BackupRunning; i++) await Task.Delay(100);
        if (_backupInUse) return false;
        return _backupInUse = true;
    }
    public void ReleaseBackup() => _backupInUse = false;
    private string _backupText = "";
    private bool _backupRunning, _backupNeedsLook;
    /// <summary>Die Zeile über dem Fensterinhalt, leer ohne Meldung.</summary>
    public string BackupText { get => _backupText; private set { Set(ref _backupText, value); Changed(nameof(HasBackupText)); } }
    public bool HasBackupText => _backupText != "";
    public bool BackupRunning { get => _backupRunning; private set { Set(ref _backupRunning, value); Changed(nameof(BackupIdle)); } }
    public bool BackupIdle => !_backupRunning;
    /// <summary>Im Sicherungsfenster gibt es etwas zu tun.</summary>
    public bool BackupNeedsLook { get => _backupNeedsLook; private set => Set(ref _backupNeedsLook, value); }

    public void StartAutoBackup()
    {
        _autoBackup = new AutoBackup(() => Settings);
        _backupTimer = new DispatcherTimer(TimeSpan.FromSeconds(20), DispatcherPriority.Background, (_, _) => { if (_backupRun.IsCompleted) _backupRun = SpellingsWaiting ? AlignSpellingsAsync() : AutoBackupAsync(); });
        _backupTimer.Start();
    }

    private async Task AutoBackupAsync()
    {
        // Beim Lesen einer CD entstehen gerade neue Dateien, die kommen danach dran.
        if (_backupInUse || Busy) return;
        _backupInUse = true;
        using var stop = _backupStop = new CancellationTokenSource();
        try
        {
            var progress = new Progress<(string Text, double Fraction)>(p =>
            {
                if (stop != _backupStop) return;
                (BackupRunning, BackupNeedsLook, BackupText) = (true, false, p.Fraction > 0 ? T($"Die Sammlung wird gesichert, {p.Fraction * 100:0} %: {p.Text}") : p.Text);
            });
            var r = await Task.Run(() => _autoBackup!.Check(DateTime.Now, progress, stop.Token));
            _backupStop = null;
            if (r.Finished != null && r.Finished != Settings.LastBackup) Change(s => s.LastBackup = r.Finished);
            BackupRunning = false;
            if (r.State == AutoBackupState.Idle) return;
            (BackupNeedsLook, BackupText) = (r.State is AutoBackupState.NeedsFirst or AutoBackupState.Question or AutoBackupState.Failed,
                r.Text + (r.State == AutoBackupState.Done ? T($" ({DateTime.Now:HH:mm} Uhr)") : ""));
        }
        catch (OperationCanceledException) { (BackupRunning, BackupNeedsLook, BackupText) = (false, false, T("Sichern abgebrochen. Fertige Dateien bleiben erhalten.")); }
        catch (Exception e) { (BackupRunning, BackupNeedsLook, BackupText) = (false, true, T($"Automatisches Sichern ging nicht: {e.Message}")); }
        finally { _backupStop = null; _backupInUse = false; }
    }

    public void CancelBackup() => _backupStop?.Cancel();
    public void HideBackupText() => BackupText = "";
    /// <summary>Beendet das Sichern, bevor das Programm schließt.</summary>
    public async Task StopAutoBackupAsync()
    {
        _backupTimer?.Stop();
        CancelBackup();
        await _backupRun;
    }

    /// <summary>Eine Sicherung von Hand ist fertig.</summary>
    public void BackupFinished(string folder)
    {
        Change(s => s.LastBackup = Backup.LastFinished(folder));
        _autoBackup?.Reset();
        if (!BackupRunning) HideBackupText();
    }

    private string IdleText() => BatchMode ? T("Stapelbetrieb: Leg eine CD nach der anderen ein. Unklare CDs kommen auf die Liste „Nacharbeiten“.")
        : Settings.WatchDrives ? T("Leg eine Audio-CD ein. Sie wird automatisch erkannt.") : T("Leg eine Audio-CD ein und klicke auf „CD einlesen“.");

    /// <summary>Hält die Laufwerke frei, etwa für den Laufwerkstest: Eine eingelegte CD wird so lange nicht gelesen.</summary>
    /// <returns>Gibt sie beim Entsorgen wieder her. Null mit Begründung, wenn sie gerade gebraucht werden.</returns>
    public async Task<(IDisposable? Hold, string Problem)> HoldDrivesAsync()
    {
        if (Busy || DriveInUse()) return (null, T("Gerade wird eine CD oder DVD gelesen. Bitte versuch es danach noch einmal."));
        Busy = true;
        for (var i = 0; _checking && i < 300; i++) await Task.Delay(100);
        return (new Held(() => { _worked = true; Busy = false; }), "");
    }
    private sealed class Held(Action release) : IDisposable
    {
        private Action? _release = release;
        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }

    /// <summary>Alle Laufwerke mit dem Inhaltsverzeichnis ihrer Musik-CD, auch wenn in den Einstellungen nur eines gewählt ist.</summary>
    public Task<List<(IDiscDrive Drive, Toc? Toc)>> LookIntoDrivesAsync() => Task.Run(() => (Program.DemoMode ? FindDrives() : WindowsDrive.FindAll()).Select(d =>
    {
        try { return (d, d.MediaState() != null && d.ReadToc() is { HasAudio: true, IsContradictory: false } toc ? toc : null); }
        catch (IOException) { return (d, (Toc?)null); }
    }).ToList());

    /// <summary>Weitere simulierte Laufwerke für die Tests.</summary>
    public static List<IDiscDrive> MoreDrives { get; } = [];

    private IEnumerable<IDiscDrive> FindDrives()
    {
        if (Program.DemoMode) return [_demoDrive, .. MoreDrives];
        var wanted = Settings.Drive.Trim().TrimEnd('\\');
        return WindowsDrive.FindAll().Where(d => wanted == "" || d.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Fragt die Laufwerke im Hintergrund ab, denn das kann beim Anlaufen der CD mehrere Sekunden dauern.</summary>
    private async void Check()
    {
        if (_checking || Busy || DriveInUse()) return;
        _checking = true;
        (_afterWork, _worked) = (_worked, false);
        try { await Task.Run(_watcher.Check); }
        catch (Exception e) { Status = T($"Laufwerke nicht abfragbar: {e.Message}"); }
        finally { _checking = false; }
    }

    public void ReadAgain()
    {
        if (Busy || _checking) return;
        if (Program.DemoMode && _demoDrive.MediaState() == null) _demoDrive.Insert(_demoDrive.Toc);
        if (_last == null || _waiting) Clear();
        Status = T("Suche nach einer Audio-CD …");
        _asked = true;
        _watcher.Reset(true);
        Check();
    }

    private void Clear()
    {
        _loading?.Cancel();
        _drive = null;
        _toc = _last = null;
        _owned = null;
        Videos.Clear();
        VideosChanged();
        _ripped = _waiting = false;
        _records = [];
        _recordPath = null;
        _storedNumbering = null;
        Changed(nameof(SaveText));
        Changed(nameof(IsStored));
        _cover = null;
        CoverImage = null;
        Albums.Clear();
        Tracks.Clear();
        _selected = _own = null;
        _shown = null;
        ShowEdition(false, false);
        Changed(nameof(SelectedAlbum));
        Changed(nameof(DataPage));
        Artist = Title = Year = Genre = DiscText = Barcode = _barcodeTried = "";
        (AreaIndex, Composer, Narrator, _areaGenre) = (0, "", "", new());
        DiscNumber = DiscCount = "1";
        DiscChanged();
    }

    private void DiscChanged()
    {
        Changed(nameof(HasDisc));
        Changed(nameof(HasView));
        Changed(nameof(IsLast));
        Changed(nameof(IsLocked));
        Changed(nameof(SaveText));
        Changed(nameof(IsStored));
        Changed(nameof(NoDisc));
        Changed(nameof(HasChoice));
        Changed(nameof(CanSubmit));
    }

    private void OnRemoved(IDiscDrive drive)
    {
        _waiting = false;
        _waited.Remove(drive.Name);
        if (_drive?.Name != drive.Name || Busy) return;
        if (_ripped && Settings.KeepLastDisc) KeepLast(); else Clear();
        // Nach dem Auswerfen soll das Ergebnis stehen bleiben.
        if (!_keepStatus) Status = IdleText();
        // Liegt in einem zweiten Laufwerk noch eine CD, ist sie jetzt an der Reihe.
        _watcher.Reset();
    }

    /// <summary>Lässt alles stehen, auch ohne CD. Ändern betrifft ab jetzt die gespeicherten Dateien.</summary>
    private void KeepLast()
    {
        _loading?.Cancel();
        _loading = new CancellationTokenSource();
        _recordPath = _records.FirstOrDefault();
        (_last, _toc, _drive, _ripped) = (_toc, null, null, false);
        DiscText = Describe(_last!, T("Zuletzt gelesene CD, nicht mehr im Laufwerk"));
        DiscChanged();
    }

    /// <summary>Alles, was sich im Fenster ändern lässt.</summary>
    private string Entered() => $"{_cover?.Data.Length}\n{Fields()}";
    private string Fields() => string.Join('\n', [Artist, Title, Year, Genre, Composer, Narrator, DiscNumber, DiscCount, _area.ToString(), .. Tracks.Select(t => $"{t.Title}\n{t.Artist}\n{t.OwnNumber}")]);
    /// <summary>Hier fehlt noch etwas vom Benutzer: ungespeicherte Änderungen oder Angaben zu einer neuen CD.</summary>
    public bool NeedsAnswer => Unsaved || _toc != null && _recordPath == null;
    private bool Unsaved => _recordPath != null && Entered() != _stored;
    /// <summary>Diese CD hat das Programm gerade gelesen, im Unterschied zu einem Album, das zum Taggen geöffnet wurde.</summary>
    private bool FromDisc => _records.Count > 0;

    /// <summary>Ein Album, das auch im Hauptfenster steht, hat sich an anderer Stelle geändert.</summary>
    private async Task ShownChangedAsync(string before, string now)
    {
        if (!before.Equals(_recordPath, StringComparison.OrdinalIgnoreCase) && !_records.Contains(before, StringComparer.OrdinalIgnoreCase)) return;
        if (!FromDisc) { Clear(); Status = IdleText(); return; }
        var changed = Unsaved;
        _records = [.. _records.Select(r => r.Equals(before, StringComparison.OrdinalIgnoreCase) ? now : r).Distinct(StringComparer.OrdinalIgnoreCase)];
        if (_recordPath != null) _recordPath = _records[0];
        LastFolder = Path.GetDirectoryName(_records[0])!;
        Changed(nameof(LastFolder));
        // Was gerade eingetippt ist, geht vor.
        if (changed) return;
        var (shown, toc) = (_records[0], _toc ?? _last);
        try
        {
            var album = await Task.Run(() => AlbumRecord.Load(shown).Album);
            if (toc != (_toc ?? _last)) return;
            Fill(album);
            _stored = Entered();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { ErrorLog.Write(e); }
    }

    private static string Describe(Toc toc, string source)
    {
        var total = TimeSpan.FromSeconds(toc.AudioTracks.Sum(t => toc.SectorsOf(t)) / 75.0);
        return T($"{source}, {toc.AudioTracks.Count()} Titel, {(int)total.TotalMinutes}:{total.Seconds:00} Minuten, Disc-ID {toc.MusicBrainzId}");
    }

    private async void OnInserted(IDiscDrive drive, Toc toc)
    {
        if (_toc != null || Busy) { _waited.Add(drive.Name); return; }
        // Die CD im zweiten Laufwerk ist längst gespeichert: liegen lassen und auf die nächste warten.
        var asked = _asked;
        if (!asked && _waited.Contains(drive.Name) && (BatchMode || Settings is { AutoStart: true, EjectWhenDone: true }))
        {
            await Task.WhenAny(_scan, Task.Delay(60_000));
            if (await Task.Run(() => IsDone(toc))) return;
            if (_toc != null || Busy) return;
        }
        _asked = false;
        if (_last != null)
        {
            if (Unsaved)
            {
                _waiting = true;
                Status = T("Die neue CD wartet, denn deine Änderungen an der letzten sind noch nicht gespeichert. Klicke auf „Tags schreiben“, oder verwirf sie mit „CD einlesen“.");
                DiscFound?.Invoke();
                AttentionSound?.Invoke();
                return;
            }
            Clear();
        }
        DiscFound?.Invoke();
        ReworkEntry? entry = null;
        AlbumRecord? record = null;
        // Antwortet das Laufwerk der Sammlung nicht, wird die CD trotzdem gelesen.
        var search = Task.Run(() =>
        {
            try { return Rework.Find(toc.MusicBrainzId) is { } e ? (e, AlbumRecord.Load(e.RecordPath)) : default((ReworkEntry, AlbumRecord)?); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
        });
        if (await Task.WhenAny(search, Task.Delay(60_000)) == search && await search is { } found) (entry, record) = found;
        if (_toc != null || Busy) return;
        if (record == null)
        {
            if (Collection == null) Status = T("CD erkannt. Die Sammlung wird durchsucht …");
            // Hängt die Datenbank oder die Festplatte der Sammlung, wird die CD trotzdem gelesen.
            await Task.WhenAny(_scan, Task.Delay(60_000));
            if (_toc != null || Busy) return;
            var owned = Settings.ExistingFiles == ExistingFiles.Skip ? await Task.Run(() => Collection?.FindComplete(toc.MusicBrainzId, Settings) ?? Ripped?.FindComplete(toc.MusicBrainzId, Settings)) : null;
            if (_toc != null || Busy) return;
            if (owned == null) { await StartAsync(drive, toc, null); return; }
            var known = T($"Diese CD hast du schon: {owned.Album.Artist} – {owned.Album.Title}, gespeichert am {owned.Record.SavedAt:dd.MM.yyyy} in {owned.Folder}.");
            // Wer auf „CD einlesen“ klickt, will sie sehen und nicht in der Hand haben.
            if (!asked && (BatchMode || Settings is { AutoStart: true, EjectWhenDone: true }))
            {
                // Die Musik ist da, aber die Videos fehlen noch. Dann werden sie gleich nachgeholt.
                if (owned.Record.Videos == null && (await FindVideosAsync(drive, toc)).Count > 0 && _toc == null && !Busy)
                {
                    await StartAsync(drive, toc, null, known);
                    if (_toc != toc) return;
                    _owned = owned.RecordPath;
                    await _videoTask;
                    NameVideos(owned.Album);
                    await SaveVideosAsync();
                    if (_toc != toc || Videos.Any(v => !v.Done)) return;
                    try { await Task.Run(drive.Eject); }
                    catch (IOException e) { Status += T($" Auswerfen ging nicht: {e.Message}"); }
                    AttentionSound?.Invoke();
                    return;
                }
                ShowResult(T("Fertig. ") + known);
                LastFolder = owned.Folder;
                try { await Task.Run(drive.Eject); }
                catch (IOException e) { Status += T($" Auswerfen ging nicht: {e.Message}"); }
                AttentionSound?.Invoke();
            }
            else
            {
                await StartAsync(drive, toc, null, known);
                if (_toc != toc) return;
                _owned = owned.RecordPath;
                await _videoTask;
                NameVideos(owned.Album);
                VideosChanged();
            }
        }
        else if (entry!.BadTracks.Count > 0) await RedoAsync(drive, toc, entry, record);
        else if (BatchMode && !asked)
        {
            ShowResult(T("Fertig. Diese CD ist schon gelesen und steht auf der Liste „Nacharbeiten“."));
            try { await Task.Run(drive.Eject); }
            catch (IOException e) { Status += T($" Auswerfen ging nicht: {e.Message}"); }
            Finished?.Invoke();
        }
        else await OpenRecordAsync(entry.RecordPath);
    }

    /// <summary>Gespeichert, und es gibt nichts daran nachzuholen.</summary>
    private bool IsDone(Toc toc)
    {
        try
        {
            if (Rework.Find(toc.MusicBrainzId) is { } e) return e.BadTracks.Count == 0;
            return Settings.ExistingFiles == ExistingFiles.Skip && (Collection?.FindComplete(toc.MusicBrainzId, Settings) ?? Ripped?.FindComplete(toc.MusicBrainzId, Settings)) != null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }

    /// <summary>Liest nur die unsicheren Titel einer schon gespeicherten CD noch einmal.</summary>
    private async Task RedoAsync(IDiscDrive drive, Toc toc, ReworkEntry entry, AlbumRecord record)
    {
        ShowDisc(drive, toc, null);
        var ct = _loading!.Token;
        _storedNumbering = record.Album.Numbering;
        record.Album.Match = Match.DiscId;
        ShowResults([], [record.Album]);
        Status = T($"Diese CD kennst du schon. Neu gelesen werden nur die unsicheren Titel: {string.Join(", ", entry.BadTracks)}.");
        await _coverTask;
        if (ct.IsCancellationRequested) return;
        try
        {
            var file = CoverFiles.Find(Path.GetDirectoryName(entry.RecordPath)!, Settings);
            if (file != null && OnlineData.ToCover(File.ReadAllBytes(file), T("Albumordner")) is { } cover) UseCover(cover);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        await ContinueAsync([record.Album], ct);
    }

    /// <summary>Öffnet die cd-info.json eines gespeicherten Albums, um es neu zu suchen und zu taggen.</summary>
    public async Task OpenRecordAsync(string path)
    {
        if (Busy) return;
        AlbumRecord record;
        try { record = AlbumRecord.Load(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { Status = T($"Album nicht lesbar: {e.Message}"); return; }
        Clear();
        await StartAsync(null, record.Toc, (path, record));
    }

    /// <summary>Füllt das Fenster mit den Angaben, die auf der CD selbst stehen.</summary>
    private void ShowDisc(IDiscDrive? drive, Toc toc, string? recordPath)
    {
        _recordPath = recordPath;
        _looked = _lookFailed = false;
        Changed(nameof(SaveText));
        Changed(nameof(IsStored));
        _drive = drive;
        if (drive != null) _lastDrive = drive.Name;
        _toc = toc;
        var audio = toc.AllAudio.ToList();
        DiscText = Describe(toc, drive != null ? T($"Laufwerk {drive.Name}") : T("Gespeichertes Album"));
        if (toc.Hidden is { } hidden) DiscText += Environment.NewLine + T($"Vor dem ersten Lied ist ein Titel versteckt ({toc.LengthOf(hidden):m\\:ss} Minuten). Er steht als Nummer 0 in der Liste.");
        else if (toc.SilentBefore) DiscText += Environment.NewLine + T($"Vor dem ersten Lied liegen {TimeSpan.FromSeconds(toc.SectorsBefore / 75.0):m\\:ss} Minuten ohne Ton. Vielleicht kann dein Laufwerk diese Stelle nicht lesen.");
        foreach (var t in audio)
        {
            var l = toc.LengthOf(t);
            var row = new TrackRow(t.Number, $"{(int)l.TotalMinutes}:{l.Seconds:00}") { AlbumArtist = () => Artist };
            row.PropertyChanged += (_, e) => { if (e.PropertyName is nameof(TrackRow.Title) or nameof(TrackRow.Artist)) CheckEdited(); };
            Tracks.Add(row);
        }
        DiscChanged();
        _loading = new CancellationTokenSource();
        _checksums = Settings.CompareChecksums ? LoadChecksumsAsync(toc, _loading.Token) : Task.FromResult<ChecksumDatabase?>(null);
        _videoTask = ShowVideosAsync(drive, toc, _loading.Token);
    }

    private async Task StartAsync(IDiscDrive? drive, Toc toc, (string Path, AlbumRecord Record)? stored, string? known = null)
    {
        _approximate = stored?.Record.Approximate == true;
        ShowDisc(drive, toc, stored?.Path);
        Status = T("CD erkannt. Titeldaten werden gesucht …");
        var ct = _loading!.Token;
        var problems = new List<string>();
        List<AlbumInfo> found;
        try { found = await _online.FindAlbumsAsync(toc, problems, ct); }
        catch (OperationCanceledException) { return; }
        if (ct.IsCancellationRequested) return;
        if (stored is { } st)
        {
            // Leere Felder statt „Unbekannter Künstler“, damit du gleich lossuchen kannst.
            if (st.Record.Album.IsUnknown) { ShowResults(problems, found); return; }
            st.Record.Album.Description = T($"Bisherige Daten: {st.Record.Album.Artist} – {st.Record.Album.Title}");
            ShowResults(problems, [.. found, st.Record.Album]);
            if (found.Count == 0) Status = T("Nichts Neues gefunden. Ändere Künstler oder Album und klicke auf „Im Internet suchen“.");
            return;
        }
        ShowResults(problems, found);
        if (known != null) { Status = known; AttentionSound?.Invoke(); return; }
        if (BatchMode && !OnlineData.IsCertain(found))
        {
            // Lieber ohne Namen speichern als mit einem geratenen. Beim Nacharbeiten wird neu gesucht.
            Albums.Clear();
            Albums.Add(AlbumInfo.Unknown(toc));
            Changed(nameof(HasChoice));
            SelectedAlbum = Albums[0];
            await RipAsync();
            return;
        }
        await ContinueAsync(found, ct);
    }

    /// <summary>Alles, was man für eine Rückfrage zu dieser CD braucht, als Text.</summary>
    public string Details()
    {
        if ((_toc ?? _last) is not { } toc) return Status;
        var lines = new List<string>
        {
            $"PhonoCrate {OnlineData.Version}", DiscText, T($"FreeDB-ID {toc.FreedbId}"), T($"Inhaltsverzeichnis {toc.MusicBrainzToc}"), T($"Meldung: {Status}"), "",
            $"{Artist} – {Title}{(Year != "" ? $" ({Year})" : "")}, CD {DiscNumber} von {DiscCount}{(_selected is { Source: not "" } a ? T($", Quelle {a.Source}") : "")}",
        };
        lines.AddRange(Tracks.Select(t => $"{t.Number:00}  {t.Title}  {t.Artist}  {t.Length}  {t.State}".TrimEnd()));
        return string.Join(Environment.NewLine, lines);
    }

    private string GnuDbHint() => OnlineData.GnuDbReady(Settings) ? ""
        : T(" Tipp: Der freedb-Nachfolger GnuDB wurde nicht gefragt. Er braucht eine E-Mail-Adresse, einzutragen unter Einstellungen, Titeldaten.");

    private async Task<ChecksumDatabase?> LoadChecksumsAsync(Toc toc, CancellationToken ct)
    {
        var problems = new List<string>();
        _checksumProblem = "";
        try
        {
            var database = await _online.FindChecksumsAsync(toc, problems, ct);
            _checksumsUnreachable = problems.Count > 0;
            if (database == null) _checksumProblem = problems.FirstOrDefault() ?? T("Zu dieser CD gibt es keine Prüfsummen von anderen.");
            return database;
        }
        catch (OperationCanceledException) { return null; }
    }

    /// <summary>Vergleicht ein gespeichertes Album mit den Kopien anderer Leute.</summary>
    public async Task CheckStoredAsync()
    {
        if (_recordPath == null || !CanChange) return;
        var path = _recordPath;
        try
        {
            if (AlbumRecord.Load(path).Approximate) { Status = T("Dieses Album stammt aus alten Dateien, die keine genaue CD-Kopie sind. Ein Vergleich ist deshalb nicht möglich."); return; }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { Status = T($"Album nicht lesbar: {e.Message}"); return; }
        Busy = true;
        Status = T("Das Album wird mit anderen Kopien verglichen …");
        try
        {
            var database = await _checksums ?? (_checksumProblem == "" || _checksumsUnreachable ? await LoadChecksumsAsync(_toc!, default) : null);
            if (database == null) { Status = _checksumProblem; return; }
            var progress = new InlineProgress(p => Dispatcher.UIThread.Post(() => OnProgress(p)));
            var results = await Task.Run(() => ChecksumCheck.CheckAlbum(path, database, progress));
            var album = AlbumRecord.Load(path).Album;
            var listProblem = UpdateRework(() => Rework.AfterCheck(path, _toc!, album, results));
            var bad = results.Where(t => t.State == TrackState.Suspicious).Select(t => t.Track).ToList();
            Status = ChecksumCheck.Summary(results) + (bad.Count > 0 ? T($" Titel {string.Join(", ", bad)} unsicher. Leg die CD wieder ein, dann werden nur diese Titel neu gelesen.") : "") + listProblem;
            _ = UpdateCollectionAsync(path);
        }
        catch (Exception e) { Status = T($"Prüfen ging nicht: {e.Message}"); }
        finally { Busy = false; }
    }

    /// <summary>Discogs verlangt neben seinen Angaben einen Hinweis mit Verweis auf die Seite.</summary>
    public string? DataPage => _selected?.Page;
    public static string DataCredit => OnlineData.DiscogsCredit;

    /// <summary>Das Album stammt aus alten Dateien, sein Inhaltsverzeichnis ist nur geschätzt.</summary>
    private bool _approximate;
    /// <summary>Die Suche im Internet ist durch. Vorher ist offen, ob die CD bekannt ist.</summary>
    private bool _looked, _lookFailed;

    /// <summary>MusicBrainz kennt diese CD wohl noch nicht, und sie lässt sich dort eintragen.</summary>
    public bool CanSubmit => HasView && !_approximate && (_looked || _lookFailed) && _selected?.ReleaseId == null && (_toc ?? _last) is { } toc && Submission.Fits(toc);

    /// <summary>Was gerade im Fenster steht, zum Eintragen bei MusicBrainz.</summary>
    public (AlbumInfo Album, Toc Toc, string Barcode)? ToSubmit()
    {
        if (!CanSubmit) return null;
        var number = int.TryParse(DiscNumber, out var n) ? Math.Max(1, n) : 1;
        var album = new AlbumInfo
        {
            Artist = Artist.Trim(), Title = Title.Trim(), Year = Year.Trim(), DiscNumber = number, DiscCount = int.TryParse(DiscCount, out var c) ? Math.Max(number, c) : number,
            Tracks = [.. Tracks.Select(t => new TrackInfo { Number = t.Number, Title = t.Title.Trim(), Artist = t.Artist.Trim() })],
        };
        return (album, (_toc ?? _last)!, Barcode);
    }

    /// <summary>MusicBrainz hat vorhin nicht geantwortet, die CD kann dort also schon stehen.</summary>
    public bool LookFailed => _lookFailed;

    /// <summary>Fragt MusicBrainz noch einmal. Ein Treffer kommt nur in die Liste der Editionen, die Eingaben bleiben.</summary>
    /// <returns>Der Treffer oder der Grund, warum es wieder nicht ging. Beides leer heißt: dort unbekannt.</returns>
    public async Task<(AlbumInfo? Known, string Problem)> LookAgainAsync()
    {
        if ((_toc ?? _last) is not { } toc) return (null, "");
        var problems = new List<string>();
        List<AlbumInfo> found;
        try { found = await _online.AskMusicBrainzAsync(toc, problems, _loading?.Token ?? default); }
        catch (OperationCanceledException) { return (null, ""); }
        if ((_toc ?? _last) != toc) return (null, "");
        if (problems.Count > 0) return (null, problems[0]);
        (_looked, _lookFailed) = (true, false);
        // Nur die Kennung der CD beweist, dass genau sie dort steht.
        if (found.FirstOrDefault(a => a.Match == Match.DiscId) is not { } known) return (null, "");
        if (_recordPath == null)
        {
            Albums.Insert(0, Book.Fix(known, Settings));
            ReopenEdition();
        }
        return (known, "");
    }

    private void ShowResults(List<string> problems, List<AlbumInfo> found)
    {
        // Hat ein Dienst nicht geantwortet, ist offen, ob die CD dort fehlt.
        (_looked, _lookFailed) = (problems.Count == 0, problems.Any(p => p.Contains("MusicBrainz")));
        var (typed, ownTitles) = (_recordPath == null && (Artist.Trim() != "" || Title.Trim() != ""), OwnTitles);
        var own = new AlbumInfo { Description = T("Eigene Angaben"), Source = T("von Hand eingetragen"), Match = Match.None };
        if (typed) Remember(own);
        (_selected, _own, _shown) = (null, null, null);
        Albums.Clear();
        found = [.. found.Select(a => Book.Fix(a, Settings))];
        foreach (var a in found) Albums.Add(a);
        if (found.Count > 0 && _recordPath == null) Albums.Add(_own = own);
        Changed(nameof(HasChoice));
        if (found.Count == 0) ShowEmpty();
        // Selbst getippte Titel weichen nur einem sicheren Treffer.
        else if (typed && ownTitles && !OnlineData.IsCertain(found) || Guess(found))
        {
            if (!typed) ShowEmpty();
            _selected = own;
            foreach (var name in new[] { nameof(SelectedAlbum), nameof(DataPage), nameof(CanSubmit) }) Changed(name);
        }
        else SelectedAlbum = found[0];
        RememberShown();
        Status = problems.Count > 0 ? problems[0]
            : found.Count == 0 ? T("Diese CD ist nicht bekannt. Trag Künstler und/oder Album ein und klicke auf „Im Internet suchen“.") + GnuDbHint()
            : Guess(found) ? T("Bei so wenigen Titeln ist die Kennung nicht eindeutig. Unter „Edition“ stehen mögliche Treffer, oder trag Künstler und Album ein.")
            : OnlineData.IsCertain(found) ? T("Titeldaten gefunden.")
            : T($"{found.Count} mögliche Treffer, aber keiner ist sicher. Wähle oben die richtige Edition oder suche nach Künstler und Album.");
    }

    /// <summary>Kein Treffer verdient es, ungefragt in den Feldern zu stehen.</summary>
    private static bool Guess(List<AlbumInfo> found) => found.Count > 0 && found.All(a => a.Match == Match.None);

    /// <summary>Leere Felder statt "Unbekanntes Album", damit nichts aus Versehen so gespeichert wird.</summary>
    private void ShowEmpty()
    {
        _selected = null;
        Changed(nameof(SelectedAlbum));
        Changed(nameof(DataPage));
        Changed(nameof(CanSubmit));
        _cover = null;
        CoverImage = null;
        foreach (var row in Tracks) { row.Title = TocTrack.NameOf(row.Number); row.Artist = ""; row.RecordingId = null; row.OwnNumber = null; }
    }

    /// <summary>Speichert von selbst, wenn die Daten sicher sind. Sonst macht das Programm auf sich aufmerksam.</summary>
    private async Task ContinueAsync(List<AlbumInfo> found, CancellationToken ct)
    {
        if ((Settings.AutoStart || BatchMode) && _recordPath == null)
        {
            if (OnlineData.IsCertain(found))
            {
                await _coverTask;
                if (!ct.IsCancellationRequested) await RipAsync();
                return;
            }
            if (Settings.AutoSaveUnknown)
            {
                if (found.Count == 0 || Guess(found)) SelectedAlbum = AlbumInfo.Unknown(_toc!);
                await _coverTask;
                if (!ct.IsCancellationRequested) await RipAsync();
                return;
            }
        }
        if (!OnlineData.IsCertain(found)) AttentionNeeded?.Invoke();
    }

    /// <summary>Eine gescannte Nummer. Liefert, was das Handy anzeigen soll, sobald die Suche etwas gefunden hat.</summary>
    public async Task<string> TakeBarcodeAsync(string code)
    {
        if (!HasDisc) return T("Leg zuerst eine CD ein, dann scanne den Strichcode.");
        for (var i = 0; _searching && i < 200; i++) await Task.Delay(100);
        (Barcode, _barcodeAlbum) = (code, null);
        var work = SearchAsync(true);
        while (!work.IsCompleted && _barcodeAlbum == null) await Task.Delay(100);
        return _barcodeAlbum ?? Status;
    }

    /// <param name="byBarcode">Im Feld für den Strichcode wurde Enter gedrückt.</param>
    public async Task SearchAsync(bool byBarcode = false)
    {
        if ((_toc ?? _last) is not { } toc || !HasDisc || _searching || _loading == null) return;
        // Ein Handscanner tippt in das Feld, in dem der Cursor gerade steht.
        foreach (var scanned in new[] { Artist, Title }.Where(t => PhonoCrate.Core.Barcode.Parse(t) != null).Take(1).ToList())
        {
            if (Artist == scanned) Artist = ""; else Title = "";
            (Barcode, byBarcode) = (scanned.Trim(), true);
        }
        string? barcode = null;
        if (byBarcode || Barcode.Trim() != "" && (BarcodeReady || Artist.Trim() == "" && Title.Trim() == ""))
        {
            barcode = PhonoCrate.Core.Barcode.Parse(Barcode);
            if (barcode == null) { Status = T("Das ist kein gültiger Strichcode. Er hat 12 oder 13 Ziffern, bitte prüfe sie."); return; }
        }
        if (barcode == null && Artist.Trim() == "" && Title.Trim() == "") { Status = T("Trag zuerst Künstler und/oder Album ein."); return; }
        _searching = true;
        var ct = _loading.Token;
        Status = T("Suche im Internet, das dauert ein paar Sekunden …");
        try
        {
            var problems = new List<string>();
            var (found, other) = barcode != null ? await _online.FindBarcodeAsync(barcode, toc, problems, ct) : (await _online.SearchAsync(Artist, Title, toc, problems, ct, true), null);
            if (ct.IsCancellationRequested) return;
            if (barcode != null && problems.Count == 0) _barcodeTried = barcode;
            if (barcode != null && found.Count == 0 && problems.Count == 0)
            {
                // Künstler und Album stehen damit fest, nur die Titel nicht.
                if (other is { } o) (Artist, Title) = (o.Artist, o.Title);
                Status = other is { } known ? T($"Der Strichcode gehört zu „{known.Artist} – {known.Title}“, aber keine bekannte CD davon hat {Tracks.Count} Titel.")
                    : T("Zu diesem Strichcode ist kein Album bekannt. Such stattdessen nach Künstler und/oder Album.");
                AttentionNeeded?.Invoke();
                return;
            }
            if (found.Count == 0)
            {
                Status = problems.Count > 0 ? problems[0]
                    : T($"Kein Album mit {Tracks.Count} Titeln gefunden. Prüfe die Schreibweise, suche nur nach dem Künstler oder trag die Titel von Hand ein.");
                AttentionNeeded?.Invoke();
                return;
            }
            ShowResults(problems, found);
            if (barcode != null) _barcodeAlbum = $"{found[0].Artist} – {found[0].Title}";
            await ContinueAsync(found, ct);
        }
        catch (OperationCanceledException) { }
        finally { _searching = false; }
    }

    private void Show(AlbumInfo a)
    {
        _filling = true;
        try { Fill(a); }
        finally { _filling = false; }
        RememberShown();
        // Zu eigenen Angaben gehört das Bild, das man selbst gewählt hat.
        if (a == _own && _cover != null && _cover != _foundCover) return;
        _coverTask = LoadCoverAsync(a);
    }

    private void Fill(AlbumInfo a)
    {
        Artist = a.Artist; Title = a.Title; Year = a.Year; Genre = a.Genre; ChooseArea(a.Area); _areaGenre = new(); Composer = a.Composer ?? ""; Narrator = a.Narrator ?? "";
        DiscNumber = a.DiscNumber.ToString(); DiscCount = a.DiscCount.ToString();
        NameVideos(a);
        foreach (var row in Tracks)
        {
            var t = a.Tracks.FirstOrDefault(x => x.Number == row.Number);
            // Den versteckten Titel kennt keine Datenbank, sein eingetragener Name bleibt.
            if (t == null && row.Number == TocTrack.HiddenNumber && row.Title != "") { if (row.Artist == "") row.Artist = a.Artist; continue; }
            row.Title = t?.Title ?? TocTrack.NameOf(row.Number);
            row.Artist = t?.Artist ?? a.Artist;
            row.RecordingId = t?.RecordingId;
            row.OwnNumber = t?.OwnNumber;
        }
    }

    /// <summary>Das Bild, das mit dem gewählten Treffer von selbst kam.</summary>
    private Cover? _foundCover;

    private async Task LoadCoverAsync(AlbumInfo a)
    {
        _cover = null;
        CoverImage = null;
        if (!Settings.DownloadCover || (a.ReleaseId == null && a.ReleaseGroupId == null && a.Source != "GnuDB")) return;
        var problems = new List<string>();
        try
        {
            var cover = await _online.FindCoverAsync(a, problems, _loading?.Token ?? default);
            // Inzwischen kann jemand selbst ein Bild gewählt haben.
            if (_selected != a || _cover != null) return;
            // Kommt das Cover erst nach dem Lesen der CD an, ist das keine Änderung, auf deren Speichern die nächste CD warten müsste.
            var unsaved = Unsaved;
            if (cover != null) { UseCover(cover); _foundCover = cover; }
            if (!unsaved) _stored = Entered();
            if (cover == null && problems.Count > 0) Status = problems[0];
        }
        catch (OperationCanceledException) { }
    }

    public void UseCover(Cover cover)
    {
        try
        {
            CoverImage = Pictures.Decode(cover.Data);
            _cover = cover;
        }
        catch (Exception e) { Status = T($"Das Cover ist kein lesbares Bild: {e.Message}"); }
    }

    public async Task RipAsync()
    {
        if (!HasDisc) return;
        var numbers = Tracks.Where(t => t.Selected).Select(t => t.Number).ToList();
        if (numbers.Count == 0 && _recordPath == null) { Status = T("Es ist kein Titel ausgewählt."); return; }
        if (Artist.Trim() == "" || Title.Trim() == "") { Status = T("Künstler und Album dürfen nicht leer sein."); return; }
        if (!int.TryParse(DiscNumber, out var number) || !int.TryParse(DiscCount, out var count) || number is < 1 or > 99 || count is < 1 or > 99)
        {
            Status = T("Die CD-Nummer muss eine Zahl von 1 bis 99 sein.");
            return;
        }
        var album = new AlbumInfo
        {
            Artist = Artist.Trim(), Title = Title.Trim(), Year = Year.Trim(), Genre = Genre.Trim(), OwnArea = _area == Areas.Current.Recognize(Genre.Trim(), Title.Trim()) ? null : _area, Composer = Composer.Trim() is { Length: > 0 } composer ? composer : null, Narrator = IsAudiobook && Narrator.Trim() is { Length: > 0 } reader ? reader : null,
            DiscNumber = number, DiscCount = Math.Max(number, count),
            ReleaseId = _selected?.ReleaseId, ReleaseGroupId = _selected?.ReleaseGroupId, Numbering = _storedNumbering ?? (Numbering)NumberingIndex, Source = _selected?.Source ?? T("von Hand eingetragen"),
            Tracks = Tracks.Select(t => new TrackInfo { Number = t.Number, OwnNumber = t.OwnNumber, Title = t.Title.Trim(), Artist = t.Artist.Trim(), RecordingId = t.RecordingId }).ToList(),
        };
        album = Book.Fix(album, Settings);
        if (_recordPath != null && Renaming) { Status = T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal."); return; }
        if (_recordPath != null) { await RetagAsync(_recordPath, album); return; }
        if (_drive == null || _toc == null) return;
        Busy = true;
        _ripping = new CancellationTokenSource();
        foreach (var t in Tracks) { t.Fraction = 0; t.State = t.Selected ? Ripper.Describe(TrackState.Waiting) : ""; }
        var last = (Track: 0, State: TrackState.Waiting, Percent: -1);
        var progress = new InlineProgress(p =>
        {
            // Nur sichtbare Änderungen an die Oberfläche geben, sonst staut sie sich.
            var now = (p.Track, p.State, (int)(p.Fraction * 100));
            if (now == last) return;
            last = now;
            Dispatcher.UIThread.Post(() => { _moved = Environment.TickCount64; OnProgress(p); });
        });
        try
        {
            var settings = Settings.Clone();
            // Steht die CD auf der Liste zum Nacharbeiten, werden nur ihre unsicheren Titel ersetzt.
            var (redo, places) = await Task.Run(() => (Rework.BadTracksOf(_toc.MusicBrainzId), Rework.RecordsOf(_toc.MusicBrainzId)));
            if (redo.Count > 0) settings.ExistingFiles = ExistingFiles.Skip;
            var checksums = await _checksums;
            // Zwei Zugriffe zugleich würden das Laufwerk hin und her springen lassen.
            await Task.WhenAny(_videoTask, Task.Delay(30_000));
            (Reading, _moved, _worked) = (true, Environment.TickCount64, true);
            var run = new Ripper(_drive, _toc, settings).RunAsync(album, numbers, _cover, progress, _ripping.Token, checksums, redo, redo.Count > 0 ? places : []);
            await EndedOrStuckAsync(run, _ripping.Token);
            var result = await run;
            Reading = false;
            _ripped = true;
            _records = await Task.Run(() => result.Folders.Select(f => AlbumRecord.PathFor(f, _toc)).Where(File.Exists).OrderByDescending(r => Directory.EnumerateFiles(Path.GetDirectoryName(r)!, "*.flac").Any()).ToList());
            // Fehlt noch ein Titel, heißt Speichern weiterhin: von der CD lesen.
            if (numbers.Count == Tracks.Count && result.Tracks.All(t => t.State is TrackState.Done or TrackState.Skipped)) _recordPath = _records.FirstOrDefault();
            var videoProblem = _records.Count > 0 && Videos.Any(v => v is { Selected: true, Done: false }) && await SaveVideosAsync(_records[0], _ripping.Token);
            // Leere Felder, damit du gleich lossuchen kannst.
            if (album.IsUnknown) (Artist, Title) = ("", "");
            _stored = Entered();
            DiscChanged();
            var listProblem = UpdateRework(() => Rework.AfterRip(_toc, album, result));
            _spellingWanted = true;
            _ = UpdateCollectionAsync(result.Folders.Select(f => AlbumRecord.PathFor(f, _toc)).ToArray());
            LastFolder = result.Folders.FirstOrDefault() ?? "";
            Changed(nameof(LastFolder));
            var bad = result.Tracks.Count(t => t.State is TrackState.Failed or TrackState.Suspicious);
            var check = result.CheckSummary != "" ? result.CheckSummary : _checksumProblem;
            ShowResult(result.Tracks.All(t => t.State == TrackState.Skipped) ? T($"Fertig. Diese CD war schon gespeichert in {LastFolder}") : bad == 0 ? T($"Fertig. Gespeichert in {LastFolder}. {check}")
                : result.Tracks.Any(t => t.State == TrackState.Failed) ? T($"Fertig, aber {bad} Titel mit Problemen. Details stehen in der Titelliste.")
                : T($"Fertig, aber {bad} Titel unsicher. Die CD steht auf der Liste „Nacharbeiten“. ") + (BatchMode ? "" : T("Reinige sie und leg sie wieder ein, dann werden nur diese Titel neu gelesen.")));
            if (videoProblem) Status += " " + T("Nicht jedes Video ließ sich speichern. Der Grund steht beim Video.");
            // Schlägt das Schreiben fehl, etwa bei voller Festplatte, hält der Stapel an.
            var batch = BatchMode && !result.Tracks.Any(t => t.State == TrackState.Failed);
            if (batch)
            {
                _batchCount++;
                if (album.IsUnknown) ShowResult(T("Fertig. Die CD ist gespeichert, aber Künstler und Titel fehlen noch. Sie steht auf der Liste „Nacharbeiten“."));
                Status += T($" Im Stapel {(_batchCount == 1 ? T("1 CD") : T($"{_batchCount} CDs"))}, leg die nächste ein.");
            }
            Status += listProblem;
            if (batch || Settings.EjectWhenDone && result.Success)
            {
                var drive = _drive;
                try { await Task.Run(drive.Eject); }
                catch (IOException e) { Status += T($" Auswerfen ging nicht: {e.Message}"); }
            }
            if (result.Success || batch) Finished?.Invoke(); else AttentionNeeded?.Invoke();
        }
        catch (OperationCanceledException)
        {
            ShowStopped();
            var saved = new[] { TrackState.Done, TrackState.Suspicious, TrackState.Skipped }.Select(Ripper.Describe).ToArray();
            _stored = Entered();
            _ripped = Tracks.Any(t => saved.Any(s => t.State.StartsWith(s)));
            Status = _ripped ? T("Abgebrochen. Fertige Titel bleiben erhalten.") : T("Abgebrochen. Es wurde kein Titel gespeichert.");
        }
        catch (TimeoutException) { ShowStopped(); Status = T("Das Laufwerk antwortet noch nicht. Wirf die CD mit der Taste am Laufwerk aus."); }
        catch (Exception e) { Status = T($"Speichern ging nicht: {e.Message}"); AttentionNeeded?.Invoke(); }
        finally { (Reading, Busy) = (false, false); }
    }

    private bool _reading;
    private bool Reading { set { _reading = value; Changed(nameof(CanEject)); } }
    private long _moved;

    /// <summary>Kehrt das Laufwerk nach dem Abbrechen nicht zurück, wartet das Fenster nicht darauf. Der Faden räumt auf, sobald es antwortet.</summary>
    private static async Task EndedOrStuckAsync(Task run, CancellationToken ct)
    {
        await Task.WhenAny(run, Task.Delay(Timeout.Infinite, ct));
        if (!run.IsCompleted && await Task.WhenAny(run, Task.Delay(10_000)) != run)
        {
            _ = run.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
            throw new TimeoutException();
        }
    }

    /// <summary>Was noch nicht fertig war, soll nach dem Abbrechen nicht weiter nach Arbeit aussehen.</summary>
    private void ShowStopped() => Dispatcher.UIThread.Post(() =>
    {
        var (waiting, running) = (Ripper.Describe(TrackState.Waiting), new[] { TrackState.Reading, TrackState.Verifying, TrackState.Encoding }.Select(Ripper.Describe).ToArray());
        foreach (var t in Tracks)
            if (t.State == waiting || running.Contains(t.State)) (t.State, t.Fraction) = (t.State == waiting ? "" : T("abgebrochen"), 0);
    });

    /// <summary>Steht der Balken lange, sagt das Programm, woran es liegt.</summary>
    private void ShowWaiting()
    {
        if (!_reading || _ripping is not { IsCancellationRequested: false } || Tracks.FirstOrDefault(t => t.State == Ripper.Describe(TrackState.Reading) || t.State == Ripper.Describe(TrackState.Verifying)) is not { } track) return;
        if ((Environment.TickCount64 - _moved) / 1000 is var seconds and >= 20) Status = T($"Titel {track.Number}: Das Laufwerk kommt seit {seconds} Sekunden nicht weiter. Die CD ist hier schwer lesbar.");
    }

    private string UpdateRework(Action change)
    {
        try { change(); return ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return T($" Die Liste zum Nacharbeiten ließ sich nicht speichern: {e.Message}"); }
        finally { ReworkChanged(); }
    }

    /// <summary>Ein Album der Sammlung bleibt dort, eines im Ordner für gerippte CDs ebenfalls.</summary>
    public Settings SettingsFor(string recordPath) => Settings.IsInCollection(recordPath) ? Settings.ForCollection() : Settings.Clone();

    private async Task RetagAsync(string recordPath, AlbumInfo album)
    {
        Busy = true;
        try
        {
            var (cover, toc, fromDisc) = (_cover, (_toc ?? _last)!, FromDisc);
            var listProblem = "";
            foreach (var path in fromDisc ? _records.ToList() : [recordPath])
            {
                var settings = SettingsFor(path);
                var written = await Task.Run(() => Retagger.Write(path, album, cover, settings));
                var now = written[^1];
                LastFolder = Path.GetDirectoryName(now)!;
                if (fromDisc) _records = [.. _records.Select(r => r == path ? now : r).Concat(written).Distinct(StringComparer.OrdinalIgnoreCase)];
                listProblem = UpdateRework(() => Rework.AfterRetag(path, now, toc, album));
                _ = UpdateCollectionAsync([.. written.Append(path).Distinct(StringComparer.OrdinalIgnoreCase)]);
            }
            // Was eben gelesen wurde, bleibt auch nach dem Ändern stehen.
            if (fromDisc)
            {
                _recordPath = _records[0];
                Fill(album);
                (_stored, _waiting) = (Entered(), false);
            }
            else Clear();
            Changed(nameof(LastFolder));
            ShowResult(T($"Fertig. Neu getaggt in {LastFolder}{listProblem}"));
            _watcher.Reset();
        }
        catch (Exception e) { Status = T($"Taggen ging nicht: {e.Message}"); }
        finally { Busy = false; }
    }

    public sealed record AlbumChange(CollectionItem Item, AlbumInfo New);

    public async Task<string> FindCoversAsync(string artist, string title, AlbumInfo? known, Action<CoverHit> found, CancellationToken ct)
    {
        var problems = new List<string>();
        await _online.FindCoversAsync(artist, title, known, found, problems, ct);
        return problems.FirstOrDefault() ?? "";
    }

    /// <summary>Hört eine Datei an und fragt AcoustID, was es ist.</summary>
    /// <param name="files">Dasselbe Stück in mehreren Formaten, die erste lesbare zählt.</param>
    public async Task<List<SoundMatch>> RecognizeAsync(IReadOnlyList<string> files, ICollection<string> problems, CancellationToken ct)
    {
        var (print, seconds) = await Task.Run<(string, double)>(() =>
        {
            for (var i = 0; ; i++)
            {
                try
                {
                    using var sound = OpenSound(new PlayItem(files[i], "", "", ""), ct);
                    var length = sound.Length > 0 ? sound.Length / (double)Sound.Rate : Tagger.Read(files[i], TagLib.ReadStyle.Average, f => f.Properties?.Duration.TotalSeconds ?? 0);
                    return (SoundPrint.Of(sound, ct), length);
                }
                catch (Exception e) when (i + 1 < files.Count && e is IOException or UnauthorizedAccessException) { }
            }
        }, ct);
        return await _online.FindBySoundAsync(print, seconds, problems, ct);
    }

    public async Task<(Cover? Cover, string Problem)> LoadCoverAsync(CoverHit hit, CancellationToken ct)
    {
        var problems = new List<string>();
        var cover = await _online.LoadCoverAsync(hit, problems, ct);
        return (cover, problems.FirstOrDefault() ?? "");
    }

    /// <summary>Schreibt geänderte Tags und Cover in Alben der Sammlung.</summary>
    /// <returns>Je Album, bei dem es nicht ging, eine Zeile.</returns>
    public async Task<List<string>> EditAsync(IReadOnlyList<AlbumChange> changes, Cover? cover, bool rename, IProgress<int> progress)
    {
        Busy = true;
        var (problems, paths, log) = (new List<string>(), new List<string>(), new List<(string, string, string, string)>());
        var undo = new List<EditUndo>();
        _undo = [];
        var (shown, kept) = (new List<(string Before, string Now)>(), "");
        try
        {
            for (var i = 0; i < changes.Count; i++)
            {
                var (fixedAlbum, rules) = Book.Apply(changes[i].New);
                var c = changes[i] with { New = fixedAlbum };
                // Was gerade eingegeben wurde, widerspricht einer Festlegung.
                if (rules.FirstOrDefault(r => TagEdit.Changes(c.Item.Album, changes[i].New).Any(x => x.New == r.Old)) is { } rule) kept = rule.New;
                progress.Report(i);
                paths.Add(c.Item.RecordPath);
                try
                {
                    var settings = SettingsFor(c.Item.RecordPath);
                    var written = await Task.Run(() =>
                    {
                        // Lässt sich der alte Stand nicht lesen, geht das Ändern trotzdem, nur nicht das Zurücknehmen.
                        EditUndo? before = null;
                        try { before = new(c.Item.RecordPath, cover != null, settings); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { }
                        var result = Retagger.Write(c.Item.RecordPath, c.New, cover, settings, rename, _journal.Waiting ? null : _journal);
                        try { if (before != null) { before.Done(result); undo.Add(before); } } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                        return result;
                    });
                    paths.AddRange(written);
                    shown.Add((c.Item.RecordPath, written[^1]));
                    log.AddRange(TagEdit.Changes(c.Item.Album, c.New).Select(f => (c.Item.Folder, f.Field, f.Old, f.New)));
                    Follow(c.Item, written);
                    if (Path.GetDirectoryName(written[^1]) is { } now && now != c.Item.Folder) log.Add((c.Item.Folder, T("Ordner"), c.Item.Folder, now));
                    if (cover != null) log.Add((c.Item.Folder, T("Cover"), "", T("ersetzt")));
                    if (UpdateRework(() => Rework.AfterRetag(c.Item.RecordPath, written[^1], c.Item.Record.Toc, c.New)) is { Length: > 0 } problem) Status = problem.Trim();
                }
                catch (Exception e) { problems.Add($"{c.Item.Album.Artist} – {c.Item.Album.Title}: {e.Message}"); }
            }
            // Jede Änderung wird dort festgehalten, wo das Album liegt: in der Sammlung oder im Ordner für gerippte CDs.
            var logs = log.GroupBy(l => SettingsFor(Path.Combine(l.Item1, "cd-info.json")).EffectiveTargetFolder).ToList();
            await Task.Run(() => logs.ForEach(g => TagEdit.WriteLog(g.Key, g)));
            await UpdateCollectionAsync([.. paths.Distinct(StringComparer.OrdinalIgnoreCase)]);
            // Ist eines der Alben gerade im Hauptfenster offen, wären seine Angaben dort veraltet.
            foreach (var (before, now) in shown) await ShownChangedAsync(before, now);
        }
        finally { _undo = undo; Busy = false; }
        if (kept != "" && !BackupRunning) (BackupNeedsLook, BackupText) = (false, T($"„{kept}“ ist festgelegt und bleibt so. Ändern kannst du das in der Sammlung unter „Schreibweisen“."));
        return problems;
    }

    private List<EditUndo> _undo = [];
    /// <summary>Die Alben der letzten Änderung aus „Bearbeiten“, solange das Programm läuft.</summary>
    public IReadOnlyList<EditUndo> LastEdit => _undo;

    /// <summary>Nimmt die letzte Änderung zurück. Was nicht geht, bleibt unverändert und lässt sich noch einmal versuchen.</summary>
    public async Task<List<string>> UndoEditAsync()
    {
        Busy = true;
        var (problems, paths, log, left) = (new List<string>(), new List<string>(), new List<(string, string, string, string)>(), new List<EditUndo>());
        var (undo, shown) = (_undo, new List<(string, string)>());
        try
        {
            // Rückwärts, denn ein Album kann den Ordner übernommen haben, den ein anderes frei gemacht hat.
            foreach (var u in undo.Reverse<EditUndo>())
            {
                try
                {
                    var settings = SettingsFor(u.RecordPath);
                    var result = await Task.Run(() => u.Run(settings, _journal.Waiting ? null : _journal));
                    paths.AddRange([.. u.Now, .. result]);
                    shown.Add((u.Now[^1], result[^1]));
                    log.Add((Path.GetDirectoryName(u.RecordPath)!, T("Rückgängig gemacht"), "", u.Name));
                    if (Collection?.Items.FirstOrDefault(i => i.RecordPath.Equals(u.Now[^1], StringComparison.OrdinalIgnoreCase)) is { } item)
                    {
                        Follow(item, result);
                        var album = await Task.Run(() => AlbumRecord.Load(result[^1]).Album);
                        if (UpdateRework(() => Rework.AfterRetag(u.Now[^1], result[^1], item.Record.Toc, album)) is { Length: > 0 } problem) Status = problem.Trim();
                    }
                }
                catch (Exception e) { left.Insert(0, u); problems.Add($"{u.Name}: {e.Message}"); }
            }
            var logs = log.GroupBy(l => SettingsFor(Path.Combine(l.Item1, "cd-info.json")).EffectiveTargetFolder).ToList();
            await Task.Run(() => logs.ForEach(g => TagEdit.WriteLog(g.Key, g)));
            await UpdateCollectionAsync([.. paths.Distinct(StringComparer.OrdinalIgnoreCase)]);
            foreach (var (before, now) in shown) await ShownChangedAsync(before, now);
        }
        finally { _undo = left; Busy = false; }
        return problems;
    }

    // ---- Nummerierung in der ganzen Sammlung angleichen ----

    private readonly RenameJournal _journal = new(Path.Combine(SettingsFolder, "umbenennen.json"));
    private bool _renaming;
    /// <summary>Läuft im Hintergrund, in derselben Zeile wie das Sichern und nie gleichzeitig damit.</summary>
    public bool Renaming { get => _renaming; private set { _renaming = value; Changed(nameof(CanChange)); } }

    /// <summary>Alben mit mehreren CDs, die noch anders benannt sind als eingestellt.</summary>
    public async Task<List<List<AlbumChange>>> FindUnnumberedAsync()
    {
        if ((await GetCollectionAsync()) is not { Offline: false } collection) return [];
        var (items, settings) = (collection.Items.ToList(), Settings.ForCollection());
        return await Task.Run(() => AlbumSets.Discs(items).Select(d => AlbumSets.Numbered(d, settings).Select(c => new AlbumChange(c.Item, c.Album)).ToList()).Where(c => c.Count > 0).ToList());
    }

    /// <summary>Benennt die Alben im Hintergrund um. Musik hören und CDs einlesen geht weiter.</summary>
    /// <returns>Warum es nicht losgehen kann, sonst leer.</returns>
    public async Task<string> StartRenamingAsync(IReadOnlyList<IReadOnlyList<AlbumChange>> albums)
    {
        if (!CanChange || Collection is not { Offline: false } || !await ClaimBackupAsync()) return T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.");
        Renaming = true;
        _backupRun = RenameAsync([.. albums.Select(a => a.Select(c => c.Item.RecordPath).ToHashSet(StringComparer.OrdinalIgnoreCase))]);
        return "";
    }

    private async Task RenameAsync(List<HashSet<string>> albums)
    {
        using var stop = _backupStop = new CancellationTokenSource();
        var (settings, done, problems, log) = (Settings.ForCollection(), 0, new List<string>(), new List<(string, string, string, string)>());
        var root = settings.EffectiveTargetFolder;
        var end = "";
        try
        {
            if (await Task.Run(_journal.Restore) is { } restored) await UpdateCollectionAsync(restored);
            for (var n = 0; n < albums.Count && end == ""; n++)
            {
                // Abgebrochen wird nur zwischen zwei Alben, damit keine CD eines Albums anders heißt als die übrigen.
                if (stop.IsCancellationRequested) { end = T("Umbenennen abgebrochen. Fertige Alben bleiben so, die übrigen sind unverändert."); break; }
                // Seit der Vorschau kann sich etwas geändert haben.
                var discs = Collection!.Items.Where(i => albums[n].Contains(i.RecordPath)).OrderBy(i => i.Album.DiscNumber).ToList();
                if (discs.Count == 0) continue;
                (BackupRunning, BackupNeedsLook, BackupText) = (true, false, T($"Dateien werden umbenannt, {n * 100 / albums.Count} %: {discs[0].Album.Artist} – {discs[0].Album.Title}"));
                foreach (var (item, album) in await Task.Run(() => AlbumSets.Numbered(discs, settings)))
                {
                    try
                    {
                        var written = await Task.Run(() => Retagger.Write(item.RecordPath, album, null, settings, true, _journal, true));
                        if (Follow(item, written) is { Count: > 0 } moved) await WithPlaylistsAsync(p => p.Renamed(moved));
                        if (Path.GetDirectoryName(written[^1]) is { } now && now != item.Folder) log.Add((item.Folder, T("Ordner"), item.Folder, now));
                        UpdateRework(() => Rework.AfterRetag(item.RecordPath, written[^1], item.Record.Toc, album));
                        await UpdateCollectionAsync([.. written.Append(item.RecordPath).Distinct(StringComparer.OrdinalIgnoreCase)]);
                        // Das Hauptfenster würde sonst unter dem alten Pfad weiterarbeiten.
                        if (!Busy) await ShownChangedAsync(item.RecordPath, written[^1]);
                        done++;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                    {
                        problems.Add($"{album.Artist} – {album.Title}, CD {album.DiscNumber}: {e.Message}");
                        ErrorLog.Write(e);
                        // Ohne Laufwerk scheitert auch alles Weitere.
                        if (await Task.Run(() => Folders.Reachable(root) && Directory.Exists(root))) break;
                        end = T("Die Sammlung ist nicht mehr erreichbar. Das Umbenennen wurde angehalten. Sobald sie wieder da ist, geht es in der Sammlung über „Weitere Aktionen“ weiter.");
                        break;
                    }
                }
            }
            if (log.Count > 0 && Directory.Exists(root)) await Task.Run(() => TagEdit.WriteLog(root, log));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { ErrorLog.Write(e); problems.Add(e.Message); }
        finally
        {
            (_backupStop, _backupInUse, Renaming) = (null, false, false);
            BackupRunning = false;
            BackupText = (end != "" ? end + " " : "") + T($"Umbenannte CDs: {done}.") + (problems.Count > 0 ? " " + T($"Nicht möglich: {problems.Count}, zum Beispiel {problems[0]}") : "");
        }
    }

    // ---- Schreibweisen ----

    private readonly Lazy<SpellingBook> _book = new(() => new(Path.Combine(SettingsFolder, "schreibweisen.json")));
    /// <summary>Wird beim Durchsuchen im Hintergrund zum ersten Mal gelesen.</summary>
    public SpellingBook Book => _book.Value;
    /// <summary>Unterschiede, über die noch nicht entschieden ist. Null, solange noch gesucht wird.</summary>
    public IReadOnlyList<SpellingProposal>? OpenSpellings { get; private set; }
    public event Action? SpellingsChanged;
    private int _spellingRound;
    private bool _spellingWanted, _aligning;
    /// <summary>Was schon gemeldet oder beim Start vorgefunden wurde.</summary>
    private HashSet<string>? _knownSpellings;

    public async Task RefreshSpellingsAsync()
    {
        if (Collection is not { } collection) return;
        var round = ++_spellingRound;
        var (items, various) = (collection.Items.ToList(), Sampler.NameIn(Settings));
        var (open, work) = await Task.Run(() => (SpellingProposal.Find(items, various).Where(p => !Book.Settled(p)).ToList(), items.Any(Aligns)));
        if (round != _spellingRound || collection != Collection) return;
        var byItem = open.SelectMany(p => p.Items.Select(i => (i, p))).ToLookup(x => x.i, x => x.p);
        foreach (var i in items) i.OpenSpellings = [.. byItem[i]];
        OpenSpellings = open;
        var fresh = _knownSpellings == null ? 0 : open.Count(p => !_knownSpellings.Contains(p.Id));
        (_knownSpellings ??= []).UnionWith(open.Select(p => p.Id));
        if (fresh > 0 && Settings.SpellingRhythm != SpellingRhythm.Off && !BackupRunning && BackupText == "") TellSpellings();
        SpellingsChanged?.Invoke();
        // Nach dem Lesen oder Übernehmen neuer Alben. In der ganzen Sammlung prüft sonst der eingestellte Rhythmus.
        if (work && _spellingWanted) Align();
    }

    private bool Aligns(CollectionItem i) => Book.Restoring(i.RecordPath) || Book.Apply(i.Album).Changes.Count > 0;

    private void TellSpellings()
    {
        if (OpenSpellings is { Count: > 0 } open) (BackupNeedsLook, BackupText) = (false, T($"Verschiedene Schreibweisen gefunden: {open.Count}. Du findest sie in der Sammlung unter „Schreibweisen“."));
    }

    /// <summary>Legt fest, wie es geschrieben wird, oder ohne Namen, dass es verschieden bleibt. Danach werden die Alben im Hintergrund angeglichen.</summary>
    /// <returns>Was nicht ging, sonst leer.</returns>
    public Task<string> DecideSpellingAsync(SpellingProposal p, string? name)
    {
        OpenSpellings = [.. (OpenSpellings ?? []).Where(x => x != p)];
        return ChangeBookAsync(b => b.Set(p, name));
    }

    public async Task<string> ChangeBookAsync(Action<SpellingBook> change)
    {
        var problem = "";
        try { await Task.Run(() => change(Book)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problem = T($"Nicht gespeichert: {e.Message}"); }
        _spellingWanted = true;
        await RefreshSpellingsAsync();
        return problem;
    }

    /// <summary>Wie andere diesen Namen schreiben.</summary>
    public async Task<(List<(string Source, string Name)> Found, string Problem)> LookUpSpellingAsync(SpellingProposal p, CancellationToken ct)
    {
        var problems = new List<string>();
        var found = await _online.FindSpellingsAsync(p, problems, ct);
        return (found, string.Join(" ", problems.Distinct()));
    }

    public async Task<(List<NarratorHit> Found, string Problem)> LookUpNarratorAsync(AlbumInfo book, CancellationToken ct)
    {
        var problems = new List<string>();
        var found = await _online.FindNarratorsAsync(book, problems, ct);
        return (found, string.Join(" ", problems.Distinct()));
    }

    private readonly Dictionary<string, (bool Known, string? Name)> _checkedArtists = [];

    /// <summary>Wie der Künstler wohl richtig heißt. Zuerst gilt, was festgelegt ist, dann MusicBrainz, dann die eigene Sammlung.</summary>
    /// <param name="sure">Die Schreibweise stammt schon von MusicBrainz.</param>
    /// <returns>Null, wenn nichts dagegen spricht.</returns>
    public async Task<string?> SuggestArtistAsync(string artist, bool sure, CancellationToken ct)
    {
        artist = artist.Trim();
        if (artist.Length < 3 || Texts.Is(artist, "Unbekannter Künstler")) return null;
        if (await Task.Run(() => Book.OfArtist(artist), ct) is { } rule) return rule.Name == artist ? null : rule.Name;
        if (Sampler.Is(artist)) return Sampler.Unify(artist, Settings) is var name && name != artist ? name : null;
        if (sure) return null;
        if (!_checkedArtists.TryGetValue(artist, out var answer))
        {
            answer = await _online.CheckArtistAsync(artist, ct);
            if (answer.Known) _checkedArtists[artist] = answer;
        }
        if (answer.Name != null || answer.Known) return answer.Name;
        var own = (Collection?.Items ?? []).Select(i => i.Album.Artist.Trim()).ToList();
        return own.Contains(artist) ? null : await Task.Run(() => own.Where(n => Spellings.Alike(n, artist)).GroupBy(n => n).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key, ct);
    }

    public bool Aligning => _aligning;
    private bool SpellingsWaiting => (_spellingWanted || Settings.SpellingCheckDue(DateTime.Now)) && CanAlign;
    private bool CanAlign => !_aligning && !_backupInUse && CanChange && Collection is { Offline: false } && OpenSpellings != null;

    private void Align() { if (CanAlign && _backupRun.IsCompleted) _backupRun = AlignSpellingsAsync(); }

    /// <summary>Bringt alle Alben in die festgelegte Schreibweise und nimmt zurück, was zurückgenommen werden soll. Läuft in derselben Zeile wie das Sichern und nie gleichzeitig damit.</summary>
    private async Task AlignSpellingsAsync()
    {
        if (!CanAlign) return;
        (_aligning, _backupInUse, Renaming, _spellingWanted) = (true, true, true, false);
        using var stop = _backupStop = new CancellationTokenSource();
        var (due, settings, problems, log) = (Settings.SpellingCheckDue(DateTime.Now), Settings.ForCollection(), new List<string>(), new List<(string, string, string, string)>());
        var (root, changed, tries, end) = (settings.EffectiveTargetFolder, new HashSet<string>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase), "");
        try
        {
            if (await Task.Run(_journal.Restore) is { } restored) await UpdateCollectionAsync(restored);
            // Während es läuft, kann weiter entschieden werden. Deshalb von vorn, bis nichts mehr zu tun ist.
            while (end == "")
            {
                var items = Collection!.Items.Where(i => tries.GetValueOrDefault(i.RecordPath) < 3).ToList();
                var open = await Task.Run(() => items.Where(Aligns).ToList());
                if (open.Count == 0) break;
                for (var n = 0; n < open.Count && end == ""; n++)
                {
                    if (stop.IsCancellationRequested) { end = T("Angleichen abgebrochen. Fertige Alben bleiben so, die übrigen sind unverändert."); break; }
                    var item = open[n];
                    tries[item.RecordPath] = tries.GetValueOrDefault(item.RecordPath) + 1;
                    var name = $"{item.Album.Artist} – {item.Album.Title}";
                    (BackupRunning, BackupNeedsLook, BackupText) = (true, false, T($"Schreibweisen werden angeglichen, {n * 100 / open.Count} %: {name}"));
                    try
                    {
                        var (path, moved) = await AlignAsync(item, settings, log);
                        if (path == "") continue;
                        if (moved.Count > 0) await WithPlaylistsAsync(p => p.Renamed(moved));
                        changed.Add(path);
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException)
                    {
                        // Heute nicht noch einmal versuchen.
                        tries[item.RecordPath] = 3;
                        problems.Add($"{name}: {e.Message}");
                        ErrorLog.Write(e);
                        if (await Task.Run(() => Folders.Reachable(root) && Directory.Exists(root))) continue;
                        end = T("Die Sammlung ist nicht mehr erreichbar. Das Angleichen wurde angehalten und geht später weiter.");
                        _spellingWanted = true;
                    }
                }
            }
            if (log.Count > 0 && Directory.Exists(root)) await Task.Run(() => TagEdit.WriteLog(root, log));
            if (due && end == "") Change(s => s.LastSpellingCheck = DateTime.Now);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { ErrorLog.Write(e); problems.Add(e.Message); }
        finally
        {
            (_aligning, _backupStop, _backupInUse, Renaming, BackupRunning) = (false, null, false, false, false);
            if (changed.Count > 0 || problems.Count > 0 || end != "")
                BackupText = (end != "" ? end + " " : "") + T($"Schreibweisen angeglichen, geänderte Alben: {changed.Count}.") + (problems.Count > 0 ? " " + T($"Nicht möglich: {problems.Count}, zum Beispiel {problems[0]}") : "");
            else if (due) TellSpellings();
        }
    }

    /// <returns>Wo das Album jetzt liegt, leer ohne Änderung, und umbenannte Dateien.</returns>
    private async Task<(string Path, Dictionary<string, string> Moved)> AlignAsync(CollectionItem item, Settings settings, List<(string, string, string, string)> log)
    {
        var back = Book.Restoring(item.RecordPath);
        var (album, changes) = back ? (Book.Restored(item.RecordPath, item.Album), []) : Book.Apply(item.Album);
        if (album == null || !back && changes.Count == 0)
        {
            await Task.Run(() => Book.RestoreDone(item.RecordPath));
            return ("", []);
        }
        var written = await Task.Run(() => Retagger.Write(item.RecordPath, album, null, settings, Settings.SpellingRename, _journal.Waiting ? null : _journal));
        var (moved, now) = (Follow(item, written), written[^1]);
        await Task.Run(() =>
        {
            Book.Moved(item.RecordPath, now);
            if (back) Book.RestoreDone(now); else Book.Log(now, changes);
        });
        log.AddRange(TagEdit.Changes(item.Album, album).Select(f => (item.Folder, f.Field, f.Old, f.New)));
        if (Path.GetDirectoryName(now) is { } folder && folder != item.Folder) log.Add((item.Folder, T("Ordner"), item.Folder, folder));
        UpdateRework(() => Rework.AfterRetag(item.RecordPath, now, item.Record.Toc, album));
        await UpdateCollectionAsync([.. written.Append(item.RecordPath).Distinct(StringComparer.OrdinalIgnoreCase)]);
        if (!Busy) await ShownChangedAsync(item.RecordPath, now);
        return (now, moved);
    }

    /// <summary>Wohin Alben zuletzt umgezogen sind, von einer cd-info.json zur neuen. Damit bleibt in der Sammlung dasselbe Album markiert.</summary>
    public Dictionary<string, string> Moved { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Was in der Warteschlange steht, soll nach dem Umbenennen nicht fehlen.</summary>
    /// <returns>Alle umgezogenen Musikdateien, alt zu neu.</returns>
    private Dictionary<string, string> Follow(CollectionItem before, IReadOnlyList<string> written)
    {
        if (written[^1] != before.RecordPath)
        {
            Moved[before.RecordPath] = written[^1];
            _ = Task.Run(() => { try { Book.Moved(before.RecordPath, written[^1]); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { ErrorLog.Write(e); } });
        }
        var moved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static Dictionary<(int, string), string> Files(AlbumRecord r, string folder) => r.Tracks.SelectMany(t => t.Files.Select(f => (Key: (t.Number, Path.GetExtension(f).ToLowerInvariant()), Path: Path.GetFullPath(Path.Combine(folder, Path.GetFileName(f)))))).DistinctBy(f => f.Key).ToDictionary(f => f.Key, f => f.Path);
        try
        {
            var old = Files(before.Record, before.Folder);
            foreach (var path in written)
                foreach (var (key, file) in Files(AlbumRecord.Load(path), Path.GetDirectoryName(path)!))
                    if (old.TryGetValue(key, out var was) && was != file) moved[was] = file;
            if (moved.Count > 0) _player?.Renamed(moved);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { }
        return moved;
    }

    /// <summary>Legt getrennt gespeicherte Teile einer CD zusammen und schreibt einheitliche Tags. Dateien und Ordner behalten ihre Namen.</summary>
    /// <returns>Was nicht ging, sonst leer.</returns>
    public async Task<string> JoinAsync(IReadOnlyList<CollectionItem> parts)
    {
        Busy = true;
        var settings = Settings.ForCollection();
        try
        {
            var path = await Task.Run(() => AlbumSets.Join([.. parts.Select(p => p.RecordPath)]));
            foreach (var p in parts.Where(p => p.RecordPath != path)) Moved[p.RecordPath] = path;
            var problem = "";
            try
            {
                await Task.Run(() =>
                {
                    Retagger.Write(path, AlbumRecord.Load(path).Album, null, settings, false);
                    TagEdit.WriteLog(settings.EffectiveTargetFolder, parts.Skip(1).Select(p => (p.Folder, T("Zusammenführen"), Path.GetFileName(p.RecordPath), Path.GetFileName(path))));
                });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { problem = e.Message; }
            await UpdateCollectionAsync([.. parts.Select(p => p.RecordPath)]);
            if (_recordPath != null && parts.Any(p => p.RecordPath.Equals(_recordPath, StringComparison.OrdinalIgnoreCase))) { Clear(); Status = IdleText(); }
            return problem;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { return e.Message; }
        finally { Busy = false; }
    }

    /// <summary>Schreibt das Cover nur in ein Lied, für Einzeltitel, die nichts Gemeinsames haben.</summary>
    /// <returns>Was nicht ging, sonst leer.</returns>
    public async Task<string> SetSongCoverAsync(CollectionItem item, int number, Cover cover)
    {
        Busy = true;
        var settings = Settings.ForCollection();
        try
        {
            await Task.Run(() =>
            {
                var track = item.Album.Tracks.First(t => t.Number == number);
                foreach (var file in item.Record.Tracks.Where(t => t.Number == number).SelectMany(t => t.Files).Select(f => Path.Combine(item.Folder, Path.GetFileName(f))).Where(File.Exists))
                    Tagger.Update(file, item.Album, track, cover, settings, null);
            });
            await UpdateCollectionAsync(item.RecordPath);
            return "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException) { return e.Message; }
        finally { Busy = false; }
    }

    /// <summary>Legt zu FLAC-Dateien der Sammlung MP3 daneben. So lange lassen sich Alben nicht bearbeiten.</summary>
    /// <returns>Was nicht ging, oder null, wenn gerade etwas anderes läuft.</returns>
    public async Task<List<(Mp3Song Song, string Problem)>?> CreateMp3Async(IReadOnlyList<Mp3Song> songs, IProgress<(string, double)> progress, CancellationToken ct)
    {
        if (!CanChange || Collection is not { Offline: false } || !await ClaimBackupAsync()) return null;
        Renaming = true;
        var changed = new List<string>();
        try
        {
            var maker = new Mp3Maker(Settings.Clone(), FindFfmpeg);
            return await Task.Run(() => maker.Run(songs, changed.Add, progress, ct), CancellationToken.None);
        }
        finally
        {
            (_backupInUse, Renaming) = (false, false);
            if (changed.Count > 0) await UpdateCollectionAsync([.. changed]);
        }
    }

    public string? FindFfmpeg() => FfmpegTool.Find(Settings.FfmpegPath);

    /// <summary>Stellt um, ob ein Lied auf zwei Alben als doppelt gilt, auch für die Prüfung in der Sammlung.</summary>
    public void CountDuplicateSongs(bool count)
    {
        if (Change(s => s.DuplicateSongs = count) is { Length: > 0 } problem) Status = problem;
        if (Collection != null) Collection.CountSongs = count;
        CollectionChanged?.Invoke(); Changed(nameof(KnownGenres));
    }

    /// <summary>Verschiebt und löscht die ausgewählten Fassungen und bringt Sammlung und Wiedergabelisten auf den neuen Stand.</summary>
    public async Task<DuplicateResult> CleanDuplicatesAsync(IReadOnlyList<DuplicateGroup> groups, string target, IProgress<(string, double)> progress, CancellationToken ct)
    {
        Busy = true;
        try
        {
            Change(s => s.DuplicateFolder = target);
            var settings = Settings.Clone();
            var result = await Task.Run(() => Duplicates.Apply(groups, settings.EffectiveCollectionFolder, target, settings, progress, ct), CancellationToken.None);
            await UpdateCollectionAsync([.. result.Touched.Distinct(StringComparer.OrdinalIgnoreCase)]);
            if (_recordPath != null && result.Touched.Contains(_recordPath, StringComparer.OrdinalIgnoreCase)) { Clear(); Status = IdleText(); }
            return result;
        }
        finally { Busy = false; }
    }

    private void OnProgress(Progress p)
    {
        var row = Tracks.FirstOrDefault(t => t.Number == p.Track);
        if (row == null) return;
        row.Fraction = p.State switch
        {
            TrackState.Reading => p.Fraction * (Settings.ReadMode == ReadMode.Secure ? 45 : 90),
            TrackState.Verifying => 45 + p.Fraction * 45,
            TrackState.Encoding => 90 + p.Fraction * 10,
            _ => 100,
        };
        row.State = Ripper.Describe(p.State) + (p.State == TrackState.Done && p.Confirmed > 0 ? T($", bestätigt ({p.Confirmed} Kopien)") : p.State is TrackState.Failed or TrackState.Skipped or TrackState.Suspicious ? $": {p.Message}" : "");
        if (p.State is TrackState.Reading or TrackState.Verifying or TrackState.Encoding)
            Status = T($"Titel {p.Track} {Ripper.Describe(p.State)} …");
    }

    public void Cancel() => _ripping?.Cancel();

    /// <summary>Eine Disc ließ sich nicht lesen: Laufwerk, Begründung und ob es bestimmt eine CD ist.</summary>
    public event Action<string, string, bool>? DiscProblem;
    public event Action<string>? DiscGone;

    /// <param name="name">Buchstabe des Laufwerks, sonst das mit der gelesenen CD.</param>
    public async Task EjectAsync(string? name = null)
    {
        if (!CanEject) return;
        // Ist die CD schon draußen, ist weiter ihr Laufwerk gemeint und nicht irgendeines.
        var drives = FindDrives().ToList();
        var drive = name != null ? drives.Find(d => Same(d.Name, name)) : _drive ?? drives.Find(d => d.Name == _lastDrive) ?? drives.Find(IsFree) ?? drives.FirstOrDefault();
        if (drive == null) { Status = T("Kein CD-Laufwerk gefunden."); return; }
        if (!IsFree(drive)) { Status = T("Aus diesem Laufwerk wird gerade eine DVD gesichert. Es bleibt deshalb zu."); return; }
        if (_reading && (name == null || drive.Name == _drive?.Name))
        {
            Cancel();
            // Hängt das Laufwerk, gibt das Einlesen nach zehn Sekunden auf.
            for (var i = 0; i < 150 && Busy; i++) await Task.Delay(100);
            if (Busy) return;
        }
        try
        {
            var eject = Task.Run(drive.Eject);
            if (await Task.WhenAny(eject, Task.Delay(20_000)) == eject) await eject;
            else
            {
                _ = eject.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
                Status = T("Das Laufwerk antwortet noch nicht. Wirf die CD mit der Taste am Laufwerk aus.");
            }
        }
        catch (IOException e) { Status = T($"Auswerfen ging nicht: {e.Message}"); }
    }

    /// <summary>In den Einstellungen wurde etwas aus- oder eingeblendet.</summary>
    public event Action? ViewChanged;
    public void ShowView() { PlayerChanged?.Invoke(); ViewChanged?.Invoke(); Changed(nameof(TrackColumns)); Changed(nameof(ShowsArtists)); Changed(nameof(ShowsLength)); }

    /// <summary>Die Spalten der Titelliste. Ausgeblendete brauchen keinen Platz.</summary>
    public string TrackColumns => $"36,48,3*,{(ShowsArtists ? "2*" : "0")},{(ShowsLength ? "100" : "0")},2*";
    public bool ShowsArtists => Settings.Shows("main.artists");
    public bool ShowsLength => Settings.Shows("main.length");

    public void Apply(Settings s)
    {
        try
        {
            // Während das Fenster offen war, kann eine Sicherung fertig geworden sein.
            s.LastBackup = s.BackupFolder == Settings.BackupFolder ? Settings.LastBackup : null;
            s.DatabaseCurrent = Settings.DatabaseCurrent;
            (s.Player, s.Folded) = (Settings.Player, Settings.Folded);
            (s.WebPlayer, s.WebAddress, s.WebDevices) = (Settings.WebPlayer, Settings.WebAddress, Settings.WebDevices);
            s.Save(Program.SettingsPath);
            var moved = (s.EffectiveTargetFolder, s.EffectiveCollectionFolder) != (Settings.EffectiveTargetFolder, Settings.EffectiveCollectionFolder);
            var (various, before) = (Sampler.NameIn(s), Sampler.NameIn(Settings));
            Settings = s;
            if (various != before) _ = ChangeBookAsync(b => { if (before != null && various != null) b.VariousRenamed(before); });
            if (!s.KeepLastDisc && IsLast && !Unsaved) Clear();
            UseAreas();
            _autoBackup?.Reset();
            if (!s.DjMode && _player != null) _player.AutoDj = false;
            ShowView();
            if (moved) RescanCollection();
            Changed(nameof(BatchMode));
            Status = T("Einstellungen gespeichert.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Status = T($"Einstellungen nicht gespeichert: {e.Message}"); }
    }

    private sealed class InlineProgress(Action<Progress> action) : IProgress<Progress>
    {
        public void Report(Progress value) => action(value);
    }
}
