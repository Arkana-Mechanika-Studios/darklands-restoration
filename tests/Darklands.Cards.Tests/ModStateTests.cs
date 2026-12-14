using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// A mod's own state (release 1.3, V4; docs/MODS.md "Mod state"): declared flags, counters and dates, for the whole game or per
/// place, set and cleared by cards (also for a time), read in expressions and <c>if</c>; kept in the save's companion file only,
/// read back with the mod, kept untouched without it (the user's choice, 2026-12-12), dropped value by value when an update changed
/// its declaration; and the game's own place values an expression reads (read-only).
/// </summary>
public sealed class ModStateTests
{
    private const string Declared = """
        "state": {
          "visits": { "kind": "counter" },
          "seen": { "kind": "flag" },
          "blessed": { "kind": "flag", "scope": "place" },
          "lastVisit": { "kind": "date" }
        }
        """;

    /// <summary>A mod "test-mod" declaring <paramref name="state"/> (an object's inside), with one new card 366 of these pages.</summary>
    private static string ModJson(string state, string pages) =>
        $$"""{ "version": "1.0", {{state}}, "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [ {{pages}} ] } ] }""";

    private static ModSet Load(string state, string pages, List<string>? log = null) =>
        ModSet.Load([new ModManifest("x", "test-mod", ModJson(state, pages), null)], log is null ? null : log.Add);

    private static DataCard Card(string pages, string state = Declared)
    {
        var lines = new List<string>();
        var set = Load(state, pages, lines);
        Assert.True(set.Cards.HasModCards, string.Join("\n", lines));
        return (DataCard)set.Cards.Find(366)!;
    }

    /// <summary>A Quickstart game in Thorn (city 3) on a fixed day.</summary>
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

    /// <summary>Whether <paramref name="condition"/> holds now (a card of one "if" page: 2 when it holds, 3 when not).</summary>
    private static bool Holds(GameState state, string condition, string declared = Declared) =>
        Run(Card($$"""{ "id": "q", "if": "{{condition}}", "next": 2, "otherwise": 3 }""", declared), state) == 2;

    /// <summary>How many of the game's 300 event slots are taken.</summary>
    private static int EventSlots(GameState state) => Enumerable.Range(0, Core.Events.EventLog.Capacity).Count(i => state.Events[i] is not null);

    /// <summary>Runs a text page doing <paramref name="effects"/>.</summary>
    private static void Do(GameState state, string effects) =>
        Run(Card($$"""{ "id": "p", "text": "x", "do": {{effects}}, "next": 2 }"""), state);

    [Fact]
    public void FlagsCountersAndDatesStartAtTheirDefaultsAndCardsSetAndReadThem()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Assert.True(Holds(state, "state.visits == 0 and not state.seen and not state.blessed and state.lastVisit == 0"));
        Do(state, """{ "set": "visits", "to": "state.visits + 1" }""");
        Do(state, """{ "set": "visits", "to": "state.visits + 1" }""");
        Do(state, """{ "set": "seen", "to": true }""");
        Do(state, """{ "set": "lastVisit", "to": "today" }""");
        Assert.True(Holds(state, "state.visits == 2 and state.seen"));
        Assert.True(Holds(state, $"state.lastVisit == {ModStates.DayNumber(state.Date)} and today - state.lastVisit == 0"));
        // a counter is kept within ±999999; a number may be negative
        Do(state, """{ "set": "visits", "to": 5000000 }""");
        Assert.True(Holds(state, "state.visits == 999999"));
        Do(state, """{ "set": "visits", "to": -3 }""");
        Assert.True(Holds(state, "state.visits == 0 - 3"));
        // clear: back to the default
        Do(state, """{ "clear": "seen" }""");
        Assert.False(Holds(state, "state.seen"));
        // nothing of it is in the game's own state: the event log holds what it held
        Assert.Equal(EventSlots(CardHarness.NewGame(location: 3)), EventSlots(state));
    }

    [Fact]
    public void AValuePerPlaceIsHereOnTheRoadTheNearestCityOrANamedPlace()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "set": "blessed", "to": true }""");
        Assert.True(Holds(state, "state.blessed and state.blessed(city:3) and not state.blessed(city:7)"));
        Do(state, """{ "set": "blessed", "to": true, "at": "city:7" }""");
        Assert.True(Holds(state, "state.blessed(city:7)"));
        Do(state, """{ "clear": "blessed", "at": "city:3" }""");
        Assert.True(Holds(state, "not state.blessed and state.blessed(city:7)"));
        // on the road: the nearest city, never the open country's -1
        state.CurrentLocation = GameState.Wilderness;
        var nearest = LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y);
        Do(state, """{ "set": "blessed", "to": true }""");
        Assert.True(Holds(state, $"state.blessed(city:{nearest})"));
        Assert.Equal(1, ModStates.Of(state, "test-mod").Places[nearest]["blessed"]);
    }

    [Fact]
    public void AValueSetForATimeIsBackAtItsDefaultWhenTheTimeIsOut()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Do(state, """{ "set": "blessed", "to": true, "for": { "days": 2 } }""");
        Do(state, """{ "set": "visits", "to": 4, "for": { "hours": 5 } }""");
        state.Date = state.Date.AddHours(4);
        Assert.True(Holds(state, "state.blessed and state.visits == 4"));
        state.Date = state.Date.AddHours(1);
        Assert.True(Holds(state, "state.blessed and state.visits == 0"));
        state.Date = state.Date.AddHours(42);
        Assert.True(Holds(state, "state.blessed"));
        state.Date = state.Date.AddHours(1);
        Assert.False(Holds(state, "state.blessed"));
        // set again without a time: it stays
        Do(state, """{ "set": "blessed", "to": true, "for": { "days": 1 } }""");
        Do(state, """{ "set": "blessed", "to": true }""");
        state.Date = state.Date.AddHours(24 * 40);
        Assert.True(Holds(state, "state.blessed"));
    }

    [Fact]
    public void AStateInAnIfHidesOrShowsAnOption()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var card = Card("""
            { "id": "p", "text": "x", "options": [
              { "text": "a", "if": { "state": "blessed" }, "next": 4 },
              { "text": "b", "if": { "not": { "state": "blessed", "at": "city:7" } }, "next": 5 },
              { "text": "c", "next": 2 } ] }
            """);
        var state = Game();
        var screen = new ScriptedScreen(2);
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
        card.Run(context);
        Assert.Equal([OptionState.Hidden, OptionState.Enabled, OptionState.Enabled], screen.LastOptions);
        ModStates.Of(state, "test-mod").Write("blessed", 3, 1, null);
        ModStates.Of(state, "test-mod").Write("blessed", 7, 1, null);
        screen = new ScriptedScreen(2);
        card.Run(new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames });
        Assert.Equal([OptionState.Enabled, OptionState.Hidden, OptionState.Enabled], screen.LastOptions);
    }

    [Fact]
    public void ExpressionsReadTheGamesOwnPlaceValuesReadOnly()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var size = LocationRules.Query(state, 3, 2);
        var cathedral = LocationRules.Query(state, 3, 29) != 0;
        var festival = LocationRules.Query(state, 3, 35) != 0;
        var band = LocationRules.Query(state, 3, 1);
        Assert.True(Holds(state, $"inCity and citySize == {size} and standingBand == {band} and standingBand(city:3) == {band}"));
        Assert.Equal(cathedral, Holds(state, "hasBuilding(Cathedral)"));
        Assert.Equal(festival, Holds(state, "festival"));
        var reputation = state.Locations[3].Reputation;
        // outside a city: no city, no buildings, no festival (the standing is the nearest city's)
        state.CurrentLocation = GameState.Wilderness;
        Assert.True(Holds(state, "not inCity and citySize == 0 and not hasBuilding(Cathedral) and not festival"));
        Assert.Equal(reputation, state.Locations[3].Reputation);
    }

    [Theory]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "nothing", "to": 1 }, "next": 2 }""", "must name a value the mod declares in its \"state\" (visits, seen, blessed, lastVisit)")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "visits" }, "next": 2 }""", "\"set\" needs \"to\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "visits", "to": true }, "next": 2 }""", "\"to\" of the counter \"visits\" must be a whole number")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "seen", "to": 1 }, "next": 2 }""", "\"to\" of the flag \"seen\" must be true, false")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "seen", "to": "state.visits" }, "next": 2 }""", "this must say yes or no")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "visits", "to": 1, "at": "city:3" }, "next": 2 }""", "\"visits\" is one value for the whole game")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "blessed", "to": true, "for": { "days": 366 } }, "next": 2 }""", "\"for\" must be")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "set": "blessed", "to": true, "for": { "days": 1, "hours": 2 } }, "next": 2 }""", "\"for\" must be")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "clear": "seen", "to": false }, "next": 2 }""", "\"to\" goes with \"giveItem\" or \"teachSaint\" or \"teachFormula\" or \"addSkill\" or \"addAttribute\" or \"set\"")]
    [InlineData("""{ "id": "p", "text": "x", "do": { "hours": 1, "at": "city:3" }, "next": 2 }""", "\"at\" goes with")]
    [InlineData("""{ "id": "q", "if": "state.nothing", "next": 2, "otherwise": 3 }""", "\"state.nothing\" is not declared")]
    [InlineData("""{ "id": "q", "if": "state.visits(city:3) > 1", "next": 2, "otherwise": 3 }""", "takes no place")]
    [InlineData("""{ "id": "q", "if": "state.seen > 1", "next": 2, "otherwise": 3 }""", "\">\" compares two numbers")]
    [InlineData("""{ "id": "q", "if": "state > 1", "next": 2, "otherwise": 3 }""", "\"state\" is followed by a dot")]
    [InlineData("""{ "id": "q", "if": { "state": "visits" }, "next": 2, "otherwise": 3 }""", "\"state\" tests a flag; \"visits\" is a counter")]
    [InlineData("""{ "id": "q", "if": { "state": "seen", "at": "here" }, "next": 2, "otherwise": 3 }""", "\"at\" goes with a value per place")]
    [InlineData("""{ "id": "q", "if": { "has": "item:58", "at": "here" }, "next": 2, "otherwise": 3 }""", "\"at\" goes with \"state\"")]
    [InlineData("""{ "id": "q", "if": "hasBuilding(Castle)", "next": 2, "otherwise": 3 }""", "one of the buildings is needed here: Fortress")]
    public void WhatTheGameCannotPlayIsAProblemNamingTheModAndTheField(string page, string problem)
    {
        var lines = new List<string>();
        var set = Load(Declared, page, lines);
        Assert.False(set.Cards.HasModCards);
        Assert.True(lines.Any(l => l.StartsWith("test-mod: card 366", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal)), string.Join("\n", lines));
    }

    [Theory]
    [InlineData("""\"state\": []""", "\"state\" in mod.json must be an object")]
    [InlineData("""\"state\": { \"1st\": { \"kind\": \"flag\" } }""", "a name is a letter, then letters and digits")]
    [InlineData("""\"state\": { \"a-b\": { \"kind\": \"flag\" } }""", "a name is a letter, then letters and digits")]
    [InlineData("""\"state\": { \"seen\": { \"kind\": \"flag\" }, \"Seen\": { \"kind\": \"flag\" } }""", "state \"Seen\" is declared twice")]
    [InlineData("""\"state\": { \"seen\": { \"kind\": \"word\" } }""", "\"kind\" must be \"flag\", \"counter\" or \"date\"")]
    [InlineData("""\"state\": { \"seen\": { \"kind\": \"flag\", \"scope\": \"member\" } }""", "\"scope\" must be \"game\"")]
    [InlineData("""\"state\": { \"seen\": { \"kind\": \"flag\", \"default\": true } }""", "must be an object of \"kind\" and \"scope\"")]
    public void ADeclarationTheGameCannotKeepIsAProblemNamingTheMod(string state, string problem)
    {
        var lines = new List<string>();
        var set = Load(state.Replace("\\\"", "\"", StringComparison.Ordinal), """{ "id": "p", "text": "x", "next": 2 }""", lines);
        Assert.False(set.Cards.HasModCards);
        Assert.Contains(lines, l => l.StartsWith("test-mod: ", StringComparison.Ordinal) && l.Contains(problem, StringComparison.Ordinal));
    }

    // ---- the companion file ----------------------------------------------------------------------------------------------------

    private static SaveMods ModsOf(ModSet set) => new()
    {
        Active = set.Marks,
        SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
        HasCard = set.Cards.Contains,
        State = set.State,
    };

    [Fact]
    public void TheStateIsSavedInTheCompanionFileReadBackWithTheModAndKeptUntouchedWithoutIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load(Declared, """{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modstate-")) { Mods = ModsOf(set) };
        var state = Game();
        var values = ModStates.Of(state, "test-mod");
        values.Write("visits", null, 3, null);
        values.Write("blessed", 41, 1, ModStates.HourNumber(state.Date) + 48);
        values.Write("lastVisit", null, ModStates.DayNumber(state.Date), null);
        var name = folder.Save(state, "with state", music: true, soundEffects: true);
        var json = File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name)));
        Assert.Contains("\"state\": {", json);
        Assert.Contains("\"visits\": 3", json);
        Assert.Contains("\"blessed\": \"flag per place\"", json);
        Assert.Contains("\"places/41/blessed\":", json);
        // the .SAV is the original's: the game's own event log is what it was
        var original = OriginalSaves.Read(File.ReadAllBytes(Path.Combine(folder.Path, name)), [], name, CardHarness.World!);
        Assert.Equal(EventSlots(state), EventSlots(original.State));

        // with the mod: the values come back, the time of a value set for a time too
        var back = folder.Load(name, CardHarness.World!);
        Assert.Empty(back.Mods.Notes);
        var read = ModStates.Of(back.State, "test-mod");
        var hour = ModStates.HourNumber(back.State.Date);
        Assert.Equal(3, read.Read("visits", null, hour));
        Assert.Equal(1, read.Read("blessed", 41, hour));
        Assert.Equal(0, read.Read("blessed", 41, hour + 48));
        Assert.Equal(ModStates.DayNumber(state.Date), read.Read("lastVisit", null, hour));

        // without it (Classic): reported missing, its state kept as it was and written into the next save untouched
        var classic = new SaveFolder(folder.Path).Load(name, CardHarness.World!);
        Assert.Single(classic.Mods.MissingMods);
        Assert.Empty(ModStates.All(classic.State));
        Assert.True(ModStates.Dormant(classic.State).ContainsKey("test-mod"));
        var later = new SaveFolder(folder.Path).Save(classic.State, "later, without the mod", music: true, soundEffects: true);
        Assert.Contains("\"visits\": 3", File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(later))));
        // and with the mod again it comes back
        var again = folder.Load(later, CardHarness.World!);
        Assert.Equal(3, ModStates.Of(again.State, "test-mod").Read("visits", null, ModStates.HourNumber(again.State.Date)));
    }

    [Fact]
    public void AnUpdatedModDropsTheValuesWhoseDeclarationChangedWithALineEach()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load(Declared, """{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modstate-")) { Mods = ModsOf(set) };
        var state = Game();
        var values = ModStates.Of(state, "test-mod");
        values.Write("visits", null, 2, null);
        values.Write("seen", null, 1, null);
        values.Write("blessed", 3, 1, null);
        var name = folder.Save(state, "before the update", music: true, soundEffects: true);

        // version 1.1: "visits" is now a flag, "seen" is gone, "blessed" stays, "mood" is new
        var updated = Load("""
            "state": { "visits": { "kind": "flag" }, "blessed": { "kind": "flag", "scope": "place" }, "mood": { "kind": "counter" } }
            """, """{ "id": "p", "text": "x", "next": 2 }""");
        var loaded = new SaveFolder(folder.Path) { Mods = ModsOf(updated) }.Load(name, CardHarness.World!);
        Assert.Equal(2, loaded.Mods.Notes.Count);
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("\"visits\" is now a flag, not a counter; its saved value 2 is dropped", StringComparison.Ordinal));
        Assert.Contains(loaded.Mods.Notes, n => n.Contains("\"seen\" is no longer declared; its saved value 1 is dropped", StringComparison.Ordinal));
        var read = ModStates.Of(loaded.State, "test-mod");
        var hour = ModStates.HourNumber(loaded.State.Date);
        Assert.Equal(0, read.Read("visits", null, hour));
        Assert.Equal(1, read.Read("blessed", 3, hour));
        Assert.Equal(0, read.Read("mood", null, hour));
    }

    [Fact]
    public void ASaveWithoutItsCompanionFileStartsWithEveryValueAtItsDefault()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load(Declared, """{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modstate-")) { Mods = ModsOf(set) };
        var state = Game();
        ModStates.Of(state, "test-mod").Write("visits", null, 7, null);
        var name = folder.Save(state, "with state", music: true, soundEffects: true);
        File.Delete(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name)));
        var loaded = folder.Load(name, CardHarness.World!);
        Assert.Equal(0, ModStates.Of(loaded.State, "test-mod").Read("visits", null, ModStates.HourNumber(loaded.State.Date)));
        Assert.Empty(loaded.Mods.Notes);
    }

    [Fact]
    public void AModWithNothingSetWritesNoStateAndANewGameStartsEmpty()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var set = Load(Declared, """{ "id": "p", "text": "x", "next": 2 }""");
        var folder = new SaveFolder(TempCopies.Create("darklands-modstate-")) { Mods = ModsOf(set) };
        var state = Game();
        ModStates.Of(state, "test-mod").Write("visits", null, 1, null);
        ModStates.Of(state, "test-mod").Write("visits", null, 0, null);
        var name = folder.Save(state, "nothing set", music: true, soundEffects: true);
        Assert.DoesNotContain("\"state\"", File.ReadAllText(Path.Combine(folder.Path, ModdedSaves.CompanionOf(name))));
        Assert.Empty(ModStates.All(Game()));
    }
}
