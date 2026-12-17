using Darklands.Platform;

namespace Darklands.Rendering.Tests;

/// <summary>
/// A picture pack's optional travel art (travel-art.json, docs/PACKS.md "Travel art"; DESIGN-canopy-travel-art-2026-12-16): the
/// sidecar's checks and fallbacks, taller terrain drawn from the cell's bottom up, one traveller over the map with its shadow, its
/// smooth movement on the renderer's own clock, and partial repaints equal to full ones. Every fixture is synthetic: small solid
/// pictures made here.
/// </summary>
public sealed partial class TravelArtTests
{
    private const uint Red = 0xFFFF0000, Blue = 0xFF0000FF, Orange = 0xFFFF8000, White = 0xFFFFFFFF, Green = 0xFF00A000;
    private const byte Back = 2;
    private const uint Background = 0xFF101010;

    // the terrain icon the fixtures replace, and a second one
    private static readonly string Tree = MapIcons.Tile(9, 0), Hill = MapIcons.Tile(10, 0);

    // ---- fixtures ----

    /// <summary>The sidecar of the fixtures: 16x12 footprints raised by 4 rows (16x16 companions), a 9x8 atlas of 16x16 cells.</summary>
    private const string Sidecar = """
        {
          "version": 1,
          "terrain": { "directory": "travel-art/PICS", "footprintPx": [16, 12], "extraTopPx": 4 },
          "traveller": { "atlas": "travel-art/traveller.png", "cellPx": [16, 16], "columns": 8, "rows": 9, "footPx": [8, 14],
                         "anchorIn13": [6.5, 13], "pixelsPerUnit": 1, "scalePermille": 1000, "layer": "aboveTerrain", "shadow": true }
        }
        """;

    /// <summary>
    /// A picture layer in <paramref name="folder"/>: the tree red, its winter file green, the party's poses of rows 0, 1, 3, 7 and 9
    /// white; with <paramref name="sidecar"/>, the tree's companions (orange top, blue footprint), its winter companion and the atlas.
    /// </summary>
    private static string Layer(Scratch scratch, string folder, string? sidecar = Sidecar, bool party = true, bool winter = true)
    {
        var root = Path.Combine(scratch.Path, folder);
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, HdPack.ManifestName), "{ \"name\": \"" + folder + "\" }");
        scratch.Png(Path.Combine(folder, HdPack.Key(Tree) + ".png"), Solid(16, 12, Red));
        if (winter)
        {
            scratch.Png(Path.Combine(folder, HdPack.Key(Tree) + ".winter.png"), Solid(16, 12, Green));
        }
        if (party)
        {
            foreach (var heading in new[] { 0, 1, 3, 7, 9 })
            {
                for (var frame = 0; frame < 8; frame++)
                {
                    scratch.Png(Path.Combine(folder, HdPack.Key(MapIcons.Party(heading, frame)) + ".png"), Solid(13, 13, White));
                }
            }
        }
        if (sidecar is not null)
        {
            File.WriteAllText(Path.Combine(root, TravelArt.FileName), sidecar);
            var name = Path.GetFileName(HdPack.Key(Tree));
            scratch.Png(Path.Combine(folder, "travel-art", "PICS", name + ".png"), Companion(Blue));
            if (winter)
            {
                scratch.Png(Path.Combine(folder, "travel-art", "PICS", name + ".winter.png"), Companion(White));
            }
            scratch.Png(Path.Combine(folder, "travel-art", "traveller.png"), Atlas());
        }
        return root;
    }

    private static RgbaImage Solid(int width, int height, uint argb)
    {
        var image = new RgbaImage(width, height);
        Array.Fill(image.Argb, argb);
        return image;
    }

    // a 16x16 companion: the 16x12 footprint in its colour, the 4 rows above it orange
    private static RgbaImage Companion(uint footprint)
    {
        var image = Solid(16, 16, footprint);
        Array.Fill(image.Argb, Orange, 0, 4 * 16);
        return image;
    }

    /// <summary>The colour of the figure of atlas cell (row, column): blue 0xC0, red by row, green by column.</summary>
    private static uint Figure(int row, int column) => 0xFF0000C0u | (uint)(0x10 * row + 0x08) << 16 | (uint)(0x10 * column + 0x40) << 8;

    // the atlas: in each 16x16 cell a solid figure at columns 4..11, rows 4..13 (the boots at row 14), transparent around it
    private static RgbaImage Atlas()
    {
        var atlas = new RgbaImage(8 * 16, 9 * 16);
        for (var row = 0; row < 9; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                for (var y = 4; y < 14; y++)
                {
                    Array.Fill(atlas.Argb, Figure(row, column), (row * 16 + y) * atlas.Width + column * 16 + 4, 8);
                }
            }
        }
        return atlas;
    }

    private static int Owner(string asset, int width, int height) => ScreenOwners.IdOf(asset, width, height);

    private static MapLayerItem Item(string asset, int x, int y, int width = 16, int height = 12) => new(Owner(asset, width, height), x, y, width, height);

    private static MapLayerItem Party(int heading, int frame, int x, int y, int size = 13) => Item(MapIcons.Party(heading, frame), x, y, size, size);

    private static Screen MapScreen(MapLayer layer)
    {
        var screen = new Screen();
        screen.Palette[Back] = Background;
        var background = ScreenOwners.IdOf(MapIcons.Background);
        var (x, y, w, h) = MapLayer.Area;
        for (var row = y; row < y + h; row++)
        {
            Array.Fill(screen.Pixels, Back, row * Screen.Width + x, w);
            Array.Fill(screen.Owners, background, row * Screen.Width + x, w);
        }
        screen.MapLayer = layer;
        return screen;
    }

    private static MapLayer Map(params MapLayerItem[] items) => new(Back, items, null, null);

    /// <summary>The map layer's texture (the map's area at <paramref name="scale"/>), copied.</summary>
    private static RgbaImage Texture(HdRenderer renderer, MapLayer layer, int scale = 1)
    {
        var frame = renderer.Render(MapScreen(layer), new DisplayRectangle(0, 0, Screen.Width * scale, Screen.Height * scale));
        var texture = frame.Items[1].Texture;
        return new RgbaImage(texture.Width, texture.Height, (uint[])texture.Argb.Clone());
    }

    // a frame pixel of the texture at scale 1 (its top-left at the area's corner)
    private static uint At(RgbaImage texture, int x, int y, int scale = 1) => texture.Argb[(y - 16) * scale * texture.Width + (x - 60) * scale];

    /// <summary>The figures in a texture: each atlas cell's colour found, with the top-left of its solid pixels in frame pixels (scale 1).</summary>
    private static List<(int Row, int Column, int X, int Y)> Figures(RgbaImage texture)
    {
        var found = new List<(int, int, int, int)>();
        for (var row = 0; row < 9; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                var index = Array.IndexOf(texture.Argb, Figure(row, column));
                if (index >= 0)
                {
                    found.Add((row, column, index % texture.Width + 60, index / texture.Width + 16));
                }
            }
        }
        return found;
    }

    private static HdRenderer Renderer(HdPack pack, TravelArtOptions? options = null, Func<double>? clock = null) =>
        new(pack) { TravelArt = options ?? TravelArtOptions.Standard, PresentationClock = clock };

    // ---- the sidecar ----

    [Fact]
    public void AValidSidecarGivesBothPartsAndNoProblem()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        Assert.Empty(pack.Problems);
        Assert.Equal(MapTiles.Original, pack.Map);          // the sidecar never declares the map
        var art = TravelArt.Read(pack.Folder!, []);
        Assert.Equal(2, art!.Terrain!.Count);
        Assert.Equal(4, art.Terrain.Raise(16, 12));
        Assert.Equal(8, art.Terrain.Raise(32, 24));
        Assert.Null(art.Terrain.Raise(16, 16));             // another shape: the standard picture
        Assert.Equal(1, art.Traveller!.ColumnsPerFrame);
    }

    [Theory]
    [InlineData("{ \"version\": 2, \"terrain\": {} }", "\"version\" must be 1")]
    [InlineData("{ \"terrain\": {} }", "\"version\" must be 1")]
    [InlineData("{ \"version\": 1, ", "ignored")]
    [InlineData("[1]", "top level must be an object")]
    public void ASidecarThisBuildCannotReadIsToldAndIgnoredWhole(string sidecar, string told)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art", sidecar));
        Assert.Contains(pack.Problems, p => p.Contains(told, StringComparison.Ordinal));
        // the standard tree, no raise, the standard party
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(3, 0, 130, 50)));
        Assert.Equal(Red, At(texture, 105, 50));
        Assert.Equal(Background, At(texture, 105, 49));
        Assert.Equal(White, At(texture, 135, 55));
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("PICS")]
    [InlineData("C:/elsewhere")]
    [InlineData("missing")]
    public void ABadTerrainFolderLeavesTheTerrainStandardAndTheTravellerWorking(string directory)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art", Sidecar.Replace("travel-art/PICS", directory, StringComparison.Ordinal)));
        Assert.Contains(pack.Problems, p => p.Contains("\"terrain\"", StringComparison.Ordinal));
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(3, 0, 130, 50)));
        Assert.Equal(Red, At(texture, 105, 50));
        Assert.Equal(Background, At(texture, 105, 49));
        Assert.Single(Figures(texture));
    }

    [Theory]
    [InlineData("\"columns\": 8", "\"columns\": 7")]
    [InlineData("\"rows\": 9", "\"rows\": 10")]
    [InlineData("\"cellPx\": [16, 16]", "\"cellPx\": [16, 15]")]
    [InlineData("\"anchorIn13\": [6.5, 13]", "\"anchorIn13\": [6.5, 14]")]
    [InlineData("\"scalePermille\": 1000", "\"scalePermille\": 0")]
    [InlineData("\"layer\": \"aboveTerrain\"", "\"layer\": \"behindTerrain\"")]
    [InlineData("\"atlas\": \"travel-art/traveller.png\"", "\"atlas\": \"../traveller.png\"")]
    public void ABadTravellerLeavesTheStandardPosesAndTheTerrainWorking(string from, string to)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art", Sidecar.Replace(from, to, StringComparison.Ordinal)));
        Assert.Contains(pack.Problems, p => p.Contains("\"traveller\"", StringComparison.Ordinal));
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(3, 0, 130, 50)));
        Assert.Equal(Orange, At(texture, 105, 47));         // the taller tree still raised
        Assert.Equal(White, At(texture, 135, 55));          // the standard party
        Assert.Empty(Figures(texture));
    }

    [Fact]
    public void UnknownKeysAreToldAndTheRestKept()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art", Sidecar.Replace("\"version\": 1,", "\"version\": 1, \"sky\": true,", StringComparison.Ordinal)));
        Assert.Contains(pack.Problems, p => p.Contains("unknown key \"sky\"", StringComparison.Ordinal));
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(3, 0, 130, 50)));
        Assert.Equal(Orange, At(texture, 105, 47));
        Assert.Single(Figures(texture));
    }

    [Fact]
    public void AnAtlasThatCannotBeDecodedIsToldOnceAndTheStandardPosesAreDrawn()
    {
        using var scratch = new Scratch();
        var root = Layer(scratch, "art");
        // the right header (8x9 cells of 16x16), a broken body
        var atlas = Path.Combine(root, "travel-art", "traveller.png");
        var bytes = File.ReadAllBytes(atlas);
        File.WriteAllBytes(atlas, bytes[..40]);
        var pack = HdPack.Load(root);
        var renderer = Renderer(pack);
        var texture = Texture(renderer, Map(Party(3, 0, 130, 50)));
        Texture(renderer, Map(Party(3, 1, 131, 50)));
        Assert.Equal(White, At(texture, 135, 55));
        Assert.Single(pack.Problems, p => p.Contains("traveller", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACompanionOfAnotherSizeIsToldOnceAndTheStandardPictureDrawn(bool preload)
    {
        // the size is checked from the file's header whichever reads it first, the drawing or the pack's preload
        using var scratch = new Scratch();
        var root = Layer(scratch, "art");
        scratch.Png(Path.Combine("art", "travel-art", "PICS", Path.GetFileName(HdPack.Key(Tree)) + ".png"), Solid(16, 12, Blue));
        var pack = HdPack.Load(root);
        if (preload)
        {
            await pack.PreloadAsync();
        }
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50)));
        Texture(new HdRenderer(pack), Map(Item(Tree, 100, 50)));
        Texture(Renderer(pack), Map(Item(Tree, 100, 50), Item(Tree, 116, 50)));
        Assert.Equal(Red, At(texture, 105, 50));
        Assert.Equal(Background, At(texture, 105, 49));
        Assert.Single(pack.Problems, p => p.Contains("16x12, not 16x16", StringComparison.Ordinal));
        Assert.Single(pack.Problems);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAtlasOfAnotherSizeIsToldOnceAndTheStandardPosesDrawn(bool preload)
    {
        // the sidecar refuses the atlas by its header when the pack loads; the preload then does not read it either
        using var scratch = new Scratch();
        var root = Layer(scratch, "art");
        scratch.Png(Path.Combine("art", "travel-art", "traveller.png"), Solid(128, 140, Red));
        var pack = HdPack.Load(root);
        if (preload)
        {
            await pack.PreloadAsync();
        }
        var renderer = Renderer(pack);
        var texture = Texture(renderer, Map(Party(3, 0, 130, 50)));
        Texture(renderer, Map(Party(3, 1, 131, 50)));
        Texture(Renderer(pack), Map(Party(3, 2, 132, 50)));
        Assert.Equal(White, At(texture, 135, 55));
        Assert.Empty(Figures(texture));
        Assert.Single(pack.Problems, p => p.Contains("is 128x140, not 128x144", StringComparison.Ordinal));
        Assert.Single(pack.Problems);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnAtlasChangedOnDiskAfterLoadingIsRefusedByItsHeaderOnce(bool preload)
    {
        // a pack whose atlas was right when it was read and has another size when it is first drawn or preloaded
        using var scratch = new Scratch();
        var root = Layer(scratch, "art");
        var pack = HdPack.Load(root);
        Assert.Empty(pack.Problems);
        scratch.Png(Path.Combine("art", "travel-art", "traveller.png"), Solid(128, 140, Red));
        if (preload)
        {
            await pack.PreloadAsync();
        }
        var renderer = Renderer(pack);
        var texture = Texture(renderer, Map(Party(3, 0, 130, 50)));
        Texture(renderer, Map(Party(3, 1, 131, 50)));
        Texture(Renderer(pack), Map(Party(3, 2, 132, 50)));
        Assert.Equal(White, At(texture, 135, 55));
        Assert.Empty(Figures(texture));
        Assert.Single(pack.Problems, p => p.Contains("the traveller's atlas is 128x140, not 128x144", StringComparison.Ordinal));
        Assert.Single(pack.Problems);
    }

    [Fact]
    public void TheDocumentedExampleLoadsWithoutAProblemAndRaisesItsTree()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        var example = Path.Combine(root!.FullName, "docs", "travel-art-example");
        var pack = HdPack.Load(example);
        Assert.Empty(pack.Problems);
        var art = TravelArt.Read(example, []);
        Assert.Equal(1, art!.Terrain!.Count);
        Assert.NotNull(art.Traveller);
        var texture = Texture(Renderer(pack), Map(Item(MapIcons.Tile(9, 0), 100, 50), Party(1, 0, 130, 50)));
        Assert.NotEqual(Background, At(texture, 107, 47));  // the crown above the cell
        Assert.NotEqual(Background, At(texture, 107, 61));  // the ground at the cell's bottom
        Assert.Equal(Background, At(texture, 107, 62));
    }

    // ---- the standard drawing is unchanged ----

    [Fact]
    public void WithoutTravelArtTheOptionsChangeNothing()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "plain", sidecar: null));
        var layer = Map(Item(Tree, 100, 50), Party(3, 2, 104, 46), Item(Tree, 108, 54), Item(Hill, 80, 196));
        foreach (var scale in new[] { 1, 2 })
        {
            var standard = Texture(new HdRenderer(pack), layer, scale);
            Assert.Equal(standard.Argb, Texture(Renderer(pack, TravelArtOptions.Standard, () => 5), layer, scale).Argb);
            Assert.Equal(standard.Argb, Texture(Renderer(pack, TravelArtOptions.Off), layer, scale).Argb);
        }
    }

    [Fact]
    public void WithEveryOptionOffAPackWithTravelArtDrawsAsWithout()
    {
        using var scratch = new Scratch();
        var with = HdPack.Load(Layer(scratch, "with"));
        var without = HdPack.Load(Layer(scratch, "without", sidecar: null));
        var layer = Map(Item(Tree, 100, 50), Party(3, 2, 104, 46), Item(Tree, 108, 54));
        foreach (var scale in new[] { 1, 2 })
        {
            Assert.Equal(Texture(new HdRenderer(without), layer, scale).Argb, Texture(Renderer(with, TravelArtOptions.Off), layer, scale).Argb);
        }
        // terrain alone: the standard party in the original order; traveller alone: standard terrain
        var terrainOnly = Texture(Renderer(with, new TravelArtOptions(true, false, true)), layer);
        Assert.Empty(Figures(terrainOnly));
        Assert.Equal(Orange, At(terrainOnly, 101, 47));
        var travellerOnly = Texture(Renderer(with, new TravelArtOptions(false, true, true)), layer);
        Assert.Single(Figures(travellerOnly));
        Assert.Equal(Background, At(travellerOnly, 101, 49));
    }

    // ---- taller terrain ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ATallerPictureKeepsTheCellsBottomAndRisesAboveIt(int cells)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var (w, h, raise) = (16 * cells, 12 * cells, 4 * cells);
        foreach (var scale in new[] { 1, 2 })
        {
            var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 60, w, h)), scale);
            Assert.Equal(Background, At(texture, 105, 60 - raise - 1, scale));
            Assert.Equal(Orange, At(texture, 105, 60 - raise, scale));
            Assert.Equal(Orange, At(texture, 105, 59, scale));
            Assert.Equal(Blue, At(texture, 105, 60, scale));
            Assert.Equal(Blue, At(texture, 105, 60 + h - 1, scale));
            Assert.Equal(Background, At(texture, 105, 60 + h, scale));
            Assert.Equal(Background, At(texture, 100 + w, 60, scale));
        }
    }

    [Fact]
    public void ATallerPictureKeepsItsPlaceInTheOrder()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        // a tree in the row in front (4 lower): its raised top covers the back tree's footprint
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Item(Tree, 100, 54)));
        Assert.Equal(Orange, At(texture, 105, 47));         // the back tree's top
        Assert.Equal(Orange, At(texture, 105, 51));         // the front tree's top over the back tree's footprint
        Assert.Equal(Blue, At(texture, 105, 54));
    }

    [Fact]
    public void TheTopOfABaseBelowTheAreaShows()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 200)));
        Assert.Equal(Orange, At(texture, 105, 196));
        Assert.Equal(Orange, At(texture, 105, 199));
        // without the art nothing of it is drawn
        Assert.Equal(Background, At(Texture(Renderer(pack, TravelArtOptions.Off), Map(Item(Tree, 100, 200))), 105, 199));
    }

    [Fact]
    public void TheCompanionIsTheOneOfTheSeasonFileThatWon()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var winter = Texture(Renderer(pack), new MapLayer(Back, [Item(Tree, 100, 50)], "winter", null));
        Assert.Equal(White, At(winter, 105, 50));           // the winter companion
        Assert.Equal(Orange, At(winter, 105, 47));
        // autumn: no autumn file, the base picture and the base companion
        var autumn = Texture(Renderer(pack), new MapLayer(Back, [Item(Tree, 100, 50)], "autumn2", null));
        Assert.Equal(Blue, At(autumn, 105, 50));
    }

    [Fact]
    public void ALaterStandardPictureWinsOverAnEarlierTallerOne()
    {
        using var scratch = new Scratch();
        var art = Layer(scratch, "art");
        // a later pack with its own winter tree and no travel art
        var later = Layer(scratch, "later", sidecar: null, party: false, winter: false);
        scratch.Png(Path.Combine("later", HdPack.Key(Tree) + ".winter.png"), Solid(16, 12, Red));
        File.Delete(Path.Combine(later, HdPack.Key(Tree) + ".png"));
        var pack = HdPack.Load([art, later]);
        var winter = Texture(Renderer(pack), new MapLayer(Back, [Item(Tree, 100, 50)], "winter", null));
        Assert.Equal(Red, At(winter, 105, 50));             // the later standard picture, never the earlier companion
        Assert.Equal(Background, At(winter, 105, 49));
        // summer: the later pack has no base tree, the earlier pair stays whole
        var summer = Texture(Renderer(pack), Map(Item(Tree, 100, 50)));
        Assert.Equal(Blue, At(summer, 105, 50));
        Assert.Equal(Orange, At(summer, 105, 47));
    }

    [Fact]
    public void AnUnrelatedLaterPackLeavesTheTravelArtIntact()
    {
        using var scratch = new Scratch();
        var art = Layer(scratch, "art");
        var other = Path.Combine(scratch.Path, "other");
        scratch.Png(Path.Combine("other", HdPack.Key(Hill) + ".png"), Solid(16, 12, Green));
        var pack = HdPack.Load([art, other]);
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Item(Hill, 140, 50), Party(3, 0, 120, 50)));
        Assert.Equal(Orange, At(texture, 105, 47));
        Assert.Equal(Green, At(texture, 145, 50));
        Assert.Single(Figures(texture));
    }

    [Fact]
    public void WithPaletteSeasonsTheStandardPictureIsDrawn()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var texture = Texture(Renderer(pack), new MapLayer(Back, [Item(Tree, 100, 50)], null, new uint[256]));
        Assert.Equal(Background, At(texture, 105, 49));
    }

    [Fact]
    public void ASpec1ModsPicturesFolderCarriesItsTravelArt()
    {
        using var scratch = new Scratch();
        var mod = Path.Combine(scratch.Path, "wayside");
        Directory.CreateDirectory(mod);
        File.WriteAllText(Path.Combine(mod, "mod.json"), "{ \"spec\": 1 }");
        var pictures = Layer(scratch, Path.Combine("wayside", "pictures"));
        var pack = HdPack.Load([pictures]);
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(3, 0, 120, 50)));
        Assert.Equal(Orange, At(texture, 105, 47));
        Assert.Single(Figures(texture));
    }

    // ---- the traveller ----

    [Fact]
    public void TheTravellerIsDrawnOnceOverEveryMapPicture()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        // the party listed twice (as the original draws it between rows), a tree in front of it after it
        var layer = Map(Item(Tree, 100, 50), Party(3, 2, 104, 46), Item(Tree, 108, 54), Party(3, 2, 104, 46), Item(Tree, 100, 58));
        var texture = Texture(Renderer(pack), layer);
        var figure = Assert.Single(Figures(texture));
        Assert.Equal((3, 2), (figure.Row, figure.Column));
        // corner (104 + 6.5 - 8, 46 + 13 - 14) = (102.5, 45); the solid figure from cell column 4, row 4
        Assert.Equal((107, 49), (figure.X, figure.Y));
        Assert.DoesNotContain(White, texture.Argb);         // no standard marker left
        Assert.Equal(Figure(3, 2), At(texture, 108, 56));   // over the front tree
    }

    [Theory]
    [InlineData(9, 0)]      // waiting: the original's own row
    [InlineData(5, 0)]      // a direction the pack does not replace
    public void TheStandardSpriteStaysWhereTheAtlasDoesNotApply(int heading, int frame)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var texture = Texture(Renderer(pack), Map(Item(Tree, 100, 50), Party(heading, frame, 130, 50)));
        Assert.Empty(Figures(texture));
        Assert.Equal(heading == 9 ? White : Background, At(texture, 135, 55));
    }

    [Fact]
    public void AnUnsupportedPartyRectangleKeepsItsMarker()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var texture = Texture(Renderer(pack), Map(Item(MapIcons.Party(3, 0), 130, 50, 13, 10)));
        Assert.Empty(Figures(texture));
        Assert.Equal(White, At(texture, 135, 55));
    }

    [Fact]
    public void ALaterPackOverridingAnyPoseKeepsTheStandardPoses()
    {
        using var scratch = new Scratch();
        var art = Layer(scratch, "art");
        scratch.Png(Path.Combine("later", HdPack.Key(MapIcons.Party(7, 3)) + ".png"), Solid(13, 13, Green));
        var pack = HdPack.Load([art, Path.Combine(scratch.Path, "later")]);
        var texture = Texture(Renderer(pack), Map(Party(3, 0, 130, 50)));
        Assert.Empty(Figures(texture));
        Assert.Equal(White, At(texture, 135, 55));
    }

    [Fact]
    public void TheShadowDarkensTheGroundUnderTheFeetOnly()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var layer = Map(Item(Tree, 100, 50), Item(Tree, 116, 50), Party(3, 0, 104, 46));
        var lit = Texture(Renderer(pack, new TravelArtOptions(true, true, false)), layer);
        var shaded = Texture(Renderer(pack), layer);
        var differ = Enumerable.Range(0, lit.Argb.Length).Where(i => lit.Argb[i] != shaded.Argb[i]).ToList();
        Assert.NotEmpty(differ);
        // every darkened pixel is inside the figure's 16x16 cell at (102.5, 45) and lower half, and darker
        foreach (var i in differ)
        {
            var (x, y) = (i % lit.Width + 60, i / lit.Width + 16);
            Assert.InRange(x, 102, 119);
            Assert.InRange(y, 45, 61);
            Assert.True((shaded.Argb[i] & 0xFF) <= (lit.Argb[i] & 0xFF) && (shaded.Argb[i] >> 8 & 0xFF) <= (lit.Argb[i] >> 8 & 0xFF));
        }
        // the figure is drawn over its shadow
        Assert.Equal(Figure(3, 0), At(shaded, 107, 52));
    }

    /// <summary>
    /// A pack whose 112x128 atlas cells have the boots on the cell's top row (footPx [56, 0], a valid foot): the figure low in each
    /// cell, nothing opaque in the shadow's ground search near the boots; with <paramref name="above"/>, the bottom rows of every cell
    /// of atlas row 2 opaque over that search's columns (directly above the cells of row 3).
    /// </summary>
    private static HdPack TopFootPack(Scratch scratch, string folder, bool above)
    {
        var sidecar = Sidecar.Replace("\"cellPx\": [16, 16]", "\"cellPx\": [112, 128]", StringComparison.Ordinal)
            .Replace("\"footPx\": [8, 14]", "\"footPx\": [56, 0]", StringComparison.Ordinal)
            .Replace("\"anchorIn13\": [6.5, 13]", "\"anchorIn13\": [6.5, 0]", StringComparison.Ordinal)
            .Replace("\"pixelsPerUnit\": 1", "\"pixelsPerUnit\": 8", StringComparison.Ordinal);
        var root = Layer(scratch, folder, sidecar);
        var atlas = new RgbaImage(8 * 112, 9 * 128);
        for (var row = 0; row < 9; row++)
        {
            for (var column = 0; column < 8; column++)
            {
                for (var y = 40; y < 100; y++)
                {
                    Array.Fill(atlas.Argb, Figure(row, column), (row * 128 + y) * atlas.Width + column * 112 + 40, 32);
                }
                if (above && row == 2)
                {
                    for (var y = 118; y < 128; y++)
                    {
                        Array.Fill(atlas.Argb, Orange, (row * 128 + y) * atlas.Width + column * 112 + 20, 72);
                    }
                }
            }
        }
        scratch.Png(Path.Combine(folder, "travel-art", "traveller.png"), atlas);
        var pack = HdPack.Load(root);
        Assert.Empty(pack.Problems);
        return pack;
    }

    [Fact]
    public void ABootsOnTheTopRowShadowOfTheAtlassFirstRowStaysInsideItsCell()
    {
        // atlas row 0 (the standing poses): the ground search would start above the atlas itself
        using var scratch = new Scratch();
        var pack = TopFootPack(scratch, "art", above: false);
        var layer = Map(Item(Tree, 100, 50), Item(Tree, 116, 50), Item(Tree, 132, 50), Party(0, 0, 110, 40));
        var lit = Texture(Renderer(pack, new TravelArtOptions(true, true, false)), layer);
        var shaded = Texture(Renderer(pack), layer);
        Assert.NotEqual(lit.Argb, shaded.Argb);
    }

    [Fact]
    public void ABootsOnTheTopRowShadowNeverReadsTheAtlasCellAboveIt()
    {
        // atlas row 3 (heading 3) under a row 2 whose cells end in opaque rows: the shadow and the figure are the same as with a
        //   transparent row 2
        using var scratch = new Scratch();
        var plain = TopFootPack(scratch, "plain", above: false);
        var opaqueAbove = TopFootPack(scratch, "above", above: true);
        var layer = Map(Item(Tree, 100, 50), Item(Tree, 116, 50), Item(Tree, 132, 50), Party(3, 0, 110, 40));
        var shaded = Texture(Renderer(plain), layer);
        Assert.NotEqual(Texture(Renderer(plain, new TravelArtOptions(true, true, false)), layer).Argb, shaded.Argb);
        Assert.Equal(shaded.Argb, Texture(Renderer(opaqueAbove), layer).Argb);
        Assert.Equal(Texture(Renderer(plain, new TravelArtOptions(true, true, false)), layer).Argb,
            Texture(Renderer(opaqueAbove, new TravelArtOptions(true, true, false)), layer).Argb);
    }

    // ---- movement and repaints ----

    [Fact]
    public void WithoutAClockTheCommittedPoseIsDrawnAndTheSameLayersGiveTheSamePictures()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var (a, b) = (Renderer(pack), Renderer(pack));
        for (var step = 0; step < 6; step++)
        {
            var layer = Map(Item(Tree, 100, 60), Party(3, step % 8, 120 + step, 50));
            var (first, second) = (Texture(a, layer), Texture(b, layer));
            Assert.Equal(first.Argb, second.Argb);
            Assert.Equal((3, step % 8, 123 + step, 53), Assert.Single(Figures(first)));
        }
    }

    [Fact]
    public void TheFigureMovesTowardsTheCommittedPoseOverOneStepAndNeverAhead()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        Texture(renderer, Map(Party(3, 0, 120, 50)));
        now = 30;
        // the marker one pixel east, frame 1: the figure starts where it was
        Assert.Equal((3, 0, 123, 53), Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 121, 50))))));
        now = 30 + 1000 / 18.2065;
        Assert.Equal((3, 1, 124, 53), Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 121, 50))))));
        now += 500;
        Assert.Equal((3, 1, 124, 53), Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 121, 50))))));
    }

    [Fact]
    public void TheWalkWrapsForwardFromTheLastFrameToTheFirst()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        Texture(renderer, Map(Party(3, 7, 120, 50)));
        now = 20;
        Assert.Equal(7, Assert.Single(Figures(Texture(renderer, Map(Party(3, 0, 121, 50))))).Column);
        now = 20 + 1000 / 18.2065;
        Assert.Equal(0, Assert.Single(Figures(Texture(renderer, Map(Party(3, 0, 121, 50))))).Column);
    }

    [Theory]
    [InlineData(10, 0, 20)]     // a jump of more than two marker units
    [InlineData(1, 0, 400)]     // a long gap (a menu, a load)
    [InlineData(1, 0, -5)]      // the clock going back
    public void TheFigureSnapsOnAJumpAGapOrABackwardClock(int dx, int dy, double later)
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 100.0;
        var renderer = Renderer(pack, clock: () => now);
        Texture(renderer, Map(Party(3, 0, 120, 50)));
        now += later;
        Assert.Equal((3, 1, 123 + dx, 53 + dy), Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 120 + dx, 50 + dy))))));
    }

    [Fact]
    public void TheFigureSnapsWhenTheMapMovesUnderIt()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        Texture(renderer, Map(Item(Tree, 100, 60), Party(3, 0, 120, 50)));
        now = 20;
        // the camera moved a cell: every picture elsewhere, the marker one pixel on
        Assert.Equal((3, 1, 124, 53), Assert.Single(Figures(Texture(renderer, Map(Item(Tree, 84, 60), Party(3, 1, 121, 50))))));
    }

    [Fact]
    public void AStopSettlesOnTheMarkerItself()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        var step = 1000 / 18.2065;
        // north, the rows alternating: the figure aims between the last two
        foreach (var (y, frame) in new[] { (60, 0), (59, 1), (57, 2) })
        {
            Texture(renderer, Map(Party(1, frame, 120, y)));
            now += step;
        }
        now += 3 * step;
        Texture(renderer, Map(Party(1, 2, 120, 57)));
        now += step;
        var settled = Texture(renderer, Map(Party(1, 2, 120, 57)));
        Assert.Equal(Texture(Renderer(pack), Map(Party(1, 2, 120, 57))).Argb, settled.Argb);
    }

    [Fact]
    public void APartialRepaintEqualsAFullOne()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        MapLayer Scene(int x, int y, int heading, int frame, int shift = 0, string? season = null) => new(Back,
            [Item(Tree, 100 - shift, 50), Item(Tree, 108 - shift, 54), Party(heading, frame, x, y), Item(Tree, 116 - shift, 58),
             Item(Hill, 124 - shift, 62), Item(Tree, 100 - shift, 200)], season, null);
        var layers = new List<MapLayer>();
        for (var i = 0; i < 8; i++)
        {
            layers.Add(Scene(104 + i, 50 + i % 2, 3, i % 8));               // walking east
        }
        layers.Add(Scene(111, 51, 9, 0));                                   // waiting: the standard sprite
        layers.Add(Scene(111, 51, 3, 0));
        layers.Add(Scene(112, 51, 3, 1, shift: 16));                        // the camera moved
        layers.Add(Scene(112, 51, 3, 1, shift: 16, season: "winter"));      // the season changed
        layers.Add(Scene(113, 52, 0, 0, shift: 16, season: "winter"));      // idle
        foreach (var layer in layers)
        {
            now += 25;
            var incremental = Texture(renderer, layer);
            // a clean renderer at the same time after a gap: the committed pose, as the incremental one shows once the step is done
            now += 400;
            var settled = Texture(renderer, layer);
            Assert.Equal(Texture(Renderer(pack, clock: () => now), layer).Argb, settled.Argb);
            Assert.NotNull(incremental);
        }
    }

    [Fact]
    public void AStandingFigureIsNotBlendedAgain()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        var layer = Map(Item(Tree, 100, 50), Party(3, 0, 104, 46), Item(Tree, 108, 54));
        var first = Texture(renderer, layer);
        for (var i = 0; i < 20; i++)
        {
            now += 16;
            Assert.Equal(first.Argb, Texture(renderer, layer).Argb);
        }
        // a tree changing under it repaints that rectangle once, the figure and its shadow included
        var changed = Map(Item(Tree, 100, 50), Party(3, 0, 104, 46), Item(Hill, 108, 54));
        now += 16;
        Assert.Equal(Texture(Renderer(pack), changed).Argb, Texture(renderer, changed).Argb);
    }

    [Fact]
    public void LeavingTheMapAndChangingTheOptionsStartAgainClean()
    {
        using var scratch = new Scratch();
        var pack = HdPack.Load(Layer(scratch, "art"));
        var now = 0.0;
        var renderer = Renderer(pack, clock: () => now);
        Texture(renderer, Map(Party(3, 0, 120, 50)));
        // a screen without the map, then the map again a step on: no sweep from the old place
        renderer.Render(new Screen(), new DisplayRectangle(0, 0, Screen.Width, Screen.Height));
        now += 10;
        Assert.Equal((3, 1, 124, 53), Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 121, 50))))));
        renderer.TravelArt = TravelArtOptions.Off;
        var off = Texture(renderer, Map(Party(3, 1, 121, 50)));
        Assert.Empty(Figures(off));
        Assert.Equal(White, At(off, 126, 55));
        renderer.TravelArt = TravelArtOptions.Standard;
        now += 10;
        Assert.Single(Figures(Texture(renderer, Map(Party(3, 1, 121, 50)))));
    }
}
