using Darklands.Content.Formats.Graphics;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Overland;

namespace Darklands.Presentation;

/// <summary>
/// The travel map's pictures: the terrain tiles (code by neighbour mask), the place icons and the party's sprites, each named for
/// picture packs (<see cref="MapIcons"/>: <c>PICS\MAPICON2.PIC#r12c9</c>) and drawn at a <see cref="TileGeometry"/>'s size (the
/// original's 16x12 and 13x13, or a pack's bigger cell, the original's pixels scaled up).
/// </summary>
// orig: R030+0x1F30 (1462:1F30, matched): MAPICONS.PIC rows 1..15 and MAPICON2.PIC rows 0..15 cut into 16x12 icons, CHARICON.PIC into 13x13 sprites at (c * 14 + 1, r * 14 + 1) (10 rows of 8), then mapheada and mapbrs00..21
public sealed class OverlandTiles
{
    private const int TileHeight = 12;
    private const int SpriteSize = 13;

    private readonly IndexedImage[] _tiles = new IndexedImage[32 * 16];
    private readonly IndexedImage[] _party = new IndexedImage[10 * 8];

    /// <summary>The pictures at the original's sizes.</summary>
    public OverlandTiles(IndexedImage first, IndexedImage second, IndexedImage party) : this(first, second, party, TileGeometry.Original)
    {
    }

    /// <summary>The pictures at <paramref name="geometry"/>'s sizes (the original's pixels scaled up when it is bigger).</summary>
    public OverlandTiles(IndexedImage first, IndexedImage second, IndexedImage party, TileGeometry geometry)
    {
        Geometry = geometry;
        for (var code = 1; code < 32; code++)
        {
            var (sheet, sheetRow) = code < 16 ? (first, code) : (second, code - 16);
            for (var mask = 0; mask < 16; mask++)
            {
                _tiles[code * 16 + mask] = Named(Cut(sheet, mask * 16, sheetRow * TileHeight, 16, TileHeight), MapIcons.Tile(code, mask),
                    geometry.CellWidth, geometry.CellHeight);
            }
        }
        // Place icons sit in MAPICON2 row 12, which is also code 28's row.
        for (var direction = 0; direction < 10; direction++)
        {
            for (var frame = 0; frame < 8; frame++)
            {
                _party[direction * 8 + frame] = Named(Cut(party, frame * 14 + 1, direction * 14 + 1, SpriteSize, SpriteSize), MapIcons.Party(direction, frame),
                    geometry.PartyWidth, geometry.PartyHeight);
            }
        }
    }

    /// <summary>The size the pictures are drawn at.</summary>
    public TileGeometry Geometry { get; }

    /// <summary>The icon of terrain <paramref name="code"/> (1..31) with neighbour mask <paramref name="mask"/>.</summary>
    // orig: the icon strip is ICONS[r][c] = R136+0xF92C[r * 16 + c]: MAPICONS rows 1..15 are ICONS[0..14], MAPICON2 rows 0..15 are ICONS[15..30]
    public IndexedImage Tile(int code, int mask) => _tiles[code * 16 + mask];

    /// <summary>The party sprite of a direction row (0 standing, 1 north .. 8 north-west, 9 waiting) and a frame 0..7.</summary>
    // orig: R136+0x100C8[direction][frame] (the table at 2798 of the segment DS:7E4A names)
    public IndexedImage Party(int direction, int frame) => _party[Math.Min(direction, 9) * 8 + frame];

    /// <summary>The picture of a place icon (codes 50 and up).</summary>
    // orig: place icons (codes 50 and up) are R136+0xF92C[code + 382] = ICONS[27][code - 50]
    public IndexedImage Icon(int code) => _tiles[28 * 16 + Math.Min(15, code - Core.World.Terrain.FirstPlaceIcon)];

    /// <summary>
    /// The cut picture under its name (<see cref="MapIcons"/>), at <paramref name="width"/> by <paramref name="height"/> (whole source
    /// pixels, nearest), with its pixels recorded for the renderer's map layer (it draws an icon the pack does not replace from them).
    /// </summary>
    // Not in the original: the names and the sizes of the 1.3 map tiles in picture packs (PACKS-Q2, Q6).
    private static IndexedImage Named(IndexedImage cut, string name, int width, int height)
    {
        var pixels = new byte[width * height];
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                pixels[row * width + column] = cut.Pixels[row * cut.Height / height * cut.Width + column * cut.Width / width];
            }
        }
        var image = new IndexedImage(width, height, pixels, name);
        ScreenOwners.SetPixels(ScreenOwners.IdOf(name, width, height), width, height, pixels);
        return image;
    }

    private static IndexedImage Cut(IndexedImage sheet, int x, int y, int width, int height)
    {
        var pixels = new byte[width * height];
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var sx = x + column;
                var sy = y + row;
                pixels[row * width + column] = sx < sheet.Width && sy < sheet.Height ? sheet.Pixels[sy * sheet.Width + sx] : (byte)0;
            }
        }
        return new IndexedImage(width, height, pixels);
    }
}

/// <summary>
/// The travel screen as the original keeps it: drawn once when the view changes (the map, the header, the clock) and then patched every
/// pass by the party's rectangle, so what the party leaves outside its new rectangle stays on the screen.
/// </summary>
// orig: the screen page 0 of the driver (the window at DS:27F4): R030+0x20D2 draws the map and the header there when the view moved or after a
//   redraw, R030+0x1300 the clock picture when an hour passed, R030+0x16C6 the party's 17 x 21 rectangle every pass of 0c44
// Not in the original (1.3, the map tiles in picture packs): beside the pixels the page records which picture drew each (the frame's
//   owners and texels, as Canvas.Draw does) and the pictures in drawing order (Layer, for the renderer's map layer); a pack's bigger
//   cells (TileGeometry) are drawn by DrawScaled, from the world map around a camera of its own. The original's numbers and pixels
//   are those of DrawMap and DrawParty, untouched.
public sealed class OverlandPage
{
    public const int Left = 60;
    private const int AreaY = 16;
    private const int AreaWidth = 260;
    private const int AreaHeight = 184;

    /// <summary>The map buffer's corner left out of the view: 20d2 draws the cells from (0, 0) of its buffer and copies it from (8, 8) to (60, 16).</summary>
    // orig: gfx-rect-copy(DS:284E, 8, 8, 0x104, 0xB8, screen, 0x3C, 0x10) at R030+0x2599..0x25AD; the view's first cell (column DS:286A, row DS:286E + DS:286C) is drawn at (0 or 8, 0) of the buffer
    private const int BufferCrop = 8;

    // orig: 16c6's own buffer, the window DS:282A (page 1 at (280, 20), 0x37 x 0x32, pictures clipped to its last column 0x37 and row 0x32)
    private const int PatchWidth = 0x38;
    private const int PatchHeight = 0x33;

    /// <summary>
    /// The party's lift in pixels by the pixel row (0..3) and column (0..15) of the marker inside its cell: terrain 16..19 and 20..23 raise
    /// it, the minor river, the tidal marsh and the ford (3, 4, 25) lower it.
    /// </summary>
    // orig: the signed byte tables at 391B (16..19), 38DB (20..23) and 395B (3, 4, 25) of the segments DS:7E44 / DS:7E46 / DS:7E48 name, [fy][fx]
    public static readonly sbyte[] Lift16To19 =
    [
        0, 0, 1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 0, 0,
        1, 1, 2, 2, 3, 3, 3, 3, 3, 3, 2, 3, 2, 2, 1, 1,
        1, 1, 2, 2, 2, 2, 2, 2, 2, 2, 1, 1, 2, 2, 1, 1,
        0, 0, 0, 1, 1, 2, 2, 1, 1, 2, 2, 1, 1, 1, 0, 0,
    ];

    /// <inheritdoc cref="Lift16To19"/>
    public static readonly sbyte[] Lift20To23 =
    [
        0, 0, 1, 1, 2, 2, 2, 3, 3, 2, 2, 2, 1, 1, 0, 0,
        1, 1, 2, 2, 3, 4, 5, 6, 7, 5, 4, 3, 2, 2, 1, 1,
        1, 1, 2, 2, 2, 3, 3, 4, 4, 4, 3, 2, 2, 1, 1, 1,
        0, 0, 0, 1, 1, 2, 2, 2, 2, 2, 2, 1, 1, 1, 0, 0,
    ];

    /// <inheritdoc cref="Lift16To19"/>
    public static readonly sbyte[] LiftRiverMarshFord =
    [
        0, 0, -1, -1, -2, -2, -2, -1, 0, 0, -1, -2, -1, -1, 0, 0,
        -1, -1, -2, -2, -3, -2, -2, -1, -1, -2, -2, -3, -2, -2, -1, -1,
        -1, -1, -2, -2, -2, -1, -1, -2, -2, -2, -1, -1, -2, -2, -1, -1,
        0, 0, 0, -1, -1, -2, -2, -1, -1, -2, -2, -1, -1, -1, 0, 0,
    ];

    private readonly Screen _page = new();
    private readonly Canvas _canvas;
    private readonly byte[] _patch = new byte[PatchWidth * PatchHeight];
    // the owner and texel of each pixel of the party's buffer, carried with the pixels to the page (Not in the original)
    private readonly int[] _patchOwners = new int[PatchWidth * PatchHeight];
    private readonly int[] _patchTexels = new int[PatchWidth * PatchHeight];
    private CellBuffer? _cells;
    private readonly TileGeometry _geometry;

    // the map's pictures as DrawMap drew them, with the cell buffer's row of each (the party is put between them: Layer)
    private readonly List<(int Row, MapLayerItem Item)> _cellItems = [];

    // DrawScaled's camera: the map column and row of its first cell (a pack's geometry follows the marker with it, not the view)
    private int _cameraColumn;
    private int _cameraRow;
    private bool _cameraPlaced;

    /// <summary>A page of the original's geometry.</summary>
    public OverlandPage() : this(TileGeometry.Original)
    {
    }

    /// <summary>A page that draws the map at <paramref name="geometry"/> (the original's: DrawMap and DrawParty; another: DrawScaled).</summary>
    public OverlandPage(TileGeometry geometry)
    {
        _canvas = new Canvas(_page);
        _geometry = geometry;
    }

    /// <summary>The size the map's cells are drawn at.</summary>
    public TileGeometry Geometry => _geometry;

    /// <summary>The season step of the pictures the next <see cref="Layer"/> asks for (<see cref="MapSeasons.StepOf"/>; null: the base pictures).</summary>
    public string? Season { get; set; }

    /// <summary>The map icons' own colours for a pack whose seasons follow the palette (<see cref="MapLayer.OwnPalette"/>); null otherwise.</summary>
    public uint[]? OwnPalette { get; set; }

    /// <summary>The map's pictures in the order the last <see cref="DrawParty"/> or <see cref="DrawScaled"/> drew them (null before).</summary>
    public MapLayer? Layer { get; private set; }

    private static int BackgroundOwner => ScreenOwners.IdOf(MapIcons.Background);

    /// <summary>The page's pixels (only the columns from <see cref="Left"/> on are drawn).</summary>
    public Screen Screen => _page;

    /// <summary>The lift of the party on terrain <paramref name="terrain"/> (as 16c6 reads it: place icons above 50 count as 28).</summary>
    // orig: the switch of R030+0x16C6 (R030+0x17BC, table at R030+0x17CC): 16..19 the table at 391B, 20..23 the one at 38DB, 3, 4, 25 the one at 395B, else 0
    public static int Lift(int terrain, int fy, int fx) => terrain switch
    {
        >= 16 and <= 19 => Lift16To19[fy * 16 + fx],
        >= 20 and <= 23 => Lift20To23[fy * 16 + fx],
        3 or 4 or 25 => LiftRiverMarshFord[fy * 16 + fx],
        _ => 0,
    };

    /// <summary>
    /// Whether 16c6 draws the party after the tiles of row <paramref name="row"/>, for the party's row <paramref name="partyRow"/>: the rows
    /// drawn after it cover it. The sprite can be drawn twice (after the row above and after its own), the second time over the first.
    /// </summary>
    // orig: R030+0x1B3E..0x1B80 draws the party after its own row for terrain up to 9, or for terrain 15 and above when fy is nonzero.
    //   It also draws after the row above for terrain 9 through 19, or for terrain 20 and above when fy is zero.
    public static bool DrawnAfter(int partyRow, int row, int terrain, int fy) =>
        (partyRow == row && terrain <= 9) || (partyRow - row == 1 && fy == 0 && terrain >= 20)
        || (partyRow == row && terrain >= 15 && fy != 0) || (partyRow - row == 1 && terrain >= 9 && terrain <= 19);

    /// <summary>
    /// The map, the header and the clock: the visible cells into the 260x184 area at (60, 16), from the view's first column and first row
    /// (the map row of the view's top line of cells).
    /// </summary>
    // orig: R030+0x20D2 (map tiles into the 260x184 buffer cleared to DS:2860, then the header picture at (60, 0), the clock picture mapbrs{hour/3*3} at (289, 0) and the copy to the screen at (60, 16))
    // C: the pictures go through the driver's entry 32 (MGRAPHIC.EXE 0D7D): colour 0 is transparent, nothing is clipped.
    // orig: 20d2 takes a first column or row of 0 as 1 (R030+0x20D8..0x20E9: cmp word [bp+6], 0 / mov word [bp+6], 1, the same for [bp+8]):
    //   at the map's west or north border its cell buffer, the tiles' row parity (R030+0x2541..0x254D) and the icons' window start one column (row) further
    // C: the cells are the world map's cell buffer, filled here from the row buffer as it stands (CellBuffer.Fill: the map screen keeps the
    //   row buffer as the original reads and scrolls it).
    public void DrawMap(WorldMap map, OverlandTiles tiles, int viewColumn, int viewTop, int viewRows, byte background, IndexedImage? header, IndexedImage? clock)
    {
        map.Buffer.Fill(viewColumn, viewTop, viewRows);
        DrawCells(map, tiles, viewColumn, viewTop, viewRows, background, header, clock);
    }

    /// <summary>
    /// <see cref="DrawMap"/> without the fill of the cell buffer: the map screen fills it itself (<see cref="CellBuffer.Fill"/>), at the
    /// same moments whatever the geometry, as the simulation reads it.
    /// </summary>
    public void DrawCells(WorldMap map, OverlandTiles tiles, int viewColumn, int viewTop, int viewRows, byte background, IndexedImage? header, IndexedImage? clock)
    {
        _cells = map.Buffer;
        _cellItems.Clear();
        viewColumn = Math.Max(viewColumn, 1);
        var firstRow = viewTop + Math.Max(viewRows, 1);
        FillBackground(background);
        for (var y = 1; y <= 48; y++)
        {
            var odd = (firstRow + y - 1) % 2;
            for (var x = 1; x <= 17; x++)
            {
                if (CellAt(y, x) != 0)
                {
                    DrawClipped(TileAt(tiles, y, x, odd), Left - BufferCrop + (x - 1) * 16 + odd * 8, AreaY - BufferCrop + (y - 1) * 4, y);
                }
            }
        }
        DrawChrome(header, clock);
    }

    /// <summary>The header picture at (60, 0) and the clock (DrawMap's last two pictures; a pack's geometry draws the area alone).</summary>
    public void DrawChrome(IndexedImage? header, IndexedImage? clock)
    {
        if (header is not null)
        {
            _canvas.Draw(header, Left, 0, transparent: true);
        }
        DrawClock(clock);
    }

    // the area cleared to the background colour, its pixels the map background's (Not in the original: the owner, for the map layer)
    private void FillBackground(byte background)
    {
        _canvas.Fill(Left, AreaY, AreaWidth, AreaHeight, background);
        var owner = BackgroundOwner;
        for (var y = AreaY; y < AreaY + AreaHeight; y++)
        {
            Array.Fill(_page.Owners, owner, y * Screen.Width + Left, AreaWidth);
            Array.Fill(_page.Texels, 0, y * Screen.Width + Left, AreaWidth);
        }
    }

    /// <summary>The clock picture at (289, 0), as the step draws it when an hour passed.</summary>
    // orig: gfx-picture-draw(screen, 289, 0, DS:E400[hour / 3]) in R030+0x20D2
    // C: the step draws the same picture the same way after pass-hours(1) (OverlandScreen's HourPassed)
    public void DrawClock(IndexedImage? clock)
    {
        if (clock is not null)
        {
            _canvas.Draw(clock, 289, 0, transparent: true);
        }
    }

    /// <summary>
    /// The party at marker pixel (<paramref name="x"/>, <paramref name="y"/>) of the view: 16c6 draws ten rows of four cells around the
    /// marker into its own buffer, the sprite after the row that terrain asks for (the rows after it cover its lower part), and copies a
    /// 17 x 21 rectangle of it to the screen, raised by the terrain's lift.
    /// </summary>
    // orig: R030+0x16C6 (1462:16C6, draft): fill (0, 0, 0x37, 0x32) of the window DS:282A with DS:2860; fy = (y + 11) % 4, row = (y + 11) / 4,
    //   xa = x + 16 (odd map row) or x + 24, column xa / 16, fx = xa % 16; tl = the cell (> 50: 28), DS:D843 = tl; lift by tl's table;
    //   rows row - 6 .. row + 3 (4 pixels apart from 0), columns column - 1 .. column + 2 (16 apart from 0, or 8 on odd map rows), the same
    //   neighbour masks as 20d2; the sprite R136+0x100C8[dir][frame] at (8 * parity + fx + 10, fy - lift + 18) after the rows DrawnAfter
    //   names; then the copy of (8 * parity + 8 + fx, fy - lift + 14, 17, 21) to the screen at (x + 0x34, y - lift + 5) (R030+0x1B96..0x1C3C)
    // C: the copy is the driver's entry 20 (MGRAPHIC.EXE 0804): opaque, not clipped: with a lift the rectangle reaches above the map area into
    //   the header (at the map's north border, y 13 .. 19) and stays there until 20d2 draws the header again.
    // C: DS:D843 is OverlandTravel's terrain (the step sets it too; 16c6's value differs only for code 50: see OverlandTravel.Step).
    // C: the cells are 20d2's cell buffer (CellBuffer, filled by DrawMap), read as one array: a column past the row's end is the next row's first cell.
    // orig: at the map's south border the rectangle can reach screen lines 200..202, which the driver's row table (MGRAPHIC.EXE 1816) maps to
    //   offsets 0, 1, 0: those lines land on the screen's top line (the second one a byte to the right), in the order of the copy.
    public void DrawParty(OverlandTiles tiles, int firstRow, int x, int y, int direction, int frame, byte background)
    {
        var fy = (y + 11) % 4;
        var row = (y + 11) / 4;
        var partyRow = firstRow + row - 1;
        var parity = partyRow % 2;
        var xa = x + (parity != 0 ? 16 : 24);
        var column = xa / 16;
        var fx = xa % 16;
        var code = CellAt(row, column);
        var terrain = code > 50 ? 28 : code;
        var lift = Lift(terrain, fy, fx);
        Array.Fill(_patch, background, 0, _patch.Length);
        Array.Fill(_patchOwners, BackgroundOwner);
        Array.Fill(_patchTexels, 0);
        var sprite = tiles.Party(direction, frame);
        for (var r = row - 6; r <= row + 3; r++)
        {
            var odd = (firstRow + r - 1) % 2;
            var px = odd * 8;
            var py = (r - row + 6) * 4;
            for (var c = column - 1; c <= column + 2; c++, px += 16)
            {
                if (CellAt(r, c) != 0)
                {
                    Patch(TileAt(tiles, r, c, odd), px, py);
                }
            }
            if (DrawnAfter(row, r, terrain, fy))
            {
                Patch(sprite, parity * 8 + fx + 10, fy - lift + 18);
            }
        }
        var sx = (parity + 1) * 8 + fx;
        var sy = fy - lift + 14;
        var dx = x + 0x34;
        var dy = y - lift + 5;
        for (var j = 0; j < 21; j++)
        {
            var line = dy + j;
            // the driver's row table: lines 0..199 their own, 200 and 202..204 the offset 0, 201 the offset 1, below 0 or past 204 none
            var offset = line switch { >= 0 and < Screen.Height => line * Screen.Width, 201 => 1, >= 200 and <= 204 => 0, _ => -1 };
            if (offset < 0)
            {
                continue;
            }
            for (var i = 0; i < 17; i++)
            {
                var at = offset + dx + i;
                if ((uint)at < Screen.Width * Screen.Height)
                {
                    var from = (sy + j) * PatchWidth + sx + i;
                    _canvas.Plot(at % Screen.Width, at / Screen.Width, _patch[from], _patchOwners[from], _patchTexels[from]);
                }
            }
        }
        // Not in the original: the map's pictures in drawing order, the sprite after the rows DrawnAfter names (the map layer)
        var spriteItem = Item(sprite, x + 0x34 + 2, y - lift + 9);
        var after = Enumerable.Range(row - 6, 10).Where(r => DrawnAfter(row, r, terrain, fy)).ToList();
        var items = new List<MapLayerItem>(_cellItems.Count + 2);
        var k = 0;
        foreach (var (cellRow, item) in _cellItems)
        {
            for (; k < after.Count && after[k] < cellRow; k++)
            {
                items.Add(spriteItem);
            }
            items.Add(item);
        }
        for (; k < after.Count; k++)
        {
            items.Add(spriteItem);
        }
        Layer = new MapLayer(background, items, Season, OwnPalette);
    }

    private static MapLayerItem Item(IndexedImage image, int x, int y) =>
        new(ScreenOwners.IdOf(image.AssetName, image.Width, image.Height), x, y, image.Width, image.Height);

    // C: 20d2's cell buffer read as one array (CellBuffer's flat index, 19 per row): a column past the row's end is the next row's first cell,
    //   rows 50 and 51 (16c6's last rows and masks for a marker at the view's bottom, DS:2868 0xAD..0xB1) the 70 bytes after the buffer (zeros
    //   and the icons fills wrote into row 50, CellBuffer), row -1 (the masks at the top of the view) the bytes before it (CellBuffer's index)
    private int CellAt(int row, int column) => _cells is { } cells ? cells[row * CellBuffer.Columns + column] : 0;

    /// <summary>A cell's picture: a place icon, or the terrain's icon by which of its four diagonal neighbours continue it.</summary>
    // orig: the masks of R030+0x20D2 and R030+0x16C6 (the same tests): bit 1 the cell up-left, 2 up-right, 4 down-left, 8 down-right (G[r -+ 1][c - 1 + odd]
    //   and G[r -+ 1][c + odd]); rivers 1, 2, 3, 25, 27 continue each other, lakes 4..7 each other, the road 24 continues into 24, 25 and up; other codes
    //   only themselves; icons (50 and up) have no mask
    private IndexedImage TileAt(OverlandTiles tiles, int row, int column, int odd)
    {
        var code = CellAt(row, column);
        if (code >= Core.World.Terrain.FirstPlaceIcon)
        {
            return tiles.Icon(code);
        }
        var mask = 0;
        if (Continues(code, CellAt(row - 1, column - 1 + odd))) mask |= 1;
        if (Continues(code, CellAt(row - 1, column + odd))) mask |= 2;
        if (Continues(code, CellAt(row + 1, column - 1 + odd))) mask |= 4;
        if (Continues(code, CellAt(row + 1, column + odd))) mask |= 8;
        return tiles.Tile(code, mask);
    }

    private static bool Continues(int code, int neighbour) => code switch
    {
        1 or 2 or 3 or 25 or 27 => neighbour is 1 or 2 or 3 or 25 or 27,
        >= 4 and <= 7 => neighbour is >= 4 and <= 7,
        24 => neighbour >= 24,
        _ => neighbour == code,
    };

    // ---- A pack's geometry (Not in the original: the 1.3 map tiles in picture packs, PACKS-Q3..Q6, DESIGN-map-tiles-2026-12-15) ----
    // The map is drawn whole every pass at the pack's cell size, from the world map's own cells (WorldMap.Cell, the masks of
    //   WorldMap.NeighbourMask: the same tests as TileAt) around a camera of its own that follows the marker; the party is drawn between
    //   the rows as 16c6 orders it (DrawnAfter), at its place in its cell (fx, fy and the lift, in the original's map pixels) scaled to
    //   the cell. Nothing here is read by the game: the cell buffer, the marker and the view keep the original's numbers.

    /// <summary>Places the camera on the marker again at the next <see cref="DrawScaled"/> (a new visit of the map).</summary>
    public void ResetCamera() => _cameraPlaced = false;

    /// <summary>Puts the camera's first cell at map column <paramref name="column"/> and row <paramref name="row"/> (it follows the marker from there).</summary>
    public void PlaceCamera(int column, int row) => (_cameraColumn, _cameraRow, _cameraPlaced) = (column, row, true);

    /// <summary>The camera's first cell (map column and row).</summary>
    public (int Column, int Row) Camera => (_cameraColumn, _cameraRow);

    /// <summary>
    /// The map's area at the page's geometry, the party at map pixel (<paramref name="markerX"/>, <paramref name="markerY"/>) (the
    /// marker's absolute position, 16 to a column and 4 to a row), the sprite of <paramref name="direction"/> and <paramref name="frame"/>.
    /// </summary>
    public void DrawScaled(WorldMap map, OverlandTiles tiles, int markerX, int markerY, int direction, int frame, byte background)
    {
        var g = _geometry;
        var (partyColumn, partyRow) = WorldMap.CellAt(markerX, markerY);
        // the party's place in its cell and its lift, as 16c6 takes them (DrawParty): logical map pixels
        var fy = (markerY + 11) % 4;
        var fx = (markerX + (partyRow % 2 != 0 ? 16 : 24)) % 16;
        var code = map.Cell(partyColumn, partyRow);
        var terrain = code > 50 ? 28 : code;
        var lift = Lift(terrain, fy, fx);
        FollowMarker(map, markerX, markerY, partyColumn, partyRow);
        var sprite = tiles.Party(direction, frame);
        // the sprite's corner is 2 map pixels right of the marker and 1 - lift below it (DrawParty's x + 0x36, y - lift + 9 on the frame)
        var spriteX = FrameX(markerX + 2);
        var spriteY = FrameY(markerY + 1 - lift);
        _cellItems.Clear();
        FillBackground(background);
        var items = new List<MapLayerItem>();
        // rows above the camera's first one may reach into the area when a pack's cell is more than three rows high
        var first = _cameraRow - Math.Max(0, (g.CellHeight - 1) / g.RowStep - 2);
        for (var row = first; row < _cameraRow + g.Rows; row++)
        {
            var odd = row & 1;
            var y = FrameY(row * WorldMap.RowHeight);
            for (var column = _cameraColumn; column < _cameraColumn + g.Columns; column++)
            {
                var cell = map.Cell(column, row);
                if (cell != 0)
                {
                    var image = cell >= Core.World.Terrain.FirstPlaceIcon ? tiles.Icon(cell) : tiles.Tile(cell, map.NeighbourMask(column, row));
                    DrawClipped(image, TileGeometry.AreaX - g.CropX + (column - _cameraColumn) * g.CellWidth + odd * g.OddShift, y, row);
                }
            }
            if (DrawnAfter(partyRow, row, terrain, fy))
            {
                DrawClipped(sprite, spriteX, spriteY, row);
            }
        }
        // Not in the original (display only, DESIGN-canopy-travel-art): the rows just below the area listed for the map layer and not drawn,
        //   so that a picture pack's taller terrain picture whose cell starts below the area can show its top in it; the frame, the game's
        //   cells and the camera are untouched, and a picture wholly below the area is never painted by the layer without that art
        for (var row = _cameraRow + g.Rows; FrameY(row * WorldMap.RowHeight) - g.CellHeight < TileGeometry.AreaY + TileGeometry.AreaHeight; row++)
        {
            var odd = row & 1;
            var y = FrameY(row * WorldMap.RowHeight);
            for (var column = _cameraColumn; column < _cameraColumn + g.Columns; column++)
            {
                var cell = map.Cell(column, row);
                if (cell != 0)
                {
                    var image = cell >= Core.World.Terrain.FirstPlaceIcon ? tiles.Icon(cell) : tiles.Tile(cell, map.NeighbourMask(column, row));
                    _cellItems.Add((row, new MapLayerItem(ScreenOwners.IdOf(image.AssetName, image.Width, image.Height),
                        TileGeometry.AreaX - g.CropX + (column - _cameraColumn) * g.CellWidth + odd * g.OddShift, y, image.Width, image.Height)));
                }
            }
        }
        items.AddRange(_cellItems.Select(c => c.Item));
        Layer = new MapLayer(background, items, Season, OwnPalette);
    }

    // a map pixel's place on the frame at the page's geometry: the area's corner less the crop, the camera's first cell at it
    private int FrameX(int mapX) => TileGeometry.AreaX - _geometry.CropX + _geometry.ScaleX(mapX - _cameraColumn * WorldMap.TileWidth);

    private int FrameY(int mapY) => TileGeometry.AreaY - _geometry.CropY + _geometry.ScaleY(mapY - _cameraRow * WorldMap.RowHeight);

    /// <summary>
    /// The camera: placed with the marker in the middle of the area at a visit's first draw, and again whenever the marker comes within
    /// two cells of the area's edge (it moves in whole cells), kept inside the map.
    /// </summary>
    private void FollowMarker(WorldMap map, int markerX, int markerY, int column, int row)
    {
        var g = _geometry;
        var (x, y) = (FrameX(markerX), FrameY(markerY));
        var near = x < TileGeometry.AreaX + 2 * g.CellWidth || x > TileGeometry.AreaX + TileGeometry.AreaWidth - 2 * g.CellWidth
            || y < TileGeometry.AreaY + 2 * g.CellHeight || y > TileGeometry.AreaY + TileGeometry.AreaHeight - 2 * g.CellHeight;
        if (_cameraPlaced && !near)
        {
            return;
        }
        var (columns, rows) = (TileGeometry.AreaWidth / g.CellWidth, TileGeometry.AreaHeight / g.RowStep);
        _cameraColumn = Math.Clamp(column - columns / 2, 0, Math.Max(0, map.Width - columns));
        _cameraRow = Math.Clamp(row - rows / 2 - 2, 0, Math.Max(0, map.Height - rows));
        _cameraPlaced = true;
    }

    /// <summary>
    /// Where a click on the frame at (<paramref name="mouseX"/>, <paramref name="mouseY"/>) points in the game's own view (the target the
    /// marker walks towards), for the marker at map pixel (<paramref name="markerX"/>, <paramref name="markerY"/>) of a view whose corner is
    /// map pixel (<paramref name="originX"/>, <paramref name="originY"/>). The original's geometry: the original's own line. A pack's: the
    /// click's offset from the marker on the frame, taken back to map pixels, so that a click on a point of the map gives the direction a
    /// click on the same point gives at 16x12.
    /// </summary>
    // C: the original's target is (pointer-column - 0x41, pointer-row - 0x15): the marker at view (vx, vy) stands where a click at
    //   (vx + 0x41, vy + 0x15) points, i.e. 13 map pixels right of and below its own corner on the frame
    public (int X, int Y) ViewTarget(int mouseX, int mouseY, int markerX, int markerY, int originX, int originY)
    {
        if (_geometry.IsOriginal)
        {
            return (mouseX - Left - 5, mouseY - AreaY - 5);
        }
        var x = markerX - originX + _geometry.UnscaleX(mouseX - FrameX(markerX + 13));
        var y = markerY - originY + _geometry.UnscaleY(mouseY - FrameY(markerY + 13));
        // the targets a click can give at 16x12 (a point right of the panel, on the frame): any other is on the same side of the marker
        return (Math.Clamp(x, Left + 1 - Left - 5, Screen.Width - 1 - Left - 5), Math.Clamp(y, -AreaY - 5, Screen.Height - 1 - AreaY - 5));
    }

    /// <summary>The page's columns from <see cref="Left"/> on, onto the screen.</summary>
    public void CopyTo(Canvas canvas) =>
        canvas.CopyFrom(new SavedScreen(_page.Pixels, _page.Palette, _page.Owners, _page.Texels), Left, 0, Screen.Width - Left, Screen.Height);

    // C: the driver's entry 6 (MGRAPHIC.EXE 0C67): a picture clipped to the window (columns 0..0x37, rows 0..0x32), colour 0 transparent
    private void Patch(IndexedImage image, int x, int y)
    {
        var owner = ScreenOwners.IdOf(image.AssetName, image.Width, image.Height);
        for (var row = 0; row < image.Height; row++)
        {
            var sy = y + row;
            if ((uint)sy >= PatchHeight)
            {
                continue;
            }
            for (var column = 0; column < image.Width; column++)
            {
                var sx = x + column;
                var color = image.Pixels[row * image.Width + column];
                if (color != 0 && (uint)sx < PatchWidth)
                {
                    _patch[sy * PatchWidth + sx] = color;
                    _patchOwners[sy * PatchWidth + sx] = owner;
                    _patchTexels[sy * PatchWidth + sx] = ScreenTexel.Pack(column, row);
                }
            }
        }
    }

    // a picture clipped to the map's area, colour 0 transparent; its owner and texels recorded, and the picture listed (with its cell row)
    //   for the map layer
    private void DrawClipped(IndexedImage image, int x, int y, int cellRow)
    {
        var owner = ScreenOwners.IdOf(image.AssetName, image.Width, image.Height);
        _cellItems.Add((cellRow, new MapLayerItem(owner, x, y, image.Width, image.Height)));
        for (var row = 0; row < image.Height; row++)
        {
            var sy = y + row;
            if (sy < AreaY || sy >= AreaY + AreaHeight)
            {
                continue;
            }
            for (var column = 0; column < image.Width; column++)
            {
                var sx = x + column;
                var color = image.Pixels[row * image.Width + column];
                if (color != 0 && sx >= Left && sx < Left + AreaWidth)
                {
                    _canvas.Plot(sx, sy, color, owner, ScreenTexel.Pack(column, row));
                }
            }
        }
    }
}
