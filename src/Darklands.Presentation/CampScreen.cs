using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

// orig: R036+0x0082 (1462:0082) draft (unmatched: register allocation), with R036+0x082C on leaving; tests: CampAndSheetRulesTests (the stay), visual
// orig: the music: DS:9C3D = thunk 09C0:18F1(5), then thunk 09C0:18F1(0x15) in the wild (mode 1), else roll-below(2) ? 9 : 10 (a draw of the
//   game's generator before anything else of the stay); R036+0x082C plays DS:9C3D back on leaving; tests: MusicTests
// C: the menu bar (menu-bar-loop) comes with every GameUi.Poll (MenuBar).
// DIVERGENCE: the redraw after the menu bar is not part of this screen.
/// <summary>
/// The camp screen: an inn room, other lodging, a camp in the wild or the streets. The party
/// is listed with each member's activity for the day; the menu on the right sets the chosen
/// member's activity (Just relax, Regain strength, Pray, Alchemy work, Earn money, Guard the
/// camp, Train or study); the cost of a day is shown above; "Spend a day" or "Leave".
/// </summary>
public sealed class CampScreen(GameUi ui, PartyPanel panel, IReadOnlyList<Formula> formulas, AlchemyScreen alchemy,
    CharacterSheetScreen sheet)
{
    private const byte TextColor = 0x0F;
    private const byte PartyColor = 0x0E;
    private const byte ChosenColor = 0x0B;
    private const int MenuX = 0xD0;
    private const int MenuTop = 0x30;
    private const int TeacherBoxX = 0xF5;
    private const int TeacherBoxY = 0x2D;
    private const int TeacherBoxWidth = 0x49;
    private const int CtrlF1 = 0x5E00;

    // DS:3AC0[activity]: "Relaxes", "Regain strength (gain %1d)", "Pray for divine favor (gain %1d)", "Make %d %s", "Earn %d pf/day as %s",
    //   "Maintain camp, food", "Train or Study (%s)"
    private static readonly string[] ActivityTexts = ["exe:DS:3A2C", "exe:DS:3A34", "exe:DS:3A4F", "exe:DS:3A70", "exe:DS:3A7B", "exe:DS:3A90", "exe:DS:3AA4"];

    // the activities' menu lines, the key letter after 0x8C in colour 12
    private static readonly string[] MenuLines = ["exe:DS:3D69", "exe:DS:3D77", "exe:DS:3D8A", "exe:DS:3DA3", "exe:DS:3DB3", "exe:DS:3DCA", "exe:DS:3DDC"];

    /// <summary>The camp's music in the wild (other places have the inn's 9 or 10).</summary>
    private const int WildMusic = 0x15;

    /// <summary>The poaching risk carries over from stay to stay (the game keeps it in a global).</summary>
    private int _poachingRisk;
    private int _dailyPoachingRisk;

    /// <summary>The teacher list's rows and the teacher picked, also kept from stay to stay (DS:8A38, DS:89FA).</summary>
    private readonly int[] _teacherRows = new int[EventLog.Capacity];
    private int _chosenTeacher;

    private GameState _state = null!;
    private CampStay _stay = null!;
    private SavedScreen _back = null!;
    private SavedRegion? _teacherBox;
    private int _chosenMember;

    /// <summary>Sets the Save Game and Load Saved Game items of the hot keys and the menu bar (1 on, 2 off).</summary>
    public Action<int>? SaveAndLoad { get; set; }

    /// <summary>A stay as cards open it (<see cref="CampPlace"/> numbering).</summary>
    // orig: R036+0x0082 (1462:0082) draft; the clean-up R036+0x082C (1462:082C) draft
    // C: the stay begins with DS:9920 = DS:9934 = 2 (no Save Game, no Load Saved Game while the stay is up) and its clean-up R036+0x082C
    //   ends with DS:9920 = DS:9934 = 1, whatever they were before
    // BUG: a stay left by a click on an empty party row (R036+0x059F returns at once) skips the clean-up and leaves them at 2: Save Game
    //   and Load Saved Game stay off (Alt-S / Alt-L do nothing, the menu items grey) until a screen that sets them to 1 is left (a
    //   character sheet R031+0x08F6, the inn's roster, barter); seen in the original at the inn and in a camp (vis10 comm-inn-save,
    //   comm-camp-save); kept (not data-damaging: no save is lost or changed). Fixed (FixCampEmptyRowCleanUp): that way out ends the
    //   stay as the others do (the clean-up runs). Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1).
    public void Stay(GameState state, int mode)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var laidOut = ui.OnScreen("CampScreen");
        SaveAndLoad?.Invoke(2);
        // orig: R036+0x0082: DS:9C3D = music-start(5); `if (mode == 1) music-start(0x15); else if (roll-below(2)) music-start(9); else music-start(10);`
        ui.SaveMusic();
        ui.PlayMusic((CampPlace)mode == CampPlace.Wilderness ? WildMusic : state.Random.Below(2) != 0 ? 9 : 10);
        _state = state;
        _stay = new CampStay(state, (CampPlace)mode, _teacherRows) {
            Risk = _poachingRisk, DailyRisk = _dailyPoachingRisk, ChosenTeacher = _chosenTeacher,
            Hourglass = hours => Darklands.Presentation.Hourglass.Show(ui, state.Date, hours),
        };
        try
        {
            if (Run() || state.Behaviour.FixCampEmptyRowCleanUp)
            {
                // orig: R036+0x082C: the unfinished brews lost (event-delete(0x1D, ...)), the fonts back, music-start(DS:9C3D)
                Brewing.AbandonAll(state);
                ui.RestoreMusic();
                SaveAndLoad?.Invoke(1);
            }
        }
        finally
        {
            _poachingRisk = _stay.Risk;
            _chosenTeacher = _stay.ChosenTeacher;
        }
    }

    // orig: R036+0x0000 (1462:0000) draft (bytes match), called through thunk 09C0:1FF9 by the map's C key and F8
    // C: event-create(-2, -1, 0, 0x61, 0, risk, 0, roll-below(0x30) + 0xC, 0, 0).
    /// <summary>
    /// Camping from the map ('C'): the risk starts from the last camp's (none while camping is
    /// safe), grows by <paramref name="dailyRisk"/> a day, and is remembered for 12..59 hours.
    /// </summary>
    public void CampInTheWild(GameState state, int dailyRisk)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var laidOut = ui.OnScreen("CampScreen");
        _dailyPoachingRisk = dailyRisk;
        // orig: R036+0x000B: the release count cleared and one waiting key thrown away
        ui.TakeLeftReleases();
        ui.TryReadKey(out _);
        _poachingRisk = state.Events.Started(EventKinds.SafeCamping) ? 0
            : state.Events.Started(EventKinds.CampRisk) ? state.Events.Value(EventKinds.CampRisk) : 0;
        Stay(state, (int)CampPlace.Wilderness);
        state.Events.Create(-2, -1, 0, EventKinds.CampRisk, 0, _poachingRisk, 0, state.Random.Below(48) + 12, 0, 0);
    }

    private bool Wild => _stay.Place == CampPlace.Wilderness;

    // orig: the loop of R036+0x0082 draft, checked against the asm: the button is read through the driver's release count
    // (INT 33h function 6, R036+0x01CB): with no release the menus light under the pointer; a release in the teacher box (pointer
    // there now) waits the button out and takes the row under the pointer then; a release in a menu acts on the place of the
    // release, then the button is waited out; a release over the party column (a separate test) waits the button out and opens
    // the sheet of the row of the release; then the menu bar, and a waiting key replaces the key of the mouse; tests: ScreenInputTests
    /// <summary>The screen's loop; false when it ended by a click on an empty party row (the game then skips its clean-up).</summary>
    private bool Run()
    {
        _chosenMember = 0;
        _teacherBox = null;
        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): the member chosen
        using var wheel = ui.UseSelectionList(static () => true);
        // orig: R036+0x00BD: the release count cleared before the screen is drawn
        ui.TakeLeftReleases();
        Redraw();
        // orig: R036+0x01BD the button waited out after the clear: a button still held is counted when it is let go
        ui.WaitForButtonRelease();
        var menuHover = -1;
        var menu = 0;
        var teacherHover = -1;
        while (true)
        {
            var key = 0;
            var (released, rx, ry) = ui.TakeLeftReleases();
            var mouse = ui.LaidMouse;
            var inTeacherBox = _teacherBox is not null && mouse.X > 0xF5 && mouse.X < 0x13E && mouse.Y > 0x30 && mouse.Y < 0x71;
            if (inTeacherBox && released == 0)
            {
                var row = (mouse.Y - 0x30) / 9;
                if (row != teacherHover)
                {
                    ui.Recolor(0xF6, teacherHover * 9 + 0x30, 0x48, 9, 9, 8);
                    teacherHover = row;
                    ui.Recolor(0xF6, row * 9 + 0x30, 0x48, 9, 8, 9);
                }
            }
            else if (inTeacherBox)
            {
                // orig: R036+0x02AB the wait, then the row of the pointer after it (R036+0x02B2)
                ui.WaitForButtonRelease();
                key = TeacherKey((ui.LaidMouse.Y - 0x30) / 9);
            }
            else if (released == 0 && AreaAt(mouse.X, mouse.Y) == 1)
            {
                var row = (mouse.Y - 0xAA) / 9;
                if (row != menuHover)
                {
                    ui.Recolor(0x47, menuHover * 9 + 0xAC, 0xED, 8, ChosenColor, PartyColor);
                    menuHover = row;
                    ui.Recolor(0x47, row * 9 + 0xAC, 0xED, 8, PartyColor, ChosenColor);
                    menu = 1;
                }
            }
            else if (released == 0 && AreaAt(mouse.X, mouse.Y) == 2)
            {
                var row = (mouse.Y - 0x2D) / 9;
                if (row != menuHover)
                {
                    CloseTeacherBox();
                    var lit = Wild ? (byte)8 : (byte)10;
                    ui.Recolor(0xCE, menuHover * 9 + 0x2F, 0x65, 8, ChosenColor, lit);
                    menuHover = row;
                    ui.Recolor(0xCE, row * 9 + 0x2F, 0x65, 8, lit, ChosenColor);
                    if (row == 6 && _stay.TeachersHere)
                    {
                        OpenTeacherBox();
                        teacherHover = -1;
                    }
                    menu = 2;
                }
            }
            else if (released != 0 && AreaAt(rx, ry) is var area and not 0)
            {
                // orig: R036+0x04F6 the key of the place of the release, then the wait (R036+0x04FE); the lit row stays lit
                key = KeyForArea(area, rx, ry);
                ui.WaitForButtonRelease();
            }
            else if (menuHover != -1)
            {
                CloseTeacherBox();
                if (menu == 1)
                {
                    ui.Recolor(0x47, menuHover * 9 + 0xAC, 0xED, 8, ChosenColor, PartyColor);
                }
                else
                {
                    ui.Recolor(0xCE, menuHover * 9 + 0x2F, 0x65, 8, PartyColor, ChosenColor);
                }
                menuHover = -1;
            }
            if (released != 0 && rx < PartyPanel.Width)
            {
                // orig: R036+0x059F: the wait (R036+0x05AB), the member of the release's row; an empty slot returns at once
                ui.WaitForButtonRelease();
                var member = ry / PartyPanel.RowHeight;
                if (!_state.Party.Slot(member).OccupiesSlot)
                {
                    return false;
                }
                sheet.Show(_state, member);
                Redraw();
                // orig: R036+0x05F5 the wait again, R036+0x0604 the release count cleared; no key this pass
                ui.WaitForButtonRelease();
                ui.TakeLeftReleases();
                key = 0;
            }
            // C: the menu bar and the hot keys are GameUi.Poll's
            // orig: R036+0x062A: after it `if (DS:9C46) { DS:9C46 = 0; the camp picture (DS:3D02 in the wild, DS:3D14 else) reloaded and shown, the panel,
            //   R036+0x0872 again; key = 0 }`
            key = ui.KeyAfterTheMouse(key, Redraw);
            if (key == Keys.Escape)
            {
                return true;
            }
            if (key != Keys.None && HandleKey(key))
            {
                return true;
            }
        }
    }

    // orig: R036+0x06D2 (1462:06D2) draft (bytes match)
    /// <summary>1 the bottom menu, 2 the activity menu, 3 the party list, 0 elsewhere.</summary>
    private static int AreaAt(int x, int y)
    {
        if (x > 0xCD && x < 0x134 && y > 0x2D && y < 0x6E)
        {
            return 2;
        }
        if (x > 0x46 && x < 0xC8 && y > 0x2D && y < 0x87)
        {
            return 3;
        }
        return x > 0x46 && x < 0x134 && y > 0xAA && y < 0xBC ? 1 : 0;
    }

    /// <summary>A click on row <paramref name="row"/> of the teacher box: the teacher is chosen and the box closes ('T'), if there is one.</summary>
    // orig: R036+0x02B2..: `if (teachers here > i) { DS:89FA = i; key = 0x1454; the box closes }`
    private int TeacherKey(int row)
    {
        if (_state.Events.CountAt(EventKinds.Teacher, _state.CurrentLocation) > row)
        {
            _stay.ChosenTeacher = row;
            CloseTeacherBox();
            return Keys.ForCharacter('T');
        }
        return Keys.None;
    }

    // orig: R036+0x0734 and R036+0x076A (draft; 076a unmatched only through 0082's length): the row of the area, then its key
    private int KeyForArea(int area, int x, int y)
    {
        switch (area)
        {
            case 1:
                return (y - 0xAA) / 9 == 0 ? Keys.ForCharacter('S') : Keys.Escape;
            case 2:
                var row = (y - 0x2D) / 9;
                return row < MenuLines.Length ? Keys.ForCharacter(KeyLetter(MenuLines[row])) : Keys.None;
            case 3:
                var member = (y - 0x2D) / 0x12;
                return member < Party.MaxMembers && _state.Party.Slot(member).OccupiesSlot ? Keys.ForCharacter((char)('1' + member)) : Keys.None;
        }
        return Keys.None;
    }

    // orig: R036+0x08EC (1462:08EC) draft (bytes match)
    // C: keys 1..5 (and the keypad's 0x4F31.. with the same characters) choose a slot without checking that it is occupied.
    /// <summary>A key of the camp screen; true when the stay is over.</summary>
    private bool HandleKey(int key)
    {
        var i = _chosenMember;
        if (key is >= Keys.F1 and <= Keys.F5 && (key & 0xFF) == 0)
        {
            sheet.Show(_state, (key >> 8) - (Keys.F1 >> 8));
            Redraw();
            // orig: R036+0x0EB6 the button waited out, R036+0x0EC5 the release count cleared
            ui.WaitForButtonRelease();
            ui.TakeLeftReleases();
            return false;
        }
        if (key is >= CtrlF1 and <= CtrlF1 + 0x400 && (key & 0xFF) == 0)
        {
            var m = (key >> 8) - (CtrlF1 >> 8);
            if (m < _state.Party.Slots.Count && _state.Party.Slots[m].IsAble)
            {
                Simulation.GameCommands.Lead(_state, m);
                panel.Draw(ui.Canvas, _state.Party);
            }
            return false;
        }
        if (key == Keys.AltQ)
        {
            Brewing.AbandonAll(_state);
            throw new QuitGameException();
        }
        switch (Keys.CharacterOf(key))
        {
            case >= '1' and <= '5':
                _chosenMember = Keys.CharacterOf(key) - '1';
                DrawPartyList();
                DrawActivityMenu();
                return false;
        }
        switch (char.ToLowerInvariant(Keys.CharacterOf(key)))
        {
            case 'j':
                _stay.Relax(i, formulas);
                break;
            case 'r':
                _stay.RegainStrength(i, formulas);
                break;
            case 'p':
                _stay.Pray(i, formulas);
                break;
            case 'a':
                if (_stay.CanDoAlchemy(i))
                {
                    _stay.DoAlchemy(i, () => alchemy.Use(_state, i, (int)_stay.Place));
                    Redraw();
                }
                return false;
            case 'e':
                _stay.EarnMoney(i, formulas);
                break;
            case 'g':
                _stay.Guard(i, formulas);
                break;
            case 't':
                if (_stay.TeachersHere)
                {
                    _stay.Train(i, formulas);
                    Redraw();
                }
                return false;
            case 'l':
                return true;
            case 's':
                return SpendADay();
            default:
                return MoveChoice(key);
        }
        DrawPartyList();
        DrawCost();
        return false;
    }

    private bool SpendADay()
    {
        if (_stay.SpendDay() == StayEnd.Over)
        {
            return true;
        }
        Redraw();
        // orig: R036+0x0DEA the button waited out; R036+0x0E03 the release count cleared when a mouse is there (DS:9C4C, set by
        // the mouse driver's reset at start-up: always here)
        ui.WaitForButtonRelease();
        ui.TakeLeftReleases();
        return false;
    }

    // C: going back from member 0 tries slot 5 (past the table, read as empty) before member 4.
    /// <summary>Up, Left and Right choose the member before, Down the next.</summary>
    private bool MoveChoice(int key)
    {
        if (key is Keys.Up or Keys.Left or Keys.Right)
        {
            do
            {
                if (--_chosenMember < 0)
                {
                    _chosenMember = Party.MaxMembers;
                }
            }
            while (!_state.Party.Slot(_chosenMember).OccupiesSlot);
        }
        else if (key == Keys.Down)
        {
            do
            {
                _chosenMember++;
            }
            while (!_state.Party.Slot(_chosenMember % Party.MaxMembers).OccupiesSlot);
            _chosenMember %= Party.MaxMembers;
        }
        else
        {
            return false;
        }
        DrawPartyList();
        DrawActivityMenu();
        return false;
    }

    // ---- drawing --------------------------------------------------------------------

    // orig: R036+0x0872 (1462:0872) draft (bytes match); fonts from R036+0x0862
    private void Redraw()
    {
        _teacherBox = null;
        _back = ScreenDrawing.DrawBackground(ui, panel, _state.Party, Wild ? "campwild" : "campcity");
        DrawActivityMenu();
        _back = ui.Canvas.SaveScreen();
        DrawPartyList();
        DrawCost();
    }

    // orig: R036+0x0F8C (1462:0F8C) draft (bytes match)
    /// <summary>The activity menu: what the chosen member cannot do is dimmed.</summary>
    private void DrawActivityMenu()
    {
        var (dim, lit) = Wild ? ((byte)7, (byte)8) : ((byte)2, (byte)10);
        bool[] usable =
        [
            true, _stay.CanRegainStrength(_chosenMember), _stay.CanPray(_chosenMember), _stay.CanDoAlchemy(_chosenMember), _stay.CanEarnMoney,
            _stay.CanGuard, _stay.TeachersHere,
        ];
        for (var k = 0; k < MenuLines.Length; k++)
        {
            ui.Text.Draw(ui.Canvas, MenuX, MenuTop + k * 9, ui.Words(MenuLines[k]), usable[k] ? lit : dim);
        }
    }

    // the key letter of a menu line: the letter after its colour code 0x8C and the space
    private char KeyLetter(string line) => ui.Words(line) is { Length: > 2 } words ? words[2] : ' ';

    // orig: R036+0x1368 (1462:1368) draft (bytes match)
    // C: activity 6 formats DS:3AC0[6] with the detail alone; the others get (gain, detail) — printf ignores the unused argument.
    /// <summary>Each able member's name and activity; the chosen member in the highlight colour.</summary>
    private void DrawPartyList()
    {
        ui.Canvas.CopyFrom(_back, 0x46, 0x2D, 0x82, 0x5A);
        for (var i = 0; i < Party.MaxMembers; i++)
        {
            var m = _state.Party.Slot(i);
            if (!m.IsAble)
            {
                continue;
            }
            var color = _chosenMember == i ? ChosenColor : PartyColor;
            var y = i * 0x12 + 0x30;
            ui.Text.Draw(ui.Canvas, 0x49, y, ui.Format("exe:DS:3FE7", m.ShortName), color);  // "%s..."
            var activity = (int)_stay.Activity[i];
            var detail = ui.CampDetail(_stay.Detail[i]);
            var text = activity == 6 ? ui.Format(ActivityTexts[activity], detail) : ui.Format(ActivityTexts[activity], _stay.Gain[i], detail);
            ScreenDrawing.Wrapped(ui, text, 0x50, 0x78, y, color, leading: 0);
        }
    }

    // orig: R036+0x10D0 (1462:10D0) draft (unmatched: register choice only)
    // C: the price is printed as price / 12 groschen and price % 12 pfennigs, florins not separated (83gr for 1000 pf).
    /// <summary>What a day costs and leaves (or the poaching risk in the wild), and the bottom menu.</summary>
    private void DrawCost()
    {
        string text;
        if (Wild)
        {
            text = ui.Format("exe:DS:3F4C", _stay.Days, _stay.Risk / 5);
        }
        else
        {
            var cost = _stay.DayCost();
            var price = _stay.LodgingPrice;
            var purse = _state.Party.Purse;
            if (cost > 0 && purse < Money.FromPfennigs(cost))
            {
                text = ui.Format("exe:DS:3DEE", price / 12, price % 12);
            }
            else
            {
                // "... That will leave you with %dfl, %dgr, %dpf. ..." (DS:3E5A), with work "... With work that will leave you with ..." (DS:3ECE)
                var left = cost > 0 ? purse.Subtract(0, 0, cost) : purse.Add(0, 0, -cost);
                text = ui.Format(cost > 0 ? "exe:DS:3E5A" : "exe:DS:3ECE", price / 12, price % 12, left.Florins, left.Groschen, left.Pfennigs);
            }
        }
        ui.Canvas.CopyFrom(_back, 0x50, 0x12, 0xE6, 0x1C);
        ScreenDrawing.Wrapped(ui, text, 0xDC, 0x50, 0x12, TextColor);
        ui.Text.Draw(ui.Canvas, 0x4B, 0xA4, ui.Words("exe:DS:3FAD"), TextColor);
        ui.Text.Draw(ui.Canvas, 0x5F, 0xAC, ui.Words("exe:DS:3FBE"), PartyColor);
        ui.Text.Draw(ui.Canvas, 0x5F, 0xB5, ui.Words("exe:DS:3FDE"), PartyColor);
    }

    // orig: R036+0x1D24 and R036+0x1C3C (draft, bytes match)
    /// <summary>The teachers here, one skill a line, in a framed box beside the menu.</summary>
    private void OpenTeacherBox()
    {
        var canvas = ui.Canvas;
        // DIVERGENCE: a teacher whose skill is no skill (the Bowyers' guild master's, skill 0x80, B-08941b) gets an empty line, so the rows stay the
        //   teachers' (a player's game: FixBowyersTeacherSkill on, an older saved game's teacher); the original reads a word past the skill names'
        //   table there, where looking it up here threw (the game ended as the pointer passed over "Train or Study": the crash guard, every mode).
        //   Behind the switch (Faithful, the oracle) the word the original reads at that index of the skill names' pointers (the next table's
        //   entry) is shown, as in the original.
        var lines = string.Join("\n", _stay.TeacherList().Select(skill => _stay.NamesTheSkill(skill) ? ui.Word(OriginalWords.SkillNames, skill) : ""));
        _teacherBox = canvas.Save(TeacherBoxX, TeacherBoxY, TeacherBoxWidth, 0x41);
        canvas.Fill(TeacherBoxX, TeacherBoxY, TeacherBoxWidth, 0x41, Palette.Blank);
        canvas.Outline(TeacherBoxX, TeacherBoxY, TeacherBoxWidth - 1, 0x40, 1);
        ScreenDrawing.Wrapped(ui, lines, TeacherBoxWidth - 8, 0xFA, 0x30, 8, spacing: 9, leading: 0);
    }

    private void CloseTeacherBox()
    {
        if (_teacherBox is not null)
        {
            ui.Canvas.Restore(_teacherBox);
            _teacherBox = null;
        }
    }
}
