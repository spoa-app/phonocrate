using System.Text.RegularExpressions;
using PhonoCrate.Core;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace PhonoCrate.Tests;

/// <summary>Achtet darauf, dass jede Sprache alle Texte des Programms enthält. Fehlt einer, nennt der Test ihn.</summary>
public partial class TextsTests
{
    public static TheoryData<string> Codes => new(Texts.Languages.Select(l => l.Code).Where(c => c != "de"));

    [GeneratedRegex(@"\{\w:T '((?:\\.|[^'\\])*)'\}")] private static partial Regex Markup();
    [GeneratedRegex(@"\{(\d+|[a-z]+)")] private static partial Regex Slot();

    private static string Root
    {
        get
        {
            var root = AppContext.BaseDirectory;
            while (!Directory.Exists(Path.Combine(root, "src"))) root = Path.GetDirectoryName(root)!;
            return root;
        }
    }

    private static readonly Lazy<HashSet<string>> Used = new(() =>
    {
        var found = new HashSet<string>();
        foreach (var file in Directory.GetFiles(Path.Combine(Root, "src"), "*.*", SearchOption.AllDirectories).Where(f => !f.Split('/', '\\').Any(p => p is "obj" or "bin")))
        {
            if (file.EndsWith(".axaml"))
                foreach (System.Text.RegularExpressions.Match m in Markup().Matches(File.ReadAllText(file))) found.Add(Regex.Replace(m.Groups[1].Value, @"\\(.)", "$1"));
            if (!file.EndsWith(".cs")) continue;
            foreach (var call in CSharpSyntaxTree.ParseText(File.ReadAllText(file)).GetRoot().DescendantNodes().OfType<InvocationExpressionSyntax>().Where(i => i.Expression is IdentifierNameSyntax { Identifier.Text: "T" }))
                if (call.ArgumentList.Arguments[0].Expression is LiteralExpressionSyntax text) found.Add(text.Token.ValueText);
                else if (call.ArgumentList.Arguments[0].Expression is InterpolatedStringExpressionSyntax parts) found.Add(Key(parts));
        }
        return found;
    });

    private static string Key(InterpolatedStringExpressionSyntax text)
    {
        var i = 0;
        return string.Concat(text.Contents.Select(c => c is InterpolationSyntax x
            ? $"{{{i++}{(x.FormatClause != null ? ":" + x.FormatClause.FormatStringToken.ValueText : "")}}}"
            : ((InterpolatedStringTextSyntax)c).TextToken.ValueText.Replace("{{", "{").Replace("}}", "}")));
    }

    [Theory, MemberData(nameof(Codes))]
    public void JedeSpracheIstVollständig(string code)
    {
        var texts = Texts.Of(code);
        Assert.True(Used.Value.Count > 700);
        Assert.Empty(Used.Value.Except(texts.Keys));
        Assert.Empty(texts.Keys.Except(Used.Value));
        // Platzhalter und Leerzeichen am Rand müssen erhalten bleiben, sonst fehlen Werte oder Texte kleben zusammen.
        Assert.Empty(texts.Where(t => !Slots(t.Key).SetEquals(Slots(t.Value))).Select(t => t.Value));
        Assert.Empty(texts.Where(t => t.Key.StartsWith(' ') != t.Value.StartsWith(' ') || t.Key.EndsWith(' ') != t.Value.EndsWith(' ')).Select(t => t.Value));

        static HashSet<string> Slots(string s) => Slot().Matches(s).Select(m => m.Value).ToHashSet();
    }

    /// <summary>Jede Fassung der Anleitung gehört zur aktuellen Version und hat denselben Aufbau wie die deutsche.</summary>
    [Theory, MemberData(nameof(Codes))]
    public void JedeAnleitungIstVollständig(string code)
    {
        var german = File.ReadAllLines(Path.Combine(Root, "LIESMICH.md"));
        var manual = File.ReadAllLines(Path.Combine(Root, "Anleitung", code + ".md"));
        Assert.Equal($"# PhonoCrate {OnlineData.Version}", manual[0]);
        Assert.Equal(Outline(german), Outline(manual));

        static IEnumerable<string> Outline(string[] lines) =>
            lines.Select(l => l.Split(' ')[0]).Where(s => s is "#" or "##" or "-" or "|" || s.EndsWith('.') && char.IsDigit(s[0]));
    }

    /// <summary>Mit einer Konstante wird aus dem Text ein fertiger, für den es keine Übersetzung gibt.</summary>
    [Fact]
    public void VersionUndOrdnerSindKeineKonstanten()
    {
        Assert.False(typeof(OnlineData).GetField(nameof(OnlineData.Version))!.IsLiteral);
        Assert.False(typeof(Backup).GetField(nameof(Backup.OldFolder))!.IsLiteral);
    }

    [Fact]
    public void SetztWerteEin()
    {
        // Der Test läuft auf Deutsch, deshalb bleiben Schlüssel und Text gleich.
        var name = "a{1}b";
        Assert.Equal("Titel 07: a{1}b. {titel}", T($"Titel {7:00}: {name}. {{titel}}"));
        Assert.Equal("Unbekannter Platzhalter: {x}", T($"Unbekannter Platzhalter: {{{"x"}}}"));
        Assert.Equal("", T($"{null as string}"));
    }

    [Fact]
    public void UnbekannteAlbenWerdenInJederSpracheErkannt()
    {
        foreach (var (code, _) in Texts.Languages)
        {
            string Of(string german) => Texts.Of(code).GetValueOrDefault(german, german);
            Assert.True(new AlbumInfo { Artist = Of("Unbekannter Künstler"), Title = Of("Unbekanntes Album") + " 1234" }.IsUnknown);
            Assert.True(Importer.IsLoose(Of("Einzeltitel") + " 2"));
        }
        Assert.False(new AlbumInfo { Artist = "Eid", Title = "Unbekanntes Album" }.IsUnknown);
    }

    [Theory]
    [InlineData("mt", "mt"), InlineData("xx", "en")]
    public void NimmtEnglischWennEsDieSpracheNichtGibt(string wanted, string used) => Assert.Equal(used, Texts.Find(wanted));
}
