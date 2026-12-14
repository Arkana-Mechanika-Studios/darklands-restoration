using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;

namespace Darklands.Battles.Tests;

/// <summary>
/// Battle Q9 (B-f19453), FixThrownSkillPractised: a member who hit with his last javelin (no missile weapon left at the battle's end)
/// practises Edged Weapons in the original (the skill of no weapon is category 0) and the javelin's Thrown Weapons with the fix,
/// which remembers the weapon last spent. With none remembered (a battle resumed from a save after the throws) nothing is practised.
/// </summary>
public sealed class ThrownSkillPractisedTests
{
    // the skills practised at the battle's end over 40 seeds: member 0 hit with a missile, no missile weapon left
    private static HashSet<int> Practised(CombatTables tables, bool fixOn, int lastSpent)
    {
        var skills = new HashSet<int>();
        for (var seed = 1; seed <= 40; seed++)
        {
            var behaviour = OriginalBehaviour.Of(RulePreset.Original);
            behaviour.FixThrownSkillPractised = fixOn;
            var b = new Battle(tables, new MscRandom((uint)seed)) { Behaviour = behaviour };
            var m = b[0];
            m.Status = CharacterStatus.Able;
            m.MissileWeapon = -1;
            m.LastMissileWeapon = lastSpent;
            m.SkillsUsed = SkillUse.MissileHit;
            BattleEnd.ImproveSkills(b, (_, skill, _, _) => skills.Add(skill));
        }
        return skills;
    }

    [Fact]
    public void TheLastJavelinThrownPractisesThrownWeaponsWithTheFix()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var tables = CombatTablesReader.Read(DarklandsExecutable.Load(files));
        // a thrown weapon of the game (javelin, axe ...): its skill is Thrown Weapons
        var thrown = Enumerable.Range(1, 60).First(t => tables.SkillCategory(t) == (int)Skill.ThrownWeapons);
        Assert.Equal([(int)Skill.EdgedWeapons], Practised(tables, fixOn: false, thrown));
        Assert.Equal([(int)Skill.ThrownWeapons], Practised(tables, fixOn: true, thrown));
        Assert.Empty(Practised(tables, fixOn: true, lastSpent: -1));
    }

    /// <summary>Throwing the only javelin leaves no missile weapon and, with the fix, remembers the javelin.</summary>
    [Fact]
    public void ThrowingTheLastJavelinRemembersIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var tables = CombatTablesReader.Read(DarklandsExecutable.Load(files));
        var thrown = Enumerable.Range(1, 60).First(t => tables.SkillCategory(t) == (int)Skill.ThrownWeapons && tables.AmmunitionType(t) == 0);
        var b = new Battle(tables, new MscRandom(3)) { Behaviour = OriginalBehaviour.Of(RulePreset.Fixed) };
        var m = b[0];
        m.Status = CharacterStatus.Able;
        m.Items.Clear();
        m.Items.Add(new ItemStack(thrown, thrown, 30, 1, 2));
        m.MissileWeapon = (sbyte)thrown;
        m.MissileQuality = 30;
        Attacks.UseAmmunition(b, 0);
        Assert.Equal(-1, m.MissileWeapon);
        Assert.Equal(thrown, m.LastMissileWeapon);
    }
}
