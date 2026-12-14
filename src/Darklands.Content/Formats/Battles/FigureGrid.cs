namespace Darklands.Content.Formats.Battles;

/// <summary>
/// A mod's battle figure for one animation file (release 1.3, battle seam Q2): the frames of the game's animation laid out as one
/// picture of palette indices, a row per facing (0 back view, 2 right, 4 towards the viewer, 6 left) and a column per frame, every
/// cell as large as the largest frame. The mod draws over this grid and the battle takes its frames in place of the game's: the
/// animation's rule data (header, steps, sizes, frame count, foot points) stay the game's, so the figure fights exactly as the game's.
/// </summary>
/// <remarks>
/// Index 0 is transparent, as in the game's frames. A frame keeps to its facing's box: its width (the animation's, or the widest of
/// the game's frames of that facing) and the cell's height; a pixel outside it is refused, so a redrawn figure covers no more of the
/// battlefield than the game's.
/// Not in the original: the 1.3 mods' battle figures.
/// </remarks>
public sealed class FigureGrid
{
    private FigureGrid(CombatAnimation animation)
    {
        Animation = animation;
        FacingWidths = new int[8];
        CellHeight = animation.Height;
        for (var facing = 0; facing < 8; facing++)
        {
            FacingWidths[facing] = animation.Widths[facing];
            for (var frame = 0; frame < animation.FrameCount; frame++)
            {
                var sprite = animation.Frame(frame, facing);
                CellHeight = Math.Max(CellHeight, sprite.RowCount);
                for (var row = 0; row < sprite.RowCount; row++)
                {
                    var (x, pixels) = sprite.Row(row);
                    if (pixels.Length > 0)
                    {
                        FacingWidths[facing] = Math.Max(FacingWidths[facing], x + pixels.Length);
                    }
                }
            }
        }
        CellWidth = Math.Max(1, FacingWidths.Max());
        CellHeight = Math.Max(1, CellHeight);
    }

    /// <summary>The game's animation the grid is laid out from.</summary>
    public CombatAnimation Animation { get; }

    /// <summary>The width of a facing's box: the animation's width for it, or the widest of its frames.</summary>
    public int[] FacingWidths { get; }

    /// <summary>The width of every cell: the widest facing.</summary>
    public int CellWidth { get; }

    /// <summary>The height of every cell: the animation's height, or the tallest frame.</summary>
    public int CellHeight { get; }

    /// <summary>The picture's width: a cell per frame.</summary>
    public int Width => CellWidth * Animation.FrameCount;

    /// <summary>The picture's height: a cell per facing.</summary>
    public int Height => CellHeight * 8;

    /// <summary>The grid of the game's animation <paramref name="animation"/>.</summary>
    public static FigureGrid Of(CombatAnimation animation) => new(animation);

    /// <summary>The game's frames as the grid's palette indices (row by row, <see cref="Width"/> a row; 0 transparent): the template.</summary>
    public byte[] Indices()
    {
        var indices = new byte[Width * Height];
        for (var facing = 0; facing < 8; facing++)
        {
            for (var frame = 0; frame < Animation.FrameCount; frame++)
            {
                var sprite = Animation.Frame(frame, facing);
                for (var row = 0; row < sprite.RowCount; row++)
                {
                    var (x, pixels) = sprite.Row(row);
                    var at = (facing * CellHeight + row) * Width + frame * CellWidth + x;
                    pixels.CopyTo(indices, at);
                }
            }
        }
        return indices;
    }

    /// <summary>
    /// What is wrong with a picture of <paramref name="width"/> x <paramref name="height"/> indices as this grid: its size, or a pixel
    /// outside a facing's box (the first one found); null when it fits.
    /// </summary>
    public string? Problem(int width, int height, ReadOnlySpan<byte> indices)
    {
        if (width != Width || height != Height)
        {
            return $"is {width}x{height} pixels; the game's figure is {Width}x{Height} ({Animation.FrameCount} frames of {CellWidth}x{CellHeight}, a row per facing)";
        }
        for (var y = 0; y < height; y++)
        {
            var facing = y / CellHeight;
            for (var x = 0; x < width; x++)
            {
                if (indices[y * width + x] != 0 && x % CellWidth >= FacingWidths[facing])
                {
                    return $"has a pixel at ({x}, {y}), outside the box of facing {facing} ({FacingWidths[facing]} pixels wide)";
                }
            }
        }
        return null;
    }

    /// <summary>
    /// The game's animation with its frames taken from <paramref name="indices"/> (a picture that fits: <see cref="Problem"/> null);
    /// every rule value stays the game's.
    /// </summary>
    public CombatAnimation Redrawn(ReadOnlySpan<byte> indices, string? assetName = null)
    {
        var frames = new RowRunSprite[Animation.FrameCount * 8];
        for (var frame = 0; frame < Animation.FrameCount; frame++)
        {
            for (var facing = 0; facing < 8; facing++)
            {
                var rows = new (int X, byte[] Pixels)[CellHeight];
                for (var row = 0; row < CellHeight; row++)
                {
                    var line = indices.Slice((facing * CellHeight + row) * Width + frame * CellWidth, FacingWidths[facing]);
                    var first = line.IndexOfAnyExcept((byte)0);
                    rows[row] = first < 0 ? (0, []) : (first, line[first..(line.LastIndexOfAnyExcept((byte)0) + 1)].ToArray());
                }
                frames[frame * 8 + facing] = RowRunSprite.FromRows(FacingWidths[facing], CellHeight, rows,
                    assetName is null ? null : $"{assetName}#{frame}.{facing}");
            }
        }
        return Animation.WithFrames(frames);
    }
}
