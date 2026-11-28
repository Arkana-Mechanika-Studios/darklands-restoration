using Darklands.Content;
using Darklands.Core.Economy;
using Darklands.Core.Rules;
using Darklands.Presentation;

namespace Darklands.Battles.Tests;

/// <summary>
/// The Bowyers' guild master hires a teacher of skill 0x80 (GuildMastersAudience, B-08941b), which is no skill. The camp's teacher box
/// looked its name up in the skill names and threw (ArgumentOutOfRangeException, the game ended as soon as the pointer passed over
/// "Train or Study"), and a lesson would index past the member's skills. The crash guard, every mode: the box shows an empty line for
/// it and a lesson with it teaches nothing. Set 3b (the user's choices of 2026-11-28): the audience no longer hires him (FixBowyersTeacherSkill,
/// data safety, on in every player mode), so such a teacher is one an older saved game holds, and the guard is what stays; behind the switch
/// (Faithful, the oracle) the original's own lesson and word are reproduced (FixedRulesSet3bTests).
/// </summary>
public sealed class CampTeacherSkillGuardTests
{
    // a teacher as the Bowyers' guild master hires one: owner -2, here, the ability 40, kind 0x28, skill 0x80, the fee 0x32, 0xA8 hours
    private static void HireTheBowyersTeacher(Darklands.Core.GameState state) =>
        state.Events.Create(-2, state.CurrentLocation, 40, 0x28, 0x80, 0x32, 0, 0xA8, 0, 0);

    [Fact]
    public void ThePointerOverTrainOrStudyWithTheBowyersTeacherDoesNotEndTheGame()
    {
        // the camp's menu: row 6 ("Train or Study") at y 6 x 9 + 0x2F, the menu from x 0xCE
        var host = new MusicTests.StepHost(new MusicTests.MusicRecorder(), "wait:2", "move:216,103", "wait:5", "key:esc", "wait:5");
        if (MusicTests.Start(host) is not var (ui, state, panel, world))
        {
            return;
        }
        state.Behaviour.FixBowyersTeacherSkill = true;
        HireTheBowyersTeacher(state);
        Assert.True(new CampStay(state, CampPlace.Inn).TeachersHere);
        MusicTests.Camp(ui, panel, world).Stay(state, 0);
    }

    [Fact]
    public void ALessonWithTheBowyersTeacherTeachesNothing()
    {
        var host = new MusicTests.StepHost(new MusicTests.MusicRecorder());
        if (MusicTests.Start(host) is not var (ui, state, _, world))
        {
            return;
        }
        state.Behaviour.FixBowyersTeacherSkill = true;
        HireTheBowyersTeacher(state);
        state.Party.Purse = Money.From(100, 0, 0);
        var before = state.Party.Slots.Select(m => m.Skills.ToArray()).ToList();
        var stay = new CampStay(state, CampPlace.Inn);
        // the row of the teacher list that is the Bowyers' teacher (the rows count every teacher met, CampStay.TeacherSkill)
        stay.ChosenTeacher = Enumerable.Range(0, 64).First(row => stay.TeacherSkill(row) == 0x80);
        var formulas = FormulaBook.Load(ui.Assets.Files, world);
        // every member trains with him, for the days the teacher stays (0xA8 hours), the lesson's practice drawn each day
        for (var i = 0; i < state.Party.Slots.Count; i++)
        {
            stay.Train(i, formulas);
            Assert.Equal(0x80, stay.Gain[i]);
        }
        for (var day = 0; day < 6; day++)
        {
            stay.SpendDay();
        }
        // the fee was paid (the purse went down) and nobody's skills changed
        Assert.True(state.Party.Purse.TotalPfennigs < Money.From(100, 0, 0).TotalPfennigs);
        for (var i = 0; i < state.Party.Slots.Count; i++)
        {
            Assert.Equal(before[i], state.Party.Slots[i].Skills);
        }
    }

    /// <summary>
    /// Behind the switch (Faithful) the box names the word the original reads at index 0x80 of the skill names' pointers (the next table's entry:
    /// read from the player's EXE, no skill's name); the teacher box does not end the game.
    /// </summary>
    [Fact]
    public void FaithfulTheBoxNamesTheWordTheOriginalReadsPastTheTable()
    {
        var host = new MusicTests.StepHost(new MusicTests.MusicRecorder(), "wait:2", "move:216,103", "wait:5", "key:esc", "wait:5");
        if (MusicTests.Start(host) is not var (ui, state, panel, world))
        {
            return;
        }
        state.Behaviour.FixBowyersTeacherSkill = false;
        HireTheBowyersTeacher(state);
        var stay = new CampStay(state, CampPlace.Inn);
        Assert.True(stay.NamesTheSkill(0x80));
        var words = ui.Assets.Words;
        var word = ui.Word(Darklands.Content.Formats.Text.Strings.OriginalWords.SkillNames, 0x80);
        Assert.NotEmpty(word);
        for (var skill = 0; skill < Darklands.Core.Characters.Character.SkillCount; skill++)
        {
            Assert.NotEqual(words.Text(Darklands.Content.Formats.Text.Strings.OriginalWords.SkillNames, skill), word);
        }
        // the same word through its key (where the pointer points, a word of the EXE)
        var key = words.Key(Darklands.Content.Formats.Text.Strings.OriginalWords.SkillNames, 0x80);
        Assert.StartsWith("exe:290E:", key);
        Assert.Equal(words.Exe(key), word);
        MusicTests.Camp(ui, panel, world).Stay(state, 0);
    }
}
