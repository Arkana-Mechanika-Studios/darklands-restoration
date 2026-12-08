using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using static Darklands.Battles.Tests.SheetScript;

namespace Darklands.Battles.Tests;

/// <summary>
/// The character sheet glitches of senner007's GitHub issue 18, all three as in 1992 (Faithful keeps them, every player game has
/// them fixed):
/// <list type="bullet">
/// <item>the screen under an open scroll stays in the back page, so the equipment box, written again after U, shows an old letter
/// under the new and loses its frame's top line (B-adf28d, <see cref="OriginalBehaviour.FixSheetPanelLeftovers"/>);</item>
/// <item>the same with the tall Saints scroll opened first: the load box, written again, shows the old load under the new;</item>
/// <item>a Pack stack dragged to another line leaves the highlight, and so D, on the stack that slid into its old line
/// (B-253406, <see cref="OriginalBehaviour.FixSheetDragHighlight"/>).</item>
/// </list>
/// Each runs over Faithful and the three player presets with the Classic interface, and with Comfort.
/// </summary>
public sealed class SheetIssue18Tests
{
    private const int D = 0x2064;
    private const int U = 0x1675;

    /// <summary>The equipment box (box 6) with its frame: x 196..257, y 84..146.</summary>
    private static readonly (int Left, int Top, int Right, int Bottom) EquipmentBox = (196, 84, 257, 146);

    /// <summary>The load box (box 2): x 60..180, y 176..196.</summary>
    private static readonly (int Left, int Top, int Right, int Bottom) LoadBox = (60, 176, 180, 196);

    /// <summary>The cursor walked to the Pack box (Down: box 0, 3, 6, 9).</summary>
    private static readonly Step[] ToThePack = [Key(Keys.Down), Key(Keys.Down), Key(Keys.Down)];

    /// <summary>The Pack opened, its second line (the worn body armour) unreadied with U, the Pack closed.</summary>
    private static readonly Step[] UnreadyTheArmour = [Key(Keys.Enter), Key(Keys.Down), Key(U), Key(Keys.Enter), Keep("closed")];

    /// <summary>The same sheet for a member who does not wear the armour: what the closed sheet must look like.</summary>
    private static readonly Step[] PlainSheet = [.. ToThePack, Keep("sheet"), Key(Keys.Escape)];

    private static void WithoutTheArmour(GameState s)
    {
        s.Party.Slot(0).VitalArmor = EquippedItem.None;
        Inventory.EquipmentWeight(s, 0);
    }

    private static OriginalBehaviour Rules(string preset) =>
        preset == "faithful" ? OriginalBehaviour.Faithful : OriginalBehaviour.Of(Enum.Parse<RulePreset>(preset, ignoreCase: true));

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("original", false)]
    [InlineData("fixed", false)]
    [InlineData("restored", false)]
    [InlineData("faithful", true)]
    [InlineData("fixed", true)]
    public void TheEquipmentBoxAfterUnreadyingShowsNoLeftovers(string preset, bool comfort)
    {
        var rules = Rules(preset);
        if (Visits(rules, null, [comfort], [.. ToThePack, .. UnreadyTheArmour, Key(Keys.Escape)]) is not { } kept
            || Visits(rules, WithoutTheArmour, [comfort], PlainSheet) is not { } plain)
        {
            return;
        }
        var (now, fresh) = (Part(kept["closed"], EquipmentBox), Part(plain["sheet"], EquipmentBox));
        if (rules.FixSheetPanelLeftovers || comfort)
        {
            Assert.Equal(fresh, now);
        }
        else
        {
            // 1992: the old letter at x 200 and the frame's top line taken by the back page
            Assert.NotEqual(fresh, now);
        }
    }

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("original", false)]
    [InlineData("fixed", false)]
    [InlineData("restored", false)]
    [InlineData("faithful", true)]
    [InlineData("fixed", true)]
    public void TheLoadBoxAfterTheSaintsScrollShowsNoLeftovers(string preset, bool comfort)
    {
        var rules = Rules(preset);
        // Down x5: boxes 3, 6, 9, 10, 11 (Saints); Enter opens it, Enter closes it; Up x2 back to the Pack
        Step[] saintsThenPack =
        [
            .. ToThePack, Key(Keys.Down), Key(Keys.Down), Key(Keys.Enter), Key(Keys.Enter), Key(Keys.Up), Key(Keys.Up),
            .. UnreadyTheArmour, Key(Keys.Escape),
        ];
        if (Visits(rules, null, [comfort], saintsThenPack) is not { } kept
            || Visits(rules, WithoutTheArmour, [comfort], PlainSheet) is not { } plain)
        {
            return;
        }
        var (now, fresh) = (Part(kept["closed"], LoadBox), Part(plain["sheet"], LoadBox));
        if (rules.FixSheetPanelLeftovers || comfort)
        {
            Assert.Equal(fresh, now);
        }
        else
        {
            // 1992: the load before the unready under the new one
            Assert.NotEqual(fresh, now);
        }
    }

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("original", false)]
    [InlineData("fixed", false)]
    [InlineData("restored", false)]
    [InlineData("faithful", true)]
    [InlineData("fixed", true)]
    public void AfterADragTheKeysActOnTheMovedStack(string preset, bool comfort)
    {
        var rules = Rules(preset);
        GameState? state = null;
        var (moved, slid) = (-1, -1);
        var before = (Moved: 0, Slid: 0);
        // the Pack's lines: Classic from y 42, Comfort's wide scroll from y 22, 8 apart; line 0 dragged onto line 2, then D
        var (x, y0) = comfort ? (220, 22) : (100, 42);
        Step[] dragThenDrop = [.. ToThePack, Key(Keys.Enter), Drag((x, y0), (x, y0 + 16)), Key(D), Key(Keys.Enter), Key(Keys.Escape)];
        // how many items of a code the member carries
        int Count(int code)
        {
            var pack = state!.Party.Slot(0).Pack;
            return Enumerable.Range(0, pack.Stacks).Where(i => pack[i].Code == code).Sum(i => pack[i].Count);
        }
        void Remember(GameState s)
        {
            state = s;
            var pack = s.Party.Slot(0).Pack;
            Assert.True(pack.Stacks >= 3);
            (moved, slid) = (pack[0].Code, pack[1].Code);
            Assert.NotEqual(moved, slid);
            before = (Count(moved), Count(slid));
        }
        if (Visits(rules, Remember, [comfort], dragThenDrop) is null)
        {
            return;
        }
        // the drag moved the stack picked from line 0 to line 2, and the one from line 1 slid into line 0
        var after = (Moved: Count(moved), Slid: Count(slid));
        if (rules.FixSheetDragHighlight)
        {
            // the highlight followed the moved stack: D dropped one of it
            Assert.Equal((before.Moved - 1, before.Slid), after);
        }
        else
        {
            // 1992: the highlight stayed on line 0, now the other stack, and D dropped one of that
            Assert.Equal((before.Moved, before.Slid - 1), after);
        }
    }

    [Fact]
    public void EveryPlayerGameHasTheFixesAndFaithfulHasNot()
    {
        Assert.False(OriginalBehaviour.Faithful.FixSheetPanelLeftovers);
        Assert.False(OriginalBehaviour.Faithful.FixSheetDragHighlight);
        foreach (var preset in new[] { RulePreset.Original, RulePreset.Fixed, RulePreset.Restored })
        {
            Assert.True(OriginalBehaviour.Of(preset).FixSheetPanelLeftovers, preset.ToString());
            Assert.True(OriginalBehaviour.Of(preset).FixSheetDragHighlight, preset.ToString());
        }
    }

    // the pixels of a rectangle of a frame, row by row
    private static byte[] Part(byte[] frame, (int Left, int Top, int Right, int Bottom) r) =>
        [.. Enumerable.Range(r.Top, r.Bottom - r.Top + 1).SelectMany(y => frame.AsSpan(y * 320 + r.Left, r.Right - r.Left + 1).ToArray())];
}
