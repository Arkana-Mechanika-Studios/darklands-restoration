using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// A mod being made on the Records page (release 1.3 step 2, beta): its folder, its mod.json, and the record fields it sets. The
/// page edits the values here; <see cref="Save"/> writes them into the mod's records/items.json, records/cities.json and
/// records/enemies.json, in the form the game reads (RecordPatchFiles). An enemy type's record changes every variant of its kind's
/// sheets, or the one it names (<see cref="Variant"/>). The mod's new items (release 1.3 R5: a game item, its stand-in, under the mod's
/// own name and fields) are kept beside the fields and written into the same items.json. It never writes into the game folder and never
/// copies a game file into the mod.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the fields the mod sets: (kind, record, field) → value
    private readonly Dictionary<(string Kind, int Index, string Field), long> _values = [];

    // the one variant an enemy type's record changes (absent: every variant of its kind)
    private readonly Dictionary<(string Kind, int Index), int> _variants = [];

    // the items the mod adds (release 1.3 R5), in its file's order
    private readonly List<NewItem> _newItems = [];

    private RecordsProject(string folder, GameData game)
    {
        Folder = folder;
        Game = game.Original;
    }

    /// <summary>The mod's folder (its name is the mod's id).</summary>
    public string Folder { get; }

    /// <summary>The mod's id: its folder's name.</summary>
    public string Id => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));

    /// <summary>The game's records without mods: the values a field goes back to.</summary>
    public GameData Game { get; }

    /// <summary>The mod's name and version as its mod.json says them (the id when it has no name).</summary>
    public (string Name, string Version, string Description) About
    {
        get
        {
            var mod = ModFolder.From(ModFolders.Read(Folder));
            return (mod.Source.Name, mod.Source.Version, mod.Description);
        }
    }

    /// <summary>
    /// What Check and Pack note about the mod's own words while they are a new mod's placeholders (they do not stop the mod): a
    /// description still the placeholder or empty, and no author. The packed README.txt begins with the description.
    /// </summary>
    public IReadOnlyList<string> AboutNotes()
    {
        var about = ModManifestAbout.Read(Folder);
        var notes = new List<string>();
        if (about.Description.Trim().Length == 0 || about.Description.Trim() == ModManifestAbout.PlaceholderDescription)
        {
            notes.Add("the mod's description is still to be written (About, on the toolbar): the packed README.txt begins with it");
        }
        if (about.Authors.Count == 0)
        {
            notes.Add("the mod names no author (About, on the toolbar)");
        }
        return notes;
    }

    /// <summary>Changes not written to the mod's files yet.</summary>
    public bool Dirty { get; private set; }

    /// <summary>What the mod's record files held when they were opened and could not be read (they are kept until saved over).</summary>
    public IReadOnlyList<RecordFinding> OpenFindings { get; private set; } = [];

    /// <summary>Opens a mod folder (one with a mod.json): the fields its record files set (those the check accepts).</summary>
    public static RecordsProject Open(string folder, GameData game)
    {
        var project = new RecordsProject(Path.GetFullPath(folder), game);
        var files = RecordPatchFiles.Read(project.Folder, project.Game, project.Id);
        project._newItems.AddRange(files.NewItems);
        project._newEnemies.AddRange(files.NewEnemies);
        project._newSaints.AddRange(files.NewSaints);
        project._newPotions.AddRange(files.NewPotions);
        foreach (var patch in files.Patches)
        {
            project._values[(patch.Kind, patch.Index, patch.Field)] = patch.Value;
            if (patch.Variant is { } variant)
            {
                project._variants[(patch.Kind, patch.Index)] = variant;
            }
        }
        project.OpenFindings = files.Findings;
        return project;
    }

    /// <summary>
    /// Makes a new mod in <paramref name="folder"/> (made if missing; an existing one must be empty: <see cref="NewFolderProblem"/>):
    /// a spec-1 mod.json (mod spec §3.1, release 1.3 L1) with its id (the folder's name, which must be one: 3 to 40 lowercase letters,
    /// digits or '-'), its name, version 1.0.0, a description to fill in (<see cref="ModManifestAbout.PlaceholderDescription"/>), no
    /// author or licence yet (the page's About sets them), the program versions it runs on (from 1.3 to before 2.0) and its
    /// kind, records (the pages that add pictures, sounds or cards add their kinds when they do). The file is written with readable
    /// characters (">=1.3.0 &lt;2.0.0", not "\u003E=1.3.0 \u003C2.0.0").
    /// </summary>
    public static RecordsProject Create(string folder, string name, GameData game)
    {
        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        if (!ModInfo.IsValidId(id))
        {
            throw new IOException($"\"{id}\" cannot be a mod's id, and a mod's folder is named as its id: choose a folder named with 3 to 40 lowercase letters, digits or '-' (as wayside-shrine)");
        }
        if (NewFolderProblem(folder) is { } problem)
        {
            throw new IOException(problem);
        }
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, ModFolders.ManifestName);
        var json = new JsonObject
        {
            ["spec"] = ModInfo.LatestSpec,
            ["id"] = id,
            ["name"] = string.IsNullOrWhiteSpace(name) ? id : name.Trim(),
            ["version"] = "1.0.0",
            ["description"] = ModManifestAbout.PlaceholderDescription,
            ["authors"] = new JsonArray(),
            ["licence"] = "",
            ["engine"] = $">={ModOrder.FirstSpec1Release} <2.0.0",
            ["kinds"] = new JsonArray("records"),
        };
        File.WriteAllText(manifest, json.ToJsonString(ModManifestAbout.Written) + "\n");
        return Open(folder, game);
    }

    /// <summary>
    /// Why a new mod cannot be made in <paramref name="folder"/>, in words, or null: it may not exist yet or be empty. A folder that
    /// holds a mod.json is a mod already; one whose folders hold mod.json files is a folder of mods (the game's mods folder itself,
    /// whose mod.json would sit beside the other mods: rough spot 2 of the 1.3 dry run); any other file means the folder is someone's.
    /// </summary>
    public static string? NewFolderProblem(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }
        if (File.Exists(Path.Combine(folder, ModFolders.ManifestName)))
        {
            return $"{folder} already holds a mod: open it with Open mod… instead";
        }
        if (Directory.EnumerateDirectories(folder).Any(d => File.Exists(Path.Combine(d, ModFolders.ManifestName))))
        {
            return $"{folder} holds mods (it is a mods folder): a new mod goes in a folder of its own inside it";
        }
        if (Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return $"{folder} is not empty: a new mod needs a new or empty folder";
        }
        return null;
    }

    /// <summary>The value the mod gives a field, or null when it leaves the game's.</summary>
    public long? Value(RecordKind kind, int index, RecordField field) =>
        _values.TryGetValue((kind.Word, index, field.Name), out var value) ? value : null;

    /// <summary>The game's own value of a field (read from the player's files): for an enemy, on the variant the record changes (the first for every variant).</summary>
    public long GameValue(RecordKind kind, int index, RecordField field) => kind.Read(Game, index, field, Variant(kind, index));

    /// <summary>The one variant of an enemy's kind the record changes (1 the first), or null: every variant (and every other kind).</summary>
    public int? Variant(RecordKind kind, int index) => _variants.TryGetValue((kind.Word, index), out var v) ? v : null;

    /// <summary>
    /// Makes an enemy type's record change one variant of its kind (1..its variants), or every variant (null). The values set stay,
    /// now made on that variant; one equal to the game's value there is left out. Refused, with the reason, for a variant the kind lacks.
    /// </summary>
    public string? SetVariant(RecordKind kind, int index, int? variant)
    {
        if (variant is { } v && (kind.File?.Sheets is null || v < 1 || v > kind.Variants(Game, index)))
        {
            return kind.File?.Sheets is null ? $"the {kind.Title.ToLowerInvariant()} have no variants" : $"this enemy's kind has variants 1 to {kind.Variants(Game, index)}";
        }
        if (Variant(kind, index) == variant)
        {
            return null;
        }
        if (variant is { } chosen)
        {
            _variants[(kind.Word, index)] = chosen;
        }
        else
        {
            _variants.Remove((kind.Word, index));
        }
        foreach (var key in _values.Keys.Where(k => k.Kind == kind.Word && k.Index == index).ToList())
        {
            if (_values[key] == GameValue(kind, index, kind.Field(key.Field)!))
            {
                _values.Remove(key);
            }
        }
        Dirty = true;
        return null;
    }

    /// <summary>
    /// Sets a field to <paramref name="value"/>, or back to the game's value (null, or the game's own value: the mod then leaves
    /// the field out). A value out of the field's range is refused with the reason.
    /// </summary>
    public string? Set(RecordKind kind, int index, RecordField field, long? value)
    {
        var spot = field.Spot ?? throw new InvalidOperationException($"{field.Name} cannot be changed by a mod");
        if (value is { } v && (v < spot.Min || v > spot.Max))
        {
            return $"{field.Label} must be from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}";
        }
        // an item on an enemy's sheet: one the game has, whose type the sheet can hold
        if (spot.IsItem && value is { } item && item >= 0 && RecordPatchFiles.ItemProblem(Game, (int)item) is { } problem)
        {
            return $"{field.Label}: {problem}";
        }
        var key = (kind.Word, index, field.Name);
        var before = _values.TryGetValue(key, out var old) ? old : (long?)null;
        if (value is null || value == GameValue(kind, index, field))
        {
            _values.Remove(key);
        }
        else
        {
            _values[key] = value.Value;
        }
        var after = _values.TryGetValue(key, out var now) ? now : (long?)null;
        Dirty |= before != after;
        return null;
    }

    /// <summary>
    /// The game's records with the mod's changes laid over them, as the game will read them (the page's view of an enemy's sheet as
    /// the battle's information screen shows it). Not saved first: the values the page holds.
    /// </summary>
    public GameData Layered => GameData.With(Game.Files, [new ModRecords(Id, About.Name, About.Version, Patches) { NewItems = _newItems, NewEnemies = _newEnemies, NewSaints = _newSaints, NewPotions = _newPotions }]);

    /// <summary>True when the mod sets any field of the record.</summary>
    public bool Changes(RecordKind kind, int index) => _values.Keys.Any(k => k.Kind == kind.Word && k.Index == index);

    /// <summary>
    /// A bulk change (design note, question 4): each record's field becomes its game value changed by <paramref name="percent"/>
    /// (rounded to a whole number, kept within the field's range). The file gets the resulting values, one per record. Returns
    /// how many records it changed.
    /// </summary>
    public int ChangeBy(RecordKind kind, IEnumerable<int> records, RecordField field, double percent)
    {
        var spot = field.Spot!;
        var changed = 0;
        foreach (var index in records)
        {
            var game = GameValue(kind, index, field);
            var value = Math.Clamp((long)Math.Round(game * (1 + percent / 100), MidpointRounding.AwayFromZero), spot.Min, spot.Max);
            var before = Value(kind, index, field);
            Set(kind, index, field, value);
            changed += Value(kind, index, field) != before ? 1 : 0;
        }
        return changed;
    }

    /// <summary>The changes as patches, in kind, record and field order.</summary>
    public IReadOnlyList<RecordPatch> Patches => [.. _values.Select(v => new RecordPatch(v.Key.Kind, v.Key.Index, v.Key.Field, v.Value) { Variant = Variant(RecordCatalogue.Kind(v.Key.Kind)!, v.Key.Index) })
        .OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.Index).ThenBy(p => p.Field, StringComparer.Ordinal)];

    /// <summary>The items the mod adds (release 1.3 R5), in its file's order: numbered 200 on in the game, in load order.</summary>
    public IReadOnlyList<NewItem> AddedItems => _newItems;

    /// <summary>
    /// Adds a new item standing in as game item <paramref name="standIn"/>, named <paramref name="name"/>; its id is the mod's id and
    /// the name in lower case with hyphens (<c>wayside-shrine:pilgrim-badge</c>), numbered when another has it. Returns the item, or
    /// why it was refused (the check's words): an item the game would not take is never added.
    /// </summary>
    public (NewItem? Item, string? Refused) AddNewItem(string name, int standIn)
    {
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "item-" + plain;
        }
        var local = plain;
        for (var n = 2; _newItems.Any(i => i.LocalName == local); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        var item = new NewItem($"{Id}:{local}", standIn, name);
        if (NewItems.Problems(item) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (_newItems.Count >= NewItems.MaxCount)
        {
            return (null, $"a mod adds {NewItems.MaxCount.ToString(CultureInfo.InvariantCulture)} new items at most");
        }
        _newItems.Add(item);
        Dirty = true;
        return (item, null);
    }

    /// <summary>
    /// Sets a field of new item <paramref name="id"/> to the text typed: the stand-in ("item:60" or 60), the name, the short name, a
    /// number for value, weight, quality and rarity, true or false for notTraded; empty: the stand-in's (for the stand-in and the name,
    /// which have none, refused). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewItem(string id, string field, string text)
    {
        var at = _newItems.FindIndex(i => i.Id == id);
        if (at < 0)
        {
            return $"the mod adds no item {id}";
        }
        var item = _newItems[at];
        text = text.Trim();
        var empty = text.Length == 0;
        int? Number() => empty ? null : Parse(text) is { } v && v is >= int.MinValue and <= int.MaxValue ? (int)v : throw new FormatException();
        NewItem changed;
        try
        {
            changed = field switch
            {
                NewItems.StandInField when !empty => item with { StandIn = (int)(Parse(text.StartsWith("item:", StringComparison.Ordinal) ? text[5..] : text) ?? throw new FormatException()) },
                NewItems.NameField when !empty => item with { Name = text },
                NewItems.ShortNameField => item with { ShortName = empty ? null : text },
                NewItems.ValueField => item with { Value = Number() },
                NewItems.WeightField => item with { Weight = Number() },
                NewItems.QualityField => item with { Quality = Number() },
                NewItems.RarityField => item with { Rarity = Number() },
                NewItems.NotTradedField => item with { NotTraded = empty ? null : bool.Parse(text) },
                NewItems.StandInField or NewItems.NameField => throw new ArgumentException($"a new item needs its {field}"),
                _ => throw new ArgumentException($"a new item has no field \"{field}\""),
            };
        }
        catch (FormatException)
        {
            return field == NewItems.NotTradedField ? "type true or false" : "type a whole number";
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewItems.Problems(changed) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newItems[at] = changed;
        Dirty = true;
        return null;
    }

    /// <summary>Takes new item <paramref name="id"/> out of the mod (saved games that hold it keep its stand-in). False: the mod has none.</summary>
    public bool RemoveNewItem(string id)
    {
        var removed = _newItems.RemoveAll(i => i.Id == id) > 0;
        Dirty |= removed;
        return removed;
    }

    /// <summary>Writes the changes into the mod's record files (one per kind; a kind it no longer changes gets an empty file if it had one).</summary>
    public void Save()
    {
        foreach (var kind in RecordPatchFiles.PatchableKinds)
        {
            RecordPatchFiles.Write(Folder, kind, Patches, _newItems, _newEnemies, _newSaints, _newPotions);
        }
        // a spec-1 mod.json names the kinds the mod now holds (records, once it changes one)
        ModManifestKinds.Sync(Folder);
        Dirty = false;
        OpenFindings = [];
    }

    /// <summary>True when the mod's record files on disk read back as exactly the fields the page holds (and read without a finding).</summary>
    public bool SavedFilesMatch()
    {
        var files = RecordPatchFiles.Read(Folder, Game, Id);
        var (patches, findings, newItems) = files;
        return findings.Count == 0 && patches.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.Index).ThenBy(p => p.Field, StringComparer.Ordinal)
            .SequenceEqual(Patches) && newItems.SequenceEqual(_newItems) && SameEnemies(files.NewEnemies, _newEnemies)
            && SameSaints(files.NewSaints, _newSaints) && SamePotions(files.NewPotions, _newPotions);
    }

    /// <summary>
    /// The game's own check of the mod as it is on disk (save first): its mod.json, its id (a kind word is reserved, as are the
    /// words of the record ids) and its record files, as the game reads them when it starts with the mod. Empty: the game plays it.
    /// </summary>
    public IReadOnlyList<RecordFinding> Check()
    {
        var findings = new List<RecordFinding>();
        var mod = ModFolder.From(ModFolders.Read(Folder));
        findings.AddRange(mod.Problems.Select(p => new RecordFinding(ModFolders.ManifestName, "", p.StartsWith(Id + ": ", StringComparison.Ordinal) ? p[(Id.Length + 2)..] : p)));
        if (RecordCatalogue.Kind(Id) is not null)
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, "", $"the folder's name \"{Id}\" is a kind of record, which no mod may take as its id; rename the folder"));
        }
        findings.AddRange(RecordPatchFiles.Read(Folder, Game, Id).Findings);
        // a card that names a new item the mod does not add (the game leaves such a mod out, unless another played mod adds it)
        foreach (var named in mod.NewItemsNamed.Where(n => ItemCodeAlone(n) is null))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named, "the cards name this new item, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new enemy type (release 1.3 R5a)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "enemy" && _newEnemies.All(e => e.Id != n.Id)))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new enemy type, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new saint (release 1.3 R5b)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "saint" && _newSaints.All(s => s.Id != n.Id)))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new saint, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        // and a new potion's formula (release 1.3 R5c)
        foreach (var named in mod.NewRecordsNamed.Where(n => n.Kind == "formula" && FormulaAlone(n.Id) is null))
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, named.Id, "the cards name this new potion, which the mod does not add: the game plays the mod only with a mod that adds it"));
        }
        if (findings.Count == 0 && mod.Cards.Count == 0 && _values.Count == 0 && _newItems.Count == 0 && _newEnemies.Count == 0 && _newSaints.Count == 0 && _newPotions.Count == 0)
        {
            findings.Add(new RecordFinding(ModFolders.ManifestName, "", "the mod has no cards and changes no record: the game would not play it"));
        }
        return findings;
    }

    /// <summary>
    /// What the game reads the mod as (mod spec §3.1, §8): its spec, the kinds it holds, gameplay or cosmetic, its content hash, and
    /// the warnings only its author needs (an older mod.json, a kind named with nothing behind it, files the game does not read).
    /// </summary>
    public (int Spec, IReadOnlyList<string> Kinds, string Class, string Hash, IReadOnlyList<string> Warnings) Describe()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Info.Spec, mod.Kinds, mod.IsGameplay ? "gameplay" : "cosmetic", ModLimits.ContentHash(Folder), mod.Warnings);
    }

    /// <summary>
    /// The check of the mod's own pictures and sounds (docs/MODS.md "Pictures", "sound"; the Pictures and Sounds pages): problems,
    /// which stop packing (the game would play the mod, but show a card's fallback picture or play nothing), and notes, which do not.
    /// </summary>
    public (IReadOnlyList<RecordFinding> Problems, IReadOnlyList<RecordFinding> Notes) CheckMedia() => MediaPage.ModMedia.Read(Folder).Check();

    /// <summary>
    /// The notes of the mod's cards (ModCardCheck): a take no <c>has</c> guards, a page that cannot be translated, a translation's
    /// missing or unused keys. They do not stop the mod or its packing.
    /// </summary>
    public IReadOnlyList<RecordFinding> CardNotes() => ModCardCheck.Notes(Cards(), Id, Folder, Layered);

    /// <summary>What the mod's cards give, take, test and teach, with the names from the player's files (shown only).</summary>
    public IReadOnlyList<string> CardUses() => ModCardCheck.Uses(Cards(), Layered);

    // the mod's cards, their new items and enemy types numbered as when the mod is played alone (items 200 on, its potions after its
    //   items; types 82 on; saints 136 on; formulae 66 on; in the order the mod adds them)
    private ModFolder Cards() => ModFolder.From(ModFolders.Read(Folder), (kind, id) => kind switch
    {
        "item" => ItemCodeAlone(id),
        "formula" => FormulaAlone(id),
        "enemy" => _newEnemies.FindIndex(e => e.Id == id) is >= 0 and var at ? NewEnemies.FirstType + at : null,
        "saint" => _newSaints.FindIndex(s => s.Id == id) is >= 0 and var at ? NewSaints.FirstNumber + at : null,
        _ => null,
    });

    /// <summary>The mod's state and quests as its mod.json declares them, and its cards' numbers (release 1.3 V6: State and quests).</summary>
    public (IReadOnlyList<StateValue> State, IReadOnlyList<QuestDeclaration> Quests, IReadOnlyList<int> Cards) Declared()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.State, mod.Quests, [.. mod.Cards.Select(c => c.Number)]);
    }

    /// <summary>
    /// The mod's encounters on the road as they are saved (release 1.3 V7), with the check's lines about them (problems and warnings
    /// that name an encounter).
    /// </summary>
    public (IReadOnlyList<EncounterEntry> Encounters, IReadOnlyList<string> Notes) Encounters()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Encounters, [.. mod.Problems.Concat(mod.Warnings).Where(l => l.Contains(": encounter #", StringComparison.Ordinal))]);
    }

    /// <summary>
    /// The mod's lines on the game's menus as they are saved (release 1.3 V8), with the check's lines about them (problems and
    /// warnings that name an attachment, or a line left out).
    /// </summary>
    public (IReadOnlyList<AttachmentEntry> Attachments, IReadOnlyList<string> Notes) Attachments()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder));
        return (mod.Attachments, [.. mod.Problems.Concat(mod.Warnings)
            .Where(l => l.Contains(": attachment #", StringComparison.Ordinal) || l.Contains(": its line on the ", StringComparison.Ordinal))]);
    }

    /// <summary>The battles of the mod's cards as they are saved (release 1.3 V5): card, page, the battle and where its results lead.</summary>
    public IReadOnlyList<(int Card, string Page, DataBattle Battle, BattleResults Results)> CardBattles() =>
        //   (read with the mod's new records numbered, so a band of a new enemy type holds its number: release 1.3 R5a)
        [.. Cards().Cards.SelectMany(card => card.Pages.Where(p => p.Battle is not null)
            .Select(p => (card.Number, p.Id, p.Battle!, p.Results!)))];

    /// <summary>The English template of the mod's text keys, to paste into a translation's .ftl file (Copy keys).</summary>
    public string TextKeyTemplate() => ModCardCheck.KeyTemplate(ModFolder.From(ModFolders.Read(Folder)), _newItems, _newEnemies, _newSaints, _newPotions);

    /// <summary>
    /// The changes in words, one line each: with the game's values ("item:20 value: 100 → 150") for the page, which reads them from
    /// the player's files; without them ("item:20 value: 150") for the README a packed mod carries, which never holds a game value.
    /// </summary>
    public IReadOnlyList<string> ChangeList(bool withGameValues = true)
    {
        var lines = new List<string>();
        foreach (var patch in Patches)
        {
            var kind = RecordCatalogue.Kind(patch.Kind)!;
            var field = kind.Field(patch.Field)!;
            var spot = field.Spot!;
            var id = patch.Variant is { } variant ? $"{patch.Id} variant {variant.ToString(CultureInfo.InvariantCulture)}" : patch.Id;
            lines.Add(withGameValues ? $"{id} {field.Name}: {spot.Show(GameValue(kind, patch.Index, field))} → {spot.Show(patch.Value)}"
                : $"{id} {field.Name}: {spot.Show(patch.Value)}");
        }
        // the new items: the mod's own record, and on the page the game item each stands in for (named from the player's files)
        foreach (var item in _newItems)
        {
            lines.Add(withGameValues ? $"new item {NewItems.Text(item)}, standing in for {Game.World.Items.Items[item.StandIn].Name}"
                : $"new item {NewItems.Text(item)}");
        }
        // the new enemy types: the mod's own record, and on the page the game type each copies
        foreach (var enemy in _newEnemies)
        {
            lines.Add(withGameValues ? $"new enemy type {NewEnemies.Text(enemy)}, a copy of {Game.Enemies.Types[enemy.Base].Name}"
                : $"new enemy type {NewEnemies.Text(enemy)}");
        }
        // the new saints: the mod's own record, and on the page the game saint whose prayer each has
        foreach (var saint in _newSaints)
        {
            lines.Add(withGameValues ? $"new saint {NewSaints.Text(saint)}, praying as {Game.World.Items.Saints[saint.Base].FullName}"
                : $"new saint {NewSaints.Text(saint)}");
        }
        // the new potions: the mod's own record, and on the page the game potion whose effect each has
        foreach (var potion in _newPotions)
        {
            lines.Add(withGameValues ? $"new potion {NewPotions.Text(potion)}, as {Game.World.Items.Items[potion.Base].Name}"
                : $"new potion {NewPotions.Text(potion)}");
        }
        return lines;
    }

    /// <summary>
    /// Packs the mod (spec §12): saves it, runs the check, and writes <c>&lt;id&gt;-&lt;version&gt;.zip</c> into <paramref name="into"/> with
    /// one top folder <c>&lt;id&gt;/</c>, every file of the mod's folder, a README.txt (the mod's description and its changes; the mod's
    /// own README.txt when it has one) and CONTENTS.sha256 (the SHA-256 of every other file). Refused, with the findings, when the
    /// check finds anything (also a picture or sound of the mod that cannot be used). The zip holds only the mod's own work: the numbers the mod sets, never a game file, name or value.
    /// </summary>
    public (string? Zip, IReadOnlyList<RecordFinding> Findings) Pack(string into)
    {
        Save();
        // the game's check, then the media's: a picture or sound a card names must be usable before the mod is shared
        var findings = Check().Concat(CheckMedia().Problems).ToList();
        if (findings.Count > 0)
        {
            return (null, findings);
        }
        var (name, version, description) = About;
        var zip = Path.Combine(into, $"{Id}-{(version.Length > 0 ? version : "1.0")}.zip");
        Directory.CreateDirectory(into);
        var files = Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories)
            .Select(f => (Full: f, Name: Path.GetRelativePath(Folder, f).Replace('\\', '/')))
            .Where(f => f.Name is not "CONTENTS.sha256" && !string.Equals(Path.GetFullPath(f.Full), Path.GetFullPath(zip), StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Name, StringComparer.Ordinal)
            .ToList();
        var entries = files.Select(f => (f.Name, Bytes: File.ReadAllBytes(f.Full))).ToList();
        if (!entries.Any(e => string.Equals(e.Name, "README.txt", StringComparison.OrdinalIgnoreCase)))
        {
            entries.Add(("README.txt", Encoding.UTF8.GetBytes(Readme(name, version, description))));
        }
        var contents = new StringBuilder();
        foreach (var (entry, bytes) in entries.OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            contents.Append(Convert.ToHexStringLower(SHA256.HashData(bytes))).Append("  ").Append(Id).Append('/').Append(entry).Append('\n');
        }
        entries.Add(("CONTENTS.sha256", Encoding.UTF8.GetBytes(contents.ToString())));
        var temporary = zip + ".tmp";
        using (var archive = ZipFile.Open(temporary, ZipArchiveMode.Create))
        {
            foreach (var (entry, bytes) in entries)
            {
                using var stream = archive.CreateEntry($"{Id}/{entry}", CompressionLevel.Optimal).Open();
                stream.Write(bytes);
            }
        }
        File.Move(temporary, zip, overwrite: true);
        return (zip, []);
    }

    // the README a packed mod carries when it has none of its own
    private string Readme(string name, string version, string description)
    {
        var text = new StringBuilder();
        text.Append(name).Append(version.Length > 0 ? " " + version : "").Append('\n').Append('\n');
        text.Append(description).Append('\n').Append('\n');
        text.Append("A mod for Walpurgis (Darklands). Put the folder ").Append(Id).Append(" in a mods folder next to the program and start the game with --mod ")
            .Append(Id).Append(" (docs/modding/DATA-MODS.md).\n");
        var changes = ChangeList(withGameValues: false);
        if (changes.Count > 0)
        {
            text.Append('\n').Append("The fields it sets (docs/modding/RECORDS.md names them):\n");
            foreach (var line in changes)
            {
                text.Append("  ").Append(line).Append('\n');
            }
        }
        return text.ToString();
    }

    /// <summary>The value a field's text box holds: a whole number, or 0x… for bits; null when it is neither.</summary>
    public static long? Parse(string text)
    {
        text = text.Trim();
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return long.TryParse(text[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var bits) ? bits : null;
        }
        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
    }
}
