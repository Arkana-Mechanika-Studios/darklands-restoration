using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Rules;

namespace Darklands.Core.Tests;

/// <summary>
/// F-1 set 3b (the user's choices of 2026-11-28), the camp's side: the Bowyers' guild master's teacher of "skill" 0x80 (B-08941b). Behind
/// the switch (Faithful, the oracle) a lesson is the original's: it writes skill 0 (Edged Weapons) of the NEXT party record and nothing
/// of the pupil's, the fifth member's write falls in memory no saved game holds; with the switch on (every player mode) a teacher of that
/// number found in an older saved game teaches nothing (the crash guard of 1.1.6).
/// </summary>
public sealed class FixedRulesSet3bTests
{
    private const int Edged = (int)Skill.EdgedWeapons;

    /// <summary>A game with <paramref name="members"/> able members and the teacher a Bowyers' guild master hires (the ability 100: a lesson hits two days of three).</summary>
    private static GameState Camp(bool bowyersFixed, int members)
    {
        var s = TestGame.Create(location: 5);
        s.Behaviour.FixBowyersTeacherSkill = bowyersFixed;
        s.ClockSeed = null;
        s.Party.Purse = Money.From(500, 0, 0);
        while (s.Party.Slots.Count > members)
        {
            s.Party.Slots.RemoveAt(s.Party.Slots.Count - 1);
        }
        while (s.Party.Slots.Count < members)
        {
            s.Party.Slots.Add(new Character { Status = CharacterStatus.Able });
        }
        s.Events.Create(-2, 5, 100, EventKinds.Teacher, CampStay.PastTheSkills, 50, 0, 24 * 60, 0, 0);
        return s;
    }

    private static int[][] Skills(GameState s) => [.. Enumerable.Range(0, 5).Select(i => s.Party.Slot(i).Skills.ToArray())];

    private static void Teach(GameState s, int pupil, int days = 40)
    {
        var stay = new CampStay(s, CampPlace.Inn);
        for (var day = 0; day < days; day++)
        {
            stay.TeacherList();
            stay.Train(pupil, []);
            stay.PassTheDay();
        }
    }

    private static List<GameMessage> Changes(GameState s) =>
        [.. ((GameMessageLog)s.Messages).Posted.Where(m => m.Id == GameMessageIds.SkillChanged)];

    /// <summary>The original: the pupil gains nothing, the next member's Edged Weapons rises a point a hit, and the notice names skill 0x80 for the pupil.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void FaithfulALessonRaisesTheNextMembersEdgedWeapons(int pupil)
    {
        var s = Camp(false, 5);
        var before = Skills(s);
        Teach(s, pupil);
        var after = Skills(s);
        var changes = Changes(s);
        Assert.NotEmpty(changes);
        for (var i = 0; i < 5; i++)
        {
            if (i == pupil + 1)
            {
                Assert.Equal(before[i][Edged] + changes.Count, after[i][Edged]);
                Assert.Equal(before[i][1..], after[i][1..]);
            }
            else
            {
                Assert.Equal(before[i], after[i]);
            }
        }
        // each notice is the original's: the skill number 0x80 about the pupil, from the next member's old Edged Weapons to the new
        Assert.All(changes, m => Assert.Equal(pupil, m.Member));
        Assert.All(changes, m => Assert.Equal(CampStay.PastTheSkills, Convert.ToInt32(m.Args["skill"], System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(before[pupil + 1][Edged], Convert.ToInt32(changes[0].Args["from"], System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The fifth member's next record is combat memory no saved game holds: nobody's skills change (the notice is still made).</summary>
    [Fact]
    public void FaithfulTheFifthMembersLessonWritesNothingASavedGameHolds()
    {
        var s = Camp(false, 5);
        var before = Skills(s);
        Teach(s, 4);
        Assert.Equal(before, Skills(s));
        Assert.NotEmpty(Changes(s));
    }

    /// <summary>With three members the pupil of the third writes into the empty fourth slot's record, which the party keeps as the original's memory does.</summary>
    [Fact]
    public void FaithfulALessonOfTheLastMemberOfAThreeMemberPartyWritesTheEmptySlot()
    {
        var s = Camp(false, 3);
        var before = Skills(s);
        Teach(s, 2);
        var after = Skills(s);
        Assert.Equal(3, s.Party.Slots.Count);
        Assert.Equal(before[0], after[0]);
        Assert.Equal(before[1], after[1]);
        Assert.Equal(before[2], after[2]);
        Assert.Equal(before[3][Edged] + Changes(s).Count, after[3][Edged]);
    }

    /// <summary>The teacher box names the word the original reads at that index (the table's next entry) behind the switch, an empty line otherwise.</summary>
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheBoxNamesTheSkillOnlyBehindTheSwitch(bool bowyersFixed, bool named)
    {
        var s = Camp(bowyersFixed, 4);
        var stay = new CampStay(s, CampPlace.Inn);
        Assert.Equal([CampStay.PastTheSkills], stay.TeacherList());
        Assert.Equal(named, stay.NamesTheSkill(CampStay.PastTheSkills));
        Assert.True(stay.NamesTheSkill((int)Skill.EdgedWeapons));
        Assert.False(stay.NamesTheSkill(0x40));
        Assert.False(stay.NamesTheSkill(-1));
    }

    /// <summary>The switch on (a player's game): a teacher of 0x80 from an older saved game teaches nothing, takes the fee and writes nowhere.</summary>
    [Fact]
    public void FixedAnOldTeacherOfSkill0x80TeachesNothing()
    {
        var s = Camp(true, 5);
        var before = Skills(s);
        var purse = s.Party.Purse;
        for (var pupil = 0; pupil < 5; pupil++)
        {
            Teach(s, pupil, days: 10);
        }
        Assert.Equal(before, Skills(s));
        Assert.Empty(Changes(s));
        Assert.True(s.Party.Purse < purse);
    }
}
