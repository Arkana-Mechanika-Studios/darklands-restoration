using System.Buffers.Binary;
using Darklands.Platform;

namespace Darklands.Rendering.Tests;

/// <summary>
/// Terrain layering (<see cref="TravelArtOptions.TerrainLayering"/>, the masks of <c>travel-art/foreground-v1.bin</c>,
/// docs/PACKS.md "Terrain layering"): the file's checks, the binding of a mask to its picture's pixels, the cap on unpacked masks,
/// the traveller behind a masked taller picture's foreground at every picture height, and every case in which the drawing stays
/// exactly the one without it. The fixtures are the travel-art ones (a taller tree raised 4 rows, a 16x16-cell atlas) with synthetic
/// masks made here.
/// </summary>
public sealed partial class TravelArtTests
{
    private static readonly TravelArtOptions Layered = TravelArtOptions.Standard with { TerrainLayering = true };

    // the taller tree's file name inside the terrain directory, and its winter file's
    private static readonly string TallTree = Path.GetFileName(HdPack.Key(Tree)) + ".png", TallWinterTree = Path.GetFileName(HdPack.Key(Tree)) + ".winter.png";

    /// <summary>A mask for an <paramref name="side"/>-square picture: every pixel <paramref name="coverage"/>, its root row <paramref name="root"/>.</summary>
    private static (byte[] Coverage, ushort[] Root) Uniform(int side, byte coverage, ushort root)
    {
        var (cover, rows) = (new byte[side * side], new ushort[side * side]);
        Array.Fill(cover, coverage);
        Array.Fill(rows, root);
        return (cover, rows);
    }

    /// <summary>
    /// The mask file's bytes for <paramref name="side"/>-square taller pictures of the layer folder <paramref name="layer"/>, each mask
    /// bound to the picture's present pixels (a name without a picture gets a digest of zeros).
    /// </summary>
    private static byte[] MaskFile(string layer, int side, params (string Name, (byte[] Coverage, ushort[] Root) Mask)[] masks)
    {
        byte[] DigestOf(string name)
        {
            var file = Path.Combine(layer, "travel-art", "PICS", name);
            return File.Exists(file) ? ForegroundMasks.Digest(PngCodec.Read(file)) : new byte[32];
        }
        using var stream = new MemoryStream();
        ForegroundMasks.Write(stream, side, side, masks.Select(m => (m.Name, DigestOf(m.Name), m.Mask.Coverage, m.Mask.Root)));
        return stream.ToArray();
    }

    /// <summary>The 16x16 tree's mask file: the tree wholly foreground (or <paramref name="coverage"/>), meeting the ground at <paramref name="root"/>.</summary>
    private static byte[] TreeMasks(string layer, ushort root = 16, byte coverage = 255) => MaskFile(layer, 16, (TallTree, Uniform(16, coverage, root)));

    private static void WriteMasks(string layer, byte[] file)
    {
        var path = Path.Combine(layer, ForegroundMasks.FileName);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, file);
    }

    // the byte offset of the first mask's packed length (after the header, the name, the size and the digest)
    private static int PackedLengthAt(string name) => 16 + 2 + name.Length + 4 + 32;

    // the scene: a taller tree in front of the traveller's boots (its foot at frame row 66, the boots at 59), the figure over rows 49..58
    private static MapLayer InFront(string? season = null) => new(Back, [Item(Tree, 104, 54), Party(3, 0, 104, 46)], season, null);

    // ---- the file ----

    [Fact]
    public void AMaskFileIsReadWithTheTallerPicturesAndNothingIsUnpackedUntilDrawn()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, MaskFile(layer, 16, (TallTree, Uniform(16, 255, 16)), (TallWinterTree, Uniform(16, 0, 0))));
        var problems = new List<string>();
        var art = TravelArt.Read(layer, problems);
        Assert.Empty(problems);
        Assert.Equal(2, art!.Foreground!.Count);
        Assert.Equal(0, art.Foreground.Unpacked);
        // drawn without layering: still nothing unpacked; with it, the tree's mask once
        var pack = HdPack.Load(layer);
        Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        var masks = TravelArtOf(pack);
        Assert.Equal(0, masks.Unpacked);
        Texture(Renderer(pack, Layered), InFront());
        Assert.Equal(1, masks.Unpacked);
        // without taller pictures the masks are not read (nothing to bind them to)
        File.WriteAllText(Path.Combine(layer, TravelArt.FileName), Sidecar.Replace("\"terrain\"", "\"unused\""));
        Assert.Null(TravelArt.Read(layer, [])!.Foreground);
    }

    /// <summary>The masks a one-layer pack read (the same object its drawing uses).</summary>
    private static ForegroundMasks TravelArtOf(HdPack pack)
    {
        var field = typeof(HdPack).GetField("_art", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;
        return ((IReadOnlyList<TravelArt?>)field.GetValue(pack)!)[0]!.Foreground!;
    }

    public static TheoryData<string, string> WholeFileFaults => new()
    {
        { "magic", "not a foreground mask file" },
        { "version", "version 2; this build reads version 1" },
        { "reserved", "a bad header" },
        { "count", "cut short" },
        { "name length", "bad name length" },
        { "packed length", "cut short" },
        { "trailing", "bytes after its last mask" },
    };

    [Theory]
    [MemberData(nameof(WholeFileFaults))]
    public void ABrokenFileIsLeftOutWholeWithOneLineAndTheArtStays(string damage, string told)
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        var file = TreeMasks(layer);
        switch (damage)
        {
            case "magic": file[0] = (byte)'X'; break;
            case "version": BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(8), 2); break;
            case "reserved": file[10] = 1; break;
            case "count": BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), 2); break;
            case "name length": BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(16), 0); break;
            case "packed length": BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(PackedLengthAt(TallTree)), 1_000_000); break;
            case "trailing": file = [.. file, 0]; break;
        }
        WriteMasks(layer, file);
        var problems = new List<string>();
        var art = TravelArt.Read(layer, problems);
        var line = Assert.Single(problems);
        Assert.True(line.Contains(told, StringComparison.Ordinal) && line.Contains("foreground-v1.bin", StringComparison.Ordinal), line);
        Assert.Null(art!.Foreground);
        Assert.NotNull(art.Terrain);
        Assert.NotNull(art.Traveller);
        // and the drawing is the one without masks
        var pack = HdPack.Load(layer);
        Assert.Equal(Texture(Renderer(pack, TravelArtOptions.Standard), InFront()).Argb, Texture(Renderer(pack, Layered), InFront()).Argb);
    }

    [Fact]
    public void MasksThatDoNotFitArePutAsideAloneWithOneLine()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        var file = MaskFile(layer, 16, (TallTree, Uniform(16, 255, 16)), ("MAPICONS.PIC#R1C1.png", Uniform(16, 255, 16)),
            (TallTree, Uniform(16, 255, 16)));
        // a mask of another size, written apart and joined on
        var small = MaskFile(layer, 8, (TallWinterTree, Uniform(8, 255, 8)));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), 4);
        WriteMasks(layer, [.. file, .. small[16..]]);
        var problems = new List<string>();
        var art = TravelArt.Read(layer, problems);
        var line = Assert.Single(problems);
        Assert.True(line.Contains("3 of its masks left out", StringComparison.Ordinal) && line.Contains("is no taller picture of the pack", StringComparison.Ordinal), line);
        Assert.Equal(1, art!.Foreground!.Count);
    }

    [Theory]
    [InlineData("cut")]          // the packed data cut to its first half: not the 768 bytes of a 16x16 mask
    [InlineData("root")]         // a covered pixel meeting the ground at row 17 of a 16-row picture
    public void AMaskThatDoesNotUnpackToFitItsPictureIsLeftOutWhenFirstDrawn(string fault)
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        var file = TreeMasks(layer, root: fault == "root" ? (ushort)17 : (ushort)16);
        if (fault == "cut")
        {
            var packed = (int)BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(PackedLengthAt(TallTree)));
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(PackedLengthAt(TallTree)), (uint)(packed / 2));
            file = file[..^(packed - packed / 2)];
        }
        WriteMasks(layer, file);
        var pack = HdPack.Load(layer);
        Assert.Empty(pack.Problems);
        var flat = Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        Assert.Equal(flat.Argb, Texture(Renderer(pack, Layered), InFront()).Argb);
        Assert.Equal(flat.Argb, Texture(Renderer(pack, Layered), InFront()).Argb);
        Assert.Contains("does not unpack", Assert.Single(pack.Problems));
    }

    [Fact]
    public void AMaskOfAPictureReplacedInPlaceIsNotUsed()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        Assert.Equal(Blue, At(Texture(Renderer(HdPack.Load(layer), Layered), InFront()), 110, 56));
        // the tree painted again under the same name and size, the old mask kept: no foreground on that tile, one line
        var repainted = Companion(Blue);
        repainted.Argb[0] = Green;
        scratch.Png(Path.Combine("art", "travel-art", "PICS", TallTree), repainted);
        var pack = HdPack.Load(layer);
        var flat = Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        Assert.Equal(flat.Argb, Texture(Renderer(pack, Layered), InFront()).Argb);
        Assert.Equal(flat.Argb, Texture(Renderer(pack, Layered), InFront("autumn")).Argb);
        Assert.Contains("was made for other pixels", Assert.Single(pack.Problems));
        Assert.Equal(Figure(3, 0), At(flat, 110, 56));
    }

    [Fact]
    public void AMaskProblemFoundWhenFirstDrawnIsToldToTheHostOnce()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        // the tree painted again after its mask was made: nothing is wrong until layering first draws it
        var repainted = Companion(Blue);
        repainted.Argb[0] = Green;
        scratch.Png(Path.Combine("art", "travel-art", "PICS", TallTree), repainted);
        var pack = HdPack.Load(layer);
        var told = new List<string>();
        // a host prints the list at the start and passes its console for the rest (Host.Sdl and Host.Headless)
        Assert.Empty(pack.ReportProblems(told.Add));
        Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        Assert.Empty(told);
        Texture(Renderer(pack, Layered), InFront());
        Assert.Contains("was made for other pixels", Assert.Single(told));
        // drawn again, by another renderer, in another season, and through a pack with a mod's pictures laid over it: told once only
        Texture(Renderer(pack, Layered), InFront());
        Texture(Renderer(pack, Layered), InFront("autumn"));
        Texture(Renderer(pack.WithLayer([("EXTRA.PIC", Path.Combine(layer, "PICS", "MAPICONS.PIC#R0C0.png"))]), Layered), InFront());
        Assert.Single(told);
        Assert.Equal(told, pack.Problems);
    }

    [Fact]
    public void AProblemKnownAtTheStartIsListedOnceAndNotToldAgain()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, "not a mask file"u8.ToArray());
        var pack = HdPack.Load(layer);
        var told = new List<string>();
        Assert.Contains("foreground", Assert.Single(pack.ReportProblems(told.Add)));
        Texture(Renderer(pack, Layered), InFront());
        Assert.Empty(told);
    }

    [Fact]
    public void AFileWhoseMasksWouldTakeTooMuchMemoryIsLeftOutBeforeAnythingIsUnpacked()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        // eleven masks declared 2048x2048 (12 MB each unpacked: 132 MB in all), each with a few bytes of data
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("WPFGMASK"u8);
            writer.Write((ushort)1);
            writer.Write((ushort)0);
            writer.Write(11u);
            for (var n = 0; n < 11; n++)
            {
                var name = System.Text.Encoding.UTF8.GetBytes($"MAPICONS.PIC#R{n}C9.png");
                writer.Write((ushort)name.Length);
                writer.Write(name);
                writer.Write((ushort)2048);
                writer.Write((ushort)2048);
                writer.Write(new byte[32]);
                writer.Write(4u);
                writer.Write(new byte[] { 3, 0, 0, 0 });
            }
        }
        WriteMasks(layer, stream.ToArray());
        Assert.True(11L * 2048 * 2048 * 3 > ForegroundMasks.MaxUnpackedBytes);
        foreach (var options in new[] { TravelArtOptions.Standard, Layered })
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            var pack = HdPack.Load(layer);
            var drawn = Texture(Renderer(pack, options), InFront());
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            // a fraction of one 12 MB mask: none of them was unpacked
            Assert.True(allocated < 8L * 1024 * 1024, $"{allocated} bytes allocated");
            var line = Assert.Single(pack.Problems);
            Assert.True(line.Contains("MB unpacked", StringComparison.Ordinal) && line.Contains("no terrain layering", StringComparison.Ordinal), line);
            Assert.Equal(Figure(3, 0), At(drawn, 110, 56));
        }
    }

    // ---- the drawing ----

    [Fact]
    public void TheTravellerBehindATreesFootIsDrawnUnderIt()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var flat = Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        var layered = Texture(Renderer(pack, Layered), InFront());
        Assert.Equal(Figure(3, 0), At(flat, 110, 56));
        // the tree's foot (row 66) lies well below the boots (row 59): the tree wholly in front, the figure and its shadow under it
        Assert.Equal(Blue, At(layered, 110, 56));
        Assert.Equal(Orange, At(layered, 110, 51));
        var treeAlone = Texture(Renderer(pack, TravelArtOptions.Standard), Map(Item(Tree, 104, 54)));
        Assert.Equal(At(treeAlone, 110, 56), At(layered, 110, 56));
        Assert.Equal(At(treeAlone, 110, 52), At(layered, 110, 52));
        // outside the tree, the figure as before
        Assert.Equal(At(flat, 108, 49), At(layered, 108, 49));
    }

    [Theory]
    [InlineData(2, false)]     // the tree's foot above the boots: the traveller in front of it, nothing changes
    [InlineData(9, true)]      // at the boots' row: two rows into the seven of the easing, a blend
    public void TheEasingFollowsTheRootRow(ushort root, bool blended)
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer, root));
        var pack = HdPack.Load(layer);
        var flat = Texture(Renderer(pack, TravelArtOptions.Standard), InFront());
        var layered = Texture(Renderer(pack, Layered), InFront());
        if (!blended)
        {
            Assert.Equal(flat.Argb, layered.Argb);
            return;
        }
        var pixel = At(layered, 110, 56);
        Assert.NotEqual(Figure(3, 0), pixel);
        Assert.NotEqual(Blue, pixel);
    }

    /// <summary>
    /// A layer whose tree has a taller picture <paramref name="side"/> pixels square (the footprint 3/4 of it, raised by 1/4: drawn
    /// into the same 16x16 frame cell), orange in its top quarter and blue below, with one mask meeting the ground at <paramref name="root"/>.
    /// </summary>
    private static HdPack TreeAt(Scratch scratch, int side, ushort root)
    {
        var folder = $"tree{side}";
        var sidecar = Sidecar.Replace("\"footprintPx\": [16, 12], \"extraTopPx\": 4", $"\"footprintPx\": [{side}, {side * 3 / 4}], \"extraTopPx\": {side / 4}");
        var layer = Layer(scratch, folder, sidecar, winter: false);
        var picture = Solid(side, side, Blue);
        Array.Fill(picture.Argb, Orange, 0, side / 4 * side);
        scratch.Png(Path.Combine(folder, "travel-art", "PICS", TallTree), picture);
        WriteMasks(layer, MaskFile(layer, side, (TallTree, Uniform(side, 255, root))));
        var pack = HdPack.Load(layer);
        Assert.Empty(pack.Problems);
        return pack;
    }

    [Theory]
    [InlineData(56)]     // two rows below the boots' row (54 of 96): four sevenths through the easing, a blend
    [InlineData(53)]     // a row above it: a light blend
    [InlineData(75)]     // well below: wholly in front (300 rows of the 384-row picture, beyond a byte)
    public void ATallerPictureAtTwiceOrFourTimesTheReferenceHeightCoversAlike(int root96)
    {
        using var scratch = new Scratch();
        foreach (var scale in new[] { 1, 4 })
        {
            var reference = Texture(Renderer(TreeAt(scratch, 96, (ushort)root96), Layered), InFront(), scale);
            var flat = Texture(Renderer(TreeAt(scratch, 96, (ushort)root96), TravelArtOptions.Standard), InFront(), scale);
            Assert.NotEqual(flat.Argb, reference.Argb);
            foreach (var side in new[] { 192, 384 })
            {
                var taller = Texture(Renderer(TreeAt(scratch, side, (ushort)(root96 * side / 96)), Layered), InFront(), scale);
                for (var i = 0; i < reference.Argb.Length; i++)
                {
                    for (var shift = 0; shift < 32; shift += 8)
                    {
                        Assert.InRange((int)(taller.Argb[i] >> shift & 255) - (int)(reference.Argb[i] >> shift & 255), -1, 1);
                    }
                }
            }
            if (root96 == 75)
            {
                Assert.Equal(Blue, At(reference, 110, 56, scale));
            }
        }
    }

    [Fact]
    public void WithoutCoverTheDrawingIsByteForByteTheFlatOne()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        var without = Layer(scratch, "plain");
        WriteMasks(layer, TreeMasks(layer, coverage: 0));
        var pack = HdPack.Load(layer);
        foreach (var scale in new[] { 1, 3 })
        {
            var flat = Texture(Renderer(HdPack.Load(without), TravelArtOptions.Standard), InFront(), scale);
            // coverage 0, a pack without masks with the option on, and masks with the option off: the same bytes
            Assert.Equal(flat.Argb, Texture(Renderer(pack, Layered), InFront(), scale).Argb);
            Assert.Equal(flat.Argb, Texture(Renderer(HdPack.Load(without), Layered), InFront(), scale).Argb);
        }
        WriteMasks(layer, TreeMasks(layer));
        var masked = HdPack.Load(layer);
        Assert.Equal(Texture(Renderer(HdPack.Load(without), TravelArtOptions.Standard), InFront()).Argb,
            Texture(Renderer(masked, TravelArtOptions.Standard), InFront()).Argb);
    }

    [Theory]
    [InlineData("natural terrain off")]
    [InlineData("smooth travel off")]
    [InlineData("waiting")]
    [InlineData("winter")]
    public void LayeringNeedsTheTallerPictureTheTravellerAndTheSeasonsOwnMask(string why)
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        // only the summer picture has a mask: the winter picture never takes it
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var (options, scene) = why switch
        {
            "natural terrain off" => (Layered with { NaturalTerrain = false }, InFront()),
            "smooth travel off" => (Layered with { SmoothTravel = false }, InFront()),
            "waiting" => (Layered, new MapLayer(Back, [Item(Tree, 104, 54), Party(9, 0, 104, 46)], null, null)),
            _ => (Layered, InFront("winter")),
        };
        Assert.Equal(Texture(Renderer(pack, options with { TerrainLayering = false }), scene).Argb, Texture(Renderer(pack, options), scene).Argb);
    }

    [Fact]
    public void TheMasksOfAnotherPackThanTheTravellersAreNotUsed()
    {
        using var scratch = new Scratch();
        // the traveller's pack, and a later pack with the tree, its taller picture and masks but none of the party's poses
        var traveller = Layer(scratch, "traveller");
        var trees = Layer(scratch, "trees", party: false);
        WriteMasks(trees, TreeMasks(trees));
        var mixed = HdPack.Load([traveller, trees]);
        Assert.Equal(Texture(Renderer(mixed, TravelArtOptions.Standard), InFront()).Argb, Texture(Renderer(mixed, Layered), InFront()).Argb);
        // the same masks in the traveller's own pack are
        WriteMasks(traveller, TreeMasks(traveller));
        var own = HdPack.Load([trees, traveller]);
        Assert.Equal(Blue, At(Texture(Renderer(own, Layered), InFront()), 110, 56));
    }

    [Fact]
    public void ALaterPictureTakesTheCoverAwayAndAnOpaqueIconClearsIt()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        // a road over the tree's foot: a hill picture of the pack drawn later, wholly opaque over its cell (rows 54..65)
        scratch.Png(Path.Combine("art", HdPack.Key(Hill) + ".png"), Solid(16, 12, Green));
        var pack = HdPack.Load(layer);
        var road = new MapLayer(Back, [Item(Tree, 104, 54), Item(Hill, 104, 54), Party(3, 0, 104, 46)], null, null);
        var layered = Texture(Renderer(pack, Layered), road);
        Assert.Equal(Figure(3, 0), At(layered, 110, 56));     // under the opaque hill: the figure over it as without layering
        Assert.Equal(Orange, At(layered, 110, 51));           // above the hill's cell: the tree's top still in front
    }

    [Fact]
    public void APartialRepaintEqualsAFullOneWithLayering()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        var top = Uniform(16, 255, 16);
        Array.Fill(top.Coverage, (byte)0, 0, 16 * 6);          // the top rows not foreground
        WriteMasks(layer, MaskFile(layer, 16, (TallTree, top), (TallWinterTree, Uniform(16, 200, 14))));
        var pack = HdPack.Load(layer);
        var now = 0.0;
        var renderer = Renderer(pack, Layered, () => now);
        MapLayer Scene(int x, int y, int heading, int frame, int shift = 0, string? season = null) => new(Back,
            [Item(Tree, 100 - shift, 50), Item(Tree, 108 - shift, 54), Party(heading, frame, x, y), Item(Tree, 116 - shift, 58),
             Item(Hill, 124 - shift, 62), Item(Tree, 100 - shift, 200)], season, null);
        var layers = new List<MapLayer>();
        for (var i = 0; i < 8; i++)
        {
            layers.Add(Scene(104 + i, 50 + i % 2, 3, i % 8));
        }
        layers.Add(Scene(111, 51, 9, 0));
        layers.Add(Scene(111, 51, 3, 0));
        layers.Add(Scene(112, 51, 3, 1, shift: 16));
        layers.Add(Scene(112, 51, 3, 1, shift: 16, season: "winter"));
        layers.Add(Scene(113, 52, 0, 0, shift: 16, season: "winter"));
        // a second renderer is shown the same scenes at the same times, but paints the whole map at the checks (another scale and
        //   back: the settled figure snaps where it is, the cover's fade goes on): what the first painted in parts must equal it
        var whole = Renderer(pack, Layered, () => now);
        void Check(MapLayer scene)
        {
            Texture(whole, scene, 2);
            Assert.Equal(Texture(whole, scene).Argb, Texture(renderer, scene).Argb);
        }
        foreach (var scene in layers)
        {
            // moving (painted in parts), then settled
            now += 25;
            Assert.NotNull(Texture(renderer, scene));
            Texture(whole, scene);
            now += 400;
            Check(scene);
        }
        // a last step behind the trees, then at rest the cover fades, painted in parts frame by frame: equal at every check, before,
        //   during and after the fade (covered at first, the flat drawing at the end)
        var (step, rest) = (Scene(105, 46, 3, 7), Scene(104, 46, 3, 0));
        foreach (var scene in new[] { step, rest })
        {
            now += 55;
            Texture(renderer, scene);
            Texture(whole, scene);
        }
        var checks = new List<RgbaImage>();
        for (var t = 0; t < 1600; t += 16)
        {
            now += 16;
            // (checked once the last step has arrived: the whole painting snaps a moving figure onto its marker)
            if (t % 160 == 96)
            {
                Check(rest);
                checks.Add(Texture(renderer, rest));
            }
            else
            {
                Texture(renderer, rest);
                Texture(whole, rest);
            }
        }
        var flat = Texture(Renderer(pack, TravelArtOptions.Standard, () => now), rest).Argb;
        Assert.NotEqual(flat, checks[0].Argb);
        Assert.Equal(flat, checks[^1].Argb);
        Assert.True(checks.Select(c => c.Argb).Distinct(new ArgbComparer()).Count() > 3, "a fade, not a switch");
    }

    private sealed class ArgbComparer : IEqualityComparer<uint[]>
    {
        public bool Equals(uint[]? a, uint[]? b) => a.AsSpan().SequenceEqual(b);

        public int GetHashCode(uint[] a) => a.Length == 0 ? 0 : (int)(a[a.Length / 2] ^ a[0]);
    }

    // ---- at rest (the user's choice of 2026-12-17: a resting party is always fully visible) ----

    // how much of the figure's pixel at (110, 56) the tree covers, from its red channel: the figure's (heading 3) is 0x38 in every
    //   column, the tree's blue 0: 0 for none, 1 for all
    private static double Covered(RgbaImage texture) => 1 - ((At(texture, 110, 56) >> 16) & 255) / (double)0x38;

    // the party walking east into the tree's shadow, one marker step per original timer tick, to stand at (104, 46) on frame 0
    private static IEnumerable<MapLayer> WalkIn() =>
        Enumerable.Range(0, 9).Select(i => new MapLayer(Back, [Item(Tree, 104, 54), Party(3, i % 8, 96 + i, 46)], null, null));

    [Fact]
    public void APartyAtRestFadesIntoFullViewAfterTheDelayAndTheFade()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var now = 0.0;
        var (renderer, flat) = (Renderer(pack, Layered, () => now), Renderer(pack, TravelArtOptions.Standard, () => now));
        foreach (var scene in WalkIn())
        {
            now += 55;
            Texture(renderer, scene);
            Texture(flat, scene);
        }
        var lastStep = now;
        var shares = new List<(double Since, double Covered)>();
        while (now < lastStep + 2000)
        {
            now += 16;
            var drawn = Texture(renderer, InFront());
            var plain = Texture(flat, InFront());
            shares.Add((now - lastStep, Covered(drawn)));
            if (now - lastStep >= 55 + 500 + 500)
            {
                // faded: the drawing is the flat one, byte for byte
                Assert.Equal(plain.Argb, drawn.Argb);
            }
        }
        // whole until the delay is over (the step arrived after 55 ms), partly in between, none after the fade
        Assert.All(shares.Where(s => s.Since is >= 55 and < 555), s => Assert.Equal(1, s.Covered, 3));
        Assert.Contains(shares, s => s.Covered is > 0.1 and < 0.9);
        Assert.All(shares.Where(s => s.Since >= 1055), s => Assert.Equal(0, s.Covered, 3));
        // and never back up while it stands
        for (var i = 1; i < shares.Count; i++)
        {
            Assert.True(shares[i].Covered <= shares[i - 1].Covered + 1e-9, $"{shares[i].Since} ms: {shares[i].Covered} after {shares[i - 1].Covered}");
        }
    }

    [Fact]
    public void WalkingOnBringsTheCoverBackSmoothly()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var now = 0.0;
        var renderer = Renderer(pack, Layered, () => now);
        foreach (var scene in WalkIn())
        {
            now += 55;
            Texture(renderer, scene);
        }
        now += 3000;
        Assert.Equal(0, Covered(Texture(renderer, InFront())), 3);
        // the frames turning on the spot (as the game's standing party does) are no walk: still whole
        for (var t = 16; t <= 1200; t += 16)
        {
            now += 16;
            Assert.Equal(0, Covered(Texture(renderer, new MapLayer(Back, [Item(Tree, 104, 54), Party(3, t / 55 % 8, 104, 46)], null, null))), 3);
        }
        // walking to and fro behind the tree, a pixel a step: the cover comes back a little each 60th of a second, no jump
        var before = 0.0;
        for (var t = 16; t <= 1200; t += 16)
        {
            now += 16;
            var step = t / 55;
            var covered = Covered(Texture(renderer, new MapLayer(Back, [Item(Tree, 104, 54), Party(3, step % 8, 104 + step % 2, 46)], null, null)));
            // smoothstep's steepest slope is 1.5: at most 1.5 x 16/500 of the way a frame, with a pixel's rounding
            Assert.True(covered >= before - 1e-9 && covered - before <= 1.5 * 16 / 500 + 1.0 / 0x38, $"{t} ms: {covered} after {before}");
            before = covered;
        }
        Assert.Equal(1, before, 3);
    }

    [Fact]
    public void ALongPauseAJumpOrANewRendererNeverFlashTheCover()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var now = 0.0;
        var renderer = Renderer(pack, Layered, () => now);
        foreach (var scene in WalkIn())
        {
            now += 55;
            Texture(renderer, scene);
        }
        // a long pause right after the last step (a menu, a dialogue): back on the map the fade is over, nothing more to see
        now += 10_000;
        Assert.Equal(0, Covered(Texture(renderer, InFront())), 3);
        // a jump away and back (a teleport, the camera moving under a resting party) and the clock going back: still whole
        now += 16;
        Texture(renderer, new MapLayer(Back, [Item(Tree, 104, 54), Party(3, 0, 160, 46)], null, null));
        for (var t = 0; t < 1500; t += 16)
        {
            now += 16;
            Assert.Equal(0, Covered(Texture(renderer, InFront())), 3);
        }
        now -= 5000;
        Assert.Equal(0, Covered(Texture(renderer, InFront())), 3);
        // a new renderer (a reload) sees the party as just arrived: covered, then the same fade
        var reloaded = Renderer(pack, Layered, () => now);
        Assert.Equal(1, Covered(Texture(reloaded, InFront())), 3);
        now += 1100;
        Assert.Equal(0, Covered(Texture(reloaded, InFront())), 3);
        // without a clock (headless shots) there is no rest: the cover is drawn as the masks say, the same each time
        Assert.Equal(1, Covered(Texture(Renderer(pack, Layered), InFront())), 3);
    }

    [Fact]
    public void TurningLayeringOnOrOffPaintsTheMapAgain()
    {
        using var scratch = new Scratch();
        var layer = Layer(scratch, "art");
        WriteMasks(layer, TreeMasks(layer));
        var pack = HdPack.Load(layer);
        var renderer = Renderer(pack, TravelArtOptions.Standard);
        Assert.Equal(Figure(3, 0), At(Texture(renderer, InFront()), 110, 56));
        renderer.TravelArt = Layered;
        Assert.Equal(Blue, At(Texture(renderer, InFront()), 110, 56));
        renderer.TravelArt = TravelArtOptions.Standard;
        Assert.Equal(Figure(3, 0), At(Texture(renderer, InFront()), 110, 56));
    }
}
