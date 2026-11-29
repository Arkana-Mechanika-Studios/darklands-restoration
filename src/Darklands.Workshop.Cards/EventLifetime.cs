using System.Globalization;
using System.Text.RegularExpressions;

namespace Darklands.Workshop.Cards;

/// <summary>
/// How long an event, fact or quest lasts once a writer makes it, and what takes it away: read from the writer's call (the event
/// log's <c>Create</c> takes the hours, <c>Renew</c> extends by them, <c>Update</c> makes a new record for 999 hours), and the writes
/// that remove (<c>Remove</c>, <c>Free</c>, <c>ClearFacts</c>). Every event also ends when its time runs out: the expiry pass after
/// each advance of the clock frees it, and a quest's end clears the facts of its group. A study sees from it why a mark stays
/// (a fact made by an update lasts 999 hours unless something clears it).
/// </summary>
public static partial class EventLifetime
{
    /// <summary>Is <paramref name="key"/> an item of the event log (an event, a fact, a quest).</summary>
    public static bool Applies(string key) =>
        key.StartsWith("event.", StringComparison.Ordinal) || key.StartsWith("fact.", StringComparison.Ordinal) || key.StartsWith("quest.", StringComparison.Ordinal);

    /// <summary>How long what <paramref name="writer"/> makes lasts, in words; null when its call does not say (a helper, a removal).</summary>
    public static string? Of(StateSiteRow writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        var detail = writer.Detail;
        if (Clears(writer))
        {
            return null;
        }
        if (Call(detail, "Update") is { } update && update.Count >= 7)
        {
            return "a new record lasts 999 hours (about 41 days); an existing one keeps its end";
        }
        if (Call(detail, "Create") is { } create && create.Count >= 8)
        {
            return Hours(create[7], "lasts");
        }
        if (Call(detail, "Renew") is { } renew && renew.Count >= 8)
        {
            return Hours(renew[7], "extended by") + " (made for that long if there is none)";
        }
        if (Call(detail, "CreateHere") is { } here && here.Count is 2 or 3)
        {
            return Hours(here[^1], "lasts");
        }
        if (Call(detail, "ExtendHere") is { } extend && extend.Count == 2)
        {
            return Hours(extend[1], "extended by");
        }
        return null;
    }

    /// <summary>Does <paramref name="writer"/> take items away (it never makes one).</summary>
    public static bool Clears(StateSiteRow writer) => RemovalCall().IsMatch(writer?.Detail ?? "");

    /// <summary>
    /// The writes that take <paramref name="key"/> away: removals of the item itself, of its group (a fact's <c>fact.N</c>), and
    /// those of its group's quest (a quest that ends or is cleared takes the facts of its group with it).
    /// </summary>
    public static IReadOnlyList<StateSiteRow> ClearedBy(CardDatabase db, string key)
    {
        ArgumentNullException.ThrowIfNull(db);
        var keys = new HashSet<string>(StringComparer.Ordinal) { key };
        var parts = key.Split('.');
        if (parts[0] == "fact" && parts.Length >= 2)
        {
            keys.Add($"fact.{parts[1]}");
            keys.Add($"quest.{parts[1]}");
        }
        return [.. db.Sites.Where(s => s.Role == "writer" && keys.Contains(s.Key) && Clears(s)).DistinctBy(s => (s.At, s.Detail))];
    }

    /// <summary>The general rule, in words, for the state page.</summary>
    public static string Expiry(string key) => key.StartsWith("fact.", StringComparison.Ordinal)
        ? "Ends when its time runs out (the expiry pass after each advance of the clock frees it), or when the quest of its group ends: a quest's end clears its facts."
        : key.StartsWith("quest.", StringComparison.Ordinal)
            ? "Ends when its time runs out: the expiry pass then clears the facts of its group, which removes the quest too."
            : "Ends when its time runs out: the expiry pass after each advance of the clock runs its handler, if it has one, and frees it.";

    private static string Hours(string arg, string verb)
    {
        var a = arg.Trim();
        int? n = a.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex
            : int.TryParse(a, NumberStyles.Integer, CultureInfo.InvariantCulture, out var dec) ? dec
            : a.EndsWith("UntilEndOf1499", StringComparison.Ordinal) ? 9999 : null;
        return n switch
        {
            9999 when verb == "lasts" => "lasts until 23:00 31.12.1499 (the game's \"forever\": it ends when 1500 begins)",
            int h => string.Create(CultureInfo.InvariantCulture, $"{verb} {h} hours") + (h >= 48 ? string.Create(CultureInfo.InvariantCulture, $" (about {h / 24} days)") : ""),
            null => $"{verb} a computed time ({a})",
        };
    }

    // the arguments of the call `.Name(...)` in a writer's text (split at the commas of its own level), or null
    private static List<string>? Call(string detail, string name)
    {
        var m = Regex.Match(detail, $@"\.{name}\(");
        if (!m.Success)
        {
            return null;
        }
        var args = new List<string>();
        var depth = 0;
        var start = m.Index + m.Length;
        for (var i = start; i < detail.Length; i++)
        {
            var ch = detail[i];
            if (ch is '(' or '[' or '{')
            {
                depth++;
            }
            else if (ch is ')' or ']' or '}')
            {
                if (depth == 0)
                {
                    args.Add(detail[start..i]);
                    return args;
                }
                depth--;
            }
            else if (ch == ',' && depth == 0)
            {
                args.Add(detail[start..i]);
                start = i + 1;
            }
        }
        return null;
    }

    [GeneratedRegex(@"(?:\.|\b)(?:Remove|Free|ClearFacts)\(")]
    private static partial Regex RemovalCall();
}
