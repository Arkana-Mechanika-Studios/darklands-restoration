using System.Text;
using Darklands.Content;
using Darklands.Content.Formats.Text;
using Darklands.Content.Records;
using Darklands.Localization;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Workshop's look at a mod's cards beyond the game's own check (release 1.3, V1): what they give, take, test and teach, named
/// from the player's files; notes that do not stop the mod (a take no <c>has</c> guards, a page id that cannot be translated, a
/// translation's missing or unused keys); and the English template of the mod's text keys for a translator (docs/MODS.md
/// "Translating a mod").
/// </summary>
/// <remarks>Not in the original: the Workshop's pages. It reads the mod's folder only; it never writes.</remarks>
internal static class ModCardCheck
{
    /// <summary>
    /// The cards' item and saint actions and tests, one line each, with each id's name from the player's files ("card 366, page
    /// \"shrine\", option 1: gives item:58 (Candle)"): the names are only shown, never written into the mod.
    /// </summary>
    public static IReadOnlyList<string> Uses(ModFolder mod, GameData game)
    {
        string Item(int code) => $"item:{code} ({(code < game.World.Items.Items.Count ? game.World.Items.Items[code].Name : "?")})";
        string Saint(int saint) => $"saint:{saint} ({(saint < game.World.Items.Saints.Count ? game.World.Items.Saints[saint].FullName : "?")})";
        string Test(CardTest test) => test switch
        {
            CardTest.Has has => $"asks whether {has.Who} has {(has.Count > 1 ? $"{has.Count} x " : "")}{Item(has.Code)}{(has.Quality > 0 ? $" of quality {has.Quality} or better" : "")}",
            CardTest.Knows knows => $"asks whether {knows.Who} knows {Saint(knows.Saint)}",
            CardTest.Not not => "the opposite: " + Test(not.Test),
            _ => test.ToString(),
        };
        string? Action(CardAction action) => action switch
        {
            CardAction.GiveItem give => $"gives {(give.Count > 1 ? $"{give.Count} x " : "")}{Item(give.Code)}{(give.Quality is { } q ? $" of quality {q}" : "")} to {give.To}",
            CardAction.TakeItem take => $"takes {(take.Count > 1 ? $"up to {take.Count} x " : "")}{Item(take.Code)} from {take.From}",
            CardAction.LoseItems lose => $"loses things ({lose.Who})",
            CardAction.KeepItems keep => $"keeps each stack with {keep.Percent}% ({keep.Who})",
            CardAction.TeachSaint teach => $"teaches {Saint(teach.Saint)} to {teach.To}",
            _ => null,
        };
        var lines = new List<string>();
        foreach (var (where, effects, condition) in Places(mod))
        {
            lines.AddRange(condition.Tests.Select(t => $"{where}: {Test(t)}"));
            lines.AddRange(effects.Actions.Select(Action).OfType<string>().Select(a => $"{where}: {a}"));
        }
        return lines;
    }

    /// <summary>
    /// The notes of a mod's cards (they do not stop the mod): a <c>takeItem</c> no <c>has</c> of the same option guards (the option can
    /// be chosen without the item: nothing is taken); a page id a text key cannot hold; and, for each language folder of the mod
    /// (<c>text/&lt;language&gt;/</c>), its keys not translated, those no page uses, and what its Fluent files cannot say.
    /// </summary>
    public static IReadOnlyList<RecordFinding> Notes(ModFolder mod, string id, string folder)
    {
        var notes = new List<RecordFinding>();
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
    /// The English template of the mod's text keys (Copy keys): one Fluent message per page text and option line, its value the mod's
    /// own words in the written form of a card text, to paste into <c>text/&lt;language&gt;/cards.ftl</c> and translate.
    /// </summary>
    public static string KeyTemplate(ModFolder mod)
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
        return text.ToString();
    }

    /// <summary>Every text key of the mod's cards, where it is, and the mod's own words in the written form.</summary>
    private static IEnumerable<(string Key, string Where, string Words)> Keys(ModFolder mod)
    {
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

    /// <summary>Every page and option of the mod's cards, with what it does and asks.</summary>
    private static IEnumerable<(string Where, CardEffects Effects, CardCondition Condition)> Places(ModFolder mod)
    {
        foreach (var card in mod.Cards)
        {
            foreach (var page in card.Pages)
            {
                var where = $"card {card.Number}, page \"{page.Id}\"";
                yield return (where, page.Effects, page.If ?? CardCondition.None);
                foreach (var (option, i) in page.Options.Select((o, i) => (o, i)))
                {
                    yield return ($"{where}, option {i + 1}", option.Effects, option.Condition);
                }
            }
        }
    }
}
