using Darklands.Core;

namespace Darklands.Persistence.Tests;

/// <summary>
/// A Custom game (loader question 7): switches set by hand (developer mode's <c>rule</c>) are recorded after the rules record's check
/// byte as a list of their own ("H", n, the bits, a check byte), so the game loads again as Custom, while a reader of 1.2, which
/// stops at the first check byte, reads the same record as before: the preset and every switch as played.
/// </summary>
public sealed class CustomRulesRecordTests
{
    // the record's place in the file (RulesRecord's layout, pinned here on purpose)
    private const int At = 0xAF;
    private static readonly int CheckAt = At + 5 + (RuleTable.BitCount + 7) / 8;
    private static readonly int ByHandAt = CheckAt + 1;
    private static readonly int ByHandCheckAt = ByHandAt + 2 + (RuleTable.BitCount + 7) / 8;

    // two gameplay switches: one set on against Fixed, one set to what Fixed already has
    private static readonly string[] Gameplay = [.. RuleTable.Flags.Where(r => r.Class == "gameplay").Select(r => r.Id).Take(2)];

    private static OriginalBehaviour Custom()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.Null(rules.SetByHand(Gameplay[0], !rules.IsOn(Gameplay[0])));
        Assert.Null(rules.SetByHand(Gameplay[1], rules.IsOn(Gameplay[1])));
        return rules;
    }

    private static (SaveFolder Folder, string Name, byte[] Sav) Saved(OriginalBehaviour rules)
    {
        var folder = new SaveFolder(TempCopies.Create("darklands-custom-")) { RecordRules = true };
        var state = OriginalSaveTests.SampleGame();
        state.Behaviour = rules;
        var name = folder.Save(state, "custom", true, true);
        var path = Directory.GetFiles(folder.Path).Single(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
        return (folder, name, File.ReadAllBytes(path));
    }

    private static SavedRules Load(SaveFolder folder, string name) => folder.Load(name, new OriginalSaveTests.FakeCities()).Rules;

    [Fact]
    public void ACustomGameComesBackCustomWithItsSwitchesSetByHand()
    {
        var rules = Custom();
        var (folder, name, _) = Saved(rules);
        var loaded = Load(folder, name);
        Assert.Empty(loaded.Problems);
        Assert.Equal(RulePreset.Fixed, loaded.Rules!.Preset);
        Assert.True(loaded.Rules.SameFlags(rules));
        Assert.True(loaded.Rules.IsCustom);
        Assert.Equal(Gameplay.Order(StringComparer.Ordinal), loaded.Rules.SetByHandIds.Order(StringComparer.Ordinal));
        Assert.Equal("Custom (Fixed, 2 switches set by hand)", loaded.Rules.Title);
    }

    [Fact]
    public void TheListComesAfterTheCheckByteAndTheRecordBeforeItIsUnchanged()
    {
        var custom = Custom();
        var (_, _, sav) = Saved(custom);
        // the same switches without the marks set by hand: a 1.2 reader sees exactly this record
        var plain = OriginalBehaviour.Of(RulePreset.Fixed);
        plain.Set(Gameplay[0], custom.IsOn(Gameplay[0]));
        var (_, _, plainSav) = Saved(plain);
        Assert.Equal(plainSav[At..(CheckAt + 1)], sav[At..(CheckAt + 1)]);
        Assert.All(plainSav[(CheckAt + 1)..0xEF], b => Assert.Equal(0, b));
        // "H", n, the bits of the two switches, its own check byte, then zeros
        Assert.Equal((byte)'H', sav[ByHandAt]);
        Assert.Equal((byte)RuleTable.BitCount, sav[ByHandAt + 1]);
        foreach (var rule in RuleTable.Flags)
        {
            var marked = (sav[ByHandAt + 2 + rule.Bit / 8] & (1 << (rule.Bit % 8))) != 0;
            Assert.True(marked == Gameplay.Contains(rule.Id), rule.Id);
        }
        Assert.Equal((byte)sav[ByHandAt..ByHandCheckAt].Sum(b => b), sav[ByHandCheckAt]);
        Assert.All(sav[(ByHandCheckAt + 1)..0xEF], b => Assert.Equal(0, b));
        // the whole record still fits the 64 bytes it has
        Assert.True(ByHandCheckAt < At + 64);
    }

    [Fact]
    public void ADamagedListLeavesTheSwitchesAsRecordedAndSaysSo()
    {
        var rules = Custom();
        var (folder, name, sav) = Saved(rules);
        sav[ByHandAt + 2] ^= 0x01;
        var path = Directory.GetFiles(folder.Path).Single(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase));
        File.WriteAllBytes(path, sav);
        var loaded = Load(folder, name);
        Assert.Null(loaded.Unreadable);
        Assert.True(loaded.Rules!.SameFlags(rules));
        Assert.False(loaded.Rules.IsCustom);
        Assert.Contains(loaded.Problems, p => p.Contains("set by hand", StringComparison.Ordinal));
    }

    [Fact]
    public void AGameWithoutSwitchesSetByHandWritesNoList()
    {
        var (folder, name, sav) = Saved(OriginalBehaviour.Of(RulePreset.Restored));
        Assert.All(sav[(CheckAt + 1)..0xEF], b => Assert.Equal(0, b));
        Assert.False(Load(folder, name).Rules!.IsCustom);
    }
}
