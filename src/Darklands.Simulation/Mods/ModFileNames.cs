namespace Darklands.Simulation.Mods;

/// <summary>A mod's own picture for a card (docs/MODS.md "picture"), checked by name only: the file is read when the card shows.</summary>
/// <param name="Name">The public name, <c>mod:&lt;id&gt;/&lt;path&gt;</c> with <c>/</c> between folders (also the picture's asset name on the screen).</param>
/// <param name="Path">The file on disk, inside the mod's folder.</param>
/// <param name="SmallPath">A hand-made 320x200 version (<c>"smallPicture"</c>), used instead of the one the game makes; null: none.</param>
/// <param name="Fallback">The game picture shown when the file is missing or refused (<c>"pictureFallback"</c>); "": a blank card.</param>
/// <param name="LightText">The card's text is white, for a dark picture (<c>"lightText"</c>); otherwise black.</param>
public sealed record ModPicture(string Name, string Path, string? SmallPath, string Fallback, bool LightText);

/// <summary>
/// The names of a mod's own files (mod spec §5): <c>mod:&lt;id&gt;/&lt;path&gt;</c>, for example
/// <c>mod:wayside-shrine/pictures/shrine.png</c>. A name only ever reaches a file inside the folder of the mod that writes it:
/// its id must be that mod's own, and its path cannot leave the folder (no <c>..</c> above it, no drive or root).
/// </summary>
/// <remarks>
/// New code (modding, no original). Checking a name never touches the disk (the rules get their files' text from Content): whether
/// the file is there, and whether it can be read, is found out where it is used (the card screen, the sound pack).
/// </remarks>
public static class ModFileNames
{
    /// <summary>What every name of a mod's file starts with.</summary>
    public const string Prefix = "mod:";

    /// <summary>The picture files a card may name.</summary>
    public static readonly IReadOnlyList<string> PictureExtensions = [".png"];

    /// <summary>The sound files a card may play as an effect (music may also be MIDI).</summary>
    public static readonly IReadOnlyList<string> SoundExtensions = [".ogg", ".wav"];

    /// <summary>The music files a card may name.</summary>
    public static readonly IReadOnlyList<string> MusicExtensions = [".ogg", ".wav", ".mid", ".midi"];

    /// <summary>Whether a text is a mod file's name (starts with <c>mod:</c>, in any case).</summary>
    public static bool IsModName(string? text) => text is not null && text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The file a name of mod <paramref name="modId"/> stands for, in its <paramref name="folder"/>, and the name written the
    /// usual way (<c>mod:</c>, the id as the mod's, <c>/</c> between folders); or the reason it cannot be used.
    /// </summary>
    /// <param name="extensions">The file types allowed (lower case, with the dot).</param>
    public static (string Name, string Path)? Resolve(string folder, string modId, string name, IReadOnlyList<string> extensions, out string? problem)
    {
        problem = null;
        if (!IsModName(name))
        {
            problem = $"\"{name}\" is not a name of the mod's own files (mod:{modId}/<path>)";
            return null;
        }
        var rest = name[Prefix.Length..].Replace('\\', '/');
        var slash = rest.IndexOf('/');
        if (slash <= 0 || slash == rest.Length - 1)
        {
            problem = $"\"{name}\" needs the mod's id and a file: mod:{modId}/<path>";
            return null;
        }
        var id = rest[..slash];
        var path = rest[(slash + 1)..];
        if (!string.Equals(id, modId, StringComparison.OrdinalIgnoreCase))
        {
            // the id is the folder's name: a mod copied under another name (say example-mod-wayside-shrine) must be renamed back
            problem = $"\"{name}\" names the files of \"{id}\", but this mod's id (its folder's name) is \"{modId}\"; a mod uses only its own files: name the folder \"{id}\" or write mod:{modId}/...";
            return null;
        }
        // a rooted path or one that climbs out of the folder is refused, whatever the disk holds
        if (path.StartsWith('/') || path.Contains(':') || path.Split('/').Any(part => part is ".." or ""))
        {
            problem = $"\"{name}\" is outside the mod's folder";
            return null;
        }
        var root = System.IO.Path.GetFullPath(folder).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar)
            + System.IO.Path.DirectorySeparatorChar;
        var file = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, path.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            problem = $"\"{name}\" is outside the mod's folder";
            return null;
        }
        var extension = System.IO.Path.GetExtension(file).ToLowerInvariant();
        if (!extensions.Contains(extension))
        {
            // the types in words (.midi is .mid's other spelling, not named apart)
            var shown = extensions.Where(e => e != ".midi").ToList();
            problem = $"\"{name}\" must be a {string.Join(", ", shown.Take(shown.Count - 1))}{(shown.Count > 1 ? " or " : "")}{shown[^1]} file";
            return null;
        }
        return ($"{Prefix}{modId}/{path}", file);
    }
}
