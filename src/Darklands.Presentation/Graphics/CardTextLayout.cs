using Darklands.Cards;

namespace Darklands.Presentation.Graphics;

/// <summary>What choosing an option line does: a plain choice, or a pop-up of items or saints.</summary>
// orig: hs->type[] written by text-paint-wrapped root 0265:0134 draft (8 of 10 functions of the file match, this one does not): marker 0x15 -> 0, 0x10 -> 1, 0x16 -> 2, 0x06 -> -1; tests: none (drawing; needs a font and a screen)
public enum OptionKind
{
    Battle = -1,
    Plain = 0,
    Items = 1,
    Saints = 2,
}

/// <summary>The screen area of a choosable option line (all option areas share x and width).</summary>
// orig: struct hotspots (DS:E96E, 0xf6 bytes): count, width, x, y[20], height[20], enabled[20], index[20], type[20] — one entry per ENABLED option line (`enabled == 1`); a line shown but not choosable (2) records nothing and a hidden one (0) is skipped
// C: an option line's height is the sum of its wrapped lines: each line adds `spacing`, the last (at the newline or end of text) adds `leading + spacing`.
public sealed record OptionArea(int Option, OptionKind Kind, int Y, int Height)
{
    /// <summary>The screen x where the line's text ends (its widest row; 0: nothing drawn).</summary>
    // Not in the original: the Comfort interface's card menu keys put the pointer past the menu's widest line (GitHub issue 11).
    public int Right { get; init; }
}

/// <summary>
/// Lays out and draws card text the way the game does: word wrapping at spaces and hyphens,
/// control codes for paragraphs (0x14), hanging indents (0x1D), conditional passages
/// (0x01 … 0x13), option lines (0x15 plain, 0x10 items, 0x16 saints, 0x06 battle) and an
/// illuminated first capital.
/// </summary>
// orig: text-paint-wrapped root 0265:0134 draft (the C is read directly; it does not match the bytes: loop shapes and stack slots only); wrapped-text-size root 0265:0654 (the same layout without drawing) is its own second copy of the loop, with its own differences: MeasureHeight; tests: TextLayoutCallsTests (direct calls of both)
// C: written from the loop line by line, including its quirks: the 0x01 and 0x13 branches advance the cursor twice (once in the branch, once at the loop end), so the byte after a conditional marker is skipped and counted; an empty segment widens the column by one pixel for the rest of the text; the indent width is a char cast to unsigned char.
// DIVERGENCE: `stop` (StopAtFirstOption), `init` (the hotspot table reset) and `icon` (the drop cap) are the C's parameters; init is always on here. The original draws a character with the driver's glyph-width/gfx-text-draw (asm); the glyph widths come from the font file here (TextPainter.Advance), so a byte the font lacks counts as width 0.
public sealed class CardTextLayout(TextPainter painter)
{
    public const byte Paragraph = 0x14;
    public const byte Indent = 0x1D;
    public const byte ConditionStart = 0x01;
    public const byte ConditionEnd = 0x13;
    public const byte PlainOption = 0x15;
    public const byte ItemOption = 0x10;
    public const byte SaintOption = 0x16;
    public const byte BattleOption = 0x06;
    public const int DropCapSize = 21;

    public sealed class Settings
    {
        /// <summary>State of each option line, by option number (missing = enabled).</summary>
        public IReadOnlyList<OptionState> Options { get; init; } = [];

        /// <summary>Which conditional passages are shown, by order of appearance.</summary>
        public IReadOnlyList<bool> Conditions { get; init; } = [];

        /// <summary>Stop at the first option line (draw only the text before the options).</summary>
        public bool StopAtFirstOption { get; init; }

        /// <summary>Extra pixels between lines.</summary>
        public int Leading { get; init; } = 1;

        /// <summary>Height of a line before the leading (the game's "spacing"), or null for the font's height.</summary>
        public int? Spacing { get; init; }

        /// <summary>How each line sits in the column: left, centred or right-aligned.</summary>
        // orig: DS:01BC (DGROUP byte, 0 left, 1 centred, 2 right) switch before each gfx-text-draw in text-paint-wrapped; the side-window texts (R043+0x27E6, R043+0x29D0) and the party-panel status texts set it to 1 around the call
        public TextAlignment Alignment { get; init; } = TextAlignment.Left;

        /// <summary>Picture for an illuminated capital, or null to draw the first letter normally.</summary>
        public Func<byte, Content.Formats.Graphics.IndexedImage?>? DropCap { get; init; }

        public byte Color { get; init; }

        /// <summary>Colour of the option lines (from the first option marker on), or null to keep <see cref="Color"/>.</summary>
        public byte? OptionColor { get; init; }

        /// <summary>How the option lines' pixels combine with the screen (the card's 0x380: colour 0x80 by xor).</summary>
        public TextMode OptionMode { get; init; } = TextMode.Copy;

        /// <summary>These settings with other option states (the mods' lines added to a game card's menu, release 1.3 V8).</summary>
        public Settings WithOptions(IReadOnlyList<OptionState> options) => new()
        {
            Options = options,
            Conditions = Conditions,
            StopAtFirstOption = StopAtFirstOption,
            Leading = Leading,
            Spacing = Spacing,
            Alignment = Alignment,
            DropCap = DropCap,
            Color = Color,
            OptionColor = OptionColor,
            OptionMode = OptionMode,
        };
    }

    /// <summary>Draws <paramref name="text"/> in the column (x, y, width) and returns the option areas.</summary>
    // orig: text-paint-wrapped(w, text, width, x, y, spacing, hs, init, stop, leading, icon, color) root 0265:0134
    public List<OptionArea> Draw(Canvas canvas, byte[] text, int x, int y, int width, Settings settings) =>
        Lay(new ByteText(text, painter), canvas, x, y, width, settings);

    /// <summary>
    /// Draws <paramref name="codes"/> (the Unicode text path, <see cref="Darklands.Core.TextCodes"/>: a translation with letters of its
    /// own, or in a font pack's font) in the column, as <see cref="Draw(Canvas, byte[], int, int, int, Settings)"/> draws bytes: the
    /// same loop.
    /// </summary>
    // Not in the original: the 1.1 translations (L-6b). The one loop (Lay) runs both, so the byte path's quirks are the code path's too.
    public List<OptionArea> Draw(Canvas canvas, int[] codes, int x, int y, int width, Settings settings) =>
        Lay(new CodeText(codes, painter), canvas, x, y, width, settings);

    // C: text-paint-wrapped's loop, over a text source: ByteText is the game's bytes and the calls it always made (painter.Advance,
    //   Measure of the raw bytes, the printable bytes drawn); CodeText the same over codes. A struct type argument: each gets its own code.
    private List<OptionArea> Lay<T>(T text, Canvas canvas, int x, int y, int width, Settings settings)
        where T : struct, ITextSource
    {
        var areas = new List<OptionArea>();
        var spacing = settings.Spacing ?? painter.LineHeight;
        var lineX = x;
        var lineWidth = width;
        var resetAtLineEnd = true;
        var indentPending = false;
        var indentWidth = 0;
        var optionNumber = 0;
        var conditionNumber = 0;
        OptionArea? open = null;
        var start = 0;
        var cursor = 0;
        var color = settings.Color;
        var mode = TextMode.Copy;

        if (settings.DropCap is not null && text.Length > 0 && painter.Capitals is { } capitals && capitals(text.FirstCode()) is { } own)
        {
            // Not in the original: a translation pack's own capital of the first letter (PackCapitals), drawn as the game's pictures are
            canvas.Draw(own, x, y, transparent: true);
            lineX = x + DropCapSize;
            lineWidth = width - DropCapSize;
            y += DropCapSize - spacing;
            cursor = 1;
        }
        else if (settings.DropCap is { } dropCap && text.Length > 0 && text.DropCapLetter() is > (byte)'@' and < (byte)'[' &&
            dropCap(text.DropCapLetter()) is { } cap)
        {
            // C: the letter is a saved driver picture (gfx-rect-save at start-up) drawn with gfx-picture-draw: colour 0 transparent, its black is colour 5.
            canvas.Draw(cap, x, y, transparent: true);
            lineX = x + DropCapSize;
            lineWidth = width - DropCapSize;
            y += DropCapSize - spacing;
            cursor = 1;
        }
        else if (settings.DropCap is not null && text.Length > 0 && text.DrawPlainCapital(canvas, x, y, settings.DropCap))
        {
            // Not in the original: a translation's first capital with no decorated picture (Ф, Ж, Ψ ...) drawn at twice the font's pixels
            //   in a square of the pictures' own colours, the text beside it as beside a decorated one
            lineX = x + DropCapSize;
            lineWidth = width - DropCapSize;
            y += DropCapSize - spacing;
            cursor = 1;
        }
        var lineStart = cursor;

        void CloseArea(int extra)
        {
            if (open is not null)
            {
                areas[^1] = open with { Height = open.Height + extra };
                open = null;
            }
        }

        // the option line whose text is being drawn (an index of areas; -1: none), and how far right its text reaches
        var drawing = -1;
        void Reach(int right)
        {
            if (drawing >= 0 && right > areas[drawing].Right)
            {
                areas[drawing] = areas[drawing] with { Right = right };
                if (open is not null && drawing == areas.Count - 1)
                {
                    open = areas[drawing];
                }
            }
        }

        void GrowArea(int extra)
        {
            if (open is not null)
            {
                open = open with { Height = open.Height + extra };
                areas[^1] = open;
            }
        }

        // BUG: the 0x01 / 0x13 branches advance the cursor twice, so a text that ends right after a conditional marker has its zero skipped and the loop
        //   runs on past the text's end (reachable in play: card $situa00 block 4 ends with 0x13); what is drawn then is undefined memory (D-0d3a38),
        //   so the rewrite registers it and stops at the text's end.
        // DIVERGENCE: a text that ends right after a conditional marker (0x13, or a 0x01 whose passage is shown) has its terminating zero skipped by the
        //   double advance, and the original reads on past the end into the leftovers of the shared buffer DS:9085 (whatever an earlier, longer string
        //   left there: lines and option lines of another text, drawn and given hot spots); here the text ends at its end. Found by the direct calls of
        //   text-paint-wrapped (tools/oracle/text_calls.py, batch 34: card $situa00 block 4 ends with 0x13). Also the original bug B-fe596a.
        int At(int i) => text.At(i);
        // Not in the original: the 1.1 translations: a break the language allows after the character at i (none: the original's places only)
        bool BreaksAfter(int i) => painter.BreakAfter is { } breaks && At(i) > 0 && At(i + 1) > 0 && breaks(At(i), At(i + 1));

        var more = true;
        while (more)
        {
            var count = 0;
            var used = 0;
            while (used < lineWidth && At(cursor) != 0 && At(cursor) != '\n')
            {
                var c = At(cursor);
                if (!IsControl(c))
                {
                    used += text.Advance(c);
                }
                else if (c == Paragraph)
                {
                    y += 2;
                }
                else if (c == ConditionStart)
                {
                    cursor++;
                    count++;
                    var shown = conditionNumber < settings.Conditions.Count && settings.Conditions[conditionNumber];
                    if (!shown)
                    {
                        while (At(cursor) != ConditionEnd && At(cursor) != 0)
                        {
                            cursor++;
                        }
                        lineStart = cursor + 1;
                        count = -1;
                    }
                    conditionNumber++;
                }
                else if (c == ConditionEnd)
                {
                    cursor++;
                    count++;
                }
                else if (IsOptionMarker(c))
                {
                    if (settings.StopAtFirstOption)
                    {
                        more = false;
                        break;
                    }
                    // orig: At an option marker, DOS replaces colour 1 with 0x380 for XOR drawing in colour 0x80. The layout uses the configured option colour and mode.
                    color = settings.OptionColor ?? color;
                    mode = settings.OptionColor is null ? mode : settings.OptionMode;
                    var state = optionNumber < settings.Options.Count ? settings.Options[optionNumber] : OptionState.Enabled;
                    drawing = -1;
                    if (state == OptionState.Enabled)
                    {
                        open = new OptionArea(optionNumber, KindOf(c), y, 0);
                        areas.Add(open);
                        drawing = areas.Count - 1;
                    }
                    else if (state == OptionState.Hidden)
                    {
                        while (At(cursor) != '\n' && At(cursor) != 0)
                        {
                            cursor++;
                        }
                        if (At(cursor) == 0)
                        {
                            lineStart = cursor;
                            cursor--;
                        }
                        else
                        {
                            lineStart = cursor + 1;
                        }
                        count = -1;
                    }
                    optionNumber++;
                }
                else if (c == Indent)
                {
                    // orig: text-paint-wrapped root 0265:0134 at 0265:0431..045F: the count bytes from the line's start copied raw, then text-width-px
                    //   (root 0265:084E) of the copy, kept as a byte
                    indentWidth = text.MeasureRaw(lineStart, count);
                    resetAtLineEnd = false;
                    indentPending = true;
                }
                count++;
                cursor++;
            }

            if (used >= lineWidth)
            {
                cursor--;
                count--;
            }
            if (At(cursor) == '\n' || At(cursor) == 0)
            {
                resetAtLineEnd = true;
                CloseArea(settings.Leading + spacing);
            }

            // Break the line after the last space or hyphen that fits (or, in Chinese or Japanese, between two characters: LineBreaks).
            while (At(cursor) is not ' ' and not 0 and not '\n' and not '-' && !BreaksAfter(cursor) &&
                   start < cursor && cursor > lineStart)
            {
                cursor--;
                count--;
            }

            // Nothing but spaces left on this line: the line ends here.
            var rest = cursor;
            while (At(rest) == ' ')
            {
                rest++;
            }
            if (At(rest) == '\n' || At(rest) == 0)
            {
                resetAtLineEnd = true;
                CloseArea(settings.Leading + spacing);
                cursor = rest;
            }

            if (At(cursor) == '-' || BreaksAfter(cursor))
            {
                count++;
            }
            if (At(cursor) == 0)
            {
                more = false;
            }

            if (count > 0)
            {
                // C: case 1 puts the line at (lwk - width) / 2 + lxk and case 2 at lwk - width + lxk, in int arithmetic (division truncates towards zero, so a line wider than the column moves left by half the excess)
                var lineLeft = settings.Alignment switch
                {
                    TextAlignment.Center => (lineWidth - text.MeasureLine(lineStart, count)) / 2 + lineX,
                    TextAlignment.Right => lineWidth - text.MeasureLine(lineStart, count) + lineX,
                    _ => lineX,
                };
                text.DrawLine(canvas, lineLeft, y, lineStart, count, color, mode);
                Reach(lineLeft + text.MeasureLine(lineStart, count));
                GrowArea(spacing);
                y += settings.Leading + spacing;
            }
            else
            {
                width++;   // the original widens the column by a pixel for every empty segment
            }

            cursor++;
            lineStart = cursor;
            if (indentPending)
            {
                lineX = x + (byte)indentWidth;
                lineWidth = width - (byte)indentWidth;
                indentPending = false;
            }
            if (resetAtLineEnd)
            {
                lineX = x;
                lineWidth = width;
            }
        }
        EndY = y;
        return areas;
    }

    /// <summary>Where the next line would start after the last <see cref="Draw"/>: the text's bottom edge.</summary>
    // orig: the y that wrapped-text-size root 0265:0654 returns in the high word (minus 1): the side-window hint centres itself on it (R043+0x27E6)
    public int EndY { get; private set; }

    /// <summary>
    /// The end y of the text laid out from y 0 in a column of <paramref name="width"/>, as wrapped-text-size counts it (its own copy of
    /// the layout loop, without drawing): the high word it returns plus one.
    /// </summary>
    /// <param name="text">The text buffer. Bytes past the array read as 0; a caller whose buffer holds bytes after the text's zero
    /// (the pop-up box, <see cref="OptionPopupText"/>) passes them too, since the loop can read on past the zero.</param>
    /// <param name="options">The option states the loop reads from its table (enabled[] at +0x2E); null for the callers that pass no
    /// table (their texts hold no option marker), read as every line shown.</param>
    // C: with no table (0) the original reads enabled[n] at DS:002E + n, the run-time library's copyright string (n = 0..18 non-zero, 19 zero;
    //   hooked at root 0265:07C8); the callers that pass 0 (the away member's "???? ???? ????", the side window's hints) measure texts without
    //   option markers, so it is never read in play. The test of the direct calls gives those bytes (TextLayoutCallsTests.NullTable).
    // orig: wrapped-text-size root 0265:0654 draft (8 of 10 functions of its file match, this one does not), read from the asm
    //   (0265:0654..084C) and written line by line; its four callers pass x 0 (unused), the window font's line height, stop 0, leading 0, icon 0
    //   (root 0000:1AFE / 0000:1C68, R043+0x2972, R043+0x2B05)
    // C: how it differs from text-paint-wrapped's loop (Draw): no conditional passages (0x01 and 0x13 are glyphs); the word break walks back
    //   to the text's start, not the line's; no "only spaces left" end; a hidden option line (enabled[n] == 0) is skipped to its newline OR
    //   its zero, and the cursor then steps past that zero: when the text ends inside a hidden option line, the loop reads on into the
    //   bytes after the text's zero (the pop-up box: the 0x14 its builder cut off, one more line); an empty segment widens the column.
    // C: checked by direct calls of the original (tools/oracle/text_calls.py, batch 34 jobs, 4,060 jobs): every height equal.
    public int MeasureHeight(byte[] text, int width, int leading, IReadOnlyList<OptionState>? options = null) =>
        Height(new ByteText(text, painter), width, leading, options);

    /// <summary>The end y of <paramref name="codes"/> as <see cref="MeasureHeight(byte[], int, int, IReadOnlyList{OptionState}?)"/> counts bytes.</summary>
    // Not in the original: the 1.1 translations (L-6b), the same loop.
    public int MeasureHeight(int[] codes, int width, int leading, IReadOnlyList<OptionState>? options = null) =>
        Height(new CodeText(codes, painter), width, leading, options);

    private int Height<T>(T text, int width, int leading, IReadOnlyList<OptionState>? options)
        where T : struct, ITextSource
    {
        int At(int i) => text.At(i);
        // Not in the original: the 1.1 translations: a break the language allows after the character at i (none: the original's places only)
        bool BreaksAfter(int i) => painter.BreakAfter is { } breaks && At(i) > 0 && At(i + 1) > 0 && breaks(At(i), At(i + 1));
        var spacing = painter.LineHeight;
        var y = 0;
        var indentPending = false;
        var reset = true;
        var more = true;
        var option = 0;
        var indentWidth = 0;
        var cursor = 0;
        var lineStart = 0;
        var lineWidth = width;
        while (more)
        {
            var count = 0;
            var used = 0;
            while (lineWidth > used)
            {
                var c = At(cursor);
                if (c is 0 or '\n')
                {
                    break;
                }
                if (c == Paragraph)
                {
                    y += 2;
                }
                else if (c is PlainOption or ItemOption or SaintOption or BattleOption)
                {
                    var state = options is not null && option < options.Count ? options[option] : OptionState.Enabled;
                    if (state == OptionState.Hidden)
                    {
                        while (At(cursor) != '\n' && At(cursor) != 0)
                        {
                            cursor++;
                        }
                        lineStart = cursor + 1;
                        count = -1;
                    }
                    option++;
                }
                else if (c == Indent)
                {
                    indentWidth = (byte)text.MeasureRaw(lineStart, count);
                    reset = false;
                    indentPending = true;
                }
                else if (c != 0x0D)
                {
                    used += text.Advance(c);
                }
                count++;
                cursor++;
            }

            if (At(cursor) == '\n')
            {
                reset = true;
            }
            if (lineWidth <= used)
            {
                cursor--;
                count--;
            }
            while (At(cursor) is not ' ' and not 0 and not '\n' and not '-' && !BreaksAfter(cursor) && cursor > 0)
            {
                count--;
                cursor--;
            }
            if (At(cursor) == '-' || BreaksAfter(cursor))
            {
                count++;
            }
            if (At(cursor) == 0)
            {
                more = false;
            }
            if (count > 0)
            {
                y += leading + spacing;
            }
            else
            {
                width++;   // as Draw: an empty segment widens the column by a pixel
            }

            cursor++;
            lineStart = cursor;
            if (indentPending)
            {
                lineWidth = width - indentWidth;
                indentPending = false;
            }
            if (reset)
            {
                lineWidth = width;
            }
        }
        return y;
    }

    // C: the width of the part of the line before the 0x1D marker is text-width-px of a copy of the raw bytes, control codes included (their glyph-width is whatever the driver gives them, TextPainter.Advance: the font's own widths for the codes it holds). Checked against the original by direct calls (tools/oracle/text_calls.py, batch 34): with font 0 (slot 1), whose table starts at code 0, leaving the codes out moved the indented lines of 26 texts.
    // C: glyph-width (drv+0x11A9) gives a code outside the font's first..last range no width: fonts 1 and 2 start at 0x1F, so in the card
    //   window's font the control codes take no room; font 0 starts at code 0 and gives them the widths of its table. checked against asm
    /// <summary>Whether a code marks an option line (plain, item, saint, battle).</summary>
    public static bool IsOptionMarker(int c) => c is PlainOption or ItemOption or SaintOption or BattleOption;

    /// <summary>
    /// How many option numbers the loop gives out over <paramref name="text"/>: one per option marker, a hidden line's too, none for the
    /// markers of a conditional passage that is not shown (the loop skips those to the passage's end unread). A line added after the
    /// text gets the next number.
    /// </summary>
    // Not in the original: the 1.3 mods' lines added to a game card's menu (release 1.3 V8). The same walk as Lay's: 0x01 opens a
    //   passage (shown when its condition holds, by order of appearance), skipped up to its 0x13 when not; the text ends at a zero.
    public static int OptionNumbers(IReadOnlyList<int> text, IReadOnlyList<bool> conditions)
    {
        var numbers = 0;
        var condition = 0;
        for (var i = 0; i < text.Count && text[i] != 0; i++)
        {
            if (text[i] == ConditionStart)
            {
                var shown = condition < conditions.Count && conditions[condition];
                condition++;
                while (!shown && i + 1 < text.Count && text[i + 1] != ConditionEnd && text[i + 1] != 0)
                {
                    i++;
                }
            }
            else if (IsOptionMarker(text[i]))
            {
                numbers++;
            }
        }
        return numbers;
    }

    private static bool IsControl(int c) =>
        c is Paragraph or PlainOption or ItemOption or SaintOption or BattleOption or Indent or 0x0D
            or ConditionStart or ConditionEnd;

    private static OptionKind KindOf(int marker) => marker switch
    {
        ItemOption => OptionKind.Items,
        SaintOption => OptionKind.Saints,
        BattleOption => OptionKind.Battle,
        _ => OptionKind.Plain,
    };

    /// <summary>What the layout loop reads of a text: its codes (0 past its end) and the painter's measures and drawing of its parts.</summary>
    private interface ITextSource
    {
        int Length { get; }

        int At(int i);

        int Advance(int code);

        /// <summary>The letter whose decorated capital the text starts with (0: none).</summary>
        byte DropCapLetter();

        /// <summary>The text's first character as a code point (a pack's own capital is looked up by it).</summary>
        int FirstCode();

        /// <summary>
        /// Draws the text's first letter at twice the font's pixels in a square of the decorated capitals' colours when it is a capital
        /// with no picture of its own (the Unicode path; the game's bytes never: false).
        /// </summary>
        bool DrawPlainCapital(Canvas canvas, int x, int y, Func<byte, Content.Formats.Graphics.IndexedImage?> dropCap);

        /// <summary>The width of text[from .. from+count) as it is, control codes included (the indent's measure).</summary>
        int MeasureRaw(int from, int count);

        /// <summary>The width of the visible characters of text[from .. from+count).</summary>
        int MeasureLine(int from, int count);

        /// <summary>Draws the visible characters of text[from .. from+count).</summary>
        void DrawLine(Canvas canvas, int x, int y, int from, int count, byte color, TextMode mode);
    }

    // the game's bytes, measured and drawn by the byte path's calls, as the loop always made them
    private readonly struct ByteText(byte[] text, TextPainter painter) : ITextSource
    {
        public int Length => text.Length;

        public int At(int i) => i >= 0 && i < text.Length ? text[i] : 0;

        public int Advance(int code) => painter.Advance((byte)code);

        public byte DropCapLetter() => (byte)At(0);

        public int FirstCode() => text.Length > 0 ? Darklands.Core.TextCodes.OfByte(text[0]) : 0;

        public bool DrawPlainCapital(Canvas canvas, int x, int y, Func<byte, Content.Formats.Graphics.IndexedImage?> dropCap) => false;

        public int MeasureRaw(int from, int count) => painter.Measure(Raw(text, from, count));

        public int MeasureLine(int from, int count) => painter.Measure(Printable(text, from, count));

        public void DrawLine(Canvas canvas, int x, int y, int from, int count, byte color, TextMode mode) =>
            painter.Draw(canvas, x, y, Printable(text, from, count), color, mode);
    }

    // codes (the Unicode path): the same parts, measured and drawn by codes
    private readonly struct CodeText(int[] text, TextPainter painter) : ITextSource
    {
        public int Length => text.Length;

        public int At(int i) => i >= 0 && i < text.Length ? text[i] : 0;

        public int Advance(int code) => painter.AdvanceCode(code);

        // a letter outside A-Z takes its Latin capital's picture (É: E; В: B; Α: A), else none (the game has pictures for A-Z only)
        public byte DropCapLetter() => Fonts.PixelFontBuilder.DropCapOf(At(0));

        public int FirstCode() => At(0);

        // Not in the original: the 1.1 translations' first capitals outside the game's pictures
        public bool DrawPlainCapital(Canvas canvas, int x, int y, Func<byte, Content.Formats.Graphics.IndexedImage?> dropCap)
        {
            var code = At(0);
            if (DropCapLetter() != 0 || code is < 0x80 or > 0xFFFF || !char.IsUpper((char)code) || !painter.CodeFont.Has(code)
                || PlainCapitalColours(dropCap) is not var (edge, field, ink))
            {
                return false;
            }
            // the letter's pixels, and where its ink is
            var scratch = new Canvas(new Darklands.Platform.Screen());
            var advance = painter.DrawCodes(scratch, 0, 0, [code], 1);
            var (minX, minY, maxX, maxY) = (int.MaxValue, int.MaxValue, -1, -1);
            for (var py = 0; py < painter.LineHeight + 4; py++)
            {
                for (var px = 0; px < advance + 2; px++)
                {
                    if (scratch[px, py] != 0)
                    {
                        (minX, minY, maxX, maxY) = (Math.Min(minX, px), Math.Min(minY, py), Math.Max(maxX, px), Math.Max(maxY, py));
                    }
                }
            }
            if (maxX < 0)
            {
                return false;
            }
            const int Square = DropCapSize - 1;
            canvas.Fill(x, y, Square, Square, edge);
            canvas.Fill(x + 1, y + 1, Square - 2, Square - 2, field);
            var (w, h) = (maxX - minX + 1, maxY - minY + 1);
            var (left, top) = (x + (Square - 2 * w) / 2, y + (Square - 2 * h) / 2);
            for (var py = minY; py <= maxY; py++)
            {
                for (var px = minX; px <= maxX; px++)
                {
                    if (scratch[px, py] != 0)
                    {
                        canvas.Fill(left + 2 * (px - minX), top + 2 * (py - minY), 2, 2, ink);
                    }
                }
            }
            return true;
        }

        public int MeasureRaw(int from, int count) =>
            from >= 0 && from < text.Length && count > 0 ? painter.MeasureCodes(text.AsSpan(from, Math.Min(count, text.Length - from))) : 0;

        public int MeasureLine(int from, int count) => painter.MeasureCodes(PrintableCodes(text, from, count));

        public void DrawLine(Canvas canvas, int x, int y, int from, int count, byte color, TextMode mode) =>
            painter.DrawCodes(canvas, x, y, PrintableCodes(text, from, count), color, mode);
    }

    // the decorated capitals' colours (their pictures' own): the edge (a corner's colour), the field (the commonest of the rest) and
    // the letter (the next); null when there are no pictures
    private static (byte Edge, byte Field, byte Ink)? PlainCapitalColours(Func<byte, Content.Formats.Graphics.IndexedImage?> dropCap)
    {
        var counts = new int[256];
        byte edge = 0;
        for (var letter = (byte)'A'; letter <= (byte)'Z'; letter++)
        {
            if (dropCap(letter) is not { } picture)
            {
                return null;
            }
            edge = picture.Pixels[0];
            foreach (var pixel in picture.Pixels)
            {
                counts[pixel]++;
            }
        }
        var order = Enumerable.Range(0, 256).Where(i => i != 0 && i != edge && counts[i] > 0).OrderByDescending(i => counts[i]).ToList();
        return order.Count < 2 ? null : (edge, (byte)order[0], (byte)order[1]);
    }

    private static int[] PrintableCodes(int[] text, int from, int count)
    {
        var result = new List<int>(Math.Max(0, count));
        for (var i = 0; i < count && from + i < text.Length; i++)
        {
            if (!IsControl(text[from + i]))
            {
                result.Add(text[from + i]);
            }
        }
        return [.. result];
    }

    /// <summary>The bytes text[from .. from+count) as they are, control codes included.</summary>
    private static byte[] Raw(byte[] text, int from, int count) =>
        from >= 0 && from < text.Length && count > 0 ? text.AsSpan(from, Math.Min(count, text.Length - from)).ToArray() : [];

    /// <summary>The visible characters of text[from .. from+count), control codes removed.</summary>
    private static byte[] Printable(byte[] text, int from, int count)
    {
        var result = new List<byte>(Math.Max(0, count));
        for (var i = 0; i < count && from + i < text.Length; i++)
        {
            var c = text[from + i];
            if (!IsControl(c))
            {
                result.Add(c);
            }
        }
        return [.. result];
    }
}

/// <summary>Horizontal alignment of wrapped text lines (the original's DS:01BC).</summary>
public enum TextAlignment
{
    Left = 0,
    Center = 1,
    Right = 2,
}
