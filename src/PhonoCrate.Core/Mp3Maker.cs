using System.ComponentModel;
using TagLib;
using File = System.IO.File;

namespace PhonoCrate.Core;

/// <summary>Ein Titel, der noch kein MP3 hat.</summary>
public sealed record Mp3Song(CollectionItem Item, int Number, string Source)
{
    public double Seconds => Mp3Maker.Seconds(Item, Number);
    public string Name => $"{Item.Album.Artist} – {Item.Album.Title}, {(Item.Album.Tracks.FirstOrDefault(t => t.Number == Number)?.Title is { Length: > 0 } t ? t : Path.GetFileNameWithoutExtension(Source))}";
}

/// <param name="Done">Titel mit schon vorhandenem MP3.</param>
/// <param name="Other">Titel, die nur in einem anderen Format als FLAC vorliegen. Aus ihnen entstünde ein schlechteres MP3.</param>
public sealed record Mp3Plan(List<Mp3Song> Songs, int Done, int Other);

/// <summary>Macht aus vorhandenen Dateien MP3. Die Quelle wird nur gelesen.</summary>
/// <param name="ffmpeg">Sucht ffmpeg. Gebraucht wird es nur für Dateien, die nicht das Format einer CD haben.</param>
public sealed class Mp3Maker(Settings settings, Func<string?> ffmpeg)
{
    /// <summary>So viele Titel gleichzeitig, damit der PC bedienbar bleibt.</summary>
    public static int Parallel => Math.Clamp(Environment.ProcessorCount - 2, 1, 4);

    private readonly Lazy<string?> _ffmpeg = new(ffmpeg);

    public static double Seconds(CollectionItem item, int number) =>
        item.Record.Toc is var toc && toc.AudioTracks.FirstOrDefault(t => t.Number == number) is { } there ? toc.LengthOf(there).TotalSeconds : 0;

    /// <summary>Die Dateien eines Titels, die wirklich da sind.</summary>
    public static List<string> FilesOf(CollectionItem item, int number) =>
        [.. item.Record.Tracks.Where(t => t.Number == number && t.IsAudio).SelectMany(t => t.Files).Select(f => Path.Combine(item.Folder, Path.GetFileName(f))).Where(File.Exists)];

    public static bool Is(string file, string extension) => Path.GetExtension(file).Equals(extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Ungefähre Größe in Byte.</summary>
    public static long Estimate(double seconds, Settings s) =>
        (long)(seconds * 125 * (s.Mp3Mode == Mp3Mode.Cbr ? s.Mp3Bitrate : new[] { 245, 225, 190, 175, 165, 130, 115, 100, 85, 65 }[Math.Clamp(s.Mp3VbrQuality, 0, 9)]));

    public static string Describe(Settings s) => s.Mp3Mode == Mp3Mode.Cbr ? $"{s.Mp3Bitrate} kBit/s" : $"VBR V{s.Mp3VbrQuality}";

    /// <param name="chosen">Alben, oder mit Nummer einzelne Titel daraus.</param>
    public static Mp3Plan Plan(IEnumerable<(CollectionItem Item, int? Number)> chosen, CancellationToken ct = default)
    {
        var (songs, done, other) = (new List<Mp3Song>(), 0, 0);
        foreach (var (item, number) in Expand(chosen))
        {
            ct.ThrowIfCancellationRequested();
            var files = FilesOf(item, number);
            if (files.Any(f => Is(f, ".mp3"))) done++;
            else if (files.FirstOrDefault(f => Is(f, ".flac")) is { } flac) songs.Add(new(item, number, flac));
            else if (files.Count > 0) other++;
        }
        return new(songs, done, other);
    }

    internal static IEnumerable<(CollectionItem Item, int Number)> Expand(IEnumerable<(CollectionItem Item, int? Number)> chosen) => chosen
        .SelectMany(c => c.Number is { } one ? [(c.Item, one)] : c.Item.Record.Tracks.Where(t => t.IsAudio)
            .OrderBy(t => c.Item.Album.Tracks.FirstOrDefault(x => x.Number == t.Number)?.ShownNumber ?? t.Number).Select(t => (c.Item, t.Number))).Distinct();

    /// <summary>Legt die MP3 neben die FLAC-Dateien und trägt sie in die Angaben des Albums ein.</summary>
    /// <param name="finished">Meldet jedes Album, das sich geändert hat.</param>
    /// <returns>Was nicht ging.</returns>
    public List<(Mp3Song Song, string Problem)> Run(IReadOnlyList<Mp3Song> songs, Action<string> finished, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        var problems = new List<(Mp3Song, string)>();
        var count = 0;
        foreach (var album in songs.GroupBy(s => s.Item))
        {
            ct.ThrowIfCancellationRequested();
            var gate = new object();
            var changed = false;
            var folder = album.Key.Folder;
            if (!Directory.Exists(folder)) throw new IOException(T($"Die Sammlung ist nicht erreichbar: {folder}"));
            var needed = album.Sum(s => Estimate(s.Seconds, settings)) + (200L << 20);
            if (Importer.FreeSpace(folder) is { } free && free < needed) throw new IOException(T($"Auf dem Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {needed / 1e9:0.0} GB."));
            try
            {
                System.Threading.Tasks.Parallel.ForEach(album, new ParallelOptions { MaxDegreeOfParallelism = Parallel, CancellationToken = ct }, song =>
                {
                    var problem = "";
                    try
                    {
                        var to = Path.ChangeExtension(song.Source, ".mp3");
                        if (File.Exists(to)) throw new IOException(T($"{Path.GetFileName(to)} gibt es schon, gehört aber nicht zu diesem Album. Die Datei bleibt, wie sie ist."));
                        Create(song.Item, song.Number, song.Source, to, ct);
                        lock (gate)
                        {
                            try { AddTo(song, to); }
                            // Was nicht eingetragen ist, läge sonst unbemerkt im Ordner.
                            catch { File.Delete(to); throw; }
                            changed = true;
                        }
                    }
                    catch (Exception e) when (IsExpected(e)) { problem = e.Message; }
                    lock (problems)
                    {
                        if (problem != "") problems.Add((song, problem));
                        progress?.Report((song.Name, ++count / (double)songs.Count));
                    }
                });
            }
            finally { if (changed) finished(album.Key.RecordPath); }
        }
        return problems;
    }

    internal static bool IsExpected(Exception e) => e is IOException or UnauthorizedAccessException or CorruptFileException or UnsupportedFormatException or System.Text.Json.JsonException;

    private static void AddTo(Mp3Song song, string file)
    {
        // Frisch gelesen, damit eine Änderung von anderswo nicht verloren geht.
        var record = AlbumRecord.Load(song.Item.RecordPath);
        var track = record.Tracks.First(t => t.Number == song.Number);
        if (!track.Files.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase)) track.Files.Add(Path.GetFileName(file));
        record.Save(song.Item.RecordPath);
    }

    /// <summary>Wandelt einen Titel um. Am Ziel erscheint er erst, wenn er fertig und geprüft ist.</summary>
    public void Create(CollectionItem item, int number, string source, string to, CancellationToken ct)
    {
        var temp = Convert(item, number, source, ct);
        var part = to + SafeFile.PartSuffix;
        try
        {
            File.Delete(part);
            Importer.CopyVerified(temp, part, null, ct);
            File.Move(part, to);
        }
        finally { Remove(temp); Remove(part); }
    }

    /// <summary>Das fertige MP3 mit Tags und Cover, noch im Ordner für vorübergehende Dateien.</summary>
    public string Convert(CollectionItem item, int number, string source, CancellationToken ct)
    {
        var temp = Path.Combine(Path.GetTempPath(), $"phonocrate-{Guid.NewGuid():N}.mp3");
        try
        {
            if (Is(source, ".flac") && FlacInfo.Read(source) is { SampleRate: 44100, Channels: 2, Bits: 16 } info) Encode(source, temp, info.Samples, ct);
            else
            {
                if (_ffmpeg.Value is not { } tool) throw new IOException(T($"Zum Umwandeln von {Path.GetFileName(source)} fehlt ffmpeg. Du kannst es unter Einstellungen, Updates laden."));
                try { new Converter(tool).Convert(source, temp, 16, settings, ct); }
                catch (Win32Exception e) { throw new IOException(T($"ffmpeg lässt sich nicht starten: {e.Message}"), e); }
            }
            WriteTags(item, number, source, temp);
            return temp;
        }
        catch { Remove(temp); throw; }
    }

    private void Encode(string source, string to, long samples, CancellationToken ct)
    {
        long read = 0;
        using var mp3 = Encoder.CreateMp3(to, settings.Mp3Mode, settings.Mp3VbrQuality, settings.Mp3Bitrate);
        FlacReader.Read(source, block =>
        {
            ct.ThrowIfCancellationRequested();
            mp3.Write(block);
            read += block.Length / 4;
        });
        // Aus einer beschädigten Datei soll kein scheinbar heiles MP3 werden.
        if (read == 0 || samples > 0 && read != samples) throw new IOException(T($"{Path.GetFileName(source)} ist beschädigt und ließ sich nicht ganz lesen."));
        mp3.Finish();
    }

    /// <summary>Erst alles aus der Quelle, dann die Angaben der Sammlung.</summary>
    private void WriteTags(CollectionItem item, int number, string source, string mp3)
    {
        var hasPicture = Tagger.Read(source, ReadStyle.None, from => Tagger.Read(mp3, ReadStyle.None, to =>
        {
            var tag = to.GetTag(TagTypes.Id3v2, true);
            from.Tag.CopyTo(tag, true);
            tag.Pictures = [.. from.Tag.Pictures.Select(p => new Picture(new ByteVector(p.Data.Data)) { Type = p.Type, MimeType = p.MimeType, Description = p.Description ?? "" })];
            ((TagLib.Id3v2.Tag)tag).Version = (byte)settings.Id3Version;
            to.RemoveTags(TagTypes.Id3v1);
            to.Save();
            return tag.Pictures.Length > 0;
        }));
        if (item.Album.Tracks.FirstOrDefault(t => t.Number == number) is not { } track) return;
        var cover = hasPicture || !settings.EmbedCover || CoverFiles.Find(item.Folder, settings) is not { } file ? null : OnlineData.ToCover(File.ReadAllBytes(file), "");
        Tagger.Write(mp3, ".mp3", item.Album, track, cover, settings, item.Record.Approximate ? null : item.Record.Toc);
    }

    internal static void Remove(string file) { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
}
