using System.Security.Cryptography;
using System.Text;

namespace Darklands.Content;

/// <summary>
/// The limits and the safety rules of a mod's files (mod spec §9, D10) that do not depend on what a file holds, and the mod's
/// content hash (§8). Pictures and sounds have their own limits where they are read (ModPictures, AudioPack).
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public static class ModLimits
{
    /// <summary>The largest JSON or Fluent file a mod may hold (4 MB): a larger one is not read.</summary>
    public const long MaxTextFileBytes = 4L * 1024 * 1024;

    /// <summary>The largest mod (2 GB, all its files): a larger one is not played.</summary>
    public const long MaxModBytes = 2L * 1024 * 1024 * 1024;

    /// <summary>
    /// Whether a path written in a mod (with <c>/</c> between folders) stays inside the mod: relative, no drive, no root, no
    /// <c>..</c> step.
    /// </summary>
    public static bool IsSafeRelative(string path)
    {
        if (path.Length == 0 || path[0] is '/' or '\\' || path.Contains(':', StringComparison.Ordinal))
        {
            return false;
        }
        return path.Replace('\\', '/').Split('/').All(part => part != "..");
    }

    /// <summary>Why a JSON or Fluent file of a mod is not read (too large), or null.</summary>
    public static string? TextFileProblem(string path)
    {
        var info = new FileInfo(path);
        return info.Exists && info.Length > MaxTextFileBytes
            ? $"{info.Name} is larger than {MaxTextFileBytes / (1024 * 1024)} MB: it is not read"
            : null;
    }

    /// <summary>
    /// A mod's files as the content hash and the size limit see them: every file under the folder, as a path relative to it with
    /// <c>/</c>, in ordinal order. Links (a file or folder that leads elsewhere) are left out, never followed.
    /// </summary>
    public static IReadOnlyList<(string Path, FileInfo File)> Files(string modFolder)
    {
        var root = new DirectoryInfo(modFolder);
        var found = new List<(string, FileInfo)>();
        void Walk(DirectoryInfo folder, string prefix)
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if (entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    continue;
                }
                if (entry is DirectoryInfo sub)
                {
                    Walk(sub, prefix + sub.Name + "/");
                }
                else if (entry is FileInfo file)
                {
                    found.Add((prefix + file.Name, file));
                }
            }
        }
        if (root.Exists)
        {
            Walk(root, "");
        }
        found.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
        return found;
    }

    /// <summary>The links in a mod's folder (relative paths): never followed, so whatever they lead to is not part of the mod.</summary>
    public static IReadOnlyList<string> Links(string modFolder)
    {
        var links = new List<string>();
        var root = new DirectoryInfo(modFolder);
        void Walk(DirectoryInfo folder, string prefix)
        {
            foreach (var entry in folder.EnumerateFileSystemInfos())
            {
                if (entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
                {
                    links.Add(prefix + entry.Name);
                }
                else if (entry is DirectoryInfo sub)
                {
                    Walk(sub, prefix + sub.Name + "/");
                }
            }
        }
        if (root.Exists)
        {
            Walk(root, "");
        }
        return links;
    }

    /// <summary>
    /// The folders of a mod's kinds of content (mod spec §3): a kind is held when one of its folders holds a file. <c>rules.json</c>
    /// holds the rules kind.
    /// </summary>
    private static readonly (string Folder, string Kind)[] KindFolders =
    [
        ("pictures", "pictures"), ("figures", "pictures"), ("sound", "sound"), ("fonts", "fonts"), ("capitals", "fonts"), ("text", "text"),
        ("interface", "interface"), ("records", "records"), ("world", "world"),
    ];

    /// <summary>The kinds of content a mod's folder holds by its files (the cards' own uses are read from mod.json, Simulation's ModContents).</summary>
    public static IReadOnlySet<string> KindsOnDisk(string modFolder)
    {
        var held = new HashSet<string>(StringComparer.Ordinal);
        if (!Directory.Exists(modFolder))
        {
            return held;
        }
        foreach (var (sub, kind) in KindFolders)
        {
            var path = Path.Combine(modFolder, sub);
            if (Directory.Exists(path) && Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Any())
            {
                held.Add(kind);
            }
        }
        if (File.Exists(Path.Combine(modFolder, "rules.json")))
        {
            held.Add("rules");
        }
        return held;
    }

    /// <summary>The names of the files and folders at the top of a mod's folder, in ordinal order (none when it is not there).</summary>
    public static IReadOnlyList<string> TopEntries(string modFolder) =>
        Directory.Exists(modFolder)
            ? [.. Directory.EnumerateFileSystemEntries(modFolder).Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Whether the mod's folder is on disk (a mod read from a text alone, as tests do, has none).</summary>
    public static bool IsOnDisk(string modFolder) => Directory.Exists(modFolder);

    /// <summary>The mod's content hash (<see cref="ContentHash"/>), or empty when its folder is not on disk.</summary>
    public static string ContentHashIfOnDisk(string modFolder) => Directory.Exists(modFolder) ? ContentHash(modFolder) : "";

    /// <summary>The size of all of a mod's files (links not followed).</summary>
    public static long Size(string modFolder) => Files(modFolder).Sum(f => f.File.Length);

    /// <summary>
    /// Whether a file is left out of the content hash: the people's files (README*, LICENSE* at the top), the scenario tests
    /// (<c>tests/</c>, never loaded by the game) and the packing list (CONTENTS.sha256), so a folder and its zip hash the same.
    /// </summary>
    public static bool OutsideHash(string relativePath) =>
        relativePath.StartsWith("tests/", StringComparison.OrdinalIgnoreCase)
        || !relativePath.Contains('/', StringComparison.Ordinal)
            && (relativePath.StartsWith("README", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("LICENSE", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("LICENCE", StringComparison.OrdinalIgnoreCase)
                || string.Equals(relativePath, ModZips.ContentsFile, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The mod's content hash (mod spec §8; a choice taken without a question, the loader's design note): SHA-256 over its files in
    /// ordinal order of their relative paths, each as its path (UTF-8), a zero byte, its length (8 bytes, little-endian) and its
    /// bytes; the files of <see cref="OutsideHash"/> left out. Lowercase hex, 64 characters.
    /// </summary>
    public static string ContentHash(string modFolder)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<byte> length = stackalloc byte[8];
        var buffer = new byte[81920];
        foreach (var (path, file) in Files(modFolder))
        {
            if (OutsideHash(path))
            {
                continue;
            }
            hash.AppendData(Encoding.UTF8.GetBytes(path));
            hash.AppendData([0]);
            BitConverter.TryWriteBytes(length, file.Length);
            if (!BitConverter.IsLittleEndian)
            {
                length.Reverse();
            }
            hash.AppendData(length);
            using var stream = file.OpenRead();
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.AppendData(buffer, 0, read);
            }
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
