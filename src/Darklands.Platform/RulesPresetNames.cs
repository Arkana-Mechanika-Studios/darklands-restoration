namespace Darklands.Platform;

/// <summary>
/// The rules presets a player can choose for new games, by the names the settings file (rules.preset), the command line (--rules)
/// and the launcher use. The rules themselves live in Darklands.Core (RulePreset, RulePresets); this project does not reference it,
/// so the names are kept here, in the same order as <c>RulePresets.Offered</c> (a test keeps the two lists equal).
/// </summary>
// Not in the original: the rules setting (rules.preset).
public static class RulesPresetNames
{
    /// <summary>The preset of new games when none is chosen: "fixed".</summary>
    public const string Default = "fixed";

    /// <summary>
    /// The presets offered to players, in the order the launcher and the settings screen cycle through them: "original" (the
    /// original's rules), "fixed" (its gameplay bugs fixed) and "restored" (Fixed and the restored content, since 1.2).
    /// </summary>
    public static IReadOnlyList<string> Offered { get; } = ["original", "fixed", "restored"];

    /// <summary>The offered preset a name stands for, in lower case ("Restored" gives "restored"), or null when it is not one of them.</summary>
    public static string? Parse(string? name)
    {
        var given = name?.Trim().ToLowerInvariant();
        return given is not null && Offered.Contains(given) ? given : null;
    }

    /// <summary>The offered names joined for a message: "original, fixed, restored".</summary>
    public static string List => string.Join(", ", Offered);

    /// <summary>
    /// The preset <paramref name="step"/> places after <paramref name="current"/> in <see cref="Offered"/>, going round at either end
    /// (the launcher's and the settings screen's left and right keys). An unknown current name counts as the default.
    /// </summary>
    public static string Next(string current, int step)
    {
        var index = Offered.ToList().IndexOf(Parse(current) ?? Default);
        var count = Offered.Count;
        return Offered[((index + step) % count + count) % count];
    }

    /// <summary>A preset's name for the player: "Original", "Fixed" or "Restored".</summary>
    public static string Title(string name)
    {
        var known = Parse(name) ?? Default;
        return char.ToUpperInvariant(known[0]) + known[1..];
    }
}
