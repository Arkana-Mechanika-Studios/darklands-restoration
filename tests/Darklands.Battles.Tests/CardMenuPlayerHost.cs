using Darklands.Platform;

namespace Darklands.Battles.Tests;

/// <summary>
/// A host for the card menu key tests (ComfortCardKeysBoxTests, ComfortCardKeysAfterTheMapTests): its player decides each move from
/// what the screen shows, once the last one has settled (the menu's commands take a pass or two to carry out). The pointer goes where
/// the game puts it. With <see cref="FramesLeft"/> set, the host instead quits after that many frames, to leave a screen with no way
/// out of its own (the overland map).
/// </summary>
internal sealed class CardMenuPlayerHost : IHost, IVideo, IInput, IClock
{
    /// <summary>Passes between two moves of the player.</summary>
    private const int SettlePasses = 8;

    private int _key;
    private int _sinceMove;
    private int _idle;
    private long _now;

    /// <summary>The player's next move: a key (0 for none) and where the hand goes (null: it stays), or null to wait.</summary>
    public Func<(int Key, MouseState? Mouse)?> Next { get; set; } = () => null;

    /// <summary>Frames until the host quits (null: it does not, and the player moves).</summary>
    public int? FramesLeft { get; set; }

    public IVideo Video => this;
    public IInput Input => this;
    public IAudio Audio { get; } = new SilentAudio();
    public IClock Clock => this;

    /// <summary>Whether the host asks the game to quit; a test sets it back after leaving a screen by quitting.</summary>
    public bool QuitRequested { get; set; }

    public MouseState Mouse { get; set; } = new(5, 5, MouseButtons.None);
    public bool ShiftHeld => false;
    public long Milliseconds => _now;

    public void Present(Screen screen) { }

    public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

    public void MovePointer(int x, int y) => Mouse = new MouseState(x, y, MouseButtons.None);

    public bool TryReadKey(out int key)
    {
        key = _key;
        _key = 0;
        return key != 0;
    }

    public void Pump()
    {
        _key = 0;
        if (FramesLeft is { } left)
        {
            FramesLeft = left - 1;
            QuitRequested = left <= 0;
            return;
        }
        if (++_sinceMove >= SettlePasses && Next() is { } move)
        {
            _sinceMove = 0;
            _key = move.Key;
            Mouse = move.Mouse ?? Mouse;
            return;
        }
        // a player who never finishes (a test gone wrong) ends the game instead of hanging
        QuitRequested = ++_idle > 20000;
    }
}
