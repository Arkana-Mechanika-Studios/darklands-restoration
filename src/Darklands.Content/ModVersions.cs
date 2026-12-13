using System.Globalization;

namespace Darklands.Content;

/// <summary>
/// A semantic version (mod spec §3.1, §10): <c>major.minor.patch</c>, optionally <c>-pre.release</c> (and <c>+build</c>, which is
/// ignored). A pre-release comes before its release (<c>1.3.0-beta.1 &lt; 1.3.0</c>); pre-release parts compare as numbers when
/// both are numbers, else as text (semver.org §11). A missing minor or patch is 0 ("1.3" is 1.3.0), so spec-0 mods' versions such
/// as "1.3" still compare.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public sealed record SemanticVersion(int Major, int Minor, int Patch, string PreRelease) : IComparable<SemanticVersion>
{
    /// <summary>Reads a version; null when it is not one.</summary>
    public static SemanticVersion? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var core = text.Trim();
        var plus = core.IndexOf('+', StringComparison.Ordinal);
        if (plus >= 0)
        {
            core = core[..plus];
        }
        var pre = "";
        var dash = core.IndexOf('-', StringComparison.Ordinal);
        if (dash >= 0)
        {
            pre = core[(dash + 1)..];
            core = core[..dash];
            if (pre.Length == 0 || pre.Split('.').Any(p => p.Length == 0 || !p.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')))
            {
                return null;
            }
        }
        var parts = core.Split('.');
        if (parts.Length is < 1 or > 3)
        {
            return null;
        }
        var numbers = new int[3];
        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0 || !parts[i].All(char.IsAsciiDigit)
                || !int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return null;
            }
        }
        return new SemanticVersion(numbers[0], numbers[1], numbers[2], pre);
    }

    public int CompareTo(SemanticVersion? other)
    {
        if (other is null)
        {
            return 1;
        }
        var order = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        if (order != 0)
        {
            return order;
        }
        // a release comes after its pre-releases
        if (PreRelease.Length == 0 || other.PreRelease.Length == 0)
        {
            return (PreRelease.Length == 0).CompareTo(other.PreRelease.Length == 0);
        }
        var mine = PreRelease.Split('.');
        var theirs = other.PreRelease.Split('.');
        for (var i = 0; i < Math.Min(mine.Length, theirs.Length); i++)
        {
            var a = int.TryParse(mine[i], NumberStyles.None, CultureInfo.InvariantCulture, out var na);
            var b = int.TryParse(theirs[i], NumberStyles.None, CultureInfo.InvariantCulture, out var nb);
            var part = a && b ? na.CompareTo(nb) : a ? -1 : b ? 1 : string.CompareOrdinal(mine[i], theirs[i]);
            if (part != 0)
            {
                return part;
            }
        }
        return mine.Length.CompareTo(theirs.Length);
    }

    public static bool operator <(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) < 0;

    public static bool operator >(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) > 0;

    public static bool operator <=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) <= 0;

    public static bool operator >=(SemanticVersion a, SemanticVersion b) => a.CompareTo(b) >= 0;

    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Major}.{Minor}.{Patch}") + (PreRelease.Length > 0 ? "-" + PreRelease : "");
}

/// <summary>
/// A range of versions (mod spec §3.1 <c>engine</c>, <c>requires</c>, <c>conflicts</c>): <c>*</c> (any), or comparisons
/// <c>=</c>, <c>&gt;</c>, <c>&gt;=</c>, <c>&lt;</c>, <c>&lt;=</c> joined by spaces, all of which must hold
/// (<c>"&gt;=1.3.0 &lt;2.0.0"</c>); a version alone means <c>=</c> that version.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public sealed class VersionRange
{
    private readonly IReadOnlyList<(string Operator, SemanticVersion Version)> _terms;

    private VersionRange(string text, IReadOnlyList<(string, SemanticVersion)> terms)
    {
        Text = text;
        _terms = terms;
    }

    /// <summary>Any version.</summary>
    public static VersionRange Any { get; } = new("*", []);

    /// <summary>The range as written.</summary>
    public string Text { get; }

    /// <summary>Reads a range; null when it is not one.</summary>
    public static VersionRange? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var trimmed = text.Trim();
        if (trimmed == "*")
        {
            return Any;
        }
        var terms = new List<(string, SemanticVersion)>();
        foreach (var word in trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var op = word.StartsWith(">=", StringComparison.Ordinal) || word.StartsWith("<=", StringComparison.Ordinal) ? word[..2]
                : word[0] is '>' or '<' or '=' ? word[..1] : "=";
            var version = SemanticVersion.Parse(op == "=" && word[0] != '=' ? word : word[op.Length..]);
            if (version is null)
            {
                return null;
            }
            terms.Add((op, version));
        }
        return new VersionRange(trimmed, terms);
    }

    /// <summary>Whether <paramref name="version"/> is in the range (a version that cannot be read is in no range but <c>*</c>).</summary>
    public bool Holds(SemanticVersion? version) =>
        _terms.Count == 0 || version is not null && _terms.All(t => t.Operator switch
        {
            ">" => version > t.Version,
            ">=" => version >= t.Version,
            "<" => version < t.Version,
            "<=" => version <= t.Version,
            _ => version.CompareTo(t.Version) == 0,
        });

    public override string ToString() => Text;
}
