using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Darklands.CardMap;

/// <summary>A condition on a path: an <c>if</c>/<c>?:</c>/<c>&amp;&amp;</c> test, a switch case, a chosen menu line, a note.</summary>
internal sealed record Guard(string Kind, string Text, ExpressionSyntax? Cond, bool Negated, Env Env, ImmutableArray<ExpressionSyntax> Labels = default)
{
    /// <summary>For a chosen menu line: the states the line can be in when the menu runs (null: unknown), and the lines the card's handlers set.</summary>
    public ImmutableList<LineElem>? Line { get; init; }

    public HashSet<int>? HandlerLines { get; init; }

    public int LineIndex { get; init; } = -1;

    /// <summary>The values the method's locals hold where the condition stands (along the path; null: not known).</summary>
    public ImmutableDictionary<ISymbol, ImmutableList<LocalElem>>? Locals { get; init; }
}

/// <summary>A value a local can hold at a point of the walk, with the conditions of the path that left it so (as a menu line's state).</summary>
internal sealed record LocalElem(RVal Value, ImmutableList<Guard> Guards, int Id);

/// <summary>A state a menu line can be in when the menu runs (0 hidden, 1 enabled, 2 shown, -1 unknown), with the conditions of the path that left it so.</summary>
internal sealed record LineElem(int Value, ImmutableList<Guard> Guards, int Id);

/// <summary>The arguments a followed method was called with: parameter → (argument, the caller's environment).</summary>
internal sealed class Env
{
    public static readonly Env Empty = new(null, null);

    public Env(Dictionary<IParameterSymbol, (ExpressionSyntax Expr, Env Env)>? args, Env? outer)
    {
        Args = args ?? new(SymbolEqualityComparer.Default);
        Outer = outer;
    }

    public Dictionary<IParameterSymbol, (ExpressionSyntax Expr, Env Env)> Args { get; }

    public Env? Outer { get; }

    public bool TryGet(IParameterSymbol p, out (ExpressionSyntax Expr, Env Env) arg)
    {
        for (var e = this; e is not null; e = e.Outer)
        {
            if (e.Args.TryGetValue(p, out arg))
            {
                return true;
            }
        }
        arg = default;
        return false;
    }
}

/// <summary>A resolved value: an int, a string, a special target ("saved card"), or unresolved (Value null), with the conditions it needs.</summary>
internal sealed record RVal(object? Value, string Text, ImmutableList<Guard> Guards);

/// <summary>A text, exit or access found by the walk, with its conditions (turned into <see cref="GuardEntry"/> once the joins are done).</summary>
internal sealed record Pending(object Entry, List<GuardEntry> Target, ImmutableList<Guard> Guards, Action<string> SetVerdict, Env Env);

/// <summary>A test of world state found by the walk: the condition holding it, for the state join to judge.</summary>
internal sealed record PendingTest(AccessRef Access, ExpressionSyntax Condition, Env Env, ImmutableArray<ExpressionSyntax> Labels);

/// <summary>
/// Walks every card script from its <c>Run</c>, following the card's own methods, its local functions and lambdas, the shared
/// card helpers and the card menu, and collects the text blocks it can show, its exits and its world-state reads and writes,
/// each with the conditions on its path.
/// </summary>
internal sealed class CardScanner
{
    /// <summary>The file a card reads its texts from when it has not loaded its own (the previous card's).</summary>
    public const string PreviousFile = "(previous card's file)";

    private const int MaxDepth = 9;

    private readonly SourceSet _src;
    private readonly StateCatalog _catalog;
    private readonly INamedTypeSymbol _card;
    private readonly INamedTypeSymbol? _context;
    private readonly INamedTypeSymbol? _screen;
    private readonly INamedTypeSymbol? _menu;
    private readonly INamedTypeSymbol? _optionState;
    private readonly Dictionary<int, string> _tableNames;

    public CardScanner(SourceSet src, StateCatalog catalog)
    {
        _src = src;
        _catalog = catalog;
        _card = src.Type("Darklands.Cards.Card") ?? throw new InvalidOperationException("Darklands.Cards.Card not found in src/");
        _context = src.Type("Darklands.Cards.CardContext");
        _screen = src.Type("Darklands.Cards.ICardScreen");
        _menu = src.Type("Darklands.Cards.CardMenu");
        _optionState = src.Type("Darklands.Cards.OptionState");
        _tableNames = ReadCardTable();
        _copies = ReadOptionFlagCopies();
    }

    // the lines each card class's menu resets to hidden when it is made (copied from the global option flags, and not stale)
    private readonly Dictionary<string, int> _copies;

    private Dictionary<string, int> ReadOptionFlagCopies()
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        var tree = _src.Trees.FirstOrDefault(t => t.FilePath.Replace('\\', '/').EndsWith("Darklands.Cards/OptionFlagCopies.cs", StringComparison.Ordinal));
        if (tree is null)
        {
            return result;
        }
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(tree.GetText().ToString(),
            @"\[""(?<n>\w+)""\]\s*=\s*\((?<c>0x[0-9A-Fa-f]+),\s*(?<s>0x[0-9A-Fa-f]+)\)"))
        {
            var copied = Convert.ToInt32(m.Groups["c"].Value, 16);
            var stale = Convert.ToInt32(m.Groups["s"].Value, 16);
            result[m.Groups["n"].Value] = copied & 0x3FF & ~stale;
        }
        return result;
    }

    /// <summary>A new menu's lines: those it resets are hidden, the rest as the card before left them (unknown).</summary>
    private ImmutableDictionary<int, ImmutableList<LineElem>> NewMenuLines()
    {
        var lines = Lines.Empty;
        var reset = _copies.GetValueOrDefault(_entry.Class);
        for (var k = 0; k < 10; k++)
        {
            if ((reset >> k & 1) != 0)
            {
                lines = lines.Add(k, [new LineElem(0, [], ++_lineIds)]);
            }
        }
        return lines;
    }

    public List<Pending> Pendings { get; } = [];

    /// <summary>The card classes by symbol, with their numbers.</summary>
    public Dictionary<INamedTypeSymbol, int> CardTypes { get; } = new(SymbolEqualityComparer.Default);

    public List<PendingTest> Tests { get; } = [];

    /// <summary>Menu line evidence per card: lines some code enables (or sets to a non-hidden state).</summary>
    public Dictionary<int, HashSet<int>> EnabledLines { get; } = [];

    /// <summary>The card table: number → MSG name.</summary>
    public IReadOnlyDictionary<int, string> TableNames => _tableNames;

    // ---- per card state ----
    private CardEntry _entry = null!;
    private HashSet<int> _enabled = null!;
    private HashSet<int> _handlerLines = null!;
    private int _lineIds;
    private readonly HashSet<string> _seenNotes = [];

    public List<CardEntry> ScanAll()
    {
        var cards = new List<CardEntry>();
        foreach (var tree in _src.Trees.Where(t => _src.Project(t) == "Darklands.Cards"))
        {
            foreach (var cls in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (_src.Model(cls).GetDeclaredSymbol(cls) is not { IsAbstract: false } type || !DerivesFromCard(type))
                {
                    continue;
                }
                if (Scan(type, cls) is { } e)
                {
                    cards.Add(e);
                }
            }
        }
        return [.. cards.OrderBy(c => c.Number)];
    }

    private bool DerivesFromCard(INamedTypeSymbol t)
    {
        for (var b = t.BaseType; b is not null; b = b.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(b, _card))
            {
                return true;
            }
        }
        return false;
    }

    private CardEntry? Scan(INamedTypeSymbol type, ClassDeclarationSyntax decl)
    {
        var number = CardNumber(type);
        if (number is null)
        {
            return null;
        }
        // Run may be the card's own or a shared base class's (the dwarf riddle doors)
        IMethodSymbol? run = null;
        for (var t = type; t is not null && run is null; t = t.BaseType)
        {
            run = t.GetMembers("Run").OfType<IMethodSymbol>().FirstOrDefault(m => m.IsOverride);
        }
        if (run?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not MethodDeclarationSyntax runDecl)
        {
            return null;
        }
        _seenNotes.Clear();
        _entry = new CardEntry
        {
            Number = number.Value,
            Class = type.Name,
            Summary = SummaryOf(decl),
            At = _src.Spot(decl),
            MsgName = _tableNames.GetValueOrDefault(number.Value, ""),
        };
        _enabled = [];
        _handlerLines = [];
        CardTypes[type] = number.Value;
        EnabledLines[number.Value] = _enabled;
        CollectNotes(decl, decl.Identifier.Text, classLevel: true);
        var ctx = new Ctx(ImmutableList<Guard>.Empty, null, Env.Empty, 0, false, true, ImmutableHashSet<ISymbol>.Empty.Add(run), type);
        var fs = new FileState(ImmutableHashSet.Create(PreviousFile), null, Lines.Empty);
        WalkBody(runDecl.Body ?? (SyntaxNode?)runDecl.ExpressionBody?.Expression, ctx, fs);
        var loads = _entry.Loads.Where(l => l.Kind == "loads").Select(l => l.File).Distinct().ToList();
        // what the card shows first: its own file (a load on every path), a card it only names, or only on some paths
        var textSource = _entry.Loads.Any(l => l.Kind == "loads" && l.Guards.Count == 0 && !Pendings.Any(p => ReferenceEquals(p.Entry, l) && !p.Guards.IsEmpty))
            ? "loads"
            : _entry.Loads.Any(l => l.Kind == "names") ? "names-only"
            : loads.Count > 0 ? "loads-on-some-paths" : "none";
        return _entry with { TextSource = textSource };
    }

    private int? CardNumber(INamedTypeSymbol type)
    {
        foreach (var p in type.GetMembers("Number").OfType<IPropertySymbol>())
        {
            if (p.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is PropertyDeclarationSyntax pd)
            {
                var expr = pd.ExpressionBody?.Expression
                    ?? pd.AccessorList?.Accessors.FirstOrDefault()?.ExpressionBody?.Expression;
                if (expr is not null && _src.Model(expr).GetConstantValue(expr) is { HasValue: true, Value: { } v })
                {
                    return Convert.ToInt32(v, CultureInfo.InvariantCulture);
                }
            }
        }
        return null;
    }

    private static string SummaryOf(ClassDeclarationSyntax decl)
    {
        var xml = decl.GetLeadingTrivia().Select(t => t.GetStructure()).OfType<DocumentationCommentTriviaSyntax>().FirstOrDefault();
        if (xml is null)
        {
            return "";
        }
        var text = string.Join(" ", xml.DescendantNodes().OfType<XmlTextSyntax>()
            .SelectMany(t => t.TextTokens).Select(t => t.Text.Trim()).Where(t => t.Length > 0));
        return text;
    }

    private Dictionary<int, string> ReadCardTable()
    {
        var names = new Dictionary<int, string>();
        if (_src.Type("Darklands.Cards.CardTable") is not { } table)
        {
            return names;
        }
        foreach (var r in table.DeclaringSyntaxReferences)
        {
            foreach (var create in r.GetSyntax().DescendantNodes().OfType<ImplicitObjectCreationExpressionSyntax>())
            {
                var args = create.ArgumentList.Arguments;
                if (args.Count >= 2 && _src.Model(create).GetConstantValue(args[0].Expression) is { HasValue: true, Value: { } n }
                    && _src.Model(create).GetConstantValue(args[1].Expression) is { HasValue: true, Value: string name })
                {
                    names[Convert.ToInt32(n, CultureInfo.InvariantCulture)] = name;
                }
            }
        }
        return names;
    }

    // ---------------------------------------------------------------- walking

    /// <summary>The path so far: its conditions, the menu line it is under, the arguments in scope, the depth of followed calls.</summary>
    private sealed record Ctx(ImmutableList<Guard> Guards, int? MenuLine, Env Env, int Depth, bool ExitsOnly, bool ReturnIsExit,
        ImmutableHashSet<ISymbol> Stack, INamedTypeSymbol CardType)
    {
        /// <summary>Inside a handler (a menu line's action, a lambda, a method passed as a delegate): it runs later, maybe every round.</summary>
        public bool InHandler { get; init; }

        public Ctx With(Guard g) => this with { Guards = Guards.Add(g.Locals is null && CurrentLocals.Count > 0 ? g with { Locals = CurrentLocals } : g) };
    }

    /// <summary>The message files loaded at a point of the walk (a set: one per path), and a card named but not loaded.</summary>
    private static class Lines
    {
        public static readonly ImmutableDictionary<int, ImmutableList<LineElem>> Empty = ImmutableDictionary<int, ImmutableList<LineElem>>.Empty;
    }

    /// <summary>
    /// The message files loaded at a point of the walk (a set: one per path), a card named but not loaded, and the states the
    /// current menu's lines can be in (a line not in the map: unknown).
    /// </summary>
    private sealed record FileState(ImmutableHashSet<string> Loaded, string? Named, ImmutableDictionary<int, ImmutableList<LineElem>> Lines)
    {
        /// <summary>The values the locals hold here, along the paths (a local not in the map: not known here, resolved as before).</summary>
        public ImmutableDictionary<ISymbol, ImmutableList<LocalElem>> Locals { get; init; } = NoLocals;

        public FileState Union(FileState o)
        {
            var lines = CardScanner.Lines.Empty;
            foreach (var (k, v) in Lines)
            {
                if (o.Lines.TryGetValue(k, out var w))
                {
                    // a state that came through both sides unchanged holds on both: only the conditions they share stay
                    var merged = v.Select(x => w.FirstOrDefault(y => y.Id == x.Id) is { } y
                        ? x with { Guards = [.. x.Guards.Zip(y.Guards).TakeWhile(p => ReferenceEquals(p.First, p.Second)).Select(p => p.First)] }
                        : x);
                    lines = lines.Add(k, [.. merged.Concat(w.Where(y => !v.Any(x => x.Id == y.Id)))]);
                }
            }
            var locals = NoLocals;
            foreach (var (k, v) in Locals)
            {
                if (o.Locals.TryGetValue(k, out var w))
                {
                    var merged = v.Select(x => w.FirstOrDefault(y => y.Id == x.Id) is { } y
                        ? x with { Guards = [.. x.Guards.Zip(y.Guards).TakeWhile(p => ReferenceEquals(p.First, p.Second)).Select(p => p.First)] }
                        : x);
                    locals = locals.Add(k, [.. merged.Concat(w.Where(y => !v.Any(x => x.Id == y.Id)))]);
                }
            }
            return new(Loaded.Union(o.Loaded), Named ?? o.Named, lines) { Locals = locals };
        }

        /// <summary>The line states that came through a branch unchanged get the branch's condition.</summary>
        public FileState Through(FileState before, Guard g)
        {
            var lines = Lines;
            foreach (var (k, v) in Lines)
            {
                if (before.Lines.TryGetValue(k, out var old))
                {
                    lines = lines.SetItem(k, [.. v.Select(x => old.Any(o => o.Id == x.Id) ? x with { Guards = x.Guards.Add(g) } : x)]);
                }
            }
            var locals = Locals;
            foreach (var (k, v) in Locals)
            {
                if (before.Locals.TryGetValue(k, out var old))
                {
                    locals = locals.SetItem(k, [.. v.Select(x => old.Any(o => o.Id == x.Id) ? x with { Guards = x.Guards.Add(g) } : x)]);
                }
            }
            return this with { Lines = lines, Locals = locals };
        }
    }

    /// <summary>A test of one menu line's state: <c>menu[k] == X</c> or <c>!=</c>.</summary>
    private (int Line, int Value, bool IsEqual)? LineTest(ExpressionSyntax cond)
    {
        while (cond is ParenthesizedExpressionSyntax p)
        {
            cond = p.Expression;
        }
        if (cond is not BinaryExpressionSyntax b || b.Kind() is not (SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression))
        {
            return null;
        }
        var (el, other) = b.Left is ElementAccessExpressionSyntax l ? (l, b.Right) : b.Right is ElementAccessExpressionSyntax r ? (r, b.Left) : (null, null);
        if (el is null || other is null || el.ArgumentList.Arguments.Count != 1
            || _src.Model(el).GetTypeInfo(el.Expression).Type is not { } t || !SymbolEqualityComparer.Default.Equals(t, _menu))
        {
            return null;
        }
        return Constant(el.ArgumentList.Arguments[0].Expression) is int k && Constant(other) is int v
            ? (k, v, b.IsKind(SyntaxKind.EqualsExpression)) : null;
    }

    private (FileState Then, FileState Else) SplitOnLineTest(ExpressionSyntax cond, FileState fs)
    {
        if (LineTest(cond) is not { } lt || !fs.Lines.TryGetValue(lt.Line, out var states))
        {
            return (fs, fs);
        }
        var fits = states.Where(x => x.Value == lt.Value || x.Value == -1).ToImmutableList();
        var misses = states.Where(x => x.Value != lt.Value).ToImmutableList();
        return lt.IsEqual
            ? (fs with { Lines = fs.Lines.SetItem(lt.Line, fits) }, fs with { Lines = fs.Lines.SetItem(lt.Line, misses) })
            : (fs with { Lines = fs.Lines.SetItem(lt.Line, misses) }, fs with { Lines = fs.Lines.SetItem(lt.Line, fits) });
    }

    /// <summary>Line states a branch of a line test set hold only where the tested states held: they take those paths' conditions.</summary>
    private FileState Inherit(FileState after, FileState before, ExpressionSyntax cond)
    {
        if (LineTest(cond) is not { } lt || !before.Lines.TryGetValue(lt.Line, out var old) || old.All(o => o.Guards.IsEmpty)
            || !after.Lines.TryGetValue(lt.Line, out var now))
        {
            return after;
        }
        var result = new List<LineElem>();
        foreach (var x in now)
        {
            if (old.Any(o => o.Id == x.Id))
            {
                result.Add(x);
                continue;
            }
            foreach (var o in old)
            {
                result.Add(x with { Guards = o.Guards.AddRange(x.Guards), Id = ++_lineIds });
            }
        }
        return after with { Lines = after.Lines.SetItem(lt.Line, [.. result]) };
    }

    private FileState SetLine(FileState fs, Ctx ctx, int line, int value)
    {
        if (ctx.InHandler)
        {
            if (value is 1 or -1)
            {
                _handlerLines.Add(line);
            }
            return fs;
        }
        if (line < 0)
        {
            return fs with { Lines = Lines.Empty };
        }
        // the state holds where the path's conditions do (a line enabled inside `if (...)` carries the test)
        return fs with { Lines = fs.Lines.SetItem(line, [new LineElem(value, [.. ctx.Guards], ++_lineIds)]) };
    }

    private FileState WalkBody(SyntaxNode? body, Ctx ctx, FileState fs) => body switch
    {
        null => fs,
        StatementSyntax s => WalkStatement(s, ctx, fs),
        ExpressionSyntax e => WalkExpr(e, ctx, fs),
        _ => fs,
    };

    private FileState WalkStatement(StatementSyntax s, Ctx ctx, FileState fs)
    {
        CurrentLocals = fs.Locals;
        ctx = WithNotes(s, ctx);
        switch (s)
        {
            case BlockSyntax b:
                foreach (var st in b.Statements)
                {
                    fs = WalkStatement(st, ctx, fs);
                    // an `if (x) { ...; return; }` with no else: what follows runs only when x is false
                    if (st is IfStatementSyntax { Else: null } early && AlwaysExits(early.Statement))
                    {
                        ctx = ctx.With(new Guard("cond", "not (" + early.Condition + ")", early.Condition, true, ctx.Env));
                    }
                    if (AlwaysExits(st))
                    {
                        break;
                    }
                }
                return fs;
            case IfStatementSyntax i:
            {
                fs = WalkExpr(i.Condition, ctx, fs);
                var yes = new Guard("cond", i.Condition.ToString(), i.Condition, false, ctx.Env);
                var no = new Guard("cond", "not (" + i.Condition + ")", i.Condition, true, ctx.Env);
                // `if (menu[k] == state)`: each branch sees only the line states that fit it, and what the branch sets
                // on that line holds only on the paths that fit
                var (thenIn, elseIn) = SplitOnLineTest(i.Condition, fs);
                var t = Inherit(WalkStatement(i.Statement, ctx.With(yes), thenIn), thenIn, i.Condition).Through(thenIn, yes);
                var e = (i.Else is null ? elseIn : Inherit(WalkStatement(i.Else.Statement, ctx.With(no), elseIn), elseIn, i.Condition)).Through(elseIn, no);
                if (LineTest(i.Condition) is { } lt)
                {
                    if (!thenIn.Lines.TryGetValue(lt.Line, out var tl) || tl.Count == 0)
                    {
                        t = e; // the branch cannot be taken
                    }
                    else if (!elseIn.Lines.TryGetValue(lt.Line, out var el) || el.Count == 0)
                    {
                        e = t;
                    }
                }
                // a branch that returns does not flow on
                var thenExits = AlwaysExits(i.Statement);
                var elseExits = i.Else is not null && AlwaysExits(i.Else.Statement);
                return thenExits && !elseExits ? e with { Loaded = e.Loaded.Union(t.Loaded) }
                    : elseExits && !thenExits ? t with { Loaded = t.Loaded.Union(e.Loaded) }
                    : t.Union(e);
            }
            case SwitchStatementSyntax sw:
            {
                fs = WalkExpr(sw.Expression, ctx, fs);
                var all = sw.Sections.SelectMany(sec => sec.Labels.OfType<CaseSwitchLabelSyntax>().Select(l => l.Value)).ToImmutableArray();
                var result = fs;
                foreach (var sec in sw.Sections)
                {
                    var labels = sec.Labels.OfType<CaseSwitchLabelSyntax>().Select(l => l.Value).ToImmutableArray();
                    var isDefault = sec.Labels.Any(l => l is DefaultSwitchLabelSyntax);
                    var patterns = sec.Labels.OfType<CasePatternSwitchLabelSyntax>().ToList();
                    Guard g = isDefault
                        ? new Guard("case", $"{sw.Expression} is none of the cases", sw.Expression, true, ctx.Env, all)
                        : patterns.Count > 0
                            ? new Guard("case", $"{sw.Expression} matches {string.Join(" or ", patterns.Select(p => p.Pattern))}", null, false, ctx.Env)
                            : new Guard("case", $"{sw.Expression} == {string.Join(" or ", labels)}", sw.Expression, false, ctx.Env, labels);
                    var c2 = ctx.With(g);
                    var secFs = fs;
                    foreach (var st in sec.Statements)
                    {
                        secFs = WalkStatement(st, c2, secFs);
                    }
                    result = result.Union(secFs.Through(fs, g));
                }
                return result;
            }
            case ForStatementSyntax f:
                foreach (var d in f.Declaration?.Variables ?? default)
                {
                    if (d.Initializer is { } init)
                    {
                        fs = WalkExpr(init.Value, ctx, fs);
                    }
                }
                if (f.Condition is { } fc)
                {
                    fs = WalkExpr(fc, ctx, fs);
                }
                return fs.Union(WalkStatement(f.Statement, ctx.With(new Guard("loop", "in a loop", null, false, ctx.Env)), fs));
            case CommonForEachStatementSyntax fe:
                fs = WalkExpr(fe.Expression, ctx, fs);
                return fs.Union(WalkStatement(fe.Statement, ctx.With(new Guard("loop", $"for each of {fe.Expression}", null, false, ctx.Env)), fs));
            case WhileStatementSyntax w:
                fs = WalkExpr(w.Condition, ctx, fs);
                return fs.Union(WalkStatement(w.Statement, ctx.With(new Guard("cond", w.Condition.ToString(), w.Condition, false, ctx.Env)), fs));
            case DoStatementSyntax d:
                fs = WalkStatement(d.Statement, ctx, fs);
                return WalkExpr(d.Condition, ctx, fs);
            case ReturnStatementSyntax r when r.Expression is { } re:
                if (ctx.ReturnIsExit)
                {
                    return WalkReturn(re, ctx, fs);
                }
                return WalkExpr(re, ctx with { ReturnIsExit = false }, fs);
            case LocalDeclarationStatementSyntax ld:
                foreach (var v in ld.Declaration.Variables)
                {
                    if (v.Initializer is { } init)
                    {
                        fs = WalkExpr(init.Value, ctx, fs);
                        if (_src.Model(v).GetDeclaredSymbol(v) is ILocalSymbol { IsConst: false } local)
                        {
                            fs = SetLocal(fs, local, init.Value, ctx);
                        }
                    }
                }
                return fs;
            case ExpressionStatementSyntax es:
                return WalkExpr(es.Expression, ctx, fs);
            case LocalFunctionStatementSyntax:
                return fs; // walked where it is called
            case TryStatementSyntax tr:
                fs = WalkStatement(tr.Block, ctx, fs);
                foreach (var c in tr.Catches)
                {
                    fs = fs.Union(WalkStatement(c.Block, ctx, fs));
                }
                return tr.Finally is null ? fs : WalkStatement(tr.Finally.Block, ctx, fs);
            case UsingStatementSyntax u:
                if (u.Expression is { } ue)
                {
                    fs = WalkExpr(ue, ctx, fs);
                }
                return WalkStatement(u.Statement, ctx, fs);
            case LockStatementSyntax l:
                return WalkStatement(l.Statement, ctx, fs);
            case CheckedStatementSyntax ch:
                return WalkStatement(ch.Block, ctx, fs);
            case LabeledStatementSyntax lab:
                return WalkStatement(lab.Statement, ctx, fs);
            case ThrowStatementSyntax:
            case BreakStatementSyntax:
            case ContinueStatementSyntax:
            case ReturnStatementSyntax:
            case EmptyStatementSyntax:
                return fs;
            default:
                foreach (var e in s.ChildNodes().OfType<ExpressionSyntax>())
                {
                    fs = WalkExpr(e, ctx, fs);
                }
                return fs;
        }
    }

    private static bool AlwaysExits(StatementSyntax s) => s switch
    {
        ReturnStatementSyntax or ThrowStatementSyntax => true,
        BlockSyntax b => b.Statements.Count > 0 && AlwaysExits(b.Statements[^1]),
        IfStatementSyntax { Else: { } e } i => AlwaysExits(i.Statement) && AlwaysExits(e.Statement),
        _ => false,
    };

    private FileState WalkReturn(ExpressionSyntax re, Ctx ctx, FileState fs)
    {
        // a return of Run (or of a helper Run returns) is the next card, unless it hands back c.Next
        var inner = re is ParenthesizedExpressionSyntax p ? p.Expression : re;
        if (inner is InvocationExpressionSyntax or ConditionalExpressionSyntax or SwitchExpressionSyntax)
        {
            if (inner is InvocationExpressionSyntax inv && Followable(inv) is not null)
            {
                return WalkInvocation(inv, ctx, fs); // the helper's own returns are the card's next card
            }
            fs = WalkExpr(inner, ctx with { ReturnIsExit = false }, fs);
            if (inner is InvocationExpressionSyntax)
            {
                return fs;
            }
        }
        else
        {
            fs = WalkExpr(inner, ctx with { ReturnIsExit = false }, fs);
        }
        foreach (var v in Resolve(inner, ctx.Env, 0, ctx))
        {
            if (v.Value is "c.Next")
            {
                continue;
            }
            if (v.Value is null && inner is InvocationExpressionSyntax)
            {
                continue;
            }
            AddExit(v, inner, ctx);
        }
        return fs;
    }

    private FileState WalkExpr(ExpressionSyntax e, Ctx ctx, FileState fs)
    {
        CurrentLocals = fs.Locals;
        // a value used inside an expression is not the card's next card (only a return of Run is: WalkReturn)
        ctx = ctx.ReturnIsExit ? ctx with { ReturnIsExit = false } : ctx;
        switch (e)
        {
            case ParenthesizedExpressionSyntax p:
                return WalkExpr(p.Expression, ctx, fs);
            case ConditionalExpressionSyntax c:
            {
                fs = WalkExpr(c.Condition, ctx, fs);
                var t = WalkExpr(c.WhenTrue, ctx.With(new Guard("cond", c.Condition.ToString(), c.Condition, false, ctx.Env)), fs);
                var f = WalkExpr(c.WhenFalse, ctx.With(new Guard("cond", "not (" + c.Condition + ")", c.Condition, true, ctx.Env)), fs);
                return t.Union(f);
            }
            case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.LogicalAndExpression) || b.IsKind(SyntaxKind.LogicalOrExpression):
            {
                fs = WalkExpr(b.Left, ctx, fs);
                var neg = b.IsKind(SyntaxKind.LogicalOrExpression);
                var g = new Guard("cond", neg ? "not (" + b.Left + ")" : b.Left.ToString(), b.Left, neg, ctx.Env);
                return fs.Union(WalkExpr(b.Right, ctx.With(g), fs));
            }
            case AnonymousFunctionExpressionSyntax lambda:
                // a handler: it runs later (a menu line's action, a round's step); what it loads stays inside it
                WalkBody(lambda.Body, ctx with { InHandler = true }, fs);
                return fs;
            case InvocationExpressionSyntax inv:
                return WalkInvocation(inv, ctx, fs);
            case BaseObjectCreationExpressionSyntax oc:
                return WalkCreation(oc, ctx, fs);
            case AssignmentExpressionSyntax a:
                return WalkAssignment(a, ctx, fs);
            case SwitchExpressionSyntax sw:
            {
                fs = WalkExpr(sw.GoverningExpression, ctx, fs);
                var result = fs;
                foreach (var arm in sw.Arms)
                {
                    var g = new Guard("case", $"{sw.GoverningExpression} matches {arm.Pattern}", null, false, ctx.Env);
                    result = result.Union(WalkExpr(arm.Expression, ctx.With(g), fs));
                }
                return result;
            }
            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                RecordMemberRead(e, ctx);
                if (e is MemberAccessExpressionSyntax ma)
                {
                    fs = WalkExpr(ma.Expression, ctx, fs);
                }
                else if (IsMethodGroup(e) && _src.Symbol(e) is IMethodSymbol mg && Source(mg) is { } body && CanFollow(mg, ctx) is { } mode)
                {
                    // a method passed as a handler: it may run
                    fs = Follow(mg, body, null, ctx, fs, mode, asHandler: true);
                }
                return fs;
            default:
                foreach (var child in e.ChildNodes())
                {
                    if (child is ExpressionSyntax ce)
                    {
                        fs = WalkExpr(ce, ctx, fs);
                    }
                    else if (child is ArgumentSyntax arg)
                    {
                        fs = WalkExpr(arg.Expression, ctx, fs);
                    }
                    else
                    {
                        foreach (var ce2 in child.DescendantNodes().OfType<ExpressionSyntax>().Where(x => x.Parent == child))
                        {
                            fs = WalkExpr(ce2, ctx, fs);
                        }
                    }
                }
                return fs;
        }
    }

    private bool IsMethodGroup(ExpressionSyntax e) =>
        e.Parent is ArgumentSyntax && e.Parent.Parent is ArgumentListSyntax && _src.Symbol(e) is IMethodSymbol;

    /// <summary>A virtual or abstract method called on the card: the card class's own override.</summary>
    private static IMethodSymbol Specialize(IMethodSymbol m, INamedTypeSymbol cardType)
    {
        if (!(m.IsAbstract || m.IsVirtual || m.IsOverride))
        {
            return m;
        }
        for (var t = cardType; t is not null; t = t.BaseType)
        {
            foreach (var o in t.GetMembers(m.Name).OfType<IMethodSymbol>().Where(x => x.IsOverride))
            {
                for (var b = o.OverriddenMethod; b is not null; b = b.OverriddenMethod)
                {
                    if (SymbolEqualityComparer.Default.Equals(b.OriginalDefinition, m.OriginalDefinition))
                    {
                        return o;
                    }
                }
            }
            if (t.GetMembers(m.Name).Contains(m, SymbolEqualityComparer.Default))
            {
                break;
            }
        }
        return m;
    }

    private FileState WalkInvocation(InvocationExpressionSyntax inv, Ctx ctx, FileState fs)
    {
        var m = _src.Symbol(inv) as IMethodSymbol;
        if (m is not null)
        {
            m = Specialize(m, ctx.CardType);
        }
        // the receiver first
        if (inv.Expression is MemberAccessExpressionSyntax ma)
        {
            fs = WalkExpr(ma.Expression, ctx, fs);
        }
        if (m is null)
        {
            foreach (var a in inv.ArgumentList.Arguments)
            {
                fs = WalkExpr(a.Expression, ctx, fs);
            }
            return fs;
        }
        var isMenuRun = m.Name == "Run" && SymbolEqualityComparer.Default.Equals(m.ContainingType, _menu);
        for (var i = 0; i < inv.ArgumentList.Arguments.Count; i++)
        {
            var a = inv.ArgumentList.Arguments[i];
            if (isMenuRun && m.Parameters.Length == 1 && m.Parameters[0].IsParams)
            {
                var g = new Guard("menu", $"menu line {i} chosen", null, false, ctx.Env)
                {
                    Line = fs.Lines.TryGetValue(i, out var states) ? states : null,
                    HandlerLines = _handlerLines,
                    LineIndex = i,
                };
                var lineCtx = WithNotes(a, ctx.With(g) with { MenuLine = i, ReturnIsExit = false, InHandler = true });
                fs = fs.Union(WalkExpr(a.Expression, lineCtx, fs));
            }
            else
            {
                fs = WalkExpr(a.Expression, ctx with { ReturnIsExit = false }, fs);
            }
        }

        var spot = _src.Spot(inv);
        // loading texts
        fs = Loads(inv, m, ctx, fs, spot);
        // a text block
        (IMethodSymbol Method, FollowMode Mode)? follow = Source(m) is not null && CanFollow(m, ctx) is { } fm ? (m, fm) : null;
        if (follow is null)
        {
            RecordBlockParameter(inv, m, ctx, fs, spot);
            fs = RecordLineState(inv, m, ctx, fs);
            if (m.Name == "Menu" && SymbolEqualityComparer.Default.Equals(m.ContainingType, _card) && !ctx.InHandler)
            {
                fs = fs with { Lines = NewMenuLines() }; // a new menu: the lines it resets hidden
            }
        }
        // world state
        if (!ctx.ExitsOnly)
        {
            RecordInvocationState(inv, m, ctx, spot);
        }
        if (follow is { } f && Source(f.Method) is { } body)
        {
            fs = Follow(f.Method, body, inv.ArgumentList, ctx, fs, f.Mode, asHandler: false);
        }
        return fs;
    }

    private FileState WalkCreation(BaseObjectCreationExpressionSyntax oc, Ctx ctx, FileState fs)
    {
        foreach (var a in oc.ArgumentList?.Arguments ?? default)
        {
            fs = WalkExpr(a.Expression, ctx, fs);
        }
        if (oc.Initializer is { } init)
        {
            foreach (var x in init.Expressions)
            {
                fs = WalkExpr(x, ctx, fs);
            }
        }
        if (_src.Symbol(oc) is IMethodSymbol ctor)
        {
            RecordBlockParameter(oc, ctor, ctx, fs, _src.Spot(oc));
            if (SymbolEqualityComparer.Default.Equals(ctor.ContainingType, _menu) && !ctx.InHandler)
            {
                fs = fs with { Lines = Lines.Empty }; // a new menu: its lines as the card before left them, or hidden
            }
        }
        return fs;
    }

    private FileState WalkAssignment(AssignmentExpressionSyntax a, Ctx ctx, FileState fs)
    {
        fs = WalkExpr(a.Right, ctx, fs);
        // a local's value along the path: `x = v` sets it (a chain `a = b = v` sets each), `x += v` forgets it
        if (a.Left is IdentifierNameSyntax && _src.Symbol(a.Left) is ILocalSymbol assigned)
        {
            if (!a.IsKind(SyntaxKind.SimpleAssignmentExpression))
            {
                return fs with { Locals = fs.Locals.Remove(assigned) };
            }
            var value = a.Right;
            while (value is AssignmentExpressionSyntax inner)
            {
                value = inner.Right;
            }
            return SetLocal(fs, assigned, value, ctx);
        }
        if (a.Left is MemberAccessExpressionSyntax lm)
        {
            fs = WalkExpr(lm.Expression, ctx, fs);
        }
        else if (a.Left is ElementAccessExpressionSyntax le)
        {
            fs = WalkExpr(le.Expression, ctx, fs);
        }
        var target = _src.Symbol(a.Left);
        var spot = _src.Spot(a);
        if (target is IPropertySymbol { Name: "Next" } np && SymbolEqualityComparer.Default.Equals(np.ContainingType, _context))
        {
            if (a.IsKind(SyntaxKind.SimpleAssignmentExpression))
            {
                foreach (var v in Resolve(a.Right, ctx.Env, 0, ctx))
                {
                    AddExit(v, a.Right, ctx);
                }
            }
            return fs;
        }
        if (target is IPropertySymbol { Name: "Block" } bp && SymbolEqualityComparer.Default.Equals(bp.ContainingType, _menu))
        {
            AddBlocks(a.Right, "menu", ctx, fs, spot);
            return fs;
        }
        // a menu line's state: menu[k] = ..., states[k] = ...
        if (a.Left is ElementAccessExpressionSyntax el && el.ArgumentList.Arguments.Count == 1
            && _src.Model(a).GetTypeInfo(a.Left).Type is { } lt && SymbolEqualityComparer.Default.Equals(lt, _optionState))
        {
            var onMenu = _src.Model(el).GetTypeInfo(el.Expression).Type is { } rt && SymbolEqualityComparer.Default.Equals(rt, _menu);
            if (Constant(el.ArgumentList.Arguments[0].Expression) is int k && !IsHidden(a.Right))
            {
                _enabled.Add(k);
            }
            else if (Constant(el.ArgumentList.Arguments[0].Expression) is null)
            {
                _enabled.Add(-1); // a line chosen at run time
            }
            if (onMenu)
            {
                var line = Constant(el.ArgumentList.Arguments[0].Expression) ?? -1;
                var right = a.Right;
                while (right is AssignmentExpressionSyntax inner)
                {
                    right = inner.Right;
                }
                var values = Resolve(right, ctx.Env, 0, ctx).Select(v => v.Value is int i ? i : -1).Distinct().ToList();
                if (line >= 0 && !ctx.InHandler && Unwrap(right) is IdentifierNameSyntax && _src.Symbol(right) is ILocalSymbol held
                    && fs.Locals.TryGetValue(held, out var heldValues) && heldValues.All(x => x.Value.Value is int))
                {
                    // the line takes each value the local holds here, with the conditions of the path that left it so
                    fs = fs with { Lines = fs.Lines.SetItem(line, [.. heldValues.Select(x => new LineElem((int)x.Value.Value!, x.Guards.AddRange(x.Value.Guards), ++_lineIds))]) };
                }
                else
                {
                    fs = SetLine(fs, ctx, line, line >= 0 && values.Count == 1 ? values[0] : -1);
                }
            }
            return fs;
        }
        if (!ctx.ExitsOnly && target is not null && _catalog.OfMember(target, write: true, Op(a)) is { } use)
        {
            AddAccess(use, a.ToString(), ctx, spot, null);
        }
        return fs;
    }

    private bool IsHidden(ExpressionSyntax e)
    {
        // chained `a = b = OptionState.Enabled` is judged by its last value
        while (e is AssignmentExpressionSyntax inner)
        {
            e = inner.Right;
        }
        return _src.Model(e).GetConstantValue(e) is { HasValue: true, Value: { } v } && Convert.ToInt32(v, CultureInfo.InvariantCulture) == 0;
    }

    private string Op(AssignmentExpressionSyntax a)
    {
        var right = a.Right;
        var value = Constant(right) is int v ? $"0x{v:X2}" : right.ToString();
        return $"{a.OperatorToken.Text} {value}";
    }

    // ---------------------------------------------------------------- following calls

    private enum FollowMode
    {
        Full,
        ExitsOnly,
    }

    private (IMethodSymbol Method, FollowMode Mode)? Followable(InvocationExpressionSyntax inv)
    {
        if (_src.Symbol(inv) is not IMethodSymbol m || Source(m) is null)
        {
            return null;
        }
        return CanFollow(m, null) is { } mode ? (m, mode) : null;
    }

    private FollowMode? CanFollow(IMethodSymbol m, Ctx? ctx)
    {
        var t = m.ContainingType;
        if (t is null)
        {
            return null;
        }
        if (m.MethodKind == MethodKind.LocalFunction)
        {
            return FollowMode.Full;
        }
        var ns = t.ContainingNamespace?.ToDisplayString() ?? "";
        if (DerivesFromCard(t) || ns.StartsWith("Darklands.Cards.Scripts", StringComparison.Ordinal))
        {
            return FollowMode.Full;
        }
        if (SymbolEqualityComparer.Default.Equals(t, _menu) && m.IsStatic)
        {
            return FollowMode.Full;
        }
        if (SymbolEqualityComparer.Default.Equals(t, _context))
        {
            return FollowMode.ExitsOnly;
        }
        return null;
    }

    private static SyntaxNode? Source(IMethodSymbol m)
    {
        var decl = m.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        return decl switch
        {
            MethodDeclarationSyntax md => (SyntaxNode?)md.Body ?? md.ExpressionBody?.Expression,
            LocalFunctionStatementSyntax lf => (SyntaxNode?)lf.Body ?? lf.ExpressionBody?.Expression,
            _ => null,
        };
    }

    private FileState Follow(IMethodSymbol m, SyntaxNode body, ArgumentListSyntax? args, Ctx ctx, FileState fs, FollowMode mode, bool asHandler)
    {
        if (ctx.Depth >= MaxDepth || ctx.Stack.Contains(m.OriginalDefinition))
        {
            return fs;
        }
        var env = new Dictionary<IParameterSymbol, (ExpressionSyntax, Env)>(SymbolEqualityComparer.Default);
        if (args is not null)
        {
            for (var i = 0; i < args.Arguments.Count; i++)
            {
                var a = args.Arguments[i];
                var p = a.NameColon is { } nc
                    ? m.Parameters.FirstOrDefault(x => x.Name == nc.Name.Identifier.Text)
                    : i < m.Parameters.Length ? m.Parameters[i] : m.Parameters.LastOrDefault(x => x.IsParams);
                if (p is not null && !p.IsParams)
                {
                    env[p.OriginalDefinition] = (a.Expression, ctx.Env);
                }
            }
        }
        var decl = m.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        if (decl is not null)
        {
            ctx = WithNotes(decl, ctx);
        }
        var inner = ctx with
        {
            Env = new Env(env, m.MethodKind == MethodKind.LocalFunction ? ctx.Env : null),
            Depth = ctx.Depth + 1,
            ExitsOnly = ctx.ExitsOnly || mode == FollowMode.ExitsOnly,
            ReturnIsExit = ctx.ReturnIsExit && !asHandler && m.ReturnType.SpecialType == SpecialType.System_Int32,
            Stack = ctx.Stack.Add(m.OriginalDefinition),
        };
        if (asHandler)
        {
            inner = inner.With(new Guard("handler", $"when {m.Name} runs", null, false, ctx.Env)) with { InHandler = true };
            WalkBody(body, inner, fs);
            return fs;
        }
        return WalkBody(body, inner, fs);
    }

    // ---------------------------------------------------------------- texts, loads, exits, state

    private FileState Loads(InvocationExpressionSyntax inv, IMethodSymbol m, Ctx ctx, FileState fs, SourceSpot spot)
    {
        var onCard = SymbolEqualityComparer.Default.Equals(m.ContainingType, _card);
        var onScreen = SymbolEqualityComparer.Default.Equals(m.ContainingType, _screen);
        if (onCard && m.Name == "Show")
        {
            var name = _entry.MsgName;
            AddLoad(name, "loads", ctx, spot);
            return fs with { Loaded = ImmutableHashSet.Create(name), Named = null };
        }
        // a picture of its own, or the reload at the end of a battle, loads the named card's texts
        if (onCard && m.Name == "ShowPicture" || onScreen && m.Name is "ShowPicture" or "ReloadAfterBattle")
        {
            // a picture of its own loads the named card's texts (ICardScreen.NameTheCard)
            if (fs.Named is { } named)
            {
                AddLoad(named, "loads", ctx, spot);
                return fs with { Loaded = ImmutableHashSet.Create(named) };
            }
            return fs;
        }
        if (onScreen && m.Name is "Show" or "ShowWithTheLastPicture" or "NameTheCard" && inv.ArgumentList.Arguments.Count > 0)
        {
            var names = Resolve(inv.ArgumentList.Arguments[0].Expression, ctx.Env, 0, ctx)
                .Select(v => v.Value as string ?? $"(computed: {v.Text})").Distinct().ToList();
            if (m.Name == "NameTheCard")
            {
                foreach (var n in names)
                {
                    AddLoad(n, "names", ctx, spot);
                }
                return fs with { Named = names.FirstOrDefault() };
            }
            foreach (var n in names)
            {
                AddLoad(n, "loads", ctx, spot);
            }
            return fs with { Loaded = [.. names], Named = null };
        }
        return fs;
    }

    private void AddLoad(string file, string kind, Ctx ctx, SourceSpot spot)
    {
        var e = new LoadEntry { File = file, Kind = kind, At = spot };
        if (_entry.Loads.Any(l => l.File == file && l.Kind == kind && l.At == spot))
        {
            return;
        }
        _entry.Loads.Add(e);
        Pendings.Add(new Pending(e, e.Guards, ctx.Guards, _ => { }, ctx.Env));
    }

    private void RecordBlockParameter(SyntaxNode call, IMethodSymbol m, Ctx ctx, FileState fs, SourceSpot spot)
    {
        var p = m.Parameters.FirstOrDefault(x => x.Name == "block");
        if (p is null || !(p.Type.SpecialType == SpecialType.System_Int32
            || p.Type is INamedTypeSymbol { ConstructedFrom.SpecialType: SpecialType.System_Nullable_T }))
        {
            return;
        }
        var via = m.Name switch
        {
            "Text" => "text",
            "OptionLines" => "option-lines",
            "Choose" => "choose",
            "Offer" => "menu",
            _ => m.MethodKind == MethodKind.Constructor || m.Name == "Menu" ? "menu" : m.Name,
        };
        var args = call switch
        {
            InvocationExpressionSyntax i => i.ArgumentList,
            BaseObjectCreationExpressionSyntax o => o.ArgumentList,
            _ => null,
        };
        var arg = ArgumentFor(args, m, p);
        if (arg is null)
        {
            if (p.HasExplicitDefaultValue && p.ExplicitDefaultValue is int d)
            {
                AddBlockValue(new RVal(d, d.ToString(CultureInfo.InvariantCulture), []), "(default)", via, ctx, fs, spot);
            }
            return;
        }
        AddBlocks(arg, via, ctx, fs, spot);
    }

    private void AddBlocks(ExpressionSyntax arg, string via, Ctx ctx, FileState fs, SourceSpot spot)
    {
        if (Constant(arg) is null && _src.Model(arg).GetConstantValue(arg) is { HasValue: true, Value: null })
        {
            // a null block: the menu keeps the options block the card before left
            AddBlockValue(new RVal(null, "the options block the card before left", []), arg.ToString(), via, ctx, fs, spot);
            return;
        }
        foreach (var v in Resolve(arg, ctx.Env, 0, ctx))
        {
            AddBlockValue(v, arg.ToString(), via, ctx, fs, spot);
        }
    }

    private void AddBlockValue(RVal v, string expr, string via, Ctx ctx, FileState fs, SourceSpot spot)
    {
        var block = v.Value is int b ? b : (int?)null;
        foreach (var file in fs.Loaded)
        {
            if (_entry.Texts.Any(t => t.Block == block && t.File == file && t.At == spot && t.MenuLine == ctx.MenuLine && t.Via == via
                && SameCall(t, ctx.Env)))
            {
                continue;
            }
            var t = new TextRef
            {
                Block = block,
                Expression = block is null ? v.Text : expr,
                File = file,
                Via = via,
                MenuLine = ctx.MenuLine,
                At = spot,
            };
            _entry.Texts.Add(t);
            Pendings.Add(new Pending(t, t.Guards, ctx.Guards.AddRange(v.Guards), s => t.Verdict = s, ctx.Env));
            _envOf[t] = ctx.Env;
        }
    }

    private void AddExit(RVal v, ExpressionSyntax expr, Ctx ctx)
    {
        if (v.Value is "c.Next")
        {
            return; // the card stays where the menu or the line left it
        }
        var spot = _src.Spot(expr);
        var e = v.Value switch
        {
            int n => new ExitRef { Target = n, Expression = expr.ToString(), MenuLine = ctx.MenuLine, At = spot },
            string s => new ExitRef { Special = s, Expression = expr.ToString(), MenuLine = ctx.MenuLine, At = spot },
            _ => new ExitRef { Special = "computed", Expression = v.Text, MenuLine = ctx.MenuLine, At = spot },
        };
        if (_entry.Exits.Any(x => x.Target == e.Target && x.Special == e.Special && x.At == e.At && x.MenuLine == e.MenuLine && SameCall(x, ctx.Env)))
        {
            return;
        }
        _entry.Exits.Add(e);
        Pendings.Add(new Pending(e, e.Guards, ctx.Guards.AddRange(v.Guards), s => e.Verdict = s, ctx.Env));
        _envOf[e] = ctx.Env;
    }

    private readonly Dictionary<object, Env> _envOf = new(ReferenceEqualityComparer.Instance);

    /// <summary>The same spot reached through the same call (a helper called with other arguments is another path).</summary>
    private bool SameCall(object entry, Env env) => _envOf.TryGetValue(entry, out var e) && ReferenceEquals(e, env);

    private FileState RecordLineState(InvocationExpressionSyntax inv, IMethodSymbol m, Ctx ctx, FileState fs)
    {
        if (!SymbolEqualityComparer.Default.Equals(m.ContainingType, _menu))
        {
            return fs;
        }
        var a0 = inv.ArgumentList.Arguments;
        switch (m.Name)
        {
            case "Enable":
                foreach (var x in a0)
                {
                    fs = SetLine(fs, ctx, Constant(x.Expression) ?? -1, 1);
                }
                break;
            case "Set" when a0.Count > 0:
                var state = Constant(a0[0].Expression) ?? -1;
                foreach (var x in a0.Skip(1))
                {
                    fs = SetLine(fs, ctx, Constant(x.Expression) ?? -1, state);
                }
                break;
            case "HideAll":
            case "Offer":
                for (var k = 0; k < 20; k++)
                {
                    fs = SetLine(fs, ctx, k, 0);
                }
                foreach (var x in m.Name == "Offer" ? a0.Skip(1) : [])
                {
                    fs = SetLine(fs, ctx, Constant(x.Expression) ?? -1, 1);
                }
                break;
            case "Override" when a0.Count == 2:
                fs = SetLine(fs, ctx, Constant(a0[0].Expression) ?? -1, Constant(a0[1].Expression) ?? -1);
                break;
        }
        var args = inv.ArgumentList.Arguments;
        IEnumerable<ExpressionSyntax> lines = m.Name switch
        {
            "Enable" => args.Select(a => a.Expression),
            "Set" when args.Count > 0 && !IsHidden(args[0].Expression) => args.Skip(1).Select(a => a.Expression),
            "Offer" => args.Skip(1).Select(a => a.Expression),
            "Override" when args.Count == 2 && !IsHidden(args[1].Expression) => [args[0].Expression],
            _ => [],
        };
        foreach (var l in lines)
        {
            _enabled.Add(Constant(l) is int k ? k : -1);
        }
        return fs;
    }

    private void RecordInvocationState(InvocationExpressionSyntax inv, IMethodSymbol m, Ctx ctx, SourceSpot spot)
    {
        var args = inv.ArgumentList;
        int? Arg(string name)
        {
            var p = m.Parameters.FirstOrDefault(x => x.Name == name);
            if (p is null)
            {
                return null;
            }
            var a = ArgumentFor(args, m, p);
            if (a is null)
            {
                return p.HasExplicitDefaultValue && p.ExplicitDefaultValue is int d ? d : null;
            }
            var vals = Resolve(a, ctx.Env, 0, ctx).Select(v => v.Value).Distinct().ToList();
            return vals.Count == 1 && vals[0] is int i ? i : null;
        }
        bool Has(string name) => m.Parameters.Any(x => x.Name == name);
        foreach (var use in _catalog.OfInvocation(m, Arg, Has))
        {
            AddAccess(use, inv.ToString(), ctx, spot, inv);
        }
    }

    private void RecordMemberRead(ExpressionSyntax e, Ctx ctx)
    {
        if (ctx.ExitsOnly || e.Parent is AssignmentExpressionSyntax asg && asg.Left == e)
        {
            return;
        }
        if (e is MemberAccessExpressionSyntax || e.Parent is not MemberAccessExpressionSyntax { Name: var nm } || nm != e)
        {
            if (_src.Symbol(e) is IPropertySymbol or IFieldSymbol && _catalog.OfMember(_src.Symbol(e)!, write: false, "") is { } use)
            {
                AddAccess(use, e.ToString(), ctx, _src.Spot(e), e);
            }
        }
    }

    private void AddAccess(StateUse use, string expr, Ctx ctx, SourceSpot spot, ExpressionSyntax? node)
    {
        var labels = ImmutableArray<ExpressionSyntax>.Empty;
        var condition = node is null ? null : ConditionOf(node, out labels);
        var kind = use.Kind == "read" && condition is not null ? "test" : use.Kind;
        if (_entry.Access.Any(x => x.Key == use.Key && x.At == spot && x.Kind == kind && x.Expression == expr && x.MenuLine == ctx.MenuLine))
        {
            return;
        }
        var a = new AccessRef
        {
            Key = use.Key,
            Kind = kind,
            Expression = expr.Length > 160 ? expr[..160] + "…" : expr,
            Detail = condition?.ToString() ?? use.Detail,
            MenuLine = ctx.MenuLine,
            At = spot,
        };
        _entry.Access.Add(a);
        Pendings.Add(new Pending(a, a.Guards, ctx.Guards, _ => { }, ctx.Env));
        if (condition is not null)
        {
            Tests.Add(new PendingTest(a, condition, ctx.Env, labels));
        }
    }

    /// <summary>The condition a read stands in (the if/while/?: test, a switch's value, a comparison), or null when it is not tested.</summary>
    internal static ExpressionSyntax? ConditionOf(SyntaxNode node, out ImmutableArray<ExpressionSyntax> labels)
    {
        labels = default;
        var n = node;
        while (n.Parent is ParenthesizedExpressionSyntax or CastExpressionSyntax or PrefixUnaryExpressionSyntax
            or BinaryExpressionSyntax or CheckedExpressionSyntax or IsPatternExpressionSyntax or MemberBindingExpressionSyntax
            || n.Parent is ConditionalAccessExpressionSyntax ca && ca.WhenNotNull == n)
        {
            n = n.Parent;
        }
        switch (n.Parent)
        {
            case IfStatementSyntax i when i.Condition == n:
            case WhileStatementSyntax w when w.Condition == n:
            case DoStatementSyntax d when d.Condition == n:
            case ConditionalExpressionSyntax c when c.Condition == n:
                return (ExpressionSyntax)n;
            case SwitchStatementSyntax s when s.Expression == n:
                labels = [.. s.Sections.SelectMany(sec => sec.Labels.OfType<CaseSwitchLabelSyntax>().Select(l => l.Value))];
                return (ExpressionSyntax)n;
            case SwitchExpressionSyntax sx when sx.GoverningExpression == n:
                return (ExpressionSyntax)n;
        }
        return n is BinaryExpressionSyntax b && IsComparison(b) || n is IsPatternExpressionSyntax ? (ExpressionSyntax)n : null;
    }

    private static bool IsComparison(BinaryExpressionSyntax b) =>
        b.Kind() is SyntaxKind.EqualsExpression or SyntaxKind.NotEqualsExpression or SyntaxKind.LessThanExpression
            or SyntaxKind.GreaterThanExpression or SyntaxKind.LessThanOrEqualExpression or SyntaxKind.GreaterThanOrEqualExpression
            or SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression;

    private static ExpressionSyntax? ArgumentFor(ArgumentListSyntax? args, IMethodSymbol m, IParameterSymbol p)
    {
        if (args is null)
        {
            return null;
        }
        var index = m.Parameters.IndexOf(p);
        for (var i = 0; i < args.Arguments.Count; i++)
        {
            var a = args.Arguments[i];
            if (a.NameColon is { } nc)
            {
                if (nc.Name.Identifier.Text == p.Name)
                {
                    return a.Expression;
                }
            }
            else if (i == index)
            {
                return a.Expression;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- notes

    private Ctx WithNotes(SyntaxNode node, Ctx ctx)
    {
        // only the card scripts' own notes: the engine's (CardContext, Card, CardMenu) say nothing of one card
        if (!_src.Relative(node.SyntaxTree).StartsWith("src/Darklands.Cards/Scripts/", StringComparison.Ordinal))
        {
            return ctx;
        }
        var notes = CollectNotes(node, Anchor(node), classLevel: false);
        // a DORMANT note on a menu line saying it is never offered marks the line's paths as never taken (other DORMANT
        // notes describe handlers or branches in words the map cannot check: they stay notes)
        foreach (var n in notes.Where(n => n.Kind == "DORMANT" && node is ArgumentSyntax && n.Text.Contains("never", StringComparison.OrdinalIgnoreCase)))
        {
            ctx = ctx.With(new Guard("dormant", "DORMANT: " + n.Text, null, false, ctx.Env));
        }
        return ctx;
    }

    private static string Anchor(SyntaxNode node)
    {
        var text = node.ToString();
        var line = text.Split('\n')[0].Trim();
        return line.Length > 120 ? line[..120] + "…" : line;
    }

    private List<NoteEntry> CollectNotes(SyntaxNode node, string anchor, bool classLevel)
    {
        var found = new List<NoteEntry>();
        var trivia = node.GetLeadingTrivia();
        NoteEntry? current = null;
        foreach (var t in trivia)
        {
            if (!t.IsKind(SyntaxKind.SingleLineCommentTrivia))
            {
                continue;
            }
            var text = t.ToString().TrimStart('/').Trim();
            var kind = NoteKind(text);
            if (kind is not null)
            {
                current = new NoteEntry
                {
                    Kind = kind,
                    Text = text[(text.IndexOf(':') + 1)..].Trim(),
                    At = _src.Spot(node) with { Line = t.GetLocation().GetLineSpan().StartLinePosition.Line + 1 },
                    Annotates = anchor,
                };
                found.Add(current);
            }
            else if (current is not null && t.ToString().StartsWith("//  ", StringComparison.Ordinal))
            {
                var i = found.IndexOf(current);
                current = current with { Text = current.Text + " " + text };
                found[i] = current;
            }
            else
            {
                current = null;
            }
        }
        foreach (var n in found)
        {
            var key = $"{n.At.File}:{n.At.Line}";
            if (_seenNotes.Add(key))
            {
                _entry.Notes.Add(n);
            }
        }
        _ = classLevel;
        // statement-level notes inside a member's body are collected when the walk reaches them
        return found;
    }

    private static string? NoteKind(string text) =>
        text.StartsWith("DORMANT", StringComparison.Ordinal) ? "DORMANT"
        : text.StartsWith("C:", StringComparison.Ordinal) ? "C"
        : text.StartsWith("BUG", StringComparison.Ordinal) ? "BUG"
        : text.StartsWith("DIVERGENCE", StringComparison.Ordinal) ? "DIVERGENCE"
        : text.StartsWith("COVERAGE GAP", StringComparison.Ordinal) ? "COVERAGE GAP"
        : text.StartsWith("UNCERTAIN", StringComparison.Ordinal) ? "UNCERTAIN"
        : null;

    // ---------------------------------------------------------------- resolving values

    private int? Constant(ExpressionSyntax e) =>
        _src.Model(e).GetConstantValue(e) is { HasValue: true, Value: { } v } && v is int or short or byte or sbyte or ushort or long or char
            ? Convert.ToInt32(v, CultureInfo.InvariantCulture)
            : null;

    private IEnumerable<RVal> Resolve(ExpressionSyntax e, Env env, int depth, Ctx ctx)
    {
        // a local the walk knows the values of here: those values, each with the conditions of its path
        var locals = CurrentLocals;
        Resolver.LocalValues = locals.Count == 0 ? null : local => locals.TryGetValue(local, out var held) && held.All(x => x.Value.Value is not null)
            ? held.Select(x => x.Value with { Guards = x.Guards.AddRange(x.Value.Guards) })
            : null;
        try
        {
            return [.. Resolver.Resolve(_src, e, env, depth, ctx.CardType, _entry)];
        }
        finally
        {
            Resolver.LocalValues = null;
        }
    }

    /// <summary>The values the method's locals hold at the point the walk is at (along the path).</summary>
    [ThreadStatic]
    private static ImmutableDictionary<ISymbol, ImmutableList<LocalElem>>? _currentLocals;

    private static ImmutableDictionary<ISymbol, ImmutableList<LocalElem>> CurrentLocals
    {
        get => _currentLocals ?? NoLocals;
        set => _currentLocals = value;
    }

    private static readonly ImmutableDictionary<ISymbol, ImmutableList<LocalElem>> NoLocals =
        ImmutableDictionary.Create<ISymbol, ImmutableList<LocalElem>>(SymbolEqualityComparer.Default);

    private static ExpressionSyntax Unwrap(ExpressionSyntax e) => e is ParenthesizedExpressionSyntax p ? Unwrap(p.Expression) : e;

    /// <summary>The local holds the values of <paramref name="value"/> from here on (on this path); unresolved values make it unknown.</summary>
    private FileState SetLocal(FileState fs, ILocalSymbol local, ExpressionSyntax value, Ctx ctx)
    {
        CurrentLocals = fs.Locals.Remove(local);
        if (!Trackable(local))
        {
            return fs with { Locals = fs.Locals.Remove(local) };
        }
        var values = Resolve(value, ctx.Env, 0, ctx).ToList();
        if (values.Count == 0 || values.Count > 24 || values.Any(v => v.Value is null))
        {
            return fs with { Locals = fs.Locals.Remove(local) };
        }
        // each value holds under the conditions of the path where it is set
        return fs with { Locals = fs.Locals.SetItem(local, [.. values.Select(v => new LocalElem(v, ctx.Guards, ++_lineIds))]) };
    }

    private readonly Dictionary<ISymbol, bool> _trackable = new(SymbolEqualityComparer.Default);

    /// <summary>
    /// A local the walk can follow: set only by plain assignments in its own method's body; not changed inside a lambda or a
    /// local function (a handler runs later, the walk does not carry its changes out), not passed by ref or out, not counted up
    /// or down, not changed in place.
    /// </summary>
    private bool Trackable(ILocalSymbol local)
    {
        if (_trackable.TryGetValue(local, out var known))
        {
            return known;
        }
        var decl = local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        var scope = decl?.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax
            or AnonymousFunctionExpressionSyntax or AccessorDeclarationSyntax);
        var ok = scope is not null;
        if (ok)
        {
            var model = _src.Model(scope!);
            foreach (var id in scope!.DescendantNodes().OfType<IdentifierNameSyntax>())
            {
                if (id.Identifier.Text != local.Name || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(id).Symbol, local))
                {
                    continue;
                }
                var written = id.Parent is AssignmentExpressionSyntax asg && asg.Left == id
                    || id.Parent is PrefixUnaryExpressionSyntax or PostfixUnaryExpressionSyntax
                    || id.Parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 };
                if (!written)
                {
                    continue;
                }
                var inner = id.Ancestors().TakeWhile(x => x != scope).Any(x => x is AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax);
                if (inner || id.Parent is not AssignmentExpressionSyntax || !((AssignmentExpressionSyntax)id.Parent).IsKind(SyntaxKind.SimpleAssignmentExpression))
                {
                    ok = false;
                    break;
                }
            }
        }
        _trackable[local] = ok;
        return ok;
    }

    /// <summary>Card table names by card number, for <see cref="Resolver"/>.</summary>
    internal string? TableName(int number) => _tableNames.GetValueOrDefault(number);
}
