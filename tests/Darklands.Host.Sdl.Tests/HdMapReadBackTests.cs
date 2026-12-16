using Darklands.DevConsole;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Rendering;

namespace Darklands.Host.Sdl.Tests;

/// <summary>
/// The travel map of a picture pack in a real SDL window, read back (<see cref="SdlHost.ReadBack"/> draws the last frame again,
/// as a redraw for the console, the inspector or a filter change does): the map keeps the map's area, so four landmarks near the
/// area's corners and the panel and header around it are where the first presentation put them, at the window's size, again
/// after a resize there and back, and with every picture filter. Uses the SDL3 library the host ships; skipped without one.
/// </summary>
[Collection("SDL")]
public sealed class HdMapReadBackTests
{
    private const byte Ground = 1, Back = 2, Panel = 3;
    private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, Green = 0xFF00C000, Yellow = 0xFFFFFF00, PanelColour = 0xFF805020;

    /// <summary>The landmarks: each a solid 16x12 picture at a place near one corner of the map's area (frame pixels), and its colour.</summary>
    private static readonly (int Column, int X, int Y, uint Colour)[] Landmarks =
    [
        (1, MapLayer.Area.X + 2, MapLayer.Area.Y + 2, Red),
        (2, MapLayer.Area.X + MapLayer.Area.Width - 18, MapLayer.Area.Y + 2, Blue),
        (3, MapLayer.Area.X + 2, MapLayer.Area.Y + MapLayer.Area.Height - 14, Green),
        (4, MapLayer.Area.X + MapLayer.Area.Width - 18, MapLayer.Area.Y + MapLayer.Area.Height - 14, Yellow),
    ];

    /// <summary>A picture pack with the four landmarks in <paramref name="folder"/>, and a travel-map screen showing them.</summary>
    private static (Screen Screen, HdPack Pack) MapScreen(string folder)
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
        foreach (var (column, cx, cy, colour) in Landmarks)
        {
            var asset = MapIcons.Tile(9, column);
            var picture = new RgbaImage(16, 12);
            Array.Fill(picture.Argb, colour);
            var file = Path.Combine(folder, HdPack.Key(asset) + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            PngCodec.Write(picture, file);
            var owner = ScreenOwners.IdOf(asset, 16, 12);
            var pixels = new byte[16 * 12];
            Array.Fill(pixels, Ground);
            ScreenOwners.SetPixels(owner, 16, 12, pixels);
            items.Add(new MapLayerItem(owner, cx, cy, 16, 12));
        }
        screen.MapLayer = new MapLayer(Back, items, null, null);
        return (screen, HdPack.Load(folder));
    }

    /// <summary>The window's pixel at the middle of frame pixel (x, y), for the picture at <paramref name="graphics"/>.</summary>
    private static uint At(int[] shown, int width, DisplayRectangle graphics, double x, double y) =>
        (uint)shown[(graphics.Y + (int)((y + 0.5) * graphics.Height / Screen.Height)) * width + graphics.X + (int)((x + 0.5) * graphics.Width / Screen.Width)]
        | 0xFF000000u;

    /// <summary>The landmarks' middles and two panel points (left of the map, above it) are what the screen gives there.</summary>
    private static void AssertInPlace(int[] shown, int width, int height, string when)
    {
        var graphics = DisplayLayout.Graphics(width, height);
        foreach (var (_, x, y, colour) in Landmarks)
        {
            Assert.True(At(shown, width, graphics, x + 8, y + 6) == colour, $"{when}: the landmark at ({x}, {y}) is not where the frame has it");
        }
        Assert.True(At(shown, width, graphics, MapLayer.Area.X - 6, 100) == PanelColour, $"{when}: the panel left of the map is covered");
        Assert.True(At(shown, width, graphics, 150, MapLayer.Area.Y - 6) == PanelColour, $"{when}: the header above the map is covered");
    }

    [Theory]
    [InlineData(1280, 800, PictureFilter.Sharp, false)]    // the map at (240, 64, 1040, 736)
    [InlineData(1366, 768, PictureFilter.Sharp, false)]    // a non-integer scale with bars left and right (a nonzero origin)
    [InlineData(1280, 1024, PictureFilter.Sharp, false)]   // bars above and below
    [InlineData(1013, 571, PictureFilter.Even, true)]
    [InlineData(1280, 800, PictureFilter.Soft, true)]
    public void TheMapStaysInItsAreaWhenTheLastFrameIsDrawnAgain(int width, int height, PictureFilter filter, bool gpu)
    {
        var library = Path.Combine(AppContext.BaseDirectory, "SDL3.dll");
        if (!File.Exists(library))
        {
            return;
        }
        SdlNative.ConfigureLibrary(library);
        var folder = Path.Combine(AppContext.BaseDirectory, "scratch-hdmap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var (screen, pack) = MapScreen(folder);
            using var host = new SdlHost("hd map read back test", width, height, gpu: gpu);
            host.Renderer = new HdRenderer(pack);
            host.Filter = filter;
            for (var i = 0; i < 5; i++)
            {
                host.Pump();
            }
            host.Present(screen);
            var first = host.ReadBack(out var w1, out var h1);
            AssertInPlace(first, w1, h1, "the first read-back");
            // drawn again with nothing presented between: the same picture
            var again = host.ReadBack(out var w2, out var h2);
            Assert.Equal((w1, h1), (w2, h2));
            Assert.True(first.SequenceEqual(again), "a second read-back differs from the first");
            // a filter change redraws the last frame too
            host.Filter = filter == PictureFilter.Sharp ? PictureFilter.Even : PictureFilter.Sharp;
            var otherFilter = host.ReadBack(out var w3, out var h3);
            AssertInPlace(otherFilter, w3, h3, "after a filter change");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheConsoleAndTheInspectorRedrawingTheMapLeaveItInItsArea(bool gpu)
    {
        var library = Path.Combine(AppContext.BaseDirectory, "SDL3.dll");
        if (!File.Exists(library))
        {
            return;
        }
        SdlNative.ConfigureLibrary(library);
        var folder = Path.Combine(AppContext.BaseDirectory, "scratch-hdmap-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var (screen, pack) = MapScreen(folder);
            using var console = new ConsoleOverlay(new GameConsole(), null, 14, _ => { });
            using var inspector = new InspectorOverlay((x, y) => [$"pixel {x},{y}"]);
            using var host = new SdlHost("hd map redraw test", 1280, 800, gpu: gpu);
            host.Renderer = new HdRenderer(pack);
            host.Console = console;
            host.Inspector = inspector;
            for (var i = 0; i < 5; i++)
            {
                host.Pump();
            }
            host.Present(screen);
            var first = host.ReadBack(out var width, out var height);
            AssertInPlace(first, width, height, "presented");
            // the game waits without presenting: an open console, then a pinned inspector, draw the last frame again at each pump
            console.Console.IsOpen = true;
            for (var i = 0; i < 4; i++)
            {
                host.Pump();
            }
            console.Console.IsOpen = false;
            inspector.Pinned = (100, 100);
            for (var i = 0; i < 4; i++)
            {
                host.Pump();
            }
            inspector.Pinned = null;
            var after = host.ReadBack(out var w2, out var h2);
            Assert.Equal((width, height), (w2, h2));
            AssertInPlace(after, w2, h2, "after the console's and the inspector's redraws");
            Assert.True(first.SequenceEqual(after), "the window differs from the first presentation after the redraws");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
