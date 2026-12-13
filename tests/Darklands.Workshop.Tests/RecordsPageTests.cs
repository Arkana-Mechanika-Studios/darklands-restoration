using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page (release 1.3, beta) drawn without a screen: every kind opens and lists its records, a search narrows them, and
/// a record shows one line per field; with a mod open, the items' and cities' fields are edited, checked, tried and packed. With
/// DARKLANDS_WORKSHOP_RECORDS_SHOTS set, pictures of it are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RecordsPageTests
{
    [Fact]
    public async Task EveryKindOpensAndASearchNarrowsIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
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
            foreach (var kind in RecordCatalogue.Kinds)
            {
                window.ShowKind(kind);
                Assert.Same(kind, window.Kind);
                Assert.NotEmpty(window.Listed);
            }
            window.ShowKind(RecordCatalogue.Kind("item")!);
            window.ShowRecord(20);
            Assert.Equal(20, window.Shown?.Index);
            Shot("records-1-items");
            Assert.Equal(20, window.Shown?.Index);
            window.ShowKind(RecordCatalogue.Kind("saint")!);
            window.ShowRecord(4);
            Assert.Equal(4, window.Shown?.Index);
            Shot("records-2-saints");
            window.ShowKind(RecordCatalogue.Kind("enemy-template")!);
            window.ShowRecord(3);
            Shot("records-3-enemy-template");
            // a search by number finds that record only
            window.ShowKind(RecordCatalogue.Kind("place")!);
            window.FindChild<Avalonia.Controls.TextBox>()!.Text = "12";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Contains(window.Listed, r => r.Index == 12);
            Assert.True(window.Listed.Count < RecordCatalogue.Kind("place")!.Rows(Darklands.Content.GameData.For(files)).Count);
            window.Close();
        }, CancellationToken.None);
    }

    [Fact]
    public async Task AModsItemsAndCitiesAreEditedCheckedTriedAndPacked()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-records-mod").FullName;
        var folder = Path.Combine(root, "dearer-test");
        var (programBefore, workshopBefore) = (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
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
                var items = RecordCatalogue.Kind("item")!;
                var cities = RecordCatalogue.Kind("city")!;
                var game = Darklands.Content.GameData.For(files);
                window.NewMod(folder);
                Assert.NotNull(window.Project);
                Assert.True(File.Exists(Path.Combine(folder, "mod.json")));

                // an item: its value set, its weight refused out of range, its rarity set and taken back
                window.ShowKind(items);
                window.ShowRecord(20);
                var value = items.Read(game, 20, items.Field("value")!);
                Assert.Null(window.SetField("value", (value * 2).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                Assert.Equal("Weight must be from 0 to 255", window.SetField("weight", "300"));
                Assert.Equal("Weight must be a whole number", window.SetField("weight", "heavy"));
                Assert.Null(window.SetField("rarity", "1"));
                Assert.Null(window.SetField("rarity", ""));
                Assert.Equal([new RecordPatch("item", 20, "value", value * 2)], window.Project!.Patches);
                Assert.True(window.Project.Dirty);
                window.ShowRecord(20);
                Shot("records-4-item-edited");

                // many items at once: the listed ones (a search), each by its own game value
                window.FindChild<Avalonia.Controls.TextBox>()!.Text = "sword";
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var swords = window.Listed.Select(r => r.Index).ToList();
                Assert.NotEmpty(swords);
                Assert.True(window.ChangeMany("value", 25) > 0);
                foreach (var sword in swords)
                {
                    var own = items.Read(game, sword, items.Field("value")!);
                    Assert.Equal(own == 0 ? null : (long)Math.Round(own * 1.25, MidpointRounding.AwayFromZero), window.Project.Value(items, sword, items.Field("value")!));
                }

                // a city: two of its shops' qualities
                window.ShowKind(cities);
                window.ShowRecord(3);
                Assert.Null(window.SetField("shopBlacksmith", "30"));
                // a mod is held to 0..127 for a shop's quality: a negative one is refused, the top of the range is taken
                Assert.Equal("Shop quality: Merchant must be from 0 to 127", window.SetField("shopMerchant", "-5"));
                Assert.Null(window.SetField("shopMerchant", "127"));
                Shot("records-5-city-edited");

                // saved, the game's check passes; a mistake made in the file by hand is shown with its place
                window.Save();
                Assert.False(window.Project.Dirty);
                Assert.Empty(window.RunCheck());
                var cityFile = Path.Combine(folder, "records", "cities.json");
                var good = File.ReadAllText(cityFile);
                File.WriteAllText(cityFile, good.Replace("\"shopBlacksmith\": 30", "\"shopBlacksmith\": 300", StringComparison.Ordinal));
                var findings = window.RunCheck();
                Assert.Equal("records/cities.json: city:3 shopBlacksmith: is 300; it must be from 0 to 127", Assert.Single(findings).ToString());
                Assert.Contains(window.Status, l => l.Contains("is 300", StringComparison.Ordinal));
                // the strip says first that the files no longer hold what the page shows (its box still says 30)
                Assert.StartsWith("The mod's files were changed outside the Workshop", window.Status[0], StringComparison.Ordinal);
                Shot("records-6-check-error");
                // Pack saves the page's values first (over the hand-made mistake), then refuses a mod the check finds wrong
                var manifest = Path.Combine(folder, "mod.json");
                var about = File.ReadAllText(manifest);
                File.WriteAllText(manifest, about.Replace("\"version\"", "\"cards\": 5, \"version\"", StringComparison.Ordinal));
                Assert.Null(window.PackTo(root));
                Assert.Empty(Directory.EnumerateFiles(root, "*.zip"));
                Assert.Contains(window.Status, l => l.StartsWith("Not packed", StringComparison.Ordinal));
                File.WriteAllText(manifest, about);

                // Try: saved over the mistake (the page's values), the game started at the city's merchant with the mod
                window.ShowRecord(3);
                Assert.StartsWith("The game starts", window.TryShop(3, 1), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((0x4D, 3, 12), (scenario.Card, scenario.Place!.Value, scenario.Hour!.Value));
                Assert.Equal([0], scenario.Steps);
                Assert.StartsWith("The game starts", window.TryArrive(3), StringComparison.Ordinal);

                // packed: one top folder, the mod's files, a README, and the checksums of each
                var zip = window.PackTo(root);
                Assert.Equal(Path.Combine(root, "dearer-test-1.0.0.zip"), zip);
                using (var archive = System.IO.Compression.ZipFile.OpenRead(zip!))
                {
                    var names = archive.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal).ToList();
                    Assert.Equal(["dearer-test/CONTENTS.sha256", "dearer-test/README.txt", "dearer-test/mod.json", "dearer-test/records/cities.json", "dearer-test/records/items.json"], names);
                    using var sums = new StreamReader(archive.GetEntry("dearer-test/CONTENTS.sha256")!.Open());
                    var lines = sums.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    Assert.Equal(4, lines.Length);
                    foreach (var line in lines)
                    {
                        using var entry = archive.GetEntry(line[66..])!.Open();
                        Assert.Equal(line[..64], Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(entry)));
                    }
                }
                // the packed mod is the one the game reads
                var unpacked = Path.Combine(root, "unpacked");
                System.IO.Compression.ZipFile.ExtractToDirectory(zip!, unpacked);
                var (patches, check) = RecordPatchFiles.Read(Path.Combine(unpacked, "dearer-test"), game);
                Assert.Empty(check);
                Assert.Equal(window.Project.Patches, patches.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.Index).ThenBy(p => p.Field, StringComparer.Ordinal));
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            (WorkshopApp.GameProgramFolder, WorkshopSettings.Folder) = (programBefore, workshopBefore);
            RecordsTry.StartProcessForTests = null;
        }
    }
}

/// <summary>Finding a control in a window (the tests).</summary>
internal static class ControlSearch
{
    public static T? FindChild<T>(this Avalonia.Visual root) where T : Avalonia.Visual =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).OfType<T>().FirstOrDefault();
}
