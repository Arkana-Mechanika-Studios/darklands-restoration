using System.Globalization;
using System.Text;
using Darklands.CardMap;

namespace Darklands.Workshop.Cards;

/// <summary>How the links between two cards can happen: the verdicts of all exits from one to the other.</summary>
public static class LinkKind
{
    /// <summary>At least one exit nothing rules out.</summary>
    public const string Possible = "possible";

    /// <summary>Only with a Fixed or Restored rule on.</summary>
    public const string ModeOnly = "mode-only";

    /// <summary>Every exit is behind a condition that can never be true (or a dormant path).</summary>
    public const string Impossible = "impossible";

    public static string Words(string kind) => kind switch
    {
        Possible => "Possible",
        ModeOnly => "Restored or Fixed only",
        Impossible => "Impossible",
        _ => kind,
    };

    /// <summary>The link's kind from its exits' verdicts.</summary>
    public static string Of(IEnumerable<string> verdicts)
    {
        var set = verdicts.ToHashSet();
        return set.Contains(Verdicts.Possible) || set.Contains(Verdicts.NoEntry) ? Possible
            : set.Contains(Verdicts.ModeOnly) ? ModeOnly
            : Impossible;
    }
}

/// <summary>A node of a laid-out graph: a card, its box (top left, size) and its layer.</summary>
public sealed record GraphNode(int Card, double X, double Y, double Width, double Height, int Layer)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
}

/// <summary>A link of a laid-out graph: from a card to a card, its kind, how many exits it stands for, and its path (a cubic curve).</summary>
public sealed record GraphEdge(int From, int To, string Kind, int Exits, int Impossible, (double X, double Y)[] Path)
{
    /// <summary>Drawn against the layers' direction (a way back).</summary>
    public bool Back { get; init; }
}

/// <summary>A laid-out graph: what <see cref="CardGraph"/> computes and the page draws (or writes as SVG).</summary>
public sealed record GraphLayout(IReadOnlyList<GraphNode> Nodes, IReadOnlyList<GraphEdge> Edges, double Width, double Height, int? Focus)
{
    public GraphNode? Node(int card) => Nodes.FirstOrDefault(n => n.Card == card);
}

/// <summary>
/// The cards' graph and its layout, written in the code (a layered layout): cycles broken by a depth-first search, layers by the
/// longest path (or, around a focused card, by the distance along its exits and its ways in), the order inside each layer by
/// repeated barycentre sweeps, and the links drawn as curves between the layers.
/// </summary>
public static class CardGraph
{
    public const double NodeWidth = 132;
    public const double NodeHeight = 104;
    public const double LayerGap = 120;
    public const double RowGap = 26;
    public const double SubColumnGap = 44;

    /// <summary>The links among <paramref name="cards"/> (each pair once, a card's links to itself left out).</summary>
    public static List<(int From, int To, string Kind, int Exits, int Impossible)> Links(CardDatabase db, IReadOnlySet<int> cards) =>
        [.. db.Exits.Where(e => e.To is int t && t != e.From && cards.Contains(e.From) && cards.Contains(t))
            .GroupBy(e => (e.From, To: e.To!.Value))
            .Select(g => (g.Key.From, g.Key.To, LinkKind.Of(g.Select(e => e.Verdict)), g.Count(), g.Count(e => e.Verdict is Verdicts.Impossible or Verdicts.Dormant)))
            .OrderBy(l => l.From).ThenBy(l => l.To)];

    /// <summary>The cards within <paramref name="depth"/> links of <paramref name="focus"/>, either way.</summary>
    public static HashSet<int> Neighbourhood(CardDatabase db, int focus, int depth, bool impossibleLinks = true)
    {
        var result = new HashSet<int> { focus };
        var frontier = new HashSet<int> { focus };
        for (var d = 0; d < depth && frontier.Count > 0; d++)
        {
            var next = new HashSet<int>();
            foreach (var e in db.Exits.Where(e => e.To is int && (impossibleLinks || e.Verdict is not (Verdicts.Impossible or Verdicts.Dormant))))
            {
                var to = e.To!.Value;
                if (frontier.Contains(e.From) && db.Card(to) is not null && result.Add(to))
                {
                    next.Add(to);
                }
                if (frontier.Contains(to) && db.Card(e.From) is not null && result.Add(e.From))
                {
                    next.Add(e.From);
                }
            }
            frontier = next;
        }
        return result;
    }

    /// <summary>
    /// Lays out <paramref name="cards"/>. With <paramref name="focus"/>, the layers are its distance: the cards it leads to on the
    /// right, the ways in on the left; else the longest path from the cards nothing among them leads into.
    /// </summary>
    public static GraphLayout Layout(CardDatabase db, IReadOnlySet<int> cards, int? focus = null)
    {
        ArgumentNullException.ThrowIfNull(db);
        // only the cards of the table (an exit may name a number no card has)
        cards = cards.Where(c => db.Card(c) is not null).ToHashSet();
        var nodes = cards.Order().ToList();
        var links = Links(db, cards);
        var outs = nodes.ToDictionary(n => n, _ => new List<int>());
        var ins = nodes.ToDictionary(n => n, _ => new List<int>());
        foreach (var l in links)
        {
            outs[l.From].Add(l.To);
            ins[l.To].Add(l.From);
        }

        var layer = focus is int f && cards.Contains(f) ? FocusLayers(nodes, outs, ins, f) : LongestPathLayers(nodes, outs, ins);
        // the layers from 0
        var min = layer.Values.DefaultIfEmpty(0).Min();
        foreach (var n in nodes)
        {
            layer[n] -= min;
        }
        var count = layer.Values.DefaultIfEmpty(-1).Max() + 1;
        var rows = Enumerable.Range(0, count).Select(i => nodes.Where(n => layer[n] == i).ToList()).ToList();
        Order(rows, layer, outs, ins);

        // positions: a layer taller than the rows allowed is cut into sub-columns side by side; each column centred on the tallest
        var maxRows = Math.Max(10, (int)Math.Ceiling(Math.Sqrt(nodes.Count) * 1.15));
        var columns = new List<List<int>>();
        var columnX = new List<double>();
        var x = 0.0;
        for (var i = 0; i < rows.Count; i++)
        {
            var parts = Math.Max(1, (int)Math.Ceiling(rows[i].Count / (double)maxRows));
            var per = (int)Math.Ceiling(rows[i].Count / (double)parts);
            for (var j = 0; j < parts; j++)
            {
                columns.Add(rows[i].Skip(j * per).Take(per).ToList());
                columnX.Add(x);
                x += NodeWidth + (j + 1 < parts ? SubColumnGap : LayerGap);
            }
        }
        var tallest = columns.Select(r => r.Count).DefaultIfEmpty(0).Max();
        var height = Math.Max(1, tallest) * (NodeHeight + RowGap) - RowGap;
        var placed = new Dictionary<int, GraphNode>();
        for (var i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            var columnHeight = column.Count * (NodeHeight + RowGap) - RowGap;
            var top = (height - columnHeight) / 2;
            for (var k = 0; k < column.Count; k++)
            {
                placed[column[k]] = new GraphNode(column[k], columnX[i], top + k * (NodeHeight + RowGap), NodeWidth, NodeHeight, layer[column[k]]);
            }
        }
        Straighten(columns, placed, outs, ins, height);

        var edges = links.Select(l =>
        {
            var a = placed[l.From];
            var b = placed[l.To];
            var back = b.X <= a.X;
            return new GraphEdge(l.From, l.To, l.Kind, l.Exits, l.Impossible, Curve(a, b, back)) { Back = back };
        }).ToList();
        var width = Math.Max(NodeWidth, x - LayerGap);
        return new GraphLayout([.. placed.Values.OrderBy(n => n.Card)], edges, width, height + (edges.Any(e => e.Back) ? 60 : 0), focus);
    }

    // around a card: the cards it reaches at distance d on layer +d, the ways in at distance d on layer -d (a card both ways: the shorter)
    private static Dictionary<int, int> FocusLayers(List<int> nodes, Dictionary<int, List<int>> outs, Dictionary<int, List<int>> ins, int focus)
    {
        var forward = Distances(focus, outs);
        var backward = Distances(focus, ins);
        var layer = new Dictionary<int, int>();
        foreach (var n in nodes)
        {
            var fd = forward.GetValueOrDefault(n, int.MaxValue);
            var bd = backward.GetValueOrDefault(n, int.MaxValue);
            layer[n] = n == focus ? 0 : fd <= bd ? (fd == int.MaxValue ? 1 : fd) : -bd;
        }
        return layer;
    }

    private static Dictionary<int, int> Distances(int from, Dictionary<int, List<int>> next)
    {
        var d = new Dictionary<int, int> { [from] = 0 };
        var queue = new Queue<int>([from]);
        while (queue.TryDequeue(out var n))
        {
            foreach (var m in next[n].Where(m => !d.ContainsKey(m)))
            {
                d[m] = d[n] + 1;
                queue.Enqueue(m);
            }
        }
        return d;
    }

    // the longest path over the links once the ways back (found by a depth-first search) are turned round
    private static Dictionary<int, int> LongestPathLayers(List<int> nodes, Dictionary<int, List<int>> outs, Dictionary<int, List<int>> ins)
    {
        var back = new HashSet<(int, int)>();
        var state = nodes.ToDictionary(n => n, _ => 0);
        // the roots first (no way in among the nodes), then the rest in order
        foreach (var root in nodes.OrderBy(n => ins[n].Count == 0 ? 0 : 1).ThenBy(n => n))
        {
            if (state[root] != 0)
            {
                continue;
            }
            var stack = new Stack<(int Node, int Next)>();
            stack.Push((root, 0));
            state[root] = 1;
            while (stack.Count > 0)
            {
                var (n, i) = stack.Pop();
                if (i < outs[n].Count)
                {
                    stack.Push((n, i + 1));
                    var m = outs[n][i];
                    if (state[m] == 1)
                    {
                        back.Add((n, m));
                    }
                    else if (state[m] == 0)
                    {
                        state[m] = 1;
                        stack.Push((m, 0));
                    }
                }
                else
                {
                    state[n] = 2;
                }
            }
        }
        var dag = nodes.ToDictionary(n => n, n => outs[n].Where(m => !back.Contains((n, m))).ToList());
        var indegree = nodes.ToDictionary(n => n, _ => 0);
        foreach (var n in nodes)
        {
            foreach (var m in dag[n])
            {
                indegree[m]++;
            }
        }
        var layer = nodes.ToDictionary(n => n, _ => 0);
        var ready = new Queue<int>(nodes.Where(n => indegree[n] == 0));
        while (ready.TryDequeue(out var n))
        {
            foreach (var m in dag[n])
            {
                layer[m] = Math.Max(layer[m], layer[n] + 1);
                if (--indegree[m] == 0)
                {
                    ready.Enqueue(m);
                }
            }
        }
        // a source pulled next to the first card it leads to (no long empty runs from the first column)
        foreach (var n in nodes.Where(n => ins[n].Count == 0 && dag[n].Count > 0))
        {
            layer[n] = Math.Max(layer[n], dag[n].Min(m => layer[m]) - 1);
        }
        return layer;
    }

    // barycentre sweeps: each layer ordered by the mean position of its links in the layer before (then after), the best kept
    private static void Order(List<List<int>> rows, Dictionary<int, int> layer, Dictionary<int, List<int>> outs, Dictionary<int, List<int>> ins)
    {
        var best = rows.Select(r => r.ToList()).ToList();
        var bestCrossings = Crossings(rows, outs);
        for (var sweep = 0; sweep < 12; sweep++)
        {
            var down = sweep % 2 == 0;
            var range = down ? Enumerable.Range(1, Math.Max(0, rows.Count - 1)) : Enumerable.Range(0, Math.Max(0, rows.Count - 1)).Reverse();
            foreach (var i in range)
            {
                var fixedRow = rows[down ? i - 1 : i + 1];
                var position = fixedRow.Select((n, k) => (n, k)).ToDictionary(x => x.n, x => (double)x.k);
                var current = rows[i].Select((n, k) => (n, k)).ToDictionary(x => x.n, x => x.k);
                rows[i] = [.. rows[i].OrderBy(n =>
                {
                    var linked = (down ? ins[n] : outs[n]).Concat(down ? outs[n] : ins[n]).Where(position.ContainsKey).Select(m => position[m]).ToList();
                    return linked.Count > 0 ? linked.Average() * rows[i].Count / Math.Max(1, fixedRow.Count) : current[n];
                }).ThenBy(n => current[n])];
            }
            var crossings = Crossings(rows, outs);
            if (crossings < bestCrossings)
            {
                bestCrossings = crossings;
                best = rows.Select(r => r.ToList()).ToList();
            }
        }
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i] = best[i];
        }
    }

    // the crossings of the links between neighbouring layers
    private static int Crossings(List<List<int>> rows, Dictionary<int, List<int>> outs)
    {
        var total = 0;
        for (var i = 0; i + 1 < rows.Count; i++)
        {
            var upper = rows[i].Select((n, k) => (n, k)).ToDictionary(x => x.n, x => x.k);
            var lower = rows[i + 1].Select((n, k) => (n, k)).ToDictionary(x => x.n, x => x.k);
            var pairs = rows[i].SelectMany(n => outs[n].Where(lower.ContainsKey).Select(m => (A: upper[n], B: lower[m]))).ToList();
            for (var a = 0; a < pairs.Count; a++)
            {
                for (var b = a + 1; b < pairs.Count; b++)
                {
                    if ((pairs[a].A - pairs[b].A) * (pairs[a].B - pairs[b].B) < 0)
                    {
                        total++;
                    }
                }
            }
        }
        return total;
    }

    // each node moved towards the mean height of its links, its column's order and spacing kept
    private static void Straighten(List<List<int>> rows, Dictionary<int, GraphNode> placed, Dictionary<int, List<int>> outs, Dictionary<int, List<int>> ins, double height)
    {
        for (var pass = 0; pass < 6; pass++)
        {
            foreach (var column in rows)
            {
                var wanted = column.Select(n =>
                {
                    var linked = outs[n].Concat(ins[n]).Where(m => placed[m].X != placed[n].X).Select(m => placed[m].Y).ToList();
                    return linked.Count > 0 ? (placed[n].Y + linked.Average()) / 2 : placed[n].Y;
                }).ToList();
                // keep the order and the gap: forward then backward
                for (var k = 1; k < wanted.Count; k++)
                {
                    wanted[k] = Math.Max(wanted[k], wanted[k - 1] + NodeHeight + RowGap);
                }
                if (wanted.Count > 0 && wanted[^1] + NodeHeight > height)
                {
                    wanted[^1] = height - NodeHeight;
                }
                for (var k = wanted.Count - 2; k >= 0; k--)
                {
                    wanted[k] = Math.Min(wanted[k], wanted[k + 1] - NodeHeight - RowGap);
                }
                if (wanted.Count > 0 && wanted[0] < 0)
                {
                    var shift = -wanted[0];
                    for (var k = 0; k < wanted.Count; k++)
                    {
                        wanted[k] += shift;
                    }
                }
                for (var k = 0; k < column.Count; k++)
                {
                    placed[column[k]] = placed[column[k]] with { Y = wanted[k] };
                }
            }
        }
    }

    // a link's curve: from the right side of one card to the left side of the next; a way back loops under both
    private static (double X, double Y)[] Curve(GraphNode a, GraphNode b, bool back)
    {
        if (!back)
        {
            var (x0, y0) = (a.X + a.Width, a.CenterY);
            var (x1, y1) = (b.X, b.CenterY);
            var bend = Math.Max(40, (x1 - x0) / 2);
            return [(x0, y0), (x0 + bend, y0), (x1 - bend, y1), (x1, y1)];
        }
        {
            var (x0, y0) = (a.CenterX, a.Y + a.Height);
            var (x1, y1) = (b.CenterX, b.Y + b.Height);
            var drop = 40 + Math.Abs(a.X - b.X) * 0.12;
            return [(x0, y0), (x0, Math.Max(y0, y1) + drop), (x1, Math.Max(y0, y1) + drop), (x1, y1)];
        }
    }

    // ---------------------------------------------------------------- SVG

    /// <summary>The layout as an SVG document (for documents): the cards as labelled boxes in their status colours, the links by kind.</summary>
    public static string Svg(CardDatabase db, GraphLayout layout, string title, IReadOnlySet<(int From, int To)>? opened = null, IReadOnlySet<int>? lit = null)
    {
        opened ??= new HashSet<(int, int)>();
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(layout);
        static string F(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        static string E(string s) => s.Replace("&", "&amp;", StringComparison.Ordinal).Replace("<", "&lt;", StringComparison.Ordinal).Replace(">", "&gt;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal);
        const double pad = 40;
        var sb = new StringBuilder();
        var (w, h) = (layout.Width + 2 * pad, layout.Height + 2 * pad + 40);
        sb.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{F(w)}\" height=\"{F(h)}\" viewBox=\"0 0 {F(w)} {F(h)}\" font-family=\"Inter, Segoe UI, sans-serif\">\n");
        sb.Append("<defs>");
        foreach (var kind in new[] { LinkKind.Possible, LinkKind.ModeOnly, LinkKind.Impossible })
        {
            sb.Append(CultureInfo.InvariantCulture, $"<marker id=\"arrow-{kind}\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M0,0 L10,5 L0,10 z\" fill=\"{GraphColors.Link(kind)}\"/></marker>");
        }
        sb.Append(CultureInfo.InvariantCulture, $"<marker id=\"arrow-opened\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M0,0 L10,5 L0,10 z\" fill=\"{GraphColors.Opened}\"/></marker>");
        sb.Append("</defs>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<rect width=\"100%\" height=\"100%\" fill=\"{GraphColors.Background}\"/>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(pad)}\" y=\"{F(pad - 8)}\" font-size=\"18\" font-weight=\"600\" fill=\"{GraphColors.Text}\">{E(title)}</text>\n");
        sb.Append(CultureInfo.InvariantCulture, $"<g transform=\"translate({F(pad)},{F(pad + 16)})\">\n");
        foreach (var e in layout.Edges)
        {
            var p = e.Path;
            var open = opened.Contains((e.From, e.To));
            var dash = open ? "" : e.Kind switch { LinkKind.Impossible => " stroke-dasharray=\"6 5\"", LinkKind.ModeOnly => " stroke-dasharray=\"2 4\"", _ => "" };
            var colour = open ? GraphColors.Opened : GraphColors.Link(e.Kind);
            var dim = lit is not null && !(lit.Contains(e.From) && lit.Contains(e.To)) && !open ? "0.25" : "0.9";
            sb.Append(CultureInfo.InvariantCulture, $"<path d=\"M{F(p[0].X)},{F(p[0].Y)} C{F(p[1].X)},{F(p[1].Y)} {F(p[2].X)},{F(p[2].Y)} {F(p[3].X)},{F(p[3].Y)}\" fill=\"none\" stroke=\"{colour}\" stroke-width=\"{(open ? 2.6 : 1.6)}\"{dash} marker-end=\"url(#arrow-{(open ? "opened" : e.Kind)})\" opacity=\"{dim}\"/>\n");
        }
        foreach (var n in layout.Nodes)
        {
            var card = db.Card(n.Card);
            var status = card?.Status ?? CardStatus.AllShown;
            var focus = layout.Focus == n.Card;
            var faded = lit is not null && !lit.Contains(n.Card) ? " opacity=\"0.3\"" : "";
            sb.Append(CultureInfo.InvariantCulture, $"<g{faded}><rect x=\"{F(n.X)}\" y=\"{F(n.Y)}\" width=\"{F(n.Width)}\" height=\"{F(n.Height)}\" rx=\"8\" fill=\"{GraphColors.Card}\" stroke=\"{GraphColors.Status(status)}\" stroke-width=\"{(focus ? 3 : 1.6)}\"/>");
            sb.Append(CultureInfo.InvariantCulture, $"<rect x=\"{F(n.X)}\" y=\"{F(n.Y)}\" width=\"6\" height=\"{F(n.Height)}\" rx=\"3\" fill=\"{GraphColors.Status(status)}\"/>");
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(n.X + 14)}\" y=\"{F(n.Y + 24)}\" font-size=\"13\" font-weight=\"600\" fill=\"{GraphColors.Text}\">0x{n.Card:X2}</text>");
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(n.X + 14)}\" y=\"{F(n.Y + 42)}\" font-size=\"11.5\" fill=\"{GraphColors.Dim}\">{E(card?.MsgName ?? "")}</text>");
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(n.X + 14)}\" y=\"{F(n.Y + 62)}\" font-size=\"10.5\" fill=\"{GraphColors.Dim}\">{E(Shorten(Words(card?.Class ?? ""), 20))}</text>");
            sb.Append(CultureInfo.InvariantCulture, $"<text x=\"{F(n.X + 14)}\" y=\"{F(n.Y + 90)}\" font-size=\"10\" fill=\"{GraphColors.Status(status)}\">{E(CardStatus.Words(status))}</text></g>\n");
        }
        sb.Append("</g>\n</svg>\n");
        return sb.ToString();
    }

    /// <summary>A class name in words ("BeforeTheCityWalls" → "Before the city walls").</summary>
    public static string Words(string name)
    {
        var cut = name.IndexOf('_', StringComparison.Ordinal);
        if (cut > 0)
        {
            name = name[..cut];
        }
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var ch = name[i];
            if (i > 0 && char.IsUpper(ch) && (char.IsLower(name[i - 1]) || i + 1 < name.Length && char.IsLower(name[i + 1])))
            {
                sb.Append(' ').Append(char.ToLowerInvariant(ch));
            }
            else
            {
                sb.Append(ch);
            }
        }
        return sb.ToString();
    }

    public static string Shorten(string s, int length) => s.Length <= length ? s : s[..(length - 1)].TrimEnd() + "…";
}

/// <summary>The graph's colours (the Workshop's dark theme, gold accent), shared by the page and the SVG.</summary>
public static class GraphColors
{
    public const string Background = "#151618";
    public const string Card = "#202125";
    public const string Text = "#E8E8EA";
    public const string Dim = "#A0A2A8";

    /// <summary>What a hypothesis opens (what if).</summary>
    public const string Opened = "#E0A03A";

    public static string Status(string status) => status switch
    {
        CardStatus.AllShown => "#4FA46A",
        CardStatus.Unshown => "#D9A03F",
        CardStatus.Impossible => "#E0564E",
        CardStatus.NoEntry => "#7D8089",
        CardStatus.RestoredOnly => "#4FB3A9",
        _ => "#A0A2A8",
    };

    public static string Link(string kind) => kind switch
    {
        LinkKind.Possible => "#8A8D94",
        LinkKind.ModeOnly => "#C9A54A",
        LinkKind.Impossible => "#E0564E",
        _ => "#8A8D94",
    };
}
