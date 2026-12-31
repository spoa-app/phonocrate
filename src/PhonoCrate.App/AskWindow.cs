using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Rückfrage vor etwas, das sich nicht einfach zurücknehmen lässt. Die Eingabetaste löst nie das Löschen aus.</summary>
public sealed class AskWindow : Window
{
    public AskWindow(string title, string text, string yes, string no, Control? choice = null)
    {
        Title = title;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var accept = new Button { Content = yes };
        var refuse = new Button { Content = no, IsDefault = true, IsCancel = true };
        accept.IsVisible = yes != "";
        accept.Click += (_, _) => Close(true);
        refuse.Click += (_, _) => Close(false);
        var message = new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        Zugang.Meldung(message);
        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 16,
            Children = { message, new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { accept, refuse } } },
        };
        if (choice != null) ((StackPanel)Content).Children.Insert(1, choice);
        Opened += (_, _) => refuse.Focus();
    }
}
