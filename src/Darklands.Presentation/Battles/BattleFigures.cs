using Darklands.Content.Formats.Battles;

namespace Darklands.Presentation.Battles;

/// <summary>
/// The played mods' battle figures (release 1.3, battle seam Q1 to Q3; docs/modding/FIGURES.md): for an enemy's sheet and one of its
/// animation files, the game's animation with the mod's frames laid in from <c>figures/&lt;type&gt;/&lt;file&gt;.png</c> (the file's name
/// without the picture code: WKSW.png for E02WKSW). Every rule value of the animation stays the game's, so the fight is the game's.
/// A PNG is read once; one that is missing keeps the game's frames, one that cannot be read or does not fit the game's grid
/// (<see cref="FigureGrid"/>) is told once and keeps them too.
/// </summary>
/// <remarks>
/// A palette PNG is drawn by its indices (the game's 256 colours; the 16 colours of an enemy's scheme follow its sheet's scheme, so
/// the variants differ as the game's do). Any other PNG is drawn in the nearest of the colours the battle shows when it is first
/// drawn; a pixel at least half transparent is transparent.
/// Not in the original: the 1.3 mods' battle figures (only seen: nothing the game decides reads them).
/// </remarks>
public sealed class BattleFigures(IReadOnlyDictionary<int, string> sheets, Action<string>? log = null)
{
    /// <summary>How the program reads a palette PNG's indices (null for another kind of PNG): set by the hosts, whose PNG reader it is.</summary>
    public static Func<string, (int Width, int Height, byte[] Indices)?>? ReadIndexed { get; set; }

    /// <summary>No figures (the game without mods, or mods without figures).</summary>
    public static BattleFigures None { get; } = new(new Dictionary<int, string>());

    private readonly Dictionary<(int Sheet, string File), CombatAnimation?> _made = [];

    /// <summary>Whether any sheet is redrawn.</summary>
    public bool Any => sheets.Count > 0;

    /// <summary>
    /// The animation to draw for sheet <paramref name="sheet"/>'s file <paramref name="file"/> (its name without the picture code:
    /// "WKSW", "DY"): the game's <paramref name="game"/> with a mod's frames, or <paramref name="game"/> itself. <paramref name="color"/>
    /// gives the battle's colours (ARGB) for a PNG that is not a palette PNG.
    /// </summary>
    public CombatAnimation Drawn(int sheet, string file, CombatAnimation game, Func<int, uint> color)
    {
        if (!sheets.TryGetValue(sheet, out var folder))
        {
            return game;
        }
        if (!_made.TryGetValue((sheet, file), out var made))
        {
            made = Make(Path.Combine(folder, file + ".png"), game, color);
            _made[(sheet, file)] = made;
        }
        return made ?? game;
    }

    private CombatAnimation? Make(string path, CombatAnimation game, Func<int, uint> color)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            var grid = FigureGrid.Of(game);
            var (width, height, indices) = Read(path, color);
            if (grid.Problem(width, height, indices) is { } problem)
            {
                log?.Invoke($"figures: {path} {problem}; the game's figure is drawn");
                return null;
            }
            return grid.Redrawn(indices);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            log?.Invoke($"figures: {path} cannot be read ({e.Message}); the game's figure is drawn");
            return null;
        }
    }

    /// <summary>The PNG as palette indices: a palette PNG's own, any other's nearest battle colour (0 where it is transparent).</summary>
    private static (int Width, int Height, byte[] Indices) Read(string path, Func<int, uint> color)
    {
        if (ReadIndexed?.Invoke(path) is { } indexed)
        {
            return indexed;
        }
        if (Graphics.ModPictures.ReadImage is not { } read)
        {
            throw new InvalidDataException("the program cannot read PNG files here");
        }
        var (width, height, argb) = read(path);
        var indices = new byte[argb.Length];
        var nearest = new Dictionary<uint, byte>();
        for (var i = 0; i < argb.Length; i++)
        {
            var pixel = argb[i];
            if (pixel >> 24 < 0x80)
            {
                continue;
            }
            if (!nearest.TryGetValue(pixel & 0xFFFFFF, out var index))
            {
                index = Nearest(pixel, color);
                nearest[pixel & 0xFFFFFF] = index;
            }
            indices[i] = index;
        }
        return (width, height, indices);
    }

    /// <summary>The battle colour nearest to <paramref name="pixel"/> (1 to 255: 0 is transparent).</summary>
    private static byte Nearest(uint pixel, Func<int, uint> color)
    {
        var (best, distance) = (1, long.MaxValue);
        for (var i = 1; i < 256; i++)
        {
            var c = color(i);
            long dr = (int)(pixel >> 16 & 0xFF) - (int)(c >> 16 & 0xFF), dg = (int)(pixel >> 8 & 0xFF) - (int)(c >> 8 & 0xFF), db = (int)(pixel & 0xFF) - (int)(c & 0xFF);
            var d = dr * dr + dg * dg + db * db;
            if (d < distance)
            {
                (best, distance) = (i, d);
            }
        }
        return (byte)best;
    }
}
