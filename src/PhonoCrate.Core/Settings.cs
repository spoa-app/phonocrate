using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

public enum Mp3Mode { Vbr, Cbr }
public enum ExistingFiles { Skip, Overwrite, Rename }
public enum ReadMode { Fast, Secure }
/// <summary>Womit das Fenster der Sammlung aufgeht: links Interpreten oder Komponisten, oder nur Alben.</summary>
public enum CollectionView { People, Albums }
/// <summary>Reihenfolge der Alben in der Sammlung.</summary>
public enum AlbumOrder { Artist, Title, Year }

public enum SpellingRhythm { Off, Daily, Weekly, Monthly }

/// <summary>Alle Einstellungen. Wird als lesbare JSON-Datei gespeichert.</summary>
/// <summary>Wo in der Sammlung die Anzeige und der Equalizer stehen.</summary>
public enum SoundPlace { Below, Left, Right }

public sealed class Settings
{
    /// <summary>Stand der Voreinstellungen, damit alte unveränderte Muster einmal umgestellt werden können.</summary>
    public int Version { get; set; } = 3;
    /// <summary>Beim Laden wurden alte Standardmuster ersetzt.</summary>
    [JsonIgnore] public bool Migrated { get; private set; }

    // Ausgabe
    /// <summary>Hier landen frisch gerippte CDs.</summary>
    public string TargetFolder { get; set; } = "";
    /// <summary>Hier liegt die Sammlung, zum Beispiel auf dem NAS. Leer: im selben Ordner wie die gerippten CDs.</summary>
    public string CollectionFolder { get; set; } = "";
    /// <summary>Hier soll die Datenbank der Sammlung liegen. Leer: neben den Einstellungen.</summary>
    public string DatabaseFolder { get; set; } = "";
    /// <summary>Hier liegt sie wirklich. Weicht das ab, zieht sie beim nächsten Start um.</summary>
    public string DatabaseCurrent { get; set; } = "";
    public bool WriteFlac { get; set; } = true;
    public bool WriteMp3 { get; set; } = true;
    public int FlacCompression { get; set; } = 5;
    public Mp3Mode Mp3Mode { get; set; } = Mp3Mode.Vbr;
    public int Mp3VbrQuality { get; set; } = 0;
    public int Mp3Bitrate { get; set; } = 320;
    public ExistingFiles ExistingFiles { get; set; } = ExistingFiles.Skip;
    public bool WritePlaylist { get; set; }
    /// <summary>Auch Musik speichern, die vor dem ersten Lied versteckt ist.</summary>
    public bool FindHiddenTrack { get; set; } = true;
    /// <summary>Alte CDs mit angehobenen Höhen (Pre-Emphasis) klingen sonst zu schrill.</summary>
    public bool CorrectEmphasis { get; set; } = true;
    public bool WriteLog { get; set; } = true;

    // Namen
    public string FolderPattern { get; set; } = "{albumkuenstler}/{album} ({jahr})";
    public string FilePattern { get; set; } = "{cdnr} - {titel}";
    public string CompilationFilePattern { get; set; } = "{cdnr} - {kuenstler} - {titel}";
    /// <summary>Alben mit mehreren CDs: ein Unterordner je CD mit 01, 02 statt eines Ordners mit 101, 201.</summary>
    public bool DiscFolders { get; set; }
    /// <summary>Zeigt Auto-DJ und Decks. Der normale Player bleibt immer.</summary>
    public bool DjMode { get; set; } = true;
    /// <summary>Was auf den Fenstern nicht erscheinen soll, als Kennungen. Unbekannte schaden nicht.</summary>
    public List<string> Hidden { get; set; } = [];
    public SoundPlace MeterPlace { get; set; }
    public SoundPlace EqualizerPlace { get; set; }
    public bool Shows(string part) => !Hidden.Contains(part);
    /// <summary>Eingeklappte Teile der Sammlung: people, albums, cover, tracks.</summary>
    public List<string> Folded { get; set; } = [];
    /// <summary>Die Sammlung ist ein eigenes Fenster und hängt nicht am Hauptfenster.</summary>
    public bool CollectionApart { get; set; } = true;
    public bool CollectionAtStart { get; set; }
    /// <summary>Beim Einlegen zeigt das Hauptfenster den Reiter, der zur Disc passt.</summary>
    /// <summary>Ein eigenes Fenster, wenn sich eine CD oder DVD nicht lesen lässt.</summary>
    public bool ShowDiscProblems { get; set; } = true;
    public bool FollowDisc { get; set; } = true;
    /// <summary>PhonoCrate im Kontextmenü von Ordnern und Musikdateien.</summary>
    public bool ExplorerMenu { get; set; } = true;
    /// <summary>Strichcode scannen: zuletzt mit dem Handy statt der Webcam.</summary>
    public bool ScanByPhone { get; set; }
    public string Camera { get; set; } = "";
    /// <summary>Die Sammlung lässt sich im eigenen Netz im Browser hören.</summary>
    public bool WebPlayer { get; set; }
    /// <summary>Bei mehreren Netzen die gewählte Adresse dieses PCs.</summary>
    public string WebAddress { get; set; } = "";
    public List<WebDevice> WebDevices { get; set; } = [];
    /// <summary>Die Bereiche neben der Musik in ihrer Reihenfolge, auf Wunsch mit eigenen Ordnern und Namen.</summary>
    public List<AreaSettings> AreaList { get; set; } = [];
    /// <summary>Bis 0.27.0 standen hier die Ordner der Bereiche.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, AreaSettings>? AreaPlaces { get; set; }
    /// <summary>Entfernte Bereiche und wohin ihre Alben seither gehören. So müssen die Dateien nicht geändert werden.</summary>
    public Dictionary<string, string> MovedAreas { get; set; } = [];
    public AreaSet Areas() => new(AreaList, MovedAreas);
    /// <summary>Ordner- und Dateimuster für ein Album. Null, wenn dafür die Muster für Musik gelten.</summary>
    public (string Folder, string File)? PlaceOf(AlbumInfo album) => Areas() is var areas && areas.Find(areas.Of(album)) is { Separate: true } p
        ? (string.IsNullOrWhiteSpace(p.FolderPattern) ? p.DefaultFolder : p.FolderPattern, string.IsNullOrWhiteSpace(p.FilePattern) ? Core.Areas.DefaultFile : p.FilePattern) : null;
    public string InvalidCharReplacement { get; set; } = "_";
    public bool ReplaceSpaces { get; set; }

    // Titeldaten
    public bool UseMusicBrainz { get; set; } = true;
    public string MusicBrainzServer { get; set; } = "https://musicbrainz.org";
    public string PreferredCountry { get; set; } = "DE";
    /// <summary>„Various“, „VA“ oder „Diverse“ als Künstler eines Albums durch einen einheitlichen Namen ersetzen.</summary>
    public bool UnifyVarious { get; set; } = true;
    public string VariousName { get; set; } = Sampler.Default;
    public bool UseGnuDb { get; set; } = true;
    public string GnuDbServer { get; set; } = "https://gnudb.gnudb.org";
    public string ContactEmail { get; set; } = "";
    /// <summary>Wirkt nur zusammen mit einem Schlüssel.</summary>
    public bool UseDiscogs { get; set; } = true;
    /// <summary>Die Nationalbibliothek nach Sprechern von Hörbüchern fragen, nur auf Knopfdruck.</summary>
    public bool UseLibrary { get; set; } = true;
    /// <summary>Der Zugangsschlüssel für Discogs, unter Windows nur mit dem eigenen Benutzerkonto lesbar.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DiscogsSecret { get; set; }
    [JsonIgnore]
    public string DiscogsToken { get => Secret.Open(DiscogsSecret); set => DiscogsSecret = Secret.Close(value.Trim()); }
    /// <summary>Der persönliche Schlüssel für AcoustID, gespeichert wie der für Discogs.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SoundSecret { get; set; }
    [JsonIgnore]
    public string SoundToken { get => Secret.Open(SoundSecret); set => SoundSecret = Secret.Close(value.Trim()); }
    public int Id3Version { get; set; } = 3;

    // Cover
    public bool DownloadCover { get; set; } = true;
    public bool SaveCoverFile { get; set; } = true;
    /// <summary>Ein Name oder mehrere, durch Komma getrennt. Manche Player suchen „cover“, andere „folder“.</summary>
    public string CoverFileName { get; set; } = "cover, folder";

    [JsonIgnore]
    public IReadOnlyList<string> CoverFileNames => CoverFileName.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(n => NameTemplate.Clean(n, this)).Where(n => n != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    /// <summary>250, 500, 1200 oder 0 für die Originalgröße.</summary>
    public int CoverSize { get; set; } = 1200;
    /// <summary>Bluesound empfiehlt höchstens 600 KB, sonst fehlen dort manche Cover.</summary>
    public bool LimitCoverFile { get; set; } = true;
    public const int MaxCoverBytes = 600_000;
    public bool EmbedCover { get; set; } = true;

    // Vergleich mit anderen Kopien
    public bool CompareChecksums { get; set; } = true;
    public string ChecksumServer { get; set; } = "https://db.cue.tools";

    // Alte Musik übernehmen
    public LossyImport LossyImport { get; set; } = LossyImport.Keep;
    public string FfmpegPath { get; set; } = "ffmpeg";
    /// <summary>Programm, das Ordner öffnet. Leer: der Explorer von Windows.</summary>
    public string FileManager { get; set; } = "";

    public PlayerSettings Player { get; set; } = new();

    // Sicherung der Sammlung auf einem anderen Datenträger
    public string BackupFolder { get; set; } = "";
    /// <summary>Beginnt erst nach der ersten Sicherung von Hand.</summary>
    public BackupRhythm BackupRhythm { get; set; } = BackupRhythm.Weekly;
    /// <summary>Am fälligen Tag frühestens ab dieser Stunde.</summary>
    public int BackupFromHour { get; set; }
    /// <summary>Letzte vollständige Sicherung, damit das Programm auch ohne Platte daran erinnern kann.</summary>
    public DateTime? LastBackup { get; set; }
    /// <summary>Musikordner eines Players, zum Beispiel des Bluesound Vault.</summary>
    public string PlayerFolder { get; set; } = "";

    public AlbumOrder AlbumOrder { get; set; }
    public CollectionView CollectionView { get; set; }
    /// <summary>Bereiche, in denen links die Komponisten statt der Interpreten stehen. Leer steht für alle Bereiche zusammen.</summary>
    public List<string> ComposerAreas { get; set; } = [];

    // Schreibweisen
    /// <summary>So oft wird die Sammlung geprüft.</summary>
    public SpellingRhythm SpellingRhythm { get; set; } = SpellingRhythm.Weekly;
    public DateTime? LastSpellingCheck { get; set; }
    public bool SpellingCheckDue(DateTime now) => SpellingRhythm != SpellingRhythm.Off && (LastSpellingCheck is not { } last || last > now || now >= SpellingRhythm switch
    {
        SpellingRhythm.Daily => last.AddDays(1), SpellingRhythm.Weekly => last.AddDays(7), _ => last.AddMonths(1),
    });
    /// <summary>Beim Angleichen auch Dateien und Ordner nach dem Muster umbenennen.</summary>
    public bool SpellingRename { get; set; }

    // Auf Stick oder Gerät kopieren
    /// <summary>Dorthin ging zuletzt Musik für unterwegs.</summary>
    public string DeviceFolder { get; set; } = "";
    /// <summary>Alles als MP3, sonst so, wie es in der Sammlung liegt.</summary>
    public bool DeviceMp3 { get; set; } = true;

    // Doppelte in der Sammlung
    /// <summary>Auch Lieder als doppelt zeigen, die auf mehreren Alben liegen, etwa auf einem Best-of.</summary>
    public bool DuplicateSongs { get; set; }
    /// <summary>Dorthin kamen zuletzt aussortierte Fassungen.</summary>
    public string DuplicateFolder { get; set; } = "";

    /// <summary>Kürzel aus <see cref="Texts.Languages"/>. Leer: wie Windows.</summary>
    public string Language { get; set; } = "";

    // Updates
    /// <summary>Beim Start nachsehen, ob es eine neue Version dieses Programms gibt.</summary>
    public bool CheckForUpdates { get; set; } = true;

    // Laufwerk
    /// <summary>Leer: alle Laufwerke überwachen. Sonst zum Beispiel "D:".</summary>
    public string Drive { get; set; } = "";
    public bool WatchDrives { get; set; } = true;
    /// <summary>Speichert ohne Klick, sobald die Titeldaten sicher sind. Sonst fragt das Programm nach.</summary>
    public bool AutoStart { get; set; } = true;
    /// <summary>Speichert auch CDs ohne Titeldaten sofort, zum späteren Taggen.</summary>
    public bool AutoSaveUnknown { get; set; }
    /// <summary>Jede CD ohne Rückfrage lesen und auswerfen. Unklares kommt auf die Liste zum Nacharbeiten.</summary>
    public bool BatchMode { get; set; }
    public bool PlaySound { get; set; } = true;
    public bool EjectWhenDone { get; set; } = true;
    /// <summary>Musikvideos im Datenteil von Musik-CDs: gar nicht, im Original, als MP4 oder beides speichern.</summary>
    public VideoMode Videos { get; set; } = VideoMode.Both;
    /// <summary>Die zuletzt gelesene CD bleibt nach dem Auswerfen zu sehen, bis eine neue eingelegt wird.</summary>
    public bool KeepLastDisc { get; set; } = true;
    public ReadMode ReadMode { get; set; } = ReadMode.Secure;
    public int ReadRetries { get; set; } = 10;
    /// <summary>Fertige FLAC-Dateien zurücklesen und mit dem Gelesenen vergleichen.</summary>
    public bool VerifyFiles { get; set; } = true;
    public int ReadOffsetSamples { get; set; }
    /// <summary>Lesegeschwindigkeit als Vielfaches, 0 für die höchste.</summary>
    public int ReadSpeed { get; set; }

    [JsonIgnore]
    public string EffectiveTargetFolder => TargetFolder.Trim() != ""
        ? Environment.ExpandEnvironmentVariables(TargetFolder.Trim())
        : Folders.Pick(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "PhonoCrate", "CD-Ripper");

    [JsonIgnore]
    public string EffectiveCollectionFolder => (CollectionFolder ?? "").Trim() is { Length: > 0 } own ? Environment.ExpandEnvironmentVariables(own.Trim('"')) : EffectiveTargetFolder;

    /// <summary>Die gerippten CDs liegen nicht schon in der Sammlung, sondern müssen übernommen werden.</summary>
    [JsonIgnore]
    public bool HasOwnCollection => !Normal(EffectiveCollectionFolder).Equals(Normal(EffectiveTargetFolder), StringComparison.OrdinalIgnoreCase);

    private static string Normal(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
    private static bool IsBelow(string path, string folder) =>
        Normal(path).StartsWith(Normal(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Prüft die beiden Ordner. Lägen sie ineinander, zählte jede CD doppelt.</summary>
    /// <returns>Das Problem oder ein leerer Text.</returns>
    public string CheckFolders()
    {
        try
        {
            return IsBelow(EffectiveCollectionFolder, EffectiveTargetFolder) || IsBelow(EffectiveTargetFolder, EffectiveCollectionFolder)
                ? T("Der Ordner der Sammlung und der Ordner für gerippte CDs dürfen nicht ineinander liegen.") : "";
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or IOException) { return T($"Der Ordner ist ungültig: {e.Message}"); }
    }

    /// <summary>Der Ordner der Datenbank. Ohne eigene Angabe ist es der Ordner der Einstellungen.</summary>
    public string EffectiveDatabaseFolder(string home) => DatabaseFolder.Trim().Trim('"') is { Length: > 0 } own ? Environment.ExpandEnvironmentVariables(own) : home;

    /// <returns>Das Problem oder ein leerer Text.</returns>
    public string CheckDatabaseFolder() => Path.IsPathFullyQualified(EffectiveDatabaseFolder(Path.GetTempPath())) ? ""
        : T("Gib für die Datenbank einen vollständigen Ordner an, zum Beispiel „D:\\PhonoCrate“.");

    public bool IsInCollection(string path) => IsBelow(path, EffectiveCollectionFolder);
    public bool IsInTarget(string path) => IsBelow(path, EffectiveTargetFolder);

    /// <summary>Dieselben Einstellungen, aber mit der Sammlung als Zielordner.</summary>
    public Settings ForCollection()
    {
        var s = Clone();
        s.TargetFolder = EffectiveCollectionFolder;
        return s;
    }

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Neben der EXE, falls dort schon eine Datei liegt (portabel), sonst im Benutzerprofil.</summary>
    public static string DefaultPath
    {
        get
        {
            var portable = Path.Combine(AppContext.BaseDirectory, "einstellungen.json");
            return File.Exists(portable)
                ? portable
                : Path.Combine(Folders.Pick(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PhonoCrate", "CdRipper"), "einstellungen.json");
        }
    }

    public static Settings Load(string path)
    {
        if (!File.Exists(path)) return new Settings();
        var json = File.ReadAllText(path);
        var s = JsonSerializer.Deserialize<Settings>(json, Json) ?? new Settings();
        using (var doc = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }))
            if (!doc.RootElement.TryGetProperty("Version", out _)) { s.Migrate(); s.Version = 0; }
        // Bis 0.4.0 gab es nur einen Covernamen.
        if (s.Version < 3 && s.CoverFileName == "cover") s.CoverFileName = new Settings().CoverFileName;
        s.Version = new Settings().Version;
        (s.TargetFolder, s.CollectionFolder, s.FfmpegPath) = (Folders.Current(s.TargetFolder ?? ""), Folders.Current(s.CollectionFolder ?? ""), Folders.Current(s.FfmpegPath ?? ""));
        (s.DatabaseFolder, s.DatabaseCurrent) = (Folders.Current(s.DatabaseFolder ?? ""), Folders.Current(s.DatabaseCurrent ?? ""));
        s.Normalize();
        return s;
    }

    /// <summary>Ersetzt nur Muster, die genau den früheren Voreinstellungen entsprechen. Eigene bleiben, wie sie sind.</summary>
    private void Migrate()
    {
        var fresh = new Settings();
        if (FolderPattern is "{albumkuenstler}/{jahr} - {album}/{cdordner}" or "{albumkuenstler}/{jahr} - {album}")
            (FolderPattern, Migrated) = (fresh.FolderPattern, true);
        // Mit eigenen CD-Unterordnern bleibt {nr} richtig.
        if (!FolderPattern.Contains("{cdordner}"))
        {
            if (FilePattern == "{nr} - {titel}") (FilePattern, Migrated) = (fresh.FilePattern, true);
            if (CompilationFilePattern == "{nr} - {kuenstler} - {titel}") (CompilationFilePattern, Migrated) = (fresh.CompilationFilePattern, true);
        }
        // GnuDB war ausgeschaltet voreingestellt und fragt ohne E-Mail-Adresse ohnehin nicht.
        UseGnuDb = true;
    }

    private static readonly Lock Replacing = new();
    private static readonly Dictionary<string, long> Written = [];
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> InUse = new();
    private static long _drawn;
    /// <summary>Nur für Tests: steht vor jedem Schreiben und darf hängen.</summary>
    public static Action<string>? Before;

    public void Save(string path) => Snapshot(path)();

    /// <summary>Hält den jetzigen Stand fest und liefert das Schreiben dazu, das auch in einem anderen Faden laufen darf. Ein älterer Stand überschreibt nie einen neueren.</summary>
    public Action Snapshot(string path)
    {
        Normalize();
        var (text, number) = (JsonSerializer.Serialize(this, Json), Interlocked.Increment(ref _drawn));
        return () =>
        {
            // Hängt schon ein Schreibversuch an seiner Datei, bekommt der nächste eine andere.
            var temp = new[] { ".neu", ".neu2", ".neu3" }.Select(end => path + end).FirstOrDefault(p => InUse.TryAdd(p, true)) ?? throw new IOException(T("Das Laufwerk antwortet nicht."));
            Patience.Run(temp, () =>
            {
                try
                {
                    Before?.Invoke(temp);
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                    SafeFile.Flush(temp, text);
                    if (!Replacing.TryEnter(1500)) throw new IOException(T("Das Laufwerk antwortet nicht."));
                    try
                    {
                        if (number < Written.GetValueOrDefault(path)) { File.Delete(temp); return; }
                        File.Move(temp, path, true);
                        Written[path] = number;
                    }
                    finally { Replacing.Exit(); }
                }
                finally { InUse.TryRemove(temp, out _); }
            });
        };
    }

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this, Json), Json)!;

    /// <summary>Bringt von Hand eingetragene Werte in den erlaubten Bereich.</summary>
    public void Normalize()
    {
        FlacCompression = Math.Clamp(FlacCompression, 0, 8);
        Mp3VbrQuality = Math.Clamp(Mp3VbrQuality, 0, 9);
        Mp3Bitrate = Encoder.Bitrates.MinBy(b => Math.Abs(b - Mp3Bitrate));
        Id3Version = Id3Version == 4 ? 4 : 3;
        if (string.IsNullOrWhiteSpace(VariousName)) VariousName = Sampler.Default;
        if (!Enum.IsDefined(SpellingRhythm)) SpellingRhythm = SpellingRhythm.Weekly;
        if (!Enum.IsDefined(Videos)) Videos = VideoMode.Both;
        if (!Enum.IsDefined(AlbumOrder)) AlbumOrder = AlbumOrder.Artist;
        if (!Enum.IsDefined(CollectionView)) CollectionView = CollectionView.People;
        ComposerAreas = [.. (ComposerAreas ?? []).Where(a => a != null).Distinct()];
        CoverSize = CoverSize is 0 or 250 or 500 or 1200 ? CoverSize : 1200;
        BackupFromHour = Math.Clamp(BackupFromHour, 0, 23);
        ReadRetries = Math.Clamp(ReadRetries, 1, 100);
        ReadOffsetSamples = Math.Clamp(ReadOffsetSamples, -5880, 5880);
        ReadSpeed = Math.Clamp(ReadSpeed, 0, 72);
        if (string.IsNullOrWhiteSpace(FilePattern)) FilePattern = new Settings().FilePattern;
        AreaList = AreaSet.Complete(AreaList ?? []);
        foreach (var (id, old) in AreaPlaces ?? [])
            if (old != null && AreaList.FirstOrDefault(a => a.Id == id) is { } area) (area.Separate, area.FolderPattern, area.FilePattern) = (old.Separate, old.FolderPattern ?? "", old.FilePattern ?? "");
        AreaPlaces = null;
        MovedAreas ??= [];
        (Player ??= new()).Normalize();
        if (string.IsNullOrWhiteSpace(CompilationFilePattern)) CompilationFilePattern = FilePattern;
        if (string.IsNullOrWhiteSpace(FfmpegPath)) FfmpegPath = FfmpegTool.Automatic;
        if (CoverFileNames.Count == 0) CoverFileName = new Settings().CoverFileName;
    }
}
