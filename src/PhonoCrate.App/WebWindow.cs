using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;
using PhonoCrate.Core;

namespace PhonoCrate.App;

/// <summary>Schaltet die Seite zum Hören im Browser ein und verbindet Geräte über den QR-Code.</summary>
public sealed class WebWindow : Window
{
    private readonly WebHost _web;
    private readonly MainModel _model;
    private readonly CheckBox _on = new() { Content = T("Sammlung im eigenen Netz bereitstellen") };
    private readonly QrView _qr = new() { Width = 240, Height = 240, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly SelectableTextBlock _address = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly ComboBox _addresses = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly StackPanel _new = new() { Spacing = 12 };
    private readonly StackPanel _devices = new() { Spacing = 6 };
    private readonly SelectableTextBlock _state = new() { TextWrapping = TextWrapping.Wrap };
    private bool _filling;
    private static WebWindow? _open;

    public static void Open(MainModel model, Window owner)
    {
        if (_open != null) { _open.Activate(); return; }
        _open = new(model);
        _open.Closed += (_, _) => _open = null;
        _open.Show(owner);
    }

    private WebWindow(MainModel model)
    {
        (_model, _web) = (model, model.Web);
        Title = T("Im Browser hören");
        (Width, Height, MinWidth, MinHeight) = (600, 760, 420, 400);
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        static SelectableTextBlock Say(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };

        _new.Children.AddRange([Say(T("Scanne diesen QR-Code mit der Kamera-App und öffne die Seite. Jeder Code gilt für ein Gerät. Speichere die Seite danach als Lesezeichen.")), _qr, _address, _addresses]);
        var body = new StackPanel
        {
            Spacing = 14,
            Children =
            {
                Say(T("Hör deine Sammlung auf Handy, Tablet oder iPod im Browser, ohne App. Die Geräte können nur suchen und abspielen, nichts ändern.")),
                _on, _new,
                new StackPanel { Spacing = 6, Children = { new TextBlock { Text = T("Verbundene Geräte"), FontWeight = FontWeight.SemiBold }, _devices } },
                Say(T("PC und Handy müssen im selben Netz (WLAN) sein. Fragt die Windows-Firewall, erlaube private Netzwerke. PhonoCrate muss laufen. Die Übertragung ist nicht verschlüsselt, nutze sie nur in deinem eigenen Netz. Öffnet sich die Seite später nicht mehr, hat der PC meist eine neue Adresse: Scanne den Code dann neu.")),
            },
        };
        Zugang.Benenne(_qr, "QR-Code");
        Zugang.Benenne(_addresses, T("Adresse des PCs"));
        Zugang.Meldung(_state);

        var close = new Button { Content = T("Schließen"), IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        close.Click += (_, _) => Close();
        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0), Children = { _state, close } };
        DockPanel.SetDock(bottom, Dock.Bottom);
        var scroll = new ScrollViewer { Content = body };
        Content = new DockPanel { Margin = new Thickness(16), Children = { bottom, scroll } };
        Zugang.Reihenfolge(scroll, bottom);

        _on.IsChecked = model.Settings.WebPlayer;
        _on.IsCheckedChanged += async (_, _) => { _state.Text = ""; if (await _web.SwitchAsync(_on.IsChecked == true) is { Length: > 0 } problem) _state.Text = problem; };
        _addresses.SelectionChanged += async (_, _) => { if (!_filling && _addresses.SelectedItem is IPAddress a) await _web.ChooseAsync(a); };
        _web.Changed += Fill;
        _web.Joined += Welcome;
        Opened += async (_, _) => { Fill(); await _web.RefreshAsync(); };
        Closed += (_, _) =>
        {
            _web.Changed -= Fill;
            _web.Joined -= Welcome;
            _web.StopInviting();
        };
    }

    private void Welcome(WebDevice device)
    {
        _state.Text = T($"{device.Name} ist verbunden.");
        Fill();
    }

    private void Fill()
    {
        var invitation = _web.Invite();
        _new.IsVisible = invitation != null;
        (_qr.Fields, _address.Text) = invitation == null ? (null, "") : (BarcodeImage.Qr(invitation), invitation);
        _filling = true;
        _addresses.ItemsSource = _web.Addresses;
        _addresses.IsVisible = _web.Addresses.Count > 1;
        _addresses.SelectedItem = _web.Addresses.FirstOrDefault(a => invitation?.StartsWith($"http://{a}:", StringComparison.Ordinal) == true);
        _filling = false;
        var failed = T("Die Seite für das Handy lässt sich nicht öffnen. Ist der PC mit deinem Netz verbunden?");
        if (_model.Settings.WebPlayer && invitation == null && _web.Looked) _state.Text = failed;
        else if (_state.Text == failed) _state.Text = "";

        _devices.Children.Clear();
        if (_model.Settings.WebDevices.Count == 0) _devices.Children.Add(new SelectableTextBlock { Text = T("Noch kein Gerät verbunden."), TextWrapping = TextWrapping.Wrap });
        foreach (var d in _model.Settings.WebDevices)
        {
            var name = new SelectableTextBlock { Text = T($"{d.Name}, seit {d.Since:dd.MM.yyyy}"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var remove = new Button { Content = T("Entfernen") };
            Zugang.Benenne(remove, $"{T("Entfernen")}: {name.Text}");
            remove.Click += async (_, _) => { if (await _web.RemoveAsync(d) is { Length: > 0 } problem) _state.Text = problem; };
            Grid.SetColumn(remove, 1);
            _devices.Children.Add(new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8, Children = { name, remove } });
        }
    }
}
