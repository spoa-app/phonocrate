using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>„Meintest du …?“ unter dem Feld für den Künstler. Geändert wird nur auf Klick.</summary>
public sealed class ArtistHint : WrapPanel
{
    private readonly SelectableTextBlock _text = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _take = new() { Content = T("Übernehmen") };
    private CancellationTokenSource _asking = new();
    private string _asked = "", _name = "";

    public Action<string>? Take { get; set; }
    /// <summary>So lange nach dem letzten Tastendruck wird gefragt.</summary>
    public static TimeSpan Delay { get; set; } = TimeSpan.FromSeconds(1);

    public ArtistHint()
    {
        (ItemSpacing, LineSpacing, IsVisible, Margin) = (8, 4, false, new Thickness(0, 4, 0, 0));
        Children.AddRange([_text, _take]);
        Zugang.Meldung(_text);
        _take.Click += (_, _) => { IsVisible = false; Take?.Invoke(_name); };
        DetachedFromVisualTree += (_, _) => _asking.Cancel();
    }

    /// <param name="artist">Leer, wenn es gerade nichts zu prüfen gibt.</param>
    /// <param name="sure">Der Name stammt aus einer sicheren Quelle.</param>
    public async void Ask(MainModel model, string artist, bool sure)
    {
        artist = artist.Trim();
        if (artist == _asked && !_asking.IsCancellationRequested) return;
        _asking.Cancel();
        var mine = _asking = new CancellationTokenSource();
        (_asked, IsVisible) = (artist, false);
        if (artist == "") return;
        try
        {
            await Task.Delay(Delay, mine.Token);
            if (await model.SuggestArtistAsync(artist, sure, mine.Token) is not { } name || mine.IsCancellationRequested) return;
            (_name, _text.Text, IsVisible) = (name, T($"Meintest du „{name}“?"), true);
            Zugang.Benenne(_take, $"{T("Übernehmen")}: {name}");
        }
        catch (OperationCanceledException) { }
    }
}
