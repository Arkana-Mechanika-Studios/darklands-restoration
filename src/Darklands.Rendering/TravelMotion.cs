namespace Darklands.Rendering;

/// <summary>
/// The enhanced traveller of a travel-art sidecar (<see cref="TravellerArt"/>): where the figure stands, which atlas cell it shows,
/// its smooth movement between the game's committed marker positions, and its ground shadow. Presentation only.
/// </summary>
/// <remarks>
/// <para>Everything comes from the completed map layer (the party's last item: its place, lift included, its direction row and
/// frame) and a clock of the renderer's own (<see cref="HdRenderer.PresentationClock"/>), never from the game: no clock of the
/// host, no random number, no input, nothing written back. The figure is at most one movement step behind the marker (it
/// moves towards the committed pose, never ahead of it).</para>
/// <para>Without a clock (headless runs, captures, tests) the committed pose is drawn as it is: the same layer gives the same
/// picture.</para>
/// New code (replacement graphics, not part of the game; DESIGN-canopy-travel-art-2026-12-16).
/// </remarks>
internal sealed class TravelMotion
{
    /// <summary>One movement step of the original: a timer tick (18.2065 a second).</summary>
    internal const double StepMilliseconds = 1000.0 / 18.2065;

    /// <summary>A longer gap between two samples (a menu, a pause, a load) snaps the figure to the marker.</summary>
    internal const double GapMilliseconds = 180;

    /// <summary>
    /// How long the figure stands still (after its last step has arrived) before terrain layering's cover starts to fade: long enough
    /// that the short halts of a walk (a turn, a slower step, a camera shift) never show, short enough that a party that has stopped
    /// is seen whole about a second later. The user's choice of 2026-12-17: a resting party is always fully visible.
    /// </summary>
    internal const double RestDelayMilliseconds = 500;

    /// <summary>
    /// How long the cover takes to fade away at rest, and to come back once the party walks again: half a second reads as a calm
    /// fade and never as a pop.
    /// </summary>
    internal const double CoverFadeMilliseconds = 500;

    private readonly TravellerArt _art;
    private readonly RgbaImage _atlas;
    private readonly Dictionary<int, byte[]> _shadows = [];
    private Anchor? _last;
    private Point _from, _to;
    private double _start, _observed, _changed;
    // the cover's strength (1: the terrain in front as it is; 0: none, the figure whole), when it was last brought up to date, and
    //   when the marker last took a step to another place (frames turning on the spot, the settling after a stop and a snap are no
    //   steps: the rest is counted from the last step)
    private double _level = 1, _levelAt, _movedAt;

    /// <summary>The marker as the layer committed it: its frame rectangle's corner and side, its direction row and walking frame.</summary>
    internal readonly record struct Anchor(int X, int Y, int Size, int Heading, int Frame);

    private readonly record struct Point(double X, double Y, double Phase);

    /// <summary>
    /// The figure to draw: the marker's corner (<paramref name="X"/>, <paramref name="Y"/>, fractional while moving), its side, the atlas
    /// row (<paramref name="Heading"/>) and column.
    /// </summary>
    internal readonly record struct Pose(double X, double Y, int Size, int Heading, int Column);

    internal TravelMotion(TravellerArt art, RgbaImage atlas)
    {
        _art = art;
        _atlas = atlas;
    }

    /// <summary>The atlas cell's scale on the frame for a marker of <paramref name="size"/> frame pixels.</summary>
    internal double Zoom(int size) => _art.Scale * size / (TravellerArt.MarkerUnits * _art.PixelsPerUnit);

    /// <summary>The frame position of the atlas cell's top-left corner: the boots on the marker's anchor, scaled uniformly about them.</summary>
    internal (double Left, double Top) Corner(Pose pose)
    {
        var zoom = Zoom(pose.Size);
        return (pose.X + _art.AnchorX * pose.Size / TravellerArt.MarkerUnits - _art.FootX * zoom,
            pose.Y + _art.AnchorY * pose.Size / TravellerArt.MarkerUnits - _art.FootY * zoom);
    }

    /// <summary>
    /// The frame rectangle the figure and its shadow may touch (both lie inside the atlas cell), one pixel wider on every side for the
    /// filtering.
    /// </summary>
    internal (int X, int Y, int Width, int Height) Extent(Pose pose)
    {
        var zoom = Zoom(pose.Size);
        var (left, top) = Corner(pose);
        var (x, y) = ((int)Math.Floor(left) - 1, (int)Math.Floor(top) - 1);
        return (x, y, (int)Math.Ceiling(left + _art.CellWidth * zoom) + 1 - x, (int)Math.Ceiling(top + _art.CellHeight * zoom) + 1 - y);
    }

    /// <summary>Forgets the movement: the next sample shows the marker where it is.</summary>
    internal void Reset() => _last = null;

    /// <summary>
    /// How strongly terrain layering lays the terrain in front back over the figure and its shadow for the last sample: 1 while the
    /// party walks and for <see cref="RestDelayMilliseconds"/> after it stops, then down to 0 over <see cref="CoverFadeMilliseconds"/>
    /// (eased), and back up the same way when it walks again. Always 1 without a clock (the committed pose, the same picture each
    /// time). Counted in the renderer's own milliseconds, never in frames; presentation only.
    /// </summary>
    internal float Cover => (float)(_level * _level * (3 - 2 * _level));

    /// <summary>
    /// The pose to draw for the committed marker <paramref name="now"/> (renderer milliseconds; null: no clock, the committed pose).
    /// <paramref name="discontinuity"/>: the map moved under the marker (a camera shift, a new visit): the figure snaps.
    /// </summary>
    internal Pose Sample(Anchor marker, double? now, bool discontinuity)
    {
        var target = Phase(marker);
        if (now is not { } time)
        {
            _last = null;
            _level = 1;
            return Shown(new Point(marker.X, marker.Y, target), marker);
        }
        if (_last is null)
        {
            // first sight (a new visit, a reload, a new renderer): the cover as for a party that has just arrived
            (_level, _levelAt, _movedAt) = (1, time, time);
        }
        var unit = Math.Ceiling(marker.Size / TravellerArt.MarkerUnits);
        if (_last is not { } previous || discontinuity || previous.Size != marker.Size || time - _observed > GapMilliseconds || time < _observed
            || Math.Abs(previous.X - marker.X) > unit * 2 || Math.Abs(previous.Y - marker.Y) > unit * 3)
        {
            // first sight, a jump, a long gap or the clock going back: no sweep across the map, the figure is where the marker is
            _from = _to = new Point(marker.X, marker.Y, target);
            _start = _changed = time;
        }
        else if (marker != previous)
        {
            var shown = Evaluate(time);
            // steady travel on a slope: the marker's rows alternate by the rounding of the lift and the row step; aim between the
            //   last two (east and west keep their row)
            var y = (double)marker.Y;
            if (marker.Heading is > 0 and <= 8 && previous.Heading == marker.Heading && marker.Heading != 3 && marker.Heading != 7)
            {
                y = (marker.Y + previous.Y) * 0.5;
            }
            // the walk goes on forward from where it is shown (frame 7 to 0 across the wrap); a turn of frames, a skipped frame or a stop
            //   shows the committed column at once
            var step = _art.ColumnsPerFrame;
            var forward = marker.Heading > 0 && previous.Heading > 0 && (previous.Frame + 1) % 8 == marker.Frame;
            var phase = forward ? target - step + Math.Clamp(shown.Phase - _to.Phase, -1.5 * step / 4, 0) : target;
            if (marker.Heading > 0 && previous.Heading == 0)
            {
                phase = target - step;
            }
            _from = shown with { Phase = phase };
            _to = new Point(marker.X, y, target);
            _start = _changed = time;
            // a step across the map (the party standing still keeps turning its frames on the spot: that is rest)
            if (marker.X != previous.X || marker.Y != previous.Y)
            {
                _movedAt = time;
            }
        }
        else if (time - _changed >= 2 * StepMilliseconds && (_to.X != marker.X || _to.Y != marker.Y))
        {
            // stopped: settle on the marker itself (the slope's average is half a row off it)
            _from = Evaluate(time);
            _to = new Point(marker.X, marker.Y, _to.Phase);
            _start = _changed = time;
        }
        _observed = time;
        _last = marker;
        Fade(time);
        return Shown(Evaluate(time), marker);
    }

    /// <summary>
    /// Brings the cover's strength up to <paramref name="time"/>: towards 0 for the part of the time since the last sample that the
    /// figure has been at rest longer than the delay, towards 1 otherwise, at one whole fade per <see cref="CoverFadeMilliseconds"/>.
    /// A long pause simply finishes the fade; a snap (a jump, the camera moving, a pause) is no step; the clock going back changes
    /// nothing.
    /// </summary>
    private void Fade(double time)
    {
        var elapsed = time - _levelAt;
        _levelAt = time;
        if (elapsed <= 0)
        {
            return;
        }
        var restingSince = _movedAt + StepMilliseconds + RestDelayMilliseconds;
        var resting = Math.Clamp(time - restingSince, 0, elapsed);
        _level = Math.Min(1, _level + (elapsed - resting) / CoverFadeMilliseconds);
        _level = Math.Max(0, _level - resting / CoverFadeMilliseconds);
    }

    // the atlas column of the marker's frame (row 0, the idle pose, has one)
    private double Phase(Anchor marker) => marker.Heading == 0 ? 0 : marker.Frame * _art.ColumnsPerFrame;

    private Pose Shown(Point point, Anchor marker)
    {
        var columns = _art.Columns;
        var column = marker.Heading == 0 ? 0 : (((int)Math.Round(point.Phase) % columns) + columns) % columns;
        return new Pose(point.X, point.Y, marker.Size, marker.Heading, column);
    }

    private Point Evaluate(double now)
    {
        var f = Math.Clamp((now - _start) / StepMilliseconds, 0, 1);
        return new Point(_from.X + (_to.X - _from.X) * f, _from.Y + (_to.Y - _from.Y) * f, _from.Phase + (_to.Phase - _from.Phase) * f);
    }

    /// <summary>
    /// Draws the figure of <paramref name="pose"/> into the map's texture (the map's area at <paramref name="scale"/>), only inside the
    /// texture rectangle <paramref name="clip"/> (what was painted again this pass, so nothing is blended twice): first its shadow
    /// darkening the ground under it (when <paramref name="shadow"/>), then the figure, filtered bilinearly by its alpha.
    /// </summary>
    internal void Draw(Pose pose, RgbaImage texture, int scale, (int X0, int Y0, int X1, int Y1) clip, bool shadow)
    {
        var (areaX, areaY, _, _) = Platform.MapLayer.Area;
        var (width, height) = (_art.CellWidth, _art.CellHeight);
        var zoom = Zoom(pose.Size) * scale;
        var (left, top) = Corner(pose);
        var (x0, y0) = ((left - areaX) * scale, (top - areaY) * scale);
        var from = Math.Max(Math.Max(0, clip.X0), (int)Math.Floor(x0));
        var to = Math.Min(Math.Min(texture.Width, clip.X1), (int)Math.Ceiling(x0 + width * zoom));
        var first = Math.Max(Math.Max(0, clip.Y0), (int)Math.Floor(y0));
        var last = Math.Min(Math.Min(texture.Height, clip.Y1), (int)Math.Ceiling(y0 + height * zoom));
        var cell = pose.Heading * height * _atlas.Width + pose.Column * width;
        var atlas = _atlas.Argb;
        var stride = _atlas.Width;
        var mask = shadow ? Shadow(cell) : null;
        for (var j = first; j < last; j++)
        {
            var v = (j + 0.5 - y0) / zoom - 0.5;
            if (v < 0 || v >= height - 1)
            {
                continue;
            }
            var y = (int)v;
            var sy = v - y;
            var line = cell + y * stride;
            for (var i = from; i < to; i++)
            {
                var u = (i + 0.5 - x0) / zoom - 0.5;
                if (u < 0 || u >= width - 1)
                {
                    continue;
                }
                var x = (int)u;
                var sx = u - x;
                var at = j * texture.Width + i;
                var under = texture.Argb[at];
                if (mask is not null)
                {
                    // the ground darkened by the shadow's strength here, each channel a little differently (a cool shade): its texture stays
                    var k = y * width + x;
                    var occlusion = ((mask[k] * (1 - sx) + mask[k + 1] * sx) * (1 - sy) + (mask[k + width] * (1 - sx) + mask[k + width + 1] * sx) * sy) / 255;
                    if (occlusion > 0)
                    {
                        uint Darken(int shift, double weight) => (uint)(((under >> shift) & 255) * (1 - weight * occlusion) + 0.5) << shift;
                        under = 0xFF000000u | Darken(16, 0.94) | Darken(8, 0.96) | Darken(0, 0.89);
                        texture.Argb[at] = under;
                    }
                }
                var pos = line + x;
                uint a = atlas[pos], b = atlas[pos + 1], c = atlas[pos + stride], d = atlas[pos + stride + 1];
                if (((a | b | c | d) >> 24) == 0)
                {
                    continue;
                }
                // bilinear by alpha: each sample's colour weighted by its coverage, so that transparent pixels add no dark halo
                double wa = (1 - sx) * (1 - sy) * (a >> 24), wb = sx * (1 - sy) * (b >> 24), wc = (1 - sx) * sy * (c >> 24), wd = sx * sy * (d >> 24);
                var rest = Math.Max(0, 255 - wa - wb - wc - wd);
                uint Channel(int shift) => (uint)((((a >> shift) & 255) * wa + ((b >> shift) & 255) * wb + ((c >> shift) & 255) * wc
                    + ((d >> shift) & 255) * wd + ((under >> shift) & 255) * rest) / 255 + 0.5) << shift;
                texture.Argb[at] = 0xFF000000u | Channel(16) | Channel(8) | Channel(0);
            }
        }
    }

    /// <summary>
    /// The shadow of one atlas cell (its strength 0..255 per cell pixel), made once: the figure's alpha cast away from a fixed light on
    /// the left and pressed into the ground plane, softened with height, and a soft contact patch under the boots.
    /// </summary>
    // The numbers are the Canopy study's, for its 112x128 cell with the boots at (56, 105); another cell size scales them.
    private byte[] Shadow(int cell)
    {
        if (_shadows.TryGetValue(cell, out var made))
        {
            return made;
        }
        var (width, height) = (_art.CellWidth, _art.CellHeight);
        var (kx, ky) = (width / 112.0, height / 128.0);
        var (footX, footY) = (_art.FootX, _art.FootY);
        var stride = _atlas.Width;
        byte Alpha(int x, int y) => (byte)(_atlas.Argb[cell + y * stride + x] >> 24);
        var mask = new byte[width * height];
        // the ground line: the lowest row near the boots that two clearly opaque pixels reach; the search stays inside this cell (a
        //   foot near the cell's top would otherwise read the cell above it in the atlas, or before the atlas's first row)
        var ground = footY;
        for (var y = (int)Math.Min(height - 1, footY + 16 * ky); y >= Math.Max(0, footY - 6 * ky); y--)
        {
            var samples = 0;
            for (var x = (int)Math.Max(0, footX - 29 * kx); x <= Math.Min(width - 1, footX + 29 * kx); x++)
            {
                if (Alpha(x, y) > 82)
                {
                    samples++;
                }
            }
            if (samples >= 2)
            {
                ground = y - 1;
                break;
            }
        }
        // a small occlusion patch joins the boots even at the long stride
        var contact = ground * 0.64 + footY * 0.36;
        for (var j = (int)Math.Max(0, footY - 27 * ky); j < height - 1; j++)
        {
            for (var i = 1; i < width - 1; i++)
            {
                var (u, v) = ((i - footX) / (16.0 * kx), (j - contact) / (4.3 * ky));
                var foot = 0.40 * Math.Exp(-0.84 * (u * u + v * v));
                var rise = (contact - j) / ky * 6.7;
                var cast = 0.0;
                if (rise >= -24 && rise < 128)
                {
                    // the silhouette point that casts onto this ground pixel, blurred more the higher it is
                    var sourceX = footX + (i - footX - rise * 0.31 * kx) / 0.85;
                    var sourceY = ground - rise * ky;
                    var blur = 1.35 + Math.Max(0, rise) * 0.024;
                    int total = 0, sum = 0;
                    for (var dy = -3; dy <= 3; dy++)
                    {
                        for (var dx = -3; dx <= 3; dx++)
                        {
                            var (x, y) = ((int)Math.Round(sourceX + dx * blur * kx), (int)Math.Round(sourceY + dy * blur * 4.5 * ky));
                            var weight = (4 - Math.Abs(dy)) * (4 - Math.Abs(dx));
                            total += weight;
                            if ((uint)x < width && (uint)y < height)
                            {
                                sum += weight * Alpha(x, y);
                            }
                        }
                    }
                    cast = 0.34 * (sum / (255.0 * total));
                }
                mask[j * width + i] = (byte)Math.Round(255 * (foot + (1 - foot) * cast));
            }
        }
        return _shadows[cell] = mask;
    }
}
