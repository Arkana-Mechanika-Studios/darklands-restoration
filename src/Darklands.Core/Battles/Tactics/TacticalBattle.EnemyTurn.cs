using Darklands.Core.Characters;

namespace Darklands.Core.Battles.Tactics;

public sealed partial class TacticalBattle
{
    /// <summary>DS:214E / DS:215E: the 16 offsets an archer or caster tries for a new spot.</summary>
    private static readonly int[] SpotX = [-29, -29, -19, -19, 29, 29, 19, 19, -29, -29, -19, -19, 29, 29, 19, 19];
    private static readonly int[] SpotY = [-15, -9, -15, -9, -15, -9, -15, -9, 15, 9, 15, 9, 15, 9, 15, 9];

    /// <summary>The distance of an unseen or unwanted target.</summary>
    private const int FarAway = 0x7D00;

    /// <summary>The clip points the enemies' sight tests and missile tests leave for their next test (BattleMap.ClipResidue).</summary>
    private readonly BattleMap.ClipResidue _seesResidue = new(), _turnResidue = new();

    /// <summary>Which party members the enemies see (all of them right after the alarm).</summary>
    // orig: enemy-line-of-sight R018+0x04B6 (1F43:0006) draft (asm-verified per spec D §6.1)
    private int EnemySees(bool[] seen)
    {
        Array.Clear(seen);
        // orig: R018+0x04B6..0x0704 calls nothing but sight-line-blocked (R018+0x06AB): its tests are one run of clip tests (BattleMap.ClipResidue)
        _seesResidue.Point = default;
        var count = 0;
        var alive = Battle.Combatants.Take(Combatant.PartySlots).Count(c => c.IsAble);
        if (Battle.Alarm == 0x63)
        {
            for (var p = 0; p < Combatant.PartySlots; p++)
            {
                if (Battle[p].IsAble)
                {
                    seen[p] = true;
                    count++;
                }
            }
            Battle.Alarm = 0;
            return count;
        }
        for (var e = Combatant.PartySlots; e < Combatant.Count; e++)
        {
            var en = Battle[e];
            if (!en.IsAble || en.Held)
            {
                continue;
            }
            for (var p = 0; p < Combatant.PartySlots; p++)
            {
                var m = Battle[p];
                // BUG: OriginalBehaviour.FixCombatAcrossLevels - the members on the level SHOWN are seen, by enemies on any level: with a lone member's
                //   level shown, enemies on the party's level see him and go for him (split audit row 6)
                if (seen[p] || !m.IsAble || m.Level != (Battle.Behaviour.FixCombatAcrossLevels ? en.Level : Levels.ShownIndex))
                {
                    continue;
                }
                var dir = DirectionToward(en.Position, m.Position, false);
                var ok = en.WatchedFacingCount == 7 || en.WatchedFacings.Take(en.WatchedFacingCount).Contains(dir);
                if (ok && Map.LineBlocked(en.Position, m.Position, residue: _seesResidue) == 0)
                {
                    // C: DS:C4FD is set (only the battle file reads it).
                    EnemySawMember = true;
                    seen[p] = true;
                    count++;
                }
                if (count == alive)
                {
                    break;
                }
            }
        }
        return count;
    }

    /// <summary>
    /// The facing from one point toward another (DS:17B2 by quadrant and slope class; x is halved).
    /// The slope class is 0 flat, 1 for a ratio 2..7, else 2 — a ratio of 1 counts as steep (faithful).
    /// </summary>
    /// <param name="formation">The group-move variant: class 2 for a ratio below 2 or above 7.</param>
    private static int DirectionToward(MapPoint from, MapPoint to, bool formation)
    {
        var c = (to.X - from.X) / 2;
        var dy = to.Y - from.Y;
        var r = c == 0 ? 20 : Math.Abs(dy) * 4 / Math.Abs(c);
        var cls = r == 0 ? 0 : formation ? (r < 2 || r > 7 ? 2 : 1) : (r is >= 2 and < 8 ? 1 : 2);
        var quad = c >= 0 && dy < 0 ? 0 : c >= 0 ? 1 : dy >= 0 ? 2 : 3;
        return FacingToward[quad, cls];
    }

    /// <summary>
    /// The enemies' turn (about every 120 clock ticks): real combat starts when one sees the
    /// party; lost targets are dropped; then, nearest first, each idle enemy picks the least-engaged
    /// visible member: hand-to-hand fighters walk to it, archers shoot from 32 pixels or more (else
    /// close in or find a spot), casters cast now and then.
    /// </summary>
    // orig: enemy-move-phase R018+0x0706 (1F43:0256) draft (near-match; key conditions
    // checked against the asm per spec D §6.2)
    private void EnemyTurn()
    {
        if (Paused)
        {
            return;
        }
        if (DelayedStart && Clock < DelayedStartAt)
        {
            return;
        }
        if (Battle.DragonFight != 0)
        {
            DragonTurn();
            return;
        }
        DelayedStart = false;
        _turnRotation = (_turnRotation + 1) & 3;
        var turn = _turnRotation + 5;
        var seen = new bool[Combatant.PartySlots];
        var count = EnemySees(seen);
        if (count > 0 && !Battle.RealCombat)
        {
            Battle.RealCombat = true;
            CombatBoxRetryAt = (ushort)(Clock + 300);
            for (var i = 0; i < Combatant.Count; i++)
            {
                JoinFight(i);
            }
        }
        if (count > 0 && Battle.RealCombat)
        {
            Menus.Set(OrdersItem.Surrender, 1);
        }
        for (var e = Combatant.PartySlots; e < Combatant.Count; e++)
        {
            var en = Battle[e];
            if (!en.IsAble || en.Target == -1 || seen[en.Target])
            {
                continue;
            }
            var t = Battle[en.Target];
            if (!t.IsAble || t.Level != (Battle.Behaviour.FixCombatAcrossLevels ? en.Level : Levels.ShownIndex))
            {
                en.ClearOrders();
                CancelAction(e);
                en.Moving = false;
                en.Exchange = Exchange.None;
                en.Target = -1;
            }
            if (Battle.RealCombat && en.EnemyClass is 1 or 2)
            {
                // Archers and casters who lost their target fall back to their hand weapon and see everybody.
                BackToMelee(e);
                ReadyWeapon(e, en.DefaultWeapon, 0);
                en.Pose = Pose.Reload;
                SetPose(e, Pose.Fighting);
                en.ClearOrders();
                CancelAction(e);
                en.Frame = 0;
                count = 0;
                for (var m = 0; m < Combatant.PartySlots; m++)
                {
                    if (Battle[m].IsAble)
                    {
                        seen[m] = true;
                        count++;
                    }
                }
                en.Target = -1;
            }
        }
        if (count <= 0)
        {
            return;
        }
        for (var m = Combatant.PartySlots; m < Combatant.Count; m++)
        {
            DistanceRow(m, seen);
        }
        // Selection sort by distance (strict <): the nearest act first.
        for (var m = Combatant.PartySlots; m < Combatant.Count - 1; m++)
        {
            var min = m;
            var best = _best[m];
            for (var k = m + 1; k < Combatant.Count; k++)
            {
                if (_best[k].Cost < best.Cost)
                {
                    min = k;
                    best = _best[k];
                }
            }
            _best[min] = _best[m];
            _best[m] = best;
        }
        for (var m = Combatant.PartySlots; m < Combatant.Count; m++)
        {
            var e = _best[m].Who;
            var en = Battle[e];
            if (!(((en.Flags & TacticalFlags.NoTarget) == 0 || e == turn || turn - e == -4)
                && en.IsAble && en.Target == -1 && en.Action == CombatAction.None && !en.Held))
            {
                continue;
            }
            var list = CandidateList(e);
            if (en.EnemyClass != 2)
            {
                MeleeOrRanged(e, list, seen);
            }
            else if (Scaled(3) == 0)
            {
                Cast(e, list, seen);
            }
        }
    }

    /// <summary>The party members for enemy e: by how many enemies already go for them, then by distance.</summary>
    private (int Dist, int Count, int Who)[] CandidateList(int e)
    {
        var list = new (int Dist, int Count, int Who)[Combatant.PartySlots];
        for (var j = 0; j < Combatant.PartySlots; j++)
        {
            var n = 0;
            if (Battle[j].IsAble)
            {
                for (var k = Combatant.PartySlots; k < Combatant.Count; k++)
                {
                    if (Battle[k].Target == j)
                    {
                        n++;
                    }
                }
            }
            list[j] = (Battle.Reaches.Cost(e * 5 + j), n, j);
        }
        for (var j = 0; j < 4; j++)
        {
            var min = j;
            var tmp = list[j];
            for (var k = j + 1; k < 5; k++)
            {
                if (list[k].Count < tmp.Count || (list[k].Count == tmp.Count && list[k].Dist < tmp.Dist))
                {
                    min = k;
                    tmp = list[k];
                }
            }
            list[min] = list[j];
            list[j] = tmp;
        }
        return list;
    }

    /// <summary>Class 0 walks to a target; class 1 shoots from 32 pixels or more, else closes in; failing that the archer looks for a spot.</summary>
    private void MeleeOrRanged(int e, (int Dist, int Count, int Who)[] list, bool[] seen)
    {
        var en = Battle[e];
        // orig: R018+0x0A9F..0x0BF3: the candidates' loop calls nothing between its missile tests (R018+0x0BE7): one run of clip tests per enemy
        _turnResidue.Point = default;
        var done = false;
        for (var k = 0; k < Combatant.PartySlots && !done; k++)
        {
            var t = list[k].Who;
            if (!Battle[t].IsAble || !seen[t] || OtherLevel(e, t))
            {
                continue;
            }
            var cls = en.EnemyClass;
            if (cls == 0 || (cls == 1 && list[k].Dist < 0x20))
            {
                if (cls == 1)
                {
                    // Too close to shoot: fight hand to hand.
                    BackToMelee(e);
                    ReadyWeapon(e, en.DefaultWeapon, 0);
                    en.Pose = Pose.Reload;
                    SetPose(e, Pose.Fighting);
                    en.Frame = 0;
                }
                en.Destination = Battle[t].Position;
                en.Target = (sbyte)t;
                if (FindPath(e))
                {
                    GivePath(e);
                    en.Action = CombatAction.Walk;
                    en.PathIndex = 0;
                    en.Moving = true;
                    en.QueueOrder(CombatAction.StandardAttack);
                    // DIVERGENCE: host timing: enemy-move-phase reads the timer's clock DS:07D4 for the re-path time after the walker's path
                    //   search (R018+0x0706+0x49D), so a timer callback that comes during the turn's searches makes it one later (battle_oracle
                    //   fight [0, 0x26, 24910, 62/2/4]: the original's first turn set 672 / 677 / 753 / 736 with the clock 636, the C#'s
                    //   671 / 676 / 752 / 735 with the set-up's 635, and walker 5 re-pathed at 671 here only; read-only hooks at approach
                    //   R014+0x2CCA and a write watch on DS:D97C, round battlelead). Where the callback falls is the original's CPU time
                    //   against the timer; here the clock moves between passes only.
                    en.RepathAt = (ushort)(Scaled(90) + Clock + 30);
                    en.Flags &= ~TacticalFlags.NoTarget;
                    done = true;
                }
                else
                {
                    en.Target = -1;
                }
            }
            else if (cls == 1)
            {
                if (Map.LineBlocked(en.Position, Battle[t].Position, e, t, 0x80, _turnResidue) == 0)
                {
                    ReadyWeapon(e, en.MissileWeapon, 0x80);
                    en.Target = (sbyte)t;
                    en.Action = CombatAction.Missile;
                    en.EngageAt = Clock;
                    en.State = ActionState.Ready;
                    done = true;
                }
            }
        }
        if (!done)
        {
            if (en.EnemyClass == 1)
            {
                FindSpot(e, list);
            }
            else
            {
                en.Flags |= TacticalFlags.NoTarget;
            }
        }
    }

    /// <summary>A caster: a spell drawn from its charges; a missile spell at the midpoint toward a visible target, an area spell where it hits the fewest of its own.</summary>
    private void Cast(int e, (int Dist, int Count, int Who)[] list, bool[] seen)
    {
        var en = Battle[e];
        if (en.SpellsLeft == 0)
        {
            StopCasting(e, list, seen);
            return;
        }
        int type;
        do
        {
            type = Scaled(10);
        }
        while (type == 2 || en.SpellCharges[type] == 0);
        var power = en.SpellPowers[type];
        en.SpellCharges[type]--;
        en.SpellsLeft--;
        // orig: the cast's line tests (1D69:000C, R018+0x0706's frame) are one run of clip tests: each reads the point the previous one left
        //   (BattleMap.ClipResidue), the area counts between them (R014+0x469E) not reaching it (round battlelead: a read-only hook at
        //   R014+0xF284 in a direct call of R018+0x0706: the fourth member's line read (722, 473), left inside a furniture box by the third, and
        //   was blocked; the caster had no target and went to its hand weapon); a new caster's run begins with other leftovers
        var residue = new BattleMap.ClipResidue();
        if (type == 6)
        {
            for (var k = 0; k < Combatant.PartySlots; k++)
            {
                var t = list[k].Who;
                var tm = Battle[t];
                if (tm.IsAble && seen[t] && !OtherLevel(e, t) && Map.LineBlocked(en.Position, tm.Position, residue: residue) == 0)
                {
                    if (list[k].Dist < 0x20)
                    {
                        StopCasting(e, list, seen);
                        return;
                    }
                    BeginCast(e, type, power);
                    en.Destination = new MapPoint((en.Position.X + tm.Position.X) >> 1, (en.Position.Y + tm.Position.Y) >> 1);
                    en.Target = -1;
                    break;
                }
            }
            return;
        }
        var candidates = new (int Who, int Count, int Dist)[Combatant.PartySlots];
        // BUG: the loop sets only the line's end (DS:E0A9/E0A7, R018+0x09D5/0x09DC) and relies on its start (DS:E0A5/E0A3, set to the caster
        // at R018+0x0851); the area test it calls for the enemies (R014+0x469E, 0E76:469E) writes the start itself, from its first
        // instruction on (0E76:46E5/46EC: the centre = the member), so after a member's count the next member's line starts at the previous
        // member, not at the caster. Kept (found by f2witch2f: a member behind a wall counted as seen, the target chosen differed).
        // Decision: fix, the user's choice (2026-12-14, battle Q16): FixCasterSightFromCaster, each line from the caster. Why: the code sets the line's start at the caster, so the casters are meant to aim at whom they see, and a spell at a target behind a wall is the program's slip; nothing in the documents or the players' reports asks to keep it; the other port fixes it the same way in every preset but its bug-for-bug one; it changes play, so the Fixed rules.
        var lineStart = en.Position;
        for (var j = 0; j < Combatant.PartySlots; j++)
        {
            var m = Battle[j];
            if (m.IsAble && seen[j] && Map.LineBlocked(lineStart, m.Position, residue: residue) == 0)
            {
                var dist = candidates[j].Dist;
                for (var k = 0; k < Combatant.PartySlots; k++)
                {
                    if (list[k].Who == j)
                    {
                        dist = list[k].Dist;
                        break;
                    }
                }
                candidates[j] = (j, 0, dist);
                if (dist >= 0x20)
                {
                    var n = 0;
                    for (var k = Combatant.PartySlots; k < Combatant.Count; k++)
                    {
                        if (Battle[k].IsAble)
                        {
                            lineStart = m.Position;
                            if (Effects.InArea(m.Position, type, k))
                            {
                                n++;
                            }
                        }
                    }
                    candidates[j].Count = n;
                    // Not in the original: the Fixed rules (FixCasterSightFromCaster, battle Q16, B-a2387d): the next member's line starts
                    //   at the caster again (the clip tests' leftovers, BattleMap.ClipResidue, still run on from test to test as in the original).
                    if (Battle.Behaviour.FixCasterSightFromCaster)
                    {
                        lineStart = en.Position;
                    }
                    continue;
                }
            }
            candidates[j] = (0xFF, 0xFF, candidates[j].Dist);
        }
        for (var j = 0; j < 4; j++)
        {
            var min = j;
            var tmp = candidates[j];
            for (var k = j + 1; k < 5; k++)
            {
                if ((byte)candidates[k].Count < (byte)tmp.Count)
                {
                    min = k;
                    tmp = candidates[k];
                }
            }
            candidates[min] = candidates[j];
            candidates[j] = tmp;
        }
        if (candidates[0].Who != 0xFF)
        {
            // C: n is an uninitialised local when every candidate has the same count; the number of candidates is used.
            // DIVERGENCE: the original's n would be whatever the stack held (spec D §9.5).
            var n = Combatant.PartySlots;
            for (var j = 1; j < Combatant.PartySlots; j++)
            {
                if (candidates[j].Count != candidates[0].Count)
                {
                    n = j;
                    break;
                }
            }
            var who = candidates[Scaled(n)].Who;
            BeginCast(e, type, power);
            en.Destination = Battle[who].Position;
            en.Target = (sbyte)who;
            return;
        }
        var allNear = true;
        for (var j = 0; j < Combatant.PartySlots; j++)
        {
            // C: a candidate of 0xFF reads combatants[255]; such entries are skipped here (their dist is stale).
            if (candidates[j].Dist > 0x20 && candidates[j].Who < Combatant.Count && Battle[candidates[j].Who].IsAble)
            {
                allNear = false;
                break;
            }
        }
        if (allNear)
        {
            StopCasting(e, list, seen);
            return;
        }
        FindSpot(e, list);
    }

    /// <summary>A caster without spells (or too close) fights hand to hand from now on.</summary>
    private void StopCasting(int e, (int Dist, int Count, int Who)[] list, bool[] seen)
    {
        var en = Battle[e];
        BackToMelee(e);
        ReadyWeapon(e, en.DefaultWeapon, 0);
        en.Pose = Pose.Reload;
        SetPose(e, Pose.Fighting);
        en.Frame = 0;
        MeleeOrRanged(e, list, seen);
    }

    private void BeginCast(int e, int type, int power)
    {
        var en = Battle[e];
        // The cast pose: "PT" replaces the weapon letters of the caster's attack file.
        SlotWeapons[en.AnimationSlot] = "PT";
        en.Spell = type;
        en.SpellPower = power;
        en.Action = CombatAction.UseItem;
        en.EngageAt = Clock;
        en.State = ActionState.Ready;
    }

    /// <summary>An archer or caster looks for a spot with a line of fire; failing that it walks toward a member, then toward another enemy.</summary>
    // orig: R018+0x113A (1F43:0C8A) draft (asm-verified per spec D §6.3)
    private void FindSpot(int e, (int Dist, int Count, int Who)[] list)
    {
        var en = Battle[e];
        var found = false;
        // orig: R018+0x113A's line tests (R018+0x11B4) are one run of clip tests over its tries (BattleMap.ClipResidue; probed: the random
        // draw between the tries leaves it)
        var residue = new BattleMap.ClipResidue();
        for (var tries = 0; tries < 50 && !found; tries++)
        {
            var k = Scaled(16);
            var spot = new MapPoint(SpotX[k] + en.Position.X, SpotY[k] + en.Position.Y);
            var ok = false;
            for (var j = 0; j < Combatant.PartySlots; j++)
            {
                if (list[j].Dist != FarAway && Map.LineBlocked(spot, Battle[list[j].Who].Position, e, list[j].Who, 0x80, residue) == 0)
                {
                    ok = true;
                }
            }
            if (ok)
            {
                en.Destination = spot;
                if (FindPath(e))
                {
                    GivePath(e);
                    en.Action = CombatAction.Walk;
                    en.PathIndex = 0;
                    en.Moving = true;
                    en.RepathAt = (ushort)(Scaled(90) + Clock + 30);
                    found = true;
                }
            }
        }
        if (!found)
        {
            for (var k = 0; k < Combatant.PartySlots && !found; k++)
            {
                if (list[k].Dist == FarAway)
                {
                    continue;
                }
                en.Destination = Battle[list[k].Who].Position;
                // C: the target is set to the LIST index k, not the member (a slip; overwritten on success).
                en.Target = (sbyte)k;
                found = TryWalkCut(e);
            }
        }
        if (!found)
        {
            for (var k = Combatant.PartySlots; k < Combatant.Count && !found; k++)
            {
                if (Battle[k].IsAble && k != e)
                {
                    en.Destination = Battle[k].Position;
                    en.Target = (sbyte)k;
                    found = TryWalkCut(e);
                }
            }
        }
        if (!found)
        {
            en.Target = -1;
        }
    }

    /// <summary>A path is found and cut after 20 steps (byte 20 set to 0xFF): the enemy walks at most 20 steps before it arrives.</summary>
    private bool TryWalkCut(int e)
    {
        var en = Battle[e];
        if (!FindPath(e))
        {
            return false;
        }
        GivePath(e);
        // orig: R018+0x113A (1F43:0C8A) 0E00: `es:[e * 0xFA + 0x624C] = 0xFF` right after route-hand-over, the path array starting at 20A5:6238: byte 20.
        en.Path[20] = 0xFF;
        en.Action = CombatAction.Walk;
        en.PathIndex = 0;
        en.Moving = true;
        en.RepathAt = (ushort)(Scaled(90) + Clock + 30);
        en.Target = -1;
        return true;
    }

    /// <summary>The distances from enemy n to the members it sees (unless it already has a target), and the nearest.</summary>
    // orig: R018+0x13B2 (1F43:0F02) draft (asm-verified per spec D §6.4)
    /// <summary>FixCombatAcrossLevels: combatants a and b are on different levels (never with the switch off).</summary>
    private bool OtherLevel(int a, int b) => Battle.Behaviour.FixCombatAcrossLevels && Battle[a].Level != Battle[b].Level;

    private void DistanceRow(int n, bool[] seen)
    {
        var best = FarAway;
        var c = Battle[n];
        if (c.IsAble && c.Target == -1)
        {
            for (var i = 0; i < Combatant.PartySlots; i++)
            {
                if (Battle[i].IsAble && seen[i])
                {
                    var d = Distance((Battle[i].Position.X - c.Position.X) / 2, Battle[i].Position.Y - c.Position.Y);
                    Battle.Reaches.SetCost(n * 5 + i, d);
                    if (d < best)
                    {
                        best = d;
                    }
                }
                else
                {
                    Battle.Reaches.SetCost(n * 5 + i, FarAway);
                }
            }
        }
        _best[n] = (best, n);
    }

    /// <summary>Joining the fight: the bigger combat box when it fits.</summary>
    // orig: R018+0x1472 (1F43:0FC2) draft (byte-matched)
    private void JoinFight(int i)
    {
        var c = Battle[i];
        if (!c.IsAble)
        {
            return;
        }
        c.Flags |= TacticalFlags.InFight;
        var set = Slots[AnimationSet(i)];
        c.HalfWidth = set.CombatHalfWidth;
        c.HalfHeight = set.CombatHalfHeight;
        c.AimSetUp = c.LoopSetUp = c.RestartLoop = false;
        if (!Map.Collides(i, c.Position.X, c.Position.Y).IsFree)
        {
            c.HalfWidth = set.HalfWidth;
            c.HalfHeight = set.HalfHeight;
            c.Flags &= ~TacticalFlags.CombatBox;
        }
        else
        {
            c.Flags |= TacticalFlags.CombatBox;
        }
    }

    /// <summary>Every 300 ticks of real combat: those whose bigger box did not fit try again.</summary>
    // orig: R018+0x14FC (1F43:104C) draft (byte-matched)
    private void RetryCombatBoxes()
    {
        for (var i = 0; i < Combatant.Count; i++)
        {
            var c = Battle[i];
            if (c.IsAble && (c.Flags & TacticalFlags.InFight) != 0 && (c.Flags & TacticalFlags.CombatBox) == 0)
            {
                JoinFight(i);
            }
        }
    }
}
