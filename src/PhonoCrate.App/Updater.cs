using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Merkt sich bis zum Neustart, dass eine neue Version lädt oder schon installiert ist. Kein Fenster muss dafür offen bleiben.</summary>
public static class Updater
{
    public static AppUpdate.Release? Loading { get; private set; }
    /// <summary>Liegt schon auf der Platte und läuft nach einem Neustart.</summary>
    public static AppUpdate.Release? Installed { get; private set; }
    public static double Fraction { get; private set; }
    /// <summary>Warum es zuletzt nicht ging.</summary>
    public static string Problem { get; private set; } = "";
    /// <summary>Kommt im Fensterfaden.</summary>
    public static event Action? Changed;
    public static Action Restart { get; set; } = Program.Restart;

    public static string InstalledText => Installed is { } i ? T($"Version {i.Version} ist installiert und läuft nach einem Neustart.") : "";

    public static async Task InstallAsync(AppUpdate.Release release, string exe)
    {
        if (Loading != null || Installed != null) return;
        Show(release, null, "");
        try
        {
            using var http = OnlineData.CreateClient();
            await new AppUpdate(http).InstallAsync(release, exe, new Progress<double>(f => { if (Loading != null) { Fraction = f; Changed?.Invoke(); } }));
            Show(null, release, "");
        }
        catch (IOException e) { Show(null, null, e.Message); }
    }

    public static void Show(AppUpdate.Release? loading, AppUpdate.Release? installed, string problem)
    {
        (Loading, Installed, Problem, Fraction) = (loading, installed, problem, 0);
        Changed?.Invoke();
    }
}
