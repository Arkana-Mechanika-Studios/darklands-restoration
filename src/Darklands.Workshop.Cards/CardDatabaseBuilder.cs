using System.Globalization;
using System.Text.RegularExpressions;
using Darklands.CardMap;

namespace Darklands.Workshop.Cards;

/// <summary>
/// Builds the card database from the card map's engine (<see cref="CardMapBuilder"/>: the code graph of the card scripts joined with
/// the world state and the player's own game folder): the same facts, as tables, with what the Cards page adds to them, a status
/// per card, the themes the filters select and the pictures each card shows.
/// </summary>
public static partial class CardDatabaseBuilder
{
    /// <summary>The version of the tables; a stored database of another version is built again.</summary>
    public const int SchemaVersion = 3;

    /// <summary>Builds the database of the sources at <paramref name="sourceRoot"/> and the player's <paramref name="gameFolder"/>.</summary>
    public static CardDatabase Build(string sourceRoot, string? gameFolder, TextWriter? log = null)
    {
        var map = CardMapBuilder.Build(sourceRoot, gameFolder, "", log);
        return From(map, sourceRoot);
    }

    /// <summary>The tables of a card map already built (<paramref name="sourceRoot"/>: where its source paths are, for the pictures).</summary>
    public static CardDatabase From(CardMapDocument map, string? sourceRoot)
    {
        ArgumentNullException.ThrowIfNull(map);
        var blocks = map.Files.SelectMany(f => f.Blocks.Select(b => new BlockRow
        {
            File = f.Name,
            Index = b.Index,
            Opening = b.Opening,
            Options = b.Options,
            Text = b.Text,
            Status = b.Status,
            Refs = b.Refs,
            MenuTwins = b.MenuTwins,
            Themes = TextThemes(b.Text),
        })).ToList();
        var blocksByFile = blocks.ToLookup(b => b.File, StringComparer.OrdinalIgnoreCase);

        var texts = new List<TextUse>();
        var exits = new List<ExitRow>();
        var access = new List<AccessRow>();
        var notes = new List<NoteRow>();
        foreach (var c in map.Cards)
        {
            // a card only a Fixed or Restored rule lets the party reach shows its texts only with that rule on
            var restored = c.Flags.Contains("mode-only-entry");
            texts.AddRange(c.Texts.Select(t => new TextUse
            {
                Card = c.Number,
                Block = t.Block,
                Expression = t.Expression,
                File = t.File == CardScanner.PreviousFile ? t.File : GameFolder.FileKey(t.File),
                Via = t.Via,
                MenuLine = t.MenuLine,
                At = Spot(t.At),
                Verdict = restored && t.Verdict == Verdicts.Possible ? Verdicts.ModeOnly : t.Verdict,
                Conditions = Conditions(t.Guards),
            }));
            exits.AddRange(c.Exits.Select(e => new ExitRow
            {
                From = c.Number,
                To = e.Target,
                Special = e.Special,
                Expression = e.Expression,
                MenuLine = e.MenuLine,
                At = Spot(e.At),
                Verdict = e.Verdict,
                Conditions = Conditions(e.Guards),
            }));
            access.AddRange(c.Access.Select(a => new AccessRow
            {
                Card = c.Number,
                Key = a.Key,
                Kind = a.Kind,
                Expression = a.Expression,
                Detail = a.Detail,
                MenuLine = a.MenuLine,
                At = Spot(a.At),
                Verdict = a.TestVerdict,
                Why = a.Why,
            }));
            notes.AddRange(c.Notes.Select(n => new NoteRow(c.Number, n.Kind, n.Text, Spot(n.At), n.Annotates)));
        }

        // the themes of the code: of each card's conditions and tests, then of the cards entered only from a theme's paths
        var codeThemes = map.Cards.ToDictionary(c => c.Number, c => CodeThemes(c));
        Propagate(map.Cards, codeThemes);

        var cards = map.Cards.Select(c =>
        {
            var files = c.Loads.Where(l => l.Kind is "loads" or "names" && !l.File.StartsWith('('))
                .Select(l => GameFolder.FileKey(l.File)).Distinct().ToList();
            if (c.MsgName.Length > 0 && !files.Contains(GameFolder.FileKey(c.MsgName)))
            {
                files.Insert(0, GameFolder.FileKey(c.MsgName));
            }
            else if (c.MsgName.Length > 0)
            {
                files.Remove(GameFolder.FileKey(c.MsgName));
                files.Insert(0, GameFolder.FileKey(c.MsgName));
            }
            // a theme of its own texts that are never shown (the war and fair variants of the streets' texts)
            var themes = new SortedSet<string>(codeThemes[c.Number], StringComparer.Ordinal);
            foreach (var b in files.Take(1).SelectMany(f => blocksByFile[f]).Where(b => b.Status != BlockStatus.Shown))
            {
                themes.UnionWith(b.Themes);
            }
            return new CardRow
            {
                Number = c.Number,
                Name = c.MsgName,
                Class = c.Class,
                Summary = c.Summary,
                At = Spot(c.At),
                MsgName = c.MsgName,
                TextSource = c.TextSource,
                Status = Status(c.Flags),
                Themes = [.. themes],
                Flags = c.Flags,
                Pictures = Pictures(c, sourceRoot),
                Files = files,
                OtherEntries = c.OtherEntries,
                ModeEntries = c.ModeEntries,
            };
        }).ToList();

        var states = map.States.Select(s => new StateRow
        {
            Key = s.Key,
            Label = s.Label,
            Category = s.Category,
            Verdict = s.Verdict,
            Values = s.Values,
            Bits = s.Bits,
            Data = s.Data,
        }).ToList();
        var sites = map.States.SelectMany(s =>
            s.Writers.Select(w => Site(s.Key, "writer", w)).Concat(s.Readers.Select(r => Site(s.Key, "reader", r)))).ToList();
        CardFields(cards, sourceRoot, states, sites);

        return new CardDatabase
        {
            Meta = new Dictionary<string, string>
            {
                ["schema"] = SchemaVersion.ToString(CultureInfo.InvariantCulture),
                ["built"] = map.Generated,
                ["game"] = map.GameFolder,
                ["binding-errors"] = map.BindingErrors.ToString(CultureInfo.InvariantCulture),
                ["warnings"] = string.Join("\n", map.Warnings),
            },
            Cards = cards,
            Texts = texts,
            Exits = exits,
            Blocks = blocks,
            Access = access,
            States = states,
            Sites = sites,
            Notes = notes,
        };
    }

    /// <summary>The category of a card's own fields on the state page.</summary>
    public const string CardFieldCategory = "card field";

    // T5: a card's own fields (`private bool _revoltSeen;`): state the card keeps between its visits, outside the world state the
    //   card map models (the original's module flags in the data segment). Each with the lines of its card that set and read it.
    private static void CardFields(List<CardRow> cards, string? sourceRoot, List<StateRow> states, List<StateSiteRow> sites)
    {
        if (sourceRoot is null)
        {
            return;
        }
        foreach (var group in cards.Where(c => c.At.File.Length > 0).GroupBy(c => c.At.File))
        {
            var path = Path.Combine(sourceRoot, group.Key.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(path))
            {
                continue;
            }
            var lines = File.ReadAllLines(path);
            var card = group.First();
            for (var i = 0; i < lines.Length; i++)
            {
                var m = FieldDeclaration().Match(lines[i]);
                if (!m.Success || m.Groups["type"].Value is not ("bool" or "int" or "short" or "byte" or "long" or "uint"))
                {
                    continue;
                }
                var name = m.Groups["name"].Value;
                var key = $"card.{card.Class}.{name}";
                var summary = i > 0 ? DocSummary(lines, i) : "";
                states.Add(new StateRow
                {
                    Key = key,
                    Label = summary.Length > 0 ? summary : $"a field of {card.Class} (card 0x{card.Number:X2})",
                    Category = CardFieldCategory,
                    Verdict = (m.Groups["static"].Success ? "a static field" : "a field of the card")
                        + ": kept between the card's visits, while the game runs (not per city); not in the world state the card map judges",
                    Values = [m.Groups["init"].Success ? m.Groups["init"].Value.Trim() : m.Groups["type"].Value == "bool" ? "false" : "0"],
                });
                var use = new System.Text.RegularExpressions.Regex($@"(?<![\w.])(?:this\.)?{name}\b");
                for (var j = 0; j < lines.Length; j++)
                {
                    if (j == i || !use.IsMatch(lines[j]) || lines[j].TrimStart().StartsWith("//", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var text = lines[j].Trim();
                    var writes = new System.Text.RegularExpressions.Regex($@"\b{name}\s*(?:[-+*/|&^]?=(?!=)|\+\+|--)|(?:\+\+|--){name}\b").IsMatch(text);
                    sites.Add(new StateSiteRow
                    {
                        Key = key,
                        Role = writes ? "writer" : "reader",
                        Kind = writes ? "write" : text.StartsWith("if (", StringComparison.Ordinal) || text.Contains(" ? ", StringComparison.Ordinal) ? "test" : "read",
                        Where = $"card 0x{card.Number:X2} {card.Class}",
                        Card = card.Number,
                        Detail = text,
                        At = new Spot(group.Key, j + 1),
                    });
                }
            }
        }
    }

    // the text of the /// <summary> just above a declaration (the comment lines between are skipped)
    private static string DocSummary(string[] lines, int at)
    {
        var k = at - 1;
        while (k >= 0 && lines[k].TrimStart().StartsWith("//", StringComparison.Ordinal) && !lines[k].TrimStart().StartsWith("///", StringComparison.Ordinal))
        {
            k--;
        }
        var doc = new List<string>();
        while (k >= 0 && lines[k].TrimStart().StartsWith("///", StringComparison.Ordinal))
        {
            doc.Insert(0, lines[k].TrimStart()[3..].Trim());
            k--;
        }
        var all = string.Join(" ", doc);
        var summary = System.Text.RegularExpressions.Regex.Match(all, @"<summary>(?<s>.*?)</summary>");
        return summary.Success ? System.Text.RegularExpressions.Regex.Replace(summary.Groups["s"].Value, "<[^>]+>", "").Trim() : "";
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^    (?:private |internal |public |protected )?(?<static>static )?(?<type>[A-Za-z][\w<>?]*) (?<name>_?[A-Za-z]\w*)(?: = (?<init>[^;]+))?;\s*$")]
    private static partial System.Text.RegularExpressions.Regex FieldDeclaration();

    private static StateSiteRow Site(string key, string role, StateSite s) => new()
    {
        Key = key,
        Role = role,
        Kind = s.Kind,
        Where = s.Where,
        Card = s.Card,
        Detail = s.Detail,
        At = Spot(s.At),
        Live = s.Live,
        Verdict = s.Verdict,
    };

    private static Spot Spot(SourceSpot s) => new(s.File, s.Line);

    private static List<Condition> Conditions(List<GuardEntry> guards) => [.. guards.Select(g => new Condition(g.Text, g.Verdict, g.Why))];

    /// <summary>A card's status from the map's flags: no way in, only impossible ways in, never-shown blocks, all shown.</summary>
    internal static string Status(IReadOnlyCollection<string> flags) =>
        flags.Contains("only-impossible-entries") ? CardStatus.Impossible
        : flags.Contains("mode-only-entry") ? CardStatus.RestoredOnly
        : flags.Contains("no-entry") ? CardStatus.NoEntry
        : flags.Contains("has-unshown-blocks") ? CardStatus.Unshown
        : CardStatus.AllShown;

    // ---------------------------------------------------------------- themes

    // war: the city's flags (place query 0x20, 32 in the rules) tested for bit 1 or 2, or an exact 1 or 2 (preparing for war, besieged)
    [GeneratedRegex(@"(0x20\)|, ?32\)|\.Flags)\)?\s*(&\s*(1|2|3)\b|[!=]=\s*(1|2)\b)")]
    private static partial Regex WarTest();

    // a write of the war bits (the Hussite band: |= 0x81)
    [GeneratedRegex(@"\|=\s*0x8[1-3]\b|\|=\s*0x0?[1-3]\b")]
    private static partial Regex WarWrite();

    [GeneratedRegex(@"HereQuery\(0x23\)|LocationQuery\([^)]*0x23\)|FairSeen|FairWage|FestivalDay|Fair\b")]
    private static partial Regex FairTest();

    [GeneratedRegex(@"Politics|PoliticsQuest|CityPolitics|RevolutionSupport|UprisingFlag|(0x20\)|\.Flags)\)?\s*&\s*0x80|\(sbyte\)c\.LocationQuery\([^)]*0x20\)\s*<\s*0")]
    private static partial Regex PoliticsTest();

    // the player's texts: words of war and sieges; of fairs, festivals and the carnival (the block's own words, read at run time)
    [GeneratedRegex(@"\b(war|wars|wartime|siege|besieg\w*|besieging|warlike)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WarWords();

    [GeneratedRegex(@"\b(the|a|annual|great|this) (fair|festival|carnival)\b|\bfestival\w*|\bcarnival\b|\bfairgrounds?\b", RegexOptions.IgnoreCase)]
    private static partial Regex FairWords();

    [GeneratedRegex(@"\b(politic\w*|faction\w*|loyalist\w*|uprising|revolt\w*|rebellion)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PoliticsWords();

    /// <summary>The themes of a block's words (in the player's language: the English of 483.07).</summary>
    internal static List<string> TextThemes(string text)
    {
        var themes = new List<string>();
        if (WarWords().IsMatch(text))
        {
            themes.Add(CardTheme.War);
        }
        if (FairWords().IsMatch(text))
        {
            themes.Add(CardTheme.Fair);
        }
        if (PoliticsWords().IsMatch(text))
        {
            themes.Add(CardTheme.Politics);
        }
        return themes;
    }

    /// <summary>The themes of one condition's code.</summary>
    internal static IEnumerable<string> ConditionThemes(string code)
    {
        if (WarTest().IsMatch(code))
        {
            yield return CardTheme.War;
        }
        if (FairTest().IsMatch(code))
        {
            yield return CardTheme.Fair;
        }
        if (PoliticsTest().IsMatch(code))
        {
            yield return CardTheme.Politics;
        }
    }

    private static HashSet<string> CodeThemes(CardEntry c)
    {
        var themes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var g in c.Texts.SelectMany(t => t.Guards).Concat(c.Exits.SelectMany(e => e.Guards)))
        {
            themes.UnionWith(ConditionThemes(g.Text));
        }
        foreach (var a in c.Access)
        {
            if (a.Kind == "test")
            {
                themes.UnionWith(ConditionThemes(a.Detail));
            }
            if (a.Kind == "write" && a.Key == StateCatalog.PlaceFlags && WarWrite().IsMatch(a.Detail))
            {
                themes.Add(CardTheme.War);
            }
        }
        return themes;
    }

    // a card whose every way in (another card's exit) is behind a theme's condition, or comes from cards reached only that way, is of
    //   the theme too (card 0x73 is reached only from the wartime boat landing and from its own wall and gate cards; the sally port
    //   and the wartime gate only from it). The largest such set, counting only what a theme's exit reaches; the developers' test
    //   card (0) is not a way in.
    private static void Propagate(List<CardEntry> cards, Dictionary<int, HashSet<string>> themes)
    {
        var into = cards.SelectMany(c => c.Exits.Where(e => e.Target is int t && t != c.Number && c.Number != 0).Select(e => (From: c.Number, To: e.Target!.Value, Exit: e)))
            .ToLookup(x => x.To);
        foreach (var theme in CardTheme.All)
        {
            var origin = cards.Where(c => themes[c.Number].Contains(theme)).Select(c => c.Number).ToHashSet();
            var set = cards.Where(c => !origin.Contains(c.Number) && c.OtherEntries.Count == 0 && into[c.Number].Any()).Select(c => c.Number).ToHashSet();
            bool changed;
            do
            {
                changed = false;
                foreach (var n in set.ToList())
                {
                    if (!into[n].All(w => Themed(w.Exit, theme) || set.Contains(w.From)))
                    {
                        set.Remove(n);
                        changed = true;
                    }
                }
            }
            while (changed);
            // only what a theme's own exit leads into
            var reached = new HashSet<int>();
            var queue = new Queue<int>(set.Where(n => into[n].Any(w => Themed(w.Exit, theme))));
            while (queue.TryDequeue(out var n))
            {
                if (!reached.Add(n))
                {
                    continue;
                }
                foreach (var c in cards.Single(x => x.Number == n).Exits.Where(e => e.Target is int t && set.Contains(t)))
                {
                    queue.Enqueue(c.Target!.Value);
                }
            }
            foreach (var n in reached)
            {
                themes[n].Add(theme);
            }
        }
    }

    private static bool Themed(ExitRef exit, string theme) => exit.Guards.Any(g => ConditionThemes(g.Text).Contains(theme));

    // ---------------------------------------------------------------- pictures

    [GeneratedRegex(@"\b(?:ShowPicture|Show)\(\s*c\s*,\s*(0x[0-9A-Fa-f]+|\d+)\s*\)")]
    private static partial Regex PictureCall();

    [GeneratedRegex(@"const int \w*Picture\w*\s*=\s*(0x[0-9A-Fa-f]+|\d+)\s*;")]
    private static partial Regex PictureConstant();

    /// <summary>The names of the pictures a card shows: its card-table picture, then every numbered picture of its script.</summary>
    internal static List<string> Pictures(CardEntry c, string? sourceRoot)
    {
        var numbers = new List<int>();
        var info = Darklands.Cards.CardTable.All.FirstOrDefault(i => i.Number == c.Number);
        if (info.Picture >= 0 && info.Name.Length > 0)
        {
            numbers.Add(info.Picture);
        }
        if (sourceRoot is not null && c.At.File.Length > 0)
        {
            var path = Path.Combine(sourceRoot, c.At.File.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(path))
            {
                var code = File.ReadAllText(path);
                foreach (Match m in PictureCall().Matches(code).Concat(PictureConstant().Matches(code)))
                {
                    numbers.Add(Number(m.Groups[1].Value));
                }
            }
        }
        return [.. numbers.Where(n => n >= 0 && n < Darklands.Cards.PictureNames.All.Length).Distinct().Select(Darklands.Cards.PictureNames.Of).Where(n => n.Length > 0).Distinct()];
    }

    private static int Number(string s) => s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
        ? int.Parse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
        : int.Parse(s, CultureInfo.InvariantCulture);
}
