using System.Globalization;
using System.Text.Json;

namespace Darklands.Platform;

/// <summary>The outcome of reading a settings file: what it says and what was wrong with it (already ignored).</summary>
public sealed record SettingsLoad(GameSettings Settings, string? Path, IReadOnlyList<string> Problems);

/// <summary>
/// walpurgis.settings.json: where it is looked for, how it is read (comments and trailing commas allowed; unknown keys and
/// invalid values are reported and ignored, never fatal) and the commented template written on the first run.
/// New code (host configuration, not a reconstruction); docs/SETTINGS.md describes the file.
/// </summary>
public static class SettingsFile
{
    /// <summary>The settings file's name since 1.3 (the rename to Walpurgis, RENAME-Q4).</summary>
    public const string FileName = "walpurgis.settings.json";

    /// <summary>
    /// The name before 1.3. The first start renames a portable one in place and copies the per-user one under the new name
    /// (<see cref="EarlierNames"/>); one next to the program that could not be renamed is still read (<see cref="Locate"/>).
    /// </summary>
    public const string EarlierFileName = "darklands.settings.json";

    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>
    /// The places of the settings file after an explicit --settings file, in order: next to the executable, then
    /// %APPDATA%\Walpurgis. The first run writes its template to the first that can be written.
    /// </summary>
    public static IReadOnlyList<string> SearchPaths(string? programFolder = null, string? appData = null) =>
    [
        Path.Combine(programFolder ?? AppContext.BaseDirectory, FileName),
        Path.Combine(appData ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ProgramNames.DataFolder, FileName),
    ];

    /// <summary>
    /// The settings file to use: the explicit one (even when missing, so it can be reported), else the first existing of
    /// <see cref="SearchPaths"/>, with an older version's <c>darklands.settings.json</c> next to the program read between the two
    /// (a portable file the first start could not rename, in a folder that cannot be written; or one an older version wrote again).
    /// </summary>
    public static string? Locate(string? explicitFile, string? programFolder = null, string? appData = null)
    {
        if (explicitFile is not null)
        {
            return explicitFile;
        }
        var places = SearchPaths(programFolder, appData);
        var earlierBeside = Path.Combine(programFolder ?? AppContext.BaseDirectory, EarlierFileName);
        return new[] { places[0], earlierBeside, places[1] }.FirstOrDefault(File.Exists);
    }

    /// <summary>Reads the file; a missing or unreadable one gives the defaults and a problem.</summary>
    public static SettingsLoad Load(string path)
    {
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new SettingsLoad(new GameSettings(), path, [$"settings: cannot read {path}: {e.Message}"]);
        }
        var load = Parse(text, Path.GetDirectoryName(Path.GetFullPath(path)));
        return load with { Path = path, Problems = [.. load.Problems.Select(p => $"settings: {path}: {p}")] };
    }

    /// <summary>
    /// Reads settings from text. Relative folders and files are taken relative to <paramref name="baseFolder"/> (the settings
    /// file's folder), and %VARIABLES% in them are expanded.
    /// </summary>
    public static SettingsLoad Parse(string text, string? baseFolder = null)
    {
        var settings = new GameSettings();
        var problems = new List<string>();
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text, ReadOptions);
        }
        catch (JsonException e)
        {
            problems.Add($"not valid JSON ({e.Message}); every setting ignored");
            return new SettingsLoad(settings, null, problems);
        }
        using (document)
        {
            new Reader(problems, baseFolder).Root(document.RootElement, settings);
        }
        return new SettingsLoad(settings, null, problems);
    }

    /// <summary>Writes the commented template to <paramref name="path"/> (creating its folder); false when the file already exists or cannot be written.</summary>
    public static bool TryWriteTemplate(string path, out string message)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(false));
            writer.Write(Template);
            message = $"wrote the settings template {path}";
            return true;
        }
        catch (IOException e) when (File.Exists(path))
        {
            message = $"{path} already exists ({e.Message}); not overwritten";
            return false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            message = $"cannot write {path}: {e.Message}";
            return false;
        }
    }

    /// <summary>
    /// First run: with no settings file found anywhere, writes the template next to the executable, else in %APPDATA%.
    /// Returns the path written, or null (nothing could be written; the reason goes to <paramref name="report"/>).
    /// </summary>
    public static string? WriteFirstRunTemplate(Action<string> report, string? programFolder = null, string? appData = null)
    {
        foreach (var path in SearchPaths(programFolder, appData))
        {
            if (TryWriteTemplate(path, out var message))
            {
                report($"settings: no {FileName} found; {message}. Edit it to set the game folder, sound and display options.");
                return path;
            }
        }
        report($"settings: no {FileName} found and none could be written; using the defaults (--write-settings <file> writes one).");
        return null;
    }

    /// <summary>Reads a number written as decimal, 0x220 or 220h (hexadecimal); null when the text is empty or not a number.</summary>
    public static int? ParseWord(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }
        var style = NumberStyles.None;
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            text = text[2..];
            style = NumberStyles.AllowHexSpecifier;
        }
        else if (text.EndsWith('h') || text.EndsWith('H'))
        {
            text = text[..^1];
            style = NumberStyles.AllowHexSpecifier;
        }
        return int.TryParse(text, style, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    private sealed class Reader(List<string> problems, string? baseFolder)
    {
        public void Root(JsonElement root, GameSettings settings)
        {
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add("the top level must be an object; every setting ignored");
                return;
            }
            foreach (var property in root.EnumerateObject())
            {
                var name = property.Name;
                var value = property.Value;
                switch (name)
                {
                    case "gameFolder": settings.GameFolder = FilePath(name, value); break;
                    case "savesFolder": settings.SavesFolder = FilePath(name, value); break;
                    case "textFont": settings.TextFont = FilePath(name, value); break;
                    case "screenshotsFolder": settings.ScreenshotsFolder = FilePath(name, value); break;
                    case "mods": settings.Mods = Tokens(name, value)?.Select(Environment.ExpandEnvironmentVariables).ToList() ?? settings.Mods; break;
                    case "display": Section(name, value, settings, Display); break;
                    case "sound": Section(name, value, settings, Sound); break;
                    case "startup": Section(name, value, settings, Startup); break;
                    case "input": Section(name, value, settings, Input); break;
                    case "sdl": Section(name, value, settings, Sdl); break;
                    case "console": Section(name, value, settings, Console); break;
                    case "dev": Section(name, value, settings, Dev); break;
                    case "text": Section(name, value, settings, Text); break;
                    case "interface": Section(name, value, settings, Interface); break;
                    case "rules": Section(name, value, settings, Rules); break;
                    default: Unknown(name); break;
                }
            }
            if (settings.Resolution is not null)
            {
                // a resolution replaces the scale (the template carries "scale": 1 beside an empty resolution)
                settings.Scale = null;
            }
        }

        private void Section(string name, JsonElement value, GameSettings settings, Action<string, JsonProperty, GameSettings> apply)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return;
            }
            if (value.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"\"{name}\" must be an object; ignored");
                return;
            }
            foreach (var property in value.EnumerateObject())
            {
                apply(name, property, settings);
            }
        }

        private void Display(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "scale":
                    if (Integer(key, property.Value) is { } scale)
                    {
                        if (scale <= 0)
                        {
                            problems.Add($"\"{key}\" must be a positive whole number; ignored");
                        }
                        else
                        {
                            settings.Scale = scale;
                        }
                    }
                    break;
                case "resolution":
                    if (Text(key, property.Value) is { } text)
                    {
                        try
                        {
                            DisplayLayout.ParseResolution(text);
                            settings.Resolution = text;
                        }
                        catch (FormatException)
                        {
                            problems.Add($"\"{key}\" must be WIDTHxHEIGHT with positive numbers, e.g. \"1440x800\" (not \"{text}\"); ignored");
                        }
                    }
                    break;
                case "fullscreen": settings.Fullscreen = Boolean(key, property.Value) ?? settings.Fullscreen; break;
                case "hdPack": settings.HdPack = FilePath(key, property.Value); break;
                case "cleanDrawing": settings.CleanDrawing = Boolean(key, property.Value) ?? settings.CleanDrawing; break;
                case "filter":
                    if (Text(key, property.Value) is { } filter && !string.IsNullOrWhiteSpace(filter))
                    {
                        if (PictureFilters.Parse(filter) is { } known)
                        {
                            settings.Filter = PictureFilters.Name(known);
                        }
                        else
                        {
                            problems.Add($"\"{key}\" must be one of {string.Join(", ", PictureFilters.Names)} (not \"{filter}\"); ignored");
                        }
                    }
                    break;
                case "crtCurvature": settings.CrtCurvature = Boolean(key, property.Value) ?? settings.CrtCurvature; break;
                // a picture pack's travel art (docs/PACKS.md "Travel art"): presentation only, not in the written template (an older build
                //   would call them unknown); true by default
                case "naturalTerrain": settings.NaturalTerrain = Boolean(key, property.Value) ?? settings.NaturalTerrain; break;
                case "smoothTravel": settings.SmoothTravel = Boolean(key, property.Value) ?? settings.SmoothTravel; break;
                case "travellerShadow": settings.TravellerShadow = Boolean(key, property.Value) ?? settings.TravellerShadow; break;
                case "terrainLayering": settings.TerrainLayering = Boolean(key, property.Value) ?? settings.TerrainLayering; break;
                case "modPictures":
                    if (Text(key, property.Value) is { } modPictures && !string.IsNullOrWhiteSpace(modPictures))
                    {
                        if (ModPictureModes.Parse(modPictures) is { } known)
                        {
                            settings.ModPictures = ModPictureModes.Name(known);
                        }
                        else
                        {
                            problems.Add($"\"{key}\" must be one of {string.Join(", ", ModPictureModes.Names)} (not \"{modPictures}\"); ignored");
                        }
                    }
                    break;
                default: Unknown(key); break;
            }
        }

        private void Sound(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "card":
                    if (Text(key, property.Value) is { } card)
                    {
                        if (GameSettings.SoundCards.Contains(card, StringComparer.OrdinalIgnoreCase))
                        {
                            settings.SoundCard = card.ToLowerInvariant();
                        }
                        else
                        {
                            problems.Add($"\"{key}\" must be one of {string.Join(", ", GameSettings.SoundCards)} (not \"{card}\"); ignored");
                        }
                    }
                    break;
                case "mt32Roms": settings.Mt32Roms = FilePath(key, property.Value); break;
                case "audioPack": settings.AudioPack = FilePath(key, property.Value); break;
                case "soundFont": settings.SoundFont = FilePath(key, property.Value); break;
                case "configDrk": ConfigDrk(key, property.Value, settings); break;
                default: Unknown(key); break;
            }
        }

        private void ConfigDrk(string key, JsonElement value, GameSettings settings)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return;
            }
            if (value.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"\"{key}\" must be null or an object with card, port, irq, dma; ignored");
                return;
            }
            int? card = null, port = null, irq = null, dma = null;
            foreach (var property in value.EnumerateObject())
            {
                var field = $"{key}.{property.Name}";
                switch (property.Name)
                {
                    case "card": card = CardNumber(field, property.Value); break;
                    case "port": port = Number16(field, property.Value); break;
                    case "irq": irq = Number16(field, property.Value); break;
                    case "dma": dma = Number16(field, property.Value); break;
                    default: Unknown(field); break;
                }
            }
            if (card is not null || port is not null || irq is not null || dma is not null)
            {
                settings.ConfigDrk = new ConfigDrkSettings(card, port, irq, dma);
            }
        }

        private void Startup(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "banner": settings.Banner = Boolean(key, property.Value) ?? settings.Banner; break;
                case "intro": settings.Intro = Boolean(key, property.Value) ?? settings.Intro; break;
                case "launcher": break; // retired (1.0): the launcher at every start; Walpurgis Launcher shows it, so old files are read without a warning
                case "commandLine": settings.CommandLine = Tokens(key, property.Value) ?? settings.CommandLine; break;
                default: Unknown(key); break;
            }
        }

        // the rules preset of new games: "preset" (original | fixed | restored, RulesPresetNames); another value is reported and the
        //   default kept
        private void Rules(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            if (property.Name == "preset")
            {
                var given = Text(key, property.Value);
                if (RulesPresetNames.Parse(given) is { } preset)
                {
                    settings.RulesPreset = preset;
                }
                else if (given is not null)
                {
                    problems.Add($"{key}: \"{given.Trim()}\" is not one of {RulesPresetNames.List}; the default ({RulesPresetNames.Default}) is used");
                }
            }
            else
            {
                Unknown(key);
            }
        }

        // the Interface switch: "mode" only for now (the settings screen of 1.2 may add a feature's own key beside it)
        private void Interface(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            if (property.Name == "mode")
            {
                var mode = Text(key, property.Value)?.Trim().ToLowerInvariant();
                if (mode is "classic" or "comfort")
                {
                    settings.InterfaceMode = mode;
                }
                else if (mode is not null)
                {
                    problems.Add($"{key}: \"{mode}\" is not \"classic\" or \"comfort\"; ignored");
                }
            }
            else
            {
                Unknown(key);
            }
        }

        private void Input(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            if (property.Name == "mouseWheel")
            {
                settings.MouseWheel = Boolean(key, property.Value) ?? settings.MouseWheel;
            }
            else if (property.Name == "cardMenuKeys")
            {
                settings.CardMenuKeys = Boolean(key, property.Value) ?? settings.CardMenuKeys;
            }
            else
            {
                Unknown(key);
            }
        }

        private void Sdl(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            if (property.Name == "library")
            {
                settings.SdlLibrary = FilePath(key, property.Value);
            }
            else
            {
                Unknown(key);
            }
        }

        private void Text(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "languagePack": settings.LanguagePack = FilePath(key, property.Value); break;
                case "fontPack": settings.FontPack = FilePath(key, property.Value); break;
                default: Unknown(key); break;
            }
        }

        // developer mode (release 1.3 step L3, loader question 8)
        private void Dev(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "mode": settings.DevMode = Boolean(key, property.Value) ?? settings.DevMode; break;
                default: Unknown(key); break;
            }
        }

        private void Console(string section, JsonProperty property, GameSettings settings)
        {
            var key = $"{section}.{property.Name}";
            switch (property.Name)
            {
                case "enabled": settings.ConsoleEnabled = Boolean(key, property.Value) ?? settings.ConsoleEnabled; break;
                case "font": settings.ConsoleFont = FilePath(key, property.Value); break;
                case "fontSize":
                    if (Integer(key, property.Value) is { } size)
                    {
                        if (size is >= 6 and <= 64)
                        {
                            settings.ConsoleFontSize = size;
                        }
                        else
                        {
                            problems.Add($"\"{key}\" must be from 6 to 64; ignored");
                        }
                    }
                    break;
                default: Unknown(key); break;
            }
        }

        private void Unknown(string key) => problems.Add($"unknown key \"{key}\" ignored");

        private string? Text(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            if (value.ValueKind != JsonValueKind.String)
            {
                problems.Add($"\"{key}\" must be a string; ignored");
                return null;
            }
            return string.IsNullOrWhiteSpace(value.GetString()) ? null : value.GetString();
        }

        private string? FilePath(string key, JsonElement value)
        {
            var text = Text(key, value);
            if (text is null)
            {
                return null;
            }
            text = Environment.ExpandEnvironmentVariables(text);
            return baseFolder is null || Path.IsPathRooted(text) ? text : Path.GetFullPath(Path.Combine(baseFolder, text));
        }

        private bool? Boolean(string key, JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.True: return true;
                case JsonValueKind.False: return false;
                case JsonValueKind.Null: return null;
                default:
                    problems.Add($"\"{key}\" must be true or false; ignored");
                    return null;
            }
        }

        private int? Integer(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number))
            {
                return number;
            }
            problems.Add($"\"{key}\" must be a whole number; ignored");
            return null;
        }

        /// <summary>A 16-bit word: a whole number, or text such as "0x220" or "220h" (hexadecimal) or "544".</summary>
        private int? Number16(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            int? number = null;
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var plain))
            {
                number = plain;
            }
            else if (value.ValueKind == JsonValueKind.String)
            {
                number = ParseWord(value.GetString());
            }
            if (number is null or < 0 or > 0xFFFF)
            {
                problems.Add($"\"{key}\" must be a number from 0 to 65535 (or text like \"0x220\"); ignored");
                return null;
            }
            return number;
        }

        private int? CardNumber(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.String && value.GetString() is { } name && ConfigDrkSettings.CardNames.TryGetValue(name.Trim(), out var known))
            {
                return known;
            }
            var before = problems.Count;
            var number = Number16(key, value);
            if (number is null && problems.Count > before)
            {
                problems[^1] = $"\"{key}\" must be the card's number (0 AdLib, 2 Sound Blaster, 4 Sound Blaster Pro 2, 7 Roland, 127 speaker ...) or a name ({string.Join(", ", ConfigDrkSettings.CardNames.Keys)}); ignored";
            }
            return number;
        }

        private List<string>? Tokens(string key, JsonElement value)
        {
            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }
            if (value.ValueKind == JsonValueKind.String)
            {
                return [.. (value.GetString() ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)];
            }
            if (value.ValueKind == JsonValueKind.Array && value.EnumerateArray().All(e => e.ValueKind == JsonValueKind.String))
            {
                return [.. value.EnumerateArray().Select(e => e.GetString() ?? "")];
            }
            problems.Add($"\"{key}\" must be a list of words (or one string); ignored");
            return null;
        }
    }

    /// <summary>The commented file written on the first run: every key, its default and the command-line option that does the same.</summary>
    public const string Template = """
        // Walpurgis settings. Comments (// and /* */) and trailing commas are allowed.
        // Each key shows its default; "" (empty text) means the default described above it, and a key left out takes its default.
        // Precedence: command line > environment variables > this file > defaults.
        // Relative paths are taken relative to this file's folder; %VARIABLES% are expanded.
        // File lookup: --settings <file>, else next to the program, else %APPDATA%\Walpurgis\walpurgis.settings.json.
        {
          // The folder with the original game (DARKLAND.EXE and its data); the GOG or Steam install folder is fine.
          // "": searched (the program's folder and the one above, GOG, Steam, installed programs, usual folders) and written
          // here when found; if not found, Windows asks for it. Command line: the first argument; environment: DARKLANDS_DIR.
          "gameFolder": "",

          // Where the saved games (DKSAVEn.SAV) go. "": the game folder's SAVES, shared with the original.
          // Set a folder here to keep this program's saves elsewhere. Command line: --saves <folder>; environment: DARKLANDS_SAVES.
          "savesFolder": "",

          "display": {
            // The window is 720x400 times this whole number. Command line: --scale N.
            "scale": 1,
            // Or any window size, "WIDTHxHEIGHT" such as "1440x800"; when set it replaces scale. Command line: --resolution WxH.
            "resolution": "",
            // Command line: --fullscreen.
            "fullscreen": false,
            // A folder of replacement pictures (an HD pack: one PNG per picture of the game, named after it). Not part of the
            // original; the game plays the same. "": the original pictures. Command line: --hd-pack <folder>.
            "hdPack": "",
            // false: the screens are drawn as in the 1992 game, including its drawing oddities; true: the cleaner drawing of 0.9.5.
            // The game plays the same either way. Command line: --clean-drawing.
            "cleanDrawing": false,
            // How the 320x200 picture is drawn on a larger window: "sharp" (hard pixels, as always), "even" (even, crisp pixels at
            // any size), "soft" (as a 1992 VGA monitor drew it, the dithering blended), "softcrt" (soft with scanlines), "hq"
            // (diagonals and outlines rounded), "crt" (scanlines and a light mask) or "crtplus" (a richer CRT with glow). Only the
            // picture changes; the game, its screenshots and its timing are the same. In the game Ctrl+F11 goes to the next one.
            // Command line: --filter <name>.
            "filter": "sharp",
            // true: the CRT filters' picture slightly curved, as a tube's (where the graphics card draws the filters with shaders).
            "crtCurvature": false,
            // How a mod's own card pictures are shown: "full" (the mod's picture as large as it was made) or "matched" (the 320x200
            // picture the game makes from it, in the game's colours, as the game's own pictures). Only the picture changes; the
            // game, its replays and its problem reports are the same. Command line: --mod-pictures <full|matched>.
            "modPictures": "full"
          },

          "sound": {
            // "config": the game's own choice from its CONFIG.DRK.
            // Or "adlib", "sb", "sbpro2", "mt32", "cm32l", "speaker" (not emulated: silent) or "none" (no sound).
            // Command line: --sound <card> (--no-audio: none).
            "card": "config",
            // Folder with the MT-32 / CM-32L ROM files (or MT32, CM32L subfolders). "": MT32_ROMS next to the program.
            // Without the ROMs the OPL3 FM drivers play (with a warning).
            // Command line: --mt32-roms <folder>; environment: DARKLANDS_MT32_ROMS.
            "mt32Roms": "",
            // A folder of replacement music and battle effects (an audio pack: .ogg or .wav files named after the game's
            // pieces, docs/PACKS.md). Not part of the original; the game plays the same. "": the game's own sound.
            // Command line: --audio-pack <folder>; environment: DARKLANDS_AUDIO_PACK.
            "audioPack": "",
            // The SoundFont (.sf2 file) that plays the audio pack's .mid files (General MIDI; docs/PACKS.md). A SoundFont named in the
            // pack's own pack.json wins. "": the first .sf2 in the SOUNDFONT folder next to the program. None found: the .mid cues are
            // skipped and the game's own music plays. Command line: --soundfont <file>.
            "soundFont": "",
            // To replace values of CONFIG.DRK as if the file held them, remove the // before "configDrk" (any field may be left out).
            // card is the install program's number (0 AdLib, 1 Covox, 2 Sound Blaster, 3 SB Pro, 4 SB Pro 2, 5 PAS, 6 PAS 16,
            // 7 Roland, 127 speaker) or a name (adlib, sb, sbpro2, roland, speaker, none); it also picks the driver files
            // (0-3 a, 4-6 p, 7 r, 127 i, others n + SOUND.DLC/.DLB). port, irq and dma are the Sound Blaster's resources.
            // No command-line option.
            // "configDrk": { "card": 2, "port": "0x220", "irq": 7, "dma": 1 },
          },

          "startup": {
            // The BANNER.DAT banner and the start-up checks. Command line: --no-banner.
            "banner": true,
            // The opening animation. Command line: --no-intro.
            "intro": true,
            // The game's own DOS command line, a list of words: ["-Q"] (no animations), ["-O"], ["-AR"] (driver letter).
            // Command line: -- <words>.
            "commandLine": []
          },

          // The 8x16 text-screen font: a 4096-byte VGA BIOS font dump or its base64. "": a built-in font.
          // Command line: --text-font <file>; environment: DARKLANDS_TEXT_FONT.
          "textFont": "",

          "text": {
            // A translation pack: a folder with a pack.json naming its language and Fluent .ftl files under text/<language>/
            // (docs/LOCALISATION.md). Not part of the original: it changes words only, the game plays the same. "": the original
            // English text from your game files. Command line: --language-pack <folder>; environment: DARKLANDS_LANGUAGE_PACK.
            "languagePack": "",
            // A font pack: a folder with a pack.json saying "fonts": true and its fonts in fonts/ (the game's text drawn in them at the
            // window's resolution: high-resolution text, English included; the program ships "HD fonts" in its packs folder). Not part
            // of the original. "": the game's fonts. Command line: --font-pack <folder>; environment: DARKLANDS_FONT_PACK.
            "fontPack": ""
          },

          // Where screenshots go. "": the current folder. Command line: --screenshots <folder>.
          "screenshotsFolder": "",

          // Mods to play with (new cards and encounters, docs/MODS.md), a list: a mod's folder, or the name of a folder in a
          // "mods" folder next to the program, in the game folder or next to it, e.g. ["wayside-shrine"]. Not part of the
          // original: a game with a mod plays differently and its saves get a companion file (DKSAVEn.MODS.JSON); the .SAV stays
          // one the original game loads. []: none, the game's own cards. Command line: --mod <folder or name> (once per mod).
          "mods": [],

          // The Interface switch: how the same orders are given and what the screens show of them. "comfort": the comfort
          // features (the load list one line a game, the newest first, with the real date and time it was saved; on the map, a
          // direction key tapped twice, or pressed with Shift, walks on until something stops it; the mouse wheel moves the
          // selection in the menus and lists; at a card menu the cursor keys and the wheel work wherever the pointer is and the
          // digits 1..9 choose a line); "classic": keeps the 1992 interface. The game plays the same either way. Command line:
          // --interface classic|comfort.
          "interface": {
            "mode": "comfort"
          },

          // The rules of new games. "fixed": the original game with its gameplay bugs fixed (docs/FIXED.md lists them);
          // "original": the original game's rules, its bugs included (only bugs that damage saved games, and plain display
          // glitches, are fixed); "restored": Fixed, and the content the original has but never reaches put back
          // (docs/RESTORED.md lists it). A saved game keeps the rules it was started with; a game whose rules are not Original
          // records them inside its .SAV (docs/SAVES.md). Command line: --rules fixed|original|restored.
          "rules": {
            "preset": "fixed"
          },

          // Settings of the SDL host only.
          "sdl": {
            // The SDL3 library (SDL3.dll, libSDL3.so.0) to load. "": the one next to the program, else the system's.
            // Command line: --sdl <file>.
            "library": ""
          },

          // The developer console (a host feature, not part of the game): F11 opens and closes it (the original never reads F11).
          "console": {
            // Command line: --no-console.
            "enabled": true,
            // A TrueType font file (.ttf), e.g. "C:/Windows/Fonts/consola.ttf". "": the bundled DejaVu Sans Mono.
            "font": "",
            // Text height in pixels at the 720x400 window (it grows with the window); 6 to 64.
            "fontSize": 14
          },

          // Developer mode, for making mods (the launcher's Mods tab has its box): F9 names what is under the pointer, the console
          // gets "rule" and "reload". It never changes the game, but for "rule", which makes the game Custom.
          "dev": {
            // Command line: --dev.
            "mode": false
          }
        }
        """;
}
