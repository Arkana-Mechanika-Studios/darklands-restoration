namespace Darklands.Presentation.Views;

/// <summary>What the settings screen's "Rules for this game" row asks of the game being played.</summary>
/// <remarks>Not in the original: the rules presets are this program's (docs/ORIGINAL-VS-FIXED.md, "Changing the rules of a game you are playing").</remarks>
public interface IGameRules
{
    /// <summary>The rules the game being played has now (null: no game is being played, or this program records no rules for its games).</summary>
    Core.OriginalBehaviour? Current { get; }

    /// <summary>The text id of the reason the rules cannot be changed now (a battle, a screen where the game cannot be saved, no game), or null when they can.</summary>
    string? Refusal();

    /// <summary>
    /// Changes the game's rules to <paramref name="preset"/>: keeps a copy of the game, converts it, saves it as a new file. Call only when
    /// <see cref="Refusal"/> is null.
    /// </summary>
    RulesChanged Convert(Core.RulePreset preset);
}

/// <summary>The result of <see cref="IGameRules.Convert"/>.</summary>
/// <param name="Converted">The game now plays with the new rules.</param>
/// <param name="SavedAs">The file the converted game was saved to ("DKSAVE5.SAV"), or null when it was not saved.</param>
/// <param name="Problem">The reason, when something failed: the copy could not be kept (nothing changed), or the converted game could not be saved (the rules did change); null otherwise.</param>
public sealed record RulesChanged(bool Converted, string? SavedAs, string? Problem);
