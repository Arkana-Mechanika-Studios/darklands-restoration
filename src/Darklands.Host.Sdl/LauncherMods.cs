using Darklands.Content;
using Darklands.Launcher;
using Darklands.Simulation.Mods;

namespace Darklands.Host.Sdl;

/// <summary>
/// The launcher's Mods tab, on the disk (<see cref="ModsAccess"/>): the mods in the mods folders, the game's own check of them, a
/// dropped zip copied in, the mods folder, and the old unpacked copies of zips. The names are found as the game finds them when it
/// starts (<see cref="ModFolders.Find"/>), relative names from the settings file's folder.
/// </summary>
// Not in the original: the launcher's Mods tab (release 1.3 step L2, loader question 5).
internal static class LauncherMods
{
    /// <summary>The Mods tab's access, with the settings file's folder for the names it holds (null: the current folder).</summary>
    public static ModsAccess For(string? settingsPath)
    {
        var baseFolder = settingsPath is null ? Environment.CurrentDirectory : Path.GetDirectoryName(Path.GetFullPath(settingsPath))!;
        return new ModsAccess(
            ModFolders.Offered,
            (ticked, others, game, packs) => Check(ticked, others, game, packs, baseFolder),
            Add,
            ModFolders.WritableFolder,
            OldCopies);
    }

    /// <summary>
    /// The ticked mods checked together in their order (as the game would play them), and each of the others alone (what stands in
    /// its own way: an engine range, a broken mod.json ...). A name found in no mods folder gets a line that says so. The language and
    /// font packs chosen in the settings win over a mod's (loader question 6).
    /// </summary>
    private static IReadOnlyList<ModLine> Check(IReadOnlyList<string> ticked, IReadOnlyList<string> others, string? game,
        (string? Language, string? Fonts) chosen, string baseFolder)
    {
        var files = game is null ? null : new GameFiles(game);
        var packs = new ModPackSettings(chosen.Language, chosen.Fonts);
        var lines = new List<ModLine>();
        var found = ticked.Select(name => (Name: name, Folder: ModFolders.Find(name, game, baseFolder))).ToList();
        var (together, _) = ModCheck.Run([.. found.Where(f => f.Folder is not null).Select(f => ModFolders.Read(f.Folder!))], files, packs: packs);
        var next = 0;
        foreach (var (name, folder) in found)
        {
            lines.Add(folder is null ? Missing(name, ticked: true) : Line(name, together[next++], ticked: true));
        }
        foreach (var name in others)
        {
            if (ModFolders.Find(name, game, baseFolder) is not { } folder)
            {
                lines.Add(Missing(name, ticked: false));
                continue;
            }
            var (alone, _) = ModCheck.Run([ModFolders.Read(folder)], files, packs: packs);
            lines.Add(Line(name, alone[0], ticked: false));
        }
        return lines;
    }

    // the check's first problem without the mod's id before it (the line names the mod already)
    private static ModLine Line(string name, ModCheck.Result result, bool ticked) =>
        new(name, result.Mod.Info.Name.Length > 0 ? result.Mod.Info.Name : name, result.Mod.Info.Version, result.Mod.IsGameplay, ticked,
            ticked && result.Played, result.Problems.FirstOrDefault() is { } problem && problem.StartsWith(result.Mod.Source.Id + ": ", StringComparison.Ordinal)
                ? problem[(result.Mod.Source.Id.Length + 2)..] : result.Problems.FirstOrDefault(), ticked ? result.Order : -1);

    private static ModLine Missing(string name, bool ticked) =>
        new(name, name, "", false, ticked, false, "not found: no folder or zip of that name in the mods folders");

    /// <summary>
    /// A dropped zip: checked by its name (<c>&lt;id&gt;-&lt;version&gt;.zip</c>), copied into the mods folder (unless it is in one
    /// already), and unpacked as the game would (which checks it whole); a zip that cannot be played is taken out again.
    /// </summary>
    private static (string? Name, string Message) Add(string zip, string? game)
    {
        if (ModZips.NameParts(zip) is not { } parts)
        {
            return (null, $"{Path.GetFileName(zip)}: a mod's zip is named <id>-<version>.zip (as wayside-shrine-1.3.0.zip).");
        }
        var searched = ModFolders.SearchFolders(game).Select(Path.GetFullPath).ToList();
        var inFolder = Path.GetDirectoryName(Path.GetFullPath(zip))!;
        var target = zip;
        var copied = false;
        if (!searched.Contains(inFolder, StringComparer.OrdinalIgnoreCase))
        {
            if (ModFolders.WritableFolder(game) is not { } folder)
            {
                return (null, "No mods folder can be written: next to the program, in the game folder or next to it.");
            }
            target = Path.Combine(folder, Path.GetFileName(zip));
            try
            {
                File.Copy(zip, target, overwrite: true);
                copied = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return (null, $"{Path.GetFileName(zip)} cannot be copied into {folder}: {e.Message}");
            }
        }
        if (ModZips.Unpack(target, out var problem) is null)
        {
            if (copied)
            {
                File.Delete(target);
            }
            return (null, problem ?? $"{Path.GetFileName(zip)} cannot be played.");
        }
        var folderWins = searched.Any(root => ModFolders.IsMod(Path.Combine(root, parts.Id)));
        return (parts.Id, $"Added {parts.Id} {parts.Version}{(copied ? " to " + Path.GetDirectoryName(target) : "")}; it is ticked."
            + (folderWins ? $" A folder named {parts.Id} is played instead of the zip (a folder wins)." : ""));
    }

    /// <summary>The unpacked copies no zip needs any more, counted or removed.</summary>
    private static (int Count, string? Problem) OldCopies(string? game, bool remove)
    {
        var folders = ModFolders.SearchFolders(game);
        if (!remove)
        {
            return (ModZips.OldCopies(folders).Count, null);
        }
        var removed = ModZips.RemoveOldCopies(folders, out var problem);
        return (removed, problem);
    }
}
