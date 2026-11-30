using Darklands.Localization;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// 1.2 (the translator's path): the pack's fonts and layout, written by hand, are read again before the check and a test game. A
/// file half written or mistyped is said, never thrown; a layout.json that cannot be read is never saved over.
/// </summary>
public sealed class PackFilesReadAgainTests
{
    [Fact]
    public void ABrokenLayoutFileIsSaidAndNeverSavedOver()
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-reread-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "fr", "Test", null, game);
            Assert.Null(project.LayoutsProblem);
            // the translator's own file, half written as their editor saves it
            var layout = Path.Combine(folder, SlotLayouts.FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(layout)!);
            const string Broken = """{ "screens": { "CharacterSheetScreen": { "age.column": { "x": 28""";
            File.WriteAllText(layout, Broken);
            project.ReadLayoutsAgain();
            Assert.NotNull(project.LayoutsProblem);
            // no layout is set over it (the editor says so instead), and the pack saved: the translator's file stays as they left it
            var leave = project.Entries.First(e => e.Key == "exe:DS:2FF2");
            Assert.Throws<InvalidOperationException>(() => project.SetLayout(leave, new SlotLayout(Width: 130, Lines: 2)));
            project.Set(leave, "Quitter");
            project.Save();
            Assert.Equal(Broken, File.ReadAllText(layout));
            // mended by hand: read again, no problem
            File.WriteAllText(layout, """{ "screens": {} }""");
            project.ReadLayoutsAgain();
            Assert.Null(project.LayoutsProblem);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AHalfWrittenFontFileIsSaidAndTheGamesFontIsUsed()
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-refont-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "zh-Hans", "Test", null, game);
            Directory.CreateDirectory(Path.Combine(folder, "fonts"));
            File.WriteAllText(Path.Combine(folder, "fonts", "slot1.json"), """{ "ttf": "GridTest8.ttf", "si""");
            var preview = new TextPreview(project);
            var problems = preview.ReloadFonts();
            Assert.NotEmpty(problems);
            // the text is still drawn (in the game's font)
            var entry = project.Entries.First(e => e.Key == "exe:DS:2FF2");
            Assert.NotNull(preview.Render(entry, "Quitter"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
