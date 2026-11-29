using Darklands.CardMap;

namespace Darklands.CardMap.Tests;

/// <summary>The map built once from the repository's own src/ (no game folder: the code graph and the state join only).</summary>
public sealed class CardMapFixture
{
    public CardMapFixture()
    {
        Map = CardMapBuilder.Build(RepositoryRoot(), gameFolder: null);
    }

    public CardMapDocument Map { get; }

    public CardEntry Card(int number) => Map.Cards.Single(c => c.Number == number);

    private static string RepositoryRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "Darklands.slnx")))
            {
                return d.FullName;
            }
        }
        throw new DirectoryNotFoundException("the repository root (Darklands.slnx) is not above the test's folder");
    }
}

/// <summary>The parsing of a few known cards: what they show, where they go, what the state join says of them.</summary>
public sealed class CardMapParsingTests(CardMapFixture fixture) : IClassFixture<CardMapFixture>
{
    private readonly CardMapDocument _map = fixture.Map;

    [Fact]
    public void EveryCardOfTheTableIsScanned()
    {
        Assert.Equal(365, _map.Cards.Count);
        Assert.Contains(_map.Cards, c => c.Number == 0x5C && c.Class == "RiddleDoor_MineT03"); // Run inherited from a shared base class
    }

    [Fact]
    public void MainStreetAlwaysShowsBlockZero()
    {
        var main = fixture.Card(0x06);
        Assert.Equal("$MainS01", main.MsgName);
        Assert.Equal("loads", main.TextSource);
        var menu = Assert.Single(main.Texts, t => t.Block == 0);
        Assert.Equal("$MainS01", menu.File);
        Assert.Equal("menu", menu.Via);
        Assert.Empty(menu.Guards);
        Assert.Equal(Verdicts.Possible, menu.Verdict);
    }

    [Fact]
    public void CardSeventyThreeNeverLoadsItsOwnFile()
    {
        var walls = fixture.Card(0x73);
        Assert.Equal("names-only", walls.TextSource);
        var first = walls.Loads[0];
        Assert.Equal("names", first.Kind);
        Assert.Equal("$CityE00", first.File);
        Assert.Empty(first.Guards);
        // its menu on entry is read from the file of the card that led there
        var menu = Assert.Single(walls.Texts, t => t.Block == 0 && t.Via == "menu");
        Assert.Equal(CardScanner.PreviousFile, menu.File);
        // the war approach text is loaded by no card at all
        Assert.DoesNotContain(_map.Cards.SelectMany(c => c.Loads), l => l.File.Equals("$CityE01", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CityPoliticsSetUpCityHasNoCaller()
    {
        var setUp = Assert.Single(_map.UncalledMethods, m => m.Name == "Darklands.Core.Rules.CityPolitics.SetUpCity");
        var only = Assert.Single(setUp.Callers);
        Assert.Equal("Darklands.Cards.CardContext.SetUpCityPolitics", only);
        Assert.Empty(Assert.Single(_map.UncalledMethods, m => m.Name == only).Callers);
        // so the politics quest is written only by code nothing calls, and a test of it is never true
        var quest = Assert.Single(_map.States, s => s.Key == "quest.2");
        Assert.Equal("written only by code nothing calls", quest.Verdict.Split(';')[0]);
        Assert.Contains(fixture.Card(0x06).Access, a => a.Key == "quest.2" && a.TestVerdict == "never true");
    }

    [Fact]
    public void ThePlaceFlagsAreNeverOneOrTwoAlone()
    {
        var flags = Assert.Single(_map.States, s => s.Key == "place.flags");
        // in the original's play the Hussite band (0x81) is not met: only its Restored road branch names card 0x119
        Assert.DoesNotContain("0x81", flags.Values);
        Assert.Contains("0x81", flags.Data, StringComparison.Ordinal);
        Assert.DoesNotContain("0x01", flags.Values);
        Assert.DoesNotContain("0x02", flags.Values);
        // the boat landing: bit 1 leads to 0x73 only with a Restored rule, bit 2 (besieged) never does
        var boat = fixture.Card(0x5A);
        Assert.Contains(boat.Exits, e => e.Target == 0x73 && e.Verdict == Verdicts.ModeOnly);
        Assert.Contains(boat.Exits, e => e.Target == 0x73 && e.Verdict == Verdicts.Impossible);
    }

    [Fact]
    public void CardSeventyThreeIsReachedOnlyWithARestoredRule()
    {
        Assert.Contains("mode-only-entry", fixture.Card(0x119).Flags);
        Assert.NotEmpty(fixture.Card(0x119).ModeEntries);
        foreach (var n in new[] { 0x73, 0x76, 0x77, 0x78 })
        {
            Assert.Contains("mode-only-entry", fixture.Card(n).Flags);
        }
        // the developers' test card is not a way in (the saved card's 0 is none)
        Assert.Contains("no-entry", fixture.Card(0).Flags);
        // the sea voyages (a cycle entered by a computed exit) still count as entered
        Assert.DoesNotContain("no-entry", fixture.Card(0x10C).Flags);
    }

    [Fact]
    public void AnArmsQuarterLineHiddenWithoutThePoliticsQuestIsImpossible()
    {
        // the armorers' guild enables line 1 (gossip) and then hides it unless the politics quest is here
        var guild = fixture.Card(0x51);
        var gossip = guild.Texts.Where(t => t.MenuLine == 1).ToList();
        Assert.NotEmpty(gossip);
        Assert.All(gossip, t => Assert.Equal(Verdicts.Impossible, t.Verdict));
        Assert.Contains(guild.Texts, t => t.Block == 0 && t.Via == "menu" && t.Verdict == Verdicts.Possible);
    }
}

/// <summary>The map judged again under a hypothesis (what if): the place flags, a rule switch, the politics season.</summary>
public sealed class CardMapScenarioTests
{
    private static readonly Lazy<CardMapSession> Session = new(() => CardMapSession.Load(Root(), gameFolder: null));

    private static string Root()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "Darklands.slnx")))
            {
                return d.FullName;
            }
        }
        throw new DirectoryNotFoundException("the repository root (Darklands.slnx) is not above the test's folder");
    }

    [Fact]
    public void AHypothesisIsJudgedAndTheBaseComesBack()
    {
        var session = Session.Value;
        var war = session.Run(new Scenario { FlagBits = 0x01 });
        Assert.Contains("0x01", war.States.Single(s => s.Key == StateCatalog.PlaceFlags).Values);
        Assert.Contains(war.Cards.Single(c => c.Number == 0x5A).Exits, e => e.Target == 0x73 && e.Verdict == Verdicts.Possible);
        Assert.NotEmpty(war.Scenario);
        var hussites = session.Run(new Scenario { Switches = new HashSet<string> { "RestoreHussiteRoadEncounter" } });
        Assert.DoesNotContain("mode-only-entry", hussites.Cards.Single(c => c.Number == 0x119).Flags);
        Assert.DoesNotContain("no-entry", hussites.Cards.Single(c => c.Number == 0x73).Flags);
        // the same session judges the original's play again as before
        var again = session.Run(Scenario.None);
        Assert.DoesNotContain("0x01", again.States.Single(s => s.Key == StateCatalog.PlaceFlags).Values);
        Assert.Contains("mode-only-entry", again.Cards.Single(c => c.Number == 0x73).Flags);
        Assert.Empty(again.Scenario);
    }

    [Fact]
    public void TheRulesDirectReadsOfTheFlagsAreTests()
    {
        // T1: Trading.LocalAdjustments keeps Location.Flags in a local and tests it
        var map = Session.Value.Run(Scenario.None);
        var flags = map.States.Single(s => s.Key == StateCatalog.PlaceFlags);
        Assert.Contains(flags.Readers, r => r.Where.EndsWith("Trading.LocalAdjustments", StringComparison.Ordinal) && r.Kind == "test"
            && r.Detail.Contains("0x41", StringComparison.Ordinal));
        // T1 with T4: a city exactly 0x81 meets it
        var risen = Session.Value.Run(new Scenario { ExactFlags = 0x81 });
        Assert.Contains(risen.States.Single(s => s.Key == StateCatalog.PlaceFlags).Readers,
            r => r.Detail.Contains("0x41", StringComparison.Ordinal) && r.Verdict == "always true");
    }

    [Fact]
    public void ARuleWriterOnlyUnreachedCardsCallDoesNotCount()
    {
        // T2: CityPolitics.ConflictOutcome is reached only from the rebel cards, which nothing traced reaches
        var map = Session.Value.Run(Scenario.None);
        var flags = map.States.Single(s => s.Key == StateCatalog.PlaceFlags);
        Assert.All(flags.Writers.Where(w => w.Where.EndsWith("ConflictOutcome", StringComparison.Ordinal)), w => Assert.False(w.Live));
        Assert.DoesNotContain("0x80", flags.Values);
        // the dragon's village stays: StartDragon is also called by the monthly update
        Assert.Contains("0x20", flags.Values);
    }

    [Fact]
    public void ACardsHelperReturningABlockIsResolved()
    {
        // T3: ArrivalByBoat's block comes from LookAtThePort: 1 under flag 1, 2 under flag 2 only, 0 otherwise
        var boat = Session.Value.Run(Scenario.None).Cards.Single(c => c.Number == 0x5A);
        var menu = boat.Texts.Where(t => t.Via == "menu").ToList();
        Assert.Contains(menu, t => t.Block == 1 && t.Verdict == Verdicts.ModeOnly);
        Assert.Contains(menu, t => t.Block == 2 && t.Verdict == Verdicts.Impossible);
        Assert.Contains(menu, t => t.Block == 0 && t.Verdict == Verdicts.Possible);
    }

    [Fact]
    public void AMenuLineSetFromALocalKeepsItsConditions()
    {
        // the clothmakers' night line 1 (wake the leader) is hidden without the politics quest: its way to 0x74 is impossible
        var map = Session.Value.Run(Scenario.None);
        var night = map.Cards.Single(c => c.Number == 0x26);
        Assert.All(night.Exits.Where(e => e.Target == 0x74), e => Assert.Equal(Verdicts.Impossible, e.Verdict));
        // with the season started, it opens
        var season = Session.Value.Run(new Scenario { PoliticsSeason = true });
        Assert.Contains(season.Cards.Single(c => c.Number == 0x26).Exits, e => e.Target == 0x74 && e.Verdict == Verdicts.Possible);
    }

    [Fact]
    public void AMenuLineEnabledInsideATestCarriesTheTest()
    {
        // the faction leaders' homes enable lines 0 and 1 only inside `if (QuestAt(2, here))`: a new menu resets them hidden
        //   (the card copies every line from the global option flags), so without the politics quest they cannot be chosen
        var map = Session.Value.Run(Scenario.None);
        var homes = map.Cards.Single(c => c.Number == 0x7C);
        Assert.All(homes.Exits.Where(e => e.MenuLine is 0 or 1), e => Assert.Equal(Verdicts.Impossible, e.Verdict));
        Assert.Contains(homes.Exits, e => e.MenuLine is 0 or 1);
        // lines 8 and 9, enabled before the test, stay open
        Assert.Contains(homes.Exits, e => e.MenuLine is 8 or 9 && e.Verdict == Verdicts.Possible);
        var season = Session.Value.Run(new Scenario { PoliticsSeason = true });
        Assert.Contains(season.Cards.Single(c => c.Number == 0x7C).Exits, e => e.MenuLine is 0 or 1 && e.Verdict != Verdicts.Impossible);
    }
}
