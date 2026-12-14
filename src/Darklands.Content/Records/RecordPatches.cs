using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Darklands.Content.Records;

/// <summary>One field of one record set to a value by a mod (the only operation of a mod's record files: "set a field").</summary>
/// <param name="Kind">The kind's word ("item").</param>
/// <param name="Index">The record's number in the game's file.</param>
/// <param name="Field">The field's readable name ("value").</param>
/// <param name="Value">The value the field takes.</param>
public sealed record RecordPatch(string Kind, int Index, string Field, long Value)
{
    /// <summary>
    /// For an enemy type: the one variant of its kind the change is made on (1 the first, as the band's quality picks it); null: every
    /// variant (every other kind has none). A record's "variant" key sets it for all the record's fields.
    /// </summary>
    public int? Variant { get; init; }

    /// <summary>The record's id ("item:42").</summary>
    public string Id => $"{Kind}:{Index}";

    public override string ToString() => $"{Id}{(Variant is { } v ? $" variant {v.ToString(CultureInfo.InvariantCulture)}" : "")} {Field} = {Value.ToString(CultureInfo.InvariantCulture)}";
}

/// <summary>A problem the check found in a mod's record files: the file, where in it (a record and field, or empty), and what is wrong, in words.</summary>
public sealed record RecordFinding(string File, string Where, string Message)
{
    public override string ToString() => Where.Length > 0 ? $"{File}: {Where}: {Message}" : $"{File}: {Message}";
}

/// <summary>The record changes of one played mod, in its load order (its marks for the saved game: id, name, version).</summary>
public sealed record ModRecords(string ModId, string ModName, string ModVersion, IReadOnlyList<RecordPatch> Patches)
{
    /// <summary>The items the mod adds (release 1.3 step R5), in its file's order; none for most mods.</summary>
    public IReadOnlyList<NewItem> NewItems { get; init; } = [];

    /// <summary>The enemy types the mod adds (release 1.3 step R5a), in its file's order; none for most mods.</summary>
    public IReadOnlyList<NewEnemy> NewEnemies { get; init; } = [];

    /// <summary>The saints the mod adds (release 1.3 step R5b), in its file's order; none for most mods.</summary>
    public IReadOnlyList<NewSaint> NewSaints { get; init; } = [];

    /// <summary>
    /// The potions the mod adds (release 1.3 step R5c), in its file's order; none for most mods. Each is also one of the mod's new
    /// items, after those of <see cref="NewItems"/> (<see cref="ItemsAdded"/>).
    /// </summary>
    public IReadOnlyList<NewPotion> NewPotions { get; init; } = [];

    /// <summary>Every item the mod adds, in their numbers' order: its new items, then its new potions as items.</summary>
    public IEnumerable<NewItem> ItemsAdded => NewItems.Concat(NewPotions.Select(p => p.AsItem));

    /// <summary>The mod changes or adds records (a mod with neither leaves the data layer as the files hold it).</summary>
    public bool ChangesRecords => Patches.Count > 0 || NewItems.Count > 0 || NewEnemies.Count > 0 || NewSaints.Count > 0 || NewPotions.Count > 0;

    /// <summary>The kinds the mod changes or adds to, in the catalogue's order ("item", "city"): what a saved game's companion file records.</summary>
    public IReadOnlyList<string> Kinds => [.. RecordCatalogue.Kinds.Select(k => k.Word)
        .Where(w => Patches.Any(p => p.Kind == w) || w == "item" && (NewItems.Count > 0 || NewPotions.Count > 0) || w == "enemy" && NewEnemies.Count > 0
            || w == "saint" && NewSaints.Count > 0 || w == "formula" && NewPotions.Count > 0)];
}

/// <summary>What a mod's record files hold once read and checked: its changes to the game's records, its new items, and the problems.</summary>
/// <param name="Patches">Every change that is sound.</param>
/// <param name="Findings">A finding for every problem (a mod with any is not played).</param>
/// <param name="NewItems">The items it adds, in file order (release 1.3 step R5).</param>
public sealed record RecordFiles(IReadOnlyList<RecordPatch> Patches, IReadOnlyList<RecordFinding> Findings, IReadOnlyList<NewItem> NewItems)
{
    /// <summary>The enemy types it adds, in file order (release 1.3 step R5a).</summary>
    public IReadOnlyList<NewEnemy> NewEnemies { get; init; } = [];

    /// <summary>The saints it adds, in file order (release 1.3 step R5b).</summary>
    public IReadOnlyList<NewSaint> NewSaints { get; init; } = [];

    /// <summary>The potions it adds, with their formulae, in file order (release 1.3 step R5c).</summary>
    public IReadOnlyList<NewPotion> NewPotions { get; init; } = [];

    /// <summary>The changes and the findings (most readers have no new item to look at).</summary>
    public void Deconstruct(out IReadOnlyList<RecordPatch> patches, out IReadOnlyList<RecordFinding> findings)
    {
        patches = Patches;
        findings = Findings;
    }
}

/// <summary>
/// A mod's record files (docs/modding/RECORDS.md, docs/modding/DATA-MODS.md "Changing the game's records"): <c>records/items.json</c>,
/// <c>records/cities.json</c>, <c>records/enemies.json</c>, <c>records/formulae.json</c> and <c>records/saints.json</c> in the mod's folder. Each holds one object per record it changes, named by
/// the record's id, with the fields it sets:
/// <code>{ "item:42": { "value": 120, "weight": 3 }, "item:43": { "rarity": 5 } }</code>
/// An enemy type's record changes the sheets of the kind it fights with: every variant, or one with <c>"variant": n</c>
/// (<c>{ "enemy:7": { "variant": 3, "attributeStrength": 30 } }</c>).
/// The mod's items.json may also add new items, named by ids of the mod's own (release 1.3 step R5, <see cref="NewItem"/>):
/// <c>{ "wayside-shrine:pilgrim-badge": { "standIn": "item:60", "name": "Pilgrim's badge" } }</c>; its enemies.json new enemy types
/// (release 1.3 step R5a, <see cref="NewEnemy"/>): <c>{ "wayside-shrine:road-robbers": { "base": "enemy:7", "name": "Road robber" } }</c>;
/// its saints.json new saints (release 1.3 step R5b, <see cref="NewSaint"/>): <c>{ "wayside-shrine:travellers-patron": { "base": "saint:81", "name": "…" } }</c>;
/// its formulae.json new potions with their three formulae (release 1.3 step R5c, <see cref="NewPotion"/>):
/// <c>{ "wayside-shrine:pilgrims-draught": { "base": "item:115", "name": "…", "grades": [ { "mysticNumber": 40, … }, { … }, { … } ] } }</c>.
/// The format is provisional until the mod spec's review closes (design note, question 10). Comments and trailing commas are
/// allowed, as in mod.json.
/// </summary>
public static class RecordPatchFiles
{
    /// <summary>The folder of a mod that holds its record files.</summary>
    public const string Folder = "records";

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The kinds a mod may change in this version, with their files.</summary>
    public static IEnumerable<RecordKind> PatchableKinds => RecordCatalogue.Kinds.Where(k => k.CanPatch);

    /// <summary>The path of a kind's file in a mod's folder.</summary>
    public static string PathOf(string modFolder, RecordKind kind) => Path.Combine(modFolder, Folder, kind.File!.PatchFile);

    /// <summary>The name a finding gives a kind's file ("records/items.json").</summary>
    private static string Shown(string file) => Folder + "/" + file;

    /// <summary>
    /// Reads and checks a mod's record files against the game's records (<paramref name="game"/>: the layer without mods): every
    /// change that is sound, every new item, and a finding for every problem. A mod with any finding is not played (it is played whole
    /// or not at all), so the caller decides what to do with the patches. No records folder: nothing, and no finding. Never throws for
    /// a bad file. <paramref name="modId"/> is the mod's id, which its new items' ids start with (by default the folder's name).
    /// </summary>
    public static RecordFiles Read(string modFolder, GameData game, string? modId = null)
    {
        var patches = new List<RecordPatch>();
        var findings = new List<RecordFinding>();
        var newItems = new List<NewItem>();
        var newEnemies = new List<NewEnemy>();
        var newSaints = new List<NewSaint>();
        var newPotions = new List<NewPotion>();
        var folder = Path.Combine(modFolder, Folder);
        if (!Directory.Exists(folder))
        {
            return new(patches, findings, newItems);
        }
        modId ??= Path.GetFileName(Path.TrimEndingDirectorySeparator(modFolder));
        var known = PatchableKinds.ToDictionary(k => k.File!.PatchFile, StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(folder).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(path);
            if (!known.TryGetValue(name, out var kind))
            {
                findings.Add(new RecordFinding(Shown(name), "",
                    $"no kind of record is changed by this file in this version (the record files are {string.Join(", ", known.Keys.SkipLast(1))} and {known.Keys.Last()})"));
                continue;
            }
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                findings.Add(new RecordFinding(Shown(name), "", "cannot be read: " + e.Message));
                continue;
            }
            ReadKind(Shown(name), text, kind, game, patches, findings, modId, newItems, newEnemies, newSaints, newPotions);
        }
        return new(patches, findings, newItems) { NewEnemies = newEnemies, NewSaints = newSaints, NewPotions = newPotions };
    }

    /// <summary>
    /// Reads one kind's file: its records and fields, each checked (the id exists, the field may be changed, the value is in range). In
    /// the items' file, a record named by an id of the mod's own (<paramref name="modId"/>) is a new item, read into <paramref name="newItems"/>;
    /// in the enemies' file, a new enemy type, read into <paramref name="newEnemies"/>; in the saints' file, a new saint, read into
    /// <paramref name="newSaints"/>; in the formulae's file, a new potion with its formulae, read into <paramref name="newPotions"/>.
    /// </summary>
    internal static void ReadKind(string file, string text, RecordKind kind, GameData game, List<RecordPatch> patches, List<RecordFinding> findings,
        string? modId = null, List<NewItem>? newItems = null, List<NewEnemy>? newEnemies = null, List<NewSaint>? newSaints = null,
        List<NewPotion>? newPotions = null)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, Options);
        }
        catch (JsonException e)
        {
            findings.Add(new RecordFinding(file, "", "is not readable JSON: " + e.Message));
            return;
        }
        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                findings.Add(new RecordFinding(file, "", "must be an object: { \"" + kind.Word + ":0\": { … }, … }"));
                return;
            }
            var count = kind.File!.Count(game.FileBytes(kind.File.GameFile));
            var seen = new HashSet<int>();
            var newIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in document.RootElement.EnumerateObject())
            {
                // a new item (release 1.3 step R5): an id of the mod's own in the items' file
                if (kind.Word == "item" && modId is not null && newItems is not null && Records.NewItems.IsNewId(record.Name)
                    && RecordCatalogue.Kind(record.Name[..record.Name.IndexOf(':', StringComparison.Ordinal)]) is null)
                {
                    if (!newIds.Add(record.Name))
                    {
                        findings.Add(new RecordFinding(file, record.Name, "is named twice in this file; name each new item once, with all its fields"));
                    }
                    else if (Records.NewItems.Read(record, modId, file, findings) is { } item)
                    {
                        newItems.Add(item);
                    }
                    continue;
                }
                // a new enemy type (release 1.3 step R5a): an id of the mod's own in the enemies' file
                if (kind.Word == "enemy" && modId is not null && newEnemies is not null && Records.NewItems.IsNewId(record.Name)
                    && RecordCatalogue.Kind(record.Name[..record.Name.IndexOf(':', StringComparison.Ordinal)]) is null)
                {
                    if (!newIds.Add(record.Name))
                    {
                        findings.Add(new RecordFinding(file, record.Name, "is named twice in this file; name each new enemy type once, with all its fields"));
                    }
                    else if (Records.NewEnemies.Read(record, modId, file, game, findings) is { } enemy)
                    {
                        newEnemies.Add(enemy);
                    }
                    continue;
                }
                // a new saint (release 1.3 step R5b): an id of the mod's own in the saints' file
                if (kind.Word == "saint" && modId is not null && newSaints is not null && Records.NewItems.IsNewId(record.Name)
                    && RecordCatalogue.Kind(record.Name[..record.Name.IndexOf(':', StringComparison.Ordinal)]) is null)
                {
                    if (!newIds.Add(record.Name))
                    {
                        findings.Add(new RecordFinding(file, record.Name, "is named twice in this file; name each new saint once, with all its fields"));
                    }
                    else if (Records.NewSaints.Read(record, modId, file, game, findings) is { } saint)
                    {
                        newSaints.Add(saint);
                    }
                    continue;
                }
                // a new potion (release 1.3 step R5c): an id of the mod's own in the formulae's file
                if (kind.Word == "formula" && modId is not null && newPotions is not null && Records.NewItems.IsNewId(record.Name)
                    && RecordCatalogue.Kind(record.Name[..record.Name.IndexOf(':', StringComparison.Ordinal)]) is null)
                {
                    if (!newIds.Add(record.Name))
                    {
                        findings.Add(new RecordFinding(file, record.Name, "is named twice in this file; name each new potion once, with all its fields"));
                    }
                    else if (Records.NewPotions.Read(record, modId, file, game, findings) is { } potion)
                    {
                        newPotions.Add(potion);
                    }
                    continue;
                }
                if (RecordIndex(record.Name, kind, count, file, findings) is not { } index)
                {
                    continue;
                }
                if (!seen.Add(index))
                {
                    findings.Add(new RecordFinding(file, record.Name, "is named twice in this file; name each record once, with all the fields it sets"));
                    continue;
                }
                if (record.Value.ValueKind != JsonValueKind.Object)
                {
                    findings.Add(new RecordFinding(file, record.Name, "must be an object of the fields it sets: { \"value\": 120 }"));
                    continue;
                }
                // an enemy type's record may name the one variant of its kind it changes ("variant": n); without it, every variant
                int? variant = null;
                if (record.Value.TryGetProperty(VariantKey, out var named))
                {
                    if (Variant(kind, game, index, named, out var problem) is { } v)
                    {
                        variant = v;
                    }
                    else
                    {
                        findings.Add(new RecordFinding(file, $"{record.Name} {VariantKey}", problem!));
                        continue;
                    }
                }
                var first = patches.Count;
                foreach (var field in record.Value.EnumerateObject().Where(f => f.Name != VariantKey))
                {
                    if (FieldValue(kind, field, game, out var problem) is { } value)
                    {
                        patches.Add(new RecordPatch(kind.Word, index, field.Name, value) { Variant = variant });
                    }
                    else
                    {
                        findings.Add(new RecordFinding(file, $"{record.Name} {field.Name}", problem!));
                    }
                }
                // fields that must agree (a formula's ingredient slots, a saint's favor limits): the record as the mod leaves it
                if (kind.File.Whole is { } whole && patches.Count > first)
                {
                    foreach (var (field, message) in WholeProblems(kind, game, index, patches.GetRange(first, patches.Count - first), whole))
                    {
                        findings.Add(new RecordFinding(file, $"{record.Name} {field}", message));
                    }
                }
                // rules of the record in the game (a place: which place it is, the map under it; release 1.3 R6)
                if (kind.File.Check is { } check && patches.Count > first)
                {
                    var changes = patches.GetRange(first, patches.Count - first);
                    var changed = changes.Select(c => c.Field).ToList();
                    foreach (var (field, message) in WholeProblems(kind, game, index, changes, read => check(game, index, changed, read)))
                    {
                        findings.Add(new RecordFinding(file, $"{record.Name} {field}", message));
                    }
                }
            }
        }
    }

    // the record a key names ("item:42"), or null with a finding: another kind, a new record of a kind that cannot have them yet, a number out of range
    private static int? RecordIndex(string key, RecordKind kind, int count, string file, List<RecordFinding> findings)
    {
        var colon = key.IndexOf(':', StringComparison.Ordinal);
        var word = colon < 0 ? "" : key[..colon];
        var number = colon < 0 ? "" : key[(colon + 1)..];
        if (word != kind.Word)
        {
            var other = RecordCatalogue.Kind(word);
            findings.Add(new RecordFinding(file, key, other is null
                ? colon < 0 ? $"is not a record id; an id is the kind and the number, as \"{kind.Word}:42\""
                    : kind.Word == "item" ? $"a new item is named by an id of the mod's own, its id then a name, as \"<mod>:pilgrim-badge\""
                    : kind.Word == "enemy" ? $"a new enemy type is named by an id of the mod's own, its id then a name, as \"<mod>:road-robbers\""
                    : kind.Word == "saint" ? $"a new saint is named by an id of the mod's own, its id then a name, as \"<mod>:travellers-patron\""
                    : kind.Word == "formula" ? $"a new potion, with its formulae, is named by an id of the mod's own, its id then a name, as \"<mod>:pilgrims-draught\""
                    : $"a new record (an id of the mod's own) cannot be added to {kind.Title.ToLowerInvariant()} yet: this version adds new items, enemy types, saints and potions only"
                : other.CanPatch ? $"is not {Article(kind.Title)}; it belongs in {Shown(other.File!.PatchFile)}"
                : $"is not {Article(kind.Title)}; a mod cannot change {other.Title.ToLowerInvariant()} in this version"));
            return null;
        }
        if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || number.Length > 1 && number[0] == '0')
        {
            findings.Add(new RecordFinding(file, key, $"the number after \"{kind.Word}:\" must be a record number, as \"{kind.Word}:42\""));
            return null;
        }
        if (index >= count)
        {
            findings.Add(new RecordFinding(file, key, $"the game has no such record: its {kind.Title.ToLowerInvariant()} are numbered 0 to {count - 1}"));
            return null;
        }
        return index;
    }

    /// <summary>
    /// The problems of record <paramref name="index"/> once <paramref name="changes"/> (one mod's, all of that record) are laid over the
    /// game's record: <paramref name="whole"/> reads each field from the changed copy, the game's value where the mod sets none.
    /// </summary>
    private static IEnumerable<(string Field, string Message)> WholeProblems(RecordKind kind, GameData game, int index, IReadOnlyList<RecordPatch> changes,
        Func<Func<string, long>, IEnumerable<(string Field, string Message)>> whole)
    {
        var changed = RecordPatchLayers.Apply(game.FileBytes(kind.File!.GameFile), kind, changes);
        var record = changed.AsSpan(kind.File.Start(index), kind.File.RecordSize).ToArray();
        return whole(name => kind.Field(name)!.Spot!.Read(record)).ToList();
    }

    private static string Article(string title) => "one of the " + title.ToLowerInvariant();

    /// <summary>The key of an enemy type's record that names the one variant of its kind it changes.</summary>
    public const string VariantKey = "variant";

    // the variant a record names, or null with the problem: a kind without variants, not a number, or a variant its kind does not have
    private static int? Variant(RecordKind kind, GameData game, int index, JsonElement value, out string? problem)
    {
        problem = null;
        if (kind.File!.Sheets is null)
        {
            problem = $"the {kind.Title.ToLowerInvariant()} have no variants (only an enemy type's record names one)";
            return null;
        }
        var variants = kind.Variants(game, index);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var n) || n < 1 || n > variants)
        {
            problem = variants == 1 ? "this enemy's kind has one variant only: leave \"variant\" out"
                : $"must be a variant of this enemy's kind: 1 to {variants} (the band's quality picks it; leave it out for every variant)";
            return null;
        }
        return n;
    }

    // a field's value, or null with the problem: no such field, a field no mod may change, a value of the wrong type or out of range
    // (a new enemy type's fields are read the same way, NewEnemies.Read)
    internal static long? FieldValue(RecordKind kind, JsonProperty field, GameData game, out string? problem)
    {
        problem = null;
        if (kind.Field(field.Name) is not { } known)
        {
            problem = $"the {kind.Title.ToLowerInvariant()} have no field \"{field.Name}\" (the fields are listed in docs/modding/RECORDS.md)";
            return null;
        }
        if (known.Spot is not { } spot)
        {
            problem = known.Effect switch
            {
                FieldEffect.Text => "is words: a language pack changes it, not a data mod",
                FieldEffect.Unknown => "what the game does with this field is not known yet, so no mod may change it",
                _ => "cannot be changed by a mod in this version",
            };
            return null;
        }
        long value;
        if (field.Value.ValueKind == JsonValueKind.Number && field.Value.TryGetInt64(out var number))
        {
            value = number;
        }
        else if (field.Value.ValueKind == JsonValueKind.String && field.Value.GetString() is { } hex
            && hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(hex[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits))
        {
            value = bits;
        }
        else
        {
            problem = spot.Bits ? "must be a whole number, or bits written as \"0x…\"" : "must be a whole number";
            return null;
        }
        if (value < spot.Min || value > spot.Max)
        {
            problem = $"is {value.ToString(CultureInfo.InvariantCulture)}; it must be from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}";
            return null;
        }
        if (spot.IsItem && value >= 0 && ItemProblem(game, (int)value) is { } item)
        {
            problem = item;
            return null;
        }
        return value;
    }

    /// <summary>
    /// Why item <paramref name="code"/> cannot go on an enemy's sheet, or null: the item must exist, and its type must fit the sheet's
    /// type byte (0 to 127), which the change writes beside the item's number.
    /// </summary>
    public static string? ItemProblem(GameData game, int code)
    {
        var items = game.World.Items.Items;
        if (code >= items.Count)
        {
            return $"the game has no item {code.ToString(CultureInfo.InvariantCulture)}: its items are numbered 0 to {items.Count - 1}";
        }
        var type = items[code].Type;
        return type > 127
            ? $"item {code.ToString(CultureInfo.InvariantCulture)}'s type is {type.ToString(CultureInfo.InvariantCulture)}, more than an enemy's sheet can hold (0 to 127)"
            : null;
    }

    /// <summary>
    /// Writes a kind's changes into the mod's file for it, in record order and the catalogue's field order, so the file reads the
    /// same way each time; the items' file then lists the mod's new items (<paramref name="newItems"/>), in their order. Nothing of that
    /// kind: an existing file is emptied ({}), and none is made.
    /// </summary>
    public static void Write(string modFolder, RecordKind kind, IEnumerable<RecordPatch> patches, IReadOnlyList<NewItem>? newItems = null,
        IReadOnlyList<NewEnemy>? newEnemies = null, IReadOnlyList<NewSaint>? newSaints = null, IReadOnlyList<NewPotion>? newPotions = null)
    {
        var path = PathOf(modFolder, kind);
        var mine = patches.Where(p => p.Kind == kind.Word).ToList();
        var added = kind.Word == "item" ? newItems ?? [] : [];
        var enemies = kind.Word == "enemy" ? newEnemies ?? [] : [];
        var saints = kind.Word == "saint" ? newSaints ?? [] : [];
        var potions = kind.Word == "formula" ? newPotions ?? [] : [];
        if (mine.Count == 0 && added.Count == 0 && enemies.Count == 0 && saints.Count == 0 && potions.Count == 0 && !File.Exists(path))
        {
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Text(kind, mine, added, enemies, saints, potions));
    }

    /// <summary>A kind's file as <see cref="Write"/> writes it.</summary>
    public static string Text(RecordKind kind, IEnumerable<RecordPatch> patches, IReadOnlyList<NewItem>? newItems = null,
        IReadOnlyList<NewEnemy>? newEnemies = null, IReadOnlyList<NewSaint>? newSaints = null, IReadOnlyList<NewPotion>? newPotions = null)
    {
        newItems ??= [];
        newEnemies ??= [];
        newSaints ??= [];
        newPotions ??= [];
        var order = kind.Fields.Select((f, i) => (f.Name, i)).ToDictionary(x => x.Name, x => x.i);
        var text = new StringBuilder();
        text.Append("// ").Append(kind.Title).Append(" this mod changes: \"").Append(kind.Word)
            .Append(":<number>\": { \"<field>\": <value> } (docs/modding/RECORDS.md). The format is provisional.\n{");
        var records = patches.GroupBy(p => p.Index).OrderBy(g => g.Key).ToList();
        for (var r = 0; r < records.Count; r++)
        {
            var fields = records[r].OrderBy(p => order[p.Field]).ToList();
            text.Append(r == 0 ? "\n" : ",\n").Append("  \"").Append(kind.Word).Append(':').Append(records[r].Key.ToString(CultureInfo.InvariantCulture)).Append("\": { ");
            // the variant first, when the record changes one variant of an enemy's kind
            if (fields[0].Variant is { } variant)
            {
                text.Append('"').Append(VariantKey).Append("\": ").Append(variant.ToString(CultureInfo.InvariantCulture)).Append(", ");
            }
            text.Append(string.Join(", ", fields.Select(p =>
            {
                var spot = kind.Field(p.Field)!.Spot!;
                return $"\"{p.Field}\": {(spot.Bits ? "\"" + spot.Show(p.Value) + "\"" : spot.Show(p.Value))}";
            })));
            text.Append(" }");
        }
        for (var i = 0; i < newItems.Count; i++)
        {
            text.Append(records.Count + i == 0 ? "\n" : ",\n").Append("  ").Append(Records.NewItems.Text(newItems[i]));
        }
        for (var i = 0; i < newEnemies.Count; i++)
        {
            text.Append(records.Count + newItems.Count + i == 0 ? "\n" : ",\n").Append("  ").Append(Records.NewEnemies.Text(newEnemies[i]));
        }
        for (var i = 0; i < newSaints.Count; i++)
        {
            text.Append(records.Count + newItems.Count + newEnemies.Count + i == 0 ? "\n" : ",\n").Append("  ").Append(Records.NewSaints.Text(newSaints[i]));
        }
        var before = records.Count + newItems.Count + newEnemies.Count + newSaints.Count;
        for (var i = 0; i < newPotions.Count; i++)
        {
            text.Append(before + i == 0 ? "\n" : ",\n").Append("  ").Append(Records.NewPotions.Text(newPotions[i]));
        }
        return text.Append(before + newPotions.Count > 0 ? "\n}\n" : "}\n").ToString();
    }
}

/// <summary>How the played mods' changes are laid over the game's records (the data layer, <see cref="GameData"/>).</summary>
public static class RecordPatchLayers
{
    /// <summary>
    /// The value each changed field takes when the mods are laid in load order: a later mod's value wins, with a line in the log. The
    /// mod loader lets two mods set the same field only when the later names the earlier in its loadAfter or requires (mod spec §6.2,
    /// D4: ModSet leaves it out otherwise). Different fields of one record from two mods both apply.
    /// </summary>
    public static IReadOnlyList<RecordPatch> Resolve(IReadOnlyList<ModRecords> mods, Action<string>? log = null)
    {
        var final = new Dictionary<(string, int, int?, string), (RecordPatch Patch, string Mod)>();
        foreach (var mod in mods)
        {
            foreach (var patch in mod.Patches)
            {
                var key = (patch.Kind, patch.Index, patch.Variant, patch.Field);
                if (final.TryGetValue(key, out var earlier) && earlier.Mod != mod.ModId)
                {
                    log?.Invoke($"{patch.Id} {patch.Field}: mod {mod.ModId} sets {patch.Value.ToString(CultureInfo.InvariantCulture)} over mod {earlier.Mod}'s "
                        + $"{earlier.Patch.Value.ToString(CultureInfo.InvariantCulture)} (it is played after it and says so)");
                }
                final[key] = (patch, mod.ModId);
            }
        }
        return [.. final.Values.Select(v => v.Patch)];
    }

    /// <summary>
    /// A copy of a game file with the changes of its kind written into its records (the file itself is never written). An enemy type's
    /// change goes into its kind's sheets (every variant, or the one it names); an item's number on a sheet takes the item's type with
    /// it, from <paramref name="itemType"/> (the layer's items).
    /// </summary>
    public static byte[] Apply(byte[] file, RecordKind kind, IEnumerable<RecordPatch> patches, Func<int, int>? itemType = null)
    {
        var copy = (byte[])file.Clone();
        foreach (var patch in patches.Where(p => p.Kind == kind.Word))
        {
            var spot = kind.Field(patch.Field)!.Spot!;
            // the sheets are found in the game's own bytes: no change moves a type to another kind
            var targets = kind.File!.Targets(file, patch.Index);
            foreach (var (start, n) in targets.Select((t, i) => (t, i + 1)))
            {
                if (patch.Variant is { } only && only != n)
                {
                    continue;
                }
                var record = copy.AsSpan(start, kind.File.Sheets is null ? kind.File.RecordSize : copy.Length - start);
                spot.Write(record, patch.Value);
                if (spot.ItemTypeAt is { } typeAt)
                {
                    record[typeAt] = patch.Value < 0 ? (byte)0xFF
                        : (byte)(itemType ?? throw new InvalidOperationException("an item's number needs the items' types"))((int)patch.Value);
                }
            }
        }
        return copy;
    }
}
