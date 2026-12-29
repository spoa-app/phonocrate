namespace PhonoCrate.Core;

/// <summary>Bereiche der einen Sammlung. Suche, Sicherung und die Suche nach Doppelten gehen über alle hinweg.</summary>
public enum Area { Music, Classical, Soundtrack, Audiobook }

/// <summary>Wohin die Alben eines Bereichs kommen.</summary>
public sealed class AreaPlace
{
    public bool Separate { get; set; }
    /// <summary>Leer: die Vorgabe in der eingestellten Sprache.</summary>
    public string FolderPattern { get; set; } = "";
    public string FilePattern { get; set; } = "";
}

public static class Areas
{
    public static readonly Area[] All = [Area.Music, Area.Classical, Area.Soundtrack, Area.Audiobook];
    /// <summary>Für diese Bereiche lassen sich eigene Ordner einstellen.</summary>
    public static readonly Area[] Special = [Area.Classical, Area.Soundtrack, Area.Audiobook];

    public static string NameOf(Area a) => a switch { Area.Classical => T("Klassik"), Area.Soundtrack => T("Filmmusik"), Area.Audiobook => T("Hörbücher"), _ => T("Musik") };

    public static string DefaultFolder(Area a) => $"{NameTemplate.Clean(NameOf(a), new Settings())}/" + a switch { Area.Classical => "{komponist}/{album}", Area.Soundtrack => "{album} ({jahr})", _ => "{albumkuenstler}/{album}" };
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
    private static string[] Keys(params string[] words) => [.. words.Select(Key)];
    private static string Key(string text) => ImportAlbum.Key(CollectionDatabase.Fold(text));

    public static Area OfGenre(string genre)
    {
        if (string.IsNullOrWhiteSpace(genre)) return Area.Music;
        var key = Key(genre);
        if (Books.Any(key.Contains)) return Area.Audiobook;
        if (key is "ost" or "score" or "scores" || Films.Any(key.Contains)) return Area.Soundtrack;
        return key is "oper" or "klasik" || Classics.Any(key.Contains) && !NotClassic.Any(key.Replace("barock", "").Contains) ? Area.Classical : Area.Music;
    }

    /// <summary>Unter diesem Namen steht ein festgelegter Bereich auch in den Musikdateien. Das Genre bleibt davon unberührt.</summary>
    public const string TagName = "PHONOCRATE_AREA";
}
