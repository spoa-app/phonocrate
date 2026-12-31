using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zeigt ein Cover groß, mit einem Link zur Suche nach dem Album im Internet. Schließt mit Esc oder einem Klick auf das Bild.</summary>
public sealed class PictureWindow : Window
{
    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Cursor = new(StandardCursorType.Hand) };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };

    /// <param name="what">Künstler und Album, danach sucht der Link.</param>
    public PictureWindow(string what, Func<byte[]?> load)
    {
        Title = what;
        (Width, Height, MinWidth, MinHeight) = (720, 780, 420, 360);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Zugang.Benenne(_image, $"Cover: {what}");
        Zugang.Meldung(_status);
        _status.Text = T("Das Cover wird geladen …");
        _image.PointerReleased += (_, _) => Close();
        var search = new Button { Content = T("Album im Internet suchen") };
        ToolTip.SetTip(search, T("Öffnet deinen Browser und sucht dort nach Künstler und Album. Dabei gelten die Datenschutzhinweise von Google."));
        search.Click += async (_, _) => await Launcher.LaunchUriAsync(AlbumSearch(what));
        var close = new Button { Content = T("Schließen"), IsCancel = true, IsDefault = true };
        close.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { search, close } };
        Grid.SetColumn(buttons, 1);
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12, Margin = new Thickness(0, 12, 0, 0), Children = { _status, buttons } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, _image } };
        Opened += async (_, _) =>
        {
            // Das Laufwerk kann langsam sein, das Fenster steht trotzdem sofort da.
            Bitmap? picture = null;
            try { picture = await Task.Run(() => load() is { Length: > 0 } data ? new Bitmap(new MemoryStream(data)) : null); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException) { }
            _image.Source = picture;
            _status.Text = picture == null ? T("Kein Cover") : $"{picture.PixelSize.Width} × {picture.PixelSize.Height}";
        };
    }

    public static Uri AlbumSearch(string what) => new("https://www.google.com/search?q=" + Uri.EscapeDataString(what + " album"));
}
