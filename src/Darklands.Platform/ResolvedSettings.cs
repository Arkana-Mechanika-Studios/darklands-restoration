using System.Globalization;

namespace Darklands.Platform;

/// <summary>What the command line gave (null / false: not given). Hosts fill it from their own options.</summary>
public sealed class CommandLineOptions
{
    public string? GameFolder { get; set; }

    public string? SavesFolder { get; set; }

    public string? Scale { get; set; }

    public string? Resolution { get; set; }

    public bool Fullscreen { get; set; }

    public string? HdPack { get; set; }

    public bool CleanDrawing { get; set; }

    /// <summary>--filter: one of <see cref="PictureFilters.Names"/>.</summary>
    public string? Filter { get; set; }

    /// <summary>--mod-pictures: one of <see cref="ModPictureModes.Names"/>.</summary>
    public string? ModPictures { get; set; }

    /// <summary>--no-natural-terrain: a pack's taller terrain pictures not used (display.naturalTerrain false).</summary>
    public bool NoNaturalTerrain { get; set; }

    /// <summary>--no-smooth-travel: a pack's traveller atlas not used (display.smoothTravel false).</summary>
    public bool NoSmoothTravel { get; set; }

    /// <summary>--no-traveller-shadow: no shadow under the traveller (display.travellerShadow false).</summary>
    public bool NoTravellerShadow { get; set; }

    /// <summary>--terrain-layering: terrain layering on (display.terrainLayering true).</summary>
    public bool TerrainLayering { get; set; }

    /// <summary>--no-terrain-layering: terrain layering off (display.terrainLayering false); wins over --terrain-layering.</summary>
    public bool NoTerrainLayering { get; set; }

    public string? Sound { get; set; }

    public bool NoAudio { get; set; }

    public string? Mt32Roms { get; set; }

    public string? AudioPack { get; set; }

    public string? SoundFont { get; set; }

    /// <summary>--language-pack: a translation pack's folder.</summary>
    public string? LanguagePack { get; set; }

    /// <summary>--font-pack: a font pack's folder (the game's text in its fonts, high resolution).</summary>
    public string? FontPack { get; set; }

    public bool NoBanner { get; set; }

    public bool NoIntro { get; set; }

    /// <summary>--no-mods: play without the settings file's mods (the Workshop's Try of a saved game without its mod, release 1.3 R5).</summary>
    public bool NoMods { get; set; }

    /// <summary>The words after "--" (null without the "--").</summary>
    public IReadOnlyList<string>? GameCommandLine { get; set; }

    public string? TextFont { get; set; }

    public string? ScreenshotsFolder { get; set; }

    public string? SdlLibrary { get; set; }

    public bool NoConsole { get; set; }

    /// <summary>--dev: developer mode, whatever the file says (loader question 8).</summary>
    public bool Dev { get; set; }

    /// <summary>--no-mouse-wheel: the wheel does nothing in the menus and lists.</summary>
    public bool NoMouseWheel { get; set; }

    /// <summary>--no-card-menu-keys: at a card menu ↑ / ↓ work only with the pointer over a line, as in the original.</summary>
    public bool NoCardMenuKeys { get; set; }

    /// <summary>--interface classic|comfort: the Interface switch for this run (anything else is ignored).</summary>
    public string? InterfaceMode { get; set; }

    /// <summary>--rules original|fixed|restored: the rules preset of new games for this run.</summary>
    public string? RulesPreset { get; set; }

    /// <summary>The mods of --mod (each given once per --mod); empty: the settings file's.</summary>
    public List<string> Mods { get; set; } = [];

    /// <summary>
    /// The settings-file keys this command line (or an environment variable) overrides, each with what overrides it
    /// ("--fullscreen", "DARKLANDS_DIR"): a settings screen shows them as fixed, since changing the file would not change them.
    /// </summary>
    public IReadOnlyDictionary<string, string> Overrides(Func<string, string?> environment)
    {
        var fixedKeys = new Dictionary<string, string>(StringComparer.Ordinal);
        void By(string key, bool overridden, string by)
        {
            if (overridden)
            {
                fixedKeys.TryAdd(key, by);
            }
        }
        static bool Given(string? text) => !string.IsNullOrWhiteSpace(text);
        By("gameFolder", Given(GameFolder), "the command line");
        By("gameFolder", Given(environment("DARKLANDS_DIR")), "DARKLANDS_DIR");
        By("savesFolder", Given(SavesFolder), "--saves");
        By("savesFolder", Given(environment("DARKLANDS_SAVES")), "DARKLANDS_SAVES");
        var size = Scale is not null ? "--scale" : Resolution is not null ? "--resolution" : null;
        By("display.scale", size is not null, size ?? "");
        By("display.resolution", size is not null, size ?? "");
        By("display.fullscreen", Fullscreen, "--fullscreen");
        By("display.hdPack", Given(HdPack), "--hd-pack");
        By("display.cleanDrawing", CleanDrawing, "--clean-drawing");
        By("display.filter", Given(Filter), "--filter");
        By("display.modPictures", Given(ModPictures), "--mod-pictures");
        By("display.naturalTerrain", NoNaturalTerrain, "--no-natural-terrain");
        By("display.smoothTravel", NoSmoothTravel, "--no-smooth-travel");
        By("display.travellerShadow", NoTravellerShadow, "--no-traveller-shadow");
        By("display.terrainLayering", NoTerrainLayering, "--no-terrain-layering");
        By("display.terrainLayering", TerrainLayering, "--terrain-layering");
        By("sound.card", NoAudio, "--no-audio");
        By("sound.card", Given(Sound), "--sound");
        By("sound.mt32Roms", Given(Mt32Roms), "--mt32-roms");
        By("sound.mt32Roms", Given(environment("DARKLANDS_MT32_ROMS")), "DARKLANDS_MT32_ROMS");
        By("sound.audioPack", Given(AudioPack), "--audio-pack");
        By("sound.soundFont", Given(SoundFont), "--soundfont");
        By("sound.audioPack", Given(environment("DARKLANDS_AUDIO_PACK")), "DARKLANDS_AUDIO_PACK");
        By("text.languagePack", Given(LanguagePack), "--language-pack");
        By("text.languagePack", Given(environment("DARKLANDS_LANGUAGE_PACK")), "DARKLANDS_LANGUAGE_PACK");
        By("text.fontPack", Given(FontPack), "--font-pack");
        By("text.fontPack", Given(environment("DARKLANDS_FONT_PACK")), "DARKLANDS_FONT_PACK");
        By("startup.banner", NoBanner, "--no-banner");
        By("startup.intro", NoIntro, "--no-intro");
        By("input.mouseWheel", NoMouseWheel, "--no-mouse-wheel");
        By("dev.mode", Dev, "--dev");
        By("input.cardMenuKeys", NoCardMenuKeys, "--no-card-menu-keys");
        By("interface.mode", InterfaceMode is "classic" or "comfort", "--interface");
        By("rules.preset", Given(RulesPreset), "--rules");
        By("startup.commandLine", GameCommandLine is not null, "--");
        By("mods", Mods.Count > 0, "--mod");
        By("mods", NoMods, "--no-mods");
        return fixedKeys;
    }
}

/// <summary>
/// The settings a host runs with: command line, else environment variables, else the settings file, else the defaults.
/// Values the player did not set stay null where the host has its own fallback (usual game folders, the game folder's SAVES ...).
/// </summary>
public sealed class ResolvedSettings
{
    public string? GameFolder { get; private init; }

    public string? SavesFolder { get; private init; }

    /// <summary>The window size, null when neither a scale nor a resolution was set (the host's own default).</summary>
    public (int Width, int Height)? Window { get; private init; }

    public bool Fullscreen { get; private init; }

    /// <summary>The HD pack's folder; null: none (the original pictures).</summary>
    public string? HdPack { get; private init; }

    /// <summary>The cleaner drawing of 0.9.5 (GameOptions.CleanDrawing); false: drawn as the 1992 game.</summary>
    public bool CleanDrawing { get; private init; }

    /// <summary>How the host draws the picture on the window (presentation only; default <see cref="PictureFilter.Sharp"/>).</summary>
    public PictureFilter Filter { get; private init; }

    /// <summary>The CRT filter's picture slightly curved (display.crtCurvature).</summary>
    public bool CrtCurvature { get; private init; }

    /// <summary>How a mod's own card pictures are shown (display.modPictures; presentation only; default <see cref="ModPictureMode.Full"/>).</summary>
    public ModPictureMode ModPictures { get; private init; }

    /// <summary>A picture pack's taller terrain pictures drawn when it has them (display.naturalTerrain; presentation only; default true).</summary>
    public bool NaturalTerrain { get; private init; } = true;

    /// <summary>A picture pack's traveller atlas drawn, moving smoothly, when it has one (display.smoothTravel; presentation only; default true).</summary>
    public bool SmoothTravel { get; private init; } = true;

    /// <summary>The traveller's ground shadow, when the pack allows it (display.travellerShadow; presentation only; default true).</summary>
    public bool TravellerShadow { get; private init; } = true;

    /// <summary>
    /// Terrain layering: the traveller drawn behind the foreground of a pack's taller pictures that have foreground masks
    /// (display.terrainLayering; presentation only; default false).
    /// </summary>
    public bool TerrainLayering { get; private init; }

    /// <summary>adlib, sb, sbpro2, mt32, cm32l or speaker; null: the game's own choice from CONFIG.DRK.</summary>
    public string? SoundChoice { get; private init; }

    /// <summary>The sound card "none" or --no-audio.</summary>
    public bool NoAudio { get; private init; }

    public string? Mt32Roms { get; private init; }

    /// <summary>The audio pack's folder; null: none (the game's own sound).</summary>
    public string? AudioPack { get; private init; }

    /// <summary>The SoundFont file for the audio pack's .mid files; null: look in the SOUNDFONT folder next to the program.</summary>
    public string? SoundFont { get; private init; }

    /// <summary>The translation pack's folder; null: none (the original English text).</summary>
    public string? LanguagePack { get; private init; }

    /// <summary>The font pack's folder; null: none (the game's fonts, or the translation pack's).</summary>
    public string? FontPack { get; private init; }

    public ConfigDrkSettings? ConfigDrk { get; private init; }

    /// <summary>The mods to play with, as given (folders or names in a mods folder); empty: none, the game's own cards (Classic).</summary>
    public IReadOnlyList<string> Mods { get; private init; } = [];

    /// <summary>True when <see cref="Mods"/> came from the command line (relative folders are then the current folder's), else the settings file's.</summary>
    public bool ModsFromCommandLine { get; private init; }

    public bool ShowBanner { get; private init; }

    public bool PlayIntro { get; private init; }


    public IReadOnlyList<string> CommandLine { get; private init; } = [];

    public string? TextFont { get; private init; }

    public string? ScreenshotsFolder { get; private init; }

    public string? SdlLibrary { get; private init; }

    /// <summary>
    /// The mouse wheel gives ↑ / ↓ where they move a selection (a host comfort): part of the Comfort interface (1.2), so on with Comfort
    /// unless the older key input.mouseWheel (false) or --no-mouse-wheel turns it off; off with Classic.
    /// </summary>
    public bool MouseWheel => ComfortInterface && MouseWheelAllowed;

    /// <summary>
    /// ↑ / ↓ and the digits at a card menu wherever the pointer is (GameUi.KeyboardCardMenus): part of the Comfort interface (1.2),
    /// so on with Comfort unless the older key input.cardMenuKeys (false) or --no-card-menu-keys turns them off; off with Classic.
    /// </summary>
    public bool CardMenuKeys => ComfortInterface && CardMenuKeysAllowed;

    /// <summary>Whether the older key input.mouseWheel and --no-mouse-wheel leave the wheel to the Comfort interface (true unless either turns it off).</summary>
    public bool MouseWheelAllowed { get; private init; }

    /// <summary>Whether the older key input.cardMenuKeys and --no-card-menu-keys leave the card menu keys to the Comfort interface.</summary>
    public bool CardMenuKeysAllowed { get; private init; }

    /// <summary>The Interface switch on Comfort (GameUi.ComfortInterface): the comfort features; false: Classic, the original interface.</summary>
    public bool ComfortInterface { get; private init; }

    /// <summary>The rules preset of new games: "fixed" (the default), "original" or "restored" (rules.preset, --rules; RulesPresetNames).</summary>
    public string RulesPreset { get; private init; } = RulesPresetNames.Default;

    /// <summary>The developer console is available (a host feature).</summary>
    public bool ConsoleEnabled { get; private init; }

    /// <summary>Developer mode, for making mods (dev.mode, --dev): the inspector, the console's rule and reload. Off by default.</summary>
    public bool DevMode { get; private init; }

    public string? ConsoleFont { get; private init; }

    /// <summary>Text height in pixels at the base window size.</summary>
    public int ConsoleFontSize { get; private init; }

    /// <summary>
    /// Combines the sources. A scale or resolution on the command line replaces the file's scale and resolution.
    /// Throws <see cref="ArgumentException"/> (or <see cref="FormatException"/>) with a message for the player when the
    /// command line's own values are invalid.
    /// </summary>
    public static ResolvedSettings Resolve(CommandLineOptions cli, Func<string, string?> environment, GameSettings file)
    {
        static string? Set(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;
        string? FirstGiven(string? fromCommandLine, string? environmentVariable, string? fromFile) =>
            Set(fromCommandLine) ?? (environmentVariable is null ? null : Set(environment(environmentVariable))) ?? Set(fromFile);

        int? scale;
        string? resolution;
        if (cli.Scale is not null || cli.Resolution is not null)
        {
            scale = cli.Scale is null ? null : int.Parse(cli.Scale, NumberStyles.None, CultureInfo.InvariantCulture);
            resolution = cli.Resolution;
        }
        else
        {
            scale = file.Scale;
            resolution = file.Resolution;
        }
        (int, int)? window = scale is null && resolution is null
            ? null
            : DisplayLayout.WindowSize(scale, resolution is null ? null : DisplayLayout.ParseResolution(resolution));

        var sound = Set(cli.Sound) ?? Set(file.SoundCard);
        if (sound is not null && !GameSettings.SoundCards.Contains(sound))
        {
            throw new ArgumentException($"unknown sound card \"{sound}\" ({string.Join(", ", GameSettings.SoundCards)})");
        }
        // the command line's filter must be a known one; the file's was checked as it was read (an unknown one is left out there)
        var filter = PictureFilter.Sharp;
        if (Set(cli.Filter) is { } cliFilter)
        {
            filter = PictureFilters.Parse(cliFilter)
                ?? throw new ArgumentException($"unknown picture filter \"{cliFilter}\" ({string.Join(", ", PictureFilters.Names)})");
        }
        else if (PictureFilters.Parse(file.Filter) is { } fileFilter)
        {
            filter = fileFilter;
        }
        // the command line's way of showing mod pictures must be a known one; the file's was checked as it was read
        var modPictures = ModPictureModes.Parse(file.ModPictures) ?? ModPictureMode.Full;
        if (Set(cli.ModPictures) is { } cliModPictures)
        {
            modPictures = ModPictureModes.Parse(cliModPictures)
                ?? throw new ArgumentException($"unknown way of showing mod pictures \"{cliModPictures}\" ({string.Join(", ", ModPictureModes.Names)})");
        }
        // the command line's rules preset must be a known one; the file's was checked as it was read (another value is left out there)
        var rules = file.RulesPreset ?? RulesPresetNames.Default;
        if (Set(cli.RulesPreset) is { } cliRules)
        {
            rules = RulesPresetNames.Parse(cliRules)
                ?? throw new ArgumentException($"unknown rules preset \"{cliRules}\" ({RulesPresetNames.List})");
        }
        return new ResolvedSettings
        {
            RulesPreset = rules,
            GameFolder = FirstGiven(cli.GameFolder, "DARKLANDS_DIR", file.GameFolder),
            SavesFolder = FirstGiven(cli.SavesFolder, "DARKLANDS_SAVES", file.SavesFolder),
            Window = window,
            Fullscreen = cli.Fullscreen || (file.Fullscreen ?? false),
            HdPack = FirstGiven(cli.HdPack, null, file.HdPack),
            CleanDrawing = cli.CleanDrawing || (file.CleanDrawing ?? false),
            Filter = filter,
            CrtCurvature = file.CrtCurvature ?? false,
            ModPictures = modPictures,
            NaturalTerrain = !cli.NoNaturalTerrain && (file.NaturalTerrain ?? true),
            SmoothTravel = !cli.NoSmoothTravel && (file.SmoothTravel ?? true),
            TravellerShadow = !cli.NoTravellerShadow && (file.TravellerShadow ?? true),
            TerrainLayering = !cli.NoTerrainLayering && (cli.TerrainLayering || (file.TerrainLayering ?? false)),
            SoundChoice = sound is null or "config" or "none" ? null : sound,
            // no audio device at all: from --no-audio, from --sound none, or from sound.card none in the settings file (unless --sound names a card)
            NoAudio = cli.NoAudio || (cli.Sound is null && sound == "none") || cli.Sound == "none",
            Mt32Roms = FirstGiven(cli.Mt32Roms, "DARKLANDS_MT32_ROMS", file.Mt32Roms),
            AudioPack = FirstGiven(cli.AudioPack, "DARKLANDS_AUDIO_PACK", file.AudioPack),
            SoundFont = FirstGiven(cli.SoundFont, null, file.SoundFont),
            LanguagePack = FirstGiven(cli.LanguagePack, "DARKLANDS_LANGUAGE_PACK", file.LanguagePack),
            FontPack = FirstGiven(cli.FontPack, "DARKLANDS_FONT_PACK", file.FontPack),
            ConfigDrk = file.ConfigDrk,
            Mods = cli.NoMods ? [] : cli.Mods.Count > 0 ? cli.Mods.ToList() : file.Mods?.Where(m => !string.IsNullOrWhiteSpace(m)).ToList() ?? [],
            ModsFromCommandLine = cli.Mods.Count > 0 || cli.NoMods,
            ShowBanner = !cli.NoBanner && (file.Banner ?? true),
            PlayIntro = !cli.NoIntro && (file.Intro ?? true),
            CommandLine = cli.GameCommandLine ?? file.CommandLine ?? [],
            TextFont = FirstGiven(cli.TextFont, "DARKLANDS_TEXT_FONT", file.TextFont),
            ScreenshotsFolder = FirstGiven(cli.ScreenshotsFolder, null, file.ScreenshotsFolder),
            SdlLibrary = FirstGiven(cli.SdlLibrary, null, file.SdlLibrary),
            // the older keys and options, read still: they can only turn the Comfort interface's wheel and card menu keys off
            MouseWheelAllowed = !cli.NoMouseWheel && (file.MouseWheel ?? true),
            CardMenuKeysAllowed = !cli.NoCardMenuKeys && (file.CardMenuKeys ?? true),
            ComfortInterface = (cli.InterfaceMode is "classic" or "comfort" ? cli.InterfaceMode : file.InterfaceMode ?? "comfort") == "comfort",
            ConsoleEnabled = !cli.NoConsole && (file.ConsoleEnabled ?? true),
            DevMode = cli.Dev || (file.DevMode ?? false),
            ConsoleFont = file.ConsoleFont,
            ConsoleFontSize = file.ConsoleFontSize ?? 14,
        };
    }
}
