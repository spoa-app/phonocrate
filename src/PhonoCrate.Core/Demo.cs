using System.Net;
using System.Text;
using System.Text.Json;

namespace PhonoCrate.Core;

/// <summary>Simuliertes Laufwerk mit künstlich erzeugten Tönen. Für den Demomodus und die Tests.</summary>
public sealed class SimulatedDrive(Toc toc, string name = "Demo") : IDiscDrive
{
    private uint? _state = 1;

    public string Name => name;
    public Toc Toc { get; private set; } = toc;
    public int Ejected { get; private set; }
    public int Reads { get; private set; }
    /// <summary>Wird vor jedem Lesen aufgerufen und kann die Daten eines Sektors stören oder einen Fehler auslösen.</summary>
    public Action<int, Memory<byte>>? Disturb { get; set; }

    /// <summary>Was die Daten neben der Musik zu angehobenen Höhen sagen.</summary>
    public bool? Emphasis { get; set; }
    public bool? ReadEmphasis(int sector) => Emphasis;

    public DriveDetails? About { get; set; }
    public DriveDetails? Details() => About;
    public string? DataFolder { get; set; }

    public uint? MediaState() => _state;
    public Toc ReadToc() => Toc;
    public void SetSpeed(int factor) { }
    public void Eject() { Ejected++; _state = null; }
    public void Insert(Toc t) { Toc = t; _state = (uint)(Environment.TickCount | 1); }

    public void ReadSectors(int sector, int count, Span<byte> target)
    {
        if (_state == null) throw new IOException("Keine CD im Laufwerk.");
        if (sector < 150 || sector + count > Toc.LeadOut) throw new IOException($"Sektor {sector} liegt außerhalb der CD.");
        Reads++;
        var one = new byte[2352];
        for (var i = 0; i < count; i++)
        {
            Fill(sector + i, one);
            Disturb?.Invoke(sector + i, one);
            one.CopyTo(target[(i * 2352)..]);
        }
    }

    /// <summary>Der Inhalt hängt nur von der Position ab, deshalb lässt sich jede Stelle nachprüfen.</summary>
    public void Fill(int sector, Span<byte> target)
    {
        var track = Toc.Tracks.LastOrDefault(t => t.Offset <= sector) ?? Toc.Tracks[0];
        var frequency = 220.0 * Math.Pow(2, (track.Number * 3 % 12) / 12.0);
        for (var i = 0; i < 588; i++)
        {
            var x = (sector * 588L + i) * 2 * Math.PI / 44100;
            BitConverter.TryWriteBytes(target[(i * 4)..], (short)(6000 * Math.Sin(x * frequency)));
            BitConverter.TryWriteBytes(target[(i * 4 + 2)..], (short)(6000 * Math.Sin(x * frequency * 1.5)));
        }
    }
}

/// <summary>Erfundene CD samt Antworten der Internetdienste, damit sich alles ohne Laufwerk und Internet ausprobieren lässt.</summary>
public static class Demo
{
    public static Toc Toc { get; } = MakeToc(8, 6, 10, 7);
    private static readonly string[] Titles = ["Guten Morgen", "Regen auf Blech", "Was nun?", "Nachtzug: Teil 1/2"];

    public static Toc MakeToc(params int[] seconds)
    {
        var tracks = new List<TocTrack>();
        var position = 150;
        for (var i = 0; i < seconds.Length; i++)
        {
            tracks.Add(new TocTrack(i + 1, position, true));
            position += seconds[i] * 75;
        }
        return new Toc(tracks, position);
    }

    public static byte[] CoverImage()
    {
        using var s = typeof(Demo).Assembly.GetManifestResourceStream("demo-cover.jpg")!;
        var data = new byte[s.Length];
        s.ReadExactly(data);
        return data;
    }

    /// <summary>Dieselbe Musik in einer Pressung, deren Kennung niemand kennt. Löst die Nachfrage aus.</summary>
    public static Toc UnknownToc { get; } = MakeToc(8, 7, 10, 7);

    /// <summary>Prüfsummen der simulierten CD, wie sie ein Laufwerk mit anderem Versatz geliefert hätte.</summary>
    public static byte[] ChecksumAnswer(int shift = 30, int wrongTrack = 0, int copies = 12)
    {
        var drive = new SimulatedDrive(Toc);
        var all = new byte[Toc.LeadOut * 2352];
        for (var i = 150; i < Toc.LeadOut; i++) drive.Fill(i, all.AsSpan(i * 2352, 2352));
        var total = (Toc.LeadOut - 150) * 588;
        var values = Toc.Tracks.Select((t, i) =>
        {
            var from = t.Offset * 588 + (i == 0 ? 5880 : 0) + shift;
            var to = Toc.EndOf(t) * 588 - (i == Toc.Tracks.Count - 1 ? 5880 + total % 5880 : 0) + shift;
            var crc = ~Crc32.Update(0xFFFFFFFF, all.AsSpan(from * 4, (to - from) * 4));
            return (t.Number == wrongTrack ? crc ^ 1 : crc).ToString("x8");
        });
        return Encoding.UTF8.GetBytes($"<ctdb xmlns=\"http://db.cuetools.net/ns/mmd-1.0#\"><entry confidence=\"{copies}\" trackcrcs=\"{string.Join(' ', values)}\"/></ctdb>");
    }

    public static byte[] SingleRelease()
    {
        using var all = JsonDocument.Parse(MusicBrainzAnswer(1));
        return Encoding.UTF8.GetBytes(all.RootElement.GetProperty("releases")[0].GetRawText());
    }

    public static byte[] MusicBrainzAnswer(int count = 2)
    {
        var artist = new[] { new { name = "Die Demoband", joinphrase = "" } };
        object Release(string id, string country, string date, bool front) => new Dictionary<string, object>
        {
            ["id"] = id, ["title"] = "Testsignale", ["date"] = date, ["country"] = country, ["status"] = "Official",
            ["artist-credit"] = artist,
            ["release-group"] = new Dictionary<string, object> { ["id"] = "00000000-0000-4000-8000-0000000000aa", ["first-release-date"] = "2024-03-01" },
            ["cover-art-archive"] = new { front },
            ["genres"] = new[] { new { name = "electronic", count = 3 }, new { name = "ambient", count = 1 } },
            ["media"] = new[]
            {
                new
                {
                    position = 1, format = "CD", discs = new[] { new { id = Toc.MusicBrainzId } },
                    tracks = Titles.Select((t, i) => new Dictionary<string, object>
                    {
                        ["position"] = i + 1, ["title"] = t, ["artist-credit"] = artist,
                        ["length"] = Toc.LengthOf(Toc.Tracks[i]).TotalMilliseconds,
                        ["recording"] = new { id = $"00000000-0000-4000-8000-00000000000{i + 1}" },
                    }),
                },
            },
        };
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            id = Toc.MusicBrainzId,
            releases = new[]
            {
                Release("00000000-0000-4000-8000-0000000000b1", "DE", "2024-03-01", true),
                Release("00000000-0000-4000-8000-0000000000b2", "US", "2025-01-10", false),
            }.Take(count).Reverse(),
        });
    }

    public sealed class Handler : HttpMessageHandler
    {
        /// <summary>Erkennt die Lieder der Demo-CD an ihrer Länge.</summary>
        private static byte[] SoundAnswer(HttpRequestMessage request)
        {
            var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            var track = Toc.AudioTracks.FirstOrDefault(t => body.Contains($"duration={(int)Math.Round(Toc.LengthOf(t).TotalSeconds)}&"));
            return Encoding.UTF8.GetBytes(track == null ? """{"status":"ok","results":[]}""" : $$"""
                {"status":"ok","results":[{"id":"1","score":{{(track.Number == 4 ? "0.6" : "0.97")}},"recordings":[{"id":"{{track.Number}}","sources":9,"title":"{{Titles[track.Number - 1]}}","artists":[{"name":"Die Demoband"}],
                "releasegroups":[{"id":"g","title":"Testsignale","type":"Album","artists":[{"name":"Die Demoband"}]}]}]}]}
                """);
        }

        private static byte[] LibraryAnswer() => """
            <searchRetrieveResponse xmlns="http://www.loc.gov/zing/srw/"><records><record><recordData><record xmlns="http://www.loc.gov/MARC21/slim">
            <controlfield tag="001">123456789</controlfield><datafield tag="245"><subfield code="a">Testsignale</subfield><subfield code="c">Die Demoband. Gelesen von Otto Muster</subfield></datafield>
            <datafield tag="264"><subfield code="b">Hörprobe</subfield><subfield code="c">[2011]</subfield></datafield>
            <datafield tag="700"><subfield code="a">Beispiel, Eva</subfield><subfield code="e">Sprecher</subfield><subfield code="4">nrt</subfield></datafield></record></recordData></record></records></searchRetrieveResponse>
            """u8.ToArray();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            byte[]? body = uri.AbsolutePath.Contains("/discid/") ? MusicBrainzAnswer(uri.AbsolutePath.EndsWith(UnknownToc.MusicBrainzId) ? 0 : 2)
                : uri.AbsolutePath == "/ws/2/release" ? MusicBrainzAnswer(1)
                : uri.AbsolutePath.StartsWith("/ws/2/release/") ? SingleRelease()
                : uri.Host == "services.dnb.de" ? LibraryAnswer()
                : uri.Host == "db.cue.tools" ? ChecksumAnswer()
                : uri.Host == "api.acoustid.org" ? SoundAnswer(request)
                : uri.Host == "coverartarchive.org" ? CoverImage() : null;
            return Task.FromResult(new HttpResponseMessage(body == null ? HttpStatusCode.NotFound : HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(body ?? Encoding.UTF8.GetBytes("")),
            });
        }
    }
}
