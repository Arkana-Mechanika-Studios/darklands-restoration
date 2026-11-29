using System.Globalization;
using System.Text.RegularExpressions;
using Darklands.CardMap;
using Darklands.Simulation;

namespace Darklands.Workshop.Cards;

/// <summary>
/// "Play this card": the world a card's conditions need, as a scenario (<see cref="GameScenario"/>). A way in is chosen (an exit of
/// another card that nothing rules out, else one only a Fixed or Restored rule opens, else none: the card's own start), and the
/// conditions of that way and of the block asked for are read into the state they need: the place's flags, the hour, events,
/// facts and quests, the card the party came from. What it cannot set (a roll, a party's skill, an item) is noted. A card that
/// names its file without loading it starts at the card before, its exit's choice planned, so the screen it keeps is there.
/// </summary>
public static partial class ScenarioBuilder
{
    /// <summary>The scenario for <paramref name="card"/> (at <paramref name="block"/>, if given).</summary>
    public static GameScenario ForCard(CardDatabase db, string? sourceRoot, int card, int? block = null)
    {
        ArgumentNullException.ThrowIfNull(db);
        var row = db.Card(card) ?? throw new ArgumentException($"no card 0x{card:X2}", nameof(card));
        var notes = new List<string>();
        var state = new Derived();
        var constants = new Dictionary<string, int>(StringComparer.Ordinal);
        Constants(sourceRoot, row, constants);

        // the way in: a possible exit from a card that can be reached (the fewest conditions), else one a rule opens
        var ways = db.Exits.Where(e => e.To == card && e.From != card && e.From != 0 && db.Card(e.From) is { } from
                && from.Status is CardStatus.AllShown or CardStatus.Unshown or CardStatus.RestoredOnly)
            // a card the original's play reaches first (the boat before the soldiers at the wall), then a way nothing rules out
            .OrderBy(e => db.Card(e.From)!.Status == CardStatus.RestoredOnly ? 1 : 0)
            .ThenBy(e => e.Verdict == Verdicts.Possible ? 0 : e.Verdict == Verdicts.ModeOnly ? 1 : 2)
            .ThenBy(e => e.Conditions.Count)
            .ToList();
        var way = ways.FirstOrDefault(e => e.Verdict is Verdicts.Possible or Verdicts.ModeOnly);
        if (way is not null)
        {
            Constants(sourceRoot, db.Card(way.From)!, constants);
            state.Previous = way.From;
            Read(way.Conditions, constants, state, notes);
            if (way.Verdict == Verdicts.ModeOnly || row.Status == CardStatus.RestoredOnly)
            {
                notes.Add("This way in needs a Fixed or Restored rule: the original's play does not reach it.");
            }
        }
        else if (row.OtherEntries.Count > 0)
        {
            notes.Add($"Entered without another card ({row.OtherEntries[0]}); the Quick Start's city is used.");
        }
        else
        {
            notes.Add("No traced way in: the card opens at its start as the Quick Start leaves the world.");
        }
        if (block is int b)
        {
            var use = db.Texts.Where(t => t.Card == card && t.Block == b && t.Verdict != Verdicts.Impossible).OrderBy(t => t.Conditions.Count).FirstOrDefault();
            if (use is not null)
            {
                Read(use.Conditions.Where(c => !c.Text.StartsWith("menu line ", StringComparison.Ordinal)).ToList(), constants, state, notes);
                if (use.MenuLine is int line)
                {
                    notes.Add($"Block {b} comes after menu line {line}: choose it.");
                }
            }
        }

        // a card that keeps the previous card's screen and texts: start at that card, its exit's line planned
        var start = card;
        var steps = new List<int>();
        if (row.TextSource == "names-only" && way is not null)
        {
            start = way.From;
            // the card before is now the start: the card it came from is what its own conditions asked for, if anything
            if (state.Previous == way.From)
            {
                state.Previous = null;
            }
            if (way.MenuLine is int line)
            {
                steps.Add(line);
            }
            notes.Add($"It keeps the previous card's screen and texts: the game opens at 0x{way.From:X2} with its choice (line {way.MenuLine + 1}) planned.");
        }
        return new GameScenario
        {
            Title = $"0x{card:X2} {row.MsgName} {CardGraph.Words(row.Class).ToLowerInvariant()}" + (block is int bb ? $", block {bb}" : ""),
            Card = start,
            PreviousCard = state.Previous,
            PlaceFlags = state.Flags,
            Hour = state.Hour,
            Events = state.Events,
            Steps = steps,
            Notes = notes,
        };
    }

    /// <summary>
    /// The ways to <paramref name="card"/>: for each card a path of possible exits leads from (at most <paramref name="depth"/> exits),
    /// the shortest such path, nearest first; a card the party is put at without another card (a city's arrival) first among equals.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<ExitRow>> Paths(CardDatabase db, int card, int depth = 6)
    {
        ArgumentNullException.ThrowIfNull(db);
        static bool Usable(ExitRow e) => e.Verdict is Verdicts.Possible or Verdicts.ModeOnly && e.To is int && e.To != e.From;
        bool Reached(int n) => db.Card(n)?.Status is CardStatus.AllShown or CardStatus.Unshown or CardStatus.RestoredOnly;
        var into = db.Exits.Where(Usable).GroupBy(e => e.To!.Value).ToDictionary(g => g.Key, g => g.OrderBy(e => e.Verdict == Verdicts.Possible ? 0 : 1).ThenBy(e => e.Conditions.Count).ToList());
        // backwards from the card: the exit each card takes towards it
        var next = new Dictionary<int, ExitRow>();
        var distance = new Dictionary<int, int> { [card] = 0 };
        var queue = new Queue<int>([card]);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (distance[at] >= depth || !into.TryGetValue(at, out var exits))
            {
                continue;
            }
            foreach (var e in exits)
            {
                if (distance.ContainsKey(e.From) || e.From == 0 || !Reached(e.From))
                {
                    continue;
                }
                distance[e.From] = distance[at] + 1;
                next[e.From] = e;
                queue.Enqueue(e.From);
            }
        }
        var paths = new List<IReadOnlyList<ExitRow>>();
        foreach (var start in next.Keys)
        {
            var path = new List<ExitRow>();
            for (var at = start; at != card; at = next[at].To!.Value)
            {
                path.Add(next[at]);
            }
            paths.Add(path);
        }
        // the original's play first (a start it reaches, every step one nothing rules out), then the nearest
        return [.. paths.OrderBy(p => (db.Card(p[0].From)!.Status == CardStatus.RestoredOnly ? 2 : 0) + (p.Any(e => e.Verdict != Verdicts.Possible) ? 1 : 0))
            .ThenBy(p => p.Count).ThenBy(p => db.Card(p[0].From)!.OtherEntries.Count > 0 ? 0 : 1).ThenBy(p => p[0].From)];
    }

    /// <summary>
    /// "Play this branch": the scenario that starts at the path's first card (its own conditions, as <see cref="ForCard"/>) and plays
    /// the path's menu choices where they can be seen, with the conditions of every exit on the way read into the world; the
    /// cards' rolls as <paramref name="rolls"/> says (GameScenario.Rolls).
    /// </summary>
    public static GameScenario ForBranch(CardDatabase db, string? sourceRoot, IReadOnlyList<ExitRow> path, string rolls = GameScenario.RollsFixed)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count == 0)
        {
            throw new ArgumentException("an empty branch", nameof(path));
        }
        var first = ForCard(db, sourceRoot, path[0].From);
        var state = new Derived { Flags = first.PlaceFlags, Hour = first.Hour, Previous = first.PreviousCard };
        state.Events.AddRange(first.Events);
        var notes = new List<string>(first.Notes);
        var constants = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in path)
        {
            if (db.Card(e.From) is { } from)
            {
                Constants(sourceRoot, from, constants);
            }
            var before = state.Previous;
            Read(e.Conditions, constants, state, notes);
            // a later card's "came from" is the branch's own: only the start's counts
            state.Previous = before;
        }
        // the start's own steps (a card that keeps the card before's screen starts there) come first
        var steps = new List<int>(first.Steps);
        steps.AddRange(path.Where(e => e.MenuLine is int).Select(e => e.MenuLine!.Value));
        var target = path[^1].To!.Value;
        var words = string.Join(" → ", path.Select(e => $"0x{e.From:X2}" + (e.MenuLine is int l ? $" line {l + 1}" : ""))) + $" → 0x{target:X2}";
        notes.Add($"The branch: {words}.");
        if (path.Any(e => e.Verdict == Verdicts.ModeOnly))
        {
            notes.Add("A step of it needs a Fixed or Restored rule: the original's play does not take it.");
        }
        return first with
        {
            Title = $"branch to 0x{target:X2} {db.Card(target)?.MsgName} {CardGraph.Words(db.Card(target)?.Class ?? "").ToLowerInvariant()}",
            PlaceFlags = state.Flags,
            Hour = state.Hour,
            Events = state.Events.Distinct().ToList(),
            Steps = steps,
            Watch = true,
            Rolls = rolls,
            // a forced roll is not a try: the note says how the branch takes it
            Notes = notes.Distinct().Select(n => rolls != GameScenario.RollsFixed && n.StartsWith("A roll decides", StringComparison.Ordinal)
                ? n.Replace("it may take more than one try", $"forced {rolls} while the branch plays", StringComparison.Ordinal) : n).ToList(),
        };
    }

    /// <summary>
    /// The rolls a path's conditions ask for: <c>low</c> when every roll on it must come out under its bound ("Random(n) &lt; k", or not
    /// above it), <c>high</c> when every one must not, null when it has none or both.
    /// </summary>
    public static string? RollsFor(IReadOnlyList<ExitRow> path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var wants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in path.SelectMany(e => e.Conditions).Select(c => c.Text))
        {
            var m = RollTest().Match(c);
            if (!m.Success)
            {
                continue;
            }
            var below = m.Groups["op"].Value is "<" or "<=";
            var negated = c.StartsWith("not (", StringComparison.Ordinal) || c.StartsWith('!');
            wants.Add(below != negated ? GameScenario.RollsLow : GameScenario.RollsHigh);
        }
        return wants.Count == 1 ? wants.First() : null;
    }

    [GeneratedRegex(@"Random\([^)]*\)\s*(?<op><=|>=|<|>)")]
    private static partial Regex RollTest();

    private sealed class Derived
    {
        public int? Flags;
        public int? Hour;
        public int? Previous;
        public List<ScenarioEvent> Events { get; } = [];
    }

    // the flags read in the condition, or a local holding them (`var flags = c.LocationQuery(c.Here, 0x20);`)
    [GeneratedRegex(@"(?:HereQuery\(0x20\)|LocationQuery\(c\.Here, 0x20\)|\b\w*[Ff]lags\b)\)?\s*&\s*(?<k>0x[0-9A-Fa-f]+|\d+)\)\s*!=\s*0")]
    private static partial Regex FlagBit();

    [GeneratedRegex(@"(?:HereQuery\(0x20\)|LocationQuery\(c\.Here, 0x20\))\s*==\s*(?<v>0x[0-9A-Fa-f]+|\d+)")]
    private static partial Regex FlagValue();

    [GeneratedRegex(@"EventAtHere\((?<k>[\w.]+)\)")]
    private static partial Regex EventHere();

    [GeneratedRegex(@"QuestAt\((?<t>[\w.]+), c\.Here\)")]
    private static partial Regex QuestHere();

    [GeneratedRegex(@"FactValue\((?<t>[\w.]+), (?<ty>[\w.]+), c\.Here\)\s*==\s*(?<v>-?[\w.]+)")]
    private static partial Regex FactEquals();

    [GeneratedRegex(@"\bFact\((?<t>[\w.]+), (?<ty>[\w.]+), c\.Here\)")]
    private static partial Regex FactHere();

    [GeneratedRegex(@"PreviousCard != (?<n>[\w.]+)")]
    private static partial Regex PreviousNot();

    [GeneratedRegex(@"PreviousCard is (?<n>[\w.]+)")]
    private static partial Regex PreviousIs();

    [GeneratedRegex(@"const int (?<rest>[^;]+);")]
    private static partial Regex ConstLine();

    // the conditions read into the state they need; the rest noted
    private static void Read(IReadOnlyList<Condition> conditions, Dictionary<string, int> constants, Derived state, List<string> notes)
    {
        foreach (var c in conditions)
        {
            var text = c.Text;
            var negated = text.StartsWith("not (", StringComparison.Ordinal) || text.StartsWith('!');
            // `not (a roll && c.PreviousCard != N)`: coming from card N makes it hold whatever the roll (the boat's river encounter)
            if (negated && PreviousNot().Match(text) is { Success: true } pn && Number(pn.Groups["n"].Value, constants) is int from
                && text.Contains("&&", StringComparison.Ordinal))
            {
                state.Previous = from;
                continue;
            }
            if (text.StartsWith("menu line ", StringComparison.Ordinal) || text.Contains("Random", StringComparison.Ordinal) || text.Contains("Succeeds", StringComparison.Ordinal))
            {
                if (!text.StartsWith("menu line ", StringComparison.Ordinal))
                {
                    notes.Add($"A roll decides ({Short(text)}): it may take more than one try.");
                }
                continue;
            }
            var set = false;
            if (!negated && FlagValue().Match(text) is { Success: true } fv && Number(fv.Groups["v"].Value, constants) is int exact)
            {
                state.Flags = exact;
                set = true;
            }
            else if (!negated && FlagBit().Match(text) is { Success: true } fb && Number(fb.Groups["k"].Value, constants) is int bit)
            {
                state.Flags = (state.Flags ?? 0) | bit;
                set = true;
            }
            if (text.Contains("IsDaylight", StringComparison.Ordinal))
            {
                state.Hour = negated || text.Contains("!c.IsDaylight", StringComparison.Ordinal) ? 22 : 12;
                set = true;
            }
            if (!negated && EventHere().Match(text) is { Success: true } ev && Number(ev.Groups["k"].Value, constants) is int kind)
            {
                state.Events.Add(ScenarioEvent.Event(kind));
                set = true;
            }
            if (!negated && QuestHere().Match(text) is { Success: true } q && Number(q.Groups["t"].Value, constants) is int tag)
            {
                state.Events.Add(ScenarioEvent.Quest(tag));
                set = true;
            }
            if (!negated && FactEquals().Match(text) is { Success: true } fe && Number(fe.Groups["t"].Value, constants) is int ft
                && Number(fe.Groups["ty"].Value, constants) is int fty && Number(fe.Groups["v"].Value, constants) is int value)
            {
                state.Events.Add(ScenarioEvent.Fact(ft, fty, value));
                set = true;
            }
            else if (!negated && FactHere().Match(text) is { Success: true } f && Number(f.Groups["t"].Value, constants) is int t2
                && Number(f.Groups["ty"].Value, constants) is int ty2)
            {
                state.Events.Add(ScenarioEvent.Fact(t2, ty2, 1));
                set = true;
            }
            if (!negated && PreviousIs().Match(text) is { Success: true } p && Number(p.Groups["n"].Value, constants) is int previous)
            {
                state.Previous = previous;
                set = true;
            }
            if (!set && !negated && c.Verdict != Verdicts.Impossible)
            {
                notes.Add($"Not set: {Short(text)}.");
            }
        }
    }

    private static string Short(string s) => s.Length > 90 ? s[..90] + "…" : s;

    private static int? Number(string s, Dictionary<string, int> constants)
    {
        var name = s.Contains('.', StringComparison.Ordinal) ? s[(s.LastIndexOf('.') + 1)..] : s;
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && int.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
        {
            return hex;
        }
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec))
        {
            return dec;
        }
        return constants.TryGetValue(name, out var c) ? c : null;
    }

    // the card script's own constants (`private const int Politics = 2, FairSeen = 0x5A;`) and the event kinds'
    private static void Constants(string? sourceRoot, CardRow card, Dictionary<string, int> constants)
    {
        if (sourceRoot is null)
        {
            return;
        }
        foreach (var file in new[] { card.At.File, "src/Darklands.Core/Events/EventKinds.cs" })
        {
            var path = Path.Combine(sourceRoot, file.Replace('/', Path.DirectorySeparatorChar));
            if (file.Length == 0 || !File.Exists(path))
            {
                continue;
            }
            foreach (Match m in ConstLine().Matches(File.ReadAllText(path)))
            {
                foreach (var part in m.Groups["rest"].Value.Split(','))
                {
                    var kv = part.Split('=', 2);
                    if (kv.Length == 2 && Number(kv[1].Trim(), constants) is int v)
                    {
                        constants.TryAdd(kv[0].Trim(), v);
                    }
                }
            }
        }
    }
}
