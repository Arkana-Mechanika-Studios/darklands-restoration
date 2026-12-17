using Darklands.Platform.Reporting;
using Darklands.Platform;
using Darklands.Audio;
using Darklands.Audio.Packs;
using Darklands.Content;
using Darklands.Host.Sdl;
using Darklands.Launcher;
using Darklands.Presentation;
using Darklands.Rendering;

// Darklands, on SDL3.
//   Walpurgis [game folder] [options] [-- <the game's DOS command line: -Q, -O, -A<letter>>]
// The options are listed by --help (CommandLineUsage.Text); hold Shift as the program starts for the launcher.
// --sound-test checks the sound without the game window: SDL's audio driver and devices, beeps through each way of feeding SDL,
// then a little of the game's
// music on the card the settings choose, each with a plain verdict (SoundCheck). DARKLANDS_AUDIO_MODE=queue or native feeds the
// audio device another way than SDL's callback (SdlAudioOutput), for a system where that stays silent.
// The options come from the command line, else the environment variables, else the settings file walpurgis.settings.json
// (--settings, else next to the program, else %APPDATA%\Walpurgis; without one a commented template is written on the
// first run, --write-settings writes it where asked; docs/SETTINGS.md), else the defaults.
// The window is 720x400 (the text screen's own resolution; the 320x200 graphics screen is doubled to 640x400 and centred),
// N times that with --scale N, or any size with --resolution (both pictures keep their aspect).
// The program start shows the BANNER.DAT banner on the 80x25 text screen; its 8x16 font is the file of --text-font or of
// DARKLANDS_TEXT_FONT (a 4096-byte VGA BIOS font dump, or its base64), else a built-in one.
// The saved games (DKSAVEn.SAV) go to the game folder's SAVES, shared with the original; savesFolder in the settings file,
// DARKLANDS_SAVES or --saves <folder> put them elsewhere. When none is set and the game folder's SAVES cannot be written (a game
// under Program Files), they go to %APPDATA%\Walpurgis\SAVES, with a warning on the error output (SaveLocation).
// The sound is the game's choice: CONFIG.DRK's card and the driver files of its letter, or of the DOS command line's -A<letter>
// (a/p/r/i/n + SOUND.DLC/.DLB; i: the PC speaker; in the GOG release these are the Roland driver for "Roland + Sound Blaster");
// --sound names another card. The Roland driver's MIDI is played
// by Munt's mt32emu with the ROMs of --mt32-roms, DARKLANDS_MT32_ROMS, the settings file, else MT32_ROMS next to the program
// (a folder with the ROM files or with MT32, CM32L subfolders); without them the OPL3 FM drivers
// play instead (a warning on the error output). The settings file's sound.configDrk replaces CONFIG.DRK's card, port, IRQ and DMA.
// The text screen's font: --text-font, DARKLANDS_TEXT_FONT, the settings file or local/paths.json "textfont".
// The game folder defaults to %DARKLANDS_DIR%, the settings file, then a few usual places.
// F11 opens the developer console (Darklands.DevConsole, a host feature outside the game; the settings file's console section,
// --no-console turns it off): commands that show and change the game being played, drawn over the window in a TrueType font.
// Sound diagnostics (environment only): DARKLANDS_AUDIO_TRACE=<file> writes the game's calls to the sound, the numbers the drivers
// carry out and the MIDI they send; DARKLANDS_AUDIO_RECORD=<file> writes what the audio device is given (raw 16-bit stereo).
// On Windows the program opens no console window: its messages go to the terminal it was started from, to a redirect, and to the
// session log; --log-window opens a console window of its own for them (ConsoleWindow).

ConsoleWindow.Connect(ownWindow: args.TakeWhile(a => a != "--").Contains("--log-window"));
// the tester's traces and the oracle's feeds from the environment (off unless their variables are set)
TesterHooks.Apply(Environment.GetEnvironmentVariable);

// the release version (Directory.Build.props): the window title, the start screen's corner, the console, --version
var version = typeof(SdlHost).Assembly
    .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
    .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "";
if (args.Contains("--version"))
{
    Console.WriteLine(ProgramNames.Name + " " + version);
    return 0;
}
if (args.TakeWhile(a => a != "--").Any(a => a is "--help" or "-h" or "-?" or "/?"))
{
    Console.WriteLine(CommandLineUsage.Text);
    return 0;
}

var arguments = args.ToList();
var dash = arguments.IndexOf("--");
List<string>? commandLine = dash < 0 ? null : arguments[(dash + 1)..];
if (dash >= 0)
{
    arguments.RemoveRange(dash, arguments.Count - dash);
}
string? Option(string name)
{
    var i = arguments.IndexOf(name);
    if (i < 0 || i + 1 >= arguments.Count)
    {
        return null;
    }
    var value = arguments[i + 1];
    arguments.RemoveRange(i, 2);
    return value;
}

var settingsFile = Option("--settings");
var writeSettings = Option("--write-settings");
if (writeSettings is not null)
{
    var written = SettingsFile.TryWriteTemplate(writeSettings, out var writeMessage);
    (written ? Console.Out : Console.Error).WriteLine(writeMessage);
    return written ? 0 : 1;
}
// the launcher (Darklands.Launcher, the settings screen before the game): --setup (Walpurgis Launcher) or Shift held as the
// program starts show it, --no-launcher never; else it comes on the first run, when the game cannot be
// found and when the game could not start
var setup = arguments.Remove("--setup");
arguments.Remove("--log-window"); // taken at the start (ConsoleWindow.Connect)
var noLauncher = arguments.Remove("--no-launcher");
var soundCheck = arguments.Remove("--sound-test");
// a pack's fonts' pictures are read with the program's PNG reader (font packs, docs/LOCALISATION.md)
Darklands.Presentation.FontPack.ReadImage = Darklands.Rendering.PngCodec.ReadAlpha;
Darklands.Presentation.Graphics.PackCapitals.ReadImage = path => { var image = Darklands.Rendering.PngCodec.Read(path); return (image.Width, image.Height, image.Argb); };
Darklands.Presentation.Graphics.ModPictures.ReadImage = path => { var image = Darklands.Rendering.PngCodec.Read(path); return (image.Width, image.Height, image.Argb); };
// the mods' battle figures: palette PNGs drawn by their indices, and the check's reading of them (release 1.3, battle seam Q2)
Darklands.Presentation.Battles.BattleFigures.ReadIndexed = path => Darklands.Rendering.PngCodec.ReadIndexed(File.ReadAllBytes(path));
Darklands.Simulation.Mods.ModFigures.ReadPng = Darklands.Rendering.PngCodec.ReadSizeAndIndices;
Darklands.Presentation.FontPack.LoadScalable = json => (Darklands.Rendering.TtfFont.Load(json, out var why), why);
// the translators' commands (docs/LOCALISATION.md): they write or check, then stop
var translatorTemplate = Option("--translator-template");
var checkLanguagePack = Option("--check-language-pack");
var pseudoLanguagePack = Option("--pseudo-language-pack");
var editionPack = Option("--edition-pack");
var makeFontPack = Option("--make-font-pack");
var fontScripts = Option("--scripts") ?? "latin";
var fromEdition = Option("--from-edition");
var editionLanguage = Option("--edition-language") ?? "de";
var editionVariables = Option("--edition-variables");
var textBoxes = Option("--text-boxes");
// a translation test (the Workshop's Play in game): with a language pack only, never in normal play
var startAt = Option("--start-at");
// a scenario (the Workshop's Cards page: Play this card / this branch): a Quick Start party at a card, the world set as its file says
var scenarioFile = Option("--scenario");
// a developer's step: the boxes of a run without the game's words, the ones the Workshop ships
if (Option("--strip-text-boxes") is { } strippedBoxes)
{
    return textBoxes is null
        ? Fail("--strip-text-boxes needs --text-boxes <the run's boxes folder>")
        : Darklands.Presentation.TranslatorCommands.WriteStrippedBoxes(textBoxes, strippedBoxes, Console.Out);
}
// --mod <folder or name>, once per mod (docs/MODS.md): replaces the settings file's mods
var mods = new List<string>();
while (Option("--mod") is { } mod)
{
    mods.Add(mod);
}
// the mod check (mod spec §11, release 1.3 L1): the mods named, read and checked together as the game would, then stop
var checkMods = new List<string>();
while (Option("--check-mod") is { } checkedMod)
{
    checkMods.Add(checkedMod);
}
var checkModJson = arguments.Remove("--json");
var cli = new CommandLineOptions
{
    SdlLibrary = Option("--sdl"),
    NoAudio = arguments.Remove("--no-audio"),
    Sound = Option("--sound"),
    ScreenshotsFolder = Option("--screenshots"),
    SavesFolder = Option("--saves"),
    TextFont = Option("--text-font"),
    Mt32Roms = Option("--mt32-roms"),
    AudioPack = Option("--audio-pack"),
    LanguagePack = Option("--language-pack"),
    FontPack = Option("--font-pack"),
    SoundFont = Option("--soundfont"),
    NoBanner = arguments.Remove("--no-banner"),
    NoIntro = arguments.Remove("--no-intro"),
    NoMods = arguments.Remove("--no-mods"),
    Scale = Option("--scale"),
    Resolution = Option("--resolution"),
    Fullscreen = arguments.Remove("--fullscreen"),
    HdPack = Option("--hd-pack"),
    CleanDrawing = arguments.Remove("--clean-drawing"),
    Filter = Option("--filter"),
    ModPictures = Option("--mod-pictures"),
    NoNaturalTerrain = arguments.Remove("--no-natural-terrain"),
    NoSmoothTravel = arguments.Remove("--no-smooth-travel"),
    NoTravellerShadow = arguments.Remove("--no-traveller-shadow"),
    TerrainLayering = arguments.Remove("--terrain-layering"),
    NoTerrainLayering = arguments.Remove("--no-terrain-layering"),
    NoConsole = arguments.Remove("--no-console"),
    Dev = arguments.Remove("--dev"),
    NoMouseWheel = arguments.Remove("--no-mouse-wheel"),
    NoCardMenuKeys = arguments.Remove("--no-card-menu-keys"),
    InterfaceMode = Option("--interface")?.Trim().ToLowerInvariant(),
    RulesPreset = Option("--rules"),
    Mods = mods,
    GameCommandLine = commandLine,
    GameFolder = arguments.FirstOrDefault(),
};
if (startAt is not null && cli.LanguagePack is null)
{
    Console.Error.WriteLine("--start-at needs --language-pack <folder>: it starts a translation test of that pack");
    Console.Error.WriteLine(CommandLineUsage.Text);
    return 2;
}
// a translation test opens no launcher (the Workshop starts it), nor does a scenario
noLauncher |= startAt is not null || scenarioFile is not null;
Darklands.Simulation.GameScenario? scenario = null;
if (scenarioFile is not null)
{
    scenario = File.Exists(scenarioFile) ? Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(scenarioFile), out var scenarioError) : null;
    if (scenario is null)
    {
        Console.Error.WriteLine($"--scenario {scenarioFile}: not a scenario file");
        return 2;
    }
}
// what is left is the game folder; an unknown option (or one missing its value) is said so, not taken as the folder
if (CommandLineUsage.Unknown(arguments) is { } unknown)
{
    Console.Error.WriteLine($"Unknown option or missing value: {unknown}");
    Console.Error.WriteLine(CommandLineUsage.Text);
    return 2;
}
// the first start after the rename to Walpurgis (1.3): an older version's portable darklands.settings.json is renamed in place,
// its %APPDATA%\DarklandsRestoration copied to %APPDATA%\Walpurgis, once and without overwriting (EarlierNames); said below
var carriedOver = EarlierNames.CarryOver();
var settingsPath = SettingsFile.Locate(settingsFile);
// the session log (logs folder beside the settings file) and the crash handler: docs/REPORTING.md
var reports = ReportHost.Start(settingsPath, version, args, logIt: !soundCheck);
new CrashHandler(reports, CrashHandler.ShowWithSdl, Console.Error.WriteLine).Install();
// what was carried over, now that the session log takes the error output too
foreach (var line in carriedOver)
{
    Console.Error.WriteLine(line);
}
var firstRun = settingsPath is null;
GameSettings fileSettings = new();
if (settingsPath is null && !soundCheck && translatorTemplate is null && checkLanguagePack is null && pseudoLanguagePack is null && editionPack is null && makeFontPack is null
    && checkMods.Count == 0)
{
    settingsPath = SettingsFile.WriteFirstRunTemplate(Console.Error.WriteLine);
    reports.SettingsFile = settingsPath;
}
else if (settingsPath is not null)
{
    var load = SettingsFile.Load(settingsPath);
    foreach (var problem in load.Problems)
    {
        Console.Error.WriteLine(problem);
    }
    fileSettings = load.Settings;
}
if (Resolve(fileSettings) is not { } settings)
{
    return 1;
}
var folder = FindGameFolder(settings.GameFolder, settingsPath);
if (checkMods.Count > 0)
{
    return CheckMods(checkMods, folder, checkModJson);
}
if (translatorTemplate is not null || checkLanguagePack is not null || pseudoLanguagePack is not null || editionPack is not null || makeFontPack is not null)
{
    if (folder is null)
    {
        Console.Error.WriteLine("The game's files were not found: give the game folder (Walpurgis <game folder> ...).");
        return 1;
    }
    return makeFontPack is not null ? Darklands.Presentation.TranslatorCommands.MakeFontPack(folder, makeFontPack, fontScripts, Console.Out)
        : translatorTemplate is not null ? Darklands.Presentation.TranslatorCommands.WriteTemplate(folder, translatorTemplate, textBoxes, Console.Out)
        : pseudoLanguagePack is not null ? Darklands.Presentation.TranslatorCommands.WritePseudoPack(folder, pseudoLanguagePack, textBoxes, Console.Out)
        : editionPack is not null ? (fromEdition is null
            ? Fail("--edition-pack needs --from-edition <the other edition's game folder>")
            : Darklands.Presentation.TranslatorCommands.WriteEditionPack(folder, fromEdition, editionLanguage, editionPack, textBoxes, Console.Out, editionVariables))
        : Darklands.Presentation.TranslatorCommands.CheckPack(folder, checkLanguagePack!, textBoxes, Console.Out);
}
NoteRun();
// SDL3: the settings file or --sdl, else the SDL3.dll next to the program, else DARKLANDS_SDL3_PATH or the developer's
// local/paths.json "sdl", else the system's
var besideProgram = Path.Combine(AppContext.BaseDirectory, "SDL3.dll");
SdlNative.ConfigureLibrary(settings.SdlLibrary ?? (File.Exists(besideProgram) ? besideProgram : LocalPaths.Get("sdl", "DARKLANDS_SDL3_PATH")));
if (soundCheck)
{
    return SoundCheck.Run(folder, settings, Console.Out);
}
// no SDL 3 (a Linux system without it, a zip unpacked without SDL3.dll): said in plain words before any window is tried
if (!SdlNative.CanLoad())
{
    return MissingSdl.Tell();
}
LauncherReason? launch = noLauncher ? null
    : setup || StartKeys.ShiftHeldBeforeWindow() ? LauncherReason.Asked
    : folder is null ? LauncherReason.GameNotFound
    : firstRun ? LauncherReason.FirstRun
    : null;
if (folder is null && launch is null)
{
    Console.Error.WriteLine("Darklands needs the original game files (DARKLAND.EXE and its data).");
    Console.Error.WriteLine("Usage: Walpurgis <game folder>, or set gameFolder in the settings file or DARKLANDS_DIR.");
    return 1;
}

var title = ProgramNames.Name + " " + version
    + (startAt is not null && cli.LanguagePack is { } tested ? " - translation test (" + Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(tested))) + ")" : "");
var window = settings.Window ?? DisplayLayout.WindowSize(null, null);
// a picture filter drawn by shaders (display.filter) asks for SDL's GPU renderer as the window opens
var gpu = settings.Filter != PictureFilter.Sharp;
using var host = launch is null ? new SdlHost(title, window.Width, window.Height, settings.Fullscreen, gpu: gpu) : LauncherHost.Open(title, gpu);
if (launch is null && !noLauncher && StartKeys.ShiftHeldInWindow())
{
    // where the keyboard can only be read through the window (not Windows): the window becomes the launcher's
    launch = LauncherReason.Asked;
    LauncherHost.Fit(host);
}
string? startProblem = null;
while (true)
{
    if (launch is { } reason)
    {
        if (LauncherHost.Run(host, reason, startProblem, fileSettings, cli, settingsPath, version, reports, out var saved) is not { } chosen)
        {
            if (firstRun && !saved && settingsPath is not null)
            {
                // left without Play and without a change: still a first run, so the launcher shows again at the next start
                ForgetFirstRun(settingsPath);
            }
            return 0;
        }
        fileSettings = chosen;
        if (Resolve(fileSettings) is not { } resolved)
        {
            return 1;
        }
        settings = resolved;
        folder = FindGameFolder(settings.GameFolder, settingsPath);
        if (folder is null && chosen.GameFolder is { } picked && picked != settings.GameFolder)
        {
            // the folder named at the start holds no game: the one chosen on the launcher
            folder = FindGameFolder(picked, settingsPath);
        }
        if (folder is null)
        {
            (launch, startProblem) = (LauncherReason.GameNotFound, null);
            continue;
        }
        window = settings.Window ?? DisplayLayout.WindowSize(null, null);
        // a new window for the game, made as without the launcher (its own frame from the start): the launcher's goes
        host.Reopen(window.Width, window.Height, settings.Fullscreen, frameless: false, gpu: settings.Filter != PictureFilter.Sharp);
        NoteRun();
    }
    var start = new StartProgress();
    try
    {
        return Play(host, settings, folder!, version, start, settingsPath, reports, startAt, cli.LanguagePack is not null && cli.FontPack is null,
            fileSettings, cli.Overrides(Environment.GetEnvironmentVariable), scenario);
    }
    catch (Exception e) when (!start.Running && !noLauncher)
    {
        // the game could not start (a damaged HD pack, a missing file ...): back to the launcher, which says why
        Console.Error.WriteLine("Start: " + e.Message);
        reports.Screenshot = null;
        reports.Recording = null;
        host.ReportRequested = null;
        host.SettingsRequested = null;
        (launch, startProblem) = (LauncherReason.StartFailed, "The game could not start: " + e.Message);
        LauncherHost.Fit(host);
    }
}

// What a report and the session log should know of this run: the game folder, the saves folders, the settings and packs.
void NoteRun()
{
    var (s, f) = (settings, folder);
    reports.GameFolder = f;
    reports.SavesFolders.Clear();
    reports.SavesFolders.AddRange(ReportHost.SavesFolders(s, f));
    reports.Facts = () => ReportHost.Facts(s, f);
    reports.Log?.WriteLine("Game folder: " + (f ?? "none"));
    foreach (var (key, value) in ReportHost.Facts(s, f))
    {
        reports.Log?.WriteLine(key + ": " + value);
    }
}

ResolvedSettings? Resolve(GameSettings file)
{
    try
    {
        return ResolvedSettings.Resolve(cli, Environment.GetEnvironmentVariable, file);
    }
    catch (Exception e) when (e is FormatException or ArgumentException or OverflowException)
    {
        Console.Error.WriteLine(e.Message);
        return null;
    }
}

// The game in the window, with its sound, console and saves; returns the program's exit code.
static int Play(SdlHost host, ResolvedSettings settings, string folder, string version, StartProgress start, string? settingsPath, ReportService reports, string? startAt, bool languagePackAlone = false,
    GameSettings? fileSettings = null, IReadOnlyDictionary<string, string>? fixedKeys = null, Darklands.Simulation.GameScenario? scenario = null)
{
    host.Renderer = null;
    host.Filter = settings.Filter;   // the picture filter (docs/SETTINGS.md, display.filter): only how the window shows the frame
    host.Curvature = settings.CrtCurvature;
    // a picture pack's travel art (docs/PACKS.md "Travel art"): presentation only, every renderer the host gets follows these
    host.TravelArt = new TravelArtOptions(settings.NaturalTerrain, settings.SmoothTravel, settings.TravellerShadow)
    {
        TerrainLayering = settings.TerrainLayering,
    };
    // input.mouseWheel (docs/SETTINGS.md): the wheel gives up / down where they move a selection; the game plays the same
    host.MouseWheelArrows = settings.MouseWheel;
    var textFont = settings.TextFont ?? LocalPaths.Get("textfont", "DARKLANDS_TEXT_FONT");
    if (textFont is not null)
    {
        host.TextFont = Darklands.Platform.TextFont.Load(textFont);
    }
    var files = new GameFiles(folder);
    // a DARKLAND.EXE whose tables this program cannot read (the German release ...): back to the launcher, which says so,
    // instead of a game that ends at the first screen that reads them
    if (Darklands.Content.Formats.Exe.ExeVersion.Problem(files.Read("DARKLAND.EXE")) is { } exeProblem)
    {
        throw new InvalidDataException(exeProblem);
    }
    if (settings.ConfigDrk is { } config)
    {
        // the game and the sound selection then read these words as CONFIG.DRK's
        files.OverrideConfig(config.Card, config.Port, config.Irq, config.Dma);
    }
    // a translation pack changes the screens' words only (docs/LOCALISATION.md)
    // a font pack (text.fontPack, --font-pack): its fonts for the slots the translation pack has none for (Not in the original)
    var fontPack = settings.FontPack;
    // a language pack given on the command line (--language-pack) with no font: when its letters are ones the original fonts lack
    //   and it brings no font of its own, the HD fonts (packs/fonts/hd-fonts), said in the log (the launcher does the same, saying why)
    if (fontPack is null && languagePackAlone && settings.LanguagePack is { } needing
        && Darklands.Presentation.PackLetters.NeedsFonts(needing, folder) is { } needs
        && Path.Combine(AppContext.BaseDirectory, Darklands.Platform.PackLayout.Packs, "fonts", "hd-fonts") is var hdFonts && Directory.Exists(hdFonts))
    {
        fontPack = hdFonts;
        var why = $"Fonts: {needs} needs letters the original fonts don't have: HD fonts are on ({hdFonts}).";
        reports.Log?.WriteLine(why);
        Console.Error.WriteLine(why);
    }
    // the mods (docs/MODS.md): --mod or the settings file's "mods"; none: the game's own cards (Classic). Read before the packs, which
    //   lay the played mods' pictures and sound over the settings' and take a mod's language or fonts when the settings choose none
    //   (loader question 6)
    var modFolders = new List<string>();
    var mods = Darklands.Simulation.Mods.ModSet.None();
    if (settings.Mods.Count > 0)
    {
        var modBase = settings.ModsFromCommandLine || settingsPath is null ? Environment.CurrentDirectory : Path.GetDirectoryName(Path.GetFullPath(settingsPath));
        foreach (var mod in settings.Mods)
        {
            if (ModFolders.Find(mod, files.Root, modBase, Console.Error.WriteLine) is { } modFolder)
            {
                modFolders.Add(modFolder);
            }
            else
            {
                Console.Error.WriteLine($"mod {mod}: no mod folder, pack folder or zip of that name (as given, or in a mods folder next to the program, in the game folder or next to it)");
            }
        }
        mods = Darklands.Simulation.Mods.ModSet.Load(modFolders.Select(ModFolders.Read), Console.Error.WriteLine, new GameAssets(files).IsGameMessageFile,
            Darklands.Content.GameData.For(files), packs: new Darklands.Simulation.Mods.ModPackSettings(settings.LanguagePack, fontPack));
    }
    // replacement graphics (docs/SETTINGS.md, display.hdPack), then the played mods' pictures over them: drawn by Darklands.Rendering,
    //   the game plays the same
    if ((settings.HdPack is { } hdPack ? [hdPack] : Array.Empty<string>()).Concat(mods.PictureLayers).ToList() is { Count: > 0 } pictureFolders)
    {
        var pack = HdPack.Load(pictureFolders);
        // what is wrong now, and what is found when first drawn (travel art pictures, foreground masks)
        pack.ReportProblems(Console.Error.WriteLine).ToList().ForEach(Console.Error.WriteLine);
        _ = pack.PreloadAsync();
        host.Renderer = new HdRenderer(pack);
    }
    // DARKLANDS_AUDIO_TRACE=<file>: the requests the drivers carry out and the MIDI they send, as the headless host's trace: writes them
    var audioTrace = Environment.GetEnvironmentVariable("DARKLANDS_AUDIO_TRACE") is { Length: > 0 } tracePath
        ? TextWriter.Synchronized(new StreamWriter(tracePath) { AutoFlush = true })
        : null;
    // the pack that carries the sound pack's and the mods' music per card (docs/PACKS.md, docs/MODS.md); null without audio
    AudioPack? soundPack = null;
    // the mixer that plays it (developer mode's reload gives it the pack read again)
    PackMixer? soundMixer = null;
    using var audioOutput = settings.NoAudio ? null : StartAudio(host, files, settings.SoundChoice, settings.Mt32Roms,
        [.. (settings.AudioPack is { } audioPack ? [audioPack] : Array.Empty<string>()), .. mods.SoundLayers], settings.SoundFont, settings.CommandLine, audioTrace,
        mods.Played.Count > 0, (pack, mixer) => (soundPack, soundMixer) = (pack, mixer));
    // rules.preset (docs/SETTINGS.md): the preset new games play with (Fixed by default). A recorded rule a saved game names that this
    //   program does not know is logged.
    Darklands.Core.OriginalBehaviour.ReportUnknown = Console.Error.WriteLine;
    static Darklands.Core.RulePreset NewGamesPreset(string name)
    {
        var chosen = Darklands.Core.RulePresets.Parse(name) ?? Darklands.Core.RulePreset.Original;
        var playing = Darklands.Core.RulePresets.ForNewGames(chosen);
        if (playing != chosen)
        {
            Console.Error.WriteLine($"rules.preset {name}: the {Darklands.Core.RulePresets.Title(chosen)} rules come in a later build; new games play {Darklands.Core.RulePresets.Title(playing)}");
        }
        return playing;
    }
    // the input recording (R-1, docs/REPORTING.md): every value the window gives the game from now on, for a problem report to
    //   play again; inputs only, kept in memory (compressed) until a report is made
    using var recording = new Darklands.Presentation.Recording.GameRecording(host);
    var game = new DarklandsGame(recording.Host, files)
    {
        ShowStartUp = settings.ShowBanner,
        PlayOpening = settings.PlayIntro,
        CommandLine = settings.CommandLine,
        // The player's game: new games play with the chosen rules preset (rules.preset, --rules), which always fixes the original's
        //   data-damaging bugs (saves and item stores; the files stay readable by the original); a saved game keeps the rules it
        //   recorded (RecordedRules).
        Behaviour = Darklands.Core.OriginalBehaviour.Of(NewGamesPreset(settings.RulesPreset)),
        RecordedRules = true,
    };
    // the language and the fonts: the settings' packs, else a played mod's (one of each at a time, loader question 6)
    var languageFolder = settings.LanguagePack ?? mods.LanguageMod?.Folder;
    var fontFolder = fontPack ?? mods.FontMod?.Folder;
    if (languageFolder is not null || fontFolder is not null)
    {
        if (languageFolder is not null)
        {
            game.Ui.UseLanguagePack(languageFolder, Console.Error.WriteLine);
        }
        if (fontFolder is not null)
        {
            game.Ui.UseFontPack(fontFolder, Console.Error.WriteLine);
        }
        // a TrueType font of the pack: its glyphs are drawn again at the window's resolution (the renderer's text layer)
        if (game.Ui.PackFonts.Values.Any(f => f is Darklands.Platform.IScalableFont))
        {
            host.Renderer ??= new HdRenderer(HdPack.Empty);
        }
    }
    if (audioTrace is not null)
    {
        game.Ui.Trace = audioTrace.WriteLine;
    }
    // problem reports (docs/REPORTING.md): the saved game last loaded or saved, the last frame, Ctrl-F12
    game.SaveUsed = (savesFolder, name, loading) => reports.Saves.Used(savesFolder, name, loading);
    reports.Screenshot = () =>
    {
        Directory.CreateDirectory(reports.Locations.Session);
        var picture = Path.Combine(reports.Locations.Session, "last-frame.png");
        // the game's own 320x200 frame, whatever the window draws over it (the 1.3 graphics choice G4)
        game.Ui.SaveFrame(picture);
        return picture;
    };
    host.ReportRequested = () =>
    {
        foreach (var line in ReportHost.Manual(reports, "Ctrl-F12", null))
        {
            Console.WriteLine(line);
        }
    };
    // the mods read above (docs/MODS.md): their cards, records and texts
    game.Log = Console.Error.WriteLine;
    if (settings.Mods.Count > 0)
    {
        foreach (var modFolder in modFolders)
        {
            recording.StartSettings["mods"] = (recording.StartSettings.GetValueOrDefault("mods") is { Length: > 0 } named ? named + "\u001f" : "")
                + Path.GetFileName(Path.TrimEndingDirectorySeparator(modFolder));
        }
        game.Mods = mods;
        // the played mods' cards that name music (a pack's own music for the same card wins)
        if (soundPack is not null && game.Mods.Music.Any())
        {
            soundPack.AddModMusic(game.Mods.Music).ToList().ForEach(Console.Error.WriteLine);
        }
        // the sounds the mods' pages and options play (docs/MODS.md "sound")
        if (soundPack is not null && game.Mods.Sounds.Count > 0)
        {
            soundPack.AddModSounds(game.Mods.Sounds).ToList().ForEach(Console.Error.WriteLine);
        }
        // the mods' own card pictures as large as they were made (display.modPictures "full", the default): a layer of the window's
        //   picture under the picture pack's, drawn over the 320x200 picture the game makes from the same file (docs/MODS.md "Pictures")
        if (settings.ModPictures == Darklands.Platform.ModPictureMode.Full && game.Ui.ModPictures.All.Count > 0)
        {
            var pack = (host.Renderer?.Pack ?? HdPack.Empty).WithLayer(game.Ui.ModPictures.All.Values.Select(p => (p.Name, p.Path)));
            _ = pack.PreloadAsync();
            host.Renderer = new HdRenderer(pack);
        }
    }
    // F12 (the 1.3 graphics choice G4): the large picture the window shows whenever something on the screen is high resolution (a
    //   picture pack's or a mod's picture, a font pack's TrueType letters), at 4x; else the game's 320x200 frame
    //   (the renderer of the moment: developer mode's reload may change it)
    if (host.Renderer is not null)
    {
        HdRenderer? shots = null;
        game.Ui.ScreenshotWriter = (screen, path) =>
        {
            if (host.Renderer is not { } windowRenderer)
            {
                game.Ui.SaveFrame(path);
                return;
            }
            if (shots?.Pack != windowRenderer.Pack)
            {
                shots = new HdRenderer(windowRenderer.Pack);
            }
            // the screenshot draws the committed pose (no presentation clock): the same screen gives the same picture
            shots.TravelArt = windowRenderer.TravelArt;
            var output = new Darklands.Platform.DisplayRectangle(0, 0, 4 * Darklands.Platform.Screen.Width, 4 * Darklands.Platform.Screen.Height);
            var frame = shots.Render(screen, output);
            if (frame.Items.Count > 1)
            {
                PngCodec.Write(FrameCompositor.Compose(frame, output.Width, output.Height), path);
            }
            else
            {
                game.Ui.SaveFrame(path);
            }
        };
    }
    // developer mode's console "reload" (loader question 8): the packs and the played mods' pictures, sound, language and fonts read again
    //   from their folders; a gameplay mod's cards and records are read at the start only
    IReadOnlyList<string> Reload()
    {
        var lines = new List<string>();
        // the mods read again; what the loader says of the cards it plays was said at the start: only why a mod is left out is told
        var read = modFolders.Select(ModFolders.Read).ToList();
        var again = read.Count == 0 ? Darklands.Simulation.Mods.ModSet.None()
            : Darklands.Simulation.Mods.ModSet.Load(read, _ => { }, new GameAssets(files).IsGameMessageFile,
                Darklands.Content.GameData.For(files), packs: new Darklands.Simulation.Mods.ModPackSettings(settings.LanguagePack, fontPack));
        foreach (var mod in again.Mods.Where(m => !again.Played.Contains(m)))
        {
            lines.AddRange(again.WhyNotPlayed(mod).Select(why => $"{mod.Source.Id} is left out: {why}"));
        }
        // the pictures: the picture pack, the mods' layers over it, the gameplay mods' card pictures as at the start
        var pictureFolders = (settings.HdPack is { } hd ? [hd] : Array.Empty<string>()).Concat(again.PictureLayers).ToList();
        var pictures = pictureFolders.Count > 0 ? HdPack.Load(pictureFolders) : HdPack.Empty;
        // (what is found later, when first drawn, goes to the console)
        lines.AddRange(pictures.ReportProblems(Console.Error.WriteLine));
        var cardPictures = settings.ModPictures == Darklands.Platform.ModPictureMode.Full && game.Ui.ModPictures.All.Count > 0;
        if (cardPictures)
        {
            pictures = pictures.WithLayer(game.Ui.ModPictures.All.Values.Select(p => (p.Name, p.Path)));
        }
        // the language and the fonts, from nothing: the settings' packs, else a played mod's
        game.Ui.LeaveTextPacks();
        var language = settings.LanguagePack ?? again.LanguageMod?.Folder;
        var fonts = fontPack ?? again.FontMod?.Folder;
        if (language is not null)
        {
            game.Ui.UseLanguagePack(language, lines.Add);
        }
        if (fonts is not null)
        {
            game.Ui.UseFontPack(fonts, lines.Add);
        }
        var scalable = game.Ui.PackFonts.Values.Any(f => f is Darklands.Platform.IScalableFont);
        _ = pictures.PreloadAsync();
        host.Renderer = pictureFolders.Count > 0 || cardPictures || scalable ? new HdRenderer(pictures) : null;
        // the map's tile size is the start's (a recording keeps it); its seasons are display only and follow the packs read again
        game.Ui.MapSeasons = pictures.Map.Seasons;
        if (!pictures.Map.Geometry.Equals(game.Ui.MapGeometry))
        {
            lines.Add($"map tiles: the packs now draw the map at {pictures.Map.Geometry.CellWidth}x{pictures.Map.Geometry.CellHeight}; restart the game to use it");
        }
        // the sound: the mixer plays the pack read again from the next cue (none at the start: a restart gives one)
        var soundLayers = (settings.AudioPack is { } audio ? [audio] : Array.Empty<string>()).Concat(again.SoundLayers).ToList();
        if (soundMixer is null)
        {
            // (with the sound off, --no-audio or sound.card "none", there is nothing to hear)
            if (soundLayers.Count > 0 && !settings.NoAudio)
            {
                lines.Add("sound: no audio pack or mod sound was playing at the start; restart the game to hear them");
            }
        }
        else
        {
            var sound = soundLayers.Count > 0 ? AudioPack.Load(soundLayers, settings.SoundFont) : AudioPack.ForMods(settings.SoundFont);
            lines.AddRange(sound.Problems);
            if (game.Mods.Music.Any())
            {
                lines.AddRange(sound.AddModMusic(game.Mods.Music));
            }
            if (game.Mods.Sounds.Count > 0)
            {
                lines.AddRange(sound.AddModSounds(game.Mods.Sounds));
            }
            _ = sound.PreloadAsync(soundMixer.SampleRate);
            soundMixer.UsePack(sound);
            soundPack = sound;
        }
        if (again.Played.Where(m => m.IsGameplay).Select(m => m.Source.Id).ToList() is { Count: > 0 } gameplay)
        {
            lines.Add($"gameplay mods are read at the start only: restart the game to read {string.Join(", ", gameplay)} again");
        }
        lines.Add($"read again: {pictureFolders.Count} picture layer(s), {soundLayers.Count} sound layer(s), language {(language is null ? "none" : Path.GetFileName(Path.TrimEndingDirectorySeparator(language)))}, "
            + $"fonts {(fonts is null ? "none" : Path.GetFileName(Path.TrimEndingDirectorySeparator(fonts)))}; the screens show them as they draw again");
        return lines;
    }
    using var console = settings.ConsoleEnabled ? CreateConsole(game, settings, version, reports, recording.ConsoleCommand, settings.DevMode ? Reload : null) : null;
    host.Console = console;
    // what the sound pack could not use at the start (no SoundFont for its .mid music, a mod's missing music ...) is told in the console too
    if (console is not null && soundPack is not null)
    {
        foreach (var problem in soundPack.Problems)
        {
            console.Console.Write(problem, Darklands.DevConsole.ConsoleLineKind.Error);
        }
    }
    using var corner = new CornerText(() => game.OnStartScreen ? "v" + version : null);
    host.Corner = corner;
    // the developer's inspector (F9 held; Ctrl+F9 pins and copies): in developer mode only (dev.mode, --dev; loader question 8); without
    //   it F9 goes to the game as before
    using var inspector = settings.DevMode
        ? new InspectorOverlay((x, y) => host.LastFrame is not { } frame || host.ShowingText
            ? ["the text screen (or no frame yet): nothing recorded"]
            : Darklands.DevTools.Inspector.Describe(frame, x, y, new Darklands.DevTools.InspectedMoment(-1, game.Ui.Inspect?.Invoke(x, y))))
        : null;
    host.Inspector = inspector;
    if (settings.DevMode)
    {
        // its text plane (ScreenTextPlane): which key drew each letter, kept from now on
        ScreenTextPlane.Recording = true;
        Console.Error.WriteLine("Developer mode: on (F9 the inspector; the console's rule and reload)");
    }
    game.Options.Apply(settings);
    game.Ui.ScreenshotFolder = settings.ScreenshotsFolder ?? Environment.CurrentDirectory;
    // a pressed button stays long enough to be seen (the original's press lasts as long as its command's work on the machine)
    game.Ui.PressedButtonMilliseconds = GameUi.PressedButtonFloor;
    // input.cardMenuKeys (docs/SETTINGS.md): up / down and the digits at a card menu wherever the pointer is, made of player commands
    game.Ui.KeyboardCardMenus = settings.CardMenuKeys;
    // interface.mode (docs/SETTINGS.md, the Interface switch): comfort turns on the comfort features; classic is the original interface
    game.Ui.ComfortInterface = settings.ComfortInterface;
    // the settings screen (1.2, docs/SETTINGS.md): Alt-T, and the Game menu's last line; a registry view the host
    //   runs with the game paused (its clock, its sound), every change written to the settings file
    var settingsModel = new Darklands.Presentation.Views.SettingsModel(new SettingsScreen(host, settingsPath, folder, Console.WriteLine), game.Ui, rules => game.Behaviour = rules, settings,
        fileSettings ?? new GameSettings(), fixedKeys ?? new Dictionary<string, string>());
    // the row "Rules for this game": the running game's rules, switched after a question (a copy is kept first)
    settingsModel.ThisGame = game.RulesOfThisGame;
    void OpenSettings() => host.OpenView(settingsModel.View(Keys.AltT));
    host.SettingsRequested = OpenSettings;
    game.Ui.OpenSettings = OpenSettings;
    game.Ui.SettingsKeyLabel = SettingsScreen.KeyLabel;
    // the battle's edge scroll at ten steps a second at most, whatever the frame rate (the original's: a step each pass of its loop)
    game.Ui.EdgeScrollMilliseconds = 100;
    // and Shift with an arrow at the same pace, its steps counted together with the edge's (GitHub issue 12)
    game.Ui.KeyScrollMilliseconds = 100;
    // a translation test: its saves in the pack's own scratch folder (never the player's), the game at the text or screen asked for
    if (startAt is not null && settings.LanguagePack is { } testedPack)
    {
        game.PlayOpening = false;
        if (game.ResolveStartAt(startAt, out var startError) is not { } at)
        {
            Console.Error.WriteLine("--start-at: " + startError + "; the game starts as usual");
        }
        else
        {
            game.StartAt = at;
            Console.Error.WriteLine($"--start-at {startAt}: {(at.Reached ? "at the text" : at.Notice)}");
        }
        game.SaveDirectory = Path.Combine(testedPack, ".workshop", "saves");
        Directory.CreateDirectory(game.SaveDirectory);
    }
    // a scenario (the Workshop's Cards page): the Quick Start party at its card, with its world, the preview notice over the card
    if (scenario is not null)
    {
        game.PlayOpening = false;
        game.StartAt = Darklands.Presentation.StartAt.FromScenario(scenario);
        Console.Error.WriteLine($"--scenario: {scenario}");
    }
    var saves = SaveLocation.Choose(startAt is not null ? game.SaveDirectory : settings.SavesFolder, game.SaveDirectory, SaveLocation.UserFolder(), SaveLocation.CanWrite);
    if (saves.FellBack)
    {
        Directory.CreateDirectory(saves.Folder);
        Console.Error.WriteLine("Saves: the game folder's " + game.SaveDirectory + " cannot be written; saved games go to " + saves.Folder
            + " (set savesFolder in the settings file, DARKLANDS_SAVES or --saves to choose another folder).");
    }
    game.SaveDirectory = saves.Folder;
    // the picture pack's travel map (docs/PACKS.md, "The travel map"): its tile size and seasons, given to the game, which draws the map
    //   at it (display only; the recording keeps the size, GameRecording.Attach)
    game.Ui.MapGeometry = (host.Renderer?.Pack ?? HdPack.Empty).Map.Geometry;
    game.Ui.MapSeasons = (host.Renderer?.Pack ?? HdPack.Empty).Map.Seasons;
    // the recording's start: the packs by their folders' names (no path of the player's), the saves folder as it is now, the game's setup
    if (settings.LanguagePack is { } recordedLanguage)
    {
        recording.StartSettings["pack.language"] = Path.GetFileName(Path.TrimEndingDirectorySeparator(recordedLanguage));
    }
    if (fontPack is not null)
    {
        recording.StartSettings["pack.font"] = Path.GetFileName(Path.TrimEndingDirectorySeparator(fontPack));
    }
    recording.TakeSaves(game.SaveDirectory);
    recording.Attach(game);
    // report.txt says how long the recording is and whether it was cut
    var runFacts = reports.Facts;
    reports.Facts = () => [.. runFacts(), ("Input recording", recording.Describe())];
    reports.Recording = () =>
    {
        Directory.CreateDirectory(reports.Locations.Session);
        var file = Path.Combine(reports.Locations.Session, Darklands.Platform.Recording.InputRecording.FileName);
        var made = recording.Snapshot(Darklands.Platform.Recording.InputRecording.Checksum(files.Read("DARKLAND.EXE")));
        made.Write(file);
        reports.Log?.WriteLine($"Input recording: {made.Header.Entries} entries, {made.Tape.Length / 1024} KB of tape{(made.Header.Cut ? ", cut at its limit" : "")}");
        return file;
    };
    start.Running = true;
    game.Run();
    reports.Recording = null;
    reports.Facts = runFacts;
    reports.Screenshot = null;
    host.ReportRequested = null;
    audioTrace?.Dispose();
    return 0;
}

// The game's sound (chosen by Darklands.Audio.Mt32.SoundSelection, as any host does) through an SDL audio device.
static IDisposable? StartAudio(SdlHost host, GameFiles files, string? choice, string? romFolder, IReadOnlyList<string> audioPacks, string? soundFont,
    IReadOnlyList<string> commandLine, TextWriter? trace, bool modsMayHaveMusic, Action<AudioPack, PackMixer> onPack)
{
    var output = SdlAudioOutput.TryOpen(out var error);
    // a registry view's true pause stops the sound device too (SdlHost.OpenView); set below once the device is open
    if (output is null)
    {
        Console.Error.WriteLine("Sound: no audio device (" + error + "); no sound. Run with --sound-test for details.");
        return null;
    }
    Console.WriteLine("Sound: " + output.Description + ".");
    var sound = Darklands.Audio.Mt32.SoundSelection.Select(files, choice, romFolder,
        output.SampleRate, line => (Darklands.Audio.Mt32.SoundSelection.IsWarning(line) ? Console.Error : Console.Out).WriteLine("Sound: " + line),
        commandLine);
    if (sound is null)
    {
        output.Dispose();
        return null;
    }
    Action<AudioEvent>? traced = trace is null ? null : e =>
    {
        var line = e.Kind switch
        {
            AudioEventKind.Request => $"request {e.Tick} {e.Frame} {e.Value:X2}",
            AudioEventKind.MidiByte => $"midi {e.Tick} {e.Frame} {e.Context} {e.Value:X2}",
            _ => null,
        };
        if (line is not null)
        {
            trace.WriteLine(line);
        }
    };
    // an audio pack (docs/PACKS.md, sound.audioPack), and the played mods' sound laid over it (loader question 6): the device plays
    // its mixer, which renders the drivers underneath (muted while a replacement plays); the game's calls reach the drivers unchanged
    // and the timer stays theirs
    PackMixer? mixer = null;
    if (audioPacks.Count > 0)
    {
        var pack = AudioPack.Load(audioPacks, soundFont);
        pack.Problems.ToList().ForEach(p => Console.Error.WriteLine(p));
        Console.WriteLine($"Sound: audio pack {pack.Folder}, {pack.Count} replacement(s), {pack.CardMusics.Count()} card(s) with music");
        var reported = pack.Problems.Count;
        // the files that cannot be decoded are reported when the preload has tried them
        _ = pack.PreloadAsync(output.SampleRate).ContinueWith(_ => pack.Problems.Skip(reported).ToList().ForEach(p => Console.Error.WriteLine(p)), TaskScheduler.Default);
        mixer = new PackMixer(pack, output.SampleRate);
        onPack(pack, mixer);
    }
    else if (modsMayHaveMusic)
    {
        // no audio pack, but a mod may name music for its cards: an empty pack carries it
        var pack = AudioPack.ForMods(soundFont);
        pack.Problems.ToList().ForEach(p => Console.Error.WriteLine(p));
        mixer = new PackMixer(pack, output.SampleRate);
        onPack(pack, mixer);
    }
    var audio = sound.Start(files, mixer is null ? output : new PackOutput(output, mixer), traced);
    IAudio played = audio;
    if (mixer is not null)
    {
        mixer.RenderedTicks = () => audio.RenderedTicks;
        played = new PackAudio(audio, audio, mixer);
    }
    host.Audio = trace is null ? played : new TracedCalls(played, audio, trace);
    host.Timer = audio;
    host.AudioPaused = output.SetPaused;
    // what reached the device, said a few seconds in and again later (silence that is our fault shows here: no frames pulled,
    // only zero samples, or a driver fault)
    var watch = new SoundWatch(output, audio);
    return new Disposables(output, sound, watch);
}

// The settings file this first run wrote (its template, maybe with the game folder found), left without a change: removed.
// --check-mod: the mods found as the game finds them (a folder, a name in a mods folder, a zip), read and checked together against the
// game's files when they are found (without them, the records and the cards' text names are not checked); the exit code is 0 when
// every mod would be played
static int CheckMods(IReadOnlyList<string> names, string? gameFolder, bool json)
{
    var manifests = new List<ModManifest>();
    var notFound = 0;
    foreach (var name in names)
    {
        if (ModFolders.Find(name, gameFolder, Environment.CurrentDirectory, Console.Error.WriteLine) is { } found)
        {
            manifests.Add(ModFolders.Read(found));
        }
        else
        {
            Console.Error.WriteLine($"mod {name}: no folder with a mod.json found (as given, or in a mods folder next to the program, in the game folder or next to it)");
            notFound++;
        }
    }
    if (gameFolder is null)
    {
        Console.Error.WriteLine("The game's files were not found: the mods' record changes and their cards' names are not checked against them.");
    }
    var (results, log) = Darklands.Simulation.Mods.ModCheck.Run(manifests, gameFolder is null ? null : new Darklands.Content.GameFiles(gameFolder));
    if (json)
    {
        Console.Out.Write(Darklands.Simulation.Mods.ModCheck.Json(results, log));
        return notFound == 0 && results.All(r => r.Played) && results.Count > 0 ? 0 : 1;
    }
    var code = Darklands.Simulation.Mods.ModCheck.Print(results, Console.Out);
    return notFound > 0 ? 1 : code;
}

static void ForgetFirstRun(string settingsPath)
{
    try
    {
        if (File.Exists(settingsPath))
        {
            File.Delete(settingsPath);
            Console.WriteLine("Settings: the launcher was closed without Play; it shows again at the next start.");
        }
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
    }
}

// a command line that cannot run: said on the error output, exit code 2 (as an unknown option)
static int Fail(string message)
{
    Console.Error.WriteLine(message);
    return 2;
}

/// <summary>
/// The game folder: the one named (command line, DARKLANDS_DIR, settings file; the GOG or Steam install folder is fine, its DARKLAND
/// subfolder is taken), else the developer's local/paths.json "game", else a search of the usual places, written into the settings
/// file; null when nothing is found (or the named folder is wrong): the launcher then asks for it.
/// </summary>
static string? FindGameFolder(string? named, string? settingsPath)
{
    if (GameFolderSearch.GameFolderIn(named, GameFiles.IsGameFolder) is { } given)
    {
        return given;
    }
    if (named is not null)
    {
        Console.Error.WriteLine($"Game folder: {named} holds no DARKLAND.EXE (nor its DARKLAND subfolder).");
    }
    else
    {
        if (GameFolderSearch.GameFolderIn(LocalPaths.Get("game", "DARKLANDS_DIR"), GameFiles.IsGameFolder) is { } local)
        {
            return local;
        }
        if (GameFolderSearch.Find(GameFolderSearch.Candidates(AppContext.BaseDirectory), GameFiles.IsGameFolder) is var (found, source))
        {
            Console.WriteLine($"Game folder: found Darklands in {found} ({source}).");
            Remember(found, replace: false);
            return found;
        }
    }
    return null;

    void Remember(string gameFolder, bool replace)
    {
        if (settingsPath is not null)
        {
            SettingsFileEdits.TrySetGameFolder(settingsPath, gameFolder, replace, out var message);
            Console.WriteLine("Settings: " + message);
        }
    }
}

/// <summary>The developer console: the game commands on the game being played, and the host's own.</summary>
// reload: developer mode's "reload" (null: developer mode is off, and neither it nor "rule" is offered)
static ConsoleOverlay CreateConsole(DarklandsGame game, ResolvedSettings settings, string version, ReportService reports, Action<string>? recordCommand = null,
    Func<IReadOnlyList<string>>? reload = null)
{
    var console = new Darklands.DevConsole.GameConsole();
    // the console's lines go to the session log too; a command line goes into the input recording (R-1: a replay runs it there)
    console.Echo = (line, kind) =>
    {
        reports.Log?.WriteLine("console: " + line, kind == Darklands.DevConsole.ConsoleLineKind.Error);
        if (kind == Darklands.DevConsole.ConsoleLineKind.Command)
        {
            recordCommand?.Invoke(line.StartsWith("> ", StringComparison.Ordinal) ? line[2..] : line);
        }
    };
    console.Add(new Darklands.DevConsole.ConsoleCommand("report", "report [text]  (make a problem report: a zip with the logs, settings, saves and last frame; opens its folder and the issue form; nothing is sent)",
        words => Darklands.DevConsole.ConsoleResult.Ok([.. ReportHost.Manual(reports, "console", words.Length == 0 ? null : string.Join(' ', words))])));
    Darklands.DevConsole.GameCommands.Register(console, () => game.Playing);
    // developer mode (loader question 8): a gameplay switch set by hand (the game then plays as Custom), and the packs read again
    if (reload is not null)
    {
        Darklands.DevConsole.DeveloperCommands.RegisterRule(console, () => game.Playing);
        console.Add(new Darklands.DevConsole.ConsoleCommand("reload", "reload  (developer mode: read the packs and the played mods' pictures, sound, language and fonts again)",
            _ => Darklands.DevConsole.ConsoleResult.Ok([.. reload()])));
    }
    // R-1: the input recording alone, without a report (a tester's or developer's aid; the report packs the same file)
    console.Add(new Darklands.DevConsole.ConsoleCommand("recording", "recording  (write the input recording of this session now: recording.dlrec in the session's folder; nothing is sent)",
        _ => reports.Recording?.Invoke() is { } written
            ? Darklands.DevConsole.ConsoleResult.Ok("input recording written: " + written)
            : throw new InvalidOperationException("no input recording in this session")));
    console.Add(new Darklands.DevConsole.ConsoleCommand("music", "music on|off  (the game's music option, as Alt-M sets it)", words =>
    {
        var on = words.Length == 1 && words[0].Equals("on", StringComparison.OrdinalIgnoreCase);
        if (words.Length != 1 || (!on && !words[0].Equals("off", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException("music on or music off?");
        }
        game.Options.Music = on;
        if (!on)
        {
            game.Ui.Audio.PlayMusic(GameSounds.Stop);
        }
        return Darklands.DevConsole.ConsoleResult.Ok("music " + (on ? "on (from the next piece)" : "off"));
    }));
    console.Write($"{ProgramNames.Introduction} ({version}). The developer console: type help for the commands; F11 or Esc closes it.");
    return new ConsoleOverlay(console, settings.ConsoleFont, settings.ConsoleFontSize, Console.Error.WriteLine);
}

/// <summary>Writes each call of the game to the audio, with the tick it is asked for (DARKLANDS_AUDIO_TRACE).</summary>
sealed file class TracedCalls(IAudio audio, IGameTimer timer, TextWriter trace) : IAudio
{
    private void Write(string call, int number) => trace.WriteLine($"call {call} {number:X2} at {timer.RequestTick} heard {timer.Ticks}");

    public void PlayMusic(int tune)
    {
        Write("music", tune);
        audio.PlayMusic(tune);
    }

    public void PlayMusicAt(int tune, long tick)
    {
        Write("music-at-" + tick, tune);
        audio.PlayMusicAt(tune, tick);
    }

    public void StopMusic()
    {
        Write("stop", 1);
        audio.StopMusic();
    }

    public void PlaySound(int effect)
    {
        Write("sound", effect);
        audio.PlaySound(effect);
    }

    public int PlayMusicNow(int tune)
    {
        var ax = audio.PlayMusicNow(tune);
        trace.WriteLine($"call now {tune:X2} gives {ax}");
        return ax;
    }

    public int RequestCurrentPiece()
    {
        var ax = audio.RequestCurrentPiece();
        trace.WriteLine($"call current gives {ax}");
        return ax;
    }

    // a read-only notice for a sound pack: not a driver call, so it is not traced
    public void CardShown(int card) => audio.CardShown(card);

    // a mod card's sound: read-only like CardShown, not a driver call, so it is not traced
    public void PlayModSound(string path) => audio.PlayModSound(path);
}

/// <summary>Whether the game got as far as running (a failure before is a failed start, shown on the launcher).</summary>
sealed file class StartProgress
{
    public bool Running { get; set; }
}

/// <summary>Closes the audio device, then the synthesiser it pulled from.</summary>
sealed file class Disposables(IDisposable output, IDisposable? midi, IDisposable? watch = null) : IDisposable
{
    public void Dispose()
    {
        watch?.Dispose();
        output.Dispose();
        midi?.Dispose();
    }
}
