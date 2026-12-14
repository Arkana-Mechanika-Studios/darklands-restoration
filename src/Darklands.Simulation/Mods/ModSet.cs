using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Records;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The mods a game runs with: each mod.json read (<see cref="ModFolder"/>), checked whole, its cards registered in a
/// <see cref="CardRegistry"/> in the order given, and their texts ready for the card screen; its changes to the game's records
/// (its records folder, docs/modding/RECORDS.md) read and checked, ready for the data layer (<see cref="Records"/>). No mod: the
/// registry holds the game's cards only and no record changes (Classic).
/// </summary>
/// <remarks>
/// A mod is played whole or not at all: any problem in it (a card that cannot be read, a card the registry refuses, a text name
/// another card or the game's files already use, a link to a card no script and no played mod defines, a record change the check
/// refuses, a new item no played mod adds, new items past the limit) leaves the whole mod
/// out, with a line that says why. Leaving one out can break another mod that leads to its cards or names its new items, so the check
/// repeats until every played mod is sound. A game with mods therefore never reaches a card number that nothing defines.
/// <para>
/// New items (release 1.3 step R5) are numbered from 200 in the played mods' load order, once the played mods are known; a mod whose
/// cards name new items is then read again with their numbers, and those are the cards registered.
/// </para>
/// <para>
/// The spec-1 loader (release 1.3 step L1, mod spec §6): the mods are first put in their order (<see cref="ModOrder"/>: requires,
/// loadAfter, conflicts, engine). Two mods that change the same game card, or the same field of the same record, conflict: the later
/// one is left out, unless it names the earlier in its <c>loadAfter</c> or <c>requires</c>, and then it lays its change over the
/// earlier's (D4). Two mods can never add the same new card. A card override's <c>"next": "original"</c> reaches the layer below it:
/// the earlier mod's card, or the game's (D5).
/// </para>
/// </remarks>
public sealed class ModSet
{
    private readonly List<ModFolder> _mods = [];
    private readonly List<ModFolder> _played = [];
    private readonly List<MessageFile> _texts = [];
    private readonly List<string> _log = [];
    private readonly List<ModRecords> _records = [];
    private readonly Dictionary<string, string> _hashes = new(StringComparer.Ordinal);
    private readonly Dictionary<ModFolder, List<string>> _why = [];

    /// <summary>Why a mod read is not played, one line each (empty for a played mod): what the mod check shows.</summary>
    public IReadOnlyList<string> WhyNotPlayed(ModFolder mod) => _why.TryGetValue(mod, out var lines) ? lines : [];

    private void LeaveOut(ModFolder mod, string line) => (_why.TryGetValue(mod, out var lines) ? lines : _why[mod] = []).Add(line);

    /// <summary>The cards: the game's and the played mods'.</summary>
    public CardRegistry Cards { get; }

    /// <summary>The mods read, in the order given (also those left out).</summary>
    public IReadOnlyList<ModFolder> Mods => _mods;

    /// <summary>The mods played (their cards registered), in load order.</summary>
    public IReadOnlyList<ModFolder> Played => _played;

    /// <summary>
    /// The folders the played mods' pictures are read from, in load order (the later wins an asset): an older pack folder itself, a
    /// mod's <c>pictures/</c> (loader question 6), for each mod that holds pictures. A host lays them over the picture pack the settings choose.
    /// </summary>
    // Not in the original: packs as mods (release 1.3 step L2).
    public IReadOnlyList<string> PictureLayers =>
        [.. _played.Where(m => m.Kinds.Contains("pictures")).Select(m => ModPacks.PictureLayer(m.Folder, m.IsPackFolder)).OfType<string>()];

    /// <summary>The folders the played mods' music and sounds are read from, in load order (the later wins a cue): as <see cref="PictureLayers"/>.</summary>
    public IReadOnlyList<string> SoundLayers =>
        [.. _played.Where(m => m.Kinds.Contains("sound")).Select(m => ModPacks.SoundLayer(m.Folder, m.IsPackFolder)).OfType<string>()];

    /// <summary>The played mod that gives the game's language (a translation pack), null for none: at most one is played.</summary>
    public ModFolder? LanguageMod => _played.LastOrDefault(m => m.Language is not null);

    /// <summary>The played mod that gives the game's text its fonts (a font pack), null for none: at most one is played.</summary>
    public ModFolder? FontMod => _played.LastOrDefault(m => m.IsFontPack);

    /// <summary>The message files of the registered data cards (the card screen finds a card's texts by its name).</summary>
    public IReadOnlyList<MessageFile> Texts => _texts;

    /// <summary>The played mods' changes to the game's records, in load order (none: the records as the files hold them).</summary>
    public IReadOnlyList<ModRecords> Records => _records;

    /// <summary>Every problem and registration line, in order (a host writes them to its console).</summary>
    public IReadOnlyList<string> Log => _log;

    private ModSet(CardRegistry cards) => Cards = cards;

    /// <summary>The game's cards only.</summary>
    public static ModSet None() => new(new CardRegistry());

    /// <summary>
    /// Reads the mods in order (their manifests as Content's ModFolders.Read gives them), leaves out every mod with a problem
    /// and registers the cards of the others (a later mod wins a number an earlier one took). <paramref name="isGameMessageFile"/>
    /// tells whether the game's files hold a message file of that name (a mod card's texts may not take one); <paramref name="log"/>
    /// receives each line as it is written. <paramref name="game"/> is the game's data layer the mods' record changes are checked
    /// against (its records without mods); without it a mod's records folder is not read. <paramref name="packs"/>: the language and
    /// font packs the settings choose, which win over a mod's (one language and one set of fonts at a time, loader question 6).
    /// </summary>
    public static ModSet Load(IEnumerable<ModManifest> manifests, Action<string>? log = null, Func<string, bool>? isGameMessageFile = null,
        GameData? game = null, SemanticVersion? program = null, ModPackSettings? packs = null)
    {
        var set = new ModSet(new CardRegistry());
        void Write(string line)
        {
            set._log.Add(line);
            log?.Invoke(line);
        }
        var sound = new List<ModFolder>();
        // each mod's checked record changes and new items (none for a mod without a records folder), and the manifest it was read from
        var changes = new Dictionary<ModFolder, RecordFiles>();
        var manifestOf = new Dictionary<ModFolder, ModManifest>();
        foreach (var manifest in manifests)
        {
            var mod = ModFolder.From(manifest);
            set._mods.Add(mod);
            manifestOf[mod] = manifest;
            var files = game is not null && mod.Problems.Count == 0
                ? RecordPatchFiles.Read(mod.Folder, game.Original, mod.Source.Id)
                : new RecordFiles([], [], []);
            var (patches, findings) = files;
            var problems = mod.Problems.Concat(findings.Select(f => $"{mod.Source.Id}: {f}")).ToList();
            // a place leading to a card of the mod's own, which a save holds as its savesAs (release 1.3 R6); and what its author
            // should know once its places are laid on the game's (a place's card saved as another, a place next to another)
            problems.AddRange(ModPlaces.Problems(mod, patches));
            if (game is not null && findings.Count == 0)
            {
                foreach (var warning in ModPlaces.Warnings(mod, game.Original, patches))
                {
                    mod.Warn(warning);
                    Write(warning);
                }
            }
            // the kinds' words are reserved: a mod named "item" would make "item:42" mean two things (mod spec §5)
            if (RecordCatalogue.Kind(mod.Source.Id) is not null)
            {
                problems.Add($"{mod.Source.Id}: \"{mod.Source.Id}\" is a kind of record, which no mod may take as its id; rename the folder");
            }
            if (problems.Count > 0)
            {
                foreach (var problem in problems)
                {
                    Write(problem);
                    set.LeaveOut(mod, problem);
                }
                Write($"{mod.Source} is not played: {problems.Count} problem(s) above");
                continue;
            }
            changes[mod] = files;
            sound.Add(mod);
        }
        // the order (mod spec §6.1): the order given, corrected for requires and loadAfter; a mod whose requirements fail is left out
        var (order, leftOut) = ModOrder.Arrange(sound, program);
        foreach (var (mod, why) in leftOut)
        {
            Write(why);
            set.LeaveOut(mod, why);
            Write($"{mod.Source} is not played: 1 problem above");
        }
        // one language and one set of fonts at a time (loader question 6): the settings' pack, else the last mod in the order that gives one
        var languageMod = packs?.Language is null ? order.LastOrDefault(m => m.Language is not null) : null;
        var fontMod = packs?.Fonts is null ? order.LastOrDefault(m => m.IsFontPack) : null;
        var candidates = new List<ModFolder>();
        foreach (var mod in order)
        {
            var (patches, _) = changes[mod];
            // (without the game's data the records are not read: a mod that holds records is not judged empty then; pictures, sound,
            //   a translation or fonts are something to play: a cosmetic mod, as an older pack folder is)
            if (mod.Cards.Count == 0 && patches.Count == 0 && changes[mod].NewItems.Count == 0 && changes[mod].NewEnemies.Count == 0
                && changes[mod].NewSaints.Count == 0 && changes[mod].NewPotions.Count == 0 && (game is not null || !mod.Kinds.Contains("records"))
                && !mod.Kinds.Any(ModInfo.CosmeticKinds.Contains))
            {
                Write($"{mod.Source} has no cards and changes no record: nothing to play");
                set.LeaveOut(mod, $"{mod.Source.Id}: has no cards and changes no record: nothing to play");
                continue;
            }
            if (mod.Language is not null && mod != languageMod || mod.IsFontPack && mod != fontMod)
            {
                var what = mod.Language is not null ? "language" : "set of fonts";
                var chosen = (mod.Language is not null ? packs?.Language : packs?.Fonts) is { } setting
                    ? $"the {(mod.Language is not null ? "language" : "font")} pack chosen in the settings ({Path.GetFileName(Path.TrimEndingDirectorySeparator(setting))})"
                    : $"{(mod.Language is not null ? languageMod : fontMod)!.Source}, later in the order,";
                var why = $"only one {what} plays at a time in 1.3, and {chosen} gives it (mod spec 6.2)";
                Write($"{mod.Source} is not played: {why}");
                set.LeaveOut(mod, $"{mod.Source.Id}: {why}");
                continue;
            }
            candidates.Add(mod);
        }
        if (!order.Select(m => m.Source.Id).SequenceEqual(sound.Where(order.Contains).Select(m => m.Source.Id)))
        {
            Write($"mods played in the order {string.Join(", ", candidates.Select(m => m.Source.Id))} (after the mods each requires or loads after)");
        }
        // the check, repeated until the mods kept are sound together (leaving one out can break another's links)
        while (true)
        {
            var probe = new CardRegistry(set.Cards.Original);
            var refused = new List<string>();
            probe.Logger = line =>
            {
                if (line.Contains(" refused: ", StringComparison.Ordinal))
                {
                    refused.Add(line);
                }
            };
            var bad = new Dictionary<ModFolder, List<string>>();
            void Bad(ModFolder mod, string why)
            {
                if (!bad.TryGetValue(mod, out var list))
                {
                    bad[mod] = list = [];
                }
                list.Add(why);
            }
            // the new items (step R5): each one a card names must be added by a played mod, and the mods may add 55 in all (without
            //   the game's data the records, and so the new items, are not read: the mod check without the game's files)
            //   the new enemy types (step R5a) likewise, and their sheets may number 185 in all; the new saints (step R5b) likewise,
            //   24 in all; the new potions (step R5c) likewise, 20 in all, each one of the 55 new items as well (named as an item, or as
            //   a formula with its grade)
            var added = candidates.SelectMany(m => changes[m].NewItems.Select(n => new NewRecordId("item", n.Id))
                .Concat(changes[m].NewEnemies.Select(n => new NewRecordId("enemy", n.Id)))
                .Concat(changes[m].NewSaints.Select(n => new NewRecordId("saint", n.Id)))
                .Concat(changes[m].NewPotions.SelectMany(n => new[] { new NewRecordId("item", n.Id), new NewRecordId("formula", n.Id) }))).ToHashSet();
            var numbered = 0;
            var sheets = 0;
            var saints = 0;
            var potions = 0;
            foreach (var mod in candidates)
            {
                foreach (var named in mod.NewRecordsNamed.Where(n => game is not null && !added.Contains(n)).OrderBy(n => n.Id, StringComparer.Ordinal))
                {
                    Bad(mod, $"its cards name the {named.Kind switch { "item" => "item", "enemy" => "enemy type", "formula" => "potion", _ => "saint" }} \"{named.Id}\", which no played mod adds");
                }
                var adds = changes[mod].NewItems.Count + changes[mod].NewPotions.Count;
                if (numbered + adds > NewItems.MaxCount)
                {
                    Bad(mod, NewItems.TooMany(numbered, adds));
                }
                else
                {
                    numbered += adds;
                }
                var takes = game is null ? 0 : changes[mod].NewEnemies.Sum(n => NewEnemies.SheetsOf(game.Original.FileBytes("DARKLAND.ENM"), n.Base));
                if (sheets + takes > NewEnemies.MaxSheets)
                {
                    Bad(mod, NewEnemies.TooMany(sheets, takes));
                }
                else
                {
                    sheets += takes;
                }
                var prays = changes[mod].NewSaints.Count;
                if (saints + prays > NewSaints.MaxCount)
                {
                    Bad(mod, NewSaints.TooMany(saints, prays));
                }
                else
                {
                    saints += prays;
                }
                var brews = changes[mod].NewPotions.Count;
                if (potions + brews > NewPotions.MaxCount)
                {
                    Bad(mod, NewPotions.TooMany(potions, brews));
                }
                else
                {
                    potions += brews;
                }
            }
            var names = new Dictionary<string, ModFolder>(StringComparer.OrdinalIgnoreCase);
            // D4: who changed each card, and each field of a record, before (the later mod lays over it only when it says so)
            var cardOwners = new Dictionary<int, ModFolder>();
            var fieldOwners = new Dictionary<(string, int, int?, string), ModFolder>();
            foreach (var mod in candidates)
            {
                foreach (var patch in changes[mod].Patches)
                {
                    var key = (patch.Kind, patch.Index, patch.Variant, patch.Field);
                    if (fieldOwners.TryGetValue(key, out var earlier) && earlier != mod && !mod.Info.Declares(earlier.Source.Id))
                    {
                        Bad(mod, $"{patch.Id} {patch.Field}: {earlier.Source}, played before it, changes this field too; name \"{earlier.Source.Id}\" in "
                            + "its \"loadAfter\" (or \"requires\") to lay its value over it (mod spec 6.2, D4)");
                    }
                    fieldOwners[key] = mod;
                }
                foreach (var definition in mod.Cards)
                {
                    if (cardOwners.TryGetValue(definition.Number, out var earlier) && earlier != mod)
                    {
                        if (definition.Number > CardRegistry.LastOriginalCard)
                        {
                            Bad(mod, $"card {definition.Number}: {earlier.Source} adds a new card of this number too; two mods cannot add the same new card (mod spec 6.2)");
                        }
                        else if (!mod.Info.Declares(earlier.Source.Id))
                        {
                            Bad(mod, $"card {definition.Number}: {earlier.Source}, played before it, overrides this card too; name \"{earlier.Source.Id}\" in "
                                + "its \"loadAfter\" (or \"requires\") to lay its card over it (mod spec 6.2, D4)");
                        }
                    }
                    cardOwners[definition.Number] = mod;
                    refused.Clear();
                    if (!probe.Register(Card(definition, probe), mod.Source, definition.Overrides, definition.SavesAs))
                    {
                        refused.ForEach(r => Bad(mod, r));
                    }
                    if (isGameMessageFile?.Invoke(definition.Name) == true)
                    {
                        Bad(mod, $"card {definition.Number}: the name \"{definition.Name}\" is a message file of the game; give the card a name of its own");
                    }
                    if (names.TryGetValue(definition.Name, out var other) && other != mod)
                    {
                        Bad(mod, $"card {definition.Number}: the name \"{definition.Name}\" is already a card name of {other.Source}");
                    }
                    names.TryAdd(definition.Name, mod);
                }
            }
            foreach (var mod in candidates)
            {
                foreach (var definition in mod.Cards)
                {
                    foreach (var to in Links(definition.Pages))
                    {
                        if (!probe.Contains(to) && to != CardDispatcher.OverlandMap && to != CardDispatcher.EndOfCards)
                        {
                            Bad(mod, $"card {definition.Number} leads to card {to}, which no script of the game and no played mod defines");
                        }
                    }
                }
            }
            if (bad.Count == 0)
            {
                break;
            }
            foreach (var (mod, why) in bad)
            {
                foreach (var line in why.Distinct())
                {
                    Write($"{mod.Source}: {line}");
                    set.LeaveOut(mod, $"{mod.Source.Id}: {line}");
                }
                Write($"{mod.Source} is not played: {why.Distinct().Count()} problem(s) above");
                candidates.Remove(mod);
            }
        }
        // the played mods' new items numbered (from 200, in load order) and new enemy types (from 82); a mod whose cards name one is read
        //   again with the numbers
        var codes = NewItems.Place(candidates.Select(m => new ModRecords(m.Source.Id, "", "", []) { NewItems = changes[m].NewItems, NewPotions = changes[m].NewPotions }))
            .ToDictionary(n => n.Item.Id, n => n.Code, StringComparer.Ordinal);
        var types = candidates.SelectMany(m => changes[m].NewEnemies).Select((n, i) => (n.Id, Type: NewEnemies.FirstType + i))
            .ToDictionary(n => n.Id, n => n.Type, StringComparer.Ordinal);
        // and the new saints (from 136; step R5b)
        var saintNumbers = candidates.SelectMany(m => changes[m].NewSaints).Select((n, i) => (n.Id, Number: NewSaints.FirstNumber + i))
            .ToDictionary(n => n.Id, n => n.Number, StringComparer.Ordinal);
        // and the new potions' first formulae (from 66, three to a potion; step R5c)
        var formulaNumbers = candidates.SelectMany(m => changes[m].NewPotions).Select((n, i) => (n.Id, Number: NewPotions.FirstFormula + i * NewPotions.Grades))
            .ToDictionary(n => n.Id, n => n.Number, StringComparer.Ordinal);
        int? Number(string kind, string id) => kind switch
        {
            "item" => codes.TryGetValue(id, out var code) ? code : null,
            "enemy" => types.TryGetValue(id, out var type) ? type : null,
            "saint" => saintNumbers.TryGetValue(id, out var saint) ? saint : null,
            "formula" => formulaNumbers.TryGetValue(id, out var formula) ? formula : null,
            _ => null,
        };
        for (var i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].NewRecordsNamed.Count > 0)
            {
                var read = candidates[i];
                var numberedMod = ModFolder.From(manifestOf[read], Number);
                changes[numberedMod] = changes[read];
                set._mods[set._mods.IndexOf(read)] = numberedMod;
                candidates[i] = numberedMod;
            }
        }
        set.Cards.Logger = Write;
        foreach (var mod in candidates)
        {
            foreach (var definition in mod.Cards)
            {
                set.Cards.Register(Card(definition, set.Cards), mod.Source, definition.Overrides, definition.SavesAs);
                set._texts.Add(definition.Texts);
            }
            var (patches, _) = changes[mod];
            var records = new ModRecords(mod.Source.Id, mod.Source.Name, mod.Source.Version, patches)
            {
                NewItems = changes[mod].NewItems,
                NewEnemies = changes[mod].NewEnemies,
                NewSaints = changes[mod].NewSaints,
                NewPotions = changes[mod].NewPotions,
            };
            if (records.ChangesRecords)
            {
                set._records.Add(records);
                var changed = records.Kinds.Select(kind => (kind, n: patches.Where(p => p.Kind == kind).Select(p => p.Index).Distinct().Count()))
                    .Where(k => k.n > 0).Select(k => $"{k.n} {RecordCatalogue.Kind(k.kind)!.Title.ToLowerInvariant()}");
                var line = string.Join(", ", changed);
                if (records.NewItems.Count > 0)
                {
                    line += (line.Length > 0 ? " and adds " : "adds ") + $"{records.NewItems.Count} new item(s): "
                        + string.Join(", ", records.NewItems.Select(n => $"{n.Id} ({codes[n.Id]})"));
                }
                if (records.NewEnemies.Count > 0)
                {
                    line += (line.Length > 0 ? " and adds " : "adds ") + $"{records.NewEnemies.Count} new enemy type(s): "
                        + string.Join(", ", records.NewEnemies.Select(n => $"{n.Id} ({types[n.Id]}, on enemy:{n.Base})"));
                }
                if (records.NewSaints.Count > 0)
                {
                    line += (line.Length > 0 ? " and adds " : "adds ") + $"{records.NewSaints.Count} new saint(s): "
                        + string.Join(", ", records.NewSaints.Select(n => $"{n.Id} ({saintNumbers[n.Id]}, on saint:{n.Base})"));
                }
                if (records.NewPotions.Count > 0)
                {
                    line += (line.Length > 0 ? " and adds " : "adds ") + $"{records.NewPotions.Count} new potion(s): "
                        + string.Join(", ", records.NewPotions.Select(n =>
                            $"{n.Id} (item {codes[n.Id]}, formulae {formulaNumbers[n.Id]} to {formulaNumbers[n.Id] + NewPotions.Grades - 1}, on item:{n.Base})"));
                }
                Write($"{mod.Source} {(line.StartsWith("adds ", StringComparison.Ordinal) ? "" : "changes ")}{line}");
            }
            set._played.Add(mod);
            // the content hash of a gameplay mod, for the saves it plays in (mod spec §8)
            if (ModLimits.ContentHashIfOnDisk(mod.Folder) is { Length: > 0 } hash)
            {
                set._hashes[mod.Source.Id] = hash;
            }
        }
        // the battle figures of the played mods (release 1.3, battle seam Q2 and Q3): what their author should know, against the game's
        //   animations and with the mods' new enemy types in place; the figures leave no mod out (only seen, the game's is drawn instead)
        if (game is not null && set._played.Any(m => ModFigureFiles.Of(m.Folder).Count > 0))
        {
            var withNewTypes = GameData.With(game.Original.Files, set._records);
            foreach (var (mod, warning) in ModFigures.Warnings(set._played, withNewTypes))
            {
                mod.Warn(warning);
                Write($"{mod.Source.Id}: {warning}");
            }
        }
        // a card's menu holds at most 3 mods' lines (V7+V8 Q11): a later one is left out, and the log names it
        ModAttachments.Kept(set.Attachments, out var dropped);
        foreach (var (entry, card) in dropped)
        {
            Write($"{entry.Mod}: its line on the {entry.At.Name} (card {card}) to card {entry.Card} is left out: card {card}'s menu holds "
                + $"{AttachmentEntry.MostPerCard} mods' lines already");
        }
        return set;
    }

    /// <summary>
    /// A mod's card as the dispatcher runs it. An override's <c>"next": "original"</c> reaches the card below it (D5): the card of the
    /// mod played before it that it lays over, else the game's. Read before the card is registered, so the registry still holds it.
    /// </summary>
    private static DataCard Card(DataCardDefinition definition, CardRegistry registry) =>
        new(definition.Number, definition.Name, definition.Picture, definition.Pages, definition.Texts,
            definition.Overrides ? registry.Find(definition.Number) : null);

    /// <summary>Everywhere a page leads: its options' ways on, its own next and otherwise, the ways on when an item finds no room, and a battle's results.</summary>
    public static IEnumerable<CardTarget> Targets(DataPage page) =>
        page.Options.SelectMany(o => new[] { o.Next, o.IfNoRoom, o.Otherwise }).Concat([page.Next, page.Otherwise, page.IfNoRoom])
            .Concat(page.Results?.All ?? []).OfType<CardTarget>();

    /// <summary>The card numbers a card's pages lead to.</summary>
    private static IEnumerable<int> Links(IEnumerable<DataPage> pages) =>
        pages.SelectMany(Targets)
            .OfType<CardTarget.Card>()
            .Select(c => c.Number)
            .Distinct();

    /// <summary>The music files of the played mods' cards, in load order (a later mod's card of the same number comes later): docs/MODS.md "music".</summary>
    public IEnumerable<(int Card, string Path)> Music =>
        _played.SelectMany(m => m.Cards.Where(c => c.MusicPath is not null).Select(c => (c.Number, c.MusicPath!)));

    /// <summary>
    /// The played mods' own card pictures by name (mod:&lt;id&gt;/&lt;file&gt;.png, any letter case): what the card screen draws for
    /// them and the picture layer of the window (docs/MODS.md "Pictures"). Pictures are only seen: they are not in saved games.
    /// </summary>
    public IReadOnlyDictionary<string, ModPicture> Pictures =>
        _played.SelectMany(m => m.Cards).Select(c => c.PictureFile).OfType<ModPicture>()
            .GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary>The sound files the played mods' pages and options play (docs/MODS.md "sound"), each once, in load order.</summary>
    public IReadOnlyList<string> Sounds =>
        _played.SelectMany(m => m.Cards).SelectMany(c => c.Pages)
            .SelectMany(p => p.Options.Select(o => o.Effects).Prepend(p.Effects))
            .Select(e => e.Sound).OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// The played mods' marks for a saved game (id, name, version and content hash), one per played gameplay mod (its cards, its record
    /// changes or both), in load order; a cosmetic mod (pictures, sound, text) never marks a save (mod spec §3.1).
    /// </summary>
    public IReadOnlyList<Core.ModMark> Marks =>
        _played.Where(m => m.IsGameplay).Select(m => new Core.ModMark(m.Source.Id, m.Source.Name, m.Source.Version) { Hash = _hashes.GetValueOrDefault(m.Source.Id) ?? "" }).ToList();

    /// <summary>
    /// The values each played mod declares in its <c>state</c>, by mod id, as the companion file records them (a mod that declares
    /// none is not listed).
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Core.ModStateDeclaration>> State =>
        _played.Where(m => m.State.Count > 0).ToDictionary(m => m.Source.Id,
            m => (IReadOnlyList<Core.ModStateDeclaration>)[.. m.State.Select(v => new Core.ModStateDeclaration(v.Name, v.KindWord, v.PerPlace))]);

    /// <summary>
    /// The quests each played mod declares (release 1.3 V6), by mod id, with their journal entries' names: what a saved game's quests
    /// are read against (a mod that declares none is not listed).
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<Core.ModQuestDeclaration>> Quests =>
        _played.Where(m => m.Quests.Count > 0).ToDictionary(m => m.Source.Id,
            m => (IReadOnlyList<Core.ModQuestDeclaration>)[.. m.Quests.Select(q => new Core.ModQuestDeclaration(q.Id, [.. q.Entries.Select(e => e.Name)]))]);

    /// <summary>
    /// The played mods' encounters on the road (release 1.3 V7), in play order and each mod's own order: the travel map's roll asks
    /// them (<see cref="ModEncounters"/>). Empty without such a mod: the map then asks nothing.
    /// </summary>
    public IReadOnlyList<EncounterEntry> Encounters => [.. _played.SelectMany(m => m.Encounters)];

    /// <summary>
    /// The played mods' lines on the game's menus (release 1.3 V8, docs/MODS.md "Attachments"), in play order and each mod's own order:
    /// the menus ask them (<see cref="ModAttachments"/>). Empty without such a mod: every menu is the original's.
    /// </summary>
    public IReadOnlyList<AttachmentEntry> Attachments => [.. _played.SelectMany(m => m.Attachments)];

    /// <summary>The played mods change something the saved game must record (a card or a record): its companion file is written.</summary>
    public bool Modded => Cards.HasModCards || _records.Count > 0;
}

/// <summary>
/// The language and font packs the settings choose (text.languagePack, text.fontPack), null for none: they win over a mod's, as only one
/// language and one set of fonts play at a time in 1.3 (loader question 6).
/// </summary>
public sealed record ModPackSettings(string? Language, string? Fonts);
