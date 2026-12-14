using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Core.Characters;
using Darklands.Core.Items;

namespace Darklands.Content.Records;

/// <summary>
/// One grade of a mod's new potion: the formula that brews it (its mystic number, risk and ingredients, as a game formula's), and the
/// formula's own name, short name and description on the alchemy screens where the mod gives them.
/// </summary>
/// <param name="MysticNumber">Taken from the brewing chance, 0 to 255.</param>
/// <param name="Risk">0 low, 1 medium, 2 high: how badly a failed brew goes.</param>
/// <param name="Slots">The five ingredient slots: count and item (72 to 94); the ingredients end at the first empty slot.</param>
// Not in the original: the 1.3 mods' new potions.
public sealed record NewPotionGrade(int MysticNumber, int Risk, IReadOnlyList<Ingredient> Slots)
{
    /// <summary>The formula's name (the potion's when null), <see cref="NewPotions.FormulaNameLength"/> letters at most.</summary>
    public string? Name { get; init; }

    /// <summary>The formula's short name (the potion's when null), <see cref="NewPotions.FormulaShortNameLength"/> letters at most.</summary>
    public string? ShortName { get; init; }

    /// <summary>The formula's description on the alchemy screens (none when null), <see cref="NewPotions.DescriptionLength"/> letters at most.</summary>
    public string? Description { get; init; }

    /// <summary>The grade's record as equal by value (the slots are a list, which a record compares by reference).</summary>
    public bool SameAs(NewPotionGrade other) => other is not null && MysticNumber == other.MysticNumber && Risk == other.Risk
        && Slots.SequenceEqual(other.Slots) && Name == other.Name && ShortName == other.ShortName && Description == other.Description;
}

/// <summary>
/// A potion a mod adds (release 1.3 step R5c; design note "R5c decisions"): one of the game's potions, its base, under the mod's own name,
/// with three formulae of the mod's own, one per grade. Drunk or thrown, it does what its base does, under the same rules; it is one of
/// the mods' new items, with its base as its stand-in, so a saved game holds the base in its place. It takes its base's item record
/// (type, kind bits, quality), with the mod's name, short name, value and weight. It is named by an id of the mod's own,
/// "wayside-shrine:pilgrims-draught", in the mod's formulae.json.
/// </summary>
/// <param name="Id">The mod's id, a colon, and a name of lower-case letters, digits and "-".</param>
/// <param name="Base">The game potion (item 95 to 116) whose effect it has and which stands in for it.</param>
/// <param name="Name">Its name as an item (<see cref="NewItems.NameLength"/> letters at most).</param>
/// <param name="Grades">Its three formulae, grade 1 to 3.</param>
// Not in the original: the 1.3 mods' new potions.
public sealed record NewPotion(string Id, int Base, string Name, IReadOnlyList<NewPotionGrade> Grades)
{
    /// <summary>Its short name as an item (<see cref="NewItems.ShortNameLength"/> letters at most); null: the name's first letters.</summary>
    public string? ShortName { get; init; }

    /// <summary>Its value as an item, or null for its base's.</summary>
    public int? Value { get; init; }

    /// <summary>The weight of one, or null for its base's.</summary>
    public int? Weight { get; init; }

    /// <summary>The id of the mod that adds it (before the colon).</summary>
    public string ModId => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The name after the mod's id ("pilgrims-draught").</summary>
    public string LocalName => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];

    /// <summary>
    /// The potion as one of the mods' new items: its base stands in for it, and lends it its record; the mod's name, short name, value
    /// and weight are written over it.
    /// </summary>
    public NewItem AsItem => new(Id, Base, Name, ShortName, Value, Weight);

    /// <summary>
    /// The formula of grade <paramref name="grade"/> (0 to 2) as the rules read it, numbered <paramref name="number"/>: the grade's
    /// name, or the potion's.
    /// </summary>
    public Formula Formula(int number, int grade)
    {
        var g = Grades[grade];
        var name = g.Name ?? (Name.Length <= NewPotions.FormulaNameLength ? Name : Name[..NewPotions.FormulaNameLength]);
        var shortName = g.ShortName ?? AsItem.ShownShortName;
        return new Formula(number, name, shortName, g.Description ?? "", g.MysticNumber, g.Risk, g.Slots);
    }

    /// <summary>The potion's record as equal by value (the grades are a list, which a record compares by reference).</summary>
    public bool SameAs(NewPotion other) => other is not null && Id == other.Id && Base == other.Base && Name == other.Name
        && ShortName == other.ShortName && Value == other.Value && Weight == other.Weight && Grades.Count == other.Grades.Count
        && Grades.Zip(other.Grades).All(p => p.First.SameAs(p.Second));
}

/// <summary>
/// A new potion with its numbers in the played game: its item code (one of the new items, 200 and up) and its first formula (66 and
/// up; grade g is <see cref="FirstFormula"/> + g).
/// </summary>
public sealed record PlacedNewPotion(NewPotion Potion, int Code, int FirstFormula)
{
    /// <summary>The number of its formula of grade <paramref name="grade"/> (0 to 2).</summary>
    public int Formula(int grade) => FirstFormula + grade;

    /// <summary>The game formula of the same grade of its base: what a saved game holds for a brew of it (design note, R5c question 6).</summary>
    public int BaseFormula(int grade) => (Potion.Base - Potions.FirstPotion) * NewPotions.Grades + grade;
}

/// <summary>
/// The mods' new potions: how a mod's formulae.json names one, how they are numbered (each is one of the mods' new items, and its three
/// formulae follow the game's 66), and the notes the check gives on a base.
/// </summary>
// Not in the original: the 1.3 mods' new potions.
public static class NewPotions
{
    /// <summary>The first new formula's number: the game has 66 (a member's own 22 bytes hold exactly those).</summary>
    public const int FirstFormula = Character.FormulaCount;

    /// <summary>
    /// How many new potions the played mods may add in all (R5c question 2): 20, so 60 new formulae; each is also one of the mods' 55
    /// new items.
    /// </summary>
    public const int MaxCount = 20;

    /// <summary>A potion's grades, and so its formulae: three, as every game potion's.</summary>
    public const int Grades = 3;

    /// <summary>The game potions a new potion may have as its base: items 95 to 116.</summary>
    public const int FirstBase = Potions.FirstPotion, LastBase = Potions.FirstPotion + Potions.Count - 1;

    /// <summary>The bases thrown in battle (the battle's Throw list takes items 95 to 104), and the one of them it leaves out (97).</summary>
    public const int LastThrown = 0x68, NotThrown = 0x61;

    /// <summary>The longest formula name and short name the game's own formulae have (26 and 11 letters): the screens draw no longer.</summary>
    public const int FormulaNameLength = 26, FormulaShortNameLength = 11;

    /// <summary>The longest formula description: DARKLAND.ALC's 80 bytes, the last one the zero.</summary>
    public const int DescriptionLength = Formats.World.AlchemyDecoder.DescriptionSize - 1;

    /// <summary>The fields of a new potion's record in a mod's file.</summary>
    public const string BaseField = "base", NameField = "name", ShortNameField = "shortName", ValueField = "value", WeightField = "weight",
        GradesField = "grades";

    /// <summary>The fields of one grade (a formula): its texts, then the game formula's own numbers (docs/modding/RECORDS.md "Formulae").</summary>
    public const string DescriptionField = "description", MysticNumberField = "mysticNumber", RiskField = "risk";

    // the fields a new potion's record may hold, in the order the Workshop writes them
    private static readonly string[] Fields = [BaseField, NameField, ShortNameField, ValueField, WeightField, GradesField];

    /// <summary>The numbers of a grade, as a game formula's fields: mystic number, risk, then each slot's count and item.</summary>
    public static readonly IReadOnlyList<string> GradeNumberFields =
        [MysticNumberField, RiskField, .. Enumerable.Range(1, Formats.World.AlchemyDecoder.IngredientCount)
            .SelectMany(k => new[] { $"ingredient{k.ToString(CultureInfo.InvariantCulture)}Count", $"ingredient{k.ToString(CultureInfo.InvariantCulture)}Item" })];

    /// <summary>
    /// The text keys of a new potion's formula of grade <paramref name="grade"/> (0 to 2): <c>mod:wayside-shrine/formula-pilgrims-draught-1-name</c>
    /// (Fluent: <c>mod-wayside-shrine-formula-pilgrims-draught-1-name</c>). The potion's own name, as an item, is a new item's
    /// (<see cref="NewItems.NameKey"/>).
    /// </summary>
    public static string FormulaNameKey(string id, int grade) => Key(id, grade, "name");

    /// <inheritdoc cref="FormulaNameKey"/>
    public static string FormulaShortNameKey(string id, int grade) => Key(id, grade, "short");

    /// <inheritdoc cref="FormulaNameKey"/>
    public static string FormulaDescriptionKey(string id, int grade) => Key(id, grade, "desc");

    private static string Key(string id, int grade, string what)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{id[..colon]}/formula-{id[(colon + 1)..]}-{(grade + 1).ToString(CultureInfo.InvariantCulture)}-{what}";
    }

    /// <summary>
    /// Reads one new potion's record of a mod's formulae.json (<paramref name="modId"/>: the mod whose file it is): the potion, or null with
    /// a finding for every problem.
    /// </summary>
    internal static NewPotion? Read(JsonProperty record, string modId, string file, GameData game, List<RecordFinding> findings)
    {
        var id = record.Name;
        var before = findings.Count;
        void Problem(string where, string message) => findings.Add(new RecordFinding(file, where.Length == 0 ? id : $"{id} {where}", message));
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (id[..colon] != modId)
        {
            Problem("", $"a new potion's id starts with the id of the mod that adds it: \"{modId}:{id[(colon + 1)..]}\"");
            return null;
        }
        if (!NewItems.IsPlainName(id[(colon + 1)..]))
        {
            Problem("", "the name after the mod's id must start with a lower-case letter and hold only lower-case letters, digits and \"-\", "
                + $"as \"{modId}:pilgrims-draught\"");
            return null;
        }
        if (record.Value.ValueKind != JsonValueKind.Object)
        {
            Problem("", "must be an object of the new potion's fields: { \"base\": \"item:115\", \"name\": \"…\", \"grades\": [ … ] }");
            return null;
        }
        var items = RecordCatalogue.Kind("item")!;
        int? basePotion = null, value = null, weight = null;
        string? name = null, shortName = null;
        List<NewPotionGrade>? grades = null;
        foreach (var field in record.Value.EnumerateObject())
        {
            switch (field.Name)
            {
                case BaseField:
                    basePotion = BaseOf(field.Value, out var baseProblem);
                    if (baseProblem is not null)
                    {
                        Problem(field.Name, baseProblem);
                    }
                    break;
                case NameField:
                    name = NewItems.Words(field.Value, NewItems.NameLength, out var nameProblem);
                    if (nameProblem is not null)
                    {
                        Problem(field.Name, nameProblem);
                    }
                    break;
                case ShortNameField:
                    shortName = NewItems.Words(field.Value, NewItems.ShortNameLength, out var shortProblem);
                    if (shortProblem is not null)
                    {
                        Problem(field.Name, shortProblem);
                    }
                    break;
                case ValueField or WeightField:
                    var spot = items.Field(field.Name)!.Spot!;
                    if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt64(out var number) && number >= spot.Min && number <= spot.Max)
                    {
                        if (field.Name == ValueField)
                        {
                            value = (int)number;
                        }
                        else
                        {
                            weight = (int)number;
                        }
                    }
                    else
                    {
                        Problem(field.Name, $"must be a whole number from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}");
                    }
                    break;
                case GradesField:
                    grades = ReadGrades(field.Value, game, Problem);
                    break;
                case "standIn" or "quality" or "type" or "kinds" or "rarity" or "notTraded":
                    Problem(field.Name, "a new potion takes its base's item record (type, kind bits, quality, trade), and its base stands in for "
                        + "it in a saved game; choose the base wanted (the mod sets the name, short name, value and weight)");
                    break;
                default:
                    Problem(field.Name, $"a new potion has no field \"{field.Name}\"; its fields are {string.Join(", ", Fields.SkipLast(1))} and {Fields[^1]}");
                    break;
            }
        }
        if (!record.Value.TryGetProperty(BaseField, out _))
        {
            Problem("", "names no base: \"base\": \"item:<number>\", the game potion (item:95 to item:116) whose effect it has");
        }
        if (!record.Value.TryGetProperty(NameField, out _))
        {
            Problem("", "has no name: \"name\": \"…\"");
        }
        if (!record.Value.TryGetProperty(GradesField, out _))
        {
            Problem("", "has no formulae: \"grades\": [ { … }, { … }, { … } ], the formula of each of its three grades");
        }
        return findings.Count > before ? null
            : new NewPotion(id, basePotion!.Value, name!, grades!) { ShortName = shortName, Value = value, Weight = weight };
    }

    // the three grades' formulae, or null with the problems
    private static List<NewPotionGrade>? ReadGrades(JsonElement value, GameData game, Action<string, string> problem)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != Grades)
        {
            problem(GradesField, "must be a list of three formulae, grade 1 to 3: [ { \"mysticNumber\": …, \"risk\": …, \"ingredient1Count\": …, … }, { … }, { … } ]");
            return null;
        }
        var formulae = RecordCatalogue.Kind("formula")!;
        var grades = new List<NewPotionGrade>();
        var ok = true;
        var g = 0;
        foreach (var grade in value.EnumerateArray())
        {
            var where = $"{GradesField} {(g + 1).ToString(CultureInfo.InvariantCulture)}";
            g++;
            if (grade.ValueKind != JsonValueKind.Object)
            {
                problem(where, "must be an object of the formula's fields: { \"mysticNumber\": …, \"risk\": …, \"ingredient1Count\": …, \"ingredient1Item\": … }");
                ok = false;
                continue;
            }
            var numbers = new Dictionary<string, long>();
            string? name = null, shortName = null, description = null;
            var before = ok;
            foreach (var field in grade.EnumerateObject())
            {
                string? wrong = null;
                switch (field.Name)
                {
                    case NameField:
                        name = NewItems.Words(field.Value, FormulaNameLength, out wrong);
                        break;
                    case ShortNameField:
                        shortName = NewItems.Words(field.Value, FormulaShortNameLength, out wrong);
                        break;
                    case DescriptionField:
                        description = NewItems.Words(field.Value, DescriptionLength, out wrong);
                        break;
                    default:
                        if (!GradeNumberFields.Contains(field.Name))
                        {
                            wrong = $"a formula has no field \"{field.Name}\": name, shortName, description, {string.Join(", ", GradeNumberFields.Take(4))} … ingredient5Item";
                        }
                        else if (RecordPatchFiles.FieldValue(formulae, field, game, out var fieldProblem) is { } number)
                        {
                            numbers[field.Name] = number;
                        }
                        else
                        {
                            wrong = fieldProblem;
                        }
                        break;
                }
                if (wrong is not null)
                {
                    problem($"{where} {field.Name}", wrong);
                    ok = false;
                }
            }
            if (!numbers.ContainsKey(MysticNumberField) || !numbers.ContainsKey(RiskField))
            {
                problem(where, "needs its \"mysticNumber\" (0 to 255) and its \"risk\" (0 to 2)");
                ok = false;
            }
            // a slot's item with a count of 0, or a count without an item, is no ingredient: both are set, or neither
            for (var k = 1; k <= Formats.World.AlchemyDecoder.IngredientCount; k++)
            {
                var count = numbers.GetValueOrDefault($"ingredient{k.ToString(CultureInfo.InvariantCulture)}Count");
                var hasItem = numbers.ContainsKey($"ingredient{k.ToString(CultureInfo.InvariantCulture)}Item");
                if (count != 0 != hasItem)
                {
                    problem($"{where} ingredient{k.ToString(CultureInfo.InvariantCulture)}{(hasItem ? "Count" : "Item")}",
                        hasItem ? "a slot with an item needs its count (1 to 99)" : "a slot with a count needs its item (72 to 94)");
                    ok = false;
                }
            }
            // the whole formula as the game formulae's check reads it: at least one ingredient, none after an empty slot
            foreach (var (field, message) in formulae.File!.Whole!(f => numbers.GetValueOrDefault(f)))
            {
                problem($"{where} {field}", message);
                ok = false;
            }
            if (ok && before)
            {
                var slots = Enumerable.Range(1, Formats.World.AlchemyDecoder.IngredientCount).Select(k => new Ingredient(
                    (int)numbers.GetValueOrDefault($"ingredient{k.ToString(CultureInfo.InvariantCulture)}Count"),
                    (int)numbers.GetValueOrDefault($"ingredient{k.ToString(CultureInfo.InvariantCulture)}Item"))).ToList();
                grades.Add(new NewPotionGrade((int)numbers[MysticNumberField], (int)numbers[RiskField], slots)
                    { Name = name, ShortName = shortName, Description = description });
            }
        }
        return ok ? grades : null;
    }

    // the base's number, or null with the problem
    private static int? BaseOf(JsonElement value, out string? problem)
    {
        problem = null;
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("item:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(5), NumberStyles.None, CultureInfo.InvariantCulture, out var item)
            && text.Length - 5 == item.ToString(CultureInfo.InvariantCulture).Length && item is >= FirstBase and <= LastBase)
        {
            return item;
        }
        problem = $"must be one of the game's potions by its id, \"item:{FirstBase.ToString(CultureInfo.InvariantCulture)}\" to \"item:{LastBase.ToString(CultureInfo.InvariantCulture)}\"";
        return null;
    }

    /// <summary>
    /// The played mods' new potions with their numbers, in load order (the mods' order, then each mod's file order): each mod's potions
    /// are new items after the mod's own new items (their codes follow those the mods before it took), and their formulae follow the
    /// game's 66, three to a potion. The caller keeps them within <see cref="MaxCount"/> and the new items within theirs.
    /// </summary>
    public static IReadOnlyList<PlacedNewPotion> Place(IEnumerable<ModRecords> mods)
    {
        var placed = new List<PlacedNewPotion>();
        var code = NewItems.FirstCode;
        foreach (var mod in mods)
        {
            code += mod.NewItems.Count;
            foreach (var potion in mod.NewPotions)
            {
                placed.Add(new PlacedNewPotion(potion, code++, FirstFormula + placed.Count * Grades));
            }
        }
        return placed;
    }

    /// <summary>
    /// The notes the check gives on a new potion's base (not refusals): whether the base is drunk, thrown in battle, or neither, and
    /// whether what it does differs between the rule sets.
    /// </summary>
    public static IReadOnlyList<string> BaseNotes(int basePotion)
    {
        var notes = new List<string>
        {
            basePotion == NotThrown ? "its base is neither drunk nor thrown in battle: the potion does nothing when used"
                : basePotion <= LastThrown ? "its base is thrown in battle (the Throw list), not drunk, and so is this potion"
                : "its base is drunk (the character sheet), not thrown, and so is this potion",
        };
        if (RulesDependent.Contains(basePotion))
        {
            notes.Add("what its base does differs between the Original rules and the Fixed and Restored ones, and so does this potion's");
        }
        return notes;
    }

    // the potions whose effect reads a rule switch (Core: PotionEffects): the weapon potions (Deadly Blade, Strongedge, Great Power) and
    //   the armour ones (Hardarmor, Firewall), as release 1.3 has them
    internal static readonly HashSet<int> RulesDependent = [0x69, 0x6A, 0x6B, 0x6D, 0x74];

    /// <summary>
    /// What the check finds in one new potion (the Workshop's fields, before they are saved): its record is read as the game reads the
    /// mod's formulae.json. Empty: the game takes it.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Problems(NewPotion potion, GameData game)
    {
        ArgumentNullException.ThrowIfNull(potion);
        var findings = new List<RecordFinding>();
        using var json = JsonDocument.Parse("{ " + Text(potion) + " }");
        var colon = potion.Id.IndexOf(':', StringComparison.Ordinal);
        Read(json.RootElement.EnumerateObject().First(), colon > 0 ? potion.Id[..colon] : potion.Id, "formulae.json", game, findings);
        return findings;
    }

    /// <summary>
    /// A new potion's record as the Workshop writes it in the mod's formulae.json: base, name, short name, value, weight, then the three
    /// grades, each on its own line.
    /// </summary>
    public static string Text(NewPotion potion)
    {
        ArgumentNullException.ThrowIfNull(potion);
        var text = new StringBuilder();
        text.Append(Quoted(potion.Id)).Append(": { \"").Append(BaseField).Append("\": \"item:").Append(potion.Base.ToString(CultureInfo.InvariantCulture))
            .Append("\", \"").Append(NameField).Append("\": ").Append(Quoted(potion.Name));
        if (potion.ShortName is { } shortName)
        {
            text.Append(", \"").Append(ShortNameField).Append("\": ").Append(Quoted(shortName));
        }
        if (potion.Value is { } value)
        {
            text.Append(", \"").Append(ValueField).Append("\": ").Append(value.ToString(CultureInfo.InvariantCulture));
        }
        if (potion.Weight is { } weight)
        {
            text.Append(", \"").Append(WeightField).Append("\": ").Append(weight.ToString(CultureInfo.InvariantCulture));
        }
        text.Append(", \"").Append(GradesField).Append("\": [");
        for (var g = 0; g < potion.Grades.Count; g++)
        {
            text.Append(g == 0 ? "\n    " : ",\n    ").Append(GradeText(potion.Grades[g]));
        }
        return text.Append("\n  ] }").ToString();
    }

    // one grade's formula: its texts, then its numbers (empty ingredient slots left out)
    private static string GradeText(NewPotionGrade grade)
    {
        var fields = new List<string>();
        if (grade.Name is { } name)
        {
            fields.Add($"\"{NameField}\": {Quoted(name)}");
        }
        if (grade.ShortName is { } shortName)
        {
            fields.Add($"\"{ShortNameField}\": {Quoted(shortName)}");
        }
        if (grade.Description is { } description)
        {
            fields.Add($"\"{DescriptionField}\": {Quoted(description)}");
        }
        fields.Add($"\"{MysticNumberField}\": {grade.MysticNumber.ToString(CultureInfo.InvariantCulture)}");
        fields.Add($"\"{RiskField}\": {grade.Risk.ToString(CultureInfo.InvariantCulture)}");
        for (var k = 0; k < grade.Slots.Count; k++)
        {
            if (grade.Slots[k].Count != 0)
            {
                var n = (k + 1).ToString(CultureInfo.InvariantCulture);
                fields.Add($"\"ingredient{n}Count\": {grade.Slots[k].Count.ToString(CultureInfo.InvariantCulture)}");
                fields.Add($"\"ingredient{n}Item\": {grade.Slots[k].Item.ToString(CultureInfo.InvariantCulture)}");
            }
        }
        return "{ " + string.Join(", ", fields) + " }";
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, QuoteOptions);

    private static readonly JsonSerializerOptions QuoteOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line a check finding gives when the played mods' new potions would pass <see cref="MaxCount"/>.</summary>
    public static string TooMany(int before, int added) =>
        $"adds {added.ToString(CultureInfo.InvariantCulture)} new potion(s), and the mods before it {before.ToString(CultureInfo.InvariantCulture)}: "
        + $"the played mods may add {MaxCount.ToString(CultureInfo.InvariantCulture)} in all ({(MaxCount * Grades).ToString(CultureInfo.InvariantCulture)} new formulae)";
}
