using System.Security.Cryptography;
using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Platform.Recording;
using Darklands.Presentation;
using Darklands.Presentation.Recording;
using Darklands.Simulation;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// The proof of DESIGN-map-tiles-2026-12-15 as a test (its test 4, as MAPTILES-Q1 rewrote it): the map's tile geometry is display only.
/// The same keys give the same travel at 16x12 and at 32x24 (the party's cell every pass, the steps, encounters and notices, the cell
/// buffer's bytes, the camp's watch, the game at the end); a 32x24 recording replays exactly at the geometry it keeps.
/// </summary>
// the map's trace and pass hook (OverlandScreen.Trace, PassHook) are static: the classes that set them run one after the other
[Collection("OverlandTrace")]
public sealed class MapTilesReplayTests
{
    private static TileGeometry Big => TileGeometry.Create(32, 24, null, null, null, out _)!;

    /// <summary>A frame of the host: the keys it gives, and where the left button is held (null: not held).</summary>
    private sealed record Frame(int[] Keys, (int X, int Y)? Left = null);

    private sealed class ScriptHost(IReadOnlyList<Frame> frames, Action? atEnd = null) : IHost, IVideo, IInput, IClock
    {
        private readonly Queue<int> _keys = new();
        private int _next;
        private long _now;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested { get; private set; }
        public MouseState Mouse { get; private set; } = new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen) { }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public bool TryReadKey(out int key) => _keys.TryDequeue(out key);

        public bool TryReadKeyTransition(out int scanCode, out bool released)
        {
            (scanCode, released) = (0, false);
            return false;
        }

        public void Pump()
        {
            if (_next >= frames.Count)
            {
                if (!QuitRequested)
                {
                    atEnd?.Invoke();
                }
                QuitRequested = true;
                return;
            }
            var frame = frames[_next++];
            Mouse = frame.Left is { } at ? new(at.X, at.Y, MouseButtons.Left) : new(5, 5, MouseButtons.None);
            foreach (var key in frame.Keys)
            {
                _keys.Enqueue(key);
            }
        }
    }

    private const int RestKey = 0x1E61, CampKey = 0x2E63, QuickstartKey = 0x1071;

    private static IEnumerable<Frame> Times(int count, params int[] keys) => Enumerable.Range(0, count).Select(_ => new Frame(keys));

    // a walk over the view's scroll thresholds both ways, the diagonals, a rest stopped by a key, then the camp
    private static List<Frame> Walk() =>
    [
        .. Times(30),
        .. Times(130, Keys.Right),
        .. Times(280, Keys.Down),
        .. Times(220, Keys.Left),
        .. Times(120, Keys.Home),
        .. Times(90, Keys.PageDown),
        .. Times(200, Keys.Up),
        .. Times(1, RestKey), .. Times(12), .. Times(1, Keys.Right),
        .. Times(60, Keys.End),
        .. Times(1, CampKey),
        .. Times(10),
    ];

    private sealed record Travelled(List<string> Trace, List<string> Passes, List<int> Watches, int Card, string Final);

    private static Travelled? Travel(TileGeometry geometry, List<Frame> frames, uint seed)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new ScriptHost(frames), new GameAssets(files)) { MapGeometry = geometry };
        var state = NewGame.Quickstart(world, seed, () => 1);
        state.Data = world;
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(files.Read("DARKLAND.MAP")), state.Locations);
        var (trace, passes, watches) = (new List<string>(), new List<string>(), new List<int>());
        var (oldTrace, oldHook) = (OverlandScreen.Trace, OverlandScreen.PassHook);
        // the hooks are static and other test classes travel the map at the same time: only this thread's passes are this travel's
        var thread = Environment.CurrentManagedThreadId;
        OverlandScreen.Trace = line =>
        {
            if (Environment.CurrentManagedThreadId == thread)
            {
                trace.Add(line);
            }
        };
        // every pass: the party's cell and the cell buffer's bytes (its 950 cells and the 70 after them) as the step reads them
        OverlandScreen.PassHook = read =>
        {
            if (read && Environment.CurrentManagedThreadId == thread)
            {
                var bytes = Enumerable.Range(0, CellBuffer.Rows * CellBuffer.Columns + CellBuffer.After).Select(i => (byte)map.Buffer[i]).ToArray();
                passes.Add($"{state.MapPosition.X},{state.MapPosition.Y} {state.Date.Hour}:{state.Date.Day} {Convert.ToHexString(SHA256.HashData(bytes))[..16]}");
            }
        };
        var card = -1;
        try
        {
            card = new OverlandScreen(ui, new PartyPanel(ui.Assets), map) { Camp = watches.Add }.Travel(state);
        }
        catch (QuitGameException)
        {
        }
        finally
        {
            (OverlandScreen.Trace, OverlandScreen.PassHook) = (oldTrace, oldHook);
        }
        var (sav, _) = Persistence.OriginalSaves.Write(state, "Darklands");
        return new Travelled(trace, passes, watches, card, Convert.ToHexString(SHA256.HashData(sav)) + " " + state.Random.Below(1_000_000));
    }

    [Theory]
    [InlineData(1u)]
    [InlineData(5u)]
    public void TheSameKeysTravelTheSameAtEitherGeometry(uint seed)
    {
        var walk = Walk();
        if (Travel(TileGeometry.Original, walk, seed) is not { } small || Travel(Big, walk, seed) is not { } big)
        {
            return;
        }
        Assert.True(small.Passes.Count > 100, $"only {small.Passes.Count} passes: the walk ended early ({small.Trace.LastOrDefault()})");
        Assert.Equal(small.Trace, big.Trace);
        Assert.Equal(small.Passes, big.Passes);
        Assert.Equal(small.Watches, big.Watches);
        Assert.Equal(small.Card, big.Card);
        Assert.Equal(small.Final, big.Final);
    }

    /// <summary>Runs <paramref name="play"/> and gives the party's cells, one per pass of the map (this thread's), as <paramref name="game"/> plays.</summary>
    private static List<string> CellsOf(Func<DarklandsGame?> game, Action play)
    {
        var cells = new List<string>();
        var thread = Environment.CurrentManagedThreadId;
        var hook = OverlandScreen.PassHook;
        OverlandScreen.PassHook = read =>
        {
            if (read && Environment.CurrentManagedThreadId == thread && game()?.Playing is { } state)
            {
                cells.Add($"{state.MapPosition.X},{state.MapPosition.Y}");
            }
        };
        try
        {
            play();
        }
        finally
        {
            OverlandScreen.PassHook = hook;
        }
        return cells;
    }

    [Fact]
    public void A32x24RecordingReplaysExactlyAtTheGeometryItKeeps()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var work = Path.Combine(AppContext.BaseDirectory, "scratch-" + Guid.NewGuid().ToString("N"));
        var saves = Path.Combine(work, "saves");
        Directory.CreateDirectory(saves);
        try
        {
            // the start screen's Quickstart at the map's card, then the left button held on a point of the 32x24 map: the party walks to it
            List<Frame> frames = [.. Times(40), .. Times(1, QuickstartKey), .. Times(60), .. Enumerable.Range(0, 400).Select(_ => new Frame([], (250, 150))), .. Times(20)];
            InputRecording? taken = null;
            GameRecording? recording = null;
            var host = new ScriptHost(frames, () => taken = recording!.Snapshot(InputRecording.Checksum(files.Read("DARKLAND.EXE"))));
            recording = new GameRecording(host);
            var game = new DarklandsGame(recording.Host, files)
            {
                ShowStartUp = false,
                PlayOpening = false,
                SaveDirectory = saves,
                QuickstartCard = 0x0C,
                // a fixed party and generator (the defaults read the system's clock): the walk is the same every run, on the map from start
                //   to end (another seed may meet an encounter that leaves the map before the button is let go)
                Seed = () => 1,
                PartyTicks = () => 0x1234,
            };
            game.Ui.MapGeometry = Big;
            recording.TakeSaves(saves);
            recording.Attach(game);
            recording.StartSettings["quickstartCard"] = "C";
            var recorded = CellsOf(() => game, () =>
            {
                try
                {
                    game.Run();
                }
                catch (QuitGameException)
                {
                }
            });
            recording.Dispose();
            // the party reached the map and the held button walked it off its first cell
            Assert.True(recorded.Count > 60, $"{recorded.Count} passes of the map");
            Assert.NotEqual(recorded[0], recorded[^1]);
            Assert.NotNull(taken);
            Assert.Equal(Big.ToString(), taken!.Header.Settings[GameRecording.MapGeometryKey]);
            Assert.NotEqual("", taken.Header.FinalState);
            DarklandsGame? replayed = null;
            ReplayResult? replay = null;
            var replayedCells = CellsOf(() => replayed, () => replay = GameReplay.Run(taken, files, Path.Combine(work, "replay"), setUp: g => replayed = g));
            Assert.True(replay!.Parted is null, replay.Parted);
            Assert.True(replay.FinalStateSame, "the game at the end differs");
            Assert.Equal(Big, replayed!.Ui.MapGeometry);
            Assert.Equal(recorded, replayedCells);
            // the same tape read at 16x12: the click points elsewhere and the party walks another way
            var settings = new Dictionary<string, string>(taken.Header.Settings, StringComparer.Ordinal);
            settings.Remove(GameRecording.MapGeometryKey);
            var at16 = new InputRecording { Header = taken.Header with { Settings = settings }, Tape = taken.Tape, Saves = taken.Saves, FinalState = taken.FinalState };
            DarklandsGame? at16Game = null;
            var at16Cells = CellsOf(() => at16Game, () => GameReplay.Run(at16, files, Path.Combine(work, "replay16"), setUp: g => at16Game = g));
            Assert.True(at16Game!.Ui.MapGeometry.IsOriginal);
            Assert.NotEqual(recorded, at16Cells);
        }
        finally
        {
            Directory.Delete(work, true);
        }
    }
}
