using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Content.Formats.World;
using Darklands.Core.Characters;

namespace Darklands.Content.Records;

/// <summary>
/// A saint a mod adds (release 1.3 step R5b; design note "R5b decisions"): one of the game's saints, its base, under the mod's own
/// name, description and numbers. A prayer to it does what a prayer to the base does, under the base's own conditions (on saint 2, only
/// a woman may pray); the mod sets the name, short name, description, feast day, least and most favor, least Virtue, base chance, and
/// picks one of the prayer screen's pictures. What it does not set is the base's. It is named by an id of the mod's own,
/// "wayside-shrine:travellers-patron", in the mod's saints.json.
/// </summary>
/// <param name="Id">The mod's id, a colon, and a name of lower-case letters, digits and "-".</param>
/// <param name="Base">The game saint (0 to 135) whose prayer it has, and whose numbers it takes where it sets none.</param>
/// <param name="Name">Its name (the mod's text, <see cref="NewSaints.NameLength"/> letters at most).</param>
/// <param name="Numbers">The numbers it sets, by field ("feastDay", "background", "minFavor" …); the others are the base's.</param>
// Not in the original: the 1.3 mods' new saints.
public sealed record NewSaint(string Id, int Base, string Name, IReadOnlyDictionary<string, int> Numbers)
{
    /// <summary>Its short name (the prayer screen's lists, the cards' options), <see cref="NewSaints.ShortNameLength"/> letters at most; null: the name's first letters.</summary>
    public string? ShortName { get; init; }

    /// <summary>Its description on the prayer screen; null: none (the screen leaves the box empty).</summary>
    public string? Description { get; init; }

    /// <summary>The short name the game shows: the mod's, or the name's first <see cref="NewSaints.ShortNameLength"/> letters.</summary>
    public string ShownShortName => ShortName ?? (Name.Length <= NewSaints.ShortNameLength ? Name : Name[..NewSaints.ShortNameLength].TrimEnd());

    /// <summary>The id of the mod that adds it (before the colon).</summary>
    public string ModId => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The name after the mod's id ("travellers-patron").</summary>
    public string LocalName => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>The saint's numbers: the base's, with the mod's written over them.</summary>
    public SaintInfo Info(SaintInfo baseInfo)
    {
        int Number(string field, int fallback) => Numbers.TryGetValue(field, out var value) ? value : fallback;
        return new SaintInfo(Number(NewSaints.FeastDayField, baseInfo.FeastDay), Number(NewSaints.BackgroundField, baseInfo.Background),
            Number(NewSaints.MinFavorField, baseInfo.MinFavor), Number(NewSaints.MaxFavorField, baseInfo.MaxFavor),
            Number(NewSaints.MinVirtueField, baseInfo.MinVirtue), Number(NewSaints.BaseChanceField, baseInfo.BaseChance), (int)baseInfo.Use);
    }
}

/// <summary>A new saint with its number in the played game: 136 and up, in load order.</summary>
public sealed record PlacedNewSaint(NewSaint Saint, int Number);

/// <summary>
/// The mods' new saints: how a mod's saints.json names one, how they are numbered after the game's 136 (the members' known-saint
/// bits hold 160, so 24 at most), and how the data layer adds them to the saints' numbers and names.
/// </summary>
// Not in the original: the 1.3 mods' new saints.
public static class NewSaints
{
    /// <summary>The first new saint's number: the game has 136.</summary>
    public const int FirstNumber = SaintTable.Count;

    /// <summary>
    /// How many new saints the played mods may add in all: a member's known saints are 20 bytes of bits (room for 160), and the bits
    /// past 159 are the next member's, so new saints are numbered 136 to 159.
    /// </summary>
    public const int MaxCount = Character.SaintCount - FirstNumber;

    /// <summary>The longest name and short name the game's own saints have (23 and 12 letters): the screens draw no longer.</summary>
    public const int NameLength = 23, ShortNameLength = 12;

    /// <summary>The longest description a game saint has (348 letters): the prayer screen's box holds no more.</summary>
    public const int DescriptionLength = 348;

    /// <summary>The prayer screen's pictures: 0 to 13 (DARKLAND.SNT's saints are drawn on one of them).</summary>
    public const int Pictures = 14;

    /// <summary>The fields of a new saint's record in a mod's file.</summary>
    public const string BaseField = "base", NameField = "name", ShortNameField = "shortName", DescriptionField = "description",
        FeastDayField = "feastDay", BackgroundField = "background", MinFavorField = "minFavor", MaxFavorField = "maxFavor",
        MinVirtueField = "minVirtue", BaseChanceField = "baseChance";

    /// <summary>The numbers a mod may set, in the saints' record order.</summary>
    public static readonly IReadOnlyList<string> NumberFields =
        [FeastDayField, BackgroundField, MinFavorField, MaxFavorField, MinVirtueField, BaseChanceField];

    /// <summary>The text keys of a new saint's name, short name and description: <c>mod:wayside-shrine/saint-travellers-patron-name</c> (Fluent: <c>mod-wayside-shrine-saint-travellers-patron-name</c>).</summary>
    public static string NameKey(string id) => Key(id, "name");

    /// <inheritdoc cref="NameKey"/>
    public static string ShortNameKey(string id) => Key(id, "short");

    /// <inheritdoc cref="NameKey"/>
    public static string DescriptionKey(string id) => Key(id, "desc");

    private static string Key(string id, string what)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{id[..colon]}/saint-{id[(colon + 1)..]}-{what}";
    }

    /// <summary>
    /// Reads one new saint's record of a mod's saints.json (<paramref name="modId"/>: the mod whose file it is): the saint, or null with a
    /// finding for every problem.
    /// </summary>
    internal static NewSaint? Read(JsonProperty record, string modId, string file, GameData game, List<RecordFinding> findings)
    {
        var id = record.Name;
        var before = findings.Count;
        void Problem(string where, string message) => findings.Add(new RecordFinding(file, where.Length == 0 ? id : $"{id} {where}", message));
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (id[..colon] != modId)
        {
            Problem("", $"a new saint's id starts with the id of the mod that adds it: \"{modId}:{id[(colon + 1)..]}\"");
            return null;
        }
        if (!NewItems.IsPlainName(id[(colon + 1)..]))
        {
            Problem("", "the name after the mod's id must start with a lower-case letter and hold only lower-case letters, digits and \"-\", "
                + $"as \"{modId}:travellers-patron\"");
            return null;
        }
        if (record.Value.ValueKind != JsonValueKind.Object)
        {
            Problem("", "must be an object of the new saint's fields: { \"base\": \"saint:81\", \"name\": \"…\" }");
            return null;
        }
        var kind = RecordCatalogue.Kind("saint")!;
        int? baseSaint = null;
        string? name = null, shortName = null, description = null;
        var numbers = new Dictionary<string, int>();
        foreach (var field in record.Value.EnumerateObject())
        {
            switch (field.Name)
            {
                case BaseField:
                    baseSaint = BaseOf(field.Value, out var baseProblem);
                    if (baseProblem is not null)
                    {
                        Problem(field.Name, baseProblem);
                    }
                    break;
                case NameField:
                    name = NewItems.Words(field.Value, NameLength, out var nameProblem);
                    if (nameProblem is not null)
                    {
                        Problem(field.Name, nameProblem);
                    }
                    break;
                case ShortNameField:
                    shortName = NewItems.Words(field.Value, ShortNameLength, out var shortProblem);
                    if (shortProblem is not null)
                    {
                        Problem(field.Name, shortProblem);
                    }
                    break;
                case DescriptionField:
                    description = NewItems.Words(field.Value, DescriptionLength, out var descriptionProblem);
                    if (descriptionProblem is not null)
                    {
                        Problem(field.Name, descriptionProblem);
                    }
                    break;
                case BackgroundField:
                    // the picture: a mod saint must pick one (R4 leaves a game saint's own), so it is read here, not through the catalogue
                    if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt32(out var picture) && picture is >= 0 and < Pictures)
                    {
                        numbers[field.Name] = picture;
                    }
                    else
                    {
                        Problem(field.Name, $"must be one of the prayer screen's pictures, 0 to {(Pictures - 1).ToString(CultureInfo.InvariantCulture)}");
                    }
                    break;
                case "use":
                    Problem(field.Name, "whom a new saint is prayed for is its base's: choose a base prayed for as wanted");
                    break;
                default:
                    if (!NumberFields.Contains(field.Name))
                    {
                        Problem(field.Name, $"a new saint has no field \"{field.Name}\": base, name, shortName, description, "
                            + string.Join(", ", NumberFields));
                    }
                    else if (RecordPatchFiles.FieldValue(kind, field, game, out var problem) is { } value)
                    {
                        numbers[field.Name] = (int)value;
                    }
                    else
                    {
                        Problem(field.Name, problem!);
                    }
                    break;
            }
        }
        if (!record.Value.TryGetProperty(BaseField, out _))
        {
            Problem("", "names no base: \"base\": \"saint:<number>\", the game saint whose prayer it has");
        }
        if (!record.Value.TryGetProperty(NameField, out _))
        {
            Problem("", "has no name: \"name\": \"…\"");
        }
        if (findings.Count > before)
        {
            return null;
        }
        var saint = new NewSaint(id, baseSaint!.Value, name!, numbers) { ShortName = shortName, Description = description };
        // its numbers as the game will read them (the base's where it sets none): a prayer's least favor is not above its most
        var info = saint.Info(game.Saints[saint.Base]);
        if (info.MinFavor > info.MaxFavor)
        {
            Problem(MinFavorField, $"the least Divine Favor ({info.MinFavor.ToString(CultureInfo.InvariantCulture)}) is above the most "
                + $"({info.MaxFavor.ToString(CultureInfo.InvariantCulture)}): a prayer spends between the two");
            return null;
        }
        return saint;
    }

    // the base's number, or null with the problem
    private static int? BaseOf(JsonElement value, out string? problem)
    {
        problem = null;
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("saint:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var saint)
            && text.Length - 6 == saint.ToString(CultureInfo.InvariantCulture).Length && saint < FirstNumber)
        {
            return saint;
        }
        problem = $"must be one of the game's saints by its id, \"saint:0\" to \"saint:{(FirstNumber - 1).ToString(CultureInfo.InvariantCulture)}\"";
        return null;
    }

    /// <summary>
    /// The played mods' new saints with their numbers: 136 and up, in load order (the mods' order, then each mod's file order). The
    /// caller keeps them within <see cref="MaxCount"/> (a mod whose saints would pass it is not played).
    /// </summary>
    public static IReadOnlyList<PlacedNewSaint> Place(IEnumerable<ModRecords> mods) =>
        [.. mods.SelectMany(m => m.NewSaints).Select((saint, i) => new PlacedNewSaint(saint, FirstNumber + i))];

    /// <summary>
    /// A copy of the saints' numbers (<see cref="SaintNumbers"/>, with the mods' changes to the game's saints) with the new saints
    /// after the game's: each its base's record as the game has it (<paramref name="gameSaints"/>: another mod's change to the base does
    /// not reach it) with the mod's numbers written over it. The count byte grows by their number.
    /// </summary>
    public static byte[] AddNumbers(byte[] numbers, IReadOnlyList<SaintInfo> gameSaints, IReadOnlyList<PlacedNewSaint> saints)
    {
        var all = SaintNumbers.Read(numbers).ToList();
        if (all.Count != FirstNumber)
        {
            throw new InvalidDataException($"the saints' numbers hold {all.Count.ToString(CultureInfo.InvariantCulture)} saints; new saints need the game's {FirstNumber.ToString(CultureInfo.InvariantCulture)}");
        }
        all.AddRange(saints.Select(s => s.Saint.Info(gameSaints[s.Saint.Base])));
        return SaintNumbers.Bytes(all);
    }

    /// <summary>
    /// A copy of the item list (DARKLAND.LST, after the items and any new items) with the new saints' names after the game saints'
    /// full names and their short names after the game saints' short names; the saint count byte grows by their number. The formulae's
    /// names after them are kept as they are.
    /// </summary>
    public static byte[] AddNames(byte[] list, IReadOnlyList<PlacedNewSaint> saints)
    {
        var count = list[1];
        if (count != FirstNumber)
        {
            throw new InvalidDataException($"DARKLAND.LST has {count.ToString(CultureInfo.InvariantCulture)} saints; new saints need the game's {FirstNumber.ToString(CultureInfo.InvariantCulture)}");
        }
        // the saints' two blocks of names, each a run of zero-ended strings, follow the item records
        var fullNamesEnd = SkipStrings(list, DarklandListDecoder.HeaderSize + list[0] * DarklandListDecoder.ItemRecordSize, count);
        var shortNamesEnd = SkipStrings(list, fullNamesEnd, count);
        using var copy = new MemoryStream(list.Length + saints.Count * (NameLength + ShortNameLength + 2));
        copy.Write(list, 0, fullNamesEnd);
        foreach (var saint in saints)
        {
            Zeroed(copy, saint.Saint.Name);
        }
        copy.Write(list, fullNamesEnd, shortNamesEnd - fullNamesEnd);
        foreach (var saint in saints)
        {
            Zeroed(copy, saint.Saint.ShownShortName);
        }
        copy.Write(list, shortNamesEnd, list.Length - shortNamesEnd);
        var bytes = copy.ToArray();
        bytes[1] = (byte)(count + saints.Count);
        return bytes;
    }

    // where a run of `count` zero-ended strings that starts at `offset` ends
    private static int SkipStrings(byte[] list, int offset, int count)
    {
        for (var i = 0; i < count; i++)
        {
            offset = Array.IndexOf(list, (byte)0, offset) + 1;
        }
        return offset;
    }

    // a name in the list's letters, then its zero
    private static void Zeroed(Stream to, string text)
    {
        to.Write(Core.GameTextCodec.Encode(text));
        to.WriteByte(0);
    }

    /// <summary>
    /// What the check finds in one new saint (the Workshop's fields, before they are saved): its record is read as the game reads the
    /// mod's saints.json. Empty: the game takes it.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Problems(NewSaint saint, GameData game)
    {
        ArgumentNullException.ThrowIfNull(saint);
        var findings = new List<RecordFinding>();
        using var json = JsonDocument.Parse("{ " + Text(saint) + " }");
        var colon = saint.Id.IndexOf(':', StringComparison.Ordinal);
        Read(json.RootElement.EnumerateObject().First(), colon > 0 ? saint.Id[..colon] : saint.Id, "saints.json", game, findings);
        return findings;
    }

    /// <summary>
    /// The notes the check gives on a new saint's base (not refusals): the prayers that teach a particular saint, the prayers that
    /// differ between the rule sets, and saint 2's condition.
    /// </summary>
    public static IReadOnlyList<string> BaseNotes(int baseSaint) => baseSaint switch
    {
        SaintTable.NeedsAWoman => ["its base's prayer can be said only with an able woman in the party, and so can this saint's"],
        TeachesCosmas or TeachesDamian => ["its base's prayer teaches the member another saint (St. Cosmas and St. Damian teach each other), and so does this saint's"],
        _ when RulesDependent.Contains(baseSaint) => ["its base's prayer differs between the Original rules and the Fixed and Restored ones, and so does this saint's"],
        _ => [],
    };

    // the saints whose prayer teaches the other (Core: SaintBook's Teach rows)
    private const int TeachesCosmas = 27, TeachesDamian = 30;

    // the saints whose prayer reads a rule switch: the rows of Core's SaintBook table that hold an Either (the original's help, or the
    //   Fixed rules' own), as the table stands in release 1.3
    internal static readonly HashSet<int> RulesDependent = [9, 20, 22, 35, 39, 41, 45, 47, 96, 99, 103, 104, 110, 123, 125];

    /// <summary>A new saint's record as the Workshop writes it in the mod's saints.json: base, name, short name, description, then the numbers in record order.</summary>
    public static string Text(NewSaint saint)
    {
        ArgumentNullException.ThrowIfNull(saint);
        var text = new StringBuilder();
        text.Append(Quoted(saint.Id)).Append(": { \"").Append(BaseField).Append("\": \"saint:").Append(saint.Base.ToString(CultureInfo.InvariantCulture))
            .Append("\", \"").Append(NameField).Append("\": ").Append(Quoted(saint.Name));
        if (saint.ShortName is { } shortName)
        {
            text.Append(", \"").Append(ShortNameField).Append("\": ").Append(Quoted(shortName));
        }
        if (saint.Description is { } description)
        {
            text.Append(", \"").Append(DescriptionField).Append("\": ").Append(Quoted(description));
        }
        foreach (var field in NumberFields.Where(saint.Numbers.ContainsKey))
        {
            text.Append(", \"").Append(field).Append("\": ").Append(saint.Numbers[field].ToString(CultureInfo.InvariantCulture));
        }
        return text.Append(" }").ToString();
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, QuoteOptions);

    private static readonly JsonSerializerOptions QuoteOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line a check finding gives when the played mods' new saints would pass <see cref="MaxCount"/>.</summary>
    public static string TooMany(int before, int added) =>
        $"adds {added.ToString(CultureInfo.InvariantCulture)} new saint(s), and the mods before it {before.ToString(CultureInfo.InvariantCulture)}: "
        + $"the played mods may add {MaxCount.ToString(CultureInfo.InvariantCulture)} in all (a member's known saints have room for 160)";
}
