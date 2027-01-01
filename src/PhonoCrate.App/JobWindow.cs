using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PhonoCrate.Core;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Ein Fenster für eine längere Arbeit an Musikdateien: Angaben, Fortschritt, was nicht ging, Abbrechen.</summary>
public abstract class JobWindow : Window, IWorking
{
    public bool Working => Work != null;
    protected CancellationTokenSource? Work { get; private set; }
    protected readonly SelectableTextBlock Status = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    protected readonly Button Start = new() { Classes = { "accent" }, IsEnabled = false };
    private readonly ProgressBar _bar = new() { Maximum = 1, IsVisible = false };
    private readonly Button _cancel = new() { Content = T("Abbrechen"), IsVisible = false };
    private readonly ListBox _problems = new() { IsVisible = false, MaxHeight = 220 };

    protected void Build(string title, Control top)
    {
        Title = title;
        Width = 620;
        MinWidth = 480;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        _cancel.Click += (_, _) => { Work?.Cancel(); _cancel.IsEnabled = false; };
        // Mitten in der Arbeit hält Schließen sie erst einmal an.
        Closing += (_, e) => { if (Work == null || e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown) return; e.Cancel = true; Work.Cancel(); };
        CopyText.Enable(_problems, o => o as string ?? "");
        Zugang.Meldung(Status);
        Zugang.Benenne(_bar, T("Fortschritt"));
        Zugang.Benenne(_problems, T("Was nicht ging"));
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { _cancel, Start } };
        Content = new StackPanel { Margin = new Thickness(16), Spacing = 12, Children = { top, Status, _bar, _problems, buttons } };
    }

    /// <summary>Hier sperrt das Fenster, was sich während der Arbeit nicht ändern darf.</summary>
    protected abstract void Lock(bool busy);

    protected void ShowProblems(IEnumerable<string> problems)
    {
        var all = problems.ToList();
        _problems.ItemsSource = all;
        _problems.IsVisible = all.Count > 0;
    }

    protected async Task RunAsync(string text, string cancelled, Func<IProgress<(string Text, double Fraction)>, CancellationToken, Task> action)
    {
        if (Work != null) return;
        using var work = Work = new CancellationTokenSource();
        ShowProblems([]);
        (Status.Text, _bar.Value, _bar.IsVisible, _cancel.IsVisible, _cancel.IsEnabled, Start.IsEnabled) = (text, 0, true, true, true, false);
        Lock(true);
        try
        {
            // Viele kurze Meldungen hintereinander würden die Sprachausgabe überfordern und das Fenster aufhalten.
            var shown = 0L;
            await action(new Progress<(string Text, double Fraction)>(p =>
            {
                if (Work != work || work.IsCancellationRequested) return;
                _bar.Value = p.Fraction;
                if (Environment.TickCount64 - shown < 1000) return;
                (shown, Status.Text) = (Environment.TickCount64, $"{p.Fraction * 100:0} %: {p.Text}");
            }), work.Token);
        }
        catch (OperationCanceledException) { Status.Text = cancelled; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { Status.Text = e.Message; }
        finally
        {
            Work = null;
            _bar.IsVisible = _cancel.IsVisible = false;
            Lock(false);
        }
    }

    protected static string Size(long bytes) => bytes < 1e9 ? T($"{bytes / 1e6:0} MB") : T($"{bytes / 1e9:0.0} GB");
    protected static string Songs(int n) => n == 1 ? T("1 Titel") : T($"{n} Titel");
}
