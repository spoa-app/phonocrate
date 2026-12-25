using System.Buffers.Binary;
using System.Text;

namespace DvdSicherung;

/// <summary>Eine Datei auf der Disc. Abschnitte sind Position und Länge in Byte, leer bei Zugriff über das Betriebssystem.</summary>
public sealed record DiscDatei(string Pfad, long Groesse, IReadOnlyList<(long Position, long Laenge)> Abschnitte, string? Systempfad = null);

/// <summary>Bezeichnung, Dateiliste und Art einer Disc.</summary>
public sealed class DiscInhalt
{
    private readonly IDiscQuelle _quelle;
    private readonly Dictionary<string, DiscDatei> _nachPfad;

    private DiscInhalt(IDiscQuelle quelle, string? bezeichnung, List<DiscDatei> dateien, List<string> verzeichnisse, bool hatUdf, bool hatIso)
    {
        _quelle = quelle;
        Bezeichnung = string.IsNullOrWhiteSpace(bezeichnung) ? "DVD" : bezeichnung.Trim();
        Dateien = dateien;
        Verzeichnisse = verzeichnisse;
        HatUdf = hatUdf;
        HatIso9660 = hatIso;
        _nachPfad = new(StringComparer.OrdinalIgnoreCase);
        foreach (var d in dateien) _nachPfad.TryAdd(d.Pfad, d);
        IstVideo = Finde("VIDEO_TS/VIDEO_TS.IFO") != null;
    }

    public string Bezeichnung { get; }
    public IReadOnlyList<DiscDatei> Dateien { get; }
    public IReadOnlyList<string> Verzeichnisse { get; }
    public bool IstVideo { get; }
    public bool HatUdf { get; }
    public bool HatIso9660 { get; }

    public DiscDatei? Finde(string pfad) => _nachPfad.GetValueOrDefault(pfad);

    public Stream Oeffnen(DiscDatei datei) => datei.Systempfad is { } pfad
        ? new FileStream(pfad, FileMode.Open, FileAccess.Read, FileShare.Read)
        : new AbschnittStream(_quelle, datei);

    public static DiscInhalt Lesen(IDiscQuelle quelle)
    {
        byte[]? haupt = null, joliet = null;
        var udf = false;
        var sektor = new byte[Sektor.Groesse];
        // Ab Sektor 16 stehen die Kennungen der Dateisysteme, je eine pro Sektor.
        for (var i = 16; i < 64 && (i + 1L) * Sektor.Groesse <= quelle.Groesse; i++)
        {
            quelle.Lesen((long)i * Sektor.Groesse, sektor);
            var kennung = Encoding.ASCII.GetString(sektor, 1, 5);
            if (kennung is "NSR02" or "NSR03") udf = true;
            else if (kennung == "CD001")
            {
                if (sektor[0] == 1) haupt ??= sektor.ToArray();
                else if (sektor[0] == 2 && sektor[88] == '%' && sektor[89] == '/' && sektor[90] is (byte)'@' or (byte)'C' or (byte)'E')
                    joliet ??= sektor.ToArray();
            }
            else if (kennung is not ("BEA01" or "TEA01" or "BOOT2")) break;
        }

        // Ein reines UDF oder eine Daten-Disc mit UDF liest das Betriebssystem vollständiger als der ISO-Teil.
        var verzeichnisse = new List<string>();
        var isoDateien = haupt == null ? [] : LiesVerzeichnisse(quelle, joliet ?? haupt, joliet != null, verzeichnisse);
        var istVideo = isoDateien.Any(d => d.Pfad.Equals("VIDEO_TS/VIDEO_TS.IFO", StringComparison.OrdinalIgnoreCase));
        if ((haupt == null || udf && !istVideo) && quelle.Dateisystempfad is { } wurzel)
        {
            isoDateien = LiesUeberSystem(wurzel);
            verzeichnisse = Directory.EnumerateDirectories(wurzel, "*", SearchOption.AllDirectories)
                .Select(d => Path.GetRelativePath(wurzel, d).Replace('\\', '/')).ToList();
        }

        var bezeichnung = quelle.Bezeichnung;
        if (string.IsNullOrWhiteSpace(bezeichnung) && haupt != null)
        {
            bezeichnung = joliet != null
                ? Encoding.BigEndianUnicode.GetString(joliet, 40, 32)
                : Encoding.Latin1.GetString(haupt, 40, 32);
            bezeichnung = bezeichnung.TrimEnd(' ', '\0');
        }
        return new DiscInhalt(quelle, bezeichnung, isoDateien, verzeichnisse, udf, haupt != null);
    }

    private static List<DiscDatei> LiesUeberSystem(string wurzel) =>
        new DirectoryInfo(wurzel).EnumerateFiles("*", SearchOption.AllDirectories)
            .Select(f => new DiscDatei(Path.GetRelativePath(wurzel, f.FullName).Replace('\\', '/'), f.Length, [], f.FullName))
            .ToList();

    private static List<DiscDatei> LiesVerzeichnisse(IDiscQuelle quelle, byte[] kopf, bool joliet, List<string> verzeichnisse)
    {
        var dateien = new List<DiscDatei>();
        var offen = new Stack<(string Pfad, long Sektor, long Laenge)>();
        var besucht = new HashSet<long>();
        offen.Push(("", U32(kopf, 158), U32(kopf, 166)));
        while (offen.TryPop(out var v))
        {
            if (!besucht.Add(v.Sektor)) continue;
            if (v.Laenge > 64 << 20 || (v.Sektor * Sektor.Groesse) + v.Laenge > quelle.Groesse)
                throw new SicherungsFehler(T("Das Inhaltsverzeichnis der Disc ist beschädigt."));
            var daten = new byte[(v.Laenge + Sektor.Groesse - 1) / Sektor.Groesse * Sektor.Groesse];
            quelle.Lesen(v.Sektor * Sektor.Groesse, daten);
            List<(long, long)>? abschnitte = null;
            for (var p = 0; p < daten.Length;)
            {
                int laenge = daten[p];
                if (laenge == 0) { p = (p / Sektor.Groesse + 1) * Sektor.Groesse; continue; }
                if (laenge < 34 || p + laenge > daten.Length || 33 + daten[p + 32] > laenge)
                    throw new SicherungsFehler(T("Das Inhaltsverzeichnis der Disc ist beschädigt."));
                var roh = daten.AsSpan(p + 33, daten[p + 32]);
                var merkmale = daten[p + 25];
                long start = U32(daten, p + 2) + daten[p + 1], groesse = U32(daten, p + 10);
                p += laenge;
                if (roh.Length == 1 && roh[0] <= 1) continue; // "." und ".."
                var name = joliet ? Encoding.BigEndianUnicode.GetString(roh) : Encoding.Latin1.GetString(roh);
                var semikolon = name.LastIndexOf(';');
                if (semikolon > 0) name = name[..semikolon];
                name = name.TrimEnd('.').Replace('/', '_');
                var pfad = v.Pfad.Length == 0 ? name : v.Pfad + "/" + name;
                if ((merkmale & 2) != 0) { verzeichnisse.Add(pfad); offen.Push((pfad, start, groesse)); continue; }
                // Dateien über 4 GB bestehen aus mehreren Einträgen hintereinander.
                (abschnitte ??= []).Add((start * Sektor.Groesse, groesse));
                if ((merkmale & 0x80) != 0) continue;
                dateien.Add(new DiscDatei(pfad, abschnitte.Sum(a => a.Item2), abschnitte));
                abschnitte = null;
            }
        }
        return dateien;
    }

    private static uint U32(byte[] d, int p) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(p));

    /// <summary>Liest eine Datei, die aus Abschnitten auf der Disc besteht.</summary>
    private sealed class AbschnittStream(IDiscQuelle quelle, DiscDatei datei) : Stream
    {
        private readonly byte[] _puffer = new byte[64 * Sektor.Groesse];
        private long _pufferStart = -1;
        private int _pufferLaenge;

        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => datei.Groesse;
        public override long Position { get; set; }

        public override int Read(Span<byte> ziel)
        {
            var rest = Position;
            foreach (var (position, laenge) in datei.Abschnitte)
            {
                if (rest >= laenge) { rest -= laenge; continue; }
                var absolut = position + rest;
                if (_pufferStart < 0 || absolut < _pufferStart || absolut >= _pufferStart + _pufferLaenge)
                {
                    var start = absolut / Sektor.Groesse * Sektor.Groesse;
                    var ende = Math.Min((position + laenge + Sektor.Groesse - 1) / Sektor.Groesse * Sektor.Groesse, start + _puffer.Length);
                    _pufferStart = -1;
                    quelle.Lesen(start, _puffer.AsSpan(0, (int)(ende - start)));
                    (_pufferStart, _pufferLaenge) = (start, (int)(ende - start));
                }
                var ab = (int)(absolut - _pufferStart);
                var n = (int)Math.Min(ziel.Length, Math.Min(_pufferLaenge - ab, laenge - rest));
                _puffer.AsSpan(ab, n).CopyTo(ziel);
                Position += n;
                return n;
            }
            return 0;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => Position + offset,
            _ => Length + offset,
        };

        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
