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
public sealed class MapTilesReplayTests
{
    private static TileGeometry Big => TileGeometry.Create(32, 24, null, null, null, out _)!;

    /// <summary>A frame of the host: the keys it gives, and where the left button is held (null: not held).</summary>
    private sealed record Frame(int[] Keys, (int X, int Y)? Left = null);

    private sealed class ScriptHost(IReadOnlyList<Frame> frames, Action? atEnd = null, Action<Screen>? present = null) : IHost, IVideo, IInput, IClock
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

        public void Present(Screen screen) => present?.Invoke(screen);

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

    private static Travelled? Travel(TileGeometry geometry, List<Frame> frames, uint seed, Action<Screen>? present = null)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var world = WorldData.Load(files);
        var ui = new GameUi(new ScriptHost(frames, present: present), new GameAssets(files)) { MapGeometry = geometry };
        var state = NewGame.Quickstart(world, seed, () => 1);
        state.Data = world;
        var map = new WorldMap(Content.Formats.Maps.WorldMapData.Decode(files.Read("DARKLAND.MAP")), state.Locations);
        var (trace, passes, watches) = (new List<string>(), new List<string>(), new List<int>());
        ui.MapTrace = trace.Add;
        // every pass: the party's cell and the cell buffer's bytes (its 950 cells and the 70 after them) as the step reads them
        ui.MapPassHook = read =>
        {
            if (read)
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

    /// <summary>
    /// A synthetic picture pack with travel art (DESIGN-canopy-travel-art): every map icon a solid picture, a taller companion for each
    /// terrain icon, all 80 party poses and a small traveller atlas.
    /// </summary>
    private static string TravelArtPack(string folder)
    {
        static void Png(string path, int width, int height, uint argb)
        {
            var image = new Rendering.RgbaImage(width, height);
            Array.Fill(image.Argb, argb);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Rendering.PngCodec.Write(image, path);
        }
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(folder).FullName, "pack.json"), "{ \"name\": \"synthetic\" }");
        File.WriteAllText(Path.Combine(folder, "travel-art.json"), """
            { "version": 1,
              "terrain": { "directory": "travel-art/PICS", "footprintPx": [4, 3], "extraTopPx": 1 },
              "traveller": { "atlas": "travel-art/traveller.png", "cellPx": [16, 16], "columns": 8, "rows": 9, "footPx": [8, 14],
                             "anchorIn13": [6.38, 9.44], "pixelsPerUnit": 1, "scalePermille": 735, "layer": "aboveTerrain", "shadow": true } }
            """);
        foreach (var name in MapIcons.All)
        {
            var key = Rendering.HdPack.Key(name);
            Png(Path.Combine(folder, key + ".png"), 4, 3, 0xFF336633);
            if (!name.StartsWith(MapIcons.PartySheet, StringComparison.Ordinal))
            {
                Png(Path.Combine(folder, "travel-art", "PICS", Path.GetFileName(key) + ".png"), 4, 4, 0xFF668866);
            }
        }
        Png(Path.Combine(folder, "travel-art", "traveller.png"), 8 * 16, 9 * 16, 0xFFC08040);
        return folder;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TravelArtOnTheWindowChangesNothingTheGameDoes(bool big)
    {
        // the same keys travel the same whether every frame is drawn with a travel-art pack on a running clock or not drawn at all: the
        //   renderer reads the completed frames only (DESIGN-canopy-travel-art: no feedback into the game)
        var geometry = big ? Big : TileGeometry.Original;
        var walk = Walk();
        if (Travel(geometry, walk, 3) is not { } plain)
        {
            return;
        }
        var folder = TravelArtPack(Path.Combine(AppContext.BaseDirectory, "scratch-" + Guid.NewGuid().ToString("N")));
        try
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var renderer = new Rendering.HdRenderer(Rendering.HdPack.Load(folder)) { PresentationClock = () => clock.Elapsed.TotalMilliseconds };
            var mapFrames = 0;
            var drawn = Travel(geometry, walk, 3, screen =>
            {
                if (renderer.Render(screen, new DisplayRectangle(0, 0, 640, 400)).Items.Count > 2)
                {
                    mapFrames++;
                }
            })!;
            Assert.True(mapFrames > 100, $"only {mapFrames} frames drew the map layer");
            Assert.Empty(renderer.Pack.Problems);
            Assert.Equal(plain.Trace, drawn.Trace);
            Assert.Equal(plain.Passes, drawn.Passes);
            Assert.Equal(plain.Watches, drawn.Watches);
            Assert.Equal(plain.Card, drawn.Card);
            Assert.Equal(plain.Final, drawn.Final);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>Puts on <paramref name="game"/> a hook that adds the party's cell to <paramref name="cells"/> at every pass of its map.</summary>
    private static DarklandsGame RecordCells(DarklandsGame game, List<string> cells)
    {
        game.Ui.MapPassHook = read =>
        {
            if (read && game.Playing is { } state)
            {
                cells.Add($"{state.MapPosition.X},{state.MapPosition.Y}");
            }
        };
        return game;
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
            var recorded = new List<string>();
            RecordCells(game, recorded);
            try
            {
                game.Run();
            }
            catch (QuitGameException)
            {
            }
            recording.Dispose();
            // the party reached the map and the held button walked it off its first cell
            Assert.True(recorded.Count > 60, $"{recorded.Count} passes of the map");
            Assert.NotEqual(recorded[0], recorded[^1]);
            Assert.NotNull(taken);
            Assert.Equal(Big.ToString(), taken!.Header.Settings[GameRecording.MapGeometryKey]);
            Assert.NotEqual("", taken.Header.FinalState);
            DarklandsGame? replayed = null;
            var replayedCells = new List<string>();
            var replay = GameReplay.Run(taken, files, Path.Combine(work, "replay"), setUp: g => replayed = RecordCells(g, replayedCells));
            Assert.True(replay.Parted is null, replay.Parted);
            Assert.True(replay.FinalStateSame, "the game at the end differs");
            Assert.Equal(Big, replayed!.Ui.MapGeometry);
            Assert.Equal(recorded, replayedCells);
            // the same tape read at 16x12: the click points elsewhere and the party walks another way
            var settings = new Dictionary<string, string>(taken.Header.Settings, StringComparer.Ordinal);
            settings.Remove(GameRecording.MapGeometryKey);
            var at16 = new InputRecording { Header = taken.Header with { Settings = settings }, Tape = taken.Tape, Saves = taken.Saves, FinalState = taken.FinalState };
            DarklandsGame? at16Game = null;
            var at16Cells = new List<string>();
            GameReplay.Run(at16, files, Path.Combine(work, "replay16"), setUp: g => at16Game = RecordCells(g, at16Cells));
            Assert.True(at16Game!.Ui.MapGeometry.IsOriginal);
            Assert.NotEqual(recorded, at16Cells);
        }
        finally
        {
            Directory.Delete(work, true);
        }
    }
}
