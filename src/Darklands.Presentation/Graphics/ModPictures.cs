using System.Buffers.Binary;
using Darklands.Content.Formats.Graphics;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation.Graphics;

/// <summary>
/// The played mods' own card pictures (docs/MODS.md "Pictures"): for each <c>mod:&lt;id&gt;/&lt;file&gt;.png</c> a card names, the
/// 320x200 picture the game draws (made by <see cref="PictureReducer"/>, or the mod's hand-made one), read when first shown and
/// kept. A file that is missing, too large or cannot be read is told once, and the card shows its fallback instead.
/// </summary>
/// <remarks>
/// The large picture itself is not drawn here: the window lays it over this one, as it lays a picture pack's (the hosts' picture
/// layer, Darklands.Rendering). The frame the game makes, which the replay checks, holds only the 320x200 picture.
/// New code (a mod's own picture, no original).
/// </remarks>
public sealed class ModPictures
{
    /// <summary>The largest picture: 8 times the screen's 320x200 per side (mod spec D10; 4096 pixels is the other limit, never reached here).</summary>
    public const int MaxWidth = 8 * PictureReducer.Width, MaxHeight = 8 * PictureReducer.Height;

    /// <summary>
    /// How the program reads a PNG (width, height, ARGB a pixel): set by the hosts (the PNG reader is theirs), as for a pack's
    /// capitals; null: a mod's pictures cannot be read and their cards show their fallbacks.
    /// </summary>
    public static Func<string, (int Width, int Height, uint[] Argb)>? ReadImage { get; set; }

    /// <summary>
    /// The game's card picture whose palette gives a mod picture the colours every card picture shares (entries 0x10 to 0x1F and
    /// 0x80 to 0x9F: the card's frame, the drop capitals, the party's column): picture 4, a city gate.
    /// </summary>
    public const string SharedColorsPicture = "aproch1";

    private readonly IReadOnlyDictionary<string, ModPicture> _pictures;
    private readonly Action<string>? _log;
    private readonly Func<Palette256?>? _sharedColors;
    private readonly Dictionary<string, Pic?> _made = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="pictures">The played mods' pictures, by name.</param>
    /// <param name="log">Where a picture that cannot be shown is told.</param>
    /// <param name="sharedColors">The palette of a game card picture (<see cref="SharedColorsPicture"/>), read when a picture is
    /// first made; null or giving null: the VGA's colours there (a test without the game).</param>
    public ModPictures(IReadOnlyDictionary<string, ModPicture> pictures, Action<string>? log = null, Func<Palette256?>? sharedColors = null)
    {
        _pictures = pictures;
        _log = log;
        _sharedColors = sharedColors;
    }

    /// <summary>No mod pictures (the game without mods).</summary>
    public static ModPictures None { get; } = new(new Dictionary<string, ModPicture>());

    /// <summary>The pictures the played mods name, by name.</summary>
    public IReadOnlyDictionary<string, ModPicture> All => _pictures;

    /// <summary>The mod's entry for a picture name, null when no played mod names it.</summary>
    public ModPicture? Find(string name) => _pictures.GetValueOrDefault(name);

    /// <summary>
    /// The 320x200 picture to draw for a mod picture name, or null when it cannot be shown (the card then shows the entry's fallback).
    /// The first time, the file is read and checked; a problem is told once.
    /// </summary>
    public Pic? Picture(string name)
    {
        if (_made.TryGetValue(name, out var made))
        {
            return made;
        }
        if (Find(name) is not { } entry)
        {
            _log?.Invoke($"mod picture {name}: no played mod names it; the card shows no picture");
        }
        else if ((made = Make(entry, out var problem)) is null)
        {
            _log?.Invoke($"mod picture {entry.Name}: {problem}; the card shows {(entry.Fallback.Length > 0 ? "the game's picture " + entry.Fallback : "no picture")}");
        }
        _made[name] = made;
        return made;
    }

    /// <summary>The picture of an entry, or null with the reason.</summary>
    private Pic? Make(ModPicture entry, out string? problem)
    {
        if (Check(entry.Path, out problem) is null || ReadImage is not { } read)
        {
            problem ??= "this program has no PNG reader";
            return null;
        }
        try
        {
            // the hand-made version when it is usable: exactly the screen's size (its colours are taken to the palette, nothing is
            //   shrunk); otherwise, said in the log, the one the game makes from the large picture
            var source = entry.Path;
            if (entry.SmallPath is { } small)
            {
                var smallSize = Check(small, out var smallProblem);
                if (smallSize == (PictureReducer.Width, PictureReducer.Height))
                {
                    source = small;
                }
                else
                {
                    _log?.Invoke($"mod picture {entry.Name}: its smallPicture cannot be used ({smallProblem ?? $"it is {smallSize!.Value.Width}x{smallSize.Value.Height}, not 320x200"}); the game makes the small picture itself");
                }
            }
            var (width, height, argb) = read(source);
            return ToPic(entry.Name, PictureReducer.Reduce(width, height, argb), _sharedColors?.Invoke());
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            problem = e.Message;
            return null;
        }
    }

    /// <summary>
    /// A picture file's size from its header, when it can be used: there, a PNG, not interlaced, at most
    /// <see cref="MaxWidth"/> x <see cref="MaxHeight"/>. Reads only the first bytes, so a huge file is refused before it is decoded.
    /// </summary>
    public static (int Width, int Height)? Check(string path, out string? problem)
    {
        problem = null;
        if (!File.Exists(path))
        {
            problem = "the file is not there";
            return null;
        }
        var header = new byte[33];
        try
        {
            using var file = File.OpenRead(path);
            if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
            {
                problem = "the file is not a PNG picture";
                return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem = e.Message;
            return null;
        }
        // the signature, then the IHDR chunk: width, height, depth, colour type, compression, filter, interlace
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!header.AsSpan(0, 8).SequenceEqual(signature) || header[12] != 'I' || header[13] != 'H' || header[14] != 'D' || header[15] != 'R')
        {
            problem = "the file is not a PNG picture";
            return null;
        }
        var width = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16));
        var height = BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20));
        if (header[28] != 0)
        {
            problem = "the PNG is interlaced; save it without interlacing";
            return null;
        }
        if (width <= 0 || height <= 0 || width > MaxWidth || height > MaxHeight)
        {
            problem = $"the picture is {width}x{height}; the most is {MaxWidth}x{MaxHeight} (8 times 320x200)";
            return null;
        }
        return (width, height);
    }

    /// <summary>
    /// A reduced picture as the game's card pictures are: its pixels and a palette chunk for entries 16 to 255 laid out as theirs
    /// (<see cref="PictureReducer"/>): its colours at 0xA0 to 0xFF and again at 0x20 to 0x7F, the rest (0x10 to 0x1F, 0x80 to 0x9F)
    /// from <paramref name="sharedColors"/>, a game card picture's palette (null: the VGA's colours there).
    /// </summary>
    public static Pic ToPic(string name, ReducedPicture reduced, Palette256? sharedColors = null)
    {
        var entries = new Rgb24?[Palette256.ColorCount];
        for (var e = PictureReducer.FirstOwnEntry; e < Palette256.ColorCount; e++)
        {
            entries[e] = (sharedColors ?? Palette256.DefaultVga)[e];
        }
        for (var i = 0; i < PictureReducer.ColorCount; i++)
        {
            // the 6-bit levels widened as the game's palettes are (PicDecoder: value << 2 | value >> 4)
            static byte Widen(byte v) => (byte)(v << 2 | v >> 4);
            var colour = new Rgb24(Widen(reduced.Colors[3 * i]), Widen(reduced.Colors[3 * i + 1]), Widen(reduced.Colors[3 * i + 2]));
            entries[PictureReducer.Entry(i)] = colour;
            entries[PictureReducer.Entry(i) - PictureReducer.CopyOffset] = colour;
        }
        var chunk = new PicPaletteChunk(0, 0, PictureReducer.FirstOwnEntry, 255, entries);
        var palette = new Palette256(Enumerable.Range(0, Palette256.ColorCount).Select(i => entries[i] ?? Palette256.DefaultVga[i]));
        var image = new IndexedImage(PictureReducer.Width, PictureReducer.Height, reduced.Pixels, name);
        var imageChunk = new PicImageChunk(0, 0, PictureReducer.Width, PictureReducer.Height, 0, 0, 0, reduced.Pixels.Length);
        return new Pic(name, image, palette, [chunk], chunk, imageChunk);
    }
}
