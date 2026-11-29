namespace Darklands.Core;

/// <summary>A set of rules a game plays with.</summary>
public enum RulePreset
{
    /// <summary>Every bug as in the original: the oracles, the headless host and the lockstep proofs. Not offered to players.</summary>
    Faithful,

    /// <summary>The player's reference: the original's rules with the data-safety and visual fixes (<see cref="OriginalBehaviour.DataSafe"/>).</summary>
    Original,

    /// <summary>Original and every gameplay fix: the preset of new games by default.</summary>
    Fixed,

    /// <summary>
    /// Fixed and every restoration item together (the switch register's class <c>restoration</c>, docs/faithfulness/RESTORATION.md,
    /// docs/RESTORED.md). Offered to players since 1.2; the restorations are not chosen one by one.
    /// </summary>
    Restored,
}

/// <summary>The rules presets' names in the settings file, on the command line and in a saved game's record.</summary>
// Not in the original: the rules setting (rules.preset).
public static class RulePresets
{
    /// <summary>
    /// Whether the Fixed preset plays as itself: true since its gameplay fixes are switched on for players (rules set A3; before, a
    /// choice of Fixed played, and was recorded, as Original: <see cref="ForNewGames"/>).
    /// </summary>
    public const bool FixedPlayable = true;

    /// <summary>The preset of new games when the player chose none (rules.preset): Fixed.</summary>
    public const RulePreset Default = RulePreset.Fixed;

    /// <summary>The presets a player chooses between, in the launcher's and the settings screen's order (Restored since 1.2).</summary>
    public static IReadOnlyList<RulePreset> Offered { get; } = [RulePreset.Original, RulePreset.Fixed, RulePreset.Restored];

    /// <summary>The preset of a name ("original", "fixed", "restored", "faithful"; any case), or null.</summary>
    public static RulePreset? Parse(string? name) => name?.Trim().ToLowerInvariant() switch
    {
        "original" => RulePreset.Original,
        "fixed" => RulePreset.Fixed,
        "restored" => RulePreset.Restored,
        "faithful" => RulePreset.Faithful,
        _ => null,
    };

    /// <summary>A preset's name in files ("original", "fixed" ...).</summary>
    public static string Name(RulePreset preset) => preset.ToString().ToLowerInvariant();

    /// <summary>A preset's name for the player ("Original", "Fixed" ...).</summary>
    public static string Title(RulePreset preset) => preset.ToString();

    /// <summary>The preset a new game plays with when the player chose <paramref name="chosen"/>: Fixed and Restored play as Original until <see cref="FixedPlayable"/>.</summary>
    public static RulePreset ForNewGames(RulePreset chosen) =>
        chosen is RulePreset.Fixed or RulePreset.Restored && !FixedPlayable ? RulePreset.Original : chosen;
}

/// <summary>
/// The fix flags of the switch register (docs/faithfulness/switches.csv): each flag's register id (<c>fix.&lt;area&gt;.&lt;name&gt;</c>),
/// its <see cref="OriginalBehaviour"/> property, its class, the presets it is on in and its permanent bit. The list itself is generated
/// from the CSV (RuleTable.Generated.cs, by tools/faithfulness/rule_table.py), not written by hand.
/// </summary>
// Not in the original: the keyed rule table of the presets.
public static partial class RuleTable
{
    /// <summary>
    /// One fix flag: its register id, property, class, whether the Original, Fixed and Restored presets turn it on, and its bit: its
    /// place in a saved game's rules record (switches.csv's <c>bit</c> column), given once and never changed or given again.
    /// </summary>
    public sealed record Rule(string Id, string Property, string Class, bool Original, bool Fixed, bool Restored, int Bit)
    {
        /// <summary>Whether <paramref name="preset"/> turns the flag on (the Faithful set turns nothing on).</summary>
        public bool In(RulePreset preset) => preset switch
        {
            RulePreset.Original => Original,
            RulePreset.Fixed => Fixed,
            RulePreset.Restored => Restored,
            _ => false,
        };
    }

    /// <summary>The index of the flag with register id <paramref name="id"/>, or -1 when no flag has it.</summary>
    public static int IndexOf(string id) => id is not null && Ids.ById.TryGetValue(id, out var index) ? index : -1;

    /// <summary>The index of the flag whose bit is <paramref name="bit"/>, or -1 when no flag has it now (never given, or retired).</summary>
    public static int IndexOfBit(int bit) => Ids.ByBit.TryGetValue(bit, out var index) ? index : -1;

    /// <summary>One more than the highest bit of the flags: the bits a saved game's rules record holds.</summary>
    public static int BitCount => Ids.BitCount;

    // built on first use, after Flags (static initializers of two files of a partial class have no set order)
    private static class Ids
    {
        public static readonly Dictionary<string, int> ById = Flags.Select((rule, index) => (rule.Id, index)).ToDictionary(p => p.Id, p => p.index, StringComparer.Ordinal);
        public static readonly Dictionary<int, int> ByBit = Flags.Select((rule, index) => (rule.Bit, index)).ToDictionary(p => p.Bit, p => p.index);
        public static readonly int BitCount = Flags.Max(rule => rule.Bit) + 1;
    }
}
