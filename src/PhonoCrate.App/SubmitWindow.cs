using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Sagt deutlich, was bei MusicBrainz eingetragen werden darf, und öffnet dort die passende Seite. Abgeschickt wird erst im Browser.</summary>
public sealed class SubmitWindow : Window
{
    private readonly SelectableTextBlock _state = new() { TextWrapping = TextWrapping.Wrap };

    /// <param name="open">Öffnet eine Seite oder Datei im Browser.</param>
    /// <param name="again">MusicBrainz hat vorhin nicht geantwortet. Fragt dort noch einmal nach.</param>
    public SubmitWindow(AlbumInfo album, Toc toc, string barcode, Func<string, Task> open, Func<Task<(AlbumInfo? Known, string Problem)>>? again = null)
    {
        Title = T("Bei MusicBrainz eintragen");
        (Width, MinWidth, MinHeight) = (600, 440, 300);
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        static SelectableTextBlock Say(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
        static Grid Rule(string text)
        {
            var words = Say(text);
            Grid.SetColumn(words, 1);
            return new() { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 8, Children = { new TextBlock { Text = "•" }, words } };
        }

        var rules = new Border
        {
            BorderThickness = new(2), CornerRadius = new(4), Padding = new(12), BorderBrush = Brushes.DarkOrange,
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = T("Bitte beachten"), FontWeight = FontWeight.SemiBold },
                    Rule(T("Nur gekaufte Original-CDs. Keine selbst gebrannten CDs, keine Kopien und keine eigenen Zusammenstellungen.")),
                    Rule(T("Nur Angaben, die auf der Hülle oder der CD stehen. Was du nicht weißt, lass frei.")),
                    Rule(T("Sieh zuerst nach, ob es das Album dort schon gibt. Dann ordnest du ihm nur deine CD zu.")),
                },
            },
        };
        var sure = new CheckBox { Content = new TextBlock { Text = T("Es ist eine Original-CD, und die Angaben stammen von der Hülle oder der CD."), TextWrapping = TextWrapping.Wrap } };
        Zugang.Benenne(sure, T("Es ist eine Original-CD, und die Angaben stammen von der Hülle oder der CD."));
        var look = new Button { Content = T("Nachsehen und CD zuordnen"), Classes = { "accent" } };
        var add = new Button { Content = T("Neues Album eintragen") };
        var close = new Button { Content = T("Schließen"), IsCancel = true };
        var complete = Submission.IsComplete(album);
        var unknown = again == null;
        // Neu anlegen geht erst, wenn feststeht, dass die CD dort fehlt. Sonst stünde sie vielleicht doppelt da.
        void Lock() => (look.IsEnabled, add.IsEnabled) = (sure.IsChecked == true, sure.IsChecked == true && complete && unknown);
        var retry = new Button { Content = T("Noch einmal nachsehen"), IsVisible = again != null };
        sure.IsCheckedChanged += (_, _) => Lock();
        Lock();
        if (!complete) _state.Text = T("Für ein neues Album trag im Hauptfenster zuerst Künstler, Album und alle Titel ein.");
        if (again != null) _state.Text = T("MusicBrainz hat vorhin nicht geantwortet. Vielleicht steht deine CD dort schon.");
        retry.Click += async (_, _) =>
        {
            (retry.IsEnabled, _state.Text) = (false, T("Suche im Internet, das dauert ein paar Sekunden …"));
            var (known, problem) = await again!();
            retry.IsEnabled = true;
            if (problem != "") { _state.Text = problem; return; }
            retry.IsVisible = false;
            if (known != null)
            {
                _state.Text = T($"MusicBrainz kennt diese CD schon: {known.Artist} – {known.Title}. Du findest sie im Hauptfenster unter „Edition“.");
                (sure.IsEnabled, look.IsEnabled, add.IsEnabled) = (false, false, false);
                return;
            }
            unknown = true;
            _state.Text = T("MusicBrainz kennt diese CD noch nicht.") + (complete ? "" : " " + T("Für ein neues Album trag im Hauptfenster zuerst Künstler, Album und alle Titel ein."));
            Lock();
        };
        Zugang.Meldung(_state);

        async Task Go(Func<Task<string>> target)
        {
            try { await open(await target()); _state.Text = T("Der Browser ist offen. Dort geht es weiter."); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { ErrorLog.Write(e); _state.Text = e.Message; }
        }
        look.Click += async (_, _) => await Go(() => Task.FromResult(Submission.AttachPage(toc)));
        add.Click += async (_, _) => await Go(async () =>
        {
            // Immer dieselbe Datei, damit nichts liegen bleibt.
            var file = Path.Combine(Path.GetTempPath(), "phonocrate-musicbrainz.html");
            await Task.Run(() => File.WriteAllText(file, Submission.Page(album, toc, barcode)));
            return file;
        });
        close.Click += (_, _) => Close();
        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new(16), Spacing = 14,
                Children =
                {
                    Say(T("MusicBrainz ist eine freie Datenbank, an der alle mitschreiben. Trägst du deine CD dort ein, erkennt sie danach jeder. Die Angaben sind öffentlich.")),
                    rules,
                    Say(T("Dein Browser öffnet sich, und alles ist schon ausgefüllt. Du brauchst dort ein kostenloses Konto, prüfst die Angaben und schickst sie selbst ab. PhonoCrate verschickt nichts.")),
                    sure, _state,
                    new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { retry, look, add, close } },
                },
            },
        };
    }
}
