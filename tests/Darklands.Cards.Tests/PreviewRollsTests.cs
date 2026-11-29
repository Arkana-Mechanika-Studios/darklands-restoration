using Darklands.Cards;

namespace Darklands.Cards.Tests;

/// <summary>A preview's forced rolls (CardContext.Rolls, the Workshop's "Play this branch"): the draw is made, the card sees the forced value.</summary>
public sealed class PreviewRollsTests
{
    [Fact]
    public void ACardSeesTheForcedRollAndTheGeneratorStaysInStep()
    {
        if (!CardHarness.Available) { return; }
        var plain = CardHarness.NewGame(seed: 7);
        var forced = CardHarness.NewGame(seed: 7);
        var seen = new List<(int Below, int Drawn)>();
        var a = new CardContext(plain, CardHarness.World!, new ScriptedScreen(-1));
        var b = new CardContext(forced, CardHarness.World!, new ScriptedScreen(-1)) { Rolls = (below, drawn) => { seen.Add((below, drawn)); return 0; } };
        var drawn = a.Random(100);
        Assert.Equal(0, b.Random(100));
        Assert.Equal([(100, drawn)], seen);
        // the same draws after it: forcing does not shift the generator
        Assert.Equal(a.Random(1000), forced.Random.Below(1000));
        Assert.True(b.Succeeds(0));
    }

    [Fact]
    public void WithoutAPreviewTheRollIsTheDraw()
    {
        if (!CardHarness.Available) { return; }
        var one = CardHarness.NewGame(seed: 3);
        var two = CardHarness.NewGame(seed: 3);
        var c = new CardContext(one, CardHarness.World!, new ScriptedScreen(-1));
        Assert.Null(c.Rolls);
        Assert.Equal(c.Random(50), two.Random.Below(50));
    }
}
