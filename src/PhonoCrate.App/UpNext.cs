using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Kennzeichnet das laufende Stück und die nächsten drei, mit Farbe und immer auch mit Zeichen.</summary>
public static class UpNext
{
    /// <summary>Die Plätze: 0 läuft gerade, 1 bis 3 kommen als Nächstes.</summary>
    public static Dictionary<T, int> Places<T>(Player player, Func<PlayItem, T> key, IEqualityComparer<T>? same = null) where T : notnull
    {
        var places = new Dictionary<T, int>(same);
        if (player.State.Current is not { } now) return places;
        places[key(now)] = 0;
        var n = 1;
        foreach (var i in player.Upcoming(3)) places.TryAdd(key(i), n++);
        return places;
    }

    /// <summary>Das Zeichen vor dem Titel. Eine Sprachausgabe liest seinen Namen und nicht „+1“.</summary>
    public sealed class Mark : Border
    {
        private readonly TextBlock _text = new() { FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center };

        public Mark()
        {
            (Child, VerticalAlignment, IsVisible) = (_text, VerticalAlignment.Center, false);
            AutomationProperties.SetAccessibilityView(_text, AccessibilityView.Raw);
        }

        /// <param name="place">Null, wenn das Stück weder läuft noch bald kommt.</param>
        public void Show(Border box, int? place)
        {
            IsVisible = place != null;
            _text.Text = place switch { null => "", 0 => "▶", var n => $"+{n}" };
            var meaning = place switch { null => "", 0 => T("Läuft gerade"), 1 => T("Kommt als Nächstes"), var n => T($"Kommt an {n}. Stelle") };
            Zugang.Benenne(this, meaning);
            ToolTip.SetTip(this, meaning != "" ? meaning : null);
            if (place is { } p) box.Bind(BackgroundProperty, box.GetResourceObservable(p == 0 ? "RunningBrush" : $"Next{p}Brush")); else box.Background = Brushes.Transparent;
        }
    }
}
