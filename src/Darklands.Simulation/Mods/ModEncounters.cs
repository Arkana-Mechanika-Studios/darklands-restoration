using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>When in the day a mod's encounter may be met (<c>"when"</c>: <c>day</c>, <c>night</c> or <c>any</c>).</summary>
public enum EncounterTime
{
    Any,
    Day,
    Night,
}

/// <summary>
/// One entry of a mod's <c>encounters</c> (release 1.3 V7, docs/MODS.md "Encounters"): a mod card met on the road, on the terrains
/// named, at the time named, with a weight counted in entries of the game's own table for that terrain (an empty table of
/// <see cref="ModEncounters.EmptyTable"/> on a terrain where the game meets nothing), when its <c>if</c> holds, and not again for
/// <see cref="NotAgainDays"/> days after it was met.
/// </summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="Card">The mod card it starts (one of the mod's own new cards).</param>
/// <param name="Terrains">The map's terrain codes it may be met on (0 to 29).</param>
/// <param name="Weight">How many entries of the terrain's table it counts as (1 to <see cref="MaxWeight"/>).</param>
/// <param name="If">What must hold (no random draw), or null.</param>
/// <param name="NotAgainDays">Days after a meeting before it can be met again, or null: no limit.</param>
public sealed record EncounterEntry(string Mod, int Card, IReadOnlySet<int> Terrains, EncounterTime When, int Weight, CardCondition? If, int? NotAgainDays)
{
    /// <summary>The largest weight: as many entries as the game's longest table (the road's 29) and its own again.</summary>
    public const int MaxWeight = 30;

    /// <summary>The longest "not again" a mod may ask for: a year of the game.</summary>
    public const int MaxNotAgainDays = 365;

    /// <summary>The placement, as mod.json writes it: only the travel map's roll for now (V7 Q6).</summary>
    public const string Road = "road";
}

/// <summary>
/// The played mods' encounters on the road (release 1.3 V7): asked by the travel map's roll (<see cref="Overland.OverlandTravel"/>)
/// once the game has decided that an encounter happens and that none of its own quest or night encounters is met. Built only when a
/// played mod has encounters; without one the travel map has none and draws exactly as the original.
/// </summary>
/// <remarks>
/// New code (no original). The draw (the user's choice, V7+V8 Q2): with entries that apply and weigh w in all, on a terrain whose
/// table has n entries, one <c>Random(n + w)</c>; below n the game's own table follows with its own draw (so the game's encounters
/// keep their odds between them), else the entry the roll falls on, in the order the mods are played and their entries written.
/// With no entry applying, nothing is drawn.
/// </remarks>
public sealed class ModEncounters(IReadOnlyList<EncounterEntry> entries, CardContext context)
{
    /// <summary>The size of the empty table a mod's entry counts against on a terrain where the game meets nothing (V7+V8 Q3).</summary>
    public const int EmptyTable = 20;

    /// <summary>The entries of all the played mods, in play order.</summary>
    public IReadOnlyList<EncounterEntry> Entries => entries;

    /// <summary>
    /// The entries that may be met now on <paramref name="terrain"/>: the terrain named, the time of day right, the <c>if</c> holding
    /// (asked in order, no draw), and not met within its <c>notAgainDays</c>.
    /// </summary>
    public List<EncounterEntry> Applying(int terrain)
    {
        var state = context.State;
        var day = state.Date.IsDaylight;
        var hour = ModStates.HourNumber(state.Date);
        var applying = new List<EncounterEntry>();
        foreach (var entry in entries)
        {
            if (!entry.Terrains.Contains(terrain)
                || entry.When == EncounterTime.Day && !day || entry.When == EncounterTime.Night && day
                || entry.NotAgainDays is { } days && ModStates.Of(state, entry.Mod).EncountersMet.TryGetValue(entry.Card, out var met)
                    && hour < met + days * Core.Time.GameDate.HoursPerDay
                || entry.If is { } condition && !condition.Holds(context))
            {
                continue;
            }
            applying.Add(entry);
        }
        return applying;
    }

    /// <summary>
    /// The mod encounter the roll meets on <paramref name="terrain"/>, whose game table has <paramref name="tableSize"/> entries (0:
    /// none), or null when the game's own table is to be rolled (or, on a terrain without one, nothing is met). Draws only when an
    /// entry applies. A meeting is remembered for its <c>notAgainDays</c> and marks the encounter as under way.
    /// </summary>
    public EncounterEntry? Roll(int terrain, int tableSize)
    {
        var applying = Applying(terrain);
        if (applying.Count == 0)
        {
            return null;
        }
        var table = tableSize > 0 ? tableSize : EmptyTable;
        var roll = context.State.Random.Below(table + applying.Sum(e => e.Weight));
        if (roll < table)
        {
            return null;
        }
        roll -= table;
        var met = applying[^1];
        foreach (var entry in applying)
        {
            if (roll < entry.Weight)
            {
                met = entry;
                break;
            }
            roll -= entry.Weight;
        }
        if (met.NotAgainDays is not null)
        {
            ModStates.Of(context.State, met.Mod).EncountersMet[met.Card] = ModStates.HourNumber(context.State.Date);
        }
        ModStates.SetEncounterUnderWay(context.State, true);
        return met;
    }

    /// <summary>
    /// After a card ran (<see cref="CardDispatcher.RunCard"/>), while a mod's encounter is under way: leading back to the map, the
    /// party is put in the wilderness first, as the game's own road cards do (V7+V8 Q4); leading to a game card (a place, say), the
    /// encounter is over and the place is left as it is; a mod's new card or a battle keeps it under way. Nothing at all otherwise.
    /// </summary>
    public static void AfterCard(GameState state, int next)
    {
        if (!ModStates.EncounterUnderWay(state))
        {
            return;
        }
        if (next == CardDispatcher.OverlandMap)
        {
            state.CurrentLocation = GameState.Wilderness;
            ModStates.SetEncounterUnderWay(state, false);
        }
        else if (next <= CardRegistry.LastOriginalCard && !CardDispatcher.IsBattle(next))
        {
            ModStates.SetEncounterUnderWay(state, false);
        }
    }

    /// <summary>The terrains a mod may name by word (docs/MODS.md "Encounters"); any other by its number, 0 to 29.</summary>
    public static IReadOnlyDictionary<string, int[]> TerrainWords { get; } = new Dictionary<string, int[]>(StringComparer.Ordinal)
    {
        ["plains"] = [Terrain.Plains],
        ["tidalMarsh"] = [Terrain.TidalMarsh],
        ["marsh"] = [Terrain.Marsh],
        ["geest"] = [Terrain.Geest],
        ["lightGeest"] = [Terrain.LightGeest],
        ["woods"] = [12, 13, 14, 15, 16, 17],
        ["road"] = [Terrain.Road],
    };

    /// <summary>The largest terrain code a mod may name (the city's).</summary>
    public const int LastTerrain = Terrain.City;
}
