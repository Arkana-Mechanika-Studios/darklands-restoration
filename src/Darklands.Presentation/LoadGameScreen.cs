using Darklands.Content.Formats.Graphics;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>
/// The load screen (PICS\LOADSCRN.PIC): the saved games in a list of nine on the right, each
/// "place year/month/day  hour" over its comment, the highlighted one chosen with the arrows,
/// Home and End or a click; on the left the buttons Load Saved Game (L), Delete Saved Game (D)
/// and, from the start screen, Return to Main Menu (R). Esc leaves.
/// </summary>
// orig: R037+0x81B2 (1C7D:0002) with its set-up R037+0x83FE, draw R037+0x847E,
// key handler R037+0x84BA, list R037+0x8896, labels R037+0x8B0E, clean-up
// R037+0x83C8 (heap-give-back of the button, the fonts back), delete R037+0x9B76, count R037+0x9C10, all
// matched; tests: LoadScreenTests
// C: DS:E89A is 1 when the start screen opened it: only then is the third button drawn and do R and its button leave.
// C: root 047C:1320(6, 0, 0, 0) on leaving (0218) and the 0568/056f pair around the set-up are the graphics driver's page
// handling; nothing here needs them.
public sealed class LoadGameScreen(GameUi ui, SaveFolder folder, IReadOnlyList<string> labels)
{
    private const int ButtonsX = 0x52;
    private const byte LabelColor = 8;
    private const byte LabelHighlight = 9;
    private const byte LineColor = 0x10;
    private const byte LineShadow = 0x11;
    private const byte LineHighlight = 0x12;

    /// <summary>The mod mark of a modded game's row (CleanDrawing only) and its x: inside the highlight (0xC4..0x13E), at its right end.</summary>
    private const string ModMark = "*";
    private const int ModMarkX = 0x138;

    // The screen's globals: DS:8C4C saves, DS:8C52 first shown, DS:8C50 cursor row, DS:8C54 rows shown, R136+0x1145E the rows' file names.
    private int _saveCount;
    private int _firstShownIndex;
    private int _cursorRow;
    private int _rowsShown;
    private readonly string[] _names = new string[ComfortRows];
    private bool _fromStart;
    private SavedScreen _page = null!;
    private Pic? _button;

    /// <summary>Runs the screen; returns the game the player loaded, or null when he left it.</summary>
    /// <param name="fromStartScreen">The start screen opened it (DS:E89A == 1).</param>
    /// <param name="load">Reads the chosen file (R037+0x8ED4 behind the "Loading Game" box).</param>
    // orig: R037+0x81B2: `while (mouse-button-state & 1);` then the loop: hover over the buttons (0x44 < x < 0xc6, 0x2d < y < 0x5a)
    // lights the row's label (colour 8 -> 9), a click there picks L / D / (from the start screen) Esc by (y - 0x2d) / 15, a click in the
    // list (0xc3 < x < 0x140, 0x14 < y < 0xa5) moves the cursor to row (y - 0x14) / 16 if it is shown; a waiting key replaces a click;
    // Esc (and from the start screen R/r) leaves with 0, a key the handler answers with 0x11b loads (1)
    // C: the mouse tests read the button state, then wait for its release and take y after it; the hover tests the row each pass.
    public LoadedGame? Run(bool fromStartScreen, Func<string, LoadedGame?> load)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var laidOut = ui.OnScreen("LoadGameScreen");
        _fromStart = fromStartScreen;
        SetUp();
        Draw();
        ScreenDrawing.WaitForRelease(ui);
        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): the list of saved games
        using var wheel = ui.UseSelectionList(static () => true);
        var lit = -1;
        while (true)
        {
            var action = ui.PollFrame();
            var mouse = ui.LaidMouse;
            var key = Keys.None;
            if (action is null && (mouse.Buttons & MouseButtons.Left) == 0 && ButtonsArea.Contains(mouse.X, mouse.Y))
            {
                var row = ButtonRowsSlot.RowOf(mouse.Y);
                if (row != lit)
                {
                    if (lit != -1)
                    {
                        RecolorLabel(lit, LabelHighlight, LabelColor);
                    }
                    lit = row;
                    RecolorLabel(row, LabelColor, LabelHighlight);
                }
            }
            else if (action is { IsLeftClick: true } click && ButtonsArea.Contains(ui.Laid.Map(click.X, click.Y).X, ui.Laid.Map(click.X, click.Y).Y))
            {
                ScreenDrawing.WaitForRelease(ui);
                key = ButtonRowsSlot.RowOf(ui.LaidMouse.Y) switch
                {
                    0 => LoadKey,
                    1 => DeleteKey,
                    // C: the third row answers only from the start screen.
                    2 when _fromStart => Keys.Escape,
                    _ => Keys.None,
                };
            }
            else if (action is { IsLeftClick: true } pick && ui.Laid.Map(pick.X, pick.Y) is var (px, py) && ListArea.Contains(px, py))
            {
                ScreenDrawing.WaitForRelease(ui);
                var row = RowAt(ui.LaidMouse.Y);
                if (_rowsShown > row)
                {
                    Highlight(false);
                    _cursorRow = row;
                    Highlight(true);
                }
            }
            if (action is { IsKey: true })
            {
                key = action.Value.Key;
            }
            // the comfort screen's short English "Main Menu" takes M as well
            if (key == Keys.Escape || _fromStart && (Keys.IsLetter(key, 'r') || Comfort && Keys.IsLetter(key, 'm') && ComfortLabel(2) != Label(2)))
            {
                return null;
            }
            if (key != Keys.None && Handle(key, load) is { } loaded)
            {
                return loaded;
            }
        }
    }

    private const int LoadKey = 0x264C;
    private const int DeleteKey = 0x2044;

    // the screen's declared slots (the 1.2 view registry, step 9: the original's numbers; the comfort screen's left edges and widths
    //   from its plates and panel as drawn)
    private Darklands.Localization.SlotLayout Slot(DeclaredSlot slot) => ui.Slot(LoadGameLayout.Screen, slot);

    // the buttons' area: its right end the picture's (0xc6), or the comfort screen's narrowed plates'
    private Darklands.Localization.SlotLayout ButtonsArea => Comfort
        ? Slot(LoadGameLayout.Buttons) with { Width = _plateRight - (Slot(LoadGameLayout.Buttons).X ?? 0) }
        : Slot(LoadGameLayout.Buttons);

    private Darklands.Localization.SlotLayout ButtonRowsSlot => Slot(LoadGameLayout.ButtonRows);

    // a button's label lit or put back: two pixels into its row, eight high
    private void RecolorLabel(int row, byte from, byte to)
    {
        var rows = ButtonRowsSlot;
        ui.Recolor(rows.X ?? 0, (rows.Y ?? 0) + row * (rows.RowHeight ?? 0) + 2, LabelWidth, 8, from, to);
    }

    // the width of a button label's hover highlight: the original's 0x80, or as far as the narrowed plates
    private int LabelWidth => Comfort ? _plateRight - 0x47 : 0x80;

    // the list's place: the original's (0xc3 < x < 0x140, 0x14 < y < 0xa5, rows of 16 from y 0x14), or the comfort list's (its left
    //   edge the panel's)
    private Darklands.Localization.SlotLayout ListArea => Comfort
        ? Slot(LoadGameLayout.ComfortList) with { X = _panelLeft + 1, Width = PanelRight - _panelLeft - 1 }
        : Slot(LoadGameLayout.List);

    private Darklands.Localization.SlotLayout ListRows => Comfort
        ? Slot(LoadGameLayout.ComfortRows) with { X = _panelLeft + 2, Width = PanelRight - _panelLeft - 3 }
        : Slot(LoadGameLayout.ListRows);

    // the row under y: the original's (y - 0x14) / 16, or the comfort list's from its top (the pixels above its first row are row 0)
    private int RowAt(int y) => Comfort ? ListRows.RowOf(Math.Max(y, ListRows.Y ?? 0)) : ListRows.RowOf(y);

    // ---- The comfort screen (the Interface switch on Comfort, GameUi.ComfortInterface). Not in the original. ----
    // Every saved game on one line, the newest first. The three buttons are narrowed to their labels (the short English ones, "Load
    // Game", "Delete Game", "Main Menu", or a translation's own), each plate keeping its own right edge; the picture's list box is
    // widened to the left up to them, its full height, fifteen rows of ten pixels: the comment, and at the right, in one column, the
    // real date and time the game was saved (the file's time). Under the buttons, the highlighted game's place and game date and its
    // whole real date. The keys, the scrolling, the highlight and the loading are the original's. Classic draws the original's screen.

    private bool Comfort => ui.ComfortInterface;

    private const int ClassicRows = 9;
    private const int ComfortRows = 15;

    /// <summary>The rows the list shows: the original's nine, or fifteen on the comfort screen.</summary>
    private int Rows => Comfort ? ComfortRows : ClassicRows;

    // the widened panel (its black lines: the picture box's top, right and bottom ones) and its rows
    private const int PanelRight = 0x13B;
    private const int PanelTop = 0x11;
    private const int PanelBottom = 0xB1;
    private const int RowsTop = 0x15;
    private const int RowHeight = 10;
    private int _plateRight = 0xBE;
    private int _panelLeft = 0xC3;

    // the date column's left edge (one column for every row, as wide as the widest date of the folder)
    private int _dateX;

    // the details under the buttons
    private const int DetailsTop = 0x63;
    private const int DetailsLine = 9;

    /// <summary>The saved games the comfort list shows, the newest first (by the file's time), then by name.</summary>
    private IReadOnlyList<string> ComfortOrder() =>
        [.. folder.Names().OrderByDescending(n => folder.SavedAt(n) ?? DateTime.MinValue).ThenBy(n => n, StringComparer.OrdinalIgnoreCase)];

    /// <summary>A button's label on the comfort screen: the original's English label made short, a translation's as it is.</summary>
    private string ComfortLabel(int i)
    {
        var label = Label(i);
        if (label.Contains("eturn to Main Menu", StringComparison.Ordinal))
        {
            // the hot letter's colour codes kept: "Main Menu", M besides R
            var code = label.IndexOf('R', StringComparison.Ordinal);
            return code < 0 ? label : label[..code] + "M" + label[(code + 1)..].Replace("eturn to Main Menu", "ain Menu", StringComparison.Ordinal);
        }
        return label.Replace(" Saved Game", " Game", StringComparison.Ordinal);
    }

    // the picture of the comfort screen: the plates narrowed, the list box widened to them
    private void ComfortBackdrop()
    {
        var c = ui.Canvas;
        var black = c[0xC3, 0x64];
        var grey = c[0xC2, 0x64];
        _plateRight = Math.Min(0xBE, ButtonsX + Enumerable.Range(0, 3).Max(i => ui.Text.Measure(ComfortLabel(i))) + 12);
        _panelLeft = _plateRight + 8;
        // the plates (rows 0x2c..0x38, 0x3b..0x47, 0x4a..0x56): each one's last six columns at its new end
        for (var plate = 0; plate < 3; plate++)
        {
            for (var y = 0x2C + plate * 15; y <= 0x38 + plate * 15; y++)
            {
                for (var x = 0; x < 6; x++)
                {
                    c[_plateRight - 6 + x, y] = c[0xB8 + x, y];
                }
            }
        }
        // beyond them: the gap before the panel from the picture's backdrop between the plates' end and the box (0xbe..0xc1), the
        //   panel's inside the box's own inside (0xc5..0x139) drawn wider, column for column, so its shading runs on unbroken
        var picture = c.SaveScreen().Pixels;
        byte Picture(int x, int y) => picture[y * Canvas.Width + x];
        for (var y = PanelTop - 2; y <= PanelBottom + 2; y++)
        {
            for (var x = _plateRight; x < _panelLeft - 1; x++)
            {
                c[x, y] = Picture(0xBE + (x - _plateRight) % 4, y);
            }
        }
        var inside = _panelLeft + 2;
        for (var y = PanelTop + 2; y <= PanelBottom - 2; y++)
        {
            for (var x = inside; x <= 0x139; x++)
            {
                c[x, y] = Picture(0xC5 + (x - inside) * (0x139 - 0xC5) / (0x139 - inside), y);
            }
        }
        Frame(_panelLeft, PanelTop, PanelRight, PanelBottom, black, grey);
        _dateX = PanelRight - 4 - folder.Names().Select(n => ui.Text.Measure(ShortSavedAt(folder.SavedAt(n)))).DefaultIfEmpty(0).Max();
    }

    // a box as the picture draws its own: a black line with a grey one on each side
    private void Frame(int left, int top, int right, int bottom, byte black, byte grey)
    {
        var c = ui.Canvas;
        c.Outline(left - 1, top - 1, right - left + 2, bottom - top + 2, grey);
        c.Outline(left + 1, top + 1, right - left - 2, bottom - top - 2, grey);
        c.Outline(left, top, right - left, bottom - top, black);
    }

    // a text as the original's list draws one: in colour 0x11 one pixel down and right, then in 0x10
    private void Shadowed(int x, int y, string text, int right = int.MaxValue)
    {
        ui.Text.Draw(ui.Canvas, x + 1, y + 1, text, LineShadow, right == int.MaxValue ? right : right + 1);
        ui.Text.Draw(ui.Canvas, x, y, text, LineColor, right);
    }

    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;

    // the real date and time a game was saved, short (the list: "21 Nov 19:23") or whole (the details: "2026-11-21 19:23")
    private string ShortSavedAt(DateTime? at) => at is { } t
        ? ui.Words(Darklands.Core.GameText.Of("id:rw.save.list.saved-short", ("day", t.Day.ToString(Invariant)), ("month", t.Month.ToString(Invariant)),
            ("monthName", ui.Language is null ? t.ToString("MMM", Invariant) : ui.Word(Darklands.Content.Formats.Text.Strings.OriginalWords.MonthNames, t.Month - 1)),
            ("time", t.ToString("HH:mm", Invariant))))
        : "";

    private string SavedAtText(DateTime? at) => at is { } t
        ? ui.Words(Darklands.Core.GameText.Of("id:rw.save.list.saved-at", ("date", t.ToString("yyyy-MM-dd", Invariant)), ("time", t.ToString("HH:mm", Invariant))))
        : "";

    private void DrawComfortList()
    {
        ui.Canvas.CopyFrom(_page, _panelLeft + 2, PanelTop + 2, PanelRight - _panelLeft - 3, PanelBottom - PanelTop - 3);
        _rowsShown = 0;
        var names = ComfortOrder();
        if (names.Count == 0)
        {
            // as the original's: no row, no highlight
            DrawDetails();
            ui.Present();
            return;
        }
        foreach (var name in names.Skip(_firstShownIndex))
        {
            if (++_rowsShown > Rows)
            {
                _rowsShown--;
                break;
            }
            _names[_rowsShown - 1] = name;
            var s = folder.Summary(name);
            var y = RowsTop + (_rowsShown - 1) * RowHeight + 1;
            var commentRight = _dateX - 6;
            if (ui.Options.CleanDrawing && folder.IsModded(name))
            {
                // a modded game's mark at the comment's right end, as the original list's at its first line's
                Shadowed(_dateX - 9, y, ModMark);
                commentRight -= 6;
            }
            Shadowed(_panelLeft + 4, y, s.Comment, commentRight);
            Shadowed(_dateX, y, ShortSavedAt(folder.SavedAt(name)));
        }
        if (_saveCount <= _cursorRow)
        {
            _cursorRow = _rowsShown - 1;
        }
        Highlight(true);
    }

    // under the buttons, the highlighted game: its place and the game's date and hour, and the real date and time it was saved,
    //   from the left of the labels' text
    private void DrawDetails()
    {
        var x = ButtonsX + ui.Text.Measure(" ");
        var right = _panelLeft - 6;
        ui.Canvas.CopyFrom(_page, 0x44, DetailsTop - 1, right - 0x44 + 2, 5 * DetailsLine);
        if (_cursorRow < 0 || _cursorRow >= _rowsShown || _names[_cursorRow] is not { } name)
        {
            return;
        }
        var s = folder.Summary(name);
        // the place, then the game's date and hour (the original's line without its place)
        Shadowed(x, DetailsTop, ui.SavedPlaceName(s.Place), right);
        Shadowed(x, DetailsTop + DetailsLine, ui.Format(ScreenTexts.SavedGameLine, "", s.Year, s.Month + 1, s.Day, s.Hour).Trim(), right);
        Shadowed(x, DetailsTop + 2 * DetailsLine + 4, ui.Words(Darklands.Core.GameText.Of("id:rw.save.list.saved")), right);
        Shadowed(x, DetailsTop + 3 * DetailsLine + 4, SavedAtText(folder.SavedAt(name)), right);
    }

    // a pressed button (buttncr2 at x0, y): on the comfort screen narrowed as the plates, what it would cover right of them kept
    private void DrawPressed(Pic button, int x0, int y)
    {
        if (!Comfort)
        {
            ui.Canvas.Draw(button.Image, x0, y);
            return;
        }
        var c = ui.Canvas;
        var keep = c.Save(_plateRight, y, Canvas.Width - _plateRight, button.Image.Height);
        c.Draw(button.Image, x0, y);
        var edge = x0 + button.Image.Width - 6;
        for (var row = y; row < y + button.Image.Height; row++)
        {
            for (var x = 0; x < 6; x++)
            {
                c[_plateRight - 6 + x, row] = c[edge + x, row];
            }
        }
        c.Restore(keep);
    }

    // orig: R037+0x83FE: image-paint-palette(1, "pics\\loadscrn.pic"), DS:E88A = image-read("pics\\buttnCR2.pic"), backdrop-window-colour = 8,
    // fonts 1, DS:8C4C = R037+0x9C10(), DS:8C52 = 0, DS:8C50 = 0
    /// <summary>The load screen's picture, which also sets its colours (16..255): what a notice shown before any screen has been drawn is drawn over.</summary>
    internal static void PaintBackdrop(GameUi ui) => ui.Canvas.DrawPicture(ui.Assets.Picture("loadscrn"));

    // orig: R037+0x8400..0x8426, before the picture: root 047C:040B(1..4) and DS:07D8 = 0: the battle's palette cycles (when the list
    //   is opened from a battle) stop and are held, so the picture's palette-load leaves the DAC showing the load screen's own colours
    private void SetUp()
    {
        for (var slot = 1; slot <= 4; slot++)
        {
            ui.Cycles.Stop(slot);
        }
        ui.RunCycles(false);
        PaintBackdrop(ui);
        ui.PaletteSet();
        if (Comfort)
        {
            ComfortBackdrop();
        }
        _page = ui.Canvas.SaveScreen();
        ui.PicturePage = _page;
        _button = ui.Assets.PictureExists("buttncr2") ? ui.Assets.Picture("buttncr2") : null;
        _saveCount = folder.Count();
        _firstShownIndex = 0;
        _cursorRow = 0;
    }

    // orig: R037+0x847E: the page copied to the screen, the labels (095e), the list (06e6)
    private void Draw()
    {
        ui.Canvas.Restore(_page);
        DrawLabels();
        DrawList();
    }

    // orig: R037+0x8B0E: colour 8; s[0] at (0x52, 0x2f), s[1] at (0x52, 0x3e), from the start screen s[2] at (0x52, 0x4d)
    private void DrawLabels()
    {
        ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x2F, Shown(0), LabelColor);
        ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x3E, Shown(1), LabelColor);
        if (_fromStart)
        {
            ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x4D, Shown(2), LabelColor);
        }
    }

    private string Label(int i) => i < labels.Count ? labels[i] : "";

    // a button's label as drawn: the original's, or the comfort screen's short one
    private string Shown(int i) => Comfort ? ComfortLabel(i) : Label(i);

    /// <summary>The list of saved games from the first shown, nine at most, and the cursor's highlight.</summary>
    // orig: R037+0x8896 (1C7D:06E6): the list area (0xc3, 0x14, 0x7d x 0x91) from the page, then for each saves\*.sav
    // after skipping DS:8C52 entries, show the place, year/month/day (month starts at 1) and hour above the comment.
    // Draw both at x 0xC6 in 0x11 at row offsets 7 and 15, then one pixel up and left in 0x10. If the selection DS:8C50
    // reaches the save count DS:8C4C, select the last displayed row (DS:8C54 minus one). Highlight it by changing 0x10 to 0x12.
    // C: the rows are counted from 1 when drawn (DS:8C54 is incremented first), so row r is at y = (r + 1) * 16 + 6.
    // C: with no saved game the function returns before its pointer-show: the pointer stays hidden (the driver counts hides).
    // DIVERGENCE: the pointer stays visible (the host's pointer has no hide count).
    // C: the names of rows not shown this time stay in R136+0x1145E from an earlier list (a later delete of such a row reads them).
    private void DrawList()
    {
        if (Comfort)
        {
            DrawComfortList();
            return;
        }
        ui.Canvas.CopyFrom(_page, 0xC3, 0x14, 0x7D, 0x91);
        _rowsShown = 0;
        var names = folder.Names();
        if (names.Count == 0)
        {
            ui.Present();
            return;
        }
        var skip = 0;
        foreach (var name in names)
        {
            if (skip++ < _firstShownIndex)
            {
                continue;
            }
            if (++_rowsShown > Rows)
            {
                _rowsShown--;
                break;
            }
            _names[_rowsShown - 1] = name;
            var s = folder.Summary(name);
            var line = ui.Format(ScreenTexts.SavedGameLine, ui.SavedPlaceName(s.Place), s.Year, s.Month + 1, s.Day, s.Hour);
            var y = _rowsShown << 4;
            // DIVERGENCE: no original: with GameOptions.CleanDrawing (the Fixed and Classic + comfort presets) a saved game of a modded game
            //   (its own companion file, SaveFolder.IsModded) carries the mod mark at the right end of its first line, which stops short of it.
            //   Classic draws the list as the original.
            var modded = ui.Options.CleanDrawing && folder.IsModded(name);
            var right = modded ? ModMarkX - 3 : int.MaxValue;
            ui.Text.Draw(ui.Canvas, 0xC6, y + 7, line, LineShadow, modded ? right + 1 : right);
            ui.Text.Draw(ui.Canvas, 0xC6, y + 0xF, s.Comment, LineShadow);
            ui.Text.Draw(ui.Canvas, 0xC5, y + 6, line, LineColor, right);
            ui.Text.Draw(ui.Canvas, 0xC5, y + 0xE, s.Comment, LineColor);
            if (modded)
            {
                ui.Text.Draw(ui.Canvas, ModMarkX + 1, y + 7, ModMark, LineShadow);
                ui.Text.Draw(ui.Canvas, ModMarkX, y + 6, ModMark, LineColor);
            }
        }
        if (_saveCount <= _cursorRow)
        {
            _cursorRow = _rowsShown - 1;
        }
        Highlight(true);
    }

    // orig: gfx-rect-recolour(screen-window, 0xc4, (DS:8C50 << 4) + 0x16, 0x7b, 0x10, 0x10, 0x12) and back (0x12 -> 0x10)
    private void Highlight(bool on)
    {
        if (Comfort)
        {
            var rows = ListRows;
            var y = (rows.Y ?? 0) + _cursorRow * (rows.RowHeight ?? 0);
            ui.Recolor(rows.X ?? 0, y, rows.Width ?? 0, rows.RowHeight ?? 0, on ? LineColor : LineHighlight, on ? LineHighlight : LineColor);
            if (on)
            {
                DrawDetails();
            }
            ui.Present();
            return;
        }
        if (on)
        {
            ui.Recolor(ListRows.X ?? 0, (ListRows.Y ?? 0) + _cursorRow * (ListRows.RowHeight ?? 0) + 2, ListRows.Width ?? 0, ListRows.RowHeight ?? 0, LineColor, LineHighlight);
        }
        else
        {
            ui.Recolor(ListRows.X ?? 0, (ListRows.Y ?? 0) + _cursorRow * (ListRows.RowHeight ?? 0) + 2, ListRows.Width ?? 0, ListRows.RowHeight ?? 0, LineHighlight, LineColor);
        }
        ui.Present();
    }

    /// <summary>The key handler: the loaded game when L loaded one, else null.</summary>
    // orig: R037+0x84BA (1C7D:030A): 0x1000 quit, 0x264c/0x266c load, 0x2044/0x2064 delete, 0x4700 home,
    // 0x4800/0x4b00 up, 0x4d00/0x5000 down, 0x4f00 end
    // C: the original takes the exact codes; here any key whose character is l or d (either case) counts, as on the start screen.
    private LoadedGame? Handle(int key, Func<string, LoadedGame?> load)
    {
        if (key == Keys.AltQ)
        {
            // C: 0218 frees the button picture before exit-to-system asks; after "no" the screen goes on without it.
            if (new MessageBox(ui).Ask(ui.Words(ScreenTexts.QuitToDos)))
            {
                throw new QuitGameException();
            }
            // DIVERGENCE: with GameOptions.CleanDrawing (Fixed, Classic + comfort) the button picture is kept and still drawn when pressed.
            if (!ui.Options.CleanDrawing)
            {
                // C: a pressed button then shows its label alone (checked against the original's screen: vis10 session D-751050)
                _button = null;
            }
            return null;
        }
        if (Keys.IsLetter(key, 'l'))
        {
            return Load(load);
        }
        if (Keys.IsLetter(key, 'd'))
        {
            Delete();
            return null;
        }
        switch (key)
        {
            case Keys.Home:
                _cursorRow = _firstShownIndex = 0;
                DrawList();
                break;
            case Keys.Up:
            case Keys.Left:
                Highlight(false);
                if (--_cursorRow < 0)
                {
                    if (_firstShownIndex != 0)
                    {
                        _firstShownIndex--;
                        _cursorRow = 0;
                        DrawList();
                    }
                    else
                    {
                        _cursorRow = 0;
                    }
                }
                Highlight(true);
                break;
            case Keys.Right:
            case Keys.Down:
                Highlight(false);
                if (++_cursorRow >= _rowsShown)
                {
                    // C: `if (DS:8C4C - 9 < ++DS:8C52) { DS:8C50--; DS:8C52--; } else { DS:8C50--; redraw }`
                    if (_saveCount - Rows < ++_firstShownIndex)
                    {
                        _cursorRow--;
                        _firstShownIndex--;
                    }
                    else
                    {
                        _cursorRow--;
                        DrawList();
                    }
                }
                Highlight(true);
                break;
            case Keys.End:
                // orig: DS:8C52 = limit-to-range(0, 9999, DS:8C4C - 9); DS:8C50 = limit-to-range(0, DS:8C4C, 8);
                // C: with fewer than nine games the cursor is put one past them; the list puts it back on the last row.
                _firstShownIndex = Math.Clamp(_saveCount - Rows, 0, 9999);
                _cursorRow = Math.Clamp(Rows - 1, 0, Math.Max(_saveCount, 0));
                DrawList();
                break;
        }
        return null;
    }

    // orig: case 0x264c/0x266c: `if (DS:8C54 > DS:8C50)`: buttnCR2 drawn at (0x42, 0x2c), s[0] at (0x52, 0x30) in colour 8 (the pressed
    // button), R037+0x8ED4(R136+0x1145E[DS:8C50]), the party's shield pictures loaded from charactr.tmp's slots, return 0x11b
    // C: the shield pictures are the party panel's (loaded on demand); root 0000:2652(0x35) is an empty function.
    private LoadedGame? Load(Func<string, LoadedGame?> load)
    {
        if (_rowsShown <= _cursorRow)
        {
            return null;
        }
        if (_button is { } button)
        {
            DrawPressed(button, 0x42, 0x2C);
        }
        ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x30, Shown(0), LabelColor);
        ui.PresentPressedButton();
        var loaded = load(_names[_cursorRow]);
        if (loaded is null)
        {
            // a refused load (FixDamagedSavedGame): the screen as it was, without the pressed button
            Draw();
        }
        return loaded;
    }

    // orig: R037+0x84BA (1C7D:030A) case 0x2044/0x2064: the three labels' highlight off (0x45, 0x2f, 0x80 x 0x2d, 9 -> 8), buttnCR2 at
    // (0x41, 0x3b), s[1] at (0x52, 0x3f); yes-no-prompt("Delete this Game?"): 9b76(R136+0x1145E[DS:8C50]) (SaveFolder.Delete) and the
    // list again; then the button area
    // (0x41, 0x3b, 0x82 x 0xe) from the page, s[1] at (0x52, 0x3f) and its highlight (0x45, 0x3e, 0x80 x 8, 8 -> 9)
    // C: the label comes back one pixel lower (0x3f) than the first drawing put it (0x3e).
    // C: there is no test that a row is shown: with an empty list the name is a stale one (whose file is gone).
    private void Delete()
    {
        ui.Recolor(0x45, 0x2F, LabelWidth, 0x2D, LabelHighlight, LabelColor);
        if (_button is { } button)
        {
            DrawPressed(button, 0x41, 0x3B);
        }
        ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x3F, Shown(1), LabelColor);
        ui.PresentPressedButton();
        if (new MessageBox(ui).Ask(ui.Words(ScreenTexts.DeleteThisGame)))
        {
            if (_names[_cursorRow] is { } name && folder.Delete(name, Playing))
            {
                _saveCount--;
            }
            DrawList();
        }
        ui.Canvas.CopyFrom(_page, 0x41, 0x3B, Comfort ? _plateRight - 0x41 : 0x82, 0xE);
        ui.Text.DrawCoded(ui.Canvas, ButtonsX, 0x3F, Shown(1), LabelColor);
        ui.Recolor(0x45, 0x3E, LabelWidth, 8, LabelColor, LabelHighlight);
        ui.Present();
    }

    /// <summary>The name of the game being played (DS:A680): it cannot be deleted.</summary>
    public string? Playing { get; init; }
}
