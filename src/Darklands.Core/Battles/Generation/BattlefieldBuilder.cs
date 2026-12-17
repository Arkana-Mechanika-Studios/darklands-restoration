using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.Randomness;

namespace Darklands.Core.Battles.Generation;

/// <summary>The prepared maps of IMAPS.CAT (decoded floor images), by member name ("icity.000").</summary>
public interface IBattlefieldMaps
{
    BattlefieldLevel Load(string member);
}

/// <summary>The members of LCASTLE (Baphomet's citadel: level, tile description and groups of each room), decoded.</summary>
public interface ICitadelFiles
{
    /// <summary>The decoded bytes of a member ("lc_court", "lc_g1.fil", "lc_g1.atv").</summary>
    byte[] Read(string member);
}

/// <summary>
/// What persists between battles at one place (saved with the game): the last battle's location
/// and which of its levels were cleared.
/// </summary>
// orig: DS:DB27 (last battle location) and DS:DA34 (cleared levels, bit per level)
public sealed class BattlefieldMemory
{
    // orig: DS:DB27 holds 0 until the first battle (the saved games made before any battle hold 0 there)
    public int LastLocation { get; set; }

    public int ClearedLevels { get; set; }

    /// <summary>How many battles this program has fought with the memory (the saved game's battle file is stale once one has).</summary>
    public int BattlesFought { get; set; }
}

/// <summary>
/// Generator globals that live as long as the program (not saved, not reset by a load): the original's BSS bytes that one
/// battlefield type sets and another reads.
/// </summary>
public sealed class GenerationProcessMemory
{
    /// <summary>DS:E051: "groups one smaller", set by every Templar fortress build (its second spec's quality is 1), read by the tombs.</summary>
    public bool FortressReducedGroups { get; set; }

    /// <summary>
    /// floor-picture as the last battle left it (the level shown at its end), or null in a fresh program (zeros): the empty
    /// battlefield writes only its cells and counts over it, so its exit cards and other records are the previous battle's.
    /// </summary>
    public byte[]? FloorImage { get; set; }

    /// <summary>
    /// DS:C80F / DS:C831 for the party's slots 0..4 (half the collision box, width and height) as the last battle left them, or null in a
    /// fresh program (zeros): the party is placed (R014+0x0017) before fight-main-loop sets them (R014+0x0258, 5 and 2 from the animation sets).
    /// </summary>
    public (int Width, int Height)[]? PartySizes { get; set; }

    /// <summary>
    /// DS:1182 / DS:118E for the party's animation slots 0..4 (the half sizes of the sets last loaded there) as the last battle left them, or
    /// null in a fresh program: the next battle's start copies them into the party's collision boxes before it loads its own sets (R014+0x0254).
    /// </summary>
    public (int Width, int Height)[]? PartySlotSizes { get; set; }

    /// <summary>
    /// The party's place tables a new battle starts from, laid out as in the battle file (BattleVariables.MemberDoor .. MemberStairsBack,
    /// five bytes each: door, opens, side, stairs, chest, dissolve slot, exit zone, stairs back): the program's battle file's; null: a
    /// fresh program's zeros.
    /// </summary>
    public byte[]? PartyTables { get; set; }

    /// <summary>The size of <see cref="PartyTables"/>.</summary>
    public const int PartyTablesSize = BattleVariables.MemberStairsBack + 5 - BattleVariables.MemberDoor;

    /// <summary>DS:C925 / DS:C978 / DS:C989 / DS:CA1B: the trigger whose alarm ended the last battle (x −1: none).</summary>
    public (int X, int Y, int Width, int Height) AlarmTrigger { get; set; } = (-1, 0, 0, 0);

    /// <summary>
    /// DS:C652 / DS:C67D: the spot of the last walk order clicked (x 0: none), zeros in a fresh program. Only the ground click sets both;
    /// order mode's start and Esc clear the x alone and no battle's reset touches them, so a walk given with no spot clicked goes to x 0
    /// and the y of the last spot, of this battle or an earlier one.
    /// </summary>
    // orig: set by R014+0xC6F3 / 0xC6FA only; R014+0xBC6A and R016+0x13DA clear DS:C652; R014+0xBFC0..0xBFCC copy both into the destination
    public MapPoint OrderSpot { get; set; }

    /// <summary>
    /// DS:9BE5: the word command-mode-end takes as the order of "member −1" (+0x10 of the record before combatant 0, inside the menu bar's
    /// item records): 0x1A6D from start-up, then what command-mode-end last wrote there, in this battle or an earlier one.
    /// </summary>
    // orig: written once at start-up (1699:0DB3, the item records set up: the offset of an item text, far pointer 11E3:1A6D) and by
    //   command-mode-end R014+0xBCA8 with nobody selected; opening the battle's menus (Game, Orders, Attack, Party) and loading a game
    //   leave it (vis10 session uncert-cme-menus, every write to DS:9BE5 logged from start-up: 0x1A6D at each of 12 calls)
    public int ActionBeforeRecords { get; set; } = 0x1A6D;

    /// <summary>
    /// DS:E237: the enemies' turn rotation (enemy-move-phase R018+0x0706: inc, and 3, read; the EXE's only accesses), 0 from start-up: no
    /// battle's reset, no load and no battle file touches it, so a battle begins where the last one's enemy turns left it.
    /// </summary>
    public int TurnRotation { get; set; }

    /// <summary>
    /// DS:A532[13]: the effects' temporary modifiers as the last battle left them, or null in a fresh program (zeros: every timer 0, not
    /// −536). Only a fresh battle's fight-state-reset turns the timers off; a battle taken up from a saved game starts from these, so in a
    /// fresh program every record's three timers are due at the first tick and each record readies its weapon again (R019+0x0B00), the
    /// empty records 5..12 (animation slot 0, weapon 0) writing their code into slot 0's walking file name.
    /// </summary>
    // orig: DS:A532 is not in the battle file (R003+0x00DC / 0x0CE8); R014+0x0000 skips the reset for a resume (DS:9081 bit 0);
    // the mods: tail of R014+0x2A4A tests the timers for all 13; lockstep dungeon-king-ladder (local/batch/b32/a7-l5)
    public EffectModifiers[]? Modifiers { get; set; }
}

/// <summary>Everything a battlefield generator reads besides the request.</summary>
public sealed class BattlefieldContext
{
    public required EnemyCatalogue Enemies { get; init; }

    public required IReadOnlyList<ItemDefinition> Items { get; init; }

    public required CombatTables Tables { get; init; }

    public required IBattlefieldMaps Maps { get; init; }

    /// <summary>LCASTLE, for Baphomet's citadel; without it the citadel is an empty field.</summary>
    public ICitadelFiles? Citadel { get; init; }

    public required IRandomSource Random { get; init; }

    /// <summary>location-now: the location (−1 wilderness).</summary>
    public int Location { get; init; } = -1;

    /// <summary>DS:D843: terrain code of the world map cell under the party.</summary>
    public int WorldTerrain { get; init; }

    /// <summary>DS:00E4: month 0..11.</summary>
    public int Month { get; init; }

    /// <summary>How many party members are able (R008 counts status 1).</summary>
    public int AbleMembers { get; init; } = 4;

    /// <summary>party-lore-rating(): 1..10.</summary>
    // orig: party-lore-rating-inner R039+0x0470 (1462:0470) matched: supplied by the game (PartyQueries.LoreLevel)
    public Func<int> LoreLevel { get; init; } = () => 1;

    /// <summary>
    /// DS:C100: a debugging override of the wilderness map number (and, from 10, of the thinning of trees) and of the general map
    /// (iminegen.nnn, counted from 1; 0 = the special map 0) a fixed-layout mine loads; −1 in the shipped game.
    /// </summary>
    // DORMANT: the original sets it to −1 at start-up and never writes it again.
    //   checked 2026-11-25 (writer scan of 483.07): the only writes of DS:C100 and DS:C0FE store -1, at game start (R000+0x0390, R000+0x0393).
    public int ForceMap { get; init; } = -1;

    /// <summary>DS:C0FE: a debugging override of the side a wilderness battle is laid out on and of which of its exits a fixed-layout mine uses; −1 in the shipped game.</summary>
    // DORMANT: the original sets it to −1 at start-up and never writes it again.
    //   checked 2026-11-25 (writer scan of 483.07): the only writes of DS:C100 and DS:C0FE store -1, at game start (R000+0x0390, R000+0x0393).
    public int ForceSide { get; init; } = -1;

    /// <summary>
    /// DS:160C (R013's own data): how far the party has come through the citadel's court; the low byte has the bit of the
    /// court spot the party starts on (it then meets no one), the high byte the bits of the doors already opened.
    /// </summary>
    // C: the castle cards write it (the gate reloads the finished rooms from fact 1/0x1A, the return from a room ORs its door's bit:
    //   GameState.LastCastleFlags); a player's 483.07 saves between the trials hold 0x0101 .. 0x3F3F; the battle start passes it.
    public int CourtProgress { get; init; }

    /// <summary>DS:11DD: a debugging switch of the mine generator (plain wall gaps, no door objects for the special exits); off in the shipped game.</summary>
    // DORMANT: the original's data segment holds 0; the game-start function R000+0x052A writes it (R000+0x0792: 1 when DS:907A, the in-battle mark, is 1;
    //   R000+0x080F: 0 otherwise), and its only caller (R000+0x008C) runs after the entry set DS:907A to 0 (R000+0x003E): 0 in play (checked 2026-11-25).
    public bool MineDebugSwitch { get; init; }

    public BattlefieldMemory Memory { get; init; } = new();

    /// <summary>The generator globals kept for the whole program (BattleScreens keeps one).</summary>
    public GenerationProcessMemory Process { get; init; } = new();

    public OriginalBehaviour Behaviour { get; init; } = OriginalBehaviour.Faithful;

    /// <summary>
    /// The type and quality bytes a relic is put in a pile with, in the fortress monastery and the deepest section of the
    /// dwarf, kobold and vulcan mines: 0x9F and 35 for any relic in the original (B-ab0e37, B-f20e47); with
    /// <see cref="OriginalBehaviour.FixRelicsOwnQuality"/>, the relic's own, as the item list gives them (the weapons among
    /// the relics typed as the weapons they are, qualities 50 to 99), as a relic a card gives the party has them.
    /// </summary>
    // Not in the original: FixRelicsOwnQuality (battle Q13, the user's choice, 2026-12-14); the same draws, only the two bytes differ
    public (int Type, int Quality) RelicInPile(int relic) =>
        Behaviour.FixRelicsOwnQuality && relic >= 0 && relic < Items.Count ? (Items[relic].Type & 0xFF, Items[relic].Quality) : (0x9F, 0x23);
}

/// <summary>A generated battlefield: its levels, look, enemies, where the party starts and the combat flags it sets.</summary>
public sealed class GeneratedBattlefield
{
    public required IReadOnlyList<BattlefieldLevel> Levels { get; init; }

    public required TerrainDescription Terrain { get; init; }

    public required BattlefieldForces Forces { get; init; }

    /// <summary>The level the party starts on.</summary>
    public int StartLevel { get; init; }

    /// <summary>The .enm data of each level as a battle file held it (a battlefield taken from one); null: made from the kinds.</summary>
    public IReadOnlyList<byte[]?>? EnemyFiles { get; init; }

    /// <summary>fight-flags bit 0: the battlefield persists ("battlefield save rules are in effect").</summary>
    public bool Persistent { get; init; }

    /// <summary>fight-flags bit 0x40: a timed battle (the combat code starts a 600-tick timer).</summary>
    public bool Timed { get; init; }

    /// <summary>What the battles leave on this battlefield besides its level images (the original's files and far tables).</summary>
    public BattlefieldStore Store { get; } = new();
}

/// <summary>
/// The state a battlefield keeps between its battles: whether the level files were prepared for
/// battle (handlers and wall lists relocated, chest contents moved to the loot file), the wall
/// groups each level has opened, and the chests' contents.
/// </summary>
// orig: R024+0x0000 (1EF8:0000) prepares the level files once per new battlefield; R136+0xE4E6 (opened-door-list, a long
// per level, cleared by R002+0x1A7A for a new battlefield); DS:C7A4[20] (the chests' loot file offsets)
public sealed class BattlefieldStore
{
    /// <summary>The levels were prepared (R024 0000 ran).</summary>
    public bool Prepared { get; set; }

    /// <summary>R136+0xE4E6[level]: the wall groups (bit n = group n) already uncovered.</summary>
    public uint[] DoorsOpened { get; } = new uint[16];

    /// <summary>The loot file with the piles and the chests' offsets (DS:C7A4).</summary>
    public Tactics.LootStore Loot { get; } = new();

    /// <summary>floor-displayed (DS:11CA) when the last battle here ended (−1: none yet): modes 1 and 2 show it again.</summary>
    public int LevelShown { get; set; } = -1;

    /// <summary>
    /// The party slots' places when the last battle here ended (x +4, y +6, path facing +0x19, sprite facing +0x1A of each record),
    /// null for a slot that was empty: mode 1 keeps them.
    /// </summary>
    public (MapPoint Position, int Facing, int SpriteFacing)?[] PartyPlaces { get; } = new (MapPoint, int, int)?[5];

    /// <summary>Each party slot's level when the last battle here ended (−1: unknown), which OriginalBehaviour.FixFloorsOfResumedBattle
    /// gives back in mode 1 (the original keeps none: everybody is on the level shown).</summary>
    public int[] PartyLevels { get; } = [-1, -1, -1, -1, -1];

    /// <summary>
    /// Each level's files as last written (level%d.flr, the floor image; level%d.atv, the activations): the prepared levels, then the
    /// level in the buffer whenever it is saved, which level-change, the battle's end and the in-battle save do only while DS:D4E4 is
    /// set. A battle file takes the levels from these. Null until a battle prepared the levels or a battle file gave them.
    /// </summary>
    // orig: level-change R024+0x05B4..0x0636 and the battle-state save R003+0x0132..0x01AB write the buffer (20A5:0000, 0x33FC bytes,
    // with the hidden wall groups' bit 31 that R024+0x06D3 sets after each load) and DS:A895 only when DS:D4E4 is 1; the save then reads
    // every level back from its files (b35: a write watch in the original sets bit 31 of the same 279 cells at the battle's entry and again
    // in the save's reload, and the .BSV holds them clear)
    public byte[][]? FloorFiles { get; set; }

    public byte[][]? ActivationFiles { get; set; }
}

/// <summary>A generator's working state: the forces, the levels it saves, the flags it sets.</summary>
public sealed class GenerationState
{
    public GenerationState(BattlefieldContext context, BattlefieldForces forces)
    {
        Context = context;
        Forces = forces;
    }

    public BattlefieldContext Context { get; }

    public BattlefieldForces Forces { get; }

    public TerrainDescription Terrain { get; } = new();

    /// <summary>The saved levels by level number (<c>level%d.flr</c>).</summary>
    public SortedDictionary<int, BattlefieldLevel> SavedLevels { get; } = [];

    public bool Persistent { get; set; }

    public bool Timed { get; set; }

    public int Roll(int sides) => Forces.RollDice(1, sides);

    /// <summary>Saves a level under its level number.</summary>
    // orig: R004+0x4BCA (1262:0D0A) draft (bytes match): R004+0x493C writes the level as "level%d.flr"; kept in memory here
    public void Save(BattlefieldLevel level) => SavedLevels[level.LevelNumber] = level.Clone();

    /// <summary>mark_persistent_battlefield: the battlefield persists; a new location forgets the cleared levels.</summary>
    // orig: R004+0x20DC (0E76:20DC) draft
    public void MarkPersistent()
    {
        Persistent = true;
        var memory = Context.Memory;
        if (memory.LastLocation != Context.Location)
        {
            memory.ClearedLevels = 0;
            memory.LastLocation = Context.Location;
        }
    }

    /// <summary>The direction (0, 2, 4, 6) from one point to another.</summary>
    // orig: heading-from-to R004+0x2160 (0E76:2160) draft (byte-matched per the draft notes)
    public static int DirectionBetween(int x0, int y0, int x1, int y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        if (dy < dx && -dy > dx)
        {
            return 0;
        }
        if (dx > dy && -dy < dx)
        {
            return 2;
        }
        if (dx < dy && -dy < dx)
        {
            return 4;
        }
        if (dx < dy && dx < -dy)
        {
            return 6;
        }
        return dy < 0 ? 0 : 4;
    }
}

/// <summary>
/// Builds a battlefield as <c>battlefield-builder-entry</c> does: the colour seed from the location, the
/// battle seed, the generator chosen by the battlefield type, then the loader's fix-ups of the
/// enemy kinds and groups.
/// </summary>
// orig: battlefield-builder-entry R004+0x0000 (0E76:0000) draft (the dispatch table is the
// original's 138-word table)
public static class BattlefieldBuilder
{
    public static GeneratedBattlefield Build(BattlefieldContext context, int battlefieldType, int seed, IReadOnlyList<(int Type, int Quality, int Count)> groups)
    {
        var random = context.Random;
        // C: Seed from the current location, draw once for the enemy colours, then seed the battle generator with the supplied seed.
        random.Seed((uint)(ushort)context.Location);
        var variantSeed = random.NextRaw();
        random.Seed((uint)(ushort)seed);
        var forces = new BattlefieldForces(context.Enemies, context.Items, context.Tables, random) { Behaviour = context.Behaviour };
        var state = new GenerationState(context, forces);
        var specs = Specs(groups);
        int levels;
        var start = 0;
        switch (Generator(battlefieldType))
        {
            case BattlefieldGenerator.City:
                levels = CityBattlefield.Build(state, battlefieldType, out start, specs);
                break;
            case BattlefieldGenerator.Wilderness:
                levels = WildBattlefield.Build(state, battlefieldType, specs);
                start = 0;
                break;
            case BattlefieldGenerator.Castle:
                levels = CastleBattlefield.Build(state, battlefieldType, out start, specs);
                break;
            case BattlefieldGenerator.Mine:
                levels = MineBattlefield.Build(state, battlefieldType, specs);
                start = 0;
                break;
            case BattlefieldGenerator.TemplarFortress:
                levels = FortressBattlefield.BuildFortress(state, battlefieldType, out start, specs);
                break;
            case BattlefieldGenerator.Tombs:
                levels = FortressBattlefield.BuildTombs(state, battlefieldType, specs);
                start = 0;
                break;
            case BattlefieldGenerator.DragonCave:
                levels = DragonCaveBattlefield.Build(state, battlefieldType, specs);
                start = 0;
                break;
            case BattlefieldGenerator.Baphomet when context.Citadel is not null:
                levels = CitadelBattlefield.Build(state, battlefieldType, specs);
                start = 0;
                break;
            default:
                // DIVERGENCE: the citadel needs LCASTLE; without it (and for battlefield types no generator handles, as in the
                // original) the field is empty (blank-battlefield, R008 2D62).
                levels = EmptyBattlefield.Build(state, battlefieldType, specs);
                start = 0;
                break;
        }
        forces.FixKinds(levels, variantSeed);
        forces.FixGroups(levels);
        return new GeneratedBattlefield
        {
            Levels = [.. state.SavedLevels.Values],
            Terrain = state.Terrain,
            Forces = forces,
            StartLevel = start,
            Persistent = state.Persistent,
            Timed = state.Timed,
        };
    }

    /// <summary>The three enemy specs (type −1 when missing).</summary>
    private static (int Type, int Quality, int Count)[] Specs(IReadOnlyList<(int Type, int Quality, int Count)> groups) =>
        [.. Enumerable.Range(0, 3).Select(i => i < groups.Count ? groups[i] : (-1, 0, 0))];

    /// <summary>Which generator overlay builds a battlefield type.</summary>
    // orig: battlefield-builder-entry's switch (R004+0x00E0..0x024F)
    public static BattlefieldGenerator Generator(int battlefieldType) => battlefieldType switch
    {
        <= 8 and >= 0 or 0x27 or 0x28 or >= 0x7A and <= 0x7E => BattlefieldGenerator.Castle,
        >= 0x0A and <= 0x10 or >= 0x66 and <= 0x69 or 0x6C or 0x6D or >= 0x7F and <= 0x89 => BattlefieldGenerator.Mine,
        >= 0x11 and <= 0x26 or >= 0x29 and <= 0x2D or 0x56 or 0x6A or 0x6B => BattlefieldGenerator.City,
        >= 0x2E and <= 0x55 or >= 0x61 and <= 0x63 or >= 0x6F and <= 0x79 => BattlefieldGenerator.Wilderness,
        >= 0x57 and <= 0x5D or 0x6E => BattlefieldGenerator.Baphomet,
        0x5E => BattlefieldGenerator.TemplarFortress,
        0x5F => BattlefieldGenerator.Tombs,
        0x60 or 0x64 or 0x65 => BattlefieldGenerator.DragonCave,
        _ => BattlefieldGenerator.Empty,
    };
}

/// <summary>The battlefield generator overlays.</summary>
public enum BattlefieldGenerator
{
    /// <summary>R008 2D62 blank-battlefield.</summary>
    Empty,

    /// <summary>R005..R007 castles and keeps.</summary>
    Castle,

    /// <summary>R009 mines.</summary>
    Mine,

    /// <summary>R010 cities.</summary>
    City,

    /// <summary>R008 wilderness.</summary>
    Wilderness,

    /// <summary>R013 Baphomet's citadel.</summary>
    Baphomet,

    /// <summary>R011 Templar fortress.</summary>
    TemplarFortress,

    /// <summary>R011 tombs.</summary>
    Tombs,

    /// <summary>R012 dragon cave.</summary>
    DragonCave,
}
