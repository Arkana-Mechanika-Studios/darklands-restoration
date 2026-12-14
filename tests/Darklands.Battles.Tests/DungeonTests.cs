using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>Doors, secret doors, chests, locks and stairs of generated battlefields, driven through the battle's own rules.</summary>
public sealed class DungeonTests
{
    private const int DoorsAt = 0x1F54, DoorOpenAt = 0x33D3, TriggersAt = 0x2186, RegionsAt = 0x300E, StairsAt = 0x2FB8;

    private static (Presentation.Battles.BattleScreen Screen, TacticalBattle Tactics) Start(int battlefield, int seed)
    {
        var (screen, tactics) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(battlefield, seed, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]));
        if (tactics.Paused)
        {
            tactics.TogglePause();
        }
        // The frame drawn after the first tick would open the leader's order mode (and pause): these tests give their orders themselves.
        tactics.PendingOrderMember = -1;
        return (screen, tactics);
    }

    private static void Run(TacticalBattle tactics, int ticks)
    {
        for (var t = 0; t < ticks; t++)
        {
            tactics.Battle.Clock++;
            tactics.Iterate();
        }
    }

    /// <summary>With DUNGEON_SHOTS set to a folder, the screen as it stands is saved there (to look at the doors, chests and stairs).</summary>
    private static void Shot(Presentation.Battles.BattleScreen screen, string name)
    {
        if (Environment.GetEnvironmentVariable("DUNGEON_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            var p = screen.Tactics!.Battle[screen.Tactics.Battle.Leader].Position;
            screen.Tactics.ViewOrigin = (p.Column, p.Row);
            screen.Draw();
            screen.SaveScreen(Path.Combine(folder, name + ".png"));
        }
    }

    private static MapPoint Centre(BattlefieldLevel level, int at) =>
        new(level.GetWord(at) + level.GetByte(at + 4) / 2, level.GetWord(at + 2) + level.GetByte(at + 5) / 2);

    /// <summary>The level's wall lists were relocated: each starts with a cell word (x &lt;&lt; 8 | y) and ends with −1.</summary>
    [Fact]
    public void TheWallListsAreRelocated()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x0A, 777);
        var level = tactics.Levels.Shown;
        Assert.True(level.GetByte(0x2488) > 0);
        for (var k = 0; k < level.GetByte(0x2488); k++)
        {
            var at = (ushort)level.GetWord(0x248A + 2 * k);
            Assert.InRange(at, 0x24C6, 0x2FB6);
            var w = (ushort)level.GetWord(at);
            Assert.True(w == 0xFFFF || (w >> 8) < 40 && (w & 0xFF) < 40, $"list {k} starts with {w:X4}");
        }
    }

    /// <summary>A member at a shut door: Use Door is offered in order mode; ordered, the door opens (its flag and the wall's door bit).</summary>
    [Fact]
    public void AMemberOpensADoor()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x00, 1234);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        var k = Enumerable.Range(0, level.GetByte(0x1F52)).First(d => level.GetWord(DoorsAt + 14 * d) > 0 && level.GetByte(DoorsAt + 14 * d + 7) == 0);
        var leader = b.Leader;
        b[leader].Position = Centre(level, DoorsAt + 14 * k);
        Run(tactics, 16);
        Assert.True((b[leader].Flags & TacticalFlags.InDoorway) != 0, "stands in the doorway");
        Assert.Equal(k, b[leader].Door);
        tactics.EnterOrderMode(leader);
        Assert.True(tactics.Menus.On(OrdersItem.UseDoor));
        Shot(screen, "door-shut");
        var opens = b[leader].DoorOpens;
        tactics.OrderPlace(leader, PlaceAction.UseDoor);
        tactics.TogglePause();
        Run(tactics, 16);
        Shot(screen, "door-open");
        Assert.Equal(opens ? 1 : 0, level.GetByte(DoorOpenAt + k));
    }

    /// <summary>R023+0x0362..0x0368: a door wakes an encounter of its wall group only when the encounter's X (+0x00) is above 0; a disabled one (X negative) stays.</summary>
    [Fact]
    public void ADoorLeavesADisabledEncounterWaiting()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x5E, 4545);
        var level = tactics.Levels.Shown;
        var door = Enumerable.Range(0, level.GetByte(0x1F52)).First(d => (sbyte)level.GetByte(DoorsAt + 14 * d + 6) >= 0);
        var wall = (sbyte)level.GetByte(DoorsAt + 14 * door + 6);
        typeof(TacticalBattle).GetProperty(nameof(TacticalBattle.ActivationsEnabled))!.SetValue(tactics, true);
        var list = tactics.Levels.Activations[tactics.Battle.LevelShown];
        list.RemoveAll(g => g.Room == wall);
        var disabled = new EnemyGroup { X = -528, Y = 200, Spread = 16, Room = wall };
        list.Add(disabled);
        void Toggle() => typeof(TacticalBattle).GetMethod("ToggleDoor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(tactics, [door, tactics.Battle.Leader]);
        Toggle();
        Assert.Contains(disabled, list);
        disabled.X = 528;
        Toggle();
        Assert.DoesNotContain(disabled, list);
    }

    /// <summary>R014+0xDC4E..0xDC54: a member stepping into a door gets the place-changed bit 0x08; after the row redraw (R014+0xDD09) the
    /// common tail R014+0xDD17 clears it again, as it does on every pass of a member.</summary>
    [Fact]
    public void EnteringADoorLeavesThePlaceChangedBitClear()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x5E, 4545);
        var level = tactics.Levels.Shown;
        var door = Enumerable.Range(0, level.GetByte(0x1F52)).First(d => (short)level.GetWord(DoorsAt + 14 * d) > 0
            && level.GetByte(DoorsAt + 14 * d + 4) > 0 && level.GetByte(DoorsAt + 14 * d + 5) > 0);
        var at = DoorsAt + 14 * door;
        var c = tactics.Battle[Enumerable.Range(0, Combatant.PartySlots).First(i => tactics.Battle[i].IsAble)];
        c.Position = new MapPoint(level.GetWord(at), level.GetWord(at + 2));
        c.Flags &= ~(TacticalFlags.InDoorway | TacticalFlags.PlaceChanged);
        typeof(TacticalBattle).GetMethod("PartyLocations", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(tactics, []);
        Assert.True((c.Flags & TacticalFlags.InDoorway) != 0);
        Assert.Equal(door, c.Door);
        Assert.True((c.Flags & TacticalFlags.PlaceChanged) == 0);
    }

    /// <summary>R014+0x48CA: an enemy's path search whose goal is blocked still leaves through R014+0x4B5A, which puts the doors back to the
    /// flags DS:E0C0 kept at the last search that opened them (here none: every door shuts again).</summary>
    [Fact]
    public void AnEnemySearchWithABlockedGoalPutsTheDoorsBack() => SearchWithABlockedGoal(fixOn: false, expectedOpen: 0);

    /// <summary>Battle Q15 (B-e1ca2c, FixDoorsKeptOnFailedPlan, the Fixed rules): the search whose goal is blocked opened no door, and puts
    /// none back: the door the party opened stays open.</summary>
    [Fact]
    public void InTheFixedRulesAnEnemySearchWithABlockedGoalLeavesTheDoors() => SearchWithABlockedGoal(fixOn: true, expectedOpen: 1);

    private static void SearchWithABlockedGoal(bool fixOn, int expectedOpen)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x00, 1234);
        tactics.Battle.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        tactics.Battle.Behaviour.FixDoorsKeptOnFailedPlan = fixOn;
        var level = tactics.Levels.Shown;
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var twins = (bool[])typeof(TacticalBattle).GetField("_twinDoor", any)!.GetValue(tactics)!;
        var door = Enumerable.Range(0, level.GetByte(0x1F52)).First(d => !twins[d] && level.GetWord(DoorsAt + 14 * d) > 0 && level.GetByte(DoorsAt + 14 * d + 7) == 0);
        typeof(TacticalBattle).GetMethod("SetDoor", any)!.Invoke(tactics, [door, true, false]);
        Assert.Equal(1, level.GetByte(DoorOpenAt + door));
        var b = tactics.Battle;
        var enemy = b[Combatant.PartySlots];
        enemy.Status = CharacterStatus.Able;
        enemy.Level = b.LevelShown;
        enemy.Target = -1;
        enemy.Position = new MapPoint(b[b.Leader].Position.X + 40, b[b.Leader].Position.Y);
        enemy.Destination = b[b.Leader].Position;
        var found = (bool)typeof(TacticalBattle).GetMethod("FindPath", any)!.Invoke(tactics, [Combatant.PartySlots])!;
        Assert.False(found);
        Assert.Equal(expectedOpen, level.GetByte(DoorOpenAt + door));
    }

    /// <summary>
    /// Battle Q16 (B-a2387d, FixCasterSightFromCaster): an enemy caster with two members to choose from, one he sees (A) and one
    /// behind a wall from him that A sees (B). In the original the line to B starts at A, so B counts as seen and is chosen
    /// now and then; in the Fixed rules every line starts at the caster and B is never chosen. The places are searched for on
    /// a castle level.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEnemyCasterAimsOnlyAtWhomHeSeesInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x00, 1234);
        var b = tactics.Battle;
        b.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        b.Behaviour.FixCasterSightFromCaster = fixOn;
        var map = tactics.Map;
        var centre = b[b.Leader].Position;
        var points = new List<MapPoint>();
        for (var dy = -160; dy <= 160; dy += 8)
        {
            for (var dx = -240; dx <= 240; dx += 8)
            {
                points.Add(new MapPoint(centre.X + dx, centre.Y + dy));
            }
        }
        int Blocked(MapPoint from, MapPoint to) => map.LineBlocked(from, to, residue: new BattleMap.ClipResidue());
        static bool Far(MapPoint p, MapPoint q) => Math.Abs(p.X - q.X) + Math.Abs(p.Y - q.Y) >= 0x60;
        (MapPoint C, MapPoint A, MapPoint B)? found = null;
        foreach (var c in points.Where((_, i) => i % 7 == 0))
        {
            foreach (var bp in points.Where(p => Far(c, p) && Blocked(c, p) != 0))
            {
                var a = points.FirstOrDefault(p => Far(c, p) && Far(p, bp) && Blocked(c, p) == 0 && Blocked(p, bp) == 0, new MapPoint(-1, -1));
                if (a.X != -1)
                {
                    found = (c, a, bp);
                    break;
                }
            }
            if (found is not null)
            {
                break;
            }
        }
        Assert.NotNull(found);
        var (casterAt, aAt, bAt) = found.Value;
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            b[i].Status = i < 2 ? CharacterStatus.Able : CharacterStatus.Empty;
            b[i].Level = b.LevelShown;
        }
        b[0].Position = aAt;
        b[1].Position = bAt;
        var e = Combatant.PartySlots;
        for (var k = e; k < Combatant.Count; k++)
        {
            b[k].Status = CharacterStatus.Empty;
        }
        var caster = b[e];
        caster.Status = CharacterStatus.Able;
        caster.Level = b.LevelShown;
        caster.Position = casterAt;
        var list = Enumerable.Range(0, Combatant.PartySlots).Select(k => (Dist: 0x40, Count: 0, Who: k)).ToArray();
        var seen = new bool[Combatant.Count];
        seen[0] = seen[1] = true;
        var cast = typeof(TacticalBattle).GetMethod("Cast", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var chosen = new HashSet<int>();
        for (var n = 0; n < 40; n++)
        {
            Array.Clear(caster.SpellCharges);
            caster.SpellCharges[0] = 9;
            caster.SpellsLeft = 9;
            caster.Target = -1;
            cast.Invoke(tactics, [e, list, seen]);
            chosen.Add(caster.Target);
        }
        if (fixOn)
        {
            Assert.DoesNotContain(1, chosen);
            Assert.Contains(0, chosen);
        }
        else
        {
            Assert.Contains(1, chosen);
        }
    }

    /// <summary>
    /// Battle Q17 (B-43d98d, FixRepathFirstStep): a walker whose re-plan time has come re-plans; the step it had queued from its
    /// old route (here a step away from the new goal) is the one taken in the original, the new route's first in the Fixed rules.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWalkerThatRePlansStartsTheNewRouteAtItsFirstStepInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x00, 1234);
        var b = tactics.Battle;
        b.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        b.Behaviour.FixRepathFirstStep = fixOn;
        const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic;
        var findPath = typeof(TacticalBattle).GetMethod("FindPath", any)!;
        var approach = typeof(TacticalBattle).GetMethod("Approach", any)!;
        var givePath = typeof(TacticalBattle).GetMethod("GivePath", any)!;
        var w = b.Leader;
        var c = b[w];
        c.Target = -1;
        // two goals around the walker that it has a way to, whose ways start with different steps: the old route's and the new route's
        int FirstStepTo(MapPoint goal)
        {
            c.Destination = goal;
            if (!(bool)findPath.Invoke(tactics, [w])! || tactics.Paths.PathLength <= 1)
            {
                return -1;
            }
            // the route as the walker holds it (GivePath packs each byte with its sprite facing)
            givePath.Invoke(tactics, [w]);
            return c.Path[0];
        }
        var start = c.Position;
        var goals = new List<(MapPoint Goal, int Step)>();
        for (var dy = -64; dy <= 64; dy += 16)
        {
            for (var dx = -96; dx <= 96; dx += 16)
            {
                var goal = new MapPoint(start.X + dx, start.Y + dy);
                if (Math.Abs(dx) + Math.Abs(dy) >= 48 && FirstStepTo(goal) is var s and >= 0 and not 0xFF)
                {
                    goals.Add((goal, s));
                }
            }
        }
        var (oldGoal, oldStep) = goals.First();
        var (newGoal, newStep) = goals.First(g => g.Step != oldStep);
        Array.Fill(c.Path, (byte)0xFF);
        c.Path[0] = (byte)oldStep;
        c.PathIndex = 0;
        c.QueuedStep = -1;
        c.Moving = true;
        c.Destination = newGoal;
        c.RepathAt = 0;
        approach.Invoke(tactics, [w]);
        Assert.Equal(fixOn ? newStep : oldStep, c.QueuedStep);
        Assert.Equal(0, c.PathIndex);
        Assert.Equal(newStep, c.Path[0]);
    }

    /// <summary>
    /// Battle Q18 (B-71b924, FixGroupMoveShortRoute): a long group move whose lead has a route of fewer than 2 steps faces its
    /// formation by bytes read before the route (here the fighter before the lead: his route's last two bytes) in the original;
    /// in the Fixed rules toward the point. A route of 2 steps or more faces by its own steps in both.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AGroupMoveWithTooShortARouteFacesTowardThePointInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x00, 1234);
        var b = tactics.Battle;
        b.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        b.Behaviour.FixGroupMoveShortRoute = fixOn;
        const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        var facing = typeof(TacticalBattle).GetMethod("FacingAlongRoute", any)!;
        var toward = typeof(TacticalBattle).GetMethod("DirectionToward", any)!;
        const int lead = 1;
        var l = b[lead];
        var to = new MapPoint(l.Position.X + 120, l.Position.Y + 60);
        var straight = (int)toward.Invoke(null, [l.Position, to, true])!;
        // the facing found for a route of the given bytes, with the fighter before the lead holding the given last two route bytes
        int Facing(byte[] route, byte before2, byte before1)
        {
            Array.Fill(l.Path, (byte)0xFF);
            route.CopyTo(l.Path, 0);
            b[lead - 1].Path[Combatant.PathLength - 2] = before2;
            b[lead - 1].Path[Combatant.PathLength - 1] = before1;
            return (int)facing.Invoke(tactics, [lead, to, route.Length])!;
        }
        // the bare end byte (the lead's first step meets the goal) and a single step
        foreach (var route in new[] { new byte[] { 0xFF }, new byte[] { 0x22 } })
        {
            var a = Facing(route, 0x00, 0x00);
            var c = Facing(route, 0x40, 0x60);
            if (fixOn)
            {
                Assert.Equal(straight, a);
                Assert.Equal(straight, c);
            }
            else
            {
                Assert.NotEqual(a, c);
            }
        }
        // a route of 3 steps: the other fighter's bytes play no part, and the rule sets agree
        var three = new byte[] { 0x22, 0x22, 0x33 };
        Assert.Equal(Facing(three, 0x00, 0x00), Facing(three, 0x40, 0x60));
    }

    /// <summary>A perceptive member steps on a secret door's trigger: the trigger goes off and the door's wall is cleared.</summary>
    [Fact]
    public void ASecretDoorIsFound()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x0A, 777);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        var t = Enumerable.Range(0, level.GetByte(0x2184)).First(k => level.GetWord(TriggersAt + 14 * k + 6) == 0 && level.GetWord(TriggersAt + 14 * k) > 0);
        var leader = b.Leader;
        b[leader].Attributes[3] = 99;
        b[leader].Position = Centre(level, TriggersAt + 14 * t);
        var door = level.GetWord(TriggersAt + 14 * t + 10) & 0xFF;
        Assert.True(level.GetWord(DoorsAt + 14 * door) < 0, "the secret door is hidden");
        Shot(screen, "secret-before");
        Run(tactics, 16);
        Shot(screen, "secret-found");
        Assert.True(level.GetWord(TriggersAt + 14 * t) < 0, "the trigger went off");
    }

    /// <summary>A member with lock picks at a locked chest picks it (with enough skill) and the chest opens to the loot screen.</summary>
    [Fact]
    public void AChestIsPickedAndOpened()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x0A, 777);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        var r = Enumerable.Range(0, level.GetByte(0x300C)).First(k => (level.GetByte(RegionsAt + 0x2C * k + 8) & 0x7F) != 0);
        var leader = b.Leader;
        b[leader].Skills[14] = 99;
        b[leader].Items.Add(new ItemStack(0x40, 0x69, 40, 1, 1));
        b[leader].Position = Centre(level, RegionsAt + 0x2C * r);
        Run(tactics, 16);
        Assert.True((b[leader].Flags & TacticalFlags.AtChest) != 0);
        tactics.EnterOrderMode(leader);
        Assert.True(tactics.Menus.On(OrdersItem.PickLock));
        Shot(screen, "chest");
        tactics.OrderPlace(leader, PlaceAction.PickChestLock);
        tactics.TogglePause();
        Run(tactics, 16);
        Assert.Equal(0, level.GetByte(RegionsAt + 0x2C * r + 8));
        Assert.True((b[leader].SkillsUsed & SkillUse.ArtificeSucceeded) != 0);
    }

    /// <summary>
    /// Battle Q22 (B-9bc071, FixBestLockPicks): the picker carries poor lock picks (quality 1) before good ones (quality 60), with a skill
    /// that fails every roll with the poor set and wins every roll with the good one. The original picks with the first set, the lock
    /// stays; the Fixed rules pick with the best, the lock yields.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALockIsPickedWithTheBestLockPicksInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x0A, 777);
        var b = tactics.Battle;
        b.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        b.Behaviour.FixBestLockPicks = fixOn;
        var level = tactics.Levels.Shown;
        var r = Enumerable.Range(0, level.GetByte(0x300C)).First(k => (level.GetByte(RegionsAt + 0x2C * k + 8) & 0x7F) != 0);
        var locked = level.GetByte(RegionsAt + 0x2C * r + 8) & 0x7F;
        var leader = b.Leader;
        // the chance is skill + quality - 25 + 1d10 against the lock: quality 1 never beats it, quality 60 always does
        b[leader].Skills[14] = (sbyte)Math.Min(locked, 99);
        b[leader].Items.Clear();
        b[leader].Items.Add(new ItemStack(0x40, 0x69, 1, 1, 1));
        b[leader].Items.Add(new ItemStack(0x40, 0x69, 60, 1, 1));
        b[leader].Position = Centre(level, RegionsAt + 0x2C * r);
        Run(tactics, 16);
        tactics.EnterOrderMode(leader);
        tactics.OrderPlace(leader, PlaceAction.PickChestLock);
        tactics.TogglePause();
        Run(tactics, 16);
        Assert.Equal(fixOn, level.GetByte(RegionsAt + 0x2C * r + 8) == 0);
    }

    /// <summary>H with nobody selected (Halt on, travelling individually) after a Pick Lock order: the picker DS:E1CA becomes 0xFF
    /// (R016+0x1590), and the order carried out reads record -1 in the original (not modelled): no crash, the lock stays, the
    /// no-lock-picks message (split audit row 19).</summary>
    [Fact]
    public void APickLockOrderAfterHaltWithNobodySelectedLeavesTheLock()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x0A, 777);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        var r = Enumerable.Range(0, level.GetByte(0x300C)).First(k => (level.GetByte(RegionsAt + 0x2C * k + 8) & 0x7F) != 0);
        var locked = level.GetByte(RegionsAt + 0x2C * r + 8);
        var leader = b.Leader;
        b[leader].Skills[14] = 99;
        b[leader].Items.Add(new ItemStack(0x40, 0x69, 40, 1, 1));
        b[leader].Position = Centre(level, RegionsAt + 0x2C * r);
        Run(tactics, 16);
        tactics.EnterOrderMode(leader);
        tactics.OrderPlace(leader, PlaceAction.PickChestLock);
        Assert.Equal(-1, tactics.Selected);
        tactics.Menus.Set(OrdersItem.Halt, 1);
        typeof(TacticalBattle).GetProperty("MoveMode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(tactics, 0);
        tactics.Halt(-1);
        tactics.TogglePause();
        Run(tactics, 16);
        Assert.Equal(locked, level.GetByte(RegionsAt + 0x2C * r + 8));
        Assert.True((b[leader].SkillsUsed & SkillUse.ArtificeSucceeded) == 0);
    }

    /// <summary>The whole party on stairs takes them: the party is on the other level, the level shown.</summary>
    [Fact]
    public void ThePartyTakesTheStairs()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x0B, 4242);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        Assert.True(level.GetByte(0x2FB6) > 0, "level 0 has stairs");
        var to = (sbyte)level.GetByte(StairsAt + 6);
        var spot = Centre(level, StairsAt);
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            if (b[i].IsAble)
            {
                b[i].Position = spot;
            }
        }
        Run(tactics, 16);
        Shot(screen, "stairs");
        Assert.True(tactics.Menus.On(OrdersItem.UseStairs));
        tactics.ToggleGroup();
        // G ends with the order menu reset (R016+0x0BD6): the next tick's party-place-table turns Use Stairs on again
        Assert.False(tactics.Menus.On(OrdersItem.UseStairs));
        Run(tactics, 8);
        Assert.True(tactics.Menus.On(OrdersItem.UseStairs));
        tactics.UseKey(-1);
        Run(tactics, 4);
        Shot(screen, "stairs-taken");
        Assert.Equal(to, b.LevelShown);
        Assert.Equal(to, b.PartyLevel);
        Assert.All(Enumerable.Range(0, Combatant.PartySlots).Where(i => b[i].IsAble), i => Assert.Equal(to, b[i].Level));
    }

    /// <summary>
    /// Battle Q21 (B-69078f, FixFallenLeaderTakesNoStairs): the leader falls unconscious on the stairs, his Use Stairs entry still on (the
    /// place tests skip a fallen member). U sends his body alone down the stairs in the original; in the Fixed rules nothing happens.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFallenLeaderTakesNoStairsInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x0B, 4242);
        var b = tactics.Battle;
        b.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        b.Behaviour.FixFallenLeaderTakesNoStairs = fixOn;
        var level = tactics.Levels.Shown;
        var to = (sbyte)level.GetByte(StairsAt + 6);
        var spot = Centre(level, StairsAt);
        var leader = b.Leader;
        b[leader].Position = spot;
        Run(tactics, 16);
        Assert.True(tactics.Menus.On(OrdersItem.UseStairs));
        var from = b[leader].Level;
        b[leader].Status = CharacterStatus.Unconscious;
        Run(tactics, 4);
        Assert.Equal(leader, b.Leader);
        Assert.True(tactics.Menus.On(OrdersItem.UseStairs));
        tactics.UseKey(-1);
        Run(tactics, 4);
        Assert.Equal(fixOn ? from : to, b[leader].Level);
    }

    /// <summary>
    /// R023+0x1618 (use-exit): when the party has gone over, the new level is drawn with floor-view-paint(who): the view's centre becomes the
    /// cell of the member whose move completed the party's, where it was placed (not the centre the old level was shown around). Lockstep
    /// dungeon-king-door (local/batch/b32/a7-king): the members' screen places saved one pass after the ladder agree only so.
    /// </summary>
    [Fact]
    public void TheNewLevelIsShownAroundTheMemberWhoTookTheStairs()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x0B, 4242);
        var b = tactics.Battle;
        var level = tactics.Levels.Shown;
        var spot = Centre(level, StairsAt);
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            if (b[i].IsAble)
            {
                b[i].Position = spot;
            }
        }
        Run(tactics, 16);
        tactics.ToggleGroup();
        Run(tactics, 8);
        var before = screen.ViewCentre;
        tactics.UseKey(-1);
        // travelling together every able member takes the leader's stairs in slot order (R016+0x1182): the last one completes the party's
        // move, and the view is drawn around it
        var last = b[Enumerable.Range(0, Combatant.PartySlots).Last(i => b[i].IsAble)];
        Assert.Equal((last.Position.X >> 5, last.Position.Y >> 4), screen.ViewCentre);
        Assert.NotEqual(before, screen.ViewCentre);
    }

    /// <summary>
    /// G and Q end with the order menu reset (R016+0x0BD6 / R016+0x0CDC): the stairs and exit entries say "(All)" while the party moves
    /// together and "(Ldr)" again after, and in order mode Resume stays on.
    /// </summary>
    [Fact]
    public void TheMoveModeTogglesResetTheOrderMenu()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (_, tactics) = Start(0x0B, 4242);
        var m = tactics.Menus;
        Run(tactics, 2);
        Assert.Equal(BattleMenus.Leader, m.StairsSuffix);
        tactics.ToggleGroup();
        Assert.Equal(1, tactics.MoveMode);
        Assert.True(tactics.CursorKeysOn);
        Assert.Equal(BattleMenus.All, m.StairsSuffix);
        Assert.Equal(BattleMenus.All, m.ExitSuffix);
        Assert.False(m.On(OrdersItem.Resume));
        tactics.ToggleGroup();
        Assert.Equal(0, tactics.MoveMode);
        Assert.False(tactics.CursorKeysOn);
        Assert.Equal(BattleMenus.Leader, m.StairsSuffix);
        tactics.TogglePause();
        Assert.True(tactics.Paused);
        tactics.ToggleSingleFile();
        Assert.Equal(2, tactics.MoveMode);
        Assert.Equal(BattleMenus.All, m.StairsSuffix);
        Assert.True(m.On(OrdersItem.Resume));
        tactics.ToggleSingleFile();
        Assert.Equal(0, tactics.MoveMode);
        Assert.True(m.On(OrdersItem.Resume));
    }

    /// <summary>
    /// The fortress varies its furniture: each level shown puts its own record of the set named at level byte 0x33C8 (byte 0x33D2) in
    /// furniture tile byte 0x33D1 (level-change R024+0x059A → R024+0x07A2), its footprint and height with it.
    /// </summary>
    [Fact]
    public void EachFortressLevelShowsItsOwnFurniture()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (_, tactics) = Start(0x5E, 4242);
        var field = tactics.Field;
        Assert.NotEqual(0, field.Terrain[0xB4]);
        var data = Content.Formats.Graphics.CatMemberDecoder.Decode(new Presentation.Battles.BattleAssets(files).TileSets.ReadStored("fortmons.frc"), 0x10000);
        var records = new HashSet<int>();
        for (var f = 0; f < field.Levels.Count; f++)
        {
            tactics.SwitchLevel(f);
            var image = field.Levels[f].Image;
            int tile = (sbyte)image[0x33D1], record = (sbyte)image[0x33D2];
            Assert.Equal(11, tile);
            records.Add(record);
            var shape = tactics.Map.Furniture[tile];
            Assert.NotNull(shape);
            Assert.Equal((sbyte)data[record * 0x28 + 0x20], shape.Width);
            Assert.Equal((sbyte)data[record * 0x28 + 0x21], shape.Height);
        }
        Assert.Contains(0x17, records);
        Assert.Contains(0x1D, records);
    }

    /// <summary>root 0000:1A9C (member-gauge-bars) with R014+0xDC4E..0xDD17 and R017+0x001E..0x004C: a member stepping into a doorway gets
    /// "near a door" (DS:01A8 → DS:0049) in its row in place of the bars, which stays until the row is drawn again; stepping out draws the
    /// bars; a full view redraw (floor-view-paint) shows the note of everyone standing in a place; in real combat the bars stay.</summary>
    [Fact]
    public void AMemberSteppingIntoADoorwayShowsNearADoorUntilTheRowIsDrawnAgain()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var (screen, tactics) = Start(0x5E, 4545);
        var level = tactics.Levels.Shown;
        var door = Enumerable.Range(0, level.GetByte(0x1F52)).First(d => (short)level.GetWord(DoorsAt + 14 * d) > 0
            && level.GetByte(DoorsAt + 14 * d + 4) > 0 && level.GetByte(DoorsAt + 14 * d + 5) > 0);
        var at = DoorsAt + 14 * door;
        var i = Enumerable.Range(0, Combatant.PartySlots).First(k => tactics.Battle[k].IsAble);
        var c = tactics.Battle[i];
        var outside = c.Position;
        void Locations() => typeof(TacticalBattle).GetMethod("PartyLocations", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(tactics, []);
        tactics.Battle.RealCombat = false;
        c.Position = new MapPoint(level.GetWord(at), level.GetWord(at + 2));
        c.Flags &= ~(TacticalFlags.InDoorway | TacticalFlags.PlaceChanged);
        Locations();
        Assert.Equal("near a door", screen.PlaceNote(i));
        Locations();
        Assert.Equal("near a door", screen.PlaceNote(i));       // no row drawn: the note stays
        screen.RowChanged(i);
        Assert.Null(screen.PlaceNote(i));                       // the row drawn again: the bars
        screen.MapChanged();
        Assert.Equal("near a door", screen.PlaceNote(i));       // floor-view-paint: every member in a place
        c.Position = outside;
        Locations();
        Assert.Null(screen.PlaceNote(i));                       // out of the doorway: the row drawn with the bars
        tactics.Battle.RealCombat = true;
        c.Position = new MapPoint(level.GetWord(at), level.GetWord(at + 2));
        Locations();
        Assert.Null(screen.PlaceNote(i));
    }
}
