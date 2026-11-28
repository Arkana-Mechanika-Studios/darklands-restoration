using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;

namespace Darklands.Core.Rules;

/// <summary>
/// Reading and changing one party member: skills, attributes and their maxima, encumbrance,
/// temporary boosts, injuries. <c>who</c> is a member slot 0..4, −1 the leader, −2 (where the
/// original allows it) every present member. Attribute and skill numbers are the game's
/// (<see cref="Attribute"/>, <see cref="Skill"/>).
/// </summary>
public static class MemberRules
{
    // ---- skills ---------------------------------------------------------------------

    /// <summary>The member's skill value (<c>member-ability</c>); a member past the records is read from the overrun.</summary>
    // orig: member-ability R029+0x01A0 (0E76:01A0) matched; tests: MemberRulesTests; RecordOverrunTests (a member past the records)
    // DIVERGENCE: a skill number past the 19 skills (the original reads the bytes after the skills: the Bowyers' guild master's teacher has
    //   0x80, B-08941b, which is skill 0 of the NEXT record, 0x80 bytes on) is read from there for the numbers that are a whole record on
    //   (PastTheSkills); the other bytes of a record are not modelled and read 0.
    public static int Skill(GameState s, int who, int skill)
    {
        if (skill >= Character.SkillCount)
        {
            return PastTheSkills(s.Party.Resolve(who), skill) is var (holder, index) && index >= 0 ? Skill(s, holder, index) : 0;
        }
        return RecordOverrun.Outside(s.Party.Resolve(who)) ? RecordOverrun.Skill(s, s.Party.Resolve(who), skill) : s.Party.Slot(who).Skills[skill];
    }

    /// <summary>
    /// Where the skill byte <paramref name="skill"/> (past the 19 skills) of member <paramref name="who"/> lies in the original: the records are
    /// 0x80 bytes apart, so 0x80 is skill 0 of the next member (<c>Index</c> -1: a byte that is no skill, not modelled).
    /// </summary>
    // orig: member-ability R029+0x01A0 reads DS:9CC0 + who * 0x80 + skill, DS:9CC0 = DS:9C69 + 0x57 (the skills start at record byte 0x57)
    public static (int Holder, int Index) PastTheSkills(int who, int skill) =>
        who < 0 ? (who, -1) : (who + skill / 0x80, skill % 0x80 is var k && k < Character.SkillCount ? k : -1);

    /// <summary>Sets a skill, kept in 0..99 (<c>ability-assign</c>).</summary>
    // orig: ability-assign R029+0x02B8 (0E76:02B8) matched; clamp root 0410:001A (0410:001A) asm; tests: MemberRulesTests
    // C: no presence test; root 0410:001A(v, 0, 99) clamps.
    // DIVERGENCE: who -2 or past the slots: the original writes outside the records; here the write is dropped (Party.Slot gives a scratch member).
    public static void SetSkill(GameState s, int who, int skill, int value) =>
        s.Party.Slot(who).Skills[skill] = Math.Clamp(value, 0, 99);

    /// <summary>
    /// Adds to a skill, kept in 0..99, and reports "&lt;skill&gt; changed from X to Y" when
    /// <see cref="GameState.ReportSkillChanges"/> (<c>raise-skill-by</c>; −2: every present member).
    /// </summary>
    // orig: raise-skill-by R029+0x02EA (0E76:02EA) matched; tests: MemberRulesTests; Oracle:rules.json (through exercise-skill)
    // C: the report text is also copied into text-bank-buffer (DS:9085) and shown with thunk 09C0:1E91(member, 15 up / 12 down) only while DS:26BC is set; here a posted GameMessage.SkillChanged.
    public static void AddSkill(GameState s, int who, int skill, int change)
    {
        if (change == 0)
        {
            return;
        }
        who = s.Party.Resolve(who);
        if (who == Who.Everybody)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is not null)
                {
                    ChangeSkill(s, i, skill, change);
                }
            }
        }
        else if (s.Party.OccupiedSlot(who) is not null)
        {
            ChangeSkill(s, who, skill, change);
        }
        else if (RecordOverrun.Outside(who) && RecordOverrun.Status(s, who) != 0)
        {
            // C: a member past the records: its status byte (another variable) is tested and its skill byte written (RecordOverrun)
            var before = RecordOverrun.Skill(s, who, skill);
            var after = Math.Clamp(before + change, 0, 99);
            RecordOverrun.SetSkill(s, who, skill, after);
            if (s.ReportSkillChanges)
            {
                s.Messages.Post(GameMessage.SkillChanged(who, skill, before, after));
            }
        }
    }

    private static void ChangeSkill(GameState s, int member, int skill, int change)
    {
        var m = s.Party.Slots[member];
        int before, after;
        if (skill < Character.SkillCount)
        {
            before = m.Skills[skill];
            after = m.Skills[skill] = Math.Clamp(before + change, 0, 99);
        }
        else
        {
            // DIVERGENCE: past the skills (the Bowyers' guild master's teacher, B-08941b) the byte is the next record's skill 0, written whoever
            //   it belongs to (the pupil's own status byte is the only one the original asks); the fifth member's next record is combat memory no
            //   saved game holds: nothing is written and the notice shows 0 as the old value (the original shows what that memory held).
            before = Skill(s, member, skill);
            after = Math.Clamp(before + change, 0, 99);
            if (PastTheSkills(member, skill) is var (holder, index) && index >= 0 && holder < Party.MaxMembers)
            {
                s.Party.Slot(holder).Skills[index] = after;
            }
        }
        if (s.ReportSkillChanges)
        {
            s.Messages.Post(GameMessage.SkillChanged(member, skill, before, after));
        }
    }

    /// <summary>
    /// The best of the member's seven weapon skills (<c>member-top-skill</c>). Original bug:
    /// <see cref="PartyQueryResult.Skill"/> is set on every step, so it always ends as 6.
    /// </summary>
    // orig: member-top-skill R029+0x01C0 (0E76:01C0) matched; tests: MemberRulesTests; FidelityFixTests; Oracle:rules.json
    // BUG: `top-skill-so-far = i` sits outside the if (missing braces): it ends as 6 (FixBestWeaponSkillNumber).
    public static int BestWeaponSkill(GameState s, int who)
    {
        var m = s.Party.Slot(who);
        var last = s.Party.Last;
        last.Value = 0;
        for (var k = 0; k < 7; k++)
        {
            if (m.Skills[k] > last.Value)
            {
                last.Value = (byte)m.Skills[k];
                last.Skill = k;
            }
            else if (!s.Behaviour.FixBestWeaponSkillNumber)
            {
                last.Skill = k;
            }
        }
        // DORMANT: `if (top-skill-so-far == -1) { top-skill-so-far = 0; return 0; }` - top-skill-so-far is an unsigned
        // char, so the test never holds in the original. With the fix (no skill above 0) it is
        // what keeps the reported skill from being stale.
        if (s.Behaviour.FixBestWeaponSkillNumber && last.Value == 0)
        {
            last.Skill = 0;
            return 0;
        }
        return last.Value;
    }

    // ---- attributes -----------------------------------------------------------------

    /// <summary>The current attribute (<c>member-stat</c>).</summary>
    // orig: member-stat R029+0x05EE (0E76:05EE) matched
    public static int Attribute(GameState s, int who, int attribute) => s.Party.Slot(who).Attributes[attribute];

    /// <summary>The attribute's maximum (<c>member-stat-cap</c>).</summary>
    // orig: member-stat-cap R029+0x0B64 (0E76:0B64) matched
    public static int AttributeMaximum(GameState s, int who, int attribute) => s.Party.Slot(who).AttributeMaximums[attribute];

    /// <summary>
    /// The highest an attribute may be: its maximum plus the largest temporary boost.
    /// </summary>
    // orig: attribute-overshoot-limit R029+0x4E0C (0E76:4E0C) matched
    // C: attribute-overshoot-limit(i, k) + p[7] (the maximum byte) as an int, compared with the signed attribute byte.
    public static int AttributeCap(GameState s, int member, int attribute) =>
        s.Events.AttributeBoost(member, attribute) + s.Party.Slot(member).AttributeMaximums[attribute];

    /// <summary>Sets an attribute, kept in 0..99 and under its cap (<c>stat-assign</c>; −2: every present member).</summary>
    // orig: stat-assign R029+0x0988 (0E76:0988) matched; tests: MemberRulesTests
    // C: one member is written whatever its status; -2 only the present ones.
    public static void SetAttribute(GameState s, int who, int attribute, int value)
    {
        foreach (var i in Targets(s, who, presentOnly: false))
        {
            var m = s.Party.Slots[i];
            m.Attributes[attribute] = Math.Min(Math.Clamp(value, 0, 99), AttributeCap(s, i, attribute));
        }
    }

    /// <summary>Adds to an attribute, kept in 1..99 and under its cap (<c>raise-attribute-by</c>; −2: every present member).</summary>
    // orig: raise-attribute-by R029+0x0A72 (0E76:0A72) matched; tests: MemberRulesTests; Oracle:rules.json R029+0x0A72
    public static void AddAttribute(GameState s, int who, int attribute, int change)
    {
        foreach (var i in Targets(s, who, presentOnly: true))
        {
            var m = s.Party.Slots[i];
            var v = Math.Clamp(m.Attributes[attribute] + change, 1, 99);
            m.Attributes[attribute] = Math.Min(v, AttributeCap(s, i, attribute));
        }
    }

    /// <summary>
    /// Sets an attribute maximum (<c>stat-cap-assign</c>). Original bug: the 0..99 limit is
    /// computed and then ignored, so the value is stored as given.
    /// </summary>
    // orig: stat-cap-assign R029+0x0B84 (0E76:0B84) matched; tests: MemberRulesTests
    // BUG: the clamp's result is dropped and v is stored as a char (FixSetAttributeMaximumLimit).
    public static void SetAttributeMaximum(GameState s, int who, int attribute, int value) =>
        s.Party.Slot(who).AttributeMaximums[attribute] = s.Behaviour.FixSetAttributeMaximumLimit ? Math.Clamp(value, 0, 99) : (sbyte)value;

    /// <summary>Adds to an attribute maximum, kept in 1..99 (<c>raise-attribute-cap-by</c>; −2: every present member).</summary>
    // orig: raise-attribute-cap-by R029+0x0BB6 (0E76:0BB6) matched
    public static void AddAttributeMaximum(GameState s, int who, int attribute, int change)
    {
        foreach (var i in Targets(s, who, presentOnly: true))
        {
            var max = s.Party.Slots[i].AttributeMaximums;
            max[attribute] = Math.Clamp(max[attribute] + change, 1, 99);
        }
    }

    /// <summary>
    /// Restores <paramref name="percent"/> % of what an attribute lacks of its maximum, kept in
    /// 1..99 (<c>heal-attribute-percent</c>; −2: every present member).
    /// </summary>
    // orig: heal-attribute-percent R029+0x08F2 (0E76:08F2) matched
    // C: (max - a) * pct / 100 is a signed 16-bit product and division (truncates toward zero); one member is healed whatever its status.
    public static void HealAttribute(GameState s, int who, int attribute, int percent)
    {
        foreach (var i in Targets(s, who, presentOnly: false))
        {
            var m = s.Party.Slots[i];
            var a = m.Attributes[attribute];
            // BUG: healing works from above the maximum too: an attribute boosted past it (Ironarm, New-wind, a saint) is brought
            // most of the way down to it, so Essence o'Grace drunk while Ironarm runs takes most of the boost away.
            //   Replayed: Ironarm grade 20 lifts Strength 45 -> 55 (maximum 45), Essence of Grace grade 20 then brings it to 51.
            //   Fixed (FixHealingKeepsBoosts): an attribute at or above its maximum is left alone, and a heal never goes past the
            //   maximum, as the clue book says ("restore lost strength and/or endurance, but never increase these beyond the initial
            //   value"). Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 2).
            var max = m.AttributeMaximums[attribute];
            if (s.Behaviour.FixHealingKeepsBoosts)
            {
                if (a < max)
                {
                    m.Attributes[attribute] = Math.Clamp(Math.Min(a + (max - a) * percent / 100, max), 1, 99);
                }
                continue;
            }
            m.Attributes[attribute] = Math.Clamp(a + (max - a) * percent / 100, 1, 99);
        }
    }

    /// <summary>The members a <c>who</c> argument covers (one member: only if <paramref name="presentOnly"/> allows).</summary>
    // orig: the who-resolution (-1 the leader, -2 everyone present) repeated inline in stat-assign R029+0x0988, raise-attribute-by R029+0x0A72,
    // repeated inline in heal-attribute-percent R029+0x08F2 and raise-attribute-cap-by R029+0x0BB6
    // C: -2 loops over the five slots with party[i][0] != 0; one member: -1 resolves to the leader.
    private static IEnumerable<int> Targets(GameState s, int who, bool presentOnly)
    {
        who = s.Party.Resolve(who);
        if (who == Who.Everybody)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is not null)
                {
                    yield return i;
                }
            }
        }
        else if (who >= 0 && who < s.Party.Slots.Count && (!presentOnly || s.Party.OccupiedSlot(who) is not null))
        {
            yield return who;
        }
    }

    // ---- encumbrance and agility ----------------------------------------------------

    /// <summary>The weight the member carries in equipment (<c>member-tiredness</c>, record +0x35).</summary>
    // orig: member-tiredness R029+0x00C6 (0E76:00C6) matched
    public static int Encumbrance(GameState s, int who) => s.Party.Slot(who).Encumbrance;

    /// <summary>Sets the encumbrance, not below 0 (stored in the record's signed byte).</summary>
    // orig: member-tiredness-set R029+0x00E4 (0E76:00E4) matched; tests: FidelityFixTests
    // orig: the integer maximum of two values, R029+0x4F94 (1367:0084) matched, as the clamp at zero below
    public static void SetEncumbrance(GameState s, int who, int value) => s.Party.Slot(who).Encumbrance = (sbyte)Math.Max(value, 0);

    /// <summary>Adds to the encumbrance, not below 0.</summary>
    // orig: R029+0x010E (0E76:010E) matched; tests: FidelityFixTests
    public static void AddEncumbrance(GameState s, int who, int change)
    {
        var m = s.Party.Slot(who);
        // C: `(DS:9C9E[who][0] += d) < 0` adds in the signed byte: past 127 it wraps negative and becomes 0.
        var v = (sbyte)(m.Encumbrance + (sbyte)change);
        m.Encumbrance = v < 0 ? 0 : v;
    }

    /// <summary>
    /// How burdened the member is, from Endurance + Strength: 0 up to half of it, 1 up to all
    /// of it, 2 up to one and a half times it, else 3.
    /// </summary>
    // orig: R029+0x013A (0E76:013A) draft; tests: FidelityFixTests
    // C: checked against the asm (013a differs only in its frame slot): Strength + Endurance and max * 3 / 2 are unsigned.
    public static int EncumbranceBand(GameState s, int who)
    {
        var m = s.Party.Slot(who);
        // C: `unsigned max` = Strength + Endurance, compared with the signed byte +0x35 promoted to
        // unsigned: a negative load (equipment weight over 127) is huge and gives band 3.
        var limit = (ushort)(m[Characters.Attribute.Strength] + m[Characters.Attribute.Endurance]);
        var load = (ushort)(sbyte)m.Encumbrance;
        return limit / 2 >= load ? 0 : load <= limit ? 1 : load <= (ushort)(limit * 3) / 2 ? 2 : 3;
    }

    /// <summary>Agility as burden allows: all of it, 2/3, 1/3, or 1 (<c>member-effective-stat-two</c>).</summary>
    // orig: member-effective-stat-two R029+0x06DE (0E76:06DE) matched; tests: PracticeAndItemsTests
    // DIVERGENCE: the original does not resolve -1 for the Agility byte (DS:9CB4[-1] reads the bytes before the records; only the band resolves it); callers pass a slot (CardContext resolves -1 first).
    // DORMANT: the switch has no default; R029+0x013A only returns 0..3.
    public static int EffectiveAgility(GameState s, int member)
    {
        var agility = s.Party.Slot(member)[Characters.Attribute.Agility];
        return EncumbranceBand(s, member) switch
        {
            0 => agility,
            1 => agility * 2 / 3,
            2 => agility / 3,
            _ => 1,
        };
    }

    // ---- temporary boosts -----------------------------------------------------------

    /// <summary>
    /// Raises an attribute for about <paramref name="hours"/> (the event runs a roll of 0..2 + hours − 5 hours),
    /// recorded as an <see cref="EventKinds.AttributeBoost"/> event that undoes it
    /// (<c>stat-temporary-boost</c>). A member already above the maximum gets only the rest of the
    /// boost. Original bugs (−2): a member whose excess is larger than the boost ends the whole
    /// call, and the reduced boost carries over to the next members.
    /// </summary>
    // orig: stat-temporary-boost R029+0x4C04 (0E76:4C04) matched; tests: MemberRulesTests
    // C: the event (one roll-below(3) draw) is written before raise-attribute-by.
    // BUG: (-2) a member above the boost ends the call and the reduced boost carries over (FixWholePartyBoosts).
    public static void RaiseAttributeTemporarily(GameState s, int who, int attribute, int points, int hours)
    {
        who = s.Party.Resolve(who);
        if (who == Who.Everybody && s.Behaviour.FixWholePartyBoosts)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is not null)
                {
                    RaiseAttributeTemporarily(s, i, attribute, points, hours);
                }
            }
            return;
        }
        if (who == Who.Everybody)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is null)
                {
                    continue;
                }
                var excess = Attribute(s, i, attribute) - AttributeMaximum(s, i, attribute);
                if (excess > 0 && points < excess)
                {
                    return;
                }
                if (excess > 0)
                {
                    points -= excess;
                }
                RecordBoost(s, i, EventKinds.AttributeBoost, attribute, points, hours);
                AddAttribute(s, i, attribute, points);
            }
            return;
        }
        // BUG: a temporary attribute boost that is not wholly applied lowers the attribute for good: the boost is cut
        // only by the excess over the maximum and then recorded in full, but AddAttribute keeps the attribute within
        // 1..99 and under the maximum plus the largest single boost (R029+0x4E0C); the expiry takes back the recorded
        // amount, so a boost cut short (an attribute near 99, or a second boost overlapping a larger one, in either
        // order) leaves the attribute lower than before. The whole-party path above does the same. Fixed (FixBoostRecordsApplied):
        // the event keeps what was really added (set after the raise, which counts the event in its cap), so its end takes back
        // exactly that. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1).
        var gap = Attribute(s, who, attribute) - AttributeMaximum(s, who, attribute);
        if (gap > 0 && points < gap)
        {
            return;
        }
        if (gap > 0)
        {
            points -= gap;
        }
        var before = Attribute(s, who, attribute);
        var slot = RecordBoost(s, who, EventKinds.AttributeBoost, attribute, points, hours);
        AddAttribute(s, who, attribute, points);
        if (s.Behaviour.FixBoostRecordsApplied && slot >= 0 && s.Events[slot] is { } boost)
        {
            boost.Value = Attribute(s, who, attribute) - before;
        }
    }

    /// <summary>
    /// Raises a skill for about <paramref name="hours"/>, at most to 99, recorded as a
    /// <see cref="EventKinds.SkillBoost"/> event (<c>skill-temporary-drop</c>, a misnomer: it raises).
    /// Reports only with the "saintly changes" option. Original bug (−2): for each present
    /// member it adds the boost to <em>everybody</em> and records an event owned by −2, so each
    /// member gains the boost once per present member; the 99 limit is taken from an undefined
    /// record (here: skill 0) and the capped boost carries over.
    /// </summary>
    // orig: skill-temporary-drop R029+0x4B08 (0E76:4B08) draft; tests: MemberRulesTests
    // C: checked against the asm (4b08 differs in register/slot use only): raise-skill-by runs before event-create and its roll-below(3).
    // BUG: (-2) member-ability(-2) and raise-skill-by(-2) for each present member (FixWholePartyBoosts).
    // DIVERGENCE: member -2's skill is a byte before the records in the original (undefined); here 0.
    public static void RaiseSkillTemporarily(GameState s, int who, int skill, int points, int hours)
    {
        s.ReportSkillChanges = s.ShowSaintlyChanges;
        who = s.Party.Resolve(who);
        if (who == Who.Everybody && s.Behaviour.FixWholePartyBoosts)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is not null)
                {
                    RaiseSkillTemporarily(s, i, skill, points, hours);
                }
            }
        }
        else if (who == Who.Everybody)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is null)
                {
                    continue;
                }
                points = Math.Min(points, 99 - UndefinedRecordSkill);
                AddSkill(s, Who.Everybody, skill, points);
                RecordBoost(s, Who.Everybody, EventKinds.SkillBoost, skill, points, hours);
            }
        }
        else
        {
            points = Math.Min(points, 99 - Skill(s, who, skill));
            AddSkill(s, who, skill, points);
            RecordBoost(s, who, EventKinds.SkillBoost, skill, points, hours);
        }
        s.ReportSkillChanges = true;
    }

    /// <summary>What the original reads as "member −2's skill" (memory before the party records).</summary>
    private const int UndefinedRecordSkill = 0;

    /// <summary>
    /// Records a potion's weapon bonus as a <see cref="EventKinds.PotionBonus"/> event (the
    /// original never undoes it). For −2 one event per present member, all owned by −2.
    /// </summary>
    // orig: R029+0x4D24 (0E76:4D24) matched
    // C: -2 writes one event per present member, each owned by -2 (who is not replaced in the loop).
    public static void RecordPotionBonus(GameState s, int who, int type, int value, int hours)
    {
        who = s.Party.Resolve(who);
        var count = who == Who.Everybody ? s.Party.Occupied.Count() : 1;
        for (var k = 0; k < count; k++)
        {
            RecordBoost(s, who, EventKinds.PotionBonus, type, value, hours);
        }
    }

    // orig: event-create R029+0x2C4E (0E76:2C4E) draft
    // C: event-create(who, location-now, 0x63, kind, k, d, 6, roll-below(3) + h - 5, 1, 0).
    private static int RecordBoost(GameState s, int owner, int kind, int type, int points, int hours) =>
        s.Events.Create(owner, s.CurrentLocation, 0x63, kind, type, points, (int)ExpiryHandler.UndoTemporaryBoost,
            s.Random.Below(3) + hours - 5, (int)EventFlags.CallExpiryHandler, 0);

    /// <summary>
    /// Raises the weapon skills the equipped weapon and missile weapon are made for by
    /// <paramref name="points"/> for a day (a saint's help).
    /// </summary>
    // orig: gear-bonus-sums R029+0x0792 (0E76:0792) matched
    // C: weapon flag bits 1, 2, 4, 8 -> skills 0, 1, 3, 2; missile weapon 0x10, 0x20, 0x8000000 -> 4, 5, 6; each a 24-hour skill-temporary-drop, in that order.
    public static void BoostEquippedWeaponSkills(GameState s, int who, int points)
    {
        if (Inventory.Equipped(s, who, EquipmentSlot.Weapon) is var weapon and not -1)
        {
            var flags = s.Item(weapon).Flags;
            int[] skillOfBit = [0, 1, 3, 2];
            for (var bit = 0; bit < 4; bit++)
            {
                if ((flags & (1u << bit)) != 0)
                {
                    RaiseSkillTemporarily(s, who, skillOfBit[bit], points, 24);
                }
            }
        }
        if (Inventory.Equipped(s, who, EquipmentSlot.MissileWeapon) is var missile and not -1)
        {
            var flags = s.Item(missile).Flags;
            if ((flags & 0x10) != 0)
            {
                RaiseSkillTemporarily(s, who, 4, points, 24);
            }
            if ((flags & 0x20) != 0)
            {
                RaiseSkillTemporarily(s, who, 5, points, 24);
            }
            if ((flags & 0x0800_0000) != 0)
            {
                RaiseSkillTemporarily(s, who, 6, points, 24);
            }
        }
    }

    // ---- injuries -------------------------------------------------------------------

    /// <summary>
    /// Wounds a member (<c>injure</c>; −2: every present member). Strength loses
    /// rnd(mult × Str / 40 + 1) − 1 points, at least <paramref name="minStrength"/>, at most
    /// its maximum; Endurance loses rnd(mult × End / 20 + 1) − 1, at least the Strength loss
    /// and <paramref name="minEndurance"/>, at most its maximum. Neither falls below 1.
    /// </summary>
    // orig: wound-inner R039+0x026A (1462:026A) matched; tests: MemberRulesTests
    // C: -2 loops i < party-headcount over status != 0; one member is not resolved here (member-stat and raise-attribute-by resolve -1).
    public static void Injure(GameState s, int who, int minStrength, int minEndurance, int multiplier)
    {
        if (who == Who.Everybody)
        {
            for (var i = 0; i < s.Party.Slots.Count; i++)
            {
                if (s.Party.OccupiedSlot(i) is not null)
                {
                    InjureOne(s, i, minStrength, minEndurance, multiplier);
                }
            }
        }
        else
        {
            InjureOne(s, s.Party.Resolve(who), minStrength, minEndurance, multiplier);
        }
    }

    // orig: wound-inner R039+0x026A (1462:026A) matched
    // C: the current value (not the maximum) scales the loss: roll-below(mult * cur / 40 + 1) - 1, larger-of with a, smaller-of with the maximum; Endurance after the Strength change, larger-of with d then b.
    private static void InjureOne(GameState s, int who, int minStrength, int minEndurance, int multiplier)
    {
        const int strength = (int)Characters.Attribute.Strength;
        const int endurance = (int)Characters.Attribute.Endurance;
        var strengthLoss = s.Random.Below(multiplier * Attribute(s, who, strength) / 40 + 1) - 1;
        strengthLoss = Math.Min(Math.Max(strengthLoss, minStrength), AttributeMaximum(s, who, strength));
        AddAttribute(s, who, strength, -strengthLoss);
        var enduranceLoss = s.Random.Below(multiplier * Attribute(s, who, endurance) / 20 + 1) - 1;
        enduranceLoss = Math.Min(Math.Max(Math.Max(enduranceLoss, strengthLoss), minEndurance), AttributeMaximum(s, who, endurance));
        AddAttribute(s, who, endurance, -enduranceLoss);
    }
}
