using System.Text.Json;

namespace Darklands.Content;

/// <summary>What an older pack folder holds, read as a cosmetic mod (mod spec §3.2): its name and its kinds.</summary>
/// <param name="Name">The pack.json's "name", else the folder's name.</param>
/// <param name="Pictures">It holds PNG pictures (a picture pack: replacements named after the game's pictures, or a pack.json map).</param>
/// <param name="Sound">It holds music or sounds (OGG, WAV, MIDI, an audio.json): a sound pack.</param>
/// <param name="Language">The language a translation pack's pack.json names (its Fluent files under text/&lt;language&gt;), else null.</param>
/// <param name="Fonts">A font pack: a pack.json without a language, with its fonts in fonts/.</param>
public sealed record PackContents(string Name, bool Pictures, bool Sound, string? Language, bool Fonts)
{
    /// <summary>The kinds of mod spec §4 it holds, in the spec's order.</summary>
    public IReadOnlyList<string> Kinds =>
        [.. new[] { ("pictures", Pictures), ("sound", Sound), ("fonts", Fonts), ("text", Language is not null) }.Where(k => k.Item2).Select(k => k.Item1)];
}

/// <summary>
/// The four kinds of pack of 1.2 (pictures, sound, a translation, fonts: docs/PACKS.md) as mods (mod spec §3.2, loader question 6):
/// a folder without mod.json that holds a pack is a cosmetic mod with its folder's name as id. And where a played mod's pictures and
/// sound are read as layers over the packs the settings name: a pack folder itself, a mod's <c>pictures/</c> and <c>sound/</c>.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L2).
public static class ModPacks
{
    /// <summary>A pack's manifest (a picture pack's map, a translation's language, a font pack's mark).</summary>
    public const string ManifestName = "pack.json";

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    // the folders of a translation or font pack, whose pictures (font sheets, capitals) are not replacements of the game's pictures
    private static readonly string[] NotPictures = ["fonts", "capitals", "text", "interface"];

    /// <summary>
    /// What a folder without mod.json holds as a pack; null when it holds none (no pictures, sound, translation nor fonts).
    /// <paramref name="evenWithManifest"/>: a mod's folder too (a spec-1 mod without cards that is a translation or fonts, with the
    /// pack.json of one).
    /// </summary>
    public static PackContents? Read(string folder, bool evenWithManifest = false)
    {
        if (!Directory.Exists(folder) || !evenWithManifest && File.Exists(Path.Combine(folder, ModFolders.ManifestName)))
        {
            return null;
        }
        try
        {
            var (name, language, fontsMark) = Manifest(folder);
            var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(f => (Top: Path.GetRelativePath(folder, f).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0], Ext: Path.GetExtension(f).ToLowerInvariant()))
                .ToList();
            var pictures = files.Any(f => f.Ext == ".png" && !NotPictures.Contains(f.Top, StringComparer.OrdinalIgnoreCase));
            var sound = files.Any(f => f.Ext is ".ogg" or ".wav" or ".mid" or ".midi") || File.Exists(Path.Combine(folder, "audio.json"));
            var translation = language is not null && Directory.Exists(Path.Combine(folder, "text", language)) ? language : null;
            var fonts = translation is null && File.Exists(Path.Combine(folder, ManifestName)) && (fontsMark || Directory.Exists(Path.Combine(folder, "fonts")));
            return pictures || sound || translation is not null || fonts
                ? new PackContents(name ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), pictures, sound, translation, fonts)
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The folder a played mod's pictures are read from as a picture pack: a pack folder itself, else its <c>pictures/</c>; null: none.</summary>
    public static string? PictureLayer(string modFolder, bool isPack) => Layer(modFolder, isPack, "pictures");

    /// <summary>The folder a played mod's music and sounds are read from as a sound pack: a pack folder itself, else its <c>sound/</c>; null: none.</summary>
    public static string? SoundLayer(string modFolder, bool isPack) => Layer(modFolder, isPack, "sound");

    private static string? Layer(string modFolder, bool isPack, string sub)
    {
        var folder = isPack ? modFolder : Path.Combine(modFolder, sub);
        return Directory.Exists(folder) ? folder : null;
    }

    // the pack.json's name, language and "fonts": true (none of them when it is missing or cannot be read)
    private static (string? Name, string? Language, bool Fonts) Manifest(string folder)
    {
        var path = Path.Combine(folder, ManifestName);
        if (!File.Exists(path) || ModLimits.TextFileProblem(path) is not null)
        {
            return (null, null, false);
        }
        try
        {
            using var json = JsonDocument.Parse(File.ReadAllText(path), Options);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return (null, null, false);
            }
            string? Text(string field) => root.TryGetProperty(field, out var value) && value.ValueKind == JsonValueKind.String
                && value.GetString() is { Length: > 0 } text ? text : null;
            var language = Text("language") is { } tag && tag.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? tag : null;
            var fonts = root.TryGetProperty("fonts", out var mark) && mark.ValueKind == JsonValueKind.True;
            return (Text("name"), language, fonts);
        }
        catch (JsonException)
        {
            return (null, null, false);
        }
    }
}
