using System.Buffers.Binary;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;
using static Darklands.Persistence.RecordBytes;

namespace Darklands.Persistence;

/// <summary>A saved game read back: the game, and the options and comment it was saved with.</summary>
public sealed record LoadedGame(GameState State, bool Music, bool SoundEffects, string Comment)
{
    /// <summary>What the saved game's companion file (a game saved with mods) did; <see cref="ModdedLoad.None"/> without one.</summary>
    public ModdedLoad Mods { get; init; } = ModdedLoad.None;

    /// <summary>The rules the saved game recorded in its header (<see cref="RulesRecord"/>); <see cref="SavedRules.None"/> without a record.</summary>
    public SavedRules Rules { get; init; } = SavedRules.None;

    /// <summary>The party slots naming a record an earlier slot already named: the reader left them empty, their shield letter 0.</summary>
    // orig: R037+0x96BE..0x96D3 (the record read into the first slot naming it); the load screen then asks for "picsshield.pic" (OriginalBehaviour.FixLoadTwoSlotsOneRecord)
    public IReadOnlyList<int> SlotsWithoutRecord { get; init; } = [];
}

/// <summary>
/// The original's saved games (SAVES\DKSAVEn.SAV and its battle file .BSV) ↔ the game state. Every
/// field the model names is read into it and written from it; the bytes it does not name are
/// kept with the state (<see cref="GameState.OriginalSave"/>, <see cref="Character.OriginalRecord"/>,
/// <see cref="Location.OriginalRecord"/>) and written back as they were, so a game that has not
/// changed is saved byte for byte as it was read.
/// </summary>
// orig: save R037+0x2ACE (1462:2ACE) draft; load R037+0x8ED4 (1C7D:0D24)
// matched; tests: OriginalSaveTests
// C: the header, as both functions read and write it (offsets in the file):
//   +00 place name (0x15 bytes: the current location's name, or "Wilderness"), +15 comment (0x4F bytes), +64 party-random-seed,
//   +66 the word 7, +68 year, month, day, hour, +70 florins, groschen, pfennigs, +76 a zero long, +7A party-renown (fame), +7C location-now,
//   +7E party-map-column, +80 party-map-row, +82 DS:A772 (the card), +84 DS:E898 (the card's text state), +86 remembered-card, +88 remembered-card-second,
//   +8A earlier-screen, +8C DS:9072/9074/9076 (bank notes), +92 DS:9078 (philosopher's stone), +94 DS:A67C (hirelings), +96 difficulty-setting
//   (bit 7: saved in a battle), +97 battle-location (DS:DB27), +99 cleared-levels (DS:DA34), +9B column-order[6], +A1 leader, +A2 music-setting, +A3 sound-setting, +A4 map-leave-mode (DS:A891),
//   +A6 a zero byte, +A7 36 zero words (read and discarded).
// Not in the original: in the 36 spare words this program keeps the bank standings of a Fixed game (+A7..+AE, marker "BK") and the
//   rules record of a game that is not Original (+AF..+EE, marker "RL", RulesRecord); the original game reads and discards them,
//   and its own save writes them as zeros.
public static class OriginalSaves
{
    private const int PlaceAt = 0x00;
    private const int PlaceLength = 0x15;
    private const int CommentAt = 0x15;
    private const int CommentLength = 0x4F;
    private const int SeedAt = 0x64;
    private const int VersionAt = 0x66;
    private const int DateAt = 0x68;
    private const int PurseAt = 0x70;
    private const int ZeroLongAt = 0x76;
    private const int FameAt = 0x7A;
    private const int LocationAt = 0x7C;
    private const int MapXAt = 0x7E;
    private const int MapYAt = 0x80;
    private const int CardAt = 0x82;
    private const int SavedCardAt = 0x86;
    private const int SavedCard2At = 0x88;
    private const int PreviousCardAt = 0x8A;

    /// <summary>The highest card number of the game's table: the original save format holds no other (mods' cards go to a companion file).</summary>
    public const int LastOriginalCard = 365;

    /// <summary>The map's card (0x0C): what a modded game's save names for a card number above 365 that no mod knows.</summary>
    public const int MapCard = 0x0C;

    /// <summary>A place's card that leads nowhere (0x62, a closed place): what a save holds for a mod's card on a place that no mod knows.</summary>
    public const int ClosedPlaceCard = 0x62;

    /// <summary>The header offsets of the card, the two remembered cards and the previous card (ModdedSaves.CardsOf's order).</summary>
    public static readonly int[] CardFieldOffsets = [CardAt, SavedCardAt, SavedCard2At, PreviousCardAt];
    private const int BankNotesAt = 0x8C;
    private const int PhilosophersStoneAt = 0x92;
    private const int HirelingsAt = 0x94;
    private const int DifficultyAt = 0x96;
    private const int BattleLocationAt = 0x97;
    private const int ClearedLevelsAt = 0x99;
    private const int MarchingOrderAt = 0x9B;
    private const int LeaderAt = 0xA1;
    private const int MusicAt = 0xA2;
    private const int SoundAt = 0xA3;
    private const int MapLeaveModeAt = 0xA4;
    private const int ZerosAt = 0xA6;

    // Not in the original: where the Fixed rules keep the bank standings (F-1 set 1b), and their marker ("BK")
    private const int StandingsAt = 0xA7;
    private const ushort StandingsMark = 0x4B42;

    /// <summary>The word the original writes at +0x66 (v7o = 7); the loader skips it.</summary>
    private const int Version = 7;

    /// <summary>The comment the save dialog offers.</summary>
    // orig: `char comment[0x29] = "Darklands"` in game-store-entry R037+0x2A68 (1462:2A68) matched
    public const string DefaultComment = "Darklands";

    /// <summary>The place name of a game saved outside any location.</summary>
    public const string Wilderness = "Wilderness";

    private const byte InBattleBit = 0x80;

    // ---- reading ------------------------------------------------------------------------

    /// <summary>
    /// Reads a saved game. <paramref name="running"/> is the game being played when the player loads
    /// from inside one: what the original does not save (the random generator, the bankers' standings,
    /// the saintly-changes option, a city record it does not reread) carries over from it.
    /// </summary>
    // orig: R037+0x8ED4 (1C7D:0D24) matched
    // C: the loader reads the header in the order of its fields, then `if (difficulty-setting & 0x80) { DS:9081 |= 1; difficulty-setting &= 0x7f; }`,
    // difficulty-display(1) and the "Loading Game" box (the presentation's), the party block, the party's records into their slots (the
    // others are skipped), the slot colours, the events, the location block, saved-game-read (which rebuilds charactr.tmp, locs.tmp and an
    // empty cache.tmp and recounts party-headcount from the slots' status), the rest of the file as cache.tmp, then city-description and city-record
    // of location-now from darkland.dsc and darkland.cty, and battle-reload (the .BSV).
    // C: Shield letters below 'A' become 'A'. DOS also resets bytes 0x80..0xFF because it reads them as negative. C# keeps them.
    // C: DS:9081 bit 0 (a game saved in a battle) is GameState.ResumeBattle: the game takes the battle up from the .BSV (GameState.BattleFile).
    // DIVERGENCE: the missing-file exits ("load", "cache", "city": printf and exit(1)) are the caller's (a missing .SAV is not listed;
    // the city records come from the game data).
    public static LoadedGame Read(ReadOnlySpan<byte> sav, ReadOnlySpan<byte> bsv, string fileName, IGameData data,
        GameState? running = null, IRandomSource? random = null)
    {
        // C: a file whose character count runs past its records (written with a party slot of status 0: the Wild Hunt's victim, Wild
        // C: Hunt card 0x41, or another tool's DKSAVE40) is read out of step: the records, events and places come from the wrong bytes.
        // DIVERGENCE: depending on those bytes the original either goes on with the garbled game (DKSAVE40's re-save) or stops with
        // run-time error R6001, "null pointer assignment", back to DOS (a re-save after losing to the Wild Hunt; card oracle, then the
        // lockstep oracle); the rewrite loads the garbled game and goes on, never crashing.
        var file = SaveFile.Parse(sav, fixedLocationTable: true);
        // C: the date, location-now and the location table are taken as they are (SaveFile.ImpossibleValue: what no game holds).
        // DIVERGENCE: not modelled: on a hand-edited month outside 0..11, location-now outside the places or a short location table the
        //   original reads past its tables where they are indexed (undefined memory); the rewrite reads the values as they are and throws
        //   IndexOutOfRange in the code that indexes them. The player's game refuses such a file first (OriginalBehaviour.FixImpossibleSavedGame).
        var h = file.Header;
        var state = new GameState(random ?? running?.Random ?? new MscRandom()) { Data = data };
        if (running is not null)
        {
            state.Behaviour = running.Behaviour;
            state.Parameters = running.Parameters;
            // C: the item store screen's working table (2E38:37F4) is not in the save: a load keeps what the run left in it.
            state.StoreTable = running.StoreTable;
            state.OptionFlags = running.OptionFlags;
            // C: DS:160C is not in the .SAV: the running game's value stays (unless a battle file restores it, below).
            state.LastCastleFlags = running.LastCastleFlags;
            state.ClockSeed = running.ClockSeed;
            state.Messages = running.Messages;
            state.FuggerStanding = running.FuggerStanding;
            state.MediciStanding = running.MediciStanding;
            state.HanseStanding = running.HanseStanding;
            state.ShowSaintlyChanges = running.ShowSaintlyChanges;
            state.ReportSkillChanges = running.ReportSkillChanges;
            state.PartyTerrain = running.PartyTerrain;
            // C: the battle mode, battlefield, seed and enemy types (DS:A766..A770), the combat flags (DS:9080) and the result (DS:A893) are
            // globals the save does not hold.
            var orders = running.BattleOrders;
            state.BattleOrders.Mode = orders.Mode;
            state.BattleOrders.BattlefieldType = orders.BattlefieldType;
            state.BattleOrders.Seed = orders.Seed;
            orders.EnemyTypes.CopyTo(state.BattleOrders.EnemyTypes, 0);
            state.BattleOrders.Flags = orders.Flags;
            state.BattleOrders.Result = orders.Result;
        }
        state.Date = new GameDate((short)Word(h, DateAt + 6), (short)Word(h, DateAt + 4), (short)Word(h, DateAt + 2), (short)Word(h, DateAt));
        // C: DS:A67C is read from the save (saved-game-read: fread(&DS:A67C, 2, 1, fi)).
        state.HirelingCount = Word(h, HirelingsAt);
        state.CurrentCard = Word(h, CardAt);
        state.SavedCard = Word(h, SavedCardAt);
        state.SavedCard2 = Word(h, SavedCard2At);
        state.PreviousCard = Word(h, PreviousCardAt);
        state.Difficulty = (Difficulty)(h[DifficultyAt] & ~InBattleBit);
        // Not in the original: the bank standings a Fixed game kept in the spare words (F-1 set 1b): set aside until the loaded game's
        //   rules are known (DarklandsGame applies them when those are Fixed)
        state.SavedStandings = BinaryPrimitives.ReadUInt16LittleEndian(h.AsSpan(StandingsAt)) == StandingsMark
            ? (BinaryPrimitives.ReadInt16LittleEndian(h.AsSpan(StandingsAt + 2)), BinaryPrimitives.ReadInt16LittleEndian(h.AsSpan(StandingsAt + 4)),
                BinaryPrimitives.ReadInt16LittleEndian(h.AsSpan(StandingsAt + 6)))
            : null;
        state.Battlefield.LastLocation = Word(h, BattleLocationAt);
        state.Battlefield.ClearedLevels = Word(h, ClearedLevelsAt);
        state.MapLeaveMode = Word(h, MapLeaveModeAt);
        h.AsSpan(MarchingOrderAt, state.MarchingOrder.Length).CopyTo(state.MarchingOrder);
        state.MapPosition = new MapPosition(Word(h, MapXAt), Word(h, MapYAt));

        // The roster, then the party slots (the same objects).
        foreach (var record in file.Characters)
        {
            state.Roster.Characters.Add(CharacterRecords.Read(record));
        }
        var party = new Party
        {
            // C: party-random-seed is read as an int; the game uses it as an unsigned 16-bit seed (NewGame.PartySeed).
            Seed = UWord(h, SeedAt),
            Purse = ReadMoney(h, PurseAt),
            Fame = Word(h, FameAt),
            BankNotes = ReadMoney(h, BankNotesAt),
            PhilosophersStone = Word(h, PhilosophersStoneAt),
            LeaderIndex = (sbyte)h[LeaderAt],
        };
        var readRecordIds = new HashSet<int>();
        var slotsWithoutRecord = new List<int>();
        for (var slot = 0; slot < SaveFile.PartySlots; slot++)
        {
            var id = file.PartyIds[slot];
            Character member;
            if (id >= 0 && id < state.Roster.Characters.Count && !readRecordIds.Add(id))
            {
                // A second slot naming an already read record stays empty (the reasons follow).
                // C: a second slot naming a record already read: saved-game-read R037+0x8ED4 reads each record into the FIRST slot naming it
                // C: (R037+0x96BE..0x96D3 searches the slots from 0), so this slot gets nothing and keeps the slot memory (status 0 after the
                // C: load's clear, zeros after start-up); ids[] keep naming the record (CharacterRoster.KeepSecondSlot), and the writer
                // C: R037+0x2ACE writes the record from the first slot again (R037+0x3520..0x3531): such a save stays as it was.
                slotsWithoutRecord.Add(slot);
                // C: the load screen then exits (code 99): R037+0x86DA..0x8754 loads pics\shield<letter>.pic for every slot whose id is not
                //   -1, and this slot's letter byte (DS:9C6A + 0x80 x slot) is 0, so "pics\shield.pic" is missing (lockstep session
                //   carry-dup-resave: program exit 99 at R037+0x84BA+0x29F); the slot is listed in SlotsWithoutRecord, and DarklandsGame.LoadSavedGame
                //   reproduces the exit (the original bug's switch FixLoadTwoSlotsOneRecord, on in DataSafe: the game goes on with the slot empty).
                member = new Character { Status = CharacterStatus.Empty, Weapon = new EquippedItem(-1, 0), MissileWeapon = new EquippedItem(-1, 0) };
                state.Roster.PartySlots[slot] = id;
                state.Roster.KeepSecondSlot(member, id);
            }
            else if (id >= 0 && id < state.Roster.Characters.Count)
            {
                member = state.Roster.Characters[id];
                state.Roster.PartySlots[slot] = id;
                // C: charactr.tmp keeps the record as read until the member leaves through R037+0x3B58 (CharacterRoster.StoredRecord).
                state.Roster.KeepStored(member, state.Roster.Characters[id].Copy());
                if (member.ShieldLetter < 'A')
                {
                    member.ShieldLetter = 'A';
                }
            }
            else
            {
                // C: a slot without a record keeps the status the load left (party[i][0] = 0): an empty slot.
                // C: the load reads no record into it, so the slot memory is the program's (zero after start-up): join-party-member there keeps
                // C: weapon and missile qualities 0 (record +0x58/+0x5A), not the 25 of an empty hand.
                member = new Character { Status = CharacterStatus.Empty, Weapon = new EquippedItem(-1, 0), MissileWeapon = new EquippedItem(-1, 0) };
                state.Roster.MarkOffRoster(member);
            }
            member.Image = Text(file.Images, slot * SaveFile.ImageSize, SaveFile.ImageSize);
            member.ImagePalette = file.Palettes[(slot * SaveFile.PaletteSize)..((slot + 1) * SaveFile.PaletteSize)];
            party.Slots.Add(member);
        }
        // C: saved-game-read recounts party-headcount as the last slot whose status is not 0, plus one; the empty slots after it are not part of the
        // C: party but keep what was read into them (Party.TrimToSize).
        party.TrimToSize();
        state.Party = party;

        for (var i = 0; i < file.Locations.Count; i++)
        {
            state.Locations.Add(LocationRecords.Read(i, file.Locations[i]));
        }
        state.CurrentLocation = Word(h, LocationAt);
        // DIVERGENCE: more than 300 events would overrun the original's table; the rest are dropped.
        for (var i = 0; i < file.Events.Count && i < EventLog.Capacity; i++)
        {
            state.Events.Put(i, EventRecords.Read(file.Events[i]));
        }
        state.ItemStores.Load(file.Cache);
        LoadCityRecord(state, running);

        BattleSaveFile? battle = null;
        if (!bsv.IsEmpty)
        {
            battle = BattleSaveFile.Parse(bsv);
            // C: battle-reload runs last: its DS:DA34 (and marching order) replace the header's.
            state.Battlefield.ClearedLevels = battle.ClearedLevels;
            battle.MarchingOrder.CopyTo(state.MarchingOrder);
            state.LastCastleFlags = battle.LastCastleFlags;
            state.BattleFile = battle.ToBattleFile();
            // C: the restore reads the seed word +0x16F1 into DS:DAD7, not into DS:D6CE, which the next save writes there: until a battle
            // sets it, the program's DS:D6CE stays (0 in a program that has had no battle; lockstep session mapsave: DKSAVE17's 0x494C saved as 0).
            var seed = running?.BattleFile is { } before ? before.Variables.AsSpan(Core.Battles.BattleVariables.Seed, 2) : stackalloc byte[2];
            seed.CopyTo(state.BattleFile.Variables.AsSpan(Core.Battles.BattleVariables.Seed, 2));
            // C: the restore masks the combat flags with 0x10 (a byte operation: DS:9081, their high byte, is the loader's).
            state.BattleOrders.Flags = state.BattleOrders.Flags & ~0xFF | state.BattleOrders.Flags & 0x10;
        }
        else
        {
            // C: without a battle file the restore returns at once: the program's battle variables and work files stay as they were.
            state.BattleFile = running?.BattleFile?.Clone();
        }
        if (state.BattleFile is { } held)
        {
            // C: the compressor's work area is the program's (read-buffer + 0x4E20), not the saved game's.
            held.Compressor = running?.BattleFile?.Compressor ?? held.Compressor;
        }
        // C: DS:9081 bit 0: the main loop starts the battle again instead of the card.
        state.ResumeBattle = (h[DifficultyAt] & InBattleBit) != 0;
        state.OriginalSave = new SaveImage
        {
            FileName = fileName,
            Header = (byte[])h.Clone(),
            Images = (byte[])file.Images.Clone(),
            Palettes = (byte[])file.Palettes.Clone(),
        };
        // Not in the original: the rules record in the spare words (RulesRecord); the game applies it (DarklandsGame), the reader only reads it
        return new LoadedGame(state, h[MusicAt] == 1, h[SoundAt] == 1, Text(h, CommentAt, CommentLength))
        {
            SlotsWithoutRecord = slotsWithoutRecord,
            Rules = RulesRecord.Read(h),
        };
    }

    /// <summary>
    /// city-record after a load: the record of location-now read from DARKLAND.CTY. Outside the cities the
    /// read lands elsewhere in the file: in the wilderness (−1) the seek fails and the record is the
    /// file's first 0x26E bytes (the city count byte and most of city 0); past the last city nothing is
    /// read and the record stays as it was.
    /// </summary>
    // orig: R037+0x8ED4 skips the count byte in DARKLAND.CTY and reads the 0x26E-byte record for the current location.
    // C: the read is CityFile.Read over the running game's record: from the start screen that is the record world-read read at
    // C: start-up for the random first city (NewGame.StartUp, which the game passes as the running state).
    private static void LoadCityRecord(GameState state, GameState? running)
    {
        if (CityFile.Read(state.Data, state.CurrentLocation, running?.City) is { } record)
        {
            state.City = record;
        }
    }

    // ---- writing ------------------------------------------------------------------------

    /// <summary>Sets the in-battle bit (bit 7 of the difficulty byte) of written .SAV bytes, as the original's writer does for any save made while
    /// a battle runs (R037+0x2B57 under `if (DS:907A == 1)`): the headless host's state step, which writes the game without a battle argument.</summary>
    public static void MarkWrittenInBattle(byte[] sav) => sav[DifficultyAt] |= InBattleBit;

    /// <summary>True when the .SAV bytes were written in a battle (the in-battle bit).</summary>
    public static bool WrittenInBattle(ReadOnlySpan<byte> sav) => (sav[DifficultyAt] & InBattleBit) != 0;

    /// <summary>
    /// The saved game of a state: the .SAV bytes and the .BSV bytes (the program's battle file: the last battle's or the last
    /// load's, zeros in a program that has had neither).
    /// </summary>
    /// <param name="comment">The comment typed in the save dialog; null keeps the one the game was read with.</param>
    // orig: R037+0x2ACE (1462:2ACE) draft (unmatched: the `nel > ixn` loop test's operand order)
    // C: `if (DS:907A == 1)` (saving in a battle): the members' readied items are put away (thunk 09C0:1CCF/1cc5/1cbb), difficulty-setting |= 0x80,
    // locs.tmp and events.tmp are read back into memory first (the events into slots 0..n-1 over the battle's: EventLog.Reload), and the
    // box is drawn in colour 9; after the file is written every event is freed again (EventLog.ReleaseAfterSave): the battle goes on with an
    // empty table, and what it had added is lost (in slots n and up it was saved with the game).
    // C: in a battle the party's records are its combatant records (PartyRecordInBattle) and the battle file is written from the battle.
    // C: party-headcount is recomputed from the slots of charactr.tmp every time (DKSAVE40, written by another tool with 6, is saved with 4);
    // then charactr.tmp's count nd and, for each of the nd roster entries in order: a party member's record from memory (combatants,
    // saints, formulas, pack) with one charactr.tmp record read past it, nothing at all when the slot's status `party[je][0]` is 0, any
    // other entry the next record read from charactr.tmp. A status-0 slot (a loaded file can have them: DKSAVE40 has two) so leaves the
    // entries after it that many records late and the file that many records short of nd, as the original writes it (lockstep oracle).
    // C: the events are written in slot order without the empty slots, then the word 0x19E and the 414 location records, then cache.tmp.
    // C: DS:A67C, which the original recomputes when a hireling joins, is written as read while nobody has joined.
    // DIVERGENCE: the bytes after the place name and the comment are stack left-overs in the original; a new text is followed by zeros.
    // C: the .BSV: the battle-state save R003+0x00DC writes the program's battle file (GameState.BattleFile: the battle's variables and the last
    // battlefield's levels and files); before any battle or battle file (a new game) the variables are the program's zeros.
    // DIVERGENCE: no original: in a game with mods (savedCardOf not null) a number above LastOriginalCard is never written: a mod's new
    //   card is written as the game's card savedCardOf gives for it, any other as the map (MapCard), so the original game loads every
    //   file written here (ModdedSaves keeps the real number). Without mods (savedCardOf null) every number is written as it is, as the
    //   original writes it (a garbled file read back keeps its words).
    // Not in the original: with rulesRecord not null the header's spare words after the bank standings hold the game's rules
    //   (RulesRecord); null leaves them zero, as the original writes them (an Original game, the testers' faithful game).
    // Not in the original: `written`, when given, receives the character each record of the file was written from, in the file's order
    //   (a mod's new formulae, release 1.3 step R5c, are listed by record in the companion file); the file is the same either way.
    public static (byte[] Sav, byte[] Bsv) Write(GameState state, string? comment = null, bool music = true, bool soundEffects = true,
        Core.Battles.Battle? inBattle = null, Func<int, int?>? savedCardOf = null, OriginalBehaviour? rulesRecord = null,
        List<Character>? written = null)
    {
        int Card(int number) =>
            number <= LastOriginalCard || savedCardOf is null ? number
            : savedCardOf(number) is { } saved && saved is >= 0 and <= LastOriginalCard ? saved
            : MapCard;
        var cards = (Card(state.CurrentCard), Card(state.SavedCard), Card(state.SavedCard2), Card(state.PreviousCard));
        int PlaceCard(int number) =>
            number <= LastOriginalCard ? number
            : savedCardOf!(number) is { } saved && saved is >= 0 and <= LastOriginalCard ? saved
            : ClosedPlaceCard;
        if (inBattle is not null)
        {
            state.Events.Reload();
        }
        var image = state.OriginalSave as SaveImage;
        var file = new SaveFile { Header = image is null ? new byte[SaveFile.HeaderSize] : (byte[])image.Header.Clone() };
        var h = file.Header;
        // orig: the saved game's writer R037+0x2ACE writes the current location's name (or "Wilderness") every time
        // C: so a file whose header named another place (DKSAVE0: "Prag" at location-now 85, Pressburg) names location-now's after a save, as in the original.
        PutText(h, PlaceAt, PlaceLength, PlaceName(state));
        PutText(h, CommentAt, CommentLength, comment ?? (image is null ? DefaultComment : Text(h, CommentAt, CommentLength)));
        PutWord(h, SeedAt, state.Party.Seed);
        PutWord(h, VersionAt, Version);
        PutWord(h, DateAt, state.Date.Year);
        PutWord(h, DateAt + 2, state.Date.Month);
        PutWord(h, DateAt + 4, state.Date.Day);
        PutWord(h, DateAt + 6, state.Date.Hour);
        PutMoney(h, PurseAt, state.Party.Purse);
        h.AsSpan(ZeroLongAt, 4).Clear();
        PutWord(h, FameAt, state.Party.Fame);
        PutWord(h, LocationAt, state.CurrentLocation);
        PutWord(h, MapXAt, state.MapPosition.X);
        PutWord(h, MapYAt, state.MapPosition.Y);
        PutWord(h, CardAt, cards.Item1);
        PutWord(h, SavedCardAt, cards.Item2);
        PutWord(h, SavedCard2At, cards.Item3);
        PutWord(h, PreviousCardAt, cards.Item4);
        PutMoney(h, BankNotesAt, state.Party.BankNotes);
        PutWord(h, PhilosophersStoneAt, state.Party.PhilosophersStone);
        // C: DS:A67C, the cached hireling count (GameState.HirelingCount).
        PutWord(h, HirelingsAt, state.HirelingCount);
        // C: bit 7 of the difficulty is set when saving in a battle: R037+0x2AEF `if (DS:907A == 1)` (a battle runs) ... R037+0x2B57 sets it.
        // DIVERGENCE: `|| state.ResumeBattle` has no counterpart in the original (the bit depends on DS:907A only). It changes no save made in
        // play: every save in a battle passes the battle (inBattle), the save dialog outside one is refused while a battle is fought, and
        // ResumeBattle is set outside a running battle only between a load and the restarted battle, where no input is taken. It serves the
        // headless host's state writer (no battle argument) in a battle taken up from a save, where the original's DS:907A is 1.
        h[DifficultyAt] = (byte)((int)state.Difficulty & ~InBattleBit | (inBattle is not null || state.ResumeBattle ? InBattleBit : 0));
        PutWord(h, BattleLocationAt, state.Battlefield.LastLocation);
        PutWord(h, ClearedLevelsAt, state.Battlefield.ClearedLevels);
        // C: the marching order (DS:C624 / DS:C629) is one global: the header and the battle file's variables (+0x1573) are both
        // C: written from it (GameState.MarchingOrder, which a battle keeps up to date and a battle file's copy replaces on loading).
        if (inBattle is not null && state.BattleFile is { } running)
        {
            // C: a battle saved while it runs works on the global itself: the order its variables were just written with is the game's.
            running.Variables.AsSpan(Core.Battles.BattleVariables.MarchingOrder, state.MarchingOrder.Length).CopyTo(state.MarchingOrder);
        }
        state.MarchingOrder.CopyTo(h, MarchingOrderAt);
        h[LeaderAt] = (byte)state.Party.LeaderIndex;
        if (state.BattleFile is { } held)
        {
            state.MarchingOrder.CopyTo(held.Variables, Core.Battles.BattleVariables.MarchingOrder);
            if (inBattle is not null)
            {
                // C: the cleared levels (DS:DA34, with this battle's encounters) and the leader are the battle's while it runs.
                h[ClearedLevelsAt] = held.Variables[Core.Battles.BattleVariables.ClearedLevels];
                h[ClearedLevelsAt + 1] = held.Variables[Core.Battles.BattleVariables.ClearedLevels + 1];
                h[LeaderAt] = (byte)inBattle.Leader;
            }
        }
        PutOption(h, MusicAt, music);
        PutOption(h, SoundAt, soundEffects);
        PutWord(h, MapLeaveModeAt, state.MapLeaveMode);
        h.AsSpan(ZerosAt).Clear();
        // Not in the original: the Fixed rules keep the bank standings in the spare words (F-1 set 1b, B-047d71): a marker, then the
        //   Fugger's, the Medici's and the Hanse's (DKED leaves these bytes alone; the original's own save writes zeros there)
        if (state.Behaviour.FixBankStandingsSaved)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(h.AsSpan(StandingsAt), StandingsMark);
            BinaryPrimitives.WriteInt16LittleEndian(h.AsSpan(StandingsAt + 2), (short)state.FuggerStanding);
            BinaryPrimitives.WriteInt16LittleEndian(h.AsSpan(StandingsAt + 4), (short)state.MediciStanding);
            BinaryPrimitives.WriteInt16LittleEndian(h.AsSpan(StandingsAt + 6), (short)state.HanseStanding);
        }
        if (rulesRecord is not null)
        {
            RulesRecord.Write(h, rulesRecord);
        }

        state.Roster.Reconcile(state.Party);
        state.Roster.PartySlots.CopyTo(file.PartyIds, 0);
        file.PartySize = PartySizeOf(file.PartyIds);
        file.Images = image is null ? new byte[file.Images.Length] : (byte[])image.Images.Clone();
        file.Palettes = image is null ? new byte[file.Palettes.Length] : (byte[])image.Palettes.Clone();
        for (var slot = 0; slot < SaveFile.PartySlots; slot++)
        {
            // C: member-shield-picture / member-colours keep a departed member's figure (party-member-erase clears only the status byte)
            var member = slot < state.Party.Slots.Count ? state.Party.Slots[slot] : state.Party.SpareRecord(slot);
            if (member is null)
            {
                continue;
            }
            PutText(file.Images, slot * SaveFile.ImageSize, SaveFile.ImageSize, member.Image);
            member.ImagePalette.AsSpan(0, Math.Min(member.ImagePalette.Length, SaveFile.PaletteSize))
                .CopyTo(file.Palettes.AsSpan(slot * SaveFile.PaletteSize, SaveFile.PaletteSize));
        }
        // C: `nextStoredRecord`: the charactr.tmp record the writer's next read gets.
        var nextStoredRecord = 0;
        for (var i = 0; i < state.Roster.Characters.Count; i++)
        {
            var slot = Array.IndexOf(state.Roster.PartySlots, i);
            if (slot >= 0 && slot < state.Party.Slots.Count)
            {
                var member = state.Party.Slots[slot];
                var fighting = inBattle is not null && slot < Core.Battles.Combatant.PartySlots && inBattle[slot].Member == member;
                // C: `if (party[je][0])`: the status byte of the slot's record in memory (its combatant record in a battle).
                // BUG: OriginalBehaviour.FixSaveWriterSkipsEmptySlots - R037+0x2ACE leaves the record out and writes the full count, so the file is short and the original's loader reads out of step.
                // DIVERGENCE: with the fix (data safety, switchable; on in the player's game) the record of the status-0 slot is written like the others and the count is true.
                if ((fighting ? inBattle![slot].Status : member.Status) == CharacterStatus.Empty && !state.Behaviour.FixSaveWriterSkipsEmptySlots)
                {
                    continue;
                }
                file.Characters.Add(fighting ? PartyRecordInBattle(member, inBattle![slot]) : CharacterRecords.Write(member));
                written?.Add(member);
                nextStoredRecord++;
            }
            else if (slot >= 0 && !state.Behaviour.FixSaveWriterSkipsEmptySlots)
            {
                // BUG: OriginalBehaviour.FixSaveWriterSkipsEmptySlots - the same for a slot past party-headcount: the writer tests all five ids, and a
                // slot past party-headcount has status 0 (party-headcount is one past the last slot of status != 0), so its record is left out as well.
                continue;
            }
            else
            {
                var stored = state.Roster.StoredRecord(nextStoredRecord++);
                file.Characters.Add(CharacterRecords.Write(stored));
                written?.Add(stored);
            }
        }
        file.CharacterCount = state.Roster.Characters.Count;
        foreach (var (_, e) in state.Events.All())
        {
            file.Events.Add(EventRecords.Write(e));
        }
        if (inBattle is not null)
        {
            state.Events.ReleaseAfterSave();
        }
        // DIVERGENCE: the original always writes 414 records; a state with another number of places (tests) writes what it has.
        // DIVERGENCE: no original: a place leading to a mod's new card (release 1.3 R6) holds the game card the card saves as (or
        //   0x62, no card, for one no mod knows), so the original game loads the file; the companion file keeps the mod's number.
        //   Without mods every number is a game card's and is written as it is.
        foreach (var l in state.Locations)
        {
            var record = LocationRecords.Write(l);
            if (savedCardOf is not null && (l.ArrivalCard > LastOriginalCard || l.EncounterCard > LastOriginalCard))
            {
                RecordBytes.PutWord(record, LocationRecords.ArrivalCardAt, PlaceCard(l.ArrivalCard));
                RecordBytes.PutWord(record, LocationRecords.EncounterCardAt, PlaceCard(l.EncounterCard));
            }
            file.Locations.Add(record);
        }
        file.Cache = CacheFile.Write(state.ItemStores);
        // C: a program that has fought no battle and loaded no battle file writes its start globals (BattleFile.ProgramStartVariables: no
        //   levels) and the work files its folder holds (the game host gives a new game that battle file, DarklandsGame.ProgramBattleFile).
        return (file.ToBytes(), BattleSaveFile.Write(state.BattleFile ?? new Core.Battles.BattleFile()));
    }

    /// <summary>
    /// A party member's record saved in a battle: the record is its combatant record in the original, so what the battle
    /// changed (status, attributes, equipment, potions, the pack) and where it stands and what it does are in it.
    /// </summary>
    // orig: R037+0x2ACE (1462:2ACE) writes the slot's combatant record (0x80 bytes at DS:9C55), saints, formulas and pack for a party member
    // C: the record byte +0x1C is the combatant's slot (set at each battle start, below); +0x02 is the
    //   screen Y and +0x0E the pose's info pointer (CombatantRecords.WriteAnimation). Checked against the original's own Alt-S saves in a battle
    //   (lockstep sessions b3-save-fight, -2, -3: five saves of four members in the walking pose, all 0x80 bytes agree, +0x0E = DS:CAB4 +
    //   0x90 x slot). A save is refused in real combat (DS:9920 = 2, R014+0x0000), so the fighting and hit poses are not saved; the dying and
    //   reload pointers are from the asm (R014+0x3C2E..0x3C38).
    private static byte[] PartyRecordInBattle(Character member, Core.Battles.Combatant c)
    {
        var copy = member.Copy();
        copy.Status = c.Status;
        for (var k = 0; k < Character.AttributeCount; k++)
        {
            copy.Attributes[k] = c.Attributes[k];
            copy.AttributeMaximums[k] = c.Maximums[k];
        }
        for (var k = 0; k < Character.SkillCount; k++)
        {
            copy.Skills[k] = c.Skills[k];
        }
        // C: the pack is the member's 64 entries the battle works on (entries past the count included).
        copy.Pack.CopyFrom(c.Items);
        var record = CharacterRecords.Write(copy);
        CombatantRecords.Write(c, record);
        CombatantRecords.WriteAnimation(c, record);
        // orig: battle-state-reset R002+0x1830 (R002+0x19FE..0x1A07) stores the combatant's own index i at +0x1C of every record at each battle start
        record[0x1C] = (byte)c.Index;
        return record;
    }

    // C: DOS takes the name at offset 0x26 for locations 0 through 0x19D. Use "Wilderness" outside that range or when the record is missing.
    private static string PlaceName(GameState state) =>
        state.CurrentLocation >= 0 && state.CurrentLocation < SaveFile.LocationCount && state.CurrentLocation < state.Locations.Count
            ? state.Locations[state.CurrentLocation].Name
            : Wilderness;

    /// <summary>The saved game the state was read from or last saved to ("DKSAVE3.SAV"), or null.</summary>
    public static string? FileNameOf(GameState state) => (state.OriginalSave as SaveImage)?.FileName;

    /// <summary>
    /// After a save to <paramref name="fileName"/>: the written bytes become what the state is compared
    /// with next time (DS:A680, the loaded game's name, is the new file's).
    /// </summary>
    // orig: R037+0x2ACE stores the first free dksaveN.sav name in DS:A680. Here SaveFolder.NextName selects the name and Saved records it.
    public static void Saved(GameState state, string fileName, byte[] sav)
    {
        var file = SaveFile.Parse(sav);
        state.OriginalSave = new SaveImage
        {
            FileName = fileName,
            Header = file.Header,
            Images = file.Images,
            Palettes = file.Palettes,
        };
    }

    // C: The last occupied slot sets the party size. Gaps before it count, and an empty party has size zero.
    private static int PartySizeOf(int[] ids)
    {
        var size = 0;
        for (var slot = 0; slot < ids.Length; slot++)
        {
            if (ids[slot] != -1)
            {
                size = slot + 1;
            }
        }
        return size;
    }

    private static Money ReadMoney(ReadOnlySpan<byte> h, int at) => new((short)Word(h, at), (short)Word(h, at + 2), (short)Word(h, at + 4));

    private static void PutMoney(Span<byte> h, int at, Money m)
    {
        PutWord(h, at, m.Florins);
        PutWord(h, at + 2, m.Groschen);
        PutWord(h, at + 4, m.Pfennigs);
    }

    // C: the options are 1 (on) or 0 (off, toggled with ^= 1); the loader tests == 1. A value that already reads right is kept.
    private static void PutOption(Span<byte> h, int at, bool on)
    {
        if ((h[at] == 1) != on)
        {
            h[at] = (byte)(on ? 1 : 0);
        }
    }

    /// <summary>What the state keeps of the file it was read from.</summary>
    private sealed class SaveImage
    {
        public required string FileName { get; init; }

        public required byte[] Header { get; init; }

        public required byte[] Images { get; init; }

        public required byte[] Palettes { get; init; }
    }
}
