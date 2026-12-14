using System.Text;
using System.Text.Json;
using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Records;

namespace Darklands.Simulation.Mods;

/// <summary>One card of a mod.json, read and checked, not yet registered.</summary>
public sealed record DataCardDefinition(int Number, string Name, bool Overrides, int? SavesAs, string Picture, IReadOnlyList<DataPage> Pages, MessageFile Texts, string? MusicPath = null)
{
    /// <summary>The mod's own picture when <see cref="Picture"/> names one (mod:&lt;id&gt;/&lt;file&gt;.png); null for a game picture.</summary>
    public ModPicture? PictureFile { get; init; }
}

/// <summary>
/// A mod: a folder with a mod.json that names it and describes its cards (docs/MODS.md). Reading it never runs anything
/// from the folder: a mod is data (texts, choices and a few effects), not code.
/// </summary>
public sealed class ModFolder
{
    /// <summary>The file that makes a folder a mod.</summary>
    public const string ManifestName = ModFolders.ManifestName;

    /// <summary>The block layout a page gets unless it sets its own (the usual place of a card's first text).</summary>
    public const int DefaultX = 10, DefaultY = 10, DefaultWidth = 232;

    /// <summary>The largest amount of money an effect or a condition may name (1,000 florins).</summary>
    public const int MaxPfennigs = 1000 * 20 * 12;

    /// <summary>The longest time a single effect may pass.</summary>
    public const int MaxHours = 24 * 7;

    /// <summary>The game's items a mod may name: item:0 to item:199 (DARKLAND.LST's 200 records).</summary>
    public const int ItemCodes = 200;

    /// <summary>The game's saints a mod may name: saint:0 to saint:135.</summary>
    public const int SaintCount = Core.Characters.SaintTable.Count;

    /// <summary>The most items one action gives or takes (a pack's stack holds 255).</summary>
    public const int MaxItemCount = Core.Rules.Inventory.MaxCount;

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private ModFolder(string folder, CardSource source, string description, IReadOnlyList<DataCardDefinition> cards, IReadOnlyList<string> problems,
        IReadOnlyList<StateValue>? state = null, IReadOnlyList<QuestDeclaration>? quests = null, IReadOnlyCollection<NewRecordId>? newRecordsNamed = null,
        ModInfo? info = null, IReadOnlyList<string>? warnings = null, IReadOnlyList<string>? kinds = null, IReadOnlyList<EncounterEntry>? encounters = null,
        IReadOnlyList<AttachmentEntry>? attachments = null)
    {
        Encounters = encounters ?? [];
        Attachments = attachments ?? [];
        Folder = folder;
        Source = source;
        Description = description;
        Cards = cards;
        Problems = problems;
        State = state ?? [];
        Quests = quests ?? [];
        NewRecordsNamed = newRecordsNamed ?? [];
        Info = info ?? new ModInfo { Id = source.Id, Name = source.Name, Version = source.Version, SemanticVersion = SemanticVersion.Parse(source.Version) };
        _warnings = [.. warnings ?? []];
        Kinds = kinds ?? [];
    }

    /// <summary>What the mod.json says about the mod itself (mod spec §3.1): spec, id, version, engine, kinds, requires, loadAfter, conflicts.</summary>
    public ModInfo Info { get; }

    /// <summary>What only the mod's author needs to know (the mod check and the Workshop show it; the mod is played).</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    private readonly List<string> _warnings;

    /// <summary>
    /// Adds a warning found once the mod is read against the game (a place's records, release 1.3 R6: the mod's folder alone does not
    /// know the game's places): the mod loader adds them, so the mod check shows them with the others.
    /// </summary>
    internal void Warn(string warning)
    {
        if (!_warnings.Contains(warning))
        {
            _warnings.Add(warning);
        }
    }

    /// <summary>
    /// The kinds of content the mod holds (mod spec §4), as its folder and its mod.json show them: a spec-1 mod declares the same
    /// (loader question 4), a spec-0 mod is taken to declare them.
    /// </summary>
    public IReadOnlyList<string> Kinds { get; }

    /// <summary>A gameplay mod (cards, records, rules or world): it marks the saves it plays in; a cosmetic one never does (mod spec §3.1).</summary>
    public bool IsGameplay => Kinds.Any(ModInfo.GameplayKinds.Contains);

    /// <summary>
    /// The new records (release 1.3: items, step R5; enemy types, step R5a) the mod's cards name by id
    /// (<c>"wayside-shrine:pilgrim-badge"</c>), its own or another played mod's: the mod is played only when a played mod adds each
    /// (<see cref="ModSet.Load"/>).
    /// </summary>
    public IReadOnlyCollection<NewRecordId> NewRecordsNamed { get; }

    /// <summary>The ids of the new items the mod's cards name (<see cref="NewRecordsNamed"/> of kind "item").</summary>
    public IReadOnlyList<string> NewItemsNamed => [.. NewRecordsNamed.Where(n => n.Kind == "item").Select(n => n.Id)];

    /// <summary>
    /// The number a card holds for a new record read without its number (<see cref="From"/> without the played mods' records): such a
    /// mod is read again with the numbers before its cards are played.
    /// </summary>
    public const int UnnumberedNewRecord = -1;

    public string Folder { get; }

    /// <summary>The mod's id (its folder's name), name and version.</summary>
    public CardSource Source { get; }

    public string Description { get; }

    /// <summary>The cards that were read without a problem.</summary>
    public IReadOnlyList<DataCardDefinition> Cards { get; }

    /// <summary>What is wrong with the mod, one line each (any problem: the mod is not played, ModSet).</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The values the mod declares in its <c>state</c> (docs/MODS.md "Mod state"), in the order written.</summary>
    public IReadOnlyList<StateValue> State { get; }

    /// <summary>The most values one mod may declare.</summary>
    public const int MaxStateValues = 64;

    /// <summary>The quests the mod declares in its <c>quests</c> (docs/MODS.md "Quests", release 1.3 V6), in the order written.</summary>
    public IReadOnlyList<QuestDeclaration> Quests { get; }

    /// <summary>The mod's encounters on the road (docs/MODS.md "Encounters", release 1.3 V7), in the order written.</summary>
    public IReadOnlyList<EncounterEntry> Encounters { get; }

    /// <summary>The most encounters one mod may have.</summary>
    public const int MaxEncounters = 32;

    /// <summary>The mod's lines on the game's menus (docs/MODS.md "Attachments", release 1.3 V8), in the order written.</summary>
    public IReadOnlyList<AttachmentEntry> Attachments { get; }

    /// <summary>The most attachments one mod may have.</summary>
    public const int MaxAttachments = 32;

    /// <summary>
    /// A mod from its manifest as read from disk (Content's ModFolders.Read): parsed, or the read problem. <paramref name="newRecordNumber"/>
    /// gives the number of a played mod's new record by its kind and id (null when no played mod adds it); without it, a card naming a
    /// new record holds <see cref="UnnumberedNewRecord"/> (enough to check the mod, not to play it).
    /// </summary>
    public static ModFolder From(ModManifest manifest, NewRecordNumber? newRecordNumber = null) =>
        manifest.Json is { } json
            ? Parse(manifest.Folder, manifest.Id, json, newRecordNumber)
            : manifest.Pack is { } pack
                ? FromPack(manifest.Folder, manifest.Id, pack)
                : new ModFolder(manifest.Folder, new CardSource(manifest.Id, manifest.Id, ""), "", [], [manifest.Problem ?? $"{manifest.Id}: no {ManifestName}"]);

    /// <summary>
    /// An older pack folder as a cosmetic mod (mod spec §3.2, loader question 6): its folder's name is its id, pack.json's "name" its
    /// name; no version, no cards; its kinds are what it holds (pictures, sound, a translation, fonts). It never marks a saved game.
    /// Its folder's name may be any (packs of 1.2 had no rule for it), as a spec-0 mod's.
    /// </summary>
    private static ModFolder FromPack(string folder, string id, PackContents pack)
    {
        var info = new ModInfo { Id = id, Name = pack.Name, Version = "" };
        return new ModFolder(folder, new CardSource(id, pack.Name, ""), "", [], [], info: info, kinds: pack.Kinds) { Pack = pack, IsPackFolder = true };
    }

    /// <summary>
    /// What the mod gives as a pack (null: none): an older pack folder's pictures, sound, translation or fonts, or a spec-1 mod's
    /// without cards that holds a translation or fonts with a pack.json (mod spec §3.2; release 1.3 step L2).
    /// </summary>
    public PackContents? Pack { get; private init; }

    /// <summary>An older pack folder, without mod.json (its pictures and sound are the folder itself, not its pictures/ and sound/).</summary>
    public bool IsPackFolder { get; private init; }

    /// <summary>The language the mod gives the game's screens (a translation pack), null for none.</summary>
    public string? Language => Pack?.Language;

    /// <summary>Whether the mod gives the game's text its fonts (a font pack, not a translation's own fonts).</summary>
    public bool IsFontPack => Pack is { Fonts: true, Language: null };

    /// <summary>Reads a mod.json's text (the folder gives the mod's id).</summary>
    /// <remarks>Never throws for a bad text: JSON that cannot be read, or a value of the wrong type, is a problem line naming the mod.</remarks>
    public static ModFolder Parse(string folder, string id, string json, NewRecordNumber? newRecordNumber = null)
    {
        try
        {
            return ParseOrThrow(folder, id, json, newRecordNumber);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException or ArgumentException)
        {
            return new ModFolder(folder, new CardSource(id, id, ""), "", [], [$"{id}: {ManifestName} cannot be read: {e.Message}"]);
        }
    }

    private static ModFolder ParseOrThrow(string folder, string id, string json, NewRecordNumber? newRecordNumber)
    {
        var problems = new List<string>();
        var newRecordsNamed = new HashSet<NewRecordId>();
        using var document = JsonDocument.Parse(json, Options);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new ModFolder(folder, new CardSource(id, id, ""), "", [], [$"{id}: {ManifestName} must be an object"]);
        }
        var warnings = new List<string>();
        var info = ModInfo.Read(root, id, problems, warnings);
        var name = info.Name;
        var version = info.Version;
        var description = info.Description;
        var state = ReadState(root, id, problems);
        var quests = ReadQuests(root, id, problems);
        var cards = new List<DataCardDefinition>();
        if (root.TryGetProperty("cards", out var list) && list.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var element in list.EnumerateArray())
            {
                var reader = new CardReader(id, index++, folder, state, quests, newRecordNumber, newRecordsNamed);
                if (reader.Read(element) is { } card)
                {
                    if (cards.Any(c => c.Number == card.Number))
                    {
                        problems.Add($"{id}: card {card.Number} is described twice");
                    }
                    else if (cards.FirstOrDefault(c => string.Equals(c.Name, card.Name, StringComparison.OrdinalIgnoreCase)) is { } same)
                    {
                        problems.Add($"{id}: card {card.Number} has the name \"{card.Name}\" of card {same.Number}; every card of a mod needs its own name");
                    }
                    else if (card.PictureFile is { } own
                        && cards.FirstOrDefault(c => c.PictureFile is { } p && string.Equals(p.Name, own.Name, StringComparison.OrdinalIgnoreCase) && p != own) is { } differs)
                    {
                        // a picture is one thing on the screen: its fallback, hand-made version and text colour are the same wherever it shows
                        problems.Add($"{id}: card {card.Number} shows {own.Name} with another pictureFallback, smallPicture or lightText than card {differs.Number}; give it the same");
                    }
                    else
                    {
                        cards.Add(card);
                    }
                }
                problems.AddRange(reader.Problems);
            }
        }
        else if (root.TryGetProperty("cards", out _))
        {
            problems.Add($"{id}: \"cards\" in {ManifestName} must be a list");
        }
        // no "cards" list: a mod of the records only (its records folder, read by ModSet), or one with nothing to play
        var encounters = ReadEncounters(root, id, cards, new CardReader(id, -1, folder, state, quests, newRecordNumber, newRecordsNamed), problems, warnings);
        var attachments = ReadAttachments(root, id, cards, new CardReader(id, -1, folder, state, quests, newRecordNumber, newRecordsNamed), problems, warnings);
        var held = ModContents.Held(folder, root, cards);
        ModContents.CheckFolder(folder, id, info, held, problems, warnings);
        // a mod without cards that holds a translation or fonts, with a pack.json saying which: a language or font pack too (step L2)
        var pack = cards.Count == 0 && (held.Contains("text") || held.Contains("fonts")) ? ModPacks.Read(folder, evenWithManifest: true) : null;
        return new ModFolder(folder, new CardSource(id, name, version), description, cards, problems, [.. state.Values], [.. quests.Values], newRecordsNamed,
            info, warnings, held, encounters, attachments) { Pack = pack is { Language: not null } or { Fonts: true } ? pack : null };
    }

    /// <summary>
    /// The mod's <c>encounters</c> (release 1.3 V7, docs/MODS.md "Encounters"): a list of
    /// <c>{ "card": 366, "terrain": ["road", "woods"], "when": "day", "weight": 2, "if": ..., "notAgainDays": 7 }</c>, each naming one
    /// of the mod's own new cards. A problem line for each one that cannot be used. A card that saves as anything but the map (12) is
    /// a warning (V7+V8 Q8): a game saved in it and loaded without the mod wakes there, away from the road.
    /// </summary>
    private static List<EncounterEntry> ReadEncounters(JsonElement root, string id, IReadOnlyList<DataCardDefinition> cards, CardReader conditions,
        List<string> problems, List<string> warnings)
    {
        var encounters = new List<EncounterEntry>();
        if (!root.TryGetProperty("encounters", out var list))
        {
            return encounters;
        }
        if (list.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"{id}: \"encounters\" in {ManifestName} must be a list, e.g. [{{ \"card\": 366, \"terrain\": [\"road\"], \"weight\": 1 }}]");
            return encounters;
        }
        var index = 0;
        foreach (var e in list.EnumerateArray())
        {
            var where = $"{id}: encounter #{++index}";
            if (e.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{where} must be an object");
                continue;
            }
            if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => n is not ("card" or "placement" or "terrain" or "when" or "weight" or "if" or "notAgainDays" or "//"))
                is { } unknown)
            {
                problems.Add($"{where} knows card, placement, terrain, when, weight, if and notAgainDays, not \"{unknown}\"");
                continue;
            }
            if (!e.TryGetProperty("card", out var c) || !WholeNumber(c, out var number) || cards.FirstOrDefault(d => d.Number == number) is not { } card)
            {
                problems.Add($"{where} needs a \"card\": the number of one of the mod's own cards");
                continue;
            }
            if (card.Number <= CardRegistry.LastOriginalCard)
            {
                problems.Add($"{where}: card {card.Number} is a game card; an encounter starts one of the mod's new cards ({CardRegistry.LastOriginalCard + 1} and up)");
                continue;
            }
            if (e.TryGetProperty("placement", out var placement) && (placement.ValueKind != JsonValueKind.String || placement.GetString() != EncounterEntry.Road))
            {
                problems.Add($"{where}: \"placement\" is \"road\" (the travel map's roll; the only one for now)");
                continue;
            }
            if (ReadTerrains(e, where, problems) is not { } terrains)
            {
                continue;
            }
            var when = EncounterTime.Any;
            if (e.TryGetProperty("when", out var w))
            {
                switch (w.ValueKind == JsonValueKind.String ? w.GetString() : null)
                {
                    case "day": when = EncounterTime.Day; break;
                    case "night": when = EncounterTime.Night; break;
                    case "any": break;
                    default:
                        problems.Add($"{where}: \"when\" is \"day\", \"night\" or \"any\"");
                        continue;
                }
            }
            var weight = 1;
            if (e.TryGetProperty("weight", out var wt) && (!WholeNumber(wt, out weight) || weight < 1 || weight > EncounterEntry.MaxWeight))
            {
                problems.Add($"{where}: \"weight\" is a whole number from 1 to {EncounterEntry.MaxWeight}, counted in entries of the game's table for the terrain");
                continue;
            }
            int? notAgain = null;
            if (e.TryGetProperty("notAgainDays", out var na))
            {
                if (!WholeNumber(na, out var days) || days < 1 || days > EncounterEntry.MaxNotAgainDays)
                {
                    problems.Add($"{where}: \"notAgainDays\" is a whole number of days from 1 to {EncounterEntry.MaxNotAgainDays}");
                    continue;
                }
                notAgain = days;
            }
            CardCondition? condition = null;
            if (e.TryGetProperty("if", out var asked))
            {
                var before = conditions.Problems.Count;
                condition = conditions.Condition(asked, $"{where}, \"if\"");
                problems.AddRange(conditions.Problems.Skip(before));
                if (condition is null)
                {
                    continue;
                }
            }
            if (encounters.Count == MaxEncounters)
            {
                problems.Add($"{id}: a mod has at most {MaxEncounters} encounters");
                break;
            }
            if (card.SavesAs != CardDispatcher.OverlandMap)
            {
                warnings.Add($"{where}: card {card.Number} saves as card {card.SavesAs}; a game saved in it and loaded without the mod wakes there, "
                    + $"away from the road: \"savesAs\": {CardDispatcher.OverlandMap} (the map) wakes it where the party stood");
            }
            encounters.Add(new EncounterEntry(id, card.Number, terrains, when, weight, condition, notAgain));
        }
        return encounters;
    }

    /// <summary>
    /// The mod's <c>attachments</c> (release 1.3 V8, docs/MODS.md "Attachments"): a list of
    /// <c>{ "at": "cityGate", "when": "day", "card": 366, "text": "...visit the shrine.", "if": ..., "hint": "..." }</c>, each a line on
    /// a way in's menu leading to one of the mod's own new cards. A problem line for each one that cannot be used. Warnings: a card
    /// that saves as none of the way in's cards (a game saved in it and loaded without the mod would wake elsewhere, V7+V8 Q12), and a
    /// line past the 3 a card's menu holds (left out).
    /// </summary>
    private static List<AttachmentEntry> ReadAttachments(JsonElement root, string id, IReadOnlyList<DataCardDefinition> cards, CardReader conditions,
        List<string> problems, List<string> warnings)
    {
        var attachments = new List<AttachmentEntry>();
        if (!root.TryGetProperty("attachments", out var list))
        {
            return attachments;
        }
        if (list.ValueKind != JsonValueKind.Array)
        {
            problems.Add($"{id}: \"attachments\" in {ManifestName} must be a list, e.g. [{{ \"at\": \"cityGate\", \"card\": 366, \"text\": \"...visit the shrine.\" }}]");
            return attachments;
        }
        var ways = string.Join(", ", WayIn.All.Select(w => w.Name));
        var index = 0;
        foreach (var e in list.EnumerateArray())
        {
            var where = $"{id}: attachment #{++index}";
            if (e.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"{where} must be an object");
                continue;
            }
            if (e.EnumerateObject().Select(p => p.Name).FirstOrDefault(n => n is not ("at" or "when" or "card" or "text" or "if" or "hint" or "//"))
                is { } unknown)
            {
                problems.Add($"{where} knows at, when, card, text, if and hint, not \"{unknown}\"");
                continue;
            }
            if (!e.TryGetProperty("at", out var at) || at.ValueKind != JsonValueKind.String || WayIn.Named(at.GetString()!) is not { } way)
            {
                problems.Add($"{where} needs an \"at\": one of {ways}");
                continue;
            }
            var when = AttachmentTime.Any;
            if (e.TryGetProperty("when", out var w))
            {
                switch (w.ValueKind == JsonValueKind.String ? w.GetString() : null)
                {
                    case "day": when = AttachmentTime.Day; break;
                    case "night" when way.NightCard is not null: when = AttachmentTime.Night; break;
                    case "night":
                        problems.Add($"{where}: the {way.Name} has one card, by day and night; leave \"when\" out");
                        continue;
                    case "any": break;
                    default:
                        problems.Add($"{where}: \"when\" is \"day\" (card {way.DayCard}), \"night\" (card {way.NightCard}) or \"any\" (both)");
                        continue;
                }
            }
            if (!e.TryGetProperty("card", out var c) || !WholeNumber(c, out var number) || cards.FirstOrDefault(d => d.Number == number) is not { } card
                || card.Number <= CardRegistry.LastOriginalCard)
            {
                problems.Add($"{where} needs a \"card\": the number of one of the mod's own new cards ({CardRegistry.LastOriginalCard + 1} and up)");
                continue;
            }
            if (Line(e, "text", where, problems) is not { } text)
            {
                if (!e.TryGetProperty("text", out _))
                {
                    problems.Add($"{where} needs a \"text\": the line's words, as \"...visit the shrine.\"");
                }
                continue;
            }
            string? hint = null;
            if (e.TryGetProperty("hint", out _) && (hint = Line(e, "hint", where, problems)) is null)
            {
                continue;
            }
            CardCondition? condition = null;
            if (e.TryGetProperty("if", out var asked))
            {
                var before = conditions.Problems.Count;
                condition = conditions.Condition(asked, $"{where}, \"if\"");
                problems.AddRange(conditions.Problems.Skip(before));
                if (condition is null)
                {
                    continue;
                }
            }
            if (attachments.Count == MaxAttachments)
            {
                problems.Add($"{id}: a mod has at most {MaxAttachments} attachments");
                break;
            }
            var wayCards = way.Cards(AttachmentTime.Any).ToList();
            if (card.SavesAs is not { } savedAs || !wayCards.Contains(savedAs))
            {
                // the card that matches the line's time (the day card for "any"): a day card loaded at night shows its day text (Q12)
                var advised = way.Cards(when == AttachmentTime.Night ? when : AttachmentTime.Day).First();
                var saved = card.SavesAs is { } n ? $"saves as card {n}; a game saved in it and loaded without the mod wakes there, away from the {way.Name}"
                    : "names no \"savesAs\"; a game saved in it cannot be loaded without the mod";
                warnings.Add($"{where}: card {card.Number} {saved}: \"savesAs\": {advised} wakes it where the party was");
            }
            var nth = attachments.Count(a => a.At == way && a.Card == card.Number) + 1;
            attachments.Add(new AttachmentEntry(id, way, when, card.Number, System.Text.Encoding.ASCII.GetBytes(text),
                ModTextKeys.Attachment(id, way.Name, card.Number, nth), condition, hint));
        }
        ModAttachments.Kept(attachments, out var dropped);
        foreach (var (entry, droppedOn) in dropped)
        {
            warnings.Add($"{id}: its line on the {entry.At.Name} (card {droppedOn}) to card {entry.Card} is left out: a card's menu holds at most "
                + $"{AttachmentEntry.MostPerCard} mods' lines");
        }
        return attachments;
    }

    // an attachment's "text" or "hint": one line of printable ASCII, at most AttachmentEntry.MaxText characters; null (with a problem) if not
    private static string? Line(JsonElement e, string key, string where, List<string> problems)
    {
        if (!e.TryGetProperty(key, out var v))
        {
            return null;
        }
        var text = v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
        if (text.Length == 0 || text.Length > AttachmentEntry.MaxText || text.AsSpan().IndexOfAnyExceptInRange(' ', '~') >= 0)
        {
            problems.Add($"{where}: \"{key}\" is one line of printable ASCII, 1 to {AttachmentEntry.MaxText} characters");
            return null;
        }
        return text;
    }

    // a JSON whole number (TryGetInt32 alone throws on a text or a list)
    private static bool WholeNumber(JsonElement e, out int value)
    {
        value = 0;
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }

    // an encounter's "terrain": a list of the game's terrain words and numbers (0 to 29); at least one
    private static HashSet<int>? ReadTerrains(JsonElement e, string where, List<string> problems)
    {
        var words = string.Join(", ", ModEncounters.TerrainWords.Keys);
        if (!e.TryGetProperty("terrain", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
        {
            problems.Add($"{where} needs a \"terrain\": a list of {words} or terrain numbers 0 to {ModEncounters.LastTerrain}");
            return null;
        }
        var terrains = new HashSet<int>();
        foreach (var t in list.EnumerateArray())
        {
            if (t.ValueKind == JsonValueKind.String && ModEncounters.TerrainWords.TryGetValue(t.GetString()!, out var codes))
            {
                terrains.UnionWith(codes);
            }
            else if (WholeNumber(t, out var code) && code is >= 0 and <= ModEncounters.LastTerrain)
            {
                terrains.Add(code);
            }
            else
            {
                problems.Add($"{where}: the terrain {t.GetRawText()} is none of {words} or a terrain number 0 to {ModEncounters.LastTerrain}");
                return null;
            }
        }
        return terrains;
    }

    /// <summary>
    /// The mod's <c>quests</c> (release 1.3 V6): an object of quests by id, each <c>{ "title": "...", "journal": { "entry": "text", ... } }</c>
    /// with at least one journal entry. A problem line for each one that cannot be used; the rest are kept, so the cards' own lines
    /// name what they start or read.
    /// </summary>
    private static Dictionary<string, QuestDeclaration> ReadQuests(JsonElement root, string id, List<string> problems)
    {
        var quests = new Dictionary<string, QuestDeclaration>(StringComparer.Ordinal);
        if (!root.TryGetProperty("quests", out var declared))
        {
            return quests;
        }
        if (declared.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"quests\" in {ManifestName} must be an object, e.g. {{ \"pilgrimage\": {{ \"title\": \"...\", \"journal\": {{ \"asked\": \"...\" }} }} }}");
            return quests;
        }
        foreach (var quest in declared.EnumerateObject())
        {
            var where = $"{id}: quest \"{quest.Name}\"";
            if (!QuestDeclaration.IsId(quest.Name))
            {
                problems.Add($"{where}: a quest's id is a letter, then letters and digits, at most {QuestDeclaration.MaxNameLength}");
                continue;
            }
            if (quests.Keys.Any(k => string.Equals(k, quest.Name, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"{where} is declared twice (ids differ in more than capitals)");
                continue;
            }
            if (quests.Count == QuestDeclaration.MaxQuests)
            {
                problems.Add($"{id}: a mod declares at most {QuestDeclaration.MaxQuests} quests");
                break;
            }
            var value = quest.Value;
            if (value.ValueKind != JsonValueKind.Object || value.EnumerateObject().Any(p => p.Name is not ("title" or "journal")))
            {
                problems.Add($"{where} must be an object of \"title\" and \"journal\"");
                continue;
            }
            var title = Text(value, "title");
            if (string.IsNullOrWhiteSpace(title))
            {
                problems.Add($"{where} needs a \"title\", the quest's name in the mod's words");
                continue;
            }
            if (!value.TryGetProperty("journal", out var journal) || journal.ValueKind != JsonValueKind.Object || !journal.EnumerateObject().Any())
            {
                problems.Add($"{where} needs a \"journal\": its entries by name, e.g. {{ \"asked\": \"The pilgrim asked you ...\" }}");
                continue;
            }
            var entries = new List<QuestEntry>();
            foreach (var entry in journal.EnumerateObject())
            {
                if (!QuestDeclaration.IsEntryName(entry.Name))
                {
                    problems.Add($"{where}: the journal entry \"{entry.Name}\" needs a name of a letter, then letters, digits, - and _, at most {QuestDeclaration.MaxNameLength}");
                }
                else if (entries.Any(e => string.Equals(e.Name, entry.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    problems.Add($"{where}: the journal entry \"{entry.Name}\" is written twice (names differ in more than capitals)");
                }
                else if (entry.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(entry.Value.GetString()))
                {
                    problems.Add($"{where}: the journal entry \"{entry.Name}\" must be a text");
                }
                else if (entries.Count == QuestDeclaration.MaxEntries)
                {
                    problems.Add($"{where}: a quest has at most {QuestDeclaration.MaxEntries} journal entries");
                    break;
                }
                else
                {
                    entries.Add(new QuestEntry(entry.Name, entry.Value.GetString()!));
                }
            }
            if (entries.Count == journal.EnumerateObject().Count())
            {
                quests[quest.Name] = new QuestDeclaration(id, quest.Name, title, entries);
            }
        }
        return quests;
    }

    /// <summary>
    /// The mod's <c>state</c>: an object of declared values, each <c>{ "kind": "flag" | "counter" | "date", "scope": "game" | "place" }</c>
    /// (scope "game" when left out). A problem line for each one that cannot be used; the rest are kept, so the cards' own lines
    /// name what they read.
    /// </summary>
    private static Dictionary<string, StateValue> ReadState(JsonElement root, string id, List<string> problems)
    {
        var state = new Dictionary<string, StateValue>(StringComparer.Ordinal);
        if (!root.TryGetProperty("state", out var declared))
        {
            return state;
        }
        if (declared.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"state\" in {ManifestName} must be an object, e.g. {{ \"visits\": {{ \"kind\": \"counter\" }} }}");
            return state;
        }
        foreach (var value in declared.EnumerateObject())
        {
            var where = $"{id}: state \"{value.Name}\"";
            if (!StateValue.IsName(value.Name))
            {
                problems.Add($"{where}: a name is a letter, then letters and digits, at most {StateValue.MaxNameLength}");
                continue;
            }
            if (state.Keys.Any(k => string.Equals(k, value.Name, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"{where} is declared twice (names differ in more than capitals)");
                continue;
            }
            if (state.Count == MaxStateValues)
            {
                problems.Add($"{id}: a mod declares at most {MaxStateValues} values");
                break;
            }
            if (value.Value.ValueKind != JsonValueKind.Object || value.Value.EnumerateObject().Any(p => p.Name is not ("kind" or "scope")))
            {
                problems.Add($"{where} must be an object of \"kind\" and \"scope\", e.g. {{ \"kind\": \"flag\", \"scope\": \"place\" }}");
                continue;
            }
            StateKind? kind = Text(value.Value, "kind") switch
            {
                "flag" => StateKind.Flag,
                "counter" => StateKind.Counter,
                "date" => StateKind.Date,
                _ => null,
            };
            if (kind is null)
            {
                problems.Add($"{where}: \"kind\" must be \"flag\", \"counter\" or \"date\"");
                continue;
            }
            var scope = value.Value.TryGetProperty("scope", out _) ? Text(value.Value, "scope") : "game";
            if (scope is not ("game" or "place"))
            {
                problems.Add($"{where}: \"scope\" must be \"game\" (one value) or \"place\" (one value per city or place)");
                continue;
            }
            state[value.Name] = new StateValue(id, value.Name, kind.Value, scope == "place");
        }
        return state;
    }

    /// <summary>A whole number of the JSON (false for a text "400", a fraction or a value too large).</summary>
    private static bool TryReadInt(JsonElement e, out int value)
    {
        value = 0;
        return e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out value);
    }

    private static string? Text(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Reads one card, collecting its problems; a card with any problem is not returned.</summary>
    private sealed class CardReader(string mod, int index, string folder, IReadOnlyDictionary<string, StateValue> state,
        IReadOnlyDictionary<string, QuestDeclaration> quests, NewRecordNumber? newRecordNumber, HashSet<NewRecordId> newRecordsNamed)
    {
        public List<string> Problems { get; } = [];

        private string _where = $"{mod}: card #{index + 1}";

        /// <summary>An encounter's <c>if</c> (release 1.3 V7): read as a page's, its problems in <see cref="Problems"/>.</summary>
        public CardCondition? Condition(JsonElement condition, string where) => ReadCondition(condition, where);

        /// <summary>Where the card first names <c>chosen</c> (null: nowhere), and whether it ever picks a member (a test, best, worst).</summary>
        private string? _chosenAt;
        private bool _picks;

        public DataCardDefinition? Read(JsonElement card)
        {
            if (card.ValueKind != JsonValueKind.Object)
            {
                return Fail("must be an object");
            }
            if (!card.TryGetProperty("number", out var n) || !TryReadInt(n, out var number))
            {
                return Fail("needs a whole \"number\" (not text)");
            }
            _where = $"{mod}: card {number}";
            var overrides = false;
            if (card.TryGetProperty("overrides", out var o))
            {
                if (o.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail("\"overrides\" must be true or false");
                }
                overrides = o.ValueKind == JsonValueKind.True;
            }
            int? savesAs = null;
            if (card.TryGetProperty("savesAs", out var s))
            {
                if (!TryReadInt(s, out var saved))
                {
                    return Fail("\"savesAs\" must be a whole card number (not text)");
                }
                savesAs = saved;
            }
            var name = Text(card, "name") ?? $"$Mod{number}";
            if (name.Length == 0 || name.Length > 12 || name.Any(ch => ch is < '!' or > '~'))
            {
                return Fail($"\"name\" \"{name}\" must be 1 to 12 printable characters without spaces");
            }
            if (CardTable.All.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return Fail($"\"name\" \"{name}\" is the name of one of the game's cards; give the mod card its own");
            }
            var picture = card.TryGetProperty("picture", out var p) ? p.ValueKind switch
            {
                JsonValueKind.Number when TryReadInt(p, out var pn) => PictureNames.Of(pn),
                JsonValueKind.String => p.GetString() ?? "",
                _ => null,
            } : overrides && number is >= 0 and <= CardRegistry.LastOriginalCard ? PictureNames.Of(CardTable.Find(number)?.Picture ?? -1) : "";
            if (picture is null)
            {
                return Fail("\"picture\" must be a picture number, a picture name or a picture of the mod (mod:<id>/<file>.png)");
            }
            ModPicture? pictureFile = null;
            if (ModFileNames.IsModName(picture))
            {
                if (ReadModPicture(card, picture) is not { } read)
                {
                    return null;
                }
                pictureFile = read;
                picture = read.Name;
            }
            else if (card.TryGetProperty("pictureFallback", out _) || card.TryGetProperty("smallPicture", out _) || card.TryGetProperty("lightText", out _))
            {
                return Fail("\"pictureFallback\", \"smallPicture\" and \"lightText\" go with a picture of the mod (\"picture\": \"mod:<id>/<file>.png\")");
            }
            string? music = null;
            if (card.TryGetProperty("music", out var m))
            {
                if (m.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(m.GetString()))
                {
                    return Fail("\"music\" must name a sound file of the mod (.ogg, .wav or .mid)");
                }
                // mod:<id>/<path> (mod spec §5), or, as cards v0 wrote it, a path relative to the mod's folder
                var named = m.GetString()!;
                var musicName = ModFileNames.IsModName(named) ? named : ModFileNames.Prefix + mod + "/" + named;
                if (ModFileNames.Resolve(folder, mod, musicName, ModFileNames.MusicExtensions, out var problem) is not { } file)
                {
                    return Fail($"\"music\": {problem}");
                }
                music = file.Path;
            }
            if (!card.TryGetProperty("pages", out var pageList) || pageList.ValueKind != JsonValueKind.Array || pageList.GetArrayLength() == 0)
            {
                return Fail("needs a \"pages\" list with at least one page");
            }
            var blocks = new List<MessageBlock>();
            var pages = new List<DataPage>();
            var pageIndex = 0;
            foreach (var page in pageList.EnumerateArray())
            {
                if (ReadPage(page, pageIndex++, overrides, blocks) is not { } read)
                {
                    return null;
                }
                if (pages.Any(x => x.Id == read.Id))
                {
                    return Fail($"two pages are called \"{read.Id}\"");
                }
                pages.Add(read);
            }
            if (_chosenAt is not null && !_picks)
            {
                return Fail($"{_chosenAt}: \"chosen\" is the member a test, best or worst picked, and this card picks nobody");
            }
            foreach (var target in pages.SelectMany(Targets))
            {
                if (target is CardTarget.Page to && pages.All(x => x.Id != to.Id))
                {
                    return Fail($"a page leads to \"{to.Id}\", which is not a page of this card (nor original or previous)");
                }
            }
            // each text block's keys for a translation (spec §7.2): the page's text, then its option lines
            var keys = pages.Where(x => x.Block >= 0).OrderBy(x => x.Block)
                .Select(x => (IReadOnlyList<string>)[ModTextKeys.Page(mod, number, x.Id), .. x.Options.Select((_, i) => ModTextKeys.Option(mod, number, x.Id, i + 1))])
                .ToList();
            var texts = new MessageFile(name, blocks) { TextKeys = keys };
            return new DataCardDefinition(number, name, overrides, savesAs, picture, pages, texts, music) { PictureFile = pictureFile };
        }

        /// <summary>
        /// A card's own picture (<c>"picture": "mod:&lt;id&gt;/&lt;file&gt;.png"</c>) with what may go with it: the game picture shown if the
        /// file cannot be used (<c>"pictureFallback"</c>), a hand-made 320x200 version (<c>"smallPicture"</c>) and white text
        /// (<c>"lightText"</c>). Only the names are checked here; the files are read when the card shows (docs/MODS.md "Pictures").
        /// </summary>
        private ModPicture? ReadModPicture(JsonElement card, string named)
        {
            if (ModFileNames.Resolve(folder, mod, named, ModFileNames.PictureExtensions, out var problem) is not { } file)
            {
                return Fail<ModPicture>($"\"picture\": {problem}");
            }
            var fallback = "";
            if (card.TryGetProperty("pictureFallback", out var f))
            {
                var game = f.ValueKind switch
                {
                    JsonValueKind.Number when TryReadInt(f, out var number) => PictureNames.Of(number),
                    JsonValueKind.String when !ModFileNames.IsModName(f.GetString()) => f.GetString(),
                    _ => null,
                };
                if (string.IsNullOrEmpty(game))
                {
                    return Fail<ModPicture>("\"pictureFallback\" must be one of the game's pictures (a number or a name)");
                }
                fallback = game;
            }
            string? small = null;
            if (card.TryGetProperty("smallPicture", out var s))
            {
                if (s.ValueKind != JsonValueKind.String)
                {
                    return Fail<ModPicture>("\"smallPicture\" must name a picture of the mod (mod:<id>/<file>.png)");
                }
                if (ModFileNames.Resolve(folder, mod, s.GetString()!, ModFileNames.PictureExtensions, out var smallProblem) is not { } smallFile)
                {
                    return Fail<ModPicture>($"\"smallPicture\": {smallProblem}");
                }
                small = smallFile.Path;
            }
            var light = false;
            if (card.TryGetProperty("lightText", out var l))
            {
                if (l.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail<ModPicture>("\"lightText\" must be true or false");
                }
                light = l.ValueKind == JsonValueKind.True;
            }
            return new ModPicture(file.Name, file.Path, small, fallback, light);
        }

        private static IEnumerable<CardTarget> Targets(DataPage page) => ModSet.Targets(page);

        private DataPage? ReadPage(JsonElement page, int index, bool overrides, List<MessageBlock> blocks)
        {
            var where = $"page {index + 1}";
            if (page.ValueKind != JsonValueKind.Object)
            {
                return Fail<DataPage>($"{where} must be an object");
            }
            var id = Text(page, "id") ?? $"page{index + 1}";
            where = $"page \"{id}\"";
            var effects = ReadEffects(page, where);
            if (effects is null)
            {
                return null;
            }
            if (page.TryGetProperty("ifPreviousCard", out var beforeValue))
            {
                var before = new List<int>();
                foreach (var item in beforeValue.ValueKind == JsonValueKind.Array ? beforeValue.EnumerateArray().ToList() : [beforeValue])
                {
                    if (!TryReadInt(item, out var number) || number < 0)
                    {
                        return Fail<DataPage>($"{where}: \"ifPreviousCard\" must be a card number or a list of them");
                    }
                    before.Add(number);
                }
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _))
                {
                    return Fail<DataPage>($"{where}: an ifPreviousCard page has no text, options or chance (it only chooses where to go)");
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, null, [], effects, yes, no) { PreviousCards = before };
            }
            if (page.TryGetProperty("if", out var ifValue))
            {
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _)
                    || page.TryGetProperty("do", out _))
                {
                    return Fail<DataPage>($"{where}: an \"if\" page has no text, options, chance or \"do\" (it only chooses where to go)");
                }
                if (ReadCondition(ifValue, $"{where}, \"if\"") is not { } condition)
                {
                    return null;
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, null, [], effects, yes, no) { If = condition };
            }
            if (page.TryGetProperty("test", out var testValue))
            {
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _)
                    || page.TryGetProperty("do", out _))
                {
                    return Fail<DataPage>($"{where}: a test page has no text, options, chance or \"do\" (it only chooses where to go)");
                }
                if (ReadTest(testValue, $"{where}, \"test\"") is not { } test)
                {
                    return null;
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, null, [], effects, yes, no) { Test = test };
            }
            if (page.TryGetProperty("battle", out var battleValue))
            {
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _) || page.TryGetProperty("chance", out _)
                    || page.TryGetProperty("do", out _) || page.TryGetProperty("next", out _) || page.TryGetProperty("otherwise", out _))
                {
                    return Fail<DataPage>($"{where}: a battle page has no text, options, chance, \"do\", \"next\" or \"otherwise\" "
                        + "(it fights, then goes on at \"won\", \"fled\", \"beaten\" or \"surrendered\")");
                }
                if (ReadBattle(battleValue, $"{where}, \"battle\"") is not { } battle)
                {
                    return null;
                }
                var won = ReadTarget(page, "won", where, overrides);
                var beaten = ReadTarget(page, "beaten", where, overrides);
                var fled = page.TryGetProperty("fled", out _) ? ReadTarget(page, "fled", where, overrides) : null;
                var surrendered = page.TryGetProperty("surrendered", out _) ? ReadTarget(page, "surrendered", where, overrides) : null;
                if (won is null || beaten is null || page.TryGetProperty("fled", out _) && fled is null
                    || page.TryGetProperty("surrendered", out _) && surrendered is null)
                {
                    return null;
                }
                return new DataPage(id, -1, null, [], effects, null, null) { Battle = battle, Results = new BattleResults(won, fled, beaten, surrendered) };
            }
            if (page.TryGetProperty("chance", out var chanceValue))
            {
                if (!TryReadInt(chanceValue, out var chance) || chance is < 0 or > 100)
                {
                    return Fail<DataPage>($"{where}: \"chance\" must be a whole number from 0 to 100");
                }
                if (page.TryGetProperty("text", out _) || page.TryGetProperty("options", out _))
                {
                    return Fail<DataPage>($"{where}: a chance page has no text or options (it only chooses where to go)");
                }
                var yes = ReadTarget(page, "next", where, overrides);
                var no = ReadTarget(page, "otherwise", where, overrides);
                return yes is null || no is null ? null : new DataPage(id, -1, chance, [], effects, yes, no);
            }
            var text = Text(page, "text");
            var options = new List<DataOption>();
            if (page.TryGetProperty("options", out var optionList))
            {
                if (optionList.ValueKind != JsonValueKind.Array || optionList.GetArrayLength() == 0 || optionList.GetArrayLength() > 20)
                {
                    return Fail<DataPage>($"{where}: \"options\" must be a list of 1 to 20 options");
                }
                if (text is null)
                {
                    return Fail<DataPage>($"{where}: a page with options needs a \"text\"");
                }
                var number = 0;
                foreach (var option in optionList.EnumerateArray())
                {
                    if (ReadOption(option, $"{where}, option {++number}", overrides, effects) is not { } read)
                    {
                        return null;
                    }
                    options.Add(read);
                }
                if (options.All(x => !x.Condition.IsNone))
                {
                    return Fail<DataPage>($"{where}: at least one option must have no \"if\" (else the party could be left with nothing to choose)");
                }
            }
            var block = -1;
            if (text is not null)
            {
                if (Bytes(text, where) is not { } bytes)
                {
                    return null;
                }
                var all = new List<byte>(bytes);
                foreach (var option in options)
                {
                    if (Bytes(option.Text, where) is not { } line)
                    {
                        return null;
                    }
                    all.Add((byte)'\n');
                    all.Add(0x15);
                    all.AddRange(line);
                }
                var x = Whole(page, "x", DefaultX, 0, 300, where);
                var y = Whole(page, "y", DefaultY, 0, 190, where);
                var width = Whole(page, "width", DefaultWidth, 40, 260, where);
                if (x is null || y is null || width is null)
                {
                    return null;
                }
                block = blocks.Count;
                blocks.Add(new MessageBlock(x.Value, y.Value, width.Value, all.ToArray()));
            }
            CardTarget? next = null;
            if (options.Count == 0)
            {
                next = ReadTarget(page, "next", where, overrides);
                if (next is null)
                {
                    return null;
                }
            }
            if (!ReadIfNoRoom(page, where, overrides, effects.GivesItem, out var noRoom))
            {
                return null;
            }
            return new DataPage(id, block, null, options, effects, next, null) { IfNoRoom = noRoom };
        }

        /// <summary>
        /// The optional <c>"ifNoRoom"</c>: where a page or an option leads when an item it gives found no member with room. It goes only
        /// with a <c>giveItem</c> (<paramref name="gives"/>). False on a problem.
        /// </summary>
        private bool ReadIfNoRoom(JsonElement holder, string where, bool overrides, bool gives, out CardTarget? target)
        {
            target = null;
            if (!holder.TryGetProperty("ifNoRoom", out _))
            {
                return true;
            }
            if (!gives)
            {
                Problems.Add($"{_where}: {where}: \"ifNoRoom\" goes with a \"giveItem\" in its \"do\"");
                return false;
            }
            target = ReadTarget(holder, "ifNoRoom", where, overrides);
            return target is not null;
        }

        private DataOption? ReadOption(JsonElement option, string where, bool overrides, CardEffects pageEffects)
        {
            if (option.ValueKind != JsonValueKind.Object || Text(option, "text") is not { } text)
            {
                return Fail<DataOption>($"{where} needs a \"text\"");
            }
            var condition = CardCondition.None;
            if (option.TryGetProperty("if", out var asked))
            {
                if (ReadCondition(asked, $"{where}, \"if\"") is not { } read)
                {
                    return null;
                }
                condition = read;
            }
            var effects = ReadEffects(option, where);
            var next = ReadTarget(option, "next", where, overrides);
            if (effects is null || next is null || !ReadIfNoRoom(option, where, overrides, effects.GivesItem || pageEffects.GivesItem, out var noRoom))
            {
                return null;
            }
            // a test made when the option is chosen: "next" if it passes, "otherwise" if not
            SkillTest? test = null;
            CardTarget? otherwise = null;
            if (option.TryGetProperty("test", out var testValue))
            {
                if ((test = ReadTest(testValue, $"{where}, \"test\"")) is null || (otherwise = ReadTarget(option, "otherwise", where, overrides)) is null)
                {
                    return null;
                }
            }
            else if (option.TryGetProperty("otherwise", out _))
            {
                return Fail<DataOption>($"{where}: \"otherwise\" goes with a \"test\" (where a failed test leads)");
            }
            return new DataOption(text, condition.Pfennigs, effects, next) { Condition = condition, IfNoRoom = noRoom, Test = test, Otherwise = otherwise };
        }

        /// <summary>The money keys of a <c>do</c> or an <c>if</c>.</summary>
        private static readonly string[] MoneyKeys = ["florins", "groschen", "pfennigs"];

        /// <summary>
        /// An <c>if</c>: money the party must have (florins, groschen, pfennigs; more than nothing) and tests that must all hold: <c>has</c>
        /// (with <c>count</c> and <c>quality</c>), <c>knows</c>, <c>not</c> (one test, the opposite), for <c>who</c> (leader, anyone or a
        /// member's number; default the leader).
        /// </summary>
        private CardCondition? ReadCondition(JsonElement condition, string where)
        {
            if (condition.ValueKind == JsonValueKind.String)
            {
                // an expression that says yes or no (docs/MODS.md "Expressions")
                return ReadExpression(condition, where, asCondition: true) is { } expression
                    ? new CardCondition(0, [new CardTest.Expression(expression)])
                    : null;
            }
            if (condition.ValueKind != JsonValueKind.Object)
            {
                return Fail<CardCondition>($"{where} must be an object, e.g. {{ \"groschen\": 1 }} or {{ \"has\": \"item:58\" }}, or an expression, e.g. \"fame >= 100\"");
            }
            foreach (var property in condition.EnumerateObject())
            {
                if (!MoneyKeys.Contains(property.Name) && property.Name is not ("has" or "count" or "quality" or "knows" or "knowsFormula" or "grade" or "state" or "at" or "not" or "who"))
                {
                    return Fail<CardCondition>($"{where} knows florins, groschen, pfennigs, has, count, quality, knows, knowsFormula, grade, state, at, not and who, not \"{property.Name}\"");
                }
            }
            var pfennigs = 0;
            if (MoneyKeys.Any(k => condition.TryGetProperty(k, out _)))
            {
                if (Pfennigs(condition, where) is not { } need || need <= 0)
                {
                    return Fail<CardCondition>($"{where}: the money the party must have is more than nothing, e.g. {{ \"groschen\": 1 }}");
                }
                pfennigs = need;
            }
            if (ReadTests(condition, where, allowNot: true) is not { } tests)
            {
                return null;
            }
            if (pfennigs == 0 && tests.Count == 0)
            {
                return Fail<CardCondition>($"{where} names the money the party must have ({{ \"groschen\": 1 }}) or a test (has, knows, state, not)");
            }
            return new CardCondition(pfennigs, tests);
        }

        /// <summary>The tests of an <c>if</c> object (or of its <c>not</c>, which holds one test and no money).</summary>
        private List<CardTest>? ReadTests(JsonElement holder, string where, bool allowNot)
        {
            var tests = new List<CardTest>();
            var who = CardWho.Leader;
            if (holder.TryGetProperty("who", out var w))
            {
                if (ReadWho(w, $"{where}: \"who\"", WhoKind.Leader, WhoKind.Anyone, WhoKind.Member, WhoKind.Best, WhoKind.Worst, WhoKind.Chosen) is not { } read)
                {
                    return null;
                }
                who = read;
            }
            if (holder.TryGetProperty("has", out var has))
            {
                if (ReadId(has, "item", ItemCodes, $"{where}: \"has\"") is not { } code)
                {
                    return null;
                }
                var count = Whole(holder, "count", 1, 1, MaxItemCount, where);
                var quality = Whole(holder, "quality", 0, 1, 99, where);
                if (count is null || quality is null)
                {
                    return null;
                }
                tests.Add(new CardTest.Has(code, count.Value, quality.Value, who));
            }
            else if (holder.TryGetProperty("count", out _) || holder.TryGetProperty("quality", out _))
            {
                return Fail<List<CardTest>>($"{where}: \"count\" and \"quality\" go with \"has\"");
            }
            if (holder.TryGetProperty("knows", out var knows))
            {
                if (ReadId(knows, "saint", SaintCount, $"{where}: \"knows\"") is not { } saint)
                {
                    return null;
                }
                tests.Add(new CardTest.Knows(saint, who));
            }
            // a formula, of the game's or a mod's new potion with its grade (release 1.3 step R5c)
            if (holder.TryGetProperty("knowsFormula", out var formulaKnown))
            {
                if (ReadFormula(formulaKnown, holder, $"{where}: \"knowsFormula\"", where) is not { } formula)
                {
                    return null;
                }
                tests.Add(new CardTest.KnowsFormula(formula, who));
            }
            else if (holder.TryGetProperty("grade", out _))
            {
                return Fail<List<CardTest>>($"{where}: \"grade\" goes with \"knowsFormula\" (a new potion's formula)");
            }
            if (holder.TryGetProperty("state", out var flag))
            {
                if (ReadStateTest(holder, flag, where) is not { } test)
                {
                    return null;
                }
                tests.Add(test);
            }
            else if (holder.TryGetProperty("at", out _))
            {
                return Fail<List<CardTest>>($"{where}: \"at\" goes with \"state\"");
            }
            if (holder.TryGetProperty("not", out var not))
            {
                if (!allowNot)
                {
                    return Fail<List<CardTest>>($"{where}: a \"not\" holds one test, not another \"not\"");
                }
                if (not.ValueKind != JsonValueKind.Object || not.EnumerateObject().Any(p => p.Name is not ("has" or "count" or "quality" or "knows" or "knowsFormula" or "grade" or "state" or "at" or "who")))
                {
                    return Fail<List<CardTest>>($"{where}: \"not\" holds one test: has (with count, quality), knows, knowsFormula (with grade), state (with at), and who");
                }
                if (ReadTests(not, $"{where}, \"not\"", allowNot: false) is not { } inner)
                {
                    return null;
                }
                if (inner.Count != 1)
                {
                    return Fail<List<CardTest>>($"{where}: \"not\" holds one test (has, knows, knowsFormula or state)");
                }
                tests.Add(new CardTest.Not(inner[0]));
            }
            if (holder.TryGetProperty("who", out _) && tests.Count == 0)
            {
                return Fail<List<CardTest>>($"{where}: \"who\" goes with a test (has, knows, knowsFormula)");
            }
            return tests;
        }

        /// <summary>
        /// <c>{ "state": "blessed" }</c> in an <c>if</c>: a declared flag holds (here, or at the place <c>at</c> names for a flag per
        /// place). The same test as the expression <c>state.blessed</c>.
        /// </summary>
        private CardTest? ReadStateTest(JsonElement holder, JsonElement name, string where)
        {
            if (ReadStateName(name, $"{where}: \"state\"") is not { } value)
            {
                return null;
            }
            if (value.Kind != StateKind.Flag)
            {
                return Fail<CardTest>($"{where}: \"state\" tests a flag; \"{value.Name}\" is a {value.KindWord}: compare it in an expression, e.g. \"state.{value.Name} >= 2\"");
            }
            if (ReadStatePlace(holder, value, where, out var at) is false)
            {
                return null;
            }
            var text = at is null ? $"state.{value.Name}" : $"state.{value.Name}({at})";
            var expression = CardExpression.Parse(text, condition: true, out _, state, quests)!;
            return new CardTest.Expression(expression);
        }

        /// <summary>A name the mod declared in its <c>state</c>.</summary>
        private StateValue? ReadStateName(JsonElement name, string where)
        {
            if (name.ValueKind == JsonValueKind.String && state.TryGetValue(name.GetString()!, out var value))
            {
                return value;
            }
            return Fail<StateValue>(state.Count == 0
                ? $"{where} names a value of the mod's \"state\", and the mod declares none"
                : $"{where} must name a value the mod declares in its \"state\" ({string.Join(", ", state.Keys)})");
        }

        /// <summary>The <c>at</c> of a value per place (null: here); false, with a problem, when it cannot be used.</summary>
        private bool ReadStatePlace(JsonElement holder, StateValue value, string where, out CardPlace? at)
        {
            at = null;
            if (!holder.TryGetProperty("at", out var place))
            {
                return true;
            }
            if (!value.PerPlace)
            {
                Fail<CardPlace>($"{where}: \"{value.Name}\" is one value for the whole game: \"at\" goes with a value per place");
                return false;
            }
            at = ReadPlace(place, $"{where}: \"at\"");
            return at is not null;
        }

        /// <summary>
        /// A game record's id: <c>"item:58"</c>, <c>"saint:22"</c> (the record's number in the game's list, spec §5). The names are
        /// not written: they are the game's text, in the player's language. An item may also be a mod's new item, by its id
        /// (<c>"wayside-shrine:pilgrim-badge"</c>, release 1.3 step R5), an enemy type a mod's new type (<c>"wayside-shrine:road-robbers"</c>,
        /// step R5a), and a saint a mod's new saint (<c>"wayside-shrine:travellers-patron"</c>, step R5b).
        /// </summary>
        private int? ReadId(JsonElement value, string kind, int count, string where)
        {
            // a new record's id starts with its mod's id, never with the kind's word ("enemy:7" is the game's)
            if (kind is "item" or "enemy" or "saint" or "formula" && value.ValueKind == JsonValueKind.String && value.GetString() is { } named
                && Content.Records.NewItems.IsNewId(named) && !named.StartsWith(kind + ":", StringComparison.Ordinal))
            {
                return NewRecord(kind, named, where);
            }
            var prefix = kind + ":";
            if (value.ValueKind == JsonValueKind.String && value.GetString() is { } id && id.StartsWith(prefix, StringComparison.Ordinal)
                && int.TryParse(id.AsSpan(prefix.Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
                && number < count && id.Length - prefix.Length == number.ToString(System.Globalization.CultureInfo.InvariantCulture).Length)
            {
                return number;
            }
            return FailNumber($"{where} must be one of the game's {(kind == "city" ? "cities" : kind + "s")} by its id, \"{kind}:0\" to \"{kind}:{count - 1}\""
                + (kind == "item" ? ", or a mod's new item by its id, as \"wayside-shrine:pilgrim-badge\""
                    : kind == "enemy" ? ", or a mod's new enemy type by its id, as \"wayside-shrine:road-robbers\""
                    : kind == "saint" ? ", or a mod's new saint by its id, as \"wayside-shrine:travellers-patron\""
                    : kind == "formula" ? ", or a mod's new potion by its id (with its \"grade\"), as \"wayside-shrine:pilgrims-draught\"" : ""));
        }

        /// <summary>
        /// A formula a card teaches or tests (release 1.3 step R5c): a game formula by its id, <c>"formula:12"</c> (its number says its
        /// grade, so <c>grade</c> is left out), or a mod's new potion by its id with <c>"grade": 1</c> to 3 in <paramref name="holder"/>.
        /// Its number in this game, or null with the problem.
        /// </summary>
        private int? ReadFormula(JsonElement value, JsonElement holder, string at, string where)
        {
            var hasGrade = holder.TryGetProperty("grade", out _);
            if (value.ValueKind == JsonValueKind.String && value.GetString() is { } named && Content.Records.NewItems.IsNewId(named)
                && !named.StartsWith("formula:", StringComparison.Ordinal))
            {
                if (!hasGrade)
                {
                    return FailNumber($"{where}: a new potion's formula needs its \"grade\", 1 to 3");
                }
                var first = ReadId(value, "formula", Core.Characters.Character.FormulaCount, at);
                var grade = Whole(holder, "grade", 1, 1, Content.Records.NewPotions.Grades, where);
                return first is null || grade is null ? null : first == UnnumberedNewRecord ? UnnumberedNewRecord : first + grade - 1;
            }
            if (hasGrade)
            {
                return FailNumber($"{where}: a game formula's number says its grade: leave \"grade\" out (\"grade\" goes with a new potion's id)");
            }
            return ReadId(value, "formula", Core.Characters.Character.FormulaCount, at);
        }

        /// <summary>
        /// A new item, enemy type or saint named by its id: its number among the played mods' records, or <see cref="UnnumberedNewRecord"/> when
        /// read without them.
        /// </summary>
        private int? NewRecord(string kind, string id, string where)
        {
            var what = kind switch { "item" => "item", "enemy" => "enemy type", "formula" => "potion", _ => "saint" };
            var colon = id.IndexOf(':', StringComparison.Ordinal);
            if (!Content.Records.NewItems.IsPlainName(id[(colon + 1)..]))
            {
                return FailNumber($"{where}: \"{id}\" is not {(kind == "enemy" ? "an" : "a")} {what}'s id: a new {what} is its mod's id, then a name of lower-case letters, digits and \"-\"");
            }
            newRecordsNamed.Add(new NewRecordId(kind, id));
            if (newRecordNumber is null)
            {
                return UnnumberedNewRecord;
            }
            return newRecordNumber(kind, id) is { } code ? code : FailNumber($"{where}: no played mod adds the {what} \"{id}\"");
        }

        /// <summary>
        /// Whom an action or a test is for: <c>"leader"</c>, <c>"party"</c>, <c>"anyone"</c> or a member's number 1 to 5 (the party's
        /// order), of those <paramref name="allowed"/> here.
        /// </summary>
        private CardWho? ReadWho(JsonElement value, string where, params WhoKind[] allowed)
        {
            CardWho? who = value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() switch
                {
                    "leader" => CardWho.Leader,
                    "party" => CardWho.Party,
                    "anyone" => CardWho.Anyone,
                    "chosen" => CardWho.Chosen,
                    { } word when word.StartsWith("best:", StringComparison.Ordinal) && CardMeasure.Of(word[5..]) is { } m => new CardWho(WhoKind.Best, 0, m),
                    { } word when word.StartsWith("worst:", StringComparison.Ordinal) && CardMeasure.Of(word[6..]) is { } m => new CardWho(WhoKind.Worst, 0, m),
                    _ => null,
                },
                JsonValueKind.Number when TryReadInt(value, out var member) && member is >= 1 and <= Core.Characters.Party.MaxMembers =>
                    new CardWho(WhoKind.Member, member - 1),
                _ => null,
            };
            if (who is null || !allowed.Contains(who.Kind))
            {
                var words = allowed.Where(k => k != WhoKind.Worst).Select(k => k switch
                {
                    WhoKind.Member => "a member's number 1 to 5",
                    WhoKind.Best => allowed.Contains(WhoKind.Worst) ? "\"best:<skill or attribute>\", \"worst:<skill or attribute>\"" : "\"best:<skill or attribute>\"",
                    _ => $"\"{k.ToString().ToLowerInvariant()}\"",
                });
                return Fail<CardWho>($"{where} must be {string.Join(", ", words)}");
            }
            Picks(who, where);
            return who;
        }

        /// <summary>Notes a member pick (best, worst) or a use of <c>chosen</c>, for the card's check that chosen has someone to mean.</summary>
        private void Picks(CardWho who, string where)
        {
            if (who.Kind is WhoKind.Best or WhoKind.Worst)
            {
                _picks = true;
            }
            else if (who.Kind == WhoKind.Chosen)
            {
                _chosenAt ??= where;
            }
        }

        /// <summary>The members one member at a time may be: a test's, or a skill change's.</summary>
        private static readonly WhoKind[] OneOrParty = [WhoKind.Leader, WhoKind.Party, WhoKind.Member, WhoKind.Best, WhoKind.Worst, WhoKind.Chosen];

        /// <summary>
        /// A skill or attribute test (docs/MODS.md "Skill tests"): <c>skill</c> or <c>attribute</c>; <c>who</c> (default the able
        /// member best at it; "best", "worst", "leader", "chosen", a member's number, or "best:&lt;other&gt;"); <c>chance</c> (an
        /// expression or a whole number; default the member's value); <c>practice</c> (a skill's default true).
        /// </summary>
        private SkillTest? ReadTest(JsonElement test, string where)
        {
            if (test.ValueKind != JsonValueKind.Object)
            {
                return Fail<SkillTest>($"{where} must be an object, e.g. {{ \"skill\": \"Religion\" }}");
            }
            foreach (var property in test.EnumerateObject())
            {
                if (property.Name is not ("skill" or "attribute" or "who" or "chance" or "practice"))
                {
                    return Fail<SkillTest>($"{where} knows skill, attribute, who, chance and practice, not \"{property.Name}\"");
                }
            }
            var hasSkill = test.TryGetProperty("skill", out var skillValue);
            var hasAttribute = test.TryGetProperty("attribute", out var attributeValue);
            if (hasSkill == hasAttribute)
            {
                return Fail<SkillTest>($"{where} names one \"skill\" or one \"attribute\" to test");
            }
            var measure = hasSkill
                ? ReadMeasure(skillValue, $"{where}: \"skill\"", skill: true)
                : ReadMeasure(attributeValue, $"{where}: \"attribute\"", skill: false);
            if (measure is null)
            {
                return null;
            }
            var who = new CardWho(WhoKind.Best, 0, measure);
            if (test.TryGetProperty("who", out var w))
            {
                // "best" and "worst" alone mean the test's own skill or attribute
                who = w.ValueKind == JsonValueKind.String && w.GetString() is "best" or "worst"
                    ? new CardWho(w.GetString() == "best" ? WhoKind.Best : WhoKind.Worst, 0, measure)
                    : ReadWho(w, $"{where}: \"who\"", [.. OneOrParty.Where(k => k != WhoKind.Party)]);
                if (who is null)
                {
                    return null;
                }
            }
            // a test always picks its member: chosen then means the member tested
            _picks = true;
            CardExpression? chance = null;
            if (test.TryGetProperty("chance", out var chanceValue))
            {
                if (chanceValue.ValueKind == JsonValueKind.Number)
                {
                    if (!TryReadInt(chanceValue, out var constant) || constant is < 1 or > 99)
                    {
                        return Fail<SkillTest>($"{where}: \"chance\" must be a whole number from 1 to 99, or an expression");
                    }
                    chance = CardExpression.Parse(constant.ToString(System.Globalization.CultureInfo.InvariantCulture), condition: false, out _);
                }
                else if ((chance = ReadExpression(chanceValue, $"{where}: \"chance\"", asCondition: false)) is null)
                {
                    return null;
                }
            }
            var practises = true;
            if (test.TryGetProperty("practice", out var practice))
            {
                if (practice.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                {
                    return Fail<SkillTest>($"{where}: \"practice\" must be true or false");
                }
                if (!measure.IsSkill)
                {
                    return Fail<SkillTest>($"{where}: \"practice\" goes with a skill (an attribute is not practised)");
                }
                practises = practice.ValueKind == JsonValueKind.True;
            }
            return new SkillTest(measure, who, chance, practises);
        }

        /// <summary>An expression in a string: a number (a chance) or a yes/no value (an <c>if</c>), checked now.</summary>
        private CardExpression? ReadExpression(JsonElement value, string where, bool asCondition)
        {
            return value.ValueKind == JsonValueKind.String
                ? ReadExpressionText(value.GetString()!, where, asCondition)
                : Fail<CardExpression>($"{where} must be an expression in quotes");
        }

        /// <summary>The number of the game's enemy types (DARKLAND.ENM).</summary>
        private const int EnemyTypes = 82;

        /// <summary>
        /// A battle page's <c>battle</c>: <c>"field"</c> (one of <see cref="DataBattle.NamedFields"/> or a battlefield type 0 to 0x89;
        /// <c>"road"</c> when left out) and <c>"foes"</c>, 1 to 3 groups of <c>"enemy"</c> (<c>"enemy:7"</c>), <c>"count"</c> and
        /// <c>"quality"</c> (1 when left out). Counts and qualities known before the game must keep the battle's limits: 1 to 8 a group
        /// and 8 in all, quality 1 to 9 (an expression's value is kept within them when the battle starts).
        /// </summary>
        private DataBattle? ReadBattle(JsonElement value, string where)
        {
            if (value.ValueKind != JsonValueKind.Object)
            {
                return Fail<DataBattle>($"{where} must be an object with \"field\" and \"foes\"");
            }
            foreach (var property in value.EnumerateObject())
            {
                if (property.Name is not ("field" or "foes"))
                {
                    return Fail<DataBattle>($"{where} knows \"field\" and \"foes\", not \"{property.Name}\"");
                }
            }
            var field = DataBattle.RoadField;
            if (value.TryGetProperty("field", out var f))
            {
                if (f.ValueKind == JsonValueKind.String && DataBattle.NamedFields.TryGetValue(f.GetString()!, out var named))
                {
                    field = named;
                }
                else if (!TryReadInt(f, out field) || field < 0 || field > DataBattle.MaxField)
                {
                    return Fail<DataBattle>($"{where}: \"field\" must be {string.Join(", ", DataBattle.NamedFields.Keys.Select(k => $"\"{k}\""))}, "
                        + $"or a battlefield type from 0 to {DataBattle.MaxField}");
                }
            }
            if (!value.TryGetProperty("foes", out var list) || list.ValueKind != JsonValueKind.Array || list.GetArrayLength() is 0 or > DataBattle.MaxGroups)
            {
                return Fail<DataBattle>($"{where}: \"foes\" must be a list of 1 to {DataBattle.MaxGroups} groups");
            }
            var foes = new List<BattleFoe>();
            var n = 0;
            foreach (var group in list.EnumerateArray())
            {
                var at = $"{where}, foes {++n}";
                if (group.ValueKind != JsonValueKind.Object)
                {
                    return Fail<DataBattle>($"{at} must be an object with \"enemy\", \"count\" and \"quality\"");
                }
                foreach (var property in group.EnumerateObject())
                {
                    if (property.Name is not ("enemy" or "count" or "quality"))
                    {
                        return Fail<DataBattle>($"{at} knows \"enemy\", \"count\" and \"quality\", not \"{property.Name}\"");
                    }
                }
                if (!group.TryGetProperty("enemy", out var enemy) || !group.TryGetProperty("count", out var countValue))
                {
                    return Fail<DataBattle>($"{at} needs \"enemy\" (\"enemy:7\") and \"count\"");
                }
                var type = ReadId(enemy, "enemy", EnemyTypes, $"{at}: \"enemy\"");
                var count = ReadAmount(countValue, 1, DataBattle.MaxFoes, $"{at}: \"count\"");
                var quality = group.TryGetProperty("quality", out var q) ? ReadAmount(q, 1, DataBattle.MaxQuality, $"{at}: \"quality\"") : BattleAmount.Number(1);
                if (type is null || count is null || quality is null)
                {
                    return null;
                }
                foes.Add(new BattleFoe(type.Value, quality, count));
            }
            // the battle holds 8 foes; more are not placed (records 5..12), so a band that could be larger is refused
            var most = foes.Sum(foe => foe.Count.Highest ?? 1);
            if (most > DataBattle.MaxFoes)
            {
                return Fail<DataBattle>($"{where}: the foes can be {most} in all; a battle holds at most {DataBattle.MaxFoes} (more are not placed)");
            }
            return new DataBattle(field, foes);
        }

        /// <summary>
        /// A count or a quality: a whole number from <paramref name="low"/> to <paramref name="high"/>, a range
        /// <c>{ "from": 3, "to": 7 }</c> within them, or an expression that gives a number (kept within them when the battle starts).
        /// </summary>
        private BattleAmount? ReadAmount(JsonElement value, int low, int high, string where)
        {
            var words = $"a whole number from {low} to {high}, {{ \"from\": {low}, \"to\": {high} }}, or an expression";
            switch (value.ValueKind)
            {
                case JsonValueKind.Number:
                    return TryReadInt(value, out var number) && number >= low && number <= high
                        ? BattleAmount.Number(number) : Fail<BattleAmount>($"{where} must be {words}");
                case JsonValueKind.Object:
                {
                    var only = value.EnumerateObject().Select(p => p.Name).ToList();
                    if (only.Count != 2 || !value.TryGetProperty("from", out var a) || !value.TryGetProperty("to", out var b)
                        || !TryReadInt(a, out var from) || !TryReadInt(b, out var to) || from < low || to > high || from > to)
                    {
                        return Fail<BattleAmount>($"{where} must be {words} (a range: the smaller first)");
                    }
                    return new BattleAmount(null, from, to);
                }
                case JsonValueKind.String:
                {
                    if (ReadExpressionText(value.GetString()!, where, asCondition: false) is not { } expression)
                    {
                        return null;
                    }
                    if (expression.IsConstant && (expression.ConstantValue < low || expression.ConstantValue > high))
                    {
                        return Fail<BattleAmount>($"{where} must be {words}");
                    }
                    return new BattleAmount(expression, low, high);
                }
                default:
                    return Fail<BattleAmount>($"{where} must be {words}");
            }
        }

        /// <summary>An expression's text (see <see cref="ReadExpression"/>), with the mod's declared state.</summary>
        private CardExpression? ReadExpressionText(string text, string where, bool asCondition)
        {
            if (CardExpression.Parse(text, asCondition, out var problem, state, quests) is not { } expression)
            {
                return Fail<CardExpression>($"{where}: \"{text}\" {problem}");
            }
            if (expression.UsesChosen)
            {
                _chosenAt ??= where;
            }
            // best(...) and worst(...) in an expression read a member without choosing one
            return expression;
        }

        /// <summary>A skill's or an attribute's identifier (<c>Religion</c>, <c>DivineFavor</c>).</summary>
        private CardMeasure? ReadMeasure(JsonElement value, string where, bool skill)
        {
            var word = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            var measure = word is null ? null : skill ? CardMeasure.SkillOf(word) is { } k ? new CardMeasure(true, k) : null
                : CardMeasure.AttributeOf(word) is { } a ? new CardMeasure(false, a) : null;
            return measure ?? Fail<CardMeasure>(skill
                ? $"{where} must be one of the game's skills: {string.Join(", ", Enum.GetNames<Core.Characters.Skill>())}"
                : $"{where} must be one of the game's attributes: {string.Join(", ", Enum.GetNames<Core.Characters.Attribute>())}");
        }

        /// <summary>The actions of a <c>do</c> and the keys that may go with each.</summary>
        private static readonly Dictionary<string, string[]> ActionKeys = new()
        {
            ["giveItem"] = ["count", "quality", "to"],
            ["takeItem"] = ["count", "from"],
            ["loseItems"] = [],
            ["keepItems"] = ["percent"],
            ["teachSaint"] = ["to"],
            ["teachFormula"] = ["grade", "to"],
            ["addSkill"] = ["by", "to"],
            ["addAttribute"] = ["by", "to"],
            ["practice"] = ["who", "success"],
            ["injure"] = ["strength", "endurance", "times"],
            ["heal"] = ["attribute", "percent"],
            ["days"] = [],
            ["until"] = [],
            ["reputation"] = ["at"],
            ["fame"] = [],
            ["set"] = ["to", "at", "for"],
            ["clear"] = ["at"],
            ["rejoin"] = [],
            ["dropAway"] = [],
            ["startQuest"] = ["expires", "entry"],
            ["journal"] = ["entry"],
            ["endQuest"] = ["outcome", "entry", "forget"],
        };

        /// <summary>The longest a card may pass in days.</summary>
        public const int MaxDays = 30;

        /// <summary>The largest step of a reputation change (the game's cards go up to 50).</summary>
        public const int MaxReputationStep = 50;

        /// <summary>
        /// A page's or an option's <c>do</c>: an object (money, hours, a sound and at most one item or saint action, done in that order),
        /// or a list of such objects, done in the list's order (one sound in all).
        /// </summary>
        private CardEffects? ReadEffects(JsonElement holder, string where)
        {
            if (!holder.TryGetProperty("do", out var effects))
            {
                return CardEffects.None;
            }
            if (effects.ValueKind == JsonValueKind.Array)
            {
                if (effects.GetArrayLength() is 0 or > 20)
                {
                    return Fail<CardEffects>($"{where}: a \"do\" list holds 1 to 20 objects");
                }
                var actions = new List<CardAction>();
                string? listSound = null;
                var n = 0;
                foreach (var part in effects.EnumerateArray())
                {
                    if (ReadEffectObject(part, $"{where}, \"do\" {++n}") is not { } one)
                    {
                        return null;
                    }
                    if (one.Sound is not null && listSound is not null)
                    {
                        return Fail<CardEffects>($"{where}: a \"do\" list plays one sound");
                    }
                    listSound ??= one.Sound;
                    if (one.Pfennigs != 0)
                    {
                        actions.Add(new CardAction.Money(one.Pfennigs));
                    }
                    if (one.Hours != 0)
                    {
                        actions.Add(new CardAction.Hours(one.Hours));
                    }
                    actions.AddRange(one.Actions);
                }
                return new CardEffects { Sound = listSound, Actions = actions };
            }
            return ReadEffectObject(effects, $"{where}, \"do\"");
        }

        /// <summary>One object of a <c>do</c> (see <see cref="ReadEffects"/>).</summary>
        private CardEffects? ReadEffectObject(JsonElement effects, string where)
        {
            if (effects.ValueKind != JsonValueKind.Object)
            {
                return Fail<CardEffects>($"{where} must be an object (or a list of them)");
            }
            var named = effects.EnumerateObject().Select(p => p.Name).Where(ActionKeys.ContainsKey).ToList();
            if (named.Count > 1)
            {
                return Fail<CardEffects>($"{where} holds one of {string.Join(", ", ActionKeys.Keys)}; for more, make \"do\" a list");
            }
            var extra = named.Count == 1 ? ActionKeys[named[0]] : [];
            foreach (var property in effects.EnumerateObject())
            {
                if (!MoneyKeys.Contains(property.Name) && property.Name is not ("hours" or "sound") && !ActionKeys.ContainsKey(property.Name) && !extra.Contains(property.Name))
                {
                    var goesWith = ActionKeys.FirstOrDefault(a => a.Value.Contains(property.Name)).Key;
                    return Fail<CardEffects>(goesWith is null
                        ? $"{where} knows florins, groschen, pfennigs, hours, sound, {string.Join(", ", ActionKeys.Keys)}, not \"{property.Name}\""
                        : $"{where}: \"{property.Name}\" goes with {string.Join(" or ", ActionKeys.Where(a => a.Value.Contains(property.Name)).Select(a => $"\"{a.Key}\""))}");
                }
            }
            CardAction? action = null;
            if (named.Count == 1 && (action = ReadAction(effects, named[0], where)) is null)
            {
                return null;
            }
            var money = Pfennigs(effects, where);
            var hours = Whole(effects, "hours", 0, 0, MaxHours, where);
            // a sound of the mod (mod:<id>/<file>.ogg or .wav), played as the page shows or the option is chosen; it changes nothing
            string? sound = null;
            if (effects.TryGetProperty("sound", out var s))
            {
                if (s.ValueKind != JsonValueKind.String)
                {
                    return Fail<CardEffects>($"{where}: \"sound\" must name a sound of the mod (mod:<id>/<file>.ogg or .wav)");
                }
                if (ModFileNames.Resolve(folder, mod, s.GetString()!, ModFileNames.SoundExtensions, out var problem) is not { } file)
                {
                    return Fail<CardEffects>($"{where}: \"sound\": {problem}");
                }
                sound = file.Path;
            }
            return money is null || hours is null ? null : new CardEffects(money.Value, hours.Value) { Sound = sound, Actions = action is null ? [] : [action] };
        }

        /// <summary>The item or saint action <paramref name="key"/> of a <c>do</c> object, with its keys.</summary>
        private CardAction? ReadAction(JsonElement effects, string key, string where)
        {
            var value = effects.GetProperty(key);
            var at = $"{where}: \"{key}\"";
            CardWho? WhoOf(string word, CardWho fallback, params WhoKind[] allowed) =>
                effects.TryGetProperty(word, out var w) ? ReadWho(w, $"{where}: \"{word}\"", allowed) : fallback;
            switch (key)
            {
                case "giveItem":
                {
                    var code = ReadId(value, "item", ItemCodes, at);
                    var count = Whole(effects, "count", 1, 1, MaxItemCount, where);
                    int? quality = effects.TryGetProperty("quality", out _) ? Whole(effects, "quality", 0, 1, 99, where) : null;
                    var to = WhoOf("to", CardWho.Leader, OneOrParty);
                    if (code is null || count is null || effects.TryGetProperty("quality", out _) && quality is null || to is null)
                    {
                        return null;
                    }
                    return new CardAction.GiveItem(code.Value, count.Value, quality, to);
                }
                case "takeItem":
                {
                    var code = ReadId(value, "item", ItemCodes, at);
                    var count = Whole(effects, "count", 1, 1, MaxItemCount, where);
                    var from = WhoOf("from", CardWho.Leader, WhoKind.Leader, WhoKind.Anyone, WhoKind.Member, WhoKind.Best, WhoKind.Worst, WhoKind.Chosen);
                    return code is null || count is null || from is null ? null : new CardAction.TakeItem(code.Value, count.Value, from);
                }
                case "loseItems":
                    return ReadWho(value, at, OneOrParty) is { } loser ? new CardAction.LoseItems(loser) : null;
                case "keepItems":
                {
                    var keeper = ReadWho(value, at, OneOrParty);
                    if (!effects.TryGetProperty("percent", out _))
                    {
                        return Fail<CardAction>($"{where}: \"keepItems\" needs \"percent\", the chance in 100 that each stack is kept");
                    }
                    var percent = Whole(effects, "percent", 0, 0, 100, where);
                    return keeper is null || percent is null ? null : new CardAction.KeepItems(keeper, percent.Value);
                }
                case "teachSaint":
                {
                    var saint = ReadId(value, "saint", SaintCount, at);
                    var to = WhoOf("to", CardWho.Leader, OneOrParty);
                    return saint is null || to is null ? null : new CardAction.TeachSaint(saint.Value, to);
                }
                case "teachFormula":
                {
                    // a game formula, or a mod's new potion's formula of one grade (release 1.3 step R5c)
                    var formula = ReadFormula(value, effects, at, where);
                    var to = WhoOf("to", CardWho.Leader, OneOrParty);
                    return formula is null || to is null ? null : new CardAction.TeachFormula(formula.Value, to);
                }
                case "addSkill":
                case "addAttribute":
                {
                    var skill = key == "addSkill";
                    var measure = ReadMeasure(value, at, skill);
                    if (!effects.TryGetProperty("by", out _))
                    {
                        return Fail<CardAction>($"{where}: \"{key}\" needs \"by\", how much it changes (-99 to 99, not 0)");
                    }
                    var by = Whole(effects, "by", 0, -99, 99, where);
                    var to = WhoOf("to", CardWho.Leader, OneOrParty);
                    if (measure is null || by is null || to is null)
                    {
                        return null;
                    }
                    if (by == 0)
                    {
                        return Fail<CardAction>($"{where}: \"by\" must not be 0");
                    }
                    return skill ? new CardAction.AddSkill(measure.Index, by.Value, to) : new CardAction.AddAttribute(measure.Index, by.Value, to);
                }
                case "practice":
                {
                    var measure = ReadMeasure(value, at, skill: true);
                    var who = WhoOf("who", CardWho.Leader, OneOrParty);
                    var success = true;
                    if (effects.TryGetProperty("success", out var s))
                    {
                        if (s.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            return Fail<CardAction>($"{where}: \"success\" must be true or false");
                        }
                        success = s.ValueKind == JsonValueKind.True;
                    }
                    return measure is null || who is null ? null : new CardAction.PracticeSkill(measure.Index, success, who);
                }
                case "injure":
                {
                    var who = ReadWho(value, at, OneOrParty);
                    var strength = Whole(effects, "strength", 0, 0, 99, where);
                    var endurance = Whole(effects, "endurance", 0, 0, 99, where);
                    var times = Whole(effects, "times", 10, 1, 100, where);
                    return who is null || strength is null || endurance is null || times is null
                        ? null
                        : new CardAction.Injure(who, strength.Value, endurance.Value, times.Value);
                }
                case "heal":
                {
                    var who = ReadWho(value, at, OneOrParty);
                    var attribute = effects.TryGetProperty("attribute", out var a)
                        ? ReadMeasure(a, $"{where}: \"attribute\"", skill: false)
                        : new CardMeasure(false, (int)Core.Characters.Attribute.Endurance);
                    if (!effects.TryGetProperty("percent", out _))
                    {
                        return Fail<CardAction>($"{where}: \"heal\" needs \"percent\", how much of what is lacking comes back (1 to 100)");
                    }
                    var percent = Whole(effects, "percent", 0, 1, 100, where);
                    return who is null || attribute is null || percent is null ? null : new CardAction.Heal(who, attribute.Index, percent.Value);
                }
                case "days":
                    return TryReadInt(value, out var days) && days is >= 1 and <= MaxDays
                        ? new CardAction.Days(days)
                        : Fail<CardAction>($"{at} must be a whole number of days from 1 to {MaxDays}");
                case "until":
                    return TryReadInt(value, out var hour) && hour is >= 0 and <= 23
                        ? new CardAction.Until(hour)
                        : Fail<CardAction>($"{at} must be an hour from 0 to 23");
                case "reputation":
                {
                    if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2
                        || !TryReadInt(value[0], out var low) || !TryReadInt(value[1], out var high)
                        || low == 0 || Math.Sign(low) != Math.Sign(high) || Math.Abs(low) > Math.Abs(high) || Math.Abs(high) > MaxReputationStep)
                    {
                        return Fail<CardAction>($"{at} must be two whole numbers of the same sign, the smaller first, at most {MaxReputationStep}: "
                            + "[1, 3] raises the standing by 1 to 3, [-1, -2] lowers it by 1 to 2");
                    }
                    var place = CardPlace.Here;
                    if (effects.TryGetProperty("at", out var placeValue))
                    {
                        if (ReadPlace(placeValue, $"{where}: \"at\"") is not { } named)
                        {
                            return null;
                        }
                        place = named;
                    }
                    return new CardAction.Reputation(low, high, place);
                }
                case "set":
                case "clear":
                    return ReadStateAction(effects, value, key, where, at);
                // a quest of the mod: started with a deadline or none, its journal moved on, ended (docs/MODS.md "Quests")
                case "startQuest":
                case "journal":
                case "endQuest":
                    return ReadQuestAction(effects, value, key, where, at);
                // after a battle: the members away come back, or leave for good (docs/MODS.md "Battles")
                case "rejoin":
                case "dropAway":
                    return value.ValueKind == JsonValueKind.True
                        ? key == "rejoin" ? new CardAction.Rejoin() : new CardAction.DropAway()
                        : Fail<CardAction>($"{at} must be true");
                default:
                    return TryReadInt(value, out var size) && size is >= -4 and <= 5 and not 0
                        ? new CardAction.Fame(size)
                        : Fail<CardAction>($"{at} must be a prize size from 1 to 5 (3, 10, 25, 64 or 200 fame), or a cost from -1 to -4");
            }
        }

        /// <summary>
        /// <c>set</c> (with <c>to</c>, and <c>at</c>, <c>for</c>) or <c>clear</c> (with <c>at</c>): a value the mod declared in its
        /// <c>state</c>. <c>to</c> is true or false for a flag, a whole number for a counter or a date, or an expression of the same
        /// kind ("state.visits + 1", "today"); <c>for</c> is <c>{ "days": N }</c> or <c>{ "hours": N }</c>, at most a year.
        /// </summary>
        private CardAction? ReadStateAction(JsonElement effects, JsonElement name, string key, string where, string at)
        {
            if (ReadStateName(name, at) is not { } value || ReadStatePlace(effects, value, where, out var place) is false)
            {
                return null;
            }
            if (key == "clear")
            {
                // "to" and "for" go with "set" only: the effect's keys were checked before (ActionKeys)
                return new CardAction.ClearState(value, place);
            }
            if (!effects.TryGetProperty("to", out var to))
            {
                return Fail<CardAction>($"{where}: \"set\" needs \"to\", the new value");
            }
            var flag = value.Kind == StateKind.Flag;
            var text = to.ValueKind switch
            {
                JsonValueKind.True when flag => "true",
                JsonValueKind.False when flag => "false",
                JsonValueKind.Number when !flag && TryReadInt(to, out var number) => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
                JsonValueKind.String => to.GetString(),
                _ => null,
            };
            if (text is null)
            {
                return Fail<CardAction>(flag
                    ? $"{where}: \"to\" of the flag \"{value.Name}\" must be true, false or an expression that says yes or no"
                    : $"{where}: \"to\" of the {value.KindWord} \"{value.Name}\" must be a whole number or an expression that gives one");
            }
            if (ReadExpressionText(text, $"{where}: \"to\"", asCondition: flag) is not { } expression)
            {
                return null;
            }
            int? hours = null;
            if (effects.TryGetProperty("for", out var time))
            {
                var days = time.ValueKind == JsonValueKind.Object && time.TryGetProperty("days", out var d) && TryReadInt(d, out var n) ? n * 24L : (long?)null;
                var only = time.ValueKind == JsonValueKind.Object ? time.EnumerateObject().Count() : 0;
                long? count = only == 1 ? days ?? (time.TryGetProperty("hours", out var h) && TryReadInt(h, out var m) ? m : null) : null;
                if (count is not { } c || c < 1 || c > StateValue.MaxForHours)
                {
                    return Fail<CardAction>($"{where}: \"for\" must be {{ \"days\": N }} (1 to 365) or {{ \"hours\": N }} (1 to {StateValue.MaxForHours})");
                }
                hours = (int)c;
            }
            return new CardAction.SetState(value, expression, place, hours);
        }

        /// <summary>
        /// <c>startQuest</c> (with <c>expires</c>, <c>entry</c>), <c>journal</c> (with <c>entry</c>) or <c>endQuest</c> (with
        /// <c>outcome</c>, <c>entry</c>, <c>forget</c>): a quest the mod declared in its <c>quests</c>. <c>expires</c> is
        /// <c>{ "days": N }</c> or <c>{ "hours": N }</c>, at most a year; <c>entry</c> names one of the quest's journal entries;
        /// <c>outcome</c> is "done" or "failed", needed unless <c>forget</c> is true.
        /// </summary>
        private CardAction? ReadQuestAction(JsonElement effects, JsonElement id, string key, string where, string at)
        {
            if (id.ValueKind != JsonValueKind.String || !quests.TryGetValue(id.GetString()!, out var quest))
            {
                return Fail<CardAction>(quests.Count == 0
                    ? $"{at} names a quest the mod declares in its \"quests\", and this mod declares none"
                    : $"{at} must name a quest the mod declares ({string.Join(", ", quests.Keys)})");
            }
            string? entry = null;
            if (effects.TryGetProperty("entry", out var e))
            {
                if (e.ValueKind != JsonValueKind.String || quest.Entry(e.GetString()!) is null)
                {
                    return Fail<CardAction>($"{where}: \"entry\" must be one of the journal entries of the quest \"{quest.Id}\" ({string.Join(", ", quest.Entries.Select(x => x.Name))})");
                }
                entry = e.GetString();
            }
            switch (key)
            {
                case "startQuest":
                {
                    int? hours = null;
                    if (effects.TryGetProperty("expires", out var time))
                    {
                        var only = time.ValueKind == JsonValueKind.Object ? time.EnumerateObject().Count() : 0;
                        long? count = only != 1 ? null
                            : time.TryGetProperty("days", out var d) && TryReadInt(d, out var n) ? n * 24L
                            : time.TryGetProperty("hours", out var h) && TryReadInt(h, out var m) ? m : null;
                        if (count is not { } c || c < 1 || c > QuestDeclaration.MaxDeadlineHours)
                        {
                            return Fail<CardAction>($"{where}: \"expires\" must be {{ \"days\": N }} (1 to 365) or {{ \"hours\": N }} (1 to {QuestDeclaration.MaxDeadlineHours})");
                        }
                        hours = (int)c;
                    }
                    return new CardAction.StartQuest(quest, hours, entry ?? quest.Entries[0].Name);
                }
                case "journal":
                    return entry is null
                        ? Fail<CardAction>($"{where}: \"journal\" needs \"entry\", the journal entry the quest moves on to")
                        : new CardAction.QuestJournal(quest, entry);
                default:
                {
                    var forget = false;
                    if (effects.TryGetProperty("forget", out var f))
                    {
                        if (f.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                        {
                            return Fail<CardAction>($"{where}: \"forget\" must be true or false");
                        }
                        forget = f.ValueKind == JsonValueKind.True;
                    }
                    Core.QuestStatus? outcome = effects.TryGetProperty("outcome", out var o) && o.ValueKind == JsonValueKind.String
                        ? o.GetString() switch { "done" => Core.QuestStatus.Done, "failed" => Core.QuestStatus.Failed, _ => null }
                        : null;
                    if (effects.TryGetProperty("outcome", out _) && outcome is null || outcome is null && !forget)
                    {
                        return Fail<CardAction>($"{where}: \"endQuest\" needs \"outcome\": \"done\" or \"failed\" (or \"forget\": true, which starts it afresh)");
                    }
                    if (forget && entry is not null)
                    {
                        return Fail<CardAction>($"{where}: a quest forgotten keeps no journal, so \"entry\" does not go with \"forget\"");
                    }
                    return new CardAction.EndQuest(quest, outcome ?? Core.QuestStatus.Failed, entry, forget);
                }
            }
        }

        /// <summary>A place: <c>"here"</c>, <c>"city:N"</c> (0 to 91) or <c>"place:N"</c> (0 to 413).</summary>
        private CardPlace? ReadPlace(JsonElement value, string where)
        {
            if (value.ValueKind == JsonValueKind.String && value.GetString() == "here")
            {
                return CardPlace.Here;
            }
            var word = value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
            var kind = word.StartsWith("city:", StringComparison.Ordinal) ? "city" : "place";
            var count = kind == "city" ? Core.World.Location.CityCount : CardPlace.PlaceCount;
            if (word.StartsWith(kind + ":", StringComparison.Ordinal))
            {
                return ReadId(value, kind, count, where) is { } index ? new CardPlace(index) : null;
            }
            return Fail<CardPlace>($"{where} must be \"here\", \"city:0\" to \"city:{Core.World.Location.CityCount - 1}\", or \"place:0\" to \"place:{CardPlace.PlaceCount - 1}\"");
        }

        /// <summary>florins, groschen and pfennigs of an object as one sum of pfennigs (each may be negative).</summary>
        private int? Pfennigs(JsonElement holder, string where)
        {
            if (holder.ValueKind != JsonValueKind.Object)
            {
                return FailNumber($"{where} must be an object");
            }
            long total = 0;
            foreach (var (key, worth) in new[] { ("florins", 240), ("groschen", 12), ("pfennigs", 1) })
            {
                if (holder.TryGetProperty(key, out var v))
                {
                    if (!TryReadInt(v, out var count))
                    {
                        return FailNumber($"{where}: \"{key}\" must be a whole number");
                    }
                    total += (long)count * worth;
                }
            }
            if (Math.Abs(total) > MaxPfennigs)
            {
                return FailNumber($"{where}: at most 1000 florins");
            }
            return (int)total;
        }

        private CardTarget? ReadTarget(JsonElement holder, string key, string where, bool overrides)
        {
            if (!holder.TryGetProperty(key, out var v))
            {
                return Fail<CardTarget>($"{where} needs \"{key}\": a page id, a card number, \"original\" or \"previous\"");
            }
            if (v.ValueKind == JsonValueKind.Number)
            {
                return TryReadInt(v, out var card) && card is >= 0 and <= CardRegistry.LastModCard
                    ? new CardTarget.Card(card)
                    : Fail<CardTarget>($"{where}: \"{key}\" card numbers are 0 to {CardRegistry.LastModCard}");
            }
            if (v.ValueKind != JsonValueKind.String || v.GetString() is not { Length: > 0 } word)
            {
                return Fail<CardTarget>($"{where}: \"{key}\" must be a page id, a card number, \"original\" or \"previous\"");
            }
            return word switch
            {
                "original" when !overrides => Fail<CardTarget>($"{where}: \"original\" is only for a card that overrides one of the game's"),
                "original" => new CardTarget.Original(),
                "previous" => new CardTarget.Previous(),
                _ => new CardTarget.Page(word),
            };
        }

        private int? Whole(JsonElement holder, string key, int fallback, int low, int high, string where)
        {
            if (!holder.TryGetProperty(key, out var v))
            {
                return fallback;
            }
            return TryReadInt(v, out var value) && value >= low && value <= high ? value : FailNumber($"{where}: \"{key}\" must be a whole number from {low} to {high}");
        }

        /// <summary>A text as the card font's bytes: printable ASCII and line breaks; $Name inserts a value as in the game's texts.</summary>
        private byte[]? Bytes(string text, string where)
        {
            var at = text.AsSpan().IndexOfAnyExceptInRange(' ', '~');
            while (at >= 0 && text[at] == '\n')
            {
                var rest = text.AsSpan(at + 1).IndexOfAnyExceptInRange(' ', '~');
                at = rest < 0 ? -1 : at + 1 + rest;
            }
            if (at >= 0)
            {
                return Fail<byte[]>($"{where}: the text may hold printable ASCII and line breaks only, not U+{(int)text[at]:X4}");
            }
            return Encoding.ASCII.GetBytes(text);
        }

        private T? Fail<T>(string why) where T : class
        {
            Problems.Add($"{_where}: {why}");
            return null;
        }

        private DataCardDefinition? Fail(string why) => Fail<DataCardDefinition>(why);

        private int? FailNumber(string why)
        {
            Problems.Add($"{_where}: {why}");
            return null;
        }
    }
}
