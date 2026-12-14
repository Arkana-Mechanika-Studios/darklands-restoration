using System.Globalization;
using System.Text;
using System.Text.Json;
using Darklands.Content.Formats.Battles;
using Darklands.Core.Battles;

namespace Darklands.Content.Records;

/// <summary>
/// A new enemy type a mod adds (release 1.3 step R5a; design note "R5a decisions", code/local/post-1.0/DESIGN-data-seam-2026-12-10.md),
/// as its <c>records/enemies.json</c> writes it beside its changes to the game's enemies:
/// <code>"wayside-shrine:road-robbers": { "base": "enemy:7", "name": "Road robber", "attributeStrength": 24, "variants": { "3": { "armourQuality": 40 } } }</code>
/// </summary>
/// <remarks>
/// <para>
/// The type is a game type, its <see cref="Base"/>, with sheets of its own: it fights with copies of its base's sheets (the kind and every
/// variant), numbered after the game's, so its looks, colours, the weapons it may carry, whether it shoots or casts and how it fights are
/// the base's, and the rules the game keys by a sheet's number treat the copies as the base's sheets (<see cref="EnemyTemplate.Origin"/>).
/// The mod gives its name and any of the numbers a game enemy's record may change; another mod's change to the base does not reach it.
/// </para>
/// <para>Not in the original: the 1.3 mods' new enemy types.</para>
/// </remarks>
/// <param name="Id">The type's id, <c>&lt;mod&gt;:&lt;name&gt;</c> (mod spec §5).</param>
/// <param name="Base">The game type it copies.</param>
/// <param name="Name">Its name, in the mod's language (20 letters at most); a language pack translates it by <see cref="NewEnemies.NameKey"/>.</param>
/// <param name="Fields">The numbers it sets on its sheets: every sheet, or one variant's (<see cref="NewEnemyField.Variant"/>).</param>
public sealed record NewEnemy(string Id, int Base, string Name, IReadOnlyList<NewEnemyField> Fields)
{
    /// <summary>The mod that adds it (<c>wayside-shrine</c> of <c>wayside-shrine:road-robbers</c>).</summary>
    public string ModId => Id[..Id.IndexOf(':', StringComparison.Ordinal)];

    /// <summary>The type's own name in its id (<c>road-robbers</c>).</summary>
    public string LocalName => Id[(Id.IndexOf(':', StringComparison.Ordinal) + 1)..];
}

/// <summary>One number a new enemy type sets on its sheets: a field of a game enemy's record (<c>attributeStrength</c>) and its value.</summary>
/// <param name="Field">The field's name, as in a game enemy's record (docs/modding/RECORDS.md "Enemies").</param>
/// <param name="Value">The value.</param>
/// <param name="Variant">The one variant it is set on (1 the first, as a band's quality picks it), or null for every sheet.</param>
public sealed record NewEnemyField(string Field, long Value, int? Variant = null);

/// <summary>A played mod's new enemy type with its numbers: its type number (82 and up) and its first sheet (71 and up), in load order.</summary>
/// <param name="Enemy">The type as the mod writes it.</param>
/// <param name="Type">Its type number, after the game's 82 types.</param>
/// <param name="FirstSheet">The number of its first sheet, after the game's 71 sheets and the earlier new types' sheets.</param>
/// <param name="BaseSheets">The game's sheets it copies, in variant order (the first is the base's kind).</param>
public sealed record PlacedNewEnemy(NewEnemy Enemy, int Type, int FirstSheet, IReadOnlyList<int> BaseSheets)
{
    /// <summary>How many sheets it takes: one per variant of its base's kind.</summary>
    public int Sheets => BaseSheets.Count;
}

/// <summary>
/// The rules of new enemy types (release 1.3 step R5a): how many sheets they may take, how a mod's file names and checks one, and how
/// the data layer adds them to its enemy catalogue, so the battles build them as they build the game's.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new enemy types.</remarks>
public static class NewEnemies
{
    /// <summary>The number of the first new type: the game has 82 types (0 to 81).</summary>
    public const int FirstType = EnemyCatalogueDecoder.TypeCount;

    /// <summary>The number of the first new sheet: the game has 71 sheets (0 to 70).</summary>
    public const int FirstSheet = EnemyCatalogueDecoder.TemplateCount;

    /// <summary>
    /// The most sheets all the played mods' new types may take together (R5a question 2): a battle keeps a kind's sheet number in one
    /// byte (its identity word, which a battle's save holds too), so sheets are numbered 0 to 255.
    /// </summary>
    public const int MaxSheets = 256 - FirstSheet;

    /// <summary>The longest name: a type's name field in DARKLAND.ENM.</summary>
    public const int NameLength = 20;

    /// <summary>The fields of a new type's record in a mod's file, besides the numbers of a game enemy's record.</summary>
    public const string BaseField = "base", NameField = "name", VariantsField = "variants";

    /// <summary>The text key of a new type's name: <c>mod:wayside-shrine/enemy-road-robbers-name</c> (Fluent: <c>mod-wayside-shrine-enemy-road-robbers-name</c>).</summary>
    public static string NameKey(string id)
    {
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        return $"mod:{id[..colon]}/enemy-{id[(colon + 1)..]}-name";
    }

    /// <summary>
    /// Reads one new type's record of a mod's enemies.json (<paramref name="modId"/>: the mod whose file it is) against the game's records
    /// (<paramref name="game"/>: the layer without mods): the type, or null with a finding for every problem.
    /// </summary>
    internal static NewEnemy? Read(JsonProperty record, string modId, string file, GameData game, List<RecordFinding> findings)
    {
        var id = record.Name;
        var before = findings.Count;
        void Problem(string where, string message) => findings.Add(new RecordFinding(file, where.Length == 0 ? id : $"{id} {where}", message));
        var colon = id.IndexOf(':', StringComparison.Ordinal);
        if (id[..colon] != modId)
        {
            Problem("", $"a new enemy type's id starts with the id of the mod that adds it: \"{modId}:{id[(colon + 1)..]}\"");
            return null;
        }
        if (!NewItems.IsPlainName(id[(colon + 1)..]))
        {
            Problem("", "the name after the mod's id must start with a lower-case letter and hold only lower-case letters, digits and \"-\", "
                + $"as \"{modId}:road-robbers\"");
            return null;
        }
        if (record.Value.ValueKind != JsonValueKind.Object)
        {
            Problem("", "must be an object of the new type's fields: { \"base\": \"enemy:7\", \"name\": \"…\" }");
            return null;
        }
        var kind = RecordCatalogue.Kind("enemy")!;
        int? baseType = null;
        string? name = null;
        var fields = new List<NewEnemyField>();
        // the variants are checked once the base is known (its kind has 1 to 5)
        JsonElement? variants = null;
        foreach (var field in record.Value.EnumerateObject())
        {
            switch (field.Name)
            {
                case BaseField:
                    baseType = BaseOf(field.Value, out var baseProblem);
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
                case VariantsField:
                    variants = field.Value;
                    break;
                case RecordPatchFiles.VariantKey:
                    Problem(field.Name, "a new type sets one variant's numbers in \"variants\": { \"3\": { \"armourQuality\": 40 } }");
                    break;
                default:
                    if (Number(kind, field, game, out var problem) is { } value)
                    {
                        fields.Add(new NewEnemyField(field.Name, value));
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
            Problem("", "names no base: \"base\": \"enemy:<number>\", the game type it copies");
        }
        if (!record.Value.TryGetProperty(NameField, out _))
        {
            Problem("", "has no name: \"name\": \"…\"");
        }
        if (variants is { } named && baseType is { } b)
        {
            ReadVariants(named, EnemySheets.Of(game.FileBytes(GameFile), b).Count, kind, game, fields, Problem);
        }
        return findings.Count > before ? null : new NewEnemy(id, baseType!.Value, name!, fields);
    }

    // "variants": { "3": { <fields> } }, each key a variant of the base's kind
    private static void ReadVariants(JsonElement named, int count, RecordKind kind, GameData game, List<NewEnemyField> fields, Action<string, string> problem)
    {
        if (named.ValueKind != JsonValueKind.Object)
        {
            problem(VariantsField, "must be an object of variants, each with the numbers it sets: { \"3\": { \"armourQuality\": 40 } }");
            return;
        }
        foreach (var variant in named.EnumerateObject())
        {
            var where = $"{VariantsField} {variant.Name}";
            if (count == 1 || !int.TryParse(variant.Name, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < 1 || n > count
                || variant.Name != n.ToString(CultureInfo.InvariantCulture))
            {
                problem(where, count == 1 ? "the base's kind has one variant only: set its numbers outside \"variants\""
                    : $"must be a variant of the base's kind: \"1\" to \"{count.ToString(CultureInfo.InvariantCulture)}\" (the band's quality picks it)");
                continue;
            }
            if (variant.Value.ValueKind != JsonValueKind.Object)
            {
                problem(where, "must be an object of the numbers the variant sets: { \"armourQuality\": 40 }");
                continue;
            }
            foreach (var field in variant.Value.EnumerateObject())
            {
                if (field.Name is BaseField or NameField or VariantsField or RecordPatchFiles.VariantKey)
                {
                    problem($"{where} {field.Name}", "is the whole type's, not a variant's: write it outside \"variants\"");
                }
                else if (Number(kind, field, game, out var why) is { } value)
                {
                    fields.Add(new NewEnemyField(field.Name, value, n));
                }
                else
                {
                    problem($"{where} {field.Name}", why!);
                }
            }
        }
    }

    // one of the numbers of a game enemy's record; the fields a new type takes from its base say so
    private static long? Number(RecordKind kind, JsonProperty field, GameData game, out string? problem)
    {
        if (field.Name is "template" or "weapons" or "usesMissiles" or "castsSpells")
        {
            problem = "a new enemy type takes its sheets' looks, the weapons it may carry, whether it shoots or casts and how it fights from its base; "
                + "choose a base that fights as wanted";
            return null;
        }
        return RecordPatchFiles.FieldValue(kind, field, game, out problem);
    }

    // the base's number, or null with the problem
    private static int? BaseOf(JsonElement value, out string? problem)
    {
        problem = null;
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.StartsWith("enemy:", StringComparison.Ordinal)
            && int.TryParse(text.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var type)
            && text.Length - 6 == type.ToString(CultureInfo.InvariantCulture).Length && type < FirstType)
        {
            return type;
        }
        problem = $"must be one of the game's enemy types by its id, \"enemy:0\" to \"enemy:{(FirstType - 1).ToString(CultureInfo.InvariantCulture)}\"";
        return null;
    }

    /// <summary>
    /// The played mods' new types with their numbers: types from 82 and sheets from 71, in load order (the mods' order, then each mod's
    /// file order). <paramref name="gameEnm"/> is the game's DARKLAND.ENM as the files hold it (without any mod's change: a new type
    /// copies its base as the game has it). The caller keeps the sheets within <see cref="MaxSheets"/> (a mod whose types would pass it is
    /// not played).
    /// </summary>
    public static IReadOnlyList<PlacedNewEnemy> Place(IEnumerable<ModRecords> mods, ReadOnlySpan<byte> gameEnm)
    {
        var placed = new List<PlacedNewEnemy>();
        var sheet = FirstSheet;
        foreach (var enemy in mods.SelectMany(m => m.NewEnemies))
        {
            var sheets = EnemySheets.Of(gameEnm, enemy.Base);
            placed.Add(new PlacedNewEnemy(enemy, FirstType + placed.Count, sheet, sheets));
            sheet += sheets.Count;
        }
        return placed;
    }

    /// <summary>How many sheets a new type on base <paramref name="baseType"/> takes: one per variant of the base's kind.</summary>
    public static int SheetsOf(ReadOnlySpan<byte> gameEnm, int baseType) => EnemySheets.Of(gameEnm, baseType).Count;

    /// <summary>
    /// The bytes of a new type's sheets: copies of its base's sheets as the game has them (<paramref name="gameEnm"/>), with the mod's
    /// numbers written in, in variant order. An item's number takes its type with it, from <paramref name="itemType"/> (the layer's items),
    /// as a game enemy's change does.
    /// </summary>
    public static IReadOnlyList<byte[]> SheetBytes(byte[] gameEnm, PlacedNewEnemy placed, Func<int, int> itemType)
    {
        var kind = RecordCatalogue.Kind("enemy")!;
        var sheets = placed.BaseSheets.Select(s => gameEnm.AsSpan(s * EnemyTemplate.Size, EnemyTemplate.Size).ToArray()).ToList();
        // every sheet's numbers first, then a variant's own, which win on that sheet
        foreach (var field in placed.Enemy.Fields.OrderBy(f => f.Variant is null ? 0 : 1))
        {
            var spot = kind.Field(field.Field)!.Spot!;
            for (var v = 0; v < sheets.Count; v++)
            {
                if (field.Variant is { } only && only != v + 1)
                {
                    continue;
                }
                spot.Write(sheets[v], field.Value);
                if (spot.ItemTypeAt is { } typeAt)
                {
                    sheets[v][typeAt] = field.Value < 0 ? (byte)0xFF : (byte)itemType((int)field.Value);
                }
            }
        }
        return sheets;
    }

    /// <summary>
    /// The enemy catalogue <paramref name="catalogue"/> (the layer's, with the mods' changes to the game's enemies) with the new types added
    /// after the game's: each type's sheets (<see cref="SheetBytes"/>) after the game's 71, each remembering the game sheet it copies, and
    /// the types after the game's 82, each naming its first sheet, its base's flags (the weapons it may carry, whether it shoots or casts:
    /// the flags the battle reads for the base, after its walk to a type with weapon bits) and the mod's name.
    /// </summary>
    public static EnemyCatalogue AddTo(EnemyCatalogue catalogue, byte[] gameEnm, IReadOnlyList<PlacedNewEnemy> placed, Func<int, int> itemType)
    {
        var templates = catalogue.Templates.ToList();
        var types = catalogue.Types.ToList();
        foreach (var p in placed)
        {
            var bytes = SheetBytes(gameEnm, p, itemType);
            for (var v = 0; v < bytes.Count; v++)
            {
                templates.Add(EnemyCatalogueDecoder.Template(bytes[v], p.FirstSheet + v, p.BaseSheets[v]));
            }
            types.Add(new EnemyType
            {
                Index = p.Type,
                Origin = p.Enemy.Base,
                Template = (short)p.FirstSheet,
                Name = p.Enemy.Name,
                Flags = EffectiveFlags(gameEnm, p.Enemy.Base),
            });
        }
        return new EnemyCatalogue(templates, types);
    }

    // the flags the battle reads for a game type: its own, or those of the type before it with weapon bits (BattlefieldForces.AddKind)
    private static byte EffectiveFlags(byte[] gameEnm, int type)
    {
        byte Flags(int t) => gameEnm[EnemySheets.TypesStart + t * EnemyType.Size + 0x16];
        while (type > 0 && (Flags(type) & 0x3F) == 0)
        {
            type--;
        }
        return Flags(type);
    }

    /// <summary>
    /// What the check finds in one new type (the Workshop's fields, before they are saved): its record is read as the game reads the mod's
    /// enemies.json. Empty: the game takes it.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Problems(NewEnemy enemy, GameData game)
    {
        ArgumentNullException.ThrowIfNull(enemy);
        var findings = new List<RecordFinding>();
        using var json = JsonDocument.Parse("{ " + Text(enemy) + " }");
        var colon = enemy.Id.IndexOf(':', StringComparison.Ordinal);
        Read(json.RootElement.EnumerateObject().First(), colon > 0 ? enemy.Id[..colon] : enemy.Id, "enemies.json", game, findings);
        return findings;
    }

    /// <summary>A new type's record as the Workshop writes it in the mod's enemies.json: base, name, the numbers in the catalogue's order, then the variants'.</summary>
    public static string Text(NewEnemy enemy)
    {
        var kind = RecordCatalogue.Kind("enemy")!;
        var order = kind.Fields.Select((f, i) => (f.Name, i)).ToDictionary(x => x.Name, x => x.i);
        string Numbers(IEnumerable<NewEnemyField> fields) => string.Join(", ", fields.OrderBy(f => order.GetValueOrDefault(f.Field, int.MaxValue))
            .Select(f => $"\"{f.Field}\": {kind.Field(f.Field)!.Spot!.Show(f.Value)}"));
        var text = new StringBuilder();
        text.Append(Quoted(enemy.Id)).Append(": { \"").Append(BaseField).Append("\": \"enemy:").Append(enemy.Base.ToString(CultureInfo.InvariantCulture))
            .Append("\", \"").Append(NameField).Append("\": ").Append(Quoted(enemy.Name));
        var all = enemy.Fields.Where(f => f.Variant is null).ToList();
        if (all.Count > 0)
        {
            text.Append(", ").Append(Numbers(all));
        }
        var variants = enemy.Fields.Where(f => f.Variant is not null).GroupBy(f => f.Variant!.Value).OrderBy(g => g.Key).ToList();
        if (variants.Count > 0)
        {
            text.Append(", \"").Append(VariantsField).Append("\": { ")
                .Append(string.Join(", ", variants.Select(g => $"\"{g.Key.ToString(CultureInfo.InvariantCulture)}\": {{ {Numbers(g)} }}")))
                .Append(" }");
        }
        return text.Append(" }").ToString();
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, QuoteOptions);

    private static readonly JsonSerializerOptions QuoteOptions = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The line a check finding gives when the played mods' new types would take more than <see cref="MaxSheets"/> sheets.</summary>
    public static string TooMany(int before, int added) =>
        new StringBuilder("adds new enemy types that take ").Append(added.ToString(CultureInfo.InvariantCulture)).Append(" sheet(s), and the mods before it ")
            .Append(before.ToString(CultureInfo.InvariantCulture)).Append(": the played mods' new types may take ")
            .Append(MaxSheets.ToString(CultureInfo.InvariantCulture)).Append(" sheets in all (a type takes one per variant of its base's kind)").ToString();

    // the enemies' file
    private const string GameFile = "DARKLAND.ENM";
}
