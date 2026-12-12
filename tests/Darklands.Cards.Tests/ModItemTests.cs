using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod card's items and saints (release 1.3, V1; docs/MODS.md "Items and saints"): giveItem, takeItem, loseItems, keepItems and
/// teachSaint run the game's own rules on a member; has, count, quality, knows and not test them; a full pack passes the item on;
/// the load refuses what it cannot play, naming the mod and the field; and every text gets its key for a translation.
/// </summary>
public sealed class ModItemTests
{
    private const int Candle = 58;
    private const int Rope = 59;
    private const int Christopher = 22;

    /// <summary>A mod of one new card 366 (saved as 2) with these pages.</summary>
    private static string ModJson(string pages) => $$"""{ "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""";

    /// <summary>The card of <see cref="ModJson"/>, read and registered as a host reads it.</summary>
    private static DataCard Card(string pages)
    {
        var set = ModSet.Load([new ModManifest("x", "test-mod", ModJson(pages), null)]);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        return (DataCard)set.Cards.Find(366)!;
    }

    /// <summary>A Quickstart game whose members carry nothing and know no saint.</summary>
    private static GameState Game(bool fixedRules = false)
    {
        var state = CardHarness.NewGame();
        state.Data = CardHarness.World!;
        state.Behaviour = new OriginalBehaviour { FixPartyItemsAddedTwice = fixedRules, FixKeepItemsOffByOne = fixedRules };
        foreach (var member in state.Party.Slots)
        {
            member.Pack.Clear();
            Array.Clear(member.Saints.Bytes);
        }
        return state;
    }

    private static int[] Present(GameState s) => [.. CardWho.PresentMembers(s)];

    private static int Carried(GameState s, int member, int code) => Inventory.Count(s, member, code);

    /// <summary>Fills a member's pack with 64 stacks of rope of different qualities, so nothing joins them.</summary>
    private static void Fill(GameState s, int member)
    {
        var d = s.Item(Rope);
        for (var q = 1; q <= Inventory.MaxStacks; q++)
        {
            s.Party.Slots[member].Pack.Add(new ItemStack(Rope, d.Type, q, 1, d.Weight));
        }
    }

    [Fact]
    public void GiveItemGivesTheGamesItemToTheLeaderAndNamesIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var card = Card("""{ "id": "p", "text": "A gift: $ItemName.", "do": { "giveItem": "item:58", "count": 3, "quality": 30 }, "next": 2 }""");
        var state = Game();
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(0));
        Assert.Equal(2, card.Run(context));
        var leader = state.Party.LeaderIndex;
        Assert.Equal(3, Carried(state, leader, Candle));
        Assert.Equal(30, Inventory.BestQuality(state, leader, Candle));
        Assert.Equal(Candle, context.Variables.Item);
        // the item's own quality when the mod names none
        var plain = Game();
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58" }, "next": 2 }"""), plain);
        Assert.Equal(plain.Item(Candle).Quality, Inventory.BestQuality(plain, plain.Party.LeaderIndex, Candle));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GiveItemToThePartyGivesEachPresentMemberOneWithEitherPreset(bool fixedRules)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(fixedRules);
        // one member already carries a candle: the gift joins it, once (the mod gives member by member, never the game's -2)
        var first = Present(state)[0];
        state.Party.Slots[first].Pack.Add(new ItemStack(Candle, state.Item(Candle).Type, state.Item(Candle).Quality, 1, state.Item(Candle).Weight));
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "to": "party" }, "next": 2 }"""), state);
        Assert.Equal(2, Carried(state, first, Candle));
        Assert.All(Present(state).Skip(1), m => Assert.Equal(1, Carried(state, m, Candle)));
    }

    [Fact]
    public void AFullPackPassesTheItemToTheNextMemberWithRoom()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var leader = state.Party.LeaderIndex;
        Fill(state, leader);
        var (next, screen) = CardHarness.Run(Card("""
            { "id": "p", "text": "x", "do": { "giveItem": "item:58" }, "next": 2, "ifNoRoom": "full" },
            { "id": "full", "text": "no room", "next": 3 }
            """), state);
        Assert.Equal(2, next);
        Assert.Equal(0, Carried(state, leader, Candle));
        var other = Present(state).First(m => m != leader);
        Assert.Equal(1, Carried(state, other, Candle));
        Assert.DoesNotContain("text 1", screen.Log);
    }

    [Fact]
    public void WhenNobodyHasRoomTheItemIsNotGivenAndIfNoRoomLeadsOn()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        foreach (var member in Present(state))
        {
            Fill(state, member);
        }
        var (next, screen) = CardHarness.Run(Card("""
            { "id": "p", "text": "Take it?", "options": [
                { "text": "yes", "do": { "groschen": 1, "giveItem": "item:58" }, "next": 2, "ifNoRoom": "full" } ] },
            { "id": "full", "text": "no room", "next": 3 }
            """), state);
        Assert.Equal(3, next);
        Assert.Contains("text 1", screen.Log);
        Assert.All(Present(state), m => Assert.Equal(0, Carried(state, m, Candle)));
        Assert.All(Present(state), m => Assert.Equal(Inventory.MaxStacks, state.Party.Slots[m].Pack.Stacks));
        // without an ifNoRoom the card goes on as written
        var (plainNext, _) = CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58" }, "next": 2 }"""), state);
        Assert.Equal(2, plainNext);
    }

    [Fact]
    public void TakeItemTakesWhatIsCarriedAndNothingMore()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var members = Present(state);
        var second = members[1];
        var d = state.Item(Candle);
        state.Party.Slots[second].Pack.Add(new ItemStack(Candle, d.Type, d.Quality, 2, d.Weight));
        // the leader carries none: nothing is taken from him, and the card goes on
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "takeItem": "item:58" }, "next": 2 }"""), state);
        Assert.Equal(2, Carried(state, second, Candle));
        // from anyone: the member who has them, up to the count
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "takeItem": "item:58", "count": 5, "from": "anyone" }, "next": 2 }"""), state);
        Assert.Equal(0, Carried(state, second, Candle));
        // by the member's number (the party's order, from 1)
        state.Party.Slots[second].Pack.Add(new ItemStack(Candle, d.Type, d.Quality, 2, d.Weight));
        CardHarness.Run(Card($$"""{ "id": "p", "text": "x", "do": { "takeItem": "item:58", "from": {{second + 1}} }, "next": 2 }"""), state);
        Assert.Equal(1, Carried(state, second, Candle));
    }

    [Fact]
    public void AnAbsentMemberGetsNothingAndPassesNoTest()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var absent = Enumerable.Range(0, Party.MaxMembers).FirstOrDefault(i => state.Party.OccupiedSlot(i) is null, -1);
        if (absent < 0)
        {
            state.Party.Slots[^1].Status = CharacterStatus.Empty;
            absent = state.Party.Slots.Count - 1;
        }
        var card = Card($$"""
            { "id": "p", "text": "x", "do": { "giveItem": "item:58", "to": {{absent + 1}} }, "next": "q" },
            { "id": "q", "if": { "has": "item:58", "who": {{absent + 1}} }, "next": 3, "otherwise": 2 }
            """);
        var (next, _) = CardHarness.Run(card, state);
        Assert.Equal(2, next);
        Assert.All(Enumerable.Range(0, state.Party.Slots.Count), m => Assert.Equal(0, Carried(state, m, Candle)));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(2, 0, true)]
    [InlineData(3, 0, false)]
    [InlineData(1, 30, true)]
    [InlineData(1, 31, false)]
    public void HasCountAndQualityAskWhatIsCarried(int count, int quality, bool holds)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var d = state.Item(Candle);
        var leader = state.Party.Slots[state.Party.LeaderIndex];
        leader.Pack.Add(new ItemStack(Candle, d.Type, 10, 1, d.Weight));
        leader.Pack.Add(new ItemStack(Candle, d.Type, 30, 1, d.Weight));
        var asked = $"\"has\": \"item:58\", \"count\": {count}" + (quality > 0 ? $", \"quality\": {quality}" : "");
        var (next, _) = CardHarness.Run(Card($$"""{ "id": "q", "if": { {{asked}} }, "next": 3, "otherwise": 2 }"""), state);
        Assert.Equal(holds ? 3 : 2, next);
    }

    [Fact]
    public void AnOptionWhoseTestFailsIsLeftOutAndOneWithoutMoneyIsGreyed()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        state.Party.Purse = Core.Economy.Money.Zero;
        var card = Card("""
            { "id": "p", "text": "Choose", "options": [
                { "text": "pay", "if": { "groschen": 1 }, "next": 2 },
                { "text": "light", "if": { "has": "item:58", "who": "anyone" }, "next": 2 },
                { "text": "go", "next": 2 } ] }
            """);
        var (_, screen) = CardHarness.Run(card, state);
        Assert.Equal([OptionState.Shown, OptionState.Hidden, OptionState.Enabled], screen.LastOptions);
        var member = Present(state)[^1];
        state.Party.Slots[member].Pack.Add(new ItemStack(Candle, 0, 10, 1, 1));
        var (_, after) = CardHarness.Run(card, state);
        Assert.Equal([OptionState.Shown, OptionState.Enabled, OptionState.Enabled], after.LastOptions);
    }

    [Fact]
    public void TeachSaintTeachesTheLeaderAndKnowsAndNotAskIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var card = Card("""
            { "id": "q", "if": { "not": { "knows": "saint:22" } }, "next": "teach", "otherwise": 3 },
            { "id": "teach", "text": "x", "do": { "teachSaint": "saint:22" }, "next": 2 }
            """);
        // with the Fixed rules and without: the mod passes the leader's slot, never the game's -1 that teaches nobody
        foreach (var fixedRules in new[] { false, true })
        {
            var state = Game();
            state.Behaviour.FixSaintLearnedByLeader = fixedRules;
            var (first, _) = CardHarness.Run(card, state);
            Assert.Equal(2, first);
            Assert.True(Saints.Knows(state, state.Party.LeaderIndex, Christopher));
            Assert.All(Present(state).Where(m => m != state.Party.LeaderIndex), m => Assert.False(Saints.Knows(state, m, Christopher)));
            var (second, _) = CardHarness.Run(card, state);
            Assert.Equal(3, second);
        }
        var party = Game();
        CardHarness.Run(Card("""{ "id": "teach", "text": "x", "do": { "teachSaint": "saint:22", "to": "party" }, "next": 2 }"""), party);
        Assert.All(Present(party), m => Assert.True(Saints.Knows(party, m, Christopher)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoseAndKeepRunTheGamesRulesUnderEitherPreset(bool fixedRules)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // keepItems 100: the game's own rule; with the original's off-by-one a stack can still go, Fixed keeps them all
        var state = Game(fixedRules);
        var leader = state.Party.LeaderIndex;
        var d = state.Item(Rope);
        for (var q = 1; q <= 5; q++)
        {
            state.Party.Slots[leader].Pack.Add(new ItemStack(Rope, d.Type, q, 1, d.Weight));
        }
        var game = Game(fixedRules);
        for (var q = 1; q <= 5; q++)
        {
            game.Party.Slots[leader].Pack.Add(new ItemStack(Rope, d.Type, q, 1, d.Weight));
        }
        game.Random.Seed(7);
        state.Random.Seed(7);
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "keepItems": "leader", "percent": 60 }, "next": 2 }"""), state);
        Inventory.KeepEach(game, leader, 60);
        Assert.Equal(game.Party.Slots[leader].Pack.Select(s => s.Quality), state.Party.Slots[leader].Pack.Select(s => s.Quality));

        // loseItems party: the game's whole-party rule, which also empties the purse
        var losing = Game(fixedRules);
        losing.Party.Purse = Core.Economy.Money.From(3, 0, 0);
        losing.Party.Slots[leader].Pack.Add(new ItemStack(Rope, d.Type, 10, 5, 3));
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "loseItems": "party" }, "next": 2 }"""), losing);
        Assert.Equal(Core.Economy.Money.Zero, losing.Party.Purse);
        Assert.Equal(0, Carried(losing, leader, Rope));
        // loseItems leader keeps the purse
        var one = Game(fixedRules);
        one.Party.Purse = Core.Economy.Money.From(3, 0, 0);
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": { "loseItems": "leader" }, "next": 2 }"""), one);
        Assert.Equal(Core.Economy.Money.From(3, 0, 0), one.Party.Purse);
    }

    [Fact]
    public void ADoListRunsInItsOrder()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var leader = state.Party.LeaderIndex;
        // given, then taken: none left; the other way round: one left
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": [ { "giveItem": "item:58" }, { "takeItem": "item:58" }, { "hours": 1 } ], "next": 2 }"""), state);
        Assert.Equal(0, Carried(state, leader, Candle));
        CardHarness.Run(Card("""{ "id": "p", "text": "x", "do": [ { "takeItem": "item:58" }, { "giveItem": "item:58" } ], "next": 2 }"""), state);
        Assert.Equal(1, Carried(state, leader, Candle));
    }

    [Theory]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:200" }, "next": 2 }""", "\"giveItem\" must be one of the game's items by its id, \"item:0\" to \"item:199\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "candle" }, "next": 2 }""", "\"giveItem\" must be one of the game's items")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:058" }, "next": 2 }""", "\"giveItem\" must be one of the game's items")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "count": 0 }, "next": 2 }""", "\"count\" must be a whole number from 1 to 255")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "count": 256 }, "next": 2 }""", "\"count\" must be a whole number from 1 to 255")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "quality": 0 }, "next": 2 }""", "\"quality\" must be a whole number from 1 to 99")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "quality": 100 }, "next": 2 }""", "\"quality\" must be a whole number from 1 to 99")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "to": "anyone" }, "next": 2 }""", "\"to\" must be \"leader\", \"party\", a member's number 1 to 5")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "to": 6 }, "next": 2 }""", "\"to\" must be")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "takeItem": "item:58", "from": "party" }, "next": 2 }""", "\"from\" must be \"leader\", \"anyone\", a member's number 1 to 5")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "teachSaint": "saint:136" }, "next": 2 }""", "\"teachSaint\" must be one of the game's saints by its id, \"saint:0\" to \"saint:135\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "keepItems": "party" }, "next": 2 }""", "needs \"percent\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "takeItem": "item:58" }, "next": 2 }""", "for more, make \"do\" a list")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "count": 2 }, "next": 2 }""", "\"count\" goes with \"giveItem\" or \"takeItem\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": [], "next": 2 }""", "a \"do\" list holds 1 to 20 objects")]
    [InlineData("""{ "id": "p", "text": "x", "next": 2, "ifNoRoom": 3 }""", "\"ifNoRoom\" goes with a \"giveItem\"")]
    [InlineData("""{ "id": "q", "if": { "fame": 3 }, "next": 2, "otherwise": 3 }""", "not \"fame\"")]
    [InlineData("""{ "id": "q", "if": { "count": 3 }, "next": 2, "otherwise": 3 }""", "\"count\" and \"quality\" go with \"has\"")]
    [InlineData("""{ "id": "q", "if": { "has": "item:58", "who": "party" }, "next": 2, "otherwise": 3 }""", "\"who\" must be \"leader\", \"anyone\", a member's number 1 to 5")]
    [InlineData("""{ "id": "q", "if": { "not": { "not": { "knows": "saint:1" } } }, "next": 2, "otherwise": 3 }""", "\"not\" holds one test")]
    [InlineData("""{ "id": "q", "if": {}, "next": 2, "otherwise": 3 }""", "or a test (has, knows, state, not)")]
    [InlineData("""{ "id": "q", "if": { "has": "item:58" }, "text": "x", "next": 2, "otherwise": 3 }""", "an \"if\" page has no text")]
    [InlineData("""{ "id": "q", "if": { "has": "item:58" }, "next": 2 }""", "needs \"otherwise\"")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": { "has": "item:58" }, "next": 2 } ] }""", "at least one option must have no \"if\"")]
    public void WhatTheGameCannotPlayIsAProblemNamingTheModAndTheField(string page, string problem)
    {
        var lines = new List<string>();
        var set = ModSet.Load([new ModManifest("x", "test-mod", ModJson(page), null)], lines.Add);
        Assert.False(set.Cards.HasModCards);
        Assert.Contains(lines, l => l.StartsWith("test-mod: card 366", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal));
        Assert.Contains(lines, l => l.Contains("is not played"));
    }

    [Fact]
    public void EveryTextGetsAKeyFromThePageId()
    {
        var mod = ModFolder.Parse("x", "test-mod", ModJson("""
            { "id": "start", "text": "Hello", "options": [ { "text": "a", "next": "end" }, { "text": "b", "next": 2 } ] },
            { "id": "branch", "chance": 50, "next": 2, "otherwise": "end" },
            { "id": "end", "text": "Bye", "next": 2 }
            """));
        Assert.Empty(mod.Problems);
        var keys = mod.Cards[0].Texts.TextKeys!;
        Assert.Equal(["mod:test-mod/card-366-start", "mod:test-mod/card-366-start-option-1", "mod:test-mod/card-366-start-option-2"], keys[0]);
        Assert.Equal(["mod:test-mod/card-366-end"], keys[1]);
        Assert.Equal("test-mod", ModTextKeys.ModOf(keys[1][0]));
        Assert.Null(ModTextKeys.ModOf("msg:$CityG01#0"));
        Assert.True(ModTextKeys.CanBeTranslated("test-mod", "end"));
        Assert.False(ModTextKeys.CanBeTranslated("test-mod", "the end"));
    }
}
