namespace Darklands.Presentation.Graphics;

/// <summary>
/// A picture made from a mod's PNG for the game's 320x200 screen (docs/MODS.md "Pictures"): its pixels, each one of the picture's
/// palette entries (<see cref="PictureReducer.Entry"/>), and the colours of those entries as the VGA's 6-bit levels (0 to 63).
/// </summary>
/// <param name="Pixels">320x200 palette entries, row by row (every one from 0xA0 to 0xFF).</param>
/// <param name="Colors">The 6-bit red, green and blue of the picture's <see cref="PictureReducer.ColorCount"/> colours, three bytes
/// each, colour n being palette entry <see cref="PictureReducer.Entry"/>(n) (unused colours black).</param>
public sealed record ReducedPicture(byte[] Pixels, byte[] Colors);

/// <summary>
/// Makes the 320x200 picture in the game's palette from a mod's picture of any size (the "game makes it" choice of the 1.3 graphics
/// discussion): the frame the game draws, fades and greys as it does its own pictures, and the one the replay, plain-game screenshots
/// and problem reports see.
/// </summary>
/// <remarks>
/// <para>The steps, all in whole numbers so that every machine makes the same picture from the same file:</para>
/// <list type="number">
/// <item>Transparent pixels are laid over black.</item>
/// <item>The picture is shrunk (or stretched) to 320x200: each new pixel is the average of the picture's pixels under it (a box
/// filter), whatever the proportions, as a picture pack's replacement is stretched over its rectangle.</item>
/// <item>Each colour is taken to the VGA's 6-bit levels, the only colours the game's screen can show.</item>
/// <item>With at most 96 colours left they are the palette as they are; with more, 96 are chosen by median cut (the box of
/// colours with the widest range is split at its median, until there are 96 boxes; each box gives its average colour).</item>
/// <item>Each pixel takes the nearest palette colour. There is no dithering (the user's choice of 2026-12-11): the picture stays
/// clean and steady when the game fades it.</item>
/// </list>
/// <para>The palette is laid out as the game's card pictures lay theirs (320 of its 339, checked against the game's files on
/// 2026-12-11, and 98% of their pixels): the picture's 96 colours are entries 0xA0 to 0xFF, repeated in 0x20 to 0x7F; the card's
/// option lines are drawn by xor with 0x80, so they stay invisible over the picture until the fade greys 0x20 to 0x7F and they
/// stand out. Entries 0 to 0x1F and 0x80 to 0x9F hold what every card picture shares (the text, the card's frame, the drop
/// capitals, the party's column): <see cref="ModPictures.ToPic"/> takes them from one of the game's card pictures. So the card
/// around a mod's picture looks, fades and offers its options as the game's own.</para>
/// New code (a mod's own picture, no original).
/// </remarks>
public static class PictureReducer
{
    /// <summary>The picture's size on the game's screen.</summary>
    public const int Width = 320, Height = 200;

    /// <summary>The first palette entry a card picture sets (its palette chunk covers 16 to 255; 0 to 15 stay the VGA's).</summary>
    public const int FirstOwnEntry = 16;

    /// <summary>The first palette entry of the picture's colours: entries 0xA0 to 0xFF, as the game's card pictures draw.</summary>
    public const int FirstColor = 0xA0;

    /// <summary>How many colours the picture may use (entries <see cref="FirstColor"/> to 255).</summary>
    public const int ColorCount = 256 - FirstColor;

    /// <summary>
    /// The distance of the copy of the picture's colours: entries 0x20 to 0x7F repeat 0xA0 to 0xFF, as in the game's card pictures,
    /// so that the card's option lines (drawn by xor with 0x80) are invisible until the picture fades.
    /// </summary>
    public const int CopyOffset = 0x80;

    /// <summary>The palette entry of the picture's colour <paramref name="color"/> (0 to <see cref="ColorCount"/> - 1).</summary>
    public static int Entry(int color) => FirstColor + color;

    /// <summary>The picture's colour of a palette entry, or -1 for an entry the picture's pixels do not use.</summary>
    public static int ColorOf(int entry) => entry is >= FirstColor and <= 255 ? entry - FirstColor : -1;

    /// <summary>
    /// The 320x200 picture of an image of any size (<paramref name="argb"/>: alpha, red, green, blue a pixel, row by row). An image
    /// of exactly 320x200 (a hand-made version) keeps its pixels; only its colours are taken to the palette.
    /// </summary>
    public static ReducedPicture Reduce(int width, int height, uint[] argb)
    {
        ArgumentNullException.ThrowIfNull(argb);
        if (width <= 0 || height <= 0 || argb.Length < width * height)
        {
            throw new ArgumentException("the image has no pixels or fewer than its size says", nameof(argb));
        }
        var colors = Shrink(width, height, argb);
        var (palette, index) = ChoosePalette(colors);
        var pixels = new byte[Width * Height];
        for (var i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (byte)Entry(index[colors[i]]);
        }
        var bytes = new byte[ColorCount * 3];
        for (var i = 0; i < palette.Count; i++)
        {
            (bytes[3 * i], bytes[3 * i + 1], bytes[3 * i + 2]) = Channels(palette[i]);
        }
        return new ReducedPicture(pixels, bytes);
    }

    /// <summary>A 6-bit colour as one number: red, green and blue, 6 bits each.</summary>
    private static int Pack(int r, int g, int b) => r << 12 | g << 6 | b;

    private static (byte R, byte G, byte B) Channels(int color) => ((byte)(color >> 12), (byte)((color >> 6) & 63), (byte)(color & 63));

    /// <summary>An 8-bit channel (0 to 255) on the nearest 6-bit level (0 to 63).</summary>
    private static int SixBit(long value) => (int)((value * 63 + 127) / 255);

    /// <summary>The 320x200 pixels as 6-bit colours: each the average of the source pixels it covers, laid over black.</summary>
    private static int[] Shrink(int width, int height, uint[] argb)
    {
        var colors = new int[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            // the source rows under this row: at least one (a smaller picture is stretched)
            var top = y * height / Height;
            var bottom = Math.Max(top + 1, (y + 1) * height / Height);
            for (var x = 0; x < Width; x++)
            {
                var left = x * width / Width;
                var right = Math.Max(left + 1, (x + 1) * width / Width);
                long r = 0, g = 0, b = 0;
                for (var sy = top; sy < bottom; sy++)
                {
                    for (var sx = left; sx < right; sx++)
                    {
                        var p = argb[sy * width + sx];
                        var a = p >> 24;
                        r += ((p >> 16) & 0xFF) * a;
                        g += ((p >> 8) & 0xFF) * a;
                        b += (p & 0xFF) * a;
                    }
                }
                // the sums are in 255ths (the alpha); divided by the pixel count and 255, rounded
                var count = (long)(bottom - top) * (right - left) * 255;
                colors[y * Width + x] = Pack(SixBit((r + count / 2) / count), SixBit((g + count / 2) / count), SixBit((b + count / 2) / count));
            }
        }
        return colors;
    }

    /// <summary>The palette (at most <see cref="ColorCount"/> colours) and, for each colour of the picture, its entry there.</summary>
    private static (List<int> Palette, Dictionary<int, int> Index) ChoosePalette(int[] pixels)
    {
        // the picture's colours with how many pixels have each, in colour order (the same order on every machine)
        var counts = new SortedDictionary<int, int>();
        foreach (var color in pixels)
        {
            counts[color] = counts.GetValueOrDefault(color) + 1;
        }
        var palette = counts.Count <= ColorCount ? counts.Keys.ToList() : MedianCut(counts.Select(c => (c.Key, c.Value)).ToList());
        var index = new Dictionary<int, int>(counts.Count);
        foreach (var color in counts.Keys)
        {
            index[color] = Nearest(palette, color);
        }
        return (palette, index);
    }

    /// <summary>The entry of the nearest palette colour (the first of equals).</summary>
    private static int Nearest(List<int> palette, int color)
    {
        var (r, g, b) = Channels(color);
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var i = 0; i < palette.Count; i++)
        {
            var (pr, pg, pb) = Channels(palette[i]);
            var distance = (r - pr) * (r - pr) + (g - pg) * (g - pg) + (b - pb) * (b - pb);
            if (distance < bestDistance)
            {
                (best, bestDistance) = (i, distance);
            }
        }
        return best;
    }

    /// <summary>Median cut: <see cref="ColorCount"/> colours for many (each colour with its pixel count).</summary>
    private static List<int> MedianCut(List<(int Color, int Count)> colors)
    {
        var boxes = new List<List<(int Color, int Count)>> { colors };
        while (boxes.Count < ColorCount)
        {
            // the box with the widest range of one channel (then the most pixels, then the first) is split next
            var widest = -1;
            var (widestRange, widestPixels, widestChannel) = (0, 0L, 0);
            for (var i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Count < 2)
                {
                    continue;
                }
                var (range, channel) = Widest(boxes[i]);
                var pixels = boxes[i].Sum(c => (long)c.Count);
                if (range > widestRange || (range == widestRange && pixels > widestPixels))
                {
                    (widest, widestRange, widestPixels, widestChannel) = (i, range, pixels, channel);
                }
            }
            if (widest < 0)
            {
                break;
            }
            // sorted along that channel (then by the whole colour, for a fixed order) and cut where half of its pixels lie on each side
            var box = boxes[widest].OrderBy(c => Channel(c.Color, widestChannel)).ThenBy(c => c.Color).ToList();
            var half = widestPixels / 2;
            var seen = 0L;
            var cut = 1;
            for (var i = 0; i < box.Count - 1; i++)
            {
                seen += box[i].Count;
                cut = i + 1;
                if (seen >= half)
                {
                    break;
                }
            }
            boxes[widest] = box.GetRange(0, cut);
            boxes.Insert(widest + 1, box.GetRange(cut, box.Count - cut));
        }
        return boxes.Select(Average).ToList();
    }

    /// <summary>The channel (0 red, 1 green, 2 blue) of a 6-bit colour.</summary>
    private static int Channel(int color, int channel) => (color >> (12 - 6 * channel)) & 63;

    /// <summary>A box's widest channel and its range (green first among equals: the eye sees it best, then red, then blue).</summary>
    private static (int Range, int Channel) Widest(List<(int Color, int Count)> box)
    {
        var (range, channel) = (-1, 0);
        foreach (var c in new[] { 1, 0, 2 })
        {
            var r = box.Max(x => Channel(x.Color, c)) - box.Min(x => Channel(x.Color, c));
            if (r > range)
            {
                (range, channel) = (r, c);
            }
        }
        return (range, channel);
    }

    /// <summary>A box's colour: the average of its colours by their pixels, rounded.</summary>
    private static int Average(List<(int Color, int Count)> box)
    {
        long total = 0, r = 0, g = 0, b = 0;
        foreach (var (color, count) in box)
        {
            total += count;
            r += (long)Channel(color, 0) * count;
            g += (long)Channel(color, 1) * count;
            b += (long)Channel(color, 2) * count;
        }
        return Pack((int)((r + total / 2) / total), (int)((g + total / 2) / total), (int)((b + total / 2) / total));
    }
}
