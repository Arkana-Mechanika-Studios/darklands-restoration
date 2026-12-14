using Darklands.Content;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod's quests (release 1.3 V6; docs/MODS.md "Quests"): declared in mod.json with a title and named journal entries; started by a
/// card once per game, with a deadline or none; moved on and ended as done or failed; read in expressions; expired when read past
/// the deadline, with no hook on time passing; forgotten to start again; kept in the save's companion file only, read back against
/// the quests the mod declares now; and the sample's pilgrimage to three shrines within forty days.
/// </summary>
public sealed class ModQuestTests
{
    private const string Declared = """
        "state": { "count": { "kind": "counter" } },
        "quests": {
          "ring": {
            "title": "The miller's ring",
            "journal": { "asked": "The miller lost his ring.", "found": "You found the ring.", "given": "You gave it back.", "lost": "Too late." }
          }
        }
        """;

    /// <summary>A mod "test-mod" declaring <paramref name="declared"/> (an object's inside), with one new card 366 of these pages.</summary>
    private static ModSet Load(string pages, string declared = Declared, List<string>? log = null) =>
        ModSet.Load([new ModManifest("x", "test-mod", $$"""{ "version": "1.0", {{declared}}, "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""", null)],
            log is null ? null : log.Add);

    private static DataCard Card(string pages, string declared = Declared)
    {
        var lines = new List<string>();
        var set = Load(pages, declared, lines);
        Assert.True(set.Cards.HasModCards, string.Join("\n", lines));
        return (DataCard)set.Cards.Find(366)!;
    }

    /// <summary>A Quickstart game in Thorn (city 3) on a fixed day, at 8 o'clock.</summary>
    private static GameState Game()
    {
        var state = CardHarness.NewGame(location: 3);
        state.Data = CardHarness.World!;
        state.Date = new Core.Time.GameDate(8, 10, 3, 1488);
        return state;
    }

    private static int Run(DataCard card, GameState state, int option = -1)
    {
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(option)) { PersonalNames = CardHarness.PersonalNames };
        state.CurrentCard = card.Number;
        return card.Run(context);
    }

    /// <summary>Runs a text page doing <paramref name="effects"/>.</summary>
    private static void Do(GameState state, string effects) =>
        Run(Card($$"""{ "id": "p", "text": "x", "do": {{effects}}, "next": 2 }"""), state);

    /// <summary>The value of the number expression <paramref name="expression"/> now (a card setting the counter to it).</summary>
    private static int Number(GameState state, string expression)
    {
        Do(state, $$"""{ "set": "count", "to": "{{expression}}" }""");
        return ModStates.Of(state, "test-mod").Read("count", null, ModStates.HourNumber(state.Date));
    }

    /// <summary>Whether <paramref name="condition"/> holds now (a card of one "if" page: 2 when it holds, 3 when not).</summary>
    private static bool Holds(GameState state, string condition) =>
        Run(Card($$"""{ "id": "q", "if": "{{condition}}", "next": 2, "otherwise": 3 }"""), state) == 2;

    private static ModQuest? Ring(GameState state) =>
        ModStates.All(state).TryGetValue("test-mod", out var mod) ? mod.Quests.GetValueOrDefault("ring") : null;

    [Fact]
    public void AQuestStartsOnceWithItsDeadlineAndFirstEntryMovesOnAndEndsAsDone()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Assert.False(Holds(state, "quest.ring.started"));
        Assert.Equal(0, Number(state, "quest.ring.daysLeft"));

        Do(state, """{ "startQuest": "ring", "expires": { "days": 10 } }""");
        Assert.True(Holds(state, "quest.ring.started and quest.ring.active"));
        Assert.Equal(10, Number(state, "quest.ring.daysLeft"));
        var quest = Ring(state)!;
        Assert.Equal(["asked"], quest.Entries);
        Assert.Equal(ModStates.HourNumber(state.Date), quest.StartHour);
        Assert.Equal(quest.StartHour + 240, quest.DeadlineHour);

        // half a day later: 9.5 days left read as 10 (rounded up); started again, nothing changes
        state.Date = state.Date.AddHours(12);
        Assert.Equal(10, Number(state, "quest.ring.daysLeft"));
        Do(state, """{ "startQuest": "ring", "expires": { "days": 30 }, "entry": "found" }""");
        Assert.Equal(["asked"], Ring(state)!.Entries);
        Assert.Equal(quest.StartHour + 240, Ring(state)!.DeadlineHour);

        Do(state, """{ "journal": "ring", "entry": "found" }""");
        Do(state, """{ "journal": "ring", "entry": "found" }""");
        Assert.Equal(["asked", "found"], Ring(state)!.Entries);
        Do(state, """{ "endQuest": "ring", "outcome": "done", "entry": "given" }""");
        Assert.True(Holds(state, "quest.ring.done and quest.ring.started and not quest.ring.active"));
        Assert.Equal(0, Number(state, "quest.ring.daysLeft"));
        Assert.Equal(["asked", "found", "given"], Ring(state)!.Entries);

        // over: started, moved on or ended again, it stays done (once per game, V6 Q5)
        Do(state, """{ "startQuest": "ring" }""");
        Do(state, """{ "journal": "ring", "entry": "lost" }""");
        Do(state, """{ "endQuest": "ring", "outcome": "failed" }""");
        Assert.True(Holds(state, "quest.ring.done"));
        Assert.Equal("given", Ring(state)!.Entry);
    }

    [Fact]
    public void AnActiveQuestReadsExpiredAtItsDeadlineWithoutACardRunningAndCannotBeEndedAfter()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "ring", "expires": { "hours": 30 } }""");
        state.Date = state.Date.AddHours(29);
        Assert.True(Holds(state, "quest.ring.active and not quest.ring.expired"));
        Assert.Equal(1, Number(state, "quest.ring.daysLeft"));
        state.Date = state.Date.AddHours(1);
        Assert.True(Holds(state, "quest.ring.expired and quest.ring.started and not quest.ring.active"));
        Assert.Equal(0, Number(state, "quest.ring.daysLeft"));
        // too late to end it; its journal may still say how it ended
        Do(state, """{ "endQuest": "ring", "outcome": "done" }""");
        Assert.True(Holds(state, "quest.ring.expired"));
        Do(state, """{ "journal": "ring", "entry": "lost" }""");
        Assert.Equal(["asked", "lost"], Ring(state)!.Entries);
        // a quest with no deadline never expires
        var other = Game();
        Do(other, """{ "startQuest": "ring", "entry": "found" }""");
        other.Date = other.Date.AddHours(5 * 365 * 24);
        Assert.True(Holds(other, "quest.ring.active"));
        Assert.Equal(["found"], Ring(other)!.Entries);
    }

    [Fact]
    public void AForgottenQuestIsNotStartedAgainAndMayStartAfresh()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "startQuest": "ring", "expires": { "days": 2 } }""");
        Do(state, """{ "endQuest": "ring", "outcome": "failed" }""");
        Assert.True(Holds(state, "quest.ring.failed"));
        Do(state, """{ "endQuest": "ring", "forget": true }""");
        Assert.False(Holds(state, "quest.ring.started"));
        Assert.Null(Ring(state));
        Do(state, """{ "startQuest": "ring" }""");
        Assert.True(Holds(state, "quest.ring.active"));
        Assert.Null(Ring(state)!.DeadlineHour);
    }

    [Fact]
    public void QuestsLiveBesideTheGameNeverInItsEventLog()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var slots = Enumerable.Range(0, Core.Events.EventLog.Capacity).Count(i => state.Events[i] is not null);
        Do(state, """[ { "startQuest": "ring", "expires": { "days": 40 } }, { "journal": "ring", "entry": "found" }, { "endQuest": "ring", "outcome": "done" } ]""");
        Assert.Equal(slots, Enumerable.Range(0, Core.Events.EventLog.Capacity).Count(i => state.Events[i] is not null));
    }

    [Theory]
    [InlineData("""{ "id": "p", "text": "x", "do": { "startQuest": "nothing" }, "next": 2 }""", "must name a quest the mod declares (ring)")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "startQuest": "ring", "expires": { "days": 400 } }, "next": 2 }""", "\"expires\" must be { \"days\": N } (1 to 365)")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "startQuest": "ring", "expires": 40 }, "next": 2 }""", "\"expires\" must be")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "startQuest": "ring", "entry": "nowhere" }, "next": 2 }""", "\"entry\" must be one of the journal entries of the quest \"ring\" (asked, found, given, lost)")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "journal": "ring" }, "next": 2 }""", "\"journal\" needs \"entry\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "endQuest": "ring" }, "next": 2 }""", "\"endQuest\" needs \"outcome\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "endQuest": "ring", "outcome": "won" }, "next": 2 }""", "\"endQuest\" needs \"outcome\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "endQuest": "ring", "forget": true, "entry": "lost" }, "next": 2 }""", "\"entry\" does not go with \"forget\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "count", "to": 1, "expires": { "days": 3 } }, "next": 2 }""", "\"expires\" goes with \"startQuest\"")]
    [InlineData("""{ "id": "q", "if": "quest.nothing.active", "next": 2, "otherwise": 3 }""", "\"quest.nothing\" is not declared in the mod's \"quests\" (ring)")]
    [InlineData("""{ "id": "q", "if": "quest.ring", "next": 2, "otherwise": 3 }""", "is followed by a dot and one of started, active, done, failed, expired, daysLeft")]
    [InlineData("""{ "id": "q", "if": "quest.ring.daysLeft", "next": 2, "otherwise": 3 }""", "this must say yes or no")]
    [InlineData("""{ "id": "q", "if": "quest > 1", "next": 2, "otherwise": 3 }""", "\"quest\" is followed by a dot")]
    public void WhatTheGameCannotPlayIsAProblemNamingTheModAndTheField(string page, string problem)
    {
        var lines = new List<string>();
        var set = Load(page, Declared, lines);
        Assert.False(set.Cards.HasModCards);
        Assert.True(lines.Any(l => l.StartsWith("test-mod: card 366", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [Theory]
    [InlineData("""\"quests\": []""", "\"quests\" in mod.json must be an object")]
    [InlineData("""\"quests\": { \"the-ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" } } }""", "a quest's id is a letter, then letters and digits")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" } }, \"Ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" } } }""", "quest \"Ring\" is declared twice")]
    [InlineData("""\"quests\": { \"ring\": { \"journal\": { \"a\": \"x\" } } }""", "needs a \"title\"")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\" } }""", "needs a \"journal\"")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\", \"journal\": {} } }""", "needs a \"journal\"")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\", \"journal\": { \"a b\": \"x\" } } }""", "the journal entry \"a b\" needs a name")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\", \"journal\": { \"a\": 3 } } }""", "the journal entry \"a\" must be a text")]
    [InlineData("""\"quests\": { \"ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" }, \"state\": {} } }""", "must be an object of \"title\" and \"journal\"")]
    public void ADeclarationTheGameCannotKeepIsAProblemNamingTheMod(string declared, string problem)
    {
        var lines = new List<string>();
        var set = Load("""{ "id": "p", "text": "x", "next": 2 }""", declared.Replace("\\\"", "\"", StringComparison.Ordinal), lines);
        Assert.False(set.Cards.HasModCards);
        Assert.Contains(lines, l => l.StartsWith("test-mod: ", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal));
    }

    [Fact]
    public void AQuestsTextsHaveTheirOwnKeysForATranslation()
    {
        Assert.Equal("mod:wayside-shrine/quest-pilgrimage-title", ModTextKeys.QuestTitle("wayside-shrine", "pilgrimage"));
        Assert.Equal("mod:wayside-shrine/quest-pilgrimage-journal-asked", ModTextKeys.QuestEntry("wayside-shrine", "pilgrimage", "asked"));
        Assert.Equal("wayside-shrine", ModTextKeys.ModOf(ModTextKeys.QuestTitle("wayside-shrine", "pilgrimage")));
    }

    // ---- the companion file ----------------------------------------------------------------------------------------------------

    private static SaveMods ModsOf(ModSet set) => new()
    {
        Active = set.Marks,
        SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
        HasCard = set.Cards.Contains,
        State = set.State,
        Quests = set.Quests,
    };

    [Fact]
    public void QuestsAreSavedInTheCompanionFileAndReadBackWithTheMod()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load("""{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modquest-")) { Mods = ModsOf(set) };
        var state = Game();
        var now = ModStates.HourNumber(state.Date);
        var ring = new ModQuest { StartHour = now - 24, DeadlineHour = now + 240 };
        ring.Reach("asked");
        ring.Reach("found");
        var late = new ModQuest { StartHour = now - 48, DeadlineHour = now - 1 };
        late.Reach("asked");
        ModStates.Of(state, "test-mod").Quests["ring"] = ring;
        var name = folder.Save(state, "with a quest", music: true, soundEffects: true);
        var json = File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name)));
        Assert.Contains("\"quests\": {", json);
        Assert.Contains("\"status\": \"active\"", json);
        Assert.Contains("\"found\"", json);

        var back = folder.Load(name, CardHarness.World!);
        Assert.Empty(back.Mods.Notes);
        var read = ModStates.Of(back.State, "test-mod").Quests["ring"];
        Assert.Equal(QuestStatus.Active, read.Status);
        Assert.Equal(ring.StartHour, read.StartHour);
        Assert.Equal(ring.DeadlineHour, read.DeadlineHour);
        Assert.Equal(["asked", "found"], read.Entries);

        // a quest past its deadline is written as expired
        ModStates.Of(state, "test-mod").Quests["ring"] = late;
        var expired = folder.Save(state, "too late", music: true, soundEffects: true);
        Assert.Contains("\"status\": \"expired\"", File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(expired))));
        Assert.Equal(QuestStatus.Expired, ModStates.Of(folder.Load(expired, CardHarness.World!).State, "test-mod").Quests["ring"].Status);
    }

    [Fact]
    public void AnUpdatedModDropsAQuestOrAnEntryItNoLongerDeclaresWithALineEach()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load("""{ "id": "p", "text": "x", "next": 2 }""", Declared.Replace("\"ring\"", "\"ring\": { \"title\": \"t\", \"journal\": { \"a\": \"x\" } }, \"old\"", StringComparison.Ordinal));
        var folder = new SaveFolder(TempCopies.Create("darklands-modquest-")) { Mods = ModsOf(set) };
        var state = Game();
        var quests = ModStates.Of(state, "test-mod").Quests;
        quests["ring"] = new ModQuest { StartHour = 1 };
        quests["ring"].Reach("a");
        quests["old"] = new ModQuest { StartHour = 1 };
        quests["old"].Reach("asked");
        var name = folder.Save(state, "before the update", music: true, soundEffects: true);

        // the update: "old" is gone, and "ring" has other entries
        var loaded = new SaveFolder(folder.Path) { Mods = ModsOf(Load("""{ "id": "p", "text": "x", "next": 2 }""")) }.Load(name, CardHarness.World!);
        Assert.Equal(2, loaded.Mods.Notes.Count);
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("the quest \"old\" is no longer declared; its saved progress is dropped", StringComparison.Ordinal));
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("the quest \"ring\" no longer has the journal entry \"a\"", StringComparison.Ordinal));
        var read = ModStates.Of(loaded.State, "test-mod").Quests;
        Assert.False(read.ContainsKey("old"));
        Assert.Empty(read["ring"].Entries);
        Assert.Equal(QuestStatus.Active, read["ring"].Status);
    }

    [Fact]
    public void AModWithoutQuestsWritesNoQuestsKey()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load("""{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modquest-")) { Mods = ModsOf(set) };
        var state = Game();
        ModStates.Of(state, "test-mod").Write("count", null, 2, null);
        var name = folder.Save(state, "values only", music: true, soundEffects: true);
        var json = File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name)));
        Assert.Contains("\"count\": 2", json);
        Assert.DoesNotContain("\"quests\"", json);
    }

    // ---- the sample: a pilgrimage to three shrines within forty days ---------------------------------------------------------

    /// <summary>The wayside-shrine sample of docs/mods.</summary>
    private static ModSet Sample()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        Assert.NotNull(folder);
        var lines = new List<string>();
        // with the game's data, so the sample's new item (records/items.json, release 1.3 R5) is read with its cards
        var set = ModSet.Load([ModFolders.Read(Path.Combine(folder.FullName, "docs", "mods", "wayside-shrine"))], lines.Add,
            game: CardHarness.Assets is { } assets ? Content.GameData.For(assets.Files) : null);
        Assert.True(set.Cards.HasModCards, string.Join("\n", lines));
        return set;
    }

    /// <summary>A card screen that answers its menus in turn with <paramref name="choices"/> (then the first line), and logs the texts.</summary>
    private sealed class ChoicesScreen(params int[] choices) : ICardScreen
    {
        private int _menus;

        public List<string> Log { get; } = [];

        public void Show(string cardName, string picture) => Log.Add($"show {cardName}");

        public void ShowPicture(string picture) => Log.Add($"picture {picture}");

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Log.Add($"text {block}");

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            var choice = _menus < choices.Length ? choices[_menus] : 0;
            _menus++;
            Assert.True(choice < options.Count && options[choice] == OptionState.Enabled, $"menu {block}: line {choice} cannot be chosen");
            Log.Add($"menu {block}");
            return choice;
        }

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) => Log.Add($"tell {TestMessages.Words(message)}");

        public void PassTime(int hours) => Log.Add($"time {hours}");
    }

    /// <summary>The words of the sample's lines on the gate's menu by day (card 2) now.</summary>
    private static List<string> GateLines(ModSet set, CardContext context) =>
        [.. new ModAttachments(set.Attachments, context).At(2)!.Select(l => System.Text.Encoding.ASCII.GetString(l.Text))];

    /// <summary>
    /// Plays the sample's card 366 at city <paramref name="city"/>, taking at the shrine the option whose text holds
    /// <paramref name="line"/>, then the first line of any later menu (the promise, when asked).
    /// </summary>
    private static (int Next, ChoicesScreen Screen) Shrine(ModSet set, GameState state, int city, string line, int? roll = null)
    {
        state.CurrentLocation = city;
        // reached from the gate's line (release 1.3 V8): "previous" leads back to the gate
        state.PreviousCard = 2;
        var card = (DataCard)set.Cards.Find(366)!;
        var shrine = card.Pages.First(p => p.Id == "shrine");
        var option = shrine.Options.ToList().FindIndex(o => o.Text.Contains(line, StringComparison.Ordinal));
        Assert.True(option >= 0, line);
        var screen = new ChoicesScreen(option);
        var context = new CardContext(state, CardHarness.World!, screen)
        {
            PersonalNames = CardHarness.PersonalNames,
            Rolls = roll is { } r ? (_, _) => r : null,
        };
        state.CurrentCard = 366;
        return (card.Run(context), screen);
    }

    [Fact]
    public void ThePilgrimAsksAPartyHeKnowsAndThreeOtherShrinesInFortyDaysEndThePilgrimageAsDone()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Sample();
        var state = Game();
        // the game's records with the sample's: its new item, the pilgrim's badge (1.3 R5)
        state.Data = Content.GameData.With(CardHarness.Assets!.Files, set.Records).World;
        var mod = ModStates.Of(state, "wayside-shrine");
        mod.Write("visits", null, 1, null);
        // asked at Thorn (3): the quest starts, and Thorn counts as a shrine the party cannot pray at
        var (next, _) = Shrine(set, state, 3, "ask the pilgrim");
        Assert.Equal(2, next);
        var quest = mod.Quests["pilgrimage"];
        Assert.Equal(QuestStatus.Active, quest.Status);
        Assert.Equal(quest.StartHour + 40 * 24, quest.DeadlineHour);
        Assert.Equal(["asked"], quest.Entries);
        var standing = state.Locations[7].Reputation;
        // three other cities: one, two, then done
        Shrine(set, state, 5, "pray at this shrine, as the pilgrim asked");
        Assert.Equal("one", quest.Entry);
        Shrine(set, state, 6, "pray at this shrine, as the pilgrim asked");
        Assert.Equal("two", quest.Entry);
        var fame = state.Party.Fame;
        Shrine(set, state, 7, "pray at this shrine, as the pilgrim asked");
        Assert.Equal(QuestStatus.Done, quest.Status);
        Assert.Equal(["asked", "one", "two", "done"], quest.Entries);
        Assert.True(state.Party.Fame > fame);
        Assert.True(state.Locations[7].Reputation >= standing);
        Assert.Equal(3, mod.Read("shrines", null, ModStates.HourNumber(state.Date)));
        // the pilgrim gives the party the pilgrim's badge, the sample's new item (1.3 R5, number 200), and greets it as pilgrims after
        Assert.Equal(1, Core.Rules.Inventory.PartyTotal(state, 200));
        Assert.Equal("Pilgrim's badge", state.Item(200).Name);
        // (the shrine card's text blocks: 17 the greeting of fellow pilgrims, 18 the badge shown)
        var (_, screen) = Shrine(set, state, 8, "show the pilgrim your badge");
        Assert.Contains("text 17", screen.Log);
        Assert.Equal("text 18", screen.Log[^1]);
    }

    [Fact]
    public void AfterFortyDaysThePilgrimSaysItIsTooLateOnceAndTheQuestStaysExpired()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Sample();
        var state = Game();
        var mod = ModStates.Of(state, "wayside-shrine");
        mod.Write("visits", null, 1, null);
        Shrine(set, state, 3, "ask the pilgrim");
        Shrine(set, state, 5, "pray at this shrine, as the pilgrim asked");
        state.Date = state.Date.AddHours(40 * 24);
        // at the gate by day the pilgrim waves the party over (the second line, in place of the shrine's), and says it is too late
        var context = new CardContext(state, CardHarness.World!, new ScriptedScreen(-1)) { PersonalNames = CardHarness.PersonalNames };
        Assert.Equal(["...go to the old pilgrim, who is waving to you."], GateLines(set, context));
        var (next, screen) = Shrine(set, state, 6, "nod back");
        Assert.Equal(2, next);
        Assert.Contains(screen.Log, l => l.StartsWith("text ", StringComparison.Ordinal));
        var quest = mod.Quests["pilgrimage"];
        Assert.Equal(QuestStatus.Expired, quest.StatusAt(ModStates.HourNumber(state.Date)));
        Assert.Equal("late", quest.Entry);
        Assert.Equal(1, mod.Read("toldLate", null, ModStates.HourNumber(state.Date)));
        // once: the gate offers the shrine again; met again, the pilgrim greets the party as usual, and the quest stays expired at "late"
        Assert.Equal(["...stop at the old pilgrim's shrine by the road."], GateLines(set, context));
        var entries = quest.Entries.Count;
        Shrine(set, state, 7, "nod back");
        Assert.Equal(entries, quest.Entries.Count);
        Assert.Equal(QuestStatus.Expired, quest.StatusAt(ModStates.HourNumber(state.Date)));
    }
}
