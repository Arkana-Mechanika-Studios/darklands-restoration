using System.Text;
using Darklands.Content;
using Darklands.Content.Formats.Text;
using Darklands.Content.Records;
using Darklands.Localization;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Workshop's look at a mod's cards beyond the game's own check (release 1.3, V1 to V6): the state and quests the mod declares,
/// and what its cards give, take, test, teach, set, start, end and change, named from the player's files; notes that do not stop the
/// mod (a take no <c>has</c> guards, a page id that cannot be translated, a translation's missing or unused keys, a fame loss under
/// the Original preset, a chance that never changes, a declared value set but never read or read but never set, a quest no card
/// starts, a journal entry no card reaches); and the
/// English template of the mod's text keys for a translator (docs/MODS.md "Translating a mod").
/// </summary>
/// <remarks>Not in the original: the Workshop's pages. It reads the mod's folder only; it never writes.</remarks>
internal static class ModCardCheck
{
    /// <summary>
    /// The cards' actions and tests, one line each, with each id's name from the player's files ("card 366, page \"shrine\", option
    /// 1: gives item:58 (Candle)"; "... standing +1 to +3 at here (the place shown; on the road the nearest city)"): the names are only
    /// shown, never written into the mod.
    /// </summary>
    public static IReadOnlyList<string> Uses(ModFolder mod, GameData game)
    {
        string Item(int code) => $"item:{code} ({(code >= 0 && code < game.World.Items.Items.Count ? game.World.Items.Items[code].Name : "?")})";
        // a mod's new saint (release 1.3 R5b) by its id, a game saint by its number
        string Saint(int saint) => (game.NewSaint(saint) is { } added ? added.Saint.Id : $"saint:{saint}")
            + $" ({(saint >= 0 && saint < game.World.Items.Saints.Count ? game.World.Items.Saints[saint].FullName : "?")})";
        // a mod's new potion's formula (release 1.3 R5c) by the potion's id and the grade, a game formula by its number
        string Formula(int formula) => (game.NewPotionOfFormula(formula) is { } potion
                ? $"{potion.Potion.Id}, grade {formula - potion.FirstFormula + 1}" : $"formula:{formula}")
            + $" ({(formula >= 0 && formula < game.Formulas.Count ? game.Formulas[formula].Name : "?")})";
        string Place(CardPlace place) => place.Index < 0
            ? "here (the place shown; on the road the nearest city)"
            : place.Index < game.World.Cities.Cities.Count ? $"{place} ({game.World.Cities.Cities[place.Index].ShortName})" : place.ToString();
        string Skill(int skill) => ((Core.Characters.Skill)skill).ToString();
        string Attribute(int attribute) => ((Core.Characters.Attribute)attribute).ToString();
        string Test(CardTest test) => test switch
        {
            CardTest.Has has => $"asks whether {has.Who} has {(has.Count > 1 ? $"{has.Count} x " : "")}{Item(has.Code)}{(has.Quality > 0 ? $" of quality {has.Quality} or better" : "")}",
            CardTest.Knows knows => $"asks whether {knows.Who} knows {Saint(knows.Saint)}",
            CardTest.KnowsFormula knows => $"asks whether {knows.Who} knows the formula {Formula(knows.Formula)}",
            CardTest.Not not => "the opposite: " + Test(not.Test),
            CardTest.Expression expression => $"asks \"{expression.Condition.Text}\"",
            _ => test.ToString(),
        };
        string Signed(int n) => n > 0 ? $"+{n}" : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        string? Action(CardAction action) => action switch
        {
            CardAction.GiveItem give => $"gives {(give.Count > 1 ? $"{give.Count} x " : "")}{Item(give.Code)}{(give.Quality is { } q ? $" of quality {q}" : "")} to {give.To}",
            CardAction.TakeItem take => $"takes {(take.Count > 1 ? $"up to {take.Count} x " : "")}{Item(take.Code)} from {take.From}",
            CardAction.LoseItems lose => $"loses things ({lose.Who})",
            CardAction.KeepItems keep => $"keeps each stack with {keep.Percent}% ({keep.Who})",
            CardAction.TeachSaint teach => $"teaches {Saint(teach.Saint)} to {teach.To}",
            CardAction.TeachFormula teach => $"teaches the formula {Formula(teach.Formula)} to {teach.To}",
            CardAction.AddSkill add => $"{Skill(add.Skill)} {Signed(add.By)} for {add.To}",
            CardAction.AddAttribute add => $"{Attribute(add.Attribute)} {Signed(add.By)} for {add.To}",
            CardAction.PracticeSkill practice => $"practises {Skill(practice.Skill)} ({practice.Who}, {(practice.Success ? "a success" : "a failure")})",
            CardAction.Injure injure => $"wounds {injure.Who} (at least {injure.Strength} Strength and {injure.Endurance} Endurance, times {injure.Times})",
            CardAction.Heal heal => $"heals {heal.Percent}% of the {Attribute(heal.Attribute)} lost ({heal.Who})",
            CardAction.Days days => $"{days.Count} day(s) pass",
            CardAction.Until until => $"waits until {until.Hour}:00",
            CardAction.Reputation standing => $"standing {Signed(standing.Low)} to {Signed(standing.High)} at {Place(standing.At)} (with chance 100 - |standing|)",
            CardAction.Fame { Size: > 0 } fame => $"fame: a prize of size {fame.Size}",
            CardAction.Fame fame => $"fame: a cost of size {-fame.Size}",
            CardAction.SetState set => $"sets state.{set.Value.Name} to {set.To}{StateAt(set.Value, set.At)}{For(set.ForHours)}",
            CardAction.ClearState clear => $"clears state.{clear.Value.Name}{StateAt(clear.Value, clear.At)}",
            CardAction.Rejoin => "brings back the members who left the battle's field",
            CardAction.DropAway => "lets the members who left the battle's field go for good",
            CardAction.StartQuest start => $"starts the quest \"{start.Quest.Id}\" at its journal entry \"{start.Entry}\""
                + (start.ExpiresHours is { } h ? $", to be done within {Span(h)}" : ", with no deadline"),
            CardAction.QuestJournal journal => $"moves the quest \"{journal.Quest.Id}\" on to its journal entry \"{journal.Entry}\"",
            CardAction.EndQuest { Forget: true } end => $"forgets the quest \"{end.Quest.Id}\" (it may be started again)",
            CardAction.EndQuest end => $"ends the quest \"{end.Quest.Id}\" as {Core.ModQuest.Word(end.Outcome)}"
                + (end.Entry is { } e ? $", its journal at \"{e}\"" : ""),
            _ => null,
        };
        string StateAt(StateValue value, CardPlace? at) => value.PerPlace ? $" at {Place(at ?? CardPlace.Here)}" : "";
        static string Span(int hours) => hours % 24 == 0 ? $"{hours / 24} day(s)" : $"{hours} hour(s)";
        static string For(int? hours) => hours is { } h ? $" for {Span(h)}" : "";
        // the declared state first, then each page's and option's tests and actions
        var lines = mod.State.Select(v => $"state: {v}").Concat(mod.Quests.Select(q => $"quest: {q}")).ToList();
        foreach (var (where, effects, condition, skillTest) in Places(mod))
        {
            lines.AddRange(condition.Tests.Select(t => $"{where}: {Test(t)}"));
            lines.AddRange(effects.Actions.Select(Action).OfType<string>().Select(a => $"{where}: {a}"));
            if (skillTest is not null)
            {
                lines.Add($"{where}: tests {skillTest}");
            }
        }
        foreach (var (where, battle, results) in Battles(mod))
        {
            lines.Add($"{where}: {BattleWords(battle, game)}; {ResultWords(results)}");
        }
        return lines;
    }

    /// <summary>
    /// A card's battle in words, each enemy named from the player's files: "a battle on the road (field 0x2F): 3 to 5 x enemy:7
    /// (Bandit) at quality lore / 4 + 1".
    /// </summary>
    internal static string BattleWords(DataBattle battle, GameData game)
    {
        var types = game.Enemies.Types;
        // a mod's new type (release 1.3 R5a) by its id, a game type by its number
        string Enemy(int type) => (game.NewEnemy(type) is { } added ? added.Enemy.Id : $"enemy:{type}") + $" ({(type >= 0 && type < types.Count ? types[type].Name : "?")})";
        var foes = battle.Foes.Select(f => $"{f.Count} x {Enemy(f.Type)} at quality {f.Quality}");
        var field = DataBattle.NamedFields.Values.Contains(battle.Field)
            ? $"on the {DataBattle.FieldName(battle.Field)} (field 0x{battle.Field:X2})" : $"on field 0x{battle.Field:X2}";
        return $"a battle {field}: {string.Join(", ", foes)}";
    }

    /// <summary>Where a battle's results lead, in words ("won: page \"spoils\", fled: card 2 …"), a missing one with where it goes instead.</summary>
    internal static string ResultWords(BattleResults results)
    {
        static string To(CardTarget t) => t switch
        {
            CardTarget.Page p => $"page \"{p.Id}\"",
            CardTarget.Card c => $"card {c.Number}",
            CardTarget.Original => "the game's card",
            _ => "the card before",
        };
        return $"won: {To(results.Won)}, fled: {(results.Fled is { } f ? To(f) : $"{To(results.Beaten)} (as beaten)")}, "
            + $"beaten: {To(results.Beaten)}, surrendered: {(results.Surrendered is { } s ? To(s) : $"{To(results.Beaten)} (as beaten)")}";
    }

    /// <summary>
    /// The notes of a mod's cards (they do not stop the mod): a <c>takeItem</c> no <c>has</c> of the same option guards (the option can
    /// be chosen without the item: nothing is taken); a fame loss (under the Original preset it follows the original's bug); a test's
    /// chance that never changes and lies outside 1..99 (it is kept at 1 or 99); a page id a text key cannot hold; and, for each language
    /// folder of the mod (<c>text/&lt;language&gt;/</c>), its keys not translated, those no page uses, and what its Fluent files cannot say.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Notes(ModFolder mod, string id, string folder, GameData? game = null)
    {
        var notes = new List<RecordFinding>();
        foreach (var (where, battle, results) in Battles(mod))
        {
            notes.AddRange(BattleNotes(mod, where, battle, results, game));
        }
        // a declared value no card sets is always its default; one no card reads changes nothing the player sees
        var set = Places(mod).SelectMany(p => p.Effects.Actions).Select(a => a switch
        {
            CardAction.SetState s => s.Value,
            CardAction.ClearState c => c.Value,
            _ => null,
        }).OfType<StateValue>().ToHashSet();
        var read = Expressions(mod).SelectMany(e => e.ReadsState).ToHashSet();
        foreach (var value in mod.State)
        {
            var where = $"state \"{value.Name}\"";
            if (!set.Contains(value) && !read.Contains(value))
            {
                notes.Add(new RecordFinding(ModFolders.ManifestName, where, "is declared but no card sets or reads it"));
            }
            else if (!set.Contains(value))
            {
                notes.Add(new RecordFinding(ModFolders.ManifestName, where, $"is read but no card sets it: it is always {(value.Kind == StateKind.Flag ? "no" : value.Kind == StateKind.Date ? "never (0)" : "0")}"));
            }
            else if (!read.Contains(value))
            {
                notes.Add(new RecordFinding(ModFolders.ManifestName, where, "is set but no card reads it (in an \"if\", a chance or a \"to\")"));
            }
        }
        notes.AddRange(QuestNotes(mod));
        foreach (var (where, effects, _, skillTest) in Places(mod))
        {
            if (effects.Actions.OfType<CardAction.Fame>().Any(f => f.Size < 0))
            {
                notes.Add(new RecordFinding(ModFolders.ManifestName, where,
                    "a fame loss uses the game's fame-cost rule: under the Original preset it follows the original's bug (the fame becomes "
                    + "the cost minus the fame, often far below 0); under Fixed and Restored the cost is taken off"));
            }
            if (skillTest?.Chance is { IsConstant: true } chance && chance.ConstantValue is < 1 or > 99)
            {
                notes.Add(new RecordFinding(ModFolders.ManifestName, where,
                    $"the test's chance is always {chance.ConstantValue}, kept at {Math.Clamp(chance.ConstantValue, 1, 99)} as the game's cards keep theirs"));
            }
        }
        foreach (var card in mod.Cards)
        {
            foreach (var page in card.Pages)
            {
                var where = $"card {card.Number}, page \"{page.Id}\"";
                foreach (var take in page.Effects.Actions.OfType<CardAction.TakeItem>())
                {
                    notes.Add(new RecordFinding(ModFolders.ManifestName, where, $"takes item:{take.Code} whenever the page shows; with none carried nothing is taken"));
                }
                foreach (var (option, i) in page.Options.Select((o, i) => (o, i)))
                {
                    foreach (var take in option.Effects.Actions.OfType<CardAction.TakeItem>())
                    {
                        if (!option.Condition.Tests.OfType<CardTest.Has>().Any(h => h.Code == take.Code))
                        {
                            notes.Add(new RecordFinding(ModFolders.ManifestName, $"{where}, option {i + 1}",
                                $"takes item:{take.Code} but no \"has\" in its \"if\" asks for it: it can be chosen without the item, and nothing is taken"));
                        }
                    }
                }
                if (page.Block >= 0 && !ModTextKeys.CanBeTranslated(id, page.Id))
                {
                    notes.Add(new RecordFinding(ModFolders.ManifestName, where,
                        "its id holds a sign a text key cannot (only letters, digits, - and _), so its text cannot be translated"));
                }
            }
        }
        var wanted = Keys(mod).Where(k => ModTranslations.IsFluentKey(k.Key)).Select(k => KeyMangling.ToFluentId(k.Key)).ToHashSet(StringComparer.Ordinal);
        var texts = Path.Combine(folder, "text");
        if (Directory.Exists(texts))
        {
            foreach (var language in Directory.EnumerateDirectories(texts).Order(StringComparer.Ordinal))
            {
                var tag = Path.GetFileName(language);
                var have = new HashSet<string>(StringComparer.Ordinal);
                var localizer = new FluentLocalizer(tag, OriginalTable.Empty, null, pseudoTransform: false);
                foreach (var file in Directory.EnumerateFiles(language, "*.ftl", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
                {
                    var text = File.ReadAllText(file);
                    have.UnionWith(FtlSource.Messages(text).Select(m => m.Id));
                    foreach (var problem in localizer.AddOverlay(Path.GetRelativePath(folder, file).Replace('\\', '/'), text))
                    {
                        notes.Add(new RecordFinding($"text/{tag}", "", problem.ToString()));
                    }
                }
                var missing = wanted.Where(k => !have.Contains(k)).Order(StringComparer.Ordinal).ToList();
                var unused = have.Where(k => !wanted.Contains(k)).Order(StringComparer.Ordinal).ToList();
                if (missing.Count > 0)
                {
                    notes.Add(new RecordFinding($"text/{tag}", "", $"{missing.Count} text(s) not translated (the mod's own words show): {string.Join(", ", missing)}"));
                }
                if (unused.Count > 0)
                {
                    notes.Add(new RecordFinding($"text/{tag}", "", $"{unused.Count} key(s) no page of the mod has (renamed or removed pages?): {string.Join(", ", unused)}"));
                }
            }
        }
        return notes;
    }

    /// <summary>
    /// The notes of the mod's quests (release 1.3 V6; they do not stop the mod): a quest no card starts (it never shows, and every
    /// <c>quest.</c> test of it reads "not started"), one no card ends (it stays active, or expires at its deadline), and a journal
    /// entry no card reaches (its text never shows).
    /// </summary>
    private static IEnumerable<RecordFinding> QuestNotes(ModFolder mod)
    {
        var actions = Places(mod).SelectMany(p => p.Effects.Actions).ToList();
        foreach (var quest in mod.Quests)
        {
            var where = $"quest \"{quest.Id}\"";
            var starts = actions.OfType<CardAction.StartQuest>().Where(a => a.Quest == quest).ToList();
            if (starts.Count == 0)
            {
                yield return new RecordFinding(ModFolders.ManifestName, where, "is declared but no card starts it: it is never shown, and it always reads as not started");
                continue;
            }
            if (!actions.OfType<CardAction.EndQuest>().Any(a => a.Quest == quest && !a.Forget))
            {
                yield return new RecordFinding(ModFolders.ManifestName, where,
                    starts.Any(s => s.ExpiresHours is not null) ? "no card ends it as done or failed: it stays active until its deadline, then expires"
                    : "no card ends it as done or failed, and it has no deadline: it stays active");
            }
            var reached = starts.Select(s => s.Entry)
                .Concat(actions.OfType<CardAction.QuestJournal>().Where(a => a.Quest == quest).Select(a => a.Entry))
                .Concat(actions.OfType<CardAction.EndQuest>().Where(a => a.Quest == quest).Select(a => a.Entry).OfType<string>())
                .ToHashSet(StringComparer.Ordinal);
            foreach (var entry in quest.Entries.Where(e => !reached.Contains(e.Name)))
            {
                yield return new RecordFinding(ModFolders.ManifestName, $"{where}, journal entry \"{entry.Name}\"", "no card moves the quest to it: its text never shows");
            }
        }
    }

    /// <summary>
    /// The notes of a card's battle (release 1.3 V5; they do not stop the mod): a battlefield number with a setup of its own (a timer,
    /// waves, a castle …); three groups of three different kinds, of which the battle may show only two (it has two figure slots for
    /// enemies); and results after which no page calls <c>rejoin</c> or <c>dropAway</c>, so members who left the field come back
    /// when the card ends (the safety net).
    /// </summary>
    private static IEnumerable<RecordFinding> BattleNotes(ModFolder mod, string where, DataBattle battle, BattleResults results, GameData? game)
    {
        if (DataBattle.OwnSetup(battle.Field) is { } setup)
        {
            yield return new RecordFinding(ModFolders.ManifestName, where,
                $"field 0x{battle.Field:X2} has {setup}: a card's band may not fight there as on the road (the five named fields have none)");
        }
        if (game is not null && battle.Foes.Count == DataBattle.MaxGroups)
        {
            // the catalogue, which holds the mods' new types too (each a look of its own: its own sheets)
            var enemies = game.Enemies;
            if (battle.Foes.Where(f => f.Type >= 0 && f.Type < enemies.Types.Count).Select(f => EnemySheets.FirstTemplate(enemies, f.Type)).Distinct().Count()
                == DataBattle.MaxGroups)
            {
                yield return new RecordFinding(ModFolders.ManifestName, where,
                    "its three groups are three different kinds: the battle shows two enemy looks at once, so the third may not be placed");
            }
        }
        var card = mod.Cards.First(c => where.StartsWith($"card {c.Number},", StringComparison.Ordinal));
        var lacking = new[] { ("won", (CardTarget?)results.Won), ("fled", results.Fled ?? results.Beaten), ("beaten", results.Beaten), ("surrendered", results.Surrendered ?? results.Beaten) }
            .Where(r => !Settles(card, r.Item2!)).Select(r => r.Item1).ToList();
        if (lacking.Count > 0)
        {
            yield return new RecordFinding(ModFolders.ManifestName, where,
                $"after {string.Join(", ", lacking)} no page calls \"rejoin\" or \"dropAway\": members who left the field come back when the card ends");
        }
    }

    /// <summary>Whether a page the battle leads to (or one after it, on the same card) calls <c>rejoin</c> or <c>dropAway</c>.</summary>
    private static bool Settles(DataCardDefinition card, CardTarget start)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<CardTarget>([start]);
        while (queue.TryDequeue(out var target))
        {
            if (target is not CardTarget.Page { Id: var id } || !seen.Add(id) || card.Pages.FirstOrDefault(p => p.Id == id) is not { } page)
            {
                continue;
            }
            var actions = page.Effects.Actions.Concat(page.Options.SelectMany(o => o.Effects.Actions));
            if (actions.Any(a => a is CardAction.Rejoin or CardAction.DropAway))
            {
                return true;
            }
            foreach (var next in ModSet.Targets(page))
            {
                queue.Enqueue(next);
            }
        }
        return false;
    }

    /// <summary>Every battle page of the mod's cards, with where it is.</summary>
    private static IEnumerable<(string Where, DataBattle Battle, BattleResults Results)> Battles(ModFolder mod) =>
        mod.Cards.SelectMany(card => card.Pages.Where(p => p.Battle is not null)
            .Select(p => ($"card {card.Number}, page \"{p.Id}\"", p.Battle!, p.Results!)));

    /// <summary>
    /// The English template of the mod's text keys (Copy keys): one Fluent message per page text and option line, its value the mod's
    /// own words in the written form of a card text, to paste into <c>text/&lt;language&gt;/cards.ftl</c> and translate.
    /// </summary>
    public static string KeyTemplate(ModFolder mod, IReadOnlyList<Darklands.Content.Records.NewItem>? newItems = null,
        IReadOnlyList<Darklands.Content.Records.NewEnemy>? newEnemies = null, IReadOnlyList<Darklands.Content.Records.NewSaint>? newSaints = null,
        IReadOnlyList<Darklands.Content.Records.NewPotion>? newPotions = null)
    {
        var text = new StringBuilder();
        text.Append("# ").Append(mod.Source.Name).Append(' ').Append(mod.Source.Version)
            .Append(": the texts of its cards, to translate (docs/MODS.md \"Translating a mod\")\n");
        foreach (var (key, where, words) in Keys(mod))
        {
            if (!ModTranslations.IsFluentKey(key))
            {
                continue;
            }
            text.Append("\n# ").Append(where).Append('\n')
                .Append(KeyMangling.ToFluentId(key)).Append(" =").Append(TranslatorTemplate.CardValueOf(words)).Append('\n');
        }
        // the names of the mod's new items (release 1.3 R5): the item's name and short name
        // (a new potion, release 1.3 R5c, is a new item too)
        foreach (var item in (newItems ?? []).Concat((newPotions ?? []).Select(p => p.AsItem)))
        {
            text.Append("\n# new item \"").Append(item.Id).Append("\", name\n")
                .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewItems.NameKey(item.Id))).Append(" = ").Append(item.Name).Append('\n');
            text.Append("\n# new item \"").Append(item.Id).Append("\", short name\n")
                .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewItems.ShortNameKey(item.Id))).Append(" = ").Append(item.ShownShortName).Append('\n');
        }
        // the names of the mod's new enemy types (release 1.3 R5a)
        foreach (var enemy in newEnemies ?? [])
        {
            text.Append("\n# new enemy type \"").Append(enemy.Id).Append("\", name\n")
                .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewEnemies.NameKey(enemy.Id))).Append(" = ").Append(enemy.Name).Append('\n');
        }
        // the names and descriptions of the mod's new saints (release 1.3 R5b)
        foreach (var saint in newSaints ?? [])
        {
            text.Append("\n# new saint \"").Append(saint.Id).Append("\", name\n")
                .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewSaints.NameKey(saint.Id))).Append(" = ").Append(saint.Name).Append('\n');
            text.Append("\n# new saint \"").Append(saint.Id).Append("\", short name\n")
                .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewSaints.ShortNameKey(saint.Id))).Append(" = ").Append(saint.ShownShortName).Append('\n');
            if (saint.Description is { } description)
            {
                text.Append("\n# new saint \"").Append(saint.Id).Append("\", description on the prayer screen\n")
                    .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewSaints.DescriptionKey(saint.Id))).Append(" = ").Append(description).Append('\n');
            }
        }
        // the texts of the mod's new potions' formulae (release 1.3 R5c), grade by grade: name, short name, and the description it gives
        foreach (var potion in newPotions ?? [])
        {
            for (var g = 0; g < potion.Grades.Count; g++)
            {
                var formula = potion.Formula(Darklands.Content.Records.NewPotions.FirstFormula + g, g);
                var where = $"\n# new potion \"{potion.Id}\", formula of grade {g + 1}";
                text.Append(where).Append(", name\n")
                    .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewPotions.FormulaNameKey(potion.Id, g))).Append(" = ").Append(formula.Name).Append('\n');
                text.Append(where).Append(", short name\n")
                    .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewPotions.FormulaShortNameKey(potion.Id, g))).Append(" = ").Append(formula.ShortName).Append('\n');
                if (potion.Grades[g].Description is { } description)
                {
                    text.Append(where).Append(", description\n")
                        .Append(KeyMangling.ToFluentId(Darklands.Content.Records.NewPotions.FormulaDescriptionKey(potion.Id, g))).Append(" = ").Append(description).Append('\n');
                }
            }
        }
        return text.ToString();
    }

    /// <summary>
    /// Every text key of the mod's cards, where it is, and the mod's own words in the written form; then each quest's title and
    /// journal entries (release 1.3 V6), and each line the mod adds to a game menu with its hint (release 1.3 V8).
    /// </summary>
    private static IEnumerable<(string Key, string Where, string Words)> Keys(ModFolder mod)
    {
        foreach (var line in mod.Attachments)
        {
            var where = $"line on the {line.At.Name} to card {line.Card}";
            yield return (line.Key, where, System.Text.Encoding.ASCII.GetString(line.Text));
            if (line.Hint is { } hint)
            {
                yield return (line.Key + "-hint", where + ", hint", hint);
            }
        }
        foreach (var quest in mod.Quests)
        {
            yield return (ModTextKeys.QuestTitle(mod.Source.Id, quest.Id), $"quest \"{quest.Id}\", title", quest.Title);
            foreach (var entry in quest.Entries)
            {
                yield return (ModTextKeys.QuestEntry(mod.Source.Id, quest.Id, entry.Name), $"quest \"{quest.Id}\", journal entry \"{entry.Name}\"", entry.Text);
            }
        }
        foreach (var card in mod.Cards)
        {
            foreach (var page in card.Pages.Where(p => p.Block >= 0))
            {
                var keys = card.Texts.TextKeys![page.Block];
                var parts = Parts(card.Texts.Blocks[page.Block].Text);
                for (var i = 0; i < keys.Count && i < parts.Count; i++)
                {
                    var where = $"card {card.Number}, page \"{page.Id}\"" + (i == 0 ? "" : $", option {i}");
                    yield return (keys[i], where, CardTextForm.ToWritten(parts[i]));
                }
            }
        }
    }

    /// <summary>A mod block's parts: the page's text, then each option line (as ModFolder joins them: a line break, the marker 0x15).</summary>
    private static List<byte[]> Parts(byte[] block)
    {
        var parts = new List<byte[]>();
        var start = 0;
        for (var i = 0; i + 1 < block.Length; i++)
        {
            if (block[i] == 0x0A && block[i + 1] == 0x15)
            {
                parts.Add(block[start..i]);
                start = i + 2;
                i++;
            }
        }
        parts.Add(block[start..]);
        return parts;
    }

    /// <summary>Every expression of the mod's cards: in an <c>if</c>, a test's chance and a <c>set</c>'s <c>to</c>.</summary>
    private static IEnumerable<CardExpression> Expressions(ModFolder mod)
    {
        static IEnumerable<CardExpression> Of(CardTest test) => test switch
        {
            CardTest.Expression e => [e.Condition],
            CardTest.Not not => Of(not.Test),
            _ => [],
        };
        foreach (var (_, effects, condition, test) in Places(mod))
        {
            foreach (var expression in condition.Tests.SelectMany(Of))
            {
                yield return expression;
            }
            foreach (var set in effects.Actions.OfType<CardAction.SetState>())
            {
                yield return set.To;
            }
            if (test?.Chance is { } chance)
            {
                yield return chance;
            }
        }
        foreach (var (_, battle, _) in Battles(mod))
        {
            foreach (var foe in battle.Foes)
            {
                foreach (var amount in new[] { foe.Count.Expression, foe.Quality.Expression }.OfType<CardExpression>())
                {
                    yield return amount;
                }
            }
        }
    }

    /// <summary>Every page and option of the mod's cards, with what it does and asks, and its skill test (null: none).</summary>
    private static IEnumerable<(string Where, CardEffects Effects, CardCondition Condition, SkillTest? Test)> Places(ModFolder mod)
    {
        foreach (var card in mod.Cards)
        {
            foreach (var page in card.Pages)
            {
                var where = $"card {card.Number}, page \"{page.Id}\"";
                yield return (where, page.Effects, page.If ?? CardCondition.None, page.Test);
                foreach (var (option, i) in page.Options.Select((o, i) => (o, i)))
                {
                    yield return ($"{where}, option {i + 1}", option.Effects, option.Condition, option.Test);
                }
            }
        }
    }
}
