using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace PhonoCrate.Core;

/// <summary>Was ein Laufwerk über sich verrät.</summary>
/// <param name="Cable">Gleich bei zwei Laufwerken, die sich ein Kabel teilen. Leer, wenn das nicht vorkommen kann oder unbekannt ist.</param>
public sealed record DriveDetails(string Model, string Connection, string Cable = "");

/// <summary>Liest aus mehreren Laufwerken erst einzeln, dann gleichzeitig dieselben Stellen und vergleicht. Schreibt nichts.</summary>
public sealed class DriveTest(IReadOnlyList<(IDiscDrive Drive, Toc Toc)> discs, int speed = 0)
{
    public TimeSpan Duration { get; init; } = TimeSpan.FromSeconds(30);
    /// <summary>So lange darf ein Laufwerk länger brauchen, etwa an einer zerkratzten Stelle.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(60);
    private const int Block = 26, MaxErrors = 10, MaxReread = 10;

    /// <param name="Speed">Vielfaches der Abspielgeschwindigkeit.</param>
    public sealed record Pass(double Speed, int Errors, IReadOnlyList<ulong?> Blocks);

    /// <param name="Disturbed">Stellen, die nur beim gleichzeitigen Lesen andere Daten lieferten.</param>
    /// <param name="Unsure">Stellen, die auch einzeln jedes Mal anders ankommen. Das liegt an der CD.</param>
    public sealed record Line(string Drive, DriveDetails? Details, Pass Alone, Pass Together, int Disturbed, int Unsure);

    public enum Advice { Worth, Little, No }

    public sealed record Result(IReadOnlyList<Line> Lines, bool SameCable)
    {
        /// <summary>Wie viel schneller gleich lange CDs fertig wären.</summary>
        public double Gain => Lines.Any(l => l.Alone.Speed <= 0 || l.Together.Speed <= 0) ? 0 : Lines.Sum(l => 1 / l.Alone.Speed) / Lines.Max(l => 1 / l.Together.Speed);
        public bool Disturbs => Lines.Any(l => l.Disturbed > 0 || l.Together.Errors > l.Alone.Errors);
        public Advice Advice => Disturbs ? Advice.No : Gain >= 1.3 ? Advice.Worth : Gain >= 1.05 ? Advice.Little : Advice.No;

        public string Recommendation => Advice switch
        {
            Advice.Worth => T($"Gleichzeitig lohnt sich: Zusammen sind deine CDs etwa {Gain:0.0}-mal so schnell fertig wie nacheinander."),
            Advice.Little => T($"Gleichzeitig geht, bringt aber wenig: Zusammen sind deine CDs nur etwa {Gain:0.0}-mal so schnell fertig wie nacheinander."),
            _ when Disturbs => T("Lieber nacheinander: Beim gleichzeitigen Lesen gab es Fehler, die einzeln nicht auftraten."),
            _ => T("Lieber nacheinander: Gleichzeitig dauert es genauso lange oder länger."),
        };
    }

    /// <param name="progress">Was gerade geschieht, und der Anteil am Ganzen.</param>
    public async Task<Result> RunAsync(IProgress<(string Step, double Fraction)>? progress, CancellationToken ct = default)
    {
        if (discs.Count < 2) throw new InvalidOperationException("Der Test braucht zwei Laufwerke mit CD.");
        var steps = discs.Count + 1.0;
        var details = await Task.Run(() => discs.Select(d => d.Drive.Details()).ToList(), ct);
        var alone = new List<Pass>();
        foreach (var (drive, toc) in discs)
        {
            var step = T($"Laufwerk {drive.Name} liest allein");
            var done = alone.Count;
            alone.Add((await Limit([Start(drive, toc, f => progress?.Report((step, (done + f) / steps)), ct)], ct))[0]);
        }
        var fractions = new double[discs.Count];
        var all = T("Alle Laufwerke lesen gleichzeitig");
        var together = await Limit([.. discs.Select((d, i) => Start(d.Drive, d.Toc, f =>
        {
            Volatile.Write(ref fractions[i], f);
            progress?.Report((all, (discs.Count + fractions.Min()) / steps));
        }, ct))], ct);
        progress?.Report((T("prüft"), 1));
        var lines = new List<Line>();
        for (var i = 0; i < discs.Count; i++)
        {
            var (drive, toc) = discs[i];
            var (disturbed, unsure) = (await Limit([Task.Run(() => Compare(drive, toc, alone[i], together[i], ct), ct)], ct))[0];
            lines.Add(new(drive.Name, details[i], alone[i], together[i], disturbed, unsure));
        }
        var cables = details.Where(d => d is { Cable: not "" }).Select(d => d!.Cable).ToList();
        return new(lines, cables.Distinct().Count() < cables.Count);
    }

    private Task<Pass> Start(IDiscDrive drive, Toc toc, Action<double> progress, CancellationToken ct) => Task.Run(() => Read(drive, toc, progress, ct), ct);

    /// <summary>Ein Laufwerk, das gar nicht mehr antwortet, hält das Programm nicht fest.</summary>
    private async Task<TOut[]> Limit<TOut>(Task<TOut>[] work, CancellationToken ct)
    {
        var all = Task.WhenAll(work);
        await Task.WhenAny(all, Task.Delay(Duration + Patience, ct));
        // Nach dem Abbrechen darf der letzte Lesebefehl noch fertig werden.
        if (!all.IsCompleted && ct.IsCancellationRequested) await Task.WhenAny(all, Task.Delay(10_000, CancellationToken.None));
        if (all.IsCompleted) return await all;
        _ = all.ContinueWith(t => _ = t.Exception, TaskScheduler.Default);
        ct.ThrowIfCancellationRequested();
        throw new IOException(Texts.T("Ein Laufwerk antwortet nicht mehr. Wirf die CD mit der Taste am Laufwerk aus."));
    }

    private static (int First, int End) Area(Toc toc)
    {
        var first = toc.AudioTracks.First();
        var last = toc.AudioTracks.Last();
        return (first.Offset, last.Offset + toc.SectorsOf(last));
    }

    private static ulong? Take(IDiscDrive drive, int sector, byte[] buffer)
    {
        try { drive.ReadSectors(sector, Block, buffer); return BitConverter.ToUInt64(SHA256.HashData(buffer)); }
        catch (IOException) { return null; }
    }

    private Pass Read(IDiscDrive drive, Toc toc, Action<double> progress, CancellationToken ct)
    {
        using var awake = new Awake();
        var (sector, end) = Area(toc);
        var buffer = new byte[Block * 2352];
        drive.SetSpeed(speed);
        // Das Anlaufen der CD zählt nicht mit.
        Take(drive, sector, buffer);
        var blocks = new List<ulong?>();
        var clock = Stopwatch.StartNew();
        var errors = 0;
        for (; sector + Block <= end && clock.Elapsed < Duration && errors < MaxErrors; sector += Block)
        {
            ct.ThrowIfCancellationRequested();
            var hash = Take(drive, sector, buffer);
            blocks.Add(hash);
            if (hash == null) errors++;
            progress(Math.Min(1, clock.Elapsed / Duration));
        }
        var seconds = Math.Max(clock.Elapsed.TotalSeconds, 0.001);
        progress(1);
        return new((blocks.Count - errors) * Block / (double)Toc.SectorsPerSecond / seconds, errors, blocks);
    }

    private static (int Disturbed, int Unsure) Compare(IDiscDrive drive, Toc toc, Pass alone, Pass together, CancellationToken ct)
    {
        var (disturbed, unsure, buffer) = (0, 0, new byte[Block * 2352]);
        var different = Enumerable.Range(0, Math.Min(alone.Blocks.Count, together.Blocks.Count)).Where(i => alone.Blocks[i] is { } a && together.Blocks[i] is { } t && a != t);
        foreach (var i in different.Take(MaxReread))
        {
            ct.ThrowIfCancellationRequested();
            if (Take(drive, Area(toc).First + i * Block, buffer) == alone.Blocks[i]) disturbed++; else unsure++;
        }
        return (disturbed, unsure);
    }

    /// <summary>Wirft eine CD nach der anderen aus und sieht nach, ob die übrigen liegen bleiben.</summary>
    /// <returns>Je Laufwerk eine Zeile.</returns>
    public async Task<IReadOnlyList<string>> EjectAsync(Action<string>? step = null, CancellationToken ct = default)
    {
        var lines = new List<string>();
        for (var i = 0; i < discs.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var drive = discs[i].Drive;
            step?.Invoke($"{T("Auswerfen")}: {drive.Name}");
            var rest = discs.Skip(i + 1).Select(d => d.Drive).ToList();
            var work = Task.Run(async () =>
            {
                var before = rest.Where(d => d.MediaState() != null).ToList();
                try { drive.Eject(); }
                catch (IOException e) { return T($"{drive.Name.TrimEnd(':')}: Auswerfen ging nicht. {e.Message}"); }
                await Task.Delay(before.Count > 0 ? Settle : TimeSpan.Zero, ct);
                var gone = before.Where(d => d.MediaState() == null).Select(d => d.Name).ToList();
                return gone.Count == 0 ? T($"{drive.Name.TrimEnd(':')}: Nur dieses Laufwerk ging auf.") : T($"{drive.Name.TrimEnd(':')}: Danach war auch die CD in {string.Join(", ", gone)} nicht mehr bereit.");
            }, ct);
            lines.Add((await Limit([work], ct))[0]);
        }
        return lines;
    }
    public TimeSpan Settle { get; init; } = TimeSpan.FromSeconds(3);

    /// <summary>Zum Kopieren. Steht bewusst nichts über die CDs oder den Rechner darin, nur die Laufwerke.</summary>
    public static string Report(Result r, string version, IEnumerable<string> eject)
    {
        var text = new StringBuilder();
        text.AppendLine($"PhonoCrate {version}, {T("Laufwerkstest")}").AppendLine(r.Recommendation).AppendLine();
        foreach (var l in r.Lines)
        {
            text.AppendLine(l.Details is { } d ? $"{l.Drive} {d.Model}, {d.Connection}" : l.Drive);
            text.AppendLine("  " + T($"Allein: {l.Alone.Speed:0.0}-fach, Lesefehler: {l.Alone.Errors}"));
            text.AppendLine("  " + T($"Gleichzeitig: {l.Together.Speed:0.0}-fach, Lesefehler: {l.Together.Errors}"));
            if (l.Disturbed > 0) text.AppendLine("  " + T($"Nur gleichzeitig falsch gelesene Stellen: {l.Disturbed}"));
            if (l.Unsure > 0) text.AppendLine("  " + T($"Unsichere Stellen, die an der CD liegen: {l.Unsure}"));
        }
        if (r.SameCable) text.AppendLine().AppendLine(T("Die Laufwerke teilen sich ein Kabel. Dann kann immer nur eines Daten liefern."));
        var opened = eject.ToList();
        if (opened.Count > 0) { text.AppendLine().AppendLine(T("Auswerfen")); foreach (var line in opened) text.AppendLine("  " + line); }
        return text.ToString().TrimEnd();
    }
}
