using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Presentation.Battles;

namespace Darklands.Battles.Tests;

/// <summary>
/// Saving inside a battle and taking it up again (overlay 3's battle-state save and restore): a battle on a battlefield the
/// game can be saved on is saved as Alt-S saves it (.SAV with its battle bit and the members' combatant records, .BSV with the
/// battle's variables, levels, terrain.fil and loot file), read back, and started again from the battle file; the battle stands
/// as it was saved, and saved again it writes the same battle file but for what the start of a fight taken up again sets anew.
/// </summary>
public sealed class BattleSaveTests
{
    private static readonly (int, int, int)[] NoGroups = [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)];

    /// <summary>The battlefields tried: castles, cities, a mine, the Templar fortress (the main loop's battles persist).</summary>
    public static TheoryData<int, int> Battlefields() => new() { { 0x00, 1234 }, { 0x05, 4321 }, { 0x14, 863 }, { 0x0A, 777 }, { 0x29, 99 }, { 0x5E, 5 } };

    /// <summary>The battle's reset R002+0x1830 sets every combatant's exchange (DS:CA57) to 7, the members' too (0E76:19D0): a battle
    /// file written in the battle holds it (lockstep session savemid-mine).</summary>
    [Fact]
    public void ABattleBeginsWithEveryExchangeSeven()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(0x14, 863, NoGroups, Persistent: true));
        Assert.All(Enumerable.Range(0, Combatant.Count), i => Assert.Equal(Exchange.Placed, tactics.Battle[i].Exchange));
        var file = new BattleFile();
        tactics.WriteBattleFile(file, inBattle: true, 0, 0);
        Assert.All(Enumerable.Range(0, Combatant.Count), i => Assert.Equal(7, file.Variables[BattleVariables.Exchange + i]));
    }

    /// <summary>A battle after another in one program: the attack facings (DS:D3FE), the placed base loads (DS:C1C1) and the saved path
    /// (2E38:0C64, DS:DA43) are not reset by its start, so its battle file holds the last battle's where this one has not set them; the
    /// timer's rate word DS:07E6 is 1 (the timer installed again at the start, R002+0x0093). Round spawn: the original's .BSV of the mine's
    /// ambush after a wild fight (gen-carry-04: member 3's facing 5, the wolves' records 8..10 base load 10, a 31-step saved path).</summary>
    [Fact]
    public void ABattleAfterAnotherKeepsTheTablesNoStartResets()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        var program = new BattleFile();
        var v = program.Variables;
        v[BattleVariables.AttackFacing + 3] = 5;
        v[BattleVariables.AttackFacing + 10] = 2;
        v[BattleVariables.PlacedBaseLoad + 12] = 10;
        v[BattleVariables.SavedPathLength] = 3;
        v[BattleVariables.SavedPath] = 9;
        v[BattleVariables.SavedPath + 1] = 6;
        v[BattleVariables.SavedPath + 2] = 5;
        v[BattleVariables.SavedPath + 3] = 0xFF;
        state.BattleFile = program;
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(0x14, 863, NoGroups, Persistent: true));
        var file = new BattleFile();
        tactics.WriteBattleFile(file, inBattle: true, 0, 0);
        var w = file.Variables;
        Assert.Equal(5, w[BattleVariables.AttackFacing + 3]);
        Assert.Equal(2, w[BattleVariables.AttackFacing + 10]);
        Assert.Equal(10, w[BattleVariables.PlacedBaseLoad + 12]);
        Assert.Equal(3, w[BattleVariables.SavedPathLength]);
        Assert.Equal([9, 6, 5, 0xFF], w[BattleVariables.SavedPath..(BattleVariables.SavedPath + 4)]);
        Assert.Equal(1, w[BattleVariables.TimerRate] | w[BattleVariables.TimerRate + 1] << 8);
    }

    [Theory]
    [MemberData(nameof(Battlefields))]
    public void ABattleSavedInsideItIsTakenUpAsItStood(int battlefield, int seed)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        var (screen, tactics) = StartBattle(ui, files, state, new BattleRequest(battlefield, seed, NoGroups, Persistent: true));
        var b = tactics.Battle;
        // The party walks a little and the clock runs: paths, timers and positions to save.
        var leader = b.Leader;
        Walk(tactics, leader, new MapPoint(b[leader].Position.X + 40, b[leader].Position.Y + 8));
        Run(tactics, 90);
        if (tactics.Menus.SaveGame != 1)
        {
            // The keep (its tile set) is never a place to save; nor is real combat (an encounter saw the party).
            Assert.True(b.RealCombat || tactics.IsKeep, $"no save offered: real combat {b.RealCombat}, keep {tactics.IsKeep}");
            return;
        }
        var (sav, bsv) = SaveInBattle(state, tactics);
        Assert.Equal(0x80, sav[0x96] & 0x80);
        Assert.NotNull(bsv);
        Assert.True(BattleSaveFile.Parse(bsv).SavedInBattle);

        var loaded = OriginalSaves.Read(sav, bsv, "dksave1.sav", world).State;
        Assert.True(loaded.ResumeBattle);
        var (_, resumed) = StartBattle(ui, files, loaded, new BattleRequest(battlefield, seed, NoGroups, Persistent: true, Resume: true));
        var r = resumed.Battle;

        // the fight taken up again shows "Battlefield save rules are in effect" (DS:1776) for 150 ticks after its set-up (R014+0x0000), the
        // clock running in notice-display's wait (root 0000:24BC)
        Assert.Equal((ushort)(b.Clock + 150), r.Clock);
        Assert.Equal(b.LevelShown, r.LevelShown);
        Assert.Equal(b.PartyLevel, r.PartyLevel);
        Assert.Equal(b.RealCombat, r.RealCombat);
        Assert.Equal(tactics.MarchingOrder, resumed.MarchingOrder);
        Assert.Equal(tactics.Levels.Count, resumed.Levels.Count);
        for (var level = 0; level < tactics.Levels.Count; level++)
        {
            Assert.Equal(TacticalBattle.SavedFloor(tactics.Levels[level].Image), TacticalBattle.SavedFloor(resumed.Levels[level].Image));
            Assert.Equal(tactics.Levels.Activations[level].Select(g => g.ToRecord()), resumed.Levels.Activations[level].Select(g => g.ToRecord()));
        }
        Assert.Equal(tactics.LootPiles.Count, resumed.LootPiles.Count);
        for (var i = 0; i < Combatant.PartySlots; i++)
        {
            Assert.Equal(b[i].Status, r[i].Status);
            if (b[i].Status == CharacterStatus.Empty)
            {
                continue;
            }
            Assert.Equal(b[i].Position, r[i].Position);
            Assert.Equal(b[i].Destination, r[i].Destination);
            Assert.Equal(b[i].Facing, r[i].Facing);
            Assert.Equal(b[i].Level, r[i].Level);
            Assert.Equal(b[i].Attributes, r[i].Attributes);
            Assert.Equal(b[i].Skills, r[i].Skills);
            Assert.Equal(b[i].Path, r[i].Path);
            Assert.Equal(b[i].PathIndex, r[i].PathIndex);
            Assert.Equal(b[i].Moving, r[i].Moving);
            Assert.Equal(b[i].Flags, r[i].Flags);
            Assert.Equal(b[i].NextStepAt, r[i].NextStepAt);
            Assert.Equal(b[i].RecoverAt, r[i].RecoverAt);
            Assert.Equal(b[i].Items, r[i].Items);
        }
        // The enemies of the battle are not saved (records 5..12 are emptied when a battle starts).
        Assert.All(Enumerable.Range(Combatant.PartySlots, 8), i => Assert.Equal(CharacterStatus.Empty, r[i].Status));

        // Saved again at once, the battle file is the one saved, but for the orders (dropped), the two timers the start sets and the clock.
        var again = loaded.BattleFile!.Clone();
        resumed.WriteBattleFile(again, inBattle: true, loaded.Battlefield.ClearedLevels, loaded.LastCastleFlags);
        var first = state.BattleFile!;
        var mask = new bool[BattleFile.VariablesSize];
        Array.Fill(mask, true, BattleVariables.Orders, 13 * 6);
        Array.Fill(mask, true, BattleVariables.NextTickAt, 2);
        Array.Fill(mask, true, BattleVariables.ActivationsAt, 2);
        // the clock: 150 ticks on after the save-rules message's wait (above)
        Array.Fill(mask, true, BattleVariables.Clock, 2);
        for (var k = 0; k < BattleFile.VariablesSize; k++)
        {
            if (!mask[k])
            {
                Assert.True(first.Variables[k] == again.Variables[k], $"battle variable +0x{k:X4}: saved {first.Variables[k]:X2}, taken up {again.Variables[k]:X2}");
            }
        }
        Assert.Equal(first.Levels.Count, again.Levels.Count);
        for (var level = 0; level < first.Levels.Count; level++)
        {
            Assert.Equal(first.Levels[level].Floor, again.Levels[level].Floor);
            Assert.Equal(first.Levels[level].Activations, again.Levels[level].Activations);
            Assert.Equal(first.Levels[level].Enemies, again.Levels[level].Enemies);
        }
        Assert.Equal(first.Terrain, again.Terrain);
        Assert.Equal(first.Loot, again.Loot);
    }

    /// <summary>
    /// R002+0x0000 (battle-entry) sets DS:C1F0 to the battle call's battlefield after the restore R003+0x0CE8 read the file's: a game saved in a
    /// battle and loaded from the start screen (the main loop's DS:A768 still 0) runs, and saves again, with battlefield type 0. Lockstep
    /// dungeon-king-ladder (local/batch/b32/a7-king): the original's battle file saved after such a load holds 0 at +0x1571.
    /// </summary>
    /// <summary>
    /// A card's own battle (battle-driver: the road ambushes, and a mod's data card since 1.3 V5) is not persistent, so Save Game is
    /// never offered in it, as in the original: a game is saved on the card before or after the fight (docs/MODS.md "Battles").
    /// </summary>
    [Fact]
    public void ACardsOwnBattleOffersNoSave()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        // as the game's context.Battle orders a card's battle: the road ambush's field, a band of bandits, nothing else set
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(0x2F, 777, [(7, 1, 4), (-1, 0, 0), (-1, 0, 0)]));
        for (var tick = 0; tick < 30; tick++)
        {
            Run(tactics, 1);
            Assert.Equal(2, tactics.Menus.SaveGame);
        }
    }

    [Fact]
    public void ABattleTakenUpHasTheBattlefieldTypeOfTheCall()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(0x0A, 777, NoGroups, Persistent: true));
        Run(tactics, 30);
        Assert.Equal(1, tactics.Menus.SaveGame);
        Assert.Equal(0x0A, tactics.BattlefieldType);
        var (sav, bsv) = SaveInBattle(state, tactics);
        Assert.Equal(0x0A, BattleSaveFile.Parse(bsv!).Variables[BattleVariables.BattlefieldType]);

        var loaded = OriginalSaves.Read(sav, bsv, "dksave1.sav", world).State;
        var (_, resumed) = StartBattle(ui, files, loaded, new BattleRequest(0, 0, NoGroups, Persistent: true, Resume: true));
        Assert.Equal(0, resumed.BattlefieldType);
        var again = loaded.BattleFile!.Clone();
        resumed.WriteBattleFile(again, inBattle: true, loaded.Battlefield.ClearedLevels, loaded.LastCastleFlags);
        Assert.Equal(0, again.Variables[BattleVariables.BattlefieldType]);
    }

    /// <summary>
    /// The set-up's fight-draw (R014+0x0307) puts every combatant's screen place (R014+0x99F6) before the first tick. A battle taken up from a
    /// saved game in a program just started is drawn around the view centre 0,0, far from the party: the leader's place lies outside the
    /// follow margins, so the first tick centres the view on it (R014+0x1065) and the start pause's order mode opens at that tick (lockstep
    /// dungeon-king-ladder, local/batch/b32/a7-king: the original pauses at its first tick, the C# had waited for the second).
    /// </summary>
    [Fact]
    public void ABattleTakenUpPlacesTheSpritesBeforeTheFirstTick()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        // the keep (city battlefield 8): no "save rules" notice, whose box the C# draws over a frame of the battle outside the tester's mode
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(8, 777, NoGroups, Persistent: true));
        Assert.True(tactics.IsKeep);
        Run(tactics, 30);
        var (sav, bsv) = SaveInBattle(state, tactics);
        var leader = tactics.Battle.Leader;

        var loaded = OriginalSaves.Read(sav, bsv, "dksave1.sav", world).State;
        // the leader's record holds the screen place the last frame left, inside the margins (the original's DKSAVE1-kingopen: 64, 150)
        var member = loaded.Party.Slot(leader);
        member.RosterLocation = 64;
        member.OriginalRecord![0] = 64;
        member.OriginalRecord[1] = 0;
        member.OriginalRecord[2] = 150;
        member.OriginalRecord[3] = 0;
        var screens = new BattleScreens(ui, () => loaded);
        var screen = new BattleScreen(ui, new BattleAssets(files), loaded, screens);
        screen.Start(new BattleRequest(0, 0, NoGroups, Persistent: true, Resume: true));
        var place = screen.Tactics!.Battle[leader].ScreenPlace;
        Assert.NotEqual((64, 150), place);
        Assert.False(place.X is >= 0x14 and <= 0xDC && place.Y is >= 0x14 and <= 0xA0, $"set-up place {place} outside the margins");
    }

    /// <summary>
    /// A battle taken up from a saved game in a program just started: the effects' modifiers (DS:A532) are not in the battle file and the
    /// reset that turns their timers off is only a fresh battle's, so every record's timers are 0 and due at the first tick. Each record then
    /// readies its weapon again (R019+0x0B00 through the mods: tail of R014+0x2A4A), and the empty records 5..12 (animation slot 0, weapon 0)
    /// leave their code in slot 0's walking file name: the leader's next walk loads that file (lockstep dungeon-king-ladder,
    /// local/batch/b32/a7-l5: the original's slot 0 goes from F01wkA2 to F01wkS2 at the first step).
    /// </summary>
    [Fact]
    public void ABattleTakenUpInAFreshProgramEndsTheZeroedModifiersAtTheFirstTick()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(8, 777, NoGroups, Persistent: true));
        Run(tactics, 30);
        var (sav, bsv) = SaveInBattle(state, tactics);

        var loaded = OriginalSaves.Read(sav, bsv, "dksave1.sav", world).State;
        var screens = new BattleScreens(ui, () => loaded);
        var screen = new BattleScreen(ui, new BattleAssets(files), loaded, screens);
        screen.Start(new BattleRequest(0, 0, NoGroups, Persistent: true, Resume: true));
        var taken = screen.Tactics!;
        Assert.All(taken.Battle.Combatants, c => Assert.Equal(0, c.Modifiers.SkillsUntil));
        // weapon 0's code (S2); the leader's own walking file is another's
        var zero = taken.Battle.AnimationCode(0);
        Assert.NotEqual(zero, taken.SlotWeapons[0]);
        // up to the first tick (NextTickAt: the set-up's clock + the tick length)
        for (var pass = 0; pass < 20 && taken.Ticks == 0; pass++)
        {
            Run(taken, 1);
        }
        Assert.Equal(1, taken.Ticks);
        Assert.All(taken.Battle.Combatants, c => Assert.Equal(EffectModifiers.Off, c.Modifiers.SkillsUntil));
        Assert.Equal(zero, taken.SlotWeapons[0]);
    }

    /// <summary>The level files of every battle file of the player's saves go through this program's conversions unchanged.</summary>
    [Fact]
    public void EveryLevelOfTheSavesGoesThroughTheConversionsUnchanged()
    {
        var folder = Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") ?? "";
        var saves = Path.Combine(folder, "SAVES");
        if (!Directory.Exists(saves))
        {
            return;
        }
        foreach (var path in Directory.GetFiles(saves, "*.bsv", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }))
        {
            var file = BattleSaveFile.Parse(File.ReadAllBytes(path)).ToBattleFile();
            foreach (var level in file.Levels)
            {
                // The enemy kinds (.enm) read and written over the same buffer, the floor's object numbers as the restore and the save set them.
                Assert.Equal(level.Enemies, LevelEnemyFile.Write(LevelEnemyFile.Read(level.Enemies), level.Enemies));
                Assert.Equal(level.Floor, TacticalBattle.SavedFloor(TacticalBattle.RestoredFloor(level.Floor)));
            }
        }
    }

    internal static (BattleScreen Screen, TacticalBattle Tactics) StartBattle(GameUi ui, GameFiles files, GameState state, BattleRequest request)
    {
        var screens = new BattleScreens(ui, () => state);
        var screen = new BattleScreen(ui, new BattleAssets(files), state, screens);
        screen.Start(request);
        var tactics = screen.Tactics!;
        if (tactics.Paused)
        {
            tactics.TogglePause();
        }
        tactics.PendingOrderMember = -1;
        return (screen, tactics);
    }

    /// <summary>
    /// Battle Q14 (B-61f351): a battle saved after its master fell (here: his group no longer holds him, as after his death) and
    /// loaded again knows he fell with FixVictoryKeptOnLoad on (the victory then ends the battle); with it off it starts with the
    /// flag clear, as the original. Saved before his death, the loaded battle does not take him for dead either way.
    /// </summary>
    [Theory]
    [MemberData(nameof(Battlefields))]
    public void ABattleSavedAfterItsMasterFellKeepsTheVictory(int battlefield, int seed)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var state = Simulation.NewGame.Quickstart(world, 7);
        state.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        var (_, tactics) = StartBattle(ui, files, state, new BattleRequest(battlefield, seed, NoGroups, Persistent: true));
        if (tactics.Menus.SaveGame != 1 || !tactics.Battle.Persistent)
        {
            return;
        }
        var master = Enumerable.Range(0, tactics.Levels.Activations.Length)
            .SelectMany(level => tactics.Levels.Activations[level].SelectMany(g => Enumerable.Range(0, 3)
                .Where(j => g.Kinds[j] >= 0 && g.Counts[j] > 0 && tactics.Field.Forces.Kinds[level]![g.Kinds[j]].EndsBattleWhenKilled != 0)
                .Select(j => (Level: level, Group: g, Slot: j))))
            .FirstOrDefault();
        if (master.Group is null)
        {
            return;
        }
        bool LoadedKnowsHeFell(bool fixOn)
        {
            var (sav, bsv) = SaveInBattle(state, tactics);
            var loaded = OriginalSaves.Read(sav, bsv, "dksave1.sav", world).State;
            loaded.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
            loaded.Behaviour.FixVictoryKeptOnLoad = fixOn;
            var (_, resumed) = StartBattle(ui, files, loaded, new BattleRequest(battlefield, seed, NoGroups, Persistent: true, Resume: true));
            return resumed.Battle.LeaveAfterVictory;
        }
        Assert.False(LoadedKnowsHeFell(true));
        Assert.False(LoadedKnowsHeFell(false));
        // his death as the files show it: his level's activation file (the battle file holds the files, not the levels in memory)
        master.Group.Counts[master.Slot] = 0;
        tactics.Field.Store.ActivationFiles![master.Level] = tactics.Levels.ActivationFile(master.Level);
        Assert.True(LoadedKnowsHeFell(true));
        Assert.False(LoadedKnowsHeFell(false));
    }

    /// <summary>What Alt-S does in a battle (SaveGameDialog with the battle): the party's modifiers end, the battle file and the saved game are written.</summary>
    internal static (byte[] Sav, byte[] Bsv) SaveInBattle(GameState state, TacticalBattle tactics)
    {
        tactics.EndPartyModifiersForSave();
        tactics.WriteBattleFile(state.BattleFile ??= new BattleFile(), inBattle: true, state.Battlefield.ClearedLevels, state.LastCastleFlags);
        var (sav, bsv) = OriginalSaves.Write(state, "in battle", true, true, tactics.Battle);
        return (sav, bsv!);
    }

    /// <summary>A walk order as the player gives it: order mode, Walk, a click on the ground, then the battle goes on.</summary>
    internal static void Walk(TacticalBattle tactics, int member, MapPoint to)
    {
        tactics.EnterOrderMode(member);
        tactics.ChooseOrder(1);
        tactics.OrderClick(-1, -1, to);
        if (tactics.Paused)
        {
            tactics.TogglePause();
        }
    }

    internal static void Run(TacticalBattle tactics, int ticks)
    {
        for (var t = 0; t < ticks; t++)
        {
            tactics.Battle.Clock++;
            if (tactics.Iterate())
            {
                return;
            }
        }
    }
}
