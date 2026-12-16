using Darklands.Platform;

namespace Darklands.Rendering.Tests;

/// <summary>
/// The travel map's tiles in picture packs (release 1.3, PACKS-Q2..Q7, MAPTILES-Q1/Q2): the <c>map</c> of a pack's manifest, the season
/// files, and the map layer the renderer draws the map's pictures in, in the map drawing's order with each picture's own outline.
/// </summary>
public sealed class MapTilesTests
{
    // ---- the manifest's "map" (design test 2) ----

    private static HdPack PackWith(Scratch scratch, string folder, string manifest, params string[] pictures)
    {
        var path = Path.Combine(scratch.Path, folder);
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, HdPack.ManifestName), manifest);
        foreach (var picture in pictures)
        {
            scratch.Png(Path.Combine(folder, picture), new RgbaImage(2, 2));
        }
        return HdPack.Load(path);
    }

    [Fact]
    public void WithoutAMapThePackDrawsTheOriginals16x12WithSeasonFiles()
    {
        using var scratch = new Scratch();
        var pack = PackWith(scratch, "plain", "{ \"name\": \"plain\" }");
        Assert.Equal(MapTiles.Original, pack.Map);
        Assert.True(pack.Map.Geometry.IsOriginal);
        Assert.Equal(MapSeasonMode.Files, pack.Map.Seasons);
        Assert.Empty(pack.Problems);
    }

    [Fact]
    public void ATileSizeGivesItsDefaultsForTheRowsTheShiftAndTheParty()
    {
        using var scratch = new Scratch();
        var g = PackWith(scratch, "big", "{ \"map\": { \"tile\": [32, 24] } }").Map.Geometry;
        Assert.Equal((32, 24, 8, 16, 26, 26), (g.CellWidth, g.CellHeight, g.RowStep, g.OddShift, g.PartyWidth, g.PartyHeight));
        var odd = PackWith(scratch, "odd", "{ \"map\": { \"tile\": [24, 18], \"rowStep\": 5, \"oddShift\": 10, \"party\": [20, 21], \"seasons\": \"palette\" } }").Map;
        Assert.Equal((24, 18, 5, 10, 20, 21), (odd.Geometry.CellWidth, odd.Geometry.CellHeight, odd.Geometry.RowStep, odd.Geometry.OddShift, odd.Geometry.PartyWidth, odd.Geometry.PartyHeight));
        Assert.Equal(MapSeasonMode.Palette, odd.Seasons);
    }

    [Theory]
    [InlineData("{ \"map\": { \"tile\": [33, 24] } }", "even")]                  // odd width
    [InlineData("{ \"map\": { \"tile\": [32, 25] } }", "multiple of 3")]         // height not a multiple of 3
    [InlineData("{ \"map\": { \"tile\": [264, 24] } }", "larger")]               // a cell wider than the area
    [InlineData("{ \"map\": { \"tile\": [6, 6] } }", "smaller")]                 // below 8x6
    [InlineData("{ \"map\": { \"tile\": [-2, 6] } }", "above 0")]
    [InlineData("{ \"map\": { \"tile\": \"32x24\" } }", "[width, height]")]       // wrong types
    [InlineData("{ \"map\": { \"tile\": [32.5, 24] } }", "[width, height]")]
    [InlineData("{ \"map\": { \"tile\": [32, 24], \"rowStep\": \"8\" } }", "whole number")]
    [InlineData("{ \"map\": { \"tile\": [32, 24], \"seasons\": \"tint\" } }", "\"files\" or \"palette\"")]
    [InlineData("{ \"map\": { \"rowStep\": 8 } }", "need a \"tile\"")]
    [InlineData("{ \"map\": [32, 24] }", "object")]
    public void ABadMapIsToldAndTheMapStays16x12(string manifest, string told)
    {
        using var scratch = new Scratch();
        var pack = PackWith(scratch, "bad", manifest);
        Assert.True(pack.Map.Geometry.IsOriginal);
        Assert.Contains(pack.Problems, p => p.Contains("\"map\"", StringComparison.Ordinal) && p.Contains(told, StringComparison.Ordinal));
    }

    [Fact]
    public void AnUnknownKeyOfTheMapIsToldAndTheRestKept()
    {
        using var scratch = new Scratch();
        var pack = PackWith(scratch, "extra", "{ \"map\": { \"tile\": [32, 24], \"zoom\": 2 } }");
        Assert.Equal(32, pack.Map.Geometry.CellWidth);
        Assert.Contains(pack.Problems, p => p.Contains("unknown key \"zoom\"", StringComparison.Ordinal));
    }

    [Fact]
    public void OfStackedPacksTheLastValidMapWins()
    {
        using var scratch = new Scratch();
        PackWith(scratch, "a", "{ \"map\": { \"tile\": [32, 24] } }");
        PackWith(scratch, "b", "{ \"map\": { \"tile\": [24, 18] } }");
        PackWith(scratch, "c", "{ \"map\": { \"tile\": [33, 18] } }");   // not valid: b's stays
        PackWith(scratch, "d", "{ \"name\": \"pictures only\" }");        // no map: b's stays
        var folders = new[] { "a", "b", "c", "d" }.Select(f => Path.Combine(scratch.Path, f)).ToList();
        Assert.Equal(24, HdPack.Load(folders).Map.Geometry.CellWidth);
        Assert.Equal(32, HdPack.Load(folders.Take(1).Concat(folders.Skip(3)).ToList()).Map.Geometry.CellWidth);
    }

    [Fact]
    public void ABiggerMapWarnsWhichIconsHaveNoPicture()
    {
        using var scratch = new Scratch();
        var all = MapIcons.All.ToList();
        var some = PackWith(scratch, "some", "{ \"map\": { \"tile\": [32, 24] } }", [.. all.Skip(3).Select(n => HdPack.Key(n) + ".png")]);
        var warning = Assert.Single(some.Problems, p => p.Contains("map icons have no picture", StringComparison.Ordinal));
        Assert.Contains($"3 of {all.Count}", warning, StringComparison.Ordinal);
        Assert.Contains("PICS/MAPICONS.PIC#R1C0.png", warning, StringComparison.Ordinal);
        // every icon there: no warning; 16x12: never (the original's own pictures show where the pack has none)
        Assert.DoesNotContain(PackWith(scratch, "every", "{ \"map\": { \"tile\": [32, 24] } }", [.. all.Select(n => HdPack.Key(n) + ".png")]).Problems,
            p => p.Contains("map icons", StringComparison.Ordinal));
        Assert.DoesNotContain(PackWith(scratch, "small", "{ }", "PICS/MAPICONS.PIC#r1c0.png").Problems, p => p.Contains("map icons", StringComparison.Ordinal));
    }

    [Fact]
    public void TheGeometryARecordingKeepsReadsBackTheSame()
    {
        var g = TileGeometry.Create(24, 18, 5, 10, (20, 21), out _)!;
        Assert.Equal("24x18/5/10/20x21", g.ToString());
        Assert.Equal(g, TileGeometry.Parse(g.ToString()));
        Assert.Equal(TileGeometry.Original, TileGeometry.Parse("16x12/4/8/13x13"));
        Assert.Null(TileGeometry.Parse("33x24/8/16/26x26"));   // a rule broken
        Assert.Null(TileGeometry.Parse("32x24"));
    }

    // ---- the season files (design test 6) ----

    [Theory]
    [InlineData(11, 31, "winter")]
    [InlineData(0, 1, "winter")]
    [InlineData(2, 31, "winter")]
    [InlineData(3, 10, "spring")]
    [InlineData(4, 1, null)]
    [InlineData(7, 31, null)]
    [InlineData(8, 2, null)]          // 1 and 2 September: the palette barely changes
    [InlineData(8, 3, "autumn1")]
    [InlineData(8, 5, "autumn2")]
    [InlineData(8, 7, "autumn3")]
    [InlineData(9, 15, "autumn")]
    [InlineData(10, 2, "autumn")]
    [InlineData(10, 3, "autumn4")]
    [InlineData(10, 4, "autumn5")]
    [InlineData(10, 30, "autumn6")]
    public void TheStepIsTheSeasonPalettesByMonthAndDay(int month, int day, string? step) => Assert.Equal(step, MapSeasons.StepOf(month, day));

    [Fact]
    public void AStepFallsBackToItsSeasonThenToTheBase()
    {
        Assert.Equal(["X.autumn2", "X.autumn", "X"], MapSeasons.Candidates("X", "autumn2"));
        Assert.Equal(["X.winter", "X"], MapSeasons.Candidates("X", "winter"));
        Assert.Equal(["X"], MapSeasons.Candidates("X", null));
    }

    // ---- the map layer (MAPTILES-Q2, design tests 5 and 6) ----

    private const byte Ground = 1, Back = 2;

    /// <summary>
    /// A screen with the map's colours and an icon of 16x12 whose own pixels are its bottom four rows only (a low icon, as most of the
    /// original's are): the frame shows those pixels, the area's other pixels are the map background's.
    /// </summary>
    private static (Screen Screen, int Owner) MapScreen(string asset)
    {
        var screen = new Screen();
        screen.Palette[Ground] = 0xFF406020;
        screen.Palette[Back] = 0xFF101010;
        var pixels = new byte[16 * 12];
        Array.Fill(pixels, Ground, 8 * 16, 4 * 16);
        var owner = ScreenOwners.IdOf(asset, 16, 12);
        ScreenOwners.SetPixels(owner, 16, 12, pixels);
        var background = ScreenOwners.IdOf(MapIcons.Background);
        var (x, y, w, h) = MapLayer.Area;
        for (var row = y; row < y + h; row++)
        {
            Array.Fill(screen.Pixels, Back, row * Screen.Width + x, w);
            Array.Fill(screen.Owners, background, row * Screen.Width + x, w);
        }
        return (screen, owner);
    }

    private static uint At(RgbaImage composed, int x, int y) => composed.Argb[y * composed.Width + x] | 0xFF000000u;

    private static RgbaImage Composed(HdPack pack, Screen screen) =>
        FrameCompositor.Compose(new HdRenderer(pack).Render(screen, new DisplayRectangle(0, 0, Screen.Width, Screen.Height)), Screen.Width, Screen.Height);

    private static RgbaImage Solid(int width, int height, uint argb, int opaqueFromRow = 0)
    {
        var image = new RgbaImage(width, height);
        for (var y = opaqueFromRow; y < height; y++)
        {
            Array.Fill(image.Argb, argb, y * width, width);
        }
        return image;
    }

    private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, White = 0xFFFFFFFF, Orange = 0xFFFF8000;

    [Fact]
    public void ATallerReplacementInAFrontRowCoversTheRowBehindIt()
    {
        using var scratch = new Scratch();
        // the back row's icon (row r) and the front row's (row r + 1, 4 pixels lower): both replaced, the front one opaque over its whole cell
        var (back, front) = (MapIcons.Tile(9, 1), MapIcons.Tile(9, 2));
        scratch.Png(HdPack.Key(back) + ".png", Solid(16, 12, Red));
        scratch.Png(HdPack.Key(front) + ".png", Solid(16, 12, Blue));
        var (screen, backOwner) = MapScreen(back);
        var frontOwner = MapScreen(front).Owner;
        screen.MapLayer = new MapLayer(Back, [new(backOwner, 100, 50, 16, 12), new(frontOwner, 100, 54, 16, 12)], null, null);
        var composed = Composed(HdPack.Load(scratch.Path), screen);
        Assert.Equal(Red, At(composed, 105, 51));      // the back picture's own outline: its whole cell, not the original's low pixels
        Assert.Equal(Blue, At(composed, 105, 55));     // the front row covers it where they overlap
        Assert.Equal(Blue, At(composed, 105, 65));
        Assert.Equal(0xFF101010u, At(composed, 125, 55));   // outside both: the background
    }

    [Fact]
    public void ATallerReplacementInABackRowIsCoveredByTheFrontRow()
    {
        using var scratch = new Scratch();
        // the back one opaque over its whole cell, the front one only in its bottom half (its own outline: transparent above)
        var (back, front) = (MapIcons.Tile(9, 3), MapIcons.Tile(9, 4));
        scratch.Png(HdPack.Key(back) + ".png", Solid(16, 12, Red));
        scratch.Png(HdPack.Key(front) + ".png", Solid(16, 12, Blue, opaqueFromRow: 6));
        var (screen, backOwner) = MapScreen(back);
        var frontOwner = MapScreen(front).Owner;
        screen.MapLayer = new MapLayer(Back, [new(backOwner, 100, 50, 16, 12), new(frontOwner, 100, 54, 16, 12)], null, null);
        var composed = Composed(HdPack.Load(scratch.Path), screen);
        Assert.Equal(Red, At(composed, 105, 57));      // the front picture is transparent there: the back one shows through
        Assert.Equal(Red, At(composed, 105, 59));      // down to the front picture's row 5
        Assert.Equal(Blue, At(composed, 105, 60));     // the front row covers it from its row 6 on, the back one's last lines included
        Assert.Equal(Blue, At(composed, 105, 61));
        Assert.Equal(Blue, At(composed, 105, 65));
    }

    [Fact]
    public void AnIconThePackDoesNotReplaceIsDrawnInItsPlaceInTheOrder()
    {
        using var scratch = new Scratch();
        var (replaced, original) = (MapIcons.Tile(9, 5), MapIcons.Tile(9, 6));
        scratch.Png(HdPack.Key(replaced) + ".png", Solid(16, 12, Red));
        var (screen, replacedOwner) = MapScreen(replaced);
        var originalOwner = MapScreen(original).Owner;
        // the original icon in front: its own low pixels cover the replacement, its transparent ones let it show
        screen.MapLayer = new MapLayer(Back, [new(replacedOwner, 100, 50, 16, 12), new(originalOwner, 100, 54, 16, 12)], null, null);
        var composed = Composed(HdPack.Load(scratch.Path), screen);
        Assert.Equal(Red, At(composed, 105, 60));      // the original's row 6: transparent
        Assert.Equal(0xFF406020u, At(composed, 105, 63));   // its row 9: its own colour
    }

    [Fact]
    public void WhatIsDrawnOverTheMapStaysOnTop()
    {
        using var scratch = new Scratch();
        var icon = MapIcons.Tile(9, 7);
        scratch.Png(HdPack.Key(icon) + ".png", Solid(16, 12, Red));
        var (screen, owner) = MapScreen(icon);
        screen.MapLayer = new MapLayer(Back, [new(owner, 100, 50, 16, 12)], null, null);
        // a letter of the coordinates (no owner) and a message box's pixel over the map
        screen.Palette[7] = White;
        screen.Pixels[52 * Screen.Width + 104] = 7;
        screen.Owners[52 * Screen.Width + 104] = 0;
        var composed = Composed(HdPack.Load(scratch.Path), screen);
        Assert.Equal(White, At(composed, 104, 52));
        Assert.Equal(Red, At(composed, 105, 52));
    }

    [Fact]
    public void WithoutAReplacedIconTheFrameIsShownAsItIs()
    {
        using var scratch = new Scratch();
        scratch.Png("unrelated.png", Solid(2, 2, Red));
        var (screen, owner) = MapScreen(MapIcons.Tile(9, 8));
        screen.MapLayer = new MapLayer(Back, [new(owner, 100, 50, 16, 12)], null, null);
        var frame = new HdRenderer(HdPack.Load(scratch.Path)).Render(screen, new DisplayRectangle(0, 0, Screen.Width, Screen.Height));
        Assert.Single(frame.Items);
    }

    [Fact]
    public void TheSeasonFileIsPickedByStepThenSeasonThenTheBase()
    {
        using var scratch = new Scratch();
        var (both, baseOnly) = (MapIcons.Tile(10, 1), MapIcons.Tile(10, 2));
        scratch.Png(HdPack.Key(both) + ".png", Solid(16, 12, Red));
        scratch.Png(HdPack.Key(both) + ".winter.png", Solid(16, 12, White));
        scratch.Png(HdPack.Key(both) + ".autumn.png", Solid(16, 12, Orange));
        scratch.Png(HdPack.Key(both) + ".autumn2.png", Solid(16, 12, Blue));
        scratch.Png(HdPack.Key(baseOnly) + ".png", Solid(16, 12, Red));
        var pack = HdPack.Load(scratch.Path);
        uint Shown(string icon, string? step)
        {
            var (screen, owner) = MapScreen(icon);
            screen.MapLayer = new MapLayer(Back, [new(owner, 100, 50, 16, 12)], step, null);
            return At(Composed(pack, screen), 105, 55);
        }
        Assert.Equal(Red, Shown(both, null));
        Assert.Equal(White, Shown(both, "winter"));
        Assert.Equal(Blue, Shown(both, "autumn2"));      // the step's own file
        Assert.Equal(Orange, Shown(both, "autumn3"));    // no step file: the season's
        Assert.Equal(Red, Shown(both, "spring"));        // no season file: the base
        Assert.Equal(Red, Shown(baseOnly, "winter"));    // no season files at all: the base all year
    }

    [Fact]
    public void WithSeasonFilesAPictureIsNeverRecoloured()
    {
        using var scratch = new Scratch();
        var icon = MapIcons.Tile(10, 3);
        scratch.Png(HdPack.Key(icon) + ".png", Solid(16, 12, Red));
        var (screen, owner) = MapScreen(icon);
        var own = (uint[])screen.Palette.Clone();
        screen.Palette[Ground] = 0xFFE0E0F0;   // the winter's change of the icon's colour
        screen.MapLayer = new MapLayer(Back, [new(owner, 100, 50, 16, 12)], "winter", null);
        Assert.Equal(Red, At(Composed(HdPack.Load(scratch.Path), screen), 105, 61));
        // a pack whose seasons follow the palette: the same picture goes through the colour fit
        screen.MapLayer = new MapLayer(Back, [new(owner, 100, 50, 16, 12)], null, own);
        Assert.NotEqual(Red, At(Composed(HdPack.Load(scratch.Path), screen), 105, 61));
    }
}
