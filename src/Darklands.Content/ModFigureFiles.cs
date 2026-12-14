namespace Darklands.Content;

/// <summary>
/// The files of a mod's battle figures on the disk (release 1.3, battle seam Q2 and Q3; docs/modding/FIGURES.md): the folders of its
/// <c>figures/</c> folder, each with its files, in ordinal order. What they mean is read in Simulation (ModFigures).
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' battle figures.</remarks>
public static class ModFigureFiles
{
    /// <summary>The folder at the top of a mod that holds its figures.</summary>
    public const string Folder = "figures";

    /// <summary>A folder of a mod's figures: its name (enemy-7, road-robbers), its path and its files' paths.</summary>
    public sealed record TypeFolder(string Name, string Path, IReadOnlyList<string> Files);

    /// <summary>The figures folders of the mod at <paramref name="modFolder"/> (none when it has no <c>figures/</c>).</summary>
    public static IReadOnlyList<TypeFolder> Of(string modFolder)
    {
        var root = System.IO.Path.Combine(modFolder, Folder);
        if (!Directory.Exists(root))
        {
            return [];
        }
        return [.. Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal)
            .Select(path => new TypeFolder(System.IO.Path.GetFileName(path), path, [.. Directory.EnumerateFiles(path).Order(StringComparer.Ordinal)]))];
    }
}
