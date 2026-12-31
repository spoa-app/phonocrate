using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Zeigt Cover aus dem Internet zur Auswahl. Das Ergebnis ist das gewählte Bild oder null.</summary>
public sealed class CoverWindow : Window
{
    /// <param name="Own">Ein eingefügtes Bild, es muss nicht mehr geladen werden.</param>
    private sealed record Hit(CoverHit Data, Bitmap Picture, Cover? Own = null)
    {
        // Das liest die Sprachausgabe vor.
        public override string ToString() => Data.Text != "" ? Data.Text : T("Cover");
    }

    private readonly MainModel _model;
    private readonly AlbumInfo _album;
    private readonly TextBox _artist = new();
    private readonly TextBox _title = new();
    private readonly Button _search = new() { Content = T("Cover suchen") };
    private readonly System.Collections.ObjectModel.ObservableCollection<Hit> _hits = [];
    private readonly ListBox _list = new() { MinHeight = 200 };
    private readonly SelectableTextBlock _status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _file = new() { Content = T("Bild vom PC wählen") };
    private readonly Button _google = new() { Content = T("Bei Google Bilder suchen") };
    private readonly Button _paste = new() { Content = T("Bild einfügen") };
    private readonly Button _accept = new() { Content = T("Übernehmen"), Classes = { "accent" }, IsEnabled = false };
    private CancellationTokenSource _work = new();
    private readonly ProgressBar _bar = new() { IsIndeterminate = true, IsVisible = false };
    private bool _loading;

    /// <param name="song">Bei Einzeltiteln wird nach diesem Lied gesucht, „Einzeltitel“ ist ja kein Album.</param>
    public CoverWindow(MainModel model, AlbumInfo album, TrackInfo? song = null)
    {
        (_model, _album) = (model, album);
        Title = T("Cover suchen");
        (Width, Height, MinWidth, MinHeight) = (760, 620, 560, 420);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        (_artist.Text, _title.Text) = album.IsUnknown ? ("", "") : song != null ? (song.Artist != "" ? song.Artist : album.Artist, song.Title) : (album.Artist, album.Title);
        var label = song != null ? T("Titel") : T("Album");

        _search.Click += async (_, _) => await SearchAsync();
        foreach (var box in new[] { _artist, _title }) box.KeyDown += async (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; await SearchAsync(); } };
        _list.ItemsSource = _hits;
        _list.ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel());
        _list.ItemTemplate = new FuncDataTemplate<Hit>((h, _) => h == null ? null : View(h));
        _list.SelectionChanged += (_, _) => _accept.IsEnabled = !_loading && _list.SelectedItem != null;
        _list.DoubleTapped += async (_, e) => { if ((e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(true) != null) await AcceptAsync(); };
        _list.KeyDown += async (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; await AcceptAsync(); } };
        _accept.Click += async (_, _) => await AcceptAsync();
        _file.Click += async (_, _) =>
        {
            var (cover, problem) = await CoverFile.ChooseAsync(this);
            if (cover != null) Close(cover); else if (problem != "") _status.Text = problem;
        };
        ToolTip.SetTip(_google, T("Öffnet deinen Browser und sucht dort nach Künstler und Album. Dabei gelten die Datenschutzhinweise von Google."));
        _google.Click += async (_, _) =>
        {
            var words = $"{_artist.Text} {_title.Text}".Trim();
            if (words == "") { _artist.Focus(); return; }
            await Launcher.LaunchUriAsync(GoogleSearch(words));
            // Die eigene Suche soll den Hinweis nicht überschreiben.
            _work.Cancel();
            _bar.IsVisible = false;
            _status.Text = T("Klick im Browser mit der rechten Maustaste auf das Bild und wähl „Bild kopieren“. Dann klick hier auf „Bild einfügen“.");
        };
        _paste.Click += async (_, _) => await PasteAsync();
        KeyDown += async (_, e) =>
        {
            if (e.Handled || e.Key != Key.V || e.KeyModifiers != KeyModifiers.Control) return;
            e.Handled = true;
            await PasteAsync();
        };
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, (_, e) => e.DragEffects = CoverFile.CanDrop(e.DataTransfer) ? DragDropEffects.Copy : DragDropEffects.None);
        DragDrop.AddDropHandler(this, async (_, e) =>
        {
            // Die Daten gibt es nur, bis dieser Aufruf zurückkehrt, deshalb zuerst lesen.
            var read = CoverFile.FromDropAsync(e.DataTransfer);
            await TakeAsync(() => read, T("Bitte ein Bild im Format JPG, PNG, GIF oder WebP wählen."));
        });
        var cancel = new Button { Content = T("Abbrechen"), IsCancel = true };
        cancel.Click += (_, _) => Close(null);

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto"), ColumnSpacing = 8, RowSpacing = 4, Margin = new Thickness(0, 0, 0, 12) };
        void Put(Control c, int row, int column) { Grid.SetRow(c, row); Grid.SetColumn(c, column); top.Children.Add(c); }
        Put(new TextBlock { Text = T("Künstler") }, 0, 0);
        Put(new TextBlock { Text = label }, 0, 1);
        Put(_artist, 1, 0);
        Put(_title, 1, 1);
        Put(_search, 1, 2);
        Zugang.Benenne(_artist, T("Künstler"));
        Zugang.Benenne(_title, label);
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Benenne(_list, T("Cover"));
        Zugang.Meldung(_status);
        var buttons = new WrapPanel { ItemSpacing = 8, LineSpacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { _google, _paste, _file, _accept, cancel } };
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _bar, _status, buttons } };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(bottom, Dock.Bottom);
        Content = new DockPanel { Margin = new Thickness(16), Children = { top, bottom, _list } };
        Zugang.Reihenfolge(top, _list, bottom);
        Opened += async (_, _) => { if (_title.Text != "" || _artist.Text != "") await SearchAsync(); else _artist.Focus(); };
        Closed += (_, _) => _work.Cancel();
    }

    public static Uri GoogleSearch(string words) => new("https://www.google.com/search?udm=2&q=" + Uri.EscapeDataString(words + " album cover"));

    private async Task PasteAsync()
    {
        if (Clipboard is { } clipboard) await TakeAsync(() => CoverFile.FromClipboardAsync(clipboard), T("In der Zwischenablage ist kein Bild."));
    }

    /// <summary>Stellt ein eigenes Bild vorn in die Auswahl, damit man es vor dem Übernehmen sieht.</summary>
    private async Task TakeAsync(Func<Task<Cover?>> read, string nothing)
    {
        if (_loading) return;
        try
        {
            if (await read() is not { } cover) { _status.Text = nothing; return; }
            _work.Cancel();
            _bar.IsVisible = false;
            var picture = new Bitmap(new MemoryStream(cover.Data));
            _hits.Insert(0, new(new("", "", T($"Eingefügtes Bild, {picture.PixelSize.Width} × {picture.PixelSize.Height}"), []), picture, cover));
            _list.SelectedIndex = 0;
            _list.ScrollIntoView(0);
            _status.Text = T("Klick auf „Übernehmen“, um dieses Bild zu nehmen.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or System.Runtime.InteropServices.COMException or TimeoutException or HttpRequestException or OperationCanceledException) { _status.Text = T($"Bild lässt sich nicht öffnen: {e.Message}"); }
    }

    private static StackPanel View(Hit hit)
    {
        var panel = new StackPanel
        {
            Width = 150, Spacing = 4,
            Children =
            {
                new Image { Source = hit.Picture, Width = 150, Height = 150, Stretch = Stretch.Uniform },
                new TextBlock { Text = hit.Data.Text, Classes = { "hint" }, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis },
            },
        };
        Zugang.Benenne(panel.Children[0], "Cover");
        ToolTip.SetTip(panel, hit.Data.Text);
        return panel;
    }

    private async Task SearchAsync()
    {
        _work.Cancel();
        var work = _work = new CancellationTokenSource();
        var (artist, title) = ((_artist.Text ?? "").Trim(), (_title.Text ?? "").Trim());
        _hits.Clear();
        if (artist == "" && title == "") { _status.Text = ""; _artist.Focus(); return; }
        _status.Text = T("Cover wird gesucht …");
        _bar.IsVisible = true;
        // Die gespeicherte Kennung gilt nur, solange nach diesem Album gesucht wird.
        var known = artist == _album.Artist && title == _album.Title ? _album : null;
        try
        {
            var problem = await _model.FindCoversAsync(artist, title, known, hit =>
            {
                if (work.IsCancellationRequested) return;
                try { _hits.Add(new(hit, new Bitmap(new MemoryStream(hit.Preview)))); }
                catch (Exception e) when (e is ArgumentException or InvalidOperationException) { }
            }, work.Token);
            if (work.IsCancellationRequested) return;
            _status.Text = _hits.Count > 0 ? T($"Gefundene Cover: {_hits.Count}. Wähl eines aus.") : problem != "" ? problem : T("Kein Cover gefunden.");
        }
        catch (OperationCanceledException) { }
        // Eine neue Suche zeigt ihren eigenen Fortschritt.
        finally { if (work == _work || _work.IsCancellationRequested) _bar.IsVisible = false; }
    }

    private async Task AcceptAsync()
    {
        if (_loading || _list.SelectedItem is not Hit hit) return;
        if (hit.Own != null) { Close(hit.Own); return; }
        // Die weitere Suche ist damit überflüssig.
        _work.Cancel();
        _bar.IsVisible = false;
        _work = new CancellationTokenSource();
        (_loading, _accept.IsEnabled) = (true, false);
        _status.Text = T("Das Cover wird geladen …");
        try
        {
            var (cover, problem) = await _model.LoadCoverAsync(hit.Data, _work.Token);
            if (cover != null) { Close(cover); return; }
            _status.Text = problem != "" ? problem : T("Dieses Cover lässt sich nicht laden. Bitte nimm ein anderes.");
        }
        catch (OperationCanceledException) { }
        finally { (_loading, _accept.IsEnabled) = (false, _list.SelectedItem != null); }
    }
}
