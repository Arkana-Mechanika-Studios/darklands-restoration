using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Darklands.CardMap;

/// <summary>One use of a world-state item: its key, read or write, and what is written (operator and value) or asked.</summary>
internal sealed record StateUse(string Key, string Kind, string Detail);

/// <summary>
/// Which calls and member accesses read or write world state, and under which key: place flags and place queries,
/// timed events, facts and quests, party skills and attributes, date and time, the banks' standings, the saved card.
/// Keys are made from the constant arguments (a place query's code, an event's kind, a fact's or quest's tag).
/// </summary>
internal sealed class StateCatalog
{
    public const string PlaceFlags = "place.flags";
    public const string Standing = "place.standing";
    public const string Time = "time";

    private readonly Dictionary<int, string> _queryText = [];
    private readonly int? _factKind;
    private readonly int? _questKind;
    private readonly int? _resolvedQuestKind;
    private readonly Dictionary<int, string> _skills = [];
    private readonly INamedTypeSymbol? _location;
    private readonly INamedTypeSymbol? _gameState;
    private readonly INamedTypeSymbol? _eventLog;
    private readonly INamedTypeSymbol? _context;

    public StateCatalog(SourceSet src)
    {
        _location = src.Type("Darklands.Core.World.Location");
        _gameState = src.Type("Darklands.Core.GameState");
        _eventLog = src.Type("Darklands.Core.Events.EventLog");
        _context = src.Type("Darklands.Cards.CardContext");
        if (src.Type("Darklands.Core.Events.EventKinds") is { } kinds)
        {
            int? Kind(string name) => kinds.GetMembers(name).OfType<IFieldSymbol>().FirstOrDefault() is { HasConstantValue: true } f
                ? Convert.ToInt32(f.ConstantValue, CultureInfo.InvariantCulture) : null;
            _factKind = Kind("LocationFact");
            _questKind = Kind("Quest");
            _resolvedQuestKind = Kind("ResolvedQuest");
        }
        if (src.Type("Darklands.Core.Characters.Skill") is { TypeKind: TypeKind.Enum } skill)
        {
            foreach (var f in skill.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
            {
                _skills.TryAdd(Convert.ToInt32(f.ConstantValue, CultureInfo.InvariantCulture), f.Name);
            }
        }
        ReadQueryCodes(src);
    }

    /// <summary>What place query <paramref name="code"/> returns, in the code's words (LocationRules.Query's switch).</summary>
    public string QueryText(int code) => _queryText.TryGetValue(code, out var t) ? t : "";

    /// <summary>The item a place query reads: place.flags for code 32, the standing for 0 and 1, else place.q&lt;code&gt;.</summary>
    public static string QueryKey(int code) => code switch
    {
        32 => PlaceFlags,
        0 or 1 => Standing,
        _ => $"place.q{code}",
    };

    /// <summary>A readable label for a key.</summary>
    public string Label(string key)
    {
        if (key == PlaceFlags)
        {
            return "place flags (place query 0x20; bit 1 preparing for war, bit 2 besieged, 0x80 revolt)";
        }
        if (key == Standing)
        {
            return "the place's standing with the party (place queries 0 and 1)";
        }
        if (key.StartsWith("place.q", StringComparison.Ordinal) && int.TryParse(key[7..], out var q))
        {
            return $"place query {q} (0x{q:X2}): {QueryText(q)}";
        }
        return key;
    }

    /// <summary>The category shown in the viewer: place, city data, event, fact, quest, party, time, bank, card.</summary>
    public static string Category(string key) => key switch
    {
        PlaceFlags or Standing => "place",
        _ when key.StartsWith("place.q", StringComparison.Ordinal) => QueryCategory(key),
        _ when key.StartsWith("place.", StringComparison.Ordinal) => "place",
        _ => key.Split('.')[0],
    };

    private static string QueryCategory(string key) =>
        int.TryParse(key[7..], out var q) && (q is >= 2 and <= 11 or >= 15 and <= 31 or 34 or 40 or 41) ? "city data" : "place";

    /// <summary>The state uses of a call: <paramref name="arg"/> gives the constant value of an argument (null when not constant).</summary>
    public IEnumerable<StateUse> OfInvocation(IMethodSymbol m, Func<string, int?> arg, Func<string, bool> hasArg)
    {
        var name = m.Name;
        var type = m.ContainingType;
        string N(string p) => arg(p) is { } v ? Hex(v) : "?";

        if (hasArg("what") && hasArg("value") && (name.Contains("Set", StringComparison.Ordinal) || name.Contains("Assign", StringComparison.Ordinal)))
        {
            // place-assign: code 32 ORs the value into the flags, the others store it
            yield return arg("what") is { } code ? new(QueryKey(code), "write", code == 32 ? $"|= {N("value")}" : $"= {N("value")}")
                : new("place.q?", "write", "assign with a computed code");
            yield break;
        }
        if (hasArg("what") && name.Contains("Query", StringComparison.Ordinal))
        {
            if (arg("what") is { } code)
            {
                yield return new(QueryKey(code), "read", $"query {code} (0x{code:X2})");
            }
            else
            {
                yield return new("place.q?", "read", "query with a computed code");
            }
            yield break;
        }
        if (name is "Hostile" or "Reputation" or "ReputationHere" && IsContext(type))
        {
            yield return new(Standing, "read", name);
            yield break;
        }
        if (name is "AdjustReputation" or "SetReputation")
        {
            yield return new(Standing, "write", name);
            yield break;
        }
        var isEvents = SymbolEqualityComparer.Default.Equals(type, _eventLog)
            || IsContext(type) && (name.Contains("Event", StringComparison.Ordinal) || name.Contains("Fact", StringComparison.Ordinal)
                || name.Contains("Quest", StringComparison.Ordinal));
        if (isEvents && (hasArg("kind") || hasArg("tag")))
        {
            var write = IsEventWrite(name);
            var kind = arg("kind");
            string key;
            if (name.Contains("ResolvedQuest", StringComparison.Ordinal) || kind is { } k1 && k1 == _resolvedQuestKind)
            {
                key = $"quest-resolved.{N("tag")}";
            }
            else if (name.Contains("Quest", StringComparison.Ordinal) || kind is { } k2 && k2 == _questKind)
            {
                key = $"quest.{N("tag")}";
            }
            else if (name.Contains("Fact", StringComparison.Ordinal) || kind is { } k3 && k3 == _factKind)
            {
                key = hasArg("type") && arg("type") is { } t ? $"fact.{N("tag")}.{Hex(t)}" : $"fact.{N("tag")}";
                if (write && name.StartsWith("Clear", StringComparison.Ordinal))
                {
                    key = $"fact.{N("tag")}";
                }
            }
            else if (hasArg("kind"))
            {
                key = $"event.{N("kind")}";
            }
            else
            {
                yield break;
            }
            yield return new(key, write ? "write" : "read", name);
            yield break;
        }
        if (hasArg("skill") && name.Contains("Skill", StringComparison.Ordinal))
        {
            var skill = arg("skill") is { } s ? _skills.GetValueOrDefault(s, Hex(s)) : "?";
            var write = name.StartsWith("Practice", StringComparison.Ordinal) || name.StartsWith("Add", StringComparison.Ordinal)
                || name.StartsWith("Set", StringComparison.Ordinal);
            yield return new($"skill.{skill}", write ? "write" : "read", name);
            yield break;
        }
        if (hasArg("attribute") && name.Contains("Attribute", StringComparison.Ordinal) && IsContext(type))
        {
            var write = name.StartsWith("Add", StringComparison.Ordinal) || name.StartsWith("Set", StringComparison.Ordinal)
                || name.StartsWith("Raise", StringComparison.Ordinal);
            yield return new($"attribute.{N("attribute")}", write ? "write" : "read", name);
            yield break;
        }
        if (IsContext(type) && name is "PassHours" or "WaitUntilHour")
        {
            yield return new(Time, "write", name);
            yield break;
        }
        if (IsContext(type) && name is "HoursUntil")
        {
            yield return new(Time, "read", name);
        }
    }

    /// <summary>The state use of a property or field read (null when it is not world state).</summary>
    public StateUse? OfMember(ISymbol s, bool write, string op)
    {
        var type = s.ContainingType;
        var kind = write ? "write" : "read";
        if (SymbolEqualityComparer.Default.Equals(type, _location))
        {
            return s.Name switch
            {
                "Flags" => new(PlaceFlags, kind, op),
                "Reputation" => new(Standing, kind, op),
                "ArrivalCard" or "EncounterCard" => new("place.arrival-card", kind, $"{s.Name} {op}".Trim()),
                "Index" or "Name" or "X" or "Y" or "Size" or "IsCity" or "Position" or "OriginalRecord" or "CacheHandle" => null,
                _ => new($"place.{s.Name}", kind, op),
            };
        }
        if (SymbolEqualityComparer.Default.Equals(type, _gameState))
        {
            return s.Name switch
            {
                "Date" => new(Time, kind, op),
                "SavedCard" or "SavedCard2" => new($"card.{s.Name}", kind, op),
                "HanseStanding" or "FuggerStanding" or "MediciStanding" => new($"bank.{s.Name.Replace("Standing", "", StringComparison.Ordinal)}", kind, op),
                _ => null,
            };
        }
        if (IsContext(type))
        {
            return s.Name switch
            {
                "IsDaylight" => new(Time, "read", "IsDaylight"),
                "SavedCard" => new("card.SavedCard", kind, op),
                "ReturnCard" => new("card.SavedCard", "read", "ReturnCard"),
                "StandingSeen" => write ? null : new(Standing, "read", "StandingSeen"),
                _ => null,
            };
        }
        return null;
    }

    private bool IsContext(INamedTypeSymbol? t) => SymbolEqualityComparer.Default.Equals(t, _context);

    private static bool IsEventWrite(string name) =>
        name.StartsWith("Create", StringComparison.Ordinal) || name.StartsWith("Renew", StringComparison.Ordinal)
        || name.StartsWith("Update", StringComparison.Ordinal) || name.StartsWith("Extend", StringComparison.Ordinal)
        || name.StartsWith("Free", StringComparison.Ordinal) || name.StartsWith("Remove", StringComparison.Ordinal)
        || name.StartsWith("Clear", StringComparison.Ordinal) || name.StartsWith("Put", StringComparison.Ordinal)
        || name.StartsWith("Start", StringComparison.Ordinal) && name != "Started"
        || name.StartsWith("Finish", StringComparison.Ordinal) || name.StartsWith("Resolve", StringComparison.Ordinal)
        || name.StartsWith("Set", StringComparison.Ordinal) || name is "EventHere" or "ExtendEventHere";

    public static string Hex(int v) => v is >= 0 and < 10 ? v.ToString(CultureInfo.InvariantCulture) : v < 0 ? v.ToString(CultureInfo.InvariantCulture) : $"0x{v:X2}";

    // the arms of LocationRules.Query's switch: code -> what it returns
    private void ReadQueryCodes(SourceSet src)
    {
        if (src.Type("Darklands.Core.Rules.LocationRules") is not { } rules)
        {
            return;
        }
        var query = rules.GetMembers("Query").OfType<IMethodSymbol>().FirstOrDefault(m => m.Parameters.Length == 3);
        if (query?.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax() is not MethodDeclarationSyntax decl)
        {
            return;
        }
        var model = src.Model(decl);
        foreach (var arm in decl.DescendantNodes().OfType<SwitchExpressionArmSyntax>())
        {
            foreach (var c in Constants(arm.Pattern, model))
            {
                _queryText.TryAdd(c, arm.Expression.ToString());
            }
        }
    }

    private static IEnumerable<int> Constants(PatternSyntax p, SemanticModel model)
    {
        switch (p)
        {
            case ConstantPatternSyntax cp when model.GetConstantValue(cp.Expression) is { HasValue: true, Value: { } v }:
                yield return Convert.ToInt32(v, CultureInfo.InvariantCulture);
                break;
            case BinaryPatternSyntax bp when bp.IsKind(SyntaxKind.OrPattern):
                foreach (var c in Constants(bp.Left, model).Concat(Constants(bp.Right, model)))
                {
                    yield return c;
                }
                break;
        }
    }
}
