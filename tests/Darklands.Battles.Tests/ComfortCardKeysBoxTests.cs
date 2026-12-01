using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// GitHub issue 15 (senner007, who also wrote the fix): with the Comfort interface's card menu keys, a card's item and saint boxes
/// (the lists a potion or saint line opens beside itself) could not be reached by the keys: ↑ / ↓ moved only along the menu and left
/// the box up beside another line. Now ↓ onto the line opens its box, ↓ again lights the box's first entry wherever the hand stands
/// (also on a card whose lines end left of the box) and ↑ / ↓ go round its entries; ← leaves the box for the menu's next line and ↑
/// with no entry lit for the line above. Each key only points, as the player's hand would, so a choice by the keys is the one a click
/// makes. Classic keeps the original's keys.
/// </summary>
/// <remarks>
/// The cards: $Polit01 (the handbill thugs, card 0x37), whose long menu lines reach under the potion line's box, and $Witcd16 (the
/// demon prince, card 0x138), whose short lines end left of it. The leader carries two of the card's potions, so the box has more
/// than one entry; the saint lines are left out.
/// </remarks>
public sealed class ComfortCardKeysBoxTests
{
    /// <summary>
    /// A card's menu with a potion line: its name and picture, the potions its box offers (its script's SetCardItems), the potion
    /// line's option and the options left out of the menu.
    /// </summary>
    private sealed record PotionCard(string Name, int Picture, int[] Potions, int PotionOption, int[] LeftOut);

    /// <summary>$Polit01 (HandbillThugs_Polit01): the potion line is line 4; the saint line 5 is left out.</summary>
    private static readonly PotionCard HandbillThugs = new("$Polit01", 33, [0x68, 0x60, 0x65, 0x61], 4, [5]);

    /// <summary>$Witcd16 (DemonPrinceAndTheSealedBook): the saint line 0 is left out, the potion line is line 1.</summary>
    private static readonly PotionCard DemonPrince = new("$Witcd16", 134, [0x5F, 0x67, 0x64, 0x62], 1, [0]);

    /// <summary>The potion line's option on $Polit01.</summary>
    private const int PotionOption = 4;

    /// <summary>The option of $Polit01's menu line after the potion line (the saint line being left out).</summary>
    private const int LineAfterThePotions = 6;

    /// <summary>One play of the menu: the host, the interface and the card's context, and what the player reads off the screen.</summary>
    private sealed class Run
    {
        public required CardMenuPlayerHost Host { get; init; }
        public required GameUi Ui { get; init; }
        public CardContext Context { get; set; } = null!;

        /// <summary>Whether the card's menu is up (its line targets are set).</summary>
        public bool InMenu => Ui.CommandTargets is not null;

        /// <summary>Whether an item or saint box is up: the line targets are then the box's, not the menu's.</summary>
        public bool BoxUp => Ui.CommandTargets is { } lines && lines(0) is { } first && first != CardScreen.OptionPoint(0);

        /// <summary>Whether the pointer is in the box (the menu then works on the box's lines).</summary>
        public bool InBox => Context.MenuBox != PopupBox.None;

        /// <summary>The number of lines of the list the line targets name.</summary>
        public int TargetLines => Enumerable.Range(0, 64).TakeWhile(n => Ui.CommandTargets?.Invoke(n) is not null).Count();
    }

    /// <summary>
    /// The menu of <paramref name="card"/> ($Polit01 by default), every line offered but those left out, played by
    /// <paramref name="player"/>: the option chosen and the box's member, slot and kind it left; null without the game's files.
    /// <paramref name="hotSpot"/> is the pointer's hot spot the card starts with: (0, 0) as after a load, or (5, 0) as the overland
    /// map leaves it.
    /// </summary>
    private static (int Option, int Member, int Slot, PopupBox Box)? Play(bool keys, Func<Run, (int Key, MouseState? Mouse)?> player, PotionCard? card = null,
        (int X, int Y) hotSpot = default)
    {
        card ??= HandbillThugs;
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var world = WorldData.Load(files);
        var host = new CardMenuPlayerHost();
        var run = new Run { Host = host, Ui = new GameUi(host, new GameAssets(files)) { KeyboardCardMenus = keys, PointerHotSpot = hotSpot } };
        // the card's text comes first: Enter passes it, then the player plays the menu
        host.Next = () => run.InMenu ? player(run) : (Keys.Enter, null);
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        // the potion line's box lists, per member, the card's potions the member carries: the leader gets the first two of them
        Inventory.Add(state, 0, card.Potions[0]);
        Inventory.Add(state, 0, card.Potions[1]);
        var screen = new CardScreen(run.Ui, () => run.Context, new PartyPanel(run.Ui.Assets));
        run.Context = new CardContext(state, world, screen);
        run.Context.SetCardItems(card.Potions);
        screen.Show(card.Name, PictureNames.Of(card.Picture));
        var options = Enumerable.Repeat(OptionState.Enabled, 10).ToList();
        foreach (var leftOut in card.LeftOut)
        {
            options[leftOut] = OptionState.Hidden;
        }
        var chosen = screen.Choose(0, options);
        Assert.False(host.QuitRequested, "the menu never chose");
        return (chosen, run.Context.MenuMember, run.Context.MenuSlot, run.Context.MenuBox);
    }

    /// <summary>↓ from off the lines until the potion line's box is up; null once it is.</summary>
    private static (int Key, MouseState? Mouse)? DownToTheBox(Run run) => run.BoxUp ? null : (Keys.Down, null);

    [Fact]
    public void DownGoesIntoTheBoxAndEnterTakesItsEntryAsAClickDoes()
    {
        // the keys: ↓ until the potion line's box is up, ↓ once more onto the box's first entry, Enter
        var intoTheBox = false;
        var byKeys = Play(keys: true, run =>
        {
            if (DownToTheBox(run) is { } down && !intoTheBox)
            {
                return down;
            }
            if (!intoTheBox)
            {
                intoTheBox = true;
                return (Keys.Down, null);
            }
            return run.InBox ? (Keys.Enter, null) : null;
        });

        // the player's hand: onto each line in turn until the potion line's box is up, then onto the box's first entry and a click there
        var line = 0;
        var clicks = new Queue<MouseButtons>([MouseButtons.None, MouseButtons.Left, MouseButtons.None]);
        var byClick = Play(keys: false, run =>
        {
            if (!run.BoxUp)
            {
                return CardScreen.OptionPoint(line++) is var (x, y) ? (0, new MouseState(x, y, MouseButtons.None)) : null;
            }
            var (boxX, boxY) = run.Ui.CommandTargets!(0)!.Value;
            return clicks.TryDequeue(out var buttons) ? (0, new MouseState(boxX, boxY, buttons)) : null;
        });
        if (byKeys is null || byClick is null)
        {
            return;
        }
        Assert.Equal(PotionOption, byKeys.Value.Option);
        Assert.Equal(PopupBox.Items, byKeys.Value.Box);
        Assert.Equal((byClick.Value.Option, byClick.Value.Member, byClick.Value.Slot), (byKeys.Value.Option, byKeys.Value.Member, byKeys.Value.Slot));
    }

    [Fact]
    public void DownInTheBoxGoesRoundItsEntries()
    {
        var step = 0;
        var boxLines = 0;
        var walked = 0;
        var result = Play(keys: true, run =>
        {
            switch (step)
            {
                case 0 when DownToTheBox(run) is { } down:
                    return down;
                case 0:
                    boxLines = run.TargetLines;
                    step = 1;
                    return null;
                case 1 when walked <= boxLines:
                    // onto the first entry, through the others, and once more past the last: round to the first again
                    walked++;
                    return (Keys.Down, null);
                default:
                    Assert.True(run.InBox);
                    return (Keys.Enter, null);
            }
        });
        if (result is null)
        {
            return;
        }
        Assert.True(boxLines >= 2, $"{boxLines} entries in the box");
        Assert.Equal((PotionOption, 0, 0, PopupBox.Items), (result.Value.Option, result.Value.Member, result.Value.Slot, result.Value.Box));
    }

    [Fact]
    public void UpWithNoEntryLitLeavesTheBoxForTheLineAbove()
    {
        var step = 0;
        var result = Play(keys: true, run =>
        {
            switch (step)
            {
                case 0 when DownToTheBox(run) is { } down:
                    return down;
                case 0:
                    step = 1;
                    return (Keys.Up, null);
                default:
                    Assert.False(run.BoxUp);
                    return (Keys.Enter, null);
            }
        });
        if (result is null)
        {
            return;
        }
        Assert.Equal((PotionOption - 1, PopupBox.None), (result.Value.Option, result.Value.Box));
    }

    /// <summary>
    /// ← from an entry of the box closes the box and goes on to the menu's next line; the choice there is the main line's, with no
    /// box left over for the card's next round.
    /// </summary>
    [Fact]
    public void LeftLeavesTheBoxForTheNextLine()
    {
        var keys = new Queue<int>([Keys.Down, Keys.Left]);
        var step = 0;
        var wasInTheBox = false;
        var result = Play(keys: true, run =>
        {
            if (step == 0 && DownToTheBox(run) is { } down)
            {
                return down;
            }
            step = 1;
            wasInTheBox |= run.InBox;
            if (keys.TryDequeue(out var key))
            {
                return (key, null);
            }
            Assert.False(run.BoxUp);
            return (Keys.Enter, null);
        });
        if (result is null)
        {
            return;
        }
        Assert.True(wasInTheBox);
        Assert.Equal((LineAfterThePotions, PopupBox.None), (result.Value.Option, result.Value.Box));
    }

    /// <summary>
    /// The player's mouse moved out of the box onto the potion line itself (the box stays up there, as for any hand): ↓ still goes
    /// into the box, to its first entry.
    /// </summary>
    [Fact]
    public void DownWithTheHandOutOfTheBoxStillGoesIntoIt()
    {
        var step = 0;
        var downs = 0;
        var result = Play(keys: true, run =>
        {
            switch (step)
            {
                case 0 when DownToTheBox(run) is { } down:
                    downs++;
                    return down;
                case 0:
                    // the downs went line by line from the first: the potion line is the last one reached; the player's mouse goes to
                    //   the start of that line, outside the box
                    step = 1;
                    return (0, CardScreen.OptionPoint(downs - 1) is var (x, y) ? new MouseState(x, y, MouseButtons.None) : null);
                case 1:
                    Assert.True(run.BoxUp && !run.InBox);
                    step = 2;
                    return (Keys.Down, null);
                default:
                    Assert.True(run.InBox);
                    return (Keys.Enter, null);
            }
        });
        if (result is null)
        {
            return;
        }
        Assert.Equal((PotionOption, 0, 0, PopupBox.Items), (result.Value.Option, result.Value.Member, result.Value.Slot, result.Value.Box));
    }

    /// <summary>
    /// $Witcd16's menu lines are short: they end left of the potion line's box, so the hand past the widest line would stand left of
    /// the box, not in it. ↓ there still goes into the box, to its first entry, and Enter takes it.
    /// </summary>
    [Fact]
    public void OnACardWithShortLinesDownStillGoesIntoTheBox()
    {
        var step = 0;
        var linesEndLeftOfTheBox = false;
        var result = Play(keys: true, run =>
        {
            switch (step)
            {
                case 0 when DownToTheBox(run) is { } down:
                    return down;
                case 0:
                    // the box's text is the last of the words; the main lines end before the box's left edge (its text less 3)
                    var words = CardScreen.WordsOnTheMenu();
                    var boxText = words[^1];
                    linesEndLeftOfTheBox = words.SkipLast(1).All(line => line.X + line.Width < boxText.X - 3);
                    step = 1;
                    return (Keys.Down, null);
                default:
                    Assert.True(run.InBox);
                    return (Keys.Enter, null);
            }
        }, DemonPrince);
        if (result is null)
        {
            return;
        }
        Assert.True(linesEndLeftOfTheBox, "the card's lines reach the box: they are not short enough for this test");
        Assert.Equal((DemonPrince.PotionOption, 0, 0, PopupBox.Items), (result.Value.Option, result.Value.Member, result.Value.Slot, result.Value.Box));
    }

    /// <summary>
    /// The hand the keys move covers none of the menu's words, on the box's line, in the box and out of it again, whether the card's
    /// lines reach under the box ($Polit01) or end left of it ($Witcd16): its rectangle (the pointer's shape at the mouse less the
    /// hot spot) meets none of the rectangles the menu's words are drawn in (CardScreen.WordsOnTheMenu).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheKeysNeverPutTheHandOnTheMenusWords(bool shortLines)
    {
        var card = shortLines ? DemonPrince : HandbillThugs;
        // onto the box's first entry and the next, out by Left to the next line, back up onto the box's line, Up out to the line
        //   above, Down onto the box's line again and into the box
        var keys = new Queue<int>([Keys.Down, Keys.Down, Keys.Left, Keys.Up, Keys.Up, Keys.Down, Keys.Down]);
        var covered = new List<string>();
        var step = 0;
        var result = Play(keys: true, run =>
        {
            covered.AddRange(WordsUnderTheHand(run).Select(words => $"after {7 - keys.Count} keys of the walk (step {step}): {words}"));
            if (step == 0 && DownToTheBox(run) is { } down)
            {
                return down;
            }
            step = 1;
            return keys.TryDequeue(out var key) ? (key, null) : (Keys.Enter, null);
        }, card);
        if (result is null)
        {
            return;
        }
        Assert.Empty(covered);
        Assert.Equal((card.PotionOption, PopupBox.Items), (result.Value.Option, result.Value.Box));
    }

    /// <summary>
    /// GitHub issue 11, senner007's second report, in a box: after the overland map the pointer's hot spot is (5, 0), so the hand is
    /// drawn 5 pixels left of the pointer. The keys add the hot spot to the box's column, but the pointer cannot go past the box's
    /// right edge without leaving the box (and closing it), so it stops there: the drawn hand stands 3 pixels left of its place
    /// with the hot spot at (0, 0), at the box's top corner and on its entries alike. Without the hot spot added it would stand 5
    /// pixels left.
    /// </summary>
    [Fact]
    public void AfterTheMapTheKeysPutThePointerAtTheBoxsRightEdge()
    {
        var before = HandInTheBox(hotSpot: (0, 0));
        var after = HandInTheBox(hotSpot: (5, 0));
        if (before is null || after is null)
        {
            return;
        }
        var (boxRight, boxTop) = after.Value.Box;
        // with no hot spot the pointer and the hand are 2 pixels before the box's right edge, past the box's words
        Assert.Equal((boxRight - 2, boxTop + 1), before.Value.Corner);
        Assert.Equal(boxRight - 2, before.Value.Entry);
        // after the map the pointer is at the box's right edge, as far as the box lets it go: the hand is drawn 3 pixels further left
        Assert.Equal((boxRight, boxTop + 1), after.Value.Corner);
        Assert.Equal(boxRight, after.Value.Entry);
        Assert.Equal(before.Value.Entry - 3, after.Value.Entry - 5);
    }

    /// <summary>
    /// $Polit01's potion box played by the keys with the hot spot <paramref name="hotSpot"/>: ↓ until the box is up, then ↓ onto its
    /// first entry. Returns the pointer at the box's top corner, the pointer's column on the first entry, and the box's right edge
    /// and top; null without the game's files.
    /// </summary>
    private static ((int X, int Y) Corner, int Entry, (int Right, int Top) Box)? HandInTheBox((int X, int Y) hotSpot)
    {
        (int X, int Y)? corner = null;
        int? entry = null;
        (int Right, int Top)? edges = null;
        var result = Play(keys: true, run =>
        {
            if (corner is null && DownToTheBox(run) is { } down)
            {
                return down;
            }
            if (corner is null)
            {
                corner = (run.Ui.Mouse.X, run.Ui.Mouse.Y);
                // the box's words, the last rectangle of the menu's words, lie inside its 3-pixel margin
                var words = CardScreen.WordsOnTheMenu()[^1];
                edges = (words.X + words.Width + 3, words.Y - 3);
                return (Keys.Down, null);
            }
            if (entry is null)
            {
                entry = run.Ui.Mouse.X;
                return (Keys.Enter, null);
            }
            return null;
        }, hotSpot: hotSpot);
        if (result is null)
        {
            return null;
        }
        Assert.True(corner is not null && entry is not null && edges is not null, "the keys never reached the box's first entry");
        return (corner!.Value, entry!.Value, edges!.Value);
    }

    /// <summary>The rectangles of the menu's words the hand's rectangle meets now.</summary>
    private static IEnumerable<(int X, int Y, int Width, int Height)> WordsUnderTheHand(Run run)
    {
        var shape = run.Ui.PointerShape ?? run.Ui.Assets.CommonSprites.Pointer;
        var hand = (X: run.Ui.Mouse.X - run.Ui.PointerHotSpot.X, Y: run.Ui.Mouse.Y - run.Ui.PointerHotSpot.Y, shape.Width, shape.Height);
        return CardScreen.WordsOnTheMenu().Where(words =>
            hand.X < words.X + words.Width && words.X < hand.X + hand.Width
            && hand.Y < words.Y + words.Height && words.Y < hand.Y + hand.Height);
    }

    /// <summary>Classic has the original's keys: over the potion line, ↓ lights the next line and leaves the box up beside it.</summary>
    [Fact]
    public void ClassicKeepsTheOriginalsKeysBesideABox()
    {
        var hand = 0;
        var pressed = false;
        var boxStayed = false;
        var result = Play(keys: false, run =>
        {
            if (!run.BoxUp && !pressed)
            {
                return CardScreen.OptionPoint(hand++) is var (x, y) ? (0, new MouseState(x, y, MouseButtons.None)) : null;
            }
            if (!pressed)
            {
                pressed = true;
                return (Keys.Down, null);
            }
            boxStayed = run.BoxUp;
            return (Keys.Enter, null);
        });
        if (result is null)
        {
            return;
        }
        Assert.True(boxStayed);
        Assert.Equal(LineAfterThePotions, result.Value.Option);
    }
}
