using System.Globalization;
using System.Text;
using Darklands.CardMap;

namespace Darklands.Workshop.Cards;

/// <summary>What a "what if" changes: a card, a block, an exit or a test that opens (or closes) under the hypothesis.</summary>
public sealed record WhatIfChange
{
    /// <summary>card, block, exit, test, rule-test or day-job.</summary>
    public string Kind { get; init; } = "";

    /// <summary>opens or closes.</summary>
    public string Change { get; init; } = "";

    public int? Card { get; init; }

    /// <summary>For an exit: where it leads.</summary>
    public int? To { get; init; }

    public string File { get; init; } = "";

    public int? Block { get; init; }

    /// <summary>What it is, in a few words (a block's opening, a test's code, a card's name).</summary>
    public string What { get; init; } = "";

    public string Before { get; init; } = "";

    public string After { get; init; } = "";

    public Spot At { get; init; } = new("", 0);
}

/// <summary>
/// The difference between the original's play and a hypothesis (<see cref="Scenario"/>): the cards that become reachable,
/// the blocks that become shown, the exits that open, the tests that can become true, the rules' tests and the day jobs that
/// open; and what closes. Never the game: a reading of what the texts and the code would do.
/// </summary>
public sealed class WhatIfDiff
{
    public Scenario Scenario { get; init; } = Scenario.None;

    public CardDatabase Base { get; init; } = new();

    public CardDatabase After { get; init; } = new();

    public IReadOnlyList<WhatIfChange> Changes { get; init; } = [];

    public IEnumerable<WhatIfChange> Opens(string kind) => Changes.Where(c => c.Kind == kind && c.Change == "opens");

    public IEnumerable<WhatIfChange> Closes(string kind) => Changes.Where(c => c.Kind == kind && c.Change == "closes");

    /// <summary>The cards the changes touch (their own, and where an opened exit leads).</summary>
    public IReadOnlySet<int> Cards => Changes.SelectMany(c => new[] { c.Card, c.To }).OfType<int>().ToHashSet();

    /// <summary>What the reader of the diff should know about the hypothesis itself (a part already in the game, a value it fixes).</summary>
    public IReadOnlyList<string> Notes()
    {
        var notes = new List<string>();
        if (Scenario.Source.Length > 0)
        {
            notes.Add($"Read from {Scenario.Source}: the place's flags exactly, and its events, facts and quests with their values. As with "
                + "every hypothesis, what the save holds is added to what the game can reach; an item it does not hold is not taken away.");
        }
        if (Scenario.FairDay)
        {
            notes.Add("The fair day (place query 35) already happens in the original's play: the town square and the market show the fair, "
                + "so it opens nothing by itself. The fair flag (0x08) is what the design's tables read (the day jobs, a price).");
        }
        if (Scenario.PoliticsSeason)
        {
            notes.Add(Scenario.PoliticsSide == Scenario.SideNotChosen
                ? "The season has started and the party has not chosen: a fact scan also matches the quest (B-d8f504), so politics fact 0 "
                    + $"reads the quest's type, the city's number (0x{Scenario.CityNumberRead:X2} here: not -1, 0 or 1). This is what a started "
                    + "season opens first, before card 0x74 writes the side."
                : $"The hypothesis fixes the party's side (politics fact 0 = {Scenario.PoliticsSide}): the branches written for the "
                    + "other sides close. Each side is a hypothesis of its own.");
        }
        if (Scenario.FlagBits != 0)
        {
            notes.Add("The place can also have the bits (on every value it can reach): what tests them can now go either way. Texts a "
                + "card never selects by these bits stay never.");
        }
        return notes;
    }

    /// <summary>"opens 23 blocks, 9 exits, 4 cards" (what opens; what closes after it).</summary>
    public string Summary()
    {
        string Part(string kind, string one, string many, string change)
        {
            var n = Changes.Count(c => c.Kind == kind && c.Change == change);
            return n == 0 ? "" : $"{n} {(n == 1 ? one : many)}";
        }
        string Line(string change) => string.Join(", ", new[]
        {
            Part("block", "block", "blocks", change), Part("exit", "exit", "exits", change), Part("card", "card", "cards", change),
            Part("test", "test", "tests", change), Part("rule-test", "rule test", "rule tests", change), Part("day-job", "day job", "day jobs", change),
            Part("reader", "reader of a changed value", "readers of a changed value", change),
        }.Where(p => p.Length > 0));
        var opens = Line("opens");
        var closes = Line("closes");
        var stuck = Changes.Count(c => c.Kind == "no-way-in");
        return (opens.Length > 0 ? "opens " + opens : "opens nothing") + (closes.Length > 0 ? "; closes " + closes : "")
            + (stuck > 0 ? $"; {stuck} {(stuck == 1 ? "card of the hypothesis still has" : "cards of the hypothesis still have")} no way in" : "");
    }

    /// <summary>The diff of <paramref name="after"/> (judged under <paramref name="scenario"/>) against <paramref name="before"/>.</summary>
    public static WhatIfDiff Compare(CardDatabase before, CardDatabase after, Scenario scenario, Func<int, string>? jobName = null)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var changes = new List<WhatIfChange>();
        static bool Open(string status) => status is CardStatus.AllShown or CardStatus.Unshown;

        // cards: reachable now (or no longer)
        foreach (var b in before.Cards)
        {
            if (after.Card(b.Number) is not { } a || Open(a.Status) == Open(b.Status))
            {
                continue;
            }
            changes.Add(new WhatIfChange
            {
                Kind = "card",
                Change = Open(a.Status) ? "opens" : "closes",
                Card = b.Number,
                What = $"{b.Label} {CardGraph.Words(b.Class)}",
                Before = CardStatus.Words(b.Status),
                After = CardStatus.Words(a.Status),
                At = b.At,
            });
        }

        // blocks: shown now (or no longer)
        var afterBlocks = after.Blocks.ToDictionary(x => (x.File, x.Index));
        foreach (var b in before.Blocks)
        {
            if (!afterBlocks.TryGetValue((b.File, b.Index), out var a) || (a.Status == BlockStatus.Shown) == (b.Status == BlockStatus.Shown))
            {
                continue;
            }
            var shownBy = (a.Status == BlockStatus.Shown ? after : before).Texts.FirstOrDefault(t => t.File == b.File && t.Block == b.Index && t.Verdict == Verdicts.Possible);
            // a block printed by a card that reads the previous card's file (card 0x73 after the boat): the card and how, from its refs
            var through = shownBy is null ? (a.Status == BlockStatus.Shown ? a : b).Refs.FirstOrDefault(r => r.Contains("read from the file of card", StringComparison.Ordinal)) : null;
            var throughCard = through is not null && System.Text.RegularExpressions.Regex.Match(through, @"^card 0x([0-9A-F]+)") is { Success: true } m
                ? int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture) : (int?)null;
            changes.Add(new WhatIfChange
            {
                Kind = "block",
                Change = a.Status == BlockStatus.Shown ? "opens" : "closes",
                Card = shownBy?.Card ?? throughCard,
                File = b.File,
                Block = b.Index,
                What = (through is not null ? "printed by a card that reads the previous card's file (" + through[(through.IndexOf("read from", StringComparison.Ordinal))..] + "): " : "")
                    + (b.Opening.Length > 140 ? b.Opening[..140] + "…" : b.Opening),
                Before = b.Status,
                After = a.Status,
                At = shownBy?.At ?? new Spot("", 0),
            });
        }

        // exits (the same scan: the lists line up one for one): possible now, or no longer
        for (var i = 0; i < Math.Min(before.Exits.Count, after.Exits.Count); i++)
        {
            var (b, a) = (before.Exits[i], after.Exits[i]);
            if ((a.Verdict == Verdicts.Possible) == (b.Verdict == Verdicts.Possible) || a.From != b.From || a.At != b.At)
            {
                continue;
            }
            changes.Add(new WhatIfChange
            {
                Kind = "exit",
                Change = a.Verdict == Verdicts.Possible ? "opens" : "closes",
                Card = b.From,
                To = b.To,
                What = (b.To is int t ? $"to 0x{t:X2}" : b.Special) + (b.MenuLine is int m ? $" (menu line {m})" : ""),
                Before = b.Verdict,
                After = a.Verdict,
                At = b.At,
            });
        }

        // the cards' tests of world state: can be true now, or no longer
        for (var i = 0; i < Math.Min(before.Access.Count, after.Access.Count); i++)
        {
            var (b, a) = (before.Access[i], after.Access[i]);
            if (b.Kind != "test" || a.At != b.At || a.Verdict == b.Verdict)
            {
                continue;
            }
            changes.Add(new WhatIfChange
            {
                Kind = "test",
                Change = Opens(b.Verdict, a.Verdict) ? "opens" : "closes",
                Card = b.Card,
                What = b.Detail,
                Before = b.Verdict,
                After = a.Verdict,
                At = b.At,
            });
        }

        // the rules' tests (prices, notices, the day jobs ...)
        var afterRules = after.Sites.Where(s => s.Role == "reader" && s.Card is null && s.Kind == "test")
            .GroupBy(s => (s.Key, s.At, s.Detail)).ToDictionary(g => g.Key, g => g.First());
        foreach (var b in before.Sites.Where(s => s.Role == "reader" && s.Card is null && s.Kind == "test").DistinctBy(s => (s.Key, s.At, s.Detail)))
        {
            if (!afterRules.TryGetValue((b.Key, b.At, b.Detail), out var a) || a.Verdict == b.Verdict)
            {
                continue;
            }
            changes.Add(new WhatIfChange
            {
                Kind = "rule-test",
                Change = Opens(b.Verdict, a.Verdict) ? "opens" : "closes",
                What = $"{Short(b.Where)}: {b.Detail}",
                Before = b.Verdict,
                After = a.Verdict,
                At = b.At,
            });
        }

        // the day jobs (DayJobs.All): a job needing a place-flag bit no reachable value had before
        var beforeBits = FlagBits(before);
        var afterBits = FlagBits(after);

        // what reads a value derived from the flags (the city type behind queries 40/41 swaps when the uprising bit 0x80 comes):
        //   its readers read a changed value
        var newBits = afterBits & ~beforeBits;
        if (newBits != 0)
        {
            foreach (var state in after.States.Where(st => st.Key != CardDatabase.PlaceFlags && DerivedBits(st.Label) is var bits && bits != 0 && (bits & newBits) != 0))
            {
                foreach (var reader in after.Sites.Where(x => x.Key == state.Key && x.Role == "reader").DistinctBy(x => (x.Where, x.Detail)))
                {
                    changes.Add(new WhatIfChange
                    {
                        Kind = "reader",
                        Change = "opens",
                        Card = reader.Card,
                        What = $"{state.Key} ({state.Label}) now differs: {(reader.Card is null ? Short(reader.Where) + ": " : "")}{reader.Detail}",
                        Before = "the value as before",
                        After = "a changed value",
                        At = reader.At,
                    });
                }
            }
        }
        foreach (var (job, index) in Darklands.Core.Rules.DayJobs.All.Select((j, i) => (j, i)))
        {
            var was = job.LocationFlags == 0 || (job.LocationFlags & beforeBits) != 0;
            var now = job.LocationFlags == 0 || (job.LocationFlags & afterBits) != 0;
            if (was != now)
            {
                changes.Add(new WhatIfChange
                {
                    Kind = "day-job",
                    Change = now ? "opens" : "closes",
                    What = $"{jobName?.Invoke(job.NameEntry) ?? $"job {job.NameEntry}"} (needs place flag 0x{job.LocationFlags:X2}; "
                        + (job.OtherContents != 0 ? "also needs a second building set, never met" : "offered where the place has it") + ")",
                    Before = was ? "offered" : "never",
                    After = now ? "offered" : "never",
                });
            }
        }
        // cards whose own conditions open (a test, an exit, a block of theirs) but that still have no way in: nothing sends the party
        //   there even under the hypothesis, so what opens on them stays unseen (a study should look at their senders)
        //   (a card nothing reaches is not judged inside: its tests of what the hypothesis sets count as its conditions)
        var flagsSet = scenario.FlagBits != 0 || scenario.ExactFlags is not null;
        var reads = after.Sites.Where(s => s.Role == "reader" && s.Card is int && (scenario.Writes(s.Key) || flagsSet && s.Key == CardDatabase.PlaceFlags))
            .GroupBy(s => s.Card!.Value).ToDictionary(g => g.Key, g => g.Count());
        // and the politics season's own cards (not the word list's guess, which is loose): the rebellion's files ($Revol.., $Polit..)
        //   and every card that reads the politics quest or a fact of its group
        var season = new HashSet<int>();
        if (scenario.PoliticsSeason)
        {
            season.UnionWith(after.Cards.Where(c => c.MsgName.StartsWith("$Revol", StringComparison.OrdinalIgnoreCase)
                || c.MsgName.StartsWith("$Polit", StringComparison.OrdinalIgnoreCase)).Select(c => c.Number));
            season.UnionWith(after.Sites.Where(x => x.Role == "reader" && x.Card is int && (x.Key == $"quest.{Scenario.PoliticsTag}"
                || x.Key.StartsWith($"fact.{Scenario.PoliticsTag}.", StringComparison.Ordinal) || x.Key == $"fact.{Scenario.PoliticsTag}")).Select(x => x.Card!.Value));
        }
        var touched = changes.Where(c => c.Change == "opens" && c.Kind is "test" or "exit" or "block" && c.Card is int).Select(c => c.Card!.Value)
            .Concat(reads.Keys).Concat(season).ToHashSet();
        foreach (var n in touched.Order())
        {
            if (after.Card(n) is not { } a || Open(a.Status) || changes.Any(c => c.Kind == "card" && c.Card == n))
            {
                continue;
            }
            var senders = after.Exits.Where(e => e.To == n && e.From != n).Select(e => e.From).Distinct().ToList();
            var opened = changes.Count(c => c.Card == n && c.Change == "opens");
            var read = reads.GetValueOrDefault(n);
            changes.Add(new WhatIfChange
            {
                Kind = "no-way-in",
                Change = "stays",
                Card = n,
                What = $"{a.Label} {CardGraph.Words(a.Class)}: "
                    + (opened > 0 ? $"{opened} of its conditions open" : read > 0 ? $"it reads what the hypothesis sets ({read} {(read == 1 ? "read" : "reads")})"
                        : "a card of the politics season")
                    + (senders.Count == 0 ? ", but no card sends the party here" : $", but its senders ({string.Join(", ", senders.Select(s => $"0x{s:X2}"))}) stay closed"),
                Before = CardStatus.Words(before.Card(n)?.Status ?? ""),
                After = CardStatus.Words(a.Status),
                At = a.At,
            });
        }
        return new WhatIfDiff { Scenario = scenario, Base = before, After = after, Changes = changes };
    }

    /// <summary>The cards of the hypothesis (their conditions open, they read what it sets, or they are the season's) that still have no way in.</summary>
    public IEnumerable<WhatIfChange> StillWithoutAWayIn => Changes.Where(c => c.Kind == "no-way-in");

    // the flag bits a derived item's definition depends on (its label names the flags; a named bit, or every bit)
    private static int DerivedBits(string label)
    {
        if (!label.Contains("Flags", StringComparison.Ordinal))
        {
            return 0;
        }
        var bits = 0;
        if (label.Contains("UprisingFlag", StringComparison.Ordinal))
        {
            bits |= 0x80;
        }
        if (label.Contains("DestroyedFlag", StringComparison.Ordinal))
        {
            bits |= 0x04;
        }
        return bits == 0 ? 0xFF : bits;
    }

    // a test opens when it can now go a way it could not: true where it was never true, false where it was always true
    private static bool Opens(string before, string after) =>
        after == "can be true" || after == "always true" && before is "never true" or "restored only";

    // the bits some reachable value of the place flags has
    private static int FlagBits(CardDatabase db) =>
        db.States.FirstOrDefault(s => s.Key == CardDatabase.PlaceFlags)?.Values
            .Select(v => int.TryParse(v.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var x) ? x : 0)
            .Aggregate(0, (a, b) => a | b) ?? 0;

    private static string Short(string where)
    {
        var parts = where.Split('.');
        return parts.Length >= 2 ? $"{parts[^2]}.{parts[^1]}" : where;
    }

    /// <summary>The diff as markdown, for a study report: the hypothesis, the summary, then each kind of change with its source line.</summary>
    public string ToMarkdown(string title)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# What if: {title}");
        sb.AppendLine();
        sb.AppendLine("> **Hypothetical: not the game.** The card map judged under a state the original's play does not reach, to see what the");
        sb.AppendLine("> texts and the code would do. Nothing here happens in 483.07 unless the base column says so.");
        sb.AppendLine();
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Hypothesis:** {Scenario.Describe()}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Result:** {Summary()}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"- **Map:** built {After.Meta.GetValueOrDefault("built")} from {After.Meta.GetValueOrDefault("game")}");
        foreach (var note in Notes())
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"- **Note:** {note}");
        }
        foreach (var (kind, heading) in new[]
        {
            ("card", "Cards"), ("exit", "Exits"), ("block", "Blocks"), ("test", "Tests of world state (cards)"),
            ("rule-test", "Tests of world state (rules)"), ("day-job", "Day jobs"), ("reader", "Readers of a value derived from the flags"),
            ("no-way-in", "Cards"),
        })
        {
            foreach (var change in kind == "no-way-in" ? ["stays"] : new[] { "opens", "closes" })
            {
                var list = Changes.Where(c => c.Kind == kind && c.Change == change).ToList();
                if (list.Count == 0)
                {
                    continue;
                }
                sb.AppendLine();
                sb.AppendLine(CultureInfo.InvariantCulture, $"## {heading} {(change == "stays" ? "that still have no way in" : change == "opens" ? "that open" : "that close")} ({list.Count})");
                if (change == "stays")
                {
                    sb.AppendLine();
                    sb.AppendLine("Cards whose conditions open, that read what the hypothesis sets, or (for the politics season) of the season's own cards, that nothing sends the party to even so.");
                }
                sb.AppendLine();
                sb.AppendLine("| Card | What | Before | After | Source |");
                sb.AppendLine("|---|---|---|---|---|");
                foreach (var c in list.OrderBy(c => c.Card ?? int.MaxValue).ThenBy(c => c.File, StringComparer.Ordinal).ThenBy(c => c.Block))
                {
                    var card = c.Card is int n ? $"0x{n:X2} {Base.Card(n)?.MsgName}" : "";
                    var what = (c.File.Length > 0 ? $"`{c.File}` {c.Block}: " : "") + c.What;
                    sb.AppendLine(CultureInfo.InvariantCulture, $"| {Cell(card)} | {Cell(what)} | {Cell(c.Before)} | {Cell(c.After)} | {Cell(c.At.Line > 0 ? $"`{c.At}`" : "")} |");
                }
            }
        }
        return sb.ToString();
    }

    private static string Cell(string s) => s.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}

/// <summary>
/// The "what if" instrument: the card map's sources read once (<see cref="CardMapSession"/>), the base database (the original's
/// play), and each hypothesis judged again and compared with it. A hypothesis takes seconds; reading the sources about a minute.
/// </summary>
public sealed class WhatIfEngine
{
    private readonly CardMapSession _session;
    private readonly string _sourceRoot;

    private WhatIfEngine(CardMapSession session, string sourceRoot, CardDatabase baseDb)
    {
        _session = session;
        _sourceRoot = sourceRoot;
        Base = baseDb;
    }

    /// <summary>The original's play, as the database the Cards page shows.</summary>
    public CardDatabase Base { get; }

    public IReadOnlyList<(int Index, string Name)> Cities => _session.Cities;

    public static IReadOnlyList<string> RuleSwitches => CardMapSession.RuleSwitches;

    public static WhatIfEngine Load(string sourceRoot, string? gameFolder, TextWriter? log = null)
    {
        var session = CardMapSession.Load(sourceRoot, gameFolder, "", log);
        return new WhatIfEngine(session, sourceRoot, CardDatabaseBuilder.From(session.Run(Scenario.None, log), sourceRoot));
    }

    /// <summary>The map under <paramref name="scenario"/>, and what changes against the original's play.</summary>
    public WhatIfDiff Evaluate(Scenario scenario, Func<int, string>? jobName = null, TextWriter? log = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var after = CardDatabaseBuilder.From(_session.Run(scenario, log), _sourceRoot);
        return WhatIfDiff.Compare(Base, after, scenario, jobName);
    }
}
