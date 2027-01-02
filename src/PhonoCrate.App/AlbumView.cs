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
/// <param name="Heading">Steht über dem ersten Titel jeder CD, wenn das Album mehrere hat.</param>
public sealed record AlbumTrack(CollectionItem Item, TrackInfo Track, PlayItem? Play, string Heading = "");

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
    private readonly HashSet<string> _folders;
    private readonly PathIcon _sign = Running.Sign();

    public AlbumLine(IReadOnlyList<CollectionItem> discs, Covers covers, Control text, string? running)
    {
        _folders = discs.Select(i => Path.GetFullPath(i.Folder)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        (ColumnDefinitions, ColumnSpacing) = (new ColumnDefinitions("Auto,*,Auto"), 12);
        var cover = new CoverBox(covers, Covers.Small) { Edge = 44 };
        cover.Show(discs.FirstOrDefault(i => i.HasCover == true) ?? discs[0]);
        SetColumn(text, 1);
        SetColumn(_sign, 2);
        Children.AddRange([cover, text, _sign]);
        Mark(running);
    }

    public void Mark(string? folder) => _sign.IsVisible = folder != null && _folders.Contains(folder);
}

/// <summary>Das gewählte Album: großes Cover, Angaben und seine Titel.</summary>
public sealed class AlbumView : DockPanel
{
    private sealed class Line : Border
    {
        private readonly AlbumTrack _track;
        private readonly TextBlock _number, _title;
        private readonly UpNext.Mark _sign = new();

        public Line(AlbumTrack track, IReadOnlyDictionary<string, int> places)
        {
            _track = track;
            var (item, t, play, heading) = track;
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("30,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
            Child = grid;
            if (heading != "")
            {
                var head = new TextBlock { Text = heading, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6, 0, 0, 10) };
                Grid.SetColumnSpan(head, 3);
                grid.Children.Add(head);
            }
            _number = new TextBlock { Text = $"{t.ShownNumber}", HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            (_sign.HorizontalAlignment, _sign.Margin) = (HorizontalAlignment.Right, new Thickness(0, 0, 8, 0));
            _title = new TextBlock { Text = t.Title != "" ? t.Title : T($"Titel {t.ShownNumber:00}"), TextTrimming = TextTrimming.CharacterEllipsis };
            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title } };
            // Der Künstler steht nur dabei, wo er vom Album abweicht.
            if (t.Artist != "" && t.Artist != item.Album.Artist) middle.Children.Add(Small(t.Artist));
            if (play == null) middle.Children.Add(Small(T("Datei fehlt")));
            else if (item.BadTracks.Contains(t.Number)) middle.Children.Add(Small(T($"Titel {t.ShownNumber} unsicher gelesen")));
            var time = new TextBlock { Text = play is { Seconds: > 0 } ? PlayerBar.Time(play.Seconds) : "", Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(middle, 1);
            Grid.SetColumn(time, 2);
            Grid.SetRow(_box, 1);
            Grid.SetColumnSpan(_box, 3);
            grid.Children.Add(_box);
            foreach (var c in new Control[] { _number, _sign, middle, time }) { Grid.SetRow(c, 1); grid.Children.Add(c); }
            ToolTip.SetTip(this, item.Qualities?.GetValueOrDefault(t.Number) is { } q ? $"{_title.Text}\n{T($"Qualität: {q.Description}")}" : _title.Text);
            Mark(places);
        }

        /// <summary>Trägt die Farbe, ohne die Überschrift der CD darüber.</summary>
        private readonly Border _box = new() { CornerRadius = new CornerRadius(4), Margin = new Thickness(0, -4) };

        private static TextBlock Small(string text) => new() { Text = text, Classes = { "hint" }, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis };

        public void Mark(IReadOnlyDictionary<string, int> places)
        {
            int? place = _track.Play != null && places.TryGetValue(_track.Play.Path, out var there) ? there : null;
            _sign.Show(_box, place);
            (_number.IsVisible, _title.FontWeight) = (place == null, place == 0 ? FontWeight.SemiBold : FontWeight.Normal);
        }
    }

    private readonly MainModel _model;
    private readonly CoverBox _cover;
    private readonly SelectableTextBlock _title = new() { FontSize = 18, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly SelectableTextBlock _artist = new() { TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly SelectableTextBlock _facts = new() { Classes = { "hint" } };
    private readonly WrapPanel _genres = new() { ItemSpacing = 6, LineSpacing = 4 };
    private bool _showGenres = true;
    public bool ShowGenres { set { _showGenres = value; FitGenres(); } }
    /// <summary>Mit sehr großer Schrift im schmalen Fenster brauchen die Knöpfe darunter den Platz.</summary>
    private void FitGenres() => _genres.IsVisible = _showGenres && _genres.Children.Count > 0 && !(_small && Look.TextScale > 1.5);
    /// <summary>Jemand möchte alle Alben mit diesem Genre sehen.</summary>
    public event Action<string>? PickGenre;
    private readonly TextBlock _path = new() { Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis, TextDecorations = TextDecorations.Underline };
    /// <summary>Der Ordner des Albums, ein Klick öffnet ihn.</summary>
    private readonly Button _folder;
    /// <summary>Je Musikvideo des Albums ein Knopf. Es öffnet sich im Programm, das Windows dafür vorsieht.</summary>
    private readonly WrapPanel _videos = new() { ItemSpacing = 8, LineSpacing = 8, IsVisible = false };
    private readonly TextBlock _hints = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button _search = new() { Content = T("Cover suchen") };
    private readonly Button _file = new() { Content = T("Bild vom PC wählen") };
    private readonly Button _compare = new() { Content = T("Fassungen vergleichen") };
    private readonly Button _spelling = new() { Content = T("Schreibweisen angleichen") };
    private readonly Button _narrator = new() { Content = T("Sprecher nachschlagen") };
    private readonly Button _join = new() { Content = T("Zusammenführen") };
    private readonly Button _renumber = new();
    private readonly Button _unselect = new() { Content = T("Auswahl aufheben"), IsVisible = false };
    /// <summary>Das Cover lässt sich anklicken und erscheint dann groß.</summary>
    private readonly Button _picture;
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly WrapPanel _actions;
    private readonly Grid _head;
    /// <summary>Alle CDs des gezeigten Albums, meist eine.</summary>
    private IReadOnlyList<CollectionItem> _discs = [];
    private CollectionItem? First => _discs.Count > 0 ? _discs[0] : null;
    private bool Loose => First is { } i && Importer.IsLoose(i.Album.Title);
    private Dictionary<string, int> _places = [];

    public ListBox Tracks { get; } = new() { SelectionMode = SelectionMode.Multiple };
    public IReadOnlyList<AlbumTrack> All { get; private set; } = [];
    public List<AlbumTrack> Selected => Tracks.Chosen() is { Count: > 0 } chosen ? [.. All.Where(chosen.Contains)] : [];

    /// <param name="fold">Klappt „cover“ oder „tracks“ ein oder aus.</param>
    public AlbumView(MainModel model, Covers covers, Action<string> fold)
    {
        _model = model;
        _cover = new CoverBox(covers, Covers.Large) { VerticalAlignment = VerticalAlignment.Top };
        _actions = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, Margin = new Thickness(0, 4, 0, 0), Children = { _search, _file, _unselect, _join, _renumber, _compare, _spelling, _narrator } };
        _picture = new Button { Content = _cover, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Top, Cursor = new(Avalonia.Input.StandardCursorType.Hand) };
        _picture.Click += (_, _) => ShowPicture();
        Zugang.Benenne(_picture, T("Cover groß anzeigen"));
        ToolTip.SetTip(_picture, T("Cover groß anzeigen"));
        _join.Click += async (_, _) => await JoinAsync();
        _renumber.Click += (_, _) =>
        {
            if (!_model.CanChange) return;
            var changes = AlbumSets.Numbered(_discs, _model.Settings.ForCollection()).Select(c => new MainModel.AlbumChange(c.Item, c.Album)).ToList();
            if (changes.Count > 0) _ = new EditWindow(_model, changes, true).ShowDialog(Window);
        };
        _unselect.Click += (_, _) => Unselect?.Invoke();
        _folder = new Button { Content = _path, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 2), MinHeight = 24, HorizontalAlignment = HorizontalAlignment.Left, Cursor = new(Avalonia.Input.StandardCursorType.Hand) };
        _folder.Click += (_, _) => { if (_discs.Count > 0) _model.ShowFolder(Folder()); };
        _spelling.Click += (_, _) => { if (_discs.SelectMany(i => i.OpenSpellings).OrderBy(p => p.Kind).FirstOrDefault() is { } p) SpellingWindow.Open(_model, ((CollectionWindow)Window).Home, p.Id); };
        _narrator.Click += (_, _) => NarratorWindow.Open(_model, ((CollectionWindow)Window).Home, First);
        _search.Click += (_, _) => ForSong(_search, async (discs, song) => await SetCoverAsync(discs, song, await new CoverWindow(_model, discs[0].Album, song).ShowDialog<Cover?>(Window)));
        _file.Click += (_, _) => ForSong(_file, async (discs, song) =>
        {
            var (cover, problem) = await CoverFile.ChooseAsync(Window);
            if (problem != "") Say(problem);
            await SetCoverAsync(discs, song, cover);
        });
        _compare.Click += (_, _) => { if (_discs.FirstOrDefault(i => i.Duplicate) is { } i) DuplicateWindow.Open(_model, ((CollectionWindow)Window).Home, i); };
        _cover.PictureKnown += known => { _picture.IsEnabled = known; ShowCoverButtons(!known); };
        Zugang.Meldung(_status);
        Say("");
        var text = new StackPanel { Spacing = 4, Children = { _title, _artist, _genres, _facts, _folder, _videos, _hints, _actions, _status } };
        Grid.SetColumn(text, 1);
        _head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 16, Margin = new Thickness(0, 0, 0, 8), Children = { _picture, text } };
        Tracks.ItemTemplate = new FuncDataTemplate<AlbumTrack>((t, _) => t == null ? null : new Line(t, _places));
        Zugang.Benenne(Tracks, T("Titel des Albums"));
        (_coverPart, _trackPart) = (new("Cover", _head, () => fold("cover")), new(T("Titel"), Tracks, () => fold("tracks")));
        Children.AddRange([_coverPart, _trackPart]);
        ShowEdge();
        ClipToBounds = true;
    }

    /// <summary>Nur noch das erste der markierten Alben zeigen.</summary>
    public event Action? Unselect;

    private Window Window => (Window)TopLevel.GetTopLevel(this)!;

    private void Say(string text) => (_status.Text, _status.IsVisible) = (text, text != "");

    /// <summary>Schreibt nur das Cover. Tags, Dateinamen und Ordner bleiben, wie sie sind.</summary>
    /// <param name="song">Bei Einzeltiteln nur dieses Lied.</param>
    private async Task SetCoverAsync(IReadOnlyList<CollectionItem> discs, TrackInfo? song, Cover? cover)
    {
        if (cover == null) return;
        if (!_model.CanChange) { Say(T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.")); return; }
        Say(T("Das Cover wird geladen …"));
        if (song != null)
        {
            var problem = await _model.SetSongCoverAsync(discs[0], song.Number, cover);
            Say(problem != "" ? problem : T($"Das Cover gehört jetzt zu „{song.Title}“."));
            return;
        }
        var problems = await _model.EditAsync([.. discs.Select(i => new MainModel.AlbumChange(i, i.Album))], cover, false, new Progress<int>());
        // Gelang es, zeigt die Ansicht schon das neu eingelesene Album mit Bild.
        Say(problems.FirstOrDefault() ?? "");
    }

    /// <summary>Einzeltitel haben kein gemeinsames Cover. Gilt es keinem markierten Lied, wählt man eines aus.</summary>
    private void ForSong(Button from, Func<IReadOnlyList<CollectionItem>, TrackInfo?, Task> action)
    {
        if (First is not { } item) return;
        var discs = _discs;
        if (!Loose) { _ = action(discs, null); return; }
        var songs = Selected is { Count: 1 } one ? [one[0].Track] : All.Select(t => t.Track).ToList();
        if (songs.Count == 0) return;
        if (songs.Count == 1) { _ = action(discs, songs[0]); return; }
        ShowMenu(from, songs.Select(s => (s.Title, (Action)(() => _ = action(discs, s)))));
    }

    internal static void ShowMenu(Button from, IEnumerable<(string Text, Action Run)> choices)
    {
        var menu = new MenuFlyout();
        foreach (var (text, run) in choices)
        {
            // Ein Unterstrich im Namen ist kein Zugriffskürzel.
            var item = new MenuItem { Header = new TextBlock { Text = text } };
            Zugang.Benenne(item, text);
            item.Click += (_, _) => run();
            menu.Items.Add(item);
        }
        menu.ShowAt(from);
    }

    /// <summary>Bei Einzeltiteln braucht jedes Lied sein eigenes Cover, deshalb bleiben die Knöpfe dort immer da.</summary>
    private void ShowCoverButtons(bool missing) => _search.IsVisible = _file.IsVisible = missing || Loose;

    private void ShowPicture()
    {
        if (_discs.FirstOrDefault(i => i.HasCover == true) is not { } item) { if (First is not { } first) return; item = first; }
        // Bei Einzeltiteln stammt das Bild vom ersten Lied, danach geht auch die Suche.
        var what = Loose && All.Count > 0 ? $"{(All[0].Track.Artist != "" ? All[0].Track.Artist : item.Album.Artist)} {All[0].Track.Title}" : $"{item.Album.Artist} {item.Album.Title}";
        var (settings, discs, song) = (_model.Settings, _discs, Loose && All.Count > 0 ? All[0].Track : null);
        _ = new PictureWindow(what, () => CoverFiles.Load(item, settings), cover =>
            // Nur die CDs, zu denen dieses Bild gehört. Liegen sie in eigenen Ordnern, hat jede ihr eigenes.
            SetCoverAsync(song != null ? [item] : [.. discs.Where(d => Folders.Same(d.Folder, item.Folder))], song, cover)).ShowDialog(Window);
    }

    /// <summary>Liegen die CDs in eigenen Ordnern nebeneinander, ist es der Ordner darüber.</summary>
    private string Folder()
    {
        var folders = _discs.Select(i => i.Folder).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return folders.Count > 1 && folders.Select(f => Path.GetDirectoryName(f) ?? "").Distinct(StringComparer.OrdinalIgnoreCase).ToList() is [{ Length: > 0 } above] ? above : folders[0];
    }

    private async Task JoinAsync()
    {
        if (_discs.FirstOrDefault(i => i.OtherParts.Count > 0) is not { } item) return;
        if (!_model.CanChange) { Say(T("Gerade läuft noch ein anderer Vorgang. Bitte versuch es danach noch einmal.")); return; }
        CollectionItem[] parts = [item, .. item.OtherParts];
        var text = $"{Duplicates.NameOf(item)}\n{Parts(parts)}\n\n" + T("Diese Teile gehören zu derselben CD. Das Programm macht daraus wieder ein Album und schreibt einheitliche Tags. Dateien und Ordner behalten ihre Namen.");
        if (!await new AskWindow(T("Zusammenführen") + "?", text, T("Zusammenführen"), T("Abbrechen")).ShowDialog<bool>(Window) || !_model.CanChange) return;
        var problem = await _model.JoinAsync(parts);
        Say(problem);
    }

    /// <summary>Zum Beispiel „Titel 1–14, 15–17“.</summary>
    private static string Parts(IEnumerable<CollectionItem> parts) => $"{T("Titel")} " + string.Join(", ", parts.Where(p => p.Album.Tracks.Count > 0)
        .Select(p => (From: p.Album.Tracks.Min(t => t.ShownNumber), To: p.Album.Tracks.Max(t => t.ShownNumber))).Order().Select(p => p.From == p.To ? $"{p.From}" : $"{p.From}–{p.To}"));

    /// <summary>Nur bei erreichbarer Sammlung und ohne laufenden Vorgang.</summary>
    public bool CanChange { set => _search.IsEnabled = _file.IsEnabled = _join.IsEnabled = _renumber.IsEnabled = value; }

    /// <summary>Unter der Liste der Alben ist weniger Platz.</summary>
    public bool Below { get => _small; set { _small = value; ShowEdge(); if (_discs.Count > 0) FitGenres(); } }
    private bool _small;
    private void ShowEdge() => _cover.Edge = _small ? 72 : _trackPart.Folded && Bounds.Width > 620 ? 300 : 150;

    private readonly Region _coverPart, _trackPart;
    /// <summary>Klappt die beiden Teile ein oder aus. Sind beide zu, stehen sie als Streifen übereinander.</summary>
    public void Fold(bool cover, bool tracks)
    {
        var strips = cover && tracks;
        _coverPart.Show(cover, strips);
        _trackPart.Show(tracks, strips);
        SetDock(_coverPart, Dock.Top);
        ShowEdge();
    }

    /// <summary>Qualität und Ordner unter dem Namen des Albums.</summary>
    public bool ShowFacts { set { _showFacts = value; _facts.IsVisible = value; _folder.IsVisible = value && _discs.Count > 0; } }
    private bool _showFacts = true;

    /// <param name="chosen">Je Album seine CDs.</param>
    public void Show(IReadOnlyList<IReadOnlyList<CollectionItem>> chosen)
    {
        var discs = chosen.Count == 1 ? chosen[0] : [];
        var item = discs.Count > 0 ? discs[0] : null;
        _head.IsVisible = chosen.Count > 0;
        if (item == null)
        {
            var many = chosen.SelectMany(d => d).ToList();
            if (many.Count > 0 && many.SequenceEqual(_many)) return;
            (_discs, _many) = ([], many);
            _title.Text = chosen.Count > 0 ? T($"{chosen.Count} Alben markiert") : "";
            Say("");
            foreach (var b in _actions.Children) b.IsVisible = b == _unselect;
            _genres.IsVisible = _videos.IsVisible = false;
            (_actions.IsVisible, _artist.Text, _facts.Text, _hints.IsVisible, _picture.IsVisible, Tracks.IsVisible, _folder.IsVisible) = (chosen.Count > 0, chosen.Count > 0 ? T("Klick ein Album an, um nur dieses zu sehen. Die Knöpfe unten gelten für alle markierten.") : "", "", false, false, many.Count > 0, false);
            Tracks.ItemsSource = All = [.. chosen.SelectMany(d => Lines(d, $"{d[0].Album.Artist} – {d[0].Album.Title}"))];
            return;
        }
        _many = [];
        _unselect.IsVisible = false;
        ShowHints(discs);
        ShowVideos(discs);
        if (discs.SequenceEqual(_discs)) return;
        if (First?.RecordPath != item.RecordPath) Say("");
        _discs = discs;
        ShowCoverButtons(discs.Any(i => i.LacksCover));
        _actions.IsVisible = true;
        _picture.IsEnabled = discs.Any(i => i.HasCover != false);
        (_picture.IsVisible, Tracks.IsVisible) = (true, true);
        var a = item.Album;
        _cover.Show(discs.FirstOrDefault(i => i.HasCover == true) ?? item);
        _title.Text = a.Title;
        _artist.Text = $"{a.Artist}{(a.Year != "" ? $" ({a.Year})" : "")}{CollectionWindow.DiscText(discs)}"
            + (_model.Settings.Shows("col.narrator") && string.Join(", ", discs.Select(i => i.Album.Narrator).OfType<string>().Distinct()) is { Length: > 0 } reader ? $"\n{T("Gelesen von")}: {reader}" : "");
        _genres.Children.Clear();
        foreach (var g in discs.SelectMany(i => Areas.Genres(i.Album.Genre)).Distinct(StringComparer.CurrentCultureIgnoreCase)) _genres.Children.Add(GenreTags.Link(g, () => PickGenre?.Invoke(g)));
        FitGenres();
        _facts.Text = CollectionWindow.Facts(discs) + (Quality.OfAlbum(discs.SelectMany(i => i.Qualities?.Values ?? [])) is { } q ? $"\n{T($"Qualität: {q.Description}")}" : "");
        var folder = Folder();
        (_path.Text, _folder.IsVisible) = (folder, _showFacts);
        Zugang.Benenne(_folder, $"{T("Ordner öffnen")}: {folder}");
        ToolTip.SetTip(_folder, $"{T("Ordner öffnen")}: {Texts.Isolate(folder)}");
        ToolTip.SetTip(_head, CollectionWindow.QualityTip(discs));
        Tracks.ItemsSource = All = [.. Lines(discs, "")];
    }

    private void ShowVideos(IReadOnlyList<CollectionItem> discs)
    {
        _videos.Children.Clear();
        foreach (var (item, video) in discs.SelectMany(i => (i.Record.Videos ?? []).Select(v => (i, v))))
        {
            // MP4 spielt jedes Programm, das Original nicht unbedingt.
            var file = Path.Combine(item.Folder, video.Files.Find(f => f.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase)) ?? video.Files[0]);
            var play = new Button { Content = T($"Video ansehen: {video.Title}") };
            play.Click += (_, _) => _model.OpenFile(file);
            _videos.Children.Add(play);
        }
        _videos.IsVisible = _videos.Children.Count > 0 && _model.Settings.Shows("col.videos");
    }

    private List<CollectionItem> _many = [];

    /// <param name="name">Überschrift, wenn mehrere Alben untereinanderstehen.</param>
    private IEnumerable<AlbumTrack> Lines(IReadOnlyList<CollectionItem> discs, string name) => discs.SelectMany(i => i.Album.Tracks.OrderBy(t => t.ShownNumber).Select((t, n) => new AlbumTrack(i, t, _model.PlayItems(i, t.Number).FirstOrDefault(),
        n > 0 ? "" : string.Join(", ", new[] { name, discs.Count > 1 ? $"CD {i.Album.DiscNumber}" : "" }.Where(x => x != "")))));

    /// <summary>Was an einem Album auffällt, kann sich ändern, ohne dass es selbst neu eingelesen wird.</summary>
    private void ShowHints(IReadOnlyList<CollectionItem> discs)
    {
        var hints = CollectionWindow.Hints(discs);
        if (discs.FirstOrDefault(i => i.OtherTitles.Count > 0) is { } similar) hints.Add(T($"Gehört wohl zusammen: „{similar.OtherTitles[0].Album.Title}“, CD {similar.OtherTitles[0].Album.DiscNumber}"));
        var open = discs.SelectMany(i => i.OpenSpellings.Select(p => (Item: i, p))).DistinctBy(x => x.p).ToList();
        // Alle Namen, die an diesem Album nicht so stehen. Bei vielen Titeln genügen die ersten.
        var others = open.OrderBy(x => x.p.Kind).SelectMany(x => x.p.Names.Where(n => x.p.Kind == SpellingKind.Artist ? n.Name != x.Item.Album.Artist.Trim() : !n.Items.Contains(x.Item)).Select(n => n.Name).Concat(x.p.Wanted is { } wanted && wanted != x.Item.Album.Artist.Trim() ? [wanted] : [])).Distinct().ToList();
        if (others.Count > 0) hints.Add(T($"Auch geschrieben: {string.Join(", ", others.Take(4)) + (others.Count > 4 ? " …" : "")}"));
        (_hints.Text, _hints.IsVisible) = (string.Join(". ", hints) + ".", hints.Count > 0);
        (_compare.IsVisible, _spelling.IsVisible) = (discs.Any(i => i.Duplicate), open.Count > 0);
        _narrator.IsVisible = _model.Settings.Shows("col.narrator") && discs.Any(i => i.Album is { IsAudiobook: true, Narrator: null or "" });
        _join.IsVisible = discs.Any(i => i.OtherParts.Count > 0);
        var apart = _model.Settings.DiscFolders;
        Zugang.Benenne(_renumber, (string)(_renumber.Content = apart ? T("Nach CDs in Ordner aufteilen") : T("Dateien nach 101, 201 benennen")));
        ToolTip.SetTip(_renumber, apart ? T("Jede CD bekommt einen eigenen Ordner, darin beginnen die Titel bei 01. Vorher siehst du eine Vorschau.") : T("Alle CDs liegen danach in einem Ordner: 101 von CD 1, 201 von CD 2. Vorher siehst du eine Vorschau."));
        _renumber.IsVisible = AlbumSets.Numbered(discs, _model.Settings.ForCollection()).Count > 0;
    }

    /// <param name="places">Pfade des laufenden und der nächsten Stücke.</param>
    public void Mark(Dictionary<string, int> places)
    {
        if (places.Count == _places.Count && places.All(p => _places.TryGetValue(p.Key, out var place) && place == p.Value)) return;
        _places = places;
        foreach (var line in Tracks.GetVisualDescendants().OfType<Line>()) line.Mark(places);
    }
}
