using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;

namespace DvdSicherung.Oberflaeche;

/// <summary>Namen für Bildschirmleseprogramme und eine sinnvolle Reihenfolge für die Tabulatortaste.</summary>
public static class Zugang
{
    /// <summary>Einmal beim Start aufrufen, gilt dann für alle Fenster.</summary>
    public static void Einrichten()
    {
        // Den Fokus bekommt das innere Textfeld, das von seinem Namen sonst nichts weiß.
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<NumericUpDown>((c, e) => Weitergeben(c, e.NameScope.Find<TextBox>("PART_TextBox")));
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<ButtonSpinner>((c, e) =>
        {
            var feld = c.TemplatedParent is Control f ? AutomationProperties.GetName(f) : "";
            if (e.NameScope.Find<Control>("PART_IncreaseButton") is { } mehr) Benenne(mehr, T($"Erhöhen: {feld}"));
            if (e.NameScope.Find<Control>("PART_DecreaseButton") is { } weniger) Benenne(weniger, T($"Verringern: {feld}"));
        });
        TemplatedControl.TemplateAppliedEvent.AddClassHandler<ComboBox>((c, e) => Weitergeben(c, e.NameScope.Find<TextBox>("PART_EditableTextBox")));
        // Leere Meldungen sind kein Halt für die Tabulatortaste.
        TextBlock.TextProperty.Changed.AddClassHandler<SelectableTextBlock, string?>((t, _) => Halt(t));
        Control.LoadedEvent.AddClassHandler<SelectableTextBlock>((t, _) => Halt(t));
        static void Halt(SelectableTextBlock t) => t.Focusable = !string.IsNullOrEmpty(t.Text) || t.Inlines is { Count: > 0 };
    }

    private static void Weitergeben(Control feld, TextBox? innen)
    {
        if (innen != null) Benenne(innen, AutomationProperties.GetName(feld));
    }

    public static T Benenne<T>(T element, string? name) where T : Control
    {
        AutomationProperties.SetName(element, name);
        return element;
    }

    /// <summary>Bildschirmleseprogramme lesen eine Änderung vor, sobald sie mit dem Laufenden fertig sind.</summary>
    public static void Meldung(Control c) => AutomationProperties.SetLiveSetting(c, AutomationLiveSetting.Polite);

    /// <summary>In Zeilen der Klasse „row“ und Feldern der Klasse „feld“ gibt der erste Text den Eingabefeldern ihren Namen.</summary>
    public static void Beschrifte(ILogical wurzel)
    {
        foreach (var zeile in wurzel.GetLogicalDescendants().OfType<Panel>().Where(p => p.Classes.Contains("row") || p.Classes.Contains("feld")))
        {
            if (zeile.Children.OfType<TextBlock>().FirstOrDefault() is not { } schild) continue;
            foreach (var c in zeile.GetLogicalDescendants().OfType<Control>())
            {
                if (c is TextBox or ComboBox or NumericUpDown or Slider)
                {
                    Benenne(c, schild.Text);
                    // Die Beschriftung des Reglers nennt den eingestellten Wert.
                    if (c is Slider) schild.PropertyChanged += (_, e) => { if (e.Property == TextBlock.TextProperty) Benenne(c, schild.Text); };
                }
                else if (c is Button { Content: string text }) Benenne(c, $"{text}: {schild.Text}");
            }
            // Der Knopf steht rechts neben dem Feld, im Aufbau aber davor.
            foreach (var paar in zeile.Children.OfType<DockPanel>()) Reihenfolge([.. paar.Children.OrderBy(c => c is Button)]);
        }
    }

    /// <summary>Die Tabulatortaste geht die Bereiche in dieser Reihenfolge durch.</summary>
    public static void Reihenfolge(params Control[] bereiche)
    {
        for (var i = 0; i < bereiche.Length; i++)
        {
            if (bereiche[i] is Panel or ContentControl { Focusable: false } or Decorator) KeyboardNavigation.SetTabNavigation(bereiche[i], KeyboardNavigationMode.Local);
            KeyboardNavigation.SetTabIndex(bereiche[i], i);
        }
        if (bereiche.FirstOrDefault()?.Parent is InputElement gemeinsam) KeyboardNavigation.SetTabNavigation(gemeinsam, KeyboardNavigationMode.Local);
    }
}
