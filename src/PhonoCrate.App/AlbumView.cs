using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Ein Titel des gezeigten Albums.</summary>
/// <param name="Play">Null, wenn die Datei fehlt.</param>
public sealed record AlbumTrack(CollectionItem Item, TrackInfo Track, PlayItem? Play);

/// <summary>Zeichen für das laufende Stück, steht an Stelle von etwas anderem.</summary>
internal static class Running
{
    private const string Shape = "M6,3 L20,12 L6,21 Z";
    public static PathIcon Sign()
    {
        var sign = new PathIcon { Data = Geometry.Parse(Shape), Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center, IsVisible = false };
        Zugang.Benenne(sign, T("Läuft gerade"));
        ToolTip.SetTip(sign, T("Läuft gerade"));
        return sign;
    }
}

/// <summary>Zeile in der Liste der Alben: kleines Cover, Name, und ob daraus gerade etwas läuft.</summary>
internal sealed class AlbumLine : Grid
{
    private readonly string _folder;
    private readonly PathIcon _sign = Running.Sign();

    public AlbumLine(CollectionItem item, Covers covers, Control text, string? running)
    {
        _folder = Path.GetFullPath(item.Folder);
        (ColumnDefinitions, ColumnSpacing) = (new ColumnDefinitions("Auto,*,Auto"), 12);
        var cover = new CoverBox(covers, Covers.Small) { Edge = 44 };
        cover.Show(item);
        SetColumn(text, 1);
        SetColumn(_sign, 2);
        Children.AddRange([cover, text, _sign]);
        Mark(running);
    }

    public void Mark(string? folder) => _sign.IsVisible = string.Equals(folder, _folder, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Das gewählte Album: großes Cover, Angaben und seine Titel.</summary>
public sealed class AlbumView : DockPanel
{
    private sealed class Line : Grid
    {
        private readonly AlbumTrack _track;
        private readonly TextBlock _number, _title;
        private readonly PathIcon _sign = Running.Sign();

        public Line(AlbumTrack track, string? running)
        {
            _track = track;
            var (item, t, play) = track;
            ColumnDefinitions = new ColumnDefinitions("30,*,Auto");
            _number = new TextBlock { Text = $"{t.ShownNumber}", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            (_sign.HorizontalAlignment, _sign.Margin) = (HorizontalAlignment.Right, new Thickness(0, 0, 8, 0));
            _title = new TextBlock { Text = t.Title != "" ? t.Title : T($"Titel {t.ShownNumber:00}"), TextTrimming = TextTrimming.CharacterEllipsis };
            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title } };
            // Der Künstler steht nur dabei, wo er vom Album abweicht.
            if (t.Artist != "" && t.Artist != item.Album.Artist) middle.Children.Add(Small(t.Artist));
            if (play == null) middle.Children.Add(Small(T("Datei fehlt")));
            else if (item.BadTracks.Contains(t.Number)) middle.Children.Add(Small(T($"Titel {t.ShownNumber} unsicher gelesen")));
            var time = new TextBlock { Text = play is { Seconds: > 0 } ? PlayerBar.Time(play.Seconds) : "", Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            SetColumn(middle, 1);
            SetColumn(time, 2);
            Children.AddRange([_number, _sign, middle, time]);
            ToolTip.SetTip(this, item.Qualities?.GetValueOrDefault(t.Number) is { } q ? $"{_title.Text}\n{T($"Qualität: {q.Description}")}" : _title.Text);
            Mark(running);
        }

        private static TextBlock Small(string text) => new() { Text = text, Classes = { "hint" }, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };

        public void Mark(string? path)
        {
            var on = _track.Play != null && string.Equals(path, _track.Play.Path, StringComparison.OrdinalIgnoreCase);
            (_sign.IsVisible, _number.IsVisible, _title.FontWeight) = (on, !on, on ? FontWeight.SemiBold : FontWeight.Normal);
        }
    }

    private readonly MainModel _model;
    private readonly CoverBox _cover;
    private readonly TextBlock _title = new() { FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _artist = new() { TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _facts = new() { Classes = { "hint" } };
    private readonly TextBlock _path = new() { Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, TextDecorations = TextDecorations.Underline };
    /// <summary>Der Ordner des Albums, ein Klick öffnet ihn.</summary>
    private readonly Button _folder;
    private readonly TextBlock _hints = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _search = new() { Content = T("Cover suchen") };
    private readonly Button _file = new() { Content = T("Bild vom PC wählen") };
    private readonly Button _compare = new() { Content = T("Fassungen vergleichen") };
    private readonly Button _spelling = new() { Content = T("Schreibweisen angleichen") };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly WrapPanel _actions;
    private readonly Grid _head;
    private CollectionItem? _item;
    private string? _running;

    public ListBox Tracks { get; } = new() { SelectionMode = SelectionMode.Multiple };
    public IReadOnlyList<AlbumTrack> All { get; private set; } = [];
    public List<AlbumTrack> Selected => Tracks.SelectedItems is { Count: > 0 } chosen ? [.. All.Where(chosen.Contains)] : [];

    public AlbumView(MainModel model, Covers covers)
    {
        _model = model;
        _cover = new CoverBox(covers, Covers.Large) { VerticalAlignment = VerticalAlignment.Top };
        _actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Margin = new Thickness(0, 4, 0, 0), Children = { _search, _file, _compare, _spelling } };
        _folder = new Button { Content = _path, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 2), MinHeight = 24, HorizontalAlignment = HorizontalAlignment.Left, Cursor = new(Avalonia.Input.StandardCursorType.Hand) };
        _folder.Click += (_, _) => { if (_item != null) _model.ShowFolder(_item.Folder); };
        _spelling.Click += (_, _) => { if (_item != null) SpellingWindow.Open(_model, (Window)Window.Owner!, _item.OtherSpellings?.Key); };
        _search.Click += async (_, _) => { if (_item is { } i) await SetCoverAsync(i, await new CoverWindow(_model, i.Album).ShowDialog<Cover?>(Window)); };
        _file.Click += async (_, _) =>
        {
            if (_item is not { } i) return;
            var (cover, problem) = await CoverFile.ChooseAsync(Window);
            if (problem != "") Say(problem);
            await SetCoverAsync(i, cover);
        };
        _compare.Click += (_, _) => { if (_item != null) DuplicateWindow.Open(_model, (Window)Window.Owner!, _item); };
        _cover.PictureKnown += known => (_search.IsVisible, _file.IsVisible) = (!known, !known);
        Zugang.Meldung(_status);
        Say("");
        var text = new StackPanel { Spacing = 4, Children = { _title, _artist, _facts, _folder, _hints, _actions, _status } };
        Grid.SetColumn(text, 1);
        _head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Margin = new Thickness(0, 0, 0, 8), Children = { _cover, text } };
        SetDock(_head, Dock.Top);
        Tracks.ItemTemplate = new FuncDataTemplate<AlbumTrack>((t, _) => t == null ? null : new Line(t, _running));
        Zugang.Benenne(Tracks, T("Titel des Albums"));
        Children.AddRange([_head, Tracks]);
        Small = false;
    }

    private Window Window => (Window)TopLevel.GetTopLevel(this)!;

    private void Say(string text) => (_status.Text, _status.IsVisible) = (text, text != "");

    /// <summary>Schreibt nur das Cover. Tags, Dateinamen und Ordner bleiben, wie sie sind.</summary>
    private async Task SetCoverAsync(CollectionItem item, Cover? cover)
    {
        if (cover == null) return;
        if (!_model.CanEdit) { Say(T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.")); return; }
        Say(T("Das Cover wird geladen …"));
        var problems = await _model.EditAsync([new(item, item.Album)], cover, false, new Progress<int>());
        // Gelang es, zeigt die Ansicht schon das neu eingelesene Album mit Bild.
        Say(problems.FirstOrDefault() ?? "");
    }

    /// <summary>Nur bei erreichbarer Sammlung und ohne laufenden Vorgang.</summary>
    public bool CanChange { set => _search.IsEnabled = _file.IsEnabled = value; }

    /// <summary>Unter der Liste der Alben ist weniger Platz.</summary>
    public bool Small { set => _cover.Edge = value ? 72 : 150; }

    public void Show(IReadOnlyList<CollectionItem> chosen)
    {
        var item = chosen.Count == 1 ? chosen[0] : null;
        _head.IsVisible = chosen.Count > 0;
        if (item == null)
        {
            _item = null;
            _title.Text = chosen.Count > 0 ? T($"{chosen.Count} CDs") : "";
            Say("");
            (_actions.IsVisible, _artist.Text, _facts.Text, _hints.IsVisible, _cover.IsVisible, Tracks.IsVisible, _folder.IsVisible) = (false, "", "", false, false, false, false);
            Tracks.ItemsSource = All = [];
            return;
        }
        ShowHints(item);
        if (item == _item) return;
        if (_item?.RecordPath != item.RecordPath) Say("");
        _item = item;
        (_search.IsVisible, _file.IsVisible) = (item.LacksCover, item.LacksCover);
        _actions.IsVisible = true;
        (_cover.IsVisible, Tracks.IsVisible) = (true, true);
        var a = item.Album;
        _cover.Show(item);
        _title.Text = a.Title;
        _artist.Text = $"{a.Artist}{(a.Year != "" ? $" ({a.Year})" : "")}{(a.DiscCount > 1 ? T($", CD {a.DiscNumber} von {a.DiscCount}") : "")}";
        _facts.Text = CollectionWindow.Facts(item) + (item.Quality is { } q ? $"\n{T($"Qualität: {q.Description}")}" : "");
        (_path.Text, _folder.IsVisible) = (item.Folder, true);
        Zugang.Benenne(_folder, $"{T("Ordner öffnen")}: {item.Folder}");
        ToolTip.SetTip(_folder, $"{T("Ordner öffnen")}: {Texts.Isolate(item.Folder)}");
        ToolTip.SetTip(_head, CollectionWindow.QualityTip(item));
        Tracks.ItemsSource = All = [.. a.Tracks.OrderBy(t => t.ShownNumber).Select(t => new AlbumTrack(item, t, _model.PlayItems(item, t.Number).FirstOrDefault()))];
    }

    /// <summary>Was an einem Album auffällt, kann sich ändern, ohne dass es selbst neu eingelesen wird.</summary>
    private void ShowHints(CollectionItem item)
    {
        var hints = CollectionWindow.Hints(item);
        if (item.OtherSpellings?.Names.Select(n => n.Name).Where(n => n != item.Album.Artist.Trim()).ToList() is { Count: > 0 } others) hints.Add(T($"Auch geschrieben: {string.Join(", ", others)}"));
        (_hints.Text, _hints.IsVisible) = (string.Join(". ", hints) + ".", hints.Count > 0);
        (_compare.IsVisible, _spelling.IsVisible) = (item.Duplicate, item.OtherSpellings != null);
    }

    public void Mark(string? path)
    {
        if (path == _running) return;
        _running = path;
        foreach (var line in Tracks.GetVisualDescendants().OfType<Line>()) line.Mark(path);
    }
}
