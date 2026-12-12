using System.Text.Json.Nodes;
using Avalonia.Headless;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's "State and quests" (release 1.3 V6), drawn without a screen: the example's quest with its title and journal
/// entries and what its cards do with it; a quest as a saved game of Try holds it (status, deadline, days left, the journal shown);
/// and the quest Try, which starts the game on a card of the mod with the quest where the modder chose. The check's notes on quests.
/// All in temporary folders (the test run's Workshop folder, a saves folder of the test's own). With
/// DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of the page is saved there (and with DARKLANDS_WORKSHOP_QUEST_SAVES, one over
/// the saved games of that folder). No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class QuestPageTests
{
    /// <summary>A saved game the save list reads: the header's comment and its game date (year, month, day, hour), nothing more.</summary>
    private static void FakeSave(string folder, string name, string comment, GameDate date)
    {
        var header = new byte[0x70];
        System.Text.Encoding.ASCII.GetBytes(comment).CopyTo(header, 0x15);
        foreach (var (at, value) in new[] { (0x68, date.Year), (0x6A, date.Month), (0x6C, date.Day), (0x6E, date.Hour) })
        {
            header[at] = (byte)value;
            header[at + 1] = (byte)(value >> 8);
        }
        File.WriteAllBytes(Path.Combine(folder, name), header);
    }

    /// <summary>A companion file holding the example mod's state as the game writes it (ModdedSaves' "state").</summary>
    private static void Companion(string folder, string name, JsonObject state) =>
        File.WriteAllText(Path.Combine(folder, Darklands.Persistence.ModdedSaves.CompanionOf(name)),
            new JsonObject { ["format"] = 1, ["state"] = new JsonObject { ["wayside-shrine"] = state } }.ToJsonString());

    [Fact]
    public async Task TheExamplesQuestIsShownWithItsStateInASavedGameAndTriedWhereTheModderChooses()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-quest-page").FullName;
        var folder = ModCardCheckTests.CopyExampleMod(Path.Combine(root, "wayside-shrine"));
        var saves = Directory.CreateDirectory(Path.Combine(root, "saves")).FullName;
        // a game saved 12 days into the pilgrimage, one shrine prayed at, the deadline 28 days away
        var saved = new GameDate(14, 22, 3, 1488);
        var now = ModStates.HourNumber(saved);
        FakeSave(saves, "DKSAVE0.SAV", "on the pilgrimage", saved);
        Companion(saves, "DKSAVE0.SAV", new JsonObject
        {
            ["game"] = new JsonObject { ["visits"] = 2, ["shrines"] = 1 },
            ["places"] = new JsonObject { ["3"] = new JsonObject { ["prayed"] = 1 } },
            ["quests"] = new JsonObject
            {
                ["pilgrimage"] = new JsonObject
                {
                    ["status"] = "active",
                    ["start"] = now - 12 * 24,
                    ["deadline"] = now + 28 * 24,
                    ["entries"] = new JsonArray("asked", "one"),
                },
            },
        });
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100, SavesFolder = saves };
                window.Show();
                window.OpenMod(folder);
                window.ShowModState();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.True(window.StateShown);
                var words = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .Select(t => t.Text ?? "").ToList();
                // the quest as declared: its title, its entries, and the card lines that start, move and end it
                Assert.Contains("A pilgrimage to three shrines", words);
                Assert.Contains("You have prayed at one of the three shrines. Two remain.", words);
                Assert.Contains(words, w => w.Contains("starts the quest \"pilgrimage\" at its journal entry \"asked\", to be done within 40 day(s)", StringComparison.Ordinal));
                Assert.Contains(words, w => w.Contains("ends the quest \"pilgrimage\" as done, its journal at \"done\"", StringComparison.Ordinal));
                // the example reaches every entry and ends its quest: no note
                Assert.DoesNotContain(words, w => w.StartsWith("Note:", StringComparison.Ordinal));
                // the saved game: active, 28 days left, the journal at "one" with "asked" before it
                Assert.Contains("A pilgrimage to three shrines: active", words);
                Assert.Contains("started 12 day(s) before the save, deadline 28 day(s) after the save (28 day(s) left)", words);
                Assert.Contains("now: one", words);
                Assert.Contains("asked", words);
                Assert.Contains(words, w => w.StartsWith("Values: ", StringComparison.Ordinal) && w.Contains("shrines = 1", StringComparison.Ordinal)
                    && w.Contains("prayed at place 3 = 1", StringComparison.Ordinal));
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-11-state-and-quests.png"));
                    // with DARKLANDS_WORKSHOP_QUEST_SAVES too, the page once more over the saved games of a real game played
                    // with the example (the documentation's picture): only drawn, as those games are not this test's
                    if (Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_QUEST_SAVES") is { Length: > 0 } played)
                    {
                        window.SavesFolder = played;
                        window.ShowModState();
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-12-state-and-quests-played.png"));
                        window.SavesFolder = saves;
                    }
                }

                // Try: card 366 at Thorn with the quest past its deadline and the visits set
                var past = RecordsWindow.TryStatuses.ToList().FindIndex(s => s.Status == "expired");
                Assert.StartsWith("The game starts", window.TryQuest(366, 3, "pilgrimage", past, null, "one", [("visits", 2)]), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((366, 3), (scenario.Card, scenario.Place));
                var quest = Assert.Single(scenario.ModQuests!);
                Assert.Equal(("wayside-shrine", "pilgrimage", "expired"), (quest.Mod, quest.Id, quest.Status));
                Assert.Equal(["one"], quest.Entries);
                var visits = Assert.Single(scenario.ModValues!);
                Assert.Equal(("visits", 2), (visits.Name, visits.Value));
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AScenariosQuestIsSetAsIfCardsHadSetItAndReadsAsInPlay()
    {
        var state = new GameState(new Darklands.Core.Randomness.MscRandom()) { Date = new GameDate(12, 5, 2, 1488) };
        var scenario = new Darklands.Simulation.GameScenario
        {
            Card = 366,
            ModQuests =
            [
                new() { Mod = "m", Id = "a", Status = "active", DaysLeft = 3, Entries = ["one", "two"] },
                new() { Mod = "m", Id = "b", Status = "expired" },
                new() { Mod = "m", Id = "c", Status = "done" },
            ],
            ModValues = [new() { Mod = "m", Name = "shrines", Value = 2 }, new() { Mod = "m", Name = "prayed", Value = 1, Place = 5 }],
        };
        scenario.Apply(state);
        var mod = ModStates.Of(state, "m");
        var now = ModStates.HourNumber(state.Date);
        Assert.Equal(QuestStatus.Active, mod.Quests["a"].StatusAt(now));
        Assert.Equal(now + 72, mod.Quests["a"].DeadlineHour);
        Assert.Equal("two", mod.Quests["a"].Entry);
        Assert.Equal(QuestStatus.Expired, mod.Quests["b"].StatusAt(now));
        Assert.Equal(QuestStatus.Done, mod.Quests["c"].StatusAt(now));
        Assert.Equal(2, mod.Read("shrines", null, now));
        Assert.Equal(1, mod.Read("prayed", 5, now));
        // the file's words are written as the rest of a scenario's, so a hand-written one is read the same
        var json = scenario.ToJson();
        Assert.Contains("\"modQuests\"", json, StringComparison.Ordinal);
        Assert.Contains("\"daysLeft\": 3", json, StringComparison.Ordinal);
        Assert.Contains("\"modValues\"", json, StringComparison.Ordinal);
        var read = Darklands.Simulation.GameScenario.FromJson("""
            { "format": "darklands-scenario/1", "card": 366,
              "modQuests": [ { "mod": "m", "id": "a", "status": "done", "entries": [ "two" ] } ],
              "modValues": [ { "mod": "m", "name": "shrines", "value": 3 } ] }
            """, out var error)!;
        Assert.Null(error);
        Assert.Equal(("a", "done", "two"), (read.ModQuests![0].Id, read.ModQuests[0].Status, read.ModQuests[0].Entries.Single()));
        Assert.Equal(3, read.ModValues![0].Value);
        // a scenario without a mod's state writes none of it to its file
        Assert.DoesNotContain("mod", new Darklands.Simulation.GameScenario { Card = 2 }.ToJson(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(0, "at the save's hour")]
    [InlineData(-12 * 24, "12 day(s) before the save")]
    [InlineData(28 * 24, "28 day(s) after the save")]
    [InlineData(-30, "1 day(s) 6 hour(s) before the save")]
    public void AQuestsHourIsSaidFromTheSave(int fromNow, string words) =>
        Assert.Equal(words, SavedModState.FromSave(1000 + fromNow, 1000));

    [Fact]
    public void ACompanionFilesQuestIsReadAtTheSavesHour()
    {
        var date = new GameDate(8, 10, 3, 1488);
        var now = ModStates.HourNumber(date);
        var state = new JsonObject
        {
            ["quests"] = new JsonObject
            {
                ["late"] = new JsonObject { ["status"] = "active", ["start"] = now - 100, ["deadline"] = now - 1, ["entries"] = new JsonArray("asked") },
                ["open"] = new JsonObject { ["status"] = "active", ["start"] = now, ["deadline"] = now + 25 },
                ["over"] = new JsonObject { ["status"] = "done", ["start"] = now - 5, ["entries"] = new JsonArray("asked", "done") },
                ["broken"] = new JsonObject { ["status"] = "sideways", ["start"] = 1 },
            },
        };
        var read = SavedModState.FromJson("DKSAVE1.SAV", "c", date, state);
        Assert.Equal(["late:expired:", "open:active:2", "over:done:"], read.Quests.Select(q => $"{q.Id}:{q.Status}:{q.DaysLeft}"));
        Assert.Equal(["asked", "done"], read.Quests.Single(q => q.Id == "over").Entries);
    }

    [Fact]
    public void TheCheckNotesAQuestNoCardStartsOrEndsAndAnEntryNoCardReaches()
    {
        var root = Directory.CreateTempSubdirectory("dl-quest-check").FullName;
        try
        {
            var folder = Path.Combine(root, "quest-test");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), """
                { "name": "q", "version": "1.0",
                  "quests": {
                    "lonely": { "title": "Never started", "journal": { "a": "x" } },
                    "open": { "title": "Never ended", "journal": { "a": "x", "b": "y", "c": "z" } }
                  },
                  "cards": [ { "number": 366, "savesAs": 2, "name": "$QTest00", "pages": [
                    { "id": "p", "text": "x", "do": [ { "startQuest": "open", "expires": { "days": 5 } }, { "journal": "open", "entry": "b" } ], "next": 2 }
                  ] } ] }
                """);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            var notes = ModCardCheck.Notes(mod, "quest-test", folder).Select(n => $"{n.Where}: {n.Message}").ToList();
            Assert.Contains("quest \"lonely\": is declared but no card starts it: it is never shown, and it always reads as not started", notes);
            Assert.Contains("quest \"open\": no card ends it as done or failed: it stays active until its deadline, then expires", notes);
            Assert.Contains("quest \"open\", journal entry \"c\": no card moves the quest to it: its text never shows", notes);
            Assert.DoesNotContain(notes, n => n.Contains("entry \"a\"", StringComparison.Ordinal) || n.Contains("entry \"b\"", StringComparison.Ordinal));
            // the quest's texts have keys for a translation
            var template = ModCardCheck.KeyTemplate(mod);
            Assert.Contains("\nmod-quest-test-quest-open-title =", template, StringComparison.Ordinal);
            Assert.Contains("\nmod-quest-test-quest-open-journal-c =", template, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
