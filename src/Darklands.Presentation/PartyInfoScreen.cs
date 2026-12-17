using Darklands.Cards;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Darklands.Core.World;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

// orig: R034+0x0EE6 (party-info-screen) R034+0x0EE6 (1550:0006) matched; tests: none (visual, headless)
// DIVERGENCE: party-info-screen-close (R034+0x119C) marks the party icons for redrawing; here GameScreens2 puts the earlier screen back.
/// <summary>
/// The party information screen (F6): fame, the time and date, where the party is, its
/// wealth and a small map. Pointing at the map names the nearest town, its size and the
/// party's standing there; Tab and Shift-Tab step through the towns. Any other key or a click
/// leaves.
/// </summary>
public sealed class PartyInfoScreen(GameUi ui, PartyPanel panel)
{
    private const byte ShadowColor = 0xBF;
    private const byte TitleColor = 5;
    private const byte TextColor = 14;
    private const int ShiftTab = 0x0F00;

    /// <summary>The small map: its window on the screen and where the world map's corner lands on it.</summary>
    private const int MapLeft = 0xC6;
    private const int MapTop = 0x4A;
    private const int MapRight = 0x140;
    private const int MapBottom = 0xC3;

    /// <summary>The town box above the map.</summary>
    private const int TownBoxX = 0xC8;
    private const int TownBoxY = 0x12;
    private const int TownCenterX = 0x102;

    private SavedScreen _back = null!;
    private int _nextTabCity;
    private (int X, int Y)[]? _townDots;

    // orig: R034+0x0EE6 and R034+0x11BC (background, fonts 1)
    /// <summary>The F6 party information screen: the pointer over the small map names the nearest town, Tab and Shift-Tab step through the towns, any other key or the left button leaves.</summary>
    public void Show(GameState state)
    {
        // its texts as a translation pack lays them out (interface/layout.json), its hit tests and highlights with them
        using var laidOut = ui.OnScreen("PartyInfoScreen");
        // orig: R034+0x0F2D: pointer-shape-set(0, 0, DS:9C42) before the screen is drawn (GameUi.PointerHotSpot: F6 on the map leaves the
        //   map's (5, 0) behind); tests: PointerHotSpotTests
        (ui.PointerHotSpot, ui.PointerShape) = ((0, 0), null);
        var canvas = ui.Canvas;
        _nextTabCity = state.InCity ? state.CurrentLocation : LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y);
        _back = ScreenDrawing.DrawBackground(ui, panel, state.Party, "ptystats");
        // the towns' dots as the picture draws them (before the party marker covers one): the pointer's towns in the player's game
        _townDots = state.Behaviour.FixPartyInfoTownHover ? TownDots(state) : null;
        DrawPartyMarker(state);
        DrawWealthAndPlace(state);
        DrawTitles(state.Party.Fame);
        _back = canvas.SaveScreen();
        ScreenDrawing.WaitForRelease(ui);
        var shown = -2;
        while (true)
        {
            var mouse = ui.LaidMouse;
            if (mouse.X > MapLeft && mouse.X < MapRight && mouse.Y > MapTop && mouse.Y < MapBottom)
            {
                // orig: R034+0x0EE6 the map's pointer test: R034+0x1A86 at (x - 3, y + 3) of the map, scaled x × 327 / 118, y × 931 / 106
                // BUG: OriginalBehaviour.FixPartyInfoTownHover - the town under the pointer is sought with another scale than the
                //   party marker's (118 against 116 across) and 3 pixels off the pointer, within 10 of the map's distance, while the
                //   dots are part of the picture, drawn by hand: the small place that reveals a town drifts off its dot, and with the
                //   tip of the hand on its dot 19 of the 92 towns show nothing or a neighbour (Erfurt, Wien, Muenchen, Strassburg...:
                //   GitHub issue 8). PartyInfoTownHoverTests. Fixed (an evident display fix, every player game): the dots are found in
                //   the picture (SmallMapDots), and the town whose dot is nearest the tip of the hand, within 4 pixels, is shown.
                var town = _townDots is { } dots
                    ? SmallMapDots.TownAt(dots, mouse.X + SmallMapDots.TipDx, mouse.Y + SmallMapDots.TipDy)
                    : TownUnder(state, mouse.X - MapLeft - 3, mouse.Y - MapTop + 3);
                if (town != shown && town != -1)
                {
                    shown = town;
                    DescribeTown(state, town, 0x78, 0x34, OriginalWords.TownSizes, "exe:DS:3653", "exe:DS:3659");
                }
                else if (town == -1 && shown != -1)
                {
                    canvas.CopyFrom(_back, TownBoxX, TownBoxY, 0x78, 0x34);
                    shown = -1;
                }
            }
            // orig: R034+0x0EE6 matched. Poll with root 047C:073D and read a pending key with root 047C:0744. With the left button up,
            // wait for input or pass Tab (0x0F09) and Shift-Tab (0x0F00) to R034+0x144C. Otherwise close via R034+0x119C (no menu bar or hot keys,
            // the button is a level test: held, the screen closes, Tab or not); tests: ScreenInputTests
            // C: hosts may not deliver Shift-Tab as 0x0F00 (the BIOS code); then only Tab steps.
            var key = ui.PollKeyOnly();
            if ((key == 0 || key == Keys.Tab || key == ShiftTab) && !ui.LaidMouse.Left)
            {
                if (key != 0)
                {
                    StepToTown(state, key == ShiftTab);
                }
                continue;
            }
            // orig: R034+0x119C: the button waited out (R034+0x11A2), then the release count cleared (R034+0x11B1)
            ui.WaitForButtonRelease();
            ui.TakeLeftReleases();
            return;
        }
    }

    // orig: R034+0x144C (1550:056C) matched
    // C: case 0x0F00 subtracts 2 and falls through into the Tab case, which shows the town and then advances the counter.
    // DIVERGENCE: the original also moves the mouse pointer onto the town (pointer-move); the host owns the pointer here.
    /// <summary>Tab marks the next town, Shift-Tab the one before (the counter runs one ahead, as in the game).</summary>
    private void StepToTown(GameState state, bool back)
    {
        if (back && (_nextTabCity -= 2) < 0)
        {
            _nextTabCity = Location.CityCount - 1;
        }
        DescribeTown(state, _nextTabCity, 0x7A, 0x32, OriginalWords.TownSizesTab, "exe:DS:3746", "exe:DS:374C");
        if (++_nextTabCity >= Location.CityCount)
        {
            _nextTabCity = 0;
        }
    }

    // orig: inline in R034+0x0EE6 (the pointer) and R034+0x144C (Tab): each reads its own copy of the size words (OriginalWords.TownSizes, TownSizesTab)
    // the pointer's path (R034+0x0EE6) and Tab's (R034+0x144C) each load their own "Rep: " and "(%Fd)"
    private void DescribeTown(GameState state, int town, int clearWidth, int clearHeight, WordTable sizeWords, string rep, string reputation)
    {
        var words = ui.Assets.Words;
        ui.Canvas.CopyFrom(_back, TownBoxX, TownBoxY, clearWidth, clearHeight);
        var place = state.Locations[town];
        ScreenDrawing.Centered(ui, TownCenterX, 0x22, ui.PlaceName(place), TextColor);
        ScreenDrawing.Centered(ui, TownCenterX, 0x2C, ui.Word(sizeWords, PartyStanding.SizeClass(place.Size)), TextColor);
        ScreenDrawing.Centered(ui, TownCenterX, 0x36, ui.Words(rep) + ui.Word(OriginalWords.StandingWords, PartyStanding.StandingBand(state, town)), TextColor);
        ScreenDrawing.Centered(ui, TownCenterX, 0x40, ui.Format(reputation, place.Reputation), TextColor);
    }

    // orig: the scaling of R034+0x1A86: x × 327 / 118, y × 931 / 106 in 32-bit
    /// <summary>The town near a point of the small map (pixels from its corner).</summary>
    private static int TownUnder(GameState state, int x, int y) =>
        PartyStanding.NearestTown(state, (int)((long)x * 327 / 118), (int)((long)y * 931 / 106));

    /// <summary>Each town's dot on the small map as the screen's picture draws it (OriginalBehaviour.FixPartyInfoTownHover).</summary>
    private (int X, int Y)[] TownDots(GameState state) =>
        SmallMapDots.Match(SmallMapDots.Towns(state), SmallMapDots.FindDots(ui.Canvas, MapLeft, MapTop, MapRight, MapBottom),
            116.0 / 327, 0xC8, 106.0 / 931, 0x46);

    // orig: R034+0x19D0 (1550:0AF0) matched: maploctr at (116x/327 + 0xC8, 106y/931 + 0x46), the location's place or the party's map position
    private void DrawPartyMarker(GameState state)
    {
        var (x, y) = state.Here is { } place ? (place.X, place.Y) : (state.MapPosition.X, state.MapPosition.Y);
        ScreenDrawing.Overlay(ui, "maploctr", (int)(116L * x / 327) + 0xC8, (int)(106L * y / 931) + 0x46);
    }

    // orig: R034+0x166E (1550:078E) matched
    // C: the town test is location-now != -1 && location-now < 0x5C here, but location-now <= 0x5C when party-info-screen picks the first town for Tab (location 92 counts there).
    private void DrawWealthAndPlace(GameState state)
    {
        var text = ui.Text;
        var canvas = ui.Canvas;
        var date = state.Date;
        ScreenDrawing.Centered(ui, 0x60, 0x40, ui.Word(OriginalWords.BellNames, TimeOfDay.Band(date.Hour)), TextColor);
        text.Draw(canvas, 0x58, 0x48, date.Hour.ToString(Invariant), TextColor);
        ScreenDrawing.Centered(ui, 0xA0, 0x40, ui.Word(OriginalWords.MonthNames, date.Month), TextColor);
        text.Draw(canvas, 0x98, 0x48, date.Day.ToString(Invariant), TextColor);
        if (state.InCity)
        {
            text.Draw(canvas, 0x48, 0x6F, ui.PlaceName(state.Here!), TextColor);
        }
        else
        {
            var near = LocationRules.NearestCity(state, state.MapPosition.X, state.MapPosition.Y);
            var town = state.Locations[near];
            var direction = PartyStanding.Direction(town.X, town.Y, state.MapPosition.X, state.MapPosition.Y);
            text.Draw(canvas, 0x46, 0x6F, ui.Format("exe:DS:3752", ui.Word(OriginalWords.Directions, direction)), TextColor);  // "%Fs of "
            text.Draw(canvas, 0x48, 0x78, ui.PlaceName(town), TextColor);
        }
        var purse = state.Party.Purse;
        // "%d Florins" (DS:375A), "%d Groschen", "%d Pfenniges", "(%ld) Total", the bank's "%d Florins" (DS:378A), "%d PhStone"
        text.Draw(canvas, 0x43, 0x9D, ui.Format("exe:DS:375A", purse.Florins), TextColor);
        text.Draw(canvas, 0x43, 0xA5, ui.Format("exe:DS:3765", purse.Groschen), TextColor);
        text.Draw(canvas, 0x43, 0xAD, ui.Format("exe:DS:3771", purse.Pfennigs), TextColor);
        text.Draw(canvas, 0x43, 0xB5, ui.Format("exe:DS:377E", purse.TotalPfennigs), TextColor);
        text.Draw(canvas, 0x84, 0x9D, ui.Format("exe:DS:378A", state.Party.BankNotes.Florins), TextColor);
        text.Draw(canvas, 0x84, 0xAD, ui.Format("exe:DS:3795", state.Party.PhilosophersStone), TextColor);
        if (state.InCity)
        {
            text.Draw(canvas, 0x84, 0x6F, ui.Word(OriginalWords.StandingWords, PartyStanding.StandingBand(state, state.CurrentLocation)), TextColor);
            text.Draw(canvas, 0x8E, 0x77, ui.Format("exe:DS:37A0", state.Here!.Reputation), TextColor);  // "(%Fd)"
        }
    }

    // orig: R034+0x11DC (1550:02FC) matched
    /// <summary>The headings, drawn twice: a shadow one pixel lower right, then the title colour.</summary>
    private void DrawTitles(int fame)
    {
        var title = ui.Word(OriginalWords.FameTitles, PartyStanding.FameRank(fame));
        // orig: text-width-measure R034+0x1B3C (1550:0C5C) matched: the sum of glyph-width(c, screen-window-font)
        //   over the string, as Measure in the current font; also centres the town lines at TownCenterX (0x102 - width / 2).
        var width = ui.Text.Measure(title);
        // each pass loads its own copies: the shadow DS:3671.., the titles DS:36C8.. (PARTY INFORMATION, MAP INFORMATION, PARTY FAME, TIME,
        //   DATE, LOCATION, WEALTH, NOTES, LOCAL REP)
        string[] shadow = ["exe:DS:3671", "exe:DS:3683", "exe:DS:3693", "exe:DS:369E", "exe:DS:36A3", "exe:DS:36A8", "exe:DS:36B1", "exe:DS:36B8", "exe:DS:36BE"];
        string[] titles = ["exe:DS:36C8", "exe:DS:36DA", "exe:DS:36EA", "exe:DS:36F5", "exe:DS:36FA", "exe:DS:36FF", "exe:DS:3708", "exe:DS:370F", "exe:DS:3715"];
        (int X, int Y, string Text)[] Headings(string[] keys) =>
        [
            (0x85, 5, ui.Words(keys[0])), (0xD6, 0x12, ui.Words(keys[1])), (0x6A, 0x12, ui.Words(keys[2])),
            (0x82 - width / 2, 0x1A, title), (0x7F, 0x22, fame.ToString(Invariant)), (0x53, 0x30, ui.Words(keys[3])),
            (0x94, 0x30, ui.Words(keys[4])), (0x4A, 0x5F, ui.Words(keys[5])), (0x4B, 0x8D, ui.Words(keys[6])), (0x88, 0x8D, ui.Words(keys[7])),
            (0x88, 0x5F, ui.Words(keys[8])),
        ];
        foreach (var (x, y, text) in Headings(shadow))
        {
            ui.Text.Draw(ui.Canvas, x + 1, y + 1, text, ShadowColor);
        }
        foreach (var (x, y, text) in Headings(titles))
        {
            ui.Text.Draw(ui.Canvas, x, y, text, TitleColor);
        }
    }

    private static readonly System.Globalization.CultureInfo Invariant = System.Globalization.CultureInfo.InvariantCulture;
}
