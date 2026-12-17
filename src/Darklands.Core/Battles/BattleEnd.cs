using Darklands.Core.Characters;

namespace Darklands.Core.Battles;

/// <summary>What the end-of-battle test asks the battle screen to do.</summary>
public interface IBattleEndActions
{
    /// <summary><c>post-fight-loot</c>: the fallen enemies' belongings become loot piles.</summary>
    void LootAfterFight();

    /// <summary><c>loot-pile-opened</c>(member): open the loot screen.</summary>
    void OpenLoot(int member);

    /// <summary><c>level-change</c>: show another level.</summary>
    void SwitchLevel(int level);

    /// <summary>The screen parts of <c>fight-mode-exit</c>, <c>fight-recovery</c>'s placing of the woken and the redraws.</summary>
    void LeftCombatMode();

    /// <summary>Puts a woken member on a free spot near where it fell (<c>fight-recovery</c>'s search).</summary>
    void PlaceWokenMember(int member);

    /// <summary>The victory clean-up of the sprites and animations (enemy-sprite-release-a, fighter-start-animation(i, 5)).</summary>
    void VictoryCleanUp();

    /// <summary>
    /// <c>floor-view-paint</c>(<paramref name="member"/>) and <c>fight-draw</c>: the view drawn anew around combatant member's cell (−1: around
    /// the centre kept), then a frame of the renderer (its random draws, the turns toward the targets, the arrived missiles removed, the target cursor).
    /// </summary>
    void RedrawAround(int member);
}

/// <summary>
/// The end of a battle: the end test run every loop (<c>fight-finished</c>), leaving battle mode,
/// recovering afterwards, and the skill improvements for the skills used.
/// </summary>
public static class BattleEnd
{
    /// <summary>Exit floor of a member who left through an exit.</summary>
    public const int LeftThroughExit = -99;

    /// <summary>The loot screen's D: true when party slot <paramref name="slot"/> is to be skipped as gone through an exit.</summary>
    // orig: R040+0x0DB3..0x0DBC `mov si, bx; shl si, 1; cmp word [si - 0x594C], -0x63`
    // BUG: OriginalBehaviour.FixLootExitTestReadsWords - the test reads fighter-floor-level (a byte table, DS:A6B4) as words at 2 x slot: it skips
    //   slot s only when combatant 2s's floor is -99 (0x9D) and combatant 2s + 1's is -1 (0xFF), so a member who left is not skipped
    //   (direct calls of R040+0x0C22 from the battle state street-p100 with key D and DS:8DC4 = 0: member 1's floor byte 0x9D gives
    //   DS:8DC4 = 1 without the message; floor bytes 2, 3 = 0x9D, 0xFF give DS:8DC4 = 2 after R022+0x04E4); tests: BattleEndTests
    public static bool LootSkips(Battle b, int slot)
    {
        if (slot is < 0 or >= Combatant.PartySlots)
        {
            return false;
        }
        return b.Behaviour.FixLootExitTestReadsWords
            ? b[slot].Level == LeftThroughExit
            : (sbyte)b[2 * slot].Level == LeftThroughExit && (sbyte)b[2 * slot + 1].Level == -1;
    }

    /// <summary>
    /// The end test; true when the battle screen should close. The tests in order: surrender or a fall into a pit; a timed exit past its time;
    /// the party gone through the exits or split between floors (flight, or the real-combat switch to the party's other floor); the
    /// won, lost and all-down results; the delayed end once the end time has passed.
    /// </summary>
    // orig: fight-finished R014+0x08FE (0E76:08FE) draft; checked against asm up to R014+0x0B1C (results 4/6/7, enemy floor, fled/left, the switch to the
    //   party's other floor); tests: BattleEndTests
    public static bool IsOver(Battle b, IBattleEndActions actions)
    {
        var party = b.Combatants.Take(Combatant.PartySlots).ToArray();
        if (b.Result is BattleResult.Surrendered or BattleResult.FellIntoPit)
        {
            return true;
        }
        // C: unsigned comparison of the clock words.
        if (b.Result == BattleResult.TimedExit && b.Clock > b.TimedExitTime)
        {
            return true;
        }
        // The floor where the enemies are: that of the first able enemy, else the one shown.
        // C: DS:C651 is a global (the battle file keeps the last value found).
        b.EnemyLevel = b.LevelShown;
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            if (b[i].IsAble)
            {
                b.EnemyLevel = b[i].Level;
                break;
            }
        }
        var enemyLevel = b.EnemyLevel;
        // Everybody still standing there has left through an exit?
        var noAbleOnEnemyLevel = true;
        var gone = 0;
        foreach (var m in party)
        {
            if (m.Level == LeftThroughExit)
            {
                gone++;
            }
            else if (m.IsAble && m.Level == enemyLevel)
            {
                noAbleOnEnemyLevel = false;
            }
        }
        // BUG: OriginalBehaviour.FixExitedMemberStrandsTheRest - with one member gone through an exit and the others alive on another level
        //   (the stairs), nobody on the enemies' floor reads as the party's flight: the battle ends as fled or left and the members on the
        //   other level become Away (split audit row 10); the fix lets the tests below see them (the real-combat switch to their floor).
        if (noAbleOnEnemyLevel && gone != 0 && b.Behaviour.FixExitedMemberStrandsTheRest
            && party.Any(m => m.IsAble && m.Level != LeftThroughExit && m.Level != enemyLevel))
        {
            noAbleOnEnemyLevel = false;
        }
        if (noAbleOnEnemyLevel && gone != 0)
        {
            if (b.RealCombat)
            {
                b.Result = BattleResult.Fled;
                b.ResultCard = b.ExitCards.Fled;
            }
            else
            {
                b.Result = BattleResult.LeftBeforeFight;
                b.ResultCard = b.ExitCards.LeftBeforeFight;
            }
            foreach (var m in party)
            {
                if (m.Level != LeftThroughExit && m.Status is CharacterStatus.Able or CharacterStatus.Unconscious)
                {
                    m.Status = CharacterStatus.Away;
                }
            }
            return true;
        }
        if (b.RealCombat)
        {
            // If no able member remains on the enemy floor, switch to the first eligible party member’s floor.
            noAbleOnEnemyLevel = true;
            var elsewhere = 0;
            foreach (var m in party)
            {
                if (m.Level == enemyLevel && m.IsAble)
                {
                    noAbleOnEnemyLevel = false;
                }
                else if (m.Level != enemyLevel && m.IsAble)
                {
                    elsewhere++;
                }
            }
            if (noAbleOnEnemyLevel && elsewhere != 0)
            {
                foreach (var m in party)
                {
                    if (m.Level == enemyLevel && m.Status is CharacterStatus.Able or CharacterStatus.Unconscious)
                    {
                        m.Status = CharacterStatus.Away;
                    }
                }
                actions.LootAfterFight();
                // the fix: the floor of a member still on the battlefield, not -99
                var first = Array.FindIndex(party, m => m.IsAble && !(b.Behaviour.FixExitedMemberStrandsTheRest && m.Level == LeftThroughExit));
                if (first >= 0)
                {
                    b.PartyLevel = party[first].Level;
                    actions.SwitchLevel(b.PartyLevel);
                    for (var j = Combatant.PartySlots; j < Combatant.Count; j++)
                    {
                        b[j].Status = CharacterStatus.Empty;
                    }
                    // C: R014+0x0AFC..0x0B1C: si, the member the view is drawn around, is the first able member, or the new leader when one is chosen.
                    var who = ChooseNewLeader(b) ?? first;
                    LeaveCombatMode(b, actions);
                    Recover(b, actions);
                    // C: R014+0x0AB5..0x0ABE: floor-view-paint(si) (09C0:1C2F) and fight-draw (14F7:0008) before the return of 0: the renderer's
                    //   random draws and the removal of the arrived missiles come in this pass, not with the next tick's draw.
                    actions.RedrawAround(who);
                    return false;
                }
            }
            var noneAble = true;
            var noEnemy = true;
            var noneConscious = true;
            foreach (var m in party)
            {
                if (m.Status != CharacterStatus.Empty && m.Level != LeftThroughExit && m.Level == enemyLevel)
                {
                    if (m.IsAble)
                    {
                        noneAble = false;
                        noneConscious = false;
                    }
                    else if (m.Status == CharacterStatus.Unconscious)
                    {
                        noneConscious = false;
                    }
                }
            }
            for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
            {
                if (b[i].IsAble)
                {
                    noEnemy = false;
                    break;
                }
            }
            if (noneAble || noEnemy || noneConscious)
            {
                LeaveCombatMode(b, actions);
                if (noEnemy)
                {
                    b.Result = BattleResult.Won;
                    b.EndTime = (ushort)(b.Clock + 60);
                }
                if (noneConscious)
                {
                    // C: "able and gone through an exit" can never hold here (an able member off the floor
                    // was counted above); the test is kept as written.
                    foreach (var m in party)
                    {
                        if (m.IsAble && m.Level == LeftThroughExit)
                        {
                            b.Result = BattleResult.Lost;
                        }
                    }
                    if (b.Result != BattleResult.Lost)
                    {
                        b.Result = BattleResult.AllDown;
                        b.EndTime = (ushort)(b.Clock + 240);
                    }
                }
                else if (noneAble)
                {
                    b.Result = BattleResult.Lost;
                    b.EndTime = (ushort)(b.Clock + 240);
                }
            }
        }
        var now = b.Clock;
        if (b.Result == BattleResult.Fled)
        {
            b.ResultCard = b.ExitCards.Fled;
        }
        else if (b.Result == BattleResult.Lost)
        {
            b.ResultCard = b.ExitCards.Lost;
        }
        if (b.Result is BattleResult.Lost or BattleResult.AllDown && b.Clock > b.EndTime)
        {
            return true;
        }
        if (b.Result == BattleResult.Won && b.EndTime < b.Clock)
        {
            for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
            {
                b[i].Status = CharacterStatus.Empty;
            }
            if (b.DragonFight != 0)
            {
                // C: a dragon fight ends with the victory (R014+0x0C7C); for the seven-headed dragon the view is then drawn again
                //   below (R014+0x0CB6..0x0CC7).
                b.LeaveAfterVictory = true;
            }
            foreach (var m in party)
            {
                if (m.Status != CharacterStatus.Empty)
                {
                    m.Action = CombatAction.None;
                }
            }
            actions.VictoryCleanUp();
            if (b.DragonFight == Battle.HydraFight)
            {
                // orig: R014+0x0CB6..0x0CC7: DS:C21A == 'I': floor-view-paint(−1) (9C0:1C2F) and fight-draw (14F7:0008) before the new
                //   leader (R014+0x0CCC); nobody turns (R014+0x0C64..0x0CB4 cleared the enemies' status and the party's orders), but the
                //   frame's random draws (animated pieces, cloud jitter and edges, flashes) come from the game's generator
                actions.RedrawAround(-1);
            }
            ChooseNewLeader(b);
            actions.LootAfterFight();
            Recover(b, actions);
            actions.OpenLoot(b.Leader);
            b.ResultCard = b.ExitCards.Won;
            if (b.LeaveAfterVictory)
            {
                return true;
            }
            if (b.Persistent && !b.LeaveAfterVictory)
            {
                // A persistent battlefield stays open: the party walks out through an exit.
                b.Result = BattleResult.Running;
            }
        }
        // C: unsigned comparison: the battle closes once the end time has passed (and only when not persistent).
        return !(b.Result == BattleResult.Running || b.Persistent || now <= b.EndTime);
    }

    /// <summary>
    /// When the leader cannot lead (empty, dead or gone), the first able or unconscious member leads; returns the slot the search stopped at
    /// (<see cref="Combatant.PartySlots"/> when it found nobody), null when the leader stays.
    /// </summary>
    private static int? ChooseNewLeader(Battle b)
    {
        if (b[b.Leader].Status is not (CharacterStatus.Empty or CharacterStatus.Dead or CharacterStatus.Away))
        {
            return null;
        }
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            if (b[i].Status is CharacterStatus.Able or CharacterStatus.Unconscious)
            {
                b.Leader = b.ActiveMember = i;
                return i;
            }
        }
        return Combatant.PartySlots;
    }

    /// <summary>Leaves battle mode: no more real combat, the alarm reset.</summary>
    // orig: fight-mode-exit R014+0x0D86 (0E76:0D86) draft
    // C: the rest of fight-mode-exit is IBattleEndActions.LeftCombatMode (TacticalBattle): the menu states DS:9631 / DS:9721, the reinforcement
    // waves DS:D6EB, the fire-blocked flags DS:A3D8, fighter-flags bits 13/14 and the collision half sizes; root 047C:040B(3) (a palette-cycling slot) is
    // the battle screen's palette cycles. Tests: BattleEndDelegationTests.LeavingCombatModeResetsWhatTheOriginalResets
    public static void LeaveCombatMode(Battle b, IBattleEndActions actions)
    {
        b.RealCombat = false;
        b.Alarm = 0;
        actions.LeftCombatMode();
    }

    /// <summary>After a fight: damage cleared, endurance back to at least three quarters, the unconscious woken.</summary>
    // orig: fight-recovery R014+0x0DEE (0E76:0DEE) draft; tests: BattleEndTests
    // C: the search for a free spot near where the woken member fell (the roll-n draws, the line-of-sight test, the collision test with DS:E0A2 set)
    // is IBattleEndActions.PlaceWokenMember (TacticalBattle.PlaceWoken, checked against the asm); the party panel row redraw after it is the screen's.
    // Tests: BattleEndDelegationTests.RecoveringWakesTheUnconsciousOnAFreeSpotWithTheSearchsDraws
    public static void Recover(Battle b, IBattleEndActions actions)
    {
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            var m = b[i];
            // C: R014+0x0E05: every slot's next endurance recovery (DS:DA55) is the combat clock (DS:07D4), before any status test.
            m.RecoverAt = b.Clock;
            if (m.Status is CharacterStatus.Able or CharacterStatus.Unconscious)
            {
                // C: R014+0x0E15/0x0E19: the damage number (DS:D4E5) and the hit flag (DS:D4F2) cleared with the queued damage.
                m.DamageNumber = 0;
                m.WasHit = false;
                m.QueuedEndurance = 0;
                m.QueuedStrength = 0;
                // C: maxend * 3 / 4 computed as int, stored in a char.
                var threeQuarters = (sbyte)(m.MaximumEndurance * 3 / 4);
                if (m.Endurance < threeQuarters)
                {
                    m.Endurance = threeQuarters;
                }
            }
            if (m.Status != CharacterStatus.Unconscious)
            {
                continue;
            }
            m.Status = CharacterStatus.Able;
            actions.PlaceWokenMember(i);
        }
    }

    /// <summary>After the battle: each skill used may improve (mode 1 for successful use).</summary>
    // orig: R014+0x0694 (0E76:0694) draft (byte-matched per the draft notes)
    // C: the save of the changed floor and activations (DS:D4E4) and the end of the temporary modifiers (DS:A532) that open the original function are
    // TacticalBattle.AfterBattle (BattleLevels.SaveOrLoseUnsaved, Effects.EndPartyModifiers), which calls this for the skills.
    // Tests: BattleEndDelegationTests.AfterABattleTheLevelIsSavedAndTheModifiersEnd
    public static void ImproveSkills(Battle b, Action<int, int, int, int>? changed = null)
    {
        if (b.Result == BattleResult.FellIntoPit)
        {
            return;
        }
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            var m = b[i];
            if (m.Status is not (CharacterStatus.Able or CharacterStatus.Unconscious))
            {
                continue;
            }
            var used = m.SkillsUsed;
            if (used.HasFlag(SkillUse.HandWeaponHit))
            {
                TryImprove(b, i, b.Tables.SkillCategory(m.DefaultWeapon), 1, changed);
                used &= (SkillUse)0xF6;
            }
            else if (used.HasFlag(SkillUse.HandWeapon))
            {
                TryImprove(b, i, b.Tables.SkillCategory(m.DefaultWeapon), 0, changed);
                used &= (SkillUse)0xFE;
            }
            // BUG: the missile skill is the missile weapon's at the battle's end: a member who threw his last javelin or
            // axe has weapon -1 (spend-ammunition), whose category byte (R136+0x75AB, before the table) is 0, so Edged is practised
            // instead of the thrown weapon's skill, beside the hand weapon's own (flail, spear ...).
            // Decision: fix, battle Q9 (overnight authority, 2026-12-14): FixThrownSkillPractised, the last weapon spent (a battle
            // resumed from a save after the throws: nothing practised for them, the field being in no record).
            var missileSkill = b.Tables.SkillCategory(m.MissileWeapon);
            // Not in the original: FixThrownSkillPractised (battle Q9, B-f19453): with no missile weapon left, the skill of the one last
            //   spent; none remembered (a battle resumed from a save after the throws): no missile skill is practised
            var practised = true;
            if (b.Behaviour.FixThrownSkillPractised && m.MissileWeapon < 0)
            {
                practised = m.LastMissileWeapon >= 0;
                missileSkill = practised ? b.Tables.SkillCategory(m.LastMissileWeapon) : 0;
            }
            if (used.HasFlag(SkillUse.MissileHit))
            {
                if (practised)
                {
                    TryImprove(b, i, missileSkill, 1, changed);
                }
                used &= (SkillUse)0xED;
            }
            else if (used.HasFlag(SkillUse.Missile))
            {
                if (practised)
                {
                    TryImprove(b, i, missileSkill, 0, changed);
                }
                used &= (SkillUse)0xFD;
            }
            if (used.HasFlag(SkillUse.Thrown))
            {
                TryImprove(b, i, (int)Skill.ThrownWeapons, 1, changed);
                used &= (SkillUse)0xFB;
            }
            if (used.HasFlag(SkillUse.ArtificeSucceeded))
            {
                TryImprove(b, i, (int)Skill.Artifice, 1, changed);
                used &= (SkillUse)0x9F;
            }
            else if (used.HasFlag(SkillUse.ArtificeTried))
            {
                TryImprove(b, i, (int)Skill.Artifice, 0, changed);
                used &= (SkillUse)0xBF;
            }
            m.SkillsUsed = used;
        }
    }

    /// <summary>
    /// A chance of (100 − skill)/2 (mode 1) or /4 (mode 0) in 100 to raise a skill below 99 by
    /// 1..3/4/5 (by difficulty); <paramref name="changed"/> gets (member, skill, from, to).
    /// </summary>
    // orig: ability-improve-attempt R021+0x0000 (1EF8:0000) matched; ability-change-notice R021+0x0080 (1EF8:0080) matched
    // C: the message at the member's row is shown through changed (TacticalBattle.AfterBattle: ITacticalView.MemberMessage).
    public static void TryImprove(Battle b, int member, int skill, int mode, Action<int, int, int, int>? changed)
    {
        // the rules' tries (RuleParameters.BattleSkillTries): one in the original
        for (var tries = 0; tries < b.Parameters.BattleSkillTries; tries++)
        {
            TryImproveOnce(b, member, skill, mode, changed);
        }
    }

    private static void TryImproveOnce(Battle b, int member, int skill, int mode, Action<int, int, int, int>? changed)
    {
        var c = b[member];
        int v = c.Skills[skill];
        var chance = mode == 1 ? (100 - v) / 2 : (100 - v) / 4;
        if (v < 99 && b.RollScaled(100) <= chance)
        {
            var amount = b.RollOneTo(b.Tables.SkillGainDie(b.Difficulty)) + b.Tables.SkillGainAddition(b.Difficulty);
            if (amount == 0)
            {
                return;
            }
            var from = c.Skills[skill];
            // C: the char is incremented in place (wrapping) and then clamped to 0..99.
            c.Skills[skill] = (sbyte)Math.Clamp((int)(sbyte)(from + amount), 0, 99);
            changed?.Invoke(member, skill, from, c.Skills[skill]);
        }
    }
}
