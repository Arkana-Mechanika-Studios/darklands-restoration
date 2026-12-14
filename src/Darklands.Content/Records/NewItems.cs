using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Content.Formats.World;

namespace Darklands.Content.Records;

/// <summary>
/// A new item a mod adds (release 1.3 step R5; design note "R5 decisions", code/local/post-1.0/DESIGN-data-seam-2026-12-10.md), as its
/// <c>records/items.json</c> writes it beside its changes to the game's items:
/// <code>"wayside-shrine:pilgrim-badge": { "standIn": "item:60", "name": "Pilgrim's badge", "shortName": "Badge", "value": 8, "notTraded": true }</code>
/// </summary>
/// <remarks>
/// <para>
/// The item is the game's item <see cref="StandIn"/> under another name: it takes the stand-in's type and kind bits unchanged, so it
/// behaves in play as the stand-in does (combat tables, armour slots, light, mounts and the character sheet's pictures all read the
/// type), and a saved game holds the stand-in in its place (the original's format has no room for a new item). The mod sets its name
/// and short name, and may set its value, weight, default quality, rarity and whether shops trade it; a field it leaves out takes the
/// stand-in's value (the short name: the name's first ten letters).
/// </para>
/// <para>Not in the original: the 1.3 mods' new items.</para>
/// </remarks>
/// <param name="Id">The item's id, <c>&lt;mod&gt;:&lt;name&gt;</c> (mod spec §5).</param>
/// <param name="StandIn">The game item it stands for: its type and kind bits, and what a saved game holds in its place.</param>
/// <param name="Name">The item's name, in the mod's language (20 letters at most); a language pack translates it by <see cref="NewItems.NameKey"/>.</param>
/// <param name="ShortName">The short name (10 letters at most), or null for the name's first ten letters.</param>
/// <param name="Value">The base price, or null for the stand-in's.</param>
/// <param name="Weight">The weight of one, or null for the stand-in's.</param>
/// <param name="Quality">The default quality, or null for the stand-in's.</param>
/// <param name="Rarity">How rarely shops would stock it (they never do in 1.3, R5 question 3), or null for the stand-in's.</param>
/// <param name="NotTraded">Shops neither sell nor buy it (bit 0x80 of the trade byte), or null for the stand-in's.</param>
public sealed record NewItem(string Id, int StandIn, string Name, string? ShortName = null, int? Value = null, int? Weight = null,
    int? Quality = null, int? Rarity = null, bool? NotTraded = null)
{
    /// <summary>The mod that adds it (<c>wayside-shrine</c> of <c>wayside-shrine:pilgrim-badge</c>).</summary>
    public string ModId => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The item's own name in its id (<c>pilgrim-badge</c>).</summary>
    public string LocalName => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>The short name the game shows: <see cref="ShortName"/>, or the name's first ten letters.</summary>
    public string ShownShortName => ShortName ?? (Name.Length <= NewItems.ShortNameLength ? Name : Name[..NewItems.ShortNameLength]);
}

/// <summary>A played mod's new item with the number the game knows it by (200 and up, in load order).</summary>
public sealed record PlacedNewItem(NewItem Item, int Code);

/// <summary>
/// The rules of new items (release 1.3 step R5): how many there may be, which game items may stand in for one, how a mod's file names
/// and checks one, and how the data layer adds them to its copy of the item list (DARKLAND.LST), so every reader sees them as items.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new items.</remarks>
public static class NewItems
{
    /// <summary>The number of the first new item: the game's list has 200 items (0 to 199).</summary>
    public const int FirstCode = 200;

    /// <summary>
    /// The most new items all the played mods may add together (R5 question 4): the item list keeps its count in one byte, so it holds
    /// 255 items at most, numbered 0 to 254.
    /// </summary>
    public const int MaxCount = 255 - FirstCode;

    /// <summary>The longest name and short name, the item list's sizes.</summary>
    public const int NameLength = DarklandListDecoder.ItemNameSize, ShortNameLength = DarklandListDecoder.ItemShortNameSize;

    /// <summary>The fields of a new item's record in a mod's file.</summary>
    public const string StandInField = "standIn", NameField = "name", ShortNameField = "shortName", ValueField = "value",
        WeightField = "weight", QualityField = "quality", RarityField = "rarity", NotTradedField = "notTraded";

    // the fields a new item's record may hold, in the order the Workshop writes them
    private static readonly string[] Fields =
        [StandInField, NameField, ShortNameField, ValueField, WeightField, QualityField, RarityField, NotTradedField];

    /// <summary>
    /// The game items no new item may stand in for (R5 question 2): the game or its cards test these by their number, and a new item,
    /// which has its own number, never does what they do; loaded without the mod, the stand-in would suddenly start doing it.
    /// </summary>
    public static readonly IReadOnlyList<(int First, int Last, string What)> NumberTested =
    [
        (15, 15, "the cards use it as a rope"),
        (59, 59, "the rope: the cards test its number"),
        (64, 64, "the lockpick: the doors and the cards test its number"),
        (67, 67, "the horse a card gives as a reward"),
        (72, 94, "alchemy ingredients: the brewing tests their numbers"),
        (95, 116, "potions: drinking and the formulae go by their numbers"),
        (120, 128, "the guilds' evidence papers: the cards test their numbers"),
        (129, 149, "quest items: the quests and the cards test their numbers"),
        (150, 171, "relics: the cathedrals and the battles go by their numbers"),
        (172, 199, "an empty slot of the item list"),
    ];

    /// <summary>Why game item <paramref name="code"/> may not stand in for a new item, or null when it may.</summary>
    public static string? StandInProblem(int code) =>
        code is < 0 or >= FirstCode
            ? $"must be one of the game's items, item:0 to item:{(FirstCode - 1).ToString(CultureInfo.InvariantCulture)}"
            : NumberTested.FirstOrDefault(g => code >= g.First && code <= g.Last) is { What: { } what } ? $"cannot be a stand-in: {what}" : null;

    /// <summary>
    /// Whether <paramref name="key"/> of a mod's items.json names a new item (an id of the mod's own, <c>&lt;mod&gt;:&lt;name&gt;</c>) rather
    /// than one of the game's (<c>item:42</c>).
    /// </summary>
    public static bool IsNewId(string key) => key.IndexOf(':', StringComparison.Ordinal) is > 0 and var colon && key[..colon] != "item";

    /// <summary>
    /// Whether <paramref name="name"/> may follow the mod's id in a new item's id: a lower-case letter, then lower-case letters, digits and
    /// <c>-</c> (so the name's text keys can be written in a Fluent file).
    /// </summary>
    public static bool IsPlainName(string name) =>
        name.Length > 0 && char.IsAsciiLetterLower(name[0]) && name.All(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-');

    /// <summary>The text key of a new item's name: <c>mod:wayside-shrine/item-pilgrim-badge-name</c> (Fluent: <c>mod-wayside-shrine-item-pilgrim-badge-name</c>).</summary>
    public static string NameKey(string id) => Key(id, "name");

    /// <summary>The text key of a new item's short name: <c>mod:wayside-shrine/item-pilgrim-badge-short</c>.</summary>
    public static string ShortNameKey(string id) => Key(id, "short");

    private static string Key(string id, string what)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{id[..colon]}/item-{id[(colon + 1)..]}-{what}";
    }

    /// <summary>
    /// Reads one new item's record of a mod's items.json (<paramref name="modId"/>: the mod whose file it is): the item, or null with a
    /// finding for every problem.
    /// </summary>
    internal static NewItem? Read(JsonProperty record, string modId, string file, List<RecordFinding> findings)
    {
        var id = record.Name;
        var before = findings.Count;
        void Problem(string where, string message) => findings.Add(new RecordFinding(file, where.Length == 0 ? id : $"{id} {where}", message));
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (id[..colon] != modId)
        {
            Problem("", $"a new item's id starts with the id of the mod that adds it: \"{modId}:{id[(colon + 1)..]}\"");
            return null;
        }
        if (!IsPlainName(id[(colon + 1)..]))
        {
            Problem("", "the name after the mod's id must start with a lower-case letter and hold only lower-case letters, digits and \"-\", "
                + $"as \"{modId}:pilgrim-badge\"");
            return null;
        }
        if (record.Value.ValueKind != JsonValueKind.Object)
        {
            Problem("", "must be an object of the new item's fields: { \"standIn\": \"item:60\", \"name\": \"…\" }");
            return null;
        }
        var items = RecordCatalogue.Kind("item")!;
        int? standIn = null;
        string? name = null, shortName = null;
        int? value = null, weight = null, quality = null, rarity = null;
        bool? notTraded = null;
        foreach (var field in record.Value.EnumerateObject())
        {
            switch (field.Name)
            {
                case StandInField:
                    standIn = StandIn(field.Value, out var standInProblem);
                    if (standInProblem is not null)
                    {
                        Problem(field.Name, standInProblem);
                    }
                    break;
                case NameField:
                    name = Words(field.Value, NameLength, out var nameProblem);
                    if (nameProblem is not null)
                    {
                        Problem(field.Name, nameProblem);
                    }
                    break;
                case ShortNameField:
                    shortName = Words(field.Value, ShortNameLength, out var shortProblem);
                    if (shortProblem is not null)
                    {
                        Problem(field.Name, shortProblem);
                    }
                    break;
                case ValueField or WeightField or QualityField or RarityField:
                    var spot = items.Field(field.Name)!.Spot!;
                    if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt64(out var number) && number >= spot.Min && number <= spot.Max)
                    {
                        var n = (int)number;
                        if (field.Name == ValueField)
                        {
                            value = n;
                        }
                        else if (field.Name == WeightField)
                        {
                            weight = n;
                        }
                        else if (field.Name == QualityField)
                        {
                            quality = n;
                        }
                        else
                        {
                            rarity = n;
                        }
                    }
                    else
                    {
                        Problem(field.Name, $"must be a whole number from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}");
                    }
                    break;
                case NotTradedField:
                    if (field.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        notTraded = field.Value.GetBoolean();
                    }
                    else
                    {
                        Problem(field.Name, "must be true (shops neither sell nor buy it) or false");
                    }
                    break;
                case "type" or "kinds" or "tradeBits":
                    Problem(field.Name, "a new item takes its stand-in's type and kind bits, so it behaves as the stand-in does; "
                        + "choose a stand-in of the kind wanted (\"notTraded\" sets whether shops trade it)");
                    break;
                default:
                    Problem(field.Name, $"a new item has no field \"{field.Name}\"; its fields are {string.Join(", ", Fields.SkipLast(1))} and {Fields[^1]}");
                    break;
            }
        }
        if (!record.Value.TryGetProperty(StandInField, out _))
        {
            Problem("", "names no stand-in: \"standIn\": \"item:<number>\", the game item a saved game holds in its place");
        }
        if (!record.Value.TryGetProperty(NameField, out _))
        {
            Problem("", "has no name: \"name\": \"…\"");
        }
        return findings.Count > before ? null
            : new NewItem(id, standIn!.Value, name!, shortName, value, weight, quality, rarity, notTraded);
    }

    // the stand-in's number, or null with the problem
    private static int? StandIn(JsonElement value, out string? problem)
    {
        problem = null;
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("item:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var code)
            && text.Length - 5 == code.ToString(CultureInfo.InvariantCulture).Length)
        {
            problem = StandInProblem(code);
            return problem is null ? code : null;
        }
        problem = "must be one of the game's items by its id, as \"item:60\"";
        return null;
    }

    /// <summary>A name in a mod's record: words the game can write, at most <paramref name="length"/> letters; or null with the problem.</summary>
    internal static string? Words(JsonElement value, int length, out string? problem)
    {
        problem = null;
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { } text || text.Trim().Length == 0)
        {
            problem = "must be words in quotes";
            return null;
        }
        if (text.Length > length)
        {
            problem = $"is {text.Length.ToString(CultureInfo.InvariantCulture)} letters long; the game holds {length.ToString(CultureInfo.InvariantCulture)} at most";
            return null;
        }
        if (text.FirstOrDefault(ch => char.IsControl(ch) || ch != '?' && Core.GameTextCodec.ToByte(ch) == Core.GameTextCodec.Unshowable) is var bad && bad != '\0')
        {
            problem = $"holds \"{bad}\", a letter the game cannot write (a language pack can show any letter: see docs/modding/DATA-MODS.md)";
            return null;
        }
        return text;
    }

    /// <summary>
    /// The played mods' new items with their numbers: 200 and up, in load order (the mods' order, then each mod's file order; a mod's new
    /// potions, step R5c, after its own new items). The caller keeps them within <see cref="MaxCount"/> (a mod whose items would pass it
    /// is not played).
    /// </summary>
    public static IReadOnlyList<PlacedNewItem> Place(IEnumerable<ModRecords> mods) =>
        [.. mods.SelectMany(m => m.ItemsAdded).Select((item, i) => new PlacedNewItem(item, FirstCode + i))];

    /// <summary>
    /// A copy of the item list (DARKLAND.LST, with the mods' changes to the game's items) with the new items added after the game's:
    /// each is its stand-in's record with the mod's name and fields written over it, and the count byte grows by their number. The
    /// saints' and formulae's names after the items are kept as they are.
    /// </summary>
    public static byte[] AddTo(byte[] list, IReadOnlyList<PlacedNewItem> items)
    {
        var count = list[0];
        if (count != FirstCode || count + items.Count > 255)
        {
            throw new InvalidDataException($"DARKLAND.LST has {count} items; new items need the game's 200, and 255 at most in all");
        }
        var itemsEnd = DarklandListDecoder.HeaderSize + count * DarklandListDecoder.ItemRecordSize;
        var copy = new byte[list.Length + items.Count * DarklandListDecoder.ItemRecordSize];
        list.AsSpan(0, itemsEnd).CopyTo(copy);
        copy[0] = (byte)(count + items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            var record = copy.AsSpan(itemsEnd + i * DarklandListDecoder.ItemRecordSize, DarklandListDecoder.ItemRecordSize);
            list.AsSpan(DarklandListDecoder.HeaderSize + items[i].Item.StandIn * DarklandListDecoder.ItemRecordSize, record.Length).CopyTo(record);
            Write(record, items[i].Item);
        }
        list.AsSpan(itemsEnd).CopyTo(copy.AsSpan(itemsEnd + items.Count * DarklandListDecoder.ItemRecordSize));
        return copy;
    }

    // the mod's fields over a copy of the stand-in's record (its type and kind bits stay)
    private static void Write(Span<byte> record, NewItem item)
    {
        WriteText(record[..NameLength], item.Name);
        WriteText(record.Slice(NameLength, ShortNameLength), item.ShownShortName);
        foreach (var (field, value) in new[] { (ValueField, item.Value), (WeightField, item.Weight), (QualityField, item.Quality), (RarityField, item.Rarity) })
        {
            if (value is { } v)
            {
                RecordCatalogue.Kind("item")!.Field(field)!.Spot!.Write(record, v);
            }
        }
        if (item.NotTraded is { } notTraded)
        {
            ref var trade = ref record[DarklandListDecoder.ItemFlagsOffset + 4];
            trade = (byte)(notTraded ? trade | 0x80 : trade & ~0x80);
        }
    }

    // a name in the list's bytes: the game's letters, zeros after it
    private static void WriteText(Span<byte> field, string text)
    {
        field.Clear();
        Core.GameTextCodec.Encode(text).AsSpan(0, Math.Min(text.Length, field.Length)).CopyTo(field);
    }

    /// <summary>
    /// What the check finds in one new item (the Workshop's fields, before they are saved): its record is read as the game reads the
    /// mod's items.json. Empty: the game takes it.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Problems(NewItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var findings = new List<RecordFinding>();
        using var json = JsonDocument.Parse("{ " + Text(item) + " }");
        var colon = item.Id.IndexOf(':', StringComparison.Ordinal);
        Read(json.RootElement.EnumerateObject().First(), colon > 0 ? item.Id[..colon] : item.Id, "items.json", findings);
        return findings;
    }

    /// <summary>A new item's record as the Workshop writes it in the mod's items.json: the fields it sets, in the order of the format.</summary>
    public static string Text(NewItem item)
    {
        var fields = new List<string> { $"\"{StandInField}\": \"item:{item.StandIn.ToString(CultureInfo.InvariantCulture)}\"", $"\"{NameField}\": {Quoted(item.Name)}" };
        if (item.ShortName is { } shortName)
        {
            fields.Add($"\"{ShortNameField}\": {Quoted(shortName)}");
        }
        void Number(string field, int? value)
        {
            if (value is { } v)
            {
                fields.Add($"\"{field}\": {v.ToString(CultureInfo.InvariantCulture)}");
            }
        }
        Number(ValueField, item.Value);
        Number(WeightField, item.Weight);
        Number(QualityField, item.Quality);
        Number(RarityField, item.Rarity);
        if (item.NotTraded is { } notTraded)
        {
            fields.Add($"\"{NotTradedField}\": {(notTraded ? "true" : "false")}");
        }
        return $"{Quoted(item.Id)}: {{ {string.Join(", ", fields)} }}";
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, QuoteOptions);

    private static readonly JsonSerializerOptions QuoteOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line a check finding gives when the played mods' new items would pass <see cref="MaxCount"/>.</summary>
    public static string TooMany(int before, int added) =>
        new StringBuilder("adds ").Append(added.ToString(CultureInfo.InvariantCulture)).Append(" new item(s), and the mods before it ")
            .Append(before.ToString(CultureInfo.InvariantCulture)).Append(": the played mods may add ")
            .Append(MaxCount.ToString(CultureInfo.InvariantCulture)).Append(" new items in all (the item list holds 255)").ToString();
}
