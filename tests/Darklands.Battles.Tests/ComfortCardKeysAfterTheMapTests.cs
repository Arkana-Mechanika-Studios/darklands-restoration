using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// GitHub issue 11, senner007's second report: with the Comfort interface's card menu keys the hand stood just past a city card's
/// widest line, but once the party had left the city and come back it stood 5 pixels nearer the line, on its last letters. The map
/// sets the pointer's hot spot to (5, 0) and the card engine never puts it back (as in the original), so the hand was drawn 5 pixels
/// left of the pointer. A player's game now draws the hand at the pointer once the map is left
/// (OriginalBehaviour.FixPointerHotSpotAfterTheMap), so the keys put the pointer, and the hand, where they did before the map. Classic
/// keeps the original's keys, which do not look at the hot spot. (The same in an item or saint box: ComfortCardKeysBoxTests.)
/// </summary>
/// <remarks>
/// Each pass sets what it relies on itself: the card ($CityE00, the city gate, picture 4), every line offered, and the pointer off
/// the menu before the card comes up. The map is the real overland screen, run for a few frames. Like the suite's other tests on
/// the game's files, these pass without checking anything when no game folder is found (GameFolder.Files is null): this xunit
/// version has no runtime skip.
/// </remarks>
public sealed class ComfortCardKeysAfterTheMapTests
{
    /// <summary>Pixels between the end of the widest line and the tip of the hand (CardScreen.PointerGap).</summary>
    private const int PointerGap = 3;

    /// <summary>What one pass over the city gate card saw.</summary>
    /// <param name="Start">Where the player put the pointer before the key (null: it stayed off the menu).</param>
    /// <param name="Pointer">The pointer after the key, where the game put it.</param>
    /// <param name="Hand">Where the hand was drawn: the pointer less the drawn hot spot.</param>
    /// <param name="WidestLineEnd">The column just past the menu's widest line (its words' right end).</param>
    private sealed record Pass((int X, int Y)? Start, (int X, int Y) Pointer, (int X, int Y) Hand, int WidestLineEnd);

    /// <summary>The game's pieces a test plays with: one interface, so the hot spot the map leaves is there for the next card.</summary>
    private sealed record Game(CardMenuPlayerHost Host, GameUi Ui, GameState State, WorldData World, GameFiles Files);

    /// <summary>
    /// A new game in its first city, with the card menu keys on (Comfort) or off (Classic), on the Original rules a player plays;
    /// null without the game's files.
    /// </summary>
    private static Game? NewGameInTheCity(bool keys)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var world = WorldData.Load(files);
        var host = new CardMenuPlayerHost();
        var ui = new GameUi(host, new GameAssets(files)) { KeyboardCardMenus = keys };
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        state.Behaviour = OriginalBehaviour.Of(RulePreset.Original);
        return new Game(host, ui, state, world, files);
    }

    /// <summary>
    /// Plays $CityE00 with every line offered. The pointer starts off the menu (5, 5); with <paramref name="onTheFirstLine"/> the
    /// player puts it on the first line once the menu is up, as a hand does (Classic's keys need it over a line). Then ↓, and Enter
    /// once the key has been carried out.
    /// </summary>
    private static Pass PlayTheGateCard(Game game, bool onTheFirstLine = false)
    {
        var (host, ui) = (game.Host, game.Ui);
        Pass? seen = null;
        (int X, int Y)? start = null;
        var placed = !onTheFirstLine;
        var pressedDown = false;
        host.MovePointer(5, 5);
        host.Next = () =>
        {
            if (ui.CommandTargets is null)
            {
                // the card's text first: Enter passes it
                return (Keys.Enter, null);
            }
            if (!placed)
            {
                placed = true;
                start = CardScreen.OptionPoint(0);
                return (0, new MouseState(start!.Value.X, start.Value.Y, MouseButtons.None));
            }
            if (!pressedDown)
            {
                pressedDown = true;
                return (Keys.Down, null);
            }
            var pointer = (ui.Mouse.X, ui.Mouse.Y);
            var widest = CardScreen.WordsOnTheMenu().Max(words => words.X + words.Width);
            seen = new Pass(start, pointer, (pointer.X - ui.DrawnHotSpot.X, pointer.Y - ui.DrawnHotSpot.Y), widest);
            return (Keys.Enter, null);
        };
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        context = new CardContext(game.State, game.World, screen);
        screen.Show("$CityE00", PictureNames.Of(4));
        screen.Choose(0, Enumerable.Repeat(OptionState.Enabled, 10).ToList());
        Assert.False(host.QuitRequested, "the menu never chose");
        return seen ?? throw new InvalidOperationException("the key was never carried out");
    }

    /// <summary>Out of the city onto the overland map for a few frames, which sets the pointer's hot spot, and back.</summary>
    private static void LeaveForTheMap(Game game)
    {
        game.Host.FramesLeft = 30;
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(game.Files.Read("DARKLAND.MAP")), game.State.Locations);
        try
        {
            new OverlandScreen(game.Ui, new PartyPanel(game.Ui.Assets), map).Travel(game.State);
        }
        catch (QuitGameException)
        {
            // the host quit to leave the map, which has no way out of its own
        }
        game.Host.FramesLeft = null;
        game.Host.QuitRequested = false;
    }

    [Fact]
    public void AfterLeavingTheCityTheHandStandsWhereItStoodBefore()
    {
        if (NewGameInTheCity(keys: true) is not { } game)
        {
            return;
        }

        // the city's card, as the game starts: the hot spot is (0, 0)
        Assert.Equal((0, 0), game.Ui.PointerHotSpot);
        var before = PlayTheGateCard(game);

        LeaveForTheMap(game);
        // the game keeps the map's hot spot; the hand is drawn at the pointer
        Assert.Equal((5, 0), game.Ui.PointerHotSpot);
        Assert.Equal((0, 0), game.Ui.DrawnHotSpot);
        var after = PlayTheGateCard(game);

        Assert.Equal(before.Pointer, after.Pointer);
        Assert.Equal(before.Hand, after.Hand);
        // and where the keys mean it: past the widest line by the gap, so the hand covers none of its letters
        Assert.True(after.Hand.X >= after.WidestLineEnd + PointerGap,
            $"the hand at column {after.Hand.X}, the widest line ends at {after.WidestLineEnd}");
    }

    /// <summary>
    /// Classic has the original's keys: with the pointer on the first line, ↓ moves it down a line and keeps its column; the hot
    /// spot the map leaves changes nothing there.
    /// </summary>
    [Fact]
    public void ClassicKeysAreTheSameAfterTheMap()
    {
        if (NewGameInTheCity(keys: false) is not { } game)
        {
            return;
        }
        var before = PlayTheGateCard(game, onTheFirstLine: true);

        LeaveForTheMap(game);
        Assert.Equal((5, 0), game.Ui.PointerHotSpot);
        var after = PlayTheGateCard(game, onTheFirstLine: true);

        Assert.Equal(before.Pointer, after.Pointer);
        Assert.Equal(after.Start!.Value.X, after.Pointer.X);
        Assert.True(after.Pointer.Y > after.Start.Value.Y, "the pointer did not go down a line");
    }
}
