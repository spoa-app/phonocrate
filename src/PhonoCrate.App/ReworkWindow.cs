using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Zeigt die Alben, bei denen noch etwas zu tun ist. Ergebnis ist die cd-info.json des gewählten Albums.</summary>
public sealed class ReworkWindow : Window
{
    private readonly ReworkList _list;
    /// <summary>Welche Ordner gerade erreichbar sind. Bis das Laufwerk geantwortet hat, fehlen sie hier.</summary>
    private readonly Dictionary<ReworkEntry, bool> _there = [];
    private readonly StackPanel _rows = new() { Spacing = 12, Margin = new Thickness(0, 0, 16, 0) };

    public ReworkWindow(ReworkList list)
    {
        _list = list;
        Title = T("Nacharbeiten");
        Width = 680;
        Height = 460;
        MinWidth = 480;
        MinHeight = 240;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close(); };
        Content = new ScrollViewer { Margin = new Thickness(16), Content = _rows };
        Fill();
        Opened += async (_, _) =>
        {
            var entries = _list.Entries.ToList();
            foreach (var (entry, there) in await Task.Run(() => entries.Select(e => (e, e.Exists)).ToList())) _there[entry] = there;
            Fill();
        };
    }

    private void Fill()
    {
        _rows.Children.Clear();
        if (_list.Entries.Count == 0) _rows.Children.Add(new SelectableTextBlock { Text = T("Alles erledigt.") });
        foreach (var entry in _list.Entries.OrderBy(e => e.AddedAt)) _rows.Children.Add(Row(entry));
    }

    private Grid Row(ReworkEntry entry)
    {
        var todo = new List<string>();
        var there = _there.TryGetValue(entry, out var known) ? known : (bool?)null;
        if (there == false) todo.Add(T("Der Ordner ist nicht mehr da oder gerade nicht erreichbar."));
        else
        {
            if (entry.MissingData) todo.Add(T("Künstler und Titel fehlen. Du brauchst die CD dafür nicht."));
            if (entry.BadTracks.Count > 0)
                todo.Add(T($"Titel {string.Join(", ", entry.BadTracks)} unsicher. Reinige die CD und leg sie wieder ein, nur diese Titel werden neu gelesen."));
        }
        var album = entry.MissingData ? T($"Unbekannte CD, eingelesen am {entry.AddedAt:dd.MM.yyyy} um {entry.AddedAt:HH:mm} Uhr") : $"{entry.Artist} – {entry.Title}";
        var text = new StackPanel
        {
            Spacing = 2, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new SelectableTextBlock { Text = album, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap },
                new SelectableTextBlock { Text = string.Join(" ", todo), TextWrapping = TextWrapping.Wrap },
                new SelectableTextBlock { Text = Path.GetDirectoryName(entry.RecordPath), Classes = { "hint" } },
            },
        };
        var open = new Button { Content = T("Titeldaten ergänzen"), IsVisible = entry.MissingData && there != false, IsEnabled = there == true, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        open.Click += (_, _) => Close(entry.RecordPath);
        var remove = new Button { Content = T("Von der Liste nehmen"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
        ToolTip.SetTip(remove, T("Die Musikdateien bleiben erhalten"));
        remove.Click += (_, _) =>
        {
            try { _list.Remove(entry); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            Fill();
        };
        // Mehrere gleiche Knöpfe untereinander lassen sich sonst nicht unterscheiden.
        Zugang.Benenne(open, $"{open.Content}: {album}");
        Zugang.Benenne(remove, $"{remove.Content}: {album}");
        var buttons = new StackPanel { Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { open, remove } };
        Grid.SetColumn(buttons, 1);
        return new Grid { ColumnDefinitions = new ColumnDefinitions("*,190"), ColumnSpacing = 16, Children = { text, buttons } };
    }
}
