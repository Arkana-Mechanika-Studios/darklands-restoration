using Darklands.Content;
using Darklands.Platform;

namespace Darklands.Workshop.Text;

/// <summary>
/// The game folder the game's launcher plays (its settings file's <c>gameFolder</c>), against the Workshop's own: a translator who
/// checks a pack against one copy of the game and plays another in the launcher sees other texts and other boxes. The Workshop
/// says so when they differ.
/// </summary>
// Not in the original: the 1.2 Workshop (the translator's path: the Workshop took one copy of the game by itself, the launcher another).
public static class LauncherGameFolder
{
    /// <summary>
    /// The game folder the launcher's settings file names, as the launcher reads it (it, or its DARKLAND folder): the file is found
    /// as the launcher finds it (SettingsFile.Locate: beside the game's program in <paramref name="programFolder"/>, else in the
    /// application data, <paramref name="appData"/> for the tests); null when the file names none (the launcher then finds one
    /// itself) or there is no such file.
    /// </summary>
    public static string? Of(string programFolder, string? appData = null)
    {
        ArgumentNullException.ThrowIfNull(programFolder);
        if (SettingsFile.Locate(null, programFolder, appData) is not { } path
            || SettingsFile.Load(path).Settings.GameFolder is not { Length: > 0 } named)
        {
            return null;
        }
        var inside = Path.Combine(named, "DARKLAND");
        return !GameFiles.IsGameFolder(named) && GameFiles.IsGameFolder(inside) ? inside : named;
    }

    /// <summary>
    /// What to tell the translator when the launcher plays another game folder than <paramref name="workshopGame"/> (the Workshop's);
    /// null when they are the same, or either is not known (<see cref="Of"/>).
    /// </summary>
    public static string? Warning(string? workshopGame, string programFolder, string? appData = null)
    {
        if (workshopGame is null || Of(programFolder, appData) is not { } launcher || Same(workshopGame, launcher))
        {
            return null;
        }
        return $"The launcher plays the game in {launcher}, the Workshop checks against {workshopGame}: choose the same folder in both "
            + "(the launcher's Game folder, the Workshop's … › Game folder…).";
    }

    // the same folder, however written (slashes, a trailing separator, letter case on Windows)
    private static bool Same(string a, string b)
    {
        static string Full(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Full(a), Full(b), comparison);
    }
}
