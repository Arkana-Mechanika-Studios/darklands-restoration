using System.Text.Json;
using Darklands.Platform;

namespace Darklands.Presentation;

/// <summary>
/// A pack's fonts (docs/LOCALISATION.md, font packs): <c>fonts/slot1.json</c> .. <c>fonts/slot3.json</c> with their pictures, each the
/// game's font slot it replaces (<see cref="BitmapFont"/>). In a translation pack, or a pack of its own (<c>pack.json</c> with
/// <c>"fonts": true</c>). Its fonts have their own metrics: they are used with a translation, never with Classic's English.
/// </summary>
// Not in the original: the 1.1 font packs (L-6b, set 1).
public static class FontPack
{
    /// <summary>
    /// How the program reads a font's picture (width, height, one alpha byte a pixel): set by the hosts (the PNG reader is theirs);
    /// null: a pack's fonts cannot be read and the game's are used.
    /// </summary>
    public static Func<string, (int Width, int Height, byte[] Alpha)>? ReadImage { get; set; }

    /// <summary>
    /// How the program reads a slot's TrueType / OpenType font (a <c>slotN.json</c> naming <c>"ttf"</c>): set by the hosts (the
    /// rasteriser is theirs, Rendering's TtfFont); null: such a font cannot be used and the game's is.
    /// </summary>
    public static Func<string, (IFont? Font, string? Problem)>? LoadScalable { get; set; }

    /// <summary>The folder of a pack's fonts.</summary>
    public const string Folder = "fonts";

    /// <summary>The fonts in <paramref name="pack"/>'s <c>fonts</c> folder by slot (none: empty); what is wrong goes to <paramref name="report"/>.</summary>
    public static IReadOnlyDictionary<int, IFont> Load(string pack, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(report);
        var fonts = new Dictionary<int, IFont>();
        var folder = Path.Combine(pack, Folder);
        if (!Directory.Exists(folder))
        {
            return fonts;
        }
        for (var slot = 1; slot <= 3; slot++)
        {
            var json = Path.Combine(folder, $"slot{slot}.json");
            if (!File.Exists(json))
            {
                continue;
            }
            if (NamesTrueType(json))
            {
                var (scalable, why) = LoadScalable?.Invoke(json) ?? (null, $"{json}: this program cannot draw TrueType fonts");
                if (scalable is not null)
                {
                    fonts[slot] = scalable;
                }
                else
                {
                    report($"font pack: {why}; the game's font {slot} is used");
                }
                continue;
            }
            if (ReadImage is not { } read)
            {
                report($"font pack: {json}: this program cannot read the fonts' pictures; the game's font {slot} is used");
                continue;
            }
            if (BitmapFont.Load(json, read, out var problem) is { } font)
            {
                fonts[slot] = font;
            }
            else
            {
                report($"font pack: {problem}; the game's font {slot} is used");
            }
        }
        return fonts;
    }

    /// <summary>The least a font slot's layout line may be, in game pixels.</summary>
    public const int LeastLayoutLine = 6;

    /// <summary>The most a font slot's layout line may be, in game pixels.</summary>
    public const int MostLayoutLine = 24;

    /// <summary>
    /// The layout line of each font slot of <paramref name="pack"/> that gives one (<c>fonts/slotN.json</c>:
    /// <c>"layout": {"line": 9}</c>, plan 16a): the height the screens' rows take for the texts of that slot when it is taller than
    /// theirs (a pixel CJK face on a grid of 8, 10 or 12). None given: the screens keep the original's rows. What is wrong goes to
    /// <paramref name="report"/> and the slot gives none.
    /// </summary>
    // Not in the original: the 1.2 CJK pixel fonts (plan 16a, GitHub issue 5).
    public static IReadOnlyDictionary<int, int> LayoutLines(string pack, Action<string> report)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(report);
        var lines = new Dictionary<int, int>();
        for (var slot = 1; slot <= 3; slot++)
        {
            var json = Path.Combine(pack, Folder, $"slot{slot}.json");
            if (File.Exists(json) && ReadLayoutLine(json, report) is { } line)
            {
                lines[slot] = line;
            }
        }
        return lines;
    }

    /// <summary>
    /// The layout line a slot's file gives (its <c>"layout"</c>), or null: none given, or a wrong one (said to
    /// <paramref name="report"/>). A file that cannot be read or parsed gives none here: the font's own loading says what is wrong
    /// with it (<see cref="Load"/>), so it is not said twice.
    /// </summary>
    private static int? ReadLayoutLine(string json, Action<string> report)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(File.ReadAllText(json), ReadingOptions);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("layout", out var layout))
            {
                // no "layout": the screens keep the original's rows for this slot
                return null;
            }
            if (LineOf(layout) is { } line)
            {
                return line;
            }
            report($"font pack: {json}: \"layout\" needs \"line\", a whole number of pixels from {LeastLayoutLine} to {MostLayoutLine}; the screens keep their rows");
            return null;
        }
    }

    /// <summary>How a slot's file is read: comments and trailing commas allowed, as in the fonts' own reading.</summary>
    private static readonly JsonDocumentOptions ReadingOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The "line" of a slot's "layout" object when it is a whole number within the limits; else null.</summary>
    private static int? LineOf(JsonElement layout)
    {
        if (layout.ValueKind != JsonValueKind.Object || !layout.TryGetProperty("line", out var line))
        {
            return null;
        }
        if (!line.TryGetInt32(out var value) || value < LeastLayoutLine || value > MostLayoutLine)
        {
            return null;
        }
        return value;
    }

    // a slot's file names a TrueType / OpenType font ("ttf") rather than a picture
    private static bool NamesTrueType(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(json), ReadingOptions);
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("ttf", out _);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return false;
        }
    }
}
