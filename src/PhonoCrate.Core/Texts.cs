using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PhonoCrate.Core;

/// <summary>
/// Übersetzt die Texte des Programms. Schlüssel ist immer der deutsche Text, die Übersetzungen stehen in Sprachen/*.json.
/// Neben dem Programm liegen dieselben Dateien noch einmal zum Ändern. Eingebaut sind sie trotzdem, damit nichts fehlt, wenn dort etwas nicht passt.
/// Eigene Dateien im Einstellungsordner haben Vorrang, dürfen unvollständig sein und können Sprachen ergänzen.
/// </summary>
public static partial class Texts
{
    /// <summary>In einer eigenen Datei der Name einer neuen Sprache, in der neben dem Programm die Version, zu der sie gehört.</summary>
    public const string NameKey = "@Name", VersionKey = "@Version";

    /// <summary>Die Amtssprachen der EU in der dort üblichen Reihenfolge, danach weitere.</summary>
    private static readonly (string Code, string Name)[] BuiltIn =
    [
        ("bg", "Български"), ("es", "Español"), ("cs", "Čeština"), ("da", "Dansk"), ("de", "Deutsch"), ("et", "Eesti"), ("el", "Ελληνικά"), ("en", "English"),
        ("fr", "Français"), ("ga", "Gaeilge"), ("hr", "Hrvatski"), ("it", "Italiano"), ("lv", "Latviešu"), ("lt", "Lietuvių"), ("hu", "Magyar"), ("mt", "Malti"),
        ("nl", "Nederlands"), ("pl", "Polski"), ("pt", "Português"), ("ro", "Română"), ("sk", "Slovenčina"), ("sl", "Slovenščina"), ("fi", "Suomi"), ("sv", "Svenska"),
        ("af", "Afrikaans"), ("nb", "Norsk bokmål"), ("tr", "Türkçe"), ("uk", "Українська"), ("ja", "日本語"), ("ar", "العربية"), ("he", "עברית"),
        ("rm", "Rumantsch"), ("gsw", "Schwiizerdütsch"),
        ("is", "Íslenska"), ("lb", "Lëtzebuergesch"), ("ca", "Català"), ("cy", "Cymraeg"), ("sq", "Shqip"), ("sr", "Српски"), ("mk", "Македонски"),
        ("zh", "简体中文"), ("ko", "한국어"), ("hi", "हिन्दी"),
        ("ru", "Русский"), ("fa", "فارسی"), ("vi", "Tiếng Việt"), ("id", "Bahasa Indonesia"), ("fil", "Filipino"),
    ];

    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();
    private static Dictionary<string, Lazy<IReadOnlyDictionary<string, string>>> _all = [];
    private static ConcurrentDictionary<string, string[]> _everywhere = [];

    static Texts() => Load(null, null);

    /// <summary>Kürzel und Name in der eigenen Sprache.</summary>
    public static IReadOnlyList<(string Code, string Name)> Languages { get; private set; } = BuiltIn;

    public static string Language { get; private set; } = "de";

    /// <summary>Ob die laufende Sprache von rechts nach links geschrieben wird. Das gilt auch für eine selbst ergänzte wie Urdu.</summary>
    public static bool RightToLeft { get; private set; }

    private static bool IsRightToLeft(string language)
    {
        try { return CultureInfo.GetCultureInfo(language).TextInfo.IsRightToLeft; }
        catch (CultureNotFoundException) { return false; }
    }

    [GeneratedRegex(@"[\u0590-\u08FF\uFB1D-\uFDFF\uFE70-\uFEFC]")] private static partial Regex RightLetters();
    [GeneratedRegex(@"^([A-Za-z]:|\\\\|/|https?:)")] private static partial Regex PathStart();

    /// <summary>Ob ein Text auch in einer Sprache von rechts nach links von links nach rechts läuft: Pfade, Adressen, Namensmuster und alles in lateinischer Schrift.</summary>
    public static bool RunsLeftToRight(string text) => PathStart().IsMatch(text) || text.Any(char.IsLetter) && !RightLetters().IsMatch(text);

    /// <summary>
    /// Rahmen aus zwei unsichtbaren Zeichen: Was darin steht, etwa ein Pfad, wird für sich angeordnet und bringt den Satz darum nicht durcheinander.
    /// Ein Komma am Anfang gehört noch zum Satz.
    /// </summary>
    public static string Isolate(string value)
    {
        if (!RightToLeft || !value.Any(char.IsLetterOrDigit)) return value;
        var start = value.Length - value.TrimStart(' ', ',', '،', '.').Length;
        return $"{value[..start]}{(RunsLeftToRight(value[start..]) ? '\u2066' : '\u2067')}{value[start..]}\u2069";
    }

    /// <summary>Für die Zwischenablage: ohne die unsichtbaren Zeichen, denn mit ihnen wäre ein kopierter Pfad falsch.</summary>
    public static string Plain(string text) => Isolates().Replace(text, "");
    [GeneratedRegex(@"[\u2066-\u2069]")] private static partial Regex Isolates();

    /// <summary>Legt fest, wo außer im Programm selbst noch Sprachdateien liegen.</summary>
    /// <param name="supplied">Die mitgelieferten neben dem Programm. Sie gelten nur, wenn sie zu dieser Version gehören.</param>
    /// <param name="own">Die eigenen. Sie gelten immer.</param>
    public static void Load(string? supplied, string? own)
    {
        var mine = Files(own);
        Languages = [.. BuiltIn, .. mine.Where(f => BuiltIn.All(b => b.Code != f.Key))
            .Select(f => (f.Key, Name: ReadFile(f.Value).GetValueOrDefault(NameKey, "").Trim())).Where(l => l.Name != "").OrderBy(l => l.Name, StringComparer.CurrentCulture)];
        _all = Languages.ToDictionary(l => l.Code, l => new Lazy<IReadOnlyDictionary<string, string>>(() => Read(l.Code, supplied, mine.GetValueOrDefault(l.Code))));
        _everywhere = [];
    }

    /// <summary>Sprachdateien heißen nach dem Kürzel der Sprache, zum Beispiel „mt.json“. Andere Dateien im Ordner stören nicht.</summary>
    private static Dictionary<string, string> Files(string? folder)
    {
        try
        {
            if (folder == null || !Directory.Exists(folder)) return [];
            return Directory.GetFiles(folder, "*.json").Where(f => Code().IsMatch(Path.GetFileNameWithoutExtension(f)))
                .GroupBy(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
    }

    [GeneratedRegex("^[A-Za-z]{2,3}$")] private static partial Regex Code();

    private static Dictionary<string, string> Read(string language, string? supplied, string? own)
    {
        var texts = new Dictionary<string, string>();
        if (typeof(Texts).Assembly.GetManifestResourceStream($"Sprachen.{language}.json") is { } stream)
            using (stream) texts = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        if (supplied != null && ReadFile(Path.Combine(supplied, language + ".json")) is var file && file.GetValueOrDefault(VersionKey) == OnlineData.Version) Add(file);
        if (own != null) Add(ReadFile(own));
        return texts;

        void Add(Dictionary<string, string> more)
        {
            foreach (var (german, text) in more) if (!string.IsNullOrWhiteSpace(text) && !german.StartsWith('@')) texts[german] = text;
        }
    }

    /// <summary>Liest eine Datei von außen. Eine kaputte gilt als leer, damit das Programm trotzdem startet.</summary>
    private static Dictionary<string, string> ReadFile(string path)
    {
        try { return File.Exists(path) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllBytes(path), Lenient) ?? [] : []; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { Problems.Add($"{path}: {e.Message}"); return []; }
    }

    private static readonly JsonSerializerOptions Lenient = new() { AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip };

    /// <summary>Sprachdateien, die sich nicht lesen ließen, für das Fehlerprotokoll.</summary>
    public static ConcurrentBag<string> Problems { get; } = [];

    /// <summary>Alle Texte in der laufenden Sprache als Vorlage für eigene Dateien.</summary>
    public static void WriteTemplate(string path)
    {
        var texts = new Dictionary<string, string> { [NameKey] = Languages.First(l => l.Code == Language).Name };
        foreach (var german in Of("en").Keys) texts[german] = T(german);
        File.WriteAllText(path, JsonSerializer.Serialize(texts, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
    }

    /// <summary>Stellt die Sprache ein. Ohne Angabe gilt die von Windows, und Englisch, falls es die hier nicht gibt.</summary>
    public static void Use(string language) => RightToLeft = IsRightToLeft(Language = Find(language));

    /// <summary>Welche Sprache bei dieser Einstellung gilt.</summary>
    public static string Find(string language)
    {
        if (language == "") language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        // Norwegisch gibt es hier nur als Bokmål.
        if (language is "nn" or "no") language = "nb";
        return _all.ContainsKey(language) ? language : "en";
    }

    /// <summary>Alle Übersetzungen einer Sprache, für Deutsch leer.</summary>
    public static IReadOnlyDictionary<string, string> Of(string language) => _all.TryGetValue(language, out var texts) ? texts.Value : None;

    /// <summary>Fehlt in einer eigenen Sprache etwas, steht es dort auf Englisch.</summary>
    public static string T(string german) => In(Language, german);

    private static string In(string language, string german) =>
        Of(language).TryGetValue(german, out var text) || language != "de" && Of("en").TryGetValue(german, out text) ? text : german;

    /// <summary>Für Texte mit eingesetzten Werten: T($"{n} Titel") sucht die Übersetzung von „{0} Titel“.</summary>
    public static string T(TextHandler text) => Fill(T(text.Key), text.Values);

    /// <summary>Ob ein gespeicherter Text dieser hier ist, egal in welcher Sprache er gespeichert wurde.</summary>
    public static bool Is(string stored, string german) => InAllLanguages(german).Contains(stored);
    public static bool StartsWith(string stored, string german) => InAllLanguages(german).Any(stored.StartsWith);

    private static string[] InAllLanguages(string german) => _everywhere.GetOrAdd(german, g => [.. Languages.Select(l => In(l.Code, g)).Distinct()]);

    private static string Fill(string text, List<object?> values) => Slot().Replace(text, m =>
        int.Parse(m.Groups[1].Value) is var i && i >= values.Count ? m.Value
        : values[i] is IFormattable f ? Format(f, m.Groups[2].Success ? m.Groups[2].Value : null)
        : Isolate(values[i]?.ToString() ?? ""));

    [GeneratedRegex(@"\{(\d+)(?::([^{}]*))?\}")] private static partial Regex Slot();

    private static string Format(IFormattable value, string? format)
    {
        try { return value.ToString(format, CultureInfo.CurrentCulture); }
        // In einer eigenen Sprachdatei kann das Format falsch sein.
        catch (FormatException) { return value.ToString(null, CultureInfo.CurrentCulture); }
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
