using System.Security.Cryptography;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;
using static Darklands.Battles.Tests.SheetScript;

namespace Darklands.Battles.Tests;

/// <summary>
/// The character sheet's scrolls with the Comfort interface (senner007, GitHub PR 16; the layout chosen 2026-12-05): the Pack,
/// Formulae and Saints scrolls open wide on the sheet's right half, over the attributes and skills, and the figure stays in view.
/// Classic draws the 1992 sheet, frame for frame as before the change; closing a Comfort scroll gives back the sheet exactly; and the
/// interface can be switched during a game, both ways.
/// </summary>
public sealed class ComfortSheetScrollTests
{
    private const int U = 0x1675, A = 0x1E61;

    /// <summary>
    /// Open the Pack (a click), select the worn stack, unready it (U), ready it (A), close (Enter), member 2's sheet (F2), open and
    /// close the Pack there, back to member 1 (F1), leave (Esc); the frame kept after each.
    /// </summary>
    private static Step[] OpenUnreadyReadyCloseSwitch() =>
    [
        Keep("sheet"), new(60, Click: PackBoxPoint), Keep("open"), Key(Keys.Down), Key(U), Keep("unready"), Key(A), Keep("ready"),
        Key(Keys.Enter), Keep("closed"), Key(Keys.F2), Keep("member 2"), new(60, Click: PackBoxPoint), Keep("member 2 open"),
        Key(Keys.Enter), Keep("member 2 closed"), Key(Keys.F1), Keep("member 1"), Key(Keys.Escape),
    ];

    private static string Hash(byte[] pixels) => Convert.ToHexString(SHA256.HashData(pixels))[..16];

    /// <summary>
    /// The Classic sheet's frames through the sequence, as the sheet drew them before PR 16's wide scrolls (master 4627b025, the same
    /// test run there): the Classic paths are unchanged.
    /// </summary>
    private static readonly Dictionary<string, string> ClassicBefore = new()
    {
        ["sheet"] = "35D9C55B0E59B354",
        ["open"] = "D3F7B15761282444",
        ["unready"] = "0036DAE79B0F942E",
        ["ready"] = "77BE784163B70CFD",
        ["closed"] = "CE2548BF38D940F2",
        ["member 2"] = "BB8E1CB267A99531",
        ["member 2 open"] = "537E7F27EAE8BF03",
        ["member 2 closed"] = "BB8E1CB267A99531",
        ["member 1"] = "215BEFC3C7D01947",
    };

    [Fact]
    public void ClassicDrawsTheSheetAsBefore()
    {
        if (Visits([false], OpenUnreadyReadyCloseSwitch()) is not { } kept)
        {
            return;
        }
        var actual = string.Join(", ", ClassicBefore.Keys.Select(k => $"[\"{k}\"] = \"{Hash(kept[k])}\""));
        foreach (var (name, hash) in ClassicBefore)
        {
            Assert.True(Hash(kept[name]) == hash, $"Classic frame '{name}' differs from 4627b025's; this run: {actual}");
        }
    }

    [Fact]
    public void ClosingAComfortScrollGivesBackTheSheetExactly()
    {
        // the cursor walked to the Pack box with the keys (Down: box 0, 3, 6, 9), so opening and closing leave the frame where it was
        Step[] steps =
        [
            Key(Keys.Down), Key(Keys.Down), Key(Keys.Down), Keep("before"), Key(Keys.Enter), Keep("open"), Key(Keys.Down), Key(U),
            Key(A), Key(Keys.Enter), Keep("after"), Key(Keys.F2), Keep("member 2"), Key(Keys.Escape),
        ];
        Step[] untouched = [Key(Keys.Down), Key(Keys.Down), Key(Keys.Down), Key(Keys.F2), Keep("member 2"), Key(Keys.Escape)];
        if (Visits([true], steps) is not { } kept || Visits([true], untouched) is not { } plain)
        {
            return;
        }
        Assert.NotEqual(kept["before"], kept["open"]);
        Assert.True(Differences(kept["before"], kept["after"]) == "", "after closing: " + Differences(kept["before"], kept["after"]));
        Assert.True(Differences(plain["member 2"], kept["member 2"]) == "",
            "member 2: " + Differences(plain["member 2"], kept["member 2"]));
    }

    [Fact]
    public void ClosingAComfortScrollOpenedWithThePointerGivesBackTheSheetExactly()
    {
        // the Pack opened and closed once first, so the cursor frame is on it in "before" too; the boxes on the way stay unframed
        Step[] steps =
        [
            new(60, Click: PackBoxPoint), Key(Keys.Enter), Keep("before"), new(60, Click: PackBoxPoint), Keep("open"), Key(Keys.Down),
            Key(U), Key(A), Key(Keys.Enter), Keep("after"), Key(Keys.Escape),
        ];
        if (Visits([true], steps) is not { } kept)
        {
            return;
        }
        Assert.NotEqual(kept["before"], kept["open"]);
        Assert.True(Differences(kept["before"], kept["after"]) == "", "after closing: " + Differences(kept["before"], kept["after"]));
    }

    // the points (x, y: expected -> actual) where two frames differ, the first 40 of them; empty when they are equal
    private static string Differences(byte[] expected, byte[] actual)
    {
        var points = Enumerable.Range(0, expected.Length).Where(i => expected[i] != actual[i]).ToList();
        return points.Count == 0 ? "" : $"{points.Count} px: " + string.Join(" ",
            points.Take(40).Select(i => $"({i % 320},{i / 320}: {expected[i]}->{actual[i]})"));
    }

    [Fact]
    public void TheComfortScrollOpensOnTheRightAndTheFigureStays()
    {
        Step[] visit = [Keep("sheet"), new(60, Click: PackBoxPoint), Keep("open"), Key(Keys.Escape)];
        if (Visits([false], visit) is not { } classic || Visits([true], visit) is not { } comfort)
        {
            return;
        }
        // the figure's niche (x 60..160) is covered by Classic's scroll and kept with Comfort's; the skills (x 262..317) the other way
        Assert.True(Changed(classic, 70, 140, 40, 150) > 1000);
        Assert.Equal(0, Changed(comfort, 70, 140, 40, 150));
        Assert.Equal(0, Changed(classic, 262, 317, 14, 140));
        Assert.True(Changed(comfort, 262, 317, 14, 140) > 1000);
    }

    [Fact]
    public void TheInterfaceCanBeSwitchedDuringAGameBothWays()
    {
        Step[] visit = [Keep("sheet"), new(60, Click: PackBoxPoint), Keep("open"), Key(Keys.Escape)];
        Step[] named(string n) => [Keep(n + " sheet"), new(60, Click: PackBoxPoint), Keep(n + " open"), Key(Keys.Escape)];
        if (Visits([true, false, true], named("comfort 1"), named("classic"), named("comfort 2")) is not { } switched
            || Visits([false], visit) is not { } classic || Visits([true], visit) is not { } comfort)
        {
            return;
        }
        Assert.Equal(comfort["open"], switched["comfort 1 open"]);
        Assert.Equal(classic["open"], switched["classic open"]);
        Assert.Equal(comfort["open"], switched["comfort 2 open"]);
    }

    // how many pixels of a rectangle differ between the closed sheet and the open scroll
    private static int Changed(Dictionary<string, byte[]> kept, int x0, int x1, int y0, int y1)
    {
        var n = 0;
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                n += kept["sheet"][y * 320 + x] != kept["open"][y * 320 + x] ? 1 : 0;
            }
        }
        return n;
    }
}
