using Avalonia.Headless;
using Darklands.CardMap;
using Darklands.Workshop.Cards;
using Darklands.Workshop.CardsPage;

namespace Darklands.Workshop.Tests;

/// <summary>The card database built once from the repository's own sources and the player's game folder (none: the code joins only).</summary>
public sealed class CardDatabaseFixture
{
    public CardDatabaseFixture()
    {
        Sources = CardsOptions.FindSources(AppContext.BaseDirectory) ?? throw new DirectoryNotFoundException("the sources (Darklands.slnx) are not above the test's folder");
        Game = GameFolder.Files?.Root;
        Engine = WhatIfEngine.Load(Sources, Game);
        Database = Engine.Base;
    }

    /// <summary>The what-if engine (the sources read once; each hypothesis judged again).</summary>
    public WhatIfEngine Engine { get; }

    public string Sources { get; }

    public string? Game { get; }

    public CardDatabase Database { get; }
}

/// <summary>The Cards page's database: its build from the card map's engine, its store, its graph; and the research layer's switch.</summary>
public sealed class CardDatabaseTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    private readonly CardDatabase _db = fixture.Database;

    [Fact]
    public void EveryCardOfTheTableIsInTheDatabase()
    {
        Assert.Equal(365, _db.Cards.Count);
        Assert.Equal(_db.Cards.Count, _db.Cards.Select(c => c.Number).Distinct().Count());
        Assert.All(_db.Cards, c => Assert.Contains(c.Status, new[] { CardStatus.AllShown, CardStatus.Unshown, CardStatus.Impossible, CardStatus.NoEntry, CardStatus.RestoredOnly }));
        Assert.Equal(CardDatabaseBuilder.SchemaVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), _db.Meta["schema"]);
    }

    [Fact]
    public void CardSeventyThreeNeverLoadsItsOwnTextsAndIsAWarCard()
    {
        var card = _db.Card(0x73)!;
        Assert.Equal("$CityE00", card.MsgName);
        Assert.Equal("names-only", card.TextSource);
        Assert.Equal("$CITYE00", _db.OwnFile(card));
        // its texts are read from the previous card's file; its exits go to the wartime gate, the sally port and the soldiers
        Assert.Contains(_db.Texts, t => t.Card == 0x73 && t.File == CardDatabase.PreviousFile);
        Assert.Contains(0x78, _db.OutOf(0x73));
        // reached only from the wartime boat landing (bit 1 of the city's flags) and its own wall and gate cards
        Assert.Contains(CardTheme.War, card.Themes);
        Assert.Contains(CardTheme.War, _db.Card(0x5A)!.Themes);
        Assert.Contains(CardTheme.War, _db.Card(0x78)!.Themes);
        Assert.Contains(_db.Exits, e => e.From == 0x5A && e.To == 0x73 && e.Verdict == Verdicts.Impossible);
        // in the original's play nothing reaches it: the boat landing's way in needs the Restored Hussite band
        Assert.Equal(CardStatus.RestoredOnly, card.Status);
        Assert.Contains(_db.Exits, e => e.From == 0x5A && e.To == 0x73 && e.Verdict == Verdicts.ModeOnly);
        Assert.Equal(CardStatus.RestoredOnly, _db.Card(0x119)!.Status);
        Assert.All(_db.Texts.Where(t => t.Card == 0x73), t => Assert.NotEqual(Verdicts.Possible, t.Verdict));
    }

    [Fact]
    public void ThePlaceFlagsSayWhoSetsEachBit()
    {
        var flags = _db.States.Single(s => s.Key == CardDatabase.PlaceFlags);
        Assert.Equal(8, flags.Bits.Count);
        Assert.Contains(flags.Bits, b => b.StartsWith("0x02: no live writer", StringComparison.Ordinal));
        Assert.Contains(_db.Sites, s => s.Key == CardDatabase.PlaceFlags && s.Role == "reader" && s.Verdict == "never true");
        Assert.Contains(_db.Sites, s => s.Key == CardDatabase.PlaceFlags && s.Role == "writer" && s.Card == 0x119);
    }

    [Fact]
    public void ThePlayersTextsAreJoinedWhenTheGameIsThere()
    {
        if (fixture.Game is null)
        {
            Assert.Empty(_db.Blocks);
            return;
        }
        var main = _db.Card(6)!;
        Assert.Equal("$MAINS01", _db.OwnFile(main));
        Assert.NotEmpty(_db.BlocksOf("$MAINS01"));
        Assert.Contains(_db.BlocksOf("$MAINS01"), b => b.Status != BlockStatus.Shown);
        Assert.Equal(CardStatus.Unshown, main.Status);
        Assert.Contains("main-st", main.Pictures);
        // block 1 (the handbills) needs politics fact 0 = -1 here (a missing fact reads 0): card 0x74 writes it when it takes the
        //   party for a rebel (GuildCode, the party's map column, 0), as after the city dungeon's magistrate borrowed the map position;
        //   0x74 is reached only through lines the politics quest enables (0x7C's lines 0 and 1), so in the original's play, where
        //   nothing starts the season, the block is never shown (the politics what-if opens it)
        Assert.Equal(BlockStatus.Impossible, _db.Block("$MAINS01", 1)!.Status);
        Assert.Contains(_db.Sites, s => s.Key == "fact.2.0" && s.Role == "writer" && s.Card == 0x74);
        // a never-shown street text of war or of the fair gives the street its theme
        Assert.Contains(_db.Blocks, b => b.Status != BlockStatus.Shown && b.Themes.Contains(CardTheme.War));
        // the card drawn as the game draws it, from the player's own files
        var renderer = new CardRenderer(GameFolder.Files!);
        var image = renderer.Card("main-st", "$MAINS01", 0);
        Assert.Equal(CardRenderer.Width * CardRenderer.Height, image.Pixels.Length);
        Assert.True(image.Pixels.Distinct().Count() > 16);
        Assert.NotNull(renderer.Thumbnail("main-st"));
    }

    [Fact]
    public void TheDatabaseIsStoredAndReadBack()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-cards-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Path.Combine(folder, CardDatabaseStore.FileName);
            var stamp = CardDatabaseStore.Stamp(fixture.Sources, fixture.Game);
            CardDatabaseStore.Save(_db, path, stamp);
            var back = CardDatabaseStore.Load(path, stamp)!;
            Assert.Equal(_db.Cards.Count, back.Cards.Count);
            Assert.Equal(_db.Exits.Count, back.Exits.Count);
            Assert.Equal(_db.Texts.Count, back.Texts.Count);
            Assert.Equal(_db.Blocks.Count, back.Blocks.Count);
            Assert.Equal(_db.Sites.Count, back.Sites.Count);
            var (a, b) = (_db.Card(0x73)!, back.Card(0x73)!);
            Assert.Equal((a.MsgName, a.Status, a.TextSource, a.At), (b.MsgName, b.Status, b.TextSource, b.At));
            Assert.Equal(a.Themes, b.Themes);
            Assert.Equal(a.Pictures, b.Pictures);
            Assert.Equal(_db.Exits.Where(e => e.From == 0x73).Select(e => (e.To, e.Verdict, e.Conditions.Count)), back.Exits.Where(e => e.From == 0x73).Select(e => (e.To, e.Verdict, e.Conditions.Count)));
            // another game folder, sources or version: built again
            Assert.Null(CardDatabaseStore.Load(path, stamp + "|other"));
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
    public void TheNeighbourhoodIsLaidOutInLayersWithoutOverlap()
    {
        var cards = CardGraph.Neighbourhood(_db, 6, 1);
        Assert.Contains(6, cards);
        Assert.True(cards.Count > 10);
        var layout = CardGraph.Layout(_db, cards, focus: 6);
        Assert.Equal(cards.Count, layout.Nodes.Count);
        var focus = layout.Node(6)!;
        // what it leads to on the right, its ways in on the left
        Assert.All(_db.OutOf(6).Where(n => !_db.Into(6).Contains(n)), n => Assert.True(layout.Node(n)!.Layer > focus.Layer));
        foreach (var column in layout.Nodes.GroupBy(n => n.X))
        {
            var ys = column.Select(n => n.Y).Order().ToList();
            for (var i = 1; i < ys.Count; i++)
            {
                Assert.True(ys[i] - ys[i - 1] >= CardGraph.NodeHeight, "two cards of a column overlap");
            }
        }
        Assert.All(layout.Edges, e => Assert.Equal(4, e.Path.Length));
        var svg = CardGraph.Svg(_db, layout, "Around 0x06");
        Assert.StartsWith("<svg", svg, StringComparison.Ordinal);
        Assert.Contains("0x06", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void TheWholeMapIsLaidOut()
    {
        var layout = CardGraph.Layout(_db, _db.Cards.Select(c => c.Number).ToHashSet());
        Assert.Equal(365, layout.Nodes.Count);
        Assert.Equal(layout.Nodes.Count, layout.Nodes.Select(n => (n.X, n.Y)).Distinct().Count());
    }
}

/// <summary>What if: a hypothesis judged against the original's play (never the game).</summary>
public sealed class WhatIfTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    [Fact]
    public void NoHypothesisChangesNothing()
    {
        var diff = fixture.Engine.Evaluate(Darklands.CardMap.Scenario.None);
        Assert.Empty(diff.Changes);
        Assert.Equal("opens nothing", diff.Summary());
    }

    [Fact]
    public void TheHussiteBandOpensCardSeventyThree()
    {
        var diff = fixture.Engine.Evaluate(new Darklands.CardMap.Scenario { Switches = new HashSet<string> { "RestoreHussiteRoadEncounter" } });
        Assert.Contains(diff.Opens("card"), c => c.Card == 0x73);
        Assert.Contains(diff.Opens("card"), c => c.Card == 0x119);
        Assert.Contains(diff.Opens("exit"), c => c.Card == 0x5A && c.To == 0x73);
        var markdown = diff.ToMarkdown("Hussite band");
        Assert.Contains("Hypothetical: not the game", markdown, StringComparison.Ordinal);
        Assert.Contains("0x73", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void ARisenCityChangesTheCityTypeAndThePrices()
    {
        // T4 + T6: exactly 0x81: the trading adjustment (0x41) and the lord's title open; the readers of queries 40/41 read a changed value
        var diff = fixture.Engine.Evaluate(new Darklands.CardMap.Scenario { ExactFlags = 0x81 });
        Assert.Contains(diff.Opens("rule-test"), c => c.What.Contains("LocalAdjustments", StringComparison.Ordinal));
        Assert.Contains(diff.Opens("rule-test"), c => c.What.Contains("LordTitle", StringComparison.Ordinal));
        Assert.Contains(diff.Opens("reader"), c => c.Card == 0x04 && c.What.Contains("place.q40", StringComparison.Ordinal));
        Assert.Contains(diff.Opens("reader"), c => c.Card == 0x10 && c.What.Contains("place.q41", StringComparison.Ordinal));
        Assert.Contains("exactly 0x81", diff.Scenario.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void PreparingForWarOpensThePricesAndTheNoticesButNotTheStreetsWarTexts()
    {
        var diff = fixture.Engine.Evaluate(new Darklands.CardMap.Scenario { FlagBits = 0x01 });
        // the prices (LocalPrice: kind == 1) and the arms quarter's Soldiers' Road test (always true before)
        Assert.Contains(diff.Opens("rule-test"), c => c.What.Contains("LocalPrice", StringComparison.Ordinal) && c.What.Contains("== 1", StringComparison.Ordinal));
        Assert.Contains(diff.Opens("test"), c => c.Card == 0x17);
        Assert.Contains(diff.Opens("day-job"), _ => true);
        if (fixture.Game is null)
        {
            return;
        }
        // the notices' war text opens; no street selects its war texts, so they stay never
        Assert.Contains(diff.Opens("block"), c => c.File == "$OFFIC00" && c.Block == 1);
        Assert.DoesNotContain(diff.Opens("block"), c => c.File.StartsWith("$MAINS", StringComparison.Ordinal) || c.File.StartsWith("$SIDES", StringComparison.Ordinal));
    }

    [Fact]
    public void ASeasonWithNoSideChosenReadsTheCityNumber()
    {
        // politics T2: fact 0 reads the quest's type (the city's number) until 0x74 writes the side; the handbills need the rebels' -1
        var none = new Darklands.CardMap.Scenario { PoliticsSeason = true, PoliticsSide = Darklands.CardMap.Scenario.SideNotChosen };
        Assert.Equal(Darklands.CardMap.Scenario.CityNumberRead, none.FactValue("fact.2.0"));
        Assert.Contains("has not chosen", none.Describe(), StringComparison.Ordinal);
        var diff = fixture.Engine.Evaluate(none);
        Assert.Contains(diff.Opens("exit"), c => c.Card == 0x7C);
        Assert.Contains(diff.Notes(), n => n.Contains("city's number", StringComparison.Ordinal));
        if (fixture.Game is not null)
        {
            Assert.DoesNotContain(diff.Opens("block"), c => c.File == "$MAINS01" && c.Block == 1);
            var rebels = fixture.Engine.Evaluate(new Darklands.CardMap.Scenario { PoliticsSeason = true, PoliticsSide = -1 });
            Assert.Contains(rebels.Opens("block"), c => c.File == "$MAINS01" && c.Block == 1);
        }
    }

    [Fact]
    public void ADiffListsTheCardsThatStillHaveNoWayIn()
    {
        // politics T3: under the season some cards' conditions open, but nothing sends the party there
        var diff = fixture.Engine.Evaluate(new Darklands.CardMap.Scenario { PoliticsSeason = true, PoliticsSide = -1 });
        var still = diff.StillWithoutAWayIn.ToList();
        // the study's three: no sender even with the season (their tests read the season's quest and facts)
        Assert.Contains(still, c => c.Card == 0xB7);
        Assert.Contains(still, c => c.Card == 0xB8);
        Assert.Contains(still, c => c.Card == 0xBF);
        Assert.NotEmpty(still);
        Assert.All(still, c => Assert.DoesNotContain(diff.Opens("card"), o => o.Card == c.Card));
        Assert.Contains("no way in", diff.Summary(), StringComparison.Ordinal);
        Assert.Contains("still have no way in", diff.ToMarkdown("politics"), StringComparison.Ordinal);
    }

    [Fact]
    public void ASavedGamesStateIsAHypothesis()
    {
        // politics T6: the place's flags, its quests and facts (with values), the season and the side from fact 0
        if (GameFolder.Files is null)
        {
            return;
        }
        var world = Darklands.Content.WorldData.Load(GameFolder.Files);
        var state = Darklands.Simulation.NewGame.TranslationTest(world, 0x5EED, 0, 0x06);
        new Darklands.Simulation.GameScenario
        {
            Card = 0x06,
            PlaceFlags = 0x01,
            Events = [Darklands.Simulation.ScenarioEvent.Quest(2), Darklands.Simulation.ScenarioEvent.Fact(2, 0, 1), Darklands.Simulation.ScenarioEvent.Fact(2, 3, 4)],
        }.Apply(state);
        var read = SaveHypothesis.From(state, "DKSAVE9.SAV");
        Assert.Equal(0x01, read.Scenario.ExactFlags);
        Assert.True(read.Scenario.PoliticsSeason);
        Assert.Equal(1, read.Scenario.PoliticsSide);
        Assert.Contains("quest.2", read.Scenario.Present);
        Assert.Equal(4, read.Scenario.FactValue("fact.2.3"));
        Assert.True(read.Scenario.Writes("fact.2"));
        Assert.Contains(read.Lines, l => l.Contains("fact 2.3 = 4", StringComparison.Ordinal));
        Assert.StartsWith("the state of DKSAVE9.SAV", read.Scenario.Describe(), StringComparison.Ordinal);
        var diff = fixture.Engine.Evaluate(read.Scenario);
        Assert.Contains(diff.Notes(), n => n.StartsWith("Read from DKSAVE9.SAV", StringComparison.Ordinal));
        Assert.NotEmpty(diff.Changes);
    }
}

/// <summary>Politics T4 and T5: how long an event-log item lasts, what clears it, and a card's own fields.</summary>
public sealed class StateLifetimeTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    private static StateSiteRow W(string detail) => new() { Key = "fact.2.3", Role = "writer", Kind = "write", Detail = detail };

    [Fact]
    public void AWritersCallSaysHowLongItLasts()
    {
        Assert.Contains("999 hours", EventLifetime.Of(W("c.Events.Update(-2, c.Here, FactKind, 3, 2, PoliticsQuest, EventUpdate.Or)")), StringComparison.Ordinal);
        Assert.Contains("1499", EventLifetime.Of(W("log.Create(-2, loc, 0, 8, 1, 0, 0, 9999, 0, 2)")), StringComparison.Ordinal);
        Assert.Equal("lasts 480 hours (about 20 days)", EventLifetime.Of(W("log.Create(-2, city, 0, fact, unrest, 0x63, 0, 0x1E0, 0, Group)")));
        Assert.Null(EventLifetime.Of(W("MarkFact(c, AskedAbout)")));
        Assert.True(EventLifetime.Clears(W("c.Events.Remove(FactKind, 0x24, -1, -1, PoliticsQuest)")));
        Assert.Null(EventLifetime.Of(W("c.Events.Remove(FactKind, 0x24, -1, -1, PoliticsQuest)")));
    }

    [Fact]
    public void TheStatePageSaysWhatClearsAFact()
    {
        // 0x74 removes facts 0x24 and 0x25 of the politics group when the party takes a side
        var cleared = EventLifetime.ClearedBy(fixture.Database, "fact.2.0x24");
        Assert.Contains(cleared, s => s.Card == 0x74);
        Assert.Contains("quest", EventLifetime.Expiry("fact.2.3"), StringComparison.Ordinal);
    }

    [Fact]
    public void ACardsOwnFieldIsWorldState()
    {
        // politics T5: the arms quarter's revolt mark, kept between visits (the original's module flag)
        var key = "card.MilitaryCraftsQuarter._revoltSeen";
        var row = fixture.Database.States.Single(s => s.Key == key);
        Assert.Equal(CardDatabaseBuilder.CardFieldCategory, row.Category);
        Assert.Contains("revolt", row.Label, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(["false"], row.Values);
        Assert.Contains(fixture.Database.Sites, s => s.Key == key && s.Role == "writer" && s.Detail.Contains("= true", StringComparison.Ordinal));
        Assert.Contains(fixture.Database.Sites, s => s.Key == key && s.Role == "reader" && s.Kind == "test");
    }
}

/// <summary>The research layer's switch: off unless asked for, and never on in a release build.</summary>
public sealed class ResearchSwitchTests
{
    private static string? None(string _) => null;

    [Fact]
    public void TheResearchLayerIsOffByDefault()
    {
        Assert.False(ResearchSwitch.IsOn([], None));
        Assert.False(ResearchSwitch.IsOn(["--cards", "--game", "G:\\DARKLAND"], None));
        Assert.False(ResearchSwitch.IsOn([], v => v == ResearchSwitch.Variable ? "0" : null));
        var options = CardsOptions.From([], "G:\\DARKLAND", v => v == "DARKLANDS_ROOT" ? "D:\\somewhere" : v == "DARKLANDS_WORKSHOP_COMPARE_DIR" ? "G:\\OTHER" : null);
        Assert.False(options.Research);
        // the research layer's sources are not even looked at when it is off
        Assert.Null(options.LocalFolder);
        Assert.Null(options.CompareFolder);
    }

    [Fact]
    public void TheFlagOrTheVariableTurnItOn()
    {
        Assert.True(ResearchSwitch.IsOn([ResearchSwitch.Flag], None, available: true));
        Assert.True(ResearchSwitch.IsOn([], v => v == ResearchSwitch.Variable ? "1" : null, available: true));
    }

    [Fact]
    public void AReleaseBuildNeverHasIt()
    {
        Assert.False(ResearchSwitch.IsOn([ResearchSwitch.Flag], v => v == ResearchSwitch.Variable ? "1" : null, available: false));
#if DARKLANDS_RELEASE
        Assert.False(ResearchSwitch.Available);
        Assert.False(ResearchSwitch.IsOn([ResearchSwitch.Flag], v => v == ResearchSwitch.Variable ? "1" : null));
#else
        Assert.True(ResearchSwitch.Available);
#endif
    }

    [Fact]
    public void TheCardsOptionsAreNotTakenForAPack()
    {
        var options = CardsOptions.From([CardsOptions.StoreFlag, "D:\\db", CardsOptions.SourcesFlag, "D:\\src"], null, None);
        Assert.Equal("D:\\db", options.StoreFolder);
        Assert.Equal("D:\\src", options.SourceRoot);
    }

    [Fact]
    public void TheRegisterIsReadAsCsv()
    {
        var rows = ResearchLayer.Csv("id,title\nR-1,\"a, b\"\nR-2,\"say \"\"x\"\"\nnext\"\n");
        Assert.Equal(3, rows.Count);
        Assert.Equal("a, b", rows[1][1]);
        Assert.Equal("say \"x\"\nnext", rows[2][1]);
    }
}

/// <summary>
/// The Cards page drawn without a screen: the graph with a filter, a neighbourhood and a cluster, a card view ($MainS01, 0x73), the
/// place flags, and the research layer on and off. With DARKLANDS_WORKSHOP_CARDS_SHOTS set each is saved there as a picture.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class CardsPageShotsTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    [Fact]
    public async Task TheCardsPagesViewsOpen()
    {
        if (fixture.Game is null)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_CARDS_SHOTS");
        var local = Environment.GetEnvironmentVariable("DARKLANDS_ROOT") is { Length: > 0 } root ? Path.Combine(root, "code", "local") : null;
        var compare = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_COMPARE_DIR");
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            void Shot(CardsWindow window, string name)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, name + ".png"));
                }
            }
            CardsWindow Open(bool research)
            {
                var window = new CardsWindow(new CardsOptions { SourceRoot = fixture.Sources, GameFolder = fixture.Game, Research = research, LocalFolder = research ? local : null, CompareFolder = research ? compare : null, LoadOnOpen = false })
                {
                    Width = 1600,
                    Height = 1000,
                };
                window.Show();
                window.Show(fixture.Database, research ? ResearchLayer.Load(fixture.Sources, local, compare) : null, fixture.Sources);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                return window;
            }

            var plain = Open(research: false);
            Assert.False(plain.ResearchOn);
            var graph = plain.Graph!;
            // the whole map, as the page opens
            Shot(plain, "graph-all");
            graph.SetFilter(CardTheme.War, true);
            Shot(plain, "graph-war-filter");
            graph.SetFilter(CardTheme.War, false);
            graph.SetFilter(CardStatus.Unshown, true);
            Shot(plain, "graph-never-shown-filter");
            graph.SetFilter(CardStatus.Unshown, false);
            graph.ShowMode(GraphPage.Around, 6, depth: 1);
            Assert.Contains(graph.Graph.Graph!.Nodes, n => n.Card == 6);
            Shot(plain, "neighbourhood-mains01");
            if (shots is { Length: > 0 })
            {
                graph.ExportTo(Path.Combine(shots, "neighbourhood-mains01-export.png"));
                graph.ExportTo(Path.Combine(shots, "neighbourhood-mains01-export.svg"));
            }
            // the war cards: card 0x73, the soldiers, the sally port and the wartime gate, the walls, the boat landing, the docks
            graph.ShowCards("War cards: before the walls, the walls, the boat landing and the docks", new HashSet<int> { 0x73, 0x76, 0x77, 0x78, 0x2F, 0x0E, 0x0F, 0x5A, 0x1F, 0x04, 0x0C });
            Shot(plain, "cluster-war");
            if (shots is { Length: > 0 })
            {
                graph.ExportTo(Path.Combine(shots, "cluster-war-export.png"));
            }
            graph.ShowMode(GraphPage.Cluster, cluster: "theme:war");
            Shot(plain, "cluster-war-theme");
            plain.Card!.Show(6);
            plain.ShowTab("card");
            Assert.Equal(6, plain.Card.Card!.Number);
            Shot(plain, "card-mains01");
            plain.Card.Show(0x73);
            Shot(plain, "card-0x73");
            plain.State!.Show(CardDatabase.PlaceFlags);
            plain.ShowTab("state");
            Assert.Equal(CardDatabase.PlaceFlags, plain.State.Shown);
            Shot(plain, "state-place-flags");
            // a fact: how long it lasts and what clears it; a card's own field
            plain.State.Show("fact.2.3");
            Shot(plain, "state-fact-2-3-lifetime");
            plain.State.Show("card.MilitaryCraftsQuarter._revoltSeen");
            Shot(plain, "state-card-field");
            plain.Card.Show(0x73);
            plain.ShowTab("card");
            Shot(plain, "research-off-0x73");
            plain.Card.ShowResearch();
            Shot(plain, "research-off-0x73-panel");
            plain.Close();

            // stage 2: the what-if page and its diffs (in the shots folder's stage2 folder)
            var stage2 = shots is { Length: > 0 } ? Path.Combine(shots, "stage2") : null;
            void Shot2(CardsWindow window, string name)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (stage2 is not null)
                {
                    Directory.CreateDirectory(stage2);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(stage2, name + ".png"));
                }
            }
            var whatIf = Open(research: false);
            whatIf.Engine = fixture.Engine;
            whatIf.ShowTab("whatif");
            Shot2(whatIf, "panel");
            var jobs = new CardRenderer(GameFolder.Files!);
            foreach (var (name, scenario) in WhatIfPage.Presets)
            {
                var slug = string.Concat(name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-').Replace("--", "-", StringComparison.Ordinal);
                var diff = fixture.Engine.Evaluate(scenario, jobs.JobName);
                whatIf.WhatIf!.Show(diff, name);
                whatIf.ShowTab("whatif");
                Shot2(whatIf, "diff-" + slug);
                if (stage2 is not null)
                {
                    File.WriteAllText(Path.Combine(stage2, "diff-" + slug + ".md"), diff.ToMarkdown(name));
                }
                if (name.StartsWith("Preparing", StringComparison.Ordinal) || name.StartsWith("Hussite", StringComparison.Ordinal) || name.StartsWith("Risen", StringComparison.Ordinal))
                {
                    whatIf.ShowTab("graph");
                    whatIf.Graph!.ShowWhatIf(diff, name);
                    Shot2(whatIf, "graph-" + slug);
                    // T7: the graph as a file from the What-if tab
                    if (stage2 is not null)
                    {
                        whatIf.WhatIf.ExportGraphTo(Path.Combine(stage2, "graph-" + slug + "-export.png"));
                        whatIf.WhatIf.ExportGraphTo(Path.Combine(stage2, "graph-" + slug + "-export.svg"));
                        Assert.True(File.Exists(Path.Combine(stage2, "graph-" + slug + "-export.png")));
                    }
                }
            }
            whatIf.Close();

            // "Play this card": the scenario 0x73's conditions need, before the game starts with it (shots' play folder)
            var play = new ScenarioWindow(ScenarioBuilder.ForCard(fixture.Database, fixture.Sources, 0x73), fixture.Game) { Width = 760, Height = 700 };
            play.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (shots is { Length: > 0 })
            {
                Directory.CreateDirectory(Path.Combine(shots, "play"));
                play.CaptureRenderedFrame()?.Save(Path.Combine(shots, "play", "scenario-0x73.png"));
            }
            play.Close();

            var research = Open(research: true);
            Assert.True(research.ResearchOn);
            research.Card!.Show(0x73);
            research.ShowTab("card");
            Shot(research, "research-on-0x73");
            research.Card.ShowResearch();
            Shot(research, "research-on-0x73-panel");
            research.Card.Show(0x5A, 1);
            Shot(research, "research-on-0x5a-block1");
            research.Close();

            // with the research layer on, the scenario dialog offers the side by side with the original
            var side = new ScenarioWindow(ScenarioBuilder.ForCard(fixture.Database, fixture.Sources, 0x73), fixture.Game, fixture.Sources) { Width = 760, Height = 700 };
            side.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (shots is { Length: > 0 })
            {
                side.CaptureRenderedFrame()?.Save(Path.Combine(shots, "play", "scenario-0x73-research-on.png"));
            }
            side.Close();
        }, CancellationToken.None);
    }
}
