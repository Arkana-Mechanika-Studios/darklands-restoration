using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Darklands.CardMap;

/// <summary>
/// Evaluates a card's condition with three-valued logic (true, false, unknown) over what the world join knows: the place
/// flags take each value they can hold in play; a read of an event, fact or quest that nothing live writes gives its empty
/// answer (false, 0); a city query no city of the player's data answers gives 0; the Fixed and Restored switches are off
/// in the original. Anything else is unknown.
/// </summary>
internal sealed class Evaluator(WorldJoin join, SourceSet src, Env env)
{
    private readonly HashSet<string> _why = [];
    private int _flag;
    private bool _modes;
    private int _depth;

    /// <summary>The values the locals hold where the condition stands, along the path (the card walk's).</summary>
    public System.Collections.Immutable.ImmutableDictionary<ISymbol, System.Collections.Immutable.ImmutableList<LocalElem>>? Locals { get; init; }

    /// <summary>Why the last evaluation came out as it did (the facts it used).</summary>
    public string Why => string.Join("; ", _why.Order(StringComparer.Ordinal));

    public static bool? Not(bool? b) => b is null ? null : !b.Value;

    /// <summary>The truth of a condition: false when no state the game can reach makes it true.</summary>
    public bool? Truth(ExpressionSyntax cond, bool modes)
    {
        _modes = modes;
        if (!HasFlagAtom(cond, env))
        {
            return AsBool(Eval(cond, env));
        }
        var flagValues = modes ? join.FlagValuesWithModes : join.FlagValues;
        if (flagValues.IsEmpty)
        {
            _why.Add("the place flags can hold any value (" + join.FlagNote + ")");
            return null;
        }
        var results = new HashSet<bool?>();
        foreach (var v in flagValues)
        {
            _flag = v;
            results.Add(AsBool(Eval(cond, env)));
        }
        _why.Add("the place flags can only be " + string.Join(", ", flagValues.Select(v => $"0x{v:X2}")) + " (" + join.FlagNote + ")");
        return results.Count == 1 ? results.First() : null;
    }

    /// <summary>The truth of a condition when the place flags hold <paramref name="flags"/> (null: unknown or no flags in it).</summary>
    public bool? TruthAt(ExpressionSyntax cond, int flags)
    {
        if (!HasFlagAtom(cond, env))
        {
            return null;
        }
        _flag = flags;
        return AsBool(Eval(cond, env));
    }

    /// <summary>The values an expression takes (over the place flags' values), or null when unknown.</summary>
    public List<int>? Values(ExpressionSyntax e)
    {
        if (!HasFlagAtom(e, env))
        {
            return Eval(e, env) is int i ? [i] : null;
        }
        if (join.FlagValues.IsEmpty)
        {
            return null;
        }
        var set = new SortedSet<int>();
        foreach (var v in join.FlagValues)
        {
            _flag = v;
            if (Eval(e, env) is not int i)
            {
                return null;
            }
            set.Add(i);
        }
        _why.Add("the place flags can only be " + string.Join(", ", join.FlagValues.Select(v => $"0x{v:X2}")) + " (" + join.FlagNote + ")");
        return [.. set];
    }

    private static bool? AsBool(object? o) => o is bool b ? b : null;

    private bool HasFlagAtom(ExpressionSyntax e, Env en) =>
        e.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Any(x => FlagAtom(x, en) is not null);

    /// <summary>"query" (the signed byte place query 0x20 returns) or "byte" (Location.Flags), or null.</summary>
    private string? FlagAtom(ExpressionSyntax e, Env en)
    {
        var s = src.Symbol(e);
        if (e is InvocationExpressionSyntax inv && s is IMethodSymbol m && m.Name.Contains("Query", StringComparison.Ordinal)
            && m.Parameters.FirstOrDefault(p => p.Name == "what") is { } what)
        {
            var arg = Arg(inv, m, what);
            if (arg is not null && Eval(arg, en) is int code && code == 0x20)
            {
                return "query";
            }
            return null;
        }
        if (e is MemberAccessExpressionSyntax or IdentifierNameSyntax && s is IPropertySymbol { Name: "Flags" } p
            && p.ContainingType.ToDisplayString() == "Darklands.Core.World.Location")
        {
            return "byte";
        }
        // a local set once from the flags (`var state = c.HereQuery(0x20);`): the flags themselves
        if (e is IdentifierNameSyntax && s is ILocalSymbol local && SingleSource(local) is { } init && ++_atomDepth < 8)
        {
            try
            {
                var inner = init;
                while (inner is ParenthesizedExpressionSyntax or CastExpressionSyntax)
                {
                    inner = inner is ParenthesizedExpressionSyntax pe ? pe.Expression : ((CastExpressionSyntax)inner).Expression;
                }
                return FlagAtom(inner, en);
            }
            finally
            {
                _atomDepth--;
            }
        }
        return null;
    }

    private int _atomDepth;

    private static ExpressionSyntax? Arg(InvocationExpressionSyntax inv, IMethodSymbol m, IParameterSymbol p)
    {
        var i = m.Parameters.IndexOf(p);
        var args = inv.ArgumentList.Arguments;
        for (var k = 0; k < args.Count; k++)
        {
            if (args[k].NameColon?.Name.Identifier.Text == p.Name || args[k].NameColon is null && k == i)
            {
                return args[k].Expression;
            }
        }
        return null;
    }

    private object? Eval(ExpressionSyntax e, Env en)
    {
        if (++_depth > 60)
        {
            _depth--;
            return null;
        }
        try
        {
            return EvalCore(e, en);
        }
        finally
        {
            _depth--;
        }
    }

    private object? EvalCore(ExpressionSyntax e, Env en)
    {
        var model = src.Model(e);
        if (model.GetConstantValue(e) is { HasValue: true, Value: { } c })
        {
            return c switch
            {
                bool b => b,
                int or short or byte or sbyte or ushort or long or char or uint => Convert.ToInt32(c, CultureInfo.InvariantCulture),
                _ => null,
            };
        }
        switch (FlagAtom(e, en))
        {
            case "query":
                return (int)(sbyte)_flag;
            case "byte":
                return _flag;
        }
        switch (e)
        {
            case ParenthesizedExpressionSyntax p:
                return Eval(p.Expression, en);
            case CastExpressionSyntax cast:
            {
                var inner = Eval(cast.Expression, en);
                if (inner is not int i)
                {
                    return inner;
                }
                return model.GetTypeInfo(cast).Type?.SpecialType switch
                {
                    SpecialType.System_SByte => (int)(sbyte)i,
                    SpecialType.System_Byte => (int)(byte)i,
                    SpecialType.System_Int16 => (int)(short)i,
                    SpecialType.System_UInt16 => (int)(ushort)i,
                    _ => i,
                };
            }
            case PrefixUnaryExpressionSyntax u:
            {
                var o = Eval(u.Operand, en);
                return u.Kind() switch
                {
                    SyntaxKind.LogicalNotExpression => o is bool b ? !b : null,
                    SyntaxKind.UnaryMinusExpression => o is int i ? -i : null,
                    SyntaxKind.BitwiseNotExpression => o is int i2 ? ~i2 : null,
                    _ => null,
                };
            }
            case BinaryExpressionSyntax b:
                return Binary(b, en);
            case IsPatternExpressionSyntax ip:
                return Eval(ip.Expression, en) is int v ? Matches(ip.Pattern, v, en) : null;
            case InvocationExpressionSyntax inv:
                return Read(inv);
            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                return Symbol(e, en);
        }
        return null;
    }

    private bool? Matches(PatternSyntax p, int v, Env en) => p switch
    {
        ConstantPatternSyntax cp => Eval(cp.Expression, en) is int c ? c == v : null,
        BinaryPatternSyntax bp when bp.IsKind(SyntaxKind.OrPattern) => Or(Matches(bp.Left, v, en), Matches(bp.Right, v, en)),
        BinaryPatternSyntax bp when bp.IsKind(SyntaxKind.AndPattern) => And(Matches(bp.Left, v, en), Matches(bp.Right, v, en)),
        UnaryPatternSyntax up when up.IsKind(SyntaxKind.NotPattern) => Not(Matches(up.Pattern, v, en)),
        RelationalPatternSyntax rp => Eval(rp.Expression, en) is int r ? rp.OperatorToken.Kind() switch
        {
            SyntaxKind.LessThanToken => v < r,
            SyntaxKind.LessThanEqualsToken => v <= r,
            SyntaxKind.GreaterThanToken => v > r,
            SyntaxKind.GreaterThanEqualsToken => v >= r,
            _ => null,
        } : null,
        ParenthesizedPatternSyntax pp => Matches(pp.Pattern, v, en),
        _ => null,
    };

    private static bool? And(bool? a, bool? b) => a is false || b is false ? false : a is true && b is true ? true : null;

    private static bool? Or(bool? a, bool? b) => a is true || b is true ? true : a is false && b is false ? false : null;

    private object? Binary(BinaryExpressionSyntax b, Env en)
    {
        if (b.IsKind(SyntaxKind.LogicalAndExpression))
        {
            return And(Eval(b.Left, en) as bool?, Eval(b.Right, en) as bool?);
        }
        if (b.IsKind(SyntaxKind.LogicalOrExpression))
        {
            return Or(Eval(b.Left, en) as bool?, Eval(b.Right, en) as bool?);
        }
        var l = Eval(b.Left, en);
        var r = Eval(b.Right, en);
        if (l is bool lb && r is bool rb)
        {
            return b.Kind() switch
            {
                SyntaxKind.EqualsExpression => lb == rb,
                SyntaxKind.NotEqualsExpression => lb != rb,
                SyntaxKind.BitwiseAndExpression => lb & rb,
                SyntaxKind.BitwiseOrExpression => lb | rb,
                SyntaxKind.ExclusiveOrExpression => lb ^ rb,
                _ => null,
            };
        }
        if (l is not int x || r is not int y)
        {
            // false & anything, true | anything
            if (b.IsKind(SyntaxKind.BitwiseAndExpression) && (l is false || r is false))
            {
                return false;
            }
            if (b.IsKind(SyntaxKind.BitwiseAndExpression) && (l is 0 || r is 0))
            {
                return 0;
            }
            return null;
        }
        return b.Kind() switch
        {
            SyntaxKind.EqualsExpression => x == y,
            SyntaxKind.NotEqualsExpression => x != y,
            SyntaxKind.LessThanExpression => x < y,
            SyntaxKind.LessThanOrEqualExpression => x <= y,
            SyntaxKind.GreaterThanExpression => x > y,
            SyntaxKind.GreaterThanOrEqualExpression => x >= y,
            SyntaxKind.BitwiseAndExpression => x & y,
            SyntaxKind.BitwiseOrExpression => x | y,
            SyntaxKind.ExclusiveOrExpression => x ^ y,
            SyntaxKind.AddExpression => x + y,
            SyntaxKind.SubtractExpression => x - y,
            SyntaxKind.MultiplyExpression => x * y,
            SyntaxKind.DivideExpression when y != 0 => x / y,
            SyntaxKind.ModuloExpression when y != 0 => x % y,
            SyntaxKind.LeftShiftExpression => x << y,
            SyntaxKind.RightShiftExpression => x >> y,
            _ => null,
        };
    }

    private object? Symbol(ExpressionSyntax e, Env en)
    {
        switch (src.Symbol(e))
        {
            case IParameterSymbol p when en.TryGet(p.OriginalDefinition, out var arg):
                return Eval(arg.Expr, arg.Env);
            case IParameterSymbol { HasExplicitDefaultValue: true, ExplicitDefaultValue: int d }:
                return d;
            case ILocalSymbol local when Locals is not null && Locals.TryGetValue(local, out var held):
                // the walk knows the local's values here: one value is a constant, several are unknown
                var known = held.Select(x => x.Value.Value).Distinct().ToList();
                if (known.Count == 1 && known[0] is int one)
                {
                    _why.Add($"{local.Name} is always {one} here");
                    return one;
                }
                return null;
            case ILocalSymbol local when SingleSource(local) is { } init:
                return Eval(init, en);
            case IPropertySymbol or IFieldSymbol when IsModeSwitch(src.Symbol(e)!) is { } name:
                if (join.Scenario.On(name))
                {
                    _why.Add($"what if: {name} is on");
                    return true;
                }
                if (_modes)
                {
                    return null;
                }
                _why.Add($"{name} is off in the original");
                return false;
        }
        return null;
    }

    private static string? IsModeSwitch(ISymbol s) =>
        s.ContainingType?.Name == "OriginalBehaviour" && (s.Name.StartsWith("Restore", StringComparison.Ordinal) || s.Name.StartsWith("Fix", StringComparison.Ordinal))
            ? s.Name : null;

    private ExpressionSyntax? SingleSource(ILocalSymbol local)
    {
        if (local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } init } decl)
        {
            return null;
        }
        var scope = decl.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or AnonymousFunctionExpressionSyntax);
        if (scope is null)
        {
            return null;
        }
        var model = src.Model(scope);
        var reassigned = Resolver.IsChanged(scope, model, local);
        return reassigned || decl.Parent?.Parent is ForStatementSyntax ? null : init;
    }

    /// <summary>A read of an event, fact or quest nothing live writes: its empty answer; a city query no city answers: 0.</summary>
    private object? Read(InvocationExpressionSyntax inv)
    {
        if (src.Symbol(inv) is not IMethodSymbol m)
        {
            return null;
        }
        if (m.Name.Contains("Query", StringComparison.Ordinal) && m.Parameters.FirstOrDefault(p => p.Name == "what") is { } what
            && Arg(inv, m, what) is { } wa && Eval(wa, env) is int code && join.Data is { } data && QueryAllZero(join.Catalog.QueryText(code), data) is { } label)
        {
            _why.Add($"no city in the player's data has {label} (place query {code})");
            return 0;
        }
        var catalog = join.Catalog;
        int? ArgValue(string name) =>
            m.Parameters.FirstOrDefault(p => p.Name == name) is { } p && Arg(inv, m, p) is { } a ? Eval(a, env) as int? : null;
        bool Has(string name) => m.Parameters.Any(p => p.Name == name);
        var uses = catalog.OfInvocation(m, ArgValue, Has).ToList();
        if (uses.Count != 1 || uses[0].Kind != "read" || uses[0].Key.Contains('?', StringComparison.Ordinal))
        {
            return null;
        }
        var key = uses[0].Key;
        if (!(key.StartsWith("event.", StringComparison.Ordinal) || key.StartsWith("fact.", StringComparison.Ordinal)
            || key.StartsWith("quest.", StringComparison.Ordinal) || key.StartsWith("quest-resolved.", StringComparison.Ordinal)))
        {
            return null;
        }
        // the hypothesis's own value of a fact (the party's side in the politics season)
        if (join.Scenario.FactValue(key) is int fixedValue && m.Name.Contains("Value", StringComparison.Ordinal))
        {
            _why.Add($"what if: {key} is {fixedValue}");
            return fixedValue;
        }
        var (live, dead, unsure) = join.WritersOf(key, _modes);
        // a fact read with its group alone is written by any fact of the group
        if (live.Count == 0 && key.StartsWith("fact.", StringComparison.Ordinal))
        {
            var group = string.Join('.', key.Split('.').Take(2));
            live = [.. join.Writers.Where(w => w.Site.Live && (_modes || !w.ModeOnly) && w.Site.Kind != "load" && !WorldJoin.Removes(w) && (WorldJoin.KeyOf(w) == group
                || WorldJoin.KeyOf(w).StartsWith(group + ".", StringComparison.Ordinal) && (key.Split('.').Length == 2 || WorldJoin.KeyOf(w) == key)))];
            unsure |= join.Writers.Any(w => w.Site.Live && w.Site.Kind != "load" && !WorldJoin.Removes(w) && (_modes || !w.ModeOnly) && WorldJoin.KeyOf(w).StartsWith(group + ".?", StringComparison.Ordinal));
        }
        if (live.Count > 0 || unsure)
        {
            return null;
        }
        _why.Add(dead.Count > 0
            ? $"{key} is written only by code nothing calls ({string.Join(", ", dead.Select(d => d.Site.Where).Distinct())})"
            : $"nothing writes {key}");
        return m.ReturnType.SpecialType == SpecialType.System_Boolean ? false : 0;
    }

    private static string? QueryAllZero(string queryText, GameData data)
    {
        var m = System.Text.RegularExpressions.Regex.Match(queryText, @"CityContents\.(\w+)");
        if (!m.Success || !Enum.TryParse<Darklands.Core.World.CityContents>(m.Groups[1].Value, out var bit))
        {
            return null;
        }
        return data.Cities.All(c => (c.Contents & (int)bit) == 0) ? $"the building {bit}" : null;
    }
}
