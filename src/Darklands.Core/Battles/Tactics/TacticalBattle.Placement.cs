using Darklands.Core.Characters;
using Darklands.Core.Economy;

namespace Darklands.Core.Battles.Tactics;

public sealed partial class TacticalBattle
{
    /// <summary>DS:18A6 / DS:18AE: the view origin offset per arrival direction (in quarter cells).</summary>
    private static readonly sbyte[] ViewOffsetX = [0, 4, 12, 12, 0, -4, -12, -12];
    private static readonly sbyte[] ViewOffsetY = [-16, -16, 0, 16, 16, 16, 0, -16];

    /// <summary>DS:261C / DS:2628: how an encounter's box lies around its spot, by formation and facing.</summary>
    private static readonly sbyte[] BoxSideX = [-15, -15, -15, -15, 0, -16, -15, -15, -15, -15, -16, 0];
    private static readonly sbyte[] BoxSideY = [-15, -16, 0, -15, -15, -15, -15, 0, -16, -15, -15, -15];

    /// <summary>DS:DA34: the levels whose encounters were met (kept by the battlefield memory: they do not come back).</summary>
    public int EncounteredLevels { get; private set; }

    /// <summary>The view origin cell the screen should centre (DS:C866 / DS:C886) after a placement; null when the view follows the leader.</summary>
    public (int Column, int Row)? ViewOrigin { get; set; }

    /// <summary>DS:11B1: the view follows the active member (fight-tick's test); set by choosing a member, cleared by a placement and
    /// by scrolling the view.</summary>
    // orig: set by R016+0x09BC and 0x0A2C; cleared by effect-begin R014+0x4188 and R016+0x0B92
    public bool FollowsActive { get; set; }

    /// <summary>
    /// The party arrives at (x, y) facing <paramref name="dir"/>: the marching order in a
    /// five-slot formation, those that do not fit at random free spots in sight.
    /// </summary>
    // orig: effect-begin R014+0x4188 (0E76:4188) draft (spec D §8.2, asm-verified)
    public void PlaceParty(int x, int y, int dir)
    {
        if (x == -1 && y == -1)
        {
            return;
        }
        var from = new MapPoint(x, y);
        if (dir is >= 0 and < 8)
        {
            // C: signed byte divisions by 4.
            ViewOrigin = (ViewOffsetX[dir] / 4 + (x >> 5), ViewOffsetY[dir] / 4 + (y >> 4));
        }
        FollowsActive = false;
        int[] dx, dy;
        switch (dir)
        {
            case 0 or 1 or 7:
                (dx, dy) = ([-8, 8, -16, 16, 0], [0, 0, 8, 8, 8]);
                break;
            case 2:
                (dx, dy) = ([0, 0, -16, -16, -16], [5, -5, 10, -10, 0]);
                break;
            case 3 or 4 or 5:
                (dx, dy) = ([-8, 8, -16, 16, 0], [0, 0, -8, -8, -8]);
                break;
            case 6:
                (dx, dy) = ([0, 0, 16, 16, 16], [5, -5, 10, -10, 0]);
                break;
            default:
                // DIVERGENCE: directions above 7 leave the offsets uninitialised in the original; the north formation is used.
                (dx, dy) = ([-8, 8, -16, 16, 0], [0, 0, 8, 8, 8]);
                break;
        }
        foreach (var m in Battle.Combatants.Take(Combatant.PartySlots))
        {
            if (m.IsAble)
            {
                m.Position = new MapPoint(0, 0);
            }
        }
        var k = 0;
        for (var slot = 0; slot < 5 && k < MarchingOrder.Count; slot++)
        {
            var c = Battle[MarchingOrder[k]];
            c.SpriteFacing = c.Facing = dir;
            c.Position = new MapPoint(x + dx[slot], y + dy[slot]);
            if (Map.Collides(c.Index, c.Position.X, c.Position.Y).IsFree)
            {
                k++;
            }
        }
        Map.StrictWalls = true;
        var cleared = false;
        // orig: R014+0x4350..0x43AB: the random spots' line tests (1D69:000C, from R014+0x4188's frame) are one run of clip tests: the collision
        //   test between them (1462:000A) does not reach the clip test's [bp-4] / [bp-2], so each test reads the point the previous one left
        //   (a read-only hook at R014+0xF284 in a direct call of R014+0x4188, round battlelead: after the first test every one read (702, 170),
        //   inside the furniture box tested, and was blocked); tests: PlacementOrderTests
        var residue = new BattleMap.ClipResidue();
        while (k < MarchingOrder.Count)
        {
            var c = Battle[MarchingOrder[k]];
            var tries = 0;
            while (true)
            {
                // C: the x draw comes first.
                var px = Scaled(0x30) + x;
                var py = Scaled(0x18) + y;
                c.Position = new MapPoint(px, py);
                if (Map.Collides(c.Index, px, py).IsFree && Map.LineBlocked(from, c.Position, residue: residue) == 0)
                {
                    c.SpriteFacing = c.Facing = dir;
                    break;
                }
                tries++;
                if (tries > 500 && !cleared)
                {
                    ClearFurnitureAround(x, y);
                    cleared = true;
                    tries = 0;
                    continue;
                }
                if (tries > 500)
                {
                    break;
                }
            }
            k++;
        }
        Map.StrictWalls = false;
    }

    /// <summary>The furniture of the 3 × 3 cells around a point is removed (a stuck placement).</summary>
    private void ClearFurnitureAround(int x, int y)
    {
        int cx = x >> 5, cy = y >> 4;
        for (var ox = -1; ox <= 1; ox++)
        {
            for (var oy = -1; oy <= 1; oy++)
            {
                // byte 0 &= 0x0F: the furniture nibble.
                var cell = Levels.Shown[cx + ox, cy + oy];
                Levels.Shown[cx + ox, cy + oy] = cell.WithFurniture(0, cell.FurnitureOrientation);
            }
        }
        _redraw = true;
    }

    /// <summary>
    /// Places combatant <paramref name="who"/> around a spot facing away from the spot's direction:
    /// enemies try the 12 offsets from the far end; members the first 12, then random spots in sight.
    /// </summary>
    // orig: place-nearby R024+0x08F2 (1EF8:08F2) draft (asm-verified per spec D §8.3; the draft
    // tries 13 offsets for members, the asm 12)
    private bool PlaceAround(int who, MapPoint spot, int dir)
    {
        var c = Battle[who];
        var saved = c.Position;
        c.Facing = c.SpriteFacing = (dir - 4) & 7;
        int[] dx, dy;
        switch (dir)
        {
            case 0:
                (dx, dy) = ([0, -12, 12, 0, -12, 12, 0, -12, 12, 0, -12, 12, 12], [0, 0, 0, -8, -8, -8, -16, -16, -16, -24, -24, -24, -32]);
                break;
            case 2:
                (dx, dy) = ([0, 0, 0, 12, 12, 12, 24, 24, 24, 36, 36, 36, 48], [0, -8, 8, 0, -8, 8, 0, -8, 8, 0, -8, 8, 8]);
                break;
            case 4:
                (dx, dy) = ([0, 12, -12, 0, 12, -12, 0, 12, -12, 0, 12, -12, -12], [0, 0, 0, 8, 8, 8, 16, 16, 16, 24, 24, 24, 32]);
                break;
            case 6:
                (dx, dy) = ([0, 0, 0, -12, -12, -12, -24, -24, -24, -36, -36, -36, -48], [0, 8, -8, 0, 8, -8, 0, 8, -8, 0, 8, -8, -8]);
                break;
            default:
                // DIVERGENCE: odd directions read stack garbage in the original; the next even direction's offsets are used.
                return PlaceAround(who, spot, (dir + 1) & 6);
        }
        bool Free(int i)
        {
            c.Position = new MapPoint(spot.X + dx[i], spot.Y + dy[i]);
            return Map.Collides(who, c.Position.X, c.Position.Y).IsFree;
        }
        if (who < Combatant.PartySlots)
        {
            for (var i = 0; i < 12; i++)
            {
                if (Free(i))
                {
                    return Placed();
                }
            }
            // R024+0x0B2E..0x0C17: 501 random spots (the count is raised after each, then tested: > 500 ends), then with the furniture
            // around the spot cleared 501 more
            var cleared = false;
            for (var i = 0; ;)
            {
                c.Position = new MapPoint(Scaled(48) + spot.X, Scaled(24) + spot.Y);
                if (Map.Collides(who, c.Position.X, c.Position.Y).IsFree && Map.LineBlocked(spot, c.Position) == 0)
                {
                    return Placed();
                }
                if (++i <= 500)
                {
                    continue;
                }
                if (cleared)
                {
                    break;
                }
                ClearFurnitureAround(spot.X, spot.Y);
                Levels.Changed = true;
                cleared = true;
                i = 0;
            }
        }
        else
        {
            for (var i = 12; i >= 1; i--)
            {
                if (Free(i))
                {
                    return Placed();
                }
            }
        }
        c.Position = saved;
        return false;

        bool Placed()
        {
            c.Home = c.Position;
            return true;
        }
    }

    /// <summary>The enemies already in records 5..12 are placed around the spot; from now on hidden encounters are checked.</summary>
    // orig: R025+0x0CFC (1EF8:0CFC) draft
    private void PlaceInitialEnemies()
    {
        ActivationsEnabled = true;
        // BUG: OriginalBehaviour.FixFollowersOnShownLevel - the followers are placed on the level SHOWN when the delay ends: with the view on a
        //   member left on the old level they appear there, and the end test turns him Away (split audit row 9)
        int? shownBefore = null;
        if (Battle.Behaviour.FixFollowersOnShownLevel && Levels.PartyIndex != Levels.ShownIndex && Battle.PartyLevel >= 0 && Battle.PartyLevel < Levels.Count)
        {
            shownBefore = Levels.ShownIndex;
            SwitchLevel(Battle.PartyLevel);
        }
        for (var i = Combatant.PartySlots; i < Combatant.Count; i++)
        {
            var c = Battle[i];
            if (c.Status == CharacterStatus.Empty)
            {
                continue;
            }
            // the fix (fix.battle.arrival-foes-stay, B-4595d9): the original places every enemy at the stairs, also one already on the party's floor;
            //   fixed: the followers only, those on the party's floor stay where they are
            if (Battle.Behaviour.FixArrivalFoesStay && c.Level == Battle.PartyLevel)
            {
                continue;
            }
            c.Level = Levels.ShownIndex;
            if (!PlaceAround(i, InitialEnemySpot.Position, InitialEnemySpot.Direction))
            {
                c.Status = CharacterStatus.Empty;
            }
        }
        ActivationsAt = Clock;
        if (shownBefore is { } before)
        {
            SwitchLevel(before);
        }
    }

    /// <summary>
    /// Hidden encounters on the party's level: one whose spot a member sees, or comes near
    /// enough to (stealth + streetwise), is placed and removed from the list.
    /// </summary>
    // orig: trigger-check R014+0x4442 (0E76:4442) draft (spec D §1.10, asm-verified)
    // DIVERGENCE: host timing: trigger-check reads the timer's clock DS:07D4 for the next check after its searches, so a timer callback
    //   that comes during them makes it one later (gen-carry-12: the first check after the in-battle save, at 40756, set DS:DA4F = 40877
    //   with the clock 40757 at its end, and every later check kept the step; a read-only hook in the original at R014+0x05BD / 0x05C1).
    //   Where that callback falls is the original's CPU time against the timer; here the clock moves between passes only.
    //   The tester gives the C# where it landed (tools/oracle/timer_marks.py, lockstep.py --timer-marks: the clock rise -8 at the read):
    //   with it gen-carry-12, -14, -29 and -32 agree in every tick, state and file.
    private bool CheckActivations()
    {
        var result = false;
        // BUG: the encounters of the party's level are checked at the places of every member (trigger-check R014+0x4442, only while
        //   DS:11CA == DS:C623): a lone member on another level, at the coordinates of an encounter's sight on the party's level,
        //   finds it (party-split audit row 23): its enemies appear on the party's level, facing a spot where nobody stands.
        //   Decision: fix, the user's choice (2026-12-15, battle Q28): OriginalBehaviour.FixEncountersFoundOnPartyFloor, only members
        //   on the party's level find its encounters (Finds). Why: an encounter is found by someone who can see it or come near it,
        //   on its own level; a member on another level waking it is the one-level slip again; it changes play, so the Fixed rules.
        var list = Levels.Activations[Levels.ShownIndex];
        if (Battle.PartyLevel == Levels.ShownIndex && ActivationsEnabled && Running && list.Count != 0)
        {
            var k = 0;
            while (k < list.Count)
            {
                var rec = list[k];
                var found = -1;
                if (rec.X >= 0 && !Levels.Shown[rec.X >> 5, rec.Y >> 4].IsVoid)
                {
                    var spot = new MapPoint(rec.X, rec.Y);
                    for (var i = 0; i < Combatant.PartySlots && found < 0; i++)
                    {
                        var c = Battle[i];
                        if (Finds(c) && Map.LineBlocked(spot, c.Position) == 0)
                        {
                            found = i;
                        }
                    }
                    for (var i = 0; i < Combatant.PartySlots && found < 0; i++)
                    {
                        var c = Battle[i];
                        if (Finds(c) && Distance((rec.X - c.Position.X) / 2, rec.Y - c.Position.Y) < c.Skills[15] + c.Skills[16])
                        {
                            found = i;
                        }
                    }
                }
                if (found < 0)
                {
                    k++;
                    continue;
                }
                result = PlaceEnemies(0, rec, found);
                // orig: R014+0xD2CE (19CD:1D5E) matched (the record removed, the rest moved down)
                list.RemoveAt(k);
            }
        }
        // orig: R014+0x459E: DS:DA4F = DS:07D4 + 0x78, the clock read anew at the check's end (the tester's rise -8: the callbacks a long
        //   check had, timer_marks.py; none in play: ClockPhase is null there)
        ClockPhase?.Invoke(-8);
        ActivationsAt = (ushort)(Clock + 120);
        return result;

        // an able member; in the fixed rules (fix.battle.encounters-party-floor) only one on the party's level
        bool Finds(Combatant c) => c.IsAble && (!Battle.Behaviour.FixEncountersFoundOnPartyFloor || c.Level == Battle.PartyLevel);
    }

    /// <summary>
    /// Places an encounter's enemies (mode 0, facing the member who found them) or the next
    /// reinforcement wave (mode 1) into the free records 5..12: each kind into one of the two enemy
    /// animation slots, at the corner of its box first, then at random spots in sight of the spot.
    /// </summary>
    // orig: enemy-placement-entry R025+0x0000 (1EF8:0000) draft (decoded fully per the draft notes;
    // the placement part asm-verified per spec D §8.4: the flags word is masked with 0xFE00, the draft clears only 5 bits)
    // DIVERGENCE: the palettes (ENEMYPAL.DAT ranges) are the screen's; in mode 1 the original adds money from an
    // uninitialised encounter pointer — no money is added here.
    private bool PlaceEnemies(int mode, EnemyGroup? encounter, int who)
    {
        // BUG: a reinforcement wave (mode 1, after a kill) is placed on the level SHOWN from its .enm (R025+0x0000, DS:A6B4 =
        //   DS:11CA): with a lone member's level shown it lands on his level (party-split audit row 8), with that level's enemy
        //   kinds, walls and sight: inside walls there, or another kind. Decision: fix as data safety, the user's choice (2026-12-15,
        //   battle Q29): OriginalBehaviour.FixWaveOnPartyFloor, the wave is placed on the party's level, the view switched to it for
        //   the placement and back (as the followers' switch, fix.battle.followers-shown-level). Why: the same slip in the same
        //   placement code as the followers and the woken, both data safety; a wave stuck in a wall keeps the battle from ending, so
        //   the party must flee and loses the field's loot.
        int? shownBefore = null;
        if (mode == 1 && Battle.Behaviour.FixWaveOnPartyFloor && Levels.ShownIndex != Battle.PartyLevel
            && Battle.PartyLevel >= 0 && Battle.PartyLevel < Levels.Count)
        {
            shownBefore = Levels.ShownIndex;
            SwitchLevel(Battle.PartyLevel);
        }
        var placed = PlaceEnemiesOnShownLevel(mode, encounter, who);
        if (shownBefore is { } before)
        {
            SwitchLevel(before);
        }
        return placed;
    }

    /// <summary>enemy-placement-entry itself: the placement on the level shown.</summary>
    private bool PlaceEnemiesOnShownLevel(int mode, EnemyGroup? encounter, int who)
    {
        MapPoint origin;
        int spread, facing;
        sbyte[] types, counts;
        if (mode == 0 && encounter is not null)
        {
            origin = new MapPoint(encounter.X, encounter.Y);
            spread = encounter.Spread;
            types = encounter.Kinds;
            counts = encounter.Counts;
            facing = DirectionToward(origin, Battle[who].Position, false);
        }
        else if (WaveGroup is { } wave)
        {
            origin = new MapPoint(wave.ReinforcementX, wave.ReinforcementY);
            spread = wave.ReinforcementSpread;
            types = [wave.ReinforcementKind];
            counts = [wave.ReinforcementBatch];
            facing = wave.ReinforcementFacing;
        }
        else
        {
            return false;
        }
        var placed = false;
        var kinds = Field.Forces.Kinds[Levels.ShownIndex];
        for (var g = 0; g < types.Length; g++)
        {
            if (types[g] == -1 || types[g] >= kinds.Count)
            {
                continue;
            }
            var kind = kinds[types[g]];
            for (var j = 0; j < counts[g]; j++)
            {
                var si = Array.FindIndex(Battle.Combatants, Combatant.PartySlots, Combatant.Count - Combatant.PartySlots, c => c.Status == CharacterStatus.Empty);
                if (si < 0)
                {
                    continue;
                }
                var identity = kind.Identity;
                int slot;
                if (identity == EnemySlotIdentity[0])
                {
                    slot = 5;
                }
                else if (identity == EnemySlotIdentity[1])
                {
                    slot = 6;
                }
                else if (EnemySlotIdentity[0] == -1)
                {
                    slot = 5;
                    EnemySlotIdentity[0] = identity;
                }
                else if (EnemySlotIdentity[1] == -1)
                {
                    slot = 6;
                    EnemySlotIdentity[1] = identity;
                }
                else
                {
                    continue;
                }
                SlotCodes[slot] = kind.Image;
                // DS:C28D[slot] = the kind on this level; DS:C23E[slot] = its level mask (the levels it follows the party to).
                _slotKind[slot] = types[g];
                _slotFollows[slot] = kind.LevelMask;
                CombatantSetup.FromEnemy(Battle, si, kind, Levels.ShownIndex, facing, slot, mode == 0);
                var c = Battle[si];
                // C: DS:C1C1 of the slot = the kind's base load (only the battle file reads it).
                c.PlacedBaseLoad = kind.BaseLoad;
                c.Appearance = kind.Appearance;
                kind.Palettes.CopyTo(c.Palettes, 0);
                c.EndsBattleWhenKilled = kind.EndsBattleWhenKilled != 0;
                c.SpellsLeft = 0;
                for (var k = 0; k < 10; k++)
                {
                    if (k != 2)
                    {
                        c.SpellsLeft += kind.Components[k];
                    }
                    c.SpellCharges[k] = kind.Components[k];
                    c.SpellPowers[k] = kind.ComponentQualities[k];
                }
                if (kind.MissileFlag != 0)
                {
                    // DS:D680: a missile user may move to the other slot when it holds its melee look (identity = this appearance).
                    c.PreferredSlot = -1;
                    if (slot == 5)
                    {
                        if (c.Appearance == EnemySlotIdentity[1])
                        {
                            c.PreferredSlot = 6;
                        }
                    }
                    else if (c.Appearance == EnemySlotIdentity[0])
                    {
                        c.PreferredSlot = 5;
                    }
                }
                if (kind.Class != 2)
                {
                    var weapon = kind.MissileFlag == 0 ? c.DefaultWeapon : c.MissileWeapon;
                    ReadyWeapon(si, weapon, kind.MissileFlag);
                }
                else
                {
                    SlotWeapons[slot] = "PT";
                }
                var p = kind.PlacementBoxBase + facing / 2 * 3;
                p = Math.Clamp(p, 0, BoxSideX.Length - 1);
                int a = BoxSideX[p], b = BoxSideY[p];
                var w2 = spread * 2;
                var w1 = spread;
                var baseX = origin.X - (a < 0 ? w2 : 0);
                var baseY = origin.Y - (b < 0 ? w1 : 0);
                var rx = w2 << (a & 1);
                var ry = w1 << (b & 1);
                c.Flags = (TacticalFlags)((ushort)c.Flags & 0xFE00) | TacticalFlags.InFight | TacticalFlags.CombatBox;
                c.Place = PlaceAction.None;
                c.Moving = false;
                c.QueuedEndurance = c.QueuedStrength = 0;
                c.DamageShown = 0;
                c.GaveUp = false;
                c.WasHit = false;
                c.DamageNumber = 0;
                c.State = ActionState.Idle;
                c.Action = CombatAction.None;
                c.Exchange = Exchange.Placed;
                c.WatchedFacingCount = 7;
                if (_library.Sizes(kind.Image) is { } sizes)
                {
                    Slots[slot].SetSizes(sizes.HalfWidth, sizes.HalfHeight, sizes.CombatHalfWidth, sizes.CombatHalfHeight);
                }
                c.HalfWidth = Slots[slot].CombatHalfWidth;
                c.HalfHeight = Slots[slot].CombatHalfHeight;
                int tries;
                for (tries = 0; tries <= 500; tries++)
                {
                    if (tries == 0)
                    {
                        c.Position = new MapPoint(baseX, baseY);
                    }
                    else
                    {
                        // C: the x draw comes first.
                        var x = Scaled(rx) + baseX;
                        var y = Scaled(ry) + baseY;
                        c.Position = new MapPoint(x, y);
                    }
                    if (Map.Collides(si, c.Position.X, c.Position.Y).IsFree && Map.LineBlocked(origin, c.Position) == 0)
                    {
                        break;
                    }
                }
                if (tries > 500)
                {
                    c.Status = CharacterStatus.Empty;
                }
                else
                {
                    placed = true;
                    if (mode == 0 && encounter is not null && encounter.HasReinforcements == 1)
                    {
                        WavesEnabled = true;
                        WaveGroup = encounter.Clone();
                    }
                    c.Pose = Pose.Reload;
                    SetPose(si, Pose.Walking);
                    c.Frame = 0;
                    DragonWeaponForFight(si);
                }
                c.Home = c.Position;
                if (StaleDestinations is not null && StaleDestinations.Remove(si, out var stale))
                {
                    c.Destination = stale;
                }
            }
        }
        if (!placed)
        {
            return false;
        }
        _redraw = true;
        Menus.Set(OrdersItem.EnemyInfo, 1);
        EncounteredLevels |= 1 << Levels.ShownIndex;
        Levels.Changed = true;
        if (mode == 0 && encounter is not null)
        {
            Purse = AddMoney(Purse, encounter.Florins, encounter.Groschen, encounter.Pfennigs);
        }
        return true;
    }

    /// <summary>DS:C28D / DS:C23E per animation slot: the enemy kind (index on the level) it shows and the levels that kind follows the party to.</summary>
    private readonly int[] _slotKind = new int[7];
    private readonly int[] _slotFollows = new int[7];

    private int EnemyKindOfSlot(int slot) => _slotKind[slot];

    private int EnemyFollows(int slot) => _slotFollows[slot];

    /// <summary>The encounter's money into the loot purse (pfennigs carry at 12, groschen at 20).</summary>
    private static Money AddMoney(Money purse, int florins, int groschen, int pfennigs)
    {
        int fl = purse.Florins, gr = purse.Groschen, pf = purse.Pfennigs + pfennigs;
        if (pf >= 12)
        {
            gr += pf / 12;
            pf %= 12;
        }
        gr += groschen;
        if (gr >= 20)
        {
            fl += gr / 20;
            gr %= 20;
        }
        fl += florins;
        return new Money((short)fl, (short)gr, (short)pf);
    }

    /// <summary>fight-recovery's search: a woken member is put on a free spot right of / below where it lay, in sight.</summary>
    // orig: fight-recovery R014+0x0DEE (0E76:0DEE) draft (spec D §1.7, asm-verified)
    private void PlaceWoken(int i)
    {
        var c = Battle[i];
        // BUG: OriginalBehaviour.FixWokenOnOtherLevel - the free spot is searched with the walls and sight of the level SHOWN, then next to
        //   any able member on any level: a member woken on another level can land in a wall of his own (split audit row 15)
        var own = Battle.Behaviour.FixWokenOnOtherLevel && c.Level >= 0 && c.Level < Levels.Count;
        int? shownBefore = null;
        if (own && !Levels.IsShown(c))
        {
            shownBefore = Levels.ShownIndex;
            SwitchLevel(c.Level);
        }
        var first = true;
        var any = false;
        var anchor = i;
        var r = 16;
        var tries = 0;
        var from = c.Position;
        Map.StrictWalls = true;
        while (true)
        {
            var x = Scaled(r) + from.X;
            var y = Scaled(r) + from.Y;
            c.Position = new MapPoint(x, y);
            if (Map.Collides(i, x, y).IsFree && (any || Map.LineBlocked(from, c.Position) == 0))
            {
                break;
            }
            tries++;
            if (tries <= 75)
            {
                continue;
            }
            tries = 0;
            r += 8;
            if (r <= 60)
            {
                continue;
            }
            if (first)
            {
                anchor = 0;
                first = false;
            }
            if (anchor >= Combatant.PartySlots)
            {
                r = 30;
                any = true;
            }
            else if (Battle[anchor].IsAble && !(own && Battle[anchor].Level != c.Level))
            {
                from = Battle[anchor].Position;
                anchor++;
                r = 16;
            }
            else
            {
                anchor++;
            }
        }
        Map.StrictWalls = false;
        if (shownBefore is { } before)
        {
            SwitchLevel(before);
        }
        _view.RowChanged(i);
    }
}
