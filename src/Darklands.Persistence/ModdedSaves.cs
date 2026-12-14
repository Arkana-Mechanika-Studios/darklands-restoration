using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>What the running game tells the save folder about its mods (null on a <see cref="SaveFolder"/>: none, Classic).</summary>
public sealed class SaveMods
{
    /// <summary>The mods loaded now, with a card registered.</summary>
    public IReadOnlyList<ModMark> Active { get; init; } = [];

    /// <summary>
    /// The game's card (0..365) the original save format names for a mod's new card, null when no mod has that number.
    /// Called only for numbers above <see cref="OriginalSaves.LastOriginalCard"/>.
    /// </summary>
    public Func<int, int?> SavedCardOf { get; init; } = _ => null;

    /// <summary>True when a card of that number can run now (a mod's new card read back from a companion file).</summary>
    public Func<int, bool> HasCard { get; init; } = number => number <= OriginalSaves.LastOriginalCard;

    /// <summary>The kinds of record each loaded mod changes ("item", "city"), by mod id: the companion file records them.</summary>
    public IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)> Records { get; init; } = [];

    /// <summary>The values each loaded mod declares in its <c>state</c>, by mod id (a mod that declares none is not listed).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>> State { get; init; } = new Dictionary<string, IReadOnlyList<ModStateDeclaration>>();

    /// <summary>The quests each loaded mod declares, by mod id (release 1.3 V6; a mod that declares none is not listed).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<ModQuestDeclaration>> Quests { get; init; } = new Dictionary<string, IReadOnlyList<ModQuestDeclaration>>();

    /// <summary>The loaded mods' new items (release 1.3 step R5): a save writes their stand-ins, a load puts them back (<see cref="NewItemSaves"/>).</summary>
    public IReadOnlyList<SavedNewItem> NewItems { get; init; } = [];

    /// <summary>
    /// The loaded mods' new saints (release 1.3 step R5b): a save takes them out of the .SAV and lists who knows them, a load makes them
    /// known again (<see cref="NewSaintSaves"/>).
    /// </summary>
    public IReadOnlyList<SavedNewSaint> NewSaints { get; init; } = [];

    /// <summary>
    /// The loaded mods' new potions (release 1.3 step R5c): a save lists the new formulae the characters know and writes a brew under way
    /// as its base's, a load makes them the new potions' again (<see cref="NewFormulaSaves"/>). The potions themselves are new items.
    /// </summary>
    public IReadOnlyList<SavedNewPotion> NewPotions { get; init; } = [];
}

/// <summary>What a saved game's companion file changed while it loaded, and what it could not do.</summary>
/// <param name="MissingMods">Mods the game was saved with that are not loaded now: it goes on without them, at the game's cards the save names.</param>
/// <param name="Problem">Why the companion file was not used (unreadable, or it belongs to an earlier save of that name), else null.</param>
/// <param name="StateNotes">The mods' saved values that were dropped (a mod updated since: the name is no longer declared, or is now
/// of another kind or scope), one line each for the log; empty when none.</param>
public sealed record ModdedLoad(IReadOnlyList<ModMark> MissingMods, string? Problem, IReadOnlyList<string>? StateNotes = null)
{
    public static readonly ModdedLoad None = new([], null);

    /// <summary>
    /// The places mods loaded now that the game was not started with (release 1.3 R6): a saved game keeps its own places, so theirs
    /// reach new games only; the player is told once as the game loads.
    /// </summary>
    public IReadOnlyList<string> PlacesLater { get; init; } = [];

    /// <summary>The lines of <see cref="StateNotes"/> (none when null).</summary>
    public IReadOnlyList<string> Notes => StateNotes ?? [];

    /// <summary>
    /// The mods loaded now at another version, or with other files (content hash), than when the game was saved (mod spec §8): the
    /// game goes on with each as it is now, and the player is told.
    /// </summary>
    public IReadOnlyList<ChangedMod> ChangedMods { get; init; } = [];
}

/// <summary>A mod of a saved game that is loaded now at another version or with other files: as saved, and as loaded now.</summary>
public sealed record ChangedMod(ModMark Saved, ModMark Now)
{
    /// <summary>The change in words, for the log: the versions, and the start of each content hash when only the files differ.</summary>
    public override string ToString() =>
        Saved.Version != Now.Version
            ? $"{Now.Name}: saved at version {Saved.Version}, loaded now at {Now.Version}"
            : $"{Now.Name} {Now.Version}: its files differ from when the game was saved (content hash {Short(Saved.Hash)} then, {Short(Now.Hash)} now)";

    /// <summary>The change in a few words for the notice the player reads: "The wayside shrine 1.3, now 1.3.0" (or "…, changed").</summary>
    public string NoticeLine => Saved.Version != Now.Version ? $"{Now.Name} {Saved.Version}, now {Now.Version}" : $"{Now.Name} {Now.Version}, changed";

    private static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
}

/// <summary>
/// The companion file of a saved game with mods (SAVES\DKSAVEn.MODS.JSON beside DKSAVEn.SAV): which mods the game was saved
/// with and played with, the card numbers above 365 the .SAV could not hold, the kinds of record each mod changes (what was
/// different in the game when it was saved; the records themselves are the mod's, read again when the game is loaded with it), and
/// each mod's own state (<see cref="ModStates"/>: its flags, counters and dates, under its id). The .SAV itself stays in the original format and
/// names only the game's cards, so the original game (and the restoration without the mod) loads it. A game without mods writes
/// none: its rules are in the .SAV (<see cref="RulesRecord"/>).
/// </summary>
/// <remarks>
/// New code (no original). The file carries the SHA-256 of its .SAV: when the .SAV was replaced since (the original game
/// deleted it and saved again under that name), the companion file is ignored. A build before 1.2 wrote a <c>rules</c> object here
/// for a while; no release shipped it, so it is neither written nor read (a file that has one loads as if it had not).
/// </remarks>
public static class ModdedSaves
{
    /// <summary>The companion file's ending, after the save's name less ".SAV".</summary>
    public const string Ending = ".MODS.JSON";

    public const int Format = 1;

    /// <summary>The mod spec's major version this program reads mods under, written as the companion file's <c>spec</c> (mod spec §8).</summary>
    public const int SpecVersion = 1;

    /// <summary>The mods each game being played has been played with (kept beside the game, not in its state: the state is the original's).</summary>
    private static readonly ConditionalWeakTable<GameState, List<ModMark>> Used = new();

    /// <summary>
    /// The mods this game has been played with: empty for a game of the game's own cards only (Classic). Not in the original
    /// save format: the companion file keeps it, so a game stays marked modded after the mod is gone.
    /// </summary>
    public static IReadOnlyList<ModMark> ModsUsed(GameState state) => Used.TryGetValue(state, out var marks) ? marks : [];

    /// <summary>Marks a game as played with these mods (each mod and version once).</summary>
    public static void MarkUsed(GameState state, IEnumerable<ModMark> marks)
    {
        foreach (var mark in marks)
        {
            var used = Used.GetValue(state, _ => []);
            if (!used.Any(m => m.Id == mark.Id && m.Version == mark.Version))
            {
                used.Add(mark);
            }
        }
    }

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The companion file's name for a saved game's name ("DKSAVE3.SAV" gives "DKSAVE3.MODS.JSON").</summary>
    public static string CompanionOf(string savName)
    {
        var stem = savName.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) ? savName[..^4] : savName;
        return (stem + Ending).ToUpperInvariant();
    }

    /// <summary>The four card numbers of a game as its header holds them: the card, the two remembered ones and the previous one.</summary>
    public static int[] CardsOf(GameState state) => [state.CurrentCard, state.SavedCard, state.SavedCard2, state.PreviousCard];

    private static readonly string[] CardKeys = ["current", "saved", "saved2", "previous"];

    /// <summary>The companion file's text for a game just saved as <paramref name="sav"/> under <paramref name="savName"/>.</summary>
    /// <param name="cards">The game's real card numbers (<see cref="CardsOf"/>), those above 365 included.</param>
    /// <param name="active">The mods loaded now.</param>
    /// <param name="records">The kinds of record each loaded mod changes (a mod that changes none is not listed).</param>
    /// <param name="declared">The values each loaded mod declares (<see cref="SaveMods.State"/>), written beside its state.</param>
    /// <param name="items">Where the .SAV holds a stand-in for a new item (<see cref="NewItemSaves"/>), written as <c>items</c>.</param>
    /// <param name="saints">The new saints the characters know (<see cref="NewSaintSaves"/>), written as <c>saints</c> with those of mods not loaded now.</param>
    /// <param name="formulae">The new formulae the characters know (<see cref="NewFormulaSaves"/>), written as <c>formulae</c> with those of mods not loaded now.</param>
    /// <param name="brews">The brews of new potions under way, which the .SAV holds as their bases' (<see cref="NewFormulaSaves"/>), written as <c>brews</c>.</param>
    public static string Write(GameState state, byte[] sav, string savName, int[] cards, IReadOnlyList<ModMark> active,
        IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)>? records = null,
        IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>>? declared = null, IReadOnlyList<StoodIn>? items = null,
        IReadOnlyList<KnownNewSaint>? saints = null, IReadOnlyList<KnownNewFormula>? formulae = null, IReadOnlyList<BrewOfNewPotion>? brews = null)
    {
        var header = SaveFile.Parse(sav).Header;
        var saved = new JsonObject();
        var real = new JsonObject();
        for (var i = 0; i < CardKeys.Length; i++)
        {
            real[CardKeys[i]] = cards[i];
            saved[CardKeys[i]] = (int)RecordBytes.Word(header, OriginalSaves.CardFieldOffsets[i]);
        }
        // a mark's content hash (mod spec §8, release 1.3 L1) only when known, so a mod not read from a folder writes as before
        static JsonArray MarksToJson(IEnumerable<ModMark> marks) =>
            new(marks.Select(m =>
            {
                var mark = new JsonObject { ["id"] = m.Id, ["name"] = m.Name, ["version"] = m.Version };
                if (m.Hash.Length > 0)
                {
                    mark["hash"] = m.Hash;
                }
                return (JsonNode)mark;
            }).ToArray());
        var file = new JsonObject
        {
            ["format"] = Format,
            // the mod spec's major version the mods were read under (mod spec §8, release 1.3 L1)
            ["spec"] = SpecVersion,
            ["modded"] = active.Count > 0 || ModsUsed(state).Count > 0,
            ["note"] = "Written by the Darklands Restoration beside a game saved with mods. The .SAV is in the original format and names only the game's own cards (savedAs); this file keeps the mods' card numbers (cards).",
            ["save"] = savName.ToUpperInvariant(),
            ["sha256"] = Convert.ToHexString(SHA256.HashData(sav)),
            ["mods"] = MarksToJson(active),
            ["playedWith"] = MarksToJson(ModsUsed(state)),
            ["cards"] = real,
            ["savedAs"] = saved,
        };
        // the kinds of record the mods change, by mod (only when one does: a card mod's companion file stays as before)
        if (records is { Count: > 0 })
        {
            var changed = new JsonObject();
            foreach (var (mod, kinds) in records)
            {
                changed[mod] = new JsonArray(kinds.Select(k => (JsonNode)JsonValue.Create(k)!).ToArray());
            }
            file["records"] = changed;
        }
        // the new items the .SAV holds as their stand-ins (release 1.3 R5; only when there is one)
        if (items is { Count: > 0 })
        {
            file["items"] = NewItemSaves.ToJson(items);
        }
        // the new saints the characters know (release 1.3 R5b; only when one does, or a mod not loaded now had one)
        if (NewSaintSaves.ToJson(state, saints ?? [], active) is { Count: > 0 } known)
        {
            file["saints"] = known;
        }
        // the new formulae the characters know, and the brews of new potions under way (release 1.3 R5c; only when there is one)
        if (NewFormulaSaves.KnownToJson(state, formulae ?? [], active) is { Count: > 0 } knownFormulae)
        {
            file["formulae"] = knownFormulae;
        }
        if (brews is { Count: > 0 })
        {
            file["brews"] = NewFormulaSaves.BrewsToJson(brews);
        }
        // the mods' own state (only when a mod holds a value: a card mod without state writes the file as before)
        if (StateToJson(state, active, declared) is { Count: > 0 } kept)
        {
            file["state"] = kept;
        }
        // a game saved in the cards a mod's encounter on the road started (release 1.3 V7): back on the map, the party is in the wilderness
        if (ModStates.EncounterUnderWay(state))
        {
            file["encounterUnderWay"] = true;
        }
        // the mods whose places the game was started with, and the places leading to a mod's new card, which the .SAV holds as the
        // card's savesAs (release 1.3 R6; only when there is one)
        if (ModStates.PlacesFrom(state) is { Count: > 0 } placesFrom)
        {
            file["placesFrom"] = new JsonArray([.. placesFrom.Select(m => (JsonNode)JsonValue.Create(m)!)]);
        }
        if (PlaceCardsToJson(state) is { Count: > 0 } placeCards)
        {
            file["placeCards"] = placeCards;
        }
        return file.ToJsonString(IndentedJson);
    }

    /// <summary>
    /// The places whose arrival or encounter card is a mod's new card (above 365), by place number: <c>{ "12": { "arrivalCard": 366 } }</c>.
    /// A game card that later writes the field replaces the number in play, so the entry is gone at the next save (R6 Q18).
    /// </summary>
    private static JsonObject PlaceCardsToJson(GameState state)
    {
        var all = new JsonObject();
        foreach (var place in state.Locations)
        {
            var one = new JsonObject();
            if (place.ArrivalCard > OriginalSaves.LastOriginalCard)
            {
                one[ArrivalCardKey] = place.ArrivalCard;
            }
            if (place.EncounterCard > OriginalSaves.LastOriginalCard)
            {
                one[EncounterCardKey] = place.EncounterCard;
            }
            if (one.Count > 0)
            {
                all[place.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)] = one;
            }
        }
        return all;
    }

    /// <summary>The mods loaded now that change places (release 1.3 R6) but are not among those the game was started with.</summary>
    public static IReadOnlyList<string> PlacesLater(SaveMods? mods, IReadOnlyCollection<string> placesFrom) =>
        [.. (mods?.Records ?? []).Where(r => r.Kinds.Contains("place") && !placesFrom.Contains(r.Mod)).Select(r => r.Mod)];

    /// <summary>The log line for a places mod the game was not started with.</summary>
    public static string PlacesLaterNote(string mod) => $"{mod}: its places reach new games only; this game was started without them and keeps the game's places";

    private const string ArrivalCardKey = "arrivalCard";
    private const string EncounterCardKey = "encounterCard";

    /// <summary>
    /// Puts back the places' new cards the companion file lists, where the card can run now (its mod is loaded); a place whose card
    /// cannot keeps the game card the .SAV holds, its savesAs. Returns a note for each one left so.
    /// </summary>
    private static void RestorePlaceCards(JsonObject placeCards, GameState state, Func<int, bool> hasCard, List<string> notes)
    {
        foreach (var (key, value) in placeCards)
        {
            if (!int.TryParse(key, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var index)
                || index < 0 || index >= state.Locations.Count || value is not JsonObject one)
            {
                continue;
            }
            var place = state.Locations[index];
            foreach (var field in new[] { ArrivalCardKey, EncounterCardKey })
            {
                if (one[field]?.GetValueKind() != JsonValueKind.Number)
                {
                    continue;
                }
                var card = (int)one[field]!;
                if (card > OriginalSaves.LastOriginalCard && hasCard(card))
                {
                    if (field == ArrivalCardKey)
                    {
                        place.ArrivalCard = card;
                    }
                    else
                    {
                        place.EncounterCard = card;
                    }
                }
                else
                {
                    notes.Add($"place {index} ({place.Name}) led to card {card}, which no mod loaded now has: it shows card "
                        + $"{(field == ArrivalCardKey ? place.ArrivalCard : place.EncounterCard)} as the saved game holds");
                }
            }
        }
    }

    /// <summary>
    /// The <c>state</c> object: for each loaded mod holding a value, its version, the kind and scope of each value it declares,
    /// the values that differ from their defaults (<c>game</c>; <c>places</c> by location number) and the hour each value set
    /// "for" a time ends (<c>until</c>, <see cref="ModStates.HourNumber"/>) and its started quests (<c>quests</c>); then the state of each mod not loaded now, as it was
    /// read (the user's choice, 2026-12-12: it comes back with the mod).
    /// </summary>
    private static JsonObject StateToJson(GameState state, IReadOnlyList<ModMark> active,
        IReadOnlyDictionary<string, IReadOnlyList<ModStateDeclaration>>? declared)
    {
        var all = new JsonObject();
        var now = ModStates.HourNumber(state.Date);
        foreach (var (mod, values) in ModStates.All(state))
        {
            values.DropExpired(now);
            if (values.IsEmpty)
            {
                continue;
            }
            var version = active.FirstOrDefault(m => m.Id == mod)?.Version ?? values.Version;
            var kinds = new JsonObject();
            foreach (var d in declared?.GetValueOrDefault(mod) ?? [])
            {
                kinds[d.Name] = d.Word;
            }
            static JsonObject Values(IEnumerable<KeyValuePair<string, int>> pairs) =>
                new(pairs.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, (JsonNode?)JsonValue.Create(p.Value))));
            var one = new JsonObject
            {
                ["version"] = version,
                ["declared"] = kinds,
                ["game"] = Values(values.Game),
                ["places"] = new JsonObject(values.Places.Where(p => p.Value.Count > 0).OrderBy(p => p.Key)
                    .Select(p => KeyValuePair.Create(p.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), (JsonNode?)Values(p.Value)))),
                ["until"] = Values(values.Until),
            };
            // its quests (release 1.3 V6): only when it started one, so a mod of values only writes its state as before
            if (values.Quests.Count > 0)
            {
                one["quests"] = QuestsToJson(values);
            }
            // when its encounters with a "notAgainDays" were last met, by card (release 1.3 V7): only once one was met
            if (values.EncountersMet.Count > 0)
            {
                one["encountersMet"] = new JsonObject(values.EncountersMet.OrderBy(m => m.Key)
                    .Select(m => KeyValuePair.Create(m.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), (JsonNode?)JsonValue.Create(m.Value))));
            }
            all[mod] = one;
        }
        foreach (var (mod, json) in ModStates.Dormant(state))
        {
            if (!all.ContainsKey(mod) && active.All(m => m.Id != mod))
            {
                all[mod] = JsonNode.Parse(json);
            }
        }
        return all;
    }

    /// <summary>
    /// A mod's started quests, by id: <c>{ "status": "active", "start": hour, "deadline": hour, "entries": ["asked", "one"] }</c>
    /// (no <c>deadline</c> when it has none). The hours are <see cref="ModStates.HourNumber"/>s; the entries are names, oldest first.
    /// </summary>
    private static JsonObject QuestsToJson(ModState values)
    {
        var quests = new JsonObject();
        foreach (var (id, quest) in values.Quests.OrderBy(q => q.Key, StringComparer.Ordinal))
        {
            var one = new JsonObject { ["status"] = ModQuest.Word(quest.Status), ["start"] = quest.StartHour };
            if (quest.DeadlineHour is { } deadline)
            {
                one["deadline"] = deadline;
            }
            one["entries"] = new JsonArray(quest.Entries.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray());
            quests[id] = one;
        }
        return quests;
    }

    /// <summary>
    /// Reads one loaded mod's saved quests into the game (release 1.3 V6). A quest the mod no longer declares, or whose status cannot
    /// be read, is dropped with one line in <paramref name="notes"/>; so is an entry the quest no longer has (the others are kept).
    /// </summary>
    private static void QuestsFromJson(ModState values, string mod, JsonObject saved, IReadOnlyList<ModQuestDeclaration> now, string version, List<string> notes)
    {
        foreach (var (id, node) in saved)
        {
            var declared = now.FirstOrDefault(q => q.Id == id);
            if (declared is null)
            {
                notes.Add($"{mod} {version}: the quest \"{id}\" is no longer declared; its saved progress is dropped");
                continue;
            }
            static int? Hour(JsonNode? n) => n?.GetValueKind() == JsonValueKind.Number && int.TryParse(n.ToJsonString(),
                System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out var h) ? h : null;
            if (node is not JsonObject one || ModQuest.FromWord(one["status"]?.GetValueKind() == JsonValueKind.String ? (string?)one["status"] : null) is not { } status
                || Hour(one["start"]) is not { } start)
            {
                notes.Add($"{mod} {version}: the saved quest \"{id}\" cannot be read; it is dropped");
                continue;
            }
            var quest = new ModQuest { Status = status, StartHour = start, DeadlineHour = Hour(one["deadline"]) };
            foreach (var entry in one["entries"] as JsonArray ?? [])
            {
                var name = entry?.GetValueKind() == JsonValueKind.String ? (string?)entry : null;
                if (name is not null && declared.Entries.Contains(name))
                {
                    quest.Reach(name);
                }
                else
                {
                    notes.Add($"{mod} {version}: the quest \"{id}\" no longer has the journal entry \"{name}\"; it is dropped from its journal");
                }
            }
            values.Quests[id] = quest;
        }
    }

    /// <summary>
    /// Reads one loaded mod's saved state into the game. A value is kept only when its name is still declared with the same kind
    /// and scope (else one line in <paramref name="notes"/>); a flag is kept as 1, a counter within its limits. Its quests are read
    /// against the quests it declares now (<see cref="QuestsFromJson"/>).
    /// </summary>
    private static void StateFromJson(GameState state, string mod, JsonObject saved, IReadOnlyList<ModStateDeclaration> now,
        IReadOnlyList<ModQuestDeclaration> quests, string version, List<string> notes)
    {
        var then = saved["declared"] as JsonObject ?? [];
        var values = ModStates.Of(state, mod);
        values.Version = version;
        var hour = ModStates.HourNumber(state.Date);
        var until = saved["until"] as JsonObject ?? [];
        QuestsFromJson(values, mod, saved["quests"] as JsonObject ?? [], quests, version, notes);
        // the hours its encounters were last met (release 1.3 V7); one that cannot be read is dropped (the encounter can be met at once)
        foreach (var (card, node) in saved["encountersMet"] as JsonObject ?? [])
        {
            if (int.TryParse(card, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number)
                && node?.GetValueKind() == JsonValueKind.Number && int.TryParse(node.ToJsonString(), System.Globalization.NumberStyles.AllowLeadingSign,
                    System.Globalization.CultureInfo.InvariantCulture, out var met))
            {
                values.EncountersMet[number] = met;
            }
        }
        void Take(string name, int? place, JsonNode? node)
        {
            var declared = now.FirstOrDefault(d => d.Name == name);
            var was = (string?)then[name];
            if (node?.GetValueKind() != JsonValueKind.Number || !int.TryParse(node.ToJsonString(), System.Globalization.NumberStyles.AllowLeadingSign,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            {
                notes.Add($"{mod} {version}: the saved value of \"{name}\" is not a whole number; it is dropped");
                return;
            }
            if (declared is null)
            {
                notes.Add($"{mod} {version}: \"{name}\" is no longer declared; its saved value {value} is dropped");
                return;
            }
            if (declared.PerPlace != place.HasValue || was is not null && was != declared.Word)
            {
                notes.Add($"{mod} {version}: \"{name}\" is now a {declared.Word}{(was is null ? "" : $", not a {was}")}; its saved value {value} is dropped");
                return;
            }
            var end = until[ModState.Key(name, place)] is { } u && u.GetValueKind() == JsonValueKind.Number ? (int?)(int)u : null;
            if (end is { } e && hour >= e)
            {
                return;
            }
            var kept = declared.Kind switch
            {
                "flag" => value != 0 ? 1 : 0,
                "counter" => Math.Clamp(value, -ModState.MaxCounter, ModState.MaxCounter),
                _ => Math.Max(0, value),
            };
            values.Write(name, place, kept, end);
        }
        foreach (var (name, node) in saved["game"] as JsonObject ?? [])
        {
            Take(name, null, node);
        }
        foreach (var (place, names) in saved["places"] as JsonObject ?? [])
        {
            if (!int.TryParse(place, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var location)
                || location >= state.Locations.Count || names is not JsonObject list)
            {
                notes.Add($"{mod} {version}: the saved place \"{place}\" is not one of the game's places; its values are dropped");
                continue;
            }
            foreach (var (name, node) in list)
            {
                Take(name, location, node);
            }
        }
    }

    /// <summary>
    /// Applies a companion file to a game just read from <paramref name="sav"/>: the game is marked with the mods it was played
    /// with, and the mods' card numbers come back where a loaded mod has the card. Never throws for a bad file.
    /// </summary>
    public static ModdedLoad Apply(string json, byte[] sav, GameState state, SaveMods? mods)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException e)
        {
            return new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game");
        }
        if (root is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number)
        {
            return new ModdedLoad([], "the companion file is not one this program writes; the game loads as a plain saved game");
        }
        try
        {
            if ((int)file["format"]! > Format)
            {
                return new ModdedLoad([], "the companion file was written by a newer version; the game loads as a plain saved game");
            }
            if (!string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase))
            {
                return new ModdedLoad([], "the companion file belongs to an earlier game saved under this name; it is ignored");
            }
            var savedWith = MarksFromJson(file["mods"]);
            MarkUsed(state, MarksFromJson(file["playedWith"]).Concat(savedWith));
            var active = mods?.Active ?? [];
            var missing = savedWith.Where(m => active.All(a => a.Id != m.Id)).ToList();
            // a mod at another version or with other files than when the game was saved: it goes on with the mod as it is now (mod spec §8)
            var changed = savedWith.Select(m => (Saved: m, Now: active.FirstOrDefault(a => a.Id == m.Id)))
                .Where(p => p.Now is not null && (p.Now.Version != p.Saved.Version || p.Saved.Hash.Length > 0 && p.Now.Hash.Length > 0 && p.Now.Hash != p.Saved.Hash))
                .Select(p => new ChangedMod(p.Saved, p.Now!)).ToList();
            // each mod's own state: read back for a loaded mod, kept untouched for one not loaded now (written again by every save)
            var notes = new List<string>();
            foreach (var (mod, saved) in file["state"] as JsonObject ?? [])
            {
                if (saved is not JsonObject one)
                {
                    continue;
                }
                if (active.FirstOrDefault(m => m.Id == mod) is { } loaded)
                {
                    StateFromJson(state, mod, one, mods!.State.GetValueOrDefault(mod) ?? [], mods.Quests.GetValueOrDefault(mod) ?? [], loaded.Version, notes);
                }
                else
                {
                    ModStates.KeepDormant(state, mod, one.ToJsonString());
                }
            }
            // saved in the cards of a mod's encounter on the road (release 1.3 V7): still under way
            ModStates.SetEncounterUnderWay(state, file["encounterUnderWay"]?.GetValueKind() == JsonValueKind.True);
            // the new items of the mods loaded now come back where the .SAV holds their stand-ins (release 1.3 R5)
            if (file["items"] is JsonArray items && mods?.NewItems is { Count: > 0 } newItems)
            {
                NewItemSaves.Restore(items, state, newItems, notes);
            }
            // the new saints the characters knew: known again for a mod loaded now, kept for one that is not (release 1.3 R5b)
            if (file["saints"] is JsonArray saints)
            {
                NewSaintSaves.Restore(saints, state, mods?.NewSaints ?? [], active, notes);
            }
            // the new formulae the characters knew, likewise, and the brews of new potions under way (release 1.3 R5c)
            if (file["formulae"] is JsonArray formulae)
            {
                NewFormulaSaves.RestoreKnown(formulae, state, mods?.NewPotions ?? [], active, notes);
            }
            if (file["brews"] is JsonArray brews)
            {
                NewFormulaSaves.RestoreBrews(brews, state, mods?.NewPotions ?? [], active, notes);
            }
            // the places mods the game was started with; a places mod loaded now that it was not started with reaches new games only
            // (release 1.3 R6: a saved game keeps its own places)
            var placesFrom = file["placesFrom"] is JsonArray started ? started.Select(m => (string?)m).OfType<string>().ToList() : [];
            ModStates.SetPlacesFrom(state, placesFrom);
            var placesLater = PlacesLater(mods, placesFrom);
            notes.AddRange(placesLater.Select(PlacesLaterNote));
            if (file["placeCards"] is JsonObject placeCards)
            {
                RestorePlaceCards(placeCards, state, mods?.HasCard ?? (n => n <= OriginalSaves.LastOriginalCard), notes);
            }
            if (file["cards"] is JsonObject cards)
            {
                var hasCard = mods?.HasCard ?? (n => n <= OriginalSaves.LastOriginalCard);
                int? RealCardAt(string key) => cards[key]?.GetValueKind() == JsonValueKind.Number ? (int)cards[key]! : null;
                // only a mod's new card (above 365) comes back from the file, and only when it can run now
                if (RealCardAt("current") is { } current && current > OriginalSaves.LastOriginalCard && hasCard(current))
                {
                    state.CurrentCard = current;
                }
                if (RealCardAt("saved") is { } saved && saved > OriginalSaves.LastOriginalCard && hasCard(saved))
                {
                    state.SavedCard = saved;
                }
                if (RealCardAt("saved2") is { } saved2 && saved2 > OriginalSaves.LastOriginalCard && hasCard(saved2))
                {
                    state.SavedCard2 = saved2;
                }
                if (RealCardAt("previous") is { } previous && previous > OriginalSaves.LastOriginalCard && hasCard(previous))
                {
                    state.PreviousCard = previous;
                }
            }
            return new ModdedLoad(missing, null, notes) { ChangedMods = changed, PlacesLater = placesLater };
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or JsonException or OverflowException)
        {
            return new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game");
        }
    }

    /// <summary>
    /// In a game played with mods that change items' type or weight (<paramref name="changed"/>: those items), the copies of the type
    /// and weight its members' pack stacks hold are refreshed from the items as the game knows them now (<see cref="GameState.Data"/>,
    /// the data layer with the mods), so the item behaves as the mod says (design note, question 5). Other items' copies, and every
    /// copy in a game without such a mod, stay as the .SAV holds them. Returns the number of stacks refreshed.
    /// </summary>
    // New code (no original): the divergence is registered where the game calls it, DarklandsGame.LoadSavedGame.
    public static int RefreshItemCopies(GameState state, IReadOnlySet<int> changed)
    {
        var refreshed = 0;
        if (changed.Count == 0)
        {
            return 0;
        }
        foreach (var member in state.Party.Slots)
        {
            var pack = member.Pack;
            for (var i = 0; i < pack.Count; i++)
            {
                var stack = pack[i];
                if (changed.Contains(stack.Code) && state.Item(stack.Code) is { } item && (stack.Type != item.Type || stack.Weight != item.Weight))
                {
                    pack[i] = stack with { Type = item.Type, Weight = item.Weight };
                    refreshed++;
                }
            }
        }
        return refreshed;
    }

    /// <summary>
    /// Whether <paramref name="json"/> is a companion file this program would use for <paramref name="sav"/>: readable, of a format it
    /// knows, carrying that very .SAV's SHA-256, and naming a mod. What the load screen marks (in the presets that draw clean). Never throws.
    /// </summary>
    public static bool IsCompanionOf(string json, byte[] sav)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number || (int)file["format"]! > Format)
            {
                return false;
            }
            return string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase)
                && MarksFromJson(file["mods"]).Concat(MarksFromJson(file["playedWith"])).Any();
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or JsonException or OverflowException)
        {
            return false;
        }
    }

    private static List<ModMark> MarksFromJson(JsonNode? list) =>
        list is JsonArray array
            ? array.OfType<JsonObject>()
                .Select(o => new ModMark((string?)o["id"] ?? "", (string?)o["name"] ?? (string?)o["id"] ?? "", (string?)o["version"] ?? "")
                {
                    Hash = (string?)o["hash"] ?? "",
                })
                .Where(m => m.Id.Length > 0)
                .ToList()
            : [];
}
