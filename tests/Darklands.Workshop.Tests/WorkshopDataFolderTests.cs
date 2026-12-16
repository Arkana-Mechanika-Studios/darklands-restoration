namespace Darklands.Workshop.Tests;

/// <summary>
/// Where the Workshop keeps its data (PLAN-1.3 decision 19, docs/TRANSLATING.md "Where the Workshop keeps its things"):
/// <c>workshop-data</c> next to the program while it can be written, else the per-user folder (Local AppData, not Roaming; on
/// Linux ~/.local/share), and the folder of a Workshop before 1.3 copied over once and left in place.
/// </summary>
public sealed class WorkshopDataFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dl-workshop-data").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Dir(params string[] parts) => Path.Combine([_root, .. parts]);

    [Fact]
    public void ThePortableFolderIsWorkshopDataNextToTheProgram()
    {
        Assert.Equal(Dir("program", "workshop-data"), WorkshopDataFolder.Portable(Dir("program")));
        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "workshop-data"), WorkshopDataFolder.Portable());
    }

    [Fact]
    public void ThePortableFolderIsUsedWhileItCanBeWritten()
    {
        // the game's own write probe (SaveLocation.CanWrite): a folder not made yet is tested in its nearest parent
        var choice = WorkshopDataFolder.Choose(Dir("program", "workshop-data"), Dir("local", "WalpurgisWorkshop"));
        Assert.Equal(Dir("program", "workshop-data"), choice.Folder);
        Assert.False(choice.FellBack);
        // the probe leaves nothing behind
        Assert.Empty(Directory.EnumerateFileSystemEntries(_root));
    }

    [Fact]
    public void AFolderThatCannotBeWrittenFallsBackToThePerUserFolder()
    {
        var tested = new List<string>();
        var choice = WorkshopDataFolder.Choose(Dir("Program Files", "workshop-data"), Dir("local", "WalpurgisWorkshop"),
            folder => { tested.Add(folder); return false; });
        Assert.Equal(Dir("local", "WalpurgisWorkshop"), choice.Folder);
        Assert.True(choice.FellBack);
        Assert.Equal([Dir("Program Files", "workshop-data")], tested);
    }

    [Fact]
    public void ThePerUserFolderIsLocalAppDataNotRoaming()
    {
        Assert.Equal(Dir("local", "WalpurgisWorkshop"), WorkshopDataFolder.PerUser(Dir("local")));
        Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WalpurgisWorkshop"),
            WorkshopDataFolder.PerUser());
        // the older Workshops' folders, under the name before the rename (RENAME-Q3): the 1.3 development builds' in the per-user
        // place, then the released versions' roaming one (on Linux ~/.config); on Windows and Linux none is the new folder
        Assert.Equal(
            [
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DarklandsWorkshop"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DarklandsWorkshop"),
            ],
            WorkshopDataFolder.EarlierFolders());
        if (OperatingSystem.IsWindows() || OperatingSystem.IsLinux())
        {
            Assert.DoesNotContain(WorkshopDataFolder.PerUser(), WorkshopDataFolder.EarlierFolders());
        }
    }

    [Fact]
    public void TheEarlierFolderIsCopiedOnceAndLeftInPlace()
    {
        var earlier = Dir("roaming", "DarklandsWorkshop");
        Directory.CreateDirectory(Path.Combine(earlier, "cards"));
        File.WriteAllText(Path.Combine(earlier, "settings.json"), """{ "GameFolder": "C:\\DARKLAND" }""");
        File.WriteAllText(Path.Combine(earlier, "cards", "cards.db"), "db");
        var folder = Dir("program", "workshop-data");
        var lines = new List<string>();

        Assert.True(WorkshopDataFolder.CopyEarlierOnce(earlier, folder, lines.Add));
        Assert.Equal("""{ "GameFolder": "C:\\DARKLAND" }""", File.ReadAllText(Path.Combine(folder, "settings.json")));
        Assert.Equal("db", File.ReadAllText(Path.Combine(folder, "cards", "cards.db")));
        Assert.True(File.Exists(Path.Combine(earlier, "settings.json")));
        Assert.Single(lines);

        // the next start: the folder is in use, nothing is copied again (a change made since is kept)
        File.WriteAllText(Path.Combine(folder, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(earlier, "settings.json"), """{ "Author": "changed in the old Workshop" }""");
        Assert.False(WorkshopDataFolder.CopyEarlierOnce(earlier, folder, lines.Add));
        Assert.Equal("{}", File.ReadAllText(Path.Combine(folder, "settings.json")));
    }

    [Fact]
    public void NothingIsCopiedWithoutAnEarlierFolderOrIntoAFolderInUse()
    {
        var folder = Dir("data");
        Assert.False(WorkshopDataFolder.CopyEarlierOnce(Dir("missing"), folder));
        Directory.CreateDirectory(Dir("empty"));
        Assert.False(WorkshopDataFolder.CopyEarlierOnce(Dir("empty"), folder));
        Assert.False(Directory.Exists(folder));
        // a folder already holding something is never written over
        Directory.CreateDirectory(Dir("old"));
        File.WriteAllText(Dir("old", "settings.json"), "old");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "settings.json"), "new");
        Assert.False(WorkshopDataFolder.CopyEarlierOnce(Dir("old"), folder));
        Assert.Equal("new", File.ReadAllText(Path.Combine(folder, "settings.json")));
        // nor is a folder copied into itself (a per-user folder that is the earlier one)
        Assert.False(WorkshopDataFolder.CopyEarlierOnce(Dir("old"), Dir("old") + Path.DirectorySeparatorChar));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheDecisionCopiesTheEarlierDataIntoTheFolderChosen(bool portableWritable)
    {
        Directory.CreateDirectory(Dir("roaming", "DarklandsWorkshop", "scenarios"));
        File.WriteAllText(Dir("roaming", "DarklandsWorkshop", "scenarios", "inn.json"), "{}");
        var choice = WorkshopDataFolder.Decide(Dir("program"), Dir("local"), Dir("roaming"), _ => portableWritable);
        var expected = portableWritable ? Dir("program", "workshop-data") : Dir("local", "WalpurgisWorkshop");
        Assert.Equal(expected, choice.Folder);
        Assert.Equal(!portableWritable, choice.FellBack);
        Assert.Equal(Dir("roaming", "DarklandsWorkshop"), choice.CopiedFrom);
        Assert.True(File.Exists(Path.Combine(expected, "scenarios", "inn.json")));
        // a second start copies nothing
        Assert.Null(WorkshopDataFolder.Decide(Dir("program"), Dir("local"), Dir("roaming"), _ => portableWritable).CopiedFrom);
    }

    /// <summary>
    /// The rename to Walpurgis (RENAME-Q3): with both older folders present, the newer one (a 1.3 development build's, Local
    /// DarklandsWorkshop) is the one copied; both are left exactly as they were.
    /// </summary>
    [Fact]
    public void TheNewestOlderFolderIsCopiedAndBothAreLeftAsTheyWere()
    {
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Dir("local", "DarklandsWorkshop")).FullName, "settings.json"), "dev build");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Dir("roaming", "DarklandsWorkshop")).FullName, "settings.json"), "1.2");
        var choice = WorkshopDataFolder.Decide(Dir("program"), Dir("local"), Dir("roaming"), _ => false);
        Assert.Equal(Dir("local", "WalpurgisWorkshop"), choice.Folder);
        Assert.Equal(Dir("local", "DarklandsWorkshop"), choice.CopiedFrom);
        Assert.Equal("dev build", File.ReadAllText(Dir("local", "WalpurgisWorkshop", "settings.json")));
        Assert.Equal("dev build", File.ReadAllText(Dir("local", "DarklandsWorkshop", "settings.json")));
        Assert.Equal("1.2", File.ReadAllText(Dir("roaming", "DarklandsWorkshop", "settings.json")));
    }

    /// <summary>Neither older folder: nothing is copied, and no folder is made for nothing.</summary>
    [Fact]
    public void WithoutAnOlderFolderNothingIsCopied()
    {
        var choice = WorkshopDataFolder.Decide(Dir("program"), Dir("local"), Dir("roaming"), _ => false);
        Assert.Null(choice.CopiedFrom);
        Assert.False(Directory.Exists(Dir("local", "WalpurgisWorkshop")));
    }

    /// <summary>Both the old and the new folder hold something: the new one is used as it is, nothing is overwritten.</summary>
    [Fact]
    public void ANewFolderInUseIsNeverWrittenOver()
    {
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Dir("roaming", "DarklandsWorkshop")).FullName, "settings.json"), "old");
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Dir("local", "WalpurgisWorkshop")).FullName, "settings.json"), "new");
        var choice = WorkshopDataFolder.Decide(Dir("program"), Dir("local"), Dir("roaming"), _ => false);
        Assert.Null(choice.CopiedFrom);
        Assert.Equal("new", File.ReadAllText(Dir("local", "WalpurgisWorkshop", "settings.json")));
        Assert.Equal("old", File.ReadAllText(Dir("roaming", "DarklandsWorkshop", "settings.json")));
    }

    [Fact]
    public void TheCardsDatabaseFlagStillNamesItsOwnFolder()
    {
        var options = CardsPage.CardsOptions.From([CardsPage.CardsOptions.StoreFlag, Dir("db")], null, _ => null);
        Assert.Equal(Dir("db"), options.StoreFolder);
    }
}
