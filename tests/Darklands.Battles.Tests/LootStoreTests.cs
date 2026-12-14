using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>The loot file (R014 19CD 3204/3258/33C0): blocks appended, taken out with the later offsets moving down, equal items merged.</summary>
public sealed class LootStoreTests
{
    private static ItemStack I(int code, int quality, int count) => new(code, 1, quality, count, 1);

    [Fact]
    public void TakingABlockMovesTheLaterOffsetsAndMarksItsPiles()
    {
        var store = new LootStore();
        var a = store.Append([I(1, 20, 1), I(2, 30, 1)], 2);
        var b = store.Append([I(3, 25, 1)], 1);
        var pa = new LootPile { Level = 0, Offset = a, Count = 2 };
        var pb = new LootPile { Level = 0, Offset = b, Count = 1 };
        store.Piles.AddRange([pa, pb]);
        store.ChestOffsets[0] = b;
        Assert.Equal(0, a);
        Assert.Equal(12, b);
        var work = new List<ItemStack>();
        store.Take(work, 0, [2], [a], 1);
        Assert.Equal(2, work.Count);
        Assert.Equal(-1, pa.Offset);
        Assert.Equal(0, pb.Offset);
        Assert.Equal(0, store.ChestOffsets[0]);
        Assert.Single(store.Records);
    }

    [Fact]
    public void EqualItemsMergeAndTheCountIsAByte()
    {
        var work = new List<ItemStack> { I(5, 30, 200) };
        LootStore.Merge(work, [I(5, 30, 100), I(5, 31, 1), I(6, 30, 2)], 3);
        Assert.Equal(3, work.Count);
        Assert.Equal((200 + 100) & 0xFF, work[0].Count);
    }

    /// <summary>
    /// Battle Q4 (B-e080d4), the data-safety fix: 200 and 100 equal arrows keep all 300, as 255 and a further entry of 45; a later
    /// 100 fills that entry before another is made; other items merge as before. Each record adds at most one entry.
    /// </summary>
    [Fact]
    public void WithTheFixTheCountsPast255BecomeAFurtherEntry()
    {
        var work = new List<ItemStack> { I(5, 30, 200) };
        LootStore.Merge(work, [I(5, 30, 100), I(5, 31, 1), I(6, 30, 2)], 3, splitPast255: true);
        Assert.Equal([255, 45, 1, 2], work.Select(e => e.Count));
        Assert.Equal([5, 5, 5, 6], work.Select(e => e.Code));
        LootStore.Merge(work, [I(5, 30, 250), I(6, 30, 3)], 2, splitPast255: true);
        Assert.Equal([255, 255, 1, 5, 40], work.Select(e => e.Count));
        Assert.Equal(200 + 100 + 250, work.Where(e => e.Code == 5 && e.Quality == 30).Sum(e => e.Count));
    }

    /// <summary>The fix reaches the loot taken from the file too: two piles of 200 arrows taken together give 255 and 145.</summary>
    [Fact]
    public void TakingPilesWithTheFixKeepsEveryArrow()
    {
        var store = new LootStore();
        var a = store.Append([I(5, 30, 200)], 1);
        var b = store.Append([I(5, 30, 200)], 1);
        var work = new List<ItemStack>();
        store.Take(work, 0, [1, 1], [a, b], 2, splitPast255: true);
        Assert.Equal([255, 145], work.Select(e => e.Count));
    }
}
