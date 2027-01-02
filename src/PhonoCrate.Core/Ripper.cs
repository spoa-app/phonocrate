using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.Core;

public enum TrackState { Waiting, Reading, Verifying, Encoding, Done, Skipped, Suspicious, Failed }

public sealed record Progress(int Track, TrackState State, double Fraction, string Message = "", int Confirmed = 0);
public sealed record TrackResult(int Track, TrackState State, IReadOnlyList<string> Files, string Message, string Checksum = "", int Confirmed = 0, bool Corrected = false)
{
    /// <summary>Zusatz zur Meldung, der auch nach dem Vergleich der Prüfsummen stehen bleibt.</summary>
    public string Note { get; init; } = "";
}

public sealed class RipResult
{
    public List<TrackResult> Tracks { get; set; } = [];
    /// <summary>Ergebnis des Vergleichs mit anderen Kopien, leer ohne Vergleich.</summary>
    public string CheckSummary { get; set; } = "";
    public List<string> Folders { get; } = [];
    public bool Success => Tracks.All(t => t.State is TrackState.Done or TrackState.Skipped);
}

/// <summary>Liest die gewählten Titel, prüft sie, schreibt FLAC und MP3 und legt Cover, Playlist und Protokoll ab.</summary>
public sealed class Ripper(IDiscDrive drive, Toc toc, Settings settings)
{
    /// <summary>So lange darf das Laufwerk je Titel an schwierigen Stellen hängen. Danach geht es mit dem nächsten weiter.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromMinutes(5);
    private const int SectorBytes = 2352, SamplesPerSector = 588, Block = 20;

    /// <param name="redo">Diese Titel werden neu gelesen und ersetzt, auch wenn vorhandene Dateien sonst bleiben.</param>
    /// <param name="records">cd-info.json dieser schon gespeicherten CD. Ihre Dateien werden an Ort und Stelle ersetzt, auch wenn das Namensmuster heute anders ist.</param>
    public Task<RipResult> RunAsync(AlbumInfo album, IReadOnlyCollection<int> trackNumbers, Cover? cover,
        IProgress<Progress>? progress = null, CancellationToken ct = default, ChecksumDatabase? database = null, IReadOnlyCollection<int>? redo = null, IReadOnlyList<string>? records = null) =>
        Task.Run(() => Run(album, trackNumbers, cover, progress, ct, database, redo ?? [], (records ?? []).Select(p => (Path.GetDirectoryName(p)!, AlbumRecord.Load(p))).ToList()), ct);

    private RipResult Run(AlbumInfo album, IReadOnlyCollection<int> numbers, Cover? cover, IProgress<Progress>? progress, CancellationToken ct, ChecksumDatabase? database, IReadOnlyCollection<int> redo, List<(string Folder, AlbumRecord Record)> records)
    {
        if (!settings.WriteFlac && !settings.WriteMp3) throw new InvalidOperationException(T("Es ist kein Ausgabeformat gewählt."));
        if (toc.IsContradictory) throw new InvalidOperationException(Toc.ContradictoryText);
        using var awake = new Awake();
        var result = new RipResult();
        var root = settings.EffectiveTargetFolder;
        Directory.CreateDirectory(root);
        drive.SetSpeed(settings.ReadSpeed);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var prints = new Dictionary<int, TrackPrint>();

        foreach (var t in toc.AllAudio.Where(t => numbers.Contains(t.Number)))
        {
            ct.ThrowIfCancellationRequested();
            void Report(TrackState state, double fraction, string message = "") => progress?.Report(new(t.Number, state, fraction, message));
            var info = album.Tracks.First(x => x.Number == t.Number);
            var pcmFile = Path.Combine(Path.GetTempPath(), $"phonocrate-{Guid.NewGuid():N}.pcm");
            var jobs = new List<Job>();
            var (crc, note, correct) = ("", "", false);
            var written = 0u;
            try
            {
                jobs = StoredFiles(records, t.Number, redo.Contains(t.Number));
                if (jobs.Count == 0) jobs = PlanFiles(root, album, info, used, redo.Contains(t.Number));
                foreach (var folder in jobs.Select(j => Path.GetDirectoryName(j.Path)!))
                    if (!result.Folders.Contains(folder)) result.Folders.Add(folder);
                var open = jobs.Where(j => !j.Exists).ToList();
                if (open.Count == 0)
                {
                    Finish(TrackState.Skipped, T("Datei war schon vorhanden"));
                    continue;
                }

                // Lieber vorher sagen als nach dem Lesen. FLAC braucht meist etwas mehr als die Hälfte.
                var size = (double)toc.SectorsOf(t) * SectorBytes;
                var needed = open.Sum(j => j.Flac ? size * 0.6 : settings.Mp3Mode == Mp3Mode.Cbr ? size * settings.Mp3Bitrate / 1411.2 : size * 0.1);
                if (Importer.FreeSpace(root) is { } free && free < needed) throw new IOException(T($"Auf dem Ziel sind nur {free / 1e9:0.0} GB frei, gebraucht werden {needed / 1e9:0.0} GB."));
                int badBlocks;
                using (var pcm = new FileStream(pcmFile, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 16, FileOptions.DeleteOnClose))
                {
                    badBlocks = ReadTrack(t, pcm, Report, ct);
                    if (HasEmphasis(t))
                    {
                        correct = settings.CorrectEmphasis;
                        note = ". " + (correct ? T("Höhen korrigiert (Pre-Emphasis)") : T("Mit angehobenen Höhen (Pre-Emphasis), nicht korrigiert"));
                    }
                    Report(TrackState.Encoding, 0);
                    var print = new TrackPrint(toc.SectorsOf(t) * SamplesPerSector);
                    (crc, written) = Encode(pcm, open, print, correct ? new Deemphasis() : null, Report, ct);
                    prints[t.Number] = print;
                }
                foreach (var job in open)
                {
                    Tagger.Write(job.TempPath, job.Flac ? ".flac" : ".mp3", album, info, cover, settings, toc);
                    // Fehler im Speicher oder auf der Festplatte sollen auffallen, solange die CD noch da ist.
                    if (job.Flac && settings.VerifyFiles && !Holds(job.TempPath, written)) throw new IOException(T("Die geschriebene Datei weicht von der CD ab. Lies den Titel noch einmal ein."));
                    File.Move(job.TempPath, job.Path, settings.ExistingFiles == ExistingFiles.Overwrite || redo.Contains(t.Number));
                }
                Finish(badBlocks == 0 ? TrackState.Done : TrackState.Suspicious,
                    badBlocks == 0 ? T($"Prüfsumme {crc}") : T($"{badBlocks} Stellen nicht sicher lesbar, Prüfsumme {crc}"), note);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or TagLib.CorruptFileException)
            {
                Finish(TrackState.Failed, e.Message);
            }
            finally
            {
                foreach (var job in jobs.Where(j => !j.Exists && File.Exists(j.TempPath)))
                    try { File.Delete(job.TempPath); }
                    // Bei einem abgebrochenen Netzlaufwerk bleibt der Rest als „.teil“ liegen und wird beim nächsten Lesen ersetzt.
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                if (ct.IsCancellationRequested) foreach (var job in jobs) RemoveEmpty(Path.GetDirectoryName(job.Path)!, root);
            }

            void Finish(TrackState state, string message, string note = "")
            {
                message += note;
                Report(state, 1, message);
                result.Tracks.Add(new(t.Number, state, jobs.Select(j => j.Path).Where(File.Exists).ToList(), message, crc, 0, correct) { Note = note });
            }
        }

        if (database != null && prints.Count > 0)
        {
            result.Tracks = ChecksumCheck.Apply(toc, result.Tracks, ChecksumCheck.Run(toc, prints, database), database);
            result.CheckSummary = ChecksumCheck.Summary(result.Tracks);
            foreach (var t in result.Tracks.Where(t => prints.ContainsKey(t.Track))) progress?.Report(new(t.Track, t.State, 1, t.Message));
        }
        WriteExtras(album, cover, result);
        if (database != null && redo.Count > 0) CheckAgain(result, database, progress);
        return result;
    }

    /// <summary>Einzelne Titel lassen sich nur zusammen mit ihren Nachbarn vergleichen, deshalb wird das ganze Album von der Festplatte geprüft.</summary>
    private void CheckAgain(RipResult result, ChecksumDatabase database, IProgress<Progress>? progress)
    {
        foreach (var path in result.Folders.Select(f => AlbumRecord.PathFor(f, toc)))
        {
            if (!AlbumRecord.Load(path).Tracks.Any(t => t.Files.Any(f => f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase)))) continue;
            var check = ChecksumCheck.CheckAlbum(path, database, progress);
            result.CheckSummary = ChecksumCheck.Summary(check);
            var byNumber = check.ToDictionary(t => t.Track);
            result.Tracks = result.Tracks.Select(t => (t.State is TrackState.Done or TrackState.Suspicious) && byNumber.GetValueOrDefault(t.Track) is { State: TrackState.Done or TrackState.Suspicious } now
                                                             && (t.State == TrackState.Done || now.Confirmed > 0)
                ? t with { State = now.State, Message = now.Message, Confirmed = now.Confirmed } : t).ToList();
        }
    }

    /// <summary>Nach dem Abbrechen sollen keine leeren Albumordner zurückbleiben.</summary>
    private static void RemoveEmpty(string folder, string root)
    {
        try
        {
            while (folder.Length > root.Length && Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
                folder = Path.GetDirectoryName(folder)!;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // ---- Dateien planen ----

    private sealed record Job(string Path, bool Flac, bool Exists)
    {
        public string TempPath => Path + ".teil";
    }

    private static List<Job> StoredFiles(List<(string Folder, AlbumRecord Record)> records, int track, bool redo) => records
        .SelectMany(r => (r.Record.Tracks.FirstOrDefault(t => t.Number == track)?.Files ?? []).Select(f => Path.Combine(r.Folder, Path.GetFileName(f))))
        .Where(f => File.Exists(f) && Path.GetExtension(f).ToLowerInvariant() is (".flac" or ".mp3")).Distinct()
        .Select(f => new Job(f, f.EndsWith(".flac", StringComparison.OrdinalIgnoreCase), !redo)).ToList();

    private List<Job> PlanFiles(string root, AlbumInfo album, TrackInfo info, HashSet<string> used, bool redo)
    {
        var jobs = new List<Job>();
        foreach (var flac in new[] { true, false })
        {
            if (flac ? !settings.WriteFlac : !settings.WriteMp3) continue;
            var ext = flac ? ".flac" : ".mp3";
            var stem = Path.Combine(root, NameTemplate.BuildPath(settings, album, info, flac ? "FLAC" : "MP3"));
            var path = stem + ext;
            // Ein Muster ohne Titelnummer kann zwei Titeln denselben Namen geben.
            // Dateien einer anderen CD (etwa CD 2 mit gleichem Albumnamen) werden weder überschrieben noch für diese gehalten.
            for (var n = 2; !used.Add(path) || BelongsToOtherDisc(path); n++) path = $"{stem} ({n}){ext}";
            if (settings.ExistingFiles == ExistingFiles.Rename && !redo)
                for (var n = 2; File.Exists(path); n++) { path = $"{stem} ({n}){ext}"; used.Add(path); }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            jobs.Add(new Job(path, flac, !redo && settings.ExistingFiles == ExistingFiles.Skip && File.Exists(path)));
        }
        return jobs;
    }

    private bool BelongsToOtherDisc(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        if (!File.Exists(path)) return false;
        foreach (var file in AlbumRecord.FindIn(folder))
            try
            {
                var record = AlbumRecord.Load(file);
                if (record.MusicBrainzDiscId != toc.MusicBrainzId
                    && record.Tracks.Any(t => t.Files.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))) return true;
            }
            catch (Exception e) when (e is System.Text.Json.JsonException or IOException) { }
        return false;
    }

    // ---- Lesen ----

    /// <summary>Die Daten neben der Musik gelten mehr als das Inhaltsverzeichnis, denn nach ihnen richten sich auch CD-Player.</summary>
    private bool HasEmphasis(TocTrack t)
    {
        var sectors = toc.SectorsOf(t);
        if (sectors < 60) return t.Emphasis;
        return drive.ReadEmphasis(t.Offset + sectors / 2) ?? drive.ReadEmphasis(t.Offset + sectors / 4) ?? t.Emphasis;
    }

    /// <summary>Schreibt den Titel in pcm und gibt die Zahl der unsicheren Blöcke zurück.</summary>
    private int ReadTrack(TocTrack t, Stream pcm, Action<TrackState, double, string> report, CancellationToken ct)
    {
        var sectors = toc.SectorsOf(t);
        var blocks = (sectors + Block - 1) / Block;
        var buffer = new byte[Block * SectorBytes];
        var failed = new HashSet<int>();
        // Zeit für fehlgeschlagene und auffällig langsame Lesevorgänge, denn manche Laufwerke versuchen es selbst viele Male.
        var lost = TimeSpan.Zero;

        // Im schnellen Modus zählt der erste Durchgang. Im sicheren Modus wird der ganze Titel ein zweites Mal gelesen,
        // denn direkt wiederholte Lesevorgänge beantwortet das Laufwerk nur aus seinem Zwischenspeicher.
        for (var b = 0; b < blocks; b++)
        {
            ct.ThrowIfCancellationRequested();
            var data = buffer.AsSpan(0, BlockLength(b));
            if (!TryRead(b, data)) { failed.Add(b); data.Clear(); }
            if (lost > Patience) throw new IOException(T("Zu viele Lesefehler. Reinige die CD oder versuch es in einem anderen Laufwerk."));
            pcm.Write(data);
            report(TrackState.Reading, (b + 1.0) / blocks, "");
        }
        if (settings.ReadMode == ReadMode.Secure)
        {
            var first = new byte[Block * SectorBytes];
            pcm.Position = 0;
            for (var b = 0; b < blocks; b++)
            {
                ct.ThrowIfCancellationRequested();
                // Was ungeprüft bleibt, gilt als unsicher.
                if (lost > Patience) { failed.UnionWith(Enumerable.Range(b, blocks - b)); break; }
                var length = BlockLength(b);
                pcm.ReadExactly(first, 0, length);
                if (!TryRead(b, buffer.AsSpan(0, length)) || !buffer.AsSpan(0, length).SequenceEqual(first.AsSpan(0, length))) failed.Add(b);
                report(TrackState.Verifying, (b + 1.0) / blocks, "");
            }
        }

        var bad = 0;
        foreach (var b in failed.Order())
        {
            if (lost > Patience) { bad++; continue; }
            report(TrackState.Verifying, 1, T("Unsichere Stelle wird erneut gelesen"));
            var data = Reread(b);
            if (data.Certain) { pcm.Position = (long)b * Block * SectorBytes; pcm.Write(data.Bytes); }
            else
            {
                bad++;
                if (data.Bytes.Length > 0) { pcm.Position = (long)b * Block * SectorBytes; pcm.Write(data.Bytes); }
            }
        }
        pcm.Flush();
        pcm.Position = 0;
        return bad;

        int BlockLength(int b) => Math.Min(Block, sectors - b * Block) * SectorBytes;

        bool TryRead(int b, Span<byte> data)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var ok = false;
            try { ReadCorrected(t.Offset + b * Block, data); return ok = true; }
            catch (IOException) when (drive.MediaState() != null) { return false; }
            finally { if (!ok || clock.Elapsed.TotalSeconds > 2) lost += clock.Elapsed; }
        }

        // Ein Block gilt als sicher, sobald zwei Lesevorgänge übereinstimmen.
        (byte[] Bytes, bool Certain) Reread(int b)
        {
            var seen = new Dictionary<string, int>();
            byte[] last = [];
            for (var i = 0; i < settings.ReadRetries && lost <= Patience; i++)
            {
                ct.ThrowIfCancellationRequested();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                FlushDriveCache(t.Offset + b * Block);
                if (clock.Elapsed.TotalSeconds > 10) lost += clock.Elapsed;
                var data = new byte[BlockLength(b)];
                if (!TryRead(b, data)) continue;
                last = data;
                var hash = Convert.ToHexString(SHA256.HashData(data));
                seen[hash] = seen.GetValueOrDefault(hash) + 1;
                if (seen[hash] == 2) return (data, true);
            }
            return (last, false);
        }
    }

    /// <summary>Liest etwa 3 MB an anderer Stelle, damit die nächste Antwort wirklich von der CD kommt.</summary>
    private void FlushDriveCache(int sector)
    {
        const int amount = 1300;
        var first = toc.AudioTracks.First();
        var last = toc.EndOf(toc.AudioTracks.Last());
        var start = sector - first.Offset > amount + 1000 ? first.Offset : Math.Min(sector + 1000, last - 1);
        var buffer = new byte[Block * SectorBytes];
        for (var i = start; i < Math.Min(start + amount, last - Block); i += Block)
            try { drive.ReadSectors(i, Block, buffer); } catch (IOException) { return; }
    }

    /// <summary>Liest ab sector und verschiebt um die Lesekorrektur. Außerhalb der CD wird Stille eingesetzt.</summary>
    private void ReadCorrected(int sector, Span<byte> target)
    {
        var shift = settings.ReadOffsetSamples;
        if (shift == 0) { drive.ReadSectors(sector, target.Length / SectorBytes, target); return; }
        var firstSample = (long)sector * SamplesPerSector + shift;
        var from = (int)Math.Floor(firstSample / (double)SamplesPerSector);
        var skip = (int)(firstSample - (long)from * SamplesPerSector) * 4;
        var count = (skip + target.Length + SectorBytes - 1) / SectorBytes;
        var raw = new byte[count * SectorBytes];
        var discEnd = toc.EndOf(toc.AudioTracks.Last());
        var a = Math.Max(from, 150);
        var b = Math.Min(from + count, discEnd);
        for (var s = a; s < b; s += Block)
        {
            var n = Math.Min(Block, b - s);
            drive.ReadSectors(s, n, raw.AsSpan((s - from) * SectorBytes, n * SectorBytes));
        }
        raw.AsSpan(skip, target.Length).CopyTo(target);
    }

    // ---- Schreiben ----

    /// <summary>Liest eine FLAC-Datei zurück. Enthält sie genau diese Musik?</summary>
    public static bool Holds(string flac, uint crc)
    {
        var found = 0xFFFFFFFFu;
        FlacReader.Read(flac, pcm => found = Crc32.Update(found, pcm));
        return found == crc;
    }

    /// <returns>Prüfsumme der CD für den Vergleich mit anderen, und die der geschriebenen Musik.</returns>
    private (string Disc, uint Written) Encode(Stream pcm, List<Job> jobs, TrackPrint print, Deemphasis? correct, Action<TrackState, double, string> report, CancellationToken ct)
    {
        var encoders = new List<Encoder>();
        var (crc, written) = (0xFFFFFFFFu, 0xFFFFFFFFu);
        try
        {
            foreach (var j in jobs)
                encoders.Add(j.Flac
                    ? Encoder.CreateFlac(j.TempPath, settings.FlacCompression)
                    : Encoder.CreateMp3(j.TempPath, settings.Mp3Mode, settings.Mp3VbrQuality, settings.Mp3Bitrate));
            var buffer = new byte[100 * SectorBytes];
            int n;
            while ((n = pcm.ReadAtLeast(buffer, buffer.Length, false)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                crc = Crc32.Update(crc, buffer.AsSpan(0, n));
                print.Add(buffer.AsSpan(0, n));
                // Erst nach der Prüfsumme, sonst ließe sie sich mit niemandem vergleichen.
                correct?.Apply(buffer.AsSpan(0, n));
                written = Crc32.Update(written, buffer.AsSpan(0, n));
                foreach (var e in encoders) e.Write(buffer.AsSpan(0, n));
                report(TrackState.Encoding, pcm.Position / (double)pcm.Length, "");
            }
            foreach (var e in encoders) e.Finish();
            return ((~crc).ToString("X8"), written);
        }
        finally { foreach (var e in encoders) e.Dispose(); }
    }

    private void WriteExtras(AlbumInfo album, Cover? cover, RipResult result)
    {
        foreach (var folder in result.Folders)
        {
            var record = AlbumRecord.PathFor(folder, toc);
            AlbumRecord.Create(folder, toc, album, result.Tracks).Save(record);
            if (cover != null && settings.SaveCoverFile)
            {
                foreach (var file in settings.CoverFileNames.Select(n => Path.Combine(folder, n + cover.Extension)))
                    if (!File.Exists(file) || settings.ExistingFiles == ExistingFiles.Overwrite) File.WriteAllBytes(file, cover.Data);
            }
            var name = NameTemplate.Clean(album.Title, settings);
            if (name == "") name = "album";
            // Mehrere CDs im selben Ordner bekommen je eine eigene Playlist.
            if (album.DiscCount > 1) name += $" - CD {album.DiscNumber}";
            if (settings.WritePlaylist)
                foreach (var ext in new[] { ".flac", ".mp3" })
                {
                    var files = result.Tracks.SelectMany(t => t.Files.Select(f => (t.Track, File: f)))
                        .Where(f => Path.GetDirectoryName(f.File) == folder && f.File.EndsWith(ext)).ToList();
                    if (files.Count == 0) continue;
                    var lines = files.SelectMany(f =>
                    {
                        var i = album.Tracks.First(x => x.Number == f.Track);
                        var seconds = (int)toc.LengthOf(toc.AllTracks.First(x => x.Number == f.Track)).TotalSeconds;
                        return new[] { $"#EXTINF:{seconds},{i.Artist} - {i.Title}", Path.GetFileName(f.File) };
                    });
                    File.WriteAllLines(Path.Combine(folder, $"{name}{(settings is { WriteFlac: true, WriteMp3: true } ? " (" + ext[1..].ToUpperInvariant() + ")" : "")}.m3u8"), lines.Prepend("#EXTM3U"));
                }
            // Wurde alles übersprungen, bleibt das Protokoll vom eigentlichen Einlesen erhalten.
            var logPath = AlbumRecord.LogPathFor(record);
            if (settings.WriteLog && !(File.Exists(logPath) && result.Tracks.All(t => t.State == TrackState.Skipped)))
            {
                var log = new StringBuilder();
                log.AppendLine(T($"PhonoCrate {OnlineData.Version}, {DateTime.Now:dd.MM.yyyy HH:mm}"));
                log.AppendLine(T($"{album.Artist} – {album.Title}, Titeldaten: {album.Source}"));
                log.AppendLine(T($"Laufwerk {drive.Name}, Lesemodus {(settings.ReadMode == ReadMode.Secure ? T("sicher") : T("schnell"))}, Lesekorrektur {settings.ReadOffsetSamples} Samples"));
                log.AppendLine(T($"MusicBrainz-Disc-ID {toc.MusicBrainzId}, FreeDB-ID {toc.FreedbId}"));
                if (result.CheckSummary != "") log.AppendLine(T($"Vergleich mit der CUETools-Datenbank: {result.CheckSummary}"));
                log.AppendLine();
                foreach (var t in result.Tracks) log.AppendLine(T($"Titel {t.Track:00}: {Describe(t.State)}. {t.Message}"));
                // Wurde nur ein Teil gelesen, bleiben die Angaben zu den übrigen Titeln darüber stehen.
                if (File.Exists(logPath) && result.Tracks.Any(t => t.State == TrackState.Skipped)) File.AppendAllText(logPath, Environment.NewLine + log);
                else File.WriteAllText(logPath, log.ToString());
            }
        }
    }

    public static string Describe(TrackState s) => s switch
    {
        TrackState.Waiting => T("wartet"), TrackState.Reading => T("liest"), TrackState.Verifying => T("prüft"),
        TrackState.Encoding => T("schreibt"), TrackState.Done => T("fertig"), TrackState.Skipped => T("übersprungen"),
        TrackState.Suspicious => T("gespeichert, aber unsicher"), _ => T("fehlgeschlagen"),
    };
}
