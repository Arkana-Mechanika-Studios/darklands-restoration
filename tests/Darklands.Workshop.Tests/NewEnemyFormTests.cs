using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's new enemy types (release 1.3 R5a), drawn without a screen, on a copy of the example mod in a temporary folder:
/// the mod's road robbers are listed under the enemy form; a new type is added on a game type, its numbers set on every sheet and on one
/// variant's (a number out of range refused), saved beside the robbers and checked; the layer the page tries holds it after the game's
/// types, with sheets of its own; Try starts the game in a battle against it. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of
/// the panel is saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewEnemyFormTests
{
    private const string Robbers = "wayside-shrine:road-robbers";
    private const int Bandit = 7;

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
    public async Task TheSamplesRobbersAreListedAndANewTypeIsAddedCheckedAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-new-enemy-form").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 2400 };
                window.Show();
                window.OpenMod(folder);
                var project = window.Project!;
                var kind = RecordCatalogue.Kind("enemy")!;
                // the sample's robbers, read from its records/enemies.json: the Bandit's three sheets, agility and armour of their own
                var robbers = Assert.Single(project.AddedEnemies);
                Assert.Equal((Robbers, Bandit, "Road robber"), (robbers.Id, robbers.Base, robbers.Name));
                Assert.Equal(22, RecordsProject.NewEnemyValue(robbers, kind.Field("attributeAgility")!, null));
                Assert.Equal(25, RecordsProject.NewEnemyValue(robbers, kind.Field("armourQuality")!, 3));
                Assert.Equal(3, project.SheetsTaken);
                window.ShowKind(kind);
                window.ShowRecord(Bandit);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                // the panel is under the enemy's fields: listed, and scrolled to for the picture
                var heading = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .First(t => t.Text == "New enemy types");
                Assert.Contains(Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>(),
                    t => t.Text == "3 sheet(s) of its own.");
                if (shots is { Length: > 0 })
                {
                    // the detail's scroll viewer, moved so the panel's heading is at its top
                    var scroll = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(heading)!;
                    var at = Avalonia.VisualExtensions.TranslatePoint(heading, new Avalonia.Point(0, 0), (Avalonia.Visual)scroll.Content!)!.Value;
                    scroll.Offset = new Avalonia.Vector(0, Math.Max(0, at.Y - 20));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-16-new-enemies.png"));
                }

                // a name too long, and a base that is not a game type, are refused
                Assert.Contains("20", window.AddNewEnemy("A name much longer than twenty", Bandit), StringComparison.Ordinal);
                Assert.NotNull(window.AddNewEnemy("Ghoul", 82));
                Assert.Single(project.AddedEnemies);

                // a new type on the Bandit: its id from the name, a number on every sheet, one on variant 2, one out of range refused
                Assert.Null(window.AddNewEnemy("Toll keeper", Bandit));
                var keeper = project.AddedEnemies[1];
                Assert.Equal(("wayside-shrine:toll-keeper", Bandit), (keeper.Id, keeper.Base));
                Assert.Null(window.SetNewEnemyField(keeper.Id, "attributeStrength", null, "24"));
                Assert.Null(window.SetNewEnemyField(keeper.Id, "skillEdgedWeapons", 2, "35"));
                Assert.NotNull(window.SetNewEnemyField(keeper.Id, "attributeStrength", null, "300"));
                Assert.NotNull(window.SetNewEnemyField(keeper.Id, "template", null, "4"));
                keeper = project.AddedEnemies[1];
                Assert.Equal(24, RecordsProject.NewEnemyValue(keeper, kind.Field("attributeStrength")!, null));
                Assert.Equal(35, RecordsProject.NewEnemyValue(keeper, kind.Field("skillEdgedWeapons")!, 2));
                Assert.Equal(6, project.SheetsTaken);

                // saved beside the robbers, read back as they are, and checked as the game checks them
                window.Save();
                Assert.True(project.SavedFilesMatch());
                Assert.Empty(window.RunCheck());
                var text = File.ReadAllText(Path.Combine(folder, "records", "enemies.json"));
                Assert.Contains($"\"{Robbers}\"", text, StringComparison.Ordinal);
                Assert.Contains("\"wayside-shrine:toll-keeper\": { \"base\": \"enemy:7\"", text, StringComparison.Ordinal);
                Assert.Contains(project.ChangeList(withGameValues: false), l => l.StartsWith("new enemy type \"wayside-shrine:toll-keeper\"", StringComparison.Ordinal));
                // the layer the page tries: type 82 the robbers, 83 the keeper, each on sheets of its own after the game's 71
                var layered = project.Layered.Enemies;
                Assert.Equal(84, layered.Types.Count);
                Assert.Equal(71 + 6, layered.Templates.Count);
                Assert.Equal((71, 74), ((int)layered.Types[82].Template, (int)layered.Types[83].Template));
                Assert.Equal(project.Game.Enemies.Types[Bandit].Flags & 0x3F, layered.Types[83].Flags & 0x3F);
                // the translation template holds the new types' names
                Assert.Contains("mod-wayside-shrine-enemy-toll-keeper-name = Toll keeper", project.TextKeyTemplate(), StringComparison.Ordinal);

                // Try: a battle on the road against 3 of the keepers at quality 2
                Assert.StartsWith("The game starts", window.TryNewEnemy(keeper.Id, 2, 3), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal(("wayside-shrine:toll-keeper", 2, 3), (scenario.Battle!.NewEnemy, scenario.Battle.Quality, scenario.Battle.Count));

                // removed: the file no longer holds it
                Assert.True(project.RemoveNewEnemy(keeper.Id));
                window.Save();
                Assert.DoesNotContain("toll-keeper", File.ReadAllText(Path.Combine(folder, "records", "enemies.json")), StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>A card naming a new enemy type the mod does not add is the Workshop check's finding (the game would not play the mod alone).</summary>
    [Fact]
    public void ACardNamingANewTypeTheModDoesNotAddIsAFinding()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-new-enemy-check").FullName;
        try
        {
            var folder = Path.Combine(root, "wayside-shrine");
            CopyFolder(SampleMod(), folder);
            File.Delete(Path.Combine(folder, "records", "enemies.json"));
            var project = RecordsProject.Open(folder, Darklands.Content.GameData.For(files));
            Assert.Contains(project.Check(), f => f.Where == Robbers && f.Message.Contains("which the mod does not add", StringComparison.Ordinal));
            // the uses of the cards still list (the type unnumbered, named "?")
            Assert.NotEmpty(project.CardUses());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
