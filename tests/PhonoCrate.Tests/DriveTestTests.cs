using PhonoCrate.Core;

namespace PhonoCrate.Tests;

[CollectionDefinition("Einzeln", DisableParallelization = true)]
public class Alone;

/// <summary>Misst Zeiten, deshalb läuft daneben nichts anderes.</summary>
[Collection("Einzeln")]
public class DriveTestTests
{
    private sealed class Steps(Action<string> now) : IProgress<(string Step, double Fraction)> { public void Report((string Step, double Fraction) p) => now(p.Step); }

    private static SimulatedDrive Drive(string name, string cable = "") => new(Demo.Toc, name) { About = new("Modell " + name, "SATA", cable) };
    private static DriveTest Test(params SimulatedDrive[] drives) => new([.. drives.Select(d => ((IDiscDrive)d, d.Toc))]) { Duration = TimeSpan.FromMilliseconds(400), Patience = TimeSpan.FromSeconds(1), Settle = TimeSpan.Zero };
    /// <summary>Jeder Befehl dauert. Teilen sich die Laufwerke ein Kabel, muss eines auf das andere warten.</summary>
    private static Action<int, Memory<byte>> Slow(object? cable = null) => (sector, _) =>
    {
        if (sector % 26 != 0) return;
        if (cable == null) Thread.Sleep(5);
        else lock (cable) Thread.Sleep(5);
    };

    [Fact]
    public async Task UnabhängigeLaufwerkeLohnenSich()
    {
        var (a, b) = (Drive("F:"), Drive("G:"));
        a.Disturb = Slow(); b.Disturb = Slow();
        var steps = new List<(string Step, double Fraction)>();
        var r = await Test(a, b).RunAsync(new Inline(steps));
        Assert.True(r.Advice == DriveTest.Advice.Worth && !r.Disturbs && !r.SameCable, $"{r.Gain}");
        Assert.Equal(["Laufwerk F: liest allein", "Laufwerk G: liest allein", "Alle Laufwerke lesen gleichzeitig", "prüft"], steps.Select(s => s.Step).Distinct());
        Assert.All(steps.Zip(steps.Skip(1)), p => Assert.True(p.Second.Fraction >= p.First.Fraction - 0.05));
        var report = DriveTest.Report(r, "1.2.3", ["F: Nur dieses Laufwerk ging auf."]);
        Assert.Contains("F: Modell F:, SATA", report);
        Assert.Contains("lohnt sich", report);
        Assert.DoesNotContain("falsch gelesene", report);
    }

    [Fact]
    public async Task AmSelbenKabelBringtEsNichts()
    {
        var cable = new object();
        var (a, b) = (Drive("F:", "0.0"), Drive("G:", "0.0"));
        a.Disturb = Slow(cable); b.Disturb = Slow(cable);
        var r = await Test(a, b).RunAsync(null);
        Assert.True(r.Advice != DriveTest.Advice.Worth && r.SameCable, $"{r.Gain}");
        Assert.Contains("teilen sich ein Kabel", DriveTest.Report(r, "1", []));
    }

    /// <summary>Fehler zählen nur gegen das gleichzeitige Lesen, wenn sie einzeln ausbleiben.</summary>
    [Fact]
    public async Task StörungenWerdenDemRichtigenZugeordnet()
    {
        var (a, b) = (Drive("F:"), Drive("G:"));
        var together = false;
        var first = Demo.Toc.AudioTracks.First().Offset + 52;
        a.Disturb = (sector, data) =>
        {
            Slow()(sector, data);
            // Während das andere Laufwerk liest, kommt eine Stelle falsch an.
            if (sector == first && Volatile.Read(ref together)) data.Span[5] ^= 1;
        };
        var r = await Test(a, b).RunAsync(new Steps(s => Volatile.Write(ref together, s == "Alle Laufwerke lesen gleichzeitig")));
        Assert.Equal((1, 0), (r.Lines[0].Disturbed, r.Lines[0].Unsure));
        Assert.Equal(DriveTest.Advice.No, r.Advice);

        // Eine Stelle, die immer anders ankommt, liegt an der CD.
        var n = (byte)0;
        a.Disturb = (sector, data) => { Slow()(sector, data); if (sector == first) data.Span[5] ^= ++n; };
        b.Disturb = Slow();
        r = await Test(a, b).RunAsync(null);
        Assert.Equal((0, 1, false), (r.Lines[0].Disturbed, r.Lines[0].Unsure, r.Disturbs));
    }

    [Fact]
    public async Task LesefehlerHängerUndAbbruch()
    {
        var (a, b) = (Drive("F:"), Drive("G:"));
        a.Disturb = (_, _) => throw new IOException("kaputt");
        var r = await Test(a, b).RunAsync(null);
        Assert.True(r.Lines[0].Alone is { Speed: 0, Errors: 10 } && r.Advice == DriveTest.Advice.No);

        using var free = new ManualResetEventSlim();
        a.Disturb = (_, _) => free.Wait(5000);
        await Assert.ThrowsAsync<IOException>(() => Test(a, b).RunAsync(null));
        free.Set();

        a.Disturb = Slow();
        using var stop = new CancellationTokenSource(100);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Test(a, b).RunAsync(null, stop.Token));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Test(a).RunAsync(null));
    }

    [Fact]
    public async Task AuswerfenWirdEinzelnGeprüft()
    {
        var (a, b) = (Drive("F:"), Drive("G:"));
        Assert.Equal(["F: Nur dieses Laufwerk ging auf.", "G: Nur dieses Laufwerk ging auf."], await Test(a, b).EjectAsync());
        Assert.Equal((1, 1), (a.Ejected, b.Ejected));
    }

    [Fact]
    public void ModellUndAnschlussWerdenGelesen()
    {
        var data = new byte[100];
        void Put(int at, int value) => BitConverter.TryWriteBytes(data.AsSpan(at), value);
        void Text(int at, string t) => System.Text.Encoding.ASCII.GetBytes(t).CopyTo(data, at);
        Put(12, 40); Put(16, 50); Put(20, 70); Put(24, 80); Put(28, 11);
        Text(40, "HL-DT-ST"); Text(50, "BD-RE  BH16NS55 "); Text(70, "1.05"); Text(80, "GEHEIM");
        Assert.Equal(new("HL-DT-ST BD-RE  BH16NS55 1.05", "SATA"), WindowsDrive.ParseDetails(data, "1.0"));
        Put(28, 2);
        Assert.Equal("1.0", WindowsDrive.ParseDetails(data, "1.0")!.Cable);
        Assert.Null(WindowsDrive.ParseDetails(data.AsSpan(0, 20), ""));
    }

    private sealed class Inline(List<(string, double)> steps) : IProgress<(string Step, double Fraction)>
    {
        public void Report((string Step, double Fraction) value) { lock (steps) steps.Add(value); }
    }
}
