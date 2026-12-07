using System.Security.Cryptography;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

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
    /// One step of a scripted visit to the sheet: after <paramref name="After"/> frames, press a key, click a point (the button held
    /// two frames) or keep the frame on show under a name.
    /// </summary>
    private sealed record Step(int After, int Key = 0, (int X, int Y)? Click = null, string? Keep = null);

    /// <summary>A host that plays the steps in order and keeps the frames it is asked to; the pointer is never drawn.</summary>
    private sealed class ScriptHost(IEnumerable<Step> steps) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<Step> _steps = new(steps);
        private int _countdown = 40;
        private int _held;
        private int _key;
        private (int X, int Y) _at;
        private byte[] _shown = [];
        private long _now;
        private int _idle;

        public Dictionary<string, byte[]> Kept { get; } = [];

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested => _idle > 400;
        public MouseState Mouse => new(_at.X, _at.Y, _held > 0 ? MouseButtons.Left : MouseButtons.None);
        public bool PointerInWindow => false;
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen) => _shown = (byte[])screen.Pixels.Clone();

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            (key, _key) = (_key, 0);
            return key != 0;
        }

        public void Pump()
        {
            _now += 10;
            if (_held > 0)
            {
                _held--;
            }
            if (--_countdown > 0)
            {
                return;
            }
            if (!_steps.TryDequeue(out var step))
            {
                _idle++;
                return;
            }
            if (step.Keep is { } name)
            {
                Kept[name] = _shown;
            }
            if (step.Key != 0)
            {
                _key = step.Key;
            }
            if (step.Click is { } point)
            {
                (_at, _held) = (point, 2);
            }
            _countdown = _steps.TryPeek(out var next) ? next.After : 1;
        }
    }

    /// <summary>The Pack box on the sheet (box 9 at 196, 149, 61 x 13).</summary>
    private static readonly (int X, int Y) PackBoxPoint = (226, 155);

    private static Step Key(int key) => new(60, Key: key);

    private static Step Keep(string name) => new(60, Keep: name);

    /// <summary>
    /// Shows the sheet of member 0 of a new game, with the second pack stack worn as body armour, once per step list (each list a
    /// visit, ended with Esc), all through one GameUi and one sheet; <paramref name="comfort"/> sets the interface before each visit.
    /// Null without the game's files.
    /// </summary>
    private static Dictionary<string, byte[]>? Visits(IReadOnlyList<bool> comfort, params Step[][] visits)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new ScriptHost(visits.SelectMany(v => v));
        var world = WorldData.Load(files);
        var ui = new GameUi(host, new GameAssets(files));
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Party.LeaderIndex = 0;
        var m = state.Party.Slot(0);
        m.Weapon = m.MissileWeapon = m.LimbArmor = m.Shield = EquippedItem.None;
        m.VitalArmor = new EquippedItem(m.Pack[1].Type, m.Pack[1].Quality);
        Inventory.EquipmentWeight(state, 0); // the load of what the member now wears, as readying sets it
        var panel = new PartyPanel(ui.Assets);
        var formulas = FormulaBook.Load(ui.Assets.Files, world);
        var sheet = new CharacterSheetScreen(ui, panel, formulas, world.Items.Saints.Select(s => s.FullName).ToList(),
            new AlchemyScreen(ui, panel, formulas));
        try
        {
            foreach (var interfaceComfort in comfort)
            {
                ui.ComfortInterface = interfaceComfort;
                sheet.Show(state, 0);
            }
        }
        catch (QuitGameException)
        {
        }
        return host.Kept;
    }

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
