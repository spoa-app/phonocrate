using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Fragt, welche CD gemeint ist, wenn mehrere im selben Ordner liegen.</summary>
public sealed class ChooseDiscWindow : Window
{
    public ChooseDiscWindow(IEnumerable<string> files)
    {
        Title = T("Welche CD?");
        SizeToContent = SizeToContent.WidthAndHeight;
        MinWidth = 320;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(); };
        var panel = new StackPanel { Margin = new Thickness(16), Spacing = 8 };
        panel.Children.Add(new SelectableTextBlock { Text = T("In diesem Ordner liegen mehrere CDs. Welche willst du neu taggen?") });
        foreach (var (file, record) in files.Select(f => (f, Read(f))).Where(x => x.Item2 != null).OrderBy(x => x.Item2!.Album.DiscNumber))
        {
            var button = new Button
            {
                Content = T($"CD {record!.Album.DiscNumber}: {record.Album.Title}, {record.Tracks.Count(t => t.IsAudio)} Titel"),
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            button.Click += (_, _) => Close(file);
            panel.Children.Add(button);
        }
        Content = panel;
    }

    private static AlbumRecord? Read(string file)
    {
        try { return AlbumRecord.Load(file); }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException) { return null; }
    }
}
