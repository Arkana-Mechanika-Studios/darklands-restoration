namespace Darklands.Content;

/// <summary>A mod folder's manifest as read from disk: its text, or why it could not be read (the parsing is Simulation's ModFolder).</summary>
/// <param name="Folder">The mod's folder, full path.</param>
/// <param name="Id">The mod's id: its folder's name.</param>
/// <param name="Json">The text of its mod.json, null when it could not be read.</param>
/// <param name="Problem">Why it could not be read, else null.</param>
public sealed record ModManifest(string Folder, string Id, string? Json, string? Problem)
{
    /// <summary>
    /// An older pack folder (no mod.json, mod spec §3.2): what it holds, read as a cosmetic mod; null for a mod with a mod.json
    /// (release 1.3 step L2).
    /// </summary>
    public PackContents? Pack { get; init; }
}

/// <summary>
/// The file side of mods (docs/MODS.md): finding a mod's folder and reading its mod.json. The rules never touch the disk;
/// they get the text from here.
/// </summary>
public static class ModFolders
{
    /// <summary>The file that makes a folder a mod.</summary>
    public const string ManifestName = "mod.json";

    /// <summary>True when a mod.json is in the folder, or when it is an older pack (pictures, sound, a translation, fonts: <see cref="ModPacks"/>).</summary>
    public static bool IsMod(string folder) => File.Exists(Path.Combine(folder, ManifestName)) || ModPacks.Read(folder) is not null;

    /// <summary>
    /// Reads a mod folder's mod.json (or, without one, what the folder holds as an older pack). A missing folder or file, or one that
    /// cannot be read, gives the problem instead of the text.
    /// </summary>
    public static ModManifest Read(string folder)
    {
        var full = Path.GetFullPath(folder);
        var id = Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var manifest = Path.Combine(full, ManifestName);
        if (!File.Exists(manifest))
        {
            // an older pack is a cosmetic mod without a mod.json (mod spec §3.2)
            return ModPacks.Read(full) is { } pack
                ? new ModManifest(full, id, null, null) { Pack = pack }
                : new ModManifest(full, id, null, $"{full}: no {ManifestName} and no pack (not a mod folder)");
        }
        if (ModLimits.TextFileProblem(manifest) is { } tooLarge)
        {
            return new ModManifest(full, id, null, $"{id}: {tooLarge}");
        }
        try
        {
            return new ModManifest(full, id, File.ReadAllText(manifest), null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ModManifest(full, id, null, $"{manifest}: cannot be read: {e.Message}");
        }
    }

    /// <summary>
    /// The folder of a mod named on the command line or in the settings: an existing folder as given (relative to
    /// <paramref name="baseFolder"/> when not rooted), or a zip as given; else a folder of that name in a <c>mods</c> folder next to
    /// the program, in the game folder or next to the game folder; else a zip <c>&lt;name&gt;-&lt;version&gt;.zip</c> in one of them
    /// (the highest version; mod spec §6.1). A zip is read from the folder it is unpacked into (<see cref="ModZips.Unpack"/>). A
    /// folder wins over a zip of the same id, and <paramref name="log"/> says so. Null when none holds a mod (a zip that cannot be
    /// used says why in <paramref name="log"/>).
    /// </summary>
    public static string? Find(string nameOrFolder, string? gameFolder, string? baseFolder = null, Action<string>? log = null)
    {
        var given = Path.IsPathRooted(nameOrFolder) || baseFolder is null ? nameOrFolder : Path.Combine(baseFolder, nameOrFolder);
        if (IsMod(given))
        {
            return Path.GetFullPath(given);
        }
        if (ModZips.IsZip(given) && File.Exists(given))
        {
            return Unzipped(given, log);
        }
        var roots = SearchFolders(gameFolder);
        foreach (var root in roots)
        {
            var candidate = Path.Combine(root, nameOrFolder);
            if (IsMod(candidate))
            {
                if (roots.Select(r => ModZips.Find(r, nameOrFolder)).FirstOrDefault(z => z is not null) is { } zip)
                {
                    log?.Invoke($"mod {nameOrFolder}: the folder {Path.GetFullPath(candidate)} is played, not the zip {zip} (a folder wins over a zip of the same mod)");
                }
                return Path.GetFullPath(candidate);
            }
        }
        foreach (var root in roots)
        {
            if (ModZips.Find(root, nameOrFolder) is { } zip)
            {
                return Unzipped(zip, log);
            }
        }
        return null;
    }

    private static string? Unzipped(string zip, Action<string>? log)
    {
        var folder = ModZips.Unpack(zip, out var problem);
        if (problem is not null)
        {
            log?.Invoke(problem);
        }
        return folder is not null && IsMod(folder) ? folder : null;
    }

    /// <summary>
    /// The names of the mods in the <c>mods</c> folders (<see cref="SearchFolders"/>), as the launcher's Mods tab lists them: each
    /// folder that holds a mod.json, and the id of each <c>&lt;id&gt;-&lt;version&gt;.zip</c>; each name once (a folder and a zip of the
    /// same mod are one), sorted. The hidden folder of the unpacked copies is not a mod.
    /// </summary>
    // Not in the original: the launcher's Mods tab (release 1.3 step L2).
    public static IReadOnlyList<string> Offered(string? gameFolder)
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in SearchFolders(gameFolder).Where(Directory.Exists))
        {
            try
            {
                foreach (var folder in Directory.EnumerateDirectories(root))
                {
                    var name = Path.GetFileName(folder);
                    if (name != ModZips.UnpackedFolder && IsMod(folder))
                    {
                        names.Add(name);
                    }
                }
                foreach (var zip in Directory.EnumerateFiles(root, "*.zip"))
                {
                    if (ModZips.NameParts(zip) is { } parts)
                    {
                        names.Add(parts.Id);
                    }
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a mods folder that cannot be read lists nothing
            }
        }
        return [.. names];
    }

    /// <summary>
    /// The <c>mods</c> folder a dropped zip is copied into: the first of <see cref="SearchFolders"/> that exists or can be made and
    /// written (next to the program, else in the game folder ...); null when none can.
    /// </summary>
    // Not in the original: the launcher's Mods tab (release 1.3 step L2).
    public static string? WritableFolder(string? gameFolder)
    {
        foreach (var root in SearchFolders(gameFolder))
        {
            try
            {
                Directory.CreateDirectory(root);
                var probe = Path.Combine(root, ".write-test-" + Guid.NewGuid().ToString("N")[..8]);
                File.WriteAllBytes(probe, []);
                File.Delete(probe);
                return root;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // read-only (an installed program): the next one
            }
        }
        return null;
    }

    /// <summary>The <c>mods</c> folders looked in, in order: next to the program, in the game folder, next to the game folder.</summary>
    public static IReadOnlyList<string> SearchFolders(string? gameFolder)
    {
        var roots = new List<string> { Path.Combine(AppContext.BaseDirectory, "mods") };
        if (!string.IsNullOrEmpty(gameFolder))
        {
            roots.Add(Path.Combine(gameFolder, "mods"));
            if (Path.GetDirectoryName(Path.GetFullPath(gameFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { } above)
            {
                roots.Add(Path.Combine(above, "mods"));
            }
        }
        return roots;
    }
}
