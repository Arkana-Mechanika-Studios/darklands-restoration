using Darklands.Cards;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation.Commands;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>The option menu of a card: hover highlight, Shift hints, the item and saint pop-up boxes, the choice.</summary>
// orig: card-choice-menu R043+0x1BD2 (150B:1142) draft (bytes match) + card-mouse-handler R043+0x21D4 (150B:1744) draft (bytes match) + the box: R043+0x2CE2 (text, OptionPopupText), R043+0x2ACA (drawing; draft, unmatched only in register/branch layout) and R043+0x3292 (the main lines' width while the box is up); tests: OptionPopupTests, Host.Headless
public sealed partial class CardScreen
{
    /// <summary>DS:5202 = -10: no Shift hint is shown.</summary>
    private const int NoHint = -10;

    /// <summary>The bottom limit of a pop-up box (0xC1) and the right edge of the card window's text (0xF5).</summary>
    private const int BoxBottom = 0xC1;
    private const int BoxRight = 0xF5;

    /// <summary>
    /// A laid-out option list on the screen: the lines, the column they share and the highlighted
    /// line (the layout struct DS:E96E, whose byte at +1 is menu-line-highlight).
    /// </summary>
    private sealed class OptionLayout(List<OptionArea> lines, int x, int width)
    {
        public List<OptionArea> Lines { get; } = lines;

        /// <summary>Screen x of the column (the window's x + 0x3C).</summary>
        public int X { get; } = x;

        public int Width { get; set; } = width;

        public int Highlight { get; set; } = -1;

        // orig: INSIDE(x, y, w, h, mx, my) of card-mouse-handler: x + 0x3c <= mx <= w + x + 0x3c and y <= my <= y + h, both ends included, first hit wins
        public int At(int mx, int my) => Lines.FindIndex(a => X <= mx && mx <= X + Width && a.Y <= my && my <= a.Y + a.Height);
    }

    /// <summary>
    /// The column the Comfort interface's card menu keys put the pointer at: just past the end of the list's widest line, so the
    /// hand covers none of the lines' words, and still inside the lines (the menu lights the line under it); the column's start
    /// when no line's end is known.
    /// </summary>
    // Not in the original: the original's keys move the pointer only while it is over a line, and keep its column (GitHub issue 11).
    private static int PastTheWidestLine(OptionLayout list)
    {
        var right = list.Lines.Count == 0 ? 0 : list.Lines.Max(l => l.Right);
        return right <= 0 ? list.X + 1 : Math.Clamp(right + PointerGap, list.X + 1, list.X + list.Width);
    }

    /// <summary>Pixels between the end of the widest line and the tip of the hand.</summary>
    private const int PointerGap = 3;

    /// <summary>
    /// The line after (<paramref name="step"/> +1) or before (-1) line <paramref name="from"/> of the list, wrapping round; from no line
    /// (-1) Down gives the first line and Up the last.
    /// </summary>
    // Not in the original: the Comfort interface's card menu keys (the original's own keys wrap the same way, R043+0x1CE5 / 0x1D46).
    private static int NextLine(OptionLayout list, int from, int step)
    {
        var n = list.Lines.Count;
        return step > 0 ? (from + 1) % n : from <= 0 ? n - 1 : from - 1;
    }

    /// <summary>An item or saint box on the screen: its rectangle, what it covers and its own option list.</summary>
    private sealed record PopupBox(int X, int Y, int Width, int Height, SavedRegion Under, OptionLayout Layout, int MainWidth, Cards.PopupBox Kind)
    {
        public bool Contains(int mx, int my) => X <= mx && mx <= X + Width && Y <= my && my <= Y + Height;
    }

    /// <summary>The menu being chosen from (null: none): for <see cref="OptionPoint"/>.</summary>
    // C: per thread, so screens run side by side (parallel tests) do not read each other's menu; a game has one screen thread.
    [ThreadStatic]
    private static OptionLayout? _choosing;

    /// <summary>A point on line <paramref name="line"/> of the menu being chosen from (a scripted host's option:&lt;n&gt; step), null without one.</summary>
    public static (int X, int Y)? OptionPoint(int line) =>
        _choosing is { } l && line >= 0 && line < l.Lines.Count ? (l.X + 1, l.Lines[line].Y + 1) : null;

    /// <summary>The words of the menu being chosen from (null: none): for <see cref="WordsOnTheMenu"/>.</summary>
    [ThreadStatic]
    private static Func<IReadOnlyList<(int X, int Y, int Width, int Height)>>? _wordsOnTheMenu;

    /// <summary>
    /// Where the words of the menu being chosen from are drawn, as rectangles: each line of the menu as far as it shows (a box cuts
    /// the lines it covers), and the text of an item or saint box while one is up. Empty without a menu. For tests and scripted
    /// hosts: the Comfort interface's card menu keys keep the hand off all of them (GitHub issue 15).
    /// </summary>
    public static IReadOnlyList<(int X, int Y, int Width, int Height)> WordsOnTheMenu() => _wordsOnTheMenu?.Invoke() ?? [];

    // orig: card-choice-menu: fight-clock = 0, key-buffer-clear, DS:EE41 = DS:EE42 = 0, popup-menu-box = DS:8DDE = 0, menu-line-highlight = -1; then per pass: menu-bar-loop (GameUi), the party-icons-stale redraw (not needed), a left press on a portrait -> 13a0, card-mouse-handler (hover, box, hint, click), and a waiting key: Enter / Space with a highlighted line choose it (in the box: menu-owner-member = opt / 4, menu-choice-index = opt % 4, the line is the main line the box belongs to, DS:A7BA[DS:A779]), Alt-Q quits (HotKeys), card-hotkeys (HotKeys), Up / Down while the pointer is over a line move the highlight (wrapping) and the pointer onto it
    // C: a choice by Enter in the box sets menu-owner-member and menu-choice-index but not popup-menu-box: the card rates the line with card-option-handler[k], which is then the box's table (DS:E96E holds the box's layout; CardMenu.Run).
    // C: Up from no highlight cannot happen in the original (the cursor keys need the pointer over a line, which card-mouse-handler has just highlighted).
    // DIVERGENCE: on a host that cannot move the pointer (MovePointer does nothing there), the pointer stays off the line Up / Down select; the menu acts as if it were on it until the mouse moves. GameUi.KeyboardCardMenus (an interface convenience, off unless a host turns it on) adds nothing a hand could not do: Up / Down put the pointer onto the line they name (from no highlight: the last or first line), just past the end of the list's widest line (PastTheWidestLine, GitHub issue 11; the keys add the pointer's hot spot, set to (5, 0) by the map, to the column, as far as the line reaches), over the lines too, so an item or saint line's box opens and the keys go into it and out of it (PointAtNextLine, LeaveTheBox, GitHub issue 15), and the digits 1..9 choose the line of that number by a ChooseLine command, the box's while one is up (docs/COMMANDS.md); on a host that cannot move the pointer those Up / Down do nothing.
    // DORMANT: the battle option kind (-1, marker 0x06): highlighting it calls R043+0x29CE, which does nothing (its message "Enemy stats will be displayed here" is never shown); leaving it redraws the panel, as here.
    private int Select(List<OptionArea> areas, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint, Func<List<OptionArea>>? relaid = null)
    {
        ShowPendingNotice();
        if (areas.Count == 0 && _cardName.Length > 0 && _messages?.Name != _cardName)
        {
            areas = WaitForLines(relaid ?? (() => _lastAreas));
        }
        if (areas.Count == 0)
        {
            return 0;
        }
        var c = context();
        c.MenuPopup = false;
        c.MenuBox = Cards.PopupBox.None;
        var main = new OptionLayout(areas, _optionX, _optionWidth);
        _choosing = main;
        var current = main;
        PopupBox? box = null;
        var hintShownFor = NoHint;
        var entered = false;
        var lastMouse = (ui.Mouse.X, ui.Mouse.Y);
        (int X, int Y)? warped = null;

        bool InBox() => box is not null && current == box.Layout;

        void CloseBox()
        {
            // orig: gfx-picture-draw(win, DS:EE0D, DS:EE0F, DS:A776) (the saved rectangle back), gfx-rect-recolour(card-text-window, x, y, w, h, 5, DS:EE59 or 0), release-work-buffer, DS:EE41 = 0, R043+0x3292(2) (the main width back)
            _canvas.RestoreTransparent(box!.Under);
            _canvas.Recolor(box.X, box.Y, box.Width, box.Height, 5, _textColor);
            main.Width = box.MainWidth;
            box = null;
        }

        void Unhighlight(OptionLayout layout)
        {
            Highlight(layout, layout.Highlight, false);
            if (layout.Lines[layout.Highlight].Kind == OptionKind.Battle)
            {
                RedrawPanel();
            }
        }

        // orig: the first half of card-mouse-handler, from the pointer position (MX, MY)
        void Track(int mx, int my)
        {
            var i = current.At(mx, my);
            if (i >= 0 && current.Highlight != i)
            {
                if (!InBox() && box is not null)
                {
                    CloseBox();
                }
                if (current.Highlight != -1)
                {
                    Unhighlight(current);
                }
                current.Highlight = i;
                entered = true;
                Highlight(current, i, true);
                if (current.Lines[i].Kind is OptionKind.Items or OptionKind.Saints && box is null)
                {
                    box = OpenBox(main, current.Lines[i]);
                }
            }
            if (i < 0 && (current.Highlight != -1 || InBox()))
            {
                if (box is not null && !InBox() && box.Contains(mx, my))
                {
                    // orig: DS:A778 = DS:E96E; DS:E96E = DS:EA64; menu-line-highlight = -1; DS:EE42 = 1 (the main line stays lit)
                    current = box.Layout;
                    current.Highlight = -1;
                    c.MenuBox = box.Kind;
                    return;
                }
                var keep = false;
                if (InBox() && !box!.Contains(mx, my))
                {
                    // orig: DS:EE42 = 0; DS:E96E = DS:A778 (the main list with its highlight); the box stays when the pointer is back on that very line
                    current = main;
                    c.MenuBox = Cards.PopupBox.None;
                    keep = main.At(mx, my) == main.Highlight;
                }
                if (box is not null && !InBox() && !keep)
                {
                    CloseBox();
                }
                if (current.Highlight != -1)
                {
                    Unhighlight(current);
                    current.Highlight = -1;
                }
            }
        }

        // orig: the Shift part of card-mouse-handler: show = (Shift held, BIOS flags 0040:0017 bits 0 and 1) && DS:ED6C == 1 && menu-line-highlight != -1; `if (show && menu-line-highlight != DS:5202)`: the panel is redrawn first when a hint was up (not at Expert), menu-owner-member = opt / 4, menu-choice-index = opt % 4, r = card-option-handler[opt]() (in the box the box's handlers: item-handler-table / saint-handler-table), DS:5202 = menu-line-highlight, R043+0x27E6(r.a, r.b); `if (DS:5202 != -10 && !show)` DS:5202 = -10 and the panel is redrawn (not at Expert)
        // C: menu-owner-member and menu-choice-index are set from the option number of a main line too (option / 4, option % 4): a Shift hint over line 5 leaves member 1, slot 1 behind.
        void Hint(bool over, int mx)
        {
            var show = ui.ShiftHeld && over && current.Highlight != -1;
            var wasEntered = entered;
            entered = false;
            if (show && current.Highlight != hintShownFor)
            {
                var hintWasUp = hintShownFor != NoHint;
                if (hintWasUp)
                {
                    ClearHint();
                }
                var option = current.Lines[current.Highlight].Option;
                c.MenuMember = option / 4;
                c.MenuSlot = option % 4;
                hintShownFor = current.Highlight;
                var r = InBox()
                    ? popupHint?.Invoke(main.Lines[main.Highlight].Option)
                    : hint?.Invoke(option);
                if (r is { ChanceUnset: true } unset)
                {
                    r = unset with { Chance = LeftoverChance(hintWasUp, wasEntered, mx) };
                }
                ShowHint(r ?? OptionHint.Say(CardTexts.SuccessAssured));
            }
            if (hintShownFor != NoHint && !show)
            {
                hintShownFor = NoHint;
                ClearHint();
            }
        }

        // After a full screen was shown over the card the picture, the text and the fade are drawn again; the menu's state is kept.
        // orig: R043+0x1E82 (150B:13F2) redraws only: it never writes menu-line-highlight (its text-paint-wrapped(.., &DS:E96E, ..), root
        //   0265:0134 at 0x0179..0x0182 and the entries, writes the count and the lines, not the byte at +1), DS:EE41 / DS:EE42 (the box) nor
        //   DS:5202 (the hint shown). So the line lit before stays the highlighted one (Enter / Space choose it) but is drawn unlit until the
        //   pointer moves to another line (whose unhighlight recolour then changes nothing); a box stays up undrawn, with the main list's
        //   width cut, until the next move closes it and puts back the area saved under it.
        // DIVERGENCE: with the pointer inside an item or saint box (DS:EE42 = 1) when a sheet key was pressed, the redraw lays the main lines
        //   into DS:E96E under the box's highlight byte while the in-box flag stays: the original's next pass and an Enter there work on that
        //   mix (the option of the main line at the box's index); here the box is dropped and the main list is back in use with no line highlighted.
        void Refresh()
        {
            if (current == main)
            {
                Redraw();
                warped = null;
                return;
            }
            if (box is not null)
            {
                main.Width = box.MainWidth;
                box = null;
            }
            current = main;
            c.MenuBox = Cards.PopupBox.None;
            main.Highlight = -1;
            Redraw();
            hintShownFor = NoHint;
            warped = null;
        }

        // Not in the original: the Comfort interface's card menu keys (GameUi.KeyboardCardMenus) and the item and saint boxes, GitHub
        //   issue 15, on senner007's rules there: Up / Down point at the line before or after the lit one in the list the hand is in
        //   (in a box, the box's lines, wrapping round); the hand put on an item or saint line opens its box, and Down there lights
        //   the box's first line wherever the hand stands (inside the box, or left of it on a card whose lines end before the box);
        //   Up with no line of the box lit and Left leave the box for the menu's line above or below, and Down leaves a box without
        //   lines. Every move is a PointAt command, as for a player's hand.

        // The column the keys put the hand at in the main list: just past its widest line as the menu came up (GitHub issue 11),
        //   before any box cuts the list's width; and the list's last column then, the farthest right the pointer may go on its lines.
        var mainColumn = PastTheWidestLine(main);
        var mainLastColumn = main.X + main.Width;

        // Where the pointer goes for the hand to be drawn from column `drawnX`, at most `lastColumn`. The hand is drawn at the pointer
        //   less the pointer's hot spot (GameUi.PointerHotSpot), which the map sets to (5, 0) and the card engine never puts back: a
        //   column chosen for the hand alone put it 5 pixels nearer the line, on its last letters, once the party had left a city and
        //   come back (GitHub issue 11, senner007's second report). The pointer goes that much further right instead, so the hand
        //   stands where the keys mean it whatever screen came before.
        // The limit: `lastColumn` is the last column at which the menu still finds the pointer on the line (OptionLayout.At, and for
        //   a box PopupBox.Contains, both as in the original), so the pointer never goes past it. In the main list that rarely matters
        //   (only when the widest line ends within 8 pixels of the list's right edge). In an item or saint box it always does: the
        //   box's column is 2 pixels before its right edge, so after the map the pointer stops at the edge and the hand is drawn 3
        //   pixels left of where it stands before the map, 2 pixels onto the end of the box's widest row. A pointer past the edge
        //   would leave the box and close it.
        int PointerX(int drawnX, int lastColumn) => Math.Min(drawnX + ui.PointerHotSpot.X, lastColumn);

        // The same for a row: the hand's top at `drawnY`. No limit is needed here: the hot spot's Y is 0 in every value a card menu
        //   can meet ((0, 0) from start-up, a load, a sheet or a battle; (5, 0) from the map), so the row is the hand's own.
        int PointerY(int drawnY) => drawnY + ui.PointerHotSpot.Y;

        // The main line the keys last put the hand on, until the hand is there (-1: none, or the player's mouse moved since).
        var keyedMainLine = -1;
        (int X, int Y)? keyedPoint = null;

        // The column the keys put the drawn hand at in a box (PointerX turns it into the pointer's column): at the box's right edge,
        //   past every word of the box (its widest row ends 3 pixels before; the member names are rows too), and still inside the
        //   box's lines (OptionLayout.At takes both ends).
        int BoxColumn(PopupBox up) => up.X + up.Width - 2;

        // A PointAt command onto the line before (-1) or after (+1) the lit one in the list the hand is in, wrapping round (from no
        //   line lit Down the first, Up the last); in a box past the box's own widest line, so the hand stays inside it. Nothing in a
        //   box without lines.
        void PointAtNextLine(int step)
        {
            if (current.Lines.Count == 0)
            {
                return;
            }
            PointAtLine(current, NextLine(current, current.Highlight, step));
        }

        // A PointAt command onto line `index` of the list: past the main list's widest line (mainColumn), at the box's right edge in
        //   a box (BoxColumn).
        //   The menu goes by that point at once (warped, as for a host that cannot move the pointer), so its next pass never acts on
        //   where the hand stood before (after Left, inside a box just closed, perhaps over another line).
        void PointAtLine(OptionLayout list, int index)
        {
            var column = list == main ? PointerX(mainColumn, mainLastColumn) : PointerX(BoxColumn(box!), box!.X + box.Width);
            keyedPoint = (column, PointerY(list.Lines[index].Y + 2));
            keyedMainLine = list == main ? index : -1;
            warped = keyedPoint;
            ui.Commands.PutFirst(new PointAt(keyedPoint.Value.X, keyedPoint.Value.Y));
        }

        // The keys put the hand on an item or saint line and its box has just opened, beside the hand or under it: wherever the main
        //   list's column falls (in the box, on its words, or left of it with the hand over them), the hand goes at once, before the
        //   frame is shown, into the box's top right corner, above its first row and past its words. It is then in the box on none of
        //   its lines, which the keys take as being on the box's line. A direct pointer move, as the original's own keys make
        //   (pointer-move, R043+0x1DD1), so no frame shows the hand on the words.
        void MoveTheHandOffTheBoxsWords()
        {
            if (keyedMainLine < 0 || main.Highlight != keyedMainLine)
            {
                return;
            }
            keyedMainLine = -1;
            if (box is null)
            {
                return;
            }
            // the keys' own PointAt may not be carried out yet (the menu went by its point at once): the hand is already past it
            if (keyedPoint is { } keyed && ui.Commands.TryTake(out var pending) && pending != new PointAt(keyed.X, keyed.Y))
            {
                ui.Commands.PutFirst(pending);
            }
            // after the map the box's edge stops the pointer here too (PointerX): the hand stands 3 pixels left of the corner it
            //   has before the map
            var to = (PointerX(BoxColumn(box), box.X + box.Width), PointerY(box.Y + 1));
            ui.MovePointer(to.Item1, to.Item2);
            lastMouse = (ui.Mouse.X, ui.Mouse.Y);
            keyedPoint = lastMouse;
            warped = lastMouse == to ? null : to;
        }

        // The words on the screen while this menu is up (WordsOnTheMenu): the main lines up to the list's width (cut at a box), and
        //   a box's text, inside its 3-pixel margin.
        IReadOnlyList<(int X, int Y, int Width, int Height)> Words()
        {
            var words = main.Lines
                .Select(l => (main.X, l.Y, Math.Min(l.Right, main.X + main.Width) - main.X, l.Height))
                .ToList();
            if (box is not null)
            {
                words.Add((box.X + 3, box.Y + 3, box.Width - 6, box.Height - 6));
            }
            return words;
        }

        // The keys leave the box for the main list as the hand leaving it does (Track): the box closes, and the menu is no longer
        //   choosing in a box (CardMenu.Run gives the box's states and handlers to the next round while MenuBox is set).
        void LeaveTheBox()
        {
            CloseBox();
            current = main;
            c.MenuBox = Cards.PopupBox.None;
        }

        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): the menu's lines, and its item or saint box
        using var wheel = ui.UseSelectionList(static () => true);
        ui.Redraw = Refresh;
        var outerTargets = ui.CommandTargets;
        // a ChooseLine command's line: the box's while one is up, else the main list's (the point OptionPoint gives)
        ui.CommandTargets = n => (box?.Layout ?? main) is var list && n >= 0 && n < list.Lines.Count
            ? (list.X + 1, list.Lines[n].Y + 1)
            : null;
        _wordsOnTheMenu = Words;
        try
        {
            while (true)
            {
                var mouse = (ui.Mouse.X, ui.Mouse.Y);
                if (mouse != lastMouse)
                {
                    lastMouse = mouse;
                    warped = null;
                    if (mouse != keyedPoint)
                    {
                        keyedMainLine = -1;
                    }
                }
                var (mx, my) = warped ?? mouse;
                Track(mx, my);
                if (ui.KeyboardCardMenus)
                {
                    MoveTheHandOffTheBoxsWords();
                    (mx, my) = warped ?? (ui.Mouse.X, ui.Mouse.Y);
                }
                var over = current.At(mx, my) >= 0;
                Hint(over, mx);
                // orig: card-choice-menu R043 (150B) passes every key it does not use to card-hotkeys (F1..F6, Ctrl-F1..F5)
                var action = ui.PollWithSheetKeys();
                if (action is not { } a)
                {
                    // orig: R043+0x1C67..0x1C70: a read that took a Ctrl-Break's 0000h (between the look and the read) is a key the menu
                    //   does not use: quit-check (R043+0x1DEB)
                    if (ui.TakeBreakKeyRead())
                    {
                        ui.QuitCheck();
                    }
                    ui.Idle();
                    continue;
                }
                switch (CardIntent.Of(a, WindowX, ui.KeyboardCardMenus))
                {
                    case PressOnPortraits press:
                        // orig: R043+0x1E30 (a press with pointer-column < 0x3c): the sheet of the member in that row if there is one
                        if (OpenSheetAt(press.Y, refresh: false))
                        {
                            Refresh();
                        }
                        continue;
                    case PressAt press:
                        // C: card-mouse-handler R043+0x21D4 follows the pointer before its click test in the same call (the click is the release INT 33h function 6 reports), so a click
                        //   is judged with the line under the pointer highlighted, even when the pointer reached it in the frame of the press.
                        Track(press.X, press.Y);
                        if (current.At(press.X, press.Y) >= 0 && current.Highlight >= 0)
                        {
                            // orig: the click part of card-mouse-handler: the press position over a line of the list shown; outside the box (and no box up) the highlighted line is chosen; in the box menu-choice-index = opt % 4, menu-owner-member = opt / 4, popup-menu-box = 1 and the main line is chosen; with a box up, a click on the main lines does nothing
                            // C: the line chosen is menu-line-highlight (from the pointer), not the line under the press; they are the same line unless the pointer moved in between.
                            if (InBox())
                            {
                                var option = current.Lines[current.Highlight].Option;
                                c.MenuSlot = option % 4;
                                c.MenuMember = option / 4;
                                c.MenuPopup = true;
                                ui.WaitForButtonRelease();
                                KeepTheBoxsLayout(box!);
                                return main.Lines[main.Highlight].Option;
                            }
                            if (box is null)
                            {
                                ui.WaitForButtonRelease();
                                return current.Lines[current.Highlight].Option;
                            }
                        }
                        continue;
                    case Confirm when current.Highlight != -1:
                    {
                        var option = current.Lines[current.Highlight].Option;
                        if (!InBox())
                        {
                            return option;
                        }
                        c.MenuMember = option / 4;
                        c.MenuSlot = option % 4;
                        KeepTheBoxsLayout(box!);
                        return main.Lines[main.Highlight].Option;
                    }
                    // orig: R043+0x1CE5 (Up, 0x4800) and R043+0x1D46 (Down, 0x5000): only with DS:ED6C == 1, which card-mouse-handler R043+0x21D4 sets when the
                    // pointer is inside a line of the list shown (R043+0x2232); else the key is dropped (R043+0x1DEB)
                    // The keyboard convenience (GameUi.KeyboardCardMenus): the key is dropped as in the original, and the hand is put onto
                    //   the line the key names, past the widest line's end (PointAtNextLine, a PointAt command carried out in the next pass):
                    //   the menu then lights it from the pointer, as for a player's hand (docs/COMMANDS.md). Over the lines too (GitHub
                    //   issue 15): the original's keys there light the next line without the pointer crossing it, so a box never opens.
                    //   With a box up: Down with the hand outside the box (on the box's line) goes to the box's first line, wherever the hand
                    //   stands: on a card whose lines end left of the box the hand past the widest line is not in the box (a box without
                    //   lines is left instead); Up with no line of the box lit leaves the box first.
                    case MoveHighlight move when ui.KeyboardCardMenus:
                    {
                        var downOutsideTheBox = move.Step > 0 && !InBox();
                        var upFromNoLineOfTheBox = move.Step < 0 && current.Highlight == -1;
                        if (box is not null && downOutsideTheBox && box.Layout.Lines.Count > 0)
                        {
                            PointAtLine(box.Layout, 0);
                            break;
                        }
                        if (box is not null && (downOutsideTheBox || upFromNoLineOfTheBox))
                        {
                            LeaveTheBox();
                        }
                        PointAtNextLine(move.Step);
                        break;
                    }
                    // Left (only with GameUi.KeyboardCardMenus, CardIntent.Of): out of the box, on to the menu's next line; without a box
                    //   the key is dropped, as the original drops it
                    case LeaveBox when box is not null:
                        LeaveTheBox();
                        PointAtNextLine(1);
                        break;
                    case MoveHighlight move when over:
                    {
                        var n = current.Lines.Count;
                        var from = current.Highlight;
                        if (from >= 0)
                        {
                            Highlight(current, from, false);
                        }
                        current.Highlight = move.Step > 0
                            ? (from + 1) % n
                            : from <= 0 ? n - 1 : from - 1;
                        Highlight(current, current.Highlight, true);
                        // orig: pointer-move(pointer-column, y[line] + 2) (R043+0x1DD1, root 047C:1266): the pointer itself moves, so the next
                        //   menu (menu-line-highlight = -1 at its entry, R043+0x1C0A) lights the line the keys chose (RC lead rc-s1-saints-101)
                        var line = current.Lines[current.Highlight];
                        var to = (over ? mx : current.X + 1, line.Y + 2);
                        ui.MovePointer(to.Item1, to.Item2);
                        lastMouse = (ui.Mouse.X, ui.Mouse.Y);
                        warped = lastMouse == to ? null : to;
                        break;
                    }
                    // orig: R043+0x1C77..0x1D46 compare the key with 0x1C0D, 0x3920, 0x1000, 0x4800 and 0x5000 only (R043+0x33C6 takes the F keys):
                    // a digit is dropped there; the convenience below (GameUi.KeyboardCardMenus) drops it too and chooses the line as the mouse
                    //   does: a ChooseLine command (the pointer onto the line in the next pass, a click there in the one after). On an item or
                    //   saint line that opens the box and chooses nothing; while a box is up the digits name the box's lines.
                    case ChooseByNumber number:
                        ui.Commands.PutFirst(new ChooseLine(number.Index));
                        break;
                }
                // orig: R043+0x1DEB: quit-check root 0000:1338 after every key the menu does not leave on (a Ctrl-Break ends the program
                //   here); a click goes back to the loop's head without it
                if (a.Click == MouseButtons.None)
                {
                    ui.QuitCheck();
                }
            }
        }
        finally
        {
            ui.CommandTargets = outerTargets;
            _wordsOnTheMenu = null;
            ui.Redraw = null;
            if (hintShownFor != NoHint)
            {
                ClearHint();
            }
        }
    }

    /// <summary>
    /// The menu of a card that only named itself (NameTheCard), on a block of the previous card's texts without option lines: nothing
    /// can be chosen until the card is drawn again (a member's sheet from the portraits, the party information), which loads the named
    /// card's texts and lays the block out anew; then the menu goes on with those lines.
    /// </summary>
    // orig: card-choice-menu R043+0x1BD2 with an empty hotspot list DS:E96E
    // C: each pass runs the menu bar, the party-icons-stale redraw R043+0x1E82 and the portrait press R043+0x1E30 (member sheet, then
    //   R043+0x1E82); the redraw's text-bank-read(DS:E957) and text-paint-wrapped(.., &DS:E96E, ..) give the menu the named card's lines
    //   (card 0x5F after a guild's card: $Sneak00 block 0x0D). Only for that case; a menu without lines on the card's own texts keeps the deliberate fix of ChooseOnLastLayout (line 0).
    private List<OptionArea> WaitForLines(Func<List<OptionArea>> relaid)
    {
        List<OptionArea> areas = [];
        ui.Redraw = () =>
        {
            Redraw();
            areas = relaid();
        };
        try
        {
            while (areas.Count == 0)
            {
                var action = ui.PollWithSheetKeys();
                if (action is not { } a)
                {
                    if (ui.TakeBreakKeyRead())
                    {
                        ui.QuitCheck();
                    }
                    ui.Idle();
                    continue;
                }
                if (a.IsLeftClick && a.X < WindowX && OpenSheetAt(a.Y, refresh: false))
                {
                    Redraw();
                    areas = relaid();
                }
                // orig: R043+0x1DEB: quit-check after a key (as in Choose)
                if (a.Click == MouseButtons.None)
                {
                    ui.QuitCheck();
                }
            }
        }
        finally
        {
            ui.Redraw = null;
        }
        return areas;
    }

    /// <summary>
    /// A choice in the box leaves the box's layout as the menu's (DS:E96E): a card that calls card-choice-menu next without drawing its
    /// options (ChooseOnLastLayout) works on the box's entries, at the places the box had.
    /// </summary>
    // orig: card-mouse-handler R043+0x246B (DS:E96E = DS:EA64 when the pointer entered the box); neither the click (R043+0x27A6) nor Enter (card-choice-menu R043+0x1C8A) puts the main list back
    private void KeepTheBoxsLayout(PopupBox box)
    {
        _lastAreas = box.Layout.Lines;
        _optionX = box.Layout.X;
        _optionWidth = box.Layout.Width;
    }

    /// <summary>
    /// The chance word a Shift hint gets from a handler that leaves it unset (r.a): what card-mouse-handler's own path left 10 bytes below
    /// its SP before the call R043+0x26C4.
    /// </summary>
    // C: measured in the original (vis10 session uncert-polit-popup-hint, hooked at R043+0x26C4 / 0x27E6, the words below SP read):
    //   - a hint was up for another line: party-panel-row-set root 0000:1716 ran just before (the panel put back); its [bp-2], the row mask,
    //     ends at 0 (root 0000:1725 sets 0x1F and the loop shifts it out): 0;
    //   - the pointer entered the line in this pass: pointer-show root 047C:1293 drew the pointer again, and its third argument is the
    //     pointer's x minus the hot spot's (DS:6EEC - DS:6EF6; the hot spot was (0, 0) there, a game loaded into a town): 0xFA for x = 250;
    //   - Shift pressed over the line the pointer rests on: the far return of the mouse query root 047C:1320 (R043+0x2713) of the pass
    //     before, i.e. R043's code segment in memory: 0x1D2E on the reference machine (DOSBox-X loads the program at 0823); any segment is
    //     above 100, so the hint shows the same.
    // DIVERGENCE: an interrupt taken while SP stands at the handler between that writer and the call puts its frame there (seen once: a timer
    //   tick at R043+0x265B left 0x0017 from the tick handler's pushes); on a PC the keyboard and mouse interrupts can too. Host timing, not
    //   followed here.
    // C: the hot spot x DS:6EF6 is the pointer shape's (GameUi.PointerHotSpot): 0 after a load or a sheet, 5 after the map (R030+0x0242),
    //   which the card engine never sets back
    private int LeftoverChance(bool hintWasUp, bool entered, int pointerX) =>
        hintWasUp ? 0 : entered ? pointerX - ui.PointerHotSpot.X : CardCodeSegment;

    /// <summary>R043's code segment on the reference machine (link 150B + load 0823).</summary>
    private const int CardCodeSegment = 0x1D2E;

    /// <summary>Opens the box of an item or saint line next to the line.</summary>
    // orig: card-mouse-handler: DS:EA64 = DS:EB5A (kind 1) or DS:EC50 (kind 2), then R043+0x2ACA(win, win2, R043+0x2CE2(win, menu-line-highlight, kind)), DS:EE41 = 1, R043+0x3292(1)
    // orig: R043+0x2ACA: font 1; hi = (wrapped-text-size(win, text-bank-buffer, w, 0, 0, font height, &DS:EA64, 1, 0, 0, 0) >> 16) + 6; y = the line's y, or 0xC1 - hi when y + hi passes 0xC1; x = the list's x + its width, or 0xF5 - w when x + w passes 0xF5; gfx-rect-recolour(card-text-window, x, y, w, hi, DS:EE59 or 0, 5), the rectangle saved (gfx-rect-save), recoloured back (5 -> DS:EE59 or 0); `if (DS:EE72 >= 0)` filled with 0xFF and outlined in colour 1; then text-paint-wrapped(win, text-bank-buffer, w - 3, x + 3, y + 3, font height, &DS:EA64, 1, 0, 0, 0, 0) in the card's text colour; DS:EE0D / DS:EE0F / DS:EE11 / DS:EE10 = x, y, w, hi
    // orig: R043+0x3292(1): DS:EE13 = DS:E970; DS:E970 = DS:EE0D - DS:E972 (the main lines end where the box begins); 2802(2) puts the width back
    // C: the recolouring around the save turns colour-5 pixels under the box into the text colour when the box goes; the saved rectangle is a driver picture and goes back with colour 0 transparent (Canvas.RestoreTransparent), which is why the text colour is recoloured to 5 before the save.
    // DORMANT: DS:EE72 < 0 (no fill and outline): every card sets DS:EE72 = 7.
    //   checked 2026-11-25 (writer scan of 483.07): all 365 writes of DS:EE72 store 7.
    private PopupBox OpenBox(OptionLayout main, OptionArea line)
    {
        var c = context();
        // C: R043+0x2CE2 measures the lines in the font of its window, the card window DS:016A (font 3; hooked in the original: the box of
        //   card 0x37's potion line is 0x43 wide, the widest line in font 3 plus 6, vis10 session uncert-polit-popup-hint); 2ACA then sets
        //   font 1 for the height and the drawing.
        var saints = line.Kind == OptionKind.Saints;
        // with a translation pack the box is built as codes too, its names in the pack's words (Not in the original: the 1.1 translations)
        var translated = ui.Language is not null;
        Func<int, string> entryName = saints
            ? k => translated ? ui.Name(Content.DataNames.SaintShort(k), OptionPopupText.SaintName(c, k)) : OptionPopupText.SaintName(c, k)
            : k => translated ? ui.ItemName(k, c.World.ItemName(k)) : c.World.ItemName(k);
        var text = OptionPopupText.Build(c.OpenPopup(saints), entryName, ui.CardWindowText, _pictureName.StartsWith('x'), translated);
        var layout = new CardTextLayout(ui.Text);
        var w = text.Width;
        // C: measured on text-bank-buffer with the bytes after its zero: when the last listed member's last slot is empty (a hidden line at
        //   the text's end) wrapped-text-size reads on into the 0x14 the builder cut off and counts one more line, so the box is one line
        //   taller than its text (card 0x129, Hanse's one saint: y 103..112 empty in the original; vis10 visuals-fortress-saint)
        var hi = (text.CodeBuffer is { } codes ? layout.MeasureHeight(codes, w, 0, text.States) : layout.MeasureHeight(text.Buffer, w, 0, text.States)) - 1 + 6;
        var y = line.Y + hi <= BoxBottom ? line.Y : BoxBottom - hi;
        var x = main.X - WindowX + main.Width;
        if (x + w > BoxRight)
        {
            x = BoxRight - w;
        }
        x += WindowX;
        _canvas.Recolor(x, y, w, hi, _textColor, 5);
        var under = _canvas.Save(x, y, w, hi);
        _canvas.Recolor(x, y, w, hi, 5, _textColor);
        _canvas.Fill(x, y, w, hi, Palette.Blank);
        _canvas.Outline(x, y, w - 1, hi - 1, 1);
        var settings = new CardTextLayout.Settings
        {
            Options = text.States,
            Color = _textColor,
            Leading = 0,
        };
        var lines = text.Codes is { } drawn
            ? layout.Draw(_canvas, drawn, x + 3, y + 3, w - 3, settings)
            : layout.Draw(_canvas, text.Text, x + 3, y + 3, w - 3, settings);
        var box = new PopupBox(x, y, w, hi, under, new OptionLayout(lines, x + 3, w - 3), main.Width,
            line.Kind == OptionKind.Saints ? Cards.PopupBox.Saints : Cards.PopupBox.Items);
        main.Width = x - main.X;
        return box;
    }

    // orig: the highlight of card-mouse-handler: gfx-rect-recolour(win, x, y[i], w, h[i], DS:EE59, 9) on, (…, 9, DS:EE59) off (DS:EE57 = 9); DS:EE59 is the text colour, 15 or 0; x and w are the list's (the main list's width is cut at the box while one is up)
    // orig: highlight-box R043+0x1E04 (150B:1374) draft (fn matched): pointer-hide, gfx-rect-recolour(win, x, y, w, h, c1, c2), pointer-show;
    //   card-choice-menu's Up/Down keys use it: off (…, DS:EE57 = 9, DS:EE59) on the old line, on (…, DS:EE59, DS:EE57) on the new one.
    private void Highlight(OptionLayout layout, int index, bool on)
    {
        if (index < 0 || index >= layout.Lines.Count)
        {
            return;
        }
        var area = layout.Lines[index];
        _canvas.Recolor(layout.X, area.Y, layout.Width, area.Height,
            on ? _textColor : Palette.Highlight, on ? Palette.Highlight : _textColor);
    }

    // orig: party-panel-frame-set(0x100); party-panel-row-set(0x100)
    private void RedrawPanel() => panel.Draw(_canvas, context().State.Party);
}
