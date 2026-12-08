using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// Party creation ("Create characters", CharacterCreationScreen) after GitHub issue 17 (senner007):
/// <list type="bullet">
/// <item>points 1 and 6, every player game (Original, Fixed, Restored; Comfort and Classic alike), Faithful as in 1992: the figure at the
/// bottom of the party column follows a click on a name, Delete from the Party and Kill Character
/// (<see cref="OriginalBehaviour.FixCreationFigurePreview"/>);</item>
/// <item>points 2, 3 and 5, the Comfort interface only, Classic as in 1992: Delete and Kill right under Add, the commands that would do
/// nothing greyed, Left and Right doing nothing.</item>
/// </list>
/// </summary>
public sealed class PartyCreationIssue17Tests
{
    /// <summary>A host that plays one frame of input per Pump (a key, the mouse at a place with buttons held) and keeps the last frame shown.</summary>
    private sealed class FrameHost(IEnumerable<(int Key, MouseState Mouse)> frames) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<(int Key, MouseState Mouse)> _frames = new(frames);
        private int _key;
        private int _idle;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse { get; private set; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        /// <summary>The pixels of the last frame shown.</summary>
        public byte[] Shown { get; private set; } = [];

        public void Present(Screen screen) => Shown = (byte[])screen.Pixels.Clone();

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key)
        {
            key = _key;
            _key = 0;
            return key != 0;
        }

        public void Pump()
        {
            if (!_frames.TryDequeue(out var frame))
            {
                QuitRequested = ++_idle > 1000;
                (_key, Mouse) = (0, Mouse with { Buttons = MouseButtons.None });
                return;
            }
            (_key, Mouse) = frame;
        }
    }

    private static readonly MouseState Off = new(5, 5, MouseButtons.None);

    /// <summary>A key, then two idle frames.</summary>
    private static IEnumerable<(int, MouseState)> Key(int key) => [(key, Off), (0, Off), (0, Off)];

    private static IEnumerable<(int, MouseState)> Key(char key) => Key(Keys.ForCharacter(key));

    /// <summary>A left click at (x, y): the button pressed, held and let go there.</summary>
    private static IEnumerable<(int, MouseState)> Click(int x, int y) =>
        [(0, new MouseState(x, y, MouseButtons.None)), (0, new MouseState(x, y, MouseButtons.Left)), (0, new MouseState(x, y, MouseButtons.Left)),
            (0, new MouseState(x, y, MouseButtons.None)), (0, new MouseState(x, y, MouseButtons.None))];

    /// <summary>The click on the list's first name (Gretchen, the first of SAVES\DEFAULT's characters).</summary>
    private static IEnumerable<(int, MouseState)> ClickFirstName => Click(215, 0x14 + 4);

    /// <summary>The menu run with the rules and interface given on the input given, then Esc; the last frame shown, or null without the game.</summary>
    private static byte[]? Run(RulePreset preset, bool comfort, params IEnumerable<(int, MouseState)>[] steps)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var host = new FrameHost([(0, Off), (0, Off), .. steps.SelectMany(s => s), .. Key(Keys.Escape)]);
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
        CharacterCreationScreen.ProgramStart();
        Assert.Null(new CharacterCreationScreen(ui, WorldData.Load(files), () => 1) { Behaviour = OriginalBehaviour.Of(preset) }.Run());
        Assert.False(host.QuitRequested);
        return host.Shown;
    }

    /// <summary>How many pixels of the figure's place (PICS\XXXSMALL.PIC at 0x0C, 0xA4) are in the figure colours 235..242.</summary>
    private static int FigurePixels(byte[] shown)
    {
        var n = 0;
        for (var y = 0xA4; y < 0xC8; y++)
        {
            for (var x = 0x0A; x < 0x30; x++)
            {
                n += shown[y * 320 + x] is >= 235 and <= 242 ? 1 : 0;
            }
        }
        return n;
    }

    public static TheoryData<RulePreset, bool> EveryPresetBothInterfaces()
    {
        var data = new TheoryData<RulePreset, bool>();
        foreach (var preset in Enum.GetValues<RulePreset>())
        {
            data.Add(preset, false);
            data.Add(preset, true);
        }
        return data;
    }

    // ----- points 1 and 6: the figure (every player game; Faithful keeps 1992)

    /// <summary>
    /// Point 1: Gretchen added (her figure), Down onto Gunther (not in the party: no figure), a click on Gretchen's name: the player's
    /// game shows her figure again; Faithful, as R037+0x0000, moves only the highlight and shows none.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void AClickOnANameShowsThatCharactersFigure(RulePreset preset, bool comfort)
    {
        if (Run(preset, comfort, Key('a'), Key(Keys.Down), ClickFirstName) is not { } shown)
        {
            return;
        }
        if (preset == RulePreset.Faithful)
        {
            Assert.Equal(0, FigurePixels(shown));
        }
        else
        {
            Assert.True(FigurePixels(shown) > 0, "the clicked member's figure is not shown");
        }
    }

    /// <summary>Point 6, Delete: Gretchen added (her figure), then D: the player's game clears her figure; Faithful keeps it until an arrow.</summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void DeleteFromThePartyClearsTheFigure(RulePreset preset, bool comfort)
    {
        if (Run(preset, comfort, Key('a'), Key('d')) is not { } shown)
        {
            return;
        }
        Assert.Equal(preset == RulePreset.Faithful, FigurePixels(shown) > 0);
    }

    /// <summary>
    /// Point 6, Kill: Gretchen added (her figure), then K: she is gone, Gunther (not in the party) is highlighted: the player's game
    /// clears the figure; Faithful keeps hers until an arrow.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void KillCharacterClearsTheFigure(RulePreset preset, bool comfort)
    {
        if (Run(preset, comfort, Key('a'), Key('k')) is not { } shown)
        {
            return;
        }
        Assert.Equal(preset == RulePreset.Faithful, FigurePixels(shown) > 0);
    }

    /// <summary>Point 6, Kill: with the next character in the party, the player's game shows that character's figure.</summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void KillCharacterShowsTheNextMembersFigure(RulePreset preset, bool comfort)
    {
        // Gretchen and Gunther added, back onto Gretchen (Up), K: Gunther, in the party, is highlighted
        if (Run(preset, comfort, Key('a'), Key(Keys.Down), Key('a'), Key(Keys.Up), Key('k')) is not { } shown)
        {
            return;
        }
        Assert.True(FigurePixels(shown) > 0);
    }

    // ----- point 2: the order (the Comfort interface)

    /// <summary>
    /// Point 2: the third command row is Delete from the Party in the Comfort interface (Heraldry in Classic): Gretchen added, a click
    /// on the third row, then Begin: in Comfort she has left the party (Begin does nothing, Esc returns to the main menu: no game); in
    /// Classic Heraldry leaves her in it and Begin starts the game.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void TheComfortInterfaceListsDeleteUnderAdd(RulePreset preset, bool comfort)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        IEnumerable<(int, MouseState)>[] steps = [Key('a'), Click(0x80, 0x19 + 15 * 2 + 7), Key('b'), Key(Keys.Escape)];
        var host = new FrameHost([(0, Off), (0, Off), .. steps.SelectMany(s => s)]);
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
        CharacterCreationScreen.ProgramStart();
        var game = new CharacterCreationScreen(ui, WorldData.Load(files), () => 1) { Behaviour = OriginalBehaviour.Of(preset) }.Run();
        Assert.Equal(comfort, game is null);
    }

    /// <summary>Point 2: the keys are the same in both orders: D still deletes in Comfort (Begin then does nothing).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheKeysAreTheSameInBothOrders(bool comfort)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        IEnumerable<(int, MouseState)>[] steps = [Key('a'), Key('d'), Key('b'), Key(Keys.Escape)];
        var host = new FrameHost([(0, Off), (0, Off), .. steps.SelectMany(s => s)]);
        var ui = new GameUi(host, new GameAssets(files)) { ComfortInterface = comfort };
        CharacterCreationScreen.ProgramStart();
        Assert.Null(new CharacterCreationScreen(ui, WorldData.Load(files), () => 1) { Behaviour = OriginalBehaviour.Original }.Run());
    }

    // ----- point 3: the greyed commands (the Comfort interface)

    /// <summary>How many pixels of a command row's button stripe (0x43, row y - 4, 0x82 x 0x0E) are in the labels' colour 8.</summary>
    private static int LabelPixels(byte[] shown, int row)
    {
        var top = 0x1C + 15 * row - 4;
        var n = 0;
        for (var y = top; y < top + 0x0E; y++)
        {
            for (var x = 0x43; x < 0x43 + 0x82; x++)
            {
                n += shown[y * 320 + x] == 8 ? 1 : 0;
            }
        }
        return n;
    }

    /// <summary>
    /// Point 3: as the menu opens (nobody in the party) Heraldry, Select Character Image and the three colours are greyed in the
    /// Comfort interface (their labels lose colour 8) and Add is not; with Gretchen added, Add is greyed and the five others are not.
    /// Classic greys nothing.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void TheComfortInterfaceGreysTheCommandsThatWouldDoNothing(RulePreset preset, bool comfort)
    {
        if (Run(preset, comfort) is not { } opened || Run(preset, comfort, Key('a')) is not { } added
            || Run(preset, false) is not { } classic)
        {
            return;
        }
        // the rows of Add, Heraldry, Image and the colours: 1 and 2..6 in Classic, 1 and 4..8 in Comfort (Delete and Kill moved up)
        var add = 1;
        var memberRows = comfort ? new[] { 4, 5, 6, 7, 8 } : [2, 3, 4, 5, 6];
        var classicRows = new[] { 2, 3, 4, 5, 6 };
        Assert.True(LabelPixels(opened, add) > 0);
        Assert.Equal(comfort, LabelPixels(added, add) < LabelPixels(classic, add));
        for (var k = 0; k < memberRows.Length; k++)
        {
            Assert.Equal(comfort, LabelPixels(opened, memberRows[k]) < LabelPixels(classic, classicRows[k]));
            Assert.Equal(LabelPixels(classic, classicRows[k]), LabelPixels(added, memberRows[k]));
        }
    }

    /// <summary>
    /// Point 3: a greyed command does what it does in Classic (nothing): Heraldry, Image and a colour on a character not in the party,
    /// then Begin: nothing to begin with, so Esc leaves without a game (Run checks it) and the figure place stays empty.
    /// </summary>
    [Fact]
    public void AGreyedCommandStillDoesWhatClassicDoes()
    {
        if (Run(RulePreset.Original, true, Key('h'), Key('s'), Key('1'), Key('b')) is { } shown)
        {
            Assert.Equal(0, FigurePixels(shown));
        }
    }

    // ----- point 5: Left and Right (the Comfort interface)

    /// <summary>
    /// Point 5: Gretchen added (her figure, her name highlighted), then Right: Classic moves the highlight to the previous name (round to
    /// the last, not in the party: the figure goes, as an arrow draws it); Comfort does nothing (the figure stays). Left the same.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryPresetBothInterfaces))]
    public void LeftAndRightDoNothingInTheComfortInterface(RulePreset preset, bool comfort)
    {
        foreach (var key in new[] { Keys.Right, Keys.Left })
        {
            if (Run(preset, comfort, Key('a'), Key(key)) is not { } shown)
            {
                return;
            }
            Assert.Equal(comfort, FigurePixels(shown) > 0);
        }
    }
}
