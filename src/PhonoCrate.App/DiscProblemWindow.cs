using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Sagt gut sichtbar, warum sich die eingelegte Disc nicht lesen lässt. Hält nichts an: Alles andere bleibt bedienbar.</summary>
public sealed class DiscProblemWindow : Window
{
    private readonly SelectableTextBlock _message = new() { TextWrapping = TextWrapping.Wrap };
    public string Text { get => _message.Text ?? ""; set => _message.Text = value; }

    public DiscProblemWindow(string drive, string text, Func<Task> eject)
    {
        Title = T("Disc nicht lesbar");
        (Width, CanResize, CanMinimize) = (520, false, false);
        SizeToContent = SizeToContent.Height;
        var open = new Button { Content = T("Auswerfen") };
        var close = new Button { Content = T("Schließen"), IsDefault = true, IsCancel = true };
        open.Click += async (_, _) => { Close(); await eject(); };
        close.Click += (_, _) => Close();
        Text = T($"Laufwerk {drive}: {text}");
        Zugang.Meldung(_message);
        Content = new StackPanel
        {
            Margin = new Thickness(16), Spacing = 16,
            Children =
            {
                new TextBlock { Text = T("Disc nicht lesbar"), FontSize = 20, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }, _message,
                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { open, close } },
            },
        };
        Opened += (_, _) => { if (ShowActivated) close.Focus(); };
    }
}

/// <summary>Je eingelegter Disc gibt es höchstens einen Hinweis, auch wenn CD- und DVD-Teil beide scheitern.</summary>
/// <param name="show">Zeigt das fertige Fenster.</param>
public sealed class DiscProblems(Func<bool> wanted, Func<string, Task> eject, Action<Window> show)
{
    /// <summary>So lange hat der DVD-Teil Zeit, eine Disc zu erkennen, mit der der CD-Teil nichts anfangen kann.</summary>
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(10);
    private readonly Dictionary<string, (CancellationTokenSource Gone, DiscProblemWindow? Window)> _told = [];

    private static string Key(string drive) => drive.TrimEnd(':', '\\');

    /// <param name="sure">Kein anderer Teil des Programms kann mit der Disc noch etwas anfangen.</param>
    public async Task TellAsync(string drive, string text, bool sure)
    {
        drive = Key(drive);
        if (!wanted()) return;
        if (_told.TryGetValue(drive, out var known) && (known.Window != null || !sure)) return;
        if (!sure)
        {
            var gone = new CancellationTokenSource();
            _told[drive] = (gone, null);
            try { await Task.Delay(Patience, gone.Token); } catch (OperationCanceledException) { return; }
        }
        else known.Gone?.Cancel();
        var window = new DiscProblemWindow(drive, text, () => eject(drive));
        // Der Eintrag bleibt auch nach dem Schließen, damit dieselbe Disc sich nicht noch einmal meldet.
        _told[drive] = (new(), window);
        show(window);
    }

    /// <summary>Der DVD-Teil kennt die Disc. Scheitert der CD-Teil erst danach, ist das kein Problem.</summary>
    public void Recognized(string drive)
    {
        Forget(drive);
        _told[Key(drive)] = (new(), null);
    }

    /// <summary>Die Disc ist heraus.</summary>
    public void Forget(string drive)
    {
        if (!_told.Remove(Key(drive), out var known)) return;
        known.Gone.Cancel();
        known.Window?.Close();
    }
}
