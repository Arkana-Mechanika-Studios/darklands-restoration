using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Platform;
using static Darklands.Battles.Tests.SheetScript;

namespace Darklands.Battles.Tests;

/// <summary>
/// The character sheet's D (drop) with the Pack open, then the Pack closed (senner007, GitHub PR 16: "the drop key doesn't seem to
/// be doing its thing correctly" with the Classic interface). The 1992 sheet does not save the screen under the Pack again after a
/// drop, so closing the Pack shows the sheet as it was before: a dropped worn item still on the figure. Faithful keeps that
/// (B-d55c17); every player game shows the member as they now are (<see cref="OriginalBehaviour.FixSheetDropFigure"/>), as the
/// Comfort interface's wide scroll always does.
/// </summary>
public sealed class SheetDropFigureTests
{
    private const int D = 0x2064;

    /// <summary>The figure's niche, left of the boxes' frames: x 60..195, y 13..182.</summary>
    private static readonly (int Left, int Top, int Right, int Bottom) Niche = (0x3C, 0x0D, 195, 0x0D + 0xAA - 1);

    /// <summary>
    /// The part of the niche under the Classic Pack scroll (its saved area x 61..200, y 30..180): what the 1992 close puts back; the
    /// rest of the niche (the head above it) shows the figure drawn after the drop.
    /// </summary>
    private static readonly (int Left, int Top, int Right, int Bottom) UnderTheScroll = (61, 30, 195, 180);

    /// <summary>
    /// The cursor walked to the Pack box (Down: box 0, 3, 6, 9), the sheet kept; the Pack opened, the second line (the worn body
    /// armour) dropped with D, the Pack closed; the frame kept after each.
    /// </summary>
    private static readonly Step[] DropTheWornArmour =
    [
        Key(Keys.Down), Key(Keys.Down), Key(Keys.Down), Keep("before"), Key(Keys.Enter), Key(Keys.Down), Key(D), Keep("dropped"),
        Key(Keys.Enter), Keep("closed"), Key(Keys.Escape),
    ];

    /// <summary>The same sheet, the cursor on the Pack box, for a member who never had that stack (taken out before the sheet).</summary>
    private static readonly Step[] WithoutTheArmour = [Key(Keys.Down), Key(Keys.Down), Key(Keys.Down), Keep("sheet"), Key(Keys.Escape)];

    private static OriginalBehaviour Rules(string preset) =>
        preset == "faithful" ? OriginalBehaviour.Faithful : OriginalBehaviour.Of(Enum.Parse<RulePreset>(preset, ignoreCase: true));

    [Theory]
    [InlineData("faithful", false)]
    [InlineData("original", false)]
    [InlineData("fixed", false)]
    [InlineData("restored", false)]
    [InlineData("faithful", true)]
    [InlineData("fixed", true)]
    public void ClosingThePackAfterADropShowsTheFigure(string preset, bool comfort)
    {
        var rules = Rules(preset);
        if (Visits(rules, null, [comfort], DropTheWornArmour) is not { } kept
            || Visits(rules, s => Inventory.TakeAt(s, 0, 1), [comfort], WithoutTheArmour) is not { } plain)
        {
            return;
        }
        // the armour is on the figure before the drop, under the scroll's area too (else the test would prove nothing)
        Assert.NotEqual(Part(plain["sheet"], UnderTheScroll), Part(kept["before"], UnderTheScroll));
        if (rules.FixSheetDropFigure || comfort)
        {
            Assert.Equal(Part(plain["sheet"], Niche), Part(kept["closed"], Niche));
        }
        else
        {
            // 1992: under the scroll's area, the sheet as before the drop
            Assert.Equal(Part(kept["before"], UnderTheScroll), Part(kept["closed"], UnderTheScroll));
        }
    }

    [Fact]
    public void EveryPlayerGameHasTheFixAndFaithfulHasNot()
    {
        Assert.False(OriginalBehaviour.Faithful.FixSheetDropFigure);
        foreach (var preset in new[] { RulePreset.Original, RulePreset.Fixed, RulePreset.Restored })
        {
            Assert.True(OriginalBehaviour.Of(preset).FixSheetDropFigure, preset.ToString());
        }
    }

    // the pixels of a rectangle of a frame, row by row
    private static byte[] Part(byte[] frame, (int Left, int Top, int Right, int Bottom) r) =>
        [.. Enumerable.Range(r.Top, r.Bottom - r.Top + 1).SelectMany(y => frame.AsSpan(y * 320 + r.Left, r.Right - r.Left + 1).ToArray())];
}
