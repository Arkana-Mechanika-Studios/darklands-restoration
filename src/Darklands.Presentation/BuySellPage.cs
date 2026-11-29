using Darklands.Content.Formats.Graphics;
using Darklands.Core.Characters;
using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>
/// The page the barter, item store and loot screens share (BUYSELL.PIC): a four-line menu at
/// the top, an upper list (what the shop, store or pile holds) and a lower list (the member's
/// pack), four rows each with arrows above and below. It draws text with the game's colour
/// bytes, restores parts from the clean picture, recolours rows (highlights) and tells which
/// part of the page the pointer is over. Coordinates are the original's.
/// </summary>
// orig: the page code the three overlays copy: barter (R032), item cache (R035) and loot (R040); the hit rectangles and the hover code are identical in trade-screen-entry R032+0x0000, stash-screen R035+0x0000 and R040+0x01C8
// C: the original's hit tests are strict (x > 0x50 && x < 0xE6 ...); rows are (y − top) / 8 or >> 3, as written.
public sealed class BuySellPage(GameUi ui, PartyPanel panel)
{
    /// <summary>Normal text (and the active menu line).</summary>
    public const byte Ink = 8;

    /// <summary>The game's UI the page draws on.</summary>
    public GameUi Ui => ui;

    /// <summary>A menu line that does not apply to the list in use.</summary>
    public const byte Faded = 7;

    /// <summary>The highlight: the row under the pointer or the cursor row.</summary>
    public const byte Lit = 9;

    public const int MenuX = 0x50;
    public const int MenuY = 0x1B;
    public const int RowHeight = 8;
    public const int Rows = 4;
    public const int UpperX = 0x55;
    public const int UpperY = 0x55;
    public const int LowerX = 0x75;
    public const int LowerY = 0x93;

    private Pic? _picture;

    /// <summary>The screen the page is drawn for (BarterScreen, ItemStoreScreen, LootScreen): a translation pack lays its texts out per screen.</summary>
    public string Screen { get; set; } = "";

    /// <summary>The page's laid-out texts (a translation pack's interface/layout.json): the hit tests and highlights follow them.</summary>
    // Not in the original: the 1.1 translation packs (screen layouts per language).
    public LaidOutAreas Laid { get; } = new();

    public Canvas Canvas => ui.Canvas;

    /// <summary>The barter screen's list of the codes for sale (DS:86A2, see <see cref="GameUi.BarterListing"/>).</summary>
    public int[] BarterListing => ui.BarterListing;

    /// <summary>A short message box over the page (put back afterwards).</summary>
    public void ShowMessage(string text) => new MessageBox(ui).Show(text);

    /// <summary>Draws the picture (taking its colours), copies its right part to the screen and draws the party column (unless
    /// <paramref name="drawParty"/> is false: the loot screen leaves the column as the screen before it drew it).</summary>
    public void DrawBackground(Party party, bool drawParty = true)
    {
        // C: image-paint-palette(1, "pics\\buysell.pic", palette-now) draws into the back page; palette-load; gfx-rect-copy(backdrop-window, 0x3C, 0, 0x104, 0xC8, screen-window, 0x3C, 0).
        _picture = ui.Assets.Picture("buysell");
        Laid.Clear();
        ui.Canvas.UsePalette(_picture);
        Restore(0x3C, 0, 0x104, 0xC8);
        if (drawParty)
        {
            DrawParty(party);
        }
    }

    // the Comfort interface's mark on the pack lists (GitHub issue 4): an asterisk in the margin left of the line, which the light
    //   (from x 0x72) does not reach, so the lines do not move
    private const int MarkX = 0x6B;
    private const int PackListX = 0x72;

    /// <summary>
    /// The member's pack list's row <paramref name="row"/> (x 0x75) in the ink colour; with the Comfort interface (not in the
    /// original) an asterisk in the margin before it when the member has the stack equipped (<paramref name="worn"/>, Inventory.IsWorn),
    /// so that a worn item is not sold or put away by a key pressed once too often.
    /// </summary>
    public void PackText(int row, string line, bool worn)
    {
        var y = LowerRowY(row);
        ListText(LowerX, y, line, Ink, Slot(BuySellLayout.LowerRows));
        if (!ui.ComfortInterface)
        {
            return;
        }
        Restore(MarkX, y, PackListX - MarkX, LowerRowHeight);
        if (worn)
        {
            Text(MarkX, y, "*", Ink);
        }
    }

    /// <summary>The pack list's four lines cleared to the picture before they are drawn again (with Comfort, their marks too).</summary>
    // orig: gfx-rect-copy(backdrop, 0x72, 0x93, 0xB6, 0x20, screen) in the list redraws of R032, R035 and R040
    public void RestorePackList()
    {
        if (ui.ComfortInterface)
        {
            Restore(MarkX, 0x93, PackListX - MarkX, 0x20);
        }
        Restore(PackListX, 0x93, 0xB6, 0x20);
    }

    /// <summary>The party column (the original's party panel frames and rows).</summary>
    // orig: party-panel-frame-set(0x100) and party-panel-row-set(0x100) (root, resident) as PartyPanel; the argument 0x100 is the mask 0x1F (all five rows: root 0000:1591 `cmp bx,0x100` then `mov dx,0x1f`, and 0000:171F the same in party-panel-row-set), as the panel draws
    public void DrawParty(Party party) => panel.Draw(ui.Canvas, party);

    /// <summary>Copies a part of the clean picture back onto the screen.</summary>
    // orig: gfx-rect-copy(backdrop-window, x, y, w, h, screen-window, x, y) — graphics driver thunk root 047C (asm driver)
    public void Restore(int x, int y, int width, int height)
    {
        var image = (_picture ?? ui.Assets.Picture("buysell")).Image;
        for (var row = y; row < y + height && row < image.Height; row++)
        {
            for (var column = x; column < x + width && column < image.Width; column++)
            {
                ui.Canvas[column, row] = image.Pixels[row * image.Width + column];
            }
        }
    }

    /// <summary>
    /// Draws a line of text in <paramref name="color"/>. Bytes from 0x80 change the colour to
    /// their low seven bits (0xFF: back to <paramref name="color"/>), as the game's text driver does.
    /// </summary>
    // orig: gfx-text-draw(screen-window, x, y, s) — graphics driver thunk root 047C:055A (asm driver; colour-byte rule as decoded from the driver code)
    // C: the driver clips a line at its window's last x (drv+0x12A8, the last glyph cut, drv+0x12E8); the three overlays draw their text in
    //   the window DS:27F4 (page 0, x 0, y 0, last x 319, last y 199), whose x and last x nothing writes: that edge is the screen's (b32).
    public void Text(int x, int y, string text, byte color)
    {
        if (Darklands.Platform.ScreenTextPlane.Recording)
        {
            // the developer's text plane: the box of the line (L-7w; drawn letter by letter, so its pixels name no text)
            Darklands.Platform.ScreenTextPlane.Drawn(text, ui.Text.Measure(text), Math.Max(0, Darklands.Platform.Screen.Width - x), false, ui.Text.Font.Index + 1, (x, y));
        }
        Laid.Plain(x, y);
        if (ui.LayoutOf(text, Screen) is { } layout)
        {
            // Not in the original: a translation pack's layout of this text (layout.json): moved, wider, on more lines, in another font
            LaidOut(x, y, text, color, layout);
            return;
        }
        if (ui.Text.PackFont is not null || ui.Language is not null || text.Any(ch => ch > 0xFF && ch is < '' or > ''))
        {
            // Not in the original: the 1.1 translations (1.2: any pack's text, whose Latin-1 letters the byte path would take for colours). Letters the game's bytes cannot hold, or the pack's font, by codes (the same
            //   colour rule, TextPainter.DrawCodes)
            ui.Text.DrawCodes(ui.Canvas, x, y, Darklands.Core.TextCodes.OfText(text), color);
            return;
        }
        var ink = color;
        foreach (var c in TextPainter.Encode(text))
        {
            if ((c & 0x80) != 0)
            {
                ink = (c & 0x7F) == 0x7F ? color : (byte)(c & 0x7F);
                continue;
            }
            x += ui.Text.DrawCharacter(ui.Canvas, x, y, c, ink);
        }
    }

    // a pack's laid-out text: from (x + dx, y + dy), in its font slot, wrapped at spaces onto at most its lines within its width (else
    // the screen's edge), each line clipped there
    private void LaidOut(int x, int y, string text, byte color, SlotLayout layout)
    {
        var original = new LaidOutAreas.Box(x, y, Math.Max(1, ui.Text.Measure(text)), RowHeight);
        var painter = layout.Font is >= 1 and <= 3 ? ui.Painter(layout.Font) : ui.Text;
        x = layout.X ?? x;
        y = layout.Y ?? y;
        var right = layout.Width is { } width ? x + width : Darklands.Platform.Screen.Width;
        var lines = painter.Wrap(text, right - x, Math.Max(1, layout.Lines));
        var top = y;
        foreach (var line in lines)
        {
            painter.DrawCodes(ui.Canvas, x, y, Darklands.Core.TextCodes.OfText(line), color, right: right);
            y += painter.LineHeight;
        }
        // where it answers the pointer and lights up: its drawn box
        Laid.Laid(original, new LaidOutAreas.Box(x, top, Math.Max(1, Math.Min(right - x, lines.Max(painter.Measure))), y - top));
    }

    /// <summary>Replaces colour <paramref name="from"/> by <paramref name="to"/> in a rectangle.</summary>
    // orig: gfx-rect-recolour(screen-window, x, y, w, h, from, to) — graphics driver thunk root 047C:04DC (asm driver)
    public void Recolor(int x, int y, int width, int height, byte from, byte to)
    {
        ui.Canvas.Recolor(x, y, width, height, from, to);
        // a laid-out text lights up where it is drawn (nothing laid out: nothing more)
        foreach (var drawn in Laid.DrawnIn(new LaidOutAreas.Box(x, y, width, height)))
        {
            ui.Canvas.Recolor(drawn.X, drawn.Y, drawn.Width, drawn.Height, from, to);
        }
    }

    // ---- The highlights. Each of the overlays' calls has its own width (and clear size), the original's; the names say where. ----

    /// <summary>The width of most row highlights.</summary>
    public const int RowLight = 0xB9;

    /// <summary>The width of a row highlight after a click on a row (and of every highlight of the loot screen's pile).</summary>
    public const int WideRowLight = 0xFA;

    /// <summary>The width of a row highlight after a purchase, a sale, a get or a drop: the original's narrower strip.</summary>
    public const int ShortRowLight = 0x5F;

    /// <summary>The width of the shop's or store's row highlight after Up.</summary>
    public const int UpKeyRowLight = 0xC3;

    /// <summary>The width of a row highlight after Down.</summary>
    public const int DownKeyRowLight = 0xC8;

    /// <summary>The width of the barter screen's first highlight (the shop's first row).</summary>
    public const int FirstShopRowLight = 0xB8;

    /// <summary>The width of the item store's highlights after its redraw, and of the loot screen's pack highlight then.</summary>
    public const int RedrawRowLight = 0xB7;

    /// <summary>The upper list's highlights start at x 0x52, two pixels left of its texts.</summary>
    public const int UpperLightX = 0x52;

    /// <summary>The lower list's highlights start at x 0x72, three pixels left of its texts.</summary>
    public const int LowerLightX = 0x72;

    /// <summary>The first drawing's highlight starts a pixel further right than the others (x 0x53 or 0x73, the original's).</summary>
    public const int FirstLightInset = 1;

    /// <summary>The width of the strip cleared of highlights after a click on a list's row.</summary>
    public const int ClickClearWidth = 0xFA;

    /// <summary>The height of the strip cleared of highlights after a click on a list's row.</summary>
    public const int ClickClearHeight = 0x78;

    /// <summary>The width of the strip cleared of highlights after a cursor key.</summary>
    public const int KeyClearWidth = 0x103;

    /// <summary>The height of the strip cleared of highlights after Up.</summary>
    public const int UpKeyClearHeight = 0x69;

    /// <summary>The height of the strip cleared of highlights after Down.</summary>
    public const int DownKeyClearHeight = 0x6E;

    /// <summary>The left edge of the strip cleared of highlights: the parchment's.</summary>
    private const int ClearX = 0x3C;

    /// <summary>The upper list's row <paramref name="row"/> lit, from <paramref name="x"/> (<see cref="UpperLightX"/>) <paramref name="width"/> wide, a row of the list high.</summary>
    public void LightUpperRow(int row, int width, int x = UpperLightX) => Recolor(x, UpperRowY(row), width, UpperRowHeight, Ink, Lit);

    /// <summary>The upper list's row <paramref name="row"/> no longer lit.</summary>
    public void UnlightUpperRow(int row, int width) => Recolor(UpperLightX, UpperRowY(row), width, UpperRowHeight, Lit, Ink);

    /// <summary>The lower list's row <paramref name="row"/> lit, from <paramref name="x"/> (<see cref="LowerLightX"/>) <paramref name="width"/> wide, a row of the list high.</summary>
    public void LightLowerRow(int row, int width, int x = LowerLightX) => Recolor(x, LowerRowY(row), width, LowerRowHeight, Ink, Lit);

    /// <summary>The lower list's row <paramref name="row"/> no longer lit.</summary>
    public void UnlightLowerRow(int row, int width) => Recolor(LowerLightX, LowerRowY(row), width, LowerRowHeight, Lit, Ink);

    /// <summary>
    /// The menu's row <paramref name="row"/> lit, <paramref name="width"/> wide, <paramref name="originalHeight"/> high in the original
    /// (a row, 8; the "another member" light 9), as much taller as the pack's lines are.
    /// </summary>
    public void LightMenuRow(int row, int width, int originalHeight = RowHeight) =>
        Recolor(StackX(MenuX), StackY(MenuRowY(row)), width, StackStrip(originalHeight), Ink, Lit);

    /// <summary>Every highlight in the strip from the parchment's left edge and the upper list's top, <paramref name="width"/> by <paramref name="height"/>, turned off.</summary>
    public void UnlightTheLists(int width, int height) => Recolor(ClearX, UpperY, width, height, Lit, Ink);

    // ---- The texts above the lists (plan 16a: they move with a pack's column and its rows) ----

    /// <summary>The original's y of the menu's row <paramref name="row"/>: 0x1B + 8 row.</summary>
    public static int MenuRowY(int row) => MenuY + row * RowHeight;

    /// <summary>The purse line (the original's x 0x49, y 9).</summary>
    public void PurseText(string text) => Text(StackX(PurseX), StackY(PurseY), text, Ink);

    /// <summary>The purse line drawn again over the clean picture (after a purchase or a sale).</summary>
    // orig: gfx-rect-copy(backdrop-window, 0x49, 9, 0xEE, 9) and the purse line again, after P and S (R032)
    public void RedrawPurse(string text)
    {
        const int purseStripWidth = 0xEE;
        const int purseStripHeight = 9;
        Restore(StackX(PurseX), StackY(PurseY), purseStripWidth, StackStrip(purseStripHeight));
        PurseText(text);
    }

    /// <summary>The barter screen's "barters for" line, from the original's <paramref name="originalX"/> (the first drawing 0x49, the redraw 0x4E).</summary>
    public void BartersText(int originalX, string text) => Text(StackX(originalX), StackY(BartersY), text, Ink);

    /// <summary>The menu's row <paramref name="row"/> (0: the first line, at the original's y 0x1B) in <paramref name="color"/>.</summary>
    public void MenuText(int row, string text, byte color) => Text(StackX(MenuX), StackY(MenuRowY(row)), text, color);

    // ---- The lists' texts ----

    /// <summary>The upper list's row <paramref name="row"/> (x 0x55) in the ink colour, at the pack's cells when its line has tabs.</summary>
    public void UpperText(int row, string line) => ListText(UpperX, UpperRowY(row), line, Ink, Slot(BuySellLayout.UpperRows));

    /// <summary>The upper list's rows cleared to the picture, from x 0x52, <paramref name="width"/> wide (the barter's 0xB9, the others' 0xB6).</summary>
    public void RestoreUpperList(int width) => Restore(UpperLightX, UpperY, width, ListHeight);

    /// <summary>The upper list's restore width on the barter screen.</summary>
    public const int WideUpperListRestore = 0xB9;

    /// <summary>The upper list's restore width on the item store and loot screens.</summary>
    public const int NarrowUpperListRestore = 0xB6;

    /// <summary>The width of the menu's highlight after the next member is chosen (on the Leave line, or the loot's "Distribute").</summary>
    public const int NextMemberMenuLight = 0xC8;

    /// <summary>The height of that highlight in the original: 9, a pixel more than a row.</summary>
    public const int NextMemberLightHeight = 9;

    /// <summary>
    /// Tells <paramref name="rows"/> how many rows each list shows on this page (4; fewer with a pack's taller rows), so that the
    /// session's cursor scrolls past the last row the player sees.
    /// </summary>
    public void TellListRows(Simulation.ShopListRows rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        rows.Upper = UpperRows;
        rows.Lower = LowerRows;
    }

    // ---- where the pointer is ------------------------------------------------------------

    /// <summary>Over the menu: the line 0..4, or null.</summary>
    public static int? MenuLineAt(int x, int y) => LineIn(BuySellLayout.Menu.Layout, BuySellLayout.MenuRows.Layout, x, y);

    /// <summary>Over the upper list: the row, or null.</summary>
    public static int? UpperRowAt(int x, int y) => LineIn(BuySellLayout.Upper.Layout, BuySellLayout.UpperRows.Layout, x, y);

    /// <summary>Over the lower list: the row, or null.</summary>
    public static int? LowerRowAt(int x, int y) => LineIn(BuySellLayout.Lower.Layout, BuySellLayout.LowerRows.Layout, x, y);

    public static bool OnUpperUpArrow(int x, int y) => BuySellLayout.UpperUp.Layout.Contains(x, y);

    public static bool OnUpperDownArrow(int x, int y) => BuySellLayout.UpperDown.Layout.Contains(x, y);

    public static bool OnLowerUpArrow(int x, int y) => BuySellLayout.LowerUp.Layout.Contains(x, y);

    public static bool OnLowerDownArrow(int x, int y) => BuySellLayout.LowerDown.Layout.Contains(x, y);

    /// <summary>Over the party column: the member's row.</summary>
    public static int? MemberAt(int x, int y) => BuySellLayout.PartyRows.Layout.RowAt(x, y) is var r and >= 0 ? r : null;

    /// <summary>
    /// The line of a list or of the menu at (<paramref name="x"/>, <paramref name="y"/>): the area's test first, then the row by the
    /// original's arithmetic (the declared slots, the 1.2 view registry); null when the point is outside the area.
    /// </summary>
    // C: inside the original's areas the row is always one of the list's (0..3, the menu's 0..4). A list with fewer, taller rows (a
    //   language pack's font, plan 16a) still has the original's area, so a point below its last row answers no row.
    private static int? LineIn(SlotLayout area, SlotLayout rows, int x, int y)
    {
        if (!area.Contains(x, y))
        {
            return null;
        }
        var row = rows.RowOf(y);
        var rowCount = rows.Rows ?? int.MaxValue;
        return row < rowCount ? row : null;
    }

    // ---- The same tests on the screen's slots as laid out now (GameUi.Slot: a pack's of the same kind, else these). ----

    /// <summary>
    /// A slot of this page as laid out now. The menu's two slots also follow the lines' column (plan 16a): when a pack's font makes
    /// the lines taller, or a pack moves the column, the menu's rows are where the column draws them, so a click and the highlight
    /// land on the row the player sees.
    /// </summary>
    private SlotLayout Slot(DeclaredSlot slot)
    {
        var laid = ui.Slot(Screen, slot);
        var isMenu = slot == BuySellLayout.MenuRows || slot == BuySellLayout.Menu;
        if (!isMenu || !LinesChanged)
        {
            return laid;
        }
        var firstRowY = StackY(MenuY);
        if (slot == BuySellLayout.MenuRows)
        {
            return laid with { X = StackX(laid.X ?? MenuX), Y = firstRowY, RowHeight = LinesRow };
        }
        // the menu's area starts a pixel inside its rows, as the original's strict tests (x > 0x50, y > 0x1B ...) make it
        return laid with
        {
            X = StackX(laid.X ?? MenuX + StrictTestInset),
            Y = firstRowY + StrictTestInset,
            Height = MenuRowCount * LinesRow - StrictTestInset,
        };
    }

    /// <summary>How many rows the menu has (its five lines, the last ones per screen).</summary>
    private const int MenuRowCount = 5;

    /// <summary>The original's hit tests are strict (x &gt; 0x50, y &gt; 0x1B): an area starts a pixel inside the rows it covers.</summary>
    private const int StrictTestInset = 1;

    // ---- The page's geometry with a language pack's font and layout (plan 16a, CJK pixel fonts). Without either, the original's. ----

    /// <summary>The y of the purse line in the original (the top of the lines above the lists).</summary>
    public const int PurseY = 9;

    /// <summary>The y of the barter's "barters for" line in the original.</summary>
    public const int BartersY = 0x12;

    /// <summary>The x of the purse line in the original (the left edge of the lines' column).</summary>
    public const int PurseX = 0x49;

    /// <summary>How many lines the column holds: the purse, the "barters for" line and the menu's five rows.</summary>
    private const int StackLines = 7;

    /// <summary>The height of each list in the original: four rows of 8.</summary>
    private const int ListHeight = Rows * RowHeight;

    /// <summary>The lines' column as laid out now (a pack's move, else the original's place).</summary>
    private SlotLayout LinesSlot => ui.Slot(Screen, BuySellLayout.Lines);

    /// <summary>How far apart the lines are: the pack font's layout line for slot 1 when it is taller than 8, else 8.</summary>
    private int LinesRow => ui.RowFor(BuySellLayout.Lines.FontSlot, RowHeight);

    /// <summary>Whether the lines are drawn anywhere else than the original draws them.</summary>
    private bool LinesChanged
    {
        get
        {
            var original = BuySellLayout.Lines.Layout;
            var laid = LinesSlot;
            return LinesRow != RowHeight || laid.X != original.X || laid.Y != original.Y;
        }
    }

    /// <summary>The x of a text of the lines above the lists (the purse, the barters and menu lines): the original's, moved with the column.</summary>
    public int StackX(int x)
    {
        var columnX = LinesSlot.X ?? PurseX;
        return x + (columnX - PurseX);
    }

    /// <summary>
    /// The y of a line above the lists, given as the original's y: 9 the purse line, 0x12 the barters line, 0x1B + 8 n the menu's
    /// row n (any n: the original also lights "row −1" and rows past the menu). With the original's row height it is the original's y,
    /// moved with the column. With a taller layout line the lines are that far apart from the column's top: the pack's, else as high
    /// as lets the menu end above the title line ("The … offers", y 0x45), but not above the parchment.
    /// </summary>
    public int StackY(int y)
    {
        var columnY = LinesSlot.Y ?? PurseY;
        var row = LinesRow;
        if (row == RowHeight)
        {
            return y + (columnY - PurseY);
        }
        var top = columnY != PurseY ? columnY : AutomaticTop(row);
        return top + StackIndex(y) * row;
    }

    /// <summary>The top of the lines with rows <paramref name="row"/> apart when the pack does not place them: high enough for the menu to end above the title line.</summary>
    private static int AutomaticTop(int row)
    {
        var highestThatEndsAboveTheTitle = BuySellLayout.TitleY - StackLines * row;
        return Math.Max(BuySellLayout.LinesRoomTop, Math.Min(PurseY, highestThatEndsAboveTheTitle));
    }

    /// <summary>Which line of the column an original y is: 0 the purse, 1 the barters line, 2 + n the menu's row n.</summary>
    private static int StackIndex(int originalY)
    {
        if (originalY == PurseY)
        {
            return 0;
        }
        if (originalY == BartersY)
        {
            return 1;
        }
        // the menu's rows, 8 apart from 0x1B; rounded down so that the original's "row −1" (y 0x13) is index 1
        var menuRow = FloorDivide(originalY - MenuY, RowHeight);
        return 2 + menuRow;
    }

    /// <summary><paramref name="value"/> / <paramref name="divisor"/> rounded down (toward minus infinity, unlike C#'s <c>/</c>) for a positive divisor.</summary>
    private static int FloorDivide(int value, int divisor)
    {
        var quotient = value / divisor;
        var roundedTowardZero = value % divisor != 0 && value < 0;
        return roundedTowardZero ? quotient - 1 : quotient;
    }

    /// <summary>A strip <paramref name="height"/> high in the original's lines (a row and its gap), as much taller as the pack's rows are.</summary>
    public int StackStrip(int height) => height + LinesRow - RowHeight;

    /// <summary>The y of the upper list's row <paramref name="row"/> (0x55 + 8 row, the original's).</summary>
    public int UpperRowY(int row) => RowY(Slot(BuySellLayout.UpperRows), UpperY, row);

    /// <summary>The y of the lower list's row <paramref name="row"/> (0x93 + 8 row, the original's).</summary>
    public int LowerRowY(int row) => RowY(Slot(BuySellLayout.LowerRows), LowerY, row);

    // a list's row: its top plus that many rows
    private static int RowY(SlotLayout rows, int originalTop, int row)
    {
        var top = rows.Y ?? originalTop;
        var height = rows.RowHeight ?? RowHeight;
        return top + row * height;
    }

    /// <summary>How many rows the upper list shows (4, the original's).</summary>
    public int UpperRows => Slot(BuySellLayout.UpperRows).Rows ?? Rows;

    /// <summary>How many rows the lower list shows (4, the original's).</summary>
    public int LowerRows => Slot(BuySellLayout.LowerRows).Rows ?? Rows;

    /// <summary>How tall the upper list's rows are (8, the original's; a pack's font may make them taller).</summary>
    private int UpperRowHeight => Slot(BuySellLayout.UpperRows).RowHeight ?? RowHeight;

    /// <summary>How tall the lower list's rows are (8, the original's; a pack's font may make them taller).</summary>
    private int LowerRowHeight => Slot(BuySellLayout.LowerRows).RowHeight ?? RowHeight;

    /// <summary>
    /// A line of a list from <paramref name="lineX"/> (the upper list's 0x55, the lower's 0x75). The original draws it as one text, and
    /// so does this for a line with no tab. A pack's message may split it at tabs (plan 16a): each piece after a tab is drawn at the
    /// list's cell of that number, else a space after the piece before it.
    /// </summary>
    private void ListText(int lineX, int y, string line, byte color, SlotLayout rows)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (!line.Contains('\t', StringComparison.Ordinal))
        {
            Text(lineX, y, line, color);
            return;
        }
        var pieces = line.Split('\t');
        var pen = lineX;
        for (var i = 0; i < pieces.Length; i++)
        {
            if (i > 0)
            {
                pen = CellX(rows, lineX, i) ?? pen + ui.Text.Measure(" ");
            }
            Text(pen, y, pieces[i], color);
            pen += ui.Text.Measure(pieces[i]);
        }
    }

    /// <summary>
    /// The x of a list's cell <paramref name="number"/> (the piece after that many tabs): the pack's offset from where the line starts
    /// (<paramref name="lineX"/>, where its first piece is drawn), as a column's cells are from where its first text is; null when the
    /// pack gives that cell none.
    /// </summary>
    private static int? CellX(SlotLayout rows, int lineX, int number)
    {
        var name = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (rows.Cells is null || !rows.Cells.TryGetValue(name, out var offset))
        {
            return null;
        }
        return lineX + offset;
    }

    /// <summary>The menu line at (x, y), or null.</summary>
    public int? MenuLine(int x, int y) => LineIn(Slot(BuySellLayout.Menu), Slot(BuySellLayout.MenuRows), x, y);

    /// <summary>The upper list's row at (x, y), or null.</summary>
    public int? UpperRow(int x, int y) => LineIn(Slot(BuySellLayout.Upper), Slot(BuySellLayout.UpperRows), x, y);

    /// <summary>The lower list's row at (x, y), or null.</summary>
    public int? LowerRow(int x, int y) => LineIn(Slot(BuySellLayout.Lower), Slot(BuySellLayout.LowerRows), x, y);

    public bool UpperUp(int x, int y) => Slot(BuySellLayout.UpperUp).Contains(x, y);

    public bool UpperDown(int x, int y) => Slot(BuySellLayout.UpperDown).Contains(x, y);

    public bool LowerUp(int x, int y) => Slot(BuySellLayout.LowerUp).Contains(x, y);

    public bool LowerDown(int x, int y) => Slot(BuySellLayout.LowerDown).Contains(x, y);

    /// <summary>The party column's member at (x, y), or null.</summary>
    public int? Member(int x, int y) => Slot(BuySellLayout.PartyRows).RowAt(x, y) is var r and >= 0 ? r : null;

    /// <summary>
    /// The menu's part of one pass of the screen's loop, on the button's state (not its press): with the button up, the line
    /// under the pointer lights up (and the lit one goes dark when the pointer leaves the menu); with the button held over
    /// the menu, the button is waited out and the line under the pointer <em>after</em> the release gives its key.
    /// </summary>
    /// <param name="lit">The line lit so far (−1: none); updated.</param>
    /// <param name="keys">The key of each line (a line past the table gives none).</param>
    /// <param name="leaveHeight">The height of the strip un-lit when the pointer leaves the menu (8, 9 on the barter screen).</param>
    // orig: R032+0x00FE..0x023E, R035 and R040's copies of the same tests (byte-matched C; the barter draft checked against the asm):
    // `if (!(mouse-button-state & 1) && over the menu) { hover } else if ((mouse-button-state & 1) && over the menu) { while (mouse-button-state & 1);
    // row = (pointer-row - 0x1b) / 8; switch (row) ... } else if (!(mouse-button-state & 1) && lit != -1) { un-light }`; tests: BuySellInputTests
    // C: the row after the release is a signed division truncated toward zero (cwd / sar): a pointer a little above the menu gives row 0.
    // C: with nothing lit (−1) the hover's un-highlight recolours the strip at y 0x13 (the line above the menu), as the original does.
    public int MenuStep(ref int lit, IReadOnlyList<int> keys, int leaveHeight)
    {
        var mouse = ui.Mouse;
        // the pointer as the original's tests see it: a laid-out line answers where it is drawn (LaidOutAreas)
        var (mx, my) = Laid.Map(mouse.X, mouse.Y);
        var over = MenuLine(mx, my) is not null;
        var rows = Slot(BuySellLayout.MenuRows);
        var (rx, ry, rw, rh) = (rows.X ?? 0, rows.Y ?? 0, rows.Width ?? 0, rows.RowHeight ?? 0);
        if (!mouse.Left && over)
        {
            var row = rows.RowOf(my);
            if (row != lit)
            {
                Recolor(rx, lit * rh + ry, rw, rh, Lit, Ink);
                lit = row;
                Recolor(rx, row * rh + ry, rw, rh, Ink, Lit);
            }
        }
        else if (mouse.Left && over)
        {
            WaitForRelease();
            return MenuKey(rows.RowOf(Laid.Map(ui.Mouse.X, ui.Mouse.Y).Y), keys);
        }
        else if (!mouse.Left && lit != -1)
        {
            Recolor(rx, lit * rh + ry, rw, StackStrip(leaveHeight), Lit, Ink);
            lit = -1;
        }
        return 0;
    }

    /// <summary>The left button is held now with the pointer where <paramref name="at"/> says (the loop's `(mouse-button-state &amp; 1) &amp;&amp; …` tests).</summary>
    public bool Held(Func<int, int, bool> at)
    {
        var (x, y) = Laid.Map(ui.Mouse.X, ui.Mouse.Y);
        return ui.Mouse.Left && at(x, y);
    }

    /// <summary>The row <paramref name="at"/> gives for the pointer while the left button is held, or null.</summary>
    public int? HeldRow(Func<int, int, int?> at)
    {
        var (x, y) = Laid.Map(ui.Mouse.X, ui.Mouse.Y);
        return ui.Mouse.Left ? at(x, y) : null;
    }

    /// <summary>`while (mouse-button-state &amp; 1);`: the button is waited out.</summary>
    public void WaitForRelease() => ui.WaitForButtonRelease();

    /// <summary>The end of one pass of the loop (<see cref="GameUi.KeyAfterTheMouse"/>).</summary>
    // orig: `root 0000:0000(DS:9419, 0); if (root 047C:073D()) mkey = root 047C:0744();` at the end of the loops of R032+0x0000, R035+0x0000, R040+0x01C8
    // C: only barter's loop has the party-icons-stale test between the two (R032+0x06BF): <paramref name="redrawIfDirty"/>; its redraw keeps the mouse's key.
    public int KeyAfterTheMouse(int mouseKey, Action? redrawIfDirty = null) => ui.KeyAfterTheMouse(mouseKey, redrawIfDirty, redrawKeepsTheKey: true);

    /// <summary>A key code for a click on a menu line, using the screen's table (0: none).</summary>
    public static int MenuKey(int line, IReadOnlyList<int> keys) => line >= 0 && line < keys.Count ? keys[line] : 0;

    /// <summary>
    /// With the Comfort interface (GameUi.ComfortInterface; not in the original): the member whose sheet F1..F5 open, as a click on
    /// the party column does (GitHub issue 9); null for any other key, an empty slot, or Classic.
    /// </summary>
    public int? SheetKeyMember(int key, Core.Characters.Party party)
    {
        if (!ui.ComfortInterface || key is < Keys.F1 or > Keys.F5 || (key & 0xFF) != 0)
        {
            return null;
        }
        var member = (key >> 8) - (Keys.F1 >> 8);
        return party.OccupiedSlot(member) is null ? null : member;
    }

    /// <summary>The key of a letter, typed in either case ('P': 0x1950 or 0x1970).</summary>
    public static bool Is(int key, char letter) =>
        key == Keys.ForCharacter(char.ToUpperInvariant(letter)) || key == Keys.ForCharacter(char.ToLowerInvariant(letter));
}
