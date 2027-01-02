using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>Eine alte Musikdatei mit dem, was in ihr steht. Die Datei selbst wird nie verändert.</summary>
public sealed class ImportTrack
{
    public required string Path { get; init; }
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public string AlbumArtist { get; init; } = "";
    /// <summary>Unter diesem Künstler wird ein loser Titel abgelegt, ohne Gäste.</summary>
    internal string MainArtist => AlbumArtist != "" ? AlbumArtist : Importer.WithoutGuests(Artist);
    public string Album { get; init; } = "";
    public string Year { get; init; } = "";
    public string Genre { get; init; } = "";
    public string Composer { get; init; } = "";
    public string Narrator { get; init; } = "";
    /// <summary>Der Bereich, den dieses Programm früher in die Datei geschrieben hat.</summary>
    public Area? Area { get; init; }
    public string? ReleaseId { get; init; }
    public string? RecordingId { get; init; }
    public int Number { get; set; }
    public int Disc { get; set; }
    public int DiscCount { get; init; }
    public TimeSpan Length { get; init; }
    public int Bitrate { get; init; }
    public long Size { get; init; }
    public bool HasPicture { get; init; }
    /// <summary>Nur bei FLAC: genaue Länge und die Prüfsumme der Audiodaten, die der Encoder abgelegt hat.</summary>
    public FlacInfo? Flac { get; init; }
    public bool Lossless { get; init; }
    public int Bits { get; init; }
    public Quality? Quality { get; set; }
    /// <summary>Länge in CD-Sektoren, wenn die Datei eine genaue Kopie von einer CD sein kann.</summary>
    public int? Sectors { get; init; }
    public string TargetExtension { get; set; } = "";
    public string Extension => System.IO.Path.GetExtension(Path).ToLowerInvariant();
    public bool Convert => Extension != TargetExtension;
    /// <summary>Künftiger Pfad unterhalb des Zielordners, mit Endung.</summary>
    public string Target { get; set; } = "";
}

public sealed record FlacInfo(int SampleRate, int Channels, int Bits, long Samples, string Md5)
{
    public bool IsCdAudio => SampleRate == 44100 && Channels == 2 && Bits == 16 && Samples > 0 && Samples % 588 == 0;

    public static FlacInfo? Read(string path)
    {
        using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var head = new byte[10];
        if (f.ReadAtLeast(head, 10, false) < 10) return null;
        // Manche Programme stellen fälschlich ein ID3-Tag voran.
        var start = head.AsSpan().StartsWith("ID3"u8) ? 10 + (head[6] << 21 | head[7] << 14 | head[8] << 7 | head[9]) : 0;
        f.Position = start;
        var b = new byte[42];
        if (f.ReadAtLeast(b, 42, false) < 42 || !b.AsSpan().StartsWith("fLaC"u8)) return null;
        var d = b.AsSpan(8);
        var rate = d[10] << 12 | d[11] << 4 | d[12] >> 4;
        var samples = (long)(d[13] & 0x0F) << 32 | (uint)(d[14] << 24 | d[15] << 16 | d[16] << 8 | d[17]);
        var md5 = Convert.ToHexString(d.Slice(18, 16));
        return new(rate, (d[12] >> 1 & 7) + 1, ((d[12] & 1) << 4 | d[13] >> 4) + 1, samples, md5.All(c => c == '0') ? "" : md5);
    }
}

public enum ImportState { Ready, Unclear, Duplicate, Better, Copied, Failed, NeedsConverter }

/// <summary>Titel, die zusammen eine CD ergeben, entweder alle verlustfrei oder alle verlustbehaftet.</summary>
public sealed class ImportAlbum
{
    public required string Folder { get; init; }
    public required bool Lossless { get; init; }
    public required List<ImportTrack> Tracks { get; init; }
    public required AlbumInfo Album { get; set; }
    public required Toc Toc { get; set; }
    /// <summary>Die Titellängen stimmen nur ungefähr, etwa bei MP3. Zum Erkennen der CD reicht das nicht.</summary>
    public bool Approximate { get; set; }
    /// <summary>cd-info.json im alten Ordner, falls dieses Programm das Album schon einmal gespeichert hat.</summary>
    public string? RecordPath { get; init; }
    /// <summary>Titelnummern fehlten oder waren doppelt und sind nur durchgezählt.</summary>
    public bool Renumbered { get; init; }
    /// <summary>Lose Titel eines Künstlers, die zu keinem Album gehören.</summary>
    public bool Loose { get; init; }
    public ImportState State { get; set; }
    public string Note { get; set; } = "";
    public bool Selected { get; set; }
    /// <summary>Die vorhandenen Titel, die diese besseren Dateien ersetzen.</summary>
    public Replacement? Replaces { get; internal set; }
    /// <summary>Qualität der Titel, die es in der Sammlung schon gibt.</summary>
    public Quality? Existing { get; internal set; }
    /// <summary>Rat zu einem Album, das es schon gibt, sonst leer.</summary>
    public string Advice { get; internal set; } = "";
    public Quality? Quality => Quality.OfAlbum(Tracks.Select(t => t.Quality).OfType<Quality>());
    /// <summary>Wird nur ein Teil der Titel ersetzt, wird auch nur der kopiert.</summary>
    internal IEnumerable<ImportTrack> ToCopy => Replaces == null ? Tracks : Tracks.Where(t => Replaces.Tracks.ContainsKey(t.Number));

    /// <summary>Zum Beispiel "FLAC" oder "M4A wird zu MP3".</summary>
    public string Formats
    {
        get
        {
            static string Names(IEnumerable<string> e) => string.Join(T(" und "), e.Distinct().Order().Select(x => x[1..].ToUpperInvariant()));
            var (from, to) = (Names(Tracks.Select(t => t.Extension)), Names(Tracks.Select(t => t.TargetExtension)));
            return from == to ? from : T($"{from} wird zu {to}");
        }
    }
    public long Size => ToCopy.Sum(t => t.Size);
    public string TargetFolder => Replaces?.Item.Folder ?? Path.GetDirectoryName(Tracks[0].Target) ?? "";
    /// <summary>Nummern zwischen 1 und der höchsten, zu denen es keine Datei gibt.</summary>
    public List<int> Missing => Loose ? [] : Enumerable.Range(1, Tracks.Max(t => t.Number)).Except(Tracks.Select(t => t.Number)).ToList();
    internal string Name => $"{Key(Album.Artist)}|{Key(Album.Title)}|{Album.DiscNumber}";
    internal bool SameTracks(IReadOnlySet<int> numbers) => numbers.SetEquals(Tracks.Select(t => t.Number));
    internal string AudioKey => Tracks.All(t => t.Flac is { Md5: not "" }) ? string.Join(',', Tracks.Select(t => t.Flac!.Md5)) : "";

    internal static string Key(string text)
    {
        var key = new string(text.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return key != "" ? key : text.Trim();
    }
}

public sealed class ImportPlan
{
    public List<ImportAlbum> Albums { get; } = [];
    /// <summary>Titel mit Künstler und Namen, aber ohne Platz in einem Album.</summary>
    internal List<ImportTrack> Loose { get; } = [];
    /// <summary>Dateien, die nicht lesbar waren, mit Begründung.</summary>
    public List<(string Path, string Reason)> Unreadable { get; } = [];
    /// <summary>Musik in Formaten, die das Programm nicht übernehmen kann, je Endung.</summary>
    public SortedDictionary<string, int> OtherFormats { get; } = [];
}

/// <summary>Erfasst alte Musikordner, gleicht sie an die eigenen Muster an und kopiert sie geprüft in die Sammlung.</summary>
public sealed partial class Importer(OnlineData online, Settings settings)
{
    private static readonly string[] Images = [".jpg", ".jpeg", ".png", ".gif"];
    /// <summary>Bringt die Angaben eines Albums in die festgelegte Schreibweise.</summary>
    public Func<AlbumInfo, AlbumInfo>? Fix { get; init; }
    /// <summary>Stellt den alten Stand her, wenn das Ersetzen einzelner Titel unterbrochen wird.</summary>
    public RenameJournal? Journal { get; init; }

    /// <summary>Hierhin kommen in der Sammlung die Dateien, die eine bessere Fassung ersetzt hat, nach Datum.</summary>
    public const string ReplacedFolder = "PhonoCrate-Ersetzt";
    internal const string StagingPrefix = ".cdripper-import-";

    /// <summary>Hier liegen die Listen, welche alte Datei wohin kopiert wurde.</summary>
    public static string LogFolder(string root)
    {
        // Auf einem Netzlaufwerk kann das Umbenennen scheitern, dann geht es im alten Ordner weiter.
        try { Folders.Rename(Path.Combine(root, "CD-Ripper-Protokolle"), Path.Combine(root, "PhonoCrate-Protokolle")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return Folders.Pick(root, "PhonoCrate-Protokolle", "CD-Ripper-Protokolle");
    }

    [GeneratedRegex(@"^\s*(\d{1,3})(?=\D|$)[\s._-]*")] private static partial Regex LeadingNumber();
    [GeneratedRegex(@"^(?:cd|disc|disk)[\s._-]*(\d{1,2})$", RegexOptions.IgnoreCase)] private static partial Regex DiscFolder();

    // Platzhalter, die Ripper bei unbekannten CDs eintragen, zählen als fehlende Angabe.
    [GeneratedRegex(@"^(unbekannter? künstler|unbekannter? interpret|unknown( artist)?|<?unknown>?)$", RegexOptions.IgnoreCase)] private static partial Regex UnknownArtist();
    [GeneratedRegex(@"^(unbekanntes album|unknown( album| disc| title)?|<unknown>|no album)\b.*$", RegexOptions.IgnoreCase)] private static partial Regex UnknownAlbum();
    [GeneratedRegex(@"^(titel|track|audio ?track|spur|unknown|unbekannt)[\s_-]*\d*$", RegexOptions.IgnoreCase)] private static partial Regex UnknownTitle();

    [GeneratedRegex(@"\s+[\(\[]?(feat\.?|ft\.?|featuring)\s.*$", RegexOptions.IgnoreCase)] private static partial Regex Guests();

    internal static string WithoutGuests(string artist) => Guests().Replace(artist, "") is { Length: > 0 } main ? main : artist;
    public static string LooseTitle => T("Einzeltitel");
    public static bool IsLoose(string title) => Texts.StartsWith(title, "Einzeltitel");

    private readonly Lazy<Converter?> _converter = new(() => FfmpegTool.Find(settings.FfmpegPath) is { } path ? new Converter(path) : null);
    private Converter? Converter => _converter.Value;
    /// <summary>Alles aus den gewählten Ordnern gehört in diesen Bereich. Null: Das Programm erkennt ihn selbst.</summary>
    public Area? AllArea { get; init; }
    public string Root => Path.GetFullPath(settings.EffectiveTargetFolder);

    // ---- Bestandsaufnahme ----

    /// <summary>Liest nur. Das Ergebnis zeigt, was beim Kopieren passieren würde.</summary>
    public async Task<ImportPlan> ScanAsync(IReadOnlyList<string> sources, Collection collection, bool fillOnline, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var plan = new ImportPlan();
        await Task.Run(() => ReadAll(sources, plan, progress, ct), ct);
        if (fillOnline) await FillAsync(plan, progress, ct);
        await SortLooseAsync(plan, fillOnline, progress, ct);
        // Festgelegte Schreibweisen gelten auch für Neues.
        if (Fix != null) foreach (var a in plan.Albums) a.Album = Fix(a.Album);
        await Task.Run(() => Decide(plan, collection), ct);
        return plan;
    }

    private void ReadAll(IReadOnlyList<string> sources, ImportPlan plan, IProgress<string>? progress, CancellationToken ct)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var files = new List<string>();
        var managed = new Dictionary<string, bool>();
        foreach (var source in sources)
        {
            if (!Directory.Exists(source)) throw new DirectoryNotFoundException(T($"Der Ordner {source} ist nicht erreichbar."));
            foreach (var file in Directory.EnumerateFiles(source, "*", options))
            {
                ct.ThrowIfCancellationRequested();
                var ext = Path.GetExtension(file).ToLowerInvariant();
                var folder = Path.GetDirectoryName(file)!;
                if (AudioFormats.Unsupported.Contains(ext)) plan.OtherFormats[ext] = plan.OtherFormats.GetValueOrDefault(ext) + 1;
                if (!AudioFormats.Readable.Contains(ext) || folder.Contains(StagingPrefix)) continue;
                // Was schon zur Sammlung gehört, ist keine alte Musik.
                if (!managed.TryGetValue(folder, out var skip)) managed[folder] = skip = IsBelow(folder, Root) && AlbumRecord.FindIn(folder).Length > 0;
                if (!skip) files.Add(file);
                if (files.Count % 200 == 0) progress?.Report(T($"{files.Count} Musikdateien gefunden …"));
            }
        }

        var read = new ConcurrentBag<ImportTrack>();
        var failed = new ConcurrentBag<(string, string)>();
        var done = 0;
        Parallel.ForEach(files.Distinct(StringComparer.OrdinalIgnoreCase), new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, file =>
        {
            try { read.Add(ReadTrack(file)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException
                                          or ArgumentException or IndexOutOfRangeException or OverflowException or NullReferenceException) { failed.Add((file, e.Message)); }
            var n = Interlocked.Increment(ref done);
            if (n % 20 == 0) progress?.Report(T($"{n} von {files.Count} Dateien gelesen …"));
        });
        plan.Unreadable.AddRange(failed.OrderBy(f => f.Item1));

        foreach (var folder in read.GroupBy(t => Path.GetDirectoryName(t.Path)!).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            var rest = folder.OrderBy(t => t.Path, StringComparer.OrdinalIgnoreCase).ToList();
            foreach (var t in rest) t.TargetExtension = AudioFormats.TargetFor(t.Extension, t.Lossless, settings.LossyImport);
            foreach (var known in FromRecords(folder.Key, rest))
            {
                if (AllArea is { } area) { known.Album.OwnArea = area; settings.Areas().Agree(known.Album); }
                plan.Albums.Add(known);
            }
            plan.Albums.AddRange(Rejoin([.. Split(rest).Select(g => FromTags(folder.Key, g, AllArea))]));
        }
        SetDiscCounts(plan.Albums);
    }

    internal static bool IsBelow(string path, string root) =>
        (Path.GetFullPath(path) + Path.DirectorySeparatorChar).StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    private static ImportTrack ReadTrack(string path) => Tagger.Read(path, TagLib.ReadStyle.Average, file => ReadTrack(path, file));

    private static ImportTrack ReadTrack(string path, TagLib.File file)
    {
        var extension = Path.GetExtension(path).ToLowerInvariant();
        var tag = file.Tag;
        var properties = file.Properties ?? throw new IOException(T("Die Datei enthält keine lesbare Musik."));
        static string Clean(string? s, Regex? unknown = null) => (s ?? "").Replace('\0', ' ').Trim() is var x && unknown?.IsMatch(x) == true ? "" : x;
        var info = extension == ".flac" ? FlacInfo.Read(path) : null;
        var lossless = AudioFormats.IsLossless(extension, string.Join(' ', properties.Codecs.Where(c => c != null).Select(c => c.Description)));
        var bits = info?.Bits ?? properties.BitsPerSample;
        var length = info is { SampleRate: > 0, Samples: > 0 } ? TimeSpan.FromSeconds(info.Samples / (double)info.SampleRate) : extension == ".wv" ? properties.Duration - TimeSpan.FromSeconds(0.5) // TagLib rundet bei WavPack um eine halbe Sekunde auf.
            : properties.Duration;
        var title = Clean(tag.Title, UnknownTitle());
        var number = (int)tag.Track;
        var artist = Clean(string.Join(", ", tag.Performers), UnknownArtist());
        var (nameNumber, nameArtist, nameTitle) = FromFileName(Path.GetFileNameWithoutExtension(path));
        if (number == 0) number = nameNumber;
        // Alte MP3 und WAV haben oft keine Tags, aber sprechende Namen.
        if (artist == "" && (title == "" || ImportAlbum.Key(nameTitle).StartsWith(ImportAlbum.Key(title)))) artist = Clean(nameArtist, UnknownArtist());
        if (title == "")
            title = Clean(nameArtist == "" || ImportAlbum.Key(nameArtist) == ImportAlbum.Key(artist) ? nameTitle : $"{nameArtist} - {nameTitle}", UnknownTitle());
        var album = Clean(tag.Album, UnknownAlbum());
        // Eine M4B-Datei ohne Album ist meist ein ganzes Buch. Mehrere davon in einem Ordner gehören nicht zusammen.
        if (extension == ".m4b" && album == "") album = title;
        return new ImportTrack
        {
            Path = path, Title = title, Number = number, Disc = (int)tag.Disc, DiscCount = (int)tag.DiscCount,
            Artist = artist, AlbumArtist = Clean(string.Join(", ", tag.AlbumArtists), UnknownArtist()), Album = album,
            Year = tag.Year is >= 1000 and <= 9999 ? tag.Year.ToString() : "", Genre = string.Join("; ", tag.Genres.Select(g => Clean(g)).Where(g => g != "").Distinct()), Composer = Clean(tag.FirstComposer), Narrator = Clean(Tagger.ReadText(file, Narrator.TagName)), Area = Tagger.ReadArea(file),
            ReleaseId = Guid.TryParse(tag.MusicBrainzReleaseId, out _) ? tag.MusicBrainzReleaseId : null,
            RecordingId = Guid.TryParse(tag.MusicBrainzTrackId, out _) ? tag.MusicBrainzTrackId : null,
            Length = length, Lossless = lossless, Bits = bits, Sectors = info != null ? info.IsCdAudio ? (int)(info.Samples / 588) : null : lossless ? CdSectors(properties, length) : null,
            Bitrate = properties.AudioBitrate, Size = new FileInfo(path).Length, HasPicture = tag.Pictures.Length > 0, Flac = info,
            Quality = info != null ? new("FLAC", true, 0, info.SampleRate, info.Bits, info.Channels, false) : Quality.From(extension, properties),
        };
    }

    /// <summary>Versteht „01 Titel“, „01 - Künstler - Titel“ und „Künstler - Titel“.</summary>
    public static (int Number, string Artist, string Title) FromFileName(string name)
    {
        if (!name.Contains(' ')) name = name.Replace('_', ' ');
        var number = 0;
        if (LeadingNumber().Match(name) is { Success: true } m)
        {
            var value = int.Parse(m.Groups[1].Value);
            // „50 Cent - In da Club“ oder „99 Luftballons“ beginnen nicht mit einer Titelnummer.
            var clear = m.Value.Trim().Length > m.Groups[1].Length || m.Length == name.Length;
            if (clear || (m.Groups[1].Length > 1 || !name.Contains(" - ")) && value % 100 is > 0 and <= 30) (number, name) = (value, name[m.Length..]);
        }
        return name.Split(" - ", StringSplitOptions.TrimEntries) is [{ Length: > 0 } artist, { Length: > 0 } title] ? (number, artist, title) : (number, "", name.Trim());
    }

    /// <summary>Außer bei FLAC ist die Länge nur auf die Millisekunde bekannt. Ein CD-Sektor dauert 13, das reicht.</summary>
    private static int? CdSectors(TagLib.Properties p, TimeSpan length)
    {
        if (p.AudioSampleRate != 44100 || p.AudioChannels != 2 || p.BitsPerSample is not (0 or 16)) return null;
        var sectors = Math.Round(length.TotalSeconds * 75);
        return sectors > 0 && Math.Abs(length.TotalSeconds - sectors / 75) < 0.0015 ? (int)sectors : null;
    }

    /// <summary>Alben, die dieses Programm schon einmal gespeichert hat, sind durch ihre cd-info.json vollständig beschrieben.</summary>
    private static IEnumerable<ImportAlbum> FromRecords(string folder, List<ImportTrack> rest)
    {
        foreach (var path in AlbumRecord.FindIn(folder))
        {
            AlbumRecord record;
            try { record = AlbumRecord.Load(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException) { continue; }
            foreach (var ext in AudioFormats.Stored)
            {
                var tracks = new List<ImportTrack>();
                foreach (var t in record.Tracks)
                    if (rest.FirstOrDefault(x => x.Extension == ext && t.Files.Contains(Path.GetFileName(x.Path), StringComparer.OrdinalIgnoreCase)) is { } found)
                    {
                        found.Number = t.Number;
                        if (found.Quality is { Lossless: true } q) found.Quality = q with { Confirmed = t is { Confirmed: > 0, Unsure: false } };
                        tracks.Add(found);
                        rest.Remove(found);
                    }
                if (tracks.Count > 0)
                    yield return new ImportAlbum { Folder = folder, Lossless = tracks[0].Lossless, Tracks = tracks, Album = record.Album, Toc = record.Toc, Approximate = record.Approximate, RecordPath = path,
                        State = record.Album.IsUnknown ? ImportState.Unclear : ImportState.Ready, Note = record.Album.IsUnknown ? T("Künstler und Titel fehlen") : "" };
            }
        }
    }

    /// <summary>Teilt einen Ordner in Alben und CDs auf, verlustfrei und verlustbehaftet getrennt.</summary>
    private static IEnumerable<List<ImportTrack>> Split(List<ImportTrack> tracks)
    {
        foreach (var g in tracks.GroupBy(t => (ImportAlbum.Key(t.Album), ImportAlbum.Key(t.AlbumArtist), t.Lossless)))
        {
            var group = g.ToList();
            // 101, 102, 201: Die CD-Nummer steckt in der Titelnummer.
            if (group.All(t => t.Number is > 100 and < 1000 && t.Number % 100 != 0 && (t.Disc == 0 || t.Disc == t.Number / 100)))
                foreach (var t in group) { t.Disc = t.Number / 100; t.Number %= 100; }
            foreach (var disc in group.GroupBy(t => t.Disc))
            {
                var list = disc.ToList();
                if (Numbered(list)) { yield return list; continue; }
                // Dasselbe Album in zwei Formaten, oder zwei Alben mit gleichem Namen in einem Sammelordner.
                var byFormat = list.GroupBy(t => t.Extension).Select(a => a.ToList()).ToList();
                var byArtist = list.GroupBy(t => ImportAlbum.Key(t.Artist)).Select(a => a.ToList()).ToList();
                foreach (var a in byFormat.Count > 1 ? byFormat : byArtist.All(Numbered) ? byArtist : [list]) yield return a;
            }
        }
    }

    /// <summary>Fehlt nur manchen Dateien ein Tag, etwa der Künstler des Albums, zerfiele die CD in Teile. Gleicher Name und keine doppelte Nummer heißt: ein Album.</summary>
    private List<ImportAlbum> Rejoin(List<ImportAlbum> albums)
    {
        foreach (var g in albums.Where(a => a is { Renumbered: false, Album: { Artist: not "", Title: not "" } }).GroupBy(a => (a.Name, a.Lossless)).Where(g => g.Count() > 1).ToList())
        {
            var tracks = g.SelectMany(a => a.Tracks).ToList();
            if (!Numbered(tracks)) continue;
            var whole = FromTags(g.First().Folder, tracks, AllArea);
            if (whole.Name != g.Key.Name) continue;
            albums[albums.IndexOf(g.First())] = whole;
            albums.RemoveAll(g.Skip(1).Contains);
        }
        return albums;
    }

    /// <summary>„Teil 2“ kommt vor „Teil 10“.</summary>
    private static readonly Comparer<string> NaturalOrder = Comparer<string>.Create((a, b) => StringComparer.OrdinalIgnoreCase.Compare(Padded(a), Padded(b)));
    private static string Padded(string text) => Digits().Replace(text, m => m.Value.PadLeft(9, '0'));
    [GeneratedRegex(@"\d+")] private static partial Regex Digits();

    private static bool Numbered(List<ImportTrack> tracks) => tracks.All(t => t.Number > 0) && tracks.Select(t => t.Number).Distinct().Count() == tracks.Count;

    private ImportAlbum FromTags(string folder, List<ImportTrack> tracks, Area? area = null)
    {
        area ??= tracks.All(t => t.Extension == ".m4b") ? Area.Audiobook : tracks.Select(t => t.Area).Distinct().ToList() is [{ } same] ? same : null;
        var book = (area ?? Areas.OfGenre(Most(tracks.Select(t => t.Genre)))) == Area.Audiobook;
        var problems = new List<string>();
        var renumbered = tracks.Any(t => t.Number == 0) || tracks.Select(t => t.Number).Distinct().Count() < tracks.Count;
        if (renumbered)
        {
            // Hörbücher sind oft nicht nummeriert, dann gilt die Reihenfolge der Dateinamen.
            if (!book) problems.Add(T("Titelnummern fehlen oder sind doppelt"));
            tracks = [.. tracks.OrderBy(t => t.Path, NaturalOrder)];
            for (var i = 0; i < tracks.Count; i++) tracks[i].Number = i + 1;
        }
        tracks = tracks.OrderBy(t => t.Number).ToList();
        var (title, number, count) = OnlineData.SplitDisc(Most(tracks.Select(t => t.Album)));
        if (book && title == "") title = tracks.Count == 1 && tracks[0].Title != "" ? tracks[0].Title : Path.GetFileName(folder);
        var disc = tracks[0].Disc;
        if (disc == 0) disc = number > 0 ? number : DiscFolder().Match(Path.GetFileName(folder)) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 1;
        disc = Math.Clamp(disc, 1, 99);

        var artist = Most(tracks.Select(t => t.AlbumArtist));
        if (artist == "")
        {
            artist = Most(tracks.Select(t => t.Artist));
            // Gastauftritte wie „X feat. Y“ machen aus einem Album keinen Sampler.
            if (artist != "" && tracks.Count(t => t.Artist.StartsWith(artist, StringComparison.OrdinalIgnoreCase)) * 2 < tracks.Count) artist = Sampler.Default;
        }
        artist = Sampler.Unify(artist, settings);

        if (artist == "") problems.Add(T("Künstler fehlt"));
        if (title == "") problems.Add(T("Album fehlt"));
        if (tracks.Any(t => t.Title == "")) problems.Add(T("Titelnamen fehlen"));
        var (toc, approximate) = MakeToc(tracks);
        var album = new ImportAlbum
        {
            Folder = folder, Lossless = tracks[0].Lossless, Tracks = tracks, Toc = toc, Approximate = approximate, Renumbered = renumbered,
            State = problems.Count > 0 ? ImportState.Unclear : ImportState.Ready, Note = string.Join(", ", problems),
            Album = new AlbumInfo
            {
                Artist = artist, Title = title, Year = Most(tracks.Select(t => t.Year)), Genre = Most(tracks.Select(t => t.Genre)), OwnArea = area, Composer = Most(tracks.Select(t => t.Composer)) is { Length: > 0 } composer ? composer : null,
                DiscNumber = disc, DiscCount = Math.Clamp(Math.Max(Math.Max(tracks.Max(t => t.DiscCount), count), disc), 1, 99),
                ReleaseId = tracks.Select(t => t.ReleaseId).Distinct().ToList() is [{ } id] ? id : null, Source = T("Tags der alten Dateien"),
                Tracks = tracks.Select(t => new TrackInfo { Number = t.Number, Title = t.Title, Artist = t.Artist != "" ? t.Artist : artist, RecordingId = t.RecordingId }).ToList(),
            },
        };
        // Bei Hörbüchern steht der Sprecher oft nur im Feld für den Komponisten.
        var (reader, writer) = (Most(tracks.Select(t => t.Narrator)), album.Album.Composer);
        if (reader != "") (album.Album.Narrator, album.Album.Composer) = (reader, writer == reader ? null : writer);
        else if ((AllArea ?? album.Album.Area) == Area.Audiobook && writer != null && writer != artist) (album.Album.Narrator, album.Album.Composer) = (writer, null);
        Narrator.Take(album.Album);
        // Wer den Bereich für alle festlegt, bekommt auch sein Genre.
        if (AllArea != null) settings.Areas().Agree(album.Album);
        return album;
    }

    private static string Most(IEnumerable<string> values) =>
        values.Where(v => v != "").GroupBy(v => v).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "";

    /// <summary>Aus den Längen vollständiger verlustfreier Kopien ergibt sich das Inhaltsverzeichnis der CD.</summary>
    internal static (Toc Toc, bool Approximate) MakeToc(IReadOnlyList<ImportTrack> tracks)
    {
        var complete = tracks.Select(t => t.Number).SequenceEqual(Enumerable.Range(1, tracks.Count));
        var exact = complete && tracks.Count <= 99 && tracks.All(t => t.Sectors != null);
        var position = 150;
        var entries = new List<TocTrack>();
        foreach (var t in tracks)
        {
            entries.Add(new TocTrack(t.Number, position, true));
            position += exact ? t.Sectors!.Value : Math.Max(1, (int)Math.Round(t.Length.TotalSeconds * 75));
        }
        return (new Toc(entries, position), !exact);
    }

    private static void SetDiscCounts(List<ImportAlbum> albums)
    {
        foreach (var set in albums.Where(a => a.Album.Title != "").GroupBy(a => (ImportAlbum.Key(a.Album.Artist), ImportAlbum.Key(a.Album.Title))))
        {
            var count = Math.Max(set.Max(a => a.Album.DiscCount), set.Max(a => a.Album.DiscNumber));
            foreach (var a in set) a.Album.DiscCount = count;
        }
    }

    // ---- Lücken füllen ----

    /// <summary>Fragt nur nach, wenn etwas fehlt. Vorhandene Angaben bleiben, wie sie sind.</summary>
    private async Task FillAsync(ImportPlan plan, IProgress<string>? progress, CancellationToken ct)
    {
        var open = plan.Albums.Where(a => (a.State == ImportState.Unclear || a.Album.Year == "") && a.Missing.Count == 0 && a.Tracks.Count is >= 3 and <= 99).ToList();
        for (var i = 0; i < open.Count; i++)
        {
            var a = open[i];
            progress?.Report(T($"Fehlende Angaben werden gesucht, Album {i + 1} von {open.Count} …"));
            var problems = new List<string>();
            var found = await online.FindAlbumsAsync(a.Toc, problems, ct);
            var old = a.Album;
            if (!OnlineData.IsCertain(found) && old.Artist != "" && old.Title != "" && !Sampler.Is(old.Artist) && old.Artist != Sampler.NameIn(settings))
                found = await online.SearchAsync(old.Artist, old.Title, a.Toc, problems, ct);
            if (!OnlineData.IsCertain(found)) continue;
            var hit = found[0];
            if (a.State == ImportState.Unclear)
            {
                // Passt nicht zu dem, was schon in den Dateien steht: lieber nachfragen als überschreiben.
                if (old.Title != "" && ImportAlbum.Key(old.Title) != ImportAlbum.Key(hit.Title)) { a.Note += T($". Im Internet gefunden: {hit.Artist} – {hit.Title}"); continue; }
                hit.Year = old.Year != "" ? old.Year : hit.Year;
                foreach (var t in hit.Tracks)
                    if (a.Tracks.First(x => x.Number == t.Number).Title is { Length: > 0 } title && !a.Renumbered) t.Title = title;
                a.Album = hit;
                a.State = ImportState.Ready;
                a.Note = T($"Fehlende Angaben ergänzt, Quelle {hit.Source}");
            }
            else if (ImportAlbum.Key(old.Title) == ImportAlbum.Key(hit.Title))
            {
                old.Year = hit.Year;
                old.ReleaseId ??= hit.ReleaseId;
                old.ReleaseGroupId ??= hit.ReleaseGroupId;
                if (hit.DiscCount > old.DiscCount) (old.DiscNumber, old.DiscCount) = (hit.DiscNumber, hit.DiscCount);
            }
        }
    }

    // ---- Lose Titel ----

    /// <summary>Ein Ordner voller einzelner Lieder ist kein Album. Jedes Lied kommt dorthin, wo es hingehört.</summary>
    private async Task SortLooseAsync(ImportPlan plan, bool search, IProgress<string>? progress, CancellationToken ct)
    {
        var open = plan.Albums.Where(a => a is { RecordPath: null, State: ImportState.Unclear, Album.IsAudiobook: false } && (a.Renumbered || a.Album.Title == "" && (a.Missing.Count > 0 || a.Tracks.Count < 5))).ToList();
        var total = open.Sum(a => a.Tracks.Count(t => t.Album != ""));
        var n = 0;
        foreach (var a in open)
        {
            var known = a.Tracks.Where(t => t.Title != "" && t.Artist != "").ToList();
            if (known.Count == 0) continue;
            plan.Albums.Remove(a);
            if (known.Count < a.Tracks.Count) plan.Albums.Add(FromTags(a.Folder, a.Tracks.Except(known).ToList()));
            var placed = new List<ImportTrack>();
            foreach (var t in known)
            {
                if (search && t.Album != "" && a.Renumbered)
                {
                    progress?.Report(T($"Titelnummern werden gesucht, {++n} von {total} …"));
                    if (await online.FindTrackAsync(t.MainArtist, t.Title, OnlineData.SplitDisc(t.Album).Title, t.Length, new List<string>(), ct) is { } found)
                    {
                        (t.Number, t.Disc) = (found.Number, found.Disc);
                        placed.Add(t);
                        continue;
                    }
                }
                plan.Loose.Add(t);
            }
            foreach (var album in placed.GroupBy(t => (ImportAlbum.Key(t.Album), ImportAlbum.Key(t.MainArtist), t.Disc)))
            {
                // Dasselbe Lied zweimal: Die bessere Fassung kommt ins Album, die andere fällt später als doppelt auf.
                var best = album.GroupBy(t => t.Number).Select(g => g.OrderByDescending(t => t.Bitrate).First()).ToList();
                plan.Loose.AddRange(album.Except(best));
                plan.Albums.Add(FromTags(a.Folder, best));
            }
        }
        SetDiscCounts(plan.Albums);
    }

    private sealed record Song(double Seconds, bool Lossless, string Where, CollectionItem? Item = null, int Number = 0);

    /// <summary>Lose Titel sammeln sich je Künstler in einem Album „Einzeltitel“. Was es schon gibt, zählt als doppelt.</summary>
    private List<ImportAlbum> DecideLoose(ImportPlan plan, Collection collection, HashSet<(string, int)> claimed)
    {
        var songs = new Dictionary<string, List<Song>>();
        static string SongKey(string artist, string title) => $"{ImportAlbum.Key(WithoutGuests(artist))}|{ImportAlbum.Key(title)}";
        void Add(string artist, string title, Song song)
        {
            var key = SongKey(artist, title);
            if (songs.TryGetValue(key, out var list)) list.Add(song); else songs[key] = [song];
        }
        foreach (var i in collection.Items)
        {
            var toc = i.Record.Toc;
            foreach (var t in toc.AudioTracks)
                if (i.Record.Tracks.First(x => x.Number == t.Number).Files is { Count: > 0 } files && i.Album.Tracks.FirstOrDefault(x => x.Number == t.Number) is { } info)
                    Add(info.Artist != "" ? info.Artist : i.Album.Artist, info.Title, new(toc.LengthOf(t).TotalSeconds, files.Any(f => f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)), i.Folder, i, t.Number));
        }
        foreach (var a in plan.Albums.Where(a => a.State == ImportState.Ready))
            foreach (var t in a.Tracks)
                if (a.Album.Tracks.FirstOrDefault(x => x.Number == t.Number) is { } info) Add(info.Artist != "" ? info.Artist : a.Album.Artist, info.Title, new(t.Length.TotalSeconds, t.Lossless, t.Path));

        var result = new List<ImportAlbum>();
        foreach (var group in plan.Loose.GroupBy(t => (ImportAlbum.Key(t.MainArtist), t.Lossless)).OrderByDescending(g => g.Key.Lossless))
        {
            var artist = Most(group.Select(t => t.MainArtist));
            var fresh = new List<ImportTrack>();
            var twice = new List<(ImportTrack Track, Song Same)>();
            foreach (var t in group.OrderByDescending(t => t.Bitrate))
                if (songs.GetValueOrDefault(SongKey(t.Artist, t.Title))?.FirstOrDefault(s => (s.Lossless || !t.Lossless || ReplacesLossy(s.Item)) && Math.Abs(s.Seconds - t.Length.TotalSeconds) <= 3) is { } same) twice.Add((t, same));
                else
                {
                    fresh.Add(t);
                    Add(t.Artist, t.Title, new(t.Length.TotalSeconds, t.Lossless, t.Path));
                }
            foreach (var (t, same) in twice)
            {
                t.Number = 1;
                var album = Make([t], artist, LooseTitle, ImportState.Duplicate, T($"Schon vorhanden: {same.Where}"));
                if (same.Item != null) Compare(album, same.Item, new Dictionary<int, int> { [1] = same.Number }, claimed);
                result.Add(album);
            }
            // Weitere Titel hängen sich an die an, die schon in der Sammlung stehen.
            var ordered = new Queue<ImportTrack>(fresh.OrderBy(t => t.Title, StringComparer.CurrentCultureIgnoreCase));
            for (var volume = 1; ordered.Count > 0; volume++)
            {
                var title = volume == 1 ? LooseTitle : $"{LooseTitle} {volume}";
                bool Here(AlbumInfo x) => ImportAlbum.Key(x.Artist) == ImportAlbum.Key(artist) && ImportAlbum.Key(x.Title) == ImportAlbum.Key(title);
                var last = collection.Items.Where(i => Here(i.Album)).SelectMany(i => i.Record.Tracks).Concat<object>(result.Where(a => a.State != ImportState.Duplicate && Here(a.Album)).SelectMany(a => a.Tracks))
                    .Select(x => x is RecordedTrack r ? r.Number : ((ImportTrack)x).Number).DefaultIfEmpty(0).Max();
                var tracks = new List<ImportTrack>();
                // Ein Inhaltsverzeichnis fasst höchstens 99 Titel.
                while (last < 99 && ordered.TryDequeue(out var t)) { t.Number = ++last; tracks.Add(t); }
                if (tracks.Count == 0) continue;
                var album = Make(tracks, artist, title, ImportState.Ready, tracks.Count == 1 ? T("Gehört zu keinem Album") : T("Gehören zu keinem Album"));
                if (Converter == null && tracks.Any(t => t.Convert)) album.State = ImportState.NeedsConverter;
                album.Selected = album.State == ImportState.Ready;
                result.Add(album);
            }
        }
        return result;

        static ImportAlbum Make(List<ImportTrack> tracks, string artist, string title, ImportState state, string note)
        {
            foreach (var t in tracks) t.Disc = 1;
            return new()
            {
                Folder = Path.GetDirectoryName(tracks[0].Path)!, Lossless = tracks[0].Lossless, Tracks = tracks, Toc = MakeToc(tracks).Toc, Approximate = true, Loose = true, State = state, Note = note,
                Album = new AlbumInfo
                {
                    Artist = artist, Title = title, Genre = Most(tracks.Select(t => t.Genre)), Source = T("Tags der alten Dateien"),
                    Tracks = tracks.Select(t => new TrackInfo { Number = t.Number, Title = t.Title, Artist = t.Artist, RecordingId = t.RecordingId }).ToList(),
                },
            };
        }
    }

    // ---- Doppelte und Zielnamen ----

    private sealed record Winner(IReadOnlySet<int> Tracks, string Where, Toc Toc, bool Approximate, AlbumInfo Album, CollectionItem? Item = null);

    private void Decide(ImportPlan plan, Collection collection)
    {
        // Je Album gewinnt eine verlustfreie und eine verlustbehaftete Fassung. Was schon in der Sammlung steht, hat Vorrang.
        var winners = new Dictionary<string, List<Winner>>();
        void Win(IEnumerable<string> keys, Winner entry)
        {
            foreach (var key in keys)
                if (winners.TryGetValue(key, out var list)) list.Add(entry); else winners[key] = [entry];
        }
        // Sind auch nur einzelne Titel nicht dabei, ist es kein Doppel, sondern eine Ergänzung oder andere Ausgabe.
        Winner? Better(IEnumerable<string> keys, ImportAlbum a) =>
            keys.SelectMany(k => winners.GetValueOrDefault(k) ?? []).FirstOrDefault(w => a.Tracks.All(t => w.Tracks.Contains(t.Number)));
        static IEnumerable<string> Keys(string name, bool lossless, string audio, string discId)
        {
            var quality = lossless ? "|verlustfrei" : "|verlustbehaftet";
            if (name != "") yield return name + quality;
            if (audio != "") yield return "audio|" + audio;
            if (discId != "") yield return discId + quality;
        }
        foreach (var i in collection.Items)
            foreach (var lossless in i.CompleteFormats.Select(f => f == ".flac").Distinct())
                Win(Keys($"{ImportAlbum.Key(i.Album.Artist)}|{ImportAlbum.Key(i.Album.Title)}|{i.Album.DiscNumber}", lossless, "", i.Record.Approximate ? "" : i.Record.MusicBrainzDiscId),
                    new(i.Record.Tracks.Where(t => t.IsAudio).Select(t => t.Number).ToHashSet(), i.Folder, i.Record.Toc, i.Record.Approximate, i.Album, i));

        // Bei gleicher Qualität gewinnt die Fassung, die nicht umgewandelt werden muss.
        var ranked = plan.Albums.OrderByDescending(a => a.Lossless).ThenBy(a => a.State == ImportState.Unclear).ThenBy(a => a.Missing.Count)
            .ThenByDescending(a => a.Tracks.Count).ThenByDescending(a => a.Tracks.Min(t => t.Lossless ? t.Bits : 0)).ThenBy(a => a.Tracks.Count(t => t.Convert))
            .ThenByDescending(a => a.Tracks.Average(t => t.Bitrate)).ToList();
        var claimed = new HashSet<(string, int)>();
        foreach (var a in ranked)
        {
            var name = a.State == ImportState.Unclear ? "" : a.Name;
            var discId = a.Approximate ? "" : a.Toc.MusicBrainzId;
            var keys = Keys(name, a.Lossless, a.AudioKey, discId).ToList();
            var better = Better(keys, a);
            // Eine verlustfreie Fassung ersetzt die schwächere in der Sammlung, statt daneben zu liegen.
            if (better == null && a.Lossless && Better(Keys(name, false, "", discId), a) is { Item: not null } lossy && ReplacesLossy(lossy.Item) && SameLengths(a, lossy.Item)) better = lossy;
            if (better != null)
            {
                (a.State, a.Note) = (ImportState.Duplicate, T($"Schon vorhanden: {better.Where}"));
                if (better.Item != null && SameLengths(a, better.Item)) Compare(a, better.Item, a.Tracks.ToDictionary(t => t.Number, t => t.Number), claimed);
                // Unter allen Namen und Kennungen dieses Albums gilt ab jetzt dieselbe Fassung als vorhanden.
                Win(keys, better);
                continue;
            }
            if (!a.Lossless && name != "" && Better([name + "|verlustfrei"], a) is { } flac)
            {
                // Neben FLAC ist nur MP3 als zweite Fassung vorgesehen, und auch das nur auf Wunsch.
                if (!settings.WriteMp3 || a.Tracks.Any(t => t.Extension != ".mp3")) { (a.State, a.Note) = (ImportState.Duplicate, T($"Als FLAC vorhanden: {flac.Where}")); if (flac.Item != null) Compare(a, flac.Item, a.Tracks.ToDictionary(t => t.Number, t => t.Number), claimed); continue; }
                // MP3 und FLAC derselben CD teilen sich Ordner, Namen und Kennung.
                if (a.SameTracks(flac.Tracks) && flac.Tracks.All(n => flac.Album.Tracks.Any(x => x.Number == n))) (a.Toc, a.Approximate, a.Album) = (flac.Toc, flac.Approximate, flac.Album);
            }
            if (name == "") a.Album = Unknown(a);
            Win(keys, new(a.Tracks.Select(t => t.Number).ToHashSet(), a.Folder, a.Toc, a.Approximate, a.Album));
            if (Converter == null && a.Tracks.Any(t => t.Convert)) { a.State = ImportState.NeedsConverter; continue; }
            a.Selected = a.State == ImportState.Ready;
            if (a.State == ImportState.Ready && a.Missing is { Count: > 0 } missing)
                a.Note = missing.Count > 12 ? T("Einzelne Titel eines Albums") : T($"Es fehlen die Titel {string.Join(", ", missing)}");
        }

        var loose = DecideLoose(plan, collection, claimed);
        plan.Albums.AddRange(loose);
        ranked.AddRange(loose);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in ranked.Where(a => a.State != ImportState.Duplicate && a.Replaces == null)) SetTargets(a, used);
        plan.Albums.Sort((x, y) => string.Compare(x.Album.Artist + "\n" + x.Album.Title + x.Album.DiscNumber.ToString("00") + (x.Lossless ? 0 : 1),
            y.Album.Artist + "\n" + y.Album.Title + y.Album.DiscNumber.ToString("00") + (y.Lossless ? 0 : 1), StringComparison.CurrentCultureIgnoreCase));
    }

    /// <summary>Wer zu FLAC auch MP3 haben möchte, behält das vorhandene MP3 daneben.</summary>
    private bool ReplacesLossy(CollectionItem? item) => item is { IsLossy: true } && !(settings.WriteMp3 && item.Formats.Contains(".mp3"));

    /// <summary>Andere Längen heißen: eine andere Ausgabe oder Aufnahme. Die darf nichts ersetzen.</summary>
    private static bool SameLengths(ImportAlbum a, CollectionItem item)
    {
        var toc = item.Record.Toc;
        return a.Tracks.All(t => toc.AudioTracks.FirstOrDefault(x => x.Number == t.Number) is { } there && Math.Abs(toc.LengthOf(there).TotalSeconds - t.Length.TotalSeconds) <= 3);
    }

    /// <summary>Stellt die Dateien denen in der Sammlung gegenüber und rät zum Ersetzen oder Behalten.</summary>
    /// <param name="numbers">Nummer in der Quelle und Nummer im vorhandenen Album.</param>
    /// <param name="claimed">Titel, für die schon eine andere bessere Fassung vorgesehen ist.</param>
    private void Compare(ImportAlbum a, CollectionItem item, Dictionary<int, int> numbers, HashSet<(string, int)> claimed)
    {
        a.Existing = Quality.OfAlbum(numbers.Values.Select(n => item.Qualities?.GetValueOrDefault(n)).OfType<Quality>());
        if (a.Existing == null || a.Quality == null) return;
        // Beim Umwandeln in ein Format mit Verlust ginge der Vorsprung wieder verloren.
        var better = a.Tracks.Where(t => t.Quality is { } q && (t.Lossless || !t.Convert) && item.Qualities!.GetValueOrDefault(numbers[t.Number]) is { } old && q.IsClearlyBetterThan(old))
            .ToDictionary(t => t.Number, t => numbers[t.Number]);
        if (better.Values.Any(n => claimed.Contains((item.RecordPath, n)))) { a.Advice = T("Aus einem anderen Ordner kommt schon eine bessere Fassung. Empfehlung: nicht kopieren."); return; }
        if (better.Count == 0) { a.Advice = T("Die Fassung in der Sammlung ist mindestens so gut. Empfehlung: nicht kopieren."); return; }
        foreach (var number in better.Values) claimed.Add((item.RecordPath, number));
        a.Replaces = new(item, better);
        if (!a.Loose) (a.Album, a.Toc, a.Approximate) = (item.Album, a.Approximate && !item.Record.Approximate ? item.Record.Toc : a.Toc, a.Approximate && item.Record.Approximate);
        a.Advice = better.Count == a.Tracks.Count ? T("Empfehlung: kopieren. Die bisherigen Dateien werden aufgehoben.") : T($"Empfehlung: die {better.Count} besseren Titel kopieren. Die bisherigen Dateien werden aufgehoben.");
        a.State = Converter == null && a.ToCopy.Any(t => t.Convert) ? ImportState.NeedsConverter : ImportState.Better;
        a.Selected = a.State == ImportState.Better;
        var folder = Path.GetRelativePath(Root, item.Folder);
        foreach (var t in a.ToCopy) t.Target = Path.Combine(folder, StemFor(item, numbers[t.Number]) + t.TargetExtension);
    }

    /// <summary>Die neue Datei heißt wie die alte, nur die Endung kann sich ändern.</summary>
    private static string StemFor(CollectionItem item, int number) => Path.GetFileNameWithoutExtension(item.Record.Tracks.First(t => t.Number == number).Files.First());

    /// <summary>Unvollständige Angaben werden nicht geraten. Beim Nacharbeiten wird das ganze Album neu gesucht.</summary>
    private static AlbumInfo Unknown(ImportAlbum a)
    {
        var album = AlbumInfo.Unknown(a.Toc);
        album.OwnArea = a.Album.OwnArea;
        foreach (var t in album.Tracks)
            if (a.Tracks.First(x => x.Number == t.Number).Title is { Length: > 0 } title) t.Title = title;
        return album;
    }

    private void SetTargets(ImportAlbum a, HashSet<string> used)
    {
        var paths = a.Tracks.Select(t => NameTemplate.BuildPath(settings, a.Album, a.Album.Tracks.First(x => x.Number == t.Number), t.TargetExtension[1..].ToUpperInvariant())).ToList();
        for (var n = 1; ; n++)
        {
            // Bei einem Namenskonflikt bekommt das ganze Album einen eigenen Ordner, damit sich nichts vermischt.
            var targets = paths.Select((p, i) =>
            {
                var (folder, file) = (Path.GetDirectoryName(p) ?? "", Path.GetFileName(p));
                if (n > 1) { if (folder != "") folder += $" ({n})"; else file += $" ({n})"; }
                return Path.Combine(folder, file) + a.Tracks[i].TargetExtension;
            }).ToList();
            var clash = targets.Any(t => used.Contains(t) || File.Exists(Path.Combine(Root, t)));
            if (clash && n < 100) continue;
            // Zwei gleich benannte Titel innerhalb des Albums.
            for (var i = 0; i < targets.Count; i++)
                for (var k = 2; !used.Add(targets[i]); k++) targets[i] = $"{paths[i]} ({k}){a.Tracks[i].TargetExtension}";
            for (var i = 0; i < targets.Count; i++) a.Tracks[i].Target = targets[i];
            return;
        }
    }

    // ---- Kopieren ----

    public sealed record Copied(ImportAlbum Album, string RecordPath, RipResult Result);

    /// <summary>
    /// Kopiert die gewählten Alben. Jedes Album entsteht zuerst in einem Zwischenordner und erscheint erst dann in der Sammlung,
    /// wenn alle Dateien geprüft sind. Die Quelle wird nur gelesen.
    /// </summary>
    public async Task CopyAsync(ImportPlan plan, Action<Copied> copied, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        var chosen = plan.Albums.Where(a => a is { Selected: true, State: ImportState.Ready or ImportState.Better or ImportState.Unclear or ImportState.Failed }).ToList();
        if (chosen.Count == 0) return;
        Directory.CreateDirectory(Root);
        foreach (var left in Directory.GetDirectories(Root, StagingPrefix + "*")) Directory.Delete(left, true);
        var total = Math.Max(1, chosen.Sum(a => a.Size));
        if (FreeSpace(Root) is { } free && free < total + (200L << 20))
            throw new IOException(T($"Am Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {total / 1e9:0.0} GB."));
        long done = 0;
        var failures = 0;
        try
        {
            foreach (var a in chosen)
            {
                var name = a.Album.IsUnknown ? a.Folder : $"{a.Album.Artist} – {a.Album.Title}";
                var before = done;
                try
                {
                    // Jedes lose Lied behält sein eigenes Bild.
                    var cover = a.Loose || a.Replaces != null ? null : await FindCoverAsync(a, ct);
                    void Report(long bytes) => progress?.Report((T($"{name} wird kopiert …"), (before + bytes) / (double)total));
                    var result = await Task.Run(() => a.Replaces != null ? ReplaceTracks(a, a.Replaces, Report, ct) : CopyAlbum(a, cover, Report, ct), ct);
                    (a.State, a.Selected, failures) = (ImportState.Copied, false, 0);
                    copied(result);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException or TagLib.UnsupportedFormatException)
                {
                    (a.State, a.Note) = (ImportState.Failed, e.Message);
                    // Mehrere Fehler hintereinander heißen meist: Netzlaufwerk weg oder Platte voll.
                    if (++failures >= 3) throw new IOException(T($"Angehalten, weil drei Alben hintereinander nicht kopiert werden konnten. Zuletzt: {e.Message}"), e);
                }
                done += a.Size;
            }
        }
        finally { WriteLog(plan); }
    }

    private Copied CopyAlbum(ImportAlbum a, Cover? cover, Action<long> report, CancellationToken ct)
    {
        var staging = Path.Combine(Root, StagingPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var moved = new List<string>();
        try
        {
            long bytes = 0;
            var ready = new List<(ImportTrack Track, string Temp)>();
            foreach (var t in a.Tracks)
            {
                var temp = Path.Combine(staging, $"{t.Number:00}{t.TargetExtension}");
                if (t.Convert)
                {
                    ConvertTrack(t, temp, ct);
                    bytes += t.Size;
                    report(bytes);
                }
                else CopyVerified(t.Path, temp, n => { bytes += n; report(bytes); }, ct);
                if (!a.Album.IsUnknown)
                {
                    var own = settings.Clone();
                    own.EmbedCover = settings.EmbedCover && (!t.HasPicture || t.Convert);
                    Tagger.Write(temp, t.TargetExtension, a.Album, a.Album.Tracks.First(x => x.Number == t.Number), cover, own, a.Approximate ? null : a.Toc);
                }
                ready.Add((t, temp));
            }
            ct.ThrowIfCancellationRequested();
            // Erst die fertige FLAC-Datei zeigt auf das Sample genau, ob die Quelle eine CD-Kopie war.
            if (!a.Approximate && ready.Any(r => r.Track is { Convert: true, Lossless: true } && !(FlacInfo.Read(r.Temp) is { IsCdAudio: true } f && f.Samples / 588 == r.Track.Sectors))) a.Approximate = true;
            var result = new RipResult();
            foreach (var (t, temp) in ready)
            {
                var target = Path.Combine(Root, t.Target);
                var folder = Path.GetDirectoryName(target)!;
                Directory.CreateDirectory(folder);
                if (!result.Folders.Contains(folder)) result.Folders.Add(folder);
                File.Move(temp, target);
                moved.Add(target);
                result.Tracks.Add(new(t.Number, TrackState.Done, [target], ""));
            }
            foreach (var folder in result.Folders)
            {
                var path = AlbumRecord.PathFor(folder, a.Toc);
                var record = AlbumRecord.Create(folder, a.Toc, a.Album, result.Tracks);
                (record.Approximate, record.ImportedFrom) = (a.Approximate, a.Folder);
                if (a.RecordPath != null)
                {
                    KeepHistory(a.RecordPath, record, path);
                    // Unsichere Titel stehen damit auch am neuen Ort auf der Liste zum Nacharbeiten.
                    result.Tracks = result.Tracks.Select(t => record.Tracks.Any(x => x.Number == t.Track && x.Unsure) ? t with { State = TrackState.Suspicious } : t).ToList();
                }
                if (a.RecordPath != null && folder == result.Folders[0]) moved.AddRange(DiscVideos.CopyAll(a.RecordPath, record, folder, ct));
                record.Save(path);
                if (cover != null && settings.SaveCoverFile)
                    foreach (var file in settings.CoverFileNames.Select(n => Path.Combine(folder, n + cover.Extension)).Where(f => !File.Exists(f))) File.WriteAllBytes(file, cover.Data);
            }
            return new(a, AlbumRecord.PathFor(result.Folders[0], a.Toc), result);
        }
        catch
        {
            // Nur die eigenen, gerade angelegten Dateien zurücknehmen.
            foreach (var file in moved) try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            foreach (var folder in moved.Select(f => Path.GetDirectoryName(f)!).Distinct())
                for (var d = folder; d != null && IsBelow(d, Root) && !d.Equals(Root, StringComparison.OrdinalIgnoreCase) && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
            throw;
        }
        finally { try { Directory.Delete(staging, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }

    /// <summary>
    /// Tauscht einzelne Titel eines vorhandenen Albums gegen bessere Dateien. Tags, Namen und Cover richten sich nach dem Album in der Sammlung.
    /// Die bisherigen Dateien wandern erst dann in den Ordner für Ersetztes, wenn alle neuen geprüft sind.
    /// </summary>
    private Copied ReplaceTracks(ImportAlbum a, Replacement replacement, Action<long> report, CancellationToken ct)
    {
        var item = replacement.Item;
        var staging = Path.Combine(Root, StagingPrefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var undo = new Stack<Action>();
        try
        {
            var record = AlbumRecord.Load(item.RecordPath);
            var picture = CoverFiles.Find(item.Folder, settings) is { } file ? OnlineData.ToCover(File.ReadAllBytes(file), "") : null;
            var history = a.RecordPath != null ? AlbumRecord.Load(a.RecordPath) : null;
            var whole = a.Tracks.Count == record.Tracks.Count(t => t.IsAudio) && replacement.Tracks.Count == a.Tracks.Count && replacement.Tracks.All(n => n.Key == n.Value);
            // Stimmt das Inhaltsverzeichnis der neuen Dateien genau, erkennt das Programm danach auch die CD.
            if (whole && !a.Loose && !a.Approximate && record.Approximate && !a.Tracks.Any(t => t.Convert) && a.Toc.Tracks.Select(t => t.Number).SequenceEqual(record.Tracks.Select(t => t.Number)))
            {
                (record.Approximate, record.MusicBrainzDiscId, record.FreedbId, record.LeadOut) = (false, a.Toc.MusicBrainzId, a.Toc.FreedbId, a.Toc.LeadOut);
                foreach (var t in record.Tracks) t.Offset = a.Toc.Tracks.First(x => x.Number == t.Number).Offset;
            }
            long bytes = 0;
            var ready = new List<(ImportTrack Track, RecordedTrack Old, string Temp)>();
            foreach (var t in a.ToCopy)
            {
                var old = record.Tracks.First(x => x.Number == replacement.Tracks[t.Number]);
                var temp = Path.Combine(staging, $"{old.Number:00}{t.TargetExtension}");
                if (t.Convert)
                {
                    ConvertTrack(t, temp, ct);
                    bytes += t.Size;
                    report(bytes);
                }
                else CopyVerified(t.Path, temp, n => { bytes += n; report(bytes); }, ct);
                if (!record.Album.IsUnknown && record.Album.Tracks.FirstOrDefault(x => x.Number == old.Number) is { } info)
                    Tagger.Write(temp, t.TargetExtension, record.Album, info, picture, settings, record.Approximate ? null : record.Toc);
                ready.Add((t, old, temp));
            }
            ct.ThrowIfCancellationRequested();

            var kept = Path.Combine(Root, ReplacedFolder, DateTime.Now.ToString("yyyy-MM-dd"), Path.GetRelativePath(Root, item.Folder));
            var result = new RipResult();
            var renamed = new Dictionary<string, string>();
            var away = new List<RenameJournal.Step>();
            string Target(ImportTrack t) => Path.Combine(item.Folder, StemFor(item, replacement.Tracks[t.Number]) + t.TargetExtension);
            foreach (var (t, old, _) in ready)
                foreach (var name in old.Files.Select(f => Path.GetFileName(f)!).Where(f => File.Exists(Path.Combine(item.Folder, f))))
                {
                    var to = Path.Combine(kept, name);
                    for (var n = 2; File.Exists(to) || away.Any(x => x.To.Equals(to, StringComparison.OrdinalIgnoreCase)); n++) to = Path.Combine(kept, $"{Path.GetFileNameWithoutExtension(name)} ({n}){Path.GetExtension(name)}");
                    away.Add(new(Path.Combine(item.Folder, name), to));
                    renamed[name] = Path.GetFileName(Target(t));
                }
            // Liegt dort schon etwas Fremdes, scheitert das Verschieben, und die fremde Datei bleibt.
            var fresh = ready.Select(r => Target(r.Track)).Where(f => !File.Exists(f) || away.Any(x => x.From.Equals(f, StringComparison.OrdinalIgnoreCase))).ToList();
            if (Journal is { Waiting: false } journal) journal.Replace(item.RecordPath, away, fresh, Swap); else Swap();
            try { Retagger.UpdatePlaylists(item.Folder, renamed); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            result.Folders.Add(item.Folder);
            if (!a.Loose) (a.Toc, a.Album, a.Approximate) = (record.Toc, record.Album, record.Approximate);
            return new(a, item.RecordPath, result);

            bool Swap()
            {
                foreach (var (from, to) in away)
                {
                    Directory.CreateDirectory(kept);
                    MoveBack(from, to);
                }
                foreach (var (t, old, temp) in ready)
                {
                    var target = Target(t);
                    File.Move(temp, target);
                    undo.Push(() => File.Delete(target));
                    var before = history?.Tracks.FirstOrDefault(x => x.Number == t.Number);
                    old.Files = [Path.GetFileName(target)];
                    // Prüfsumme und Bestätigung gehörten zu den alten Dateien.
                    (old.Checksum, old.Confirmed, old.Unsure) = (before?.Checksum ?? "", before?.Confirmed ?? 0, before?.Unsure ?? false);
                    result.Tracks.Add(new(old.Number, old.Unsure ? TrackState.Suspicious : TrackState.Done, [target], "", old.Checksum, old.Confirmed, old.Corrected));
                }
                if (whole) record.ImportedFrom = history != null ? history.ImportedFrom : a.Folder;
                record.Save(item.RecordPath);
                undo.Clear();
                return true;
            }
        }
        catch
        {
            while (undo.TryPop(out var back)) try { back(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            throw;
        }
        finally { try { Directory.Delete(staging, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }

        void MoveBack(string from, string to)
        {
            File.Move(from, to);
            undo.Push(() => File.Move(to, from));
        }
    }

    private void ConvertTrack(ImportTrack t, string to, CancellationToken ct)
    {
        try { (Converter ?? throw new IOException(T("Zum Umwandeln fehlt ffmpeg."))).Convert(t.Path, to, t.Bits is 0 ? 16 : t.Bits, settings, ct); }
        catch (System.ComponentModel.Win32Exception e) { throw new IOException(T($"ffmpeg lässt sich nicht starten: {e.Message}"), e); }
        var difference = Math.Abs((Tagger.Read(to, TagLib.ReadStyle.Average, f => f.Properties.Duration, t.TargetExtension) - t.Length).TotalSeconds);
        if (difference > 2 + t.Length.TotalSeconds * 0.02) throw new IOException(T($"Nach dem Umwandeln von {Path.GetFileName(t.Path)} stimmt die Länge nicht."));
    }

    /// <summary>Prüfsummen, Bestätigungen und Protokoll einer selbst gelesenen CD ziehen mit um.</summary>
    private static void KeepHistory(string oldPath, AlbumRecord record, string newPath)
    {
        var old = AlbumRecord.Load(oldPath);
        (record.ImportedFrom, record.SavedAt) = (old.ImportedFrom, old.SavedAt);
        foreach (var t in record.Tracks)
            if (old.Tracks.FirstOrDefault(x => x.Number == t.Number) is { } before) (t.Checksum, t.Confirmed, t.Unsure) = (before.Checksum, before.Confirmed, before.Unsure);
        var (from, to) = (AlbumRecord.LogPathFor(oldPath), AlbumRecord.LogPathFor(newPath));
        if (File.Exists(from) && !File.Exists(to)) File.Copy(from, to);
    }

    /// <summary>Kopiert und liest das Ergebnis zur Kontrolle noch einmal. Liefert die SHA-256-Prüfsumme.</summary>
    internal static string CopyVerified(string from, string to, Action<long>? report = null, CancellationToken ct = default)
    {
        var buffer = new byte[1 << 20];
        byte[] expected;
        using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
        {
            using var source = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.Read, 1);
            using var target = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1);
            int n;
            while ((n = source.Read(buffer)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, n);
                target.Write(buffer, 0, n);
                report?.Invoke(n);
            }
            target.Flush(true);
            expected = hash.GetHashAndReset();
        }
        using var check = new FileStream(to, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (!SHA256.HashData(check).AsSpan().SequenceEqual(expected)) throw new IOException(T($"Die Kopie von {Path.GetFileName(from)} stimmt nicht mit dem Original überein."));
        return Convert.ToHexString(expected);
    }

    /// <summary>Zuerst das Bild im alten Ordner, dann das in den Dateien, zuletzt das Internet.</summary>
    private async Task<Cover?> FindCoverAsync(ImportAlbum a, CancellationToken ct)
    {
        var local = await Task.Run(() =>
        {
            var images = Directory.GetFiles(a.Folder).Where(f => Images.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
            string[] names = ["cover", "folder", "front", "album"];
            var file = names.Select(n => images.FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Equals(n, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(f => f != null)
                       ?? (images.Count == 1 ? images[0] : null);
            if (file != null && OnlineData.ToCover(File.ReadAllBytes(file), T("alter Ordner")) is { } found) return found;
            if (a.Tracks.FirstOrDefault(t => t.HasPicture) is not { } track) return null;
            return Tagger.Read(track.Path, TagLib.ReadStyle.None, f => f.Tag.Pictures.FirstOrDefault() is { } p ? OnlineData.ToCover(p.Data.Data, T("alte Datei")) : null);
        }, ct);
        if (local != null || !settings.DownloadCover || a.Album.IsUnknown || (a.Album.ReleaseId == null && a.Album.ReleaseGroupId == null)) return local;
        return await online.FindCoverAsync(a.Album, new List<string>(), ct);
    }

    // ---- Listen ----

    public static string Describe(ImportState s) => s switch
    {
        ImportState.Ready => T("bereit"), ImportState.Unclear => T("unklar"), ImportState.Duplicate => T("doppelt"), ImportState.Better => T("bessere Fassung"), ImportState.Copied => T("kopiert"), ImportState.NeedsConverter => T("wartet auf ffmpeg"), _ => T("fehlgeschlagen"),
    };

    /// <summary>Jede Datei mit altem und neuem Pfad, als Tabelle für Excel.</summary>
    public static void SaveList(ImportPlan plan, string path) => Csv.Write(path,
        [[T("Stand"), T("Hinweis"), T("Künstler"), T("Album"), "CD", T("Nr."), T("Titel"), T("Alte Datei"), T("Neue Datei"), T("Qualität"), T("Qualität in der Sammlung"), T("Empfehlung")],
            .. plan.Albums.SelectMany(a => a.Tracks.Select(t => new[]
            {
                Describe(a.State), a.Note, a.Album.Artist, a.Album.Title, a.Album.DiscNumber.ToString(), t.Number.ToString(),
                a.Album.Tracks.FirstOrDefault(x => x.Number == t.Number)?.Title ?? t.Title, t.Path, a.State == ImportState.Duplicate ? "" : t.Target, t.Quality?.Description ?? "", a.Existing?.Description ?? "", a.Advice,
            })),
            .. plan.Unreadable.Select(u => new[] { T("nicht lesbar"), u.Reason, "", "", "", "", "", u.Path, "", "", "", "" })]);

    private void WriteLog(ImportPlan plan)
    {
        try
        {
            var folder = LogFolder(Root);
            Directory.CreateDirectory(folder);
            SaveList(plan, Path.Combine(folder, $"Übernahme {DateTime.Now:yyyy-MM-dd HH-mm-ss}.csv"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal static long? FreeSpace(string folder)
    {
        if (OperatingSystem.IsWindows()) return GetDiskFreeSpaceExW(folder, out var free, 0, 0) ? free : null;
        try { return new DriveInfo(folder).AvailableFreeSpace; }
        catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { return null; }
    }

    // Anders als DriveInfo kennt diese Funktion auch Netzwerkpfade wie \\NAS\Musik.
    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetDiskFreeSpaceExW(string folder, out long free, nint total, nint totalFree);
}

public static class Csv
{
    /// <summary>Strichpunkt und Byte-Order-Mark, damit deutsches Excel die Datei per Doppelklick richtig öffnet.</summary>
    public static void Write(string path, IEnumerable<string[]> rows) =>
        File.WriteAllLines(path, rows.Select(r => string.Join(';', r.Select(Field))), new UTF8Encoding(true));

    private static string Field(string text)
    {
        text = Texts.Plain(text);
        // Excel würde einen Titel wie "=1+1" als Formel ausführen.
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r') text = "'" + text;
        return text.AsSpan().ContainsAny(";\"\r\n") ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }
}
