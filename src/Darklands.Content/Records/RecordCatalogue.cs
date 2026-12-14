using System.Globalization;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.World;

namespace Darklands.Content.Records;

/// <summary>When a change to a field takes effect, as a mod makes it (release 1.3: the items' and cities' fields first).</summary>
public enum FieldEffect
{
    /// <summary>At once, also in a game already running (the record is read again on every load).</summary>
    RunningGame,

    /// <summary>From the next battle; a battle saved in progress keeps the copy it holds.</summary>
    NextBattle,

    /// <summary>For new games only: a saved game holds its own copy of the record (the 414 places).</summary>
    NewGamesOnly,

    /// <summary>At once; a saved game's packs hold a copy of it, refreshed from the data layer on load in a game played with the mod.</summary>
    SavedCopy,

    /// <summary>Words: changed by a language pack, not by a data mod.</summary>
    Text,

    /// <summary>What the field does is not known yet; it is shown, and no mod may change it until it is.</summary>
    Unknown,
}

/// <summary>One field of a record kind: its readable name (the name a mod's file will use), its label, its range and when a change takes effect.</summary>
/// <param name="Name">The field's name in a mod's files: readable English, lower camel case ("mysticNumber").</param>
/// <param name="Label">The field's label in the Workshop ("Mystic number").</param>
/// <param name="Range">The values the file's field can hold, in words ("0 to 255").</param>
/// <param name="Note">What the game does with it, when that helps a modder (empty if the label says enough).</param>
/// <param name="Spot">Where the field is in its record's bytes, for a field a mod may change; null: no mod may change it (yet).</param>
public sealed record RecordField(string Name, string Label, string Range, FieldEffect Effect, string Note = "", RecordSpot? Spot = null)
{
    /// <summary>A mod may change the field.</summary>
    public bool CanPatch => Spot is not null;
}

/// <summary>
/// Where a field a mod may change sits in its record, and the values it takes: <paramref name="Size"/> bytes (1, 2 or 4, low
/// byte first) at <paramref name="Offset"/> from the record's start, from <paramref name="Min"/> to <paramref name="Max"/>.
/// </summary>
/// <param name="Bits">The field is a set of bits (shown and written as 0x… in a mod's file; a plain number is read too).</param>
/// <param name="Signed">The game reads the field as a signed number. Its range may still be narrower than the bytes allow: a
/// shop quality is a signed byte, but a mod may only set it from 0 to 127.</param>
public sealed record RecordSpot(int Offset, int Size, long Min, long Max, bool Bits = false, bool Signed = false)
{
    /// <summary>
    /// For a field that holds an item's number (an enemy's weapons and armour): where the item's type byte sits beside it. A change
    /// writes both, the type taken from the item's own record, so the pair never disagrees; −1 (no item) writes −1 to both.
    /// </summary>
    public int? ItemTypeAt { get; init; }

    /// <summary>The field holds an item's number (<see cref="ItemTypeAt"/>).</summary>
    public bool IsItem => ItemTypeAt is not null;

    /// <summary>The field's value in a record's bytes (a signed field read as signed).</summary>
    public long Read(ReadOnlySpan<byte> record)
    {
        long raw = 0;
        for (var b = Size - 1; b >= 0; b--)
        {
            raw = raw << 8 | record[Offset + b];
        }
        // a signed field with its top bit set is below 0
        return Signed && raw >= 1L << (8 * Size - 1) ? raw - (1L << (8 * Size)) : raw;
    }

    /// <summary>Writes <paramref name="value"/> (already checked to be in range) into a record's bytes, low byte first.</summary>
    public void Write(Span<byte> record, long value)
    {
        for (var b = 0; b < Size; b++)
        {
            record[Offset + b] = (byte)(value >> (8 * b));
        }
    }

    /// <summary>A value as a mod's file and the Workshop show it: a number, or 0x… for a set of bits.</summary>
    public string Show(long value) => Bits ? "0x" + value.ToString("X" + (2 * Size), System.Globalization.CultureInfo.InvariantCulture)
        : value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// The game file whose records a kind's patches change, and the mod file that holds them: the file's records start after
/// <paramref name="HeaderSize"/> bytes, <paramref name="RecordSize"/> bytes each.
/// </summary>
/// <param name="PatchFile">The mod's file for the kind, in its records folder ("items.json").</param>
public sealed record RecordFile(string GameFile, string PatchFile, int HeaderSize, int RecordSize)
{
    /// <summary>Where record <paramref name="index"/> starts in the game file.</summary>
    public int Start(int index) => HeaderSize + index * RecordSize;

    /// <summary>The number of records when the file holds no count (DARKLAND.ENM: 82 enemy types); null: the file's first byte.</summary>
    public int? FixedCount { get; init; }

    /// <summary>The file starts with its count as a word, not a byte (DARKLAND.LOC: 414 places).</summary>
    public bool CountIsWord { get; init; }

    /// <summary>How many records the file holds: DARKLAND.LST and .CTY start with their count byte, DARKLAND.LOC with a word; DARKLAND.ENM's are fixed.</summary>
    public int Count(byte[] file) => FixedCount ?? (CountIsWord ? file[0] | file[1] << 8 : file[0]);

    /// <summary>
    /// For a kind whose fields live in other records of the file (an enemy type's fields are its kind's sheets): the starts of the
    /// records a change to record <paramref name="index"/> writes into, its variants in order. Null: the record itself.
    /// </summary>
    public Func<byte[], int, IReadOnlyList<int>>? Sheets { get; init; }

    /// <summary>The starts of the records a change to record <paramref name="index"/> writes into: its sheets (variant 1 first), else the record itself.</summary>
    public IReadOnlyList<int> Targets(byte[] file, int index) => Sheets?.Invoke(file, index) ?? [Start(index)];

    /// <summary>
    /// For a kind whose fields must agree with each other (a formula's ingredients end at the first empty slot; a saint's least
    /// favor is not above its most): the problems of one record as a mod leaves it, given a reader of its fields' values (the game's
    /// value where the mod sets none). Each problem names the field it is about. Null: every field stands alone.
    /// </summary>
    public Func<Func<string, long>, IEnumerable<(string Field, string Message)>>? Whole { get; init; }

    /// <summary>
    /// For a kind whose rules depend on the record and the rest of the game (a place: which place it is, the map under it): the
    /// problems of record <c>index</c> as a mod leaves it, given the game, the fields the mod sets and a reader of the changed record's
    /// fields. Each problem names the field it is about. Null: none beyond <see cref="Whole"/>.
    /// </summary>
    public Func<GameData, int, IReadOnlyCollection<string>, Func<string, long>, IEnumerable<(string Field, string Message)>>? Check { get; init; }
}

/// <summary>One record as the Workshop shows it: its id, its title and one value per field of its kind, as text.</summary>
/// <param name="Id">The record's id in a mod's files: kind word and number ("item:42").</param>
public sealed record RecordRow(int Index, string Id, string Title, IReadOnlyList<string> Values);

/// <summary>A kind of record (items, cities, places …): where it comes from, what the saved game keeps of it, and its fields.</summary>
public sealed class RecordKind
{
    private readonly Func<GameData, IReadOnlyList<RecordRow>> _rows;

    internal RecordKind(string word, string title, string source, string inTheSave, IReadOnlyList<RecordField> fields, Func<GameData, IReadOnlyList<RecordRow>> rows,
        RecordFile? file)
    {
        File = file;
        Word = word;
        Title = title;
        Source = source;
        InTheSave = inTheSave;
        Fields = fields;
        _rows = rows;
    }

    /// <summary>The kind's word in a record id ("item" in "item:42"); the spec reserves these words as mod ids.</summary>
    public string Word { get; }

    /// <summary>The kind's name in the Workshop ("Items").</summary>
    public string Title { get; }

    /// <summary>Where the records come from: the player's file, or the program for the saints' numbers.</summary>
    public string Source { get; }

    /// <summary>What a saved game keeps of these records, in a sentence.</summary>
    public string InTheSave { get; }

    public IReadOnlyList<RecordField> Fields { get; }

    /// <summary>Every record of this kind in <paramref name="data"/>, with its values (read from the player's files, never shipped).</summary>
    public IReadOnlyList<RecordRow> Rows(GameData data) => _rows(data);

    /// <summary>The game file a mod's patches of this kind change, and the mod's file for them; null: a mod cannot change this kind yet.</summary>
    public RecordFile? File { get; }

    /// <summary>A mod may change some fields of this kind.</summary>
    public bool CanPatch => File is not null;

    /// <summary>The field of that name, or null.</summary>
    public RecordField? Field(string name) => Fields.FirstOrDefault(f => f.Name == name);

    /// <summary>
    /// The value of a field a mod may change, in record <paramref name="index"/> of <paramref name="data"/> (the layer's bytes: a mod's
    /// value if it has one). For a kind with sheets (enemies), the value on variant <paramref name="variant"/> (1 the first; null: the first).
    /// </summary>
    public long Read(GameData data, int index, RecordField field, int? variant = null)
    {
        var bytes = data.FileBytes(File!.GameFile);
        var targets = File.Targets(bytes, index);
        var start = targets[Math.Clamp((variant ?? 1) - 1, 0, targets.Count - 1)];
        return field.Spot!.Read(bytes.AsSpan(start, File.Sheets is null ? File.RecordSize : bytes.Length - start));
    }

    /// <summary>How many variants record <paramref name="index"/> has: an enemy type's kind has 1 to 5 sheets; every other record 1.</summary>
    public int Variants(GameData data, int index) => File?.Sheets is null ? 1 : File.Targets(data.FileBytes(File.GameFile), index).Count;
}

/// <summary>
/// The record catalogue: every kind of the game's records with its fields, as the data layer serves them. It is the modding API of
/// the records (docs/modding/RECORDS.md lists the same kinds and fields; a test keeps the two together) and what the Workshop's
/// Records page shows. Release 1.3: a mod changes the fields that have a <see cref="RecordSpot"/> (the items', the cities', from step R3 the enemies' sheets, and
/// from step R4 the formulae's and the saints' numbers).
/// </summary>
public static class RecordCatalogue
{
    private const string Byte = "0 to 255";
    private const string SignedByte = "-128 to 127";
    private const string Word = "0 to 65535";
    private const string SignedWord = "-32768 to 32767";

    /// <summary>The kinds, in the order the Workshop lists them.</summary>
    public static IReadOnlyList<RecordKind> Kinds => AllKinds.Value;

    // built on first use, once the tables below (shops, attribute and skill names) are set: static fields are set in the order written
    private static readonly Lazy<IReadOnlyList<RecordKind>> AllKinds = new(() => [Items(), Cities(), Places(), Formulae(), Saints(), EnemyTypes(), EnemyTemplates()]);

    /// <summary>The kind of a word ("item"), or null.</summary>
    public static RecordKind? Kind(string word) => Kinds.FirstOrDefault(k => k.Word == word);

    // ---- one column: a field and how to read its value from a record ----

    private sealed record Column<T>(RecordField Field, Func<T, object?> Value);

    private static Column<T> C<T>(string name, string label, string range, FieldEffect effect, Func<T, object?> value, string note = "", RecordSpot? spot = null) =>
        new(new RecordField(name, label, range, effect, note, spot), value);

    /// <summary>One column per entry of a list field, named after the entries ("attributeStrength").</summary>
    private static IEnumerable<Column<T>> Each<T, TValue>(string prefix, string labelPrefix, IReadOnlyList<string> entries, string range, FieldEffect effect,
        Func<T, IReadOnlyList<TValue>> list) =>
        entries.Select((entry, i) => C<T>(prefix + entry, $"{labelPrefix}: {Spaced(entry)}", range, effect, r => list(r)[i]));

    /// <summary>Builds a kind from its records and columns: each record's values are its columns' values, as text.</summary>
    private static RecordKind Kind<T>(string word, string title, string source, string inTheSave, Func<GameData, IEnumerable<T>> records,
        Func<T, int> index, Func<T, string> name, IEnumerable<Column<T>> columns, RecordFile? file = null)
    {
        var all = columns.ToList();
        return new RecordKind(word, title, source, inTheSave, [.. all.Select(c => c.Field)],
            data => [.. records(data).Select(r => new RecordRow(index(r), $"{word}:{index(r)}", name(r), [.. all.Select(c => Show(c.Value(r)))]))], file);
    }

    // where a field sits in its record, for the fields a mod may change (the decoders' offsets: DarklandListDecoder, DarklandCitiesDecoder)
    private static RecordSpot ByteAt(int offset) => new(offset, 1, 0, 255);
    private static RecordSpot WordAt(int offset) => new(offset, 2, 0, 65535);
    private static RecordSpot SignedWordAt(int offset) => new(offset, 2, -32768, 32767, Signed: true);
    private static RecordSpot SignedByteAt(int offset) => new(offset, 1, -128, 127, Signed: true);

    // A shop's quality is a signed byte in DARKLAND.CTY, but the game's own cities hold only 0 (no such shop) to 53. A negative
    // quality has no meaning the documents give, so a mod is held to 0..127 (the user's decision, 1.3 step 2); the game's own
    // bytes are still read as signed, so an odd value in a player's file shows as the game reads it.
    private const string ShopQualityRange = "0 to 127";
    private static RecordSpot ShopQualityAt(int offset) => new(offset, 1, 0, 127, Signed: true);

    private static string Show(object? value) => value switch
    {
        null => "",
        string s => s,
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };

    /// <summary>"DivineFavor" as "Divine favor".</summary>
    private static string Spaced(string pascal)
    {
        var words = System.Text.RegularExpressions.Regex.Replace(pascal, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    private static string Hex(long value, int digits) => "0x" + value.ToString("X" + digits, CultureInfo.InvariantCulture);

    // ---- the kinds ----

    private static RecordKind Items() => Kind<Formats.World.DarklandItemDefinition>("item", "Items", "DARKLAND.LST",
        "A pack's stack holds the item's number and copies of its type and weight; shops' stock and some events hold item numbers.",
        d => d.World.Items.Items, i => i.Code, i => i.Name,
        [
            C<Formats.World.DarklandItemDefinition>("name", "Name", "20 letters", FieldEffect.Text, i => i.Name),
            C<Formats.World.DarklandItemDefinition>("shortName", "Short name", "10 letters", FieldEffect.Text, i => i.ShortName),
            C<Formats.World.DarklandItemDefinition>("type", "Type", Word, FieldEffect.SavedCopy, i => i.Type,
                "equipment and the combat tables compare types", WordAt(Formats.World.DarklandListDecoder.ItemTypeOffset)),
            C<Formats.World.DarklandItemDefinition>("kinds", "Kind bits", "32 bits", FieldEffect.RunningGame,
                i => Hex((uint)(i.Flags[0] | i.Flags[1] << 8 | i.Flags[2] << 16) | (uint)i.Flags[3] << 24, 8), "what the item is: weapon kinds, armour, potion, mount …",
                new RecordSpot(Formats.World.DarklandListDecoder.ItemFlagsOffset, 4, 0, uint.MaxValue, Bits: true)),
            C<Formats.World.DarklandItemDefinition>("tradeBits", "Trade bits", Byte, FieldEffect.RunningGame, i => i.Flags.Count > 4 ? Hex(i.Flags[4], 2) : "",
                "0x80: shops neither sell nor buy it",
                new RecordSpot(Formats.World.DarklandListDecoder.ItemFlagsOffset + 4, 1, 0, 255, Bits: true)),
            C<Formats.World.DarklandItemDefinition>("weight", "Weight", Byte, FieldEffect.SavedCopy, i => i.Weight, spot: ByteAt(Formats.World.DarklandListDecoder.ItemWeightOffset)),
            C<Formats.World.DarklandItemDefinition>("quality", "Quality", Byte, FieldEffect.RunningGame, i => i.Quality, "the default quality", ByteAt(Formats.World.DarklandListDecoder.ItemQualityOffset)),
            C<Formats.World.DarklandItemDefinition>("rarity", "Rarity", Byte, FieldEffect.RunningGame, i => i.Rarity, "how rarely shops stock it", ByteAt(Formats.World.DarklandListDecoder.ItemRarityOffset)),
            C<Formats.World.DarklandItemDefinition>("value", "Value", SignedWord, FieldEffect.RunningGame, i => (short)i.Value, "the base price", SignedWordAt(Formats.World.DarklandListDecoder.ItemValueOffset)),
            C<Formats.World.DarklandItemDefinition>("unnamed1", "Unnamed word 1", Word, FieldEffect.Unknown, i => i.Unknown1),
            C<Formats.World.DarklandItemDefinition>("unnamed2", "Unnamed word 2", Word, FieldEffect.Unknown, i => i.Unknown2),
        ], new RecordFile("DARKLAND.LST", "items.json", Formats.World.DarklandListDecoder.HeaderSize, Formats.World.DarklandListDecoder.ItemRecordSize));

    private static readonly (CityShop Shop, string Name)[] Shops =
    [
        (CityShop.Blacksmith, "Blacksmith"), (CityShop.Merchant, "Merchant"), (CityShop.Swordsmith, "Swordsmith"), (CityShop.Armorer, "Armorer"),
        (CityShop.Gunsmith, "Gunsmith"), (CityShop.Bowyer, "Bowyer"), (CityShop.Tinker, "Tinker"), (CityShop.Jeweler, "Jeweler"),
        (CityShop.Clothier, "Clothier"),
    ];

    private static RecordKind Cities() => Kind<(Formats.World.DarklandCity City, string Description)>("city", "Cities", "DARKLAND.CTY, DARKLAND.DSC",
        "Nothing but the number of the city the party is in: a saved game reads the city's record again from the file on every load.",
        d => d.World.Cities.Cities.Select(c => (c, d.World.CityDescription(c.Index))), c => c.City.Index, c => c.City.ShortName,
        new Column<(Formats.World.DarklandCity City, string Description)>[]
        {
            C<(Formats.World.DarklandCity City, string Description)>("shortName", "Short name", "text", FieldEffect.Text, c => c.City.ShortName),
            C<(Formats.World.DarklandCity City, string Description)>("fullName", "Full name", "text", FieldEffect.Text, c => c.City.FullName),
            C<(Formats.World.DarklandCity City, string Description)>("description", "Description", "text", FieldEffect.Text, c => c.Description),
            C<(Formats.World.DarklandCity City, string Description)>("leaderName", "Leader", "text", FieldEffect.Text, c => c.City.LeaderName),
            C<(Formats.World.DarklandCity City, string Description)>("rulerName", "Ruler", "text", FieldEffect.Text, c => c.City.RulerName),
            C<(Formats.World.DarklandCity City, string Description)>("size", "Size", Word, FieldEffect.RunningGame, c => c.City.Data.Size, spot: WordAt(CityData + 0x00)),
            C<(Formats.World.DarklandCity City, string Description)>("cityType", "City type", Word, FieldEffect.RunningGame, c => c.City.Data.CityType, spot: WordAt(CityData + 0x18)),
            C<(Formats.World.DarklandCity City, string Description)>("contents", "Buildings", "16 bits", FieldEffect.RunningGame,
                c => Hex(c.City.RawBytes[CityContents] | c.City.RawBytes[CityContents + 1] << 8, 4),
                "which buildings the city has (town hall, fortress, cathedral …)", new RecordSpot(CityContents, 2, 0, 65535, Bits: true)),
            C<(Formats.World.DarklandCity City, string Description)>("entryX", "Entry, column", Word, FieldEffect.RunningGame, c => c.City.Data.EntryX, spot: WordAt(CityData + 0x02)),
            C<(Formats.World.DarklandCity City, string Description)>("entryY", "Entry, row", Word, FieldEffect.RunningGame, c => c.City.Data.EntryY, spot: WordAt(CityData + 0x04)),
            C<(Formats.World.DarklandCity City, string Description)>("exitX", "Exit, column", Word, FieldEffect.RunningGame, c => c.City.Data.ExitX, spot: WordAt(CityData + 0x06)),
            C<(Formats.World.DarklandCity City, string Description)>("exitY", "Exit, row", Word, FieldEffect.RunningGame, c => c.City.Data.ExitY, spot: WordAt(CityData + 0x08)),
            C<(Formats.World.DarklandCity City, string Description)>("docks", "Dock destinations", "four city numbers", FieldEffect.RunningGame,
                c => string.Join(", ", c.City.Data.DockDestinations)),
        }.Concat(Shops.Select(s => C<(Formats.World.DarklandCity City, string Description)>("shop" + s.Name, $"Shop quality: {Spaced(s.Name)}",
            ShopQualityRange, FieldEffect.RunningGame, c => (sbyte)c.City.RawBytes[(int)s.Shop], "0: no such shop", ShopQualityAt((int)s.Shop)))),
        new RecordFile("DARKLAND.CTY", "cities.json", Formats.World.DarklandCitiesDecoder.RecordsOffset, Formats.World.DarklandCitiesDecoder.CityRecordSize));

    // the city record's data block (size, entry and exit, docks, type) and its buildings word, as the rules read them (CityRecord.Contents)
    private const int CityData = 0x40;
    private const int CityContents = 0x5E;

    // A mod changes the game's places for new games only (release 1.3 step R6): a saved game holds its own 414. The name is words (a
    // language pack's); the flags hold the game's events' marks (a destroyed village); both stay. PlaceRules says which place may
    // change what (a city does not move, the lairs stay the game's own) and that a moved place stands on land.
    private static RecordKind Places() => Kind<Location>("place", "Places", "DARKLAND.LOC",
        "All 414 places in full: a saved game never reads the file again, so a change reaches new games only.",
        d => d.World.CreateLocations(), p => p.Index, p => p.Name,
        [
            C<Location>("name", "Name", "20 letters", FieldEffect.Text, p => p.Name),
            C<Location>("icon", "Map icon", "an icon of the game's places", FieldEffect.NewGamesOnly, p => p.Icon, "how the map draws it; not a city's", WordAt(0x00)),
            C<Location>("x", "Map column", Word, FieldEffect.NewGamesOnly, p => p.X, "where it stands, on land; a city stays where the map has it", WordAt(0x04)),
            C<Location>("y", "Map row", Word, FieldEffect.NewGamesOnly, p => p.Y, "where it stands, on land; a city stays where the map has it", WordAt(0x06)),
            C<Location>("noticeRange", "Notice range", Word, FieldEffect.NewGamesOnly, p => p.NoticeRange, "how far away a travelling party notices it", WordAt(0x08)),
            C<Location>("danger", "Danger", Word, FieldEffect.NewGamesOnly, p => p.Danger, "added to the weight of encounters near it", WordAt(0x0A)),
            C<Location>("arrivalCard", "Arrival card", PlaceCard, FieldEffect.NewGamesOnly, p => p.ArrivalCard, "the card shown when the party arrives", WordAt(0x0C)),
            C<Location>("encounterCard", "Encounter card", PlaceCard, FieldEffect.NewGamesOnly, p => p.EncounterCard, "", WordAt(0x0E)),
            C<Location>("size", "Size", SignedByte, FieldEffect.NewGamesOnly, p => p.Size, "", SignedByteAt(0x11)),
            C<Location>("reputation", "Reputation", SignedWord, FieldEffect.NewGamesOnly, p => p.Reputation, "the party's standing there at the start", SignedWordAt(0x12)),
            C<Location>("flags", "Flags", Byte, FieldEffect.NewGamesOnly, p => Hex(p.Flags, 2), "the game's events' marks (a destroyed village): no mod sets them"),
        ],
        new RecordFile("DARKLAND.LOC", "places.json", Formats.World.DarklandLocationsDecoder.RecordsOffset, Formats.World.DarklandLocationsDecoder.LocationRecordSize) { CountIsWord = true, Check = PlaceRules.Problems });

    // a place's card: one of the game's cards (0 to 365), or one of the mod's own new cards that names the game card a save holds
    // (its savesAs; the mod loader checks that, as it knows the mod's cards)
    private const string PlaceCard = "a card number";

    private static RecordKind Formulae() => Kind<Core.Items.Formula>("formula", "Formulae", "DARKLAND.ALC, names in DARKLAND.LST",
        "A member's known formulae, one bit each (room for exactly 66); a brew in progress keeps the formula's number and its chance.",
        d => d.Formulas, f => f.Index, f => f.Name,
        new Column<Core.Items.Formula>[]
        {
            C<Core.Items.Formula>("name", "Name", "text", FieldEffect.Text, f => f.Name),
            C<Core.Items.Formula>("shortName", "Short name", "text", FieldEffect.Text, f => f.ShortName),
            C<Core.Items.Formula>("description", "Description", "text", FieldEffect.Text, f => f.Description),
            C<Core.Items.Formula>("potion", "Makes", "fixed", FieldEffect.Unknown,
                f => $"item {Core.Items.Potions.FirstPotion + f.Index / 3}, grade {f.Index % 3 + 1}", "formula f makes potion item 95 + f / 3 at grade f % 3; set by its number"),
            // 0 to 255 (the user's decision, 1.3 R4 question 2): above 255 every alchemist's chance is already 0; the file's word holds more
            C<Core.Items.Formula>("mysticNumber", "Mystic number", "0 to 255", FieldEffect.RunningGame, f => f.MysticNumber,
                "taken from the brewing chance: 100 + Intelligence + Alchemy − mystic number (+ the philosopher's stone)",
                new RecordSpot(Formats.World.AlchemyDecoder.MysticalNumberOffset, 2, 0, 255)),
            // the three risks whose effect is known; the file's word holds more, which the screen shows as "high"
            C<Core.Items.Formula>("risk", "Risk", "0 to 2", FieldEffect.RunningGame, f => f.Risk, "0 low, 1 medium, 2 high: how badly a failed brew goes",
                new RecordSpot(Formats.World.AlchemyDecoder.RiskFactorOffset, 2, 0, 2)),
        }.Concat(Enumerable.Range(0, Formats.World.AlchemyDecoder.IngredientCount).SelectMany(k => new[]
        {
            // a slot is two fields, its count and its item (the user's decision, 1.3 R4 question 1); the whole formula is checked below
            C<Core.Items.Formula>($"ingredient{k + 1}Count", $"Ingredient {k + 1}: count", "0 to 99", FieldEffect.RunningGame,
                f => k < f.Slots.Count ? f.Slots[k].Count : 0, "how many a batch takes; 0: the slot is empty, and the ingredients end there",
                new RecordSpot(IngredientAt(k), 2, 0, 99)),
            C<Core.Items.Formula>($"ingredient{k + 1}Item", $"Ingredient {k + 1}: item", $"{Core.Rules.BrewingBench.FirstIngredient} to {Core.Rules.BrewingBench.LastIngredient}",
                FieldEffect.RunningGame, f => k < f.Slots.Count && f.Slots[k].Count != 0 ? f.Slots[k].Item : "",
                "one of the ingredients (Pure Gold to Melancholic Base): the bench counts only those in the packs",
                new RecordSpot(IngredientAt(k) + 2, 2, Core.Rules.BrewingBench.FirstIngredient, Core.Rules.BrewingBench.LastIngredient)),
        })),
        new RecordFile("DARKLAND.ALC", "formulae.json", 1, Formats.World.AlchemyDecoder.FormulaRecordSize) { Whole = FormulaProblems });

    // where ingredient slot k (0 to 4) starts in a formula's record: its count word, then its item word (AlchemyDecoder)
    private static int IngredientAt(int k) => Formats.World.AlchemyDecoder.IngredientsOffset + k * Formats.World.AlchemyDecoder.IngredientSize;

    /// <summary>
    /// A formula's ingredients as a mod leaves them: at least one, and none after an empty slot (the bench reads them up to the first
    /// empty one, so a later slot would never be used).
    /// </summary>
    private static IEnumerable<(string Field, string Message)> FormulaProblems(Func<string, long> value)
    {
        var counts = Enumerable.Range(1, Formats.World.AlchemyDecoder.IngredientCount).Select(k => value($"ingredient{k}Count")).ToList();
        if (counts[0] == 0)
        {
            yield return ("ingredient1Count", "a formula needs at least one ingredient: the first slot's count cannot be 0");
            yield break;
        }
        var empty = counts.IndexOf(0);
        if (empty >= 0 && counts.Skip(empty).Any(c => c != 0))
        {
            var later = counts.FindIndex(empty, c => c != 0);
            yield return ($"ingredient{later + 1}Count",
                $"ingredient {empty + 1} is empty, so the ingredients end there and ingredient {later + 1} would never be used; fill the slots in order");
        }
    }

    private static RecordKind Saints() => Kind<(int Index, SaintInfo Info, string Name, string Description)>("saint", "Saints",
        "names in DARKLAND.LST, descriptions in DARKLAND.SNT, numbers in the program",
        "A member's known saints, one bit each (room for 160; 136 used). What a prayer does is the program's code.",
        d => d.Saints.Select((s, i) => (i, s, i < d.World.Items.Saints.Count ? d.World.Items.Saints[i].FullName : "", d.SaintDescription(i))),
        s => s.Index, s => s.Name,
        [
            C<(int Index, SaintInfo Info, string Name, string Description)>("name", "Name", "text", FieldEffect.Text, s => s.Name),
            C<(int Index, SaintInfo Info, string Name, string Description)>("description", "Description", "text", FieldEffect.Text, s => s.Description),
            // 1 to 364: the prayer screen turns the day into a date with the original's year-day split, which shows day 1 as 1 January and
            // day 364 as 30 December, but 365 (and 0) as "January 0": 31 December cannot be shown (1.3 R4 question 3)
            C<(int Index, SaintInfo Info, string Name, string Description)>("feastDay", "Feast day", "1 to 364", FieldEffect.RunningGame, s => s.Info.FeastDay,
                "the day of the year (1: 1 January, 364: 30 December), shown on the saint's prayer screen; in the Restored rules a prayer on it gives back half the favor offered", SaintWord(SaintNumbers.FeastDayAt, 1, 364)),
            C<(int Index, SaintInfo Info, string Name, string Description)>("background", "Picture", "0 to 13", FieldEffect.RunningGame, s => s.Info.Background,
                "the prayer screen's picture"),
            // 0 to 99: the most a member's Divine Favor and Virtue can be, so a higher limit could never be met (1.3 R4 question 3)
            C<(int Index, SaintInfo Info, string Name, string Description)>("minFavor", "Least Divine Favor", "0 to 99", FieldEffect.RunningGame, s => s.Info.MinFavor,
                "a prayer spends at least this much; a member with less cannot pray to the saint", SaintWord(SaintNumbers.MinFavorAt, 0, 99)),
            C<(int Index, SaintInfo Info, string Name, string Description)>("maxFavor", "Most Divine Favor", "0 to 99", FieldEffect.RunningGame, s => s.Info.MaxFavor,
                "a prayer spends at most this much; not below the least", SaintWord(SaintNumbers.MaxFavorAt, 0, 99)),
            C<(int Index, SaintInfo Info, string Name, string Description)>("minVirtue", "Least Virtue", "0 to 99", FieldEffect.RunningGame, s => s.Info.MinVirtue,
                "a member with less Virtue cannot reach the saint", SaintWord(SaintNumbers.MinVirtueAt, 0, 99)),
            C<(int Index, SaintInfo Info, string Name, string Description)>("baseChance", "Base chance", "0 to 100", FieldEffect.RunningGame, s => s.Info.BaseChance,
                "the chance: (Virtue − least Virtue) / 2 + base chance + favor spent − least favor", SaintWord(SaintNumbers.BaseChanceAt, 0, 100)),
            // a bit mask (SaintUse; read only by SaintPrayer): where the player may choose the member the saint is prayed for
            C<(int Index, SaintInfo Info, string Name, string Description)>("use", "Member chosen", "1, 2 or 3", FieldEffect.RunningGame,
                s => (int)s.Info.Use switch { 1 => "sheet", 2 => "card", 3 => "sheet and card", var u => u.ToString(CultureInfo.InvariantCulture) },
                "bits: 1 from the character sheet, 2 from a card's saint pop-up; St. Charity alone has 3, every other saint 1"),
        ], new RecordFile(SaintNumbers.Name, "saints.json", 1, SaintNumbers.RecordSize) { Whole = SaintProblems });

    // a saint's number a mod may change: a word of its record in the saints' bytes (SaintNumbers)
    private static RecordSpot SaintWord(int offset, long min, long max) => new(offset, 2, min, max);

    /// <summary>A saint's numbers as a mod leaves them: a prayer's least favor is not above its most.</summary>
    private static IEnumerable<(string Field, string Message)> SaintProblems(Func<string, long> value)
    {
        if (value("minFavor") > value("maxFavor"))
        {
            yield return ("minFavor", $"the least Divine Favor ({value("minFavor")}) is above the most ({value("maxFavor")}): a prayer spends between the two");
        }
    }

    // ---- enemies (1.3 step R3): a type's record changes the sheets of the kind it fights with (EnemySheets) ----

    /// <summary>An enemy type with the first sheet of the kind it fights with (what the type's fields show).</summary>
    private readonly record struct TypeAndSheet(EnemyType Type, EnemyTemplate Sheet);

    // A sheet's attributes, skills and qualities are signed bytes; a negative one has no meaning the documents give, so a mod is held
    // to 0..127 (as the shops' qualities); the game's own bytes are still read as signed.
    private const string SheetRange = "0 to 127";
    private const string ItemRange = "an item number, or -1 for none";
    private static RecordSpot SheetByteAt(int offset) => new(offset, 1, 0, 127, Signed: true);

    // an item's number on a sheet (−1 none) and, beside it, its type byte (ENM: +0x92..+0xA5); the item's own type is written there
    private static RecordSpot ItemAt(int offset, int typeOffset) => new(offset, 1, -1, 127, Signed: true) { ItemTypeAt = typeOffset };

    private static RecordKind EnemyTypes() => Kind<TypeAndSheet>("enemy", "Enemy types", "DARKLAND.ENM",
        "A battle saved in progress holds its own copy of each enemy on the field; a new battle reads the sheets again.",
        d => d.Enemies.Types.Select(t => new TypeAndSheet(t, d.Enemies.Templates[EnemySheets.FirstTemplate(d.FileBytes("DARKLAND.ENM"), t.Index)])),
        t => t.Type.Index, t => t.Type.Name,
        new[]
        {
            C<TypeAndSheet>("name", "Name", "text", FieldEffect.Text, t => t.Type.Name),
            C<TypeAndSheet>("template", "Template", SignedWord, FieldEffect.NextBattle, t => t.Type.Template, "the first sheet of the kind it fights with"),
            C<TypeAndSheet>("weapons", "Weapons it may carry", "6 bits", FieldEffect.NextBattle, t => Hex(t.Type.Flags & 0x3F, 2), "which of the sheet's hand weapons"),
            C<TypeAndSheet>("usesMissiles", "Uses missiles", "yes or no", FieldEffect.NextBattle, t => t.Type.UsesMissiles ? "yes" : "no"),
            C<TypeAndSheet>("castsSpells", "Casts spells", "yes or no", FieldEffect.NextBattle, t => t.Type.CastsSpells ? "yes" : "no"),
        }
        .Concat(AttributeNames.Select((a, i) => C<TypeAndSheet>("attribute" + a, $"Attribute: {Spaced(a)}", SheetRange, FieldEffect.NextBattle,
            t => t.Sheet.Attributes[i], spot: SheetByteAt(0x14 + i))))
        .Concat(SkillNames.Select((k, i) => C<TypeAndSheet>("skill" + k, $"Skill: {Spaced(k)}", SheetRange, FieldEffect.NextBattle,
            t => t.Sheet.Skills[i], spot: SheetByteAt(0x1B + i))))
        .Concat(
        [
            C<TypeAndSheet>("armour1", "Armour, first piece", ItemRange, FieldEffect.NextBattle, t => t.Sheet.ArmourItems[0], "the item worn; its type follows it", ItemAt(0x94, 0x92)),
            C<TypeAndSheet>("armour2", "Armour, second piece", ItemRange, FieldEffect.NextBattle, t => t.Sheet.ArmourItems[1], "the item worn; its type follows it", ItemAt(0x95, 0x93)),
            C<TypeAndSheet>("armourQuality", "Armour quality", SheetRange, FieldEffect.NextBattle, t => t.Sheet.ArmourQuality, spot: SheetByteAt(0x96)),
            C<TypeAndSheet>("shield", "Shield", ItemRange, FieldEffect.NextBattle, t => t.Sheet.ShieldItem, "", ItemAt(0x98, 0x97)),
            C<TypeAndSheet>("shieldQuality", "Shield quality", SheetRange, FieldEffect.NextBattle, t => t.Sheet.ShieldQuality, spot: SheetByteAt(0x99)),
            C<TypeAndSheet>("missileWeapon", "Missile weapon", ItemRange, FieldEffect.NextBattle, t => t.Sheet.MissileItem, "", ItemAt(0x9B, 0x9A)),
            C<TypeAndSheet>("missileQuality", "Missile weapon quality", SheetRange, FieldEffect.NextBattle, t => t.Sheet.MissileQuality, spot: SheetByteAt(0x9C)),
            C<TypeAndSheet>("ammunition", "Ammunition", ItemRange, FieldEffect.NextBattle, t => t.Sheet.AmmunitionItem, "", ItemAt(0x9E, 0x9D)),
            C<TypeAndSheet>("ammunitionCount", "Ammunition count", Byte, FieldEffect.NextBattle, t => t.Sheet.AmmunitionCount, "how many it carries", ByteAt(0x9F)),
        ])
        .Concat(Enumerable.Range(0, 6).Select(w => C<TypeAndSheet>($"weapon{w + 1}", $"Hand weapon {w + 1}", ItemRange, FieldEffect.NextBattle,
            t => t.Sheet.WeaponItems[w], w == 0 ? "the battle picks one of the hand weapons the type may carry; -1 ends the list" : "", ItemAt(0xA6 + w, 0xA0 + w))))
        .Append(C<TypeAndSheet>("weaponQuality", "Hand weapon quality", SheetRange, FieldEffect.NextBattle, t => t.Sheet.WeaponQuality, spot: SheetByteAt(0xAC))),
        new RecordFile("DARKLAND.ENM", "enemies.json", EnemySheets.TypesStart, EnemyType.Size)
        {
            FixedCount = Formats.Battles.EnemyCatalogueDecoder.TypeCount,
            Sheets = EnemySheets.Starts,
        });

    private static readonly string[] AttributeNames = Enum.GetNames<Core.Characters.Attribute>();
    private static readonly string[] SkillNames = Enum.GetNames<Skill>();

    private static RecordKind EnemyTemplates() => Kind<EnemyTemplate>("enemy-template", "Enemy templates", "DARKLAND.ENM",
        "A battle saved in progress holds its own copy of each enemy on the field.",
        d => d.Enemies.Templates, t => t.Index, t => t.Name,
        new[]
        {
            C<EnemyTemplate>("name", "Internal name", "10 letters", FieldEffect.Unknown, t => t.Name, "a name for the program, never shown"),
            C<EnemyTemplate>("image", "Figures", "4 letters", FieldEffect.NextBattle, t => t.Image, "the battle figures' family"),
            C<EnemyTemplate>("variantCount", "Variants", SignedByte, FieldEffect.NextBattle, t => t.VariantCount, "on the first template of a kind; -1 on the others"),
            C<EnemyTemplate>("load", "Base load", SignedByte, FieldEffect.NextBattle, t => t.Load),
            C<EnemyTemplate>("armourQuality", "Armour quality", SignedByte, FieldEffect.NextBattle, t => t.ArmourQuality),
            C<EnemyTemplate>("shieldQuality", "Shield quality", SignedByte, FieldEffect.NextBattle, t => t.ShieldQuality),
            C<EnemyTemplate>("weaponQuality", "Weapon quality", SignedByte, FieldEffect.NextBattle, t => t.WeaponQuality),
            C<EnemyTemplate>("missileQuality", "Missile weapon quality", SignedByte, FieldEffect.NextBattle, t => t.MissileQuality),
            C<EnemyTemplate>("ammunitionCount", "Ammunition", Byte, FieldEffect.NextBattle, t => t.AmmunitionCount),
        }
        .Concat(Each<EnemyTemplate, sbyte>("attribute", "Attribute", AttributeNames, SignedByte, FieldEffect.NextBattle, t => t.Attributes))
        .Concat(Each<EnemyTemplate, sbyte>("skill", "Skill", SkillNames, SignedByte, FieldEffect.NextBattle, t => t.Skills)));
}
