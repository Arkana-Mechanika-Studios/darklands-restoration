using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Core.Tests;

/// <summary>
/// The rules of a mod's new saint (release 1.3 step R5b; design note "R5b decisions"): a saint numbered after the game's 136, on a
/// game saint, its base. A prayer to it does what a prayer to the base does, draw for draw; the conditions the game ties to a saint's
/// number are its base's (saint 2: only with an able woman); its own numbers make the chance. Without a mod nothing changes: the count
/// is 136 and every saint is its own origin.
/// </summary>
public sealed class NewSaintRulesTests
{
    private const int NewSaint = SaintTable.Count;
    private const int Adrian = 0, Agnes = 2;

    /// <summary>The test data with one new saint, number 136, on <paramref name="baseSaint"/>, with numbers of its own.</summary>
    private sealed class WithANewSaint(IGameData inner, int baseSaint, SaintInfo info) : IGameData
    {
        public IReadOnlyList<Items.ItemDefinition> ItemDefinitions => inner.ItemDefinitions;

        public CityRecord LoadCity(int city) => inner.LoadCity(city);

        public SaintInfo Saint(int saint) => saint == NewSaint ? info : SaintTable.Of(saint);

        public int SaintCount => SaintTable.Count + 1;

        public int SaintOrigin(int saint) => saint == NewSaint ? baseSaint : saint;
    }

    private static GameState Game(int baseSaint, SaintInfo info)
    {
        var s = TestGame.Create();
        s.Data = new WithANewSaint(s.Data, baseSaint, info);
        return s;
    }

    [Fact]
    public void WithoutAModThereAre136SaintsEachItsOwnOrigin()
    {
        var data = TestGame.Create().Data;
        Assert.Equal(136, data.SaintCount);
        Assert.All(Enumerable.Range(0, 136), i => Assert.Equal(i, data.SaintOrigin(i)));
    }

    [Fact]
    public void APrayerToANewSaintHelpsAsItsBaseDrawForDraw()
    {
        var mod = Game(Adrian, SaintTable.Of(Adrian) with { FeastDay = 200 });
        var game = TestGame.Create();
        SaintBook.Help(mod, 0, NewSaint);
        SaintBook.Help(game, 0, Adrian);
        var events = mod.Events.All().Select(e => (e.Event.Kind, e.Event.Type, e.Event.Value)).ToList();
        Assert.NotEmpty(events);
        Assert.Equal(game.Events.All().Select(e => (e.Event.Kind, e.Event.Type, e.Event.Value)), events);
        Assert.Equal(((Randomness.MscRandom)game.Random).State, ((Randomness.MscRandom)mod.Random).State);
    }

    [Fact]
    public void ANewSaintOnSaint2KeepsItsCondition()
    {
        var s = Game(Agnes, SaintTable.Of(Agnes) with { MinVirtue = 0, BaseChance = 50 });
        Assert.True(Saints.Chance(s, 1, NewSaint, 50) > 0);
        s.Party.Slots[0].Status = CharacterStatus.Unconscious;   // the party's one woman
        Assert.Equal(0, Saints.Chance(s, 1, NewSaint, 50));
    }

    [Fact]
    public void ANewSaintsChanceIsMadeOfItsOwnNumbers()
    {
        var own = SaintTable.Of(Adrian) with { MinVirtue = 0, MinFavor = 5, MaxFavor = 20, BaseChance = 30 };
        var s = Game(Adrian, own);
        var virtue = s.Party.Slot(0)[Skill.Virtue];
        Assert.Equal(Saints.ChanceOf(own, virtue, 10), Saints.Chance(s, 0, NewSaint, 10));
        // the prayer screen lists it: its number is within the layer's count
        Assert.True(new SaintPrayer(s, 0, NewSaint, PrayerMode.ForMember).Listed);
        Assert.False(new SaintPrayer(TestGame.Create(), 0, NewSaint, PrayerMode.ForMember).Listed);
    }

    [Fact]
    public void AMemberLearnsAndKnowsANewSaint()
    {
        var s = Game(Adrian, SaintTable.Of(Adrian));
        Assert.False(Saints.Knows(s, 0, NewSaint));
        Saints.Learn(s, 0, NewSaint);
        Assert.True(Saints.Knows(s, 0, NewSaint));
        Assert.Contains(NewSaint, s.Party.Slot(0).Saints);
        // the next member's bytes are not touched
        Assert.DoesNotContain(NewSaint, s.Party.Slot(1).Saints);
    }
}
