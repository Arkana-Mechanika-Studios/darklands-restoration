using Darklands.Cards;
using Darklands.Content;
using Darklands.Content.Formats.Graphics;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>
/// The prayer screen: a saint's picture, name, feast day and description over the card window,
/// the divine favor offered and the chance, and four lines — more favor, less favor, pray, don't
/// pray. The party panel on the left stays; a click on the praying member's row leaves.
/// </summary>
/// <remarks>
/// Opened from a card's saint pop-up (<see cref="PrayerMode.ForParty"/>, through
/// <see cref="CardContext.SaintPrayer"/>) and from the character sheet's saints list
/// (<see cref="PrayerMode.ForMember"/>).
/// </remarks>
// orig: saint-prayer-party R034+0x0000, saint-prayer R034+0x0102, saint-screen-entry R034+0x022C,
//   saint-wrap-up R034+0x06E2, saint-backdrop-load R034+0x0720, saint-screen-paint R034+0x0878,
//   saint-screen-keys R034+0x08D2, saint-odds-line-paint R034+0x09B2, saint-menu-paint R034+0x0AA4,
//   saint-info-paint R034+0x0BC4, saint-text-panel R034+0x0D08, saint-party-panel R034+0x0E04
//   R034+0x0000..0x0E04 (1462:xxxx) matched; call-on-saint
//   R029+0x2180 asm (= saint-prayer-party(who, s, 1), then the card is redrawn);
//   tests: SaintPrayerTests (rules), the headless "saint" step (looks)
// orig: the music: DS:9C3D = thunk 09C0:18F1(5), thunk 09C0:18F1(13) before the screen, thunk 09C0:18F1(DS:9C3D) on every way out;
//   saint-prayer does neither in a battle (DS:907A == 1) and plays back only a kept piece other than -1; tests: MusicTests
// C: the original redraws the whole screen when a hot key's box asks for it (DS:9C46): GameUi.KeyAfterTheMouse does, and the
//   hot keys put back what they cover themselves. Alt-Q is the game-wide hot key (the screen's own
//   0x1000 case, saint-wrap-up then quit, is not reached).
public sealed class SaintPrayerScreen(GameUi ui, PartyPanel panel)
{
    // Colours of the saint pictures' palettes (the screen's gfx colour is 8).
    private const byte TextColor = 8;
    private const byte HighlightColor = 9;
    private const byte DisabledColor = 7;
    private const byte BoxBorder = 1;
    private const byte BoxBackground = 0xFF;

    // The menu: four lines of 8 pixels at (0x94, 0x9E); hover area 148 < x < 318, 158 < y < 190.
    private const int MenuX = 0x94;
    private const int MenuY = 0x9E;
    private const int MenuStep = 8;
    private const int MenuWidth = 0xA9;
    private const int PrayLine = 2;

    // The member list for "Pray now for ...": a 60 × 50 box at (0xFA, 0x8E), rows of 9 pixels.
    private const int BoxX = 0xFA;
    private const int BoxY = 0x8E;
    private const int BoxWidth = 60;
    private const int BoxHeight = 0x32;
    private const int BoxRow = 9;

    private readonly Canvas _canvas = ui.Canvas;
    private readonly TextPainter _text = ui.Painter(2);
    private readonly MessageBox _message = new(ui);
    private Pic? _background;
    private SavedRegion? _box;

    /// <summary>The prayer screen for card scripts and the saints' help for them, wired to a card context.</summary>
    public static void Attach(CardContext context, GameUi ui, PartyPanel panel)
    {
        var screen = new SaintPrayerScreen(ui, panel);
        context.SaintEffects = SaintEffects.Instance;
        context.SaintPrayer = (who, saint) => (int)screen.Pray(context.State, who, saint, PrayerMode.ForParty, context.SaintEffects);
    }

    /// <summary>
    /// Member <paramref name="member"/> prays to <paramref name="saint"/>: the screen until the
    /// player prays or leaves, then the prayer. Returns what the original's caller receives.
    /// </summary>
    // orig: saint-prayer-party R034+0x0000 / saint-prayer R034+0x0102
    public PrayerOutcome Pray(GameState state, int member, int saint, PrayerMode mode, ISaintEffects effects)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var laidOut = ui.OnScreen("SaintPrayerScreen");
        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): none on the saint's page (it opens over the sheet's list)
        using var wheel = ui.UseSelectionList(null);
        // orig: saint-prayer-party always, saint-prayer `if (DS:907A != 1)`: DS:9C3D = music-start(5); music-start(13)
        var music = mode == PrayerMode.ForParty || InBattle?.Invoke() != true;
        if (music)
        {
            ui.SaveMusic();
            ui.PlayMusic(PrayerMusic);
        }
        var saved = _canvas.SaveScreen();
        var prayer = new SaintPrayer(state, member, saint, mode);
        var target = Run(state, prayer);
        if (target is not { } who)
        {
            Leave(saved, state);
            PlayBack(mode, music);
            return PrayerOutcome.Cancelled;
        }
        // orig: saint-prayer: "Saint Call Successful" before the help, "Saint Call Fails" after the extra loss;
        //   saint-prayer-party says nothing. The rolls and the favor spent are the same (SaintPrayer.Pray).
        //   The message is shown from inside SaintPrayer.Pray, at the original's place between the roll and the help.
        var success = prayer.Pray(who, effects,
            mode == PrayerMode.ForMember ? id => _message.Show(ui.Words(id), MessageMilliseconds) : null);
        Leave(saved, state);
        PlayBack(mode, music);
        return prayer.Outcome(success);
    }

    /// <summary>The prayer's music (the piece playing before is kept and played back after).</summary>
    private const int PrayerMusic = 13;

    /// <summary>True inside a battle (DS:907A == 1): a member's prayer then leaves the music alone.</summary>
    public Func<bool>? InBattle { get; init; }

    // orig: saint-prayer-party: music-start(DS:9C3D) on each of its three returns; saint-prayer: `if (DS:907A != 1 && DS:9C3D != -1)`
    //   music-start(DS:9C3D) on both of its returns
    private void PlayBack(PrayerMode mode, bool music)
    {
        if (mode == PrayerMode.ForParty || music && ui.SavedMusic.Value != -1)
        {
            ui.RestoreMusic();
        }
    }

    /// <summary>The original's message wait: 100 timer ticks (root 0000:24BC(msg, 100)).</summary>
    // C: root 0000:24BC is taken to be the framed message box MessageBox shows (60 ticks there).
    private const int MessageMilliseconds = MessageBox.MessageMilliseconds * 100 / 60;

    private void Leave(SavedScreen saved, GameState state)
    {
        _canvas.Restore(saved);
        panel.Draw(_canvas, state.Party);   // the Divine Favor bars show the offer spent (root 0000:1716)
        ui.Present();
    }

    /// <summary>The screen's loop: returns the member prayed for (−1: the leader), or null when the player leaves.</summary>
    // orig: saint-screen-entry R034+0x022C
    private int? Run(GameState state, SaintPrayer prayer)
    {
        var party = state.Party;
        _box = null;
        DrawAll(prayer);
        // orig: R034 saint screen, matched C: the button waited out before the loop; then each pass tests the button's state:
        // with it up the box's and the menu's rows light under the pointer; held over the box or the menu, it is waited out and
        // the row under the pointer after the release counts; held over the member's own row of the party column, the screen
        // returns at once (no wait); then the menu bar and a waiting key, which replaces the mouse's; tests: ScreenInputTests
        ui.WaitForButtonRelease();
        var menuRow = -1;
        var boxRow = -1;
        while (true)
        {
            var key = 0;
            var fromMouse = false;
            var mouse = ui.LaidMouse;
            var (mx, my) = (mouse.X, mouse.Y);
            // (the screen's declared slots: the 1.2 view registry, step 9, the original's numbers)
            var inBox = _box is not null && Slot(SaintPrayerLayout.MemberBox).Contains(mx, my);
            var inMenu = Slot(SaintPrayerLayout.Menu).Contains(mx, my);
            if (inBox && !mouse.Left)
            {
                // orig: rows (y − 142) / 9, highlighted at (0xFB, (row + 16) × 9), 0x3B × 9
                var row = Slot(SaintPrayerLayout.MemberRows).RowOf(my);
                if (row != boxRow)
                {
                    Recolor(MemberRow(boxRow), HighlightColor, TextColor);
                    boxRow = row;
                    Recolor(MemberRow(row), TextColor, HighlightColor);
                }
            }
            else if (inBox)
            {
                // orig: DS:89EA = R029+0x4F76(0, 4, (y − 142) / 9) with the pointer after the release; prays only if row < party-headcount
                // and the slot is used
                // C: the row is a slot number, not a list position: with an empty slot before a member, the list
                //   and the slots disagree, as in the original.
                ui.WaitForButtonRelease();
                var slot = Math.Clamp(Slot(SaintPrayerLayout.MemberRows).RowOf(ui.LaidMouse.Y), 0, 4);
                if (slot < party.Slots.Count && party.Slots[slot].OccupiesSlot)
                {
                    CloseMemberList();
                    return slot;
                }
            }
            else if (inMenu && !mouse.Left)
            {
                var row = Slot(SaintPrayerLayout.MenuRows).RowOf(my);
                if (row != menuRow)
                {
                    Recolor(MenuRow(menuRow, 0), HighlightColor, TextColor);
                    menuRow = row;
                    if (row == PrayLine && prayer.ChoosesMember && _box is null && prayer.CanPray)
                    {
                        Recolor(MenuRow(row, 0), TextColor, HighlightColor);
                        OpenMemberList(party);
                        boxRow = -1;
                    }
                    else
                    {
                        if (row != PrayLine)
                        {
                            CloseMemberList();
                        }
                        // C: the original highlights from x 0x95 here (0x94 above): the first pixel column keeps its colour.
                        Recolor(MenuRow(row, 1), TextColor, HighlightColor);
                    }
                }
            }
            else if (inMenu)
            {
                // C: the row after the release, (y − 158) / 8 truncated toward zero: a row outside 0..3 gives no key
                ui.WaitForButtonRelease();
                fromMouse = true;
                key = Slot(SaintPrayerLayout.MenuRows).RowOf(ui.LaidMouse.Y) switch
                {
                    0 => 0x324D,   // M
                    1 => 0x264C,   // L
                    2 => 0x1950,   // P
                    3 => 0x2044,   // D
                    _ => 0,
                };
            }
            else if (_box is not null)
            {
                CloseMemberList();
            }
            mouse = ui.LaidMouse;
            if (mouse.Left && Slot(SaintPrayerLayout.PartyRows).RowAt(mouse.X, mouse.Y) is var own and >= 0 && own == prayer.Member)
            {
                CloseMemberList();
                return null;
            }
            // C: the menu bar and the hot keys are GameUi.Poll's
            // orig: R034+0x0616: after it `if (DS:9C46) { DS:9C46 = 0; R034+0x0720 and R034+0x0878 again (the picture, the status, the menu, the text); key = 0 }`
            key = ui.KeyAfterTheMouse(key, () => DrawAll(prayer));
            // orig: R034+0x064F: a waiting key replaces the mouse's choice (and AX is then the key, not 0)
            fromMouse = fromMouse && !ui.KeyTaken;
            if (key is Keys.Escape or 0x2044 or 0x2064)
            {
                CloseMemberList();
                return null;
            }
            if (key is 0x1950 or 0x1970 && (fromMouse ? prayer.PraysByMouse : prayer.CanPray))
            {
                CloseMemberList();
                return Who.Leader;
            }
            OnKey(key, prayer);
        }
    }

    /// <summary>More or less favor (the status line is redrawn).</summary>
    // orig: saint-screen-keys R034+0x08D2
    // DORMANT: saint-screen-keys's D case (0x2044/0x2064: redraw the menu) — saint-screen-entry returns on D before calling it.
    private void OnKey(int key, SaintPrayer prayer)
    {
        var redraw = key switch
        {
            0x0C2D or 0x264C or 0x266C or 0x4A2D => prayer.OfferLess(),
            0x0D2B or 0x324D or 0x326D or 0x4E2B => prayer.OfferMore(),
            _ => false,
        };
        if (redraw)
        {
            DrawStatus(prayer);
        }
    }

    // ---- drawing --------------------------------------------------------------------

    private void DrawAll(SaintPrayer prayer)
    {
        LoadBackground(prayer.Saint);
        CopyBackground(0x3C, 0, 0x104, 0xC8);
        DrawStatus(prayer);
        DrawMenu(prayer);
        DrawInfo(prayer.Saint);
        ui.Present();
    }

    /// <summary>The saint's picture: sntback&lt;class&gt;.pic (classes 10..13 use 0, others 1).</summary>
    // orig: saint-backdrop-load R034+0x0720
    // C: an unlisted slot's class is the AX a driver call (root 047C:0568) left before the what-1 call; the default sntback1 is drawn, which is
    //   the picture the original showed (local/batch/b32/a6-saint/after-saint.png).
    private void LoadBackground(int saint)
    {
        // (a played mod's new saint, release 1.3 step R5b, has one of these pictures: its number follows the game's 136)
        var saints = GameData.For(ui.Assets.Files).Saints;
        var picture = (saint >= 0 && saint < saints.Count ? saints[saint].Background : -1) switch
        {
            >= 0 and <= 9 and var n => $"sntback{n}",
            >= 10 and <= 13 => "sntback0",
            _ => "sntback1",
        };
        _background = ui.Assets.PictureExists(picture) ? ui.Assets.Picture(picture) : null;
        if (_background is not null)
        {
            _canvas.UsePalette(_background);
        }
    }

    /// <summary>Puts back a rectangle of the saint's picture.</summary>
    private void CopyBackground(int x, int y, int width, int height)
    {
        if (_background is null)
        {
            _canvas.Fill(x, y, width, height, Palette.Blank);
            return;
        }
        var image = _background.Image;
        for (var row = y; row < y + height && row < image.Height; row++)
        {
            for (var column = x; column < x + width && column < image.Width; column++)
            {
                _canvas[column, row] = image.Pixels[row * image.Width + column];
            }
        }
    }

    /// <summary>"Success: n" and "DF Remaining: nn".</summary>
    // orig: saint-odds-line-paint R034+0x09B2 (it also closes the member list)
    private void DrawStatus(SaintPrayer prayer)
    {
        CloseMemberList();
        CopyBackground(0x9F, 0x93, 0x97, 8);
        _text.Draw(_canvas, 0xDB, 0x93, ui.Format(ScreenTexts.FavorRemaining, prayer.FavorRemaining), TextColor);
        _text.Draw(_canvas, 0x9F, 0x93, ui.Format(ScreenTexts.SuccessChance, prayer.ShownChance), TextColor);
        ui.Present();
    }

    /// <summary>The four lines, their key letter in colour 12; the prayer line grey while the chance is 0.</summary>
    // orig: saint-menu-paint R034+0x0AA4: "\214 M\377ore divine favor is spent" ...
    // C: \214 (0x8C) and \377 are the driver's colour codes (drv+0x0FDC: colour = byte & 0x7F, 0x7F back to the call's colour): the key
    //   letter in colour 12, the rest in the window colour, as "\x8e+\x8f" in the battle panel. checked against asm
    private void DrawMenu(SaintPrayer prayer)
    {
        DrawLine(MenuY, ScreenTexts.MoreFavor, TextColor);
        DrawLine(MenuY + MenuStep, ScreenTexts.LessFavor, TextColor);
        DrawLine(MenuY + 2 * MenuStep, prayer.ChoosesMember ? ScreenTexts.PrayForMember : ScreenTexts.PrayForParty,
            prayer.CanPray ? TextColor : DisabledColor);
        DrawLine(MenuY + 3 * MenuStep, ScreenTexts.DontPray, TextColor);
    }

    // the line's string carries its colour codes: the key letter after 0x8C (colour 12), the rest after 0xFF (the call's colour)
    private void DrawLine(int y, string line, byte color) => _text.Draw(_canvas, MenuX, y, ui.Words(line), color);

    /// <summary>The saint's name with an illuminated capital, the feast day, the description.</summary>
    // orig: saint-info-paint R034+0x0BC4: the name (sprintf of saint-label-table R136+0xF16E) by text-paint-wrapped root 0265:0134 in a column of 0x9A
    //   from (0x94, 4), spacing 8, leading 1, the illuminated capital (icon 1) unless in a battle (DS:907A == 1: icon 0), left-aligned (its
    //   measure, root 0265:084E at R034+0x0BFA, is not used); "Saint Day" (0x4C, 0xAD), "is" (0x62, 0xB5); the date centred in 50 pixels from
    //   0x4B (a width of 0x31 or more counts as 0x32, R034+0x0CB5); the description by text-paint-wrapped in 0x9C from (0x94, 0x25), spacing 8,
    //   leading 1, no capital. Checked against the original's screen (pixel comparison, local/batch/c5uncertain).
    private void DrawInfo(int saint)
    {
        var layout = new CardTextLayout(_text);
        var inBattle = InBattle?.Invoke() == true;
        var nameSettings = new CardTextLayout.Settings
        {
            Color = TextColor,
            Spacing = 8,
            DropCap = inBattle ? null : b => DropCaps.Get(ui.Assets, b),
        };
        if (ui.Language is not null)
        {
            // Not in the original: the 1.1 translations. The name in the pack's words, by codes (the same layout); no pack: the bytes
            layout.Draw(_canvas, Darklands.Core.TextCodes.OfText(ShownSaintName(saint)), 0x94, 4, 0x9A, nameSettings);
        }
        else
        {
            layout.Draw(_canvas, TextPainter.Encode(SaintName(saint)), 0x94, 4, 0x9A, nameSettings);
        }
        _text.Draw(_canvas, 0x4C, 0xAD, ui.Words(ScreenTexts.SaintDay), TextColor);
        _text.Draw(_canvas, 0x62, 0xB5, ui.Words(ScreenTexts.SaintDayIs), TextColor);
        // DIVERGENCE (undefined-register): an unlisted slot's feast day is the AX the "is" drawing (root 047C:055A) leaves before the what-0
        //   call (the original showed April 17); no date is drawn. Its description is DARKLAND.SNT read at -359 (past the file's end): the buffer
        //   keeps the last saint screen's text, empty before any; empty here.
        // (the layer's saints: a played mod's new saints follow the game's 136, release 1.3 step R5b)
        var all = GameData.For(ui.Assets.Files).Saints;
        if (saint < 0 || saint >= all.Count)
        {
            return;
        }
        var day = all[saint].FeastDay;
        var date = $"{ui.Word(Darklands.Content.Formats.Text.Strings.OriginalWords.MonthNames, Quests.MonthOf(day))} {Quests.DayOfMonth(day)}";
        var measured = _text.Measure(date);
        var width = measured < 0x31 ? measured : 0x32;
        _text.Draw(_canvas, (0x32 - width) / 2 + 0x4B, 0xBD, date, TextColor);
        var description = ui.Assets.SaintDescription(saint);
        var descriptionSettings = new CardTextLayout.Settings { Color = TextColor, Spacing = 8 };
        if (ui.Language is not null)
        {
            // Not in the original: the 1.1.3 translations. The description in the pack's words, by codes (the same layout); no pack: the bytes
            layout.Draw(_canvas, Darklands.Core.TextCodes.OfText(ui.SaintDescription(saint, description)), 0x94, 0x25, 0x9C, descriptionSettings);
        }
        else
        {
            layout.Draw(_canvas, TextPainter.Encode(description), 0x94, 0x25, 0x9C, descriptionSettings);
        }
    }

    /// <summary>The saint's full name (saint-label-table R136+0xF16E, from DARKLAND.LST).</summary>
    // C: saint-label-table follows virtue-label-table (the formulas' full names, CardContext.NameToSlot) in DGROUP, so slot -1 is the last
    //   formula's full name ("Raimundus L's Firewall" in the stock list, as the original's screen shows it).
    private string SaintName(int saint)
    {
        var list = GameData.For(ui.Assets.Files).World.Items;
        return saint >= 0 && saint < list.Saints.Count ? list.Saints[saint].FullName
            : saint == -1 && list.Formulae.Count > 0 ? list.Formulae[^1].FullName
            : "";
    }

    // the name as the pack gives it (a saint's, or slot -1's: the last formula's)
    private string ShownSaintName(int saint)
    {
        var original = SaintName(saint);
        var formulae = GameData.For(ui.Assets.Files).World.Items.Formulae;
        return saint >= 0 ? ui.SaintName(saint, original)
            : saint == -1 && formulae.Count > 0 ? ui.FormulaName(formulae.Count - 1, original)
            : original;
    }

    // ---- the member list --------------------------------------------------------------

    /// <summary>The present members' names, one per row, in a framed box.</summary>
    // orig: saint-party-panel R034+0x0E04 and saint-text-panel R034+0x0D08
    private void OpenMemberList(Party party)
    {
        CloseMemberList();
        _box = _canvas.Save(BoxX, BoxY, BoxWidth, BoxHeight);
        _canvas.Fill(BoxX, BoxY, BoxWidth, BoxHeight, BoxBackground);
        var right = BoxX + BoxWidth - 1;
        _canvas.Fill(BoxX, BoxY, BoxWidth, 1, BoxBorder);
        _canvas.Fill(BoxX, 0xBF, BoxWidth, 1, BoxBorder);
        _canvas.Fill(BoxX, BoxY, 1, 0xBF - BoxY + 1, BoxBorder);
        _canvas.Fill(right, BoxY, 1, 0xBF - BoxY + 1, BoxBorder);
        // orig: R034+0x0E04 joins the short names (+0x3E of each record whose status is not 0, in slot order) with newlines (the last
        //   one cut off) and R034+0x0D08 draws them by text-paint-wrapped root 0265:0134 in a column of 0x3C - 8 from (0xFF, 0x91), spacing the
        //   font's height (root 047C:051B), leading 0, the window colour 8: a name wider than the column wraps onto the next row and moves
        //   the names after it down. Checked against the original's screen (pixel comparison, local/batch/c5uncertain).
        new CardTextLayout(_text).Draw(_canvas, TextPainter.Encode(MemberListText(party)), 0xFF, 0x91, BoxWidth - 8,
            new CardTextLayout.Settings { Color = TextColor, Leading = 0 });
        ui.Present();
    }

    /// <summary>The member list's text: the present members' short names in slot order, one per line.</summary>
    // orig: R034+0x0E04 (the short name +0x3E of each record whose status byte DS:9C69 + 0x80 * slot is not 0; the last newline cut off)
    public static string MemberListText(Party party) => string.Join('\n', party.Slots.Where(m => m.OccupiesSlot).Select(m => m.ShortName));

    private void CloseMemberList()
    {
        if (_box is not null)
        {
            _canvas.Restore(_box);
            _box = null;
            ui.Present();
        }
    }

    private Darklands.Localization.SlotLayout Slot(DeclaredSlot slot) => ui.Slot(SaintPrayerLayout.Screen, slot);

    // a member's row in the box: two pixels into the row, the highlight's width, a row high
    private (int X, int Y, int Width, int Height) MemberRow(int row)
    {
        var rows = Slot(SaintPrayerLayout.MemberRows);
        return (rows.X ?? 0, (rows.Y ?? 0) + row * (rows.RowHeight ?? 0) + 2, rows.Width ?? 0, rows.RowHeight ?? 0);
    }

    // a menu row, from the rows' left edge (+ dx: the original's one-pixel shift of one highlight)
    private (int X, int Y, int Width, int Height) MenuRow(int row, int dx)
    {
        var rows = Slot(SaintPrayerLayout.MenuRows);
        return ((rows.X ?? 0) + dx, (rows.Y ?? 0) + row * (rows.RowHeight ?? 0), rows.Width ?? 0, rows.RowHeight ?? 0);
    }

    private void Recolor((int X, int Y, int Width, int Height) box, byte from, byte to) => Recolor(box.X, box.Y, box.Width, box.Height, from, to);

    private void Recolor(int x, int y, int width, int height, byte from, byte to)
    {
        if (y >= 0)
        {
            ui.Recolor(x, y, width, height, from, to);
        }
    }
}
