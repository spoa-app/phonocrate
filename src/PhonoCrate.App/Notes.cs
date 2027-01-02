using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using DvdSicherung.Oberflaeche;

namespace PhonoCrate.App;

/// <summary>Zeigt Neuigkeiten aus dem Changelog lesbar an: Punkte, Fettschrift und Überschriften statt der Zeichen dafür.</summary>
public static partial class Notes
{
    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();

    /// <returns>Die Textstücke mit der Angabe, ob sie fett sind.</returns>
    public static IReadOnlyList<(string Text, bool Bold)> Read(string markdown)
    {
        var parts = new List<(string Text, bool Bold)>();
        void Add(string text, bool bold)
        {
            if (text == "") return;
            if (parts.Count > 0 && parts[^1].Bold == bold) parts[^1] = (parts[^1].Text + text, bold);
            else parts.Add((text, bold));
        }
        var lines = markdown.ReplaceLineEndings("\n").Trim().Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Replace("`", "");
            if (i > 0) Add("\n", false);
            if (line.StartsWith("## ")) { Add(line[3..].Replace("**", ""), true); continue; }
            if (line.StartsWith("- ")) line = "•  " + line[2..];
            var at = 0;
            foreach (Match m in Bold().Matches(line))
            {
                Add(line[at..m.Index], false);
                Add(m.Groups[1].Value, true);
                at = m.Index + m.Length;
            }
            Add(line[at..], false);
        }
        return parts;
    }

    public static void Show(SelectableTextBlock box, string markdown)
    {
        var parts = Read(markdown);
        box.Inlines = [.. parts.Select(p => new Run(p.Text) { FontWeight = p.Bold ? FontWeight.SemiBold : FontWeight.Normal })];
        // Bildschirmleseprogramme lesen nur den Text, nicht die einzelnen Stücke.
        Zugang.Benenne(box, string.Concat(parts.Select(p => p.Text)));
    }
}
