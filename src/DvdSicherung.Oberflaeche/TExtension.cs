namespace DvdSicherung.Oberflaeche;

/// <summary>Übersetzter Text im XAML, zum Beispiel Content="{l:T 'Ordner öffnen'}".</summary>
public sealed class TExtension(string text)
{
    public string ProvideValue(IServiceProvider _) => T(text);
}
