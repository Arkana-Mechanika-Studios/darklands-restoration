using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Darklands.CardMap;

/// <summary>A world-state write found anywhere in src/: where, the operator and its constant (null when computed).</summary>
internal sealed record Writer(StateSite Site, string Op, int? Value, string Project)
{
    /// <summary>Written by a card that only a Fixed or Restored rule lets the party reach: it happens only with that rule on.</summary>
    public bool ModeOnly { get; init; }

    /// <summary>The method (or property, field) that holds the write.</summary>
    public ISymbol? Method { get; init; }

    /// <summary>The if-conditions around the write (condition, negated: in the else branch).</summary>
    public List<(ExpressionSyntax Cond, bool Negated)> Conditions { get; init; } = [];
}

/// <summary>
/// The data join: every writer of every world-state item in src/ (cards, rules, the monthly update, loading), the methods
/// nothing calls, the values the place flags can hold (from the player's DARKLAND.LOC and every live writer), and the judging
/// of the conditions the cards test: a condition is impossible when no value the state can hold makes it true.
/// </summary>
internal sealed class WorldJoin
{
    private readonly SourceSet _src;
    private readonly StateCatalog _catalog;
    private readonly Dictionary<INamedTypeSymbol, int> _cardOfType;
    private readonly HashSet<ISymbol> _dead = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<ISymbol, List<ISymbol>> _callers = new(SymbolEqualityComparer.Default);

    public WorldJoin(SourceSet src, StateCatalog catalog, Dictionary<INamedTypeSymbol, int> cardOfType, GameData? data)
    {
        _src = src;
        _catalog = catalog;
        _cardOfType = cardOfType;
        Data = data;
        FindCallers();
        FindDead();
        FindWriters();
        FlagValues = ComputeFlagValues(out var flagNote, modes: false);
        FlagNote = flagNote;
        FlagValuesWithModes = ComputeFlagValues(out _, modes: true);
        _baseWriters = [.. Writers];
    }

    private readonly List<Writer> _baseWriters;

    /// <summary>The hypothesis the join judges under (<see cref="Scenario.None"/>: the original's play).</summary>
    public Scenario Scenario { get; private set; } = Scenario.None;

    /// <summary>Back to the writers as found, under <paramref name="scenario"/> (a new judging round of the same sources).</summary>
    public void Reset(Scenario scenario)
    {
        Scenario = scenario;
        Writers.Clear();
        Writers.AddRange(_baseWriters);
        FlagValues = ComputeFlagValues(out var note, modes: false);
        FlagNote = note;
        FlagValuesWithModes = ComputeFlagValues(out _, modes: true);
    }

    // a writer the hypothesis adds (the politics season's set-up)
    private static readonly Writer HypothesisWriter = new(new StateSite { Where = "the hypothesis (what if)", Kind = "write", Live = true }, "=", null, "");

    public GameData? Data { get; }

    public StateCatalog Catalog => _catalog;

    public List<Writer> Writers { get; } = [];

    /// <summary>Reads in the rules (Core, Simulation): who else looks at the state.</summary>
    public List<(string Key, StateSite Site)> RuleReaders { get; } = [];

    /// <summary>The values the flag byte of a place can hold in play (an empty set: any value).</summary>
    public ImmutableSortedSet<int> FlagValues { get; private set; }

    public string FlagNote { get; private set; }

    /// <summary>The values the flag byte can hold with the Fixed and Restored rules on (their cards' writes too).</summary>
    public ImmutableSortedSet<int> FlagValuesWithModes { get; private set; }

    /// <summary>
    /// The cards only a Fixed or Restored rule lets the party reach: their writes happen only with that rule on. True when this
    /// changed a writer.
    /// </summary>
    public bool SetModeOnlyCards(IReadOnlySet<int> cards)
    {
        var changed = false;
        for (var i = 0; i < Writers.Count; i++)
        {
            var w = Writers[i];
            if (w.Site.Card is not int n)
            {
                continue; // the rules' writers are judged by their calling cards (JudgeWritersByCallers)
            }
            var mode = cards.Contains(n);
            if (w.ModeOnly != mode)
            {
                Writers[i] = w with { ModeOnly = mode };
                changed = true;
            }
        }
        if (changed)
        {
            FlagValues = ComputeFlagValues(out var note, modes: false);
            FlagNote = note;
            FlagValuesWithModes = ComputeFlagValues(out _, modes: true);
        }
        return changed;
    }

    /// <summary>The cards nothing can enter: their writes do not happen in play. True when this changed a writer.</summary>
    public bool DropWritersOf(IReadOnlySet<int> cards)
    {
        var changed = false;
        for (var i = 0; i < Writers.Count; i++)
        {
            var w = Writers[i];
            if (w.Site.Live && w.Site.Card is int n && cards.Contains(n))
            {
                Writers[i] = w with { Site = w.Site with { Live = false } };
                changed = true;
            }
        }
        if (changed)
        {
            FlagValues = ComputeFlagValues(out var note, modes: false);
            FlagNote = note;
            FlagValuesWithModes = ComputeFlagValues(out _, modes: true);
        }
        return changed;
    }

    /// <summary>
    /// Numbers of cards some code outside the card scripts names as a card (a way in), with where; Switch when the code names it
    /// only behind a Fixed or Restored rule (inside `if (rule)`, or after `if (!rule) return ...;`).
    /// </summary>
    public List<(int Card, string Where, string? Switch)> CodeEntries { get; } = [];

    public bool IsDead(ISymbol method) => _dead.Contains(method.OriginalDefinition);

    public List<DeadMethod> DeadMethods() =>
        [.. _dead.Where(m => m is IMethodSymbol or IFieldSymbol && m.DeclaringSyntaxReferences.Length > 0)
            .Select(m => new DeadMethod(Display(m), _src.Spot(m.DeclaringSyntaxReferences[0].GetSyntax()),
                [.. _callers.GetValueOrDefault(m, []).Select(Display).Distinct()]))
            .OrderBy(d => d.Name, StringComparer.Ordinal)];

    public static string Display(ISymbol s) =>
        s.ContainingType is { } t ? $"{t.ToDisplayString()}.{s.Name}" : s.ToDisplayString();

    // ---------------------------------------------------------------- callers and uncalled methods

    // A call made under `case SomeHandler.X:` (an enum named ...Handler: EventExpiry's switch on the expiry handler) runs only when
    // a handler X was installed: its caller is the enum value, live only if live code names that value.
    private void FindCallers()
    {
        foreach (var tree in _src.Trees)
        {
            var model = _src.Model(tree.GetRoot());
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                if (node is not (IdentifierNameSyntax or GenericNameSyntax))
                {
                    continue;
                }
                var info = model.GetSymbolInfo(node);
                var target = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                ISymbol key;
                if (target is IMethodSymbol m && m.MethodKind is not MethodKind.LocalFunction)
                {
                    key = m.OriginalDefinition;
                }
                else if (target is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } ef && ef.ContainingType.Name.EndsWith("Handler", StringComparison.Ordinal)
                    && node.Ancestors().OfType<CaseSwitchLabelSyntax>().FirstOrDefault() is null)
                {
                    key = ef;
                }
                else
                {
                    continue;
                }
                var callers = HandlerCases(node, model) is { Count: > 0 } cases && key is IMethodSymbol ? cases : [Container(node, model)];
                foreach (var caller in callers.OfType<ISymbol>())
                {
                    if (!_callers.TryGetValue(key, out var list))
                    {
                        _callers[key] = list = [];
                    }
                    if (!SymbolEqualityComparer.Default.Equals(caller, key))
                    {
                        list.Add(caller);
                    }
                }
            }
        }
    }

    private static List<ISymbol?> HandlerCases(SyntaxNode node, SemanticModel model)
    {
        var section = node.Ancestors().OfType<SwitchSectionSyntax>().FirstOrDefault();
        if (section is null)
        {
            return [];
        }
        return [.. section.Labels.OfType<CaseSwitchLabelSyntax>()
            .Select(l => model.GetSymbolInfo(l.Value).Symbol)
            .Where(sym => sym is IFieldSymbol { ContainingType.TypeKind: TypeKind.Enum } f && f.ContainingType.Name.EndsWith("Handler", StringComparison.Ordinal))];
    }

    private static ISymbol? Container(SyntaxNode node, SemanticModel model)
    {
        foreach (var a in node.Ancestors())
        {
            switch (a)
            {
                case MethodDeclarationSyntax or ConstructorDeclarationSyntax or OperatorDeclarationSyntax
                    or ConversionOperatorDeclarationSyntax or DestructorDeclarationSyntax:
                case PropertyDeclarationSyntax or IndexerDeclarationSyntax or EventDeclarationSyntax:
                    return model.GetDeclaredSymbol(a)?.OriginalDefinition;
                case FieldDeclarationSyntax f:
                    return f.Declaration.Variables.FirstOrDefault() is { } v ? model.GetDeclaredSymbol(v) : null;
                case BaseTypeDeclarationSyntax t:
                    return model.GetDeclaredSymbol(t);
                case GlobalStatementSyntax:
                    // a program's top-level statements: their synthesized entry point
                    return model.GetEnclosingSymbol(node.SpanStart);
            }
        }
        return null;
    }

    // live = reachable from the roots (every member that is not an ordinary method nothing overrides: properties, constructors,
    // overrides, interface members, Main); an uncalled method is a candidate nothing live reaches (cycles included)
    private void FindDead()
    {
        var candidates = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var tree in _src.Trees)
        {
            var model = _src.Model(tree.GetRoot());
            foreach (var md in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(md) is { } m && IsCandidate(m))
                {
                    candidates.Add(m);
                }
            }
        }
        foreach (var key in _callers.Keys.Where(k => k is IFieldSymbol))
        {
            candidates.Add(key);
        }
        var callees = new Dictionary<ISymbol, List<ISymbol>>(SymbolEqualityComparer.Default);
        foreach (var (callee, callers) in _callers)
        {
            foreach (var c in callers)
            {
                if (!callees.TryGetValue(c, out var list))
                {
                    callees[c] = list = [];
                }
                list.Add(callee);
            }
        }
        var live = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<ISymbol>();
        foreach (var c in callees.Keys.Where(k => !candidates.Contains(k)))
        {
            if (live.Add(c))
            {
                queue.Enqueue(c);
            }
        }
        while (queue.Count > 0)
        {
            foreach (var next in callees.GetValueOrDefault(queue.Dequeue(), []))
            {
                if (live.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }
        foreach (var c in candidates.Where(c => !live.Contains(c)))
        {
            _dead.Add(c);
        }
    }

    private static bool IsCandidate(IMethodSymbol m) =>
        m.MethodKind == MethodKind.Ordinary && !m.IsOverride && !m.IsVirtual && !m.IsAbstract && m.Name != "Main"
        && !m.ExplicitInterfaceImplementations.Any() && !ImplementsInterface(m) && !m.GetAttributes().Any()
        && !m.IsPartialDefinition && m.PartialImplementationPart is null && m.PartialDefinitionPart is null;

    private static bool ImplementsInterface(IMethodSymbol m) =>
        m.ContainingType.AllInterfaces.SelectMany(i => i.GetMembers().OfType<IMethodSymbol>())
            .Any(im => SymbolEqualityComparer.Default.Equals(m.ContainingType.FindImplementationForInterfaceMember(im), m));

    // ---------------------------------------------------------------- writers

    private void FindWriters()
    {
        foreach (var tree in _src.Trees)
        {
            var project = _src.Project(tree);
            // not play: the developers' tools and console, the Workshop, and a scenario's own setting of the world (GameScenario:
            //   the Cards page's "Play this card" sets any place's flags, which would make every value of them possible)
            if (project is "Darklands.CardMap" or "" or "Darklands.DevConsole" or "Darklands.DevTools" or "Darklands.Workshop"
                or "Darklands.Workshop.Text" or "Darklands.Workshop.Cards" || tree.FilePath.EndsWith("GameScenario.cs", StringComparison.Ordinal))
            {
                continue;
            }
            var model = _src.Model(tree.GetRoot());
            foreach (var node in tree.GetRoot().DescendantNodes())
            {
                switch (node)
                {
                    case InvocationExpressionSyntax inv when model.GetSymbolInfo(inv).Symbol is IMethodSymbol m:
                        Invocation(inv, m, model, project);
                        break;
                    case AssignmentExpressionSyntax a when model.GetSymbolInfo(a.Left).Symbol is { } target:
                        Assignment(a, target, model, project);
                        break;
                    case PostfixUnaryExpressionSyntax pu when IsIncrement(pu) && model.GetSymbolInfo(pu.Operand).Symbol is { } t1:
                        AddWrite(_catalog.OfMember(t1, true, pu.ToString()), pu, "?", null, project, model);
                        break;
                    case MemberAccessExpressionSyntax or IdentifierNameSyntax when project is "Darklands.Core" or "Darklands.Simulation" || SharedCardHelper(node, model, project):
                        if (node is IdentifierNameSyntax && node.Parent is MemberAccessExpressionSyntax pm && pm.Name == node)
                        {
                            break;
                        }
                        if (node.Parent is AssignmentExpressionSyntax pa && pa.Left == node)
                        {
                            break;
                        }
                        if (model.GetSymbolInfo(node).Symbol is IPropertySymbol or IFieldSymbol && _catalog.OfMember(model.GetSymbolInfo(node).Symbol!, false, "") is { } r)
                        {
                            // a read through a member access is seen at the whole access (s.Locations[i].Flags)
                            var read = node.Parent is MemberAccessExpressionSyntax whole && whole.Name == node ? whole : node;
                            RuleReaders.Add((r.Key, RuleRead(read, model)));
                            LocalTests(r.Key, read, model);
                        }
                        break;
                }
                CodeEntry(node, model, project);
            }
        }
    }

    private static bool IsIncrement(SyntaxNode n) => n.Kind() is SyntaxKind.PostIncrementExpression or SyntaxKind.PostDecrementExpression;

    private void Invocation(InvocationExpressionSyntax inv, IMethodSymbol m, SemanticModel model, string project)
    {
        var container = Container(inv, model) as IMethodSymbol;
        ExpressionSyntax? ArgExpr(string name)
        {
            var p = m.Parameters.FirstOrDefault(x => x.Name == name);
            if (p is null)
            {
                return null;
            }
            var index = m.Parameters.IndexOf(p);
            var args = inv.ArgumentList.Arguments;
            for (var i = 0; i < args.Count; i++)
            {
                if (args[i].NameColon?.Name.Identifier.Text == name || args[i].NameColon is null && i == index)
                {
                    return args[i].Expression;
                }
            }
            return null;
        }
        var passThrough = false;
        // a key argument that is `x ? A : B` of two constants: one write for each (pick says which side)
        var pick = new Dictionary<string, bool>();
        int? Arg(string name)
        {
            var e = ArgExpr(name);
            while (e is ParenthesizedExpressionSyntax pe)
            {
                e = pe.Expression;
            }
            if (e is ConditionalExpressionSyntax ce && model.GetConstantValue(ce.WhenTrue) is { HasValue: true, Value: int t }
                && model.GetConstantValue(ce.WhenFalse) is { HasValue: true, Value: int f })
            {
                return pick.GetValueOrDefault(name) ? t : f;
            }
            if (e is null)
            {
                var p = m.Parameters.FirstOrDefault(x => x.Name == name);
                return p is { HasExplicitDefaultValue: true, ExplicitDefaultValue: int d } ? d : null;
            }
            if (model.GetConstantValue(e) is { HasValue: true, Value: { } v } && v is int or short or byte or sbyte or ushort)
            {
                return Convert.ToInt32(v, CultureInfo.InvariantCulture);
            }
            if (model.GetSymbolInfo(e).Symbol is IParameterSymbol ps && container is not null
                && SymbolEqualityComparer.Default.Equals(ps.ContainingSymbol, container))
            {
                passThrough = true; // a wrapper handing its own parameter on: its callers are the writers
            }
            return null;
        }
        bool Has(string name) => m.Parameters.Any(x => x.Name == name);
        var uses = _catalog.OfInvocation(m, Arg, Has).ToList();
        foreach (var name in new[] { "kind", "tag", "type" })
        {
            if (ArgExpr(name) is ConditionalExpressionSyntax)
            {
                pick[name] = true;
                uses.AddRange(_catalog.OfInvocation(m, Arg, Has));
                pick[name] = false;
            }
        }
        // a card's own helper handing its parameter on (RememberQuarry(c, type) => Create(.., type, ..)): each call of it in its class
        //   is the write, with the value it passes
        if (passThrough && container is not null && uses.Any(u => u.Kind == "write"))
        {
            WrapperWrites(m, container, ArgExpr, Arg, Has, project, model);
        }
        foreach (var use in uses.Distinct())
        {
            if (passThrough)
            {
                continue;
            }
            if (use.Kind == "write" && use.Key == StateCatalog.PlaceFlags)
            {
                AddWrite(use, inv, "|=", Arg("value"), project, model);
            }
            else if (use.Kind == "write")
            {
                AddWrite(use, inv, use.Detail, null, project, model);
            }
            else if (project is "Darklands.Core" or "Darklands.Simulation")
            {
                RuleReaders.Add((use.Key, RuleRead(inv, model)));
                LocalTests(use.Key, inv, model);
            }
        }
    }

    // a helper of the Cards project the card scripts share (TextVariables: the lord's title reads the uprising flag): not a card
    //   script, not the card context or the card base (whose reads the scripts' own walk records)
    private bool SharedCardHelper(SyntaxNode node, SemanticModel model, string project)
    {
        if (project != "Darklands.Cards" || node.Ancestors().OfType<BaseTypeDeclarationSyntax>().LastOrDefault() is not { } type
            || model.GetDeclaredSymbol(type) is not INamedTypeSymbol t)
        {
            return false;
        }
        return !_cardOfType.ContainsKey(t) && t.Name is not ("CardContext" or "Card" or "CardMenu")
            && t.ContainingNamespace?.ToDisplayString() != "Darklands.Cards.Scripts";
    }

    private void WrapperWrites(IMethodSymbol m, IMethodSymbol wrapper, Func<string, ExpressionSyntax?> argExpr, Func<string, int?> arg,
        Func<string, bool> has, string project, SemanticModel model)
    {
        foreach (var r in wrapper.ContainingType.DeclaringSyntaxReferences)
        {
            foreach (var call in r.GetSyntax().DescendantNodes().OfType<InvocationExpressionSyntax>())
            {
                var callModel = _src.Model(call);
                if (!SymbolEqualityComparer.Default.Equals(callModel.GetSymbolInfo(call).Symbol?.OriginalDefinition, wrapper.OriginalDefinition))
                {
                    continue;
                }
                int? Passed(string name)
                {
                    if (argExpr(name) is IdentifierNameSyntax id && model.GetSymbolInfo(id).Symbol is IParameterSymbol ps
                        && SymbolEqualityComparer.Default.Equals(ps.ContainingSymbol, wrapper))
                    {
                        var index = wrapper.Parameters.IndexOf(ps);
                        var given = call.ArgumentList.Arguments.FirstOrDefault(x => x.NameColon?.Name.Identifier.Text == ps.Name)
                            ?? (index < call.ArgumentList.Arguments.Count ? call.ArgumentList.Arguments[index] : null);
                        return given is not null && callModel.GetConstantValue(given.Expression) is { HasValue: true, Value: int v } ? v : null;
                    }
                    return arg(name);
                }
                // only what a call passes as a constant (a computed value stays unrecorded, as before: it would cover every key)
                foreach (var use in _catalog.OfInvocation(m, Passed, has).Where(u => u.Kind == "write" && !u.Key.Contains('?', StringComparison.Ordinal)).Distinct())
                {
                    AddWrite(use, call, use.Detail, null, project, callModel);
                }
            }
        }
    }

    private void Assignment(AssignmentExpressionSyntax a, ISymbol target, SemanticModel model, string project)
    {
        var use = _catalog.OfMember(target, true, "");
        if (use is null)
        {
            return;
        }
        // a setter handing its own parameter on (LocationRules.Set): its callers are the writers
        if (Container(a, model) is IMethodSymbol container && a.Right.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
                .Any(i => model.GetSymbolInfo(i).Symbol is IParameterSymbol ps && SymbolEqualityComparer.Default.Equals(ps.ContainingSymbol, container))
            && _catalog.OfInvocation(container, _ => null, n => container.Parameters.Any(p => p.Name == n)).Any(u => u.Kind == "write" && (u.Key == use.Key || u.Key.EndsWith('?'))))
        {
            return;
        }
        int? value = model.GetConstantValue(a.Right) is { HasValue: true, Value: { } v } && v is int or short or byte or sbyte or ushort
            ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : null;
        AddWrite(use, a, a.OperatorToken.Text, value, project, model);
    }

    private void AddWrite(StateUse? use, SyntaxNode node, string op, int? value, string project, SemanticModel model)
    {
        if (use is null)
        {
            return;
        }
        var kind = project is "Darklands.Persistence" or "Darklands.Content" ? "load" : "write";
        Writers.Add(new Writer(Site(node, model, kind, node.ToString()) with { Verdict = use.Key }, op, value, project)
        {
            Conditions = Enclosing(node),
            Method = Container(node, model),
        });
    }

    private static List<(ExpressionSyntax, bool)> Enclosing(SyntaxNode node)
    {
        var list = new List<(ExpressionSyntax, bool)>();
        SyntaxNode child = node;
        foreach (var a in node.Ancestors())
        {
            if (a is MemberDeclarationSyntax or AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)
            {
                break;
            }
            if (a is IfStatementSyntax i && child != i.Condition)
            {
                list.Add((i.Condition, child == i.Else));
            }
            child = a;
        }
        return list;
    }

    /// <summary>
    /// A read in the rules kept in a local (`var kind = Query(s, loc, 32);`): each condition of the method that tests the local is a
    /// test of the state (`if (kind == 1)`).
    /// </summary>
    private void LocalTests(string key, SyntaxNode read, SemanticModel model)
    {
        var node = read;
        while (node.Parent is CastExpressionSyntax or ParenthesizedExpressionSyntax)
        {
            node = node.Parent;
        }
        if (node.Parent is not EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax decl } || model.GetDeclaredSymbol(decl) is not ILocalSymbol local)
        {
            return;
        }
        var scope = decl.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AccessorDeclarationSyntax);
        if (scope is null || Resolver.IsChanged(scope, model, local))
        {
            return;
        }
        var seen = new HashSet<SyntaxNode>();
        foreach (var id in scope.DescendantNodes().OfType<IdentifierNameSyntax>().Where(i => i.Identifier.Text == local.Name))
        {
            if (!SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(id).Symbol, local) || CardScanner.ConditionOf(id, out _) is not { } cond || !seen.Add(cond))
            {
                continue;
            }
            _ruleTests.Add((Writers.Count, RuleReaders.Count, cond));
            RuleReaders.Add((key, Site(id, model, "test", cond.ToString())));
        }
    }

    /// <summary>A read in the rules: a test with its condition (judged once the flag values are known) when it stands in one.</summary>
    private StateSite RuleRead(SyntaxNode node, SemanticModel model)
    {
        if (CardScanner.ConditionOf(node, out _) is { } cond)
        {
            _ruleTests.Add((Writers.Count, RuleReaders.Count, cond));
            return Site(node, model, "test", cond.ToString());
        }
        return Site(node, model, "read", node.ToString());
    }

    private readonly List<(int Unused, int Index, ExpressionSyntax Cond)> _ruleTests = [];

    /// <summary>Judges the rules' tests (after the flag values are final).</summary>
    public void JudgeRuleTests()
    {
        foreach (var (_, index, cond) in _ruleTests)
        {
            var (key, site) = RuleReaders[index];
            var r = new Evaluator(this, _src, Env.Empty).Truth(cond, modes: false);
            RuleReaders[index] = (key, site with { Verdict = r switch { false => "never true", true => "always true", _ => "can be true" } });
        }
    }

    /// <summary>For each bit of the place flags: who can set it (live writers, with their location), as text.</summary>
    public List<string> FlagBits()
    {
        var list = new List<string>();
        var writers = Writers.Where(w => KeyOf(w) == StateCatalog.PlaceFlags && w.Site.Kind == "write").ToList();
        for (var bit = 0; bit < 8; bit++)
        {
            var mask = 1 << bit;
            var setters = writers.Where(w => w.Value is int v && (v & mask) != 0 && w.Op is "|=" or "=").ToList();
            string Name(Writer w) => w.Site.Card is int n ? $"card 0x{n:X2} ({w.Site.Where.Split('.').Reverse().Skip(1).FirstOrDefault()})" : w.Site.Where;
            var live = setters.Where(w => w.Site.Live && !w.ModeOnly).Select(Name).Distinct().ToList();
            var modes = setters.Where(w => w.Site.Live && w.ModeOnly).Select(Name).Distinct().ToList();
            var dead = setters.Where(w => !w.Site.Live).Select(w => w.Site.Where).Distinct().ToList();
            list.Add($"0x{mask:X2}: " + (live.Count > 0 ? "set by " + string.Join(", ", live)
                    + (modes.Count > 0 ? $"; with a Fixed or Restored rule also by {string.Join(", ", modes)}" : "")
                : modes.Count > 0 ? "set only with a Fixed or Restored rule, by " + string.Join(", ", modes)
                : "no live writer sets it")
                + (dead.Count > 0 ? $" (also by code that never runs: {string.Join(", ", dead)})" : ""));
        }
        return list;
    }

    private StateSite Site(SyntaxNode node, SemanticModel model, string kind, string detail)
    {
        var container = Container(node, model);
        var type = node.Ancestors().OfType<ClassDeclarationSyntax>().LastOrDefault() is { } cls ? model.GetDeclaredSymbol(cls) : null;
        int? card = type is not null && _cardOfType.TryGetValue(type, out var n) ? n : null;
        var live = container is not IMethodSymbol cm || !IsDead(cm);
        return new StateSite
        {
            Where = container is null ? _src.Relative(node.SyntaxTree) : Display(container),
            Card = card,
            Kind = kind,
            Detail = detail.Length > 160 ? detail[..160] + "…" : detail,
            At = _src.Spot(node),
            Live = live,
        };
    }

    /// <summary>The key a writer writes (kept in its site's Verdict slot while collecting).</summary>
    public static string KeyOf(Writer w) => w.Site.Verdict;

    private void CodeEntry(SyntaxNode node, SemanticModel model, string project)
    {
        if (project is "Darklands.Cards" or "Darklands.CardMap" or "Darklands.Workshop" or "Darklands.Workshop.Text" or "Darklands.DevConsole"
            or "Darklands.DevTools")
        {
            return;
        }
        // a named card number (NewGame.FirstCard, CitadelBattlefield.OuterExitCard)
        if (node is VariableDeclaratorSyntax vd && vd.Identifier.Text.Contains("Card", StringComparison.Ordinal)
            && vd.Initializer is { } vi && model.GetConstantValue(vi.Value) is { HasValue: true, Value: int cv })
        {
            CodeEntries.Add((cv, $"{vd.Identifier.Text} ({_src.Relative(vd.SyntaxTree)}:{_src.Spot(vd).Line})", BehindModeSwitch(vd, model)));
        }
        // an encounter table (OverlandTravel.TerrainEncounter, RoadBand): the card numbers it returns
        if (node is MethodDeclarationSyntax md && md.ReturnType.ToString() == "int"
            && (md.Identifier.Text.Contains("Encounter", StringComparison.Ordinal) || md.Identifier.Text.Contains("Band", StringComparison.Ordinal)
                || md.Identifier.Text.EndsWith("Card", StringComparison.Ordinal)))
        {
            var results = md.DescendantNodes().OfType<ReturnStatementSyntax>().Select(r => r.Expression)
                .Append(md.ExpressionBody?.Expression).OfType<ExpressionSyntax>();
            foreach (var r in results.SelectMany(Leaves))
            {
                if (model.GetConstantValue(r) is { HasValue: true, Value: int v0 })
                {
                    CodeEntries.Add((v0, $"{md.Identifier.Text} ({_src.Relative(md.SyntaxTree)}:{_src.Spot(r).Line})", BehindModeSwitch(r, model)));
                }
            }
        }
        if (node is AssignmentExpressionSyntax a && a.IsKind(SyntaxKind.SimpleAssignmentExpression)
            && model.GetSymbolInfo(a.Left).Symbol is IPropertySymbol or IFieldSymbol
            && model.GetSymbolInfo(a.Left).Symbol!.Name is "Next" or "ArrivalCard" or "EncounterCard" or "SavedCard" or "CardNumber" or "Card"
            && model.GetConstantValue(a.Right) is { HasValue: true, Value: int v })
        {
            CodeEntries.Add((v, $"{_src.Relative(a.SyntaxTree)}:{_src.Spot(a).Line}", BehindModeSwitch(a, model)));
        }
        if (node is ArgumentSyntax arg && model.GetConstantValue(arg.Expression) is { HasValue: true, Value: int av }
            && arg.Parent?.Parent is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax
            && model.GetSymbolInfo(arg.Parent.Parent).Symbol is IMethodSymbol cm)
        {
            var args = ((ArgumentListSyntax)arg.Parent).Arguments;
            var i = args.IndexOf(arg);
            var p = arg.NameColon is { } nc ? cm.Parameters.FirstOrDefault(x => x.Name == nc.Name.Identifier.Text)
                : i < cm.Parameters.Length ? cm.Parameters[i] : null;
            if (p is not null && (p.Name.Contains("card", StringComparison.OrdinalIgnoreCase) || p.Name.Contains("door", StringComparison.OrdinalIgnoreCase)))
            {
                CodeEntries.Add((av, $"{_src.Relative(arg.SyntaxTree)}:{_src.Spot(arg).Line}", BehindModeSwitch(arg, model)));
            }
        }
    }

    // a Fixed or Restored rule's switch (OriginalBehaviour.Restore* / Fix*)
    private static bool IsModeSwitch(ExpressionSyntax e, SemanticModel model) =>
        model.GetSymbolInfo(e).Symbol is { } s && s.ContainingType?.Name == "OriginalBehaviour"
        && (s.Name.StartsWith("Restore", StringComparison.Ordinal) || s.Name.StartsWith("Fix", StringComparison.Ordinal));

    /// <summary>The Fixed or Restored rule <paramref name="node"/> is reached only with (inside `if (rule)`, or after `if (!rule) return/throw`), or null.</summary>
    internal static string? BehindModeSwitch(SyntaxNode node, SemanticModel model)
    {
        foreach (var i in node.Ancestors().OfType<IfStatementSyntax>())
        {
            if (i.Statement.Span.Contains(node.Span) && IsModeSwitch(i.Condition, model))
            {
                return model.GetSymbolInfo(i.Condition).Symbol!.Name;
            }
        }
        foreach (var block in node.Ancestors().OfType<BlockSyntax>())
        {
            foreach (var st in block.Statements)
            {
                if (st.Span.Contains(node.Span) || st.SpanStart > node.SpanStart)
                {
                    break;
                }
                if (st is IfStatementSyntax { Else: null, Condition: PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } not } early
                    && IsModeSwitch(not.Operand, model) && Exits(early.Statement))
                {
                    return model.GetSymbolInfo(not.Operand).Symbol!.Name;
                }
            }
            if (block.Parent is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax)
            {
                break;
            }
        }
        return null;

        static bool Exits(StatementSyntax s) => s switch
        {
            ReturnStatementSyntax or ThrowStatementSyntax => true,
            BlockSyntax b => b.Statements.LastOrDefault() is ReturnStatementSyntax or ThrowStatementSyntax,
            _ => false,
        };
    }

    private static IEnumerable<ExpressionSyntax> Leaves(ExpressionSyntax e) => e switch
    {
        ParenthesizedExpressionSyntax p => Leaves(p.Expression),
        ConditionalExpressionSyntax c => Leaves(c.WhenTrue).Concat(Leaves(c.WhenFalse)),
        SwitchExpressionSyntax s => s.Arms.SelectMany(a => Leaves(a.Expression)),
        _ => [e],
    };

    // ---------------------------------------------------------------- the place flags' values

    private ImmutableSortedSet<int> ComputeFlagValues(out string note, bool modes)
    {
        var values = new HashSet<int>();
        if (Data is not null)
        {
            foreach (var f in Data.LocationFlags)
            {
                values.Add(f & 0xFF);
            }
            note = $"start values from DARKLAND.LOC: {string.Join(", ", values.Order().Select(v => $"0x{v:X2}"))}";
        }
        else
        {
            values.Add(0);
            note = "no game folder: start value assumed 0";
        }
        var ops = Writers.Where(w => KeyOf(w) == StateCatalog.PlaceFlags && w.Site.Kind == "write" && w.Site.Live && (modes || !w.ModeOnly)).ToList();
        var unknown = ops.Where(w => w.Value is null && w.Op is not ("|=" or "&=" or "^=" or "=") || w.Value is null).ToList();
        if (unknown.Count > 0)
        {
            note += $"; computed writes at {string.Join(", ", unknown.Select(u => $"{u.Site.At.File}:{u.Site.At.Line}"))}: any value";
            return [];
        }
        bool grew;
        do
        {
            grew = false;
            foreach (var v in values.ToList())
            {
                foreach (var w in ops)
                {
                    if (w.Conditions.Any(c => new Evaluator(this, _src, Env.Empty).TruthAt(c.Cond, v) is bool b && b == c.Negated))
                    {
                        continue; // the write's own condition rules it out for this value
                    }
                    var x = w.Op switch
                    {
                        "|=" => v | w.Value!.Value,
                        "&=" => v & w.Value!.Value,
                        "^=" => v ^ w.Value!.Value,
                        _ => w.Value!.Value,
                    } & 0xFF;
                    grew |= values.Add(x);
                }
            }
        }
        while (grew);
        // the hypothesis: the place's flags are exactly one value (every test of them judged on that value alone)
        if (Scenario.ExactFlags is int exact)
        {
            note += $"; what if: the place's flags are exactly 0x{exact & 0xFF:X2}";
            return [exact & 0xFF];
        }
        // the hypothesis: the place can also have its bits (on every value it can reach)
        if (Scenario.FlagBits != 0)
        {
            values.UnionWith([.. values.Select(v => (v | Scenario.FlagBits) & 0xFF)]);
            note += $"; what if: the place can also have 0x{Scenario.FlagBits:X2}";
        }
        note += $"; live writers: {string.Join(", ", ops.Select(w => $"{w.Site.Where} {w.Op} 0x{w.Value:X2}").Distinct())}";
        return [.. values];
    }

    // ---------------------------------------------------------------- judging conditions

    /// <summary>The live writers of a key, and whether some writer of its family has a computed key (so absence is not proven).</summary>
    public (List<Writer> Live, List<Writer> Dead, bool Unsure) WritersOf(string key, bool modes = false)
    {
        var all = Writers.Where(w => KeyOf(w) == key && w.Site.Kind != "load" && (modes || !w.ModeOnly) && !Removes(w)).ToList();
        if (Scenario.Writes(key))
        {
            all.Add(HypothesisWriter);
        }
        var family = key.Split('.')[0];
        var unsure = Writers.Any(w => w.Site.Live && w.Site.Kind != "load" && !Removes(w) && (modes || !w.ModeOnly) && KeyOf(w).StartsWith(family + ".", StringComparison.Ordinal)
            && KeyOf(w).Contains('?', StringComparison.Ordinal) && Covers(KeyOf(w), key));
        return ([.. all.Where(w => w.Site.Live)], [.. all.Where(w => !w.Site.Live)], unsure);
    }

    /// <summary>A write that only takes events, facts or quests away (ClearFacts, Remove, Free): it never makes one exist.</summary>
    public static bool Removes(Writer w)
    {
        lock (RemovalCache)
        {
            if (!RemovalCache.TryGetValue(w.Site.Detail, out var removes))
            {
                removes = RemovalCall.IsMatch(w.Site.Detail);
                RemovalCache[w.Site.Detail] = removes;
            }
            return removes;
        }
    }

    private static readonly System.Text.RegularExpressions.Regex RemovalCall = new(@"\.(Clear|Remove|Free)\w*\(", System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly Dictionary<string, bool> RemovalCache = new(StringComparer.Ordinal);

    /// <summary>
    /// The cards a method is reached from, when only card scripts reach it (through the card context's wrappers); null when
    /// some other code (the game loop, the monthly update, a handler table) reaches it too.
    /// </summary>
    public HashSet<int>? CallingCards(ISymbol? method)
    {
        if (method is null)
        {
            return null;
        }
        if (_callingCards.TryGetValue(method, out var known))
        {
            return known;
        }
        var found = FindCallingCards(method);
        _callingCards[method] = found;
        return found;
    }

    // the call graph does not change between hypotheses: each method's calling cards once
    private readonly Dictionary<ISymbol, HashSet<int>?> _callingCards = new(SymbolEqualityComparer.Default);

    private HashSet<int>? FindCallingCards(ISymbol method)
    {
        var cards = new HashSet<int>();
        var seen = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        var queue = new Queue<ISymbol>([method]);
        while (queue.TryDequeue(out var m))
        {
            if (seen.Count > 400)
            {
                return null;
            }
            if (!seen.Add(m))
            {
                continue;
            }
            var type = m.ContainingType;
            while (type?.ContainingType is { } outer)
            {
                type = outer;
            }
            if (type is not null && _cardOfType.TryGetValue(type, out var card))
            {
                cards.Add(card);
                continue;
            }
            if (!_callers.TryGetValue(m.OriginalDefinition, out var callers) || callers.Count == 0)
            {
                return null; // a root that is not a card
            }
            foreach (var c in callers)
            {
                queue.Enqueue(c);
            }
        }
        return cards;
    }

    /// <summary>
    /// The rules' writers that only card scripts reach count as those cards do: left out when no calling card has a traced way
    /// in (<paramref name="unreached"/>: closed, or only a lead), only with a Fixed or Restored rule when the calling cards are
    /// reached only so. True when this changed a writer.
    /// </summary>
    public bool JudgeWritersByCallers(IReadOnlySet<int> unreached, IReadOnlySet<int> modeOnly)
    {
        var changed = false;
        for (var i = 0; i < Writers.Count; i++)
        {
            var w = Writers[i];
            // the rules only (a card's own code, or a base class the cards share, counts as its cards do)
            if (w.Site.Card is not null || w.Project is not ("Darklands.Core" or "Darklands.Simulation") || !w.Site.Live || w.Site.Kind != "write"
                || CallingCards(w.Method) is not { Count: > 0 } cards)
            {
                continue;
            }
            if (cards.All(unreached.Contains))
            {
                Writers[i] = w with { Site = w.Site with { Live = false } };
                changed = true;
            }
            else if (!w.ModeOnly && cards.All(c => unreached.Contains(c) || modeOnly.Contains(c)))
            {
                Writers[i] = w with { ModeOnly = true };
                changed = true;
            }
        }
        if (changed)
        {
            FlagValues = ComputeFlagValues(out var note, modes: false);
            FlagNote = note;
            FlagValuesWithModes = ComputeFlagValues(out _, modes: true);
        }
        return changed;
    }

    private static bool Covers(string unknownKey, string key)
    {
        var a = unknownKey.Split('.');
        var b = key.Split('.');
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++)
        {
            if (a[i] != "?" && a[i] != b[i])
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Judges one condition on a path: possible, impossible (with why), mode-only, dormant.</summary>
    public (string Verdict, string Why) Judge(Guard g)
    {
        switch (g.Kind)
        {
            case "dormant":
                return (Verdicts.Dormant, g.Text);
            case "menu" when g.Line is { } states && !(g.HandlerLines?.Contains(g.LineIndex) ?? false) && !(g.HandlerLines?.Contains(-1) ?? false):
            {
                // the line can be chosen when some path leaves it enabled (or unknown) and nothing on that path is impossible
                var open = states.Where(x => x.Value is 1 or -1).ToList();
                if (open.Count == 0)
                {
                    return (Verdicts.Impossible, $"line {g.LineIndex} is hidden or only shown whenever the menu runs");
                }
                var best = Verdicts.Impossible;
                var why = new List<string>();
                foreach (var x in open)
                {
                    var worst = Verdicts.Possible;
                    foreach (var inner in x.Guards)
                    {
                        var (v, w) = Judge(inner);
                        if (v != Verdicts.Possible)
                        {
                            why.Add($"{inner.Text}: {w}");
                            worst = v == Verdicts.ModeOnly && worst == Verdicts.Possible ? Verdicts.ModeOnly : v == Verdicts.ModeOnly ? worst : Verdicts.Impossible;
                        }
                    }
                    if (worst == Verdicts.Possible)
                    {
                        return (Verdicts.Possible, "");
                    }
                    if (worst == Verdicts.ModeOnly)
                    {
                        best = Verdicts.ModeOnly;
                    }
                }
                return (best, $"line {g.LineIndex} is enabled only where " + string.Join("; ", why.Distinct().Take(3)));
            }
            case "cond" when g.Cond is not null:
            {
                var eval = new Evaluator(this, _src, g.Env) { Locals = g.Locals };
                var r = eval.Truth(g.Cond, modes: false);
                if (g.Negated)
                {
                    r = Evaluator.Not(r);
                }
                if (r is false)
                {
                    var withModes = eval.Truth(g.Cond, modes: true);
                    if (g.Negated)
                    {
                        withModes = Evaluator.Not(withModes);
                    }
                    return withModes is false ? (Verdicts.Impossible, eval.Why) : (Verdicts.ModeOnly, "needs a Fixed or Restored rule: " + eval.Why);
                }
                return (Verdicts.Possible, r is true ? "always true" : "");
            }
            case "case" when g.Cond is not null && !g.Labels.IsDefaultOrEmpty:
            {
                var eval = new Evaluator(this, _src, g.Env) { Locals = g.Locals };
                var values = eval.Values(g.Cond);
                if (values is null)
                {
                    return (Verdicts.Possible, "");
                }
                var labels = g.Labels.Select(l => _src.Model(l).GetConstantValue(l)).Where(c => c.HasValue && c.Value is int)
                    .Select(c => (int)c.Value!).ToHashSet();
                var hit = g.Negated ? values.Any(v => !labels.Contains(v)) : values.Any(labels.Contains);
                return hit ? (Verdicts.Possible, "") : (Verdicts.Impossible, $"{g.Cond} can only be {string.Join(", ", values.Select(v => StateCatalog.Hex(v)))}: {eval.Why}");
            }
            default:
                return (Verdicts.Possible, "");
        }
    }

    /// <summary>Whether a tested condition can be true, never true or always true.</summary>
    public (string Verdict, string Why) JudgeTest(PendingTest t)
    {
        var eval = new Evaluator(this, _src, t.Env);
        if (!t.Labels.IsDefaultOrEmpty)
        {
            var values = eval.Values(t.Condition);
            if (values is null)
            {
                return ("can be true", "");
            }
            var labels = t.Labels.Select(l => _src.Model(l).GetConstantValue(l)).Where(c => c.HasValue && c.Value is int).Select(c => (int)c.Value!).ToList();
            var reached = labels.Where(values.Contains).ToList();
            return ("switch", $"values {string.Join(", ", values.Select(StateCatalog.Hex))}; cases reached: {string.Join(", ", reached.Select(StateCatalog.Hex))}; never: {string.Join(", ", labels.Except(reached).Select(StateCatalog.Hex))}");
        }
        var r = eval.Truth(t.Condition, modes: false);
        if (r is false && new Evaluator(this, _src, Env.Empty).Truth(t.Condition, modes: true) is not false)
        {
            return ("restored only", "true only with a Fixed or Restored rule: " + eval.Why);
        }
        return r switch
        {
            false => ("never true", eval.Why),
            true => ("always true", eval.Why),
            _ => ("can be true", eval.Why),
        };
    }
}

/// <summary>The player's data the joins read: each place's flag byte and arrival and encounter cards, each city's buildings and shops.</summary>
public sealed record GameData(
    string Folder,
    IReadOnlyList<int> LocationFlags,
    IReadOnlyList<(int Location, string Name, int Arrival, int Encounter)> Places,
    IReadOnlyList<(int City, string Name, int Contents, IReadOnlyDictionary<string, int> Shops, int Size)> Cities);
