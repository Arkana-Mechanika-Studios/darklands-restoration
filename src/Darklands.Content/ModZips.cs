using System.IO.Compression;
using System.Security.Cryptography;

namespace Darklands.Content;

/// <summary>
/// Mods shared as a zip (mod spec §6.1, §12): <c>&lt;id&gt;-&lt;version&gt;.zip</c> with one top folder <c>&lt;id&gt;/</c>. The game
/// reads a zipped mod from a folder it unpacks once, beside the zip: <c>mods/.unpacked/&lt;id&gt;-&lt;version&gt;-&lt;sha12&gt;/&lt;id&gt;/</c>,
/// where sha12 is the start of the zip's SHA-256 (loader question 3). A changed zip gets a new folder; the game deletes none (the
/// launcher offers it). When the mods folder cannot be written, the copy goes to the program's data folder instead.
/// </summary>
/// <remarks>
/// Before anything is written the zip is checked whole: one top folder, named as the zip's id; every path relative and inside it
/// (no <c>..</c>, no drive or root); the mod's size within <see cref="ModLimits.MaxModBytes"/>. After unpacking, every file that
/// <c>CONTENTS.sha256</c> lists must match. The unpacking goes to a temporary folder that becomes the mod's only when all of that
/// holds, so a half-written folder is never loaded.
/// </remarks>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public static class ModZips
{
    /// <summary>The hidden folder beside the zips that holds their unpacked copies.</summary>
    public const string UnpackedFolder = ".unpacked";

    /// <summary>The file a packed mod lists its files' SHA-256 in (one <c>&lt;hex&gt;  &lt;path&gt;</c> line each).</summary>
    public const string ContentsFile = "CONTENTS.sha256";

    /// <summary>
    /// The folder of the program's own data the unpacked copies go to when the mods folder cannot be written (tests set it; null:
    /// <c>%LOCALAPPDATA%\DarklandsRestoration\unpacked-mods</c>).
    /// </summary>
    public static string? FallbackFolder { get; set; }

    private static string Fallback =>
        FallbackFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DarklandsRestoration", "unpacked-mods");

    /// <summary>Whether a path names a zip file (by its ending).</summary>
    public static bool IsZip(string path) => path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The id and version a zip's name gives (<c>wayside-shrine-1.3.0.zip</c>: <c>wayside-shrine</c>, <c>1.3.0</c>): the version is
    /// the part after the last <c>-</c> that starts with a digit. Null when the name has no version.
    /// </summary>
    public static (string Id, string Version)? NameParts(string zipPath)
    {
        var stem = Path.GetFileNameWithoutExtension(zipPath);
        for (var dash = stem.IndexOf('-', StringComparison.Ordinal); dash > 0; dash = stem.IndexOf('-', dash + 1))
        {
            if (dash + 1 < stem.Length && char.IsAsciiDigit(stem[dash + 1]) && SemanticVersion.Parse(stem[(dash + 1)..]) is not null)
            {
                return (stem[..dash], stem[(dash + 1)..]);
            }
        }
        return null;
    }

    /// <summary>
    /// The zip of mod <paramref name="id"/> in a folder: its <c>&lt;id&gt;-&lt;version&gt;.zip</c> files, the highest version first
    /// (null when there is none).
    /// </summary>
    public static string? Find(string folder, string id)
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }
        return Directory.EnumerateFiles(folder, id + "-*.zip")
            .Select(path => (path, parts: NameParts(path)))
            .Where(z => z.parts is { } p && string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(z => SemanticVersion.Parse(z.parts!.Value.Version))
            .Select(z => z.path)
            .FirstOrDefault();
    }

    /// <summary>
    /// The mod folder of a zip: unpacked on first use (see the class), else the copy unpacked before. Null when the zip cannot be
    /// used, with the reason in <paramref name="problem"/>.
    /// </summary>
    public static string? Unpack(string zipPath, out string? problem)
    {
        problem = null;
        var full = Path.GetFullPath(zipPath);
        if (NameParts(full) is not { } parts)
        {
            problem = $"{full}: a mod's zip is named <id>-<version>.zip (as wayside-shrine-1.3.0.zip)";
            return null;
        }
        string sha;
        try
        {
            using var stream = File.OpenRead(full);
            sha = Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem = $"{full}: cannot be read: {e.Message}";
            return null;
        }
        var name = $"{parts.Id}-{parts.Version}-{sha[..12]}";
        var besides = Path.Combine(Path.GetDirectoryName(full)!, UnpackedFolder, name);
        var elsewhere = Path.Combine(Fallback, name);
        foreach (var done in new[] { besides, elsewhere })
        {
            if (Directory.Exists(Path.Combine(done, parts.Id)) && File.Exists(Path.Combine(done, CompleteMark)))
            {
                return Path.Combine(done, parts.Id);
            }
        }
        if (!Check(full, parts.Id, out problem))
        {
            return null;
        }
        foreach (var target in new[] { besides, elsewhere })
        {
            try
            {
                return UnpackInto(full, target, parts.Id, out problem);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException)
            {
                // the mods folder may be read-only (an installed program): the copy goes to the program's data folder instead
                problem = $"{full}: cannot be unpacked into {Path.GetDirectoryName(target)}: {e.Message}";
            }
        }
        return null;
    }

    /// <summary>
    /// The unpacked copies no zip needs any more (the launcher's "Remove old copies"): in each mods folder's <c>.unpacked</c> folder
    /// and in the program's data folder, every folder whose name (<c>&lt;id&gt;-&lt;version&gt;-&lt;sha12&gt;</c>) matches no zip in
    /// <paramref name="modsFolders"/> as it is now, and every half-written <c>.part-</c> folder. A copy removed by mistake is only
    /// unpacked again the next time its zip is played.
    /// </summary>
    // Not in the original: the launcher's Mods tab (release 1.3 step L2, loader question 3).
    public static IReadOnlyList<string> OldCopies(IEnumerable<string> modsFolders)
    {
        var folders = modsFolders.Where(Directory.Exists).ToList();
        var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var zip in folders.SelectMany(f => Directory.EnumerateFiles(f, "*.zip")))
        {
            if (NameParts(zip) is { } parts && Sha(zip) is { } sha)
            {
                needed.Add($"{parts.Id}-{parts.Version}-{sha[..12]}");
            }
        }
        var places = folders.Select(f => Path.Combine(f, UnpackedFolder)).Append(Fallback).Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase);
        return [.. places.SelectMany(Directory.EnumerateDirectories)
            .Where(copy => !needed.Contains(Path.GetFileName(copy)) || Path.GetFileName(copy).Contains(".part-", StringComparison.Ordinal))
            .Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Removes <see cref="OldCopies"/>; returns how many went, with what could not be removed in <paramref name="problem"/>.</summary>
    public static int RemoveOldCopies(IEnumerable<string> modsFolders, out string? problem)
    {
        problem = null;
        var removed = 0;
        foreach (var copy in OldCopies(modsFolders))
        {
            try
            {
                Directory.Delete(copy, recursive: true);
                removed++;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                problem = $"{copy}: cannot be removed: {e.Message}";
            }
        }
        return removed;
    }

    /// <summary>A file's SHA-256 in lower-case hex; null when it cannot be read.</summary>
    private static string? Sha(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The file written last into an unpacked folder: there, the folder is whole.</summary>
    private const string CompleteMark = ".complete";

    /// <summary>Whether the zip can be unpacked (see the class); the reason in <paramref name="problem"/> when not.</summary>
    private static bool Check(string zipPath, string id, out string? problem)
    {
        problem = null;
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            long total = 0;
            var files = new List<string>();
            foreach (var entry in zip.Entries)
            {
                var path = entry.FullName.Replace('\\', '/');
                if (!ModLimits.IsSafeRelative(path))
                {
                    problem = $"{zipPath}: \"{entry.FullName}\" is not a path inside the mod (no \"..\", no drive, no root)";
                    return false;
                }
                var top = path.Split('/')[0];
                if (!string.Equals(top, id, StringComparison.Ordinal) || path.Length == top.Length)
                {
                    problem = $"{zipPath}: a mod's zip holds one folder named as its id, \"{id}/\", and everything inside it (\"{entry.FullName}\" is not)";
                    return false;
                }
                total += entry.Length;
                if (!path.EndsWith('/'))
                {
                    files.Add(path);
                }
            }
            if (total > ModLimits.MaxModBytes)
            {
                problem = $"{zipPath}: the mod is larger than {ModLimits.MaxModBytes / (1024 * 1024 * 1024)} GB once unpacked";
                return false;
            }
            if (files.Count == 0)
            {
                problem = $"{zipPath}: the zip holds no file";
                return false;
            }
            return true;
        }
        catch (InvalidDataException e)
        {
            problem = $"{zipPath}: not a zip that can be read: {e.Message}";
            return false;
        }
    }

    private static string? UnpackInto(string zipPath, string target, string id, out string? problem)
    {
        problem = null;
        var parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        // unpacked first into a folder of its own, which becomes the mod's only when whole and checked
        var part = target + ".part-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in zip.Entries)
                {
                    var path = entry.FullName.Replace('\\', '/');
                    var destination = Path.GetFullPath(Path.Combine(part, path));
                    if (!destination.StartsWith(Path.GetFullPath(part) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    {
                        problem = $"{zipPath}: \"{entry.FullName}\" is not a path inside the mod";
                        return null;
                    }
                    if (path.EndsWith('/'))
                    {
                        Directory.CreateDirectory(destination);
                        continue;
                    }
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    entry.ExtractToFile(destination, overwrite: false);
                }
            }
            if (VerifyContents(Path.Combine(part, id)) is { } wrong)
            {
                problem = $"{zipPath}: {wrong}";
                return null;
            }
            File.WriteAllText(Path.Combine(part, CompleteMark), "");
            if (Directory.Exists(target))
            {
                // an earlier unpacking that stopped half way (no mark): it holds nothing a player made; this one replaces it
                Directory.Delete(target, recursive: true);
            }
            Directory.Move(part, target);
            return Path.Combine(target, id);
        }
        finally
        {
            if (Directory.Exists(part))
            {
                Directory.Delete(part, recursive: true);
            }
        }
    }

    /// <summary>
    /// What is wrong with a mod folder against its <c>CONTENTS.sha256</c> (a listed file missing or different); null when the folder
    /// has no such file or all match.
    /// </summary>
    public static string? VerifyContents(string modFolder)
    {
        var list = Path.Combine(modFolder, ContentsFile);
        if (!File.Exists(list))
        {
            return null;
        }
        foreach (var line in File.ReadLines(list))
        {
            var text = line.Trim();
            if (text.Length == 0 || text.StartsWith('#'))
            {
                continue;
            }
            var space = text.IndexOf(' ', StringComparison.Ordinal);
            if (space != 64)
            {
                return $"{ContentsFile}: \"{text}\" is not a line \"<sha256>  <path>\"";
            }
            var path = text[space..].Trim().TrimStart('*').Replace('\\', '/');
            // the Workshop's Pack writes the paths from the zip's top (wayside-shrine/mod.json); a path from the mod's own folder also counts
            var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(modFolder));
            if (path.StartsWith(id + "/", StringComparison.Ordinal) && !File.Exists(Path.Combine(modFolder, path)))
            {
                path = path[(id.Length + 1)..];
            }
            if (!ModLimits.IsSafeRelative(path))
            {
                return $"{ContentsFile}: \"{path}\" is not a path inside the mod";
            }
            var file = Path.Combine(modFolder, path);
            if (!File.Exists(file))
            {
                return $"{ContentsFile} lists {path}, which is not in the mod";
            }
            using var stream = File.OpenRead(file);
            if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(stream)), text[..64], StringComparison.OrdinalIgnoreCase))
            {
                return $"{path} is not the file {ContentsFile} lists (its SHA-256 differs): the zip was changed or damaged";
            }
        }
        return null;
    }
}
