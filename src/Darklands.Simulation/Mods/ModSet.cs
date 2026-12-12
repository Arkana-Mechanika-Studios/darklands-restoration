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
/// refuses) leaves the whole mod
/// out, with a line that says why. Leaving one out can break another mod that leads to its cards, so the check repeats until
/// every played mod is sound. A game with mods therefore never reaches a card number that nothing defines.
/// </remarks>
public sealed class ModSet
{
    private readonly List<ModFolder> _mods = [];
    private readonly List<ModFolder> _played = [];
    private readonly List<MessageFile> _texts = [];
    private readonly List<string> _log = [];
    private readonly List<ModRecords> _records = [];

    /// <summary>The cards: the game's and the played mods'.</summary>
    public CardRegistry Cards { get; }

    /// <summary>The mods read, in load order (also those left out).</summary>
    public IReadOnlyList<ModFolder> Mods => _mods;

    /// <summary>The mods played (their cards registered), in load order.</summary>
    public IReadOnlyList<ModFolder> Played => _played;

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
    /// against (its records without mods); without it a mod's records folder is not read.
    /// </summary>
    public static ModSet Load(IEnumerable<ModManifest> manifests, Action<string>? log = null, Func<string, bool>? isGameMessageFile = null,
        GameData? game = null)
    {
        var set = new ModSet(new CardRegistry());
        void Write(string line)
        {
            set._log.Add(line);
            log?.Invoke(line);
        }
        var candidates = new List<ModFolder>();
        // each mod's checked record changes (none for a mod without a records folder)
        var changes = new Dictionary<ModFolder, IReadOnlyList<RecordPatch>>();
        foreach (var manifest in manifests)
        {
            var mod = ModFolder.From(manifest);
            set._mods.Add(mod);
            var (patches, findings) = game is not null && mod.Problems.Count == 0
                ? RecordPatchFiles.Read(mod.Folder, game.Original)
                : ([], []);
            var problems = mod.Problems.Concat(findings.Select(f => $"{mod.Source.Id}: {f}")).ToList();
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
                }
                Write($"{mod.Source} is not played: {problems.Count} problem(s) above");
                continue;
            }
            if (mod.Cards.Count == 0 && patches.Count == 0)
            {
                Write($"{mod.Source} has no cards and changes no record: nothing to play");
                continue;
            }
            changes[mod] = patches;
            candidates.Add(mod);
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
            var names = new Dictionary<string, ModFolder>(StringComparer.OrdinalIgnoreCase);
            foreach (var mod in candidates)
            {
                foreach (var definition in mod.Cards)
                {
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
                }
                Write($"{mod.Source} is not played: {why.Distinct().Count()} problem(s) above");
                candidates.Remove(mod);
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
            if (changes[mod] is { Count: > 0 } patches)
            {
                var records = new ModRecords(mod.Source.Id, mod.Source.Name, mod.Source.Version, patches);
                set._records.Add(records);
                Write($"{mod.Source} changes " + string.Join(", ", records.Kinds.Select(kind =>
                    $"{patches.Where(p => p.Kind == kind).Select(p => p.Index).Distinct().Count()} {RecordCatalogue.Kind(kind)!.Title.ToLowerInvariant()}")));
            }
            set._played.Add(mod);
        }
        return set;
    }

    private static DataCard Card(DataCardDefinition definition, CardRegistry registry) =>
        new(definition.Number, definition.Name, definition.Picture, definition.Pages, definition.Texts,
            definition.Overrides ? registry.OriginalOf(definition.Number) : null);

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

    /// <summary>The played mods' marks for a saved game (id, name, version), one per played mod (its cards, its record changes or both), in load order.</summary>
    public IReadOnlyList<Core.ModMark> Marks => _played.Select(m => new Core.ModMark(m.Source.Id, m.Source.Name, m.Source.Version)).ToList();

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

    /// <summary>The played mods change something the saved game must record (a card or a record): its companion file is written.</summary>
    public bool Modded => Cards.HasModCards || _records.Count > 0;
}
