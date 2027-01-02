namespace PhonoCrate.Core;

/// <summary>Je Band die Mitte in Hertz und die Anhebung in Dezibel.</summary>
public sealed record ToneCurve(double[] Centers, double[] Bands)
{
    public bool Same(ToneCurve other) => Centers.AsSpan().SequenceEqual(other.Centers) && Bands.AsSpan().SequenceEqual(other.Bands);

    /// <summary>Dieselbe Kurve mit anderen Bändern. Dazwischen wird geradlinig ergänzt, je Oktave gleich weit.</summary>
    public ToneCurve At(double[] centers) => centers.AsSpan().SequenceEqual(Centers) ? this : new(centers, [.. centers.Select(Value)]);

    private double Value(double hertz)
    {
        if (Centers.Length == 0) return 0;
        var i = Array.FindIndex(Centers, c => c >= hertz);
        if (i <= 0) return i == 0 ? Bands[0] : Bands[^1];
        var part = Math.Log2(hertz / Centers[i - 1]) / Math.Log2(Centers[i] / Centers[i - 1]);
        return Math.Round(Bands[i - 1] + (Bands[i] - Bands[i - 1]) * part, 1);
    }
}

/// <summary>Eine eigene Klangvorlage.</summary>
public sealed record SoundPreset(string Name, double[] Centers, double[] Bands);

/// <summary>Klang der Wiedergabe. Wirkt nur beim Hören, nie auf Dateien, Kopien oder die Seite im Browser.</summary>
public sealed record EqualizerSettings
{
    public const double Most = 12;
    public const int MostBands = 31;
    /// <summary>Zehn Bänder, je eine Oktave auseinander.</summary>
    public static readonly double[] Usual = [31.25, 62.5, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
    /// <summary>Mitgeliefert. Die Kennung steht in den Einstellungen, der Name kommt aus der eingestellten Sprache.</summary>
    private static readonly (string Id, double[] Bands)[] BuiltIn =
    [
        ("neutral", new double[10]),
        ("bass", [6, 6, 5, 3, 1, 0, 0, 0, 0, 0]),
        ("treble", [0, 0, 0, 0, 0, 1, 2, 4, 5, 6]),
        ("rock", [4, 4, 3, 1, -1, -1, 1, 3, 4, 4]),
        ("pop", [-1, 0, 1, 2, 3, 3, 2, 1, 0, 0]),
        ("classical", [2, 2, 1, 0, 0, 0, 0, 1, 2, 3]),
        ("speech", [-8, -6, -3, 0, 2, 3, 4, 3, 0, -3]),
    ];

    public bool On { get; init; }
    /// <summary>Gewählte Vorlage, leer bei selbst eingestellten Reglern.</summary>
    public string Preset { get; init; } = "neutral";
    public double[] Centers { get; init; } = Usual;
    public double[] Bands { get; init; } = new double[10];
    public SoundPreset[] Own { get; init; } = [];
    /// <summary>Nimmt je Bereich die Vorlage aus <see cref="Areas"/>. Ab Werk aus.</summary>
    public bool ByArea { get; init; }
    /// <summary>Kennung des Bereichs und Vorlage. Was fehlt, klingt wie eingestellt.</summary>
    public Dictionary<string, string> Areas { get; init; } = new() { [Area.Classical.Id] = "classical", [Area.Audiobook.Id] = "speech" };

    /// <summary>Übliche Aufteilungen, die Mitten liegen auf den Normfrequenzen.</summary>
    public static readonly double[][] Layouts =
    [
        [60, 230, 910, 3600, 14000], Usual,
        [25, 40, 63, 100, 160, 250, 400, 630, 1000, 1600, 2500, 4000, 6300, 10000, 16000],
        [20, 25, 31.5, 40, 50, 63, 80, 100, 125, 160, 200, 250, 315, 400, 500, 630, 800, 1000, 1250, 1600, 2000, 2500, 3150, 4000, 5000, 6300, 8000, 10000, 12500, 16000, 20000],
    ];

    /// <summary>Andere Bänder mit möglichst demselben Klang. Null, wenn sie sich nicht eignen.</summary>
    public EqualizerSettings? With(IEnumerable<double> centers)
    {
        var tidy = centers.Where(double.IsFinite).Select(c => Math.Clamp(Math.Round(c, 2), 20, 20000)).Distinct().Order().ToArray();
        if (tidy.Length is 0 or > MostBands) return null;
        return this with { Centers = tidy, Bands = new ToneCurve(Centers, Bands).At(tidy).Bands };
    }

    private const string OwnMark = "own:";
    public static string IdOf(SoundPreset own) => OwnMark + own.Name;
    /// <summary>Alle Vorlagen mit Kennung und Namen, die eigenen zuletzt.</summary>
    public List<(string Id, string Name)> Presets() => [.. BuiltIn.Select(b => (b.Id, NameOf(b.Id))), .. Own.Select(o => (IdOf(o), o.Name))];
    private static string NameOf(string id) => id switch
    {
        "bass" => T("Bass anheben"), "treble" => T("Höhen anheben"), "rock" => "Rock", "pop" => "Pop", "classical" => T("Klassik"), "speech" => T("Sprache und Hörbuch"), _ => T("Neutral"),
    };
    /// <summary>Die Vorlage, umgerechnet auf die eingestellten Bänder.</summary>
    public ToneCurve? Find(string id)
    {
        if (id.StartsWith(OwnMark, StringComparison.Ordinal)) return Own.FirstOrDefault(o => IdOf(o) == id) is { } own ? new ToneCurve(own.Centers, own.Bands).At(Centers) : null;
        return BuiltIn.FirstOrDefault(b => b.Id == id).Bands is { } bands ? new ToneCurve(Usual, bands).At(Centers) : null;
    }

    /// <summary>Was für ein Stück aus diesem Bereich gilt. Ausgeschaltet sind alle Bänder null.</summary>
    public ToneCurve Curve(Area? area) => !On ? new(Centers, new double[Centers.Length]) : ByArea && area != null && Areas.TryGetValue(area.Id, out var id) && Find(id) is { } own ? own : new(Centers, Bands);

    /// <summary>Bringt von Hand eingetragene Werte in den erlaubten Bereich.</summary>
    public EqualizerSettings Checked()
    {
        var (centers, bands) = Tidy(Centers, Bands);
        return this with
        {
            Preset = Preset ?? "", Centers = centers, Bands = bands, Areas = Areas ?? [],
            Own = [.. (Own ?? []).Where(o => !string.IsNullOrWhiteSpace(o?.Name)).DistinctBy(o => o.Name).Select(o => { var (c, b) = Tidy(o.Centers, o.Bands); return new SoundPreset(o.Name, c, b); })],
        };
    }

    private static (double[] Centers, double[] Bands) Tidy(double[]? centers, double[]? bands)
    {
        if (centers is not { Length: > 0 and <= MostBands } || centers.Any(c => !(c is >= 20 and <= 20000)) || centers.Zip(centers.Skip(1)).Any(p => p.First >= p.Second)) centers = Usual;
        return (centers, [.. centers.Select((_, i) => bands != null && i < bands.Length && double.IsFinite(bands[i]) ? Math.Clamp(bands[i], -Most, Most) : 0)]);
    }
}

/// <summary>
/// Glockenfilter hintereinander, einer je Band. Damit ein angehobenes Band nicht übersteuert, wird das Ganze um die höchste Anhebung leiser.
/// Regler wirken gleitend, damit nichts knackt. Ohne Anhebung bleibt der Ton Bit für Bit gleich.
/// </summary>
public sealed class Equalizer
{
    private sealed record Goal(ToneCurve Curve, double Headroom);
    private volatile Goal _goal = new(new(EqualizerSettings.Usual, new double[EqualizerSettings.Usual.Length]), 0);
    private double[] _centers = EqualizerSettings.Usual, _now = new double[EqualizerSettings.Usual.Length];
    private double _headroom;
    // Je Band b0 b1 b2 a1 a2, dazu je Kanal zwei Speicher.
    private double[] _c = new double[EqualizerSettings.Usual.Length * 5], _z = new double[EqualizerSettings.Usual.Length * 4];

    public void Set(ToneCurve curve)
    {
        if (!curve.Same(_goal.Curve)) _goal = new(new([.. curve.Centers], [.. curve.Bands]), Peak(curve));
    }

    /// <summary>Die höchste Anhebung in Dezibel. Benachbarte Bänder überlagern sich und liegen zusammen höher als jeder einzelne Regler.</summary>
    public static double Peak(ToneCurve curve)
    {
        if (curve.Bands.All(b => b <= 0)) return 0;
        var most = 0.0;
        for (var i = 0; i <= 240; i++) most = Math.Max(most, Response(curve, 20 * Math.Pow(1000, i / 240.0)));
        return most;
    }

    /// <summary>Wirkung aller Filter bei einer Frequenz, in Dezibel.</summary>
    public static double Response(ToneCurve curve, double hertz)
    {
        var w = 2 * Math.PI * Math.Min(hertz, Sound.Rate * 0.499) / Sound.Rate;
        var (z1, z2) = (System.Numerics.Complex.FromPolarCoordinates(1, -w), System.Numerics.Complex.FromPolarCoordinates(1, -2 * w));
        var sum = 0.0;
        Span<double> c = stackalloc double[5];
        for (var b = 0; b < curve.Bands.Length; b++)
        {
            if (curve.Bands[b] == 0) continue;
            Shape(c, curve.Centers, b, curve.Bands[b]);
            sum += 20 * Math.Log10(((c[0] + c[1] * z1 + c[2] * z2) / (1 + c[3] * z1 + c[4] * z2)).Magnitude);
        }
        return sum;
    }

    private static void Shape(Span<double> c, double[] centers, int band, double gain)
    {
        // Die Glocke ist so breit wie der Abstand zu den Nachbarn.
        var (low, high) = (centers[Math.Max(0, band - 1)], centers[Math.Min(centers.Length - 1, band + 1)]);
        var octaves = centers.Length == 1 ? 1 : Math.Clamp(Math.Log2(high / low) / (band == 0 || band == centers.Length - 1 ? 1 : 2), 0.2, 3);
        var q = 0.78 * Math.Sqrt(Math.Pow(2, octaves)) / (Math.Pow(2, octaves) - 1);
        var a = Math.Pow(10, gain / 40);
        var w = 2 * Math.PI * Math.Min(centers[band], Sound.Rate * 0.47) / Sound.Rate;
        var (alpha, cos) = (Math.Sin(w) / (2 * q), Math.Cos(w));
        var a0 = 1 + alpha / a;
        (c[0], c[1], c[2], c[3], c[4]) = ((1 + alpha * a) / a0, -2 * cos / a0, (1 - alpha * a) / a0, -2 * cos / a0, (1 - alpha / a) / a0);
    }

    /// <summary>Alle Regler stehen auf null und nichts schwingt mehr nach.</summary>
    private bool Still => _headroom == 0 && Array.TrueForAll(_now, g => g == 0) && Array.TrueForAll(_z, z => z == 0);

    /// <summary>Läuft im Faden der Tonausgabe, immer über kurze Blöcke.</summary>
    public void Apply(Span<float> block)
    {
        var goal = _goal;
        var (bands, headroom) = (goal.Curve.Bands, goal.Headroom);
        if (!goal.Curve.Centers.AsSpan().SequenceEqual(_centers))
        {
            // Andere Bänder: Erst gleiten die alten auf null, dann übernehmen die neuen.
            if (Still)
                (_centers, _now, _c, _z) = (goal.Curve.Centers, new double[bands.Length], new double[bands.Length * 5], new double[bands.Length * 4]);
            else (bands, headroom) = (new double[_now.Length], 0);
        }
        var (from, moved) = (_headroom, false);
        // Höchstens ein Dezibel je Block, und alle kommen zugleich an. Sonst wäre es unterwegs zu laut.
        var blocks = Math.Abs(headroom - _headroom) / 2;
        for (var b = 0; b < _now.Length; b++) blocks = Math.Max(blocks, Math.Abs(bands[b] - _now[b]));
        blocks = Math.Ceiling(blocks);
        for (var b = 0; b < _now.Length; b++)
        {
            if (_now[b] == bands[b]) continue;
            _now[b] = blocks <= 1 ? bands[b] : _now[b] + (bands[b] - _now[b]) / blocks;
            Shape(_c.AsSpan(b * 5, 5), _centers, b, _now[b]);
            moved = true;
        }
        _headroom = blocks <= 1 ? headroom : _headroom + (headroom - _headroom) / blocks;
        if (!moved && from == 0 && Still) return;
        var frames = block.Length / 2;
        var (start, end) = (Math.Pow(10, -from / 20), Math.Pow(10, -_headroom / 20));
        for (var i = 0; i < frames; i++)
        {
            var volume = start + (end - start) * (i + 1) / frames;
            (block[2 * i], block[2 * i + 1]) = ((float)(block[2 * i] * volume), (float)(block[2 * i + 1] * volume));
        }
        for (var b = 0; b < _now.Length; b++)
        {
            // Auch auf null gestellt schwingt ein Filter noch kurz aus. Sofort abgeschaltet würde es knacken.
            if (_now[b] == 0 && !_z.AsSpan(b * 4, 4).ContainsAnyExcept(0)) continue;
            var (b0, b1, b2, a1, a2) = (_c[b * 5], _c[b * 5 + 1], _c[b * 5 + 2], _c[b * 5 + 3], _c[b * 5 + 4]);
            var (l1, l2, r1, r2) = (_z[b * 4], _z[b * 4 + 1], _z[b * 4 + 2], _z[b * 4 + 3]);
            for (var i = 0; i < block.Length; i += 2)
            {
                double l = block[i], r = block[i + 1];
                var (lo, ro) = (b0 * l + l1, b0 * r + r1);
                (l1, l2) = (b1 * l - a1 * lo + l2, b2 * l - a2 * lo);
                (r1, r2) = (b1 * r - a1 * ro + r2, b2 * r - a2 * ro);
                (block[i], block[i + 1]) = ((float)lo, (float)ro);
            }
            // Winzige Reste in der Stille kosten sonst viel Rechenzeit.
            var least = _now[b] == 0 ? 1e-6 : 1e-15;
            double Calm(double v) => Math.Abs(v) < least || !double.IsFinite(v) ? 0 : v;
            (_z[b * 4], _z[b * 4 + 1], _z[b * 4 + 2], _z[b * 4 + 3]) = (Calm(l1), Calm(l2), Calm(r1), Calm(r2));
        }
    }
}
