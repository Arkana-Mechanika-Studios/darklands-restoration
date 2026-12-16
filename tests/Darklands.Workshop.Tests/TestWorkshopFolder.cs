using System.Runtime.CompilerServices;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop's own data folder during the tests: a temporary folder of this test run, set before any test runs, so no test
/// writes into the user's real Workshop folders (a window's settings, a pack's place in the recent list, scenarios, sample
/// saves). Tests that set <see cref="WorkshopSettings.Folder"/> to a folder of their own put this one back when they end.
/// </summary>
internal static class TestWorkshopFolder
{
    /// <summary>The temporary data folder of this test run.</summary>
    public static readonly string Folder = Path.Combine(Path.GetTempPath(), "dl-workshop-tests-" + Guid.NewGuid().ToString("N"));

    [ModuleInitializer]
    internal static void Use()
    {
        // set before any class reads it: the scenarios' folder, the card store and the records' "try" folder all follow it
        WorkshopSettings.Folder = Folder;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                if (Directory.Exists(Folder))
                {
                    Directory.Delete(Folder, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a temporary folder: left for the system to clear
            }
        };
    }
}

/// <summary>The guard: during the tests, the Workshop's folders are the test run's own, never the user's real ones.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class TestWorkshopFolderTests
{
    [Fact]
    public void NoTestWritesIntoTheUsersRealWorkshopFolders()
    {
        var real = new[] { WorkshopDataFolder.PerUser(), WorkshopDataFolder.Portable() }.Concat(WorkshopDataFolder.EarlierFolders()).ToArray();
        foreach (var folder in new[] { WorkshopSettings.Folder, ScenarioWindow.Folder, RecordsTry.Folder })
        {
            Assert.StartsWith(TestWorkshopFolder.Folder, folder, StringComparison.Ordinal);
            Assert.DoesNotContain(real, r => folder.StartsWith(r, StringComparison.OrdinalIgnoreCase));
        }
        // a window's settings saved during the tests land in the test run's folder
        new WorkshopSettings { Author = "guard" }.Save();
        Assert.True(File.Exists(Path.Combine(TestWorkshopFolder.Folder, "settings.json")));
    }
}
