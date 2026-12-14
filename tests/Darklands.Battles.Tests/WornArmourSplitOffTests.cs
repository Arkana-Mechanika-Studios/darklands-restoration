using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>
/// Battle Q5 (B-8e79e5, B-fd2f1c), the data-safety fix FixWornArmourSplitOff: a member wears one of three identical pieces of armour
/// (a stack of 3). Faithful: wear lowers the whole stack and a worn-through piece throws all three away. Fixed: the worn piece is
/// split off first, so the two spares keep their quality and only the worn piece goes; with the pack full the spares are put down
/// in a pile at the member's feet, which the loot after the fight offers.
/// </summary>
public sealed class WornArmourSplitOffTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int Member = 0;
    private const int Kind = 7, Quality = 30;

    // the battle with member 0 wearing one of a stack of 3 (and, when full, 63 other stacks in the pack)
    private static TacticalBattle Wearing(OriginalBehaviour behaviour, bool fullPack)
    {
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x7C, 3434, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var c = t.Battle[Member];
        c.Items.Clear();
        c.Items.Add(new ItemStack(40, Kind, Quality, 3, 10));
        for (var k = 1; fullPack && k < Pack.Size; k++)
        {
            c.Items.Add(new ItemStack(1, 100 + k, 20, 1, 1));
        }
        c.ArmourType[0] = Kind;
        c.ArmourQuality[0] = Quality;
        return t;
    }

    // what the effects do to the worn piece (R019+0x0968 then, when worn through, R019+0x0914)
    private static void Wear(TacticalBattle t, int amount)
    {
        var c = t.Battle[Member];
        typeof(EffectField).GetMethod("WearItem", Any)!.Invoke(t.Effects, [Member, c.ArmourType[0], (byte)c.ArmourQuality[0], amount]);
        c.ArmourQuality[0] = (sbyte)(c.ArmourQuality[0] - amount);
        typeof(EffectField).GetMethod("DropWornOut", Any)!.Invoke(t.Effects, [Member]);
    }

    private static List<ItemStack> Armour(TacticalBattle t) => [.. t.Battle[Member].Items.Where(s => s.Type == Kind)];

    [Fact]
    public void FaithfulWearsAndThrowsAwayTheWholeStack()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var t = Wearing(OriginalBehaviour.Faithful, fullPack: false);
        Wear(t, 10);
        Assert.Equal([(3, 20)], Armour(t).Select(s => (s.Count, s.Quality)));
        Wear(t, 20);
        Assert.Empty(Armour(t));
    }

    [Fact]
    public void FixedSplitsTheWornPieceOffAndKeepsTheSpares()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var t = Wearing(OriginalBehaviour.DataSafe, fullPack: false);
        Wear(t, 10);
        Assert.Equal([(1, 20), (2, Quality)], Armour(t).Select(s => (s.Count, s.Quality)));
        Wear(t, 20);
        Assert.Equal([(2, Quality)], Armour(t).Select(s => (s.Count, s.Quality)));
        Assert.Equal(-1, t.Battle[Member].ArmourType[0]);
    }

    [Fact]
    public void WithAFullPackTheSparesArePutDownAndOfferedInTheLoot()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var t = Wearing(OriginalBehaviour.DataSafe, fullPack: true);
        var piles = t.LootPiles.Count;
        Wear(t, 10);
        Assert.Equal([(1, 20)], Armour(t).Select(s => (s.Count, s.Quality)));
        Assert.Equal(piles + 1, t.LootPiles.Count);
        var pile = t.LootPiles[^1];
        Assert.Equal(t.Battle[Member].Position, pile.Position);
        Assert.True(pile.Visible);
        t.LootAfterFight();
        var offered = (List<ItemStack>)typeof(TacticalBattle).GetField("_lootList", Any)!.GetValue(t)!;
        Assert.Contains(offered, s => s.Type == Kind && s.Quality == Quality && s.Count == 2);
    }
}
