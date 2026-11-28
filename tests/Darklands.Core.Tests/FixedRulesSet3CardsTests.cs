using System.Reflection;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Generation;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Core.Tests;

/// <summary>
/// F-1 set 3 (the user's choices of 2026-11-27), the rules: the king's door list in the mine builder, the guild teachers' limit in the
/// camp, and the quests no longer taken for facts. Each test shows the original's behaviour with the flag off and the fixed one with it on.
/// </summary>
public sealed class FixedRulesSet3CardsTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>600 draws of the king's door (section 8 of a sort-0 mine) and the generator's state after them.</summary>
    private static (int[] Doors, uint State) KingsDoors(bool fixedGame)
    {
        var random = new MscRandom(5);
        var behaviour = new OriginalBehaviour { FixKingDoorRiddles = fixedGame };
        var context = new BattlefieldContext { Enemies = null!, Items = [], Tables = null!, Maps = null!, Random = random, Behaviour = behaviour };
        var mine = new MineBuilder(new GenerationState(context, new BattlefieldForces(null!, [], null!, random)));
        var itemOfGap = typeof(MineBuilder).GetMethod("ItemOfGap", Any)!;
        var doors = Enumerable.Range(0, 600).Select(_ => (int)itemOfGap.Invoke(mine, [0x0B, 8])!).ToArray();
        return (doors, random.State);
    }

    /// <summary>
    /// FixKingDoorRiddles (B-7ec55a): the king's door list holds 0xE0 twice and never 0xE1; fixed, the seventh entry is 0xE1 and every
    /// other draw is the same, with the generator in the same state afterwards (the draws are the original's).
    /// </summary>
    [Fact]
    public void TheKingsDoorListHoldsTheDoorTwiceOrTheMissingOne()
    {
        var (original, originalState) = KingsDoors(false);
        var (repaired, repairedState) = KingsDoors(true);
        Assert.DoesNotContain(0xE1, original);
        Assert.Contains(0xE1, repaired);
        Assert.Equal(originalState, repairedState);
        Assert.Equal(original.Length, repaired.Length);
        for (var i = 0; i < original.Length; i++)
        {
            Assert.True(original[i] == repaired[i] || (original[i] == 0xE0 && repaired[i] == 0xE1), $"draw {i}: {original[i]:X} / {repaired[i]:X}");
        }
        Assert.Equal(original.Count(d => d == 0xE0), repaired.Count(d => d == 0xE0) + repaired.Count(d => d == 0xE1));
        Assert.InRange(repaired.Count(d => d == 0xE1), 1, 599);
    }

    private static GameState CampWithTeacher(bool fixedGame, int mark, int ability, int skill = 3)
    {
        var s = TestGame.Create(location: 5);
        s.Behaviour.FixTeacherAbilityLimit = fixedGame;
        s.ClockSeed = null;
        s.Party.Purse = Money.From(5, 0, 0);
        var pupil = s.Party.Slot(0);
        pupil.Skills[skill] = 60;
        var slot = s.Events.Create(-2, 5, ability, EventKinds.Teacher, skill, 50, 0, 24 * 60, 0, 0);
        s.Events[slot]!.Data1 = mark;
        return s;
    }

    /// <summary>The skill after twenty days of training and the purse (the fee 50 pfennigs a day).</summary>
    private static (int Skill, Money Purse) Train(GameState s, int skill = 3)
    {
        var stay = new CampStay(s, CampPlace.Inn);
        for (var day = 0; day < 20; day++)
        {
            stay.TeacherList();
            stay.Train(0, []);
            stay.PassTheDay();
        }
        return (s.Party.Slot(0).Skills[skill], s.Party.Purse);
    }

    /// <summary>
    /// FixTeacherAbilityLimit (B-c0e7af): a pupil keeps gaining past a teacher's ability; fixed, at a guild's teacher (marked by the audience)
    /// he gains nothing at or above it and still pays the fee.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGuildTeachersPupilStopsAtTheAbilityOrKeepsGaining(bool fixedGame)
    {
        var s = CampWithTeacher(fixedGame, CampStay.GuildTeacherMark, ability: 50);
        var purse = s.Party.Purse;
        var (skill, after) = Train(s);
        if (fixedGame)
        {
            Assert.Equal(60, skill);
        }
        else
        {
            Assert.True(skill > 60, $"skill {skill}");
        }
        Assert.True(after < purse, "the fee is paid in both");
    }

    /// <summary>Below the guild teacher's ability the lesson works as before, and the limit holds at "at or above".</summary>
    [Fact]
    public void AGuildTeachersPupilStillLearnsBelowTheAbilityAndStopsAtIt()
    {
        var s = CampWithTeacher(true, CampStay.GuildTeacherMark, ability: 100);
        s.Party.Slot(0).Skills[3] = 20;
        var (skill, _) = Train(s);
        Assert.True(skill is > 20 and <= 100, $"skill {skill}");
        var t = CampWithTeacher(true, CampStay.GuildTeacherMark, ability: 60);
        Assert.Equal(60, Train(t).Skill);
    }

    /// <summary>Teachers the guild audience did not mark (universities, monasteries, alchemists) have no limit, flag on or off.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OtherTeachersHaveNoLimit(bool fixedGame)
    {
        var s = CampWithTeacher(fixedGame, mark: 0, ability: 50);
        Assert.True(Train(s).Skill > 60);
    }

    /// <summary>
    /// FixFactsIgnoreQuests (B-d8f504): a dragon quest of sort 1 and the blight's fact 1 at the same place: the quest answers for the fact
    /// (a city's number as the blight) and takes its updates; fixed, the fact does. Clearing still takes both.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AQuestIsTakenForAFactOrNot(bool fixedGame)
    {
        var s = TestGame.Create(location: 5);
        s.Behaviour.FixFactsIgnoreQuests = fixedGame;
        const int dragon = 4;
        var quest = s.Events.Create(-2, 5, 0, EventKinds.Quest, 1, 40, 0, 1000, 0, dragon);
        var fact = s.Events.Create(-2, 5, 0, EventKinds.LocationFact, 1, 0, 0, 1000, 0, dragon);
        Assert.True(quest < fact);
        Assert.Equal(fixedGame ? 0 : 40, s.Events.FactValue(dragon, 1, 5));
        Assert.Equal(fixedGame ? 0 : 40, s.Events.FactValueAnywhere(dragon, 1));
        s.Events.Update(-2, 5, EventKinds.LocationFact, 1, 1, dragon, EventUpdate.Add);
        Assert.Equal(fixedGame ? 1 : 0, s.Events[fact]!.Value);
        Assert.Equal(fixedGame ? 40 : 41, s.Events[quest]!.Value);
        Assert.Equal(fixedGame ? 1 : 41, s.Events.FactValue(dragon, 1, 5));
        // clearing takes the quest with its facts either way
        Assert.Equal(2, s.Events.ClearFacts(dragon, 5));
        Assert.Equal(0, s.Events.Count(EventKinds.Quest));
        Assert.Equal(0, s.Events.Count(EventKinds.LocationFact));
    }

    /// <summary>A fact with no quest beside it reads the same in both.</summary>
    [Fact]
    public void FactsWithoutAQuestAreUnchanged()
    {
        var s = TestGame.Create(location: 5);
        s.Behaviour.FixFactsIgnoreQuests = true;
        s.Events.Create(-2, 5, 0, EventKinds.LocationFact, 2, 7, 0, 1000, 0, 3);
        Assert.Equal(7, s.Events.FactValue(3, 2, 5));
        Assert.True(s.Events.Fact(3, 2, 5));
        Assert.False(s.Events.Fact(3, 9, 5));
    }
}
