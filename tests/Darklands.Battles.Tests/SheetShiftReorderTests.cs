using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Platform;
using static Darklands.Battles.Tests.SheetScript;

namespace Darklands.Battles.Tests;

/// <summary>
/// The character sheet's Pack with the Comfort interface: Shift+↑ / Shift+↓ move the lit stack one line up or down, and the
/// highlight follows it (senner007's proposal, GitHub issue 18). With Classic, in every preset, Shift with an arrow is the plain
/// arrow, as in the original: the highlight moves and the list stays as it is.
/// </summary>
public sealed class SheetShiftReorderTests
{
    private const int D = 0x2064;

    /// <summary>The cursor walked to the Pack box (Down: box 0, 3, 6, 9) and the Pack opened, its first line lit.</summary>
    private static readonly Step[] OpenThePack = [Key(Keys.Down), Key(Keys.Down), Key(Keys.Down), Key(Keys.Enter)];

    private static OriginalBehaviour Rules(string preset) =>
        preset == "faithful" ? OriginalBehaviour.Faithful : OriginalBehaviour.Of(Enum.Parse<RulePreset>(preset, ignoreCase: true));

    /// <summary>The pack's item codes in their order.</summary>
    private static int[] Codes(GameState s)
    {
        var pack = s.Party.Slot(0).Pack;
        return [.. Enumerable.Range(0, pack.Count).Select(i => pack[i].Code)];
    }

    /// <summary>How many items of each code the member carries.</summary>
    private static Dictionary<int, int> Counts(GameState s)
    {
        var pack = s.Party.Slot(0).Pack;
        return Enumerable.Range(0, pack.Count).GroupBy(i => pack[i].Code).ToDictionary(g => g.Key, g => g.Sum(i => pack[i].Count));
    }

    /// <summary>
    /// A longer pack, so that the list scrolls: stacks of the third stack's item, one per quality from 1 up, added until it holds
    /// <paramref name="stacks"/>.
    /// </summary>
    private static void LongPack(GameState s, int stacks)
    {
        var pack = s.Party.Slot(0).Pack;
        var model = pack[2];
        for (var quality = 1; pack.Count < stacks; quality++)
        {
            pack[pack.Stacks] = model with { Quality = quality, Count = 1 };
            pack.Stacks++;
        }
    }

    /// <summary>
    /// Shows the sheet (a new game's member 0, <paramref name="setUp"/> run first), plays the steps and Esc; the pack's codes and
    /// counts before the sheet, and the game after. Null without the game's files.
    /// </summary>
    private static (int[] Codes, Dictionary<int, int> Counts, GameState After)? Run(string preset, bool comfort, Step[] steps,
        Action<GameState>? setUp = null)
    {
        GameState? state = null;
        (int[] Codes, Dictionary<int, int> Counts) before = ([], []);
        var kept = Visits(Rules(preset), s =>
        {
            setUp?.Invoke(s);
            (state, before) = (s, (Codes(s), Counts(s)));
        }, [comfort], [.. steps, Key(Keys.Escape)]);
        return kept is null ? null : (before.Codes, before.Counts, state!);
    }

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("original", false)]
    [InlineData("fixed", false)]
    [InlineData("restored", false)]
    [InlineData("faithful", true)]
    [InlineData("original", true)]
    [InlineData("fixed", true)]
    [InlineData("restored", true)]
    public void ShiftDownMovesTheLitStackWithComfortOnly(string preset, bool comfort)
    {
        // line 1 lit, Shift+↓, then D: with Comfort the stack moved to line 2 and D dropped one of it; with Classic the highlight
        // went to line 2, the list as it was, and D dropped one of the stack there
        if (Run(preset, comfort, [.. OpenThePack, Key(Keys.Down), Shift(true), Key(Keys.Down), Shift(false), Key(D)])
            is not var (codes, counts, after))
        {
            return;
        }
        Assert.NotEqual(codes[1], codes[2]);
        var (moved, other) = comfort ? (codes[1], codes[2]) : (codes[2], codes[1]);
        // the stack that was not dropped: on line 1 either way (Comfort: the one moved up; Classic: the one that was there)
        Assert.Equal(other, Codes(after)[1]);
        Assert.Equal(codes[0], Codes(after)[0]);
        Assert.Equal(counts[moved] - 1, Counts(after).GetValueOrDefault(moved));
        Assert.Equal(counts[other], Counts(after)[other]);
    }

    [Theory]
    [InlineData("faithful")]
    [InlineData("fixed")]
    public void ShiftUpAtTheTopAndShiftDownAtTheLastStackDoNothing(string preset)
    {
        // Comfort: the first line lit, Shift+↑; then the last stack lit (End), Shift+↓: the pack keeps its order
        if (Run(preset, true, [.. OpenThePack, Shift(true), Key(Keys.Up), Shift(false), Key(Keys.End), Shift(true), Key(Keys.Down),
                Shift(false)]) is not var (codes, _, after))
        {
            return;
        }
        Assert.Equal(codes, Codes(after));
    }

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("fixed", false)]
    [InlineData("faithful", true)]
    [InlineData("original", true)]
    [InlineData("fixed", true)]
    [InlineData("restored", true)]
    public void TheListScrollsWithTheMovedStack(string preset, bool comfort)
    {
        // a pack of 30 stacks, the first line lit, Shift+↓ 20 times (past the page), then D: with Comfort the first stack went down
        // 20 lines, the list scrolling with it, and D dropped one of it; with Classic the highlight went down, the list as it was
        const int Presses = 20;
        Step[] steps = [.. OpenThePack, Shift(true), .. Enumerable.Repeat(Key(Keys.Down), Presses), Shift(false), Key(D)];
        if (Run(preset, comfort, steps, s => LongPack(s, 30)) is not var (codes, counts, after))
        {
            return;
        }
        var first = codes[0];
        Assert.DoesNotContain(first, codes[1..]);
        if (comfort)
        {
            Assert.Equal(counts[first] - 1, Counts(after).GetValueOrDefault(first));
            Assert.DoesNotContain(first, Codes(after)[..Presses]);
        }
        else
        {
            Assert.Equal(first, Codes(after)[0]);
            Assert.Equal(counts[first], Counts(after)[first]);
        }
    }

    [Theory]
    [InlineData("faithful")]
    [InlineData("fixed")]
    public void ShiftUpBringsTheStackBackThroughTheScrolledList(string preset)
    {
        // Comfort, a pack of 30 stacks: Shift+↓ 20 times then Shift+↑ 20 times put the first stack back first, the rest unmoved
        const int Presses = 20;
        Step[] steps =
        [
            .. OpenThePack, Shift(true), .. Enumerable.Repeat(Key(Keys.Down), Presses), .. Enumerable.Repeat(Key(Keys.Up), Presses),
            Shift(false),
        ];
        if (Run(preset, true, steps, s => LongPack(s, 30)) is not var (codes, _, after))
        {
            return;
        }
        Assert.Equal(codes, Codes(after));
    }
}
