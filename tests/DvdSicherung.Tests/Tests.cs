using System.Security.Cryptography;
using DvdSicherung;
using Xunit;

namespace Tests;

/// <summary>Laufwerk, dessen Disc sich im Test austauschen, beschädigen und schützen lässt.</summary>
sealed class TestLaufwerk(string? iso) : ILaufwerk
{
    public string? Iso = iso;
    public MedienArt Art = MedienArt.Dvd;
    public HashSet<long> Defekt = [];
    public Dictionary<long, int> KurzDefekt = [];
    public long? VerschluesselterSektor;
    public bool? MeldetSchutz;
    public int Auswuerfe;
    public int Bremse;
    /// <summary>Solange geschlossen, kehrt kein Lesezugriff zurück.</summary>
    public readonly ManualResetEventSlim Antwortet = new(true);
    public string Buchstabe = "Test";

    public string Name => Buchstabe;
    public string? MediumKennung() => Iso;
    public MedienArt ErmittleMedienArt() => Art;
    public IDiscQuelle Oeffnen() => new Quelle(this, new AbbildQuelle(Iso!));
    public void Auswerfen() => Auswuerfe++;

    private sealed class Quelle(TestLaufwerk l, AbbildQuelle q) : IDiscQuelle
    {
        public long Groesse => q.Groesse;
        public string? Bezeichnung => null;
        public string? Dateisystempfad => null;
        public bool? LaufwerkMeldetKopierschutz => l.MeldetSchutz;
        public void Dispose() => q.Dispose();

        public void Lesen(long position, Span<byte> puffer)
        {
            l.Antwortet.Wait();
            Assert.Equal(0, position % 2048);
            Assert.Equal(0, puffer.Length % 2048);
            for (var s = position / 2048; s < (position + puffer.Length) / 2048; s++)
            {
                if (l.Defekt.Contains(s)) throw new IOException("CRC-Fehler");
                if (l.KurzDefekt.GetValueOrDefault(s) > 0) { l.KurzDefekt[s]--; throw new IOException("CRC-Fehler"); }
            }
            if (l.Bremse > 0) Thread.Sleep(l.Bremse);
            q.Lesen(position, puffer);
            if (l.VerschluesselterSektor is { } v && v * 2048 >= position && v * 2048 < position + puffer.Length)
            {
                var p = puffer[(int)(v * 2048 - position)..];
                new byte[] { 0, 0, 1, 0xBA }.CopyTo(p);
                p[13] = 0xF8;
                new byte[] { 0, 0, 1, 0xE0, 7, 0xEC, 0xB1 }.CopyTo(p[14..]);
            }
        }
    }
}

public sealed class SicherungsTests : IDisposable
{
    internal static readonly string Beispiele = SucheBeispiele();
    private static readonly string Daten = Path.Combine(Beispiele, "Daten-DVD.iso"), Video = Path.Combine(Beispiele, "Video-DVD.iso");
    private readonly string _ziel = Directory.CreateTempSubdirectory("dvd").FullName;
    private readonly Einstellungen _e;

    public SicherungsTests() => _e = new() { Zielordner = _ziel, FilmMindestlaengeSekunden = 6, Mp4Tempo = "ultrafast", FormateVideoDvd = [Format.Iso] };
    public void Dispose() => Directory.Delete(_ziel, true);

    private static string SucheBeispiele()
    {
        var d = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(d, "beispiele"))) d = Path.GetDirectoryName(d)!;
        return Path.Combine(d, "beispiele");
    }

    private Ergebnis Sichere(TestLaufwerk l, CancellationToken t = default) => new Sicherer(_e).Sichern(l, t);
    private string[] Uebrig() => Directory.EnumerateFileSystemEntries(_ziel).ToArray();
    private string Pfad(params string[] p) => Path.Combine([_ziel, .. p]);
    private static long VobSektor()
    {
        using var q = new AbbildQuelle(Video);
        return DiscInhalt.Lesen(q).Finde("VIDEO_TS/VTS_01_1.VOB")!.Abschnitte[0].Position / 2048;
    }

    [Fact]
    public void DatenDvdAlsIsoUndOrdner()
    {
        _e.FormateDatenDvd = [Format.Iso, Format.Ordner];
        var l = new TestLaufwerk(Daten);
        var r = Sichere(l);
        Assert.Equal(Status.Gesichert, r.Status);
        Assert.Equal(1, l.Auswuerfe);
        var iso = Pfad("FOTOS 2024", "FOTOS 2024.iso");
        Assert.Equal(File.ReadAllBytes(Daten), File.ReadAllBytes(iso));
        Assert.StartsWith(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Daten))), File.ReadAllText(iso + ".sha256"));
        var ordner = Pfad("FOTOS 2024", "FOTOS 2024");
        Assert.Equal("Grüße\n", File.ReadAllText(Path.Combine(ordner, "Fotos", "Ägypten", "Brief an Oma.txt")));
        Assert.Equal(200000, new FileInfo(Path.Combine(ordner, "Fotos", "bild.jpg")).Length);
        Assert.Equal(0, new FileInfo(Path.Combine(ordner, "null.txt")).Length);
        Assert.True(Directory.Exists(Path.Combine(ordner, "leer")));
    }

    [Fact]
    public void FragenLaesstDieWahl()
    {
        var gefragt = new List<Rueckfrage>();
        Ergebnis Mit(Enum antwort) => new Sicherer(_e) { Fragen = (f, _) => { gefragt.Add(f); return antwort; } }.Sichern(new TestLaufwerk(Daten));
        _e.BeiBereitsGesicherterDisc = BeiBereitsGesicherterDisc.Fragen;
        Assert.Equal(Status.Gesichert, Mit(BeiBereitsGesicherterDisc.Ueberspringen).Status);
        Assert.Empty(gefragt);
        Assert.Equal(Status.BereitsGesichert, Mit(BeiBereitsGesicherterDisc.Ueberspringen).Status);
        Assert.Contains("FOTOS 2024", gefragt.Single().Text);
        Assert.Equal(Status.Gesichert, Mit(BeiBereitsGesicherterDisc.ErneutSichern).Status);
        Assert.True(Directory.Exists(Pfad("FOTOS 2024 (2)")));
        // Ohne jemanden zum Fragen gilt der vorsichtige Weg.
        Assert.Equal(Status.BereitsGesichert, Sichere(new TestLaufwerk(Daten)).Status);

        (_e.BeiBereitsGesicherterDisc, _e.BeiVorhandenemOrdner) = (BeiBereitsGesicherterDisc.ErneutSichern, BeiVorhandenemOrdner.Fragen);
        Assert.Equal(Status.Fehlgeschlagen, Mit(BeiVorhandenemOrdner.Abbrechen).Status);
        Assert.Equal(2, Uebrig().Count(Directory.Exists));
        Assert.StartsWith(Pfad("FOTOS 2024") + Path.DirectorySeparatorChar, Mit(BeiVorhandenemOrdner.Ueberschreiben).Pfade[0]);
        Assert.StartsWith(Pfad("FOTOS 2024 (3)"), Sichere(new TestLaufwerk(Daten)).Pfade[0]);
    }

    [Fact]
    public void TitellisteDerVideoDvd()
    {
        using var q = new AbbildQuelle(Video);
        var i = DiscInhalt.Lesen(q);
        Assert.True(i.IstVideo);
        var t = VideoTitel.Lesen(i);
        Assert.Equal(2, t.Count);
        Assert.Equal(8, t[0].Dauer.TotalSeconds, 0.5);
        Assert.Equal(2, t[0].Kapitel.Count);
        Assert.Equal(["de", "en"], t[0].Tonspuren.Select(s => s.Sprache));
    }

    [Theory]
    [InlineData(Format.Mp4, "mp4")]
    [InlineData(Format.Mkv, "mkv")]
    public void FilmeUeberDerMindestlaenge(Format format, string endung)
    {
        _e.FormateVideoDvd = [format];
        var r = Sichere(new(Video));
        Assert.Equal(Status.Gesichert, r.Status);
        Assert.Empty(r.Hinweise); // Darin stünde auch eine abweichende Länge.
        Assert.Equal([Pfad("BEISPIELFILM", "BEISPIELFILM - Titel 01." + endung)], r.Pfade);
        Assert.Single(Directory.GetFiles(Pfad("BEISPIELFILM")));
    }

    [Fact]
    public void OhneFfmpegBleibtDasIso()
    {
        _e.FfmpegPfad = "gibt-es-nicht";
        _e.FormateVideoDvd = [Format.Mp4];
        var r = Sichere(new(Video));
        Assert.Equal(Status.Fehlgeschlagen, r.Status);
        Assert.Contains("ffmpeg", r.Meldung);
        Assert.Empty(Uebrig());
        _e.FormateVideoDvd = [Format.Mp4, Format.Iso];
        Assert.Equal(Status.TeilweiseGesichert, Sichere(new(Video)).Status);
    }

    [Theory]
    [InlineData(Format.Iso)]
    [InlineData(Format.Ordner)]
    [InlineData(Format.Mp4)]
    public void KopierschutzMittenImFilm(Format format)
    {
        // Der Sektor liegt neben der Stichprobe und fällt deshalb erst beim Kopieren auf.
        _e.FormateVideoDvd = [format];
        using (var q = new AbbildQuelle(Video))
            Assert.True(DiscInhalt.Lesen(q).Finde("VIDEO_TS/VTS_01_1.VOB")!.Groesse / 2048 >= 300);
        var l = new TestLaufwerk(Video) { VerschluesselterSektor = VobSektor() + 1 };
        using (var q = l.Oeffnen()) Assert.False(Kopierschutz.IstGeschuetzt(q, DiscInhalt.Lesen(q)));
        var r = Sichere(l);
        Assert.Equal(Status.Kopiergeschuetzt, r.Status);
        Assert.Empty(r.Pfade);
        Assert.Empty(Uebrig());
        Assert.Equal(0, l.Auswuerfe);
    }

    [Fact]
    public void KopierschutzVorabErkannt()
    {
        Assert.Equal(Status.Kopiergeschuetzt, Sichere(new(Video) { VerschluesselterSektor = VobSektor() }).Status);
        Assert.Equal(Status.Kopiergeschuetzt, Sichere(new(Video) { MeldetSchutz = true }).Status);
        Assert.Empty(Uebrig());
    }

    [Fact]
    public void UnlesbareFilmeWerdenErklaert()
    {
        var l = new TestLaufwerk(Video);
        for (var s = VobSektor(); s < new FileInfo(Video).Length / 2048; s++) l.Defekt.Add(s);
        var r = Sichere(l);
        Assert.Equal(Status.Fehlgeschlagen, r.Status);
        Assert.Contains("kopiergeschützt", r.Meldung);
    }

    [Fact]
    public void Lesefehler()
    {
        var sektor = new FileInfo(Daten).Length / 2048 - 60;
        Assert.Equal(Status.Gesichert, Sichere(new(Daten) { KurzDefekt = { [sektor] = 3 } }).Status);
        Directory.Delete(Pfad("FOTOS 2024"), true);

        var r = Sichere(new(Daten) { Defekt = [sektor] });
        Assert.Equal(Status.Fehlgeschlagen, r.Status);
        Assert.Contains($"Sektor {sektor}", r.Meldung);
        Assert.False(Directory.Exists(Pfad("FOTOS 2024")));

        _e.BeiLesefehler = BeiLesefehler.Auffuellen;
        r = Sichere(new(Daten) { Defekt = [sektor] });
        Assert.Equal(Status.MitLesefehlernGesichert, r.Status);
        var soll = File.ReadAllBytes(Daten);
        Array.Clear(soll, (int)sektor * 2048, 2048);
        Assert.Equal(soll, File.ReadAllBytes(r.Pfade[0]));
        // Eine lückenhafte Sicherung gilt nicht als erledigt.
        Assert.Equal(Status.Gesichert, Sichere(new(Daten)).Status);
    }

    [Fact]
    public void SchonGesichertUndVorhandenerOrdner()
    {
        Sichere(new(Daten));
        Assert.Equal(Status.BereitsGesichert, Sichere(new(Daten)).Status);
        _e.BeiBereitsGesicherterDisc = BeiBereitsGesicherterDisc.ErneutSichern;
        Assert.Contains("FOTOS 2024 (2)", Sichere(new(Daten)).Pfade[0]);
        _e.BeiVorhandenemOrdner = BeiVorhandenemOrdner.Abbrechen;
        Assert.Equal(Status.Fehlgeschlagen, Sichere(new(Daten)).Status);
        _e.BeiVorhandenemOrdner = BeiVorhandenemOrdner.Ueberschreiben;
        Assert.Equal(Pfad("FOTOS 2024", "FOTOS 2024.iso"), Sichere(new(Daten)).Pfade[0]);
    }

    [Fact]
    public void MusterUndUnterordner()
    {
        _e.Ordnermuster = @"{art}\{datum} {label}";
        _e.Dateimuster = "Sicherung {label}";
        var r = Sichere(new(Daten));
        Assert.Equal(Pfad("Daten", $"{DateTime.Now:yyyy-MM-dd} FOTOS 2024", "Sicherung FOTOS 2024.iso"), r.Pfade[0]);
    }

    [Fact]
    public void AbbruchRaeumtAuf()
    {
        using var c = new CancellationTokenSource();
        c.Cancel();
        Assert.Equal(Status.Abgebrochen, Sichere(new(Daten), c.Token).Status);
        Assert.Empty(Uebrig());
    }

    [Fact]
    public void CdUndLeereDisc()
    {
        Assert.Equal(Status.KeineDvd, Sichere(new(Daten) { Art = MedienArt.Cd }).Status);
        var leer = Pfad("leer.iso");
        File.WriteAllBytes(leer, new byte[1 << 20]);
        Assert.Equal(Status.Fehlgeschlagen, Sichere(new(leer)).Status);
    }

    [Theory]
    [InlineData("a:b/c?", "a_b_c_")]
    [InlineData("CON", "_CON")]
    [InlineData("..", "_")]
    [InlineData("Film. ", "Film")]
    public void Namen(string ein, string aus) => Assert.Equal(aus, Namensmuster.Bereinigen(ein));

    [Fact]
    public void EinstellungenSpeichernUndPruefen()
    {
        var pfad = Pfad("e.json");
        _e.Mit("formatevideodvd", "Mp4, Iso").Mit("Auswerfen", "Nie").Mit("AbfrageSekunden", "0,5").Mit("Mp4Entflechten", "nein").Speichern(pfad);
        var e = Einstellungen.Laden(pfad);
        Assert.Equal([Format.Mp4, Format.Iso], e.FormateVideoDvd);
        Assert.Equal((Auswerfen.Nie, 0.5, false), (e.Auswerfen, e.AbfrageSekunden, e.Mp4Entflechten));
        foreach (var (n, w) in new[] { ("Quatsch", "1"), ("Auswerfen", "Vielleicht"), ("Ordnermuster", "{foo}"), ("FormateDatenDvd", "Mp4"), ("Mp4Qualitaet", "99"), ("Mp4Entflechten", "x"), ("Titelmuster", "{label}") })
            Assert.Throws<SicherungsFehler>(() => e.Mit(n, w));
        File.WriteAllText(pfad, """{ "Zielordnr": "x" }""");
        Assert.Throws<SicherungsFehler>(() => Einstellungen.Laden(pfad));
    }

    [Fact]
    public void WaechterMeldetJedeDiscEinmal()
    {
        var l = new TestLaufwerk(null);
        var n = 0;
        var w = new Waechter(() => [l], _ => { n++; throw new IOException("darf nicht stören"); }, _ => { });
        w.Runde(); Assert.Equal(0, n);
        l.Iso = "a"; w.Runde(); w.Runde(); Assert.Equal(1, n);
        l.Iso = "b"; w.Runde(); Assert.Equal(2, n);
        l.Iso = null; w.Runde(); l.Iso = "b"; w.Runde(); Assert.Equal(3, n);
    }
}
