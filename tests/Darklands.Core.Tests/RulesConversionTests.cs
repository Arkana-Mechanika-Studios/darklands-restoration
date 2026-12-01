using Darklands.Core.Events;
using Darklands.Core.Rules;

namespace Darklands.Core.Tests;

/// <summary>
/// Switching a game being played from one set of rules to another (RulesConversion): every direction, the hand-set switches carried across,
/// each of the three clean-ups when its switch turns on (and only then), and Original play left as it was.
/// </summary>
public sealed class RulesConversionTests
{
    private static GameState Game(RulePreset preset)
    {
        var state = TestGame.Create();
        state.Roster.Reset(state.Party);
        state.Behaviour = OriginalBehaviour.Of(preset);
        return state;
    }

    // a whole-party skill boost (kind 0x49, owner -2), as the original path leaves it running; and one of a member, which stays
    private static (int Party, int Member, int Attribute) Boosts(GameState state) =>
        (state.Events.Create(-2, 5, 0, EventKinds.SkillBoost, 1, 10, 0, 24, 0, 0),
         state.Events.Create(0, 5, 0, EventKinds.SkillBoost, 1, 10, 0, 24, 0, 0),
         state.Events.Create(-2, 5, 0, EventKinds.AttributeBoost, 1, 10, 0, 24, 0, 0));

    [Theory]
    [InlineData(RulePreset.Original, RulePreset.Fixed)]
    [InlineData(RulePreset.Original, RulePreset.Restored)]
    [InlineData(RulePreset.Fixed, RulePreset.Restored)]
    [InlineData(RulePreset.Fixed, RulePreset.Original)]
    [InlineData(RulePreset.Restored, RulePreset.Fixed)]
    [InlineData(RulePreset.Restored, RulePreset.Original)]
    public void EveryDirectionGivesTheTargetsRules(RulePreset from, RulePreset to)
    {
        var state = Game(from);
        var before = state.Behaviour;
        var result = RulesConversion.Convert(state, to);
        Assert.Same(state.Behaviour, result.Rules);
        Assert.NotSame(before, state.Behaviour);
        Assert.Equal(to, state.Behaviour.Preset);
        Assert.True(state.Behaviour.SameFlags(OriginalBehaviour.Of(to)));
        Assert.Empty(state.Behaviour.Differences());
    }

    [Fact]
    public void TheOldRulesObjectIsReplacedNotChanged()
    {
        var state = Game(RulePreset.Original);
        var before = state.Behaviour;
        RulesConversion.Convert(state, RulePreset.Fixed);
        Assert.True(before.SameFlags(OriginalBehaviour.Of(RulePreset.Original)));
    }

    [Fact]
    public void SwitchesSetByHandSurviveTheChange()
    {
        var state = Game(RulePreset.Fixed);
        // one fix of Fixed turned off, one switch no preset turns on turned on, by hand
        state.Behaviour.Set("fix.fame.cost-formula", false);
        state.Behaviour.Set("restore.travel.hussite-road-encounter", true);
        var target = RulesConversion.Convert(state, RulePreset.Restored).Rules;
        Assert.Equal(RulePreset.Restored, target.Preset);
        Assert.False(target.IsOn("fix.fame.cost-formula"));
        Assert.True(target.IsOn("restore.travel.hussite-road-encounter"));
        Assert.True(target.IsOn("fix.battle.seed-added-twice"));
        Assert.Equal(2, target.Differences().Count);
    }

    [Fact]
    public void RunningWholePartySkillBoostsBecomePermanentWhenTheirFixTurnsOn()
    {
        var state = Game(RulePreset.Original);
        var (party, member, attribute) = Boosts(state);
        var result = RulesConversion.Convert(state, RulePreset.Fixed);
        Assert.Equal(1, result.SkillBoostsMadePermanent);
        Assert.Null(state.Events[party]);
        Assert.NotNull(state.Events[member]);
        Assert.NotNull(state.Events[attribute]);
    }

    [Fact]
    public void TheBoostsAreLeftAloneWhenTheFixWasAlreadyOnOrIsTurnedOff()
    {
        var fixedGame = Game(RulePreset.Fixed);
        var (party, _, _) = Boosts(fixedGame);
        Assert.Equal(0, RulesConversion.Convert(fixedGame, RulePreset.Restored).SkillBoostsMadePermanent);
        Assert.NotNull(fixedGame.Events[party]);
        Assert.Equal(0, RulesConversion.Convert(fixedGame, RulePreset.Original).SkillBoostsMadePermanent);
        Assert.NotNull(fixedGame.Events[party]);
    }

    [Fact]
    public void APackCountOfMinusOneBecomesZeroForTheMembersTheRosterAndTheStoredRecords()
    {
        var state = Game(RulePreset.Original);
        state.Party.Slots[0].Pack.Stacks = -1;
        state.Party.Slots[1].Pack.Stacks = 3;
        state.Roster.Characters[2].Pack.Stacks = -1;
        var stored = state.Roster.Characters[3].Copy();
        stored.Pack.Stacks = -1;
        state.Roster.KeepStored(state.Roster.Characters[3], stored);
        var result = RulesConversion.Convert(state, RulePreset.Fixed);
        Assert.Equal(0, state.Party.Slots[0].Pack.Stacks);
        Assert.Equal(3, state.Party.Slots[1].Pack.Stacks);
        Assert.Equal(0, state.Roster.Characters[2].Pack.Stacks);
        Assert.Equal(0, stored.Pack.Stacks);
        Assert.True(result.PackCountsRepaired >= 3);
    }

    [Fact]
    public void APackCountOfMinusOneStaysWhereTheFixIsAlreadyOnOrNotTurnedOn()
    {
        var state = Game(RulePreset.Fixed);
        state.Party.Slots[0].Pack.Stacks = -1;
        Assert.Equal(0, RulesConversion.Convert(state, RulePreset.Restored).PackCountsRepaired);
        Assert.Equal(-1, state.Party.Slots[0].Pack.Stacks);
    }

    [Fact]
    public void TheBankStandingsStartAtZeroWhenAnOriginalGameConvertsAndNotOtherwise()
    {
        var original = Game(RulePreset.Original);
        (original.FuggerStanding, original.MediciStanding, original.HanseStanding) = (12, -3, 40);
        Assert.True(RulesConversion.Convert(original, RulePreset.Fixed).StandingsReset);
        Assert.Equal((0, 0, 0), (original.FuggerStanding, original.MediciStanding, original.HanseStanding));

        var fixedGame = Game(RulePreset.Fixed);
        (fixedGame.FuggerStanding, fixedGame.MediciStanding, fixedGame.HanseStanding) = (12, -3, 40);
        Assert.False(RulesConversion.Convert(fixedGame, RulePreset.Restored).StandingsReset);
        Assert.False(RulesConversion.Convert(fixedGame, RulePreset.Original).StandingsReset);
        Assert.Equal((12, -3, 40), (fixedGame.FuggerStanding, fixedGame.MediciStanding, fixedGame.HanseStanding));
    }

    [Fact]
    public void ConvertingToTheRulesAGamePlaysChangesNothingInIt()
    {
        var state = Game(RulePreset.Original);
        var (party, _, _) = Boosts(state);
        state.Party.Slots[0].Pack.Stacks = -1;
        (state.FuggerStanding, state.MediciStanding, state.HanseStanding) = (12, -3, 40);
        var result = RulesConversion.Convert(state, RulePreset.Original);
        Assert.Equal((0, 0, false), (result.SkillBoostsMadePermanent, result.PackCountsRepaired, result.StandingsReset));
        Assert.NotNull(state.Events[party]);
        Assert.Equal(-1, state.Party.Slots[0].Pack.Stacks);
        Assert.Equal((12, -3, 40), (state.FuggerStanding, state.MediciStanding, state.HanseStanding));
    }
}
