namespace Darklands.Platform;

/// <summary>
/// The program's names, one source for the hosts, the launcher and the Workshop: what the program is called, how it introduces
/// itself, its file names and the name of its folder of per-user data. Since 1.3 the program is <b>Walpurgis</b> (the rename,
/// RENAME-Q1 to Q4); before, it was the Darklands Restoration Project's <c>DarklandsRP</c>, and the "Earlier" names below are
/// kept only to find and carry over what a player's older version left (<see cref="EarlierNames"/>).
/// </summary>
// Not in the original: the program's own names.
public static class ProgramNames
{
    /// <summary>The program's name, as the window title and <c>--version</c> say it before the version ("Walpurgis 1.3.0").</summary>
    public const string Name = "Walpurgis";

    /// <summary>What the program is, under its name on the launcher's and the Workshop's start pages.</summary>
    public const string Tagline = "a native engine for Darklands";

    /// <summary>How the program introduces itself (the developer console, the session log, the problem report, the launcher's About).</summary>
    public const string Introduction = Name + ", " + Tagline;

    /// <summary>The modding and translation tool's name ("Walpurgis Workshop 1.3.0").</summary>
    public const string Workshop = "Walpurgis Workshop";

    /// <summary>The program's file without its ending: <c>Walpurgis.exe</c> on Windows, <c>Walpurgis</c> elsewhere.</summary>
    public const string ProgramStem = "Walpurgis";

    /// <summary>The name of the per-user data folder (<c>%APPDATA%\Walpurgis</c>, on Linux <c>~/.config/Walpurgis</c>).</summary>
    public const string DataFolder = "Walpurgis";

    /// <summary>The program's file before 1.3 (<c>DarklandsRP.exe</c>): only to recognise an older game beside the Workshop.</summary>
    public const string EarlierProgramStem = "DarklandsRP";

    /// <summary>The per-user data folder before 1.3 (<c>%APPDATA%\DarklandsRestoration</c>): only to copy it over once.</summary>
    public const string EarlierDataFolder = "DarklandsRestoration";

    /// <summary>The program's file name on this system for the stem <paramref name="stem"/> (<c>.exe</c> on Windows).</summary>
    public static string ProgramFile(string stem = ProgramStem) => OperatingSystem.IsWindows() ? stem + ".exe" : stem;
}
