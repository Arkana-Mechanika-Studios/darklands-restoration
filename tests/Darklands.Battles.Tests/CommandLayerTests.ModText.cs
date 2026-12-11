using Darklands.Content;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

// A mod card's text in another language (release 1.3, V1; docs/MODS.md "Translating a mod"): its page and option keys, from the
// mod's own text/<language>/ files or a language pack (which wins), drawn on the card screen; a bad translation keeps the mod's words.
public sealed partial class CommandLayerTests
{
    private const string ModCard = """
        { "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "picture": 34, "pages": [
            { "id": "p", "text": "Hello there, travellers.", "options": [ { "text": "Yes.", "next": 2 }, { "text": "No.", "next": 2 } ] } ] } ] }
        """;

    /// <summary>
    /// The mod card's menu drawn with the language pack in <paramref name="pack"/> (null: none) and the mod's own files of
    /// <paramref name="modFiles"/> (path under the mod, text), the second line clicked: what was chosen, the frame and the reports.
    /// </summary>
    private static (int Chosen, byte[] Frame, List<string> Reports) ChooseModLine(GameFiles files, string root, string? pack, params (string Path, string Text)[] modFiles)
    {
        var mod = Path.Combine(root, "test-mod-" + Guid.NewGuid().ToString("N")[..6]);
        var id = Path.GetFileName(mod);
        Directory.CreateDirectory(mod);
        File.WriteAllText(Path.Combine(mod, ModFolder.ManifestName), ModCard);
        foreach (var (path, text) in modFiles)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(mod, path))!);
            File.WriteAllText(Path.Combine(mod, path), text.Replace("{id}", id, StringComparison.Ordinal));
        }
        var off = new MouseState(5, 5, MouseButtons.None);
        GameUi? ui = null;
        byte[]? frame = null;
        (int, MouseState) Line(int n, MouseButtons buttons) =>
            CardScreen.OptionPoint(n) is var (x, y) ? (0, new MouseState(x, y, buttons)) : (0, off);
        var host = new ScriptHost(
            () => (0, off), () => (Keys.Enter, off),
            () =>
            {
                if (ui?.CommandTargets is null)
                {
                    return null;
                }
                frame = (byte[])ui!.Canvas.Screen.Pixels.Clone();
                return Line(1, MouseButtons.None);
            },
            () => Line(1, MouseButtons.Left), () => Line(1, MouseButtons.None));
        var world = WorldData.Load(files);
        ui = new GameUi(host, new GameAssets(files));
        var reports = new List<string>();
        if (pack is not null)
        {
            Assert.True(ui.UseLanguagePack(pack, reports.Add));
        }
        var set = ModSet.Load([ModFolders.Read(mod)]);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        foreach (var texts in set.Texts)
        {
            ui.Assets.AddMessages(texts);
        }
        ui.ModTexts = ModTranslations.Of(set, reports.Add);
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        Darklands.Cards.CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        context = new Darklands.Cards.CardContext(state, world, screen);
        screen.Show("$Test00", Darklands.Cards.PictureNames.Of(34));
        var chosen = screen.Choose(0, Enumerable.Repeat(Darklands.Cards.OptionState.Enabled, 2).ToList());
        return (chosen, frame!, reports);
    }

    /// <summary>A language pack (tagged de) with these Fluent files (path under text/de, text).</summary>
    private static string TestPack(string root, params (string Path, string Text)[] files)
    {
        var folder = Path.Combine(root, "pack-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(Path.Combine(folder, "text", "de"));
        File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "de" }""");
        foreach (var (path, text) in files)
        {
            File.WriteAllText(Path.Combine(folder, "text", "de", path), text);
        }
        return folder;
    }

    [Fact]
    public void AModsTextIsTranslatedByItsOwnFilesAndALanguagePackWins()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-modtext").FullName;
        try
        {
            var english = ChooseModLine(files, root, null);
            // a pack without the mod's keys: the mod's own words, as without a pack
            var plainPack = TestPack(root);
            var untranslated = ChooseModLine(files, root, plainPack);
            Assert.Equal(english.Frame, untranslated.Frame);
            // the mod's own file for the pack's language: the page and its first option (the second keeps the mod's words)
            const string translated = "mod-{id}-card-366-p = [Well met, travellers.]\nmod-{id}-card-366-p-option-1 = [Yes.]\n";
            var own = ChooseModLine(files, root, plainPack, ("text/de/cards.ftl", translated));
            Assert.Equal(english.Chosen, own.Chosen);
            Assert.NotEqual(english.Frame, own.Frame);
            Assert.DoesNotContain(own.Reports, r => r.Contains("mod text", StringComparison.Ordinal));
            // without a language pack the mod's file is not read
            var noPack = ChooseModLine(files, root, null, ("text/de/cards.ftl", translated));
            Assert.Equal(english.Frame, noPack.Frame);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ALanguagePacksTranslationOfAModWinsOverTheModsOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-modtext").FullName;
        try
        {
            // the mod's id is drawn at random per run: the pack's key is written once the mod's folder exists, so read the id first
            const string translated = "mod-{id}-card-366-p = [Well met, travellers.]\n";
            var own = ChooseModLine(files, root, TestPack(root), ("text/de/cards.ftl", translated));
            var modId = Directory.EnumerateDirectories(root, "test-mod-*").Select(Path.GetFileName).Single()!;
            var pack = TestPack(root, ("mods.ftl", $"mod-{modId}-card-366-p = [Welcome, strangers.]\n"));
            var mod = Path.Combine(root, modId);
            var set = ModSet.Load([ModFolders.Read(mod)]);
            var translations = ModTranslations.Of(set, null);
            var language = Darklands.Localization.LanguagePack.Load(pack, out _)!;
            Assert.Equal("[Welcome, strangers.]", translations.Get(language, $"mod:{modId}/card-366-p"));
            var languageWithout = Darklands.Localization.LanguagePack.Load(TestPack(root), out _)!;
            Assert.Equal("[Well met, travellers.]", translations.Get(languageWithout, $"mod:{modId}/card-366-p"));
            // a mod's file answers only its own keys
            Assert.Null(translations.Get(languageWithout, "mod:another-mod/card-366-p"));
            Assert.NotEmpty(own.Frame);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ABadTranslationOfAModKeepsItsOwnWordsWithOneLine()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-modtext").FullName;
        try
        {
            var english = ChooseModLine(files, root, null);
            // an option line too many: the block would not keep the mod's two options
            var bad = ChooseModLine(files, root, TestPack(root),
                ("text/de/cards.ftl", "mod-{id}-card-366-p = [Hello.]<br><opt>[One.]<br><opt>[Two.]\n"));
            Assert.Equal(english.Frame, bad.Frame);
            Assert.Single(bad.Reports, r => r.Contains("mod text: mod:test-mod-", StringComparison.Ordinal) && r.Contains("the mod's own text is shown", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
