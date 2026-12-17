using System.Xml.Linq;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The 1.1 release: the game's version (Version, Directory.Build.props), the oldest game the Workshop plays with (an older one said
/// so in words, WorkshopVersion.OlderGameWords), and the makers' examples, which come with the Workshop (Workshop/examples) and no
/// longer with the player's download.
/// </summary>
public sealed class GameVersionAndExamplesTests
{
    private static string Root()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        return dir.FullName;
    }

    [Fact]
    public void TheReleaseIs130AndTheWorkshopNeedsThe130Game()
    {
        var props = XDocument.Load(Path.Combine(Root(), "Directory.Build.props"));
        Assert.Equal("1.3.0", props.Descendants("Version").Single().Value);
        Assert.Equal(props.Descendants("WorkshopNeedsGame").Single().Value, WorkshopVersion.NeedsGame);
        Assert.Equal("1.3.0", WorkshopVersion.NeedsGame);
        // the version comes from the build (the assembly's metadata), not from WorkshopVersion's fallback
        var fromBuild = typeof(WorkshopVersion).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .OfType<System.Reflection.AssemblyMetadataAttribute>().SingleOrDefault(a => a.Key == "WorkshopNeedsGame");
        Assert.NotNull(fromBuild);
        Assert.Equal(WorkshopVersion.NeedsGame, fromBuild!.Value);
    }

    [Fact]
    public void ThePlayNotStartedLineGivesTheRealReason()
    {
        var line = WorkshopVersion.OlderGameLine("1.1.0+abc1234");
        Assert.Equal("Not started: this Workshop plays only with the game 1.3.0 or later (trying a mod in the game from the Records page came with "
            + "1.3.0); the one beside the Workshop is 1.1.0.", line);
        Assert.DoesNotContain("Play in game needs", line, StringComparison.Ordinal);
    }

    /// <summary>The README's status line says the build's version (a hotfix 1.1.4 left it at 1.1.3: docs/RC-CHECKLIST.md, A0).</summary>
    [Fact]
    public void TheReadmesStatusIsTheBuildsVersion()
    {
        var props = XDocument.Load(Path.Combine(Root(), "Directory.Build.props"));
        var version = props.Descendants("Version").Single().Value;
        var status = File.ReadLines(Path.Combine(Root(), "README.md")).Single(l => l.StartsWith("## Status: version ", StringComparison.Ordinal));
        Assert.Equal("## Status: version " + version, status);
    }

    [Theory]
    [InlineData("1.0.0", true)]
    [InlineData("1.0.0-rc6", true)]
    [InlineData("0.9.6", true)]
    [InlineData("1.0.0+abc1234", true)]
    [InlineData("1.1.0", true)]
    [InlineData("1.1.0-rc1", true)]
    [InlineData("1.1.2", true)]
    [InlineData("1.1.3", true)]
    [InlineData("1.1.4", true)]
    [InlineData("1.1.5", true)]
    [InlineData("1.2.0", true)]
    [InlineData("1.2.0-rc2+abc1234", true)]
    [InlineData("1.2.1", true)]
    [InlineData("1.2", true)]
    // a 1.3.0 release candidate plays with a Workshop that needs 1.3.0: only the numbers count
    [InlineData("1.3.0-rc1", false)]
    [InlineData("1.3.0-rc1+abc1234", false)]
    [InlineData("1.3.0", false)]
    [InlineData("1.3.1", false)]
    [InlineData("2.0.0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("unknown", false)]
    public void AGameOlderThanTheWorkshopNeedsIsToldApart(string? game, bool older) =>
        Assert.Equal(older, WorkshopVersion.IsOlderGame(game));

    [Theory]
    [InlineData("1.0.0+abc1234", "1.0.0")]
    [InlineData("1.2.0", "1.2.0")]
    public void AnOlderGameIsSaidSoInWords(string game, string said)
    {
        var words = WorkshopVersion.OlderGameWords(game);
        Assert.Contains($"version {said},", words, StringComparison.Ordinal);
        Assert.Contains("plays only with version 1.3.0 or later", words, StringComparison.Ordinal);
        // the real reason (the Records page's Try came with 1.3.0) and the release to download
        Assert.Contains("trying a mod in the game from the Records page came with 1.3.0", words, StringComparison.Ordinal);
        Assert.Contains("Download Walpurgis 1.3.0", words, StringComparison.Ordinal);
        Assert.DoesNotContain("language packs", words, StringComparison.Ordinal);
        Assert.Contains("releases page", words, StringComparison.Ordinal);
        Assert.Contains("saved games and settings stay", words, StringComparison.Ordinal);
        Assert.DoesNotContain("abc1234", words, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every example mod beside the Workshop is its folder of docs/mods, file for file (rough spot 1 of the 1.3 dry run: the Windows
    /// package of 1.3.0-beta.1 lacked the wayside shrine's picture): none missing, none extra.
    /// </summary>
    [Fact]
    public void TheExampleModsAreTheirDocsFoldersFileForFile()
    {
        var source = Path.Combine(Root(), "docs", "mods");
        var examples = Path.Combine(AppContext.BaseDirectory, "examples");
        var expected = Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Select(f => "example-mod-" + Path.GetRelativePath(source, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToList();
        var shipped = Directory.EnumerateDirectories(examples, "example-mod-*")
            .SelectMany(d => Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories))
            .Select(f => Path.GetRelativePath(examples, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(expected, shipped);
        Assert.Contains("example-mod-wayside-shrine/pictures/shrine.png", shipped);
        foreach (var file in expected)
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(source, file["example-mod-".Length..])), File.ReadAllBytes(Path.Combine(examples, file)));
        }
    }

    /// <summary>
    /// The single-file publish keeps every example a loose file (ExcludeFromSingleFile on each examples item of the Workshop's project),
    /// and the publish checks it (the CheckExamplesAreLoose target, after Publish): the tests build, never publish, so they read the project.
    /// </summary>
    [Fact]
    public void EveryExampleIsKeptOutOfTheSingleFileProgramAndThePublishChecksIt()
    {
        var project = XDocument.Load(Path.Combine(Root(), "src", "Darklands.Workshop", "Darklands.Workshop.csproj"));
        var examples = project.Descendants("None").Where(n => ((string?)n.Attribute("Link") ?? "").StartsWith("examples", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(examples);
        Assert.All(examples, n => Assert.Equal("true", (string?)n.Attribute("ExcludeFromSingleFile")));
        // every example mod comes from docs/mods whole (one item), so a new one cannot be left out by a missing line
        Assert.Contains(examples, n => (string?)n.Attribute("Include") == @"..\..\docs\mods\**\*");
        var check = Assert.Single(project.Descendants("Target"), t => (string?)t.Attribute("Name") == "CheckExamplesAreLoose");
        Assert.Equal("Publish", (string?)check.Attribute("AfterTargets"));
        Assert.Equal(2, check.Descendants("Error").Count());
    }

    [Fact]
    public void TheExamplesComeWithTheWorkshopNotWithThePlayersDownload()
    {
        // beside the Workshop (its build, so its release: Workshop/examples)
        var examples = Path.Combine(AppContext.BaseDirectory, "examples");
        // a read-only shelf, its folders named so that none looks like a game folder
        Assert.True(File.Exists(Path.Combine(examples, "example-audio-pack", "audio.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-audio-pack", "music", "travel-2.ogg")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-wayside-shrine", "mod.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-dearer-roads", "records", "items.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-tougher-band", "records", "enemies.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-feast-and-brew", "records", "formulae.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-feast-and-brew", "records", "saints.json")));
        Assert.True(File.Exists(Path.Combine(examples, "example-mod-moved-village", "records", "places.json")));
        Assert.True(Directory.Exists(Path.Combine(examples, "sample-languages", "sample-fr")));
        // the game's project ships the HD fonts and the languages README in packs, and no example (a player's 1.0 copies stay: the
        //   release deletes nothing)
        var game = File.ReadAllText(Path.Combine(Root(), "src", "Darklands.Host.Sdl", "Darklands.Host.Sdl.csproj"));
        Assert.Contains(@"Link=""packs\fonts\hd-fonts\", game, StringComparison.Ordinal);
        Assert.DoesNotContain("audio-pack-example\\**", game, StringComparison.Ordinal);
        Assert.DoesNotContain(@"docs\mods\**", game, StringComparison.Ordinal);
        // the player's own folders, empty but for their READMEs: packs\audio and mods (packs\languages too)
        Assert.Contains(@"Link=""packs\audio\README.txt""", game, StringComparison.Ordinal);
        Assert.Contains(@"Link=""mods\README.txt""", game, StringComparison.Ordinal);
        Assert.Contains(@"Link=""packs\languages\README.txt""", game, StringComparison.Ordinal);
        Assert.Single(game.Split('\n'), l => l.Contains(@"Link=""mods\", StringComparison.Ordinal));
    }
}
