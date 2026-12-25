using System.Globalization;

namespace PhonoCrate.Core;

public enum BackupRhythm { Off, OnConnect, Daily, Weekly, Monthly }

public enum AutoBackupState
{
    /// <summary>Nichts zu tun.</summary>
    Idle,
    /// <summary>Vollständig gesichert.</summary>
    Done,
    /// <summary>Es gibt noch keine erste, von Hand gestartete Sicherung.</summary>
    NeedsFirst,
    /// <summary>Etwas ist ungewöhnlich. Ohne Rückfrage wird nichts übertragen.</summary>
    Question,
    /// <summary>Die Platte war lange nicht da.</summary>
    Overdue,
    Failed,
}

/// <param name="Finished">Zeitpunkt der letzten vollständigen Sicherung, falls er neu bekannt ist.</param>
public sealed record AutoBackupResult(AutoBackupState State, string Text = "", DateTime? Finished = null);

/// <summary>Sichert die Sammlung von selbst, sobald es fällig ist und Sammlung und Platte erreichbar sind.</summary>
public sealed class AutoBackup(Func<Settings> settings)
{
    private DateTime _notBefore = DateTime.MinValue;
    private bool _wasThere;
    private DateTime _remindAfter = DateTime.MinValue;

    /// <summary>Nach geänderten Einstellungen gelten alte Wartezeiten nicht mehr.</summary>
    public void Reset() => (_notBefore, _remindAfter) = (DateTime.MinValue, DateTime.MinValue);

    /// <summary>Ist nach dem Zeitplan eine Sicherung fällig? War die Platte zum Termin nicht da, bleibt sie es, bis die Platte kommt.</summary>
    public static bool IsDue(BackupRhythm rhythm, int fromHour, DateTime? last, DateTime now)
    {
        if (last is not { } l) return true;
        var next = rhythm switch { BackupRhythm.Daily => l.Date.AddDays(1), BackupRhythm.Weekly => l.Date.AddDays(7), _ => l.Date.AddMonths(1) };
        return now >= next.AddHours(fromHour);
    }

    /// <summary>Sieht nach und sichert, wenn nötig. Läuft im Hintergrund und wird regelmäßig aufgerufen.</summary>
    public AutoBackupResult Check(DateTime now, IProgress<(string Text, double Fraction)>? progress = null, CancellationToken ct = default)
    {
        var s = settings();
        if (s.BackupRhythm == BackupRhythm.Off || s.BackupFolder.Trim() == "" || now < _notBefore) return new(AutoBackupState.Idle);
        var onConnect = s.BackupRhythm == BackupRhythm.OnConnect;
        // Solange nichts fällig ist, bleiben NAS und Platte in Ruhe.
        if (!onConnect && !IsDue(s.BackupRhythm, s.BackupFromHour, s.LastBackup, now)) return new(AutoBackupState.Idle);

        var target = Backup.Locate(s.BackupFolder, s.EffectiveCollectionFolder);
        var connected = target != null && !_wasThere;
        _wasThere = target != null;
        if (target == null) return Missing(s, now);
        var last = Backup.LastFinished(target);
        // Kurz nach einer Sicherung, etwa nach einem Neustart des Programms, lohnt sich keine weitere.
        if (onConnect ? !connected || last > now.AddHours(-1) : !IsDue(s.BackupRhythm, s.BackupFromHour, last, now)) return new(AutoBackupState.Idle, Finished: last);
        if (!Directory.Exists(s.EffectiveCollectionFolder))
        {
            // Beim nächsten Nachsehen gilt die Platte wieder als frisch angesteckt.
            _wasThere = false;
            return new(AutoBackupState.Idle, Finished: last);
        }

        try
        {
            var backup = new Backup(s.EffectiveCollectionFolder, target);
            progress?.Report((T("Sammlung und Sicherung werden verglichen …"), 0));
            var plan = backup.Scan(ct);
            if (plan.Warning != "") return Later(now, new(AutoBackupState.Question, T("Automatisches Sichern angehalten. ") + plan.Warning));
            backup.Run(plan, progress, ct);
            var failed = plan.Steps.Count(x => x.Error != "");
            if (failed > 0) return Retry(now, T($"{failed} von {plan.Steps.Count} Dateien ließen sich nicht sichern. In einer Stunde folgt der nächste Versuch."));
            var text = plan.Steps.Count switch { 0 => T("Die Sicherung ist auf dem neuesten Stand."), 1 => T("1 Datei gesichert und geprüft."), var n => T($"{n} Dateien gesichert und geprüft.") };
            return new(AutoBackupState.Done, text, Backup.LastFinished(target));
        }
        catch (OperationCanceledException) { _notBefore = now.AddHours(12); throw; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return Retry(now, T($"Automatisches Sichern ging nicht: {e.Message}")); }
    }

    private AutoBackupResult Missing(Settings s, DateTime now)
    {
        if (s.LastBackup is not { } last)
            return Later(now, new(AutoBackupState.NeedsFirst, T("Zum automatischen Sichern fehlt noch die erste Sicherung, oder die Platte ist nicht angeschlossen.")));
        var patience = s.BackupRhythm switch { BackupRhythm.Daily => 7, BackupRhythm.Weekly => 14, _ => 45 };
        if ((now - last).TotalDays < patience || now < _remindAfter) return new(AutoBackupState.Idle);
        _remindAfter = now.AddDays(1);
        return new(AutoBackupState.Overdue, T($"Die letzte Sicherung ist vom {last.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)}. Schließ die Platte an, dann geht es von selbst weiter."));
    }

    private AutoBackupResult Later(DateTime now, AutoBackupResult r) { _notBefore = now.AddDays(1); return r; }
    private AutoBackupResult Retry(DateTime now, string text)
    {
        _notBefore = now.AddHours(1);
        _wasThere = false;
        return new(AutoBackupState.Failed, text);
    }
}
