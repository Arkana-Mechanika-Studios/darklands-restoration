namespace Darklands.Platform;

/// <summary>
/// The game's 320×200 indexed-colour screen and its 256-colour palette. Presentation draws
/// into it; a host shows it.
/// </summary>
public sealed class Screen
{
    public const int Width = 320;
    public const int Height = 200;

    /// <summary>One palette index per pixel, row by row.</summary>
    public byte[] Pixels { get; } = new byte[Width * Height];

    /// <summary>The 256 colours as 0xAARRGGBB.</summary>
    public uint[] Palette { get; } = new uint[256];

    /// <summary>
    /// Per pixel, the <see cref="ScreenOwners"/> id of the asset that drew it (0: none, or not known).
    /// </summary>
    // Not in the original: a record kept beside the pixels for replacement graphics (an HD backend draws an asset's
    // own texture over the pixels it still owns and keeps the original pixels everywhere else). It never changes Pixels.
    public int[] Owners { get; } = new int[Width * Height];

    /// <summary>
    /// Per owned pixel, which pixel of its asset it shows (<see cref="ScreenTexel"/>): with the asset's size this places
    /// the asset's drawing on the screen. Where <see cref="Owners"/> is 0, the text plane: the <see cref="ScreenTextPlane"/> id of the
    /// text whose letter the pixel is (0: none; kept only while <see cref="ScreenTextPlane.Recording"/>).
    /// </summary>
    // Not in the original, like Owners: the owner names the asset, the texel says where it was drawn (an asset may be
    // drawn several times, clipped, mirrored or partly covered, so its rectangle cannot be told from the owners alone).
    public int[] Texels { get; } = new int[Width * Height];

    /// <summary>
    /// The pixels drawn over everything else (the pointer), each with the <see cref="Texels"/> entry of the letter it covers (an
    /// unowned pixel's before the pointer was drawn; 0: none). A host's text layer keeps a letter the pointer covers whole and leaves
    /// these pixels to the frame, so the pointer stays over a font pack's text. Any later drawing on a pixel takes it out.
    /// </summary>
    // Not in the original, like Owners (the 1.1.4 fix of the pointer under a font pack's text: a Discord report). It never changes Pixels.
    public Dictionary<int, int> OnTop { get; } = [];

    /// <summary>
    /// The travel map's pictures in drawing order while the map is on the screen (null otherwise): a host's high-resolution layer
    /// draws a picture pack's map tiles with their own outlines in that order (<see cref="Platform.MapLayer"/>).
    /// </summary>
    // Not in the original, like Owners (MAPTILES-Q2). It never changes Pixels.
    public MapLayer? MapLayer { get; set; }

    /// <summary>Copies <see cref="Owners"/>, <see cref="Texels"/>, <see cref="OnTop"/> and <see cref="MapLayer"/> to another screen.</summary>
    public void CopyOwnershipTo(Screen other)
    {
        other.MapLayer = MapLayer;
        Owners.CopyTo(other.Owners, 0);
        Texels.CopyTo(other.Texels, 0);
        other.OnTop.Clear();
        foreach (var (at, texel) in OnTop)
        {
            other.OnTop[at] = texel;
        }
    }
}

/// <summary>
/// The entries of <see cref="Screen.Texels"/>: the column and row of the asset's own pixel (before mirroring), and
/// whether the asset was drawn turned over left to right or top to bottom.
/// </summary>
// Not in the original (see Screen.Owners).
public static class ScreenTexel
{
    private const int FlipXBit = 1 << 24;
    private const int FlipYBit = 1 << 25;

    /// <summary>An owned pixel whose place in its asset is not known (a replacement leaves it alone).</summary>
    public const int Unknown = -1;

    /// <summary>Column and row 0..4095 of the asset's pixel.</summary>
    public static int Pack(int column, int row, bool flipX = false, bool flipY = false) =>
        (column & 0xFFF) | (row & 0xFFF) << 12 | (flipX ? FlipXBit : 0) | (flipY ? FlipYBit : 0);

    public static (int Column, int Row, bool FlipX, bool FlipY) Unpack(int texel) =>
        (texel & 0xFFF, texel >> 12 & 0xFFF, (texel & FlipXBit) != 0, (texel & FlipYBit) != 0);
}

/// <summary>
/// The asset names behind <see cref="Screen.Owners"/>: one id per name, interned for the whole program, so the ids
/// mean the same in every screen, saved region and copy of a frame. Id 0 is no owner.
/// </summary>
// Not in the original (see Screen.Owners). Interned rather than per frame: frames are copied (the shown screen, the
// back pages, saved regions) and an id must stay valid in every copy; the table only grows by the number of distinct
// assets drawn, a few thousand at most.
public static class ScreenOwners
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, int> Ids = new(StringComparer.Ordinal);
    private static readonly List<string?> Names = [null];
    private static readonly List<(int Width, int Height)> Sizes = [(0, 0)];
    private static readonly Dictionary<int, (byte[] Pixels, uint[] Palette)> OwnColors = [];

    /// <summary>The id of an asset name; 0 for none.</summary>
    public static int IdOf(string? asset)
    {
        if (asset is null)
        {
            return 0;
        }
        lock (Gate)
        {
            if (!Ids.TryGetValue(asset, out var id))
            {
                id = Names.Count;
                Names.Add(asset);
                Sizes.Add((0, 0));
                Ids[asset] = id;
            }
            return id;
        }
    }

    /// <summary>The id of an asset name, recording the asset's size (the largest given) for <see cref="SizeOf"/>.</summary>
    public static int IdOf(string? asset, int width, int height)
    {
        var id = IdOf(asset);
        if (id != 0)
        {
            lock (Gate)
            {
                var (w, h) = Sizes[id];
                Sizes[id] = (Math.Max(w, width), Math.Max(h, height));
            }
        }
        return id;
    }

    /// <summary>The size of the asset in its own pixels, (0, 0) when none was recorded.</summary>
    public static (int Width, int Height) SizeOf(int id)
    {
        lock (Gate)
        {
            return id > 0 && id < Sizes.Count ? Sizes[id] : (0, 0);
        }
    }

    /// <summary>
    /// Records an asset's own pixels (row by row, its size) and the colours it is meant to be seen in (the palette it was
    /// drawn with): a replacement then follows what the palette does to it since (a fade, a remap).
    /// </summary>
    public static void SetOwnColors(int id, ReadOnlySpan<byte> pixels, uint[] palette)
    {
        if (id == 0)
        {
            return;
        }
        lock (Gate)
        {
            if (OwnColors.TryGetValue(id, out var known) && known.Pixels.AsSpan().SequenceEqual(pixels) && known.Palette.AsSpan().SequenceEqual(palette))
            {
                return;
            }
            OwnColors[id] = (pixels.ToArray(), (uint[])palette.Clone());
        }
    }

    /// <summary>The asset's own pixels and colours (<see cref="SetOwnColors"/>), null when none were recorded.</summary>
    public static (byte[] Pixels, uint[] Palette)? OwnColorsOf(int id)
    {
        lock (Gate)
        {
            return OwnColors.TryGetValue(id, out var known) ? known : null;
        }
    }

    private static readonly Dictionary<int, (int Width, int Height, byte[] Pixels)> OwnPixels = [];

    /// <summary>
    /// Records an asset's own palette indices (row by row, <paramref name="width"/> by <paramref name="height"/>; 0 transparent), for a
    /// host that draws the asset itself (the map layer draws an icon the pack does not replace from them).
    /// </summary>
    public static void SetPixels(int id, int width, int height, ReadOnlySpan<byte> pixels)
    {
        if (id == 0)
        {
            return;
        }
        lock (Gate)
        {
            if (!OwnPixels.TryGetValue(id, out var known) || known.Width < width || known.Height < height)
            {
                OwnPixels[id] = (width, height, pixels.ToArray());
            }
        }
    }

    /// <summary>The asset's own palette indices (<see cref="SetPixels"/>, the largest given), null when none were recorded.</summary>
    public static (int Width, int Height, byte[] Pixels)? PixelsOf(int id)
    {
        lock (Gate)
        {
            return OwnPixels.TryGetValue(id, out var known) ? known : null;
        }
    }

    /// <summary>The asset name of an id; null for 0 or an unknown id.</summary>
    public static string? NameOf(int id)
    {
        lock (Gate)
        {
            return id > 0 && id < Names.Count ? Names[id] : null;
        }
    }
}
