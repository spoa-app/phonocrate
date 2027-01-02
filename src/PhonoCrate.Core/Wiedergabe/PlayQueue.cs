namespace PhonoCrate.Core;

public enum RepeatMode { Off, All, One }

/// <summary>Ein Platz in der Warteschlange. Dasselbe Stück kann mehrfach darin stehen, deshalb zählt das Objekt und nicht der Inhalt.</summary>
public sealed class PlayItem(string path, string artist, string title, string album = "", int seconds = 0)
{
    /// <summary>Ändert sich, wenn das Programm die Datei umbenennt.</summary>
    public string Path { get; internal set; } = path;
    public string Artist => artist;
    public string Title => title;
    public string Album => album;
    public int Seconds => seconds;
    /// <summary>Null, wenn das Album nicht bekannt ist.</summary>
    public Area? Area { get; init; }
    public string Name => Artist != "" ? $"{Artist} – {Title}" : Title;
    /// <summary>Warum sich das Stück nicht abspielen ließ. Es wird dann übersprungen.</summary>
    public string Problem { get; internal set; } = "";
    /// <summary>Null, solange nicht gemessen.</summary>
    internal Loudness? Loudness { get; set; }
    /// <summary>Null, solange nicht gesucht.</summary>
    public Beat? Beat { get; internal set; }
    internal bool Unmeasurable { get; set; }
}

/// <summary>Die Reihenfolge der Stücke. Bei Zufall wird sie wirklich gemischt, damit man sieht, was kommt.</summary>
public sealed class PlayQueue(Random? random = null)
{
    private readonly Random _random = random ?? Random.Shared;
    private List<PlayItem> _items = [];
    /// <summary>Die Reihenfolge ohne Zufall.</summary>
    private List<PlayItem> _original = [];

    public IReadOnlyList<PlayItem> Items => _items;
    public PlayItem? Current { get; private set; }
    public bool Shuffle { get; private set; }
    public RepeatMode Repeat { get; set; }

    public void Replace(IEnumerable<PlayItem> items, PlayItem? start = null)
    {
        _original = [.. items];
        _items = [.. _original];
        Current = start;
        if (Shuffle) Mix();
        Current ??= _items.FirstOrDefault();
    }

    /// <param name="at">Stelle in der Liste, ohne Angabe das Ende.</param>
    public void Add(IEnumerable<PlayItem> items, int? at = null)
    {
        var fresh = items.ToList();
        _original.AddRange(fresh);
        _items.InsertRange(Math.Clamp(at ?? _items.Count, 0, _items.Count), fresh);
        if (!Shuffle) _original = [.. _items];
        Current ??= _items.FirstOrDefault();
    }

    /// <summary>Entfernt Stücke. Lief eines davon, ist danach das nächste an der Reihe.</summary>
    public void Remove(IReadOnlyCollection<PlayItem> items)
    {
        var gone = items.ToHashSet();
        if (Current is { } c && gone.Contains(c)) Current = _items.Skip(_items.IndexOf(c)).FirstOrDefault(i => !gone.Contains(i)) ?? _items.LastOrDefault(i => !gone.Contains(i));
        _items.RemoveAll(gone.Contains);
        _original.RemoveAll(gone.Contains);
    }

    /// <summary>Setzt Stücke gemeinsam vor die Stelle, an der jetzt das Stück <paramref name="before"/> steht.</summary>
    public void Move(IReadOnlyCollection<PlayItem> items, int before)
    {
        var chosen = items.ToHashSet();
        var moving = _items.Where(chosen.Contains).ToList();
        var at = _items.Take(before).Count(i => !chosen.Contains(i));
        _items.RemoveAll(chosen.Contains);
        _items.InsertRange(at, moving);
        if (!Shuffle) _original = [.. _items];
    }

    /// <summary>Was der Auto-DJ als Nächstes nehmen darf. Bei „alles wiederholen“ geht es am Ende mit dem weiter, was am längsten her ist.</summary>
    /// <param name="behind">Nur was hinter diesem Stück kommt, ohne Angabe hinter dem laufenden.</param>
    public List<PlayItem> Choices(PlayItem? behind = null)
    {
        if (Current == null) return [];
        var after = _items.Skip(_items.IndexOf(behind ?? Current) + 1).Where(i => i.Problem == "").ToList();
        return after.Count > 0 || Repeat != RepeatMode.All || behind != null ? after : [.. _items.Where(i => i != Current && i.Problem == "").Take(Math.Max(1, _items.Count / 2))];
    }

    /// <summary>Stellt ein Stück direkt hinter ein anderes.</summary>
    public void Bring(PlayItem item, PlayItem behind)
    {
        if (item == behind || !_items.Contains(behind) || !_items.Remove(item)) return;
        _items.Insert(_items.IndexOf(behind) + 1, item);
        if (!Shuffle) _original = [.. _items];
    }

    public void SetShuffle(bool on)
    {
        if (Shuffle == on) return;
        Shuffle = on;
        if (on) Mix(); else _items = [.. _original];
    }

    /// <summary>Das laufende Stück kommt nach vorn, der Rest wird gemischt.</summary>
    private void Mix()
    {
        var rest = _items.Where(i => i != Current).ToArray();
        _random.Shuffle(rest);
        _items = Current != null ? [Current, .. rest] : [.. rest];
    }

    public void Select(PlayItem item) { if (_items.Contains(item)) Current = item; }

    /// <summary>Was als Nächstes kommt, ohne Stücke, die sich nicht abspielen ließen.</summary>
    /// <param name="skip">Jemand hat „Weiter“ gedrückt. Dann wiederholt sich auch ein einzelnes Stück nicht.</param>
    public PlayItem? Next(bool skip = false)
    {
        if (Current == null) return null;
        if (Repeat == RepeatMode.One && !skip) return Current.Problem == "" ? Current : null;
        var after = _items.Skip(_items.IndexOf(Current) + 1);
        if (Repeat != RepeatMode.Off) after = after.Concat(_items);
        return after.FirstOrDefault(i => i.Problem == "");
    }

    /// <summary>Die nächsten Stücke in der Reihenfolge, in der sie kommen.</summary>
    public List<PlayItem> Upcoming(int count)
    {
        if (Current == null || Repeat == RepeatMode.One) return [];
        var at = _items.IndexOf(Current);
        return [.. _items.Skip(at + 1).Concat(Repeat == RepeatMode.All ? _items.Take(at) : []).Where(i => i.Problem == "").Take(count)];
    }

    public PlayItem? Previous()
    {
        if (Current == null) return null;
        var before = _items.Take(_items.IndexOf(Current));
        if (Repeat != RepeatMode.Off) before = _items.Concat(before);
        return before.LastOrDefault(i => i.Problem == "");
    }

    /// <summary>Stücke desselben Albums, die hier in ihrer Reihenfolge hintereinander stehen. Sie bekommen eine gemeinsame Verstärkung, damit leise Sätze leise bleiben und Übergänge nicht springen.</summary>
    public List<PlayItem> AlbumRun(PlayItem item)
    {
        var at = _items.IndexOf(item);
        if (at < 0) return [item];
        bool Follows(int i) => Path.GetDirectoryName(_items[i].Path) == Path.GetDirectoryName(_items[i + 1].Path) && string.Compare(_items[i].Path, _items[i + 1].Path, StringComparison.OrdinalIgnoreCase) < 0;
        var (from, to) = (at, at);
        while (from > 0 && at - from < 50 && Follows(from - 1)) from--;
        while (to < _items.Count - 1 && to - at < 50 && Follows(to)) to++;
        return _items.GetRange(from, to - from + 1);
    }
}
