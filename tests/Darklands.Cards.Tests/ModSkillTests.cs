using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod card's skill tests, expressions, skills and standing (release 1.3, V2 + V3; docs/MODS.md "Skill tests", "Expressions",
/// "Skills, wounds and time", "Standing and fame"): a test picks its member by the game's party queries, rolls as the game's cards
/// roll (1..99, a roll of at most the chance passes) and practises its skill; Shift shows the chance and draws nothing; each effect
/// runs the game's own rule; the load refuses what it cannot play, naming the mod and the field.
/// </summary>
public sealed class ModSkillTests
{
    private const int Religion = (int)Skill.Religion;

    /// <summary>A mod of one new card 366 (saved as 2) with these pages.</summary>
    private static string ModJson(string pages) => $$"""{ "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""";

    private static DataCard Card(string pages)
    {
        var set = ModSet.Load([new ModManifest("x", "test-mod", ModJson(pages), null)]);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        return (DataCard)set.Cards.Find(366)!;
    }

    /// <summary>A Quickstart game at Thorn (a city) whose able members have Religion 10, 20, 30 … in party order.</summary>
    private static GameState Game()
    {
        var state = CardHarness.NewGame(location: 3);
        state.Data = CardHarness.World!;
        var k = 0;
        foreach (var member in state.Party.Slots)
        {
            member.Skills[Religion] = 10 * ++k;
        }
        return state;
    }

    /// <summary>Runs <paramref name="card"/> with every card roll seen as <paramref name="roll"/> (the draw is still made).</summary>
    private static (int Next, ScriptedScreen Screen, CardContext Context) Run(DataCard card, GameState state, int roll, int option = -1)
    {
        var screen = new ScriptedScreen(option);
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames, Rolls = (_, _) => roll };
        state.CurrentCard = card.Number;
        return (card.Run(context), screen, context);
    }

    private static int BestAtReligion(GameState s) =>
        Enumerable.Range(0, s.Party.Slots.Count).Where(i => s.Party.Slots[i].Status == CharacterStatus.Able)
            .OrderByDescending(i => s.Party.Slots[i].Skills[Religion]).ThenBy(i => i).First();

    [Theory]
    [InlineData(40, 40, 2)] // a roll of at most the chance passes: 40 passes with 40 (41 in 100)
    [InlineData(41, 40, 3)]
    public void ATestPassesWhenTheRollIsAtMostTheChanceAsTheGamesCardsRoll(int roll, int chance, int expected)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var card = Card($$"""{ "id": "t", "test": { "skill": "Religion", "chance": {{chance}}, "practice": false }, "next": 2, "otherwise": 3 }""");
        Assert.Equal(expected, Run(card, Game(), roll).Next);
    }

    [Theory]
    [InlineData("-50", 1, 2)] // kept at 1: a roll of 1 passes, 2 fails
    [InlineData("-50", 2, 3)]
    [InlineData("500", 99, 2)] // kept at 99: every roll 0..99 passes
    public void TheChanceIsKeptIn1To99(string chance, int roll, int expected)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var card = Card($$"""{ "id": "t", "test": { "skill": "Religion", "chance": "{{chance}}", "practice": false }, "next": 2, "otherwise": 3 }""");
        Assert.Equal(expected, Run(card, Game(), roll).Next);
    }

    [Fact]
    public void BestPicksTheAbleMemberBestAtItWhoBecomesChosenAndTheDefaultChanceIsTheSkill()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var best = BestAtReligion(state);
        var value = state.Party.Slots[best].Skills[Religion];
        var card = Card("""{ "id": "t", "test": { "skill": "Religion", "practice": false }, "next": 2, "otherwise": 3 }""");
        var (pass, _, context) = Run(card, state, value);
        Assert.Equal(2, pass);
        Assert.Equal(best, context.Variables.Chosen[0]);
        Assert.Equal(3, Run(card, Game(), value + 1).Next);
    }

    [Fact]
    public void WorstAndTiesFollowTheGamesQueries()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        foreach (var member in state.Party.Slots)
        {
            member.Skills[Religion] = 25;
        }
        var first = Enumerable.Range(0, state.Party.Slots.Count).First(i => state.Party.Slots[i].Status == CharacterStatus.Able);
        var (_, _, context) = Run(Card("""{ "id": "t", "test": { "skill": "Religion", "who": "worst", "practice": false }, "next": 2, "otherwise": 3 }"""), state, 0);
        Assert.Equal(first, context.Variables.Chosen[0]);
        // every able member at 0: "best" still finds the first able member (the game's query would keep a stale finding)
        foreach (var member in state.Party.Slots)
        {
            member.Skills[Religion] = 0;
        }
        state.Party.Last.Member = 4;
        (_, _, context) = Run(Card("""{ "id": "t", "test": { "skill": "Religion", "practice": false }, "next": 2, "otherwise": 3 }"""), state, 0);
        Assert.Equal(first, context.Variables.Chosen[0]);
    }

    [Fact]
    public void WithNobodyAbleATestFailsWithoutARoll()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        foreach (var member in state.Party.Slots.Where(m => m.OccupiesSlot))
        {
            member.Status = CharacterStatus.Unconscious;
        }
        var drawn = 0;
        var screen = new ScriptedScreen(-1);
        var context = new CardContext(state, CardHarness.World!, screen) { Rolls = (_, d) => { drawn++; return 0; } };
        var card = Card("""{ "id": "t", "test": { "skill": "Religion" }, "next": 2, "otherwise": 3 }""");
        Assert.Equal(3, card.Run(context));
        Assert.Equal(0, drawn);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATestPractisesItsSkillUnlessPracticeIsFalse(bool practises)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // the same seed with and without practice: practice draws its own numbers (the game's exercise-skill), so the generator moves on
        var with = Game();
        var without = Game();
        with.Random.Seed(7);
        without.Random.Seed(7);
        var json = practises ? "" : ", \"practice\": false";
        Run(Card($$"""{ "id": "t", "test": { "skill": "Religion"{{json}} }, "next": 2, "otherwise": 3 }"""), with, 0);
        Run(Card("""{ "id": "t", "test": { "skill": "Religion", "practice": false }, "next": 2, "otherwise": 3 }"""), without, 0);
        Assert.Equal(practises, with.Random.NextRaw() != without.Random.NextRaw());
    }

    [Fact]
    public void ShiftShowsTheChanceForTheMemberAndDrawsNothing()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var best = BestAtReligion(state);
        var card = Card("""
            { "id": "p", "text": "x", "options": [
              { "text": "pray", "test": { "skill": "Religion", "chance": "skill(chosen, Religion) + 15", "practice": false }, "next": 2, "otherwise": 3 },
              { "text": "leave", "next": 4 } ] }
            """);
        var drawn = 0;
        var screen = new ScriptedScreen(1);
        var context = new CardContext(state, CardHarness.World!, screen) { Rolls = (_, d) => { drawn++; return d; } };
        Assert.Equal(4, card.Run(context));
        Assert.Equal(0, drawn);
        // the hint of line 1 ("pray") for the leaving run's menu: ask it directly
        var hint = card.Pages[0].Options[0].Test!.Hint(context);
        Assert.Equal(Math.Min(99, state.Party.Slots[best].Skills[Religion] + 15), hint.Chance);
        Assert.Equal(best, hint.Member);
        Assert.Equal(0, drawn);
        Assert.NotNull(screen.LastHint);
    }

    [Fact]
    public void ExpressionsReadTheGameAndAFalseIfHidesTheOption()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        state.Party.Fame = 120;
        var card = Card("""
            { "id": "p", "text": "x", "options": [
              { "text": "famous", "if": "fame >= 100 and maxSkill(Religion) > 20", "next": 2 },
              { "text": "unknown", "if": "not (fame >= 100)", "next": 3 },
              { "text": "pious", "if": "skill(best(Religion), Religion) == maxSkill(Religion) and size >= 1 and min(3, 4) * 2 - 6 / 4 % 2 == 5", "next": 4 },
              { "text": "leave", "next": 5 } ] }
            """);
        var (_, screen, _) = Run(card, state, 0);
        Assert.Equal([OptionState.Enabled, OptionState.Hidden, OptionState.Enabled, OptionState.Enabled], screen.FirstOptions);
    }

    [Fact]
    public void SkillsAttributesWoundsHealingAndTimeRunTheGamesRules()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var leader = state.Party.LeaderIndex;
        var before = state.Party.Slots[leader].Skills[Religion];
        Run(Card("""
            { "id": "p", "text": "x", "do": [
              { "addSkill": "Religion", "by": 2 },
              { "addAttribute": "DivineFavor", "by": -1, "to": "leader" },
              { "injure": "leader", "strength": 1, "endurance": 2 },
              { "heal": "party", "attribute": "Endurance", "percent": 100 },
              { "until": 6 } ], "next": 2 }
            """), state, 0);
        Assert.Equal(before + 2, state.Party.Slots[leader].Skills[Religion]);
        Assert.Equal(6, state.Date.Hour);
        // healed in full after the wound
        Assert.Equal(MemberRules.AttributeMaximum(state, leader, (int)Core.Characters.Attribute.Endurance), MemberRules.Attribute(state, leader, (int)Core.Characters.Attribute.Endurance));
        var day = state.Date.DayOfYear;
        Run(Card("""{ "id": "p", "text": "x", "do": { "days": 2 }, "next": 2 }"""), state, 0);
        Assert.Equal((day + 2) % 365, state.Date.DayOfYear % 365);
    }

    [Fact]
    public void ReputationChangesHereOrOnTheRoadAtTheNearestCity()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        state.Locations[3].Reputation = 0;
        // the game's change: with chance 100 - |0| it moves by 1 + rnd(2): a roll is drawn for the chance, then one for the size
        Run(Card("""{ "id": "p", "text": "x", "do": { "reputation": [2, 2] }, "next": 2 }"""), state, 0);
        Assert.InRange(state.Locations[3].Reputation, 2, 3);
        // on the road: the nearest city, never the open country's -1
        var road = Game();
        road.CurrentLocation = GameState.Wilderness;
        var nearest = LocationRules.NearestCity(road, road.MapPosition.X, road.MapPosition.Y);
        road.Locations[nearest].Reputation = 0;
        Run(Card("""{ "id": "p", "text": "x", "do": { "reputation": [-5, -5] }, "next": 2 }"""), road, 0);
        Assert.InRange(road.Locations[nearest].Reputation, -6, -5);
        // a named city
        var named = Game();
        named.Locations[7].Reputation = 0;
        Run(Card("""{ "id": "p", "text": "x", "do": { "reputation": [1, 1], "at": "city:7" }, "next": 2 }"""), named, 0);
        Assert.InRange(named.Locations[7].Reputation, 1, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FameGainsAndLossesFollowTheGamesRulesAndThePreset(bool fixedRules)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        state.Behaviour = new OriginalBehaviour { FixFameCost = fixedRules };
        state.Party.Fame = 100;
        Run(Card("""{ "id": "p", "text": "x", "do": { "fame": 2 }, "next": 2 }"""), state, 0);
        var gained = state.Party.Fame;
        Assert.Equal(100 + Practice.GiveReward(Game(), 2) - Game().Party.Fame, gained);
        Run(Card("""{ "id": "p", "text": "x", "do": { "fame": -2 }, "next": 2 }"""), state, 0);
        // a cost of size 2 is 2 fame: Fixed takes it off; Original stores cost - fame, the original's bug (FixFameCost)
        Assert.Equal(fixedRules ? gained - 2 : 2 - gained, state.Party.Fame);
    }

    [Fact]
    public void ChosenNamesTheMemberTestedInLaterActions()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var best = BestAtReligion(state);
        var before = state.Party.Slots[best].Skills[(int)Skill.Healing];
        Run(Card("""
            { "id": "t", "test": { "skill": "Religion", "chance": 99, "practice": false }, "next": "p", "otherwise": "p" },
            { "id": "p", "text": "x", "do": { "addSkill": "Healing", "by": 1, "to": "chosen" }, "next": 2 }
            """), state, 0);
        Assert.Equal(before + 1, state.Party.Slots[best].Skills[(int)Skill.Healing]);
    }

    [Theory]
    [InlineData("""{ "id": "t", "test": { "skill": "Prayer" }, "next": 2, "otherwise": 3 }""", "\"skill\" must be one of the game's skills")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion", "attribute": "Agility" }, "next": 2, "otherwise": 3 }""", "names one \"skill\" or one \"attribute\"")]
    [InlineData("""{ "id": "t", "test": { "attribute": "Agility", "practice": true }, "next": 2, "otherwise": 3 }""", "\"practice\" goes with a skill")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion", "chance": 0 }, "next": 2, "otherwise": 3 }""", "\"chance\" must be a whole number from 1 to 99, or an expression")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion", "chance": "skill(leader, Religion) >= 3" }, "next": 2, "otherwise": 3 }""", "this must give a number")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion", "who": "party" }, "next": 2, "otherwise": 3 }""", "\"who\" must be")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion", "luck": 3 }, "next": 2, "otherwise": 3 }""", "knows skill, attribute, who, chance and practice, not \"luck\"")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion" }, "next": 2 }""", "needs \"otherwise\"")]
    [InlineData("""{ "id": "t", "test": { "skill": "Religion" }, "text": "x", "next": 2, "otherwise": 3 }""", "a test page has no text")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "next": 2, "otherwise": 3 } ] }""", "\"otherwise\" goes with a \"test\"")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "fame +", "next": 2 }, { "text": "b", "next": 2 } ] }""", "at column 7: the expression ends too soon")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "fame", "next": 2 }, { "text": "b", "next": 2 } ] }""", "this must say yes or no")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "luck > 3", "next": 2 }, { "text": "b", "next": 2 } ] }""", "\"luck\" is not a name an expression knows")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "skill(leader, Prayer) > 3", "next": 2 }, { "text": "b", "next": 2 } ] }""", "\"Prayer\" is not a skill")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "skill(leader) > 3", "next": 2 }, { "text": "b", "next": 2 } ] }""", "a \",\" and another value are missing")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "fame > 3 and 4", "next": 2 }, { "text": "b", "next": 2 } ] }""", "\"and\" joins yes/no values")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "has(anyone, item:200)", "next": 2 }, { "text": "b", "next": 2 } ] }""", "item:0 to item:199")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "skill(member(6), Religion) > 1", "next": 2 }, { "text": "b", "next": 2 } ] }""", "member(n) takes a member's number, 1 to 5")]
    [InlineData("""{ "id": "p", "text": "x", "options": [ { "text": "a", "if": "skill(chosen, Religion) > 3", "next": 2 }, { "text": "b", "next": 2 } ] }""", "\"chosen\" is the member a test, best or worst picked, and this card picks nobody")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "addSkill": "Religion" }, "next": 2 }""", "\"addSkill\" needs \"by\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "addSkill": "Religion", "by": 0 }, "next": 2 }""", "\"by\" must not be 0")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "addAttribute": "Luck", "by": 1 }, "next": 2 }""", "must be one of the game's attributes")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "heal": "party" }, "next": 2 }""", "\"heal\" needs \"percent\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "days": 31 }, "next": 2 }""", "\"days\" must be a whole number of days from 1 to 30")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "until": 24 }, "next": 2 }""", "\"until\" must be an hour from 0 to 23")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "reputation": [3, 1] }, "next": 2 }""", "the smaller first")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "reputation": [1, -3] }, "next": 2 }""", "of the same sign")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "reputation": [1, 51] }, "next": 2 }""", "at most 50")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "reputation": [1, 2], "at": "city:92" }, "next": 2 }""", "\"city:0\" to \"city:91\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "fame": 6 }, "next": 2 }""", "\"fame\" must be a prize size from 1 to 5")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "fame": -5 }, "next": 2 }""", "or a cost from -1 to -4")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "giveItem": "item:58", "to": "best:Luck" }, "next": 2 }""", "\"to\" must be")]
    public void WhatTheGameCannotPlayIsAProblemNamingTheModAndTheField(string page, string problem)
    {
        var lines = new List<string>();
        var set = ModSet.Load([new ModManifest("x", "test-mod", ModJson(page), null)], lines.Add);
        Assert.False(set.Cards.HasModCards);
        Assert.Contains(lines, l => l.StartsWith("test-mod: card 366", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("1 + 2 * 3", 7)]
    [InlineData("(1 + 2) * 3", 9)]
    [InlineData("7 / 2", 3)]
    [InlineData("-7 / 2", -3)]
    [InlineData("7 % 0", 0)]
    [InlineData("5 / 0", 0)]
    [InlineData("clamp(1, 99, 150)", 99)]
    [InlineData("abs(-4) - max(2, 3)", 1)]
    [InlineData("--3", 3)]
    public void TheArithmeticIsWholeNumbers(string text, int value)
    {
        var expression = CardExpression.Parse(text, condition: false, out var problem);
        Assert.Null(problem);
        Assert.Equal(value, expression!.Number(null!));
    }

    [Fact]
    public void AnExpressionHasAtMost200CharactersAnd64Parts()
    {
        Assert.Null(CardExpression.Parse(new string(' ', 195) + "1 + 1 + 1", false, out var tooLong));
        Assert.Contains("at most 200 characters", tooLong);
        Assert.Null(CardExpression.Parse(string.Join(" + ", Enumerable.Repeat("1", 40)), false, out var tooMany));
        Assert.Contains("at most 64 parts", tooMany);
    }
}
