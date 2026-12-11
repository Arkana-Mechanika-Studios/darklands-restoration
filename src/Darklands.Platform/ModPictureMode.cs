namespace Darklands.Platform;

/// <summary>How the window shows a mod's own card pictures (docs/SETTINGS.md, display.modPictures; docs/MODS.md "Pictures").</summary>
/// <remarks>
/// Only what the window draws changes: the game always draws the 320x200 picture it makes from the mod's file, and the replay,
/// plain-game screenshots and problem reports see that one. The picture filters apply on top of either.
/// New code (a mod's own pictures, the 1.3 graphics choice G5).
/// </remarks>
public enum ModPictureMode
{
    /// <summary>The mod's picture as large as it was made, laid over the game's 320x200 picture (as a picture pack's).</summary>
    Full,

    /// <summary>The 320x200 picture the game makes from it (or the mod's hand-made one), in the game's colours, as the game's own pictures.</summary>
    Matched,
}

/// <summary>The names of <see cref="ModPictureMode"/> in the settings file and on the command line.</summary>
public static class ModPictureModes
{
    /// <summary>The names, in the enum's order.</summary>
    public static readonly IReadOnlyList<string> Names = ["full", "matched"];

    /// <summary>The mode of a name (any case), or null when it names none.</summary>
    public static ModPictureMode? Parse(string? name)
    {
        var index = name is null ? -1 : Names.ToList().IndexOf(name.Trim().ToLowerInvariant());
        return index < 0 ? null : (ModPictureMode)index;
    }

    /// <summary>The settings-file name of a mode.</summary>
    public static string Name(ModPictureMode mode) => Names[(int)mode];

    /// <summary>What a player reads (the launcher's row "Mod pictures").</summary>
    public static string Label(ModPictureMode mode) => mode == ModPictureMode.Matched ? "Matched" : "Full";
}
