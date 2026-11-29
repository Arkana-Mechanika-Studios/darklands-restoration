using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.Tests;

/// <summary>The research layer's side by side with the original: the saved game, the oracle's script, the heavy lock.</summary>
public sealed class SideBySideTests
{
    private static readonly GameScenario Branch = new()
    {
        Title = "a branch",
        Card = 0x17,
        PreviousCard = 0x14,
        PlaceFlags = 0x01,
        Hour = 12,
        Steps = [7, 4],
        Watch = true,
        Events = [ScenarioEvent.Quest(2), ScenarioEvent.Fact(2, 0, -1)],
    };

    [Fact]
    public void TheScriptLoadsTheSaveThenContinuesAndChoosesEachStep()
    {
        // the branch's lines 8 and 5 were drawn as the menus' lines 3 and 1 (hidden lines are not drawn): the pointer goes there
        var lines = SideBySide.Script(Branch, [3, 1]).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["key:t", "wait:5", "key:l", "wait:300", "shot:s00-loaded"], lines[1..6]);
        Assert.Contains("option:3", lines);
        Assert.Contains("option:1", lines);
        Assert.Equal("key:enter", lines[Array.IndexOf(lines, "option:3") + 2]);
        Assert.Contains("shot:s01-line8", lines);
        Assert.Contains("shot:s02-line5", lines);
        Assert.Equal("shot:s99-end", lines[^1]);
        Assert.True(Array.IndexOf(lines, "option:3") < Array.IndexOf(lines, "option:1"));
        // a choice the restoration's own play did not take: the script stops before it
        var cut = SideBySide.Script(Branch, [3]);
        Assert.DoesNotContain("option:1", cut, StringComparison.Ordinal);
        Assert.Contains("ends here", cut, StringComparison.Ordinal);
    }

    [Fact]
    public void TheScenarioIsWrittenAsTheOriginalsSavedGame()
    {
        if (GameFolder.Files is null || Path.Combine(GameFolder.Files.Root, "SAVES", "DKSAVE0.SAV") is not { } save || !File.Exists(save))
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-sbs-" + Guid.NewGuid().ToString("N"));
        try
        {
            var sav = Path.Combine(folder, "DKSAVE0.SAV");
            SideBySide.WriteSave(Branch, GameFolder.Files.Root, save, sav);
            Assert.True(File.Exists(Path.ChangeExtension(sav, ".BSV")));
            var world = Darklands.Content.WorldData.Load(GameFolder.Files);
            var back = new SaveFolder(folder).Load("DKSAVE0.SAV", world).State;
            Assert.Equal(0x17, back.CurrentCard);
            Assert.Equal(0x14, back.PreviousCard);
            Assert.Equal(0x01, back.Here!.Flags);
            Assert.Equal(12, back.Date.Hour);
            Assert.True(back.Events.QuestAt(2, back.CurrentLocation));
            Assert.Equal(-1, back.Events.FactValue(2, 0, back.CurrentLocation));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }

    [Fact]
    public async Task AHeldLockRunsNothingAndSaysWhose()
    {
        var root = Path.Combine(Path.GetTempPath(), "dl-sbs-root-" + Guid.NewGuid().ToString("N"));
        try
        {
            var setup = new SideBySide.Setup(root, root, "python", "vis10.py", "DARKLAND.EXE", "DKSAVE0.SAV", "headless");
            Directory.CreateDirectory(setup.Lock);
            File.WriteAllText(Path.Combine(setup.Lock, "owner.txt"), "another run");
            var result = await SideBySide.RunAsync(setup, Branch, "game");
            Assert.False(result.Ran);
            Assert.Contains("another run", result.Message, StringComparison.Ordinal);
            // the lock is left as it was: not ours
            Assert.True(File.Exists(Path.Combine(setup.Lock, "owner.txt")));
            Assert.False(Directory.Exists(setup.Runs));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void WithoutTheProjectsRootItSaysWhy()
    {
        var was = Environment.GetEnvironmentVariable("DARKLANDS_ROOT");
        var empty = Path.Combine(Path.GetTempPath(), "dl-sbs-none-" + Guid.NewGuid().ToString("N"), "a", "b");
        try
        {
            Environment.SetEnvironmentVariable("DARKLANDS_ROOT", null);
            Assert.Null(SideBySide.Find(empty, out var why));
            Assert.Contains("DARKLANDS_ROOT", why, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DARKLANDS_ROOT", was);
        }
    }
}
