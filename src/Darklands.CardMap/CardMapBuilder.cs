using System.Globalization;
using Darklands.Content.Formats.Text;

namespace Darklands.CardMap;

/// <summary>
/// Builds the card map: the code graph of the card scripts (Roslyn over src/), joined with the world state every card
/// tests and every writer of it, and with the player's message files and location data.
/// </summary>
public static class CardMapBuilder
{
    /// <summary>Builds the map of the repository at <paramref name="repositoryRoot"/>; <paramref name="gameFolder"/> null or missing leaves the data and text joins out.</summary>
    public static CardMapDocument Build(string repositoryRoot, string? gameFolder, string commit = "", TextWriter? log = null) =>
        CardMapSession.Load(repositoryRoot, gameFolder, commit, log).Run(Scenario.None, log);

    /// <summary>One judging of the scanned cards under <paramref name="scenario"/> (the session's sources and data, read once).</summary>
    internal static CardMapDocument Run(CardMapSession session, Scenario scenario, TextWriter? log)
    {
        var (src, catalog, scanner, cards, join, data, messages) = (session.Sources, session.Catalog, session.Scanner, session.Cards, session.Join, session.Data, session.Messages);
        join.Reset(scenario);
        // judge, find the cards nothing can enter, drop their writes, judge again (the politics season's own cards write its facts)
        for (var round = 0; round < 8; round++)
        {
            Finish(scanner, join);
            Entries(cards, join, data);
            // only cards something points at behind impossible conditions are closed for sure; a card with no traced way in
            // at all may be placed by a battle map the game builds from its data files (mines, castles), so its writes stay
            var closed = cards.Where(c => c.Flags.Contains("only-impossible-entries")).Select(c => c.Number).ToHashSet();
            // the cards only a Fixed or Restored rule lets the party reach: their writes count only with that rule on
            var modeOnly = cards.Where(c => c.Flags.Contains("mode-only-entry")).Select(c => c.Number).ToHashSet();
            var dropped = join.DropWritersOf(closed);
            var modes = join.SetModeOnlyCards(modeOnly);
            // the rules' writers only these cards reach (CityPolitics.ConflictOutcome through the card context)
            var unreached = cards.Where(c => c.Flags.Contains("no-entry") && !c.Flags.Contains("mode-only-entry")).Select(c => c.Number).ToHashSet();
            var byCallers = join.JudgeWritersByCallers(unreached, modeOnly);
            if (!modes && !dropped && !byCallers)
            {
                break;
            }
            log?.WriteLine($"round {round + 1}: {closed.Count} cards without a way in; their writes left out");
        }
        join.JudgeRuleTests();
        var files = messages is null ? [] : TextJoin.Build(messages, cards);
        CardFlags(cards, files);
        var states = States(cards, join, catalog, data);
        return new CardMapDocument
        {
            Generated = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture),
            Commit = session.Commit,
            GameFolder = data?.Folder ?? session.GameFolder ?? "",
            BindingErrors = src.BindingErrors,
            Cards = cards,
            Files = files,
            States = states,
            UncalledMethods = join.DeadMethods(),
            Warnings = [.. session.Warnings, .. scenario.IsNone ? [] : new[] { "what if: " + scenario.Describe() + " (a hypothesis, not the game)" }],
            Scenario = scenario.IsNone ? "" : scenario.Describe(),
        };
    }

    private static int Rank(string verdict) => verdict switch
    {
        Verdicts.Impossible => 4,
        Verdicts.Dormant => 3,
        Verdicts.ModeOnly => 2,
        _ => 0,
    };

    private static void Finish(CardScanner scanner, WorldJoin join)
    {
        var cache = new Dictionary<Guard, (string, string)>();
        foreach (var p in scanner.Pendings)
        {
            p.Target.Clear();
            var worst = Verdicts.Possible;
            var seen = new HashSet<string>();
            foreach (var g in p.Guards)
            {
                if (!seen.Add(g.Kind + g.Text))
                {
                    continue;
                }
                if (!cache.TryGetValue(g, out var judged))
                {
                    judged = join.Judge(g);
                    cache[g] = judged;
                }
                var (verdict, why) = judged;
                p.Target.Add(new GuardEntry { Text = g.Text.Length > 240 ? g.Text[..240] + "…" : g.Text, Verdict = verdict, Why = why });
                if (Rank(verdict) > Rank(worst))
                {
                    worst = verdict;
                }
            }
            p.SetVerdict(worst);
        }
        foreach (var t in scanner.Tests)
        {
            var (verdict, why) = join.JudgeTest(t);
            t.Access.TestVerdict = verdict;
            t.Access.Why = why;
        }
    }

    /// <summary>
    /// The ways into each card and what they say. A card is reached in the original's play when a search from the ways in that
    /// need no card (the location data's arrival and encounter cards, the saved card, the cards the game's code names) follows
    /// possible exits to it (a cycle of cards nothing outside it points at counts as entered: a computed exit the map cannot
    /// resolve enters the sea voyages so). Of the cards it does not reach: a card nothing points at (any verdict) may be placed by a
    /// battle map the game builds from its data files (mines, castles), and stays a lead ("no-entry"), as do the cards only such
    /// cards lead to; a card reached only through a Fixed or Restored rule (code that names it behind such a rule's
    /// switch, or an exit only such a rule opens) is "mode-only-entry"; the rest are closed ("only-impossible-entries"): every way
    /// in is behind a condition that can never be true. Card 0, the developers' test card, is not a way in: the saved card's 0
    /// means none, and the sound and band tables' 0 is not a card.
    /// </summary>
    private static void Entries(List<CardEntry> cards, WorldJoin join, GameData? data)
    {
        var byNumber = cards.ToDictionary(c => c.Number);
        foreach (var c in cards)
        {
            c.Incoming = [];
            c.OtherEntries = [];
            c.ModeEntries = [];
            c.Flags = [];
        }
        foreach (var c in cards)
        {
            foreach (var e in c.Exits.Where(e => e.Target is int t && t != c.Number && e.Verdict == Verdicts.Possible))
            {
                if (byNumber.TryGetValue(e.Target!.Value, out var to) && !to.Incoming.Contains(c.Number))
                {
                    to.Incoming.Add(c.Number);
                }
            }
            // a card the saved card is set to is a way in (the card that set it goes back there); 0 is "no saved card"
            foreach (var a in c.Access.Where(a => a.Key == "card.SavedCard" && a.Kind == "write"))
            {
                var v = a.Detail.Split(' ').LastOrDefault() ?? "";
                if (v.StartsWith("0x", StringComparison.Ordinal) && int.TryParse(v[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n)
                    && n != 0 && byNumber.TryGetValue(n, out var to))
                {
                    to.OtherEntries.Add($"saved as the card to go back to by card 0x{c.Number:X2}");
                }
            }
        }
        if (data is not null)
        {
            foreach (var g in data.Places.GroupBy(p => p.Arrival))
            {
                if (g.Key != 0 && byNumber.TryGetValue(g.Key, out var to))
                {
                    to.OtherEntries.Add($"arrival card of {g.Count()} places in DARKLAND.LOC (e.g. {g.First().Name})");
                }
            }
            foreach (var g in data.Places.GroupBy(p => p.Encounter))
            {
                if (g.Key != 0 && byNumber.TryGetValue(g.Key, out var to))
                {
                    to.OtherEntries.Add($"encounter card of {g.Count()} places in DARKLAND.LOC (e.g. {g.First().Name})");
                }
            }
        }
        foreach (var g in join.CodeEntries.Where(e => e.Card != 0).GroupBy(e => e.Card))
        {
            if (!byNumber.TryGetValue(g.Key, out var to))
            {
                continue;
            }
            // a way in behind a Fixed or Restored rule counts as one when the hypothesis turns that rule on
            if (g.Where(x => x.Switch is null || join.Scenario.On(x.Switch)).Select(x => x.Where).Distinct().Take(3).ToList() is { Count: > 0 } plain)
            {
                to.OtherEntries.Add($"named as a card by the game's code at {string.Join(", ", plain)}");
            }
            if (g.Where(x => x.Switch is not null && !join.Scenario.On(x.Switch)).Select(x => x.Where).Distinct().Take(3).ToList() is { Count: > 0 } modes)
            {
                to.ModeEntries.Add($"named as a card by the game's code only with a Fixed or Restored rule on, at {string.Join(", ", modes)}");
            }
        }
        foreach (var c in cards)
        {
            c.Incoming.Sort();
            c.OtherEntries = [.. c.OtherEntries.Distinct()];
        }

        // the search: from the ways in that need no card, along the possible exits
        Dictionary<int, List<int>> Out(Func<string, bool> verdict) => cards.ToDictionary(c => c.Number, c => c.Exits
            .Where(e => e.Target is int t && t != c.Number && t != 0 && byNumber.ContainsKey(t) && verdict(e.Verdict))
            .Select(e => e.Target!.Value).Distinct().ToList());
        var possible = Out(v => v == Verdicts.Possible);
        var withModes = Out(v => v is Verdicts.Possible or Verdicts.ModeOnly);
        var any = Out(_ => true);
        var roots = cards.Where(c => c.Number != 0 && c.OtherEntries.Count > 0).Select(c => c.Number).ToList();
        var component = Components(cards.Select(c => c.Number).ToList(), any);
        var sizes = component.Values.GroupBy(v => v).ToDictionary(g => g.Key, g => g.Count());
        // a cycle of cards nothing points at counts as entered: a computed exit the map cannot resolve enters it (the sea voyages)
        var cycles = cards.Where(c => c.Number != 0 && c.ModeEntries.Count == 0 && sizes[component[c.Number]] > 1
            && cards.All(o => component[o.Number] == component[c.Number] || !any[o.Number].Any(t => component[t] == component[c.Number]))).Select(c => c.Number).ToList();
        roots.AddRange(cycles);
        var reached = Reach(roots, possible);

        // the leads: single unreached cards nothing points at (any verdict)
        var unreached = cards.Where(c => !reached.Contains(c.Number) && c.ModeEntries.Count == 0 && c.Number != 0).Select(c => c.Number).ToHashSet();
        var pointedAt = new HashSet<int>();
        foreach (var c in cards)
        {
            foreach (var t in any[c.Number].Where(t => component[t] != component[c.Number]))
            {
                pointedAt.Add(component[t]);
            }
        }
        var leads = unreached.Where(n => !pointedAt.Contains(component[n])).ToList();
        var leadReached = Reach(roots.Concat(leads), possible);
        var modeReached = Reach(roots.Concat(leads).Concat(cards.Where(c => c.ModeEntries.Count > 0).Select(c => c.Number)), withModes);
        foreach (var c in cards.Where(c => !reached.Contains(c.Number)))
        {
            c.Flags.Add("no-entry");
            if (leadReached.Contains(c.Number))
            {
                continue;
            }
            c.Flags.Add(modeReached.Contains(c.Number) ? "mode-only-entry" : "only-impossible-entries");
        }
    }

    private static HashSet<int> Reach(IEnumerable<int> from, Dictionary<int, List<int>> next)
    {
        var seen = new HashSet<int>();
        var queue = new Queue<int>(from);
        while (queue.TryDequeue(out var n))
        {
            if (seen.Add(n))
            {
                foreach (var m in next[n])
                {
                    queue.Enqueue(m);
                }
            }
        }
        return seen;
    }

    // the strongly connected components (Kosaraju): each card's component number
    private static Dictionary<int, int> Components(List<int> nodes, Dictionary<int, List<int>> next)
    {
        var order = new List<int>();
        var seen = new HashSet<int>();
        foreach (var start in nodes)
        {
            if (!seen.Add(start))
            {
                continue;
            }
            var stack = new Stack<(int Node, int Index)>();
            stack.Push((start, 0));
            while (stack.Count > 0)
            {
                var (n, i) = stack.Pop();
                if (i < next[n].Count)
                {
                    stack.Push((n, i + 1));
                    if (seen.Add(next[n][i]))
                    {
                        stack.Push((next[n][i], 0));
                    }
                }
                else
                {
                    order.Add(n);
                }
            }
        }
        var back = nodes.ToDictionary(n => n, _ => new List<int>());
        foreach (var n in nodes)
        {
            foreach (var m in next[n])
            {
                back[m].Add(n);
            }
        }
        var component = new Dictionary<int, int>();
        var count = 0;
        for (var k = order.Count - 1; k >= 0; k--)
        {
            if (component.ContainsKey(order[k]))
            {
                continue;
            }
            var stack = new Stack<int>([order[k]]);
            while (stack.TryPop(out var n))
            {
                if (component.TryAdd(n, count))
                {
                    foreach (var m in back[n].Where(m => !component.ContainsKey(m)))
                    {
                        stack.Push(m);
                    }
                }
            }
            count++;
        }
        return component;
    }

    private static void CardFlags(List<CardEntry> cards, List<MsgFileEntry> files)
    {
        var byFile = files.ToDictionary(f => f.Name);
        foreach (var c in cards)
        {
            if (c.Access.Any(a => a.Key == StateCatalog.PlaceFlags))
            {
                c.Flags.Add("reads-place-flags");
            }
            if (c.TextSource == "names-only")
            {
                c.Flags.Add("names-without-loading");
            }
            var own = c.Loads.Where(l => l.Kind == "loads").Select(l => GameFolder.FileKey(l.File)).Distinct();
            if (own.Any(f => byFile.TryGetValue(f, out var file) && file.Blocks.Any(b => b.Status != BlockStatus.Shown)))
            {
                c.Flags.Add("has-unshown-blocks");
            }
            if (c.Texts.Any(t => t.Verdict != Verdicts.Possible) || c.Exits.Any(e => e.Verdict != Verdicts.Possible))
            {
                c.Flags.Add("has-impossible-paths");
            }
        }
    }

    private static List<StateEntry> States(List<CardEntry> cards, WorldJoin join, StateCatalog catalog, GameData? data)
    {
        var keys = cards.SelectMany(c => c.Access.Select(a => a.Key))
            .Concat(join.Writers.Select(WorldJoin.KeyOf))
            .Distinct().Order(StringComparer.Ordinal).ToList();
        var result = new List<StateEntry>();
        foreach (var key in keys)
        {
            var writers = join.Writers.Where(w => WorldJoin.KeyOf(w) == key).Select(w => w.Site with { Verdict = "" })
                .DistinctBy(s => (s.At, s.Kind)).ToList();
            var readers = cards.SelectMany(c => c.Access.Where(a => a.Key == key && a.Kind != "write").Select(a => new StateSite
            {
                Where = $"card 0x{c.Number:X2} {c.Class}",
                Card = c.Number,
                Kind = a.Kind,
                Detail = a.Detail,
                At = a.At,
                Live = !c.Flags.Contains("no-entry"),
                Verdict = a.TestVerdict,
            })).Concat(join.RuleReaders.Where(r => r.Key == key && r.Site.Card is null).Select(r => r.Site))
                .DistinctBy(s => (s.At, s.Kind, s.Detail)).ToList();
            if (writers.Count == 0 && readers.Count == 0)
            {
                continue;
            }
            var entry = new StateEntry
            {
                Key = key,
                Label = catalog.Label(key),
                Category = StateCatalog.Category(key),
                Writers = writers,
                Readers = readers,
            };
            if (key == StateCatalog.PlaceFlags)
            {
                entry.Values = [.. join.FlagValues.Select(v => $"0x{v:X2}")];
                entry.Bits = join.FlagBits();
                entry.Data = join.FlagNote;
                if (!join.FlagValuesWithModes.SetEquals(join.FlagValues))
                {
                    entry.Data += "; with the Fixed and Restored rules on it can also be "
                        + string.Join(", ", join.FlagValuesWithModes.Except(join.FlagValues).Select(v => $"0x{v:X2}"));
                }
            }
            if (data is not null && key.StartsWith("place.q", StringComparison.Ordinal) && int.TryParse(key[7..], out var q))
            {
                entry.Data = CityData(q, catalog, data);
            }
            var live = writers.Count(w => w.Live && w.Kind == "write");
            var dead = writers.Count(w => !w.Live);
            var tests = readers.Where(r => r.Kind == "test").ToList();
            var never = tests.Count(t => t.Verdict == "never true");
            entry.Verdict = (live, dead) switch
            {
                (0, > 0) => "written only by code nothing calls",
                (0, 0) when writers.Any(w => w.Kind == "load") => "only loaded (from the game's files or a save)",
                (0, 0) when key.StartsWith("place.q", StringComparison.Ordinal) || Category(key) is "time" => "read only (data or derived)",
                (0, 0) => "nothing writes it",
                _ => $"{live} live writer{(live == 1 ? "" : "s")}",
            } + (tests.Count > 0 ? $"; {never} of {tests.Count} tests never true" : "");
            result.Add(entry);
        }
        return result;
    }

    private static string Category(string key) => StateCatalog.Category(key);

    private static string CityData(int q, StateCatalog catalog, GameData data)
    {
        var text = catalog.QueryText(q);
        var contents = System.Text.RegularExpressions.Regex.Match(text, @"CityContents\.(\w+)");
        if (contents.Success && Enum.TryParse<Darklands.Core.World.CityContents>(contents.Groups[1].Value, out var bit))
        {
            var with = data.Cities.Where(c => (c.Contents & (int)bit) != 0).Select(c => c.Name).ToList();
            return $"{with.Count} of {data.Cities.Count} cities have it" + (with.Count is > 0 and <= 12 ? $": {string.Join(", ", with)}" : "");
        }
        var shop = System.Text.RegularExpressions.Regex.Match(text, @"CityShop\.(\w+)");
        if (shop.Success)
        {
            var with = data.Cities.Count(c => c.Shops.GetValueOrDefault(shop.Groups[1].Value) != 0);
            return $"{with} of {data.Cities.Count} cities have a {shop.Groups[1].Value.ToLowerInvariant()} (quality not 0)";
        }
        return "";
    }
}
