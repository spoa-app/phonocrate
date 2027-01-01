namespace PhonoCrate.App;

/// <summary>Ein Fenster, das Dateien kopiert, verschiebt oder löscht und dabei nicht nebenbei zugehen soll.</summary>
public interface IWorking
{
    bool Working { get; }
}
