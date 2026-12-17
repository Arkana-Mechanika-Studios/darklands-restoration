namespace Darklands.Rendering;

/// <summary>
/// Terrain layering while the map layer is painted (<see cref="TravelArtOptions.TerrainLayering"/>): how much of each texture pixel
/// near the traveller is a foreground object standing in front of the figure's boots. The painter feeds it every picture it draws
/// there in the map's order; before the traveller is drawn the terrain there is kept, and after it the kept terrain is laid back over
/// the figure (and its shadow) by that amount. Where the amount is 0 everywhere, the texture is exactly the one painted without it.
/// </summary>
/// <remarks>
/// <para>Only the rectangle where the painted rectangle, the map and the figure's cell meet is worked on, in storage kept between
/// frames (it grows to the largest cell seen, never to the whole map).</para>
/// <para>Per pixel, a masked picture's object is in front of the boots by how far its root row (where it meets the ground, in the
/// picture's own rows) lies below the boots' row on the picture, eased over seven rows of a 96-row picture (the reference art's
/// height; a taller picture's rows count in proportion, k = height / 96): <c>t = clamp((root - contact + 2k) / 7k, 0, 1)</c>,
/// front = <c>t * t * (3 - 2t)</c> times its coverage. A later picture's alpha hides what was in front before it (a road drawn over
/// a tree's foot); an icon's own opaque pixel clears it.</para>
/// New code (replacement graphics, not part of the game; terrain layering, 2026-12-16).
/// </remarks>
internal sealed class ForegroundCover
{
    private float[] _cover = [];
    private uint[] _terrain = [];
    private int _x0, _y0, _x1, _y1, _stride;
    private double _boots;
    private float _strength = 1;

    /// <summary>Whether any pixel has been in front so far (until then nothing is kept or laid back).</summary>
    public bool Used { get; private set; }

    /// <summary>
    /// Starts a painting: the texture rectangle (<paramref name="x0"/>, <paramref name="y0"/>) to (<paramref name="x1"/>,
    /// <paramref name="y1"/>) exclusive, and the figure's boots on texture row <paramref name="boots"/> (fractional), the cover laid
    /// back at <paramref name="strength"/> (1: as the masks say; less while it fades at rest). An empty rectangle does nothing.
    /// </summary>
    public void Begin(int x0, int y0, int x1, int y1, double boots, float strength = 1)
    {
        (_x0, _y0, _x1, _y1, _boots, Used, _strength) = (x0, y0, Math.Max(x0, x1), Math.Max(y0, y1), boots, false, strength);
        _stride = _x1 - _x0;
        var size = _stride * (_y1 - _y0);
        if (_cover.Length < size)
        {
            _cover = new float[size];
            _terrain = new uint[size];
        }
        else
        {
            Array.Clear(_cover, 0, size);
        }
    }

    /// <summary>
    /// A picture drawn over the texture rectangle (<paramref name="left"/>, <paramref name="top"/>, <paramref name="width"/>,
    /// <paramref name="height"/>) as the painter draws it (each texture pixel the picture pixel the same nearest-pixel sampling
    /// gives), with its foreground mask (<see cref="ForegroundMask"/>: coverage and root row per picture pixel) or none.
    /// </summary>
    public void Picture(RgbaImage picture, ForegroundMask? mask, int left, int top, int width, int height)
    {
        var (from, to) = (Math.Max(left, _x0), Math.Min(left + width, _x1));
        var (first, last) = (Math.Max(top, _y0), Math.Min(top + height, _y1));
        // nothing in front yet and nothing to add: a picture can only take cover away (the same as doing nothing)
        if (from >= to || first >= last || !Used && mask is null)
        {
            return;
        }
        // the boots' row in the picture's own rows, and the easing's rows at its height (2 and 7 rows of the 96-row reference art)
        var contact = (float)((_boots - top) * picture.Height / height);
        var (lead, span) = EasingRows(picture.Height);
        for (var y = first; y < last; y++)
        {
            var row = (int)((long)(y - top) * picture.Height / height) * picture.Width;
            var k = (y - _y0) * _stride + from - _x0;
            for (var x = from; x < to; x++, k++)
            {
                var p = row + (int)((long)(x - left) * picture.Width / width);
                var alpha = picture.Argb[p] >>> 24;
                if (alpha == 0)
                {
                    continue;
                }
                // what was in front, seen through this picture's alpha; then this picture's own object, if it is one
                var prior = _cover[k] * ((255 - alpha) * (1f / 255));
                if (mask is null || mask.Coverage[p] == 0)
                {
                    _cover[k] = prior;
                    continue;
                }
                var t = Math.Clamp((mask.Root[p] - contact + lead) / span, 0f, 1f);
                var front = t * t * (3 - 2 * t) * mask.Coverage[p] * (1f / 255);
                _cover[k] = Math.Min(1, prior + front);
                Used |= front > 0;
            }
        }
    }

    /// <summary>The height of the reference art the easing is measured in (the 2x packs' 96x96 taller pictures).</summary>
    internal const int ReferenceHeight = 96;

    /// <summary>
    /// The easing's lead (2 reference rows) and span (7 reference rows) in the rows of a picture <paramref name="height"/> tall: exactly
    /// 2 and 7 at the reference height.
    /// </summary>
    internal static (float Lead, float Span) EasingRows(int height) =>
        height == ReferenceHeight ? (2f, 7f) : (2f * height / ReferenceHeight, 7f * height / ReferenceHeight);

    /// <summary>An icon's own opaque pixel at texture (<paramref name="x"/>, <paramref name="y"/>): nothing in front there any more.</summary>
    public void Opaque(int x, int y)
    {
        if (Used && x >= _x0 && x < _x1 && y >= _y0 && y < _y1)
        {
            _cover[(y - _y0) * _stride + x - _x0] = 0;
        }
    }

    /// <summary>Keeps the painted terrain of the rectangle, before the traveller is drawn over it.</summary>
    public void Keep(RgbaImage texture)
    {
        if (!Used)
        {
            return;
        }
        for (var y = _y0; y < _y1; y++)
        {
            Array.Copy(texture.Argb, y * texture.Width + _x0, _terrain, (y - _y0) * _stride, _stride);
        }
    }

    /// <summary>Lays the kept terrain back over the traveller by how much of each pixel is in front of it.</summary>
    public void LayBack(RgbaImage texture)
    {
        if (!Used)
        {
            return;
        }
        for (var y = _y0; y < _y1; y++)
        {
            var (k, at) = ((y - _y0) * _stride, y * texture.Width + _x0);
            for (var x = _x0; x < _x1; x++, k++, at++)
            {
                if (_cover[k] <= 0 || texture.Argb[at] == _terrain[k])
                {
                    continue;
                }
                var (front, back) = (_terrain[k], texture.Argb[at]);
                // (the strength fades the cover at rest, TravelMotion.Cover; at 1 the product is the cover itself, bit for bit)
                var a = (uint)(255 * (_cover[k] * _strength) + 0.5f);
                uint Channel(int shift) => (((front >> shift) & 255) * a + ((back >> shift) & 255) * (255 - a) + 127) / 255 << shift;
                texture.Argb[at] = 0xFF000000u | Channel(16) | Channel(8) | Channel(0);
            }
        }
    }
}
