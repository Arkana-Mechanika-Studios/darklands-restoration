using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Core.Rules;

namespace Darklands.Cards;

/// <summary>Values a card can put into its texts ($Money1, $ChosenOneName, $Number1 …).</summary>
public sealed partial class CardVariables
{
    public Money[] Money { get; } = new Money[5];

    public int[] Numbers { get; } = new int[2];

    /// <summary>Party members named in texts as $ChosenOneName … $ChosenFiveName.</summary>
    public int[] Chosen { get; } = [0, 1, 2, 3, 4];

    /// <summary>Names for $NamedOneName … $NamedFiveName.</summary>
    public string[] Named { get; init; } = ["", "", "", "", ""];

    public string[] Texts { get; } = ["", "", "", ""];

    public int Location { get; set; } = -1;

    public int Location2 { get; set; } = -1;

    public int Item { get; set; }

    /// <summary>Which conditional passages (0x01 … 0x13) of the next texts are shown.</summary>
    public bool[] Conditions { get; } = new bool[10];

    /// <summary>The variables as the program's start has them (the EXE's image: all zeros, so $ChosenOneName..$ChosenFiveName are member 0
    /// and $LocName / $LocName2 location 0, where a card context of its own starts with members 0..4 and no location).</summary>
    // orig: the text slots DS:EE8C.., DS:ED46.., DS:E89B, DS:ED54, 2E38:1A96 .. are BSS / zero data (b35: read in the original at its first
    //   load, every one 0); they are globals the saved-game reader leaves, so one set serves the whole run (DarklandsGame)
    public static CardVariables ProgramStart()
    {
        var v = new CardVariables { Location = 0, Location2 = 0 };
        Array.Clear(v.Chosen);
        return v;
    }
}

/// <summary>What a card script works with: the game, the screen, the world data and the rules.</summary>
public sealed partial class CardContext(GameState state, WorldData world, ICardScreen screen)
{
    private readonly bool _rulesConnected = ConnectRulesToCardScreen(state, world, screen);

    public GameState State => state;

    public WorldData World => world;

    public ICardScreen Screen => screen;

    public CardVariables Variables { get; init; } = new();

    /// <summary>The full screens cards open (shop, camp, sheets, battles ...).</summary>
    public IGameScreens Screens { get; set; } = new ScreensUnavailable(screen);

    /// <summary>The card to run next; scripts set it and the card ends when it changes.</summary>
    public int Next { get; set; }

    /// <summary>
    /// The played mods' lines for a game card's menu (release 1.3 V8): given the card's number, the lines that apply now (at most 3),
    /// or null. Null with no mod: no menu asks, and every card is drawn and chosen as in the original.
    /// </summary>
    // Not in the original: the 1.3 mods' ways in (docs/MODS.md "Attachments"). DarklandsGame sets it from the mods.
    public Func<int, IReadOnlyList<AttachedLine>?>? Attachments { get; set; }

    /// <summary>The mods' lines of the menu being drawn (set by <see cref="CardMenu.Run"/> around the screen's choice; else null).</summary>
    public IReadOnlyList<AttachedLine>? AttachedLines { get; set; }

    /// <summary>
    /// The option number the screen gave the first of <see cref="AttachedLines"/> (the number after the block's own option lines), or -1
    /// while none is drawn. The menu reads a choice at or past it as the mods' line.
    /// </summary>
    public int AttachedFrom { get; set; } = -1;

    /// <summary>Lets hours pass: party recovery, the clock, the hourglass.</summary>
    // orig: pass-hours R029+0x54D8 (1367:05C8) matched; hourglass-wait R043+0x3494 (150B:2A04) draft
    public void PassHours(int hours) => TimePassage.Advance(state, hours, screen.PassTime);

    // orig: roll-below root 0000:0C70 (0000:0C70) matched
    public int Random(int below)
    {
        var drawn = state.Random.Below(below);
        return Rolls is { } rolls ? rolls(below, drawn) : drawn;
    }

    /// <summary>
    /// A preview's card rolls (the Workshop's "Play this branch"): given a roll's bound and the value drawn, the value the card
    /// sees (the draw is made either way, so the generator stays in step); null in play.
    /// </summary>
    // Not in the original: the Workshop's Cards page.
    public Func<int, int, int>? Rolls { get; set; }
}
