using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Darklands.CardMap;

/// <summary>
/// The values an expression can take on a card's path: constants, both sides of a <c>?:</c>, the arms of a switch, a followed
/// method's arguments, the values a local or a field is given, sums of those; the card's own number and name; the saved and
/// previous cards. What it cannot follow stays an unresolved value holding the expression's text.
/// </summary>
internal static class Resolver
{
    /// <summary>The values the card walk knows a local holds where it is resolved (null: not known; resolved from its assignments).</summary>
    [ThreadStatic]
    public static Func<ILocalSymbol, IEnumerable<RVal>?>? LocalValues;

    private const int MaxDepth = 8;
    private const int MaxValues = 24;

    public static IEnumerable<RVal> Resolve(SourceSet src, ExpressionSyntax e, Env env, int depth, INamedTypeSymbol cardType, CardEntry card)
    {
        var list = Values(src, e, env, depth, cardType, card).Take(MaxValues).ToList();
        // the same value under different conditions is one value with no extra condition (any of them)
        return list.GroupBy(v => v.Value is null ? "?" + v.Text : v.Value.ToString())
            .Select(g => g.Count() == 1 ? g.First() : g.First() with { Guards = [] });
    }

    private static RVal Unresolved(ExpressionSyntax e) => new(null, e.ToString(), []);

    private static IEnumerable<RVal> Values(SourceSet src, ExpressionSyntax e, Env env, int depth, INamedTypeSymbol cardType, CardEntry card)
    {
        if (depth > MaxDepth)
        {
            yield return Unresolved(e);
            yield break;
        }
        var model = src.Model(e);
        var constant = model.GetConstantValue(e);
        if (constant is { HasValue: true, Value: { } cv })
        {
            yield return cv is string s ? new RVal(s, s, []) : IsInteger(cv) ? new RVal(Convert.ToInt32(cv, CultureInfo.InvariantCulture), cv.ToString()!, []) : Unresolved(e);
            yield break;
        }
        IEnumerable<RVal> Again(ExpressionSyntax x, Env en) => Values(src, x, en, depth + 1, cardType, card);
        switch (e)
        {
            case ParenthesizedExpressionSyntax p:
                foreach (var v in Again(p.Expression, env))
                {
                    yield return v;
                }
                yield break;
            case CastExpressionSyntax c:
                foreach (var v in Again(c.Expression, env))
                {
                    yield return v;
                }
                yield break;
            case CheckedExpressionSyntax ch:
                foreach (var v in Again(ch.Expression, env))
                {
                    yield return v;
                }
                yield break;
            case ConditionalExpressionSyntax c:
            {
                var yes = new Guard("cond", c.Condition.ToString(), c.Condition, false, env);
                var no = new Guard("cond", "not (" + c.Condition + ")", c.Condition, true, env);
                foreach (var v in Again(c.WhenTrue, env))
                {
                    yield return v with { Guards = v.Guards.Insert(0, yes) };
                }
                foreach (var v in Again(c.WhenFalse, env))
                {
                    yield return v with { Guards = v.Guards.Insert(0, no) };
                }
                yield break;
            }
            case SwitchExpressionSyntax sw:
                foreach (var arm in sw.Arms)
                {
                    var g = new Guard("case", $"{sw.GoverningExpression} matches {arm.Pattern}", null, false, env);
                    foreach (var v in Again(arm.Expression, env))
                    {
                        yield return v with { Guards = v.Guards.Insert(0, g) };
                    }
                }
                yield break;
            case BinaryExpressionSyntax b when b.Kind() is SyntaxKind.AddExpression or SyntaxKind.SubtractExpression
                or SyntaxKind.MultiplyExpression or SyntaxKind.BitwiseOrExpression or SyntaxKind.BitwiseAndExpression:
            {
                var left = Again(b.Left, env).Take(8).ToList();
                var right = Again(b.Right, env).Take(8).ToList();
                if (left.All(v => v.Value is int) && right.All(v => v.Value is int) && left.Count > 0 && right.Count > 0)
                {
                    foreach (var l in left)
                    {
                        foreach (var r in right)
                        {
                            int x = (int)l.Value!, y = (int)r.Value!;
                            var v = b.Kind() switch
                            {
                                SyntaxKind.AddExpression => x + y,
                                SyntaxKind.SubtractExpression => x - y,
                                SyntaxKind.MultiplyExpression => x * y,
                                SyntaxKind.BitwiseOrExpression => x | y,
                                _ => x & y,
                            };
                            yield return new RVal(v, v.ToString(CultureInfo.InvariantCulture), l.Guards.AddRange(r.Guards));
                        }
                    }
                    yield break;
                }
                if (b.IsKind(SyntaxKind.AddExpression) && left.Any(v => v.Value is string) && right.Any(v => v.Value is string))
                {
                    foreach (var l in left.Where(v => v.Value is string))
                    {
                        foreach (var r in right.Where(v => v.Value is string))
                        {
                            yield return new RVal((string)l.Value! + (string)r.Value!, "", l.Guards.AddRange(r.Guards));
                        }
                    }
                    yield break;
                }
                yield return Unresolved(e);
                yield break;
            }
            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                break;
            case AnonymousFunctionExpressionSyntax lambda:
                // a destination handed over as a lambda (`Walk(c, () => FortressAtNight)`): what it returns
                var bodies = lambda.ExpressionBody is { } eb ? [eb]
                    : lambda.Block?.DescendantNodes().OfType<ReturnStatementSyntax>().Select(r => r.Expression).OfType<ExpressionSyntax>().ToList() ?? [];
                foreach (var body in bodies)
                {
                    foreach (var v in Again(body, env))
                    {
                        yield return v;
                    }
                }
                yield break;
            case InvocationExpressionSyntax run when src.Symbol(run) is IMethodSymbol { Name: "Run", ContainingType.Name: "CardMenu" }:
                yield return new RVal("c.Next", "c.Next", []); // the menu hands back the card's next card
                yield break;
            case InvocationExpressionSyntax call when depth < 8 && src.Symbol(call) is IMethodSymbol { ReturnType.SpecialType: SpecialType.System_Int32 } helper
                && SymbolEqualityComparer.Default.Equals(helper.ContainingType, cardType)
                && helper.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is MethodDeclarationSyntax { Body: { } helperBody } helperDecl:
            {
                // a card's own helper returning a number (ArrivalByBoat.LookAtThePort: the block): each value it returns, under the
                //   conditions of its path (its ifs, and the earlier `if (..) return` it got past), its parameters bound to the call's
                var args = new Dictionary<IParameterSymbol, (ExpressionSyntax Expr, Env Env)>(SymbolEqualityComparer.Default);
                for (var i = 0; i < helper.Parameters.Length && i < call.ArgumentList.Arguments.Count; i++)
                {
                    args[helper.Parameters[i].OriginalDefinition] = (call.ArgumentList.Arguments[i].Expression, env);
                }
                var inner = new Env(args, null);
                foreach (var ret in helperBody.DescendantNodes(n => n is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax))
                    .OfType<ReturnStatementSyntax>().Where(r => r.Expression is not null))
                {
                    var path = Around(ret, helperDecl, inner).AddRange(EarlyExits(ret, helperDecl, inner));
                    foreach (var v in Values(src, ret.Expression!, inner, depth + 1, cardType, card))
                    {
                        yield return v with { Guards = path.AddRange(v.Guards) };
                    }
                }
                yield break;
            }
            case InvocationExpressionSyntax inv when src.Symbol(inv.Expression) is IParameterSymbol or ILocalSymbol:
                // calling a delegate the card was handed: the lambda it is bound to
                foreach (var v in Again(inv.Expression, env))
                {
                    yield return v;
                }
                yield break;
            default:
                yield return Unresolved(e);
                yield break;
        }

        var symbol = src.Symbol(e);
        switch (symbol)
        {
            case IParameterSymbol p:
                // a parameter the method sets again: those values too, under their conditions
                foreach (var v in Reassigned(src, p, e, depth, cardType, card, env))
                {
                    yield return v;
                }
                if (env.TryGet(p.OriginalDefinition, out var arg))
                {
                    foreach (var v in Values(src, arg.Expr, arg.Env, depth + 1, cardType, card))
                    {
                        yield return v;
                    }
                }
                else if (p.HasExplicitDefaultValue && p.ExplicitDefaultValue is { } d && IsInteger(d))
                {
                    yield return new RVal(Convert.ToInt32(d, CultureInfo.InvariantCulture), d.ToString()!, []);
                }
                else
                {
                    yield return Unresolved(e);
                }
                yield break;
            case ILocalSymbol { IsConst: false } local when LocalValues?.Invoke(local) is { } along:
                // the values the walk knows the local holds here (along the path)
                foreach (var v in along)
                {
                    yield return v;
                }
                yield break;
            case ILocalSymbol { IsConst: false } local:
                foreach (var v in Assigned(src, local, e, depth, cardType, card, env))
                {
                    yield return v;
                }
                yield break;
            case IFieldSymbol field:
                foreach (var v in AssignedField(src, field, e, depth, cardType, card))
                {
                    yield return v;
                }
                yield break;
            case IPropertySymbol prop:
                foreach (var v in Property(src, prop, e, card, depth, cardType))
                {
                    yield return v;
                }
                yield break;
            default:
                yield return Unresolved(e);
                yield break;
        }
    }

    private static bool IsInteger(object v) => v is int or short or byte or sbyte or ushort or long or char or uint;

    private static IEnumerable<RVal> Property(SourceSet src, IPropertySymbol prop, ExpressionSyntax e, CardEntry card, int depth, INamedTypeSymbol cardType)
    {
        var owner = prop.ContainingType?.Name ?? "";
        switch (prop.Name)
        {
            case "Name" when owner == "Card":
                yield return new RVal(card.MsgName, card.MsgName, []);
                yield break;
            case "Number" when owner == "Card" || owner == cardType.Name:
                yield return new RVal(card.Number, card.Number.ToString(CultureInfo.InvariantCulture), []);
                yield break;
            case "Next" when owner == "CardContext":
                yield return new RVal("c.Next", "c.Next", []);
                yield break;
            case "SavedCard" or "ReturnCard":
                yield return new RVal("saved card", e.ToString(), []);
                yield break;
            case "SavedCard2":
                yield return new RVal("saved card 2", e.ToString(), []);
                yield break;
            case "PreviousCard" or "CardBefore":
                yield return new RVal("previous card", e.ToString(), []);
                yield break;
        }
        // an expression-bodied property of the card (`int Number => ThisCard`)
        if (prop.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is PropertyDeclarationSyntax { ExpressionBody.Expression: { } body }
            && SymbolEqualityComparer.Default.Equals(prop.ContainingType, cardType))
        {
            foreach (var v in Values(src, body, Env.Empty, depth + 1, cardType, card))
            {
                yield return v;
            }
            yield break;
        }
        yield return Unresolved(e);
    }

    /// <summary>True when the local is set again after its declaration (=, +=, ++, --, ref or out).</summary>
    public static bool IsChanged(SyntaxNode scope, SemanticModel model, ILocalSymbol local)
    {
        bool Is(ExpressionSyntax e) => e is IdentifierNameSyntax && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(e).Symbol, local);
        foreach (var n in scope.DescendantNodes())
        {
            switch (n)
            {
                case AssignmentExpressionSyntax a when Is(a.Left):
                case PostfixUnaryExpressionSyntax pu when Is(pu.Operand):
                case PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression } pr when Is(pr.Operand):
                case ArgumentSyntax { RefKindKeyword.RawKind: (int)SyntaxKind.RefKeyword or (int)SyntaxKind.OutKeyword } arg when Is(arg.Expression):
                    return true;
            }
        }
        return false;
    }

    /// <summary>The if-conditions around a node, up to <paramref name="scope"/>.</summary>
    /// <summary>The early returns a node got past: `if (x) { ...; return; }` with no else before it, in each block up to the scope (not x).</summary>
    private static ImmutableList<Guard> EarlyExits(SyntaxNode node, SyntaxNode scope, Env env)
    {
        var list = ImmutableList<Guard>.Empty;
        SyntaxNode child = node;
        foreach (var a in node.Ancestors())
        {
            if (a is BlockSyntax block)
            {
                foreach (var st in block.Statements)
                {
                    if (st == child || st.SpanStart >= child.SpanStart)
                    {
                        break;
                    }
                    if (st is IfStatementSyntax { Else: null } early && Exits(early.Statement))
                    {
                        list = list.Add(new Guard("cond", "not (" + early.Condition + ")", early.Condition, true, env));
                    }
                }
            }
            if (a == scope)
            {
                break;
            }
            child = a;
        }
        return list;

        static bool Exits(StatementSyntax st) => st switch
        {
            ReturnStatementSyntax or ThrowStatementSyntax => true,
            BlockSyntax b => b.Statements.Count > 0 && Exits(b.Statements[^1]),
            _ => false,
        };
    }

    private static ImmutableList<Guard> Around(SyntaxNode node, SyntaxNode scope, Env env)
    {
        var list = ImmutableList<Guard>.Empty;
        SyntaxNode child = node;
        foreach (var a in node.Ancestors())
        {
            if (a == scope)
            {
                break;
            }
            if (a is IfStatementSyntax i && child != i.Condition)
            {
                var neg = child == i.Else;
                list = list.Insert(0, new Guard("cond", neg ? "not (" + i.Condition + ")" : i.Condition.ToString(), i.Condition, neg, env));
            }
            child = a;
        }
        return list;
    }

    private static IEnumerable<RVal> Reassigned(SourceSet src, IParameterSymbol p, ExpressionSyntax use, int depth, INamedTypeSymbol cardType, CardEntry card, Env env)
    {
        var scope = use.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax);
        if (scope is null)
        {
            yield break;
        }
        var model = src.Model(scope);
        foreach (var a in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (a.IsKind(SyntaxKind.SimpleAssignmentExpression) && a.Left is IdentifierNameSyntax && a.SpanStart < use.SpanStart
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(a.Left).Symbol, p))
            {
                var around = Around(a, scope, env);
                foreach (var v in Values(src, a.Right, env, depth + 1, cardType, card))
                {
                    yield return v with { Guards = around.AddRange(v.Guards) };
                }
            }
        }
    }

    private static IEnumerable<RVal> Assigned(SourceSet src, ILocalSymbol local, ExpressionSyntax use, int depth, INamedTypeSymbol cardType, CardEntry card, Env env)
    {
        var decl = local.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax();
        var scope = decl?.Ancestors().FirstOrDefault(a => a is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax
            or AnonymousFunctionExpressionSyntax or AccessorDeclarationSyntax);
        if (decl is null || scope is null)
        {
            yield return Unresolved(use);
            yield break;
        }
        var sources = new List<SyntaxNode>();
        if (decl is VariableDeclaratorSyntax { Initializer.Value: { } init })
        {
            sources.Add(init);
        }
        var model = src.Model(scope);
        if (scope.DescendantNodes().Any(n => n is PostfixUnaryExpressionSyntax pu && pu.Operand is IdentifierNameSyntax && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(pu.Operand).Symbol, local)
            || n is PrefixUnaryExpressionSyntax pr && pr.Kind() is SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(pr.Operand).Symbol, local)))
        {
            yield return Unresolved(use); // counted up or down: not followed
            yield break;
        }
        foreach (var a in scope.DescendantNodes().OfType<AssignmentExpressionSyntax>())
        {
            if (a.IsKind(SyntaxKind.SimpleAssignmentExpression) && a.Left is IdentifierNameSyntax
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(a.Left).Symbol, local))
            {
                sources.Add(a);
            }
            else if (!a.IsKind(SyntaxKind.SimpleAssignmentExpression) && a.Left is IdentifierNameSyntax
                && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(a.Left).Symbol, local))
            {
                yield return Unresolved(use); // changed in place (+=, |=): not followed
                yield break;
            }
        }
        if (sources.Count == 0)
        {
            yield return Unresolved(use);
            yield break;
        }
        foreach (var s in sources)
        {
            var expr = s is AssignmentExpressionSyntax asg ? asg.Right : (ExpressionSyntax)s;
            var around = s is AssignmentExpressionSyntax ? Around(s, scope, env) : [];
            foreach (var v in Values(src, expr, env, depth + 1, cardType, card))
            {
                yield return v with { Guards = around.AddRange(v.Guards) };
            }
        }
    }

    private static IEnumerable<RVal> AssignedField(SourceSet src, IFieldSymbol field, ExpressionSyntax use, int depth, INamedTypeSymbol cardType, CardEntry card)
    {
        var sources = new List<ExpressionSyntax>();
        foreach (var r in field.DeclaringSyntaxReferences)
        {
            if (r.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: { } init })
            {
                sources.Add(init);
            }
        }
        if (!field.IsReadOnly || !field.IsStatic)
        {
            foreach (var r in field.ContainingType.DeclaringSyntaxReferences)
            {
                var node = r.GetSyntax();
                var model = src.Model(node);
                foreach (var a in node.DescendantNodes().OfType<AssignmentExpressionSyntax>())
                {
                    if (SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(a.Left).Symbol, field))
                    {
                        if (!a.IsKind(SyntaxKind.SimpleAssignmentExpression))
                        {
                            yield return Unresolved(use);
                            yield break;
                        }
                        sources.Add(a.Right);
                    }
                }
            }
        }
        if (sources.Count == 0)
        {
            yield return Unresolved(use);
            yield break;
        }
        foreach (var s in sources)
        {
            foreach (var v in Values(src, s, Env.Empty, depth + 1, cardType, card))
            {
                yield return v with { Guards = ImmutableList<Guard>.Empty };
            }
        }
    }
}
