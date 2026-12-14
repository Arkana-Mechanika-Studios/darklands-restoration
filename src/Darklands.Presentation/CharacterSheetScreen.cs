using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Presentation;

/// <summary>
/// A member's character sheet (the "arms" screen, F1..F5): the figure in its armour and
/// weapons, name, age, load, attributes, skills and equipment in boxes; the Pack, Formulae
/// and Saints scrolls. The red frame is the cursor (arrow keys, a click); Enter or a click
/// opens a box. In the open pack: A ready, U unready, D drop (Shift: the stack), P drink,
/// 1..5 give (Shift: the stack); dragging moves, readies or gives an item. A click on another
/// member in the panel shows that member; on the same member, or Esc, leaves.
/// </summary>
// orig: member-sheet-screen R031+0x0124 (1462:0124) draft (the bytes match except one compare order); tests: none (visual, headless)
// DORMANT: R031+0x0000 (pack-screen-exit) opens the sheet from a state without the world data loaded and writes LOCS.TMP/EVENTS.TMP afterwards; nothing in this game opens the sheet that way.
// DIVERGENCE: the pointer does not change to the hand pictures (handicon, handicn2) over lists; the menu bar (menu-bar-loop) comes with GameUi.Poll (MenuBar), its Alt keys through MenuBarKey.
// orig: the combat branch of R031+0x0124 (DS:907A == 1 and the member on floor 0x9D: thunk 09C0:1D51 = R022+0x04E4) for a portrait
//   click, F1..F5 and Enter on a member box: CannotView (BattleScreens.CannotViewMember); tests: SheetCannotViewTests
public sealed class CharacterSheetScreen(GameUi ui, PartyPanel panel, IReadOnlyList<Formula> formulas, IReadOnlyList<string> saintNames,
    AlchemyScreen alchemy)
{
    /// <summary>A box of the sheet (table at far 290E:3559, 0x24 bytes each).</summary>
    /// <param name="Flags">1 opens a panel, 2 the panel is a scrolling list, 0x10 it holds items.</param>
    private sealed record Box(int X, int Y, int W, int H, byte Color, int Flags, int PanelX, int PanelY, int PanelW, int PanelH,
        int Picture, int Lines, int Up, int Down, int Left, int Right)
    {
        public bool Opens => (Flags & 1) != 0;

        public bool IsList => (Flags & 2) != 0;

        public bool HoldsItems => (Flags & 0x10) != 0;

        public bool Contains(int x, int y) => X <= x && W + X >= x && Y <= y && Y + H >= y;
    }

    private const int NameBox = 0;
    private const int EquipmentBox = 6;
    private const int PackBox = 9;

    /// <summary>The pack list's margin mark of an equipped stack (Comfort): its x in the panel, before the lines' x + 9 + 8.</summary>
    private const int WornMarkX = 9;
    private const int FormulaeBox = 10;
    private const int SaintsBox = 11;
    private const int FirstMemberBox = 12;
    private const int BoxCount = 17;
    private const byte CursorColor = 12;
    private const byte MemberFrameColor = 11;
    private const byte TextColor = 0xBF;
    private const byte ListColor = 8;
    private const byte ListSelected = 9;
    private const int CtrlF1 = 0x5E00;

    // orig: R136+0xBBE7 far 290E:3559 (the box table, read from the EXE's data section)
    private static readonly Box[] Boxes =
    [
        new(64, 1, 193, 10, 190, 12, 0, 1, 193, 10, 0, 0, 0, 3, 12, 1),
        new(262, 1, 55, 10, 190, 12, 0, 1, 55, 10, 0, 0, 1, 4, 0, 1),
        new(73, 183, 108, 13, 190, 12, 0, 184, 108, 13, 0, 0, 0, 2, 16, 10),
        new(196, 14, 61, 67, 190, 13, 144, 14, 110, 67, 1, 0, 0, 6, 13, 4),
        new(262, 14, 55, 63, 190, 13, 222, 14, 94, 63, 4, 0, 1, 5, 3, 4),
        new(262, 80, 55, 56, 190, 13, 222, 80, 94, 56, 2, 0, 4, 7, 6, 5),
        new(196, 84, 61, 62, 190, 13, 144, 84, 113, 62, 5, 0, 3, 9, 14, 5),
        new(262, 139, 55, 58, 190, 13, 222, 139, 94, 58, 3, 0, 5, 7, 9, 7),
        new(196, 199, 61, 13, 190, 12, 0, 146, 61, 13, 0, 0, 11, 10, 2, 7),
        new(196, 149, 61, 13, 190, 0x5F, 62, 30, 137, 134, 0, 14, 6, 10, 14, 7),
        new(196, 165, 61, 13, 190, 0x8F, 62, 46, 137, 134, 0, 14, 9, 11, 15, 7),
        new(196, 181, 61, 13, 190, 0x8F, 62, 62, 137, 134, 0, 14, 10, 10, 15, 7),
        new(1, 1, 57, 38, 255, 0, 0, 1, 57, 38, 0, 0, 12, 13, 12, 0),
        new(1, 41, 57, 38, 255, 0, 0, 41, 57, 38, 0, 0, 12, 14, 13, 17),
        new(1, 81, 57, 38, 255, 0, 0, 81, 57, 38, 0, 0, 13, 15, 14, 6),
        new(1, 121, 57, 38, 255, 0, 0, 121, 57, 38, 0, 0, 14, 16, 15, 9),
        new(1, 161, 57, 37, 255, 0, 0, 161, 57, 37, 0, 0, 15, 16, 16, 10),
        // C: entries 17 and 18 of the table are all zero (a 0x0 box at (0, 0), colour 0, every neighbour box 0). Box 13's Right
        //   neighbour is 17 (R031+0x10AE case Left/Right reads the table byte), so the cursor can stand on it: the frame is one pixel at (0, 0),
        //   Up/Down/Left/Right go back to box 0. The click scan (R031+0x0124: 18 entries, 19 when dropping) reaches both.
        new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
        new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
    ];

    /// <summary>The screen's id in the view catalogue.</summary>
    public const string ScreenId = "CharacterSheetScreen";

    /// <summary>
    /// The sheet's declared slots (the 1.2 view registry, step 9), from the box table: the party column (x up to 60, rows of 40); each
    /// box an area (the table's tests take both edges: width and height one more); each scrolling list's panel, its lines (from 9
    /// below the panel's top to 14 above its foot), its up and down arrows and its rows (8 pixels, from x + 8, 15 narrower); and the
    /// age and "(F)/(M)" column of box 1 (issue 5: the age ends at x 299, "(F)" starts at x 302: they move as one column).
    /// </summary>
    // orig: R031+0x0124 (the click tests), R031+0x1E42 (the list lines), the box table R136+0xBBE7
    public static IReadOnlyList<DeclaredSlot> DeclaredSlots { get; } = SlotsOfTheTable(Boxes);

    private static readonly Dictionary<string, DeclaredSlot> SlotsByName = DeclaredSlots.ToDictionary(s => s.Name, StringComparer.Ordinal);

    // ---- the Comfort interface's wide scrolls (senner007, GitHub PR 16; the layout chosen 2026-12-05) ----
    // With Comfort the Pack, Formulae and Saints scrolls open on the sheet's right half, over the attributes and skills, so the figure
    // stays in view and long item names fit on their line. Classic keeps the original's scrolls (62, 30 .. 62, 62, 137 wide).

    /// <summary>The left edge of a Comfort scroll: right of the figure's niche (whose right edge is at x 161).</summary>
    private const int ComfortScrollX = 162;

    /// <summary>The top of a Comfort scroll: just under the name box's text, level with the tops of the attribute and skill boxes.</summary>
    private const int ComfortScrollY = 10;

    /// <summary>How far right of the first copy of the scroll picture (137 pixels wide) the second copy is drawn to make it wider.</summary>
    private const int ComfortScrollStretch = 20;

    /// <summary>
    /// Where, from the scroll's left edge, the second copy takes over: past the second copy's left roll (its first 10 pixels), so the
    /// first copy's left roll and the second copy's right roll make one scroll.
    /// </summary>
    private const int ComfortScrollSeam = ComfortScrollStretch + 10;

    /// <summary>The scroll picture's width (armbrs13: the original's list panel width).</summary>
    private const int ScrollPictureWidth = 137;

    /// <summary>A Comfort scroll's width: both copies together (157); the second copy ends at x 318, by the screen's right edge.</summary>
    private const int ComfortScrollWidth = ComfortScrollStretch + ScrollPictureWidth;

    /// <summary>The box table with Comfort: the original's, with the Pack, Formulae and Saints scrolls moved right and widened.</summary>
    private static readonly Box[] ComfortBoxes =
        [.. Boxes.Select((b, i) => i is PackBox or FormulaeBox or SaintsBox
            ? b with { PanelX = ComfortScrollX, PanelY = ComfortScrollY, PanelW = ComfortScrollWidth }
            : b)];

    /// <summary>The declared slots with Comfort (the scrolls' lines, arrows and rows where the Comfort scrolls are), by name.</summary>
    private static readonly Dictionary<string, DeclaredSlot> ComfortSlotsByName =
        SlotsOfTheTable(ComfortBoxes).ToDictionary(s => s.Name, StringComparer.Ordinal);

    /// <summary>
    /// The box table of the interface in use: Classic's is the original's, Comfort's has the wide scrolls. Chosen at each use, never
    /// stored, so an interface switched in the settings during a game holds from the next draw, both ways.
    /// </summary>
    private Box[] Table => ui.ComfortInterface ? ComfortBoxes : Boxes;

    /// <summary>The declared slots of the interface in use, by name (see <see cref="Table"/>).</summary>
    private Dictionary<string, DeclaredSlot> SlotsNow => ui.ComfortInterface ? ComfortSlotsByName : SlotsByName;

    /// <summary>The figure's niche as the sheet copies it from the back page after drawing the figure again (x 60..197, y 13..182).</summary>
    // orig: the copy after the figure in R031+0x192E / R031+0x19E2 (ready, unready) and the drop, give and drag paths
    private static readonly (int X, int Y, int W, int H) FigureArea = (0x3C, 0x0D, 0x8A, 0xAA);

    /// <summary>
    /// The screen area saved under an open box: its panel and a column to its left, two to its right and 0x11 rows below (the
    /// scroll's shadow and rolls), restored when it closes.
    /// </summary>
    private static (int X, int Y, int W, int H) PanelArea(Box b) => (b.PanelX - 1, b.PanelY, b.PanelW + 3, b.PanelH + 0x11);

    /// <summary>
    /// The figure's niche without the two columns at x 196..197 that <see cref="FigureArea"/> takes from the boxes on its right (their
    /// frames' left edge, which the cursor frame recolours): what Comfort brings up to date under an open scroll, so that closing it
    /// gives back the boxes' frames as they were.
    /// </summary>
    private static readonly (int X, int Y, int W, int H) NicheArea = (FigureArea.X, FigureArea.Y, 196 - FigureArea.X, FigureArea.H);

    /// <summary>The sheet's columns and open panels that show all their rows (plan 16a): what, how many rows, the box's height.</summary>
    public static IReadOnlyList<(string What, int Rows, int Height)> RowBudgets { get; } =
    [
        ("the attributes", AttributeRows, Boxes[3].H),
        ("the weapon skills", WeaponSkillRows, Boxes[4].H),
        ("the learned skills", LearnedSkillRows, Boxes[5].H),
        ("the other skills", OtherSkillRows, Boxes[7].H),
        ("the attributes' open box", AttributeRows, Boxes[3].PanelH),
        ("the weapon skills' open box", WeaponSkillRows, Boxes[4].PanelH),
        ("the learned skills' open box", LearnedSkillRows, Boxes[5].PanelH),
        ("the other skills' open box", OtherSkillRows, Boxes[7].PanelH),
    ];

    /// <summary>The age box's texts as the pack check measures them (plan 16a, issue 5).</summary>
    public static AgeBoxTexts AgeBox { get; } = new(Boxes[1].X + 5, "exe:DS:2DE3", "exe:DS:2DE7", "exe:DS:2DEC", "exe:DS:2DF0", Boxes[1].X + Boxes[1].W);

    /// <summary>
    /// The age box's texts (plan 16a, issue 5): the label at its fixed place (<paramref name="LabelX"/>), the age column's two cells
    /// (the age, "age"; "(M)" or "(F)", "sex") and the box's right edge, which they must end before.
    /// </summary>
    /// <param name="LabelX">Where the label ("Age") starts.</param>
    /// <param name="LabelKey">The label's text.</param>
    /// <param name="AgeKey">The age's text (a number, measured at "99").</param>
    /// <param name="MaleKey">"(M)": the sex cell's text for a man.</param>
    /// <param name="FemaleKey">"(F)": the sex cell's text for a woman.</param>
    /// <param name="Right">The box's right edge.</param>
    public sealed record AgeBoxTexts(int LabelX, string LabelKey, string AgeKey, string MaleKey, string FemaleKey, int Right)
    {
        /// <summary>The keys of the texts in the age column (the age, "(M)" and "(F)").</summary>
        public IReadOnlyList<string> ColumnKeys => [AgeKey, MaleKey, FemaleKey];
    }

    /// <summary>
    /// A cell's offset from its column's left edge: the pack's (<paramref name="packEntry"/>, its layout.json entry for the column)
    /// when it places that cell, else the screen's (<paramref name="column"/>, the declared slot).
    /// </summary>
    public static int CellOffset(SlotLayout column, SlotLayout? packEntry, string cell)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (packEntry?.Cells is { } packCells && packCells.TryGetValue(cell, out var offset))
        {
            return offset;
        }
        return column.Cells![cell];
    }

    private static List<DeclaredSlot> SlotsOfTheTable(Box[] table)
    {
        var slots = new List<DeclaredSlot> { DeclaredSlot.List("party.rows", 0, 0, PartyPanel.Width + 1, 5, PartyPanel.RowHeight) };
        for (var i = 0; i < table.Length; i++)
        {
            var b = table[i];
            slots.Add(DeclaredSlot.Area($"box.{i}", b.X, b.Y, b.W + 1, b.H + 1));
            if (b.IsList)
            {
                slots.Add(DeclaredSlot.Area($"box.{i}.panel", b.PanelX, b.PanelY, b.PanelW + 1, b.PanelH + 1));
                slots.Add(DeclaredSlot.Area($"box.{i}.lines", b.PanelX, b.PanelY + 9, b.PanelW + 1, b.PanelH - 23 + 1));
                slots.Add(DeclaredSlot.Area($"box.{i}.up", b.PanelX, b.PanelY, b.PanelW + 1, 10));
                slots.Add(DeclaredSlot.Area($"box.{i}.down", b.PanelX, b.PanelY + b.PanelH - 14, b.PanelW + 1, 15));
                slots.Add(DeclaredSlot.List($"box.{i}.rows", b.PanelX + 8, b.PanelY + 9, b.PanelW - 15, b.Lines, 8,
                    "16a: the row height (8, the font's) a pack's line height would set") with
                { OpenToPacks = true, FontSlot = 1, Room = (b.PanelX + 8, b.PanelY + 9, b.PanelW - 15, b.Lines * 8) });
            }
        }
        slots.Add(AgeColumn());
        // plan 16a: the attributes' and the three skill groups' values and labels, each a column (the values at its left edge)
        slots.Add(TextColumn("attributes.column", 3, AttributeValueX, AttributeLabelX, ColumnTop, AttributeRows));
        slots.Add(TextColumn("skills.4.column", 4, SkillValueX, SkillLabelX, ColumnTop, WeaponSkillRows));
        slots.Add(TextColumn("skills.5.column", 5, SkillValueX, SkillLabelX, LearnedSkillsTop, LearnedSkillRows));
        slots.Add(TextColumn("skills.7.column", 7, SkillValueX, SkillLabelX, OtherSkillsTop, OtherSkillRows));
        return slots;
    }

    /// <summary>Where the age starts in its box, in the original: 0x19 from the box's left edge (x 287).</summary>
    private const int AgeOffset = 0x19;

    /// <summary>Where "(F)" / "(M)" start in the age box, in the original: 0x28 from its left edge (x 302).</summary>
    private const int SexOffset = 0x28;

    /// <summary>
    /// The age box's column (plan 16a, issue 5): the age and "(F)" / "(M)" move together, from the age's x to the box's right edge
    /// (its frame included); its cells the age (at its left edge) and the sex mark.
    /// </summary>
    private static DeclaredSlot AgeColumn()
    {
        var box = Boxes[1];
        var x = box.X + AgeOffset;
        var width = box.X + box.W + 1 - x;
        var column = DeclaredSlot.Area("age.column", x, box.Y, width, box.H + 1,
            "16a (issue 5): the age (x 287) and \"(F)\" / \"(M)\" (x 302) move together as one column");
        return Column(column, box, ("age", 0), ("sex", SexOffset - AgeOffset));
    }

    // the sheet's columns of values and labels in the original (plan 16a names them; the counts are literal, as the label tables are
    //   initialised after the slots)

    /// <summary>The x of the attributes' values.</summary>
    private const int AttributeValueX = 0xCA;

    /// <summary>The x of the attributes' labels.</summary>
    private const int AttributeLabelX = 0xED;

    /// <summary>The x of the skills' values (the third group's with Fixed; Original's are at 0x109).</summary>
    private const int SkillValueX = 0x10C;

    /// <summary>The x of the skills' labels.</summary>
    private const int SkillLabelX = 0x11D;

    /// <summary>The y of the first row of the attributes and of the weapon skills.</summary>
    private const int ColumnTop = 0x12;

    /// <summary>The y of the first row of the learned skills.</summary>
    private const int LearnedSkillsTop = 0x55;

    /// <summary>The y of the first row of the other skills.</summary>
    private const int OtherSkillsTop = 0x91;

    /// <summary>The y of the first value of the dormant box 17 (never drawn).</summary>
    private const int DormantAttributeValuesTop = 0x20;

    /// <summary>The rows of each column: the seven attributes, the seven weapon skills, six learned and six other skills.</summary>
    private const int AttributeRows = 7, WeaponSkillRows = 7, LearnedSkillRows = 6, OtherSkillRows = 6;

    /// <summary>
    /// A column of values and labels in box <paramref name="box"/> (plan 16a): from the values' x to the box's right edge, as tall as
    /// its rows 8 apart; its cells the values (at its left edge) and the labels.
    /// </summary>
    private static DeclaredSlot TextColumn(string name, int box, int valueX, int labelX, int top, int rows)
    {
        var b = Boxes[box];
        var width = b.X + b.W - valueX;
        var height = rows * OriginalRowStep;
        return Column(DeclaredSlot.Area(name, valueX, top, width, height), b, ("value", 0), ("label", labelX - valueX));
    }

    // a column of a box open to language packs (plan 16a): its cells (each text's offset from its left edge), its room the box
    private static DeclaredSlot Column(DeclaredSlot slot, Box box, params (string Name, int Offset)[] cells) =>
        slot with
        {
            Layout = slot.Layout with { Cells = cells.ToDictionary(c => c.Name, c => c.Offset, StringComparer.Ordinal) },
            OpenToPacks = true,
            FontSlot = 1,
            Room = (box.X, box.Y, box.W + 1, box.H + 1),
            CellNames = [.. cells.Select(c => c.Name)],
        };

    // ---- plan 16a: the sheet's rows and columns with a language pack's font and layout (without either, the original's) ----

    /// <summary>The original's distance between two rows of the sheet's texts.</summary>
    private const int OriginalRowStep = 8;

    /// <summary>How far apart the sheet's rows are: the pack font's layout line for slot 1 (the sheet's font) when it is taller than 8.</summary>
    private int RowStep => ui.RowFor(1, OriginalRowStep);

    /// <summary>
    /// A column of a box as laid out now: its x (the pack's, else the original's), the top of its <paramref name="count"/> rows and
    /// the rows' step. The top is the pack's when it moves the column; else the original's, or with taller rows as high as lets them
    /// end inside <paramref name="box"/> (<see cref="TopThatFits"/>).
    /// </summary>
    private (int X, int Top, int Step) ColumnAt(string name, int count, Box box)
    {
        var own = SlotsNow[name].Layout;
        var laid = Slot(name);
        var step = RowStep;
        var originalTop = own.Y ?? 0;
        int top;
        if (laid.Y is { } packTop && packTop != originalTop)
        {
            top = packTop;
        }
        else if (step == OriginalRowStep)
        {
            top = originalTop;
        }
        else
        {
            top = TopThatFits(originalTop, box.Y, box.H, count, step);
        }
        var x = laid.X ?? own.X ?? 0;
        return (x, top, step);
    }

    /// <summary>
    /// Where <paramref name="count"/> rows <paramref name="step"/> apart start in a box (<paramref name="boxY"/>, <paramref name="boxHeight"/>
    /// high): at the original's top if they end inside it from there, else higher, as far as the box's top line allows. The rows fit
    /// while count x step is no more than the box's height (ScreenLayouts.RowBudgets; the pack check says when they do not).
    /// </summary>
    private static int TopThatFits(int originalTop, int boxY, int boxHeight, int count, int step)
    {
        var highestThatEndsInside = boxY + boxHeight + 1 - count * step;
        var belowTheFrame = boxY + 1;
        return Math.Max(belowTheFrame, Math.Min(originalTop, highestThatEndsInside));
    }

    /// <summary>A cell of a column as laid out now: its offset from the column's left edge (the pack's, else the original's).</summary>
    private int CellOf(string name, string cell) => CellOffset(SlotsNow[name].Layout, Slot(name), cell);

    /// <summary>The top of an open panel's <paramref name="count"/> rows: 5 below the panel's top (the original's), with taller rows as high as lets them end inside it.</summary>
    private int PanelTop(Box b, int count)
    {
        var originalTop = b.PanelY + 5;
        return RowStep == OriginalRowStep ? originalTop : TopThatFits(originalTop, b.PanelY, b.PanelH, count, RowStep);
    }

    /// <summary>The y of a list's row <paramref name="row"/>: its rows' top plus that many rows (the original's: the panel's top + 9 + 8 row).</summary>
    private static int ListRowY(SlotLayout rows, int row) => (rows.Y ?? 0) + row * (rows.RowHeight ?? OriginalRowStep);

    /// <summary>The box table as the original has it (each box's rectangle and its panel's; whether the panel is a scrolling list): what the declared slots are made from.</summary>
    public static IReadOnlyList<(int X, int Y, int W, int H, int PanelX, int PanelY, int PanelW, int PanelH, bool IsList)> BoxTable { get; } =
        [.. Boxes.Select(b => (b.X, b.Y, b.W, b.H, b.PanelX, b.PanelY, b.PanelW, b.PanelH, b.IsList))];

    // a list line's highlight: its row of the panel's rows, the rows' width, a row high
    private static (int X, int Y, int Width, int Height) LineBox(SlotLayout rows, int line) =>
        (rows.X ?? 0, (rows.Y ?? 0) + line * (rows.RowHeight ?? 0), rows.Width ?? 0, rows.RowHeight ?? 0);

    // a declared slot as laid out now (a pack's of the same kind, else the table's numbers)
    private SlotLayout Slot(string name) => ui.Slot(ScreenId, SlotsNow[name]);

    /// <summary>The brush pictures of the boxes that open (index <see cref="Box.Picture"/>).</summary>
    private static readonly string[] Brushes = ["armbrs13", "armbrsh1", "armbrsh2", "armbrsh3", "armbrsh4", "armbrsh5"];

    // orig: R136+0xA4F7 = 290E:1E67 (the attribute and skill labels of the open boxes): OriginalWords.SheetLabels

    // the box texts R031+0x39C6 load their own copies: the short labels of cases 3 (and the dormant 17), 4, 5, 7 and their value formats
    private static readonly string[] AttributeLabels = ["exe:DS:2E2B", "exe:DS:2E2F", "exe:DS:2E33", "exe:DS:2E37", "exe:DS:2E3B", "exe:DS:2E3F", "exe:DS:2E43"];
    private static readonly string[] AttributeLabels17 = ["exe:DS:2EF2", "exe:DS:2EF6", "exe:DS:2EFA", "exe:DS:2EFE", "exe:DS:2F02", "exe:DS:2F06", "exe:DS:2F0A"];
    private static readonly string[] WeaponLabels = ["exe:DS:2E50", "exe:DS:2E55", "exe:DS:2E5A", "exe:DS:2E5F", "exe:DS:2E64", "exe:DS:2E69", "exe:DS:2E6E"];
    private static readonly string[] LearnedLabels = ["exe:DS:2E78", "exe:DS:2E7D", "exe:DS:2E82", "exe:DS:2E87", "exe:DS:2E8C", "exe:DS:2E91"];
    private static readonly string[] OtherLabels = ["exe:DS:2ECF", "exe:DS:2ED4", "exe:DS:2ED9", "exe:DS:2EDE", "exe:DS:2EE3", "exe:DS:2EE8"];

    /// <summary>The member shown, the cursor, the open box and the list rows (kept between visits, as the game's table).</summary>
    private readonly Simulation.SheetSession _s = new();

    /// <summary>The back page (the game's backdrop-window) the sheet restores rectangles from.</summary>
    private readonly Screen _backScreen = new();

    private GameState _state = null!;
    private SavedRegion? _underPanel;

    /// <summary>
    /// True when the back page is kept clean under an open scroll and the sheet under it is brought up to date after a change
    /// (<see cref="RedrawUnderScroll"/>): always with the Comfort interface (its wide scroll), and in the Classic interface of every
    /// player game (<see cref="OriginalBehaviour.FixSheetPanelLeftovers"/>). False only for the 1992 drawing (Faithful, Classic).
    /// </summary>
    private bool CleanUnderScroll => ui.ComfortInterface || _state.Behaviour.FixSheetPanelLeftovers;

    /// <summary>Keys the game's menu bar handles while the sheet is up (Alt-Q, Alt-P …); true when one was handled.</summary>
    public Func<int, bool>? MenuBarKey { get; set; }

    /// <summary>The saint page a click in the Saints list opens (the prayer screen, not part of this screen).</summary>
    public Action<int, int>? ShowSaint { get; set; }

    /// <summary>In a battle, for a member who left the field through an exit: the "can't view" message, and true (the sheet then stays on its member).</summary>
    public Func<int, bool>? CannotView { get; set; }

    private Canvas Back => new(_backScreen);

    private SavedScreen BackPage => new(_backScreen.Pixels, _backScreen.Palette);

    private Canvas Screen => ui.Canvas;

    private Character Member => _s.Member;

    private Box Current => Table[_s.Cursor];

    private int Index => _s.Index;

    // ---- the loop -------------------------------------------------------------------

    /// <summary>Sets the Save Game and Load Saved Game items of the hot keys and the menu bar (1 on, 2 off).</summary>
    public Action<int>? SaveAndLoad { get; set; }

    /// <summary>The game's party-headcount where the party shown is not the game's party (the character menu: 0); null: the party's members.</summary>
    // C: the Ctrl-F1..F5 case of the original's key handler tests `slot < party-headcount` (DS:A67E, signed) before the status
    public Func<int>? PartySize { get; set; }

    // C: member-sheet-screen sets DS:9920 = DS:9934 = 2 once the member is there (R031+0x0144) (no Save Game, no Load Saved Game while the sheet is up); R031+0x08F6
    //   on leaving (Esc, the member's own portrait or F key) sets both to 1, whatever they were before (a sheet opened from a stay leaves saving on); the return on an empty
    //   member box skips it
    public void Show(GameState state, int who)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var screen = ui.OnScreen("CharacterSheetScreen");
        _state = state;
        _s.Begin(state, who);
        // orig: member-sheet-screen's guard: status 0 or 5 leaves at once
        if (Member.Status is CharacterStatus.Empty or CharacterStatus.Away)
        {
            return;
        }
        SaveAndLoad?.Invoke(2);
        _s.MoveCursor(NameBox);
        _underPanel = null;
        // orig: R031+0x09B8 (1462:09B8) draft: fonts, pictures, then the sheet
        DrawSheet();
        _s.Closed();
        Outline(_s.Cursor, CursorColor);
        // orig: R031+0x018C the button waited out after drawing
        ScreenDrawing.WaitForRelease(ui);
        // C: the screen below keeps no GameUi.Redraw while the sheet is up: the party information sets party-icons-stale for the sheet's own test
        var below = ui.Redraw;
        ui.Redraw = null;
        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): an open list or the pack (with no list open ↑ / ↓ move the frame between the boxes)
        using var wheel = ui.UseSelectionList(() => _s.IsOpen && Current.IsList);
        try
        {
            Loop();
        }
        finally
        {
            ui.Redraw = below;
        }
    }

    private void Loop()
    {
        while (true)
        {
            // orig: R031+0x0124 draft, checked against the asm: R031+0x019D tests the button's state (the pointer where it is now),
            // acts, then waits the button out (R031+0x06BE; a click on the member's own row returns at R031+0x08E1 without waiting);
            // then the menu bar and a waiting key in the same pass; tests: ScreenInputTests
            var mouse = ui.LaidMouse;
            if (mouse.Left)
            {
                if (Click(mouse.X, mouse.Y))
                {
                    return;
                }
                ui.WaitForButtonRelease();
            }
            var key = ui.KeyAfterTheMouse(0, RedrawAfterPartyInformation);
            if (key != 0 && Key(key))
            {
                return;
            }
        }
    }

    /// <summary>party-icons-stale in the sheet's loop: the open box closed and the sheet drawn again, the cursor frame not.</summary>
    // orig: R031+0x06D2: if DS:9C46 { DS:9C46 = 0; the panel (root 0000:1588 / 0000:1716 with 0x100), R031+0x2518(member, 0xB), DS:867E = 0, the saved panel
    //   area DS:867A freed (0 after), R031+0x0A82(member) } (no R031+0x1D44: the cursor frame comes back with the next move)
    private void RedrawAfterPartyInformation()
    {
        _s.Closed();
        _underPanel = null;
        DrawSheet();
    }

    /// <summary>A click: on the sheet (a list line, its arrows, a box) or on the party panel. True to leave.</summary>
    private bool Click(int x, int y)
    {
        var b = Current;
        if (Slot("party.rows").RowAt(x, y) < 0)
        {
            if (_s.IsOpen && b.IsList && Slot($"box.{_s.Cursor}.lines").Contains(x, y))
            {
                ClickListLine(_s.Cursor, y);
            }
            else if (_s.IsOpen && b.IsList && Slot($"box.{_s.Cursor}.up").Contains(x, y))
            {
                // orig: the scroll's up arrow: `while (mouse-button-state & 1) { step; R030+0x3096(200); }` (R031+0x0286, R031+0x036A): the
                // button is tested before each step, and the 200 ms wait follows every step, the last one too
                while (ui.LaidMouse.Left)
                {
                    if (_s.ArrowUp() == Simulation.SheetStep.Scrolled)
                    {
                        DrawListPanel(_s.Cursor);
                    }
                    else
                    {
                        MoveSelection(-1, 8);
                    }
                    ui.Delay(200);
                }
            }
            else if (_s.IsOpen && b.IsList && Slot($"box.{_s.Cursor}.down").Contains(x, y))
            {
                // orig: the down arrow (R031+0x03E8, R031+0x04FD): the same loop; the end of the list breaks out before the wait
                while (ui.LaidMouse.Left)
                {
                    var step = _s.ArrowDown(Slot($"box.{_s.Cursor}.rows").Rows ?? b.Lines);
                    if (step == Simulation.SheetStep.None)
                    {
                        break;
                    }
                    if (step == Simulation.SheetStep.Scrolled)
                    {
                        DrawListPanel(_s.Cursor);
                    }
                    else
                    {
                        MoveSelection(1, 8);
                    }
                    ui.Delay(200);
                }
            }
            else
            {
                var i = BoxAt(x, y, 18);
                if (i == 18)
                {
                    i = 0;
                }
                if (_s.IsOpen && _underPanel is not null)
                {
                    Screen.Restore(_underPanel);
                    _underPanel = null;
                }
                if (_s.IsOpen && _s.Cursor == i)
                {
                    Outline(_s.Cursor, CursorColor);
                    _s.Closed();
                }
                else
                {
                    Outline(_s.Cursor, Current.Color);
                    Open(i);
                    _s.MoveCursor(i);
                }
            }
            return false;
        }
        var m = Slot("party.rows").RowOf(y);
        if (m == _s.Who)
        {
            // orig: R031+0x0635 to the clean-up (R031+0x08E1: R031+0x08F6, DS:9920 = DS:9934 = 1)
            SaveAndLoad?.Invoke(1);
            return true;
        }
        if (_state.Party.Slot(m).Status == CharacterStatus.Able)
        {
            // orig: R031+0x0124: in a battle (DS:907A == 1) a member standing on floor 0x9D gets thunk 09C0:1D51(m) instead
            if (CannotView?.Invoke(m) == true)
            {
                return false;
            }
            ShowMember(m);
            Outline(_s.Cursor, CursorColor);
        }
        return false;
    }

    /// <summary>A key; true to leave.</summary>
    private bool Key(int key)
    {
        if (key is >= Keys.F1 and <= Keys.F5 && (key & 0xFF) == 0)
        {
            var m = (key >> 8) - (Keys.F1 >> 8);
            if (m == _s.Who)
            {
                // orig: R031+0x0828 to the clean-up (R031+0x08E1)
                SaveAndLoad?.Invoke(1);
                return true;
            }
            if (_state.Party.Slot(m).Status == CharacterStatus.Able)
            {
                // orig: the battle branch (thunk 09C0:1D51) as for a click
                if (CannotView?.Invoke(m) == true)
                {
                    return false;
                }
                ShowMember(m);
                Outline(_s.Cursor, CursorColor);
            }
            return false;
        }
        if (key == Keys.Enter && _s.Cursor is >= FirstMemberBox and <= FirstMemberBox + 4)
        {
            var m = _s.Cursor - FirstMemberBox;
            if (_state.Party.Slot(m).Status == CharacterStatus.Empty)
            {
                // C: the original returns here without the clean-up of R031+0x08F6 (fonts and pointer stay as the sheet set them).
                return true;
            }
            // orig: the battle branch (thunk 09C0:1D51) before the `who != m` test: the sheet stays (no leaving for the member shown)
            if (CannotView?.Invoke(m) == true)
            {
                return false;
            }
            if (_s.Who != m)
            {
                ShowMember(m);
                return false;
            }
            key = Keys.Escape;
        }
        if (key == Keys.Escape)
        {
            Outline(_s.Cursor, Current.Color);
            // orig: R031+0x08F6 (1462:08F6) draft: restores fonts and pointer (pointer-shape-set(0, 0, DS:9C42) at R031+0x0924), DS:9920 = DS:9934 = 1
            (ui.PointerHotSpot, ui.PointerShape) = ((0, 0), null);
            SaveAndLoad?.Invoke(1);
            return true;
        }
        if (MenuBarKey?.Invoke(key) == true)
        {
            return false;
        }
        HandleKey(key);
        return false;
    }

    // orig: R031+0x10AE (1462:10AE) draft (bytes match); the sheet's key handler
    private void HandleKey(int key)
    {
        var b = Current;
        var listOpen = b.IsList && _s.IsOpen;
        var packOpen = b.HoldsItems && _s.IsOpen;
        switch (key)
        {
            case Keys.Enter:
                if (_s.IsOpen)
                {
                    ClosePanel();
                    Outline(_s.Cursor, CursorColor);
                }
                else
                {
                    Open(_s.Cursor);
                }
                return;
            case Keys.Left:
            case Keys.Right:
                if (_s.IsOpen)
                {
                    ClosePanel();
                }
                Outline(_s.Cursor, b.Color);
                _s.MoveCursor(key == Keys.Left ? b.Left : b.Right);
                Outline(_s.Cursor, CursorColor);
                return;
            case Keys.Up or Keys.Down when ui.ComfortInterface && ui.ShiftHeld && _s.Cursor == PackBox && _s.IsOpen:
                // Comfort: Shift with ↑ / ↓ moves the lit stack (in the original, and in Classic, it is the plain arrow)
                ShiftPackLine(key == Keys.Up ? -1 : 1);
                return;
            case Keys.Up when listOpen:
                switch (_s.KeyUp())
                {
                    case Simulation.SheetStep.Scrolled:
                        DrawListPanel(_s.Cursor);
                        break;
                    case Simulation.SheetStep.Select:
                        MoveSelection(-1, 5);
                        break;
                }
                return;
            case Keys.Down when listOpen:
                var keyRows = Slot($"box.{_s.Cursor}.rows");
                switch (_s.KeyDown(keyRows.Rows ?? b.Lines))
                {
                    case Simulation.SheetStep.Scrolled:
                        DrawListPanel(_s.Cursor);
                        break;
                    case Simulation.SheetStep.Moved:
                        // C: the original recolours at selected * 8 + the panel's top + 1 and + 9: the row above's strip and the row's own
                        var (_, aboveY, aboveW, aboveH) = LineBox(keyRows, _s.Selected(_s.Cursor) - 1);
                        var (_, lineY, lineW, lineH) = LineBox(keyRows, _s.Selected(_s.Cursor));
                        ui.Recolor(b.PanelX + 5, aboveY, aboveW, aboveH, ListSelected, ListColor);
                        ui.Recolor(b.PanelX + 5, lineY, lineW, lineH, ListColor, ListSelected);
                        break;
                }
                return;
            case Keys.Up:
            case Keys.Down:
                if (_s.IsOpen)
                {
                    ClosePanel();
                }
                Outline(_s.Cursor, b.Color);
                _s.MoveCursor(key == Keys.Up ? b.Up : b.Down);
                Outline(_s.Cursor, CursorColor);
                return;
            case Keys.PageUp when listOpen:
                _s.PageUp();
                DrawListPanel(_s.Cursor);
                return;
            case Keys.PageDown when listOpen:
                if (_s.PageDown())
                {
                    DrawListPanel(_s.Cursor);
                }
                return;
            case Keys.End when listOpen:
                _s.ToEnd();
                DrawListPanel(_s.Cursor);
                return;
            case Keys.Home when listOpen:
                _s.ToStart();
                DrawListPanel(_s.Cursor);
                return;
            case Keys.PageUp or Keys.PageDown or Keys.End or Keys.Home:
                return;
        }
        if (key is >= CtrlF1 and <= CtrlF1 + 0x400 && (key & 0xFF) == 0)
        {
            var m = (key >> 8) - (CtrlF1 >> 8);
            if (!_s.Lead(m, PartySize?.Invoke() ?? _state.Party.Slots.Count))
            {
                return;
            }
            DrawPanel();
            // C: the case falls through into the 1..5 "give" case with key = the new leader's number,
            // so with the pack open the item goes to member (m & 7) − 1 (Ctrl-F2 gives to member 0).
            GiveOrShowMember(m, packOpen);
            return;
        }
        if (key is 0x0231 or 0x0332 or 0x0433 or 0x0534 or 0x0635)
        {
            GiveOrShowMember(key, packOpen);
            return;
        }
        switch (char.ToLowerInvariant(Keys.CharacterOf(key)))
        {
            case 'd' when packOpen:
                // orig: R031+0x185E (D): the stack dropped, the saved panel rect onto the back page (R031+0x18FD), the figure and its
                //   copy to the screen, then a jump (R031+0x192B) to R031+0x17A6 (the list, the equipment box): past the new save of the
                //   panel rect that a give makes first (R031+0x1763..0x17A1)
                if (!_s.Drop(ui.ShiftHeld))
                {
                    return;
                }
                if (CleanUnderScroll)
                {
                    RedrawUnderScroll(PackBox);
                    return;
                }
                RedrawBodyUnderPanel();
                // BUG: OriginalBehaviour.FixSheetDropFigure - the screen under the open Pack is not saved again after D, so closing the Pack
                //   puts back the sheet as it was before the drop: a dropped worn item is still on the figure (the equipment box already says
                //   it is gone) until the sheet is drawn again. Reproduced (vis10 of DKSAVE8, the chainmail dropped: the original's frames
                //   equal the Faithful C#'s but for the pointer); SheetDropFigureTests. Fixed (an evident display fix, every player game,
                //   senner007's GitHub PR 16): saved again after the figure, as a give does.
                if (_state.Behaviour.FixSheetDropFigure)
                {
                    var (x, y, w, h) = PanelArea(Table[PackBox]);
                    _underPanel = Screen.Save(x, y, w, h);
                }
                DrawListPanel(PackBox);
                DrawBoxText(EquipmentBox);
                return;
            case 'a' when packOpen:
            case 'u' when packOpen:
                // orig: R031+0x192E / R031+0x19E2 (SheetSession.Equip / Unequip: no test of the line)
                if (Keys.IsLetter(key, 'a'))
                {
                    _s.Equip();
                }
                else
                {
                    _s.Unequip();
                }
                AfterEquipping();
                return;
            case 'p' when _s.Cursor == PackBox && _s.IsOpen:
                // orig: R031+0x1B2C (SheetSession.Drink: no test of the pack's count)
                if (!_s.Drink())
                {
                    return;
                }
                DrawPanel();
                if (CleanUnderScroll)
                {
                    RedrawUnderScroll(PackBox);
                    return;
                }
                DrawListPanel(PackBox);
                DrawBoxText(EquipmentBox);
                return;
            case 'd' or 'a' or 'u' or 'p':
                // orig: R031+0x185E (D), R031+0x192E (A), R031+0x19E2 (U), R031+0x1B2C (P): without the pack open (P: the cursor on
                //   another box) the case returns at R031+0x1D40; the open box stays open (only the default case R031+0x1C66 closes it)
                return;
        }
        if (key == Keys.AltQ)
        {
            // orig: the key handler's case 0x1000 R031+0x1C3C: R031+0x08F6(-1) (the clean-up: DS:9920 = DS:9934 = 1, the pointer's shape),
            //   then the quit question root 0000:13A0, which asks "Quit to DOS?" in the font the sheet runs with (3); after "no" the sheet goes on
            //   with Save Game and Load Saved Game offered again (vis10 session b25font-sheet-menu: the original's box in font 3)
            SaveAndLoad?.Invoke(1);
            if (new MessageBox(ui).Ask(ui.Words(ScreenTexts.QuitToDos)))
            {
                throw new QuitGameException();
            }
            return;
        }
        // orig: the default case: any other key closes the open box
        if (_s.IsOpen)
        {
            ClosePanel();
        }
    }

    /// <summary>
    /// 1..5 with the pack open: give the line's item (Shift: the stack) to that member;
    /// otherwise the original takes (key &amp; 0xF) + 11 as a member and reads party records
    /// 12..16, past the table.
    /// </summary>
    private void GiveOrShowMember(int key, bool packOpen)
    {
        if (packOpen)
        {
            // orig: R031+0x10AE the 1..5 case (SheetSession.Give: Ctrl-F1's member −1 gives nothing, a DIVERGENCE noted there)
            if (!_s.Give(key, ui.ShiftHeld))
            {
                return;
            }
            if (CleanUnderScroll)
            {
                RedrawUnderScroll(PackBox);
                return;
            }
            RedrawBodyUnderPanel();
            _underPanel = Screen.Save(Current.PanelX - 1, Current.PanelY, Current.PanelW + 3, Current.PanelH + 0x11);
            DrawListPanel(PackBox);
            DrawBoxText(EquipmentBox);
            return;
        }
        // DIVERGENCE: the original reads party[(key & 0xF) + 11] (records past the five members, normally not "able"),
        // draws member frame 12..16 from past the frame table and redraws the sheet; here the sheet is redrawn only.
        _s.Closed();
        _underPanel = null;
        DrawSheet();
        Outline(_s.Cursor, CursorColor);
    }

    // ---- lists ----------------------------------------------------------------------

    /// <summary>
    /// A click on a list line selects it; where the button is released decides the rest: on
    /// another pack line the item moves there, on a formula or saint its page opens, on the
    /// equipment box the line's pack item is readied, on a member in the panel it is given.
    /// </summary>
    // orig: R031+0x1E42 (1462:1E42) draft (bytes match)
    private void ClickListLine(int k, int y)
    {
        var b = Table[k];
        var shift = ui.ShiftHeld;
        var rows = Slot($"box.{k}.rows");
        var line = rows.RowOf(y);
        if (!_s.HasLine(k, line))
        {
            return;
        }
        ui.Recolor(LineBox(rows, _s.Selected(k)), ListSelected, ListColor);
        _s.SelectLine(line);
        ui.Recolor(LineBox(rows, _s.Selected(k)), ListColor, ListSelected);
        ScreenDrawing.WaitForRelease(ui);
        var (mx, my) = (ui.LaidMouse.X, ui.LaidMouse.Y);
        var index = line + _s.Top(k);
        if (Slot("party.rows").RowAt(mx, my) < 0)
        {
            if (Slot($"box.{k}.panel").Contains(mx, my))
            {
                if (k == PackBox)
                {
                    // C: the drop line is (y − top − k) / 8 with k = 9, the same as the pick line's 9 (the rows' top: the panel's + 9).
                    var to = Math.Max(0, rows.RowOf(my));
                    // orig: R031+0x5922 (item-relocate) via SheetSession.MovePackLine (moved when line `to` holds a stack)
                    if (_s.MovePackLine(k, rows.RowOf(y), to))
                    {
                        // BUG: OriginalBehaviour.FixSheetDragHighlight - after the move the lit line is still the one the stack was picked
                        //   from (R031+0x2044 relocates, R031+0x204F redraws the list, nothing writes the box's lit line between them), now
                        //   another stack, and U, A, D, P act on that one. Reproduced (vis10 of DKSAVE8, the Crossbow dragged from line 0 to
                        //   3: the original's frames equal the Faithful C#'s but for the pointer); SheetIssue18Tests. Fixed (an evident
                        //   display fix, every player game, senner007's GitHub issue 18): the line the stack now stands on is lit (only when
                        //   it moved: a drop past the last stack moves nothing, and the picked line stays lit).
                        if (_state.Behaviour.FixSheetDragHighlight && _s.HasLine(k, to))
                        {
                            _s.SelectLine(to);
                        }
                        DrawListPanel(k);
                    }
                }
                else if (k is FormulaeBox or SaintsBox)
                {
                    if (k == FormulaeBox)
                    {
                        // orig: alchemy-screen-overlay-entry → R033+0x16FA (alchemy-screen-body), formula from R031+0x42AC
                        alchemy.ShowFormula(_state, _s.Who, NthFormula(index));
                    }
                    else
                    {
                        // orig: thunk 09C0:200D(who, saint from R031+0x433C, 0): the saint page (R034, another screen)
                        ShowSaint?.Invoke(_s.Who, NthSaint(index));
                    }
                    DrawSheet();
                    Open(k);
                }
            }
            else if (BoxAt(mx, my, 19) == EquipmentBox)
            {
                // orig: SheetSession.EquipLine (any list's line number readies that pack stack)
                _s.EquipLine(index);
                AfterEquipping();
            }
        }
        // orig: the drop on the party panel (SheetSession.GiveTo tests the member's status)
        else if (b.HoldsItems && _s.GiveTo(Slot("party.rows").RowOf(my), index, shift))
        {
            // DORMANT: the original also redraws for a drag from the equipment box (k == 6), which is no list and never gets here.
            if (k == PackBox && CleanUnderScroll)
            {
                RedrawUnderScroll(PackBox);
            }
            else if (k == PackBox)
            {
                RedrawBodyUnderPanel();
                _underPanel = Screen.Save(b.PanelX - 1, b.PanelY, b.PanelW + 3, b.PanelH + 0x11);
                DrawListPanel(PackBox);
                DrawBoxText(EquipmentBox);
            }
        }
    }

    /// <summary>
    /// Comfort, the Pack open: Shift+↑ / Shift+↓ move the lit stack one line up or down (senner007's proposal, GitHub issue 18) by
    /// the relocation a drag makes (<see cref="Simulation.SheetSession.MovePackLine"/>), and the highlight follows it as ↑ / ↓ move
    /// it: one line, or the list one line when the stack leaves the page. At the first stack ↑, and at the last ↓, do nothing.
    /// The original has no such keys: Shift with an arrow gives the BIOS the same key as the arrow, and the sheet moves the
    /// highlight only (vis10 of DKSAVE8, Shift held: the original's frames equal the Faithful C#'s but for the pointer).
    /// </summary>
    private void ShiftPackLine(int step)
    {
        var line = _s.Selected(PackBox);
        if (step < 0 ? _s.Index == 0 : !_s.HasLine(PackBox, line + 1))
        {
            return;
        }
        // the lines are counted from the list's top on show: line − 1 is the stack above the page when the lit line is its first
        _s.MovePackLine(PackBox, line, line + step);
        if (step < 0)
        {
            if (_s.KeyUp() == Simulation.SheetStep.Select)
            {
                _s.Select(-1);
            }
        }
        else
        {
            _s.KeyDown(Slot($"box.{PackBox}.rows").Rows ?? Table[PackBox].Lines);
        }
        DrawListPanel(PackBox);
    }

    /// <summary>After readying or unreadying: the figure, the open box again, and the equipment summary.</summary>
    private void AfterEquipping()
    {
        if (CleanUnderScroll)
        {
            RedrawUnderScroll(_s.Cursor);
            return;
        }
        if (_underPanel is not null)
        {
            Back.Restore(_underPanel);
        }
        DrawBody();
        Screen.CopyFrom(BackPage, FigureArea.X, FigureArea.Y, FigureArea.W, FigureArea.H);
        if (_s.Cursor == PackBox)
        {
            var b = Table[PackBox];
            _underPanel = Screen.Save(b.PanelX - 1, b.PanelY, b.PanelW + 3, b.PanelH + 0x11);
            DrawListPanel(_s.Cursor);
        }
        else
        {
            Open(_s.Cursor);
        }
        var e = Table[EquipmentBox];
        Screen.CopyFrom(BackPage, e.X, e.Y, e.W, e.H);
        DrawBoxText(EquipmentBox);
    }

    /// <summary>The figure is drawn again and copied over the sheet (which also wipes the open panel).</summary>
    private void RedrawBodyUnderPanel()
    {
        if (_underPanel is not null)
        {
            Back.Restore(_underPanel);
        }
        DrawBody();
        Screen.CopyFrom(BackPage, FigureArea.X, FigureArea.Y, FigureArea.W, FigureArea.H);
    }

    // C: the mouse paths recolour from x + 8, the keyboard paths from x + 5 (the same pixels change: the text starts at x + 9).
    private void MoveSelection(int step, int xOffset)
    {
        var b = Current;
        var rows = Slot($"box.{_s.Cursor}.rows");
        var (_, y0, w0, h0) = LineBox(rows, _s.Selected(_s.Cursor));
        ui.Recolor(b.PanelX + xOffset, y0, w0, h0, ListSelected, ListColor);
        _s.Select(step);
        var (_, y1, w1, h1) = LineBox(rows, _s.Selected(_s.Cursor));
        ui.Recolor(b.PanelX + xOffset, y1, w1, h1, ListColor, ListSelected);
    }

    /// <summary>The n-th known formula (by formula number).</summary>
    // orig: R031+0x42AC (1462:42AC) draft (bytes match)
    private int NthFormula(int n) => KnownFormulas(Member).Skip(n).FirstOrDefault();

    /// <summary>
    /// The formulae a member knows, by number: the game's (its 22 bytes), then a played mod's new formulae (release 1.3 step R5c, 66 and
    /// up), which the scroll lists after the game's. Without such a mod, the game's alone.
    /// </summary>
    private static IEnumerable<int> KnownFormulas(Character m) => m.Formulas.Order().Concat(m.NewFormulas);

    /// <summary>The n-th known saint (by saint number).</summary>
    // orig: R031+0x433C (1462:433C) draft (bytes match)
    // C: to the layer's count: the game's 136, then a played mod's new saints (release 1.3 step R5b), which the member may know
    private int NthSaint(int n) => Member.Saints.Where(i => i < _state.Data.SaintCount).Order().Skip(n).FirstOrDefault();

    // ---- boxes ----------------------------------------------------------------------

    /// <summary>The first box (of <paramref name="limit"/>) containing the point, or <paramref name="limit"/>.</summary>
    private int BoxAt(int x, int y, int limit)
    {
        for (var i = 0; i < limit; i++)
        {
            // C: the original scans 18 (19 when dropping) table entries; entries 17 and 18 are zero rectangles at (0, 0).
            if (Slot($"box.{i}").Contains(x, y))
            {
                return i;
            }
        }
        return limit;
    }

    /// <summary>
    /// Opens a box: a box that opens nothing just takes the cursor (on the name box a second
    /// time it makes the member the leader); the others show their brush or scroll with details.
    /// </summary>
    // orig: R031+0x264C (1462:264C) draft (bytes match)
    private void Open(int k)
    {
        var b = Table[k];
        if (!b.Opens)
        {
            if (k == NameBox && _s.Cursor == k)
            {
                _s.LeadShown();
                DrawPanel();
                Screen.CopyFrom(BackPage, b.X, b.Y, b.W, b.H);
                DrawBoxText(NameBox);
            }
            // C: DS:867E (a box is open) is left as it was: after a click from an open box onto one that opens nothing, keys still act as if open.
            Outline(k, CursorColor);
            return;
        }
        if (_underPanel is not null)
        {
            Screen.Restore(_underPanel);
        }
        _underPanel = Screen.Save(b.PanelX - 1, b.PanelY, b.PanelW + 3, b.PanelH + 0x11);
        if (b.IsList)
        {
            // Comfort and the Classic player games keep the back page as the sheet's background and figure (the scroll is put together
            // on it and taken off again)
            var area = PanelArea(b);
            var background = CleanUnderScroll ? Back.Save(area.X, area.Y, area.W, area.H) : null;
            // The scroll unrolls: four growing pieces, then the whole scroll (each drawn on the back page and copied over).
            foreach (var (picture, offset) in new[] { ("armbrsh8", 0x71), ("armbrsh9", 0x67), ("armbrs10", 0x4E), ("armbrs12", 0x11), ("armbrs13", 0) })
            {
                Back.Restore(_underPanel);
                ScreenDrawing.Overlay(ui, picture, b.PanelX, b.PanelY + offset, Back);
                Screen.CopyFrom(BackPage, b.PanelX, b.PanelY, b.PanelW, b.PanelH);
                ui.Wait(20, skippable: false);
            }
            if (ui.ComfortInterface)
            {
                DrawOverlappingScroll(b);
            }
            if (background is not null)
            {
                Back.Restore(background);
            }
            else
            {
                // BUG: OriginalBehaviour.FixSheetPanelLeftovers - the screen under the scroll, text included, stays in the back page
                //   (R031+0x2749 saves it, R031+0x2815 draws it there for each piece of the unroll, as R031+0x1999 (A) and R031+0x1A50
                //   (U) do again); the equipment and load boxes, copied back from it (R031+0x1B21) and written again, show old letters
                //   under the new and the equipment box loses its frame's top line. Reproduced (vis10 of DKSAVE8: the Pack, U; Saints,
                //   then the Pack, U: the original's frames equal the Faithful C#'s but for the pointer); SheetIssue18Tests. Fixed (an
                //   evident display fix, every player game, senner007's GitHub issue 18): the clean background is given back here, and
                //   the sheet under the scroll is brought up to date as with Comfort (RedrawUnderScroll).
                Back.Restore(_underPanel);
            }
            // C: thunk 09C0:1905("full up", "a") is a heap check with no visible effect.
        }
        else
        {
            ScreenDrawing.Overlay(ui, Brushes[b.Picture], b.PanelX, b.PanelY);
        }
        DrawPanelText(k);
        _s.Opened();
    }

    // orig: R031+0x0950 (1462:0950) draft (bytes match)
    private void ClosePanel()
    {
        if (_underPanel is not null)
        {
            Screen.Restore(_underPanel);
            _underPanel = null;
        }
        // orig: R031+0x09A2: pointer-shape-set(0, 0, DS:9C42) whether a panel was open or not (GameUi.PointerHotSpot)
        (ui.PointerHotSpot, ui.PointerShape) = ((0, 0), null);
        _s.Closed();
    }

    /// <summary>
    /// The cursor frame round a box; the party rows (colour 255) are redrawn plain instead,
    /// with the member's frame.
    /// </summary>
    // orig: R031+0x1D44 (1462:1D44) draft (bytes match)
    private void Outline(int k, byte color)
    {
        var b = Table[k];
        if (color == 0xFF)
        {
            // DIVERGENCE: the original redraws only panel row k − 12 (party-panel-frame-set(k − 12)); here the whole panel.
            DrawPanel();
            return;
        }
        Screen.Outline(b.X, b.Y, b.W, b.H, color);
    }

    /// <summary>The scroll of a list box again, with its lines.</summary>
    // orig: R031+0x25DE (1462:25DE) draft (bytes match)
    private void DrawListPanel(int k)
    {
        var b = Table[k];
        if (ui.ComfortInterface)
        {
            DrawOverlappingScroll(b);
        }
        else
        {
            ScreenDrawing.Overlay(ui, "armbrs13", b.PanelX, b.PanelY);
        }
        DrawPanelText(k);
    }

    /// <summary>
    /// Comfort: a wide scroll (senner007's, PR 16), the scroll picture twice, the second <see cref="ComfortScrollStretch"/> pixels
    /// right of the first and shown from <see cref="ComfortScrollSeam"/> on. Both copies are put together on the back page over
    /// the sheet as it looks with the scroll closed (the saved panel area), so the picture's see-through pixels show the sheet as
    /// the original's scroll does; then copied onto the screen, and the back page is given back its background and figure.
    /// </summary>
    private void DrawOverlappingScroll(Box b)
    {
        var (x, y, w, h) = PanelArea(b);
        var background = Back.Save(x, y, w, h);
        if (_underPanel is not null)
        {
            Back.Restore(_underPanel);
        }
        ScreenDrawing.Overlay(ui, "armbrs13", b.PanelX, b.PanelY, Back);
        Screen.CopyFrom(BackPage, x, y, b.PanelX + ComfortScrollSeam - x, h);
        ScreenDrawing.Overlay(ui, "armbrs13", b.PanelX + ComfortScrollStretch, b.PanelY, Back);
        Screen.CopyFrom(BackPage, b.PanelX + ComfortScrollSeam, y, x + w - (b.PanelX + ComfortScrollSeam), h);
        Back.Restore(background);
    }

    /// <summary>
    /// A scroll open, with Comfort or in a Classic player game (<see cref="CleanUnderScroll"/>): after something under it changed (an
    /// item readied, unreadied, dropped, given, drunk), the sheet as it looks with the scroll closed is brought up to date (the
    /// figure, the equipment and the load, as the original redraws them) and kept as the saved panel area, and the scroll is drawn
    /// again over it. Closing the scroll then shows the sheet exactly as it is now. (The 1992 drawing, Faithful Classic, draws these
    /// over the open scroll from a back page that holds the old screen: RedrawBodyUnderPanel, AfterEquipping.)
    /// </summary>
    private void RedrawUnderScroll(int k)
    {
        var b = Table[k];
        if (_underPanel is not null)
        {
            Screen.Restore(_underPanel);
        }
        DrawBody();
        Screen.CopyFrom(BackPage, NicheArea.X, NicheArea.Y, NicheArea.W, NicheArea.H);
        // the equipment box's text is drawn on the clean page copied over the box from its frame's top-left corner (the frame runs
        // from x to x + W, the copy to x + W - 1): its top and left lines are kept as they are on the screen (framed or not)
        var e = Table[EquipmentBox];
        var (top, left) = (Screen.Save(e.X, e.Y, e.W, 1), Screen.Save(e.X, e.Y, 1, e.H));
        DrawBoxText(EquipmentBox);
        Screen.Restore(top);
        Screen.Restore(left);
        var (x, y, w, h) = PanelArea(b);
        _underPanel = Screen.Save(x, y, w, h);
        DrawListPanel(k);
    }

    // ---- drawing the sheet ----------------------------------------------------------

    private void ShowMember(int m)
    {
        _s.Show(m);
        _underPanel = null;
        DrawSheet();
    }

    /// <summary>The background, the figure, the panel with the member's frame, and the text of every box.</summary>
    // orig: R031+0x0A82 (1462:0A82) draft (bytes match)
    private void DrawSheet()
    {
        var picture = ui.Assets.Picture("armback");
        Back.DrawPicture(picture);
        Screen.UsePalette(picture);
        DrawBody();
        Screen.CopyFrom(BackPage, 0x3C, 0, 0x104, 0xC8);
        DrawPanel();
        for (var i = 0; i < BoxCount; i++)
        {
            DrawBoxText(i);
        }
        // orig: R031+0x0B0B: pointer-shape-set(0, 0, DS:9C42) after the boxes: the sheet's gauntlet has hot spot (0, 0), also when it was
        //   opened from the map (GameUi.PointerHotSpot); tests: PointerHotSpotTests
        (ui.PointerHotSpot, ui.PointerShape) = ((0, 0), null);
    }

    /// <summary>The party panel on the sheet's left edge, the shown member framed.</summary>
    // orig: R031+0x2518 (1462:2518) draft (bytes match): the frame from the table at far 290E:3829
    private void DrawPanel()
    {
        Screen.CopyFrom(BackPage, 0, 0, PartyPanel.Width, Canvas.Height);
        panel.Draw(Screen, _state.Party);
        Screen.Outline(0, _s.Who * PartyPanel.RowHeight, 59, _s.Who == 4 ? 39 : 40, MemberFrameColor);
    }

    /// <summary>
    /// The figure on the back page: limb armour, vital armour, hand weapon, shield, missile
    /// weapon over the plain figure, each by its item type.
    /// </summary>
    // orig: R031+0x0B22 (1462:0B22) draft (bytes match)
    private void DrawBody()
    {
        var m = Member;
        var back = Back;
        void Draw(string? picture)
        {
            if (picture is not null)
            {
                ScreenDrawing.Overlay(ui, picture, 0x3B, 0x0D, back);
            }
        }
        var last = "armsback";
        Draw(last);
        // C: the original keeps the picture handle in one variable; an armour type outside its switch draws the previous picture again and frees
        // it again (R031+0x0BF6, +0x0C8C): DOS checks only the arena signature, which the freed block keeps, so the sheet goes on.
        last = LimbArmorPicture(m.LimbArmor.Type) ?? last;
        Draw(last);
        last = VitalArmorPicture(m.VitalArmor.Type) ?? last;
        Draw(last);
        if (!m.Weapon.IsEmpty && WeaponPicture(m.Weapon.Type) is { } weapon)
        {
            Draw($"weapon{weapon}");
        }
        if (!m.Shield.IsEmpty)
        {
            Draw(m.Shield.Type == 0x5F ? "smallsh" : "mediumsh");
        }
        if (!m.MissileWeapon.IsEmpty && MissilePicture(m.MissileWeapon.Type) is { } missile)
        {
            Draw($"weapon{missile}");
        }
    }

    private static string? LimbArmorPicture(int type) => type switch
    {
        0x4C or 0x4D => "pad-lims",
        0x4E => "leat-lim",
        0x4F => "studlim",
        0x50 => "cuirblim",
        0x51 => "scalelim",
        0x52 => "chainlim",
        0x53 => "briglim",
        0x54 => "platelim",
        _ => null,
    };

    private static string? VitalArmorPicture(int type) => type switch
    {
        0x43 or 0x44 => "pad-vit",
        0x45 => "leat-vit",
        0x46 => "studvit",
        0x47 => "cuirbvit",
        0x48 => "scalevit",
        0x49 => "chainvit",
        0x4A => "brigvit",
        0x4B => "platevit",
        _ => null,
    };

    /// <summary>The WEAPONn picture of a hand weapon type (types 7 and 23 share picture 0, 9 and 26 picture 1).</summary>
    private static int? WeaponPicture(int type) => type switch
    {
        >= 0 and <= 6 => type + 2,
        7 or 23 => 0,
        8 => 9,
        9 or 26 => 1,
        >= 10 and <= 21 => type + 1,
        22 => 24,
        24 or 25 => type + 2,
        >= 27 and <= 33 => type + 1,
        _ => null,
    };

    /// <summary>The picture of a missile weapon type: as for hand weapons, but type 23 is picture 23.</summary>
    private static int? MissilePicture(int type) => type switch
    {
        23 => 23,
        >= 24 and <= 33 => WeaponPicture(type),
        _ => null,
    };

    /// <summary>The text of a box on the sheet itself.</summary>
    // orig: R031+0x39C6 (1462:39C6) draft (bytes match), called through R031+0x39A0
    private void DrawBoxText(int i)
    {
        var m = Member;
        var b = Table[i];
        var t = ui.Text;
        var c = Screen;
        switch (i)
        {
            case 0:
                c.CopyFrom(BackPage, b.X, b.Y, b.W, b.H);
                t.Draw(c, b.X + 5, 3, m.Name, TextColor);
                t.Draw(c, b.X + 0x82, b.Y + 3, ui.Words(_state.Party.LeaderIndex == _s.Who ? "exe:DS:2DD1" : "exe:DS:2DD8"), TextColor);
                break;
            case 1:
                t.Draw(c, b.X + 5, b.Y + 3, ui.Words("exe:DS:2DE3"), TextColor);
                // the age and (F) / (M): one column (its declared slot; at x b.X + 0x19, the sex 0x0F to its right)
                var ageX = Slot("age.column").X ?? b.X + AgeOffset;
                t.Draw(c, ageX + CellOf("age.column", "age"), b.Y + 3, ui.Format("exe:DS:2DE7", m.Age), TextColor);
                t.Draw(c, ageX + CellOf("age.column", "sex"), b.Y + 3, ui.Words(m.IsFemale ? "exe:DS:2DF0" : "exe:DS:2DEC"), TextColor);
                break;
            case 2:
                c.CopyFrom(BackPage, b.X, b.Y, b.W, b.H);
                string[] loads = ["exe:DS:2DF4", "exe:DS:2DFF", "exe:DS:2E0B", "exe:DS:2E16"];
                t.Draw(c, b.X + 0x0C, b.Y + 4, ui.Words(loads[MemberRules.EncumbranceBand(_state, _s.Who)]), TextColor);
                // C: the load is a signed byte (record +0x35) and the limit Str + End in int; "%02d/%02d" (DS:2E21) prints a negative load as "-5".
                t.Draw(c, b.X + 0x48, b.Y + 4, ui.Format("exe:DS:2E21", (sbyte)m.Encumbrance, m[Attribute.Strength] + m[Attribute.Endurance]), TextColor);
                break;
            case 3:
                DrawAttributeColumn(b);
                break;
            case 17:
                // DORMANT: case 17 (the same labels, values from y 0x20) is never drawn: the sheet draws boxes 0..16.
                for (var j = 0; j < AttributeRows; j++)
                {
                    t.Draw(c, AttributeLabelX, ColumnTop + j * OriginalRowStep, ui.Words(AttributeLabels17[j]), TextColor);
                    t.Draw(c, AttributeValueX, DormantAttributeValuesTop + j * OriginalRowStep, ui.Format("exe:DS:2F0D", m.Attributes[j], m.AttributeMaximums[j]), TextColor);
                }
                break;
            case 4:
                DrawSkillColumn(4, WeaponLabels, "exe:DS:2E73", 0, SkillValueX);
                break;
            case 5:
                DrawSkillColumn(5, LearnedLabels, "exe:DS:2E95", 7, SkillValueX);
                break;
            case 6:
                c.CopyFrom(BackPage, b.X, b.Y, b.W, b.H);
                string[] none = ["exe:DS:2E9A", "exe:DS:2EA4", "exe:DS:2EAF", "exe:DS:2EBA", "exe:DS:2EC4"];
                for (var slot = 0; slot < 5; slot++)
                {
                    var code = Inventory.EquippedType(_state, _s.Who, (EquipmentSlot)slot) != -1 ? Inventory.Equipped(_state, _s.Who, (EquipmentSlot)slot) : -1;
                    t.Draw(c, b.X + 4, 0x58 + slot * 10, code != -1 ? ui.ItemShortName(code, _state.Item(code).ShortName) : ui.Words(none[slot]), TextColor);
                }
                DrawBoxText(2);
                break;
            case 7:
                // BUG: OriginalBehaviour.FixSheetSkillValueColumn - the third group's values (Healing to Woodwise) are printed at the
                //   box's x + 3 (0x109), three pixels left of the two groups above (0x10C, DS:2E73 / DS:2E95's columns), so their column
                //   stands out of line. Reproduced (the original's frame of vis10 comm-inn is byte-identical to the Faithful C#'s);
                //   CharacterSheetSkillColumnTests. Fixed (an evident display fix, every player game, GitHub issue 4): at 0x10C.
                DrawSkillColumn(7, OtherLabels, "exe:DS:2EED", 13, _state.Behaviour.FixSheetSkillValueColumn ? SkillValueX : b.X + 3);
                break;
        }
    }

    /// <summary>
    /// The attributes' box: each attribute's label and its value / maximum ("exe:DS:2E46"), as one column (plan 16a: moved, its
    /// cells and its rows a pack's; else the original's: values at 0xCA, labels at 0xED, 8 apart from y 0x12).
    /// </summary>
    private void DrawAttributeColumn(Box box)
    {
        const string name = "attributes.column";
        var m = Member;
        var (x, top, step) = ColumnAt(name, AttributeRows, box);
        var labelX = x + CellOf(name, "label");
        var valueX = x + CellOf(name, "value");
        for (var j = 0; j < AttributeRows; j++)
        {
            var y = top + j * step;
            ui.Text.Draw(Screen, labelX, y, ui.Words(AttributeLabels[j]), TextColor);
            ui.Text.Draw(Screen, valueX, y, ui.Format("exe:DS:2E46", m.Attributes[j], m.AttributeMaximums[j]), TextColor);
        }
    }

    /// <summary>
    /// A skill group's box: each skill's label and value, as one column (plan 16a: moved, its cells and its rows a pack's; else the
    /// original's: labels at 0x11D, values at <paramref name="originalValueX"/>, 8 apart from the box's top line).
    /// </summary>
    /// <param name="originalValueX">Where the original draws the values: 0x10C, or 0x109 for the third group with Original's slip.</param>
    private void DrawSkillColumn(int box, string[] labels, string valueFormat, int firstSkill, int originalValueX)
    {
        var name = $"skills.{box}.column";
        var (x, top, step) = ColumnAt(name, labels.Length, Table[box]);
        var labelX = x + CellOf(name, "label");
        // the values keep their place relative to the column's left edge (0x10C): Original's slip moves with the column
        var valueX = x + CellOf(name, "value") + (originalValueX - SkillValueX);
        for (var j = 0; j < labels.Length; j++)
        {
            var y = top + j * step;
            ui.Text.Draw(Screen, labelX, y, ui.Words(labels[j]), TextColor);
            ui.Text.Draw(Screen, valueX, y, ui.Format(valueFormat, Member.Skills[firstSkill + j]), TextColor);
        }
    }

    // the open panels' labels: the far table R136+0xA4F7
    private string FullLabel(int k) => ui.Word(OriginalWords.SheetLabels, k);

    /// <summary>The text of an open box: full names and values, the equipment, or a list.</summary>
    // orig: R031+0x2B14 (1462:2B14) draft (bytes match)
    private void DrawPanelText(int k)
    {
        var m = Member;
        var b = Table[k];
        var t = ui.Text;
        var c = Screen;
        int x = b.PanelX, y = b.PanelY;
        switch (k)
        {
            case 3:
                var panelTop = PanelTop(b, AttributeRows);
                for (var j = 0; j < AttributeRows; j++)
                {
                    t.Draw(c, x + 0x2B, panelTop + j * RowStep, FullLabel(j), TextColor);
                    t.Draw(c, x + 8, panelTop + j * RowStep, ui.Format("exe:DS:2D5A", m.Attributes[j], m.AttributeMaximums[j]), TextColor);
                }
                break;
            case 4:
                DrawFullSkills(b, "exe:DS:2D64", 0x16, 7, 0, WeaponSkillRows);
                break;
            case 5:
                DrawFullSkills(b, "exe:DS:2D69", 0x16, 14, 7, LearnedSkillRows);
                break;
            case 7:
                DrawFullSkills(b, "exe:DS:2DBD", 0x20, 20, 13, OtherSkillRows);
                break;
            case 6:
                string[] none = ["exe:DS:2D6E", "exe:DS:2D78", "exe:DS:2D88", "exe:DS:2D96", "exe:DS:2DA0"];
                for (var slot = 0; slot < 5; slot++)
                {
                    // C: the original indexes the item list with slot-item's result, −1 included, when the type is set but no stack matches.
                    var code = Inventory.EquippedType(_state, _s.Who, (EquipmentSlot)slot) != -1 ? Inventory.Equipped(_state, _s.Who, (EquipmentSlot)slot) : -1;
                    if (code != -1)
                    {
                        t.Draw(c, x + 4, 0x58 + slot * 10, ui.ItemName(code, _state.Item(code).Name), TextColor);
                    }
                    else
                    {
                        t.Draw(c, x + 5, 0x58 + slot * 10, ui.Words(none[slot]), TextColor);
                    }
                }
                if (_state.Events.OwnedBy(EventKinds.SkillBoost, _s.Who) || _state.Events.OwnedBy(EventKinds.AttributeBoost, _s.Who)
                    || _state.Events.OwnedBy(EventKinds.PotionBonus, _s.Who))
                {
                    t.Draw(c, x + 5, 0x8A, ui.Words("exe:DS:2DB2"), TextColor);
                }
                break;
            case PackBox:
                if (m.Pack.Count <= 0)
                {
                    // C: the line count (DS:E7A4) keeps the last list's value when the pack is empty.
                    break;
                }
                _s.KeepInPack(k);
                var packRows = Slot($"box.{k}.rows");
                // Draw the equipment pack item
                void DrawPackItem(int j, ItemStack st, int addedMargin = 0)
                {
                    t.Draw(c, x + 9 + addedMargin, ListRowY(packRows, j), ui.Format("exe:DS:2DC2", ui.ItemNameArg(st.Code & 0xFFF, _state.Item(st.Code & 0xFFF).Name), st.Quality, st.Count), ListColor);  // "%Fs %02dq (%d)"
                }
                for (var j = 0; j < (packRows.Rows ?? b.Lines); j++)
                {
                    if (_s.Top(k) + j < m.Pack.Count)
                    {
                        var st = m.Pack[_s.Top(k) + j];

                        // Not in the original: with the Comfort interface an asterisk in the margin marks a stack the member has equipped
                        //   (Inventory.IsWorn, as the trade pages' pack lists: GitHub issue 4); the panel's brush is laid again under each redraw
                        if (ui.ComfortInterface)
                        {
                            // Draw all items with added margin(addedMargin). Added margin for worn mark for equipment worn
                            DrawPackItem(j, st, 8);
                            if (Inventory.IsWorn(_state, _s.Who, st))
                            {
                                // Draw the worn mark asterisk before equipment worn
                                t.Draw(c, x + WornMarkX, ListRowY(packRows, j), "*", ListColor);
                            }
                        }
                        else
                        {
                            DrawPackItem(j, st);
                        }
                    }
                }
                HighlightLine(k);
                // C: DS:E7A4 = the pack's count as a signed char (R031+0x35B5)
                _s.ListShown(m.Pack.Stacks);
                break;
            case FormulaeBox:
                DrawNames(KnownFormulas(m).Select(f => f < formulas.Count ? ui.FormulaName(formulas[f].Index, formulas[f].Name) : "").ToList(), k);
                break;
            case SaintsBox:
                // C: the original reads 17 of the 20 bytes of saint bits: saints 0..135; with a played mod's new saints (release 1.3 step
                //   R5b) the layer's count, so they are listed after the game's (136 without them)
                DrawNames(m.Saints.Where(i => i < _state.Data.SaintCount).Order().Select(i => i < saintNames.Count ? ui.SaintName(i, saintNames[i]) : "").ToList(), k);
                break;
        }
    }

    private void DrawFullSkills(Box b, string valueFormat, int labelOffset, int firstLabel, int firstSkill, int count)
    {
        var top = PanelTop(b, count);
        for (var j = 0; j < count; j++)
        {
            ui.Text.Draw(Screen, b.PanelX + labelOffset, top + j * RowStep, FullLabel(firstLabel + j), TextColor);
            ui.Text.Draw(Screen, b.PanelX + 8, top + j * RowStep, ui.Format(valueFormat, Member.Skills[firstSkill + j]), TextColor);
        }
    }

    /// <summary>The visible names of a formula or saint list, from the first visible line.</summary>
    private void DrawNames(List<string> names, int k)
    {
        var b = Table[k];
        var rows = Slot($"box.{k}.rows");
        for (var n = 0; n < (rows.Rows ?? b.Lines) && _s.Top(k) + n < names.Count; n++)
        {
            ui.Text.Draw(Screen, b.PanelX + 9, ListRowY(rows, n), names[_s.Top(k) + n], ListColor);
        }
        HighlightLine(k);
        _s.ListShown(names.Count);
    }

    private void HighlightLine(int k) => ui.Recolor(LineBox(Slot($"box.{k}.rows"), _s.Selected(k)), ListColor, ListSelected);
}
