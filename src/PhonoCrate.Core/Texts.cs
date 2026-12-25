using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>
/// Übersetzt die Texte des Programms. Schlüssel ist immer der deutsche Text, die Übersetzungen stehen in Sprachen/*.json.
/// Eine weitere Sprache braucht nur eine neue Datei dort und eine Zeile in <see cref="Languages"/>.
/// </summary>
public static partial class Texts
{
    /// <summary>Kürzel und Name in der eigenen Sprache.</summary>
    public static readonly IReadOnlyList<(string Code, string Name)> Languages =
        [("de", "Deutsch"), ("en", "English"), ("fr", "Français"), ("es", "Español"), ("mt", "Malti")];

    private static readonly Dictionary<string, Lazy<IReadOnlyDictionary<string, string>>> All =
        Languages.ToDictionary(l => l.Code, l => new Lazy<IReadOnlyDictionary<string, string>>(() => Read(l.Code)));

    public static string Language { get; private set; } = "de";

    /// <summary>Stellt die Sprache ein. Ohne Angabe gilt die von Windows, und Englisch, falls es die hier nicht gibt.</summary>
    public static void Use(string language) => Language = Find(language);

    /// <summary>Welche Sprache bei dieser Einstellung gilt.</summary>
    public static string Find(string language)
    {
        if (language == "") language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return All.ContainsKey(language) ? language : "en";
    }

    /// <summary>Alle Übersetzungen einer Sprache, für Deutsch leer.</summary>
    public static IReadOnlyDictionary<string, string> Of(string language) => All[language].Value;

    public static string T(string german) => Of(Language).GetValueOrDefault(german, german);

    /// <summary>Für Texte mit eingesetzten Werten: T($"{n} Titel") sucht die Übersetzung von „{0} Titel“.</summary>
    public static string T(TextHandler text) => Fill(T(text.Key), text.Values);

    /// <summary>Ob ein gespeicherter Text dieser hier ist, egal in welcher Sprache er gespeichert wurde.</summary>
    public static bool Is(string stored, string german) => InAllLanguages(german).Contains(stored);
    public static bool StartsWith(string stored, string german) => InAllLanguages(german).Any(stored.StartsWith);

    private static IEnumerable<string> InAllLanguages(string german) => Languages.Select(l => Of(l.Code).GetValueOrDefault(german, german));

    private static string Fill(string text, List<object?> values) => Slot().Replace(text, m =>
        int.Parse(m.Groups[1].Value) is var i && i >= values.Count ? m.Value
        : values[i] is IFormattable f ? f.ToString(m.Groups[2].Success ? m.Groups[2].Value : null, CultureInfo.CurrentCulture)
        : values[i]?.ToString() ?? "");

    [GeneratedRegex(@"\{(\d+)(?::([^{}]*))?\}")] private static partial Regex Slot();

    private static Dictionary<string, string> Read(string language)
    {
        if (language == "de") return [];
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream($"Sprachen.{language}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    /// <summary>Sammelt aus einem interpolierten Text den Schlüssel und die Werte.</summary>
    [InterpolatedStringHandler]
    public readonly struct TextHandler(int literalLength, int formattedCount)
    {
        private readonly StringBuilder _key = new(literalLength + formattedCount * 4);
        public List<object?> Values { get; } = new(formattedCount);
        public string Key => _key.ToString();

        public void AppendLiteral(string s) => _key.Append(s);
        public void AppendFormatted<TValue>(TValue value, string? format = null)
        {
            _key.Append('{').Append(Values.Count);
            if (format != null) _key.Append(':').Append(format);
            _key.Append('}');
            Values.Add(value);
        }
    }
}
