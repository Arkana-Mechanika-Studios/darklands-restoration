using System.Globalization;

namespace Darklands.Platform;

/// <summary>
/// The size the travel map's cells are drawn at on the 320x200 frame: a picture pack may declare a bigger one in its
/// <c>pack.json</c> (<c>"map": { "tile": [32, 24] }</c>, docs/PACKS.md). Display only: the game's own view of the map (the
/// marker, the scrolling, the cell buffer the steps and the camp read, the mouse target) keeps the original's numbers whatever
/// the geometry; only the drawing follows it.
/// </summary>
/// <remarks>
/// <para>The map is a grid of overlapping cells: a cell <see cref="CellWidth"/> by <see cref="CellHeight"/>, a row every
/// <see cref="RowStep"/> pixels down (three rows to a cell's height), odd rows shifted <see cref="OddShift"/> to the right (half a
/// cell). The original's is <see cref="Original"/>: 16 by 12, rows 4 apart, odd rows 8 to the right, the party 13 by 13.</para>
/// <para>A geometry is valid when its width is even and its height a multiple of 3 (the decisions PACKS-Q5), at least 8 by 6 and
/// no larger than the map's area (260 by 184).</para>
/// </remarks>
// Not in the original: the 1.3 map tiles in picture packs (PACKS-Q2..Q7, DESIGN-map-tiles-2026-12-15).
public sealed record TileGeometry
{
    /// <summary>The map's area on the frame (the party panel is left of it, the header above): the same for every geometry.</summary>
    // orig: gfx-rect-copy(..., screen, 0x3C, 0x10) at R030+0x2599..0x25AD: the 260x184 map buffer copied to (60, 16)
    public const int AreaX = 60;

    /// <inheritdoc cref="AreaX"/>
    public const int AreaY = 16;

    /// <inheritdoc cref="AreaX"/>
    public const int AreaWidth = 260;

    /// <inheritdoc cref="AreaX"/>
    public const int AreaHeight = 184;

    /// <summary>The smallest cell a pack may declare.</summary>
    public const int MinimumWidth = 8;

    /// <inheritdoc cref="MinimumWidth"/>
    public const int MinimumHeight = 6;

    /// <summary>The original's geometry: 16x12 cells, rows 4 pixels apart, odd rows 8 to the right, a 13x13 party.</summary>
    // orig: R030+0x1F30 cuts 16x12 icons and 13x13 party sprites; R030+0x20D2 places them at (x - 1) * 16 + odd * 8, (y - 1) * 4
    public static TileGeometry Original { get; } = new(16, 12, 4, 8, 13, 13);

    private TileGeometry(int cellWidth, int cellHeight, int rowStep, int oddShift, int partyWidth, int partyHeight)
    {
        CellWidth = cellWidth;
        CellHeight = cellHeight;
        RowStep = rowStep;
        OddShift = oddShift;
        PartyWidth = partyWidth;
        PartyHeight = partyHeight;
    }

    /// <summary>A cell's width on the frame.</summary>
    public int CellWidth { get; }

    /// <summary>A cell's height on the frame.</summary>
    public int CellHeight { get; }

    /// <summary>How far apart two rows of cells are (a third of the height unless the pack says otherwise).</summary>
    public int RowStep { get; }

    /// <summary>How far odd map rows are shifted to the right (half the width unless the pack says otherwise).</summary>
    public int OddShift { get; }

    /// <summary>The party sprite's width on the frame.</summary>
    public int PartyWidth { get; }

    /// <summary>The party sprite's height on the frame.</summary>
    public int PartyHeight { get; }

    /// <summary>Whether this is the original's geometry (the original's drawing, exact).</summary>
    public bool IsOriginal => Equals(Original);

    /// <summary>The part of the first column left of the area: the cells are drawn from <see cref="AreaX"/> minus this.</summary>
    // orig: 20d2 draws its buffer from (0, 0) and copies it from (8, 8): half a cell across, two rows down
    public int CropX => OddShift;

    /// <inheritdoc cref="CropX"/>
    public int CropY => 2 * RowStep;

    /// <summary>The columns of cells drawn to cover the area (17 for the original's).</summary>
    public int Columns => (AreaWidth + CropX + CellWidth - 1) / CellWidth;

    /// <summary>The rows of cells drawn to cover the area (48 for the original's).</summary>
    public int Rows => (AreaHeight + CropY + RowStep - 1) / RowStep;

    /// <summary>A frame length of <paramref name="logical"/> map pixels across (the original's 16 to a cell), rounded down.</summary>
    public int ScaleX(int logical) => FloorDiv(logical * CellWidth, Original.CellWidth);

    /// <summary>A frame length of <paramref name="logical"/> map pixels down (the original's 4 to a row), rounded down.</summary>
    public int ScaleY(int logical) => FloorDiv(logical * RowStep, Original.RowStep);

    /// <summary>The map pixels across of a frame length (the inverse of <see cref="ScaleX"/>), rounded down.</summary>
    public int UnscaleX(int frame) => FloorDiv(frame * Original.CellWidth, CellWidth);

    /// <summary>The map pixels down of a frame length (the inverse of <see cref="ScaleY"/>), rounded down.</summary>
    public int UnscaleY(int frame) => FloorDiv(frame * Original.RowStep, RowStep);

    private static int FloorDiv(int a, int b) => a >= 0 ? a / b : -((-a + b - 1) / b);

    /// <summary>
    /// A geometry from a pack's numbers, or null with the reason when they break a rule: <paramref name="rowStep"/> defaults to a
    /// third of the height, <paramref name="oddShift"/> to half the width, the party to 13/16 of the width by 13/12 of the height.
    /// </summary>
    public static TileGeometry? Create(int width, int height, int? rowStep, int? oddShift, (int Width, int Height)? party, out string? problem)
    {
        problem = null;
        if (width <= 0 || height <= 0)
        {
            problem = "the tile's width and height must be whole numbers above 0";
        }
        else if (width % 2 != 0)
        {
            problem = $"the tile's width {width} must be even (odd rows are shifted by half a tile)";
        }
        else if (height % 3 != 0)
        {
            problem = $"the tile's height {height} must be a multiple of 3 (rows are a third of a tile apart)";
        }
        else if (width < MinimumWidth || height < MinimumHeight)
        {
            problem = $"the tile {width}x{height} is smaller than {MinimumWidth}x{MinimumHeight}";
        }
        else if (width > AreaWidth || height > AreaHeight)
        {
            problem = $"the tile {width}x{height} is larger than the map's area ({AreaWidth}x{AreaHeight})";
        }
        var step = rowStep ?? height / 3;
        var shift = oddShift ?? width / 2;
        var (partyWidth, partyHeight) = party ?? ((int)Math.Round(13.0 * width / 16, MidpointRounding.AwayFromZero), (int)Math.Round(13.0 * height / 12, MidpointRounding.AwayFromZero));
        if (problem is null && (step <= 0 || step > height))
        {
            problem = $"rowStep {step} must be above 0 and at most the tile's height";
        }
        else if (problem is null && (shift < 0 || shift >= width))
        {
            problem = $"oddShift {shift} must be 0 or more and less than the tile's width";
        }
        else if (problem is null && (partyWidth <= 0 || partyHeight <= 0 || partyWidth > 4 * width || partyHeight > 4 * height))
        {
            problem = $"the party {partyWidth}x{partyHeight} must be above 0 and at most four tiles each way";
        }
        return problem is null ? new TileGeometry(width, height, step, shift, partyWidth, partyHeight) : null;
    }

    /// <summary>The geometry as a recording keeps it (<c>map.geometry</c>): <c>32x24/8/16/26x26</c> (tile, row step, odd shift, party).</summary>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{CellWidth}x{CellHeight}/{RowStep}/{OddShift}/{PartyWidth}x{PartyHeight}");

    /// <summary>The geometry <see cref="ToString"/> wrote; null when the text is not one or breaks a rule.</summary>
    public static TileGeometry? Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length != 4 || Pair(parts[0]) is not { } tile || !Whole(parts[1], out var step) || !Whole(parts[2], out var shift)
            || Pair(parts[3]) is not { } party)
        {
            return null;
        }
        return Create(tile.Item1, tile.Item2, step, shift, party, out _);

        static (int, int)? Pair(string text) =>
            text.Split('x') is [var a, var b] && Whole(a, out var x) && Whole(b, out var y) ? (x, y) : null;

        static bool Whole(string text, out int value) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}

/// <summary>How a picture pack's map tiles follow the seasons (<c>"seasons"</c> in the pack's <c>map</c>, docs/PACKS.md).</summary>
// Not in the original: PACKS-Q7.
public enum MapSeasonMode
{
    /// <summary>The default: season files (<c>&lt;icon&gt;.winter.png</c> ...) chosen by the date; a picture is never recoloured.</summary>
    Files,

    /// <summary>The replacement follows the season's palette change by the colour fit (packs drawn in the original's colours).</summary>
    Palette,
}

/// <summary>
/// The season files of the map's icons: which step of the year the date is in, and which files are tried for it
/// (step, then season, then the base picture).
/// </summary>
/// <remarks>
/// The steps are those of the original's season palette (SeasonPalette.Apply, which reads the same month and day): winter
/// (December to March), spring (April), none from May to August (the base picture is the summer look), <c>autumn1</c> to
/// <c>autumn3</c> in September from the 3rd, 5th and 7th, <c>autumn</c> in October and on 1 and 2 November, <c>autumn4</c> to
/// <c>autumn6</c> in November from the 3rd, 4th and 5th. On 1 and 2 September the palette changes only slightly: the base picture.
/// </remarks>
// Not in the original: PACKS-Q7 and the step names of MAPTILES (DECISIONS-1.3.md).
public static class MapSeasons
{
    /// <summary>The step of month <paramref name="month"/> (0 January) and day <paramref name="day"/> (1..), null for the base picture.</summary>
    // orig: the cases of R030+0x2DD6 (SeasonPalette.Apply): months 11, 0, 1, 2 winter; 3 spring; 8 by day > 2, > 4, > 6; 9; 10 by day > 2, > 3, > 4
    public static string? StepOf(int month, int day) => month switch
    {
        11 or 0 or 1 or 2 => "winter",
        3 => "spring",
        8 => day > 6 ? "autumn3" : day > 4 ? "autumn2" : day > 2 ? "autumn1" : null,
        9 => "autumn",
        10 => day > 4 ? "autumn6" : day > 3 ? "autumn5" : day > 2 ? "autumn4" : "autumn",
        _ => null,
    };

    /// <summary>The season a step belongs to (<c>autumn2</c>: <c>autumn</c>); the step itself for a season.</summary>
    public static string SeasonOf(string step) => step.StartsWith("autumn", StringComparison.Ordinal) ? "autumn" : step;

    /// <summary>The asset names tried for an icon in step <paramref name="step"/>: the step's, the season's, then the icon's own.</summary>
    public static IEnumerable<string> Candidates(string asset, string? step)
    {
        if (step is not null)
        {
            yield return asset + "." + step;
            if (SeasonOf(step) is var season && season != step)
            {
                yield return asset + "." + season;
            }
        }
        yield return asset;
    }
}

/// <summary>
/// The names of the travel map's cut icons (docs/PACKS.md): every one a picture a pack may replace, named after the sheet it is
/// cut from and its row and column there.
/// </summary>
// Not in the original: the names of PACKS-Q2. orig: R030+0x1F30 cuts the sheets (OverlandTiles).
public static class MapIcons
{
    /// <summary>The sheet of terrain codes 1..15 (rows 1..15).</summary>
    public const string FirstSheet = @"PICS\MAPICONS.PIC";

    /// <summary>The sheet of terrain codes 16..31 (rows 0..15); row 12 (code 28) also holds the place icons.</summary>
    public const string SecondSheet = @"PICS\MAPICON2.PIC";

    /// <summary>The party's sprites: 10 direction rows of 8 frames.</summary>
    public const string PartySheet = @"PICS\CHARICON.PIC";

    /// <summary>The owner of the map's background colour (behind transparent pixels); not a picture, nothing replaces it.</summary>
    public const string Background = "map:background";

    /// <summary>The icon of terrain code <paramref name="code"/> (1..31) with neighbour mask <paramref name="mask"/> (0..15).</summary>
    public static string Tile(int code, int mask) => code < 16 ? Cut(FirstSheet, code, mask) : Cut(SecondSheet, code - 16, mask);

    /// <summary>The party sprite of direction row <paramref name="direction"/> (0..9) and frame <paramref name="frame"/> (0..7).</summary>
    public static string Party(int direction, int frame) => Cut(PartySheet, direction, frame);

    /// <summary>A cut cell's name: the sheet's name, <c>#r</c> its row, <c>c</c> its column.</summary>
    public static string Cut(string sheet, int row, int column) => string.Create(CultureInfo.InvariantCulture, $"{sheet}#r{row}c{column}");

    /// <summary>Every icon a pack may replace: 31 terrain rows of 16 (the place icons among them) and the party's 80 sprites.</summary>
    public static IEnumerable<string> All =>
        Enumerable.Range(1, 31).SelectMany(code => Enumerable.Range(0, 16).Select(mask => Tile(code, mask)))
            .Concat(Enumerable.Range(0, 10).SelectMany(direction => Enumerable.Range(0, 8).Select(frame => Party(direction, frame))));

    private static readonly Lock Gate = new();
    private static readonly Dictionary<int, bool> Known = [];

    /// <summary>Whether the <see cref="ScreenOwners"/> id is one of the map's icons or its background (the renderer's map layer draws them).</summary>
    public static bool IsMapOwner(int owner)
    {
        if (owner == 0)
        {
            return false;
        }
        lock (Gate)
        {
            if (!Known.TryGetValue(owner, out var known))
            {
                var name = ScreenOwners.NameOf(owner) ?? "";
                known = name == Background || name.StartsWith(FirstSheet + "#", StringComparison.Ordinal)
                    || name.StartsWith(SecondSheet + "#", StringComparison.Ordinal) || name.StartsWith(PartySheet + "#", StringComparison.Ordinal);
                Known[owner] = known;
            }
            return known;
        }
    }
}
