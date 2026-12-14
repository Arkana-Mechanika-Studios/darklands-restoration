using Avalonia.Headless;
using Darklands.Content;
using Darklands.Core;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's encounters (release 1.3 V7, on "State and quests"): the example's pilgrim on the road with his card, terrain,
/// time, weight and share of the road's roll, and its Try, which starts the game on the encounter's card as if just met on the map.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class EncounterPanelTests
{
    [Fact]
    public async Task TheExamplesEncounterIsShownWithItsShareAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-encounter-panel").FullName;
        var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "wayside-shrine"));
        var saves = Directory.CreateDirectory(Path.Combine(root, "saves")).FullName;
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100, SavesFolder = saves };
                window.Show();
                window.OpenMod(folder);
                window.ShowModState();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var words = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .Select(t => t.Text ?? "").ToList();
                Assert.Contains("Encounters on the road", words);
                Assert.Contains("card 368 on road, by day, weight 2, not again for 7 days", words);
                // the road's table has 29 entries: 2 in 31
                Assert.Contains("road 2 in 31 (6.5%)", words);
                Assert.Contains("Try it, by day", words);
                // the lines on the game's menus (release 1.3 V8): the gate's two, with their way in and card
                Assert.Contains("Lines on the game's menus", words);
                Assert.Contains("...stop at the old pilgrim's shrine by the road.", words);
                Assert.Contains("...go to the old pilgrim, who is waving to you.", words);
                Assert.Equal(2, words.Count(w => w == "on the cityGate by day (card 2), to card 366, with an if"));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    // a tall window, so the encounters' panel (below the quests and values) is in the picture
                    window.Height = 2000;
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-19-encounters.png"));
                }

                // Try: card 368 as met by day near Thorn
                Assert.StartsWith("The game starts", window.TryEncounter(368, 3, night: false), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((368, 3, 12), (scenario.Card, scenario.Place, scenario.Hour));
                Assert.Equal(Darklands.Simulation.CardDispatcher.OverlandMap, scenario.PreviousCard);
                Assert.True(scenario.ModEncounter);
                var state = new Darklands.Core.GameState(new Darklands.Core.Randomness.MscRandom(1));
                for (var i = 0; i < 4; i++)
                {
                    state.Locations.Add(new Darklands.Core.World.Location { Index = i });
                }
                scenario.Apply(state);
                Assert.True(ModStates.EncounterUnderWay(state));

                // Try a line: the game opens on the gate by day in Thorn, with the mod
                started.Clear();
                Assert.StartsWith("The game starts", window.TryAttachment(2, 3, night: false), StringComparison.Ordinal);
                var gateArguments = Assert.Single(started).ArgumentList;
                var gate = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(gateArguments[gateArguments.IndexOf("--scenario") + 1]), out _)!;
                Assert.Equal((2, 3, 12), (gate.Card, gate.Place, gate.Hour));
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AnEncounterIsDescribedWithItsShareOnEachTerrain()
    {
        var entry = new EncounterEntry("m", 366, new HashSet<int> { 12, 13, 14, 15, 16, 17, 24, 0, 5 }, EncounterTime.Night, 3, null, 1);
        Assert.Equal("card 366 on plains, marsh, woods, road, by night, weight 3, not again for 1 day", RecordsWindow.EncounterLine(entry));
        Assert.Equal(["plains 3 in 23 (13%, where the game meets nothing)", "marsh 3 in 20 (15%)", "woods 3 in 19 (15.8%)", "road 3 in 32 (9.4%)"],
            RecordsWindow.Shares(entry).ToList());
    }
}
