using Darklands.Platform;

namespace Darklands.Workshop;

/// <summary>Where the Workshop keeps its data this run, whether it fell back to the per-user folder, and what it copied over.</summary>
/// <param name="Folder">The Workshop's data folder: its settings, card database, scenarios, "try" folder and sample saves.</param>
/// <param name="FellBack">True when the folder next to the program could not be written and the per-user folder is used.</param>
/// <param name="CopiedFrom">The folder of an earlier version copied into it on this start, or null.</param>
internal sealed record WorkshopDataChoice(string Folder, bool FellBack, string? CopiedFrom);

/// <summary>
/// The Workshop is portable, as the game is (PLAN-1.3 decision 19): its data lives in <c>workshop-data</c> next to
/// DarklandsWorkshop.exe while that folder can be written, so a Workshop unpacked onto a USB stick or into its own folder takes
/// everything with it. Where it cannot be written (under Program Files, a read-only share), the data goes to the per-user
/// folder: Windows' Local AppData (not Roaming: the card database and the unpacked engine are large and belong to this
/// machine), on Linux <c>~/.local/share</c>, each with a <c>DarklandsWorkshop</c> folder.
/// </summary>
/// <remarks>
/// New code (host configuration, not a reconstruction). Versions before 1.3 kept their data in the roaming folder
/// (<c>%APPDATA%\DarklandsWorkshop</c>, on Linux <c>~/.config/DarklandsWorkshop</c>). On the first start that finds the new
/// folder empty or missing, that old folder is copied into it once and left where it was, so nothing is lost and an older
/// Workshop still finds its own. docs/TRANSLATING.md ("Where the Workshop keeps its things") describes it.
/// </remarks>
internal static class WorkshopDataFolder
{
    /// <summary>The name of the Workshop's own folder in the per-user places.</summary>
    public const string Name = "DarklandsWorkshop";

    /// <summary>The name of the portable data folder next to the program.</summary>
    public const string PortableName = "workshop-data";

    /// <summary>The portable data folder: <c>workshop-data</c> next to the program.</summary>
    public static string Portable(string? programFolder = null) => Path.Combine(programFolder ?? AppContext.BaseDirectory, PortableName);

    /// <summary>
    /// The per-user data folder: Local AppData on Windows, <c>$XDG_DATA_HOME</c> or <c>~/.local/share</c> on Linux (what .NET
    /// gives for <see cref="Environment.SpecialFolder.LocalApplicationData"/> on each).
    /// </summary>
    public static string PerUser(string? localAppData = null) =>
        Path.Combine(localAppData ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

    /// <summary>
    /// The folder versions before 1.3 used: Roaming AppData on Windows, <c>$XDG_CONFIG_HOME</c> or <c>~/.config</c> on Linux
    /// (.NET's <see cref="Environment.SpecialFolder.ApplicationData"/>).
    /// </summary>
    public static string Earlier(string? appData = null) =>
        Path.Combine(appData ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

    /// <summary>
    /// The data folder to use: <paramref name="portable"/> when <paramref name="canWrite"/> says it can be written (default
    /// <see cref="SaveLocation.CanWrite"/>, the game's own write probe: a file created and deleted), else
    /// <paramref name="perUser"/>.
    /// </summary>
    public static WorkshopDataChoice Choose(string portable, string perUser, Func<string, bool>? canWrite = null) =>
        (canWrite ?? SaveLocation.CanWrite)(portable) ? new(portable, false, null) : new(perUser, true, null);

    /// <summary>
    /// Copies the earlier versions' folder <paramref name="earlier"/> into <paramref name="folder"/>, once: only when
    /// <paramref name="earlier"/> holds something and <paramref name="folder"/> is missing or empty (so a folder in use is never
    /// overwritten, and a second start copies nothing). The earlier folder is left in place. True when it copied.
    /// </summary>
    /// <remarks>A copy that fails half-way is not undone: what was copied is kept, and the next start does not try again.</remarks>
    public static bool CopyEarlierOnce(string earlier, string folder, Action<string>? log = null)
    {
        if (SamePlace(earlier, folder) || !Directory.Exists(earlier) || !Directory.EnumerateFileSystemEntries(earlier).Any()
            || Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return false;
        }
        try
        {
            foreach (var file in Directory.EnumerateFiles(earlier, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(folder, Path.GetRelativePath(earlier, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target, overwrite: false);
            }
            log?.Invoke($"workshop: copied the data of an earlier version from {earlier} to {folder} (the old folder is left in place)");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log?.Invoke($"workshop: could not copy all of {earlier} to {folder}: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Decides the folder for this run and copies the earlier versions' data into it once (<see cref="Choose"/>,
    /// <see cref="CopyEarlierOnce"/>). The folders are parameters only for the tests; the program passes none.
    /// </summary>
    public static WorkshopDataChoice Decide(string? programFolder = null, string? localAppData = null, string? appData = null,
        Func<string, bool>? canWrite = null, Action<string>? log = null)
    {
        var choice = Choose(Portable(programFolder), PerUser(localAppData), canWrite);
        var earlier = Earlier(appData);
        return CopyEarlierOnce(earlier, choice.Folder, log) ? choice with { CopiedFrom = earlier } : choice;
    }

    private static bool SamePlace(string a, string b) =>
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
}
