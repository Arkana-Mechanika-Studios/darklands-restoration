using System.Runtime.CompilerServices;

namespace Darklands.Core;

/// <summary>
/// The state one mod keeps in a game (docs/MODS.md "Mod state"): its declared flags, counters and dates, for the whole game or one
/// value per location, and the hours at which values set "for" a time go back to their defaults. Values are whole numbers (a flag 1
/// or 0, a date a day number); a value at its default is not held.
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

    /// <summary>Whether it holds nothing (every value at its default).</summary>
    public bool IsEmpty => Game.Count == 0 && Places.Values.All(p => p.Count == 0);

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

    /// <summary>Drops the values whose time ran out at <paramref name="hour"/> (before a save writes them).</summary>
    public void DropExpired(int hour)
    {
        foreach (var key in Until.Where(u => hour >= u.Value).Select(u => u.Key).ToList())
        {
            var parts = key.Split('/');
            Write(parts[^1], parts.Length == 3 ? int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : null, 0, null);
            Until.Remove(key);
        }
    }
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
