using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's enemy form (release 1.3 step R3), drawn without a screen: an enemy type's record changes every variant of its
/// kind or one, lists the types sharing the kind, shows the sheet as the battle's information screen draws it (the game's and the
/// mod's), picks weapons by item, saves enemies.json, and Try starts a battle against a band of it. With
/// DARKLANDS_WORKSHOP_RECORDS_SHOTS set, pictures of it are saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class EnemyFormTests
{
    private const int Bandit = 7;

    [Fact]
    public async Task AnEnemyIsMadeTougherCheckedAndTriedInABattle()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-enemy-form").FullName;
        var folder = Path.Combine(root, "tougher-test");
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100 };
                window.Show();
                void Shot(string name)
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, name + ".png"));
                    }
                }
                var enemies = RecordCatalogue.Kind("enemy")!;
                window.NewMod(folder);
                window.ShowKind(enemies);
                window.ShowRecord(Bandit);
                Assert.Equal(3, enemies.Variants(Darklands.Content.GameData.For(files), Bandit));
                // the game's sheet as the information screen draws it: the mod's is the same before a change
                Assert.Equal(window.InfoLines(Bandit, 1, withMod: false), window.InfoLines(Bandit, 1, withMod: true));

                // every variant: stronger, better trained, a long sword for the second hand weapon
                Assert.Null(window.SetField("attributeStrength", "26"));
                Assert.Null(window.SetField("skillEdgedWeapons", "50"));
                Assert.Null(window.SetField("weapon2", "3"));
                Assert.Equal("Attribute: Strength must be from 0 to 127", window.SetField("attributeStrength", "200"));
                Assert.StartsWith("Hand weapon 1: item 91's type", window.SetField("weapon1", "91"), StringComparison.Ordinal);
                // the first variant's screen changes (another sword, a higher grade); every sheet of the kind is stronger
                Assert.NotEqual(window.InfoLines(Bandit, 1, withMod: false), window.InfoLines(Bandit, 1, withMod: true));
                Assert.All(new[] { 10, 11, 12 }, t => Assert.Equal(26, window.Project!.Layered.Enemies.Templates[t].Attributes[1]));
                window.ShowRecord(Bandit);
                Shot("records-9-enemy-form");

                // one variant only: the third (a band of quality 3); the first is the game's again
                Assert.Null(window.SetVariant(3));
                Assert.Equal(3, window.Project!.Variant(enemies, Bandit));
                Assert.Equal(window.InfoLines(Bandit, 1, withMod: false), window.InfoLines(Bandit, 1, withMod: true));
                var third = window.Project.Layered.Enemies;
                Assert.Equal((26, 50), ((int)third.Templates[12].Attributes[1], (int)third.Templates[12].Skills[0]));
                Assert.Equal(Darklands.Content.GameData.For(files).Original.Enemies.Templates[10].Attributes[1], third.Templates[10].Attributes[1]);
                Assert.Equal("this enemy's kind has variants 1 to 3", window.SetVariant(4));
                Assert.All(window.Project.Patches, p => Assert.Equal(3, p.Variant));
                // the third variant already carries that sword: a value equal to the game's there is left out
                Assert.DoesNotContain(window.Project.Patches, p => p.Field == "weapon2");
                Assert.Null(window.SetVariant(null));

                // saved as the game reads it, and the game's check finds nothing
                window.Save();
                var file = Path.Combine(folder, "records", "enemies.json");
                Assert.Contains("\"enemy:7\": { \"attributeStrength\": 26, \"skillEdgedWeapons\": 50 }", File.ReadAllText(file));
                Assert.Empty(window.RunCheck());
                Assert.True(window.Project.SavedFilesMatch());

                // Try: a band of four at quality 3 on the road, with the mod
                Assert.StartsWith("The game starts", window.TryBattle(Bandit, 3, 4), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal(new Darklands.Simulation.ScenarioBattle { Type = Bandit, Quality = 3, Count = 4 }, scenario.Battle);
                Assert.Equal(Darklands.Simulation.CardDispatcher.OverlandMap, scenario.Card);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// The card form of a battle (release 1.3 V5): the enemy's page lists the battles of the mod's cards (the example's robbers on the
    /// road), with the band named from the player's files and where each result leads, and Try starts the game on the card.
    /// </summary>
    [Fact]
    public async Task TheBattlesOfTheModsCardsAreShownAndTriedFromTheEnemysPage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-card-battle").FullName;
        var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "wayside-shrine"));
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100 };
                window.Show();
                window.OpenMod(folder);
                window.ShowKind(RecordCatalogue.Kind("enemy")!);
                window.ShowRecord(Bandit);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var words = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .Select(t => t.Text ?? "").ToList();
                // the robbers are the mod's own type built on the Bandit (1.3 R5a): the band named by its id and the mod's name
                Assert.Contains("Battles in the mod's cards", words);
                Assert.Contains("Card 367, page \"fight\"  (fights a new type built on this enemy)", words);
                Assert.Contains("a battle on the road (field 0x2F): 3 to 5 x wayside-shrine:road-robbers (Road robber) at quality lore / 4 + 1", words);
                Assert.Contains("won: page \"won\", fled: page \"fled\", beaten: page \"beaten\", surrendered: page \"surrendered\"", words);
                // the example's battle settles every result itself: no note
                Assert.DoesNotContain(words, w => w.StartsWith("Note:", StringComparison.Ordinal));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-10-card-battle-form.png"));
                }

                // Try: the game starts on card 367 at a city, with the mod
                Assert.StartsWith("The game starts", window.TryCard(367, 3), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((367, 3, (Darklands.Simulation.ScenarioBattle?)null), (scenario.Card, scenario.Place, scenario.Battle));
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
