using Microsoft.Data.Sqlite;

namespace PhonoCrate.Core;

/// <summary>Öffnet die Datenbank der Sammlung am eingestellten Ort und lässt sie dorthin umziehen.</summary>
public static class DatabasePlace
{
    public const string FileName = "sammlung.db";

    /// <param name="Folder">Hier liegt die Datenbank jetzt.</param>
    /// <param name="Problem">Was nicht ging, sonst leer.</param>
    /// <param name="Leftover">Die alte Datei nach einem Umzug. Sie darf weg, sobald der neue Ort gespeichert ist.</param>
    public sealed record Opened(CollectionDatabase Database, string Folder, string Problem = "", string? Leftover = null);

    /// <summary>Wie Open, wartet aber nicht ewig: Ein getrenntes Netzlaufwerk kann einen Zugriff ohne Fehlermeldung festhalten.</summary>
    /// <param name="open">Nur für Tests.</param>
    public static Opened OpenInTime(string home, string wanted, string current, TimeSpan limit, Func<Opened>? open = null)
    {
        var opening = Task.Factory.StartNew(open ?? (() => Open(home, wanted, current)), TaskCreationOptions.LongRunning);
        if (Task.WhenAny(opening, Task.Delay(limit)).GetAwaiter().GetResult() == opening) return opening.GetAwaiter().GetResult();
        // Kommt sie später doch noch, bleibt sie bis zum nächsten Start unbenutzt.
        opening.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result.Database.Dispose(); else _ = t.Exception; });
        return new(new CollectionDatabase(), current, Unusable(current, T("Das Laufwerk antwortet nicht.")));
    }

    /// <summary>Kommt immer mit einer benutzbaren Datenbank zurück, notfalls mit einer im Arbeitsspeicher.</summary>
    /// <param name="home">Der Ordner der Einstellungen, dort liegt sie ohne eigene Angabe.</param>
    /// <param name="wanted">Der eingestellte Ordner.</param>
    /// <param name="current">Der Ordner, in dem sie zuletzt lag.</param>
    public static Opened Open(string home, string wanted, string current)
    {
        var problem = "";
        try
        {
            if (!Folders.Same(wanted, current))
            {
                var (from, to) = (Path.Combine(current, FileName), Path.Combine(wanted, FileName));
                if (!Folders.Reachable(Path.GetPathRoot(Path.GetFullPath(wanted))!)) throw new IOException(T("Das Laufwerk ist nicht erreichbar."));
                Directory.CreateDirectory(wanted);
                // Eine Datenbank, die dort schon liegt, gilt. Der Abgleich mit den Albumordnern bringt sie auf den neuesten Stand.
                if (!File.Exists(to) && File.Exists(from)) Copy(from, to);
                var moved = new CollectionDatabase(to);
                if (moved.Problem == "") return new(moved, wanted, Leftover: from);
                moved.Dispose();
                throw new IOException(moved.Problem);
            }
        }
        catch (Exception e) when (e is SqliteException or IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            problem = T($"Die Datenbank der Sammlung konnte nicht nach {wanted} umziehen und bleibt vorerst in {current}: {e.Message}");
        }
        try
        {
            if (!Folders.Same(current, home) && !Folders.Reachable(Path.GetPathRoot(Path.GetFullPath(current))!)) throw new IOException(T("Das Laufwerk ist nicht erreichbar."));
            Directory.CreateDirectory(current);
            var database = new CollectionDatabase(Path.Combine(current, FileName));
            return new(database, current, problem != "" ? problem : database.Problem == "" ? "" : Unusable(current, database.Problem));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return new(new CollectionDatabase(), current, Unusable(current, e.Message)); }
    }

    private static string Unusable(string folder, string reason) =>
        T($"Die Datenbank der Sammlung in {folder} ist gerade nicht benutzbar: {reason} Bis zum nächsten Start arbeitet PhonoCrate ohne sie.");

    /// <summary>Kopiert über SQLite, damit auch ein unterbrochener Schreibvorgang richtig ankommt. Unter dem endgültigen Namen erscheint nur eine vollständige Kopie.</summary>
    private static void Copy(string from, string to)
    {
        var part = to + ".teil";
        File.Delete(part);
        static SqliteConnection Connect(string path)
        {
            var db = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false, DefaultTimeout = 10 }.ToString());
            db.Open();
            return db;
        }
        using (var source = Connect(from))
        using (var target = Connect(part)) source.BackupDatabase(target);
        File.Move(part, to);
    }
}
