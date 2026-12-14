using Avalonia.Headless;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Records;
using Darklands.Rendering;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The enemy form's battle figures (release 1.3, battle seam Q2 and Q3): the type's animations, each the game's until the mod has a
/// PNG for it; the templates the Workshop writes are the game's frames exactly (palette PNGs), named by the check as long as they are
/// unchanged, and the mod's once drawn over; a PNG already there is never overwritten.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class FiguresPanelTests
{
    [Fact]
    public async Task TheTemplatesAreTheGamesFramesAndTheFormSaysWhatEachFigureIs()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-figures-panel").FullName;
        var folder = CopySample("wayside-shrine", Path.Combine(root, "wayside-shrine"));
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1400 };
                window.Show();
                window.OpenMod(folder);
                window.ShowKind(RecordCatalogue.Kind("enemy")!);
                window.ShowRecord(7);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                List<string> Words() => [.. Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>().Select(t => t.Text ?? "")];
                Assert.Contains("Battle figures", Words());
                Assert.Contains(Words(), w => w.EndsWith(": the game's", StringComparison.Ordinal) && w.Contains(".png: ", StringComparison.Ordinal));

                var project = window.Project!;
                var sheets = EnemySheets.Of(project.Game.FileBytes("DARKLAND.ENM"), 7);
                var animations = RecordsProject.FigureAnimations(project.Game, sheets);
                var written = project.WriteFigureTemplates("enemy-7", sheets);
                Assert.Equal(animations.Count, written.Count);
                var (file, game) = animations[0];
                var grid = FigureGrid.Of(game);
                var path = Path.Combine(project.FiguresFolder("enemy-7"), file + ".png");
                var (width, height, indices) = PngCodec.ReadSizeAndIndices(path);
                Assert.Equal((grid.Width, grid.Height), (width, height));
                Assert.Equal(grid.Indices(), indices);
                Assert.StartsWith("the mod's, still the game's own frames", RecordsWindow.FigureState(project.FiguresFolder("enemy-7"), file, grid));

                // drawn over: one pixel of the first frame changed, and the template is not written again over it
                var drawn = indices!.ToArray();
                var pixel = Array.FindIndex(drawn, i => i != 0);
                drawn[pixel] = (byte)(drawn[pixel] == 9 ? 10 : 9);
                using (var png = File.Create(path))
                {
                    PngCodec.WriteIndexed(width, height, drawn, new byte[768], png);
                }
                Assert.Equal("the mod's", RecordsWindow.FigureState(project.FiguresFolder("enemy-7"), file, grid));
                Assert.Empty(project.WriteFigureTemplates("enemy-7", sheets));
                Assert.Equal(drawn, PngCodec.ReadSizeAndIndices(path).Indices);

                // the form again (another record, then this one), as after the button
                window.ShowRecord(6);
                window.ShowRecord(7);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var lines = Words().Where(w => w.Contains(".png: ", StringComparison.Ordinal)).ToList();
                Assert.True(lines.Any(w => w.StartsWith(file + ".png: ", StringComparison.Ordinal) && w.EndsWith(": the mod's", StringComparison.Ordinal)), string.Join(" | ", lines));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-21-figures.png"));
                    // the templates as written, for a battle shot of a figure drawn over them (they stay on this computer)
                    var kept = Directory.CreateDirectory(Path.Combine(shots, "templates-enemy-7")).FullName;
                    foreach (var png in Directory.EnumerateFiles(project.FiguresFolder("enemy-7")))
                    {
                        File.Copy(png, Path.Combine(kept, Path.GetFileName(png)), overwrite: true);
                    }
                }
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CopySample(string id, string into)
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "docs", "mods", id)))
        {
            at = at.Parent;
        }
        var from = Path.Combine(at!.FullName, "docs", "mods", id);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(into, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        return into;
    }
}
