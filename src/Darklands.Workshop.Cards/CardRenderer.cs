using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;

namespace Darklands.Workshop.Cards;

/// <summary>An image as ARGB, row by row.</summary>
public sealed record ArgbImage(int Width, int Height, uint[] Pixels);

/// <summary>
/// Draws a card as the game's card screen draws it, from the player's own files: its picture, the card window's frame, and a text
/// block laid out by the game's own card text layout in the card font with its decorated capital, the option lines shown. The
/// party column left of the window is left out; the text's variables ($PlaceName ...) stay as written.
/// </summary>
public sealed class CardRenderer(GameFiles files)
{
    private readonly GameAssets _assets = new(files);
    private TextPainter? _painter;
    private readonly Dictionary<string, ArgbImage?> _thumbs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The card window's width (the screen right of the party column).</summary>
    public const int Width = Screen.Width - CardScreen.WindowX;

    public const int Height = Screen.Height;

    public bool HasPicture(string picture) => picture.Length > 0 && _assets.PictureExists(picture);

    /// <summary>A day job's name (the job-name table of the player's DARKLAND.EXE), or "job n" when it cannot be read.</summary>
    public string JobName(int entry)
    {
        try
        {
            return _assets.Words.Text(Content.Formats.Text.Strings.OriginalWords.JobNames, entry);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentOutOfRangeException or FileNotFoundException)
        {
            return $"job {entry}";
        }
    }

    /// <summary>The card window with <paramref name="picture"/> and block <paramref name="block"/> of <paramref name="file"/> (null: none).</summary>
    public ArgbImage Card(string picture, string file, int? block) =>
        Card(HasPicture(picture) ? _assets.Picture(picture) : null,
            block is not null && file.Length > 0 && _assets.IsGameMessageFile(file) ? _assets.Messages(file) : null, block,
            // the text's colour: white on a picture whose name starts with 'x', else black (card-run, DS:EE59)
            picture.StartsWith('x') ? Palette.White : Palette.Black);

    /// <summary>
    /// The card window as a mod card shows it (docs/MODS.md "Pictures"): <paramref name="picture"/> (the 320x200 picture the game makes
    /// from the mod's file, ModPictures) and block <paramref name="block"/> of the card's own texts, black or, with
    /// <paramref name="lightText"/>, white.
    /// </summary>
    public ArgbImage ModCard(Content.Formats.Graphics.Pic picture, MessageFile? texts, int? block, bool lightText) =>
        Card(picture, texts, block, lightText ? Palette.White : Palette.Black);

    /// <summary>The whole 320x200 screen with a picture alone (the party column's place included), in the game's colours.</summary>
    public ArgbImage Screen320(Content.Formats.Graphics.Pic picture)
    {
        var canvas = StartupCanvas();
        canvas.DrawPicture(picture);
        return Crop(canvas.Screen, 0, 0, Screen.Width, Screen.Height);
    }

    private static Canvas StartupCanvas()
    {
        var canvas = new Canvas(new Screen());
        for (var i = 0; i < Palette.StartupColors.Count; i++)
        {
            canvas.SetColor(i, Palette.StartupColors[i]);
        }
        canvas.SetColor(Palette.Blank, new Content.Formats.Graphics.Rgb24(0x20, 0x1A, 0x14));
        return canvas;
    }

    private ArgbImage Card(Content.Formats.Graphics.Pic? picture, MessageFile? messages, int? block, byte color)
    {
        var canvas = StartupCanvas();
        if (picture is not null)
        {
            canvas.DrawPicture(picture);
        }
        else
        {
            canvas.Fill(0, 0, Screen.Width, Screen.Height, Palette.Blank);
        }
        Frame(canvas);
        if (block is int n && messages is not null && n >= 0 && n < messages.Blocks.Count)
        {
            var b = messages.Blocks[n];
            new CardTextLayout(Painter()).Draw(canvas, b.Text, CardScreen.WindowX + b.X + 5, b.Y + 5, b.Width - 10, new CardTextLayout.Settings
            {
                Conditions = Enumerable.Repeat(true, 32).ToList(),
                Color = color,
                OptionColor = color,
                DropCap = letter => DropCaps.Get(_assets, letter),
            });
        }
        return Crop(canvas.Screen, CardScreen.WindowX, 0, Width, Height);
    }

    /// <summary>The picture alone, scaled down to <paramref name="width"/> (for the graph's nodes); null without the picture.</summary>
    public ArgbImage? Thumbnail(string picture, int width = 80)
    {
        if (_thumbs.TryGetValue(picture, out var known))
        {
            return known;
        }
        ArgbImage? result = null;
        if (HasPicture(picture))
        {
            try
            {
                var canvas = new Canvas(new Screen());
                for (var i = 0; i < Palette.StartupColors.Count; i++)
                {
                    canvas.SetColor(i, Palette.StartupColors[i]);
                }
                canvas.DrawPicture(_assets.Picture(picture));
                var whole = Crop(canvas.Screen, CardScreen.WindowX, 0, Width, Height);
                result = Scale(whole, width, width * Height / Width);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or Content.Formats.Graphics.PicDecodeException)
            {
                result = null;
            }
        }
        _thumbs[picture] = result;
        return result;
    }

    private TextPainter Painter() => _painter ??= new TextPainter(_assets.Font(3));

    private void Frame(Canvas canvas)
    {
        // the four border pictures around the text area (CardScreen.DrawFrame)
        Draw(canvas, "rpbdrtop", CardScreen.WindowX + 7, 0);
        Draw(canvas, "rpbdrrgt", CardScreen.WindowX + 0xFC, 0);
        Draw(canvas, "rpbdrlft", CardScreen.WindowX, 0);
        Draw(canvas, "rpbdrbtm", CardScreen.WindowX + 7, 0xC2);
    }

    private void Draw(Canvas canvas, string picture, int x, int y)
    {
        if (_assets.PictureExists(picture))
        {
            canvas.Draw(_assets.Picture(picture).Image, x, y, transparent: true);
        }
    }

    private static ArgbImage Crop(Screen screen, int left, int top, int width, int height)
    {
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                argb[y * width + x] = 0xFF000000u | screen.Palette[screen.Pixels[(top + y) * Screen.Width + left + x]];
            }
        }
        return new ArgbImage(width, height, argb);
    }

    // a box filter: each output pixel the mean of the pixels it covers
    private static ArgbImage Scale(ArgbImage image, int width, int height)
    {
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            var y0 = y * image.Height / height;
            var y1 = Math.Max(y0 + 1, (y + 1) * image.Height / height);
            for (var x = 0; x < width; x++)
            {
                var x0 = x * image.Width / width;
                var x1 = Math.Max(x0 + 1, (x + 1) * image.Width / width);
                long r = 0, g = 0, b = 0, n = 0;
                for (var yy = y0; yy < y1; yy++)
                {
                    for (var xx = x0; xx < x1; xx++)
                    {
                        var p = image.Pixels[yy * image.Width + xx];
                        r += (p >> 16) & 0xFF;
                        g += (p >> 8) & 0xFF;
                        b += p & 0xFF;
                        n++;
                    }
                }
                argb[y * width + x] = 0xFF000000u | (uint)(r / n) << 16 | (uint)(g / n) << 8 | (uint)(b / n);
            }
        }
        return new ArgbImage(width, height, argb);
    }
}
