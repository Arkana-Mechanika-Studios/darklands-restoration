namespace Darklands.Platform;

/// <summary>
/// The first start of 1.3 after the rename to Walpurgis (RENAME-Q3, RENAME-Q4): what a player's older version left under the old
/// names is carried over to the new ones, once, without losing or overwriting anything.
/// <list type="bullet">
/// <item>A portable install: <c>darklands.settings.json</c> next to the program is <b>renamed in place</b> to
/// <c>walpurgis.settings.json</c> when no file of the new name is there yet. If both are there, the new one is used and the old one
/// is left alone.</item>
/// <item>The per-user folder: when <c>%APPDATA%\DarklandsRestoration</c> (Linux <c>~/.config/DarklandsRestoration</c>) holds
/// something and <c>%APPDATA%\Walpurgis</c> is missing or empty, everything in it (settings, saves, reports, logs) is
/// <b>copied</b> into the new folder, the settings file under its new name. The old folder is never moved, changed or
/// deleted, so a 1.2 started again still finds all of its own.</item>
/// </list>
/// Nothing is ever overwritten: a file already at the target is kept, and a second start finds the new names and does nothing.
/// Each step says what it did in one line (the program prints it, and so it goes to the session log).
/// </summary>
// Not in the original: the program's own data folders (host configuration), and their names changed with the 1.3 rename.
public static class EarlierNames
{
    /// <summary>
    /// Carries the older version's settings and data over to the new names (<see cref="RenamePortableSettings"/>, then
    /// <see cref="CopyUserFolder"/>). The folders are parameters only for the tests; the program passes none. Returns the lines
    /// to tell the player (none when there was nothing to carry over).
    /// </summary>
    public static IReadOnlyList<string> CarryOver(string? programFolder = null, string? appData = null)
    {
        var said = new List<string>();
        RenamePortableSettings(programFolder ?? AppContext.BaseDirectory, said.Add);
        appData ??= Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        CopyUserFolder(Path.Combine(appData, ProgramNames.EarlierDataFolder), Path.Combine(appData, ProgramNames.DataFolder), said.Add);
        return said;
    }

    /// <summary>
    /// Renames the portable settings file next to the program, <c>darklands.settings.json</c>, to <c>walpurgis.settings.json</c>
    /// when only the old name exists. True when it renamed. When both exist, nothing changes (the new one is used). When the
    /// folder cannot be written (a program under Program Files), the old file stays and is read as it is
    /// (<see cref="SettingsFile.Locate"/>).
    /// </summary>
    public static bool RenamePortableSettings(string programFolder, Action<string> log)
    {
        var earlier = Path.Combine(programFolder, SettingsFile.EarlierFileName);
        var current = Path.Combine(programFolder, SettingsFile.FileName);
        if (!File.Exists(earlier) || File.Exists(current))
        {
            return false;
        }
        try
        {
            // overwrite: false, so a file that appeared since the check above is never replaced
            File.Move(earlier, current, overwrite: false);
            log($"settings: renamed {earlier} to {SettingsFile.FileName} (the program is now called {ProgramNames.Name})");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log($"settings: could not rename {earlier} to {SettingsFile.FileName} ({e.Message}); it is read under its old name");
            return false;
        }
    }

    /// <summary>
    /// Copies the older versions' per-user folder <paramref name="earlier"/> into <paramref name="folder"/>, once: only when
    /// <paramref name="earlier"/> holds something and <paramref name="folder"/> is missing or empty. The settings file at its top
    /// is written under the new name; every other file keeps its name and place (SAVES, reports, logs ...). Files are copied, never
    /// moved: <paramref name="earlier"/> is left exactly as it was. True when it copied.
    /// </summary>
    /// <remarks>A copy that fails half-way is not undone: what was copied is kept, and the next start does not try again (the
    /// new folder is no longer empty). The line said names both folders, so the player can finish it by hand.</remarks>
    public static bool CopyUserFolder(string earlier, string folder, Action<string> log)
    {
        if (!HoldsSomething(earlier) || HoldsSomething(folder))
        {
            return false;
        }
        try
        {
            foreach (var file in Directory.EnumerateFiles(earlier, "*", SearchOption.AllDirectories))
            {
                var relative = Path.GetRelativePath(earlier, file);
                // the settings file at the folder's top takes the new name (RENAME-Q4); a file of that name elsewhere is not one
                if (string.Equals(relative, SettingsFile.EarlierFileName, StringComparison.OrdinalIgnoreCase))
                {
                    relative = SettingsFile.FileName;
                }
                var target = Path.Combine(folder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                if (!File.Exists(target))
                {
                    File.Copy(file, target, overwrite: false);
                }
            }
            log($"data: copied {earlier} to {folder} (the program is now called {ProgramNames.Name}; the old folder is left as it was)");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log($"data: could not copy all of {earlier} to {folder}: {e.Message}");
            return false;
        }
    }

    /// <summary>A folder that exists and has at least one file or folder in it.</summary>
    private static bool HoldsSomething(string folder)
    {
        try
        {
            return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
