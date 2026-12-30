using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.VisualTree;
using PhonoCrate.Core;

namespace PhonoCrate.App.Tests;

public partial class AccessTests
{
    [Fact]
    public Task ArabischLäuftVonRechtsNachLinks() => _stage.Session.Dispatch(() =>
    {
        Texts.Use("ar");
        try
        {
            const string path = @"\\NAS\Musik";
            var text = Texts.T($"Sammlung: {path}");
            // Der Pfad steckt in einem Rahmen, sonst stünden seine Schrägstriche am falschen Ende.
            Assert.Contains($"\u2066{path}\u2069", text);
            Assert.EndsWith(": " + path, Texts.Plain(text));
            Assert.Equal(", \u2067و FLAC\u2069", Texts.Isolate(", و FLAC"));

            var (folder, title, name, number) = (new TextBox { Text = path }, new TextBox { Text = "Was nun?" }, new TextBlock { Text = "أغاني FLAC" }, new TextBox { Text = "2024" });
            var window = new Window { Content = new StackPanel { Children = { folder, title, name, number } } };
            window.Show();
            Assert.Equal(FlowDirection.RightToLeft, window.FlowDirection);
            static FlowDirection Of(TextBox box) => box.GetVisualDescendants().OfType<TextPresenter>().Single().FlowDirection;
            Assert.Equal(FlowDirection.LeftToRight, Of(folder));
            Assert.Equal(FlowDirection.LeftToRight, Of(title));
            Assert.Equal(FlowDirection.RightToLeft, name.FlowDirection);
            Assert.Equal(FlowDirection.RightToLeft, Of(number));
            title.Text = "ماذا الآن؟";
            Assert.Equal(FlowDirection.RightToLeft, Of(title));
            window.Close();
            foreach (var language in new[] { "he", "fa" })
            {
                Texts.Use(language);
                Assert.True(Texts.RightToLeft);
                Assert.Contains($"\u2066{path}\u2069", Texts.T($"Sammlung: {path}"));
            }
        }
        finally { Texts.Use("de"); }
        Assert.Equal("Sammlung: X", Texts.T($"Sammlung: {"X"}"));
        return true;
    }, CancellationToken.None);
}
