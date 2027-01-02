using System.Collections.ObjectModel;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Ein Musikvideo im Datenteil der eingelegten CD.</summary>
public sealed class VideoRow(DiscVideo video) : Observable
{
    private bool _selected = true;
    private string _title = "", _state = "";
    private double _fraction;
    public DiscVideo Video => video;
    public string Size => T($"{video.Size / 1e6:0} MB");
    public string SelectName => T($"Video speichern: {Title}");
    public string TitleName => T("Name des Videos");
    public bool Selected { get => _selected; set => Set(ref _selected, value); }
    public string Title { get => _title; set { if (value == _title) return; Set(ref _title, value); Own = true; Changed(nameof(SelectName)); } }
    /// <summary>Jemand hat den Namen selbst eingetragen.</summary>
    public bool Own { get; private set; }
    public void Suggest(string title) { if (Own) return; Title = title; Own = false; }
    public string State { get => _state; set => Set(ref _state, value); }
    public double Fraction { get => _fraction; set => Set(ref _fraction, value); }
    public bool Done { get; set; }
}

public sealed partial class MainModel
{
    public ObservableCollection<VideoRow> Videos { get; } = [];
    public bool HasVideos => Videos.Count > 0;
    private Task _videoTask = Task.CompletedTask;
    /// <summary>Die cd-info.json dieser CD, falls sie schon gespeichert ist.</summary>
    private string? _owned;
    /// <summary>Nachträglich geht es nur, solange die CD liegt und die Musik schon gespeichert ist.</summary>
    public bool CanSaveVideos => !Busy && _drive != null && (_recordPath ?? _owned) != null && Videos.Any(v => !v.Done);

    /// <summary>Nur CDs mit einem Datenteil können Videos enthalten. Bei allen anderen bleibt das Laufwerk in Ruhe.</summary>
    private Task<List<DiscVideo>> FindVideosAsync(IDiscDrive? drive, Toc toc) => Settings.Videos == VideoMode.Off || drive?.DataFolder is not { } folder || toc.Tracks.All(t => t.IsAudio) ? Task.FromResult<List<DiscVideo>>([]) : Task.Run(() =>
    {
        try { return DiscVideos.Find(folder); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { ErrorLog.Write(e); return []; }
    });

    private async Task ShowVideosAsync(IDiscDrive? drive, Toc toc, CancellationToken ct)
    {
        var found = await FindVideosAsync(drive, toc);
        if (ct.IsCancellationRequested || _toc != toc) return;
        foreach (var v in found)
        {
            var row = new VideoRow(v);
            row.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(VideoRow.Selected)) VideosChanged(); };
            Videos.Add(row);
        }
        NameVideos(_selected);
        VideosChanged();
    }

    private void NameVideos(AlbumInfo? album)
    {
        foreach (var (row, title) in Videos.Zip(DiscVideos.Titles([.. Videos.Select(v => v.Video)], album))) row.Suggest(title);
    }

    private void VideosChanged() { Changed(nameof(HasVideos)); Changed(nameof(CanSaveVideos)); }

    /// <summary>Holt die Videos zu einer CD, deren Musik schon gespeichert ist.</summary>
    public async Task SaveVideosAsync()
    {
        if (!CanSaveVideos || (_recordPath ?? _owned) is not { } path) return;
        Busy = true;
        _ripping = new CancellationTokenSource();
        try
        {
            var problem = await SaveVideosAsync(path, _ripping.Token);
            LastFolder = Path.GetDirectoryName(path)!;
            Changed(nameof(LastFolder));
            ShowResult(problem ? T("Fertig. ") + T("Nicht jedes Video ließ sich speichern. Der Grund steht beim Video.") : T($"Fertig. Gespeichert in {LastFolder}. {""}").TrimEnd());
            _ = UpdateCollectionAsync(path);
        }
        catch (OperationCanceledException) { Status = T("Abgebrochen. Fertige Videos bleiben erhalten."); }
        finally { Busy = false; VideosChanged(); }
    }

    /// <returns>Ob dabei etwas schiefging.</returns>
    private async Task<bool> SaveVideosAsync(string recordPath, CancellationToken ct)
    {
        var (problem, settings) = (false, Settings.Clone());
        foreach (var row in Videos.Where(v => v is { Selected: true, Done: false }).ToList())
        {
            var title = row.Title.Trim();
            row.State = T("liest");
            Status = T($"Video „{title}“ wird gespeichert …");
            // Nur sichtbare Schritte melden, sonst staut sich die Oberfläche.
            var last = -1;
            var progress = new VideoProgress(p => { if ((int)(p * 100) is var percent && percent != Interlocked.Exchange(ref last, percent)) Avalonia.Threading.Dispatcher.UIThread.Post(() => row.Fraction = percent); });
            try
            {
                var saved = await Task.Run(() =>
                {
                    var record = AlbumRecord.Load(recordPath);
                    var result = DiscVideos.Save(row.Video, Path.GetDirectoryName(recordPath)!, title, record.Album, settings, settings.Videos == VideoMode.Original ? null : FindFfmpeg(), progress, ct);
                    DiscVideos.Add(recordPath, title, result.Files);
                    return result;
                }, ct);
                (row.Done, row.Fraction, row.State) = (true, 100, saved.Note == "" ? T("fertig") : saved.Note);
            }
            catch (OperationCanceledException) { (row.State, row.Fraction) = (T("abgebrochen"), 0); throw; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                problem = true;
                (row.State, row.Fraction) = (T($"Ließ sich nicht speichern: {e.Message}"), 0);
            }
        }
        return problem;
    }

    private sealed class VideoProgress(Action<double> action) : IProgress<double> { public void Report(double value) => action(value); }
}
