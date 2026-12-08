using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// The Comfort interface's mark on the character sheet's Pack list (GitHub issue 4, senner007's follow-up): an asterisk in the panel's
/// margin left of each line whose stack the member has equipped, as on the trade pages' pack lists; Classic draws the 1992 sheet. The
/// original's sheet names the worn items in its Equipment box only, not which pack line is worn.
/// </summary>
public sealed class ComfortSheetEquippedMarkTests
{
    /// <summary>A host that clicks the Pack box open, keeps the frame shown with the list up, then presses Esc.</summary>
    private sealed class PackHost : IHost, IVideo, IInput, IClock
    {
        private int _frames;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested => _frames > 600;
        // the Pack box (box 9 at 196, 149, 61 x 13): pressed at frame 40, let go at 42
        public MouseState Mouse => new(226, 155, _frames is >= 40 and < 42 ? MouseButtons.Left : MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;
        public byte[]? Pixels { get; private set; }

        public void Present(Screen screen)
        {
            if (_frames is > 100 and < 200)
            {
                Pixels = (byte[])screen.Pixels.Clone();
            }
        }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            key = _frames == 220 ? Keys.Escape : _frames == 260 ? Keys.Escape : 0;
            return key != 0;
        }

        public void Pump()
        {
            _frames++;
            _now += 10;
        }
    }

    // the Pack panel (box 9's panel): Classic's at 62, 30, Comfort's wide scroll at 162, 10 (PR 16); its rows at y + 9 + 8 j; Comfort's
    // mark at x + 9, its lines' text 8 further right (Classic's text starts at x + 9 too)
    private const int ClassicPanelX = 62, ClassicPanelY = 30, ComfortPanelX = 162, ComfortPanelY = 10, Lines = 14;

    /// <summary>The sheet with the Pack list up; with <paramref name="wearing"/> member 0 wears the second pack stack as body armour.</summary>
    private static (byte[] Pixels, bool[] Worn)? Sheet(bool comfort, bool wearing)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new PackHost();
        var world = WorldData.Load(files);
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Party.LeaderIndex = 0;
        var m = state.Party.Slot(0);
        // the armour test has no item-kind condition: wearing the second stack marks one line
        m.Weapon = m.MissileWeapon = m.LimbArmor = m.Shield = m.VitalArmor = EquippedItem.None;
        if (wearing)
        {
            m.VitalArmor = new EquippedItem(m.Pack[1].Type, m.Pack[1].Quality);
        }
        var panel = new PartyPanel(ui.Assets);
        var formulas = FormulaBook.Load(ui.Assets.Files, world);
        try
        {
            new CharacterSheetScreen(ui, panel, formulas, world.Items.Saints.Select(s => s.FullName).ToList(), new AlchemyScreen(ui, panel, formulas))
                .Show(state, 0);
        }
        catch (QuitGameException)
        {
        }
        Assert.NotNull(host.Pixels);
        var worn = Enumerable.Range(0, Lines).Select(i => i < m.Pack.Count && Inventory.IsWorn(state, 0, m.Pack[i])).ToArray();
        return (host.Pixels!, worn);
    }

    /// <summary>For each pack line: whether its margin (left of the line's text) differs between the two pictures.</summary>
    private static bool[] MarginsThatDiffer(byte[] a, byte[] b, int panelX, int panelY) =>
        [.. Enumerable.Range(0, Lines).Select(line =>
            Enumerable.Range(panelY + 9 + line * 8, 8).Any(y => Enumerable.Range(panelX + 9, 8).Any(x => a[y * 320 + x] != b[y * 320 + x])))];

    [Fact]
    public void ThePackListMarksTheWornStacksWithComfortOnly()
    {
        if (Sheet(false, true) is not var (classic, worn) || Sheet(false, false) is not var (classicBare, _)
            || Sheet(true, true) is not var (comfort, _) || Sheet(true, false) is not var (comfortBare, _))
        {
            return;
        }
        Assert.Contains(true, worn);
        Assert.Contains(false, worn);
        // Classic: no mark (the 1992 list); Comfort: a mark in the margin of each worn line, and only there
        Assert.All(MarginsThatDiffer(classic, classicBare, ClassicPanelX, ClassicPanelY), Assert.False);
        Assert.Equal(worn, MarginsThatDiffer(comfort, comfortBare, ComfortPanelX, ComfortPanelY));
    }
}
