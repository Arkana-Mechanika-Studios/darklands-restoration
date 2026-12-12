using System.Diagnostics;
using Avalonia.Headless;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;

namespace Darklands.Workshop.Tests;

/// <summary>"Play this card": a scenario's file, its derivation from a card's conditions, and the game started with it.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PlayScenarioTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    [Fact]
    public void AScenarioFileReadsBackAndRefusesOtherFiles()
    {
        var s = new GameScenario
        {
            Title = "a test",
            Card = 0x73,
            PlaceFlags = 0x81,
            Hour = 22,
            PreviousCard = 0x5A,
            Events = [ScenarioEvent.Quest(2), ScenarioEvent.Fact(2, 0, -1)],
            Steps = [0, -1],
        };
        var back = GameScenario.FromJson(s.ToJson(), out var error);
        Assert.Null(error);
        Assert.Equal(s.Card, back!.Card);
        Assert.Equal(0x81, back.PlaceFlags);
        Assert.Equal([0, -1], back.Steps);
        Assert.Equal(2, back.Events.Count);
        Assert.DoesNotContain("Notice", s.ToJson(), StringComparison.Ordinal);
        Assert.Null(GameScenario.FromJson("{\"format\":\"something else\",\"card\":1}", out var other));
        Assert.NotNull(other);
        // a mod's card (the Workshop's Try of a mod card) is read; past the last number a mod may take, or below 0, refused
        Assert.NotNull(GameScenario.FromJson("{\"format\":\"darklands-scenario/1\",\"card\":9999}", out _));
        Assert.Null(GameScenario.FromJson("{\"format\":\"darklands-scenario/1\",\"card\":32768}", out var past));
        Assert.Contains("not a card of the game or of a mod", past, StringComparison.Ordinal);
        Assert.Null(GameScenario.FromJson("{\"format\":\"darklands-scenario/1\",\"card\":-1}", out _));
    }

    [Fact]
    public void AScenarioSetsTheWorld()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var world = Darklands.Content.WorldData.Load(GameFolder.Files);
        var state = NewGame.TranslationTest(world, 0x5EED, 0, 0x5A);
        new GameScenario { Card = 0x5A, PlaceFlags = 0x81, Hour = 22, PreviousCard = 0x11A, Events = [ScenarioEvent.Quest(2), ScenarioEvent.Fact(2, 0, -1)] }.Apply(state);
        Assert.Equal(0x81, state.Here!.Flags);
        Assert.Equal(22, state.Date.Hour);
        Assert.Equal(0x11A, state.PreviousCard);
        Assert.Equal(0x5A, state.CurrentCard);
        Assert.True(state.Events.QuestAt(2, state.CurrentLocation));
        Assert.Equal(-1, state.Events.FactValue(2, 0, state.CurrentLocation));
    }

    [Fact]
    public void CardSeventyThreeStartsAtTheBoatWithTheWarFlag()
    {
        // 0x73 keeps the previous card's screen: the scenario opens at the boat landing (its way in), its jump planned, the city
        //   preparing for war (bit 1), coming from the river so the boat's 1-in-5 river encounter does not fire
        var s = ScenarioBuilder.ForCard(fixture.Database, fixture.Sources, 0x73);
        Assert.Equal(0x5A, s.Card);
        Assert.Equal([0], s.Steps);
        Assert.Equal(1, s.PlaceFlags!.Value & 1);
        Assert.Equal(0x11A, s.PreviousCard);
        Assert.Contains(s.Notes, n => n.Contains("Restored", StringComparison.Ordinal));
        Assert.Contains("Preview", s.Notice, StringComparison.Ordinal);
        // the game shows only a short page of its own before the card (the notes stay in the Workshop's dialog)
        Assert.StartsWith("Preview from a scenario", StartAt.FromScenario(s).Notice, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheGameStartsWithTheScenario()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-scenario-" + Guid.NewGuid().ToString("N"));
        var was = ScenarioWindow.Folder;
        ProcessStartInfo? started = null;
        try
        {
            ScenarioWindow.Folder = folder;
            ScenarioWindow.StartProcessForTests = s => { started = s; return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new ScenarioWindow(new GameScenario { Title = "test", Card = 0x06 }, @"G:\GAME");
                Assert.True(window.Play());
            }, CancellationToken.None);
            Assert.NotNull(started);
            var args = started!.ArgumentList.ToList();
            Assert.Equal("--scenario", args[0]);
            Assert.True(File.Exists(args[1]));
            Assert.NotNull(GameScenario.FromJson(File.ReadAllText(args[1]), out _));
            Assert.Contains("--saves", args);
            Assert.Equal(@"G:\GAME", args[^1]);
        }
        finally
        {
            ScenarioWindow.StartProcessForTests = null;
            ScenarioWindow.Folder = was;
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}

/// <summary>"Play this branch": the paths to a card, the rolls they ask for, the branch's scenario and its dialog.</summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class PlayBranchTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    [Fact]
    public void ABranchToTheClothmakersPlaysItsChoicesWithItsRollForcedLow()
    {
        var paths = ScenarioBuilder.Paths(fixture.Database, 0x25);
        Assert.NotEmpty(paths);
        Assert.All(paths, p => Assert.Equal(0x25, p[^1].To));
        // the original's play first: every step one nothing rules out, from a card it reaches
        Assert.All(paths[0], e => Assert.Equal(Darklands.CardMap.Verdicts.Possible, e.Verdict));
        Assert.NotEqual(CardStatus.RestoredOnly, fixture.Database.Card(paths[0][0].From)!.Status);
        var two = paths.First(p => p.Count == 2 && p[^1].From == 0x1A);
        // the arms quarter's line to the clothmakers needs its chance roll to come out under the chance
        Assert.Equal(GameScenario.RollsLow, ScenarioBuilder.RollsFor(two));
        var s = ScenarioBuilder.ForBranch(fixture.Database, fixture.Sources, two, GameScenario.RollsLow);
        Assert.True(s.Watch);
        Assert.Equal(two[0].From, s.Card);
        Assert.Equal(two.Select(e => e.MenuLine!.Value), s.Steps);
        Assert.Equal(GameScenario.RollsLow, s.Rolls);
        Assert.Contains(s.Notes, n => n.StartsWith("The branch:", StringComparison.Ordinal));
        Assert.Contains("to take over", s.ShortNotice, StringComparison.Ordinal);
        var back = GameScenario.FromJson(s.ToJson(), out _)!;
        Assert.True(back.Watch);
        Assert.Equal(GameScenario.RollsLow, back.Rolls);
    }

    [Fact]
    public void TheRollsComeOutAsAsked()
    {
        var s = new GameScenario { Card = 1, Rolls = GameScenario.RollsLow };
        Assert.Equal(0, s.Roll(100, 57));
        Assert.Equal(99, (s with { Rolls = GameScenario.RollsHigh }).Roll(100, 57));
        Assert.Equal(57, (s with { Rolls = GameScenario.RollsFixed }).Roll(100, 57));
        Assert.Equal(0, (s with { Rolls = GameScenario.RollsHigh }).Roll(1, 0));
    }

    [Fact]
    public async Task TheBranchDialogPicksAStartAndPlays()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-branch-" + Guid.NewGuid().ToString("N"));
        var was = ScenarioWindow.Folder;
        ProcessStartInfo? started = null;
        try
        {
            ScenarioWindow.Folder = folder;
            ScenarioWindow.StartProcessForTests = s => { started = s; return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new ScenarioWindow(fixture.Database, fixture.Sources, 0x25, @"G:\GAME");
                Assert.True(window.Scenario.Watch);
                var first = window.Scenario;
                window.PickStart(1);
                Assert.False(first.Card == window.Scenario.Card && first.Steps.SequenceEqual(window.Scenario.Steps));
                Assert.True(window.Play());
                var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_CARDS_SHOTS");
                if (shots is { Length: > 0 })
                {
                    window.Show();
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Directory.CreateDirectory(Path.Combine(shots, "branch"));
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "branch", "branch-dialog-0x25.png"));
                    window.Close();
                }
            }, CancellationToken.None);
            Assert.NotNull(started);
            var file = started!.ArgumentList[1];
            Assert.StartsWith("branch-", Path.GetFileName(file), StringComparison.Ordinal);
            Assert.True(GameScenario.FromJson(File.ReadAllText(file), out _)!.Watch);
        }
        finally
        {
            ScenarioWindow.StartProcessForTests = null;
            ScenarioWindow.Folder = was;
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
