using System.Text.Json;
using System.Text.Json.Serialization;

namespace PhonoCrate.Core;

/// <summary>
/// Bereich der einen Sammlung. Suche, Sicherung und die Suche nach Doppelten gehen über alle hinweg.
/// Die Kennung steht in den Alben und bleibt, auch wenn der Bereich anders heißt.
/// </summary>
[JsonConverter(typeof(Converter))]
public sealed record Area(string Id)
{
    public static readonly Area Music = new("Music"), Classical = new("Classical"), Soundtrack = new("Soundtrack"), Audiobook = new("Audiobook"), Nature = new("Nature"), Effects = new("Effects");
    /// <summary>Mitgeliefert, neben der Musik.</summary>
    public static readonly Area[] BuiltIn = [Classical, Soundtrack, Audiobook, Nature, Effects];
    public override string ToString() => Id;

    /// <summary>Null, wenn der Text keine Kennung sein kann.</summary>
    public static Area? Parse(string? text) => text?.Trim() is { Length: > 0 and <= 80 } id && !id.Any(char.IsControl) ? new(id) : null;

    private sealed class Converter : JsonConverter<Area>
    {
        public override Area? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String) return Parse(reader.GetString());
            reader.Skip();
            return null;
        }
        public override void Write(Utf8JsonWriter writer, Area value, JsonSerializerOptions options) => writer.WriteStringValue(value.Id);
    }
}

/// <summary>Was in den Einstellungen zu einem Bereich steht.</summary>
public sealed record AreaSettings
{
    public string Id { get; set; } = "";
    /// <summary>Leer bei mitgelieferten Bereichen: der Name in der eingestellten Sprache.</summary>
    public string Name { get; set; } = "";
    /// <summary>Abgeschaltet: wird weder erkannt noch angeboten.</summary>
    public bool Hidden { get; set; }
    /// <summary>Wer den Bereich auswählt, bekommt dessen Genre eingetragen.</summary>
    public bool FillGenre { get; set; } = true;
    /// <summary>Leer: die Vorgabe in der eingestellten Sprache.</summary>
    public string Genre { get; set; } = "";
    /// <summary>Durch Komma getrennt.</summary>
    public string Keywords { get; set; } = "";
    public bool Separate { get; set; }
    /// <summary>Leer: die Vorgabe in der eingestellten Sprache.</summary>
    public string FolderPattern { get; set; } = "";
    public string FilePattern { get; set; } = "";

    [JsonIgnore] public Area Area => new(Id);
    [JsonIgnore] public bool IsBuiltIn => Area.BuiltIn.Contains(Area);
    [JsonIgnore] public string DisplayName => Name.Trim() is { Length: > 0 } own ? own : IsBuiltIn ? Areas.BuiltInName(Area) : Id;
    [JsonIgnore] public string DefaultGenre => Id == Area.Audiobook.Id ? T("Hörbuch") : IsBuiltIn ? Areas.BuiltInName(Area) : DisplayName;
    [JsonIgnore] public string DefaultFolder => $"{NameTemplate.Clean(DisplayName.Replace('{', '(').Replace('}', ')'), new Settings())}/"
        + (Id == Area.Classical.Id ? "{komponist}/{album}" : Id == Area.Soundtrack.Id ? "{album} ({jahr})" : "{albumkuenstler}/{album}");
}

/// <summary>Die Bereiche einer Einstellung und wie Alben hineinfinden. Unveränderlich, darf also in jedem Faden benutzt werden.</summary>
public sealed class AreaSet
{
    private readonly AreaSettings[] _all;
    private readonly (Area Area, string[] Words)[] _own;

    /// <summary>Die Musik nimmt alles auf, was nirgends hingehört, und steht immer vorn.</summary>
    public Area[] All { get; }

    private readonly IReadOnlyDictionary<string, string> _moved;

    /// <param name="moved">Entfernte Bereiche und wohin ihre Alben seither gehören.</param>
    public AreaSet(IEnumerable<AreaSettings> settings, IReadOnlyDictionary<string, string>? moved = null)
    {
        _moved = moved == null ? new Dictionary<string, string>() : new Dictionary<string, string>(moved);
        _all = [.. Complete(settings)];
        All = [Area.Music, .. _all.Where(a => !a.Hidden).Select(a => a.Area)];
        _own = [.. _all.Where(a => !a.Hidden && !string.IsNullOrWhiteSpace(a.Keywords)).Select(a => (a.Area, a.Keywords.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)))];
    }

    /// <summary>Ergänzt mitgelieferte Bereiche, die in älteren Einstellungen fehlen, und lässt Unbrauchbares weg.</summary>
    public static List<AreaSettings> Complete(IEnumerable<AreaSettings> settings)
    {
        var list = settings.Where(a => Area.Parse(a?.Id) is { } id && id != Area.Music).DistinctBy(a => a.Id).ToList();
        list.AddRange(Area.BuiltIn.Where(b => list.All(a => a.Id != b.Id)).Select(b => new AreaSettings { Id = b.Id }));
        return list;
    }

    public AreaSettings? Find(Area area) => _all.FirstOrDefault(a => a.Id == area.Id);
    public bool Knows(Area area) => All.Contains(area);
    public string NameOf(Area area) => Find(area)?.DisplayName ?? T("Musik");

    /// <summary>Das Genre, nachdem jemand den Bereich gewechselt hat: das des neuen Bereichs vorn, das des alten entfällt.</summary>
    public string GenreFor(string genre, Area from, Area to)
    {
        if (from == to) return genre;
        var parts = Areas.Genres(genre);
        // „Audiobook“ und „Hörbuch“ meinen dasselbe, „Barock“ sagt mehr als „Klassik“ und bleibt.
        bool Names(string part, Area area) => area != Area.Music && Find(area) is { } s
            && (Areas.Key(part) == Areas.Key(s.Genre) || Areas.Key(part) == Areas.Key(s.DefaultGenre) || Areas.IsNameOf(part, area));
        parts.RemoveAll(p => Names(p, from));
        if (Find(to) is { FillGenre: true } settings)
        {
            parts.RemoveAll(p => Names(p, to) || Areas.SaysNothing(p));
            parts.InsertRange(0, Areas.Genres(settings.Genre.Trim() != "" ? settings.Genre : settings.DefaultGenre));
        }
        return string.Join("; ", parts.DistinctBy(Areas.Key));
    }

    /// <summary>Steht der Bereich durch die Quelle oder den Titel fest, kommt sein Genre nach vorn, genau wie bei einer Wahl von Hand.</summary>
    public void Agree(AlbumInfo album) => album.Genre = Agree(album.Genre, Of(album));

    /// <summary>Der Bereich kann aus der Quelle stammen und das Genre etwas anderes sagen, etwa „Classical“ bei Filmmusik. Das Genre des Bereichs kommt dann davor, das aus der Quelle bleibt.</summary>
    internal string Agree(string genre, Area area) => area != Area.Music && Find(area) is { FillGenre: true } && Recognize(genre, "") != area ? GenreFor(genre, Area.Music, area) : genre;

    /// <summary>Was von Hand oder durch die Quelle feststeht, geht vor. Gibt es diesen Bereich nicht mehr, wird das Album neu eingeordnet.</summary>
    public Area Of(AlbumInfo album)
    {
        var own = album.OwnArea;
        // Auch das Ziel kann später entfernt worden sein. Im Kreis geht es nur in von Hand geänderten Einstellungen.
        for (var n = 0; own != null && n < 20; n++)
        {
            if (Knows(own)) return own;
            own = Area.Parse(_moved.GetValueOrDefault(own.Id));
        }
        return Recognize(album.Genre, album.Title);
    }

    /// <summary>Zuerst zählen eigene Stichwörter im Genre, dann bekannte Genres. Der Albumtitel entscheidet nur, wenn das Genre nichts hergibt: Ein Soundtrack zu „Star Trek“ bleibt Filmmusik.</summary>
    public Area Recognize(string genre, string title)
    {
        var words = Areas.Words(genre);
        if (words != "" && _own.FirstOrDefault(a => a.Words.Any(w => Has(words, w))).Area is { } byGenre) return byGenre;
        if (Areas.OfGenre(genre) is var known && known != Area.Music && Knows(known)) return known;
        words = Areas.Words(title);
        if (words == "") return Area.Music;
        return _own.FirstOrDefault(a => a.Words.Any(w => Has(words, w))).Area ?? (Areas.OfTitle(title) is { } clear && Knows(clear) ? clear : Area.Music);
        static bool Has(string words, string word) => Areas.Words(word) is { Length: > 0 } w && words.Contains(w.Any(c => c >= 0x2E80) ? w.Trim() : w);
    }
}

public static class Areas
{
    /// <summary>Die Bereiche der laufenden Einstellungen.</summary>
    public static AreaSet Current { get; private set; } = new([]);
    public static void Use(Settings settings) => Current = settings.Areas();

    public static Area[] All => Current.All;
    public static string NameOf(Area a) => Current.NameOf(a);
    public static string BuiltInName(Area a) => a.Id switch { "Classical" => T("Klassik"), "Soundtrack" => T("Filmmusik"), "Audiobook" => T("Hörbücher"), "Nature" => T("Naturgeräusche"), "Effects" => T("Geräusche & Effekte"), _ => T("Musik") };
    public const string DefaultFile = "{cdnr} - {titel}";

    // Verglichen wird ohne Leerzeichen, Zeichen und Akzente.
    private static readonly string[] Books = Keys("audiobook", "hörbuch", "hörbücher", "hoerbuch", "hörspiel", "hoerspiel", "audio drama", "audio play", "books spoken", "books and spoken", "bücher gesprochenes", "livre audio", "livres audio", "audiolibro", "audiolivro",
        "luisterboek", "lydbog", "lydbok", "ljudbok", "äänikirja", "audiokniha", "zvočna knjiga", "zvučna knjiga", "hangoskönyv", "audioboek", "аудиокнига", "аудіокнига", "ηχητικό βιβλίο", "オーディオブック", "sesli kitap");
    private static readonly string[] Films = Keys("soundtrack", "filmmusik", "film score", "movie score", "original score", "bande originale", "musique de film", "colonna sonora", "colonne sonore", "banda sonora", "bandas sonoras", "trilha sonora", "filmmuziek", "filmzene",
        "muzyka filmowa", "filmová hudba", "filmska glazba", "filmska glasba", "elokuvamusiikki", "филмова музика", "саундтрек", "サウンドトラック", "film müziği");
    private static readonly string[] Classics = Keys("classical", "klassik", "klassische musik", "classique", "música clásica", "música clássica", "musica classica", "klassiek", "klassisk", "klassinen", "klasszikus", "muzyka klasyczna", "klasyka", "klasická hudba", "klasična glazba", "klasična glasba",
        "muzică clasică", "класическа музика", "класична музика", "κλασική μουσική", "クラシック", "klasik müzik", "symphony", "symphonie", "sinfonie", "chamber music", "kammermusik", "baroque", "barock", "opera", "operette", "oratorio", "concerto");
    /// <summary>„Rock Opera“, „Baroque Pop“ und „Neoclassical Metal“ sind keine Klassik.</summary>
    private static readonly string[] NotClassic = ["rock", "pop", "metal", "jazz", "soul", "wave"];
    private static readonly string[] NatureSounds = Keys("naturgeräusch", "naturklänge", "vogelstimmen", "vogelgesang", "nature sound", "sounds of nature", "natural sounds", "bird song", "birdsong", "bruits de la nature", "sons de la nature", "chants d'oiseaux", "sonidos de la naturaleza", "suoni della natura", "sons da natureza",
        "natuurgeluid", "naturljud", "naturlyd", "luonnon ään", "odgłosy natury", "zvuky přírody", "zvuky prírody", "zvuci prirode", "természet hangjai", "sunetele naturii", "звуки природы", "звуки природи", "звуци от природата", "ήχοι της φύσης", "自然音", "doğa sesleri");
    private static readonly string[] SoundEffects = Keys("soundeffekt", "toneffekt", "klangeffekt", "sound effect", "sound fx", "effets sonores", "bruitages", "efectos de sonido", "efectos sonoros", "effetti sonori", "efeitos sonoros", "geluidseffect", "ljudeffekt", "lydeffekt", "äänitehost", "efekty dźwiękowe",
        "zvukové efekty", "zvučni efekti", "hangeffekt", "efecte sonore", "звуковые эффекты", "звукові ефекти", "звукови ефекти", "ηχητικά εφέ", "効果音", "ses efekt");
    private static string[] Keys(params string[] words) => [.. words.Select(Key)];
    internal static string Key(string text) => ImportAlbum.Key(CollectionDatabase.Fold(text));
    /// <summary>Die Wörter ohne Akzente und Satzzeichen, jedes von Leerzeichen umgeben. So steckt „Meer“ nicht in „Meerschaum“.</summary>
    internal static string Words(string text) => new string([.. CollectionDatabase.Fold(text ?? "").Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries) is { Length: > 0 } w ? $" {string.Join(' ', w)} " : "";

    /// <summary>Mehrere Genres stehen mit Strichpunkt hintereinander. Ein Komma gehört dagegen oft zum Namen: „Folk, World, & Country“.</summary>
    public static List<string> Genres(string genre) => [.. genre.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];

    private static readonly string[] Nothing = Keys("misc", "miscellaneous", "other", "others", "unknown", "undefined", "none", "data", "genre", "various", "unbekannt", "sonstige", "sonstiges", "andere", "anderes", "verschiedenes", "diverses", "keine", "autre", "autres", "inconnu", "otros", "desconocido", "altro", "sconosciuto", "outros", "overig", "onbekend");
    /// <summary>„misc“ oder „Other“ steht bei vielen CDs nur da, weil das Feld nicht leer bleiben durfte.</summary>
    internal static bool SaysNothing(string genre) => Nothing.Contains(Key(genre));

    /// <summary>Nennt dieses Genre nur den Bereich selbst, egal in welcher Sprache?</summary>
    internal static bool IsNameOf(string genre, Area area) => area.Id switch
    {
        "Audiobook" => Key(genre) is "audiobook" or "audiobooks" || Texts.Is(genre, "Hörbuch") || Texts.Is(genre, "Hörbücher"),
        "Classical" => Key(genre) is "classical" or "classicalmusic" || Texts.Is(genre, "Klassik"),
        "Soundtrack" => Key(genre) is "soundtrack" or "soundtracks" or "ost" || Texts.Is(genre, "Filmmusik"),
        "Nature" => Key(genre) is "nature" or "naturesounds" || Texts.Is(genre, "Naturgeräusche"),
        "Effects" => Key(genre) is "soundeffects" or "effects" || Texts.Is(genre, "Geräusche & Effekte"),
        _ => false,
    };

    public static Area OfGenre(string genre)
    {
        if (string.IsNullOrWhiteSpace(genre)) return Area.Music;
        if (Genres(genre) is { Count: > 1 } several) return several.Select(OfGenre).FirstOrDefault(a => a != Area.Music) ?? Area.Music;
        var key = Key(genre);
        if (Books.Any(key.Contains)) return Area.Audiobook;
        if (OfTitle(genre) is { } sounds) return sounds;
        if (key is "nature") return Area.Nature;
        if (key is "geräusche" or "gerausche" or "effekte" or "effects" or "sfx") return Area.Effects;
        if (key is "ost" or "score" or "scores" || Films.Any(key.Contains)) return Area.Soundtrack;
        return key is "oper" or "klasik" || Classics.Any(key.Contains) && !NotClassic.Any(key.Replace("barock", "").Contains) ? Area.Classical : Area.Music;
    }

    /// <summary>Geräusche heißen meist schon im Titel so, ein Genre haben sie selten.</summary>
    internal static Area? OfTitle(string title) => Key(title) is not { Length: > 0 } key ? null : NatureSounds.Any(key.Contains) ? Area.Nature : SoundEffects.Any(key.Contains) ? Area.Effects : null;

    /// <summary>Unter diesem Namen steht ein festgelegter Bereich auch in den Musikdateien. Das Genre bleibt davon unberührt.</summary>
    public const string TagName = "PHONOCRATE_AREA";
}

/// <summary>Merkt sich beim Hin- und Herschalten zwischen Bereichen, was vorher im Genre stand. So geht durch Ausprobieren nichts verloren.</summary>
public sealed class AreaGenre
{
    private (string Genre, Area Area, string Filled)? _before;

    /// <param name="genre">Was gerade im Feld steht.</param>
    public string Choose(string genre, Area from, Area to)
    {
        // Seit dem letzten Wechsel von Hand geändert: Dann gilt das als neuer Ausgangspunkt.
        if (_before is not { } b || b.Filled != genre) b = (genre, from, "");
        var filled = b.Area == to ? Areas.Current.Agree(b.Genre, to) : Areas.Current.GenreFor(b.Genre, b.Area, to);
        _before = (b.Genre, b.Area, filled);
        return filled;
    }
}
