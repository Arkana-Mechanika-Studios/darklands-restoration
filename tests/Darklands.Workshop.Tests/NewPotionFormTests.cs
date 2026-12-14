using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's new potions (release 1.3 R5c), drawn without a screen, on a copy of the example mod in a temporary folder: a new
/// potion is added on a game potion, its formulae starting as the base's; its fields and its formulae's set (a risk out of range and a
/// slot that is not an ingredient refused), saved and checked; the layer the page tries holds it as a new item after the mod's own and
/// its formulae after the game's 66; the translation template holds its texts; Try opens the bench with its formulae known and a grade's
/// ingredients. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of the panel is saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewPotionFormTests
{
    private const int Draught = 115, Sunburst = 0x65;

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
    public async Task ANewPotionIsAddedCheckedAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-new-potion-form").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1600 };
                window.Show();
                window.OpenMod(folder);
                var project = window.Project!;
                // the sample's own potion, the pilgrim's draught (records/formulae.json): 10 below the base's mystic numbers
                var sample = Assert.Single(project.AddedPotions);
                Assert.Equal(("wayside-shrine:pilgrims-draught", Draught), (sample.Id, sample.Base));
                Assert.Equal(Enumerable.Range(0, 3).Select(g => project.BaseFormula(Draught, g).MysticNumber - 10), sample.Grades.Select(g => g.MysticNumber));
                var kind = RecordCatalogue.Kind("formula")!;
                window.ShowKind(kind);
                window.ShowRecord(60);
                // the picture: the sample's own potion, before this test adds one
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var heading = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .First(t => t.Text == "New potions");
                if (shots is { Length: > 0 })
                {
                    // the detail's scroll viewer, moved so the panel's heading is at its top
                    var scroll = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(heading)!;
                    var at = Avalonia.VisualExtensions.TranslatePoint(heading, new Avalonia.Point(0, 0), (Avalonia.Visual)scroll.Content!)!.Value;
                    scroll.Offset = new Avalonia.Vector(0, Math.Max(0, at.Y - 20));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-18-new-potions.png"));
                }

                // a base that is not a game potion and a name too long are refused
                Assert.NotNull(window.AddNewPotion("Sunfire", 94));
                Assert.Contains("20", window.AddNewPotion("A potion name far too long here", Sunburst), StringComparison.Ordinal);
                Assert.Single(project.AddedPotions);

                // a new potion on the Sunburst: its id from the name, its formulae the base's to start with
                Assert.Null(window.AddNewPotion("Pilgrim's sunfire", Sunburst));
                var potion = project.AddedPotions[1];
                Assert.Equal(("wayside-shrine:pilgrims-sunfire", Sunburst), (potion.Id, potion.Base));
                Assert.Equal(project.BaseGrades(Sunburst).Select(g => (g.MysticNumber, g.Risk)), potion.Grades.Select(g => (g.MysticNumber, g.Risk)));
                Assert.Contains("thrown in battle", NewPotions.BaseNotes(Sunburst)[0], StringComparison.Ordinal);
                // its fields and its formulae's, through the check
                Assert.Null(window.SetNewPotionField(potion.Id, NewPotions.ShortNameField, "Sunfire"));
                Assert.Null(window.SetNewPotionField(potion.Id, NewPotions.ValueField, "40"));
                Assert.NotNull(window.SetNewPotionField(potion.Id, NewPotions.ValueField, "many"));
                Assert.Null(window.SetNewPotionGrade(potion.Id, 1, NewPotions.MysticNumberField, "33"));
                Assert.Null(window.SetNewPotionGrade(potion.Id, 1, NewPotions.NameField, "Pilgrim's sunfire, strong"));
                Assert.NotNull(window.SetNewPotionGrade(potion.Id, 1, NewPotions.RiskField, "3"));
                Assert.NotNull(window.SetNewPotionGrade(potion.Id, 0, "ingredient1Item", "50"));
                Assert.Null(window.SetNewPotionGrade(potion.Id, 0, "ingredient1Count", "4"));
                potion = project.AddedPotions[1];
                Assert.Equal(("Sunfire", (int?)40, 33, "Pilgrim's sunfire, strong", 4),
                    (potion.ShortName, potion.Value, potion.Grades[1].MysticNumber, potion.Grades[1].Name, potion.Grades[0].Slots[0].Count));

                // saved, read back as it is, and checked as the game checks it
                window.Save();
                Assert.True(project.SavedFilesMatch());
                Assert.Empty(window.RunCheck());
                var text = File.ReadAllText(Path.Combine(folder, "records", "formulae.json"));
                Assert.Contains("\"wayside-shrine:pilgrims-sunfire\": { \"base\": \"item:101\", \"name\": \"Pilgrim's sunfire\"", text, StringComparison.Ordinal);
                Assert.Contains(project.ChangeList(withGameValues: false), l => l.StartsWith("new potion \"wayside-shrine:pilgrims-sunfire\"", StringComparison.Ordinal));
                // the layer the page tries: an item after the mod's badge and draught (201, 202), its formulae after the draught's (69 to 71)
                var layered = project.Layered;
                Assert.Equal((202, 69), (layered.NewRecordCode("item", potion.Id), layered.NewRecordCode("formula", potion.Id)));
                Assert.Equal(("Pilgrim's sunfire", "Sunfire", 40), (layered.World.Items.Items[202].Name, layered.World.Items.Items[202].ShortName, layered.World.Items.Items[202].Value));
                Assert.Equal((70, "Pilgrim's sunfire, strong", 33), (layered.Formulas[70].Index, layered.Formulas[70].Name, layered.Formulas[70].MysticNumber));
                Assert.Equal(Sunburst, layered.World.PotionOrigin(202));
                // the translation template holds the potion's texts, as an item and as formulae
                var template = project.TextKeyTemplate();
                Assert.Contains("mod-wayside-shrine-item-pilgrims-sunfire-name = Pilgrim's sunfire", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-formula-pilgrims-sunfire-2-name = Pilgrim's sunfire, strong", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-formula-pilgrims-sunfire-1-short = Sunfire", template, StringComparison.Ordinal);

                // Try: the bench with its formulae known and grade 1's ingredients for 2 batches
                Assert.StartsWith("The game starts", window.TryNewPotion(potion.Id, 0, 2), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((potion.Id, "AlchemyScreen"), (scenario.NewPotion, scenario.Screen));
                var slot = potion.Grades[0].Slots[0];
                Assert.Contains(scenario.Items!, i => i.Item == slot.Item && i.Count == 8);

                // removed: the file no longer holds it
                Assert.True(project.RemoveNewPotion(potion.Id));
                window.Save();
                Assert.DoesNotContain("pilgrims-sunfire", File.ReadAllText(Path.Combine(folder, "records", "formulae.json")), StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }
}
