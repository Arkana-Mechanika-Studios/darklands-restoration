using Darklands.Platform;

namespace Darklands.Rendering;

/// <summary>
/// The travel map drawn again at the window's resolution from the screen's <see cref="MapLayer"/>, when a picture pack replaces any
/// of the map's icons: every picture in the map drawing's order (row by row, the party between the rows the original draws it
/// between), each replacement with its own outline (its alpha) and the icons the pack does not replace in their own pixels, so
/// that a later row covers an earlier one as in 1992 whatever the pictures' shapes.
/// </summary>
/// <remarks>
/// <para>The 320x200 frame is not changed: the renderer's overlay leaves the frame's map pixels (those the map's icons and its
/// background own, <see cref="MapIcons.IsMapOwner"/>) to this layer and still shows everything else drawn over the map (a
/// message box, the coordinates, the pointer) on top.</para>
/// <para>Seasons: with season files, an icon's picture is the first of <see cref="MapSeasons.Candidates"/> the pack has; with a pack
/// whose seasons follow the palette (<see cref="MapLayer.OwnPalette"/>), the base picture goes through the colour fit of the
/// season's palette change, as any picture whose own colours are known. A picture is otherwise never recoloured.</para>
/// <para>Only what changed is painted again: when the pictures and the palette are the frame's before but for a few (the party
/// moving), the rectangles of those few.</para>
/// New code (replacement graphics, not part of the game; MAPTILES-Q2). Deterministic.
/// </remarks>
internal sealed class MapLayerPainter(HdPack pack)
{
    /// <summary>The largest scale the layer is painted at (the map's area at 8x is 2080x1472).</summary>
    private const int MaxScale = 8;

    private readonly Dictionary<(int Owner, string? Season), RgbaImage?> _pictures = [];
    private readonly Dictionary<int, PaletteEffect?> _effects = [];
    private RgbaImage? _texture;
    private int _scale;
    private MapLayer? _last;
    private uint[]? _lastPalette;

    /// <summary>
    /// The layer's draw item for the screen (over the map's area of <paramref name="output"/>); null when the screen has no map layer
    /// or the pack replaces none of its pictures (the frame then shows the map as it is).
    /// </summary>
    public DrawItem? Item(Screen screen, DisplayRectangle output)
    {
        if (screen.MapLayer is not { } layer || !layer.Items.Any(item => Picture(item.Owner, layer.Season) is not null))
        {
            _last = null;
            return null;
        }
        var (areaX, areaY, areaWidth, areaHeight) = MapLayer.Area;
        var scale = Math.Clamp(Math.Max((output.Width + Screen.Width - 1) / Screen.Width, (output.Height + Screen.Height - 1) / Screen.Height), 1, MaxScale);
        var paletteSame = _lastPalette is not null && _lastPalette.AsSpan().SequenceEqual(screen.Palette);
        if (_texture is null || scale != _scale || _last is null || !paletteSame || layer.Background != _last.Background
            || layer.Season != _last.Season || !SamePalette(layer.OwnPalette, _last.OwnPalette))
        {
            _texture = new RgbaImage(areaWidth * scale, areaHeight * scale);
            _scale = scale;
            _effects.Clear();
            Paint(layer, screen.Palette, (areaX, areaY, areaWidth, areaHeight));
            _texture.Changed();
        }
        else if (Changed(_last, layer) is { } dirty)
        {
            Paint(layer, screen.Palette, dirty);
            _texture.Changed((dirty.X - areaX) * scale, (dirty.Y - areaY) * scale, dirty.Width * scale, dirty.Height * scale);
        }
        _last = layer;
        _lastPalette = (uint[])screen.Palette.Clone();
        var left = HdRenderer.Edge(areaX, output.X, output.Width, Screen.Width);
        var top = HdRenderer.Edge(areaY, output.Y, output.Height, Screen.Height);
        var destination = new DisplayRectangle(left, top, HdRenderer.Edge(areaX + areaWidth, output.X, output.Width, Screen.Width) - left,
            HdRenderer.Edge(areaY + areaHeight, output.Y, output.Height, Screen.Height) - top);
        return new DrawItem(_texture, destination, DrawFilter.Linear, null);
    }

    private static bool SamePalette(uint[]? a, uint[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);

    /// <summary>
    /// The frame rectangle (clipped to the map's area) holding every picture that is in one layer and not the other, null when the two
    /// draw the same pictures in the same places (their order changes only with the party, which is then among them).
    /// </summary>
    private static (int X, int Y, int Width, int Height)? Changed(MapLayer before, MapLayer now)
    {
        var count = new Dictionary<MapLayerItem, int>();
        foreach (var item in before.Items)
        {
            count[item] = count.GetValueOrDefault(item) + 1;
        }
        foreach (var item in now.Items)
        {
            count[item] = count.GetValueOrDefault(item) - 1;
        }
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        foreach (var (item, n) in count)
        {
            if (n != 0)
            {
                (left, top) = (Math.Min(left, item.X), Math.Min(top, item.Y));
                (right, bottom) = (Math.Max(right, item.X + item.Width), Math.Max(bottom, item.Y + item.Height));
            }
        }
        var (areaX, areaY, areaWidth, areaHeight) = MapLayer.Area;
        (left, top) = (Math.Max(left, areaX), Math.Max(top, areaY));
        (right, bottom) = (Math.Min(right, areaX + areaWidth), Math.Min(bottom, areaY + areaHeight));
        return right > left && bottom > top ? (left, top, right - left, bottom - top) : null;
    }

    /// <summary>Paints the frame rectangle <paramref name="dirty"/> of the layer: the background, then every picture over it in order.</summary>
    private void Paint(MapLayer layer, uint[] palette, (int X, int Y, int Width, int Height) dirty)
    {
        var texture = _texture!;
        var scale = _scale;
        var (areaX, areaY, _, _) = MapLayer.Area;
        // the dirty rectangle in texture pixels
        var (x0, y0) = ((dirty.X - areaX) * scale, (dirty.Y - areaY) * scale);
        var (x1, y1) = (x0 + dirty.Width * scale, y0 + dirty.Height * scale);
        var background = palette[layer.Background] | 0xFF000000u;
        for (var y = y0; y < y1; y++)
        {
            Array.Fill(texture.Argb, background, y * texture.Width + x0, x1 - x0);
        }
        foreach (var item in layer.Items)
        {
            if (item.X >= dirty.X + dirty.Width || item.Y >= dirty.Y + dirty.Height || item.X + item.Width <= dirty.X || item.Y + item.Height <= dirty.Y)
            {
                continue;
            }
            // the item's rectangle in texture pixels, and the part of it inside the dirty rectangle
            var (left, top) = ((item.X - areaX) * scale, (item.Y - areaY) * scale);
            var (width, height) = (item.Width * scale, item.Height * scale);
            var (from, to) = (Math.Max(x0, left), Math.Min(x1, left + width));
            var (first, last) = (Math.Max(y0, top), Math.Min(y1, top + height));
            if (Picture(item.Owner, layer.Season) is { } picture)
            {
                var effect = layer.OwnPalette is { } own ? Effect(item.Owner, own, palette) : null;
                var pixels = ScreenOwners.PixelsOf(item.Owner);
                for (var y = first; y < last; y++)
                {
                    var v = (int)((long)(y - top) * picture.Height / height);
                    for (var x = from; x < to; x++)
                    {
                        var u = (int)((long)(x - left) * picture.Width / width);
                        var argb = picture.Argb[v * picture.Width + u];
                        if (effect is not null && pixels is { } p && argb >>> 24 != 0)
                        {
                            // the asset pixel under this texture pixel, whose palette change the replacement follows
                            var texel = (int)((long)(y - top) * p.Height / height) * p.Width + (int)((long)(x - left) * p.Width / width);
                            argb = effect.Apply(texel, argb);
                        }
                        Blend(texture.Argb, y * texture.Width + x, argb);
                    }
                }
            }
            else if (ScreenOwners.PixelsOf(item.Owner) is { } own)
            {
                // an icon the pack does not replace: its own pixels (colour 0 transparent) in the palette of the moment
                for (var y = first; y < last; y++)
                {
                    var v = (int)((long)(y - top) * own.Height / height);
                    for (var x = from; x < to; x++)
                    {
                        var index = own.Pixels[v * own.Width + (int)((long)(x - left) * own.Width / width)];
                        if (index != 0)
                        {
                            texture.Argb[y * texture.Width + x] = palette[index] | 0xFF000000u;
                        }
                    }
                }
            }
        }
    }

    /// <summary>A picture pixel over the texture by its alpha.</summary>
    private static void Blend(uint[] target, int at, uint argb)
    {
        var alpha = argb >>> 24;
        if (alpha == 0xFF)
        {
            target[at] = argb;
        }
        else if (alpha != 0)
        {
            var under = target[at];
            uint Mix(int shift) => (((argb >> shift) & 0xFF) * alpha + ((under >> shift) & 0xFF) * (255 - alpha) + 127) / 255 << shift;
            target[at] = 0xFF000000u | Mix(16) | Mix(8) | Mix(0);
        }
    }

    /// <summary>The pack's picture of an icon for the season step (step, season, base: <see cref="MapSeasons.Candidates"/>); null for none.</summary>
    public RgbaImage? Picture(int owner, string? season)
    {
        if (!_pictures.TryGetValue((owner, season), out var picture))
        {
            picture = ScreenOwners.NameOf(owner) is { } name && name != MapIcons.Background
                ? MapSeasons.Candidates(name, season).Select(pack.Find).FirstOrDefault(found => found is { Width: > 0, Height: > 0 })
                : null;
            _pictures[(owner, season)] = picture;
        }
        return picture;
    }

    /// <summary>
    /// The colour fit of an icon's palette change (a pack whose seasons follow the palette): its own pixels in the map's own colours
    /// against the colours of the moment, fitted to lines as the renderer does for any picture whose own colours are known.
    /// </summary>
    private PaletteEffect? Effect(int owner, uint[] own, uint[] shown)
    {
        if (_effects.TryGetValue(owner, out var known))
        {
            return known;
        }
        PaletteEffect? effect = null;
        if (ScreenOwners.PixelsOf(owner) is { } asset)
        {
            var counts = new SortedDictionary<ulong, int>();
            foreach (var index in asset.Pixels)
            {
                if (index != 0 && ((own[index] ^ shown[index]) & 0xFFFFFF) != 0)
                {
                    var pair = (ulong)(own[index] | 0xFF000000u) << 32 | (shown[index] | 0xFF000000u);
                    counts[pair] = counts.GetValueOrDefault(pair) + 1;
                }
            }
            if (counts.Count > 0)
            {
                var lines = ColorLines.Fit([.. counts.Select(p => (((uint)(p.Key >> 32), (uint)p.Key), p.Value))], asset.Pixels.Length);
                var lineOf = new int[asset.Pixels.Length];
                for (var t = 0; t < lineOf.Length; t++)
                {
                    var index = asset.Pixels[t];
                    lineOf[t] = ((own[index] ^ shown[index]) & 0xFFFFFF) != 0
                        ? lines.LineOf(own[index] | 0xFF000000u, shown[index] | 0xFF000000u)
                        : lines.Unchanged;
                }
                effect = new PaletteEffect(lines, lineOf);
            }
        }
        _effects[owner] = effect;
        return effect;
    }
}
