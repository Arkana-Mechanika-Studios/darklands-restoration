using System.Diagnostics;
using Darklands.Simulation;
using Darklands.Workshop.CardsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Cards page's "Play this card" checks the game beside the Workshop as the Start page and Play in game do (an older game
/// refuses --scenario and quits without a word), and says in its status line, each in its own words, a scenario that cannot be
/// written and a game that cannot be started, instead of ending the Workshop.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class ScenarioPlayRefusalTests
{
    private static GameScenario Scenario() => new() { Title = "test", Card = 0x06 };

    /// <summary>
    /// The stand-ins a test plays with (the game's version, the process start, the scenarios' folder), put back and the folder
    /// deleted when it is disposed.
    /// </summary>
    private sealed class StandIns : IDisposable
    {
        private readonly string _was = ScenarioWindow.Folder;

        public StandIns(string version, string folder, Func<ProcessStartInfo, bool> start)
        {
            Folder = folder;
            ScenarioWindow.Folder = folder;
            ScenarioWindow.StartProcessForTests = start;
            WorkshopApp.GameProgramVersionForTests = () => version;
        }

        /// <summary>The scenarios' folder of the test.</summary>
        public string Folder { get; }

        public void Dispose()
        {
            WorkshopApp.GameProgramVersionForTests = null;
            ScenarioWindow.StartProcessForTests = null;
            ScenarioWindow.Folder = _was;
            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, recursive: true);
            }
        }
    }

    private static string NewFolder() => Path.Combine(Path.GetTempPath(), "dl-scenario-" + Guid.NewGuid().ToString("N"));

    // Play pressed in a new window: what it returned and what its status line says
    private static async Task<(bool Played, string? Status)> Play()
    {
        (bool, string?) result = default;
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new ScenarioWindow(Scenario(), @"G:\GAME");
            result = (window.Play(), window.StatusForTests);
        }, CancellationToken.None);
        return result;
    }

    [Theory]
    [InlineData("1.1.0")]
    [InlineData("1.1.5")]
    [InlineData("1.2.0")]
    public async Task AnOlderGameIsNotStartedAndTheWordsSayWhy(string version)
    {
        var started = false;
        bool Start(ProcessStartInfo _)
        {
            started = true;
            return true;
        }
        using (new StandIns(version, NewFolder(), Start))
        {
            var (played, status) = await Play();
            Assert.False(played);
            Assert.Equal(WorkshopVersion.OlderGameWords(version), status);
            Assert.False(started);
        }
        // a 1.3.0 release candidate plays: only the numbers count
        using (new StandIns("1.3.0-rc1", NewFolder(), Start))
        {
            var (played, status) = await Play();
            Assert.True(played);
            Assert.StartsWith("The game starts at card 0x06 (", status, StringComparison.Ordinal);
            Assert.True(started);
        }
    }

    [Fact]
    public async Task AScenarioThatCannotBeWrittenIsSaidAsSuch()
    {
        // a file where the scenarios' folder should be: the folder cannot be made (an IOException), and the game is not started
        var blocker = Path.Combine(Path.GetTempPath(), "dl-scenario-file-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(blocker, "not a folder");
        try
        {
            var started = false;
            bool Start(ProcessStartInfo _)
            {
                started = true;
                return true;
            }
            using (new StandIns("1.3.0", Path.Combine(blocker, "scenarios"), Start))
            {
                var (played, status) = await Play();
                Assert.False(played);
                Assert.StartsWith("The scenario could not be written: ", status, StringComparison.Ordinal);
                Assert.False(started);
            }
        }
        finally
        {
            File.Delete(blocker);
        }
    }

    [Fact]
    public async Task AGameThatCannotBeStartedIsSaidAsSuch()
    {
        // Process.Start refused by the system
        using (new StandIns("1.3.0", NewFolder(), _ => throw new System.ComponentModel.Win32Exception(5, "Access is denied")))
        {
            var (played, status) = await Play();
            Assert.False(played);
            Assert.Equal("The game could not be started: Access is denied", status);
        }
    }
}
