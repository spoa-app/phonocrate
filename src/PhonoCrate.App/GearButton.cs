using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Das Zahnrad für die Einstellungen. Es bleibt farbig, solange eine neue Version bereitsteht.</summary>
public sealed class GearButton : Button
{
    // Acht Zähne, eigene Zeichnung.
    private static readonly Geometry Gear = Geometry.Parse("F0 M20.16,10.00 L23.47,10.27 L23.47,13.73 L20.16,14.00 L19.18,16.36 L21.34,18.88 L18.88,21.34 L16.36,19.18 L14.00,20.16 L13.73,23.47 L10.27,23.47 L10.00,20.16 L7.64,19.18 L5.12,21.34 L2.66,18.88 L4.82,16.36 L3.84,14.00 L0.53,13.73 L0.53,10.27 L3.84,10.00 L4.82,7.64 L2.66,5.12 L5.12,2.66 L7.64,4.82 L10.00,3.84 L10.27,0.53 L13.73,0.53 L14.00,3.84 L16.36,4.82 L18.88,2.66 L21.34,5.12 L19.18,7.64 Z M8.2,12 A3.8,3.8 0 1 0 15.8,12 A3.8,3.8 0 1 0 8.2,12 Z");

    protected override Type StyleKeyOverride => typeof(Button);

    public GearButton()
    {
        (Width, Height, Padding) = (40, 36, default);
        (HorizontalContentAlignment, VerticalContentAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        Content = new PathIcon { Width = 18, Height = 18, Data = Gear };
        // Ein Zahnrad allein sagt nicht jedem etwas: Der Hinweis erscheint auch bei der Bedienung mit der Tastatur.
        GotFocus += (_, e) => { if (e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional) ToolTip.SetIsOpen(this, true); };
        LostFocus += (_, _) => ToolTip.SetIsOpen(this, false);
        Mark(null);
    }

    public void Mark(AppUpdate.Release? release)
    {
        Classes.Set("accent", release != null);
        var name = release == null ? T("Einstellungen") : $"{T("Einstellungen")}. {(Updater.Installed != null ? Updater.InstalledText : T($"Version {release.Version} ist da."))}";
        Zugang.Benenne(this, name);
        ToolTip.SetTip(this, name);
    }
}
