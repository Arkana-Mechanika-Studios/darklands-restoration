using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Simulation.Mods;

namespace Darklands.Rendering.Tests;

/// <summary>
/// Packs as mods (mod spec §3.2, loader question 6, release 1.3 step L2): a pack folder without mod.json is a cosmetic mod; the played
/// mods' pictures lie over the settings' picture pack, the later winning; one language and one set of fonts play at a time.
/// </summary>
public sealed class PacksAsModsTests
{
    private static RgbaImage Solid(uint argb)
    {
        var image = new RgbaImage(1, 1);
        Array.Fill(image.Argb, argb);
        return image;
    }

    // a folder of the scratch folder, made
    private static string Folder(Scratch scratch, string name)
    {
        var folder = Path.Combine(scratch.Path, name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    // a translation pack: pack.json naming the language, one Fluent file
    private static string Translation(Scratch scratch, string name, string language)
    {
        var folder = Folder(scratch, name);
        File.WriteAllText(Path.Combine(folder, "pack.json"), $$"""{ "name": "{{name}} words", "language": "{{language}}" }""");
        Directory.CreateDirectory(Path.Combine(folder, "text", language));
        File.WriteAllText(Path.Combine(folder, "text", language, "screens.ftl"), "a = b\n");
        return folder;
    }

    private static ModSet Load(ModPackSettings? packs, params string[] folders) =>
        ModSet.Load(folders.Select(ModFolders.Read), packs: packs);

    [Fact]
    public void APackFolderIsACosmeticModThatMarksNoSave()
    {
        using var scratch = new Scratch();
        scratch.Png("old-pictures/PICS/STARTSCR.PIC.png", Solid(0xFF010203));
        var folder = Path.Combine(scratch.Path, "old-pictures");
        Assert.True(ModFolders.IsMod(folder));
        var manifest = ModFolders.Read(folder);
        Assert.Null(manifest.Problem);
        Assert.Equal(["pictures"], manifest.Pack!.Kinds);
        var set = Load(null, folder);
        var mod = Assert.Single(set.Played);
        Assert.True(mod.IsPackFolder);
        Assert.False(mod.IsGameplay);
        Assert.Equal("old-pictures", mod.Source.Id);
        Assert.Empty(set.Marks);
        Assert.Equal([Path.GetFullPath(folder)], set.PictureLayers);
        var (results, _) = ModCheck.Run([manifest], null);
        Assert.Equal("cosmetic", results[0].Class);
        var said = new StringWriter();
        ModCheck.Print(results, said);
        Assert.Contains("a pack folder, no mod.json; kinds: pictures; cosmetic", said.ToString());
    }

    [Fact]
    public void AFolderWithNoPackNorManifestIsNoMod()
    {
        using var scratch = new Scratch();
        var folder = Folder(scratch, "notes");
        File.WriteAllText(Path.Combine(folder, "readme.txt"), "nothing");
        Assert.False(ModFolders.IsMod(folder));
        Assert.Contains("no pack", ModFolders.Read(folder).Problem);
    }

    [Fact]
    public void TheLaterModWinsAPictureAndTheSettingsPackComesFirst()
    {
        using var scratch = new Scratch();
        scratch.Png("settings-pack/PICS/STARTSCR.PIC.png", Solid(0xFF000001));
        scratch.Png("settings-pack/COMMONSP.IMG#12.png", Solid(0xFF000002));
        scratch.Png("first/PICS/STARTSCR.PIC.png", Solid(0xFF000003));
        scratch.Png("second/PICS/STARTSCR.PIC.png", Solid(0xFF000004));
        // a spec-1 mod's pictures/ is its layer; its mod.json says it holds pictures
        scratch.Png("spec-one/pictures/COMMONSP.IMG#12.png", Solid(0xFF000005));
        File.WriteAllText(Path.Combine(scratch.Path, "spec-one", "mod.json"),
            """{ "spec": 1, "id": "spec-one", "name": "Spec one", "version": "1.0.0", "engine": "*", "kinds": ["pictures"] }""");
        var set = Load(null, Path.Combine(scratch.Path, "first"), Path.Combine(scratch.Path, "second"), Path.Combine(scratch.Path, "spec-one"));
        Assert.Equal(3, set.Played.Count);
        Assert.Empty(set.Marks);
        var pack = HdPack.Load([Path.Combine(scratch.Path, "settings-pack"), .. set.PictureLayers]);
        Assert.Equal(0xFF000004u, pack.Find(@"PICS\STARTSCR.PIC")!.Argb[0]);
        Assert.Equal(0xFF000005u, pack.Find("COMMONSP.IMG#12")!.Argb[0]);
        Assert.Equal(Path.GetFullPath(Path.Combine(scratch.Path, "settings-pack")), pack.Folder);
    }

    [Fact]
    public void OnlyTheLastLanguageInTheOrderPlays()
    {
        using var scratch = new Scratch();
        var first = Translation(scratch, "first-words", "xx");
        var second = Translation(scratch, "second-words", "yy");
        var set = Load(null, first, second);
        Assert.Equal(second, set.LanguageMod!.Folder);
        var left = set.Mods.Single(m => m.Folder == first);
        Assert.DoesNotContain(left, set.Played);
        Assert.Contains("only one language plays at a time in 1.3", Assert.Single(set.WhyNotPlayed(left)));
        Assert.Contains("second-words", set.WhyNotPlayed(left)[0]);
    }

    [Fact]
    public void TheSettingsLanguageAndFontsWinOverAMods()
    {
        using var scratch = new Scratch();
        var words = Translation(scratch, "mod-words", "xx");
        var fonts = Folder(scratch, "mod-fonts");
        File.WriteAllText(Path.Combine(fonts, "pack.json"), """{ "fonts": true }""");
        Directory.CreateDirectory(Path.Combine(fonts, "fonts"));
        File.WriteAllText(Path.Combine(fonts, "fonts", "slot1.json"), "{}");
        Assert.True(ModFolder.From(ModFolders.Read(fonts)).IsFontPack);
        var played = Load(null, words, fonts);
        Assert.Equal(words, played.LanguageMod!.Folder);
        Assert.Equal(fonts, played.FontMod!.Folder);
        var chosen = Load(new ModPackSettings(Path.Combine(scratch.Path, "de"), Path.Combine(scratch.Path, "hd-fonts")), words, fonts);
        Assert.Empty(chosen.Played);
        Assert.Null(chosen.LanguageMod);
        Assert.Contains("the language pack chosen in the settings (de)", chosen.WhyNotPlayed(chosen.Mods[0])[0]);
        Assert.Contains("only one set of fonts plays at a time in 1.3, and the font pack chosen in the settings (hd-fonts)", chosen.WhyNotPlayed(chosen.Mods[1])[0]);
    }

    [Fact]
    public void AModsOwnCardTranslationsAreNotALanguage()
    {
        using var scratch = new Scratch();
        var mod = Folder(scratch, "card-mod");
        File.WriteAllText(Path.Combine(mod, "mod.json"), """
            { "spec": 1, "id": "card-mod", "name": "Card mod", "version": "1.0.0", "engine": "*", "kinds": ["cards", "text"],
              "cards": [ { "number": 370, "name": "$CardModA", "pages": [ { "id": "start", "text": "Hello.", "options": [ { "text": "Bye", "next": "map" } ] } ] } ] }
            """);
        Directory.CreateDirectory(Path.Combine(mod, "text", "xx"));
        File.WriteAllText(Path.Combine(mod, "text", "xx", "cards.ftl"), "mod-card-mod-card-370-start = Hallo.\n");
        var read = ModFolder.From(ModFolders.Read(mod));
        Assert.Null(read.Language);
        Assert.Null(read.Pack);
        Assert.True(read.IsGameplay);
    }
}
