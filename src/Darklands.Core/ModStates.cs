using System.Runtime.CompilerServices;

namespace Darklands.Core;

/// <summary>
/// The state one mod keeps in a game (docs/MODS.md "Mod state"): its declared flags, counters and dates, for the whole game or one
/// value per location, and the hours at which values set "for" a time go back to their defaults. Values are whole numbers (a flag 1
/// or 0, a date a day number); a value at its default is not held. Also its quests (docs/MODS.md "Quests", release 1.3 V6): each
/// started quest's status, start, deadline and journal entries.
/// </summary>
/// <remarks>
/// New code (no original). It lives beside the game, never in it: the .SAV and the game's 300-slot event log stay the original's
/// (the user's decision, Q16 of the data-seam design note), and the companion file (<c>DKSAVEn.MODS.JSON</c>) keeps it.
/// </remarks>
public sealed class ModState
{
    /// <summary>The largest counter, either way.</summary>
    public const int MaxCounter = 999999;

    /// <summary>The mod's version that last wrote the state (shown in the log when an update drops a value; nothing depends on it).</summary>
    public string Version { get; set; } = "";

    /// <summary>The game-wide values by name.</summary>
    public Dictionary<string, int> Game { get; } = new(StringComparer.Ordinal);

    /// <summary>The values held per location: location number, then name.</summary>
    public Dictionary<int, Dictionary<string, int>> Places { get; } = [];

    /// <summary>The absolute hour (<see cref="ModStates.HourNumber"/>) a value set "for" a time ends at, by <see cref="Key"/>.</summary>
    public Dictionary<string, int> Until { get; } = new(StringComparer.Ordinal);

    /// <summary>The key of a value in <see cref="Until"/> and the companion file: <c>game/name</c> or <c>places/41/name</c>.</summary>
    public static string Key(string name, int? place) =>
        place is { } p ? $"places/{p.ToString(System.Globalization.CultureInfo.InvariantCulture)}/{name}" : $"game/{name}";

    /// <summary>The quests the mod started in this game, by the quest's id (a quest never started, or forgotten, is not held).</summary>
    public Dictionary<string, ModQuest> Quests { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The absolute hour (<see cref="ModStates.HourNumber"/>) each of the mod's encounters with a <c>notAgainDays</c> was last met,
    /// by the card it starts (release 1.3 V7, docs/MODS.md "Encounters"): kept by the engine, never by a card. Empty until one is met.
    /// </summary>
    public Dictionary<int, int> EncountersMet { get; } = [];

    /// <summary>Whether it holds nothing (every value at its default, no quest started, no encounter met).</summary>
    public bool IsEmpty => Game.Count == 0 && Places.Values.All(p => p.Count == 0) && Quests.Count == 0 && EncountersMet.Count == 0;

    /// <summary>The value now: its default (0) when not held, or when its time ran out at <paramref name="hour"/>.</summary>
    public int Read(string name, int? place, int hour)
    {
        if (Until.TryGetValue(Key(name, place), out var end) && hour >= end)
        {
            return 0;
        }
        var values = place is { } p ? Places.GetValueOrDefault(p) : Game;
        return values is not null && values.TryGetValue(name, out var value) ? value : 0;
    }

    /// <summary>
    /// Sets a value (0 clears it), ending at the absolute hour <paramref name="until"/> (null: it stays). A value set again without a
    /// time loses its old end.
    /// </summary>
    public void Write(string name, int? place, int value, int? until)
    {
        var key = Key(name, place);
        Dictionary<string, int> values;
        if (place is { } p)
        {
            if (!Places.TryGetValue(p, out values!))
            {
                values = new Dictionary<string, int>(StringComparer.Ordinal);
                Places[p] = values;
            }
        }
        else
        {
            values = Game;
        }
        if (value == 0)
        {
            values.Remove(name);
            Until.Remove(key);
            if (place is { } empty && values.Count == 0)
            {
                Places.Remove(empty);
            }
            return;
        }
        values[name] = value;
        if (until is { } end)
        {
            Until[key] = end;
        }
        else
        {
            Until.Remove(key);
        }
    }

    /// <summary>
    /// Drops the values whose time ran out at <paramref name="hour"/>, and marks as expired the quests whose deadline passed (before a
    /// save writes them: the companion file then says "expired", as the quest already reads).
    /// </summary>
    public void DropExpired(int hour)
    {
        foreach (var quest in Quests.Values)
        {
            quest.Status = quest.StatusAt(hour);
        }
        foreach (var key in Until.Where(u => hour >= u.Value).Select(u => u.Key).ToList())
        {
            var parts = key.Split('/');
            Write(parts[^1], parts.Length == 3 ? int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : null, 0, null);
            Until.Remove(key);
        }
    }
}

/// <summary>Where a mod's quest stands (docs/MODS.md "Quests").</summary>
public enum QuestStatus
{
    /// <summary>Never started in this game (or forgotten): the quest is not held.</summary>
    NotStarted,

    /// <summary>Started, not ended, its deadline (if any) not reached.</summary>
    Active,

    /// <summary>Ended by a card as done.</summary>
    Done,

    /// <summary>Ended by a card as failed.</summary>
    Failed,

    /// <summary>Still active when its deadline came: it reads as expired from that hour on, without a card running.</summary>
    Expired,
}

/// <summary>
/// One started quest of a mod (release 1.3 V6): its status, the hour it started, the hour its deadline comes (null: none), and the
/// journal entries it reached, in order (the last is the one shown). Entries are kept by name, never by text, so a translation or an
/// updated mod shows its own words.
/// </summary>
/// <remarks>New code (no original). Kept in the companion file under the mod's id, never in the game's event log (Q16).</remarks>
public sealed class ModQuest
{
    /// <summary>The most journal entries kept: the oldest go first beyond it.</summary>
    public const int MaxEntries = 64;

    /// <summary>The status as last written: <see cref="QuestStatus.Active"/> until a card ends the quest (see <see cref="StatusAt"/>).</summary>
    public QuestStatus Status { get; set; } = QuestStatus.Active;

    /// <summary>The absolute hour it started (<see cref="ModStates.HourNumber"/>).</summary>
    public int StartHour { get; set; }

    /// <summary>The absolute hour of its deadline, or null when it has none.</summary>
    public int? DeadlineHour { get; set; }

    /// <summary>The journal entries reached, by name, oldest first.</summary>
    public List<string> Entries { get; } = [];

    /// <summary>The journal entry shown now (the last reached), or null.</summary>
    public string? Entry => Entries.Count > 0 ? Entries[^1] : null;

    /// <summary>The status at <paramref name="hour"/>: an active quest whose deadline has come reads as expired.</summary>
    public QuestStatus StatusAt(int hour) =>
        Status == QuestStatus.Active && DeadlineHour is { } deadline && hour >= deadline ? QuestStatus.Expired : Status;

    /// <summary>Moves the journal to <paramref name="entry"/> (nothing when it is already the one shown).</summary>
    public void Reach(string entry)
    {
        if (Entry == entry)
        {
            return;
        }
        Entries.Add(entry);
        if (Entries.Count > MaxEntries)
        {
            Entries.RemoveAt(0);
        }
    }

    /// <summary>The status as the companion file and the Workshop write it: <c>active</c>, <c>done</c>, <c>failed</c>, <c>expired</c>.</summary>
    public static string Word(QuestStatus status) => status switch
    {
        QuestStatus.Active => "active",
        QuestStatus.Done => "done",
        QuestStatus.Failed => "failed",
        QuestStatus.Expired => "expired",
        _ => "not started",
    };

    /// <summary>The status a word names (<see cref="Word"/>), or null; "not started" is not a status a held quest has.</summary>
    public static QuestStatus? FromWord(string? word) => word switch
    {
        "active" => QuestStatus.Active,
        "done" => QuestStatus.Done,
        "failed" => QuestStatus.Failed,
        "expired" => QuestStatus.Expired,
        _ => null,
    };
}

/// <summary>
/// The mods' state of each game being played (<see cref="ModState"/> by mod id), and the state of mods the game was played with
/// that are not loaded now, kept as the companion file had it so it comes back with the mod (the user's choice, 2026-12-12).
/// </summary>
/// <remarks>New code (no original). A game of the game's own cards only (Classic) has none.</remarks>
public static class ModStates
{
    private sealed class Store
    {
        public Dictionary<string, ModState> Mods { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, string> Dormant { get; } = new(StringComparer.Ordinal);

        public bool EncounterUnderWay { get; set; }

        public List<string> PlacesFrom { get; } = [];
    }

    private static readonly ConditionalWeakTable<GameState, Store> Stores = new();

    /// <summary>The state of mod <paramref name="mod"/> in this game, made empty the first time it is asked for.</summary>
    public static ModState Of(GameState state, string mod)
    {
        var mods = Stores.GetValue(state, _ => new Store()).Mods;
        if (!mods.TryGetValue(mod, out var one))
        {
            one = new ModState();
            mods[mod] = one;
        }
        return one;
    }

    /// <summary>The mods with state in this game, by id (empty ones included until a save leaves them out).</summary>
    public static IReadOnlyDictionary<string, ModState> All(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.Mods : new Dictionary<string, ModState>();

    /// <summary>
    /// The state of mods not loaded now, by id, as the companion file wrote it (JSON text): it is written again into every later
    /// save, untouched, and read when the game is loaded with the mod again.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Dormant(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.Dormant : new Dictionary<string, string>();

    /// <summary>
    /// Whether the cards running now were started by a mod's encounter on the road (release 1.3 V7): when they lead back to the map,
    /// the party is put in the wilderness first, as the game's own road cards do. False in a game without mod encounters.
    /// </summary>
    public static bool EncounterUnderWay(GameState state) => Stores.TryGetValue(state, out var store) && store.EncounterUnderWay;

    /// <summary>
    /// The mods whose place changes this game was started with, by id (release 1.3 R6): a saved game keeps its own places, so a
    /// places mod reaches only the games started with it. Empty for a game started without one.
    /// </summary>
    public static IReadOnlyList<string> PlacesFrom(GameState state) =>
        Stores.TryGetValue(state, out var store) ? store.PlacesFrom : [];

    /// <summary>Records the mods whose place changes this game was started with (<see cref="PlacesFrom"/>): at a new game, and on load from the companion file.</summary>
    public static void SetPlacesFrom(GameState state, IEnumerable<string> mods)
    {
        var list = mods.Distinct(StringComparer.Ordinal).ToList();
        if (list.Count > 0 || Stores.TryGetValue(state, out _))
        {
            var kept = Stores.GetValue(state, _ => new Store()).PlacesFrom;
            kept.Clear();
            kept.AddRange(list);
        }
    }

    /// <summary>Marks (or clears) a mod's encounter as under way (<see cref="EncounterUnderWay"/>).</summary>
    public static void SetEncounterUnderWay(GameState state, bool underWay)
    {
        if (underWay || Stores.TryGetValue(state, out _))
        {
            Stores.GetValue(state, _ => new Store()).EncounterUnderWay = underWay;
        }
    }

    /// <summary>Keeps a mod's state as the companion file has it (the mod is not loaded now).</summary>
    public static void KeepDormant(GameState state, string mod, string json) => Stores.GetValue(state, _ => new Store()).Dormant[mod] = json;

    /// <summary>
    /// The calendar day as a whole number (the year's days counted from the year 0, as the game's calendar has no leap years):
    /// <c>today</c> in a mod's expressions, and a date value. Not the game's 16-bit day number, which wraps.
    /// </summary>
    public static int DayNumber(Time.GameDate date) => date.Year * Time.GameDate.DaysPerYear + date.DayOfYear;

    /// <summary>The hour as a whole number (<see cref="DayNumber"/> × 24 + the hour): when a value set "for" a time ends.</summary>
    public static int HourNumber(Time.GameDate date) => DayNumber(date) * Time.GameDate.HoursPerDay + date.Hour;
}

/// <summary>
/// A value a mod declares, as the save folder knows it (the declaration's kind and scope, without the card layer's types): the
/// companion file records it beside the values, so a value whose declaration changed with an update of the mod is dropped.
/// </summary>
/// <param name="Kind">"flag", "counter" or "date".</param>
/// <param name="PerPlace">One value per place, else one for the whole game.</param>
public sealed record ModStateDeclaration(string Name, string Kind, bool PerPlace)
{
    /// <summary>How the companion file writes it: <c>counter</c>, <c>flag per place</c>.</summary>
    public string Word => PerPlace ? $"{Kind} per place" : Kind;
}

/// <summary>
/// A quest a mod declares, as the save folder knows it (release 1.3 V6): its id and the names of its journal entries. A saved quest
/// the mod no longer declares, or a saved entry it no longer has, is dropped when the game is loaded with an updated mod.
/// </summary>
public sealed record ModQuestDeclaration(string Id, IReadOnlyList<string> Entries);
