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
/// <para>Travel art (a layer's <c>travel-art.json</c>, <see cref="TravelArt"/>; display options <see cref="TravelArtOptions"/>):
/// a terrain picture with a taller companion is drawn from its cell's bottom up, raised by the sidecar's extra rows, in the same
/// place in the order; with a traveller atlas the party's pictures are left out of the order and the figure is drawn once after
/// all of them, its shadow first (<see cref="TravelMotion"/>). The rectangles painted again then include the raised tops and the
/// figure's previous and current extent. Without travel art, or with every option off, the painting is exactly the one above.</para>
/// <para>Terrain layering (<see cref="TravelArtOptions.TerrainLayering"/>, off by default): where a taller picture of the traveller's
/// own pack has a foreground mask (<see cref="ForegroundMasks"/>), the part of it in front of the figure's boots is laid back over
/// the figure and its shadow (<see cref="ForegroundCover"/>), inside the figure's cell only. A party at rest fades into full view
/// (<see cref="TravelMotion.Cover"/>, on the renderer's own clock) and the cover comes back smoothly when it walks on. Without such
/// masks, or off, nothing changes.</para>
/// New code (replacement graphics, not part of the game; MAPTILES-Q2; DESIGN-canopy-travel-art-2026-12-16). Deterministic for the
/// same layers and the same clock readings.
/// </remarks>
internal sealed class MapLayerPainter(HdPack pack)
{
    /// <summary>The largest scale the layer is painted at (the map's area at 8x is 2080x1472).</summary>
    private const int MaxScale = 8;

    private readonly Dictionary<(int Owner, string? Season), RgbaImage?> _pictures = [];
    private readonly Dictionary<(int Owner, string? Season), (RgbaImage Picture, TerrainArt Art, string Name)?> _taller = [];
    private readonly Dictionary<(int Owner, string? Season), ForegroundMask?> _foreground = [];
    private readonly ForegroundCover _cover = new();
    private readonly Dictionary<int, PaletteEffect?> _effects = [];
    private readonly Dictionary<int, (int Heading, int Frame)?> _poses = [];
    private RgbaImage? _texture;
    private int _scale;
    private MapLayer? _last;
    private uint[]? _lastPalette;

    // the travel art: the options in force, the traveller (made when first needed; null: none or not usable) and the figure shown last
    private TravelArtOptions _options = TravelArtOptions.Standard;
    private bool _travellerRead;
    private TravellerArt? _travellerArt;
    private TravelMotion? _motion;
    private TravelMotion.Pose? _pose;
    // the strength of terrain layering's cover for the figure shown last (TravelMotion.Cover: it fades at rest)
    private float _coverStrength = 1;

    /// <summary>The travel-art display options (presentation only; a change paints the layer again and snaps the figure).</summary>
    public TravelArtOptions Options { get; set; } = TravelArtOptions.Standard;

    /// <summary>The renderer's own clock in milliseconds for the figure's movement; null: the committed pose is drawn (deterministic).</summary>
    public Func<double>? Clock { get; set; }

    /// <summary>
    /// The layer's draw item for the screen (over the map's area of <paramref name="output"/>); null when the screen has no map layer
    /// or the pack replaces none of its pictures (the frame then shows the map as it is).
    /// </summary>
    public DrawItem? Item(Screen screen, DisplayRectangle output)
    {
        if (screen.MapLayer is not { } layer || !layer.Items.Any(item => Picture(item.Owner, layer.Season) is not null))
        {
            // off the map (or nothing replaced): the next visit starts with the figure on the marker
            _motion?.Reset();
            _pose = null;
            _last = null;
            return null;
        }
        var (areaX, areaY, areaWidth, areaHeight) = MapLayer.Area;
        var scale = Math.Clamp(Math.Max((output.Width + Screen.Width - 1) / Screen.Width, (output.Height + Screen.Height - 1) / Screen.Height), 1, MaxScale);
        var paletteSame = _lastPalette is not null && _lastPalette.AsSpan().SequenceEqual(screen.Palette);
        var optionsSame = Options == _options;
        _options = Options;
        var full = _texture is null || scale != _scale || _last is null || !paletteSame || layer.Background != _last.Background
            || layer.Season != _last.Season || !SamePalette(layer.OwnPalette, _last.OwnPalette) || !optionsSame;
        var terrainMoved = false;
        (int X, int Y, int Width, int Height)? changed = null;
        if (!full)
        {
            changed = Changed(_last!, layer, out terrainMoved);
        }
        // the figure: snapped on a new visit, a repaint of everything, a change of options, or when the map moved under the marker
        var shownBefore = _pose;
        var coverBefore = _coverStrength;
        var motion = Traveller();
        _pose = motion is not null ? Pose(motion, layer, discontinuity: full || terrainMoved) : null;
        _coverStrength = _pose is not null ? motion!.Cover : 1;
        if (full)
        {
            _texture = new RgbaImage(areaWidth * scale, areaHeight * scale);
            _scale = scale;
            _effects.Clear();
            Paint(layer, screen.Palette, (areaX, areaY, areaWidth, areaHeight));
            _texture.Changed();
        }
        else
        {
            // what changed, and where the figure was and is when it moved, appeared or went (no trace of it is left behind)
            if (shownBefore != _pose)
            {
                changed = Union(Union(changed, Extent(shownBefore)), Extent(_pose));
            }
            // the figure standing while the cover fades (or comes back): only its cell is painted again
            if (_coverStrength != coverBefore && Layering)
            {
                changed = Union(changed, Extent(_pose));
            }
            if (changed is { } dirty)
            {
                Paint(layer, screen.Palette, dirty);
                _texture!.Changed((dirty.X - areaX) * scale, (dirty.Y - areaY) * scale, dirty.Width * scale, dirty.Height * scale);
            }
        }
        _last = layer;
        _lastPalette = (uint[])screen.Palette.Clone();
        // the map's area of the frame, also when the host lays the frame out again for another window (HdRenderer.Relayout)
        var area = new FrameArea(areaX, areaY, areaWidth, areaHeight);
        return new DrawItem(_texture!, HdRenderer.Destination(area, output), DrawFilter.Linear, null, area);
    }

    private static bool SamePalette(uint[]? a, uint[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);

    /// <summary>
    /// The frame rectangle (clipped to the map's area) holding every picture that is in one layer and not the other, null when the two
    /// draw the same pictures in the same places (their order changes only with the party, which is then among them). A picture drawn
    /// raised (a taller companion) counts with its raised top. <paramref name="terrainMoved"/>: a picture other than the party's
    /// changed (the camera moved, the map was drawn again).
    /// </summary>
    private (int X, int Y, int Width, int Height)? Changed(MapLayer before, MapLayer now, out bool terrainMoved)
    {
        terrainMoved = false;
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
                terrainMoved |= PartyPose(item.Owner) is null;
                // a raised picture is redrawn with its top (the item of either layer, in the season it is drawn in)
                var raise = Math.Max(Raise(item, now), Raise(item, before));
                (left, top) = (Math.Min(left, item.X), Math.Min(top, item.Y - raise));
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
        var cover = BeginCover(scale, (x0, y0, x1, y1));
        foreach (var item in layer.Items)
        {
            // with the traveller drawn after the map, the party's pictures are not drawn in the order (one figure, no second marker)
            if (_pose is not null && PartyPose(item.Owner) is not null)
            {
                continue;
            }
            // a taller companion is drawn from the cell's bottom up: its rectangle starts higher by the raise (presentation only)
            var raise = Raise(item, layer);
            var itemTop = item.Y - raise;
            if (item.X >= dirty.X + dirty.Width || itemTop >= dirty.Y + dirty.Height || item.X + item.Width <= dirty.X || item.Y + item.Height <= dirty.Y)
            {
                continue;
            }
            // the item's rectangle in texture pixels, and the part of it inside the dirty rectangle
            var (left, top) = ((item.X - areaX) * scale, (itemTop - areaY) * scale);
            var (width, height) = (item.Width * scale, (item.Height + raise) * scale);
            var (from, to) = (Math.Max(x0, left), Math.Min(x1, left + width));
            var (first, last) = (Math.Max(y0, top), Math.Min(y1, top + height));
            if (raise > 0 && _taller[(item.Owner, layer.Season)] is { } taller)
            {
                // the companion in its own colours (season files: never recoloured; it is not used with palette seasons, see Raise)
                var picture = taller.Picture;
                cover?.Picture(picture, Foreground(item.Owner, layer.Season), left, top, width, height);
                for (var y = first; y < last; y++)
                {
                    var v = (int)((long)(y - top) * picture.Height / height);
                    for (var x = from; x < to; x++)
                    {
                        Blend(texture.Argb, y * texture.Width + x, picture.Argb[v * picture.Width + (int)((long)(x - left) * picture.Width / width)]);
                    }
                }
            }
            else if (Picture(item.Owner, layer.Season) is { } picture)
            {
                var effect = layer.OwnPalette is { } own ? Effect(item.Owner, own, palette) : null;
                var pixels = ScreenOwners.PixelsOf(item.Owner);
                cover?.Picture(picture, null, left, top, width, height);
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
                            cover?.Opaque(x, y);
                        }
                    }
                }
            }
        }
        // the traveller once, over every map picture (the frame's text and pointer stay above it), only inside the painted rectangle
        if (_pose is { } pose)
        {
            // with terrain layering, the terrain in front of the boots is laid back over the figure and its shadow
            cover?.Keep(texture);
            _motion!.Draw(pose, texture, scale, (x0, y0, x1, y1), _options.TravellerShadow && _travellerArt is { Shadow: true });
            cover?.LayBack(texture);
        }
    }

    /// <summary>
    /// The foreground cover for a painting of the texture rectangle <paramref name="painted"/>, started where it meets the figure's cell;
    /// null without terrain layering (the option off, no taller pictures, no smooth traveller) or when the figure is not in it.
    /// </summary>
    private ForegroundCover? BeginCover(int scale, (int X0, int Y0, int X1, int Y1) painted)
    {
        if (!Layering || _coverStrength <= 0 || _pose is not { } shown || _travellerArt is not { } art || Extent(shown) is not { } cell)
        {
            return null;
        }
        var (areaX, areaY, _, _) = MapLayer.Area;
        var (x0, y0) = (Math.Max((cell.X - areaX) * scale, painted.X0), Math.Max((cell.Y - areaY) * scale, painted.Y0));
        var (x1, y1) = (Math.Min((cell.X + cell.Width - areaX) * scale, painted.X1), Math.Min((cell.Y + cell.Height - areaY) * scale, painted.Y1));
        if (x1 <= x0 || y1 <= y0)
        {
            return null;
        }
        // the boots' row on the texture: the marker's anchor of the same pose the figure is drawn at
        _cover.Begin(x0, y0, x1, y1, (shown.Y + art.AnchorY * shown.Size / TravellerArt.MarkerUnits - areaY) * scale, _coverStrength);
        return _cover;
    }

    /// <summary>Whether terrain layering is asked for and can be drawn (it needs the taller pictures of natural terrain).</summary>
    private bool Layering => _options.TerrainLayering && _options.NaturalTerrain;

    /// <summary>
    /// The foreground mask of an icon's taller picture in a season step, when it comes from the pack of the traveller being drawn
    /// (<see cref="HdPack.Foreground"/>); null for none.
    /// </summary>
    private ForegroundMask? Foreground(int owner, string? season)
    {
        if (!_foreground.TryGetValue((owner, season), out var mask))
        {
            mask = _travellerArt is { } art && Taller(owner, season) is { } taller ? pack.Foreground(taller.Name, art) : null;
            _foreground[(owner, season)] = mask;
        }
        return mask;
    }

    // ---- travel art (New code, DESIGN-canopy-travel-art-2026-12-16) ----

    /// <summary>
    /// The frame rows an item is drawn raised by: its taller companion's extra rows at the cell's scale; 0 without one, with the
    /// option off, with palette seasons (the companion has no own colours to follow the palette with) or for a cell of another shape.
    /// </summary>
    private int Raise(MapLayerItem item, MapLayer layer)
    {
        if (!_options.NaturalTerrain || layer.OwnPalette is not null || Taller(item.Owner, layer.Season) is not { } taller)
        {
            return 0;
        }
        return taller.Art.Raise(item.Width, item.Height) ?? 0;
    }

    /// <summary>
    /// The taller companion of an icon in a season step: the companion of the very name the standard picture was found by (step, season
    /// or base; <see cref="Picture"/>), from the layer that supplied it (<see cref="HdPack.Taller"/>); null for none.
    /// </summary>
    private (RgbaImage Picture, TerrainArt Art, string Name)? Taller(int owner, string? season)
    {
        if (!_taller.TryGetValue((owner, season), out var taller))
        {
            taller = null;
            if (PartyPose(owner) is null && ScreenOwners.NameOf(owner) is { } name && name != MapIcons.Background)
            {
                // the first candidate with a picture is the one drawn: only its own companion goes with it
                var winner = MapSeasons.Candidates(name, season).FirstOrDefault(candidate => pack.Find(candidate) is { Width: > 0, Height: > 0 });
                taller = winner is not null && pack.Taller(winner) is { } found ? (found.Picture, found.Art, winner) : null;
            }
            _taller[(owner, season)] = taller;
        }
        return taller;
    }

    /// <summary>The direction row and frame of a party sprite owner (<see cref="MapIcons.Party"/>); null for any other picture.</summary>
    private (int Heading, int Frame)? PartyPose(int owner)
    {
        if (!_poses.TryGetValue(owner, out var pose))
        {
            pose = null;
            if (ScreenOwners.NameOf(owner) is { } name && name.StartsWith(MapIcons.PartySheet + "#", StringComparison.Ordinal))
            {
                for (var heading = 0; heading < 10 && pose is null; heading++)
                {
                    for (var frame = 0; frame < 8; frame++)
                    {
                        if (name == MapIcons.Party(heading, frame))
                        {
                            pose = (heading, frame);
                            break;
                        }
                    }
                }
            }
            _poses[owner] = pose;
        }
        return pose;
    }

    /// <summary>The traveller's movement when the option is on and the pack has a usable atlas (read once per painter); null otherwise.</summary>
    private TravelMotion? Traveller()
    {
        if (!_options.SmoothTravel)
        {
            _motion?.Reset();
            return null;
        }
        if (!_travellerRead)
        {
            _travellerRead = true;
            _travellerArt = pack.Traveller;
            _motion = _travellerArt is { } art && pack.Atlas(art) is { } atlas ? new TravelMotion(art, atlas) : null;
        }
        return _motion;
    }

    /// <summary>
    /// The figure for the layer: its last party picture (the one the original draws last), when the pack replaces it, it faces one of
    /// the atlas's rows (not the waiting row) and it is square; null (the standard sprites are drawn) otherwise.
    /// </summary>
    private TravelMotion.Pose? Pose(TravelMotion motion, MapLayer layer, bool discontinuity)
    {
        for (var i = layer.Items.Count - 1; i >= 0; i--)
        {
            var item = layer.Items[i];
            if (PartyPose(item.Owner) is not { } pose)
            {
                continue;
            }
            if (pose.Heading >= TravellerArt.AtlasRows || item.Width != item.Height || item.Width <= 0
                || ScreenOwners.NameOf(item.Owner) is not { } name || !pack.Has(name))
            {
                break;
            }
            return motion.Sample(new TravelMotion.Anchor(item.X, item.Y, item.Width, pose.Heading, pose.Frame), Clock?.Invoke(), discontinuity);
        }
        motion.Reset();
        return null;
    }

    /// <summary>The frame rectangle the figure may touch, clipped to the map's area; null for none.</summary>
    private (int X, int Y, int Width, int Height)? Extent(TravelMotion.Pose? pose) =>
        pose is { } p && _motion is { } motion ? Clip(motion.Extent(p)) : null;

    private static (int X, int Y, int Width, int Height)? Clip((int X, int Y, int Width, int Height) r)
    {
        var (areaX, areaY, areaWidth, areaHeight) = MapLayer.Area;
        var (left, top) = (Math.Max(r.X, areaX), Math.Max(r.Y, areaY));
        var (right, bottom) = (Math.Min(r.X + r.Width, areaX + areaWidth), Math.Min(r.Y + r.Height, areaY + areaHeight));
        return right > left && bottom > top ? (left, top, right - left, bottom - top) : null;
    }

    private static (int X, int Y, int Width, int Height)? Union((int X, int Y, int Width, int Height)? a, (int X, int Y, int Width, int Height)? b)
    {
        if (a is not { } p)
        {
            return b;
        }
        if (b is not { } q)
        {
            return a;
        }
        var (left, top) = (Math.Min(p.X, q.X), Math.Min(p.Y, q.Y));
        return (left, top, Math.Max(p.X + p.Width, q.X + q.Width) - left, Math.Max(p.Y + p.Height, q.Y + q.Height) - top);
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
