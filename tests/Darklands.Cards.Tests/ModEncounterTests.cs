using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' encounters on the road (release 1.3 V7, docs/MODS.md "Encounters"; design note "V7+V8 decisions"): they share the
/// terrain's roll after the game's own quest and night encounters; without an entry that applies nothing is asked or drawn; with
/// one, Random(n + w) first and the game's own Random(n) after it when the roll falls on the game's table; a terrain without a table
/// counts as an empty one of 20; "not again" days; and the way back to the map puts the party in the wilderness.
/// </summary>
public sealed class ModEncounterTests
{
    // a random source that answers Below from a script (0 once the script runs out) and records each n asked
    private sealed class ScriptedRandom(params int[] answers) : IRandomSource
    {
        private readonly Queue<int> _answers = new(answers);

        public List<int> Asked { get; } = [];

        public int NextRaw() => 0;

        public int Below(int n)
        {
            Asked.Add(n);
            return _answers.Count > 0 ? _answers.Dequeue() : 0;
        }

        public int Scaled(int n) => 0;

        public void Seed(uint seed)
        {
        }
    }

    // a game at noon (no night encounters), the party on a map of one terrain
    private static (GameState State, OverlandTravel Travel) Road(int terrain, ScriptedRandom random, IReadOnlyList<EncounterEntry>? entries = null, int hour = 12)
    {
        var state = new GameState(random)
        {
            Party = DefaultParty.Create(7, QuickstartTestNames.All),
            Date = new GameDate((short)hour, 10, 5, 1402),
            PartyTerrain = terrain,
        };
        for (var i = 0; i < 414; i++)
        {
            state.Locations.Add(new Location { Index = i, X = 900 + i, Y = 900, Icon = i < Location.CityCount ? 0 : 8, ArrivalCard = 100 + i });
        }
        var map = OverlandTests.MapOf(40, 40, (_, _) => terrain);
        var context = new CardContext(state, null!, new ScriptedScreen(0));
        var travel = new OverlandTravel(state, map, _ => false) { ModEncounters = entries is null ? null : new ModEncounters(entries, context) };
        return (state, travel);
    }

    private static EncounterEntry Entry(int card, int weight, params int[] terrains) =>
        new("m", card, terrains.ToHashSet(), EncounterTime.Any, weight, null, null);

    [Fact]
    public void TheTableSizesAreThoseOfTheGamesRoll()
    {
        for (var terrain = 0; terrain <= ModEncounters.LastTerrain; terrain++)
        {
            var random = new ScriptedRandom();
            var (_, travel) = Road(terrain, random);
            travel.RoadEncounter();
            var size = OverlandTravel.GameTableSize(terrain);
            Assert.Equal(size == 0 ? [] : [size], random.Asked);
        }
    }

    [Fact]
    public void WithNoEntryApplyingNothingIsAskedOrDrawn()
    {
        // entries for the woods only, at night only, and one met within its days: on the road at noon none applies
        var met = new EncounterEntry("m", 367, new HashSet<int> { Terrain.Road }, EncounterTime.Any, 5, null, 3);
        var entries = new[] { Entry(366, 4, 12, 13), new EncounterEntry("m", 368, new HashSet<int> { Terrain.Road }, EncounterTime.Night, 3, null, null), met };
        var plain = new ScriptedRandom(7);
        var plainCard = Road(Terrain.Road, plain).Travel.RoadEncounter();
        var random = new ScriptedRandom(7);
        var (state, travel) = Road(Terrain.Road, random, entries);
        ModStates.Of(state, "m").EncountersMet[367] = ModStates.HourNumber(state.Date) - 2 * GameDate.HoursPerDay;
        Assert.Equal(plainCard, travel.RoadEncounter());
        Assert.Equal(plain.Asked, random.Asked);
        Assert.False(ModStates.EncounterUnderWay(state));
    }

    [Fact]
    public void AnEntryTakesTheRollsTopWeightAndTheGameKeepsItsOwnDraw()
    {
        // the road's table has 29 entries; two entries of weight 2 and 3: Random(34)
        var entries = new[] { Entry(366, 2, Terrain.Road), Entry(367, 3, Terrain.Road) };
        // 29 and 30 fall on the first, 31 to 33 on the second
        foreach (var (roll, card) in new[] { (29, 366), (30, 366), (31, 367), (33, 367) })
        {
            var random = new ScriptedRandom(roll);
            var (state, travel) = Road(Terrain.Road, random, entries);
            Assert.Equal(card, travel.RoadEncounter());
            Assert.Equal([34], random.Asked);
            Assert.True(ModStates.EncounterUnderWay(state));
        }
        // below 29: the game's own table, with its own Random(29) (here 0: card 0xA0)
        var game = new ScriptedRandom(28, 0);
        var (gameState, gameTravel) = Road(Terrain.Road, game, entries);
        Assert.Equal(0xA0, gameTravel.RoadEncounter());
        Assert.Equal([34, 29], game.Asked);
        Assert.False(ModStates.EncounterUnderWay(gameState));
    }

    [Fact]
    public void OnATerrainWithoutATableAnEntryCountsAgainstAnEmptyTableOf20()
    {
        var entries = new[] { Entry(366, 1, Terrain.Plains, Terrain.City) };
        var met = new ScriptedRandom(20);
        Assert.Equal(366, Road(Terrain.Plains, met, entries).Travel.RoadEncounter());
        Assert.Equal([21], met.Asked);
        var nothing = new ScriptedRandom(19);
        Assert.Equal(0, Road(Terrain.City, nothing, entries).Travel.RoadEncounter());
        Assert.Equal([21], nothing.Asked);
    }

    [Fact]
    public void AnEncounterMetIsNotMetAgainWithinItsDays()
    {
        var entries = new[] { new EncounterEntry("m", 366, new HashSet<int> { Terrain.Road }, EncounterTime.Day, 1, null, 2) };
        var random = new ScriptedRandom(29);
        var (state, travel) = Road(Terrain.Road, random, entries);
        Assert.Equal(366, travel.RoadEncounter());
        Assert.Equal(ModStates.HourNumber(state.Date), ModStates.Of(state, "m").EncountersMet[366]);
        // the next day: not again (the game's own table only)
        state.Date = state.Date.AddHours(GameDate.HoursPerDay);
        random.Asked.Clear();
        travel.RoadEncounter();
        Assert.Equal([29], random.Asked);
        // two days after: again
        state.Date = state.Date.AddHours(GameDate.HoursPerDay);
        random.Asked.Clear();
        travel.RoadEncounter();
        Assert.Equal([30, 29], random.Asked);
    }

    [Fact]
    public void LeadingBackToTheMapPutsThePartyInTheWildernessEvenAfterABattle()
    {
        var state = new GameState(new MscRandom(1)) { CurrentLocation = 41 };
        // no encounter under way: nothing changes
        ModEncounters.AfterCard(state, CardDispatcher.OverlandMap);
        Assert.Equal(41, state.CurrentLocation);
        // under way: a mod card, a battle, a mod card again keep it; the map at the end puts the party in the wilderness
        ModStates.SetEncounterUnderWay(state, true);
        ModEncounters.AfterCard(state, 367);
        ModEncounters.AfterCard(state, -3);
        ModEncounters.AfterCard(state, 368);
        Assert.True(ModStates.EncounterUnderWay(state));
        Assert.Equal(41, state.CurrentLocation);
        ModEncounters.AfterCard(state, CardDispatcher.OverlandMap);
        Assert.Equal(GameState.Wilderness, state.CurrentLocation);
        Assert.False(ModStates.EncounterUnderWay(state));
        // leading into a game card (the nearby city, say) ends it with the place left as it is
        state.CurrentLocation = 41;
        ModStates.SetEncounterUnderWay(state, true);
        ModEncounters.AfterCard(state, 2);
        Assert.False(ModStates.EncounterUnderWay(state));
        ModEncounters.AfterCard(state, CardDispatcher.OverlandMap);
        Assert.Equal(41, state.CurrentLocation);
    }

    [Fact]
    public void TheModsEncountersAreReadWithTheirProblemsAndWarnings()
    {
        var mod = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": 12 } ] },
                         { "number": 367, "savesAs": 2, "pages": [ { "text": "b", "next": 2 } ] } ],
              "encounters": [
                { "card": 366, "terrain": ["road", "woods", 3], "when": "day", "weight": 2, "notAgainDays": 7, "if": "fame >= 0" },
                { "card": 367, "terrain": ["plains"] } ] }
            """);
        Assert.Empty(mod.Problems);
        Assert.Equal(2, mod.Encounters.Count);
        var road = mod.Encounters[0];
        Assert.Equal([3, 12, 13, 14, 15, 16, 17, Terrain.Road], road.Terrains.Order());
        Assert.Equal((EncounterTime.Day, 2, 7), (road.When, road.Weight, road.NotAgainDays));
        Assert.NotNull(road.If);
        Assert.Equal((EncounterTime.Any, 1, (int?)null), (mod.Encounters[1].When, mod.Encounters[1].Weight, mod.Encounters[1].NotAgainDays));
        Assert.Contains(mod.Warnings, w => w.Contains("encounter #2: card 367 saves as card 2", StringComparison.Ordinal));

        foreach (var (entry, problem) in new[]
        {
            ("""{ "card": 2, "terrain": ["road"] }""", "needs a \"card\""),
            ("""{ "card": 366 }""", "needs a \"terrain\""),
            ("""{ "card": 366, "terrain": ["hills"] }""", "the terrain \"hills\" is none of"),
            ("""{ "card": 366, "terrain": [30] }""", "the terrain 30 is none of"),
            ("""{ "card": 366, "terrain": ["road"], "weight": 0 }""", "\"weight\" is a whole number from 1 to 30"),
            ("""{ "card": 366, "terrain": ["road"], "when": "dusk" }""", "\"when\" is \"day\", \"night\" or \"any\""),
            ("""{ "card": 366, "terrain": ["road"], "placement": "boat" }""", "\"placement\" is \"road\""),
            ("""{ "card": 366, "terrain": ["road"], "notAgainDays": 0 }""", "\"notAgainDays\" is a whole number of days from 1 to 365"),
            ("""{ "card": 366, "terrain": ["road"], "chance": 5 }""", "not \"chance\""),
        })
        {
            var bad = ModFolder.Parse("x", "m", $$"""{ "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": 12 } ] } ], "encounters": [ {{entry}} ] }""");
            Assert.Contains(bad.Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
    }
}
