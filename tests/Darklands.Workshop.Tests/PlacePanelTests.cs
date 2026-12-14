using Avalonia.Headless;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's place form (release 1.3 R6): the moved-village example's Glogau stands three columns east of the game's
/// square; the picker puts a place where it is clicked and checks the square (land, not a city's, the map's edge); a city and a
/// lair say why they do not move; Try starts a new game at the place on its arrival card as the mod leaves it.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PlacePanelTests
{
    [Fact]
    public async Task TheMovedVillageIsShownOnItsMapAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-place-panel").FullName;
        var folder = CopySample("moved-village", Path.Combine(root, "moved-village"));
        var saves = Directory.CreateDirectory(Path.Combine(root, "saves")).FullName;
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1400, SavesFolder = saves };
                window.Show();
                window.OpenMod(folder);
                window.ShowKind(RecordCatalogue.Kind("place")!);
                window.ShowRecord(128);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                List<string> Words() => [.. Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>().Select(t => t.Text ?? "")];
                Assert.Contains("On the map", Words());
                Assert.Contains("Stands at (269, 415); in the game at (266, 415).", Words());
                Assert.Equal((269, 415), window.PlaceSquare(128, withMod: true));
                Assert.Empty(window.PlaceCheck(128));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-20-place.png"));
                }

                // a click at the map's edge is refused by the check; back on land it stands
                Assert.Null(window.PickSquare(0, 415));
                Assert.Contains(window.PlaceCheck(128), l => l.Contains("the map's edge", StringComparison.Ordinal));
                Assert.Null(window.PickSquare(269, 415));
                Assert.Empty(window.PlaceCheck(128));

                // Try: a new game at Glogau, on the mod's card 380
                Assert.StartsWith("The game starts", window.TryPlace(128), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((380, 128, 12), (scenario.Card, scenario.Place, scenario.Hour));

                // a city does not move: the picker says why
                window.ShowRecord(5);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Contains("A city's square is part of the world map itself: a city does not move.", Words());
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    // a copy of a sample mod of the repository, so the test writes only to its own folder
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
