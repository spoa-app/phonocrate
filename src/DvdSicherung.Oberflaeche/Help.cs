using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace DvdSicherung.Oberflaeche;

/// <summary>Kurze Erklärung zu einer Einstellung hinter einem „?“, zu lesen mit der Maus darüber oder nach einem Klick.</summary>
public sealed class Help : AvaloniaObject
{
    public static readonly AttachedProperty<string?> TextProperty = AvaloniaProperty.RegisterAttached<Help, Control, string?>("Text");
    public static string? GetText(Control c) => c.GetValue(TextProperty);
    public static void SetText(Control c, string? text) => c.SetValue(TextProperty, text);

    /// <summary>Setzt die Knöpfe hinter alle Zeilen und Kästchen, die eine Erklärung haben. Die Namen der Felder müssen schon stehen.</summary>
    public static void AddButtons(ILogical window)
    {
        foreach (var c in window.GetLogicalDescendants().OfType<Control>().Where(c => GetText(c) is { Length: > 0 }).ToList())
        {
            var text = GetText(c)!;
            var field = c is StackPanel box ? box.GetLogicalDescendants().OfType<Control>().First(x => x is TextBox or ComboBox or NumericUpDown or Slider) : c is Grid row ? row.Children.Skip(1).SelectMany(x => x is Panel p ? p.Children.AsEnumerable() : [x]).First(x => x is not Button) : c;
            var button = Create(AutomationProperties.GetName(field) is { Length: > 0 } name ? name : (c as ContentControl)?.Content as string ?? "", text);
            // Sprachausgaben lesen die Erklärung direkt am Feld.
            AutomationProperties.SetHelpText(field, text);
            if (c is Grid grid)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
                Grid.SetColumn(button, grid.ColumnDefinitions.Count - 1);
                grid.Children.Add(button);
            }
            else if (c is StackPanel stack)
            {
                // Die Beschriftung steht über dem Feld, das Fragezeichen neben ihr.
                var label = stack.Children[0];
                stack.Children.RemoveAt(0);
                label.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(button, 1);
                stack.Children.Insert(0, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { label, button } });
            }
            else if (c.Parent is Panel parent)
            {
                var at = parent.Children.IndexOf(c);
                parent.Children.RemoveAt(at);
                Grid.SetColumn(button, 1);
                parent.Children.Insert(at, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { c, button } });
            }
        }
    }

    private static Button Create(string about, string text)
    {
        var content = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 };
        var button = new Button
        {
            Content = "?", Width = 28, Height = 28, MinWidth = 0, Padding = new Thickness(0), CornerRadius = new CornerRadius(14), Margin = new Thickness(8, 0, 0, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Flyout = new Flyout { Content = content, Placement = PlacementMode.BottomEdgeAlignedRight },
        };
        Zugang.Benenne(button, T($"Hilfe: {about}"));
        AutomationProperties.SetHelpText(button, text);
        ToolTip.SetTip(button, new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 340 });
        return button;
    }
}
