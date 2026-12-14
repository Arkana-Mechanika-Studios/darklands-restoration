using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Core.Tests;

/// <summary>
/// The rules of a mod's new potion (release 1.3 step R5c; design note "R5c decisions"): item 200, on a game potion, its base, with three
/// formulae numbered after the game's 66. Drunk, it does what its base does, draw for draw; brewed, its formula makes it; a member knows
/// it in a set of its own, never in the record's 22 bytes. Without a mod nothing changes: every item is its own origin and formula f makes
/// potion 95 + f / 3.
/// </summary>
public sealed class NewPotionRulesTests
{
    private const int NewPotion = 200, FirstNewFormula = Character.FormulaCount;
    private const int Transformation = 0x6E, Ironarm = 0x71;

    /// <summary>The test data with one new potion, item 200 (a copy of its base's record), whose formulae are 66 to 68.</summary>
    private sealed class WithANewPotion(IGameData inner, int basePotion) : IGameData
    {
        public IReadOnlyList<ItemDefinition> ItemDefinitions { get; } =
            [.. inner.ItemDefinitions, inner.ItemDefinitions[basePotion] with { Code = NewPotion }];

        public CityRecord LoadCity(int city) => inner.LoadCity(city);

        public int PotionOrigin(int code) => code == NewPotion ? basePotion : code;

        public int FormulaPotion(int formula) => formula >= FirstNewFormula ? NewPotion : Potions.FirstPotion + formula / 3;
    }

    // the Quick Start's game with the drunk potions drinkable (flag 0x800), the first member's pack empty, and a new potion on `basePotion`
    private static GameState Game(int basePotion, bool withMod = true)
    {
        var s = TestGame.Create();
        var data = (TestData)s.Data;
        for (var code = 0x69; code <= 0x74; code++)
        {
            data.Items[code] = data.Items[code] with { Flags = 0x800 };
        }
        s.Party.Slots[0].Pack.Clear();
        if (withMod)
        {
            s.Data = new WithANewPotion(data, basePotion);
        }
        return s;
    }

    private static int Give(GameState s, int code, int quality)
    {
        var d = s.Item(code);
        Inventory.AddStack(s, 0, new ItemStack(code, (byte)d.Type, (byte)quality, 1, (byte)d.Weight));
        return s.Party.Slots[0].Pack.Stacks - 1;
    }

    [Fact]
    public void WithoutAModEveryItemIsItsOwnOriginAndFormulaFMakesPotion95PlusFOver3()
    {
        var data = TestGame.Create().Data;
        Assert.All(Enumerable.Range(0, 200), code => Assert.Equal(code, data.PotionOrigin(code)));
        Assert.All(Enumerable.Range(0, 66), f => Assert.Equal(Potions.FirstPotion + f / 3, data.FormulaPotion(f)));
    }

    [Fact]
    public void ANewPotionDrinksAsItsBaseDrawForDraw()
    {
        // Ironarm draws its boost, then the boost event draws its hours: the new potion draws the same, in the same order
        var mod = Game(Ironarm);
        var game = Game(Ironarm, withMod: false);
        PotionEffects.DrinkFromPack(mod, 0, Give(mod, NewPotion, 25));
        PotionEffects.DrinkFromPack(game, 0, Give(game, Ironarm, 25));
        var events = mod.Events.All().Select(e => (e.Event.Kind, e.Event.Type, e.Event.Value)).ToList();
        Assert.NotEmpty(events);
        Assert.Equal(game.Events.All().Select(e => (e.Event.Kind, e.Event.Type, e.Event.Value)), events);
        Assert.Equal(((Randomness.MscRandom)game.Random).State, ((Randomness.MscRandom)mod.Random).State);
        Assert.DoesNotContain(mod.Party.Slots[0].Pack, st => st.Code == NewPotion);

        // Transformation adds a florin
        var florin = Game(Transformation);
        florin.Party.Purse = Money.From(2, 3, 4);
        PotionEffects.DrinkFromPack(florin, 0, Give(florin, NewPotion, 25));
        Assert.Equal(Money.From(3, 3, 4), florin.Party.Purse);
    }

    [Fact]
    public void AMemberKnowsANewFormulaApartFromTheRecordsBytes()
    {
        var s = Game(Transformation);
        var m = s.Party.Slots[0];
        var bytes = m.Formulas.Bytes.ToArray();
        Assert.False(m.KnowsFormula(FirstNewFormula + 1));
        m.LearnFormula(FirstNewFormula + 1);
        Assert.True(m.KnowsFormula(FirstNewFormula + 1));
        Assert.False(m.KnowsFormula(FirstNewFormula));
        Assert.Equal(bytes, m.Formulas.Bytes);
        // a game formula still goes to the bytes
        m.LearnFormula(4);
        Assert.Contains(4, m.Formulas);
        Assert.Equal([FirstNewFormula + 1], m.NewFormulas);
        // a copy of the member (the roster's) knows it too, and a record's tail brings its own
        var copy = m.Copy();
        Assert.Equal([FirstNewFormula + 1], copy.NewFormulas);
        var other = new Character();
        other.KeepRecordTail(m);
        Assert.Equal([FirstNewFormula + 1], other.NewFormulas);
    }

    [Fact]
    public void KnowingOnlyANewFormulaCountsAsKnowingAlchemy()
    {
        var s = Game(Transformation);
        var camp = new CampStay(s, CampPlace.Wilderness);
        var m = s.Party.Slots[0];
        Array.Clear(m.Formulas.Bytes);
        Assert.False(camp.CanDoAlchemy(0));
        m.LearnFormula(FirstNewFormula);
        Assert.True(camp.CanDoAlchemy(0));
    }

    // the game's 66 formulae (one ingredient each), then the new potion's three
    private static List<Formula> Formulae() =>
        [.. Enumerable.Range(0, FirstNewFormula + 3).Select(f => new Formula(f, $"f{f}", $"f{f}", "", 10, 0, [new Ingredient(1, BrewingBench.FirstIngredient)]))];

    [Fact]
    public void TheBenchListsTheNewFormulaeAfterTheGames()
    {
        var s = Game(Transformation);
        var m = s.Party.Slots[0];
        Array.Clear(m.Formulas.Bytes);
        m.LearnFormula(FirstNewFormula + 2);
        m.LearnFormula(5);
        var bench = new BrewingBench(s, Formulae(), 0);
        Assert.Equal([5, FirstNewFormula + 2], bench.Batches.Select(b => b.Formula.Index));
    }

    [Fact]
    public void ABrewOfANewFormulaMakesTheNewPotionAtItsGrade()
    {
        var s = Game(Transformation);
        var i = s.Events.Create(0, 5, 3, EventKinds.Brew, FirstNewFormula + 1, 100, (int)ExpiryHandler.AlchemyResult, 0, 1, 0);
        EventExpiry.AlchemyResult(s, s.Events[i]!);
        var brewed = Assert.Single(s.Party.Slots[0].Pack, st => st.Code == NewPotion);
        Assert.Equal((10 + s.Item(NewPotion).Quality, 3), (brewed.Quality, brewed.Count));
    }

    /// <summary>
    /// A camp change calls off a member's brews; in the original rules the search starts at the slot numbered as many as the game's
    /// formulae (its bug): a mod's new formulae do not move it.
    /// </summary>
    [Fact]
    public void CallingOffABrewStillStartsAtTheGames66()
    {
        foreach (var count in new[] { FirstNewFormula, FirstNewFormula + 3 })
        {
            var s = Game(Transformation);
            s.Behaviour.FixCallOffScansEveryEvent = false;
            s.Events.Put(FirstNewFormula + 1, new TimedEvent { Kind = EventKinds.Brew, Type = 2, Owner = 0, Extra = 1 });
            s.Events.Put(FirstNewFormula - 1, new TimedEvent { Kind = EventKinds.Brew, Type = 3, Owner = 0, Extra = 1 });
            Brewing.CallOff(s, Formulae().Take(count).ToList(), 0);
            Assert.Null(s.Events[FirstNewFormula + 1]);
            Assert.NotNull(s.Events[FirstNewFormula - 1]);
        }
    }
}
