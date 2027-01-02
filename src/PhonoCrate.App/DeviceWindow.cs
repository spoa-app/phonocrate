using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Kopiert Musik auf einen USB-Stick, eine Speicherkarte, einen MP3-Player oder in einen Ordner für das Handy.</summary>
public sealed class DeviceWindow : JobWindow
{
    private sealed record Choice(string Name, IReadOnlyList<(CollectionItem Item, int? Number)> Songs, string Playlist = "") { public override string ToString() => Name; }

    private readonly MainModel _model;
    private readonly ComboBox _what = new() { HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
    private readonly RadioButton _mp3 = new() { Content = T("MP3, das spielt jedes Gerät"), GroupName = "Format" };
    private readonly RadioButton _same = new() { Content = T("Unverändert, zum Beispiel FLAC"), GroupName = "Format" };
    private readonly TextBox _target = new() { PlaceholderText = @"E:\" + T("Musik") };
    private readonly Button _browse = new() { Content = T("Ordner wählen") };
    private readonly Button _show = new() { Content = T("Ordner öffnen"), IsVisible = false };
    private readonly List<Choice> _choices = [];
    private int _round;
    private List<ExportStep>? _plan;
    private static DeviceWindow? _open;

    /// <param name="marked">Was in der Sammlung markiert ist.</param>
    /// <param name="shown">Alles, was die Sammlung gerade zeigt.</param>
    public static void Open(MainModel model, Window owner, IReadOnlyList<(CollectionItem Item, int? Number)> marked, IReadOnlyList<(CollectionItem Item, int? Number)> shown)
    {
        // Läuft schon etwas, zeigt ein zweiter Klick das laufende Fenster.
        if (_open is { Working: true }) { _open.Activate(); return; }
        _open?.Close();
        var window = _open = new DeviceWindow(model, marked, shown);
        window.Closed += (_, _) => { if (_open == window) _open = null; };
        window.Show(owner);
    }

    private DeviceWindow(MainModel model, IReadOnlyList<(CollectionItem Item, int? Number)> marked, IReadOnlyList<(CollectionItem Item, int? Number)> shown)
    {
        _model = model;
        IReadOnlyList<(CollectionItem, int?)> all = [.. ListExport.Sort(model.Collection?.Items ?? []).Select(i => (i, (int?)null))];
        static int Count(IEnumerable<(CollectionItem Item, int? Number)> c) => c.Sum(x => x.Number == null ? x.Item.TrackCount : 1);
        void Add(string name, IReadOnlyList<(CollectionItem Item, int? Number)> songs) { if (songs.Count > 0) _choices.Add(new($"{name} ({Songs(Count(songs))})", songs)); }
        Add(T("Markierte Musik"), marked);
        if (Count(shown) < Count(all)) Add(T("Aktuelles Suchergebnis"), shown);
        Add(T("Ganze Sammlung"), all);
        _what.ItemsSource = _choices.ToList();
        _what.SelectedIndex = 0;
        (_mp3.IsChecked, _same.IsChecked) = (model.Settings.DeviceMp3, !model.Settings.DeviceMp3);
        _target.Text = model.Settings.DeviceFolder;
        Start.Content = T("Jetzt kopieren");

        _what.SelectionChanged += async (_, _) => await PlanAsync();
        _mp3.IsCheckedChanged += async (_, _) => await PlanAsync();
        _target.TextChanged += (_, _) => { _show.IsVisible = false; Lock(Working); };
        _browse.Click += async (_, _) => await BrowseAsync();
        _show.Click += (_, _) => _model.ShowFolder(Target);
        Start.Click += async (_, _) => await CopyAsync();
        Zugang.Benenne(_what, T("Auswahl"));
        Zugang.Benenne(_target, T("Ordner auf dem Gerät"));

        static StackPanel Group(string name, params Control[] children)
        {
            var panel = new StackPanel { Spacing = 4, Children = { new TextBlock { Text = name, FontWeight = FontWeight.SemiBold } } };
            panel.Children.AddRange(children);
            return panel;
        }
        // Apple lässt Musik von außen nur über eine App ins Gerät. VLC ist kostenlos und nimmt sie im Browser entgegen.
        Expander Apple()
        {
            var vlc = new Button { Content = "VLC (App Store)" };
            vlc.Click += async (_, _) => await Launcher.LaunchUriAsync(new Uri("https://apps.apple.com/app/vlc-media-player/id650377962"));
            return new Expander
            {
                Header = T("iPhone und iPod touch: So geht es"), HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                Content = new StackPanel { Spacing = 8, Children = { new SelectableTextBlock { Text = T("1. Installiere dort die kostenlose App „VLC“ aus dem App Store.\n2. Wähl oben einen Ordner auf dem PC und kopier die Musik hinein, am besten als MP3.\n3. Schalte in VLC unter Netzwerk das Teilen über WLAN ein. VLC zeigt dann eine Adresse. Beide Geräte müssen im selben WLAN sein.\n4. Öffne diese Adresse am PC im Browser und zieh die Dateien aus dem Ordner auf die Seite. VLC muss dabei offen bleiben.\n5. Danach spielst du die Musik in VLC ab. In der Musik-App von Apple erscheint sie nicht."), TextWrapping = TextWrapping.Wrap }, vlc } },
            };
        }
        static SelectableTextBlock Hint(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Classes = { "hint" } };
        Grid.SetColumn(_browse, 1);
        Grid.SetColumn(_show, 2);
        Build(T("Auf Stick oder Handy"), new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Group(T("Auswahl"), _what),
                Group(T("Format"), _mp3, _same, Hint(T($"Vorhandene MP3 werden kopiert, alles andere wird umgewandelt ({Mp3Maker.Describe(model.Settings)}). Die Sammlung bleibt unverändert."))),
                Group(T("Ordner auf dem Gerät"), new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 8, Children = { _target, _browse, _show } },
                    Hint(T("Handy mit Android: Zeigt Windows dafür keinen Laufwerksbuchstaben, wähl hier einen Ordner auf dem PC und zieh ihn danach im Explorer in den Ordner „Music“ des Handys."))),
                Apple(),
            },
        });
        Opened += async (_, _) =>
        {
            await Task.WhenAll(PlanAsync(), AddListsAsync(), SuggestAsync());
        };
    }

    private string Target => (_target.Text ?? "").Trim().Trim('"');

    protected override void Lock(bool busy)
    {
        _what.IsEnabled = _mp3.IsEnabled = _same.IsEnabled = _target.IsEnabled = _browse.IsEnabled = !busy;
        Start.IsEnabled = !busy && _plan is { Count: > 0 } && Target != "";
    }

    /// <summary>Wiedergabelisten stehen nach den Alben zur Wahl.</summary>
    private async Task AddListsAsync()
    {
        try
        {
            var root = _model.Settings.EffectiveCollectionFolder;
            var items = _model.Collection?.Items.ToList() ?? [];
            var lists = await _model.WithPlaylistsAsync(s =>
            {
                var places = new Dictionary<string, (CollectionItem, int?)>(StringComparer.OrdinalIgnoreCase);
                foreach (var i in items)
                    foreach (var t in i.Record.Tracks)
                        foreach (var f in t.Files) places.TryAdd(Path.GetRelativePath(root, Path.Combine(i.Folder, f)).Replace(Path.DirectorySeparatorChar, '/'), (i, t.Number));
                return s.Load().Select(p => (p.Name, Songs: p.Entries.Where(e => places.ContainsKey(e.Path)).Select(e => places[e.Path]).ToList())).Where(p => p.Songs.Count > 0).ToList();
            });
            if (lists.Count == 0 || Working) return;
            _choices.AddRange(lists.Select(p => new Choice($"{T("Wiedergabelisten")}: {p.Name} ({Songs(p.Songs.Count)})", p.Songs, p.Name)));
            var chosen = _what.SelectedIndex;
            _what.ItemsSource = _choices.ToList();
            _what.SelectedIndex = chosen;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Steckt genau ein Stick oder eine Karte, ist das wohl gemeint.</summary>
    private async Task SuggestAsync()
    {
        if (Target != "" || !OperatingSystem.IsWindows()) return;
        var found = await Task.Run(() =>
        {
            try { return DriveInfo.GetDrives().Where(d => d is { DriveType: DriveType.Removable, IsReady: true }).Select(d => d.Name).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
        });
        if (found.Count == 1 && Target == "") _target.Text = Path.Combine(found[0], T("Musik"));
    }

    private DeviceExport Create(string target) => new(Plain(), target, _mp3.IsChecked == true, _model.FindFfmpeg);
    private Settings Plain() => _model.Settings.Clone();

    private async Task PlanAsync()
    {
        if (Working || _what.SelectedItem is not Choice choice) return;
        var round = ++_round;
        _plan = null;
        Lock(false);
        Status.Text = T("Die Dateien werden angesehen …");
        try
        {
            var export = Create("");
            var plan = await Task.Run(() => export.Plan(choice.Songs));
            // Inzwischen kann etwas anderes gewählt sein.
            if (round != _round || Working) return;
            _plan = plan;
            var (songs, convert) = (plan.Count(s => s.Item != null), plan.Count(s => s.Convert));
            Status.Text = songs == 0 ? T("Datei fehlt") : T($"{Songs(songs)}, ungefähr {Size(plan.Sum(s => s.Size))}.") + (convert > 0 ? " " + T($"Davon umzuwandeln: {convert}.") : "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { if (round == _round) Status.Text = e.Message; }
        Lock(false);
    }

    private async Task BrowseAsync()
    {
        var choice = await this.OrdnerAsync(new FolderPickerOpenOptions { Title = T("Ordner auf dem Gerät") }, _target.Text);
        if (choice.Problem != "") Status.Text = choice.Problem;
        if (choice.Pfad is { } path) _target.Text = path;
    }

    private Task CopyAsync() => RunAsync(T("Die Übertragung beginnt …"), T("Abgebrochen. Fertig kopierte Dateien bleiben erhalten, beim nächsten Mal geht es dort weiter."), async (progress, ct) =>
    {
        if (_plan is not { } plan || _what.SelectedItem is not Choice choice) return;
        var (target, mp3) = (Target, _mp3.IsChecked == true);
        _model.Change(s => (s.DeviceFolder, s.DeviceMp3) = (target, mp3));
        var export = Create(target);
        var count = await Task.Run(() => export.Run(plan, choice.Playlist, progress, ct), CancellationToken.None);
        var failed = plan.Where(s => s.Error != "").ToList();
        var already = plan.Count - count - failed.Count;
        Status.Text = T($"Fertig. Kopiert und geprüft: {count} Dateien.") + (already > 0 ? " " + T($"Schon aktuell: {already}.") : "")
            + " " + T("Wirf Stick oder Karte in Windows aus, bevor du sie abziehst.") + (failed.Count > 0 ? $" {T("Was nicht ging")}:" : "");
        ShowProblems(failed.Select(s => $"{s.Path}: {s.Error}"));
        _show.IsVisible = true;
    });
}
