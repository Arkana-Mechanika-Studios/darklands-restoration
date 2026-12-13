using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's new items (release 1.3 R5), drawn without a screen, on a copy of the example mod in a temporary folder: the
/// mod's pilgrim's badge is listed under the items; a stand-in the game tests by number is refused with the reason; a new item is
/// added, its fields set (and a value out of range refused), saved beside the badge and checked; Try starts the game carrying it,
/// and opens the load screen on the Try's saves without the mod and with it. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of
/// the panel is saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewItemFormTests
{
    private const string Badge = "wayside-shrine:pilgrim-badge";
    private const int IronSpike = 60;

    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    [Fact]
    public async Task TheSamplesBadgeIsListedAndANewItemIsAddedCheckedAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-new-item-form").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1500 };
                window.Show();
                window.OpenMod(folder);
                var project = window.Project!;
                // the sample's badge, read from its records/items.json
                var badge = Assert.Single(project.AddedItems);
                Assert.Equal(new NewItem(Badge, IronSpike, "Pilgrim's badge", "Badge", Value: 8, NotTraded: true), badge);
                window.ShowKind(RecordCatalogue.Kind("item")!);
                window.ShowRecord(IronSpike);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-15-new-items.png"));
                }

                // a potion and an empty slot cannot be stand-ins; nor can a name too long for the item list
                Assert.Contains("potions", window.AddNewItem("Holy water", 95), StringComparison.Ordinal);
                Assert.Contains("an empty slot", window.AddNewItem("Holy water", 180), StringComparison.Ordinal);
                Assert.Contains("20 at most", window.AddNewItem("A name much longer than twenty", 20), StringComparison.Ordinal);
                Assert.Single(project.AddedItems);

                // a new item standing in as a game item: its id from the name, its fields set, a weight out of range refused
                Assert.Null(window.AddNewItem("Shrine token", 20));
                var token = project.AddedItems[1];
                Assert.Equal(("wayside-shrine:shrine-token", 20), (token.Id, token.StandIn));
                Assert.Null(window.SetNewItemField(token.Id, NewItems.ValueField, "3"));
                Assert.Null(window.SetNewItemField(token.Id, NewItems.ShortNameField, "Token"));
                Assert.Contains("0 to 255", window.SetNewItemField(token.Id, NewItems.WeightField, "300"), StringComparison.Ordinal);
                Assert.Contains("cannot be a stand-in", window.SetNewItemField(token.Id, NewItems.StandInField, "item:64"), StringComparison.Ordinal);
                Assert.Null(window.SetNewItemField(token.Id, NewItems.NotTradedField, "true"));
                Assert.Equal(new NewItem("wayside-shrine:shrine-token", 20, "Shrine token", "Token", Value: 3, NotTraded: true), project.AddedItems[1]);

                // saved beside the badge, read back as they are, and checked as the game checks them
                window.Save();
                Assert.True(project.SavedFilesMatch());
                Assert.Empty(window.RunCheck());
                var text = File.ReadAllText(Path.Combine(folder, "records", "items.json"));
                Assert.Contains($"\"{Badge}\"", text, StringComparison.Ordinal);
                Assert.Contains("\"wayside-shrine:shrine-token\": { \"standIn\": \"item:20\"", text, StringComparison.Ordinal);
                Assert.Contains(project.ChangeList(withGameValues: false), l => l.StartsWith("new item \"wayside-shrine:shrine-token\"", StringComparison.Ordinal));
                // the layer the page tries: item 200 the badge, 201 the token, each with its stand-in's type
                var layered = project.Layered.World.Items.Items;
                Assert.Equal(("Pilgrim's badge", "Shrine token"), (layered[200].Name, layered[201].Name));
                Assert.Equal(layered[20].Type, layered[201].Type);
                // the translation template holds the new items' names
                Assert.Contains("mod-wayside-shrine-item-shrine-token-name = Shrine token", project.TextKeyTemplate(), StringComparison.Ordinal);

                // Try: the first member carries the token at the mod's shrine card of city 3
                Assert.StartsWith("The game starts", window.TryNewItem(token.Id, 366, 3), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((366, 3, "wayside-shrine:shrine-token"), (scenario.Card, scenario.Place, scenario.Items!.Single().NewItem));

                // the Try's saved games: without the mod (no --mod, and --no-mods so the settings file's mods stay out), then with it
                started.Clear();
                Assert.StartsWith("The game starts", window.TrySavedGames(withMod: false), StringComparison.Ordinal);
                arguments = Assert.Single(started).ArgumentList;
                Assert.Contains("--no-mods", arguments);
                Assert.DoesNotContain("--mod", arguments);
                scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out error)!;
                Assert.Equal("LoadGameScreen", scenario.Screen);
                started.Clear();
                Assert.StartsWith("The game starts", window.TrySavedGames(withMod: true), StringComparison.Ordinal);
                Assert.Equal(folder, started.Single().ArgumentList[started.Single().ArgumentList.IndexOf("--mod") + 1]);

                // removed: the file no longer holds it
                Assert.True(project.RemoveNewItem(token.Id));
                window.Save();
                Assert.DoesNotContain("shrine-token", File.ReadAllText(Path.Combine(folder, "records", "items.json")), StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A card naming a new item the mod does not add is the Workshop check's finding (the game would not play the mod alone).</summary>
    [Fact]
    public void ACardNamingANewItemTheModDoesNotAddIsAFinding()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-new-item-check").FullName;
        try
        {
            var folder = Path.Combine(root, "wayside-shrine");
            CopyFolder(SampleMod(), folder);
            File.Delete(Path.Combine(folder, "records", "items.json"));
            var project = RecordsProject.Open(folder, Darklands.Content.GameData.For(files));
            Assert.Contains(project.Check(), f => f.Where == Badge && f.Message.Contains("which the mod does not add", StringComparison.Ordinal));
            // the uses of the cards still list (the item unnumbered, named "?")
            Assert.NotEmpty(project.CardUses());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
