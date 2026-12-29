using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Alle gespeicherten CDs mit Suche und Filtern. Bleibt beim Rippen offen.</summary>
public sealed class CollectionWindow : Window
{
    private readonly MainModel _model;
    private readonly TextBox _search = new() { PlaceholderText = T("Suchen, auch Wortteile: Titel, Künstler, Album, Genre, Jahr") };
    private readonly ComboBox _view = new() { ItemsSource = new[] { T("Alben"), T("Einzelne Titel") }, SelectedIndex = 0, MinWidth = 140 };
    private readonly ComboBox _kind = new() { ItemsSource = Areas.All.Select(Areas.NameOf).Prepend(T("Alle Bereiche")).ToArray(), SelectedIndex = 0 };
    private readonly TextBox _from = new() { MaxLength = 4, Width = 64 };
    private readonly TextBox _to = new() { MaxLength = 4, Width = 64 };
    /// <summary>Was sich an der Sammlung prüfen lässt, mit einem Rat, wie es sich beheben lässt.</summary>
    private static (string Name, string Advice, Func<CollectionItem, bool> Applies)[] Checks =>
    [
        (T("Alle CDs"), "", _ => true),
        (T("Ohne Cover"), T("Weder im Ordner noch in der Musik steckt ein Bild. Markier ein Album und klick auf „Bearbeiten“, dort sucht das Programm auch im Internet."), i => i.LacksCover),
        (T("Unvollständig"), T("Es fehlen Musikdateien. Leg die CD noch einmal ein, dann liest das Programm die fehlenden Titel."), i => i.Incomplete),
        (T("Doppelt"), T("Dieselbe CD oder dasselbe Album ist mehrfach gespeichert. Mit „Doppelte vergleichen“ siehst du die Fassungen nebeneinander und entscheidest, was mit ihnen geschieht."), i => i.Duplicate),
        (T("Ohne Jahr"), T("Trag das Jahr unter „Bearbeiten“ ein, auch für mehrere Alben auf einmal."), i => i.LacksYear),
        (T("Ohne Genre"), T("Trag das Genre unter „Bearbeiten“ ein, auch für mehrere Alben auf einmal."), i => i.LacksGenre),
        (T("Ohne Titeldaten"), T("Künstler und Titel fehlen noch. Markier die CD und klick auf „Neu taggen“."), i => i.Album.IsUnknown),
        (T("Unsicher gelesen"), T("Mindestens ein Titel ließ sich nicht sicher lesen. Reinige die CD und leg sie noch einmal ein."), i => i.BadTracks.Count > 0),
        (T("Mit Verlust"), T("Diese Alben gibt es nur als MP3 oder in einem ähnlichen Format. Hast du die CD noch, bekommst du durch neues Einlesen das Original."), i => i.IsLossy),
        (T("Schwache Qualität"), T("Mindestens ein Titel ist so stark komprimiert, dass man es hören kann. Hier lohnt sich neues Einlesen zuerst."), i => i.IsWeak),
    ];
    private readonly ToggleButton[] _checks = Checks.Select(_ => new ToggleButton { Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(10, 4) }).ToArray();
    private int _check;
    private const int Twice = 3;
    private readonly Button _all = new() { Content = T("Alle markieren") };
    private readonly SelectableTextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly ListBox _list = new() { SelectionMode = SelectionMode.Multiple };
    private readonly Button _edit = new() { Content = T("Bearbeiten") };
    private readonly Button _retag = new() { Content = T("Neu taggen") };
    private readonly Button _covers = new() { Content = T("Cover ergänzen") };
    private readonly Button _ripped = new() { IsVisible = false };
    private readonly Button _export = new() { Content = T("Liste exportieren") };
    private readonly Button _playlists = new() { Content = T("Wiedergabelisten") };
    private readonly Button _enlist = new() { Content = T("Zur Wiedergabeliste") };
    private readonly Button _twice = new() { Content = T("Doppelte vergleichen") };
    private readonly Button _import = new() { Content = T("Alte Musik übernehmen") };
    private readonly Button _backup = new() { Content = T("Sammlung sichern"), Classes = { "accent" } };
    private readonly Button _player = new() { Content = T("Auf Player übertragen") };
    private readonly Button _play = new() { Content = T("Abspielen") };
    private readonly Button _queue = new() { Content = T("Zur Warteschlange") };
    private readonly Button _folder = new() { Content = T("Ordner öffnen") };

    /// <summary>Eine Zeile: ein Album oder ein einzelner Titel daraus.</summary>
    private sealed record Entry(CollectionItem Item, TrackHit? Track);

    public CollectionWindow(MainModel model)
    {
        _model = model;
        Title = T("Sammlung");
        Width = 960;
        Height = 600;
        MinWidth = 920;
        MinHeight = 320;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _search.TextChanged += (_, _) => Fill();
        _from.TextChanged += (_, _) => Fill();
        _to.TextChanged += (_, _) => Fill();
        _view.SelectionChanged += (_, _) => Fill();
        _kind.SelectionChanged += (_, _) => Fill();
        for (var n = 0; n < Checks.Length; n++)
        {
            var index = n;
            _checks[n].Click += (_, _) => { _check = index; Fill(); };
            if (Checks[n].Advice != "") ToolTip.SetTip(_checks[n], Checks[n].Advice);
        }
        _all.Click += (_, _) => { _list.SelectAll(); _list.Focus(); };
        _list.SelectionChanged += (_, _) => UpdateButtons();
        _list.ItemTemplate = new FuncDataTemplate<Entry>((item, _) => item == null ? null : Row(item));
        CopyText.Enable(_list, o => o is Entry { Item: var i, Track: var t }
            ? $"{(t != null ? T($"{t.Title} – {t.Artist}, Titel {Shown(i, t)} auf ") : $"{i.Album.Artist} – ")}{i.Album.Title}{(i.Album.Year != "" ? $" ({i.Album.Year})" : "")}{Environment.NewLine}{i.Folder}" : "");
        _list.DoubleTapped += (_, _) => Play();
        _list.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter && _play.IsEnabled) { e.Handled = true; Play(); } };
        Dragging.Enable(_list, () => new(Chosen(), false));
        _play.Click += (_, _) => Play();
        _queue.Click += (_, _) => _model.Enqueue(Chosen());
        ToolTip.SetTip(_play, T("Spielt die markierten Alben oder Titel, auch mit Doppelklick. Ein einzelner Titel spielt danach mit der Liste weiter."));
        ToolTip.SetTip(_queue, T("Hängt die markierten Alben oder Titel an die Warteschlange an. Du kannst sie auch mit der Maus nach unten auf die Leiste ziehen."));
        _folder.Click += (_, _) => OpenFolder();
        _retag.Click += async (_, _) =>
        {
            if (_list.SelectedItem is not Entry { Item: var item } || !_model.CanEdit) return;
            (Owner as Window)?.Activate();
            await _model.OpenRecordAsync(item.RecordPath);
        };
        _edit.Click += async (_, _) => await EditAsync();
        ToolTip.SetTip(_edit, T("Tags und Cover ändern, auch für mehrere Alben oder Titel. Mit Strg oder Umschalt wählst du mehrere aus."));
        _covers.Click += async (_, _) =>
        {
            _covers.IsEnabled = false;
            _summary.Text = await _model.CompleteCoversAsync();
            _covers.IsEnabled = true;
        };
        _ripped.Click += (_, _) => ImportWindow.Open(_model, (Window)Owner!, true);
        ToolTip.SetTip(_ripped, T("Kopiert gerippte CDs, die noch nicht in der Sammlung sind, nach einer Vorschau dorthin"));
        _import.Click += (_, _) => ImportWindow.Open(_model, (Window)Owner!);
        _backup.Click += (_, _) => BackupWindow.Open(_model, (Window)Owner!, false);
        _player.Click += (_, _) => BackupWindow.Open(_model, (Window)Owner!, true);
        _export.Click += async (_, _) => await ExportAsync();
        _playlists.Click += (_, _) => PlaylistWindow.Open(_model, (Window)Owner!);
        _twice.Click += (_, _) => DuplicateWindow.Open(_model, (Window)Owner!);
        _enlist.Click += async (_, _) => await ShowListsAsync();
        ToolTip.SetTip(_import, T("Alte Musikordner einlesen, Vorschau ansehen und in die Sammlung kopieren"));
        ToolTip.SetTip(_player, T("Bringt zum Beispiel den Bluesound Vault auf den Stand der Sammlung"));
        ToolTip.SetTip(_backup, T("Geprüfte Kopie der ganzen Sammlung auf einer anderen Festplatte anlegen oder aktualisieren"));
        ToolTip.SetTip(_export, T("Die Sammlung oder das Suchergebnis als PDF oder Tabelle speichern"));
        ToolTip.SetTip(_playlists, T("Listen für Player zusammenstellen, von Hand oder nach Regeln"));
        ToolTip.SetTip(_enlist, T("Nimmt die markierten Alben oder Titel in eine Wiedergabeliste auf"));
        ToolTip.SetTip(_covers, T($"Legt in jedem Album das vorhandene Cover auch unter den fehlenden Namen ab: {string.Join(", ", _model.Settings.CoverFileNames)}"));
        ToolTip.SetTip(_retag, T("Öffnet das Album im Hauptfenster, auch zum Prüfen der Kopie"));

        var sources = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _ripped, _import } };
        Grid.SetColumn(_kind, 1);
        Grid.SetColumn(sources, 2);
        var copies = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _player, _backup } };
        Grid.SetColumn(copies, 1);
        static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };
        var limits = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _view, Label(T("Jahr von")), _from, Label(T("bis")), _to } };
        var checks = new WrapPanel { LineSpacing = 8 };
        checks.Children.AddRange(_checks);
        var marks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Top, Children = { _playlists, _all } };
        Grid.SetColumn(marks, 1);
        var top = new StackPanel
        {
            Spacing = 8, Margin = new Thickness(0, 0, 0, 12),
            Children = { new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Children = { _search, _kind, sources } }, new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { limits, copies } },
                new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { checks, marks } } },
        };
        // Mit langen Beschriftungen stehen die Knöpfe in zwei Zeilen.
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { _play, _queue, _enlist, _export, _twice, _covers, _folder, _retag, _edit } };
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _summary, buttons } };
        Zugang.Benenne(_search, _search.PlaceholderText);
        Zugang.Benenne(_kind, T("Bereich"));
        Zugang.Benenne(_view, T("Ansicht"));
        Zugang.Benenne(_from, T("Jahr von"));
        Zugang.Benenne(_to, T("Jahr bis"));
        Zugang.Benenne(_list, T("Sammlung"));
        Zugang.Meldung(_summary);
        Zugang.Reihenfolge(top, _list, bottom);
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        var main = new DockPanel { Margin = new Thickness(16), Children = { top, bottom, _list } };
        var bar = new PlayerBar(_model, true);
        DockPanel.SetDock(bar, Dock.Bottom);
        Content = new DockPanel { Children = { bar, main } };
        Zugang.Reihenfolge(main, bar);

        _model.CollectionChanged += Fill;
        _model.PropertyChanged += OnModelChanged;
        Closed += (_, _) => { _model.CollectionChanged -= Fill; _model.PropertyChanged -= OnModelChanged; };
        Opened += (_, _) =>
        {
            // Wie breit die Knöpfe sind, hängt von der Sprache ab.
            limits.Measure(Size.Infinity);
            copies.Measure(Size.Infinity);
            MinWidth = Math.Max(MinWidth, limits.DesiredSize.Width + copies.DesiredSize.Width + 48);
            Width = Math.Max(Width, MinWidth);
        };
        Fill();
    }

    private async Task ExportAsync()
    {
        if (_model.Collection is not { } collection) return;
        var shown = (_list.ItemsSource as IEnumerable<Entry> ?? []).Select(e => e.Item).DistinctBy(i => i.RecordPath, StringComparer.OrdinalIgnoreCase).ToList();
        await new ExportWindow([.. collection.Items], shown).ShowDialog(this);
    }

    /// <summary>Zeigt die Listen, die sich von Hand füllen lassen.</summary>
    private async Task ShowListsAsync()
    {
        try
        {
            var lists = await _model.WithPlaylistsAsync(s => s.Load());
            var menu = new MenuFlyout();
            foreach (var p in lists.Where(p => p.Rule == null)) Add(p.Name, p);
            Add(T("Neue Liste"), new Playlist { Name = PlaylistWindow.FreeName(lists.Select(p => p.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase)) });
            menu.ShowAt(_enlist);

            void Add(string name, Playlist p)
            {
                // Ein Unterstrich im Namen ist kein Zugriffskürzel.
                var item = new MenuItem { Header = new TextBlock { Text = name } };
                Zugang.Benenne(item, name);
                item.Click += async (_, _) => await EnlistAsync(p);
                menu.Items.Add(item);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _summary.Text = e.Message; }
    }

    private async Task EnlistAsync(Playlist list)
    {
        var chosen = Selection().SelectMany(e => e.Track is { } t ? [(e.Item, t.Number)] : e.Item.Album.Tracks.OrderBy(t => t.ShownNumber).Select(t => (e.Item, t.Number))).ToList();
        var isNew = list.File == "";
        try
        {
            var added = await _model.WithPlaylistsAsync(s =>
            {
                var fresh = chosen.Select(c => s.Entry(c.Item, c.Number)).OfType<PlaylistEntry>().Where(e => list.Entries.All(x => x.Path != e.Path)).Distinct().ToList();
                list.Entries.AddRange(fresh);
                s.Save(list);
                return fresh.Count;
            });
            _summary.Text = added == 1 ? T($"1 Titel zu „{list.Name}“ hinzugefügt.") : T($"{added} Titel zu „{list.Name}“ hinzugefügt.");
            // Eine neue Liste braucht gleich einen Namen.
            if (isNew) PlaylistWindow.Open(_model, (Window)Owner!, list.File);
            else _model.NotifyPlaylists();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _summary.Text = T($"Nicht gespeichert: {e.Message}"); }
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainModel.CanEdit)) UpdateButtons();
    }

    private void UpdateButtons()
    {
        var count = _list.SelectedItems?.Count ?? 0;
        _folder.IsEnabled = count == 1;
        _retag.IsEnabled = count == 1 && _model.CanEdit;
        _enlist.IsEnabled = _play.IsEnabled = _queue.IsEnabled = count > 0 && _model.Collection is { Offline: false };
        _edit.IsEnabled = count > 0 && _model.CanEdit && _model.Collection is { Offline: false };
    }

    /// <summary>Die markierten Zeilen in der Reihenfolge der Liste.</summary>
    private List<Entry> Selection()
    {
        var chosen = _list.SelectedItems?.OfType<Entry>().ToHashSet() ?? [];
        return (_list.ItemsSource as IEnumerable<Entry> ?? []).Where(chosen.Contains).ToList();
    }

    private List<PlayItem> Chosen() => [.. Selection().SelectMany(e => _model.PlayItems(e.Item, e.Track?.Number))];

    private void Play()
    {
        if (!_play.IsEnabled) return;
        var chosen = Chosen();
        if (chosen.Count == 0) { _summary.Text = T("Datei fehlt"); return; }
        // Ein einzelner Titel nimmt die übrige Liste mit, damit es danach weitergeht.
        if (Selection() is [{ Track: not null }])
        {
            var all = (_list.ItemsSource as IEnumerable<Entry> ?? []).SelectMany(e => _model.PlayItems(e.Item, e.Track?.Number)).ToList();
            _model.Player.Play(all, all.FirstOrDefault(i => i.Path == chosen[0].Path));
        }
        else _model.Player.Play(chosen);
    }

    private async Task EditAsync()
    {
        var chosen = Selection();
        if (chosen.Count == 0 || !_model.CanEdit) return;
        var items = chosen.Select(e => e.Item).DistinctBy(i => i.RecordPath, StringComparer.OrdinalIgnoreCase).ToList();
        var tracks = chosen[0].Track == null ? null : chosen.Select(e => (e.Item.RecordPath, e.Track!.Number)).ToHashSet();
        await new EditWindow(_model, items, tracks).ShowDialog(this);
    }

    private void Fill()
    {
        if (_model.Collection is not { } collection)
        {
            _summary.Text = T("Die Sammlung wird durchsucht …");
            UpdateButtons();
            return;
        }
        var waiting = _model.Waiting;
        (_ripped.IsVisible, _ripped.Content) = (waiting > 0, waiting == 1 ? T("1 gerippte CD übernehmen") : T($"{waiting} gerippte CDs übernehmen"));
        var selected = Selection().Select(e => (e.Item.RecordPath, e.Track?.Number)).ToHashSet();
        var query = new SearchQuery(_search.Text ?? "", Year(_from), Year(_to));
        var items = _kind.SelectedIndex <= 0 ? collection.Items : [.. collection.Items.Where(i => i.Album.Area == Areas.All[_kind.SelectedIndex - 1])];
        var chosen = items.Where(Checks[_check].Applies);
        for (var n = 0; n < Checks.Length; n++)
        {
            var hits = items.Count(Checks[n].Applies);
            _checks[n].Content = $"{Checks[n].Name}: {hits}";
            _checks[n].IsChecked = n == _check;
            // Was in Ordnung ist, tritt zurück. Die gewählte Prüfung bleibt bedienbar, auch wenn gerade der letzte Fund behoben ist.
            _checks[n].IsEnabled = hits > 0 || n == 0 || n == _check;
        }
        List<Entry> shown;
        string count;
        if (_view.SelectedIndex == 1)
        {
            const int limit = 1000;
            var byPath = chosen.ToDictionary(i => i.RecordPath, StringComparer.OrdinalIgnoreCase);
            // Der Filter greift erst nach der Datenbank, deshalb dann alle Treffer holen.
            var hits = collection.FindTracks(query, _check > 0 || _kind.SelectedIndex > 0 ? int.MaxValue : limit + 1).Where(h => byPath.TryGetValue(h.RecordPath, out var i) && (_check != Twice || i.DuplicateAlbum || i.DuplicateTracks.Contains(h.Number))).ToList();
            shown = hits.Take(limit).Select(h => new Entry(byPath[h.RecordPath], h)).ToList();
            count = hits.Count > limit ? T($"Die ersten {limit} Titel, grenze die Suche weiter ein") : hits.Count == 1 ? T("1 Titel") : T($"{hits.Count} Titel");
        }
        else
        {
            var matches = query.IsEmpty ? null : collection.FindAlbums(query);
            shown = chosen.Where(i => matches == null || matches.Contains(i.RecordPath))
                .OrderBy(i => i.Album.Artist, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.Year).ThenBy(i => i.Album.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.Album.DiscNumber)
                .Select(i => new Entry(i, null)).ToList();
            var all = collection.Items.Count == 1 ? T("1 CD") : T($"{collection.Items.Count} CDs");
            count = shown.Count == collection.Items.Count ? all : T($"{shown.Count} von {all}");
        }
        _list.ItemsSource = shown;
        foreach (var e in shown.Where(e => selected.Contains((e.Item.RecordPath, e.Track?.Number)))) _list.SelectedItems!.Add(e);
        _summary.Text = collection.Items.Count == 0 ? T($"In der Sammlung ist noch keine CD: {_model.Settings.EffectiveCollectionFolder}") : count + (collection.Offline ? T(". Der Ordner der Sammlung ist nicht erreichbar, das ist der letzte bekannte Stand.") : "");
        _all.IsEnabled = shown.Count > 0;
        UpdateButtons();
    }

    private static int? Year(TextBox box) => box.Text is { Length: 4 } t && int.TryParse(t, out var year) ? year : null;

    private static Control Row(Entry e) => e.Track is { } t ? TrackRow(e.Item, t) : AlbumRow(e.Item);

    private static int Shown(CollectionItem i, TrackHit t) => i.Album.Tracks.FirstOrDefault(x => x.Number == t.Number)?.ShownNumber ?? t.Number;

    private static StackPanel TrackRow(CollectionItem i, TrackHit t)
    {
        var a = i.Album;
        var panel = new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = $"{t.Title} – {t.Artist}", FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
                new TextBlock { Text = T($"{t.Seconds / 60}:{t.Seconds % 60:00}, Titel {Shown(i, t)} auf {a.Title}{(a.Year != "" ? $" ({a.Year})" : "")}{(a.DiscCount > 1 ? T($", CD {a.DiscNumber}") : "")}"), Classes = { "hint" } },
            },
        };
        if (i.Qualities?.GetValueOrDefault(t.Number) is { } quality) panel.Children.Add(new TextBlock { Text = T($"Qualität: {quality.Description}"), Classes = { "hint" } });
        ToolTip.SetTip(panel, i.Qualities?.GetValueOrDefault(t.Number) is { } q ? $"{T($"Qualität: {q.Description}")}\n{i.Folder}" : i.Folder);
        return panel;
    }

    internal static string Facts(CollectionItem i)
    {
        var formats = string.Join(T(" und "), i.Formats.Order().Select(f => f[1..].ToUpperInvariant()));
        return T($"{i.TrackCount} Titel{(formats != "" ? $", {formats}" : "")}, {(i.Record.ImportedFrom != "" ? T("übernommen") : T("gespeichert"))} am {i.Record.SavedAt:dd.MM.yyyy}")
                    + (i.Record.Approximate ? "" : ", ")
                    + (i.Record.Approximate ? "" : i is { Confirmed: 0, Record.ImportedFrom: not "" } ? T("Kopie noch nicht geprüft") : i.Confirmed == i.TrackCount ? T("alle Titel bestätigt") : T($"{i.Confirmed} von {i.TrackCount} Titeln bestätigt"));
    }

    private static StackPanel AlbumRow(CollectionItem i)
    {
        var a = i.Album;
        var name = a.IsUnknown ? a.Title : $"{a.Artist} – {a.Title}{(a.Year != "" ? $" ({a.Year})" : "")}{(a.DiscCount > 1 ? T($", CD {a.DiscNumber} von {a.DiscCount}") : "")}";
        var hints = new List<string>();
        if (i.BadTracks.Count > 0) hints.Add(T($"Titel {string.Join(", ", i.BadTracks)} unsicher gelesen"));
        if (i.Incomplete) hints.Add(T("Es fehlen Musikdateien"));
        if (i.DuplicateAlbum) hints.Add(T("Mehrfach vorhanden"));
        if (i.DuplicateTracks.Count > 0) hints.Add(T($"Auch auf anderen Alben: Titel {string.Join(", ", i.DuplicateTracks.Order().Select(n => i.Album.Tracks.FirstOrDefault(t => t.Number == n)?.ShownNumber ?? n))}"));
        if (a.Area != Area.Music) hints.Add(Areas.NameOf(a.Area));
        if (a.IsUnknown) hints.Add(T("Künstler und Titel fehlen"));
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        panel.Children.Add(new TextBlock { Text = Facts(i), Classes = { "hint" } });
        if (i.Quality is { } quality) panel.Children.Add(new TextBlock { Text = T($"Qualität: {quality.Description}"), Classes = { "hint" } });
        if (hints.Count > 0) panel.Children.Add(new TextBlock { Text = string.Join(". ", hints) + ".", TextWrapping = TextWrapping.Wrap });
        ToolTip.SetTip(panel, QualityTip(i));
        return panel;
    }

    /// <summary>Format und Qualität, einzeln für jeden Titel, sobald sie sich unterscheiden. Dieselben Angaben stehen in der Ansicht „Einzelne Titel“ auch ohne Maus.</summary>
    internal static string QualityTip(CollectionItem i)
    {
        var lines = new List<string>();
        var tracks = i.Album.Tracks.Where(t => i.Qualities?.ContainsKey(t.Number) == true).Select(t => (Track: t, Text: i.Qualities![t.Number].Description)).ToList();
        if (tracks.Select(t => t.Text).Distinct().Count() == 1) lines.Add(T($"Qualität: {tracks[0].Text}"));
        else
        {
            lines.AddRange(tracks.Take(30).Select(t => $"{t.Track.ShownNumber:00} {t.Track.Title}: {t.Text}"));
            if (tracks.Count > 30) lines.Add("…");
        }
        return string.Join('\n', [.. lines, i.Folder]);
    }

    private void OpenFolder()
    {
        if (_list.SelectedItem is not Entry { Item: var item } entry) return;
        var file = entry.Track == null ? null : item.Record.Tracks.FirstOrDefault(t => t.Number == entry.Track.Number)?.Files.FirstOrDefault();
        _model.ShowFolder(item.Folder, file == null ? null : Path.Combine(item.Folder, Path.GetFileName(file)));
    }
}
