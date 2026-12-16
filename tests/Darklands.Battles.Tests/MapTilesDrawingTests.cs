using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Rendering;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The travel map drawn at a picture pack's tile geometry (release 1.3, PACKS-Q2..Q6, DESIGN-map-tiles-2026-12-15, tests 1, 3 and 5):
/// the original's geometry draws the same page as before, the scaled drawing reduces to the original's numbers, every cut icon has its
/// documented name, and the drawn pixels carry their owners.
/// </summary>
public sealed class MapTilesDrawingTests
{
    private static TileGeometry Big => TileGeometry.Create(32, 24, null, null, null, out _)!;

    private sealed record Game(GameAssets Assets, WorldMap Map, IndexedImage Header);

    private static Game? Load()
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var assets = new GameAssets(files);
        var world = WorldData.Load(files);
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(files.Read("DARKLAND.MAP")), Simulation.NewGame.Quickstart(world, 1, () => 1).Locations);
        return new Game(assets, map, assets.Picture("mapheada").Image);
    }

    private static OverlandTiles Tiles(GameAssets assets, TileGeometry geometry) =>
        new(assets.Picture("mapicons").Image, assets.Picture("mapicon2").Image, assets.Picture("charicon").Image, geometry);

    // views and markers: the middle of the map, the west border (column 0), the north border (no shown row), the south; markers on the
    //   view's edges and the party lifted or lowered by its terrain (whatever the cells there are: every lift table is met in a sweep)
    private static IEnumerable<(int Column, int Top, int Rows, int X, int Y)> Views(WorldMap map)
    {
        foreach (var (column, top, rows) in new[] { (map.Width / 2, 400, 40), (0, 200, 30), (40, 0, 0), (map.Width - 0x11, map.Height - 0x83, 0x53) })
        {
            foreach (var (x, y) in new[] { (0x82, 0x40), (0xB, 0xD), (0xF7, 0xB1), (0x50, 0x90), (0xC0, 0x20) })
            {
                yield return (column, top, rows, x, y);
            }
        }
    }

    [Fact]
    public void TheOriginalGeometryDrawsTodaysPage()
    {
        // design test 1: the page made through the geometry (TileGeometry.Original) is the page of today's calls, at the borders and with lifts
        if (Load() is not { } game)
        {
            return;
        }
        var (todays, through) = (Tiles(game.Assets, TileGeometry.Original), new OverlandTiles(game.Assets.Picture("mapicons").Image,
            game.Assets.Picture("mapicon2").Image, game.Assets.Picture("charicon").Image));
        foreach (var (column, top, rows, x, y) in Views(game.Map))
        {
            var pages = new[] { new OverlandPage(), new OverlandPage(TileGeometry.Original) };
            var drawn = new List<byte[]>();
            foreach (var (page, tiles) in new[] { (pages[0], through), (pages[1], todays) })
            {
                game.Map.Rows.Open(top);
                page.DrawMap(game.Map, tiles, column, top, rows, 0x68, game.Header, null);
                for (var step = 0; step < 24; step++)
                {
                    page.DrawParty(tiles, top + rows, x + step % 7, y + step / 3, step % 9, step % 8, 0x68);
                }
                drawn.Add((byte[])page.Screen.Pixels.Clone());
            }
            Assert.True(drawn[0].AsSpan().SequenceEqual(drawn[1]), $"view {column},{top},{rows} marker {x},{y}");
        }
    }

    [Fact]
    public void TheScaledDrawingAtTheOriginalsNumbersPutsEveryCellWhereTheMapDrawingDoes()
    {
        // the scaled drawing's formulas give the original's places with TileGeometry.Original: its cells where DrawMap's are, its sprite
        //   where DrawParty's is (a fresh view in the middle of the map: the cell buffer holds the map's own cells there)
        if (Load() is not { } game)
        {
            return;
        }
        var tiles = Tiles(game.Assets, TileGeometry.Original);
        var (column, top, rows) = (game.Map.Width / 2, 400, 40);
        var firstRow = top + rows;
        foreach (var (x, y) in new[] { (0x82, 0x40), (0x60, 0x70), (0xA0, 0x50) })
        {
            game.Map.Rows.Open(top);
            var original = new OverlandPage();
            original.DrawMap(game.Map, tiles, column, top, rows, 0x68, null, null);
            original.DrawParty(tiles, firstRow, x, y, 3, 2, 0x68);
            var scaled = new OverlandPage(TileGeometry.Original);
            scaled.PlaceCamera(column, firstRow);
            var (markerX, markerY) = (x + column * WorldMap.TileWidth, y + firstRow * WorldMap.RowHeight);
            scaled.DrawScaled(game.Map, tiles, markerX, markerY, 3, 2, 0x68);
            Assert.Equal((column, firstRow), scaled.Camera);
            // the sprite at the same place in both
            var party = ScreenOwners.IdOf(MapIcons.Party(3, 2));
            Assert.Equal(original.Layer!.Items.Where(i => i.Owner == party).Distinct(), scaled.Layer!.Items.Where(i => i.Owner == party).Distinct());
            // every pixel of the area the same but in the party's rectangle (16c6's buffer of four columns there, the whole map here)
            var differ = new List<(int, int)>();
            for (var py = 16; py < 200; py++)
            {
                for (var px = 60; px < 320; px++)
                {
                    var inParty = px >= x + 0x34 && px < x + 0x34 + 17 && py >= y - 7 + 5 && py < y + 7 + 5 + 21;
                    if (!inParty && original.Screen.Pixels[py * Screen.Width + px] != scaled.Screen.Pixels[py * Screen.Width + px])
                    {
                        differ.Add((px, py));
                    }
                }
            }
            Assert.True(differ.Count == 0, $"marker {x},{y}: {differ.Count} pixels differ, first {differ.FirstOrDefault()}");
        }
    }

    [Fact]
    public void EveryCutIconHasItsDocumentedNameAndSize()
    {
        // design test 3 (blank sheets: the names and sizes do not depend on the pictures)
        var (first, second, party) = (IndexedImage.Blank(), IndexedImage.Blank(), IndexedImage.Blank());
        foreach (var geometry in new[] { TileGeometry.Original, Big })
        {
            var tiles = new OverlandTiles(first, second, party, geometry);
            for (var code = 1; code < 32; code++)
            {
                for (var mask = 0; mask < 16; mask++)
                {
                    var tile = tiles.Tile(code, mask);
                    var expected = code < 16 ? $@"PICS\MAPICONS.PIC#r{code}c{mask}" : $@"PICS\MAPICON2.PIC#r{code - 16}c{mask}";
                    Assert.Equal((expected, geometry.CellWidth, geometry.CellHeight), (tile.AssetName, tile.Width, tile.Height));
                }
            }
            for (var code = 50; code < 66; code++)
            {
                // the place icons are code 28's row of MAPICON2: one picture serves both
                Assert.Equal($@"PICS\MAPICON2.PIC#r12c{code - 50}", tiles.Icon(code).AssetName);
            }
            for (var direction = 0; direction < 10; direction++)
            {
                for (var frame = 0; frame < 8; frame++)
                {
                    var sprite = tiles.Party(direction, frame);
                    Assert.Equal(($@"PICS\CHARICON.PIC#r{direction}c{frame}", geometry.PartyWidth, geometry.PartyHeight), (sprite.AssetName, sprite.Width, sprite.Height));
                }
            }
        }
        Assert.Equal(31 * 16 + 80, MapIcons.All.Count());
    }

    [Fact]
    public void AFileOfAnIconsNameIsFoundByThePack()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "scratch-" + Guid.NewGuid().ToString("N"));
        try
        {
            // the guide's names: the sheet's path with / for \, #r<row>c<column>, any letter case
            foreach (var file in new[] { "PICS/MAPICON2.PIC#r12c9.png", "pics/mapicons.pic#R3C5.png", "PICS/CHARICON.PIC#r2c3.winter.png" })
            {
                var path = Path.Combine(folder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                PngCodec.Write(new RgbaImage(2, 2), path);
            }
            var pack = HdPack.Load(folder);
            Assert.NotNull(pack.Find(MapIcons.Tile(28, 9)));
            Assert.NotNull(pack.Find(MapIcons.Tile(3, 5)));
            Assert.NotNull(pack.Find(MapIcons.Party(2, 3) + ".winter"));
            Assert.Null(pack.Find(MapIcons.Party(2, 3)));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void TheMapsPixelsCarryTheirIconsAndThePartysCopyCarriesThem()
    {
        // design test 5
        if (Load() is not { } game)
        {
            return;
        }
        foreach (var geometry in new[] { TileGeometry.Original, Big })
        {
            var tiles = Tiles(game.Assets, geometry);
            var (column, top, rows) = (game.Map.Width / 2, 400, 40);
            game.Map.Rows.Open(top);
            var page = new OverlandPage(geometry);
            var (x, y) = (0x82, 0x40);
            var origin = (X: column * WorldMap.TileWidth, Y: (top + rows) * WorldMap.RowHeight);
            if (geometry.IsOriginal)
            {
                page.DrawMap(game.Map, tiles, column, top, rows, 0x68, null, null);
                page.DrawParty(tiles, top + rows, x, y, 1, 0, 0x68);
                // the party a few pixels on, lifted another way: what it leaves of its last rectangle keeps the owners drawn there
                page.DrawParty(tiles, top + rows, x + 3, y + 6, 1, 1, 0x68);
            }
            else
            {
                page.DrawScaled(game.Map, tiles, origin.X + x, origin.Y + y, 1, 0, 0x68);
                page.DrawScaled(game.Map, tiles, origin.X + x + 3, origin.Y + y + 6, 1, 1, 0x68);
            }
            var screen = page.Screen;
            var (tilePixels, partyPixels) = (0, 0);
            for (var py = 16; py < 200; py++)
            {
                for (var px = 60; px < 320; px++)
                {
                    var at = py * Screen.Width + px;
                    Assert.True(MapIcons.IsMapOwner(screen.Owners[at]), $"{geometry}: pixel {px},{py} owned by {ScreenOwners.NameOf(screen.Owners[at])}");
                    var name = ScreenOwners.NameOf(screen.Owners[at])!;
                    if (name != MapIcons.Background)
                    {
                        Assert.NotEqual(ScreenTexel.Unknown, screen.Texels[at]);
                        tilePixels++;
                        partyPixels += name.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal) ? 1 : 0;
                    }
                }
            }
            Assert.True(tilePixels > 20000, $"{geometry}: {tilePixels} tile pixels");
            Assert.True(partyPixels > 0, $"{geometry}: no party pixel");
            // the layer lists the pictures in the drawing's order: the sprite among them, as often as 16c6 draws it
            Assert.Contains(page.Layer!.Items, i => i.Owner == ScreenOwners.IdOf(MapIcons.Party(1, 1)));
        }
    }

    [Fact]
    public void TheRowsBelowTheAreaAreListedForTallerArtAndChangeNoStandardPicture()
    {
        // DESIGN-canopy-travel-art: a pack's geometry lists the rows just below the area (a taller picture's top may show), never draws them
        if (Load() is not { } game)
        {
            return;
        }
        var tiles = Tiles(game.Assets, Big);
        var (column, top, rows) = (game.Map.Width / 2, 400, 40);
        game.Map.Rows.Open(top);
        var page = new OverlandPage(Big);
        var origin = (X: column * WorldMap.TileWidth, Y: (top + rows) * WorldMap.RowHeight);
        page.DrawScaled(game.Map, tiles, origin.X + 0x82, origin.Y + 0x40, 1, 0, 0x68);
        var layer = page.Layer!;
        var bottom = TileGeometry.AreaY + TileGeometry.AreaHeight;
        var below = layer.Items.Where(i => i.Y >= bottom).ToList();
        Assert.NotEmpty(below);
        Assert.All(below, i => Assert.True(i.Y - Big.CellHeight < bottom, $"an item at {i.Y} is more than a cell below the area"));
        // listed after every row of the area, and none of their pixels is on the frame (the area's last row keeps its own owners)
        Assert.Equal(below, layer.Items.Skip(layer.Items.Count - below.Count));
        // a pack without travel art (every terrain icon a solid picture of its own colour) draws the layer exactly as without those rows
        var folder = Path.Combine(AppContext.BaseDirectory, "scratch-" + Guid.NewGuid().ToString("N"));
        try
        {
            var colour = 0u;
            foreach (var name in MapIcons.All.Where(n => !n.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal)))
            {
                var picture = new RgbaImage(4, 3);
                Array.Fill(picture.Argb, 0xFF000000u | (colour += 0x010307));
                var path = Path.Combine(folder, HdPack.Key(name) + ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                PngCodec.Write(picture, path);
            }
            var pack = HdPack.Load(folder);
            RgbaImage Drawn(MapLayer l)
            {
                var screen = page.Screen;
                screen.MapLayer = l;
                var texture = new HdRenderer(pack).Render(screen, new DisplayRectangle(0, 0, 640, 400)).Items[1].Texture;
                return new RgbaImage(texture.Width, texture.Height, (uint[])texture.Argb.Clone());
            }
            var without = layer with { Items = [.. layer.Items.Take(layer.Items.Count - below.Count)] };
            Assert.Equal(Drawn(without).Argb, Drawn(layer).Argb);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void AClickOnAPointOfTheMapGivesTheSameDirectionAtEitherGeometry()
    {
        // design test 4's click: the frame pixel of one map point at 16x12 and at 32x24 gives the same target (the click on the 16x12
        //   frame: (60 - 8, 16 - 8) the view's corner, a map pixel to a frame pixel; at 32x24 two to one from the camera's corner)
        var small = new OverlandPage();
        var big = new OverlandPage(Big);
        var (originX, originY) = (100 * 16, 300 * 4);
        foreach (var (markerX, markerY) in new[] { (originX + 0x82, originY + 0x40), (originX + 0x20, originY + 0xA0), (originX + 0xE0, originY + 0x18) })
        {
            // the camera somewhere around the marker (it is the page's own, not the view)
            big.PlaceCamera((markerX >> 4) - 4, (markerY >> 2) - 12);
            var (cameraX, cameraY) = (big.Camera.Column * 16, big.Camera.Row * 4);
            var checkedPoints = 0;
            for (var pointY = cameraY - 8; pointY < cameraY + 100; pointY += 3)
            {
                for (var pointX = cameraX - 8; pointX < cameraX + 140; pointX += 5)
                {
                    var (bigX, bigY) = (60 - 16 + (pointX - cameraX) * 2, 16 - 16 + (pointY - cameraY) * 2);
                    var (smallX, smallY) = (60 - 8 + pointX - originX, 16 - 8 + pointY - originY);
                    if (bigX <= 60 || bigX >= 320 || bigY < 0 || bigY >= 200)
                    {
                        continue;
                    }
                    var target = big.ViewTarget(bigX, bigY, markerX, markerY, originX, originY);
                    var marker = (X: markerX - originX, Y: markerY - originY);
                    // the target 16x12 gives for the same point (on its frame, or the same side of the marker past it)
                    var expected = (X: pointX - originX - 13, Y: pointY - originY - 13);
                    if (smallX > 60 && smallX < 320 && smallY >= 0 && smallY < 200)
                    {
                        Assert.Equal(expected, small.ViewTarget(smallX, smallY, markerX, markerY, originX, originY));
                    }
                    Assert.Equal((Math.Sign(expected.X - marker.X), Math.Sign(expected.Y - marker.Y)), (Math.Sign(target.X - marker.X), Math.Sign(target.Y - marker.Y)));
                    checkedPoints++;
                }
            }
            Assert.True(checkedPoints > 500);
        }
    }
}
