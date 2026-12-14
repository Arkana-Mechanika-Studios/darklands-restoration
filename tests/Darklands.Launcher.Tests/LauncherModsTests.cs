using System.Text.Json.Nodes;
using Darklands.Platform;
using Darklands.Rendering;

namespace Darklands.Launcher.Tests;

/// <summary>
/// The launcher's Mods tab (release 1.3 step L2, loader question 5): ticking, ordering, the check's reasons, a dropped zip, the
/// settings file's "mods". With DARKLANDS_LAUNCHER_SHOTS set, the tab is saved there in a few states.
/// </summary>
public sealed class LauncherModsTests
{
    private const string Game = @"D:\GOG Games\Darklands";

    private static readonly KeyPressed Tab = new(LauncherKey.Tab);
    private static readonly KeyPressed NextTab = new(LauncherKey.Tab, Control: true);
    private static readonly KeyPressed Down = new(LauncherKey.Down);
    private static readonly KeyPressed Up = new(LauncherKey.Up);
    private static readonly KeyPressed Enter = new(LauncherKey.Enter);
    private static readonly KeyPressed Escape = new(LauncherKey.Escape);
    private static readonly KeyPressed AltDown = new(LauncherKey.Down, Alt: true);
    private static readonly KeyPressed AltUp = new(LauncherKey.Up, Alt: true);

    /// <summary>
    /// A host's mods, made up: the mods folder's names, and a check that says what the game would do (gate-toll is played only after
    /// wayside-shrine, which it loads after; future-mod needs a later program).
    /// </summary>
    private sealed class FakeMods
    {
        public List<string> Offered { get; } = ["dearer-roads", "feast-and-brew", "future-mod", "gate-toll", "hd-portraits", "wayside-shrine"];

        public List<string> Added { get; } = [];

        public int Removed { get; private set; }

        public ModsAccess Access => new(
            _ => [.. Offered],
            Check,
            (zip, _) =>
            {
                Added.Add(zip);
                var name = Path.GetFileNameWithoutExtension(zip)[..^6];
                Offered.Add(name);
                return (name, $"Added {name}; it is ticked.");
            },
            _ => @"C:\Darklands\mods",
            (_, remove) =>
            {
                Removed += remove ? 1 : 0;
                return (remove ? 2 : Removed > 0 ? 0 : 2, null);
            });

        private static IReadOnlyList<ModLine> Check(IReadOnlyList<string> ticked, IReadOnlyList<string> others, string? game, (string? Language, string? Fonts) packs)
        {
            var lines = new List<ModLine>();
            var played = ticked.Where(n => n is not ("future-mod" or "words-one")).ToList();
            // gate-toll loads after wayside-shrine: the game plays it after it, wherever it is ticked
            if (played.IndexOf("gate-toll") is >= 0 and var toll && played.IndexOf("wayside-shrine") is var shrine && shrine > toll)
            {
                played.RemoveAt(toll);
                played.Insert(shrine, "gate-toll");
            }
            foreach (var name in ticked)
            {
                lines.Add(Line(name, ticked: true, played.IndexOf(name)));
            }
            lines.AddRange(others.Select(name => Line(name, ticked: false, -1)));
            return lines;
        }

        private static ModLine Line(string name, bool ticked, int order) => name switch
        {
            "future-mod" => new(name, "A mod from the future", "2.0.0", true, ticked, false, "needs a program of version >=2.0.0 (this one is 1.3.0)"),
            "hd-portraits" => new(name, "Portraits in high resolution", "1.1.0", false, ticked, ticked, null, order),
            "wayside-shrine" => new(name, "The wayside shrine", "1.3.0", true, ticked, ticked, null, order),
            "gate-toll" => new(name, "A gate toll", "1.0.0", true, ticked, ticked, null, order),
            "dearer-roads" => new(name, "Dearer roads", "1.0.0", true, ticked, ticked, null, order),
            "feast-and-brew" => new(name, "Feast and brew", "1.0.0", true, ticked, ticked, null, order),
            // packs as mods (loader question 6): pack folders without a version; of two translations ticked, the later one plays
            "old-pictures" => new(name, "Painted pictures", "", false, ticked, ticked, null, order),
            "words-one" => new(name, "First words", "", false, ticked, false,
                ticked ? "only one language plays at a time in 1.3, and mod \"Second words\" (words-two), later in the order, gives it (mod spec 6.2)" : null),
            "words-two" => new(name, "Second words", "", false, ticked, ticked, null, order),
            _ => new(name, name, "1.0.0", false, ticked, ticked, null, order),
        };
    }

    private static LauncherContext Context(FakeMods mods, params string[] ticked) => new(
        new GameSettings { GameFolder = Game, Mods = [.. ticked] },
        new Dictionary<string, string>(),
        "1.3.0",
        LauncherReason.Asked,
        null,
        folder => folder.TrimEnd('\\', '/').EndsWith("Darklands", StringComparison.OrdinalIgnoreCase) ? folder : null,
        () => [(Game, "GOG's registration")],
        folder => new RomStatus(folder ?? "MT32_ROMS", true, false),
        null,
        "## 1.3\n- Mods.",
        _ => { },
        Mods: mods.Access);

    private static LauncherResult Run(LauncherContext context, params LauncherInput[] script) =>
        new Launcher().Run(context, new ScriptedSurface(1280, 720, script));

    [Fact]
    public void TickingAModAddsItToTheModsListLast()
    {
        var mods = new FakeMods();
        // the Mods tab: the ticked one first (wayside-shrine), then the others by name; the second line is dearer-roads
        var result = Run(Context(mods, "wayside-shrine"), NextTab, NextTab, Down, Enter, Escape);
        Assert.Equal(["wayside-shrine", "dearer-roads"], result.Settings.Mods);
        var written = Assert.IsType<JsonArray>(result.Changes["mods"]);
        Assert.Equal(["wayside-shrine", "dearer-roads"], written.Select(n => (string?)n));
    }

    [Fact]
    public void AltDownAndUpMoveATickedMod()
    {
        var mods = new FakeMods();
        var result = Run(Context(mods, "dearer-roads", "wayside-shrine", "gate-toll"), NextTab, NextTab, AltDown, Escape);
        Assert.Equal(["wayside-shrine", "dearer-roads", "gate-toll"], result.Settings.Mods);
        // the last one up twice: first
        result = Run(Context(mods, "dearer-roads", "wayside-shrine", "gate-toll"), NextTab, NextTab, Down, Down, AltUp, AltUp, Escape);
        Assert.Equal(["gate-toll", "dearer-roads", "wayside-shrine"], result.Settings.Mods);
    }

    [Fact]
    public void UntickingAndNothingChangedWriteNothingOrTheShorterList()
    {
        var mods = new FakeMods();
        Assert.False(Run(Context(mods, "wayside-shrine"), NextTab, NextTab, Escape).Changes.ContainsKey("mods"));
        var result = Run(Context(mods, "wayside-shrine", "dearer-roads"), NextTab, NextTab, Enter, Escape);
        Assert.Equal(["dearer-roads"], result.Settings.Mods);
    }

    [Fact]
    public void ADroppedZipIsAddedAndTicked()
    {
        var mods = new FakeMods();
        // a path of the machine the test runs on: on Linux a backslash is not a folder separator
        var zip = Path.Combine(Path.GetTempPath(), "Downloads", "new-mod-1.0.0.zip");
        var result = Run(Context(mods), new PathDropped(zip), Escape);
        Assert.Equal([zip], mods.Added);
        Assert.Equal(["new-mod"], result.Settings.Mods);
    }

    [Fact]
    public void ModsSetOnTheCommandLineCannotBeTicked()
    {
        var mods = new FakeMods();
        var context = Context(mods, "wayside-shrine") with { FixedKeys = new Dictionary<string, string> { ["mods"] = "--mod" } };
        var result = Run(context, NextTab, NextTab, Enter, Down, Enter, Escape);
        Assert.Equal(["wayside-shrine"], result.Settings.Mods);
    }

    [Fact]
    public void TheTabShowsWhyAModIsNotPlayedAndTheGamesOrder()
    {
        var mods = new FakeMods();
        var context = Context(mods, "gate-toll", "wayside-shrine", "future-mod");
        var model = new LauncherModel(context, null);
        var screen = new LauncherScreen(model, context, new ScriptedSurface(1280, 720) { Frameless = true });
        screen.Handle(NextTab);
        screen.Handle(NextTab);
        Assert.True(screen.ModsShown);
        screen.Render(new Drawing.Canvas(1280, 720));
        // the check runs beside the drawing and is waited for only briefly (the launcher draws the tab again until it is in):
        //   on a slow machine the first frame still says "Checking the mods…", so the test waits for it and draws again
        Assert.True(SpinWait.SpinUntil(() => !model.ModsChecking, TimeSpan.FromSeconds(30)), "the mod check did not finish");
        screen.Render(new Drawing.Canvas(1280, 720));
        var drawn = string.Join("\n", screen.Blocks.Select(b => b.What));
        Assert.Contains("status Not played: needs a program of version >=2.0.0", drawn, StringComparison.Ordinal);
        Assert.Contains("status Played as number 2: after the mods it requires or loads after.", drawn, StringComparison.Ordinal);
        Assert.Contains("status 1 ticked mod is not played: see why under it.", drawn, StringComparison.Ordinal);
        Assert.Contains("mod hd-portraits", drawn, StringComparison.Ordinal);
    }

    [Fact]
    public void RemoveOldCopiesAsksTheHost()
    {
        var mods = new FakeMods();
        var context = Context(mods);
        var screen = new LauncherScreen(new LauncherModel(context, null), context, new ScriptedSurface(1280, 720) { Frameless = true });
        screen.Handle(NextTab);
        screen.Handle(NextTab);
        screen.Render(new Drawing.Canvas(1280, 720));
        var plate = screen.Area(LauncherScreen.Item.ModsClean);
        screen.Handle(new PointerPressed(plate.X + 4, plate.Y + 4));
        screen.Handle(new PointerReleased(plate.X + 4, plate.Y + 4));
        Assert.Equal(1, mods.Removed);
    }

    /// <summary>
    /// The box "Developer mode (for making mods)" under the list (loader question 8): Tab reaches it after the two plates, Enter turns
    /// it on and writes dev.mode; set by --dev it cannot change.
    /// </summary>
    [Fact]
    public void TheDeveloperModeBoxWritesDevMode()
    {
        var result = Run(Context(new FakeMods(), "wayside-shrine"), NextTab, NextTab, Tab, Tab, Tab, Enter, Escape);
        Assert.True(result.Settings.DevMode);
        Assert.Equal(true, (bool?)result.Changes["dev.mode"]);
        Assert.False(Run(Context(new FakeMods(), "wayside-shrine"), NextTab, NextTab, Escape).Changes.ContainsKey("dev.mode"));
        var fixedByCli = Context(new FakeMods(), "wayside-shrine") with { FixedKeys = new Dictionary<string, string> { ["dev.mode"] = "--dev" } };
        Assert.False(Run(fixedByCli, NextTab, NextTab, Tab, Tab, Tab, Enter, Escape).Changes.ContainsKey("dev.mode"));
    }

    /// <summary>DARKLANDS_LAUNCHER_SHOTS=folder: the Mods tab in a few states, at the largest and the smallest size.</summary>
    [Fact]
    public void Screenshots()
    {
        if (Environment.GetEnvironmentVariable("DARKLANDS_LAUNCHER_SHOTS") is not { Length: > 0 } folder)
        {
            return;
        }
        Directory.CreateDirectory(folder);
        void Shot(string name, LauncherContext context, int width, int height, params LauncherInput[] script)
        {
            var surface = new ScriptedSurface(width, height, script) { Frameless = true };
            new Launcher().Run(context, surface);
            PngCodec.Write(new RgbaImage(width, height, surface.Frames[^1]), Path.Combine(folder, name + ".png"));
        }
        // three ticked (gate-toll before the shrine it loads after, a mod needing a later program), three not; the keyboard on the
        //   second line (its tooltip)
        var mixed = Context(new FakeMods(), "gate-toll", "wayside-shrine", "future-mod");
        Shot("mods-1280x720", mixed, 1280, 720, NextTab, NextTab, Down);
        Shot("mods-960x540", mixed, 960, 540, NextTab, NextTab, Down);
        // the pointer on the first line's up arrow (lit), no tooltip yet
        Shot("mods-none-ticked-1280x720", Context(new FakeMods()), 1280, 720, NextTab, NextTab, Escape);
        // a long list at the smallest size: it scrolls with the line chosen (the last one)
        var many = new FakeMods();
        many.Offered.AddRange(Enumerable.Range(1, 12).Select(i => $"extra-mod-{i:00}"));
        Shot("mods-scrolled-960x540", Context(many, "wayside-shrine"), 960, 540, [NextTab, NextTab, .. Enumerable.Repeat<LauncherInput>(Down, 17), new PointerMoved(5, 5), Escape]);
        // a zip dropped on the window: added, ticked, the tab opened, the notice says so
        Shot("mods-dropped-zip-1280x720", Context(new FakeMods(), "wayside-shrine"), 1280, 720, new PathDropped(@"C:\Downloads\new-mod-1.0.0.zip"));
        // no mods yet
        var empty = new FakeMods();
        empty.Offered.Clear();
        Shot("mods-empty-1280x720", Context(empty), 1280, 720, NextTab, NextTab, Escape);
        // packs as mods: a picture pack and two translations ticked (the first not played: one language at a time), the keyboard on it
        var packs = new FakeMods();
        packs.Offered.AddRange(["old-pictures", "words-one", "words-two"]);
        Shot("mods-packs-1280x720", Context(packs, "wayside-shrine", "old-pictures", "words-one", "words-two"), 1280, 720,
            NextTab, NextTab, Down, Down, new PointerMoved(5, 5), Escape);
        // developer mode turned on with the keyboard: the box ticked, the notice, its tooltip; and the smallest size
        Shot("mods-dev-mode-1280x720", mixed, 1280, 720, NextTab, NextTab, Tab, Tab, Tab, Enter);
        Shot("mods-dev-mode-960x540", mixed, 960, 540, NextTab, NextTab, Tab, Tab, Tab, Enter);
        Shot("mods-dev-mode-no-tip-1280x720", mixed, 1280, 720, NextTab, NextTab, Tab, Tab, Tab, Enter, new PointerMoved(5, 5), Escape);
    }
}
