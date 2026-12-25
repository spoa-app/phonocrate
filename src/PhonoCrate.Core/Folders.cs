namespace PhonoCrate.Core;

/// <summary>Bis 0.12.0 hieß das Programm CD-Ripper. Was es unter diesem Namen angelegt hat, bleibt liegen und wird weiter benutzt.</summary>
public static class Folders
{
    /// <summary>Der Ordner mit dem neuen Namen, außer es gibt nur den mit dem alten.</summary>
    public static string Pick(string parent, string name, string oldName)
    {
        var (current, old) = (Path.Combine(parent, name), Path.Combine(parent, oldName));
        return !Directory.Exists(current) && Directory.Exists(old) ? old : current;
    }
}
