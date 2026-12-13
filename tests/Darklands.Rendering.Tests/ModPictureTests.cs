using Darklands.Presentation.Graphics;
using Darklands.Simulation.Mods;

namespace Darklands.Rendering.Tests;

/// <summary>
/// A mod's own card pictures (release 1.3, docs/MODS.md "Pictures"): the 320x200 picture the game makes from a PNG of any size
/// (same on every run, in palette entries 16 to 255, few colours kept exactly, no dithering), the header check that refuses a file
/// before it is decoded, the fallback when a file cannot be shown, the hand-made small picture, and the large picture as a layer
/// under the player's picture pack.
/// </summary>
public sealed class ModPictureTests
{
    // a picture: each pixel's colour from its place
    private static uint[] Image(int width, int height, Func<int, int, uint> colour)
    {
        var argb = new uint[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                argb[y * width + x] = colour(x, y);
            }
        }
        return argb;
    }

    private static uint Rgb(int r, int g, int b) => 0xFF000000u | (uint)(r << 16 | g << 8 | b);

    /// <summary>
    /// The same picture makes the same 320x200 picture; every pixel is one of the picture's 96 entries, 0xA0 to 0xFF, where the
    /// game's card pictures draw (the card's option lines, drawn by xor with 0x80, then stay invisible until the fade).
    /// </summary>
    [Fact]
    public void TheReducedPictureIsTheSameOnEveryRunAndUsesEntriesFrom16()
    {
        // a smooth picture of many colours: the median cut must choose 96
        var argb = Image(1280, 800, (x, y) => Rgb(x * 255 / 1279, y * 255 / 799, (x + y) * 255 / 2078));
        var first = PictureReducer.Reduce(1280, 800, argb);
        var again = PictureReducer.Reduce(1280, 800, argb);
        Assert.Equal(first.Pixels, again.Pixels);
        Assert.Equal(first.Colors, again.Colors);
        Assert.Equal(320 * 200, first.Pixels.Length);
        Assert.Equal(96, PictureReducer.ColorCount);
        Assert.Equal(96 * 3, first.Colors.Length);
        Assert.All(first.Pixels, p => Assert.InRange(p, 0xA0, 0xFF));
        Assert.All(Enumerable.Range(0, 96), c => Assert.Equal(c, PictureReducer.ColorOf(PictureReducer.Entry(c))));
        Assert.Equal(-1, PictureReducer.ColorOf(0x9F));
        Assert.All(first.Colors, c => Assert.InRange(c, 0, 63));
        // many colours used, so the cut kept a range of them
        Assert.True(first.Pixels.Distinct().Count() > 80);
    }

    /// <summary>
    /// A picture of a few flat colours keeps them exactly (as the VGA's 6-bit levels) and has no dithering: a flat area is one
    /// palette entry, every pixel of it.
    /// </summary>
    [Fact]
    public void FewColoursAreKeptExactlyAndAFlatAreaIsOneColour()
    {
        // four quarters: red, green, blue, white, at 4x
        var argb = Image(1280, 800, (x, y) => (x < 640, y < 400) switch
        {
            (true, true) => Rgb(255, 0, 0),
            (false, true) => Rgb(0, 255, 0),
            (true, false) => Rgb(0, 0, 255),
            _ => Rgb(255, 255, 255),
        });
        var reduced = PictureReducer.Reduce(1280, 800, argb);
        Assert.Equal(4, reduced.Pixels.Distinct().Count());
        (int, int, int) At(int x, int y)
        {
            var entry = PictureReducer.ColorOf(reduced.Pixels[y * 320 + x]);
            return (reduced.Colors[3 * entry], reduced.Colors[3 * entry + 1], reduced.Colors[3 * entry + 2]);
        }
        Assert.Equal((63, 0, 0), At(10, 10));
        Assert.Equal((0, 63, 0), At(300, 10));
        Assert.Equal((0, 0, 63), At(10, 190));
        Assert.Equal((63, 63, 63), At(300, 190));
        // a quarter is one entry throughout
        Assert.Single(Enumerable.Range(0, 160).Select(x => reduced.Pixels[50 * 320 + x]).Distinct());
    }

    /// <summary>A picture of another size is shrunk or stretched to 320x200 (each new pixel the average of those under it).</summary>
    [Fact]
    public void AnySizeIsMadeInto320x200AndTransparencyIsBlack()
    {
        // 640x400, left half grey 50% (a 2x2 box of black and white averages to it), right half transparent
        var argb = Image(640, 400, (x, y) => x < 320 ? ((x + y) % 2 == 0 ? Rgb(255, 255, 255) : Rgb(0, 0, 0)) : 0x00FFFFFFu);
        var reduced = PictureReducer.Reduce(640, 400, argb);
        var left = PictureReducer.ColorOf(reduced.Pixels[100 * 320 + 20]);
        var right = PictureReducer.ColorOf(reduced.Pixels[100 * 320 + 300]);
        Assert.InRange(reduced.Colors[3 * left], 31, 32);
        Assert.Equal((byte)0, reduced.Colors[3 * right]);
        // a small picture is stretched
        var tiny = PictureReducer.Reduce(32, 20, Image(32, 20, (_, _) => Rgb(0, 0, 255)));
        Assert.Equal(64000, tiny.Pixels.Length);
        Assert.Single(tiny.Pixels.Distinct());
    }

    /// <summary>The reduced picture as a game picture: 320x200, a palette chunk for 16 to 255 widened as the game's are.</summary>
    [Fact]
    public void ThePictureIsMadeLikeTheGamesOwn()
    {
        var reduced = PictureReducer.Reduce(320, 200, Image(320, 200, (_, _) => Rgb(255, 128, 0)));
        var pic = ModPictures.ToPic("mod:m/p.png", reduced);
        Assert.Equal((320, 200), (pic.Image.Width, pic.Image.Height));
        Assert.Equal("mod:m/p.png", pic.AssetName);
        Assert.NotNull(pic.EmbeddedPalette);
        var entry = reduced.Pixels[0];
        var colour = pic.Palette[entry];
        // 63 widens to 255, 32 to 130, 0 to 0
        Assert.Equal((255, 130, 0), (colour.R, colour.G, colour.B));
        // as the game's card pictures: the colours again 0x80 lower, the shared entries (0x10..0x1F, 0x80..0x9F) the given card
        //   palette's (here one grey), 0..15 the VGA's
        Assert.Equal(colour, pic.Palette[entry - 0x80]);
        var grey = new Content.Formats.Graphics.Palette256(Enumerable.Repeat(new Content.Formats.Graphics.Rgb24(9, 9, 9), 256));
        var shared = ModPictures.ToPic("mod:m/p.png", reduced, grey);
        Assert.All(Enumerable.Range(0x10, 0x10).Concat(Enumerable.Range(0x80, 0x20)), e => Assert.Equal(9, shared.Palette[e].R));
        Assert.Equal(Content.Formats.Graphics.Palette256.DefaultVga[15], shared.Palette[15]);
        Assert.Equal(colour, shared.Palette[entry]);
    }

    /// <summary>The header check refuses what the game cannot use before decoding it.</summary>
    [Fact]
    public void TheHeaderCheckRefusesAMissingNotPngTooLargeOrInterlacedFile()
    {
        var folder = Folder();
        Assert.Null(ModPictures.Check(Path.Combine(folder, "none.png"), out var missing));
        Assert.NotNull(missing);
        var text = Path.Combine(folder, "text.png");
        File.WriteAllText(text, "not a picture at all, just some words long enough");
        Assert.Null(ModPictures.Check(text, out var notPng));
        Assert.Contains("PNG", notPng);
        Assert.Equal((1280, 800), ModPictures.Check(Png(folder, "good.png", 1280, 800), out _));
        Assert.Null(ModPictures.Check(Png(folder, "huge.png", 2561, 1600), out var huge));
        Assert.Contains("2560", huge);
        var interlaced = Png(folder, "interlaced.png", 64, 40);
        var bytes = File.ReadAllBytes(interlaced);
        bytes[28] = 1; // the IHDR's interlace byte
        File.WriteAllBytes(interlaced, bytes);
        Assert.Null(ModPictures.Check(interlaced, out var why));
        Assert.Contains("interlaced", why);
    }

    /// <summary>
    /// A picture that cannot be shown is null (the card shows its fallback) and said once in the log; a hand-made small picture
    /// of exactly 320x200 is the one used, one of another size is told and the game makes its own.
    /// </summary>
    [Fact]
    public void AMissingPictureFallsBackAndAHandMadeSmallOneIsUsed()
    {
        UsePngReader();
        var folder = Folder();
        var large = Png(folder, "large.png", 1280, 800, Rgb(0, 0, 255));
        var small = Png(folder, "small.png", 320, 200, Rgb(255, 0, 0));
        var wrong = Png(folder, "wrong.png", 300, 200, Rgb(0, 255, 0));
        var log = new List<string>();
        var pictures = new ModPictures(new Dictionary<string, ModPicture>(StringComparer.OrdinalIgnoreCase)
        {
            ["mod:m/missing.png"] = new("mod:m/missing.png", Path.Combine(folder, "missing.png"), null, "aproch1", false),
            ["mod:m/large.png"] = new("mod:m/large.png", large, small, "", false),
            ["mod:m/other.png"] = new("mod:m/other.png", large, wrong, "", false),
        }, log.Add);
        Assert.Null(pictures.Picture("mod:m/missing.png"));
        Assert.Null(pictures.Picture("mod:m/missing.png"));
        Assert.Single(log, l => l.Contains("missing.png") && l.Contains("aproch1"));
        // the hand-made one (red) is used, not the large one (blue)
        var hand = pictures.Picture("mod:m/large.png")!;
        Assert.Equal(255, hand.Palette[hand.Image.Pixels[0]].R);
        // the wrong size is told; the large one is used
        var made = pictures.Picture("mod:m/other.png")!;
        Assert.Equal(255, made.Palette[made.Image.Pixels[0]].B);
        Assert.Contains(log, l => l.Contains("other.png") && l.Contains("300x200"));
    }

    /// <summary>The large pictures are a layer under the player's pack: the pack's own file of the same name wins.</summary>
    [Fact]
    public void TheLargePicturesAreALayerUnderThePack()
    {
        var folder = Folder();
        var file = Png(folder, "shrine.png", 64, 40, Rgb(1, 2, 3));
        Assert.Same(HdPack.Empty, HdPack.Empty.WithLayer([]));
        var layered = HdPack.Empty.WithLayer([("mod:m/pictures/shrine.png", file)]);
        Assert.True(layered.Has("mod:m/pictures/shrine.png"));
        Assert.Equal(Rgb(1, 2, 3), layered.Find("mod:m/pictures/shrine.png")!.Argb[0]);
        Assert.False(HdPack.Empty.Has("mod:m/pictures/shrine.png"));
    }

    private const string Shrine = "mod:wayside-shrine/pictures/shrine.png";

    /// <summary>A pack replaces a mod's picture by the name docs/PACKS.md gives it: mod_&lt;id&gt;_pictures_&lt;file&gt;.png (PACKS-Q1).</summary>
    [Fact]
    public void APackFindsAModsPictureByItsDocumentedName()
    {
        var pack = Folder();
        Png(pack, "mod_wayside-shrine_pictures_shrine.png", 8, 5, Rgb(4, 5, 6));
        var loaded = HdPack.Load(pack);
        Assert.Empty(loaded.Problems);
        Assert.True(loaded.Has(Shrine));
        Assert.Equal(Rgb(4, 5, 6), loaded.Find(Shrine)!.Argb[0]);
        // over the mod's own large picture (the layer under the pack)
        var own = Png(Folder(), "shrine.png", 64, 40, Rgb(1, 2, 3));
        Assert.Equal(Rgb(4, 5, 6), loaded.WithLayer([(Shrine, own)]).Find(Shrine)!.Argb[0]);
        Assert.Equal("MOD_WAYSIDE-SHRINE_PICTURES_SHRINE", HdPack.ModPictureKey(Shrine));
        Assert.Null(HdPack.ModPictureKey("PICS/STARTSCR.PIC"));
    }

    /// <summary>
    /// The name the general rule gives (/ as folders, the picture's own extension kept: mod_&lt;id&gt;/pictures/&lt;file&gt;.png.png), which
    /// packs made before PACKS-Q1 used, still works, and the pack's problems name the documented one; with both, the documented one wins.
    /// </summary>
    [Fact]
    public void TheFolderNameStillWorksAndSaysTheDocumentedOne()
    {
        var pack = Folder();
        Directory.CreateDirectory(Path.Combine(pack, "mod_wayside-shrine", "pictures"));
        Png(pack, Path.Combine("mod_wayside-shrine", "pictures", "shrine.png.png"), 8, 5, Rgb(7, 8, 9));
        var loaded = HdPack.Load(pack);
        Assert.Equal(Rgb(7, 8, 9), loaded.Find(Shrine)!.Argb[0]);
        Assert.Contains(loaded.Problems, p => p.Contains("mod_wayside-shrine_pictures_shrine.png", StringComparison.Ordinal));
        Png(pack, "mod_wayside-shrine_pictures_shrine.png", 8, 5, Rgb(4, 5, 6));
        Assert.Equal(Rgb(4, 5, 6), HdPack.Load(pack).Find(Shrine)!.Argb[0]);
    }

    private static void UsePngReader() => ModPictures.ReadImage ??= path =>
    {
        var image = PngCodec.Read(path);
        return (image.Width, image.Height, image.Argb);
    };

    private static string Folder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "darklands-mod-pictures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string Png(string folder, string name, int width, int height, uint colour = 0xFF808080u)
    {
        var path = Path.Combine(folder, name);
        PngCodec.Write(new RgbaImage(width, height, Enumerable.Repeat(colour, width * height).ToArray()), path);
        return path;
    }
}
