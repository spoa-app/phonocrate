using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PhonoCrate.Core;

/// <summary>Suchangaben. Jedes Wort darf mitten in Titel, Künstler, Album, Genre oder Jahr stehen.</summary>
public sealed record SearchQuery(string Text = "", int? YearFrom = null, int? YearTo = null)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && YearFrom == null && YearTo == null;
}

public sealed record TrackHit(string RecordPath, int Number, string Title, string Artist, int Seconds);

/// <summary>
/// SQLite-Datenbank mit allen Alben und Titeln. Maßgeblich bleiben die cd-info.json in den Albumordnern:
/// Die Datenbank lässt sich daraus jederzeit neu aufbauen und macht Suche und Start schnell.
/// </summary>
public sealed class CollectionDatabase : IDisposable
{
    private const int Schema = 3;
    private readonly SqliteConnection _db;
    private readonly Lock _lock = new();
    /// <summary>Warum die Datei nicht benutzt wird, sonst leer.</summary>
    public string Problem { get; } = "";

    /// <summary>Ohne Pfad liegt die Datenbank nur im Arbeitsspeicher.</summary>
    public CollectionDatabase(string? path = null)
    {
        if (path != null)
            try { _db = Open(path); return; }
            // Nur eine wirklich beschädigte Datei wird ersetzt. Ist sie gesperrt oder das Laufwerk gestört, bleibt sie liegen, und es geht diesmal im Arbeitsspeicher weiter.
            catch (SqliteException e) when (e.SqliteErrorCode is not (1 or 11 or 26)) { Problem = e.Message; }
            catch (SqliteException first)
            {
                // Beschädigt: weglegen und neu aufbauen. Es gehen keine Daten verloren.
                SqliteConnection.ClearAllPools();
                try { File.Move(path, path + ".defekt", true); _db = Open(path); return; }
                catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException) { Problem = $"{first.Message} {e.Message}"; }
            }
        _db = Open(":memory:");
    }

    private static SqliteConnection Open(string path)
    {
        var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, DefaultTimeout = 10 }.ToString());
        try
        {
            db.Open();
            using var c = db.CreateCommand();
            c.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt32(c.ExecuteScalar());
            c.CommandText = (version == Schema ? "" : version is 1 or 2 ? (version == 1 ? "ALTER TABLE album ADD COLUMN cover INTEGER;" : "") + "ALTER TABLE album ADD COLUMN qualitaet TEXT;" : "DROP TABLE IF EXISTS titel; DROP TABLE IF EXISTS album;") + $"""
                CREATE TABLE IF NOT EXISTS album (
                    pfad TEXT PRIMARY KEY, zielordner TEXT NOT NULL, stand TEXT NOT NULL, ordner TEXT NOT NULL,
                    kuenstler TEXT NOT NULL, album TEXT NOT NULL, jahr INTEGER, genre TEXT NOT NULL, cd INTEGER NOT NULL, cds INTEGER NOT NULL,
                    disc_id TEXT NOT NULL, gespeichert_am TEXT NOT NULL, formate TEXT NOT NULL, vollstaendig TEXT NOT NULL, daten TEXT NOT NULL, cover INTEGER, qualitaet TEXT);
                CREATE TABLE IF NOT EXISTS titel (
                    pfad TEXT NOT NULL REFERENCES album(pfad) ON DELETE CASCADE, nr INTEGER NOT NULL, titel TEXT NOT NULL, kuenstler TEXT NOT NULL,
                    sekunden INTEGER NOT NULL, suchtext TEXT NOT NULL, PRIMARY KEY (pfad, nr));
                CREATE INDEX IF NOT EXISTS album_zielordner ON album(zielordner);
                PRAGMA foreign_keys = ON;
                PRAGMA user_version = {Schema};
                """;
            c.ExecuteNonQuery();
            return db;
        }
        catch { db.Dispose(); throw; }
    }

    public void Dispose() { lock (_lock) _db.Dispose(); }

    /// <summary>Kleinbuchstaben ohne Akzente, damit „Bjork“ auch „Björk“ findet.</summary>
    public static string Fold(string text)
    {
        var sb = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c == 'ß' ? "ss" : c.ToString());
        return sb.ToString();
    }

    private SqliteCommand Command(string sql, params (string Name, object? Value)[] values)
    {
        var c = _db.CreateCommand();
        c.CommandText = sql;
        foreach (var (name, value) in values) c.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return c;
    }

    /// <summary>Alle bekannten Alben eines Zielordners, je mit dem Stand, zu dem sie gelesen wurden.</summary>
    internal Dictionary<string, (string Stamp, CollectionItem Item)> Load(string root)
    {
        lock (_lock)
        {
            var result = new Dictionary<string, (string, CollectionItem)>(StringComparer.OrdinalIgnoreCase);
            using var c = Command("SELECT pfad, stand, formate, vollstaendig, daten, cover, qualitaet FROM album WHERE zielordner = $r", ("$r", root));
            using var r = c.ExecuteReader();
            while (r.Read())
            {
                static HashSet<string> List(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
                try
                {
                    var item = new CollectionItem { RecordPath = r.GetString(0), Record = AlbumRecord.Parse(r.GetString(4)), Formats = List(r.GetString(2)), CompleteFormats = List(r.GetString(3)), HasCover = r.IsDBNull(5) ? null : r.GetBoolean(5),
                        Qualities = r.IsDBNull(6) ? null : JsonSerializer.Deserialize<Dictionary<int, Quality>>(r.GetString(6)) };
                    // Ohne Angabe zu Cover oder Qualität, etwa aus einer älteren Version, wird das Album noch einmal gelesen.
                    result[item.RecordPath] = (item.HasCover == null || item.Qualities == null ? "" : r.GetString(1), item);
                }
                catch (JsonException) { }
            }
            return result;
        }
    }

    internal void Save(string root, IEnumerable<(string Stamp, CollectionItem Item)> changed, IEnumerable<string> removed)
    {
        lock (_lock)
        {
            using var transaction = _db.BeginTransaction();
            foreach (var path in removed)
            {
                using var c = Command("DELETE FROM album WHERE pfad = $p", ("$p", path));
                c.ExecuteNonQuery();
            }
            foreach (var (stamp, i) in changed)
            {
                using (var delete = Command("DELETE FROM album WHERE pfad = $p", ("$p", i.RecordPath))) delete.ExecuteNonQuery();
                var a = i.Album;
                int? year = a.Year.Length >= 4 && int.TryParse(a.Year[..4], out var y) ? y : null;
                using (var c = Command("INSERT INTO album VALUES ($p, $r, $s, $o, $k, $a, $j, $g, $cd, $cds, $d, $am, $f, $v, $daten, $c, $q)",
                    ("$p", i.RecordPath), ("$r", root), ("$s", stamp), ("$o", i.Folder), ("$k", a.Artist), ("$a", a.Title), ("$j", year), ("$g", a.Genre), ("$cd", a.DiscNumber), ("$cds", a.DiscCount),
                    ("$d", i.Record.Approximate ? "" : i.Record.MusicBrainzDiscId), ("$am", i.Record.SavedAt.ToString("s")), ("$f", string.Join(' ', i.Formats.Order())),
                    ("$v", string.Join(' ', i.CompleteFormats.Order())), ("$daten", i.Record.ToJson()), ("$c", i.HasCover), ("$q", i.Qualities == null ? null : JsonSerializer.Serialize(i.Qualities)))) c.ExecuteNonQuery();
                var toc = i.Record.Toc;
                foreach (var t in toc.AllAudio.DistinctBy(t => t.Number))
                {
                    var info = a.Tracks.FirstOrDefault(x => x.Number == t.Number);
                    var artist = info?.Artist is { Length: > 0 } own ? own : a.Artist;
                    using var c = Command("INSERT INTO titel VALUES ($p, $n, $t, $k, $s, $x)", ("$p", i.RecordPath), ("$n", t.Number), ("$t", info?.Title ?? ""), ("$k", artist),
                        ("$s", (int)toc.LengthOf(t).TotalSeconds), ("$x", Fold($"{info?.Title}\n{artist}\n{a.Artist}\n{a.Title}\n{a.Genre}\n{a.Year}\n{a.Narrator}")));
                    c.ExecuteNonQuery();
                }
            }
            transaction.Commit();
        }
    }

    private static (string Sql, List<(string, object?)> Values) Filter(SearchQuery q, string root, Func<string, string> word)
    {
        var values = new List<(string, object?)> { ("$r", root) };
        var sql = new StringBuilder("a.zielordner = $r");
        if (q.YearFrom != null) { sql.Append(" AND a.jahr >= $von"); values.Add(("$von", q.YearFrom)); }
        if (q.YearTo != null) { sql.Append(" AND a.jahr <= $bis"); values.Add(("$bis", q.YearTo)); }
        var words = Fold(q.Text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < words.Length; i++)
        {
            sql.Append(" AND ").Append(word($"$w{i}"));
            values.Add(($"$w{i}", "%" + words[i].Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%"));
        }
        return (sql.ToString(), values);
    }

    /// <summary>Titel, auf die alle Suchwörter passen.</summary>
    public List<TrackHit> FindTracks(string root, SearchQuery q, int limit = 1000)
    {
        lock (_lock)
        {
            var (where, values) = Filter(q, root, w => $"t.suchtext LIKE {w} ESCAPE '\\'");
            using var c = Command($"SELECT t.pfad, t.nr, t.titel, t.kuenstler, t.sekunden FROM titel t JOIN album a ON a.pfad = t.pfad WHERE {where} "
                                  + $"ORDER BY t.titel COLLATE NOCASE, a.jahr, t.pfad, t.nr LIMIT {limit}", [.. values]);
            using var r = c.ExecuteReader();
            var hits = new List<TrackHit>();
            while (r.Read()) hits.Add(new(r.GetString(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetInt32(4)));
            return hits;
        }
    }

    /// <summary>Alben, in denen jedes Suchwort irgendwo vorkommt, auch in verschiedenen Titeln.</summary>
    public HashSet<string> FindAlbums(string root, SearchQuery q)
    {
        lock (_lock)
        {
            var (where, values) = Filter(q, root, w => $"EXISTS (SELECT 1 FROM titel t WHERE t.pfad = a.pfad AND t.suchtext LIKE {w} ESCAPE '\\')");
            using var c = Command($"SELECT a.pfad FROM album a WHERE {where}", [.. values]);
            using var r = c.ExecuteReader();
            var hits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (r.Read()) hits.Add(r.GetString(0));
            return hits;
        }
    }
}
