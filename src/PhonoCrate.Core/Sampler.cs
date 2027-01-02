namespace PhonoCrate.Core;

/// <summary>Alben mit verschiedenen Künstlern heißen je nach Quelle „Various“, „VA“ oder „Diverse“. Hier bekommen sie einen gemeinsamen Namen.</summary>
public static class Sampler
{
    public const string Default = "Various Artists";

    private static readonly HashSet<string> Names =
    [
        .. new[]
        {
            "Various", "Various Artist", Default, "VA", "Verschiedene", "Verschiedene Interpreten", "Verschiedene Künstler", "Diverse", "Diverse Interpreten", "Diverse Künstler",
            "Divers", "Artistes divers", "Artistes variés", "Varios artistas", "Varios intérpretes", "Artisti vari", "AA.VV.", "VV.AA.", "Vários artistas", "Vários intérpretes",
            "Diverse artiesten", "Diverse artister", "Blandade artister", "Eri esittäjiä", "Różni wykonawcy", "Různí interpreti", "Разные исполнители",
        }.Select(ImportAlbum.Key),
    ];

    /// <summary>Steht der Name nur für „verschiedene Künstler“?</summary>
    public static bool Is(string artist) => artist.Trim() != "" && Names.Contains(ImportAlbum.Key(artist));

    /// <summary>Der Name, den solche Alben bekommen, oder null, wenn sie bleiben sollen, wie sie sind.</summary>
    public static string? NameIn(Settings s) => s.UnifyVarious ? s.VariousName.Trim() is { Length: > 0 } name ? name : Default : null;

    /// <summary>Der Künstler eines Albums, wie er gespeichert wird.</summary>
    public static string Unify(string artist, Settings s) => NameIn(s) is { } name && Is(artist) ? name : artist;

    /// <summary>Ändert nur den Künstler des Albums. Wer die einzelnen Titel spielt, bleibt.</summary>
    public static AlbumInfo Unify(AlbumInfo album, Settings s) => Unify(album.Artist, s) is var name && name == album.Artist ? album : Named(album, name);

    /// <summary>MusicBrainz kennt solche Alben nur unter einem Namen.</summary>
    public static AlbumInfo ForMusicBrainz(AlbumInfo album, Settings s) => NameIn(s) == album.Artist.Trim() && album.Artist.Trim() != Default ? Named(album, Default) : album;

    private static AlbumInfo Named(AlbumInfo album, string artist) => new TagEdit { Artist = artist }.Apply(album, new Dictionary<int, (string, string)>());
}
