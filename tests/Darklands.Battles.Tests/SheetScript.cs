using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// Scripted visits to the character sheet (ComfortSheetScrollTests, SheetDropFigureTests, SheetIssue18Tests,
/// SheetShiftReorderTests): a host that presses keys, clicks and keeps
/// frames at set times, and a new game's sheet shown through it.
/// </summary>
internal static class SheetScript
{
    /// <summary>
    /// One step of a scripted visit to the sheet: after <paramref name="After"/> frames, press a key, click a point (the button held
    /// two frames), drag from <paramref name="Click"/> to <paramref name="DragTo"/> (the button held two frames at each), hold or let
    /// go of Shift, or keep the frame on show under a name.
    /// </summary>
    internal sealed record Step(int After, int Key = 0, (int X, int Y)? Click = null, string? Keep = null, (int X, int Y)? DragTo = null,
        bool? Shift = null);

    /// <summary>A host that plays the steps in order and keeps the frames it is asked to; the pointer is never drawn.</summary>
    private sealed class ScriptHost(IEnumerable<Step> steps) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<Step> _steps = new(steps);
        private int _countdown = 40;
        private int _held;
        private int _key;
        private (int X, int Y) _at;
        private (int X, int Y)? _dragTo;
        private bool _shift;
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
        public bool ShiftHeld => _shift;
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
                // a drag: the pointer moves to where the button is let go, two frames before it is
                if (_held == 2 && _dragTo is { } to)
                {
                    (_at, _dragTo) = (to, null);
                }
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
            if (step.Shift is { } shift)
            {
                _shift = shift;
            }
            if (step.Key != 0)
            {
                _key = step.Key;
            }
            if (step.Click is { } point)
            {
                (_at, _held, _dragTo) = step.DragTo is { } to ? (point, 4, to) : (point, 2, ((int, int)?)null);
            }
            _countdown = _steps.TryPeek(out var next) ? next.After : 1;
        }
    }

    /// <summary>The Pack box on the sheet (box 9 at 196, 149, 61 x 13).</summary>
    internal static readonly (int X, int Y) PackBoxPoint = (226, 155);

    internal static Step Key(int key) => new(60, Key: key);

    internal static Step Keep(string name) => new(60, Keep: name);

    internal static Step Drag((int X, int Y) from, (int X, int Y) to) => new(60, Click: from, DragTo: to);

    internal static Step Shift(bool held) => new(1, Shift: held);

    /// <summary>
    /// Shows the sheet of member 0 of a new game, with the second pack stack worn as body armour, once per step list (each list a
    /// visit, ended with Esc), all through one GameUi and one sheet; <paramref name="comfort"/> sets the interface before each visit.
    /// The game is Faithful (the testers' and the oracle's rules). Null without the game's files.
    /// </summary>
    internal static Dictionary<string, byte[]>? Visits(IReadOnlyList<bool> comfort, params Step[][] visits) =>
        Visits(OriginalBehaviour.Faithful, null, comfort, visits);

    /// <summary>
    /// As <see cref="Visits(IReadOnlyList{bool}, Step[][])"/> with the game's rules (a player's preset or Faithful) and a step run on
    /// the new game before the sheet is shown (null: none).
    /// </summary>
    internal static Dictionary<string, byte[]>? Visits(OriginalBehaviour rules, Action<GameState>? setUp, IReadOnlyList<bool> comfort,
        params Step[][] visits)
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
        state.Behaviour = rules;
        state.Party.LeaderIndex = 0;
        var m = state.Party.Slot(0);
        m.Weapon = m.MissileWeapon = m.LimbArmor = m.Shield = EquippedItem.None;
        m.VitalArmor = new EquippedItem(m.Pack[1].Type, m.Pack[1].Quality);
        Inventory.EquipmentWeight(state, 0); // the load of what the member now wears, as readying sets it
        setUp?.Invoke(state);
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
}
