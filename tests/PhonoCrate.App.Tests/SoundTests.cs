using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    /// <summary>Anzeige und Equalizer über der Abspielleiste, mit laufender Musik.</summary>
    [Fact]
    public Task AnzeigeUndEqualizer() => _stage.Session.Dispatch(async () =>
    {
        var main = await SecondAsync(new { Language = "de", TargetFolder = Path.Combine(_stage.Folder, "klang"), PlaySound = false, WatchDrives = false, CompareChecksums = false, WriteMp3 = false, WriteFlac = true });
        var model = (MainModel)main.DataContext!;
        main.Show();
        model.ReadAgain();
        await Wait(() => model.Collection is { Items.Count: 1 } && !model.Busy);
        var collection = new CollectionWindow(model);
        collection.Show(main);
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(o)!;
        var panel = collection.GetVisualDescendants().OfType<SoundPanel>().Single();
        var (view, kind, on, preset) = (Field<MeterView>(panel, "_view"), Field<ComboBox>(panel, "_kind"), Field<CheckBox>(panel, "_on"), Field<ComboBox>(panel, "_preset"));
        // Ab Werk ist die Anzeige offen, der Equalizer zu und aus, der Bereich zählt nicht.
        Assert.True(view.IsEffectivelyVisible);
        Assert.False(on.IsEffectivelyVisible);
        Assert.Equal((false, false, true), (model.Player.Tone.On, model.Player.Tone.ByArea, model.Player.SameLoudness));

        model.Player.Play(model.PlayItems(model.Collection!.Items[0]));
        await Wait(() => model.Player.Meter.Read(MeterKind.Needles) is { Left: > -40 });
        await Task.Delay(600);
        foreach (var (index, name) in new[] { (0, "zeiger"), (1, "balken"), (2, "schwingung") })
        {
            kind.SelectedIndex = index;
            await Task.Delay(300);
            Shoot(collection, "klang-" + name);
        }
        Assert.Equal(MeterKind.Wave, model.Player.MeterKind);

        var folds = panel.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("fold")).ToList();
        folds[1].RaiseEvent(new(Button.ClickEvent));
        kind.SelectedIndex = 1;
        await Task.Delay(100);
        preset.SelectedIndex = 1;
        Assert.Equal((true, "bass", 6.0), (model.Player.Tone.On, model.Player.Tone.Preset, model.Player.Tone.Bands[0]));
        var bars = Field<Grid>(panel, "_sliders").Children.OfType<Slider>().ToList();
        Assert.Equal(10, bars.Count);
        await Task.Delay(200);
        Shoot(collection, "klang-equalizer");
        // Wer einen Regler verstellt, hat keine Vorlage mehr.
        bars[9].Value = -3;
        Assert.Equal(("", -3.0, -1), (model.Player.Tone.Preset, model.Player.Tone.Bands[9], preset.SelectedIndex));
        on.IsChecked = false;
        Assert.All(model.Player.Tone.Curve(null).Bands, b => Assert.Equal(0, b));
        Field<CheckBox>(panel, "_same").IsChecked = false;
        Assert.False(model.Player.SameLoudness);
        // Klein gemacht rollt der Teil, die Alben behalten ihren Platz.
        collection.Height = 480;
        await Task.Delay(200);
        Shoot(collection, "klang-niedrig");
        Assert.True(Field<ListBox>(collection, "_list").Bounds.Height > 60);
        Assert.True(Field<Grid>(collection, "_split").Bounds.Height > 40);
        folds[0].RaiseEvent(new(Button.ClickEvent));
        Assert.False(view.IsEffectivelyVisible);
        Assert.Equal((false, true), (model.Settings.Player.MeterOpen, model.Settings.Player.EqualizerOpen));
        collection.Close();
        model.ClosePlayer();
        return true;
    }, CancellationToken.None);
}
