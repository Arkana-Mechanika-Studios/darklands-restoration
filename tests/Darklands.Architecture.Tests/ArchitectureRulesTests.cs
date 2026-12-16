namespace Darklands.Architecture.Tests;

/// <summary>
/// The dependency direction of docs/ARCHITECTURE-RULES.md, checked on the compiled assemblies. Each rule holds for the code as it is;
/// the places that break a rule today are listed as known exceptions with their reason, so the test is green and blocks every new
/// break. A known exception that no longer breaks the rule fails the test too: take it off the list.
/// </summary>
public sealed class ArchitectureRulesTests
{
    private const string Core = "Darklands.Core";
    private const string Persistence = "Darklands.Persistence";
    private const string Content = "Darklands.Content";
    private const string Cards = "Darklands.Cards";
    private const string Simulation = "Darklands.Simulation";
    private const string Platform = "Darklands.Platform";
    private const string Rendering = "Darklands.Rendering";
    private const string Audio = "Darklands.Audio";
    private const string Mt32 = "Darklands.Audio.Mt32";
    private const string Launcher = "Darklands.Launcher";
    private const string DevConsole = "Darklands.DevConsole";
    private const string DevTools = "Darklands.DevTools";
    private const string Presentation = "Darklands.Presentation";
    private const string Headless = "Darklands.Host.Headless";
    private const string Sdl = "DarklandsRP"; // Darklands.Host.Sdl builds the program players start
    private const string Localization = "Darklands.Localization";
    private const string WorkshopText = "Darklands.Workshop.Text";
    private const string CardMap = "Darklands.CardMap";
    private const string WorkshopCards = "Darklands.Workshop.Cards";

    /// <summary>The game: its model, rules, files and saved games. It knows nothing of screens, devices or hosts.</summary>
    private static readonly string[] Game = [Core, Persistence, Content, Cards, Simulation];

    /// <summary>What each product assembly may reference among the product assemblies (dependencies point down, ARCHITECTURE.md "Layers").</summary>
    private static readonly Dictionary<string, string[]> MayReference = new()
    {
        [Core] = [],
        [Persistence] = [Core],
        [Content] = [Core],
        [Cards] = [Core, Content],
        [Simulation] = [Core, Content, Cards],
        [Platform] = [],
        [Rendering] = [Platform],
        [Audio] = [Platform, Content, Core],
        [Mt32] = [Audio, Platform, Content, Core],
        [Launcher] = [Platform],
        [Localization] = [], // message ids to text (Fluent packs over the original text); it knows no game rules
        [DevConsole] = [Core],
        [DevTools] = [Platform], // the developer's inspector; the hosts reference it only in DevTools builds
        [Presentation] = [Core, Persistence, Content, Cards, Simulation, Platform, Audio, Localization],
        [Headless] = [Core, Persistence, Content, Cards, Simulation, Platform, Audio, Mt32, Rendering, DevConsole, DevTools, Localization, Presentation],
        [Sdl] = [Core, Persistence, Content, Cards, Simulation, Platform, Audio, Mt32, Rendering, DevConsole, DevTools, Launcher, Localization, Presentation],
        // the Workshop's translators' editor without its window: the game's template, check, fonts and layout; nothing references it
        [WorkshopText] = [Core, Persistence, Content, Cards, Simulation, Platform, Audio, Localization, Presentation],
        // the card map (a developer's and modder's tool): it reads the scripts as source text and the game's data; nothing references it
        [CardMap] = [Core, Content],
        // the Workshop's card database (its Cards page): the card map's tables, the cards drawn by the game's own card text layout;
        //   only the Workshop references it
        [WorkshopCards] = [Core, Persistence, Content, Cards, Simulation, Platform, Audio, Localization, Presentation, CardMap],
    };

    /// <summary>The scan sees every use: no member or type token of the product code is left unresolved.</summary>
    [Fact]
    public void EveryTokenOfTheProductCodeResolves()
    {
        foreach (var name in Dependencies.Products)
        {
            Assert.NotEmpty(Dependencies.Uses(name));
        }
        Assert.Empty(Dependencies.Unresolved);
    }

    [Fact]
    public void EveryProductAssemblyHasARow()
    {
        Assert.Equal(Dependencies.Products.Order(), MayReference.Keys.Order());
    }

    [Fact]
    public void EachAssemblyReferencesOnlyTheLayersBelowIt()
    {
        var breaks = new List<string>();
        foreach (var name in Dependencies.Products)
        {
            foreach (var reference in References(name))
            {
                if (!MayReference[name].Contains(reference))
                {
                    breaks.Add($"{name} -> {reference}");
                }
            }
        }
        Assert.True(breaks.Count == 0, "references against the layers:\n" + string.Join("\n", breaks));
    }

    /// <summary>The game never references a screen, a device, a host or a host feature; nothing references a host.</summary>
    [Fact]
    public void TheGameDependsOnNoPresentationAndNoHost()
    {
        string[] above = [Platform, Rendering, Audio, Mt32, Launcher, DevConsole, DevTools, Presentation, Headless, Sdl];
        foreach (var name in Game)
        {
            Assert.Empty(References(name).Intersect(above));
        }
        foreach (var name in Dependencies.Products)
        {
            Assert.DoesNotContain(Headless, References(name));
            Assert.DoesNotContain(Sdl, References(name));
            if (name is not (Headless or Sdl))
            {
                // the developer console, the inspector, the launcher and the HD backend are host features
                Assert.Empty(References(name).Intersect([DevConsole, DevTools, Launcher, Rendering]));
            }
        }
    }

    /// <summary>
    /// The game carries text ids, never resolved text (docs/LOCALISATION.md, "How text will be identified"): no assembly of the game
    /// references Darklands.Localization or uses one of its types, so a language can never change an outcome; the localiser knows no
    /// game type (it maps ids to text and nothing else); only the views and the hosts may resolve ids to text.
    /// </summary>
    [Fact]
    public void TheGameResolvesNoText()
    {
        string[] mayResolve = [Presentation, Headless, Sdl, WorkshopText];
        foreach (var name in Dependencies.Products)
        {
            if (!mayResolve.Contains(name))
            {
                Assert.DoesNotContain(Localization, References(name));
            }
        }
        foreach (var name in Game)
        {
            Assert.DoesNotContain(Dependencies.Uses(name), use => use.Target.Assembly.GetName().Name == Localization);
        }
        Assert.Empty(References(Localization));
        Assert.DoesNotContain(Dependencies.Uses(Localization),
            use => use.Target.Assembly.GetName().Name is { } a && a != Localization && Dependencies.Products.Contains(a));
        // The original's words for the rules' messages (Content's OriginalMessageText, GameAssets.MessageText) are for the screens only.
        foreach (var name in new[] { Core, Persistence, Cards, Simulation })
        {
            Assert.DoesNotContain(Dependencies.Uses(name), use =>
                use.Target.FullName == "Darklands.Content.Formats.Text.Strings.OriginalMessageText" ||
                use.Target.FullName == "Darklands.Content.GameAssets" && use.Member.Contains("MessageText", StringComparison.Ordinal));
        }
        // The original's word tables (Content's OriginalWords): the rules keep numbers; the screens and the card texts word them (the
        // cards as the original's card code does: the card-text variables and the shop name a card leaves out).
        foreach (var name in new[] { Core, Persistence, Simulation })
        {
            Assert.DoesNotContain(Dependencies.Uses(name), use =>
                use.Target.FullName is "Darklands.Content.Formats.Text.Strings.OriginalWords" or "Darklands.Content.Formats.Text.Strings.WordTable" ||
                use.Target.FullName is "Darklands.Content.GameAssets" or "Darklands.Content.WorldData" && use.Member.Contains("Words", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// The game's records are read in one place, the data layer (Darklands.Content.GameData, release 1.3 step 1): no other type of the
    /// program decodes the record files (items and names, cities, places, descriptions, saints' texts, formulae, enemies). Every
    /// reader takes them from the layer, so a mod's change laid over the records there (release 1.3) reaches all of them, and a
    /// reader that decoded a file itself would quietly keep the original's values.
    /// </summary>
    [Fact]
    public void OnlyTheDataLayerDecodesTheRecords()
    {
        var breaks = Owners(Dependencies.Products, use => RecordDecoders.Contains(use.Target.FullName ?? "")
            && use.Owner.FullName != use.Target.FullName);
        Check(breaks, ["Darklands.Content.GameData"], "readers that decode a record file themselves", KnownRecordDecoders);
    }

    /// <summary>The decoders of the files that hold the game's records.</summary>
    private static readonly HashSet<string> RecordDecoders =
    [
        "Darklands.Content.Formats.World.DarklandListDecoder", "Darklands.Content.Formats.World.DarklandCitiesDecoder",
        "Darklands.Content.Formats.World.DarklandLocationsDecoder", "Darklands.Content.Formats.World.DarklandDescriptionsDecoder",
        "Darklands.Content.Formats.World.SaintsDecoder", "Darklands.Content.Formats.World.AlchemyDecoder",
        "Darklands.Content.Formats.Battles.EnemyCatalogueDecoder",
    ];

    /// <summary>The places that decode a record file outside the data layer, and why.</summary>
    private static readonly Dictionary<string, string> KnownRecordDecoders = new()
    {
        ["Darklands.Content.Formats.Text.Strings.OriginalTextExtractor"] =
            "the translators' template is the game's own text as the player's files hold it, never the records a mod changed",
        ["Darklands.Content.Records.NewEnemies"] =
            "the mods' new enemy types (release 1.3 R5a): it decodes the copies of a base's sheets, with the mod's numbers written in, and "
            + "appends them to the catalogue the data layer builds (GameData calls it, and nothing else)",
    };

    /// <summary>
    /// The rules are deterministic and do no I/O (ARCHITECTURE.md "Principles"): no file system, no console, no environment variable, no
    /// wall clock, no System.Random in the model, the card scripts and the simulation. A tester's trace or the oracle's feed is a
    /// plain hook the hosts set (Darklands.Presentation TesterHooks.Apply, given the host's environment reader). Time and chance come in through IRandomSource and the
    /// game's own clock; files come in through Content.
    /// </summary>
    /// <summary>
    /// The travel map's tile geometry (a picture pack's bigger cells, release 1.3) is display only: no assembly of the game uses it, nor
    /// the map layer or the season files drawn with it, so a pack can never change where the party goes, what it meets or what is saved
    /// (DESIGN-map-tiles-2026-12-15, section 1; the logical view the steps read keeps the original's numbers in the screen).
    /// </summary>
    [Fact]
    public void TheGameNeverUsesTheMapsTileGeometry()
    {
        string[] display = ["Darklands.Platform.TileGeometry", "Darklands.Platform.MapLayer", "Darklands.Platform.MapLayerItem",
            "Darklands.Platform.MapSeasons", "Darklands.Platform.MapSeasonMode", "Darklands.Platform.MapIcons"];
        foreach (var name in Game)
        {
            Assert.DoesNotContain(Dependencies.Uses(name), use => display.Contains(use.Target.FullName));
        }
    }

    [Fact]
    public void TheRulesDoNoIoAndReadNoClock()
    {
        var breaks = Owners([Core, Cards, Simulation], use => IsIoOrClock(use));
        Check(breaks, KnownIoOrClock, "I/O or the wall clock in the rules");
    }

    /// <summary>The places in the rules that do I/O or read the wall clock today, and why.</summary>
    private static readonly Dictionary<string, string> KnownIoOrClock = new();

    /// <summary>
    /// The views read no environment variable either: the tester's traces and the oracle's timings of the screens are plain hooks the
    /// hosts set, through TesterHooks.Apply with the host's environment reader, before the game starts.
    /// </summary>
    [Fact]
    public void TheViewsReadNoEnvironment()
    {
        var breaks = Owners([Presentation], use => IsEnvironmentRead(use));
        Check(breaks, KnownEnvironmentReaders, "environment reads in the views");
    }

    /// <summary>The places in the views that read the environment today, and why.</summary>
    private static readonly Dictionary<string, string> KnownEnvironmentReaders = new();

    /// <summary>
    /// Views only show and ask: a screen draws, reads the player and hands the choice to the rules; it does not write the game's
    /// model itself (no field store, no property setter on a Darklands.Core type). The screens that still apply a rule inline are
    /// listed with the rule they apply; each comes off the list when the rule moves into Core or Simulation (with the screen's
    /// move onto the command layer, docs/COMMANDS.md).
    /// </summary>
    [Fact]
    public void ViewsDoNotWriteTheGameModel()
    {
        var breaks = Owners([Presentation], use => use.Write && Dependencies.AssemblyOf(use.Target) == Core);
        Check(breaks, KnownModelWriters, "screens that write the game model");
    }

    private static readonly Dictionary<string, string> KnownModelWriters = new()
    {
        ["Darklands.Presentation.DarklandsGame"] = "the game's top loop (the card, the map position, a battle to resume, the clock seed, a loaded game's orders), not a view; goes to Simulation with the screens",
        ["Darklands.Presentation.Battles.BattleScreen"] = "the battle's whole loop runs in the screen (set-up, clock, orders, combatants, the cursor keys); the battle screen refactor is LAST (PLAN-1.0)",
        ["Darklands.Presentation.BattleScreens"] = "battle set-up and end inline (battles fought, the orders' flags)",
        ["Darklands.Presentation.CharacterCreationScreen"] = "creation builds the new party and the starting state inline (figures, roster place, date, city)",
        ["Darklands.Presentation.PartyRosterScreen"] = "the roster menu's selection and record buffer kept in the model's PartyMenuState",
        ["Darklands.Presentation.CampScreen"] = "the camp's day loop inline (risk, teacher, hourglass)",
        ["Darklands.Presentation.AlchemyScreen"] = "the batch count the player chooses is stored into the brewing rule's batch",
        ["Darklands.Presentation.OverlandScreen"] = "map travel inline (position, location, leave mode)",
        ["Darklands.Presentation.SaveGameDialog"] = "a save names the battle file in the state before writing",
    };

    /// <summary>Saved games are read and written by the screens that save and load, and by the game's start, nowhere else in the views.</summary>
    [Fact]
    public void OnlyTheSaveAndLoadPlacesUseTheSavedGames()
    {
        var breaks = Owners([Presentation], use => Dependencies.AssemblyOf(use.Target) == Persistence);
        Check(breaks, SaveAndLoadPlaces, "views that use Darklands.Persistence", KnownPersistenceUsers);
    }

    /// <summary>The places that save and load by design (and the input recording's replay, which writes the game at its end as a .SAV to compare, R-1).</summary>
    private static readonly HashSet<string> SaveAndLoadPlaces =
    [
        "Darklands.Presentation.DarklandsGame", "Darklands.Presentation.LoadGameScreen", "Darklands.Presentation.SaveGameDialog",
        "Darklands.Presentation.Recording.GameReplay",
    ];

    private static readonly Dictionary<string, string> KnownPersistenceUsers = new()
    {
        ["Darklands.Presentation.Battles.BattleScreen"] = "reads and writes the combatant .tmp records itself (the battle screen refactor is LAST)",
        ["Darklands.Presentation.CharacterCreationScreen"] = "reads the characters of a saved game for the party menu's pick",
    };

    /// <summary>Views ask the player through GameUi (the one door for keys, the mouse and the commands): no screen reads the host's input itself.</summary>
    [Fact]
    public void ViewsAskThroughGameUi()
    {
        var breaks = Owners([Presentation], use => use.Target.FullName is "Darklands.Platform.IInput" or "Darklands.Platform.IHost");
        // the input recording (R-1) is no view: it wraps the host the game is given, and its replay is the host
        Check(breaks, ["Darklands.Presentation.GameUi", "Darklands.Presentation.DarklandsGame", "Darklands.Presentation.Recording.GameRecording",
            "Darklands.Presentation.Recording.GameReplay"], "views that read the host's input", []);
    }

    private static IEnumerable<string> References(string name) =>
        Dependencies.Load(name).GetReferencedAssemblies().Select(a => a.Name ?? "").Where(Dependencies.Products.Contains);

    private static readonly HashSet<string> IoTypes =
    [
        "System.IO.File", "System.IO.Directory", "System.IO.FileInfo", "System.IO.DirectoryInfo", "System.IO.FileStream",
        "System.IO.StreamReader", "System.IO.StreamWriter", "System.Console", "System.Random", "System.Diagnostics.Stopwatch",
    ];

    private static bool IsIoOrClock(Use use) =>
        use.Target.FullName is { } name
        && (IoTypes.Contains(name)
            || name is "System.DateTime" or "System.DateTimeOffset" && use.Member is "get_Now" or "get_UtcNow" or "get_Today"
            || name == "System.Environment" && use.Member.StartsWith("get_TickCount", StringComparison.Ordinal)
            || IsEnvironmentRead(use)
            || name == "System.Threading.Thread" && use.Member == "Sleep");

    private static bool IsEnvironmentRead(Use use) =>
        use.Target.FullName == "System.Environment" && use.Member.StartsWith("GetEnvironmentVariable", StringComparison.Ordinal);

    /// <summary>The types of <paramref name="assemblies"/> that make a use <paramref name="breaks"/> matches, each with its first such use.</summary>
    private static Dictionary<string, Use> Owners(string[] assemblies, Func<Use, bool> breaks)
    {
        var owners = new Dictionary<string, Use>();
        foreach (var assembly in assemblies)
        {
            foreach (var use in Dependencies.Uses(assembly).Where(breaks))
            {
                owners.TryAdd(use.Owner.FullName ?? use.Owner.Name, use);
            }
        }
        return owners;
    }

    private static void Check(Dictionary<string, Use> breaks, Dictionary<string, string> known, string what) => Check(breaks, [], what, known);

    /// <param name="byDesign">The types the rule allows (its doors): never a break.</param>
    private static void Check(Dictionary<string, Use> breaks, HashSet<string> byDesign, string what, Dictionary<string, string> known)
    {
        Assert.All(known.Values, reason => Assert.False(string.IsNullOrWhiteSpace(reason)));
        var found = breaks.Keys.Except(byDesign).ToList();
        var added = found.Except(known.Keys).Order().Select(k => breaks[k].ToString()).ToList();
        var gone = known.Keys.Except(found).Order().ToList();
        Assert.True(added.Count == 0, $"new {what} (move the work where it belongs, or list it with its reason):\n" + string.Join("\n", added));
        Assert.True(gone.Count == 0, $"known exceptions that no longer apply (take them off the list):\n" + string.Join("\n", gone));
    }
}
