using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Fragt, was in die Liste soll, und speichert sie als PDF oder CSV.</summary>
public sealed class ExportWindow : Window
{
    private static ListOptions _last = new(false, true, false);
    private static bool _lastPdf = true;
    private readonly RadioButton _pdf = new() { Content = T("PDF zum Ausdrucken und Verschicken"), GroupName = "Format", IsChecked = _lastPdf };
    private readonly RadioButton _csv = new() { Content = T("CSV für Excel"), GroupName = "Format", IsChecked = !_lastPdf };
    private readonly RadioButton _albums = new() { Content = T("Nur Alben"), GroupName = "Umfang", IsChecked = !_last.Tracks };
    private readonly RadioButton _tracks = new() { Content = T("Alben mit allen Titeln"), GroupName = "Umfang", IsChecked = _last.Tracks };
    private readonly RadioButton _all, _found;
    private readonly CheckBox _quality = new() { Content = T("Qualität mit angeben"), IsChecked = _last.Quality };
    // Private Angaben wählt man jedes Mal bewusst.
    private readonly CheckBox _folders = new() { Content = T("Ordner mit angeben, für den eigenen Gebrauch") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _save = new() { Content = T("Speichern"), Classes = { "accent" }, IsDefault = true };

    /// <param name="found">Was die Sammlung gerade zeigt.</param>
    public ExportWindow(IReadOnlyList<CollectionItem> all, IReadOnlyList<CollectionItem> found)
    {
        Title = T("Liste exportieren");
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        static string Count(int n) => n == 1 ? T("1 Album") : T($"{n} Alben");
        var narrowed = found.Count > 0 && found.Count < all.Count;
        _all = new() { Content = $"{T("Ganze Sammlung")} ({Count(all.Count)})", GroupName = "Auswahl", IsChecked = !narrowed };
        _found = new() { Content = $"{T("Aktuelles Suchergebnis")} ({Count(found.Count)})", GroupName = "Auswahl", IsChecked = narrowed, IsEnabled = found.Count > 0 };
        var close = new Button { Content = T("Schließen"), IsCancel = true };
        close.Click += (_, _) => Close();
        _save.Click += async (_, _) => await SaveAsync(_found.IsChecked == true ? found : all);
        Zugang.Meldung(_status);
        static StackPanel Group(string name, params Control[] children)
        {
            var panel = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = name, FontWeight = FontWeight.SemiBold } } };
            panel.Children.AddRange(children);
            return panel;
        }
        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 14,
            Children =
            {
                Group(T("Format"), _pdf, _csv), Group(T("Inhalt"), _albums, _tracks, _quality, _folders), Group(T("Auswahl"), _all, _found), _status,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { close, _save } },
            },
        };
    }

    private async Task SaveAsync(IReadOnlyList<CollectionItem> items)
    {
        var pdf = _pdf.IsChecked == true;
        var options = new ListOptions(_tracks.IsChecked == true, _quality.IsChecked == true, _folders.IsChecked == true);
        (_last, _lastPdf) = (options, pdf);
        var extension = pdf ? "pdf" : "csv";
        var choice = await this.SpeichernAsync(new FilePickerSaveOptions { Title = T("Liste exportieren"), SuggestedFileName = $"{T("Musiksammlung")} {DateTime.Now:yyyy-MM-dd}.{extension}", DefaultExtension = extension });
        if (choice.Problem != "") _status.Text = choice.Problem;
        if (choice.Pfad is not { } path) return;
        _save.IsEnabled = false;
        _status.Text = T("Die Liste wird geschrieben …");
        try
        {
            if (pdf) await ListPdf.SaveAsync(path, items, options, DateTime.Now);
            else await Task.Run(() => ListExport.SaveCsv(path, items, options));
            _status.Text = T($"Gespeichert: {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _status.Text = T($"Nicht gespeichert: {e.Message}"); }
        finally { _save.IsEnabled = true; }
    }
}
