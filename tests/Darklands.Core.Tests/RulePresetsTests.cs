namespace Darklands.Core.Tests;

/// <summary>The rules presets' names, the sets they make, and the preset a new game plays with.</summary>
public sealed class RulePresetsTests
{
    [Fact]
    public void NamesReadBackInAnyCase()
    {
        foreach (var preset in Enum.GetValues<RulePreset>())
        {
            Assert.Equal(preset, RulePresets.Parse(RulePresets.Name(preset)));
            Assert.Equal(preset, RulePresets.Parse(RulePresets.Title(preset).ToUpperInvariant()));
        }
        Assert.Null(RulePresets.Parse("classic"));
        Assert.Null(RulePresets.Parse(null));
        // the players choose between three (Restored since 1.2); Faithful is the oracles' set, never offered
        Assert.Equal([RulePreset.Original, RulePreset.Fixed, RulePreset.Restored], RulePresets.Offered);
    }

    [Fact]
    public void ASetRemembersItsPresetAndWhatDiffersFromIt()
    {
        Assert.Equal(RulePreset.Faithful, OriginalBehaviour.Faithful.Preset);
        Assert.Equal(RulePreset.Original, OriginalBehaviour.DataSafe.Preset);
        var fixedSet = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.Equal(RulePreset.Fixed, fixedSet.Preset);
        Assert.Empty(fixedSet.Differences());
        var gameplay = RuleTable.Flags.First(r => r.Class == "gameplay").Id;
        fixedSet.Set(gameplay, false);
        Assert.Equal([(gameplay, false)], fixedSet.Differences());
        Assert.False(fixedSet.SameFlags(OriginalBehaviour.Of(RulePreset.Fixed)));
        // Restored is Fixed and the restoration flags (class restoration) it turns on, no more (the held-out ones are on nowhere)
        var restored = OriginalBehaviour.Of(RulePreset.Restored);
        Assert.False(OriginalBehaviour.Of(RulePreset.Fixed).SameFlags(restored));
        Assert.Equal(RuleTable.Flags.Where(r => r.Class == "restoration" && r.Restored).Select(r => r.Id), restored.On.Except(OriginalBehaviour.Of(RulePreset.Fixed).On));
        Assert.Empty(OriginalBehaviour.Of(RulePreset.Fixed).On.Except(restored.On));
    }

    /// <summary>Since rules set A3 Fixed plays as itself and is the preset of new games by default.</summary>
    [Fact]
    public void FixedPlaysAsItselfAndIsTheDefault()
    {
        Assert.True(RulePresets.FixedPlayable);
        Assert.Equal(RulePreset.Fixed, RulePresets.Default);
        Assert.Equal(RulePreset.Fixed, RulePresets.ForNewGames(RulePreset.Fixed));
        Assert.Equal(RulePreset.Original, RulePresets.ForNewGames(RulePreset.Original));
        Assert.Equal(RulePreset.Faithful, RulePresets.ForNewGames(RulePreset.Faithful));
        Assert.Equal(RulePreset.Restored, RulePresets.ForNewGames(RulePreset.Restored));
        // every gameplay fix is on in a new game by default, none in Original
        var newGame = OriginalBehaviour.Of(RulePresets.Default);
        Assert.All(RuleTable.Flags.Where(r => r.Class == "gameplay"), r => Assert.True(newGame.IsOn(r.Id) && !OriginalBehaviour.Original.IsOn(r.Id), r.Id));
    }

    /// <summary>
    /// Restored, offered since 1.2, plays as itself: a new game chosen Restored has every restoration flag of the Restored rules on, all
    /// together, and every flag Fixed has; Fixed, Original and the faithful set have no restoration flag on. The Hussite band on the road
    /// (R-13ad91) is held out of every preset for 1.2 by the user's decision of 2026-11-29.
    /// </summary>
    [Fact]
    public void RestoredTurnsOnEveryRestorationAndTheOthersNone()
    {
        var restorations = RuleTable.Flags.Where(r => r.Class == "restoration").Select(r => r.Id).ToList();
        var heldOut = RuleTable.Flags.Where(r => r.Class == "restoration" && !r.Restored).Select(r => r.Id).ToList();
        Assert.Equal(["restore.travel.hussite-road-encounter"], heldOut);
        // the four of 1.2, and the saint's-day refund of 1.3 (R-3d8065)
        Assert.Equal(5, restorations.Count - heldOut.Count);
        var restored = OriginalBehaviour.Of(RulePresets.ForNewGames(RulePreset.Restored));
        Assert.Equal(RulePreset.Restored, restored.Preset);
        Assert.All(restorations, id => Assert.Equal(!heldOut.Contains(id), restored.IsOn(id)));
        Assert.False(restored.RestoreHussiteRoadEncounter);
        foreach (var other in new[] { OriginalBehaviour.Of(RulePreset.Fixed), OriginalBehaviour.Original, OriginalBehaviour.Faithful })
        {
            Assert.All(restorations, id => Assert.False(other.IsOn(id), $"{id} in {other.Preset}"));
        }
        Assert.Empty(OriginalBehaviour.Of(RulePreset.Fixed).On.Except(restored.On));
    }
}
