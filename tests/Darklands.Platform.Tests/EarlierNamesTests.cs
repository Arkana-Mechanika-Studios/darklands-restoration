namespace Darklands.Platform.Tests;

/// <summary>
/// The first start after the rename to Walpurgis (RENAME-Q3, RENAME-Q4; <see cref="EarlierNames"/>): an older version's settings
/// and data are carried over to the new names once, nothing is ever overwritten, and the old per-user folder is left as it was.
/// </summary>
public sealed class EarlierNamesTests : IDisposable
{
    private readonly Scratch _scratch = new();

    public void Dispose() => _scratch.Dispose();

    private string Program => _scratch.Folder("program");

    private string AppData => _scratch.Folder("appdata");

    private string OldFolder => Path.Combine(AppData, "DarklandsRestoration");

    private string NewFolder => Path.Combine(AppData, "Walpurgis");

    /// <summary>A 1.2-style per-user folder: the settings file, a save, a report and a log.</summary>
    private void MakeOldFolder()
    {
        Directory.CreateDirectory(Path.Combine(OldFolder, "SAVES"));
        Directory.CreateDirectory(Path.Combine(OldFolder, "reports"));
        Directory.CreateDirectory(Path.Combine(OldFolder, "logs"));
        File.WriteAllText(Path.Combine(OldFolder, "darklands.settings.json"), """{ "gameFolder": "C:/DARKLAND" }""");
        File.WriteAllBytes(Path.Combine(OldFolder, "SAVES", "DKSAVE1.SAV"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(OldFolder, "reports", "darklands-report-20261201-120000.zip"), "zip");
        File.WriteAllText(Path.Combine(OldFolder, "logs", "session.log"), "log");
    }

    /// <summary>Every file of a folder with its content, to see that nothing in it changed.</summary>
    private static SortedDictionary<string, string> Snapshot(string folder) =>
        new(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(folder, f), f => Convert.ToBase64String(File.ReadAllBytes(f))), StringComparer.Ordinal);

    [Fact]
    public void TheOldFolderAloneIsCopiedWithTheSettingsUnderTheNewNameAndLeftAsItWas()
    {
        MakeOldFolder();
        var before = Snapshot(OldFolder);

        var said = EarlierNames.CarryOver(Program, AppData);

        Assert.Equal("""{ "gameFolder": "C:/DARKLAND" }""", File.ReadAllText(Path.Combine(NewFolder, "walpurgis.settings.json")));
        Assert.False(File.Exists(Path.Combine(NewFolder, "darklands.settings.json")));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(NewFolder, "SAVES", "DKSAVE1.SAV")));
        Assert.Equal("zip", File.ReadAllText(Path.Combine(NewFolder, "reports", "darklands-report-20261201-120000.zip")));
        Assert.Equal("log", File.ReadAllText(Path.Combine(NewFolder, "logs", "session.log")));
        // copied, never moved: the old folder is exactly as it was, so a 1.2 started again finds all of its own
        Assert.Equal(before, Snapshot(OldFolder));
        // one line, naming both folders
        var line = Assert.Single(said);
        Assert.Contains(OldFolder, line, StringComparison.Ordinal);
        Assert.Contains(NewFolder, line, StringComparison.Ordinal);
        // the program now finds the copied settings file where it looks (no portable one)
        Assert.Equal(Path.Combine(NewFolder, "walpurgis.settings.json"), SettingsFile.Locate(null, Program, AppData));
        Assert.Equal(Path.Combine(NewFolder, "SAVES"), SaveLocation.UserFolder(AppData));
    }

    [Fact]
    public void ANewFolderThatIsEmptyStillTakesTheCopy()
    {
        MakeOldFolder();
        Directory.CreateDirectory(NewFolder);
        Assert.Single(EarlierNames.CarryOver(Program, AppData));
        Assert.True(File.Exists(Path.Combine(NewFolder, "walpurgis.settings.json")));
    }

    [Fact]
    public void WithBothFoldersTheNewOneIsUsedAndNothingIsCopiedOrOverwritten()
    {
        MakeOldFolder();
        Directory.CreateDirectory(Path.Combine(NewFolder, "SAVES"));
        File.WriteAllText(Path.Combine(NewFolder, "walpurgis.settings.json"), "{ }");
        File.WriteAllBytes(Path.Combine(NewFolder, "SAVES", "DKSAVE1.SAV"), [9]);
        var oldBefore = Snapshot(OldFolder);
        var newBefore = Snapshot(NewFolder);

        Assert.Empty(EarlierNames.CarryOver(Program, AppData));

        Assert.Equal(newBefore, Snapshot(NewFolder));
        Assert.Equal(oldBefore, Snapshot(OldFolder));
    }

    [Fact]
    public void WithNeitherFolderNothingHappensAndNoFolderIsMade()
    {
        Assert.Empty(EarlierNames.CarryOver(Program, AppData));
        Assert.False(Directory.Exists(NewFolder));
        Assert.False(Directory.Exists(OldFolder));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Program));
    }

    [Fact]
    public void TheCopyIsMadeOnceAndALaterChangeInTheOldFolderNeverOverwritesTheNewOne()
    {
        MakeOldFolder();
        Assert.Single(EarlierNames.CarryOver(Program, AppData));
        // the player goes on in 1.3; then a 1.2 started again changes its own settings
        File.WriteAllText(Path.Combine(NewFolder, "walpurgis.settings.json"), """{ "gameFolder": "D:/NEW" }""");
        File.WriteAllText(Path.Combine(OldFolder, "darklands.settings.json"), """{ "gameFolder": "C:/CHANGED-IN-1.2" }""");

        Assert.Empty(EarlierNames.CarryOver(Program, AppData));
        Assert.Equal("""{ "gameFolder": "D:/NEW" }""", File.ReadAllText(Path.Combine(NewFolder, "walpurgis.settings.json")));
    }

    [Fact]
    public void APortableSettingsFileIsRenamedInPlace()
    {
        var old = Path.Combine(Program, "darklands.settings.json");
        File.WriteAllText(old, """{ "gameFolder": "DARKLAND" }""");

        var said = EarlierNames.CarryOver(Program, AppData);

        var renamed = Path.Combine(Program, "walpurgis.settings.json");
        Assert.False(File.Exists(old));
        Assert.Equal("""{ "gameFolder": "DARKLAND" }""", File.ReadAllText(renamed));
        Assert.Contains("renamed", Assert.Single(said), StringComparison.Ordinal);
        Assert.Equal(renamed, SettingsFile.Locate(null, Program, AppData));
        // a second start: nothing left to rename
        Assert.Empty(EarlierNames.CarryOver(Program, AppData));
    }

    [Fact]
    public void WithBothPortableNamesTheNewOneIsUsedAndTheOldOneLeft()
    {
        var old = Path.Combine(Program, "darklands.settings.json");
        var current = Path.Combine(Program, "walpurgis.settings.json");
        File.WriteAllText(old, "old");
        File.WriteAllText(current, "new");

        Assert.Empty(EarlierNames.CarryOver(Program, AppData));

        Assert.Equal("old", File.ReadAllText(old));
        Assert.Equal("new", File.ReadAllText(current));
        Assert.Equal(current, SettingsFile.Locate(null, Program, AppData));
    }

    [Fact]
    public void APortableOldFileThatWasNotRenamedIsStillReadBeforeThePerUserOne()
    {
        // a program folder that could not be written (the rename failed there): the old file next to the program is read as it is
        File.WriteAllText(Path.Combine(Program, "darklands.settings.json"), "{}");
        Directory.CreateDirectory(NewFolder);
        File.WriteAllText(Path.Combine(NewFolder, "walpurgis.settings.json"), "{}");
        Assert.Equal(Path.Combine(Program, "darklands.settings.json"), SettingsFile.Locate(null, Program, AppData));
        // the first-run template is only ever written under the new name
        Assert.All(SettingsFile.SearchPaths(Program, AppData), p => Assert.Equal("walpurgis.settings.json", Path.GetFileName(p)));
    }

    [Fact]
    public void APortableInstallAndAnOldPerUserFolderAreBothCarriedOver()
    {
        MakeOldFolder();
        File.WriteAllText(Path.Combine(Program, "darklands.settings.json"), "portable");
        Assert.Equal(2, EarlierNames.CarryOver(Program, AppData).Count);
        Assert.Equal("portable", File.ReadAllText(SettingsFile.Locate(null, Program, AppData)!));
        Assert.True(File.Exists(Path.Combine(NewFolder, "SAVES", "DKSAVE1.SAV")));
    }

    [Fact]
    public void TheNamesAreTheDecidedOnes()
    {
        Assert.Equal("walpurgis.settings.json", SettingsFile.FileName);
        Assert.Equal("darklands.settings.json", SettingsFile.EarlierFileName);
        Assert.Equal(Path.Combine("C:/AppData", "Walpurgis", "SAVES"), SaveLocation.UserFolder("C:/AppData"));
        Assert.Equal(OperatingSystem.IsWindows() ? "Walpurgis.exe" : "Walpurgis", ProgramNames.ProgramFile());
        Assert.Equal("Walpurgis, a native engine for Darklands", ProgramNames.Introduction);
        Assert.Equal("Walpurgis Workshop", ProgramNames.Workshop);
    }
}
