using Darklands.Content.Formats.Graphics;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;

namespace Darklands.Rendering.Tests;

/// <summary>
/// <see cref="HdRenderer.Relayout"/>: a frame placed again for an output rectangle (the window was redrawn or changed size; the
/// screen did not) puts every item where a fresh render for that rectangle puts it. The travel map's layer covers the map's area
/// only (<see cref="MapLayer.Area"/>), not the whole frame: laid out again it keeps that area, so the map is neither stretched
/// over the panel and the header nor moved against them. Relayout reuses the frame's textures: it never draws anything again.
/// </summary>
public sealed class HdRelayoutTests
{
    private const byte Ground = 1, Back = 2, Panel = 3;
    private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, Green = 0xFF00C000, Yellow = 0xFFFFFF00, PanelColour = 0xFF805020;

    /// <summary>
    /// A travel-map screen: the panel left of the map and the header above it in their own colour, the map's area in its background,
    /// and four replaced 16x12 icons near the area's four corners (red top left, blue top right, green bottom left, yellow bottom
    /// right), so that any shift or stretch of the map moves them against the panel.
    /// </summary>
    private static (Screen Screen, HdPack Pack) MapScreen(Scratch scratch)
    {
        var screen = new Screen();
        screen.Palette[Ground] = 0xFF406020;
        screen.Palette[Back] = 0xFF101010;
        screen.Palette[Panel] = PanelColour;
        Array.Fill(screen.Pixels, Panel);
        var background = ScreenOwners.IdOf(MapIcons.Background);
        var (x, y, w, h) = MapLayer.Area;
        for (var row = y; row < y + h; row++)
        {
            Array.Fill(screen.Pixels, Back, row * Screen.Width + x, w);
            Array.Fill(screen.Owners, background, row * Screen.Width + x, w);
        }
        var items = new List<MapLayerItem>();
        var corners = new (int Column, int X, int Y, uint Colour)[]
        {
            (1, x + 2, y + 2, Red), (2, x + w - 18, y + 2, Blue), (3, x + 2, y + h - 14, Green), (4, x + w - 18, y + h - 14, Yellow),
        };
        foreach (var (column, cx, cy, colour) in corners)
        {
            var asset = MapIcons.Tile(9, column);
            var picture = new RgbaImage(16, 12);
            Array.Fill(picture.Argb, colour);
            scratch.Png(HdPack.Key(asset) + ".png", picture);
            var owner = ScreenOwners.IdOf(asset, 16, 12);
            var pixels = new byte[16 * 12];
            Array.Fill(pixels, Ground);
            ScreenOwners.SetPixels(owner, 16, 12, pixels);
            items.Add(new MapLayerItem(owner, cx, cy, 16, 12));
        }
        screen.MapLayer = new MapLayer(Back, items, null, null);
        return (screen, HdPack.Load(scratch.Path));
    }

    /// <summary>The map layer's item of a frame (the one drawn from the map painter's texture: between the base and the overlay).</summary>
    private static DrawItem MapItem(HdFrame frame) => frame.Items[1];

    /// <summary>
    /// The map's area in output pixels, worked out here on its own: each edge where the frame's pixel edges fall (rounded down, from
    /// the output's origin), the size the difference of two edges.
    /// </summary>
    private static DisplayRectangle AreaIn(DisplayRectangle output)
    {
        static int Edge(int at, int start, int size, int whole) => start + (int)Math.Floor((double)at * size / whole);
        var (x, y, w, h) = MapLayer.Area;
        var (left, top) = (Edge(x, output.X, output.Width, Screen.Width), Edge(y, output.Y, output.Height, Screen.Height));
        return new DisplayRectangle(left, top, Edge(x + w, output.X, output.Width, Screen.Width) - left, Edge(y + h, output.Y, output.Height, Screen.Height) - top);
    }

    /// <summary>The output rectangles tried: the 1280x800 window, a non-integer scale, a nonzero origin and a letterboxed window.</summary>
    public static TheoryData<int, int, int, int> Outputs => new()
    {
        { 0, 0, 1280, 800 },
        { 0, 0, 1000, 625 },
        { 37, 11, 960, 600 },
        { 96, 0, 1728, 1080 },      // DisplayLayout.Graphics(1920, 1080): bars left and right
        { 0, 112, 1280, 800 },      // DisplayLayout.Graphics(1280, 1024): bars above and below
    };

    [Theory]
    [MemberData(nameof(Outputs))]
    public void LaidOutAgainAtTheSameSizeTheMapKeepsItsAreaAndEveryPixel(int x, int y, int width, int height)
    {
        using var scratch = new Scratch();
        var (screen, pack) = MapScreen(scratch);
        var output = new DisplayRectangle(x, y, width, height);
        var frame = new HdRenderer(pack).Render(screen, output);
        var map = MapItem(frame);
        Assert.Equal(AreaIn(output), map.Destination);
        var again = HdRenderer.Relayout(HdRenderer.Relayout(frame, output), output);
        Assert.Equal(AreaIn(output), MapItem(again).Destination);
        Assert.Equal(frame.Items.Select(i => i.Destination), again.Items.Select(i => i.Destination));
        var (w, h) = (x + width + 7, y + height + 5);
        Assert.Equal(FrameCompositor.Compose(frame, w, h).Argb, FrameCompositor.Compose(again, w, h).Argb);
    }

    [Theory]
    [MemberData(nameof(Outputs))]
    public void LaidOutForAnotherSizeEveryItemGoesWhereAFreshRenderPutsIt(int x, int y, int width, int height)
    {
        using var scratch = new Scratch();
        var (screen, pack) = MapScreen(scratch);
        var first = new DisplayRectangle(0, 0, 1280, 800);
        var other = new DisplayRectangle(x, y, width, height);
        var frame = new HdRenderer(pack).Render(screen, first);
        var moved = HdRenderer.Relayout(frame, other);
        var fresh = new HdRenderer(pack).Render(screen, other);
        Assert.Equal(fresh.Items.Select(i => i.Destination), moved.Items.Select(i => i.Destination));
        // A -> B -> A: the first placement exactly, from the logical rectangles (never from the last rounded one)
        var back = HdRenderer.Relayout(moved, first);
        Assert.Equal(frame.Items.Select(i => i.Destination), back.Items.Select(i => i.Destination));
        Assert.Equal(FrameCompositor.Compose(frame, 1280, 800).Argb, FrameCompositor.Compose(back, 1280, 800).Argb);
    }

    [Fact]
    public void TheLetterboxedOutputsAreTheWindowLayoutsOwn()
    {
        Assert.Equal(new DisplayRectangle(96, 0, 1728, 1080), DisplayLayout.Graphics(1920, 1080));
        Assert.Equal(new DisplayRectangle(0, 112, 1280, 800), DisplayLayout.Graphics(1280, 1024));
    }

    [Fact]
    public void TheCornerLandmarksAndThePanelStayInPlaceAfterARelayout()
    {
        using var scratch = new Scratch();
        var (screen, pack) = MapScreen(scratch);
        var output = new DisplayRectangle(0, 0, 1280, 800);
        var frame = new HdRenderer(pack).Render(screen, output);
        var composed = FrameCompositor.Compose(HdRenderer.Relayout(frame, output), 1280, 800);
        uint At(int sx, int sy) => composed.Argb[(sy * 4 + 2) * 1280 + sx * 4 + 2] | 0xFF000000u;
        var (ax, ay, aw, ah) = MapLayer.Area;
        Assert.Equal(Red, At(ax + 10, ay + 8));
        Assert.Equal(Blue, At(ax + aw - 10, ay + 8));
        Assert.Equal(Green, At(ax + 10, ay + ah - 6));
        Assert.Equal(Yellow, At(ax + aw - 10, ay + ah - 6));
        // the panel left of the map and the header above it are the frame's own pixels
        Assert.Equal(PanelColour, At(ax - 5, ay + 50));
        Assert.Equal(PanelColour, At(ax + 50, ay - 5));
    }

    [Fact]
    public void RelayoutReusesTheTexturesAndDrawsNothingAgain()
    {
        using var scratch = new Scratch();
        var (screen, pack) = MapScreen(scratch);
        var frame = new HdRenderer(pack).Render(screen, new DisplayRectangle(0, 0, 1280, 800));
        var versions = frame.Items.Select(i => i.Texture.Version).ToList();
        var moved = HdRenderer.Relayout(frame, new DisplayRectangle(40, 0, 640, 400));
        Assert.Equal(frame.Items.Select(i => i.Texture), moved.Items.Select(i => i.Texture));
        Assert.Equal(versions, moved.Items.Select(i => i.Texture.Version));
        Assert.Equal(frame.Items.Select(i => i.Filter), moved.Items.Select(i => i.Filter));
        Assert.Equal(frame.Items.Select(i => i.Placement), moved.Items.Select(i => i.Placement));
    }

    // ---- every kind of frame ----

    private static readonly string Font = Path.Combine(RepoRoot(), "src", "Darklands.Host.Sdl", "Resources", "DejaVuSansMono.ttf");

    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Darklands.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? ".";
    }

    /// <summary>The travel art of a pack: 16x12 footprints raised by 4 rows, a 9x8 atlas of 16x16 cells (as TravelArtTests').</summary>
    private const string Sidecar = """
        {
          "version": 1,
          "terrain": { "directory": "travel-art/PICS", "footprintPx": [16, 12], "extraTopPx": 4 },
          "traveller": { "atlas": "travel-art/traveller.png", "cellPx": [16, 16], "columns": 8, "rows": 9, "footPx": [8, 14],
                         "anchorIn13": [6.5, 13], "pixelsPerUnit": 1, "scalePermille": 1000, "layer": "aboveTerrain", "shadow": true }
        }
        """;

    /// <summary>
    /// A screen and a renderer of one kind of frame: no pack (the game's frame only), the plain map, the map with a replaced picture
    /// on the panel beside it (and so the overlay), the stock smooth travel of a pack's travel art with the traveller near the map's
    /// bottom-right corner (on a presentation clock that counts its readings), and a font pack's text over the frame.
    /// </summary>
    private static (Screen Screen, Func<HdRenderer> Renderer, Func<int> ClockReadings) Kind(Scratch scratch, string kind)
    {
        var readings = 0;
        switch (kind)
        {
            case "no pack":
            {
                var screen = new Screen();
                screen.Palette[Panel] = PanelColour;
                Array.Fill(screen.Pixels, Panel);
                return (screen, () => new HdRenderer(HdPack.Empty), () => readings);
            }
            case "plain map":
            {
                var (screen, pack) = MapScreen(scratch);
                return (screen, () => new HdRenderer(pack), () => readings);
            }
            case "map and a placed picture":
            {
                var (screen, _) = MapScreen(scratch);
                var picture = new RgbaImage(8, 8);
                Array.Fill(picture.Argb, Green);
                scratch.Png("test_hd-relayout-panel.png", picture);
                var pixels = new byte[8 * 8];
                Array.Fill(pixels, (byte)7);
                new Canvas(screen).Draw(new IndexedImage(8, 8, pixels, "test:hd-relayout-panel"), 20, 120);
                var pack = HdPack.Load(scratch.Path);
                return (screen, () => new HdRenderer(pack), () => readings);
            }
            case "smooth travel":
            {
                var (screen, pack) = MapScreen(scratch);
                var root = scratch.Path;
                File.WriteAllText(Path.Combine(root, HdPack.ManifestName), "{ \"name\": \"relayout\" }");
                File.WriteAllText(Path.Combine(root, TravelArt.FileName), Sidecar);
                var atlas = new RgbaImage(8 * 16, 9 * 16);
                for (var y = 0; y < atlas.Height; y++)
                {
                    for (var x = 0; x < atlas.Width; x++)
                    {
                        atlas.Argb[y * atlas.Width + x] = x % 16 is >= 4 and < 12 && y % 16 is >= 4 and < 14 ? 0xFFC08040u : 0u;
                    }
                }
                scratch.Png(Path.Combine("travel-art", "traveller.png"), atlas);
                var tree = MapIcons.Tile(9, 1);
                var companion = new RgbaImage(16, 16);
                Array.Fill(companion.Argb, Red);
                scratch.Png(Path.Combine("travel-art", "PICS", HdPack.Key(tree) + ".png"), companion);
                var marker = new RgbaImage(13, 13);
                Array.Fill(marker.Argb, 0xFFFFFFFFu);
                foreach (var frame in Enumerable.Range(0, 8))
                {
                    scratch.Png(HdPack.Key(MapIcons.Party(3, frame)) + ".png", marker);
                }
                var (ax, ay, aw, ah) = MapLayer.Area;
                var party = new MapLayerItem(ScreenOwners.IdOf(MapIcons.Party(3, 0), 13, 13), ax + aw - 15, ay + ah - 14, 13, 13);
                screen.MapLayer = screen.MapLayer! with { Items = [.. screen.MapLayer.Items, party] };
                var withArt = HdPack.Load(root);
                return (screen, () => new HdRenderer(withArt)
                {
                    TravelArt = TravelArtOptions.Standard,
                    PresentationClock = () => ++readings * 0.016,
                }, () => readings);
            }
            case "text":
            {
                var folder = Path.Combine(scratch.Path, "font");
                Directory.CreateDirectory(folder);
                File.Copy(Font, Path.Combine(folder, "mono.ttf"));
                File.WriteAllText(Path.Combine(folder, "slot1.json"), """{ "ttf": "mono.ttf", "size": 8, "spacing": 0 }""");
                var font = TtfFont.Load(Path.Combine(folder, "slot1.json"), out var problem);
                Assert.True(font is not null, problem);
                var screen = new Screen();
                screen.Palette[5] = 0xFF203040u;
                screen.Palette[15] = 0xFFFFFFFFu;
                var canvas = new Canvas(screen);
                canvas.Fill(0, 0, Screen.Width, Screen.Height, 5);
                new TextPainter(null!) { PackFont = font }.DrawCodes(canvas, 20, 30, [.. "Salzburg".Select(c => (int)c)], 15);
                return (screen, () => new HdRenderer(HdPack.Empty), () => readings);
            }
            default:
                throw new ArgumentException(kind);
        }
    }

    [Theory]
    [InlineData("no pack")]
    [InlineData("plain map")]
    [InlineData("map and a placed picture")]
    [InlineData("smooth travel")]
    [InlineData("text")]
    public void EveryKindOfFrameIsLaidOutAgainWhereAFreshRenderPutsIt(string kind)
    {
        using var scratch = new Scratch();
        var (screen, renderer, readings) = Kind(scratch, kind);
        var first = new DisplayRectangle(0, 0, 1280, 800);
        var frame = renderer().Render(screen, first);
        var versions = frame.Items.Select(i => i.Texture.Version).ToList();
        if (kind == "smooth travel")
        {
            Assert.True(readings() > 0, "the smooth traveller was not drawn on its clock");
        }
        foreach (var (x, y, width, height) in new[] { (0, 0, 1280, 800), (0, 0, 1000, 625), (37, 11, 960, 600), (96, 0, 1728, 1080), (0, 112, 1280, 800) })
        {
            var other = new DisplayRectangle(x, y, width, height);
            // laid out there and back: the clock of the smooth traveller not read (the frame keeps the pose it was sampled with)
            var clock = readings();
            var moved = HdRenderer.Relayout(frame, other);
            var back = HdRenderer.Relayout(moved, first);
            Assert.Equal(clock, readings());
            Assert.Equal(renderer().Render(screen, other).Items.Select(i => i.Destination), moved.Items.Select(i => i.Destination));
            Assert.Equal(frame.Items.Select(i => i.Destination), back.Items.Select(i => i.Destination));
        }
        // nothing drawn again into the frame's textures by the relayouts (the fresh renders had their own renderers)
        Assert.Equal(versions, frame.Items.Select(i => i.Texture.Version));
    }

    [Fact]
    public void TheScreenshotsLargePictureHasTheMapInItsArea()
    {
        // F12 renders the screen again on its own renderer at 4x and composes it (Host.Sdl Program, ScreenshotWriter): no relayout
        using var scratch = new Scratch();
        var (screen, pack) = MapScreen(scratch);
        var output = new DisplayRectangle(0, 0, 4 * Screen.Width, 4 * Screen.Height);
        var picture = FrameCompositor.Compose(new HdRenderer(pack).Render(screen, output), output.Width, output.Height);
        uint At(int sx, int sy) => picture.Argb[(sy * 4 + 2) * picture.Width + sx * 4 + 2] | 0xFF000000u;
        var (ax, ay, aw, ah) = MapLayer.Area;
        Assert.Equal(Red, At(ax + 10, ay + 8));
        Assert.Equal(Yellow, At(ax + aw - 10, ay + ah - 6));
        Assert.Equal(PanelColour, At(ax - 5, ay + 50));
        Assert.Equal(PanelColour, At(ax + 50, ay - 5));
    }
}
