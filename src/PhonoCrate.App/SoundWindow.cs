using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Erkennt Stücke am Klang und zeigt die Vorschläge. Es ändert selbst nichts, sondern gibt nur die Auswahl zurück.</summary>
public sealed class SoundWindow : JobWindow
{
    public sealed record Song(int Number, string Title, string Artist, IReadOnlyList<string> Files);
    /// <summary>Was übernommen werden soll, Titel nach ihrer Stelle in der Liste.</summary>
    public sealed record Choice(SoundAlbum? Album, IReadOnlyList<(int At, SoundMatch Match)> Songs);

    public static string What => T("Das Programm hört die ersten zwei Minuten jedes Titels an und schickt einen Klangabdruck an AcoustID. Die Musik selbst verlässt deinen PC nicht.");

    private readonly MainModel _model;
    private readonly IReadOnlyList<Song> _songs;
    private readonly bool _oneAlbum;
    private readonly TextBox _key = new() { PasswordChar = '•' };
    private readonly StackPanel _keyPart = new() { Spacing = 8 }, _list = new() { Spacing = 8 };
    private readonly ScrollViewer _results;
    private readonly List<(CheckBox Box, int At, SoundMatch Match)> _boxes = [];
    private CheckBox? _albumBox;
    private SoundAlbum? _album;
    private bool _done;

    /// <param name="oneAlbum">Die Titel sind ein ganzes Album, dann lässt sich auch dessen Name vorschlagen.</param>
    public SoundWindow(MainModel model, IReadOnlyList<Song> songs, bool oneAlbum)
    {
        (_model, _songs, _oneAlbum) = (model, songs, oneAlbum);
        _results = new ScrollViewer { MaxHeight = 360, IsVisible = false, Content = _list, Padding = new Thickness(0, 0, 12, 0) };
        var get = new Button { Content = T("Schlüssel holen") };
        get.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri(OnlineData.SoundKeyPage));
        Grid.SetColumn(get, 1);
        Zugang.Benenne(_key, T("Schlüssel für AcoustID"));
        _keyPart.Children.Add(new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Text = T("AcoustID verlangt von jedem Nutzer einen eigenen Schlüssel. Er ist kostenlos: Klick auf „Schlüssel holen“, melde dich dort an und füg ihn hier ein. Das ist nur einmal nötig.") });
        _keyPart.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { _key, get } });
        _keyPart.IsVisible = model.Settings.SoundToken == "";
        _key.TextChanged += (_, _) => Lock(false);
        Start.Click += async (_, _) => { if (_done) Take(); else await ListenAsync(); };
        Start.Content = T("Am Klang erkennen");
        Build(T("Am Klang erkennen"), new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new SelectableTextBlock { TextWrapping = TextWrapping.Wrap, Text = What },
                _keyPart, _results,
            },
        });
        Width = 720;
        Opened += async (_, _) => { Lock(false); if (!_keyPart.IsVisible) await ListenAsync(); };
    }

    protected override void Lock(bool busy)
    {
        _key.IsEnabled = !busy;
        if (!busy) Start.IsEnabled = _done ? _albumBox?.IsChecked == true || _boxes.Any(b => b.Box.IsChecked == true) : !_keyPart.IsVisible || !string.IsNullOrWhiteSpace(_key.Text);
    }

    private async Task ListenAsync()
    {
        if (_keyPart.IsVisible && _model.Change(s => s.SoundToken = _key.Text ?? "") is { Length: > 0 } problem) { Status.Text = problem; return; }
        await RunAsync("0 %", T("Es ist nichts geändert."), async (progress, ct) =>
        {
            var found = new List<List<SoundMatch>>();
            var problems = new List<string>();
            foreach (var song in _songs)
            {
                progress.Report((song.Title, found.Count / (double)_songs.Count));
                List<SoundMatch> matches = [];
                try { if (song.Files.Count > 0) matches = await _model.RecognizeAsync(song.Files, problems, ct); }
                catch (OnlineData.SoundKeyException)
                {
                    _keyPart.IsVisible = true;
                    Status.Text = T("AcoustID nimmt deinen Schlüssel nicht an. Bitte prüf ihn in den Einstellungen unter „Titeldaten“.");
                    return;
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { problems.Add($"{song.Title}: {e.Message}"); }
                found.Add(matches);
                // Ist der Dienst nicht erreichbar, hilft auch der nächste Titel nicht.
                if (problems.Count > 2 && found.All(f => f.Count == 0)) break;
            }
            while (found.Count < _songs.Count) found.Add([]);
            Show(found);
            ShowProblems(problems);
        });
    }

    private void Show(List<List<SoundMatch>> found)
    {
        var (best, album) = OnlineData.ChooseSound(found);
        _list.Children.Clear();
        _boxes.Clear();
        (_album, _albumBox) = (_oneAlbum ? album : null, null);
        if (_album != null)
        {
            _albumBox = Box($"{T("Album")}: {_album.Artist} – {_album.Title}", "", true);
            _list.Children.Add(_albumBox);
        }
        for (var i = 0; i < _songs.Count; i++)
        {
            var song = _songs[i];
            var now = $"{song.Number}. {song.Artist} – {song.Title}";
            if (best[i] is not { } match) { _list.Children.Add(Line(now, T("Nicht erkannt"))); continue; }
            if (match.Title == song.Title && match.Artist == song.Artist) { _list.Children.Add(Line(now, T("Stimmt überein"))); continue; }
            var box = Box($"{song.Number}. {match.Artist} – {match.Title}", $"{T("Bisher")}: {song.Artist} – {song.Title}. {(match.Sure ? T("Sicher erkannt") : T("Unsicher, bitte anhören"))}", match.Sure);
            _boxes.Add((box, i, match));
            _list.Children.Add(box);
        }
        _keyPart.IsVisible = false;
        _results.IsVisible = true;
        var count = best.Count(b => b != null);
        Status.Text = T($"{count} von {_songs.Count} Titeln erkannt.") + " AcoustID, MusicBrainz";
        (_done, Start.Content) = (true, T("Übernehmen"));
    }

    private CheckBox Box(string text, string below, bool check)
    {
        var box = new CheckBox { IsChecked = check, Content = Two(text, below) };
        AutomationProperties.SetName(box, below == "" ? text : $"{text}. {below}");
        box.IsCheckedChanged += (_, _) => Lock(false);
        return box;
    }

    private static Control Line(string text, string below) => new Border { Padding = new Thickness(28, 0, 0, 0), Child = Two(text, below) };

    private static StackPanel Two(string text, string below)
    {
        var panel = new StackPanel { Children = { new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap } } };
        if (below != "") panel.Children.Add(new SelectableTextBlock { Text = below, Classes = { "hint" }, TextWrapping = TextWrapping.Wrap });
        return panel;
    }

    private void Take() => Close(new Choice(_albumBox?.IsChecked == true ? _album : null, [.. _boxes.Where(b => b.Box.IsChecked == true).Select(b => (b.At, b.Match))]));
}
