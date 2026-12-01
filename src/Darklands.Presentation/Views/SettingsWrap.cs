using System.Text;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation.Views;

/// <summary>
/// How the settings screen breaks its texts into lines, in the font they are drawn in: at a space or a hyphen, as the game does, and
/// where the translation pack's language also allows it (<see cref="TextPainter.BreakAfter"/>, <see cref="LineBreaks"/>: between two
/// Chinese or Japanese characters, which are written without spaces); a word wider than the line is cut at the line's width.
/// </summary>
// Not in the original: the 1.2 settings screen (its texts are translated, so they must wrap in every language).
public static class SettingsWrap
{
    /// <summary><paramref name="text"/> in lines no wider than <paramref name="width"/> pixels in <paramref name="font"/>; a line feed ends a line.</summary>
    public static IReadOnlyList<string> Lines(TextPainter font, string text, int width)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(text);
        var runes = text.EnumerateRunes().ToList();
        var lines = new List<string>();
        var start = 0;
        while (start < runes.Count)
        {
            var lastBreak = -1;
            var end = start;
            var forced = false;
            for (; end < runes.Count; end++)
            {
                if (runes[end].Value == '\n')
                {
                    forced = true;
                    break;
                }
                if (end > start && font.Measure(Join(runes, start, end + 1).TrimEnd()) > width)
                {
                    break;
                }
                if (CanBreakAfter(runes, end, font))
                {
                    lastBreak = end + 1;
                }
            }
            if (forced)
            {
                lines.Add(Join(runes, start, end).TrimEnd());
                start = end + 1;
                continue;
            }
            if (end == runes.Count)
            {
                lines.Add(Join(runes, start, end).TrimEnd());
                break;
            }
            // the line is full: it ends at the last place it may break, or (a word wider than the line) where it overflows
            var cut = lastBreak > start ? lastBreak : end;
            lines.Add(Join(runes, start, cut).TrimEnd());
            start = cut;
            while (start < runes.Count && runes[start].Value == ' ')
            {
                start++;
            }
        }
        return lines;
    }

    // after a space or a hyphen, or where the language lets a line break between two characters
    private static bool CanBreakAfter(List<Rune> runes, int index, TextPainter font) =>
        runes[index].Value is ' ' or '-'
        || (index + 1 < runes.Count && font.BreakAfter?.Invoke(runes[index].Value, runes[index + 1].Value) == true);

    private static string Join(List<Rune> runes, int from, int to)
    {
        var builder = new StringBuilder();
        for (var i = from; i < to; i++)
        {
            builder.Append(runes[i].ToString());
        }
        return builder.ToString();
    }
}

/// <summary>One line of the confirmation: its words, its font (the question's own for the first paragraph) and its row.</summary>
/// <param name="Text">The words of the line.</param>
/// <param name="Title">The line belongs to the question (the first paragraph), drawn in the page's font and ink unless the box was shrunk.</param>
/// <param name="Y">The row of its top, on the screen.</param>
public sealed record QuestionLine(string Text, bool Title, int Y);

/// <summary>
/// How the settings screen's confirmation box is laid out for a set of texts: the box grows to hold every wrapped line (from the page's
/// top, with the buttons at its foot) up to the page's foot. When the texts are too long even so, the box shrinks by a fixed rule, in
/// this order: the question takes the small font like the rest and the gaps and line spacing close up; then, if some lines still do not
/// fit, the last shown line ends with "..." (the game's font has no ellipsis character) and <see cref="Hidden"/> says how many lines were left out (the screen reports it, the
/// translator's check lists it): a text is never dropped without a word.
/// </summary>
// Not in the original: the 1.2 settings screen.
public sealed record QuestionLayout(int X, int Y, int Width, int Height, IReadOnlyList<QuestionLine> Lines, int Hidden, bool Compact, bool HasButtons)
{
    /// <summary>The box's top: just under the page's title.</summary>
    public const int Top = 22;

    /// <summary>The lowest row the box may reach: just above the Close button (which starts at row 181).</summary>
    public const int Floor = 180;

    private const int PadTop = 6;
    private const int ButtonBand = 22;
    private const int NoButtonBand = 6;
    private const int ButtonHeight = 11;
    private const int ButtonWidth = 80;
    private const int Edge = 12;
    private const int Gap = 3;
    private const string Ellipsis = "...";

    /// <summary>The Yes button's rectangle (empty for a refusal, which has no buttons).</summary>
    public (int X, int Y, int Width, int Height) Yes => (X + Edge, Y + Height - 16, ButtonWidth, ButtonHeight);

    /// <summary>The No button's rectangle.</summary>
    public (int X, int Y, int Width, int Height) No => (X + Width - Edge - ButtonWidth, Y + Height - 16, ButtonWidth, ButtonHeight);

    /// <summary>The widest a wrapped line may be: the box less its margins.</summary>
    public static int TextWidth => SettingsLayout.PageWidth - 32 - 16;

    /// <summary>Lays out <paramref name="paragraphs"/> (the first is the question): the box as small as holds them, shrunk by the rule when they do not fit.</summary>
    /// <param name="title">The font of the question (the page's text font).</param>
    /// <param name="body">The font of the other paragraphs (the page's small font).</param>
    /// <param name="refused">A refusal: no buttons, a smaller foot.</param>
    public static QuestionLayout Of(IReadOnlyList<string> paragraphs, TextPainter title, TextPainter body, bool refused)
    {
        ArgumentNullException.ThrowIfNull(paragraphs);
        var band = refused ? NoButtonBand : ButtonBand;
        var room = Floor - Top - PadTop - band;
        foreach (var compact in new[] { false, true })
        {
            var (lines, used) = Place(paragraphs, title, body, compact, room, out var hidden);
            if (hidden == 0 || compact)
            {
                var height = PadTop + used + band;
                return new QuestionLayout(SettingsLayout.PageX + 16, Top, SettingsLayout.PageWidth - 32, height, lines, hidden, compact, !refused);
            }
        }
        throw new InvalidOperationException("unreachable");
    }

    // the lines of the paragraphs from the box's top down, as many as fit in room pixels (the last one ends with an ellipsis when more were cut)
    private static (List<QuestionLine> Lines, int Used) Place(IReadOnlyList<string> paragraphs, TextPainter title, TextPainter body, bool compact, int room, out int hidden)
    {
        var placed = new List<(string Text, int Paragraph, TextPainter Font)>();
        for (var p = 0; p < paragraphs.Count; p++)
        {
            var font = p == 0 && !compact ? title : body;
            foreach (var line in SettingsWrap.Lines(font, paragraphs[p], TextWidth))
            {
                placed.Add((line, p, font));
            }
        }
        var lines = new List<QuestionLine>();
        var y = Top + PadTop;
        var used = 0;
        var gap = compact ? 1 : Gap;
        hidden = 0;
        for (var i = 0; i < placed.Count; i++)
        {
            var (text, paragraph, font) = placed[i];
            var step = font.LineHeight + (compact ? 0 : 1);
            // a gap after the last line of a paragraph (not after the last paragraph)
            var advance = step + (i + 1 < placed.Count && placed[i + 1].Paragraph != paragraph ? gap : 0);
            if (used + font.LineHeight > room)
            {
                hidden = placed.Count - i;
                if (lines.Count > 0)
                {
                    lines[^1] = lines[^1] with { Text = WithEllipsis(lines[^1].Text, body) };
                }
                break;
            }
            lines.Add(new QuestionLine(text, paragraph == 0 && !compact, y));
            y += advance;
            used += advance;
        }
        return (lines, used);
    }

    private static string WithEllipsis(string text, TextPainter font)
    {
        var shown = text.TrimEnd();
        while (shown.Length > 0 && font.Measure(shown + Ellipsis) > TextWidth)
        {
            shown = shown[..^1];
        }
        return shown + Ellipsis;
    }
}
