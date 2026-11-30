using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// 1.2 (the translator's path): the Workshop says when the game's launcher plays another copy of the game than the one it checks
/// the pack against, and says nothing when they are the same however the folder is written.
/// </summary>
public sealed class LauncherGameFolderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dl-launchergame").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // a settings file beside the game's program naming the game folder
    private string Program(string? gameFolder)
    {
        var program = Directory.CreateDirectory(Path.Combine(_root, "DarklandsRP")).FullName;
        var value = gameFolder is null ? "" : gameFolder.Replace('\\', '/');
        File.WriteAllText(Path.Combine(program, "darklands.settings.json"), $$"""{ "gameFolder": "{{value}}" }""");
        return program;
    }

    [Fact]
    public void AnotherGameFolderIsSaidAndTheSameOneIsNot()
    {
        var workshop = Path.Combine(_root, "GOG", "DARKLAND");
        var other = Path.Combine(_root, "Other", "DARKLAND");
        Assert.Null(LauncherGameFolder.Warning(workshop, Program(workshop)));
        // with a separator at its end: the same folder
        Assert.Null(LauncherGameFolder.Warning(workshop, Program(workshop + Path.DirectorySeparatorChar)));
        if (OperatingSystem.IsWindows())
        {
            // Windows's folders are the same in any letter case
            Assert.Null(LauncherGameFolder.Warning(workshop, Program(workshop.ToUpperInvariant())));
        }
        var warning = LauncherGameFolder.Warning(workshop, Program(other));
        Assert.NotNull(warning);
        Assert.Contains(other.Replace('\\', '/'), warning!.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        // the launcher's file names none (it finds one itself), or the Workshop has none: nothing to compare
        Assert.Null(LauncherGameFolder.Warning(workshop, Program(null)));
        Assert.Null(LauncherGameFolder.Warning(null, Program(other)));
    }

    [Fact]
    public void TheLaunchersSettingsInTheApplicationDataAreLookedAtAsTheLauncherDoes()
    {
        // no settings file beside the program: the launcher reads %APPDATA%\DarklandsRestoration's (SettingsFile.Locate), and so does this
        var workshop = Path.Combine(_root, "GOG", "DARKLAND");
        var other = Path.Combine(_root, "Other", "DARKLAND");
        var program = Directory.CreateDirectory(Path.Combine(_root, "Program")).FullName;
        var appData = Path.Combine(_root, "AppData");
        Assert.Null(LauncherGameFolder.Warning(workshop, program, appData));
        Directory.CreateDirectory(Path.Combine(appData, "DarklandsRestoration"));
        File.WriteAllText(Path.Combine(appData, "DarklandsRestoration", "darklands.settings.json"), $$"""{ "gameFolder": "{{other.Replace('\\', '/')}}" }""");
        Assert.NotNull(LauncherGameFolder.Warning(workshop, program, appData));
    }
}
