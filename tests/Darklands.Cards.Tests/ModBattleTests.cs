using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// Battles from a mod's data cards (release 1.3 V5; docs/MODS.md "Battles"): a battle page fights inside the card, as the game's road
/// ambushes do, with the groups worked out from numbers, expressions and ranges the game's generator rolls, kept within the battle's
/// limits; each result leads to its page (fled and surrendered fall back to beaten); <c>rejoin</c> and <c>dropAway</c> settle the
/// members who left the field, and those the card leaves away come back as it ends; what the game cannot play is a problem.
/// </summary>
public sealed class ModBattleTests
{
    /// <summary>A mod "test-mod" with one new card 366 of these pages.</summary>
    private static ModSet Load(string pages, List<string>? log = null) =>
        ModSet.Load([new ModManifest("x", "test-mod", $$"""{ "version": "1.0", "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""", null)],
            log is null ? null : log.Add);

    private static DataCard Card(string pages)
    {
        var lines = new List<string>();
        var set = Load(pages, lines);
        Assert.True(set.Cards.HasModCards, string.Join("\n", lines));
        return (DataCard)set.Cards.Find(366)!;
    }

    /// <summary>A battle page of <paramref name="battle"/> leading to cards 10 (won), 11 (fled), 12 (beaten) and 13 (surrendered).</summary>
    private static string BattlePage(string battle, string results = """ "won": 10, "fled": 11, "beaten": 12, "surrendered": 13 """) =>
        $$"""{ "id": "fight", "battle": {{battle}}, {{results}} }""";

    private const string Bandits = """{ "field": "road", "foes": [ { "enemy": "enemy:7", "count": 4, "quality": 2 } ] }""";

    /// <summary>What the battle call got: the battlefield type, the seed and the nine group numbers.</summary>
    private sealed record Call(int Field, int Seed, int[] Groups);

    /// <summary>
    /// Runs the card in a Quickstart game with the battle replaced by <paramref name="fight"/> (it gets the call, may change the party,
    /// and returns the result); returns the card it leads to and the battle calls made.
    /// </summary>
    private static (int Next, List<Call> Calls, GameState State) Run(DataCard card, Func<GameState, int> fight, int option = 0, GameState? state = null)
    {
        state ??= CardHarness.NewGame(location: 3);
        state.Data = CardHarness.World!;
        var calls = new List<Call>();
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(option)) { PersonalNames = CardHarness.PersonalNames };
        context.Battle = (field, seed, groups) =>
        {
            calls.Add(new Call(field, seed, groups));
            return fight(state);
        };
        state.CurrentCard = card.Number;
        return (card.Run(context), calls, state);
    }

    [Fact]
    public void ABattlePageFightsTheBandOnItsFieldAsTheGamesCardsCallTheirs()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var (next, calls, _) = Run(Card(BattlePage(Bandits)), _ => 0);
        Assert.Equal(10, next);
        var call = Assert.Single(calls);
        Assert.Equal(0x2F, call.Field);
        Assert.Equal([7, 2, 4, -1, 0, 0, -1, 0, 0], call.Groups);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 10)]
    [InlineData(2, 11)]
    [InlineData(3, 12)]
    [InlineData(4, 13)]
    [InlineData(6, 11)]
    [InlineData(7, 11)]
    public void EachResultLeadsToItsPage(int result, int card)
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        Assert.Equal(card, Run(Card(BattlePage(Bandits)), _ => result).Next);
    }

    [Theory]
    [InlineData(2, 12)]
    [InlineData(4, 12)]
    [InlineData(6, 12)]
    [InlineData(0, 10)]
    public void AMissingFledOrSurrenderedLeadsWhereBeatenDoes(int result, int card)
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        Assert.Equal(card, Run(Card(BattlePage(Bandits, """ "won": 10, "beaten": 12 """)), _ => result).Next);
    }

    [Fact]
    public void TheNamedFieldsAndANumberGoToTheBattleCall()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        foreach (var (name, field) in DataBattle.NamedFields)
        {
            var battle = $$"""{ "field": "{{name}}", "foes": [ { "enemy": "enemy:7", "count": 1 } ] }""";
            Assert.Equal(field, Assert.Single(Run(Card(BattlePage(battle)), _ => 0).Calls).Field);
        }
        Assert.Equal(0x38, Assert.Single(Run(Card(BattlePage("""{ "field": 56, "foes": [ { "enemy": "enemy:7", "count": 1 } ] }""")), _ => 0).Calls).Field);
        // no field: the road ambush's; no quality: 1
        var call = Assert.Single(Run(Card(BattlePage("""{ "foes": [ { "enemy": 7, "count": 2 } ] }""".Replace("7", "\"enemy:7\"", StringComparison.Ordinal))), _ => 0).Calls);
        Assert.Equal(0x2F, call.Field);
        Assert.Equal([7, 1, 2, -1, 0, 0, -1, 0, 0], call.Groups);
    }

    [Fact]
    public void ARangeIsRolledByTheGamesGeneratorAndAnExpressionReadsTheParty()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var card = Card(BattlePage("""{ "foes": [ { "enemy": "enemy:7", "count": { "from": 3, "to": 5 }, "quality": "lore / 4 + 1" } ] }"""));
        var seen = new HashSet<int>();
        for (var seed = 1; seed <= 40; seed++)
        {
            var state = CardHarness.NewGame(location: 3);
            state.Random.Seed((uint)seed);
            var expected = CardHarness.NewGame(location: 3);
            expected.Random.Seed((uint)seed);
            expected.Data = CardHarness.World!;
            // the quality first (the party's lore), then the count: 3 + roll-below(3), drawn as the game's cards draw theirs
            var lore = Core.Rules.PartyQueries.LoreLevel(expected);
            var count = 3 + expected.Random.Below(3);
            var call = Assert.Single(Run(card, _ => 0, state: state).Calls);
            Assert.Equal([7, lore / 4 + 1, count, -1, 0, 0, -1, 0, 0], call.Groups);
            seen.Add(count);
        }
        Assert.Equal([3, 4, 5], seen.Order());
    }

    [Fact]
    public void ValuesAnExpressionGivesOutsideTheLimitsAreKeptWithinThem()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        // quality 1..9, a group 1..8, at most 8 foes in all: the third group gets what is left, a fourth would get none
        var card = Card(BattlePage("""
            { "foes": [ { "enemy": "enemy:7", "count": "size * 10", "quality": "0 - size" },
                        { "enemy": "enemy:3", "count": "size - 99", "quality": "size * 10" },
                        { "enemy": "enemy:0", "count": "size" } ] }
            """));
        var call = Assert.Single(Run(card, _ => 0).Calls);
        Assert.Equal([7, 1, 8, -1, 0, 0, -1, 0, 0], call.Groups);
        var shared = Card(BattlePage("""{ "foes": [ { "enemy": "enemy:7", "count": "size + 2" }, { "enemy": "enemy:3", "count": "size" } ] }"""));
        var state = CardHarness.NewGame(location: 3);
        var size = Core.Rules.PartyQueries.PresentCount(state);
        var groups = Assert.Single(Run(shared, _ => 0, state: state).Calls).Groups;
        Assert.Equal(Math.Min(size + 2, 8), groups[2]);
        Assert.Equal(Math.Min(size, 8 - groups[2]) is > 0 and var left ? left : 0, groups[5]);
    }

    /// <summary>A battle in which the party's second member leaves the field through an exit (status away) and the party flees.</summary>
    private static int SecondMemberLeaves(GameState state)
    {
        state.Party.Slots[1].Status = CharacterStatus.Away;
        return 2;
    }

    [Fact]
    public void RejoinBringsTheMembersAwayBackAndDropAwayLetsThemGo()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var pages = $$"""
            {{BattlePage(Bandits, """ "won": 10, "fled": "{0}", "beaten": 12 """)}},
            { "id": "back", "text": "x", "do": { "rejoin": true }, "next": 11 },
            { "id": "gone", "text": "x", "do": { "dropAway": true }, "next": 11 }
            """;
        var (next, _, state) = Run(Card(pages.Replace("{0}", "back", StringComparison.Ordinal)), SecondMemberLeaves);
        Assert.Equal(11, next);
        Assert.Equal(CharacterStatus.Able, state.Party.Slots[1].Status);
        var before = CardHarness.NewGame(location: 3).Party.Slots.Count(m => m.OccupiesSlot);
        (next, _, state) = Run(Card(pages.Replace("{0}", "gone", StringComparison.Ordinal)), SecondMemberLeaves);
        Assert.Equal(11, next);
        Assert.Equal(before - 1, state.Party.Slots.Count(m => m.OccupiesSlot));
        Assert.DoesNotContain(state.Party.Slots, m => m.Status == CharacterStatus.Away);
    }

    [Fact]
    public void MembersTheCardLeavesAwayComeBackAsItEnds()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var pages = $$"""{{BattlePage(Bandits, """ "won": 10, "fled": "after", "beaten": 12 """)}}, { "id": "after", "text": "x", "next": 11 }""";
        var (next, _, state) = Run(Card(pages), SecondMemberLeaves);
        Assert.Equal(11, next);
        Assert.Equal(CharacterStatus.Able, state.Party.Slots[1].Status);
        // straight to a card from the battle page: the same
        (next, _, state) = Run(Card(BattlePage(Bandits)), SecondMemberLeaves);
        Assert.Equal(11, next);
        Assert.Equal(CharacterStatus.Able, state.Party.Slots[1].Status);
    }

    [Theory]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "beaten": 12 }""", "needs \"won\"")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": 10 }""", "needs \"beaten\"")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": 10, "beaten": 12, "next": 2 }""", "a battle page has no text")]
    [InlineData("""{ "id": "f", "text": "x", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": 10, "beaten": 12 }""", "a battle page has no text")]
    [InlineData("""{ "id": "f", "battle": { "foes": [] }, "won": 10, "beaten": 12 }""", "1 to 3 groups")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 1 }, { "enemy": "enemy:7", "count": 1 }, { "enemy": "enemy:7", "count": 1 }, { "enemy": "enemy:7", "count": 1 } ] }, "won": 10, "beaten": 12 }""", "1 to 3 groups")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:82", "count": 4 } ] }, "won": 10, "beaten": 12 }""", "\"enemy:0\" to \"enemy:81\"")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 9 } ] }, "won": 10, "beaten": 12 }""", "from 1 to 8")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4, "quality": 10 } ] }, "won": 10, "beaten": 12 }""", "from 1 to 9")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": { "from": 5, "to": 3 } } ] }, "won": 10, "beaten": 12 }""", "the smaller first")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 5 }, { "enemy": "enemy:3", "count": { "from": 1, "to": 4 } } ] }, "won": 10, "beaten": 12 }""", "can be 9 in all")]
    [InlineData("""{ "id": "f", "battle": { "field": "moon", "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": 10, "beaten": 12 }""", "\"road\", \"roadside\", \"camp\", \"street\", \"alley\"")]
    [InlineData("""{ "id": "f", "battle": { "field": 200, "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": 10, "beaten": 12 }""", "from 0 to 137")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": "night" } ] }, "won": 10, "beaten": 12 }""", "\"night\"")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4, "size": 2 } ] }, "won": 10, "beaten": 12 }""", "not \"size\"")]
    [InlineData("""{ "id": "f", "battle": { "foes": [ { "enemy": "enemy:7", "count": 4 } ] }, "won": "nowhere", "beaten": 12 }""", "not a page of this card")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "rejoin": 1 }, "next": 2 }""", "\"rejoin\" must be true")]
    public void WhatTheGameCannotPlayIsAProblemNamingTheModAndThePage(string page, string problem)
    {
        var lines = new List<string>();
        var set = Load(page, lines);
        Assert.False(set.Cards.HasModCards);
        Assert.True(lines.Any(l => l.StartsWith("test-mod: card 366", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [Fact]
    public void LoreIsAnExpressionsNameForThePartysLoreLevel()
    {
        if (!CardHarness.Available)
        {
            return; // needs the game files (DARKLANDS_DIR); the CI machines have none
        }
        var state = CardHarness.NewGame(location: 3);
        var lore = Core.Rules.PartyQueries.LoreLevel(state);
        var expression = CardExpression.Parse("lore", condition: false, out var problem);
        Assert.Null(problem);
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(0));
        Assert.Equal(lore, expression!.Number(context));
    }

    [Theory]
    [InlineData("road", null)]
    [InlineData("camp", null)]
    [InlineData(0x38, null)]
    [InlineData(0x31, "a timer")]
    [InlineData(0x53, "reinforcement waves")]
    [InlineData(0x4A, "the sabbat's places")]
    [InlineData(0x0A, "its own builder (mine)")]
    [InlineData(0x03, "its own builder (castle)")]
    public void AFieldWithASetupOfItsOwnIsNamedForTheNote(object field, string? setup)
    {
        var type = field is string name ? DataBattle.NamedFields[name] : (int)field;
        Assert.Equal(setup, DataBattle.OwnSetup(type));
    }
}
