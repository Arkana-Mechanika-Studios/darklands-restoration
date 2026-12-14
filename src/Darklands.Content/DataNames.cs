using System.Globalization;
using Darklands.Content.Formats.Text.Strings;

namespace Darklands.Content;

/// <summary>
/// The names of the data files as a translation pack gives them (docs/LOCALISATION.md, tables.ftl): items, saints, formulae, cities
/// and their buildings and people, places and enemies, keyed by record and index as the original-English table keys them
/// (<see cref="OriginalTextExtractor"/>); and since 1.1.3 the descriptions of the saints, the formulae and the cities. A name or
/// description is translated where it is shown; the rules and the saves keep the original's.
/// </summary>
// Not in the original: the 1.1 translations (names and descriptions of the data files).
public static class DataNames
{
    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// An item's name (DARKLAND.LST, 20 bytes) and its short name (10 bytes). A played mod's new item (release 1.3 step R5) is named by
    /// its own key instead, which the mod's translations give (<see cref="Records.NewItems.NameKey"/>).
    /// </summary>
    public static string Item(int code) => NewItemId(code) is { } id ? Records.NewItems.NameKey(id) : $"lst:item/{N(code)}.name";

    /// <inheritdoc cref="Item"/>
    public static string ItemShort(int code) => NewItemId(code) is { } id ? Records.NewItems.ShortNameKey(id) : $"lst:item/{N(code)}.short";

    // the new items of the played mods, by number from 200 (GameData.Use installs them with the mods' other records)
    private static IReadOnlyList<string> _newItemIds = [];

    /// <summary>Makes the played mods' new items (their ids, numbered from 200 in this order) the ones whose names <see cref="Item"/> keys.</summary>
    internal static void UseNewItems(IReadOnlyList<string> ids) => _newItemIds = ids;

    private static string? NewItemId(int code) =>
        code - Records.NewItems.FirstCode is var k && k >= 0 && k < _newItemIds.Count ? _newItemIds[k] : null;

    /// <summary>
    /// A saint's full name and short name (DARKLAND.LST). A played mod's new saint (release 1.3 step R5b) is named by its own keys instead,
    /// which the mod's translations give (<see cref="Records.NewSaints.NameKey"/>).
    /// </summary>
    public static string Saint(int index) => NewSaintId(index) is { } id ? Records.NewSaints.NameKey(id) : $"lst:saint/{N(index)}.name";

    /// <inheritdoc cref="Saint"/>
    public static string SaintShort(int index) => NewSaintId(index) is { } id ? Records.NewSaints.ShortNameKey(id) : $"lst:saint/{N(index)}.short";

    // the new saints of the played mods, by number from 136 (GameData.Use installs them with the mods' other records)
    private static IReadOnlyList<string> _newSaintIds = [];

    /// <summary>Makes the played mods' new saints (their ids, numbered from 136 in this order) the ones whose names and descriptions are keyed by their ids.</summary>
    internal static void UseNewSaints(IReadOnlyList<string> ids) => _newSaintIds = ids;

    private static string? NewSaintId(int index) =>
        index - Records.NewSaints.FirstNumber is var k && k >= 0 && k < _newSaintIds.Count ? _newSaintIds[k] : null;

    /// <summary>
    /// A formula's full name and short name (DARKLAND.LST). A played mod's new potion's formula (release 1.3 step R5c) is named by its own
    /// keys instead, which the mod's translations give (<see cref="Records.NewPotions.FormulaNameKey"/>).
    /// </summary>
    public static string Formula(int index) =>
        NewPotionId(index) is { } id ? Records.NewPotions.FormulaNameKey(id, index % Records.NewPotions.Grades) : $"lst:formula/{N(index)}.name";

    /// <inheritdoc cref="Formula"/>
    public static string FormulaShort(int index) =>
        NewPotionId(index) is { } id ? Records.NewPotions.FormulaShortNameKey(id, index % Records.NewPotions.Grades) : $"lst:formula/{N(index)}.short";

    // the new potions of the played mods, three formulae each from 66 (GameData.Use installs them with the mods' other records)
    private static IReadOnlyList<string> _newPotionIds = [];

    /// <summary>Makes the played mods' new potions (their ids, their formulae numbered from 66 in this order) the ones whose formulae are keyed by their ids.</summary>
    internal static void UseNewPotions(IReadOnlyList<string> ids) => _newPotionIds = ids;

    private static string? NewPotionId(int formula) =>
        (formula - Records.NewPotions.FirstFormula) / Records.NewPotions.Grades is var k && formula >= Records.NewPotions.FirstFormula && k < _newPotionIds.Count
            ? _newPotionIds[k] : null;

    /// <summary>A city's field (DARKLAND.CTY, 32 bytes each): short, full, leader, ruler, church, market ...</summary>
    public static string City(int index, string field) => $"cty:{N(index)}.{field}";

    private static readonly string[] Buildings =
        ["political-center", "town-hall", "fortress", "cathedral", "church", "market", "imperial-mint", "slum", "barracks", "pawnshop",
         "monastery", "inn", "university"];

    /// <summary>
    /// The key of a city record's name slot <paramref name="n"/> (the 32-byte strings from +0x6E: 0 the leader, 1 the ruler, 2 a slot
    /// with no key, 3.. the buildings), or of its short name at the start of the record for -1; null for a slot with no key.
    /// </summary>
    public static string? CityName(int index, int n) => n switch
    {
        -1 => City(index, "short"),
        0 => City(index, "leader"),
        1 => City(index, "ruler"),
        >= 3 when n - 3 < Buildings.Length => City(index, Buildings[n - 3]),
        _ => null,
    };

    /// <summary>A place's name (DARKLAND.LOC, 20 bytes; stored in the saves too).</summary>
    public static string Location(int index) => $"loc:{N(index)}.name";

    /// <summary>An enemy kind's name (DARKLAND.ENM: a template's 10 bytes, a type's 20).</summary>
    public static string EnemyTemplate(int index) => $"enm:template/{N(index)}.name";

    /// <inheritdoc cref="EnemyTemplate"/>
    public static string EnemyType(int index) =>
        index - Records.NewEnemies.FirstType is var k && k >= 0 && k < _newEnemyIds.Count ? Records.NewEnemies.NameKey(_newEnemyIds[k]) : $"enm:type/{N(index)}.name";

    // the new enemy types of the played mods, by number from 82 (GameData.Use installs them with the mods' other records)
    private static IReadOnlyList<string> _newEnemyIds = [];

    /// <summary>
    /// Makes the played mods' new enemy types (their ids, numbered from 82 in this order; release 1.3 step R5a) the ones whose names
    /// <see cref="EnemyType"/> keys by their own ids, which the mods' translations give (<see cref="Records.NewEnemies.NameKey"/>).
    /// </summary>
    internal static void UseNewEnemies(IReadOnlyList<string> ids) => _newEnemyIds = ids;

    /// <summary>A saint's description (DARKLAND.SNT, 360 bytes), on the prayer screen; a mod's new saint's by its own key (step R5b).</summary>
    public static string SaintDescription(int index) => NewSaintId(index) is { } id ? Records.NewSaints.DescriptionKey(id) : $"snt:saint/{N(index)}.desc";

    /// <summary>A formula's description (DARKLAND.ALC), on the alchemy screens; a mod's new potion's formula's by its own key (step R5c).</summary>
    public static string FormulaDescription(int index) =>
        NewPotionId(index) is { } id ? Records.NewPotions.FormulaDescriptionKey(id, index % Records.NewPotions.Grades) : $"alc:{N(index)}.desc";

    /// <summary>A city's description (DARKLAND.DSC, 80 bytes), in card texts ($PlaceDesc).</summary>
    public static string CityDescription(int index) => $"dsc:{N(index)}.desc";

    /// <summary>A message of the map's message box (DARKLAND.MSG, 400 bytes a record).</summary>
    // Not in the original: the 1.2 translations (the untranslated-text audit).
    public static string MapMessage(int index) => $"map:{N(index)}.text";

    /// <summary>What a key of the names or descriptions names (the template's comment), or null for a key that is not a translatable one.</summary>
    public static string? What(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.StartsWith("lst:item/", StringComparison.Ordinal))
        {
            return key.EndsWith(".short", StringComparison.Ordinal) ? "an item's short name (10 bytes in DARKLAND.LST)" : "an item's name (20 bytes in DARKLAND.LST)";
        }
        if (key.StartsWith("lst:saint/", StringComparison.Ordinal))
        {
            return key.EndsWith(".short", StringComparison.Ordinal) ? "a saint's short name" : "a saint's name";
        }
        if (key.StartsWith("lst:formula/", StringComparison.Ordinal))
        {
            return key.EndsWith(".short", StringComparison.Ordinal) ? "a formula's short name" : "a formula's name";
        }
        if (key.StartsWith("cty:", StringComparison.Ordinal))
        {
            var field = key[(key.IndexOf('.', StringComparison.Ordinal) + 1)..];
            return field switch
            {
                "short" => "a city's short name (32 bytes in DARKLAND.CTY)",
                "full" => "a city's full name (32 bytes in DARKLAND.CTY)",
                "leader" or "ruler" => $"the city's {field}, a person's name (32 bytes in DARKLAND.CTY)",
                _ => $"the city's {field.Replace('-', ' ')}, a building's name in card texts (32 bytes in DARKLAND.CTY)",
            };
        }
        if (key.StartsWith("loc:", StringComparison.Ordinal))
        {
            return "a place's name (20 bytes in DARKLAND.LOC; a save keeps the original's)";
        }
        if (key.StartsWith("enm:template/", StringComparison.Ordinal) && key.EndsWith(".name", StringComparison.Ordinal))
        {
            return "an enemy's name in battle (10 bytes in DARKLAND.ENM)";
        }
        if (key.StartsWith("enm:type/", StringComparison.Ordinal))
        {
            return "an enemy kind's name (20 bytes in DARKLAND.ENM)";
        }
        if (key.StartsWith("snt:saint/", StringComparison.Ordinal) && key.EndsWith(".desc", StringComparison.Ordinal))
        {
            return "a saint's description (DARKLAND.SNT)";
        }
        if (key.StartsWith("alc:", StringComparison.Ordinal) && key.EndsWith(".desc", StringComparison.Ordinal))
        {
            return "a formula's description (DARKLAND.ALC)";
        }
        if (key.StartsWith("map:", StringComparison.Ordinal) && key.EndsWith(".text", StringComparison.Ordinal))
        {
            return "a message on the map, in its message box (400 bytes in DARKLAND.MSG)";
        }
        if (key.StartsWith("dsc:", StringComparison.Ordinal) && key.EndsWith(".desc", StringComparison.Ordinal))
        {
            return "a city's description, in the card texts that show $PlaceDesc (80 bytes in DARKLAND.DSC)";
        }
        return null;
    }
}
