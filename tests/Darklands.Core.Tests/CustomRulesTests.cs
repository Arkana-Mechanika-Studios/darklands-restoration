using Darklands.Core.Rules;

namespace Darklands.Core.Tests;

/// <summary>
/// Switches set by hand (developer mode's <c>rule</c>, loader question 7): only a gameplay switch can be, the game then plays as
/// Custom on its preset, and a change of preset keeps them set by hand.
/// </summary>
public sealed class CustomRulesTests
{
    private static string FirstOf(string ruleClass) => RuleTable.Flags.First(r => r.Class == ruleClass).Id;

    [Fact]
    public void AGameplaySwitchSetByHandMakesTheGameCustom()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.False(rules.IsCustom);
        Assert.Equal("Fixed", rules.Title);
        var id = FirstOf("gameplay");
        var was = rules.IsOn(id);
        Assert.Null(rules.SetByHand(id, !was));
        Assert.Equal(!was, rules.IsOn(id));
        Assert.True(rules.IsCustom);
        Assert.Equal([id], rules.SetByHandIds);
        Assert.Equal(RulePreset.Fixed, rules.Preset);
        Assert.Equal("Custom (Fixed, 1 switch set by hand)", rules.Title);
    }

    [Theory]
    [InlineData("data-safety")]
    [InlineData("visual")]
    public void TheDataSafetyAndDrawingFixesCannotBeSetByHand(string ruleClass)
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        var id = FirstOf(ruleClass);
        var why = rules.SetByHand(id, false);
        Assert.Contains("only gameplay switches", why, StringComparison.Ordinal);
        Assert.True(rules.IsOn(id));
        Assert.False(rules.IsCustom);
    }

    [Fact]
    public void AnUnknownSwitchIsRefused()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.Contains("no switch has the id", rules.SetByHand("no-such-switch", true), StringComparison.Ordinal);
        Assert.False(rules.IsCustom);
    }

    [Fact]
    public void AnotherPresetKeepsTheSwitchesSetByHand()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Original);
        var id = FirstOf("gameplay");
        Assert.Null(rules.SetByHand(id, true));
        var restored = RulesConversion.Target(rules, RulePreset.Restored);
        Assert.Equal(RulePreset.Restored, restored.Preset);
        Assert.True(restored.IsOn(id));
        Assert.Equal([id], restored.SetByHandIds);
        // and back: a switch set off by hand on Restored stays off on Original, still set by hand
        var offOnRestored = OriginalBehaviour.Of(RulePreset.Restored);
        Assert.Null(offOnRestored.SetByHand(id, false));
        var original = RulesConversion.Target(offOnRestored, RulePreset.Original);
        Assert.False(original.IsOn(id));
        Assert.True(original.IsCustom);
    }
}
