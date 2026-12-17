using Darklands.Audio;
using Darklands.Audio.Mt32;
using Darklands.Content;
using Darklands.Platform;

namespace Darklands.Platform.Tests;

/// <summary>A scratch folder under the test program's own folder (never the system temp folder).</summary>
public sealed class Scratch : IDisposable
{
    public Scratch() => Path = System.IO.Path.Combine(AppContext.BaseDirectory, "scratch-" + Guid.NewGuid().ToString("N"));

    public string Path { get; }

    public string Folder(string name) => Directory.CreateDirectory(System.IO.Path.Combine(Path, name)).FullName;

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, true);
        }
    }
}

public class SettingsParsingTests
{
    private const string Everything = """
        // a comment
        {
          "gameFolder": "C:\\Games\\Darklands", /* block comment */
          "savesFolder": "C:\\Saves",
          "display": { "scale": 2, "fullscreen": true, "hdPack": "C:\\Packs\\HD", },
          "sound": {
            "card": "MT32",
            "mt32Roms": "C:\\Roms",
            "configDrk": { "card": "sbpro2", "port": "0x240", "irq": 5, "dma": 3, },
          },
          "startup": { "banner": false, "intro": false, "commandLine": ["-Q", "-AR"], },
          "textFont": "C:\\font.bin",
          "screenshotsFolder": "C:\\Shots",
          "sdl": { "library": "C:\\SDL2.dll", },
        }
        """;

    [Fact]
    public void ReadsEveryKeyWithCommentsAndTrailingCommas()
    {
        var load = SettingsFile.Parse(Everything.Replace("\\\\", "/"));
        Assert.Empty(load.Problems);
        var s = load.Settings;
        Assert.Equal("C:/Games/Darklands", s.GameFolder);
        Assert.Equal("C:/Saves", s.SavesFolder);
        Assert.Equal(2, s.Scale);
        Assert.True(s.Fullscreen);
        Assert.Equal("C:/Packs/HD", s.HdPack);
        Assert.Equal("mt32", s.SoundCard);
        Assert.Equal("C:/Roms", s.Mt32Roms);
        Assert.Equal(new ConfigDrkSettings(4, 0x240, 5, 3), s.ConfigDrk);
        Assert.False(s.Banner);
        Assert.False(s.Intro);
        Assert.Equal(["-Q", "-AR"], s.CommandLine);
        Assert.Equal("C:/font.bin", s.TextFont);
        Assert.Equal("C:/Shots", s.ScreenshotsFolder);
        Assert.Equal("C:/SDL2.dll", s.SdlLibrary);
    }

    /// <summary>The HD pack folder: relative to the settings file's folder; --hd-pack replaces it.</summary>
    [Fact]
    public void TheHdPackFolderIsAPathAndTheCommandLineWins()
    {
        using var scratch = new Scratch();
        var path = System.IO.Path.Combine(scratch.Folder("settings"), "walpurgis.settings.json");
        File.WriteAllText(path, """{ "display": { "hdPack": "packs/hd" } }""");
        var load = SettingsFile.Load(path);
        Assert.Empty(load.Problems);
        Assert.Equal(System.IO.Path.GetFullPath(System.IO.Path.Combine(scratch.Path, "settings", "packs", "hd")), load.Settings.HdPack);
        Assert.Equal(load.Settings.HdPack, ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings).HdPack);
        Assert.Equal("D:/other", ResolvedSettings.Resolve(new CommandLineOptions { HdPack = "D:/other" }, _ => null, load.Settings).HdPack);
        Assert.Null(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()).HdPack);
    }

    /// <summary>The SoundFont file: relative to the settings file's folder; --soundfont replaces it.</summary>
    [Fact]
    public void TerrainLayeringIsOffUnlessTheFileOrTheCommandLineTurnsItOn()
    {
        static ResolvedSettings With(CommandLineOptions cli, bool? file) => ResolvedSettings.Resolve(cli, _ => null, new GameSettings { TerrainLayering = file });
        Assert.False(With(new CommandLineOptions(), null).TerrainLayering);
        Assert.True(SettingsFile.Parse("""{ "display": { "terrainLayering": true } }""").Settings.TerrainLayering);
        Assert.True(With(new CommandLineOptions(), true).TerrainLayering);
        Assert.True(With(new CommandLineOptions { TerrainLayering = true }, null).TerrainLayering);
        Assert.False(With(new CommandLineOptions { NoTerrainLayering = true }, true).TerrainLayering);
        Assert.False(With(new CommandLineOptions { TerrainLayering = true, NoTerrainLayering = true }, null).TerrainLayering);
        // either option fixes the key for the launcher; the other travel-art keys keep their defaults
        Assert.Equal("--terrain-layering", new CommandLineOptions { TerrainLayering = true }.Overrides(_ => null)["display.terrainLayering"]);
        var standard = With(new CommandLineOptions(), null);
        Assert.True(standard.NaturalTerrain && standard.SmoothTravel && standard.TravellerShadow);
    }

    [Fact]
    public void TheSoundFontIsAPathAndTheCommandLineWins()
    {
        using var scratch = new Scratch();
        var path = System.IO.Path.Combine(scratch.Folder("settings"), "walpurgis.settings.json");
        File.WriteAllText(path, """{ "sound": { "soundFont": "fonts/gm.sf2" } }""");
        var load = SettingsFile.Load(path);
        Assert.Empty(load.Problems);
        Assert.Equal(System.IO.Path.GetFullPath(System.IO.Path.Combine(scratch.Path, "settings", "fonts", "gm.sf2")), load.Settings.SoundFont);
        Assert.Equal(load.Settings.SoundFont, ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings).SoundFont);
        var cli = new CommandLineOptions { SoundFont = "D:/other.sf2" };
        Assert.Equal("D:/other.sf2", ResolvedSettings.Resolve(cli, _ => null, load.Settings).SoundFont);
        Assert.Equal("--soundfont", cli.Overrides(_ => null)["sound.soundFont"]);
        Assert.Null(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()).SoundFont);
    }

    /// <summary>The audio pack folder: relative to the settings file's folder; DARKLANDS_AUDIO_PACK and --audio-pack replace it.</summary>
    [Fact]
    public void TheAudioPackFolderIsAPathAndTheCommandLineWins()
    {
        using var scratch = new Scratch();
        var path = System.IO.Path.Combine(scratch.Folder("settings"), "walpurgis.settings.json");
        File.WriteAllText(path, """{ "sound": { "audioPack": "packs/sound" } }""");
        var load = SettingsFile.Load(path);
        Assert.Empty(load.Problems);
        Assert.Equal(System.IO.Path.GetFullPath(System.IO.Path.Combine(scratch.Path, "settings", "packs", "sound")), load.Settings.AudioPack);
        Assert.Equal(load.Settings.AudioPack, ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings).AudioPack);
        Assert.Equal("E:/env", ResolvedSettings.Resolve(new CommandLineOptions(), v => v == "DARKLANDS_AUDIO_PACK" ? "E:/env" : null, load.Settings).AudioPack);
        var cli = new CommandLineOptions { AudioPack = "D:/other" };
        Assert.Equal("D:/other", ResolvedSettings.Resolve(cli, _ => "E:/env", load.Settings).AudioPack);
        Assert.Equal("--audio-pack", cli.Overrides(_ => null)["sound.audioPack"]);
        Assert.Null(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()).AudioPack);
    }

    [Fact]
    public void TheModsAreAListAndTheCommandLineReplacesIt()
    {
        var load = SettingsFile.Parse("""{ "mods": ["wayside-shrine", "D:/mods/other", ""] }""");
        Assert.Empty(load.Problems);
        var fromFile = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings);
        Assert.Equal(["wayside-shrine", "D:/mods/other"], fromFile.Mods);
        Assert.False(fromFile.ModsFromCommandLine);
        var cli = new CommandLineOptions { Mods = ["mine"] };
        var fromCli = ResolvedSettings.Resolve(cli, _ => null, load.Settings);
        Assert.Equal(["mine"], fromCli.Mods);
        Assert.True(fromCli.ModsFromCommandLine);
        Assert.Equal("--mod", cli.Overrides(_ => null)["mods"]);
        Assert.Empty(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()).Mods);
        Assert.Contains(SettingsFile.Parse("""{ "mods": 5 }""").Problems, p => p.Contains("mods"));
    }

    [Fact]
    public void ResolutionAndCommandLineAsText()
    {
        var load = SettingsFile.Parse("""{ "display": { "resolution": "1440x800" }, "startup": { "commandLine": "-Q -O" } }""");
        Assert.Empty(load.Problems);
        Assert.Equal("1440x800", load.Settings.Resolution);
        Assert.Equal(["-Q", "-O"], load.Settings.CommandLine);
    }

    [Fact]
    public void UnknownKeysAreReportedAndIgnored()
    {
        var load = SettingsFile.Parse("""
            { "gameFolder": "x", "colour": 1, "display": { "scale": 3, "zoom": 2 },
              "sound": { "volume": 5, "configDrk": { "card": 2, "irqq": 7 } }, "sdl": { "driver": "a" } }
            """);
        Assert.Equal(3, load.Settings.Scale);
        Assert.Equal(new ConfigDrkSettings(2, null, null, null), load.Settings.ConfigDrk);
        Assert.Collection(load.Problems.Order(),
            p => Assert.Contains("\"colour\"", p),
            p => Assert.Contains("\"display.zoom\"", p),
            p => Assert.Contains("\"sdl.driver\"", p),
            p => Assert.Contains("\"sound.configDrk.irqq\"", p),
            p => Assert.Contains("\"sound.volume\"", p));
        Assert.All(load.Problems, p => Assert.Contains("unknown key", p));
    }

    /// <summary>startup.launcher (the launcher at every start, before the launcher program, now Walpurgis Launcher) is in the files RC1 and RC2 wrote: read without a word.</summary>
    [Fact]
    public void TheRetiredLauncherKeyIsReadWithoutAProblem()
    {
        var load = SettingsFile.Parse("""{ "startup": { "launcher": true, "intro": false } }""");
        Assert.Empty(load.Problems);
        Assert.False(load.Settings.Intro);
    }

    [Theory]
    [InlineData("""{ "display": { "scale": 0 } }""", "display.scale")]
    [InlineData("""{ "display": { "scale": "big" } }""", "display.scale")]
    [InlineData("""{ "display": { "resolution": "wide" } }""", "display.resolution")]
    [InlineData("""{ "display": { "fullscreen": "yes" } }""", "display.fullscreen")]
    [InlineData("""{ "sound": { "card": "gravis" } }""", "sound.card")]
    [InlineData("""{ "sound": { "card": 3 } }""", "sound.card")]
    [InlineData("""{ "sound": { "configDrk": { "port": 70000 } } }""", "sound.configDrk.port")]
    [InlineData("""{ "sound": { "configDrk": { "card": "gravis" } } }""", "sound.configDrk.card")]
    [InlineData("""{ "sound": { "configDrk": 5 } }""", "sound.configDrk")]
    [InlineData("""{ "startup": { "banner": 1 } }""", "startup.banner")]
    [InlineData("""{ "startup": { "commandLine": [1] } }""", "startup.commandLine")]
    [InlineData("""{ "gameFolder": 5 }""", "gameFolder")]
    [InlineData("""{ "display": 7 }""", "display")]
    public void InvalidValuesAreReportedAndIgnored(string json, string key)
    {
        var load = SettingsFile.Parse(json);
        var problem = Assert.Single(load.Problems);
        Assert.Contains("\"" + key + "\"", problem);
        Assert.Equal(new GameSettings().Scale, load.Settings.Scale);
        Assert.Null(load.Settings.ConfigDrk);
        Assert.Null(load.Settings.SoundCard);
        Assert.Null(load.Settings.Banner);
        Assert.Null(load.Settings.Resolution);
        Assert.Null(load.Settings.GameFolder);
    }

    [Fact]
    public void ScaleAndResolutionTogetherKeepTheResolution()
    {
        var load = SettingsFile.Parse("""{ "display": { "scale": 2, "resolution": "800x600" } }""");
        Assert.Empty(load.Problems);
        Assert.Null(load.Settings.Scale);
        Assert.Equal("800x600", load.Settings.Resolution);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    [InlineData("")]
    public void BrokenFilesNeverThrow(string text)
    {
        var load = SettingsFile.Parse(text);
        Assert.NotEmpty(load.Problems);
        Assert.Null(load.Settings.GameFolder);
    }

    [Fact]
    public void RelativePathsFollowTheSettingsFile()
    {
        using var scratch = new Scratch();
        var folder = scratch.Folder("a");
        var load = SettingsFile.Parse("""{ "savesFolder": "..\\saves", "gameFolder": "game" }""".Replace("\\\\", "/"), folder);
        Assert.Equal(Path.GetFullPath(Path.Combine(folder, "../saves")), load.Settings.SavesFolder);
        Assert.Equal(Path.Combine(folder, "game"), load.Settings.GameFolder);
    }

    [Fact]
    public void LoadPrefixesProblemsWithTheFile()
    {
        using var scratch = new Scratch();
        var path = Path.Combine(scratch.Folder("x"), "s.json");
        File.WriteAllText(path, """{ "bogus": 1 }""");
        var load = SettingsFile.Load(path);
        Assert.Contains(path, Assert.Single(load.Problems));
        Assert.Contains("cannot read", Assert.Single(SettingsFile.Load(path + ".missing").Problems));
    }

    [Theory]
    [InlineData("0x220", 0x220)]
    [InlineData("220h", 0x220)]
    [InlineData("544", 544)]
    [InlineData("zz", null)]
    public void WordsInTextForm(string text, int? expected) => Assert.Equal(expected, SettingsFile.ParseWord(text));
}

public class SettingsPrecedenceTests
{
    private static string? NoEnvironment(string name) => null;

    /// <summary>
    /// How a mod's own card pictures are shown (1.3, display.modPictures): Full by default, Matched from the file or --mod-pictures
    /// (which wins); an unknown word in the file is a problem and keeps Full, one on the command line is refused.
    /// </summary>
    [Fact]
    public void ModPicturesAreFullByDefaultAndMatchedFromTheFileOrTheCommandLine()
    {
        Assert.Equal(ModPictureMode.Full, ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).ModPictures);
        var load = SettingsFile.Parse("""{ "display": { "modPictures": "matched" } }""");
        Assert.Empty(load.Problems);
        Assert.Equal("matched", load.Settings.ModPictures);
        Assert.Equal(ModPictureMode.Matched, ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, load.Settings).ModPictures);
        Assert.Equal(ModPictureMode.Full, ResolvedSettings.Resolve(new CommandLineOptions { ModPictures = "full" }, NoEnvironment, load.Settings).ModPictures);
        var wrong = SettingsFile.Parse("""{ "display": { "modPictures": "sharp" } }""");
        Assert.Contains(wrong.Problems, p => p.Contains("modPictures", StringComparison.Ordinal));
        Assert.Equal(ModPictureMode.Full, ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, wrong.Settings).ModPictures);
        Assert.Throws<ArgumentException>(() => ResolvedSettings.Resolve(new CommandLineOptions { ModPictures = "sharp" }, NoEnvironment, new GameSettings()));
        Assert.Equal("Matched", ModPictureModes.Label(ModPictureMode.Matched));
    }

    /// <summary>
    /// The mouse wheel is part of the Comfort interface (1.2): on with Comfort (the default) and off with Classic; the older key
    /// input.mouseWheel (false) and --no-mouse-wheel are still read and turn it off.
    /// </summary>
    [Fact]
    public void TheMouseWheelComesWithComfortUnlessTheFileOrTheCommandLineTurnsItOff()
    {
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions { InterfaceMode = "classic" }, NoEnvironment, new GameSettings()).MouseWheel);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings { InterfaceMode = "classic" }).MouseWheel);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings { InterfaceMode = "classic" }).MouseWheelAllowed);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).MouseWheel);
        var off = SettingsFile.Parse("""{ "input": { "mouseWheel": false } }""");
        Assert.Empty(off.Problems);
        Assert.False(off.Settings.MouseWheel);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, off.Settings).MouseWheel);
        var on = SettingsFile.Parse("""{ "input": { "mouseWheel": true } }""").Settings;
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions { NoMouseWheel = true }, NoEnvironment, on).MouseWheel);
        Assert.Contains("input.wheel", string.Join(' ', SettingsFile.Parse("""{ "input": { "wheel": 1 } }""").Problems));
    }

    /// <summary>
    /// The card menu keys are part of the Comfort interface (1.2): on with Comfort (the default) and off with Classic; the older key
    /// input.cardMenuKeys (false) and --no-card-menu-keys are still read and turn them off.
    /// </summary>
    [Fact]
    public void TheCardMenuKeysComeWithComfortUnlessTheFileOrTheCommandLineTurnsThemOff()
    {
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions { InterfaceMode = "classic" }, NoEnvironment, new GameSettings()).CardMenuKeys);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings { InterfaceMode = "classic", CardMenuKeys = true }).CardMenuKeys);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).CardMenuKeys);
        var off = SettingsFile.Parse("""{ "input": { "cardMenuKeys": false } }""");
        Assert.Empty(off.Problems);
        Assert.False(off.Settings.CardMenuKeys);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, off.Settings).CardMenuKeys);
        var on = SettingsFile.Parse("""{ "input": { "cardMenuKeys": true } }""").Settings;
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions { NoCardMenuKeys = true }, NoEnvironment, on).CardMenuKeys);
        Assert.Equal("--no-card-menu-keys", new CommandLineOptions { NoCardMenuKeys = true }.Overrides(_ => null)["input.cardMenuKeys"]);
    }

    /// <summary>interface.mode, the Interface switch: Comfort without a settings file, Classic by the file or by --interface classic.</summary>
    [Fact]
    public void TheInterfaceSwitchIsComfortUnlessTheFileOrTheCommandLineSaysClassic()
    {
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).ComfortInterface);
        var classic = SettingsFile.Parse("""{ "interface": { "mode": "Classic" } }""");
        Assert.Empty(classic.Problems);
        Assert.Equal("classic", classic.Settings.InterfaceMode);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, classic.Settings).ComfortInterface);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions { InterfaceMode = "comfort" }, NoEnvironment, classic.Settings).ComfortInterface);
        var comfort = SettingsFile.Parse("""{ "interface": { "mode": "comfort" } }""").Settings;
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions { InterfaceMode = "classic" }, NoEnvironment, comfort).ComfortInterface);
        Assert.Equal("--interface", new CommandLineOptions { InterfaceMode = "classic" }.Overrides(_ => null)["interface.mode"]);
        // another word is reported and ignored (Comfort, the default); a future feature key beside mode is reported as unknown
        var odd = SettingsFile.Parse("""{ "interface": { "mode": "fancy", "autoWalk": false } }""");
        Assert.Equal(2, odd.Problems.Count);
        Assert.Null(odd.Settings.InterfaceMode);
        // the template has the section and reads without a problem
        Assert.Contains("\"interface\"", SettingsFile.Template, StringComparison.Ordinal);
    }

    /// <summary>rules.preset, the rules of new games: Fixed without a settings file, Original or Restored by the file or by --rules; another word is reported.</summary>
    [Fact]
    public void TheRulesPresetIsFixedUnlessTheFileOrTheCommandLineSaysAnother()
    {
        Assert.Equal("fixed", ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).RulesPreset);
        var originalFile = SettingsFile.Parse("""{ "rules": { "preset": "Original" } }""");
        Assert.Empty(originalFile.Problems);
        Assert.Equal("original", originalFile.Settings.RulesPreset);
        Assert.Equal("original", ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, originalFile.Settings).RulesPreset);
        Assert.Equal("fixed", ResolvedSettings.Resolve(new CommandLineOptions { RulesPreset = "Fixed" }, NoEnvironment, originalFile.Settings).RulesPreset);
        Assert.Equal("original", ResolvedSettings.Resolve(new CommandLineOptions { RulesPreset = "original" }, NoEnvironment, new GameSettings()).RulesPreset);
        Assert.Equal("--rules", new CommandLineOptions { RulesPreset = "fixed" }.Overrides(_ => null)["rules.preset"]);
        Assert.False(new CommandLineOptions().Overrides(_ => null).ContainsKey("rules.preset"));
        // another word in the file is reported and the default kept; on the command line it is an error; an unknown key is reported
        var odd = SettingsFile.Parse("""{ "rules": { "preset": "classic", "difficulty": 3 } }""");
        Assert.Equal(2, odd.Problems.Count);
        Assert.Contains(odd.Problems, p => p.Contains("classic", StringComparison.Ordinal));
        Assert.Null(odd.Settings.RulesPreset);
        Assert.Equal("fixed", ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, odd.Settings).RulesPreset);
        Assert.Throws<ArgumentException>(() => ResolvedSettings.Resolve(new CommandLineOptions { RulesPreset = "faithful" }, NoEnvironment, new GameSettings()));
        // Restored (1.2): by the file, in any case, and by --rules restored
        var restoredFile = SettingsFile.Parse("""{ "rules": { "preset": "Restored" } }""");
        Assert.Empty(restoredFile.Problems);
        Assert.Equal("restored", restoredFile.Settings.RulesPreset);
        Assert.Equal("restored", ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, restoredFile.Settings).RulesPreset);
        Assert.Equal("restored", ResolvedSettings.Resolve(new CommandLineOptions { RulesPreset = "restored" }, NoEnvironment, new GameSettings()).RulesPreset);
        // the template has the section, at its default
        Assert.Contains("\"rules\"", SettingsFile.Template, StringComparison.Ordinal);
        Assert.Equal("fixed", SettingsFile.Parse(SettingsFile.Template).Settings.RulesPreset);
    }

    [Fact]
    public void DefaultsWithNothingSet()
    {
        var r = ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings());
        Assert.Null(r.GameFolder);
        Assert.Null(r.Window);
        Assert.False(r.Fullscreen);
        Assert.Null(r.SoundChoice);
        Assert.False(r.NoAudio);
        Assert.True(r.ShowBanner);
        Assert.True(r.PlayIntro);
        Assert.Empty(r.CommandLine);
    }

    [Fact]
    public void CleanDrawingIsOffByDefaultAndFollowsTheFile()
    {
        Assert.Null(SettingsFile.Parse("{}").Settings.CleanDrawing);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, new GameSettings()).CleanDrawing);
        var template = SettingsFile.Parse(SettingsFile.Template);
        Assert.Empty(template.Problems);
        Assert.False(template.Settings.CleanDrawing);
        var on = SettingsFile.Parse("""{ "display": { "cleanDrawing": true } }""");
        Assert.Empty(on.Problems);
        Assert.True(on.Settings.CleanDrawing);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, on.Settings).CleanDrawing);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions { CleanDrawing = true }, NoEnvironment, new GameSettings()).CleanDrawing);
        Assert.Equal("--clean-drawing", new CommandLineOptions { CleanDrawing = true }.Overrides(NoEnvironment)["display.cleanDrawing"]);
        Assert.NotEmpty(SettingsFile.Parse("""{ "display": { "cleanDrawing": "yes" } }""").Problems);
    }

    [Fact]
    public void FileOverDefaults()
    {
        var file = new GameSettings { GameFolder = "F", Scale = 2, Fullscreen = true, SoundCard = "adlib", Banner = false, Intro = false, CommandLine = ["-Q"], Mt32Roms = "R" };
        var r = ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, file);
        Assert.Equal("F", r.GameFolder);
        Assert.Equal((1440, 800), r.Window);
        Assert.True(r.Fullscreen);
        Assert.Equal("adlib", r.SoundChoice);
        Assert.False(r.ShowBanner);
        Assert.False(r.PlayIntro);
        Assert.Equal(["-Q"], r.CommandLine);
        Assert.Equal("R", r.Mt32Roms);
    }

    [Fact]
    public void EnvironmentOverFileAndCommandLineOverEnvironment()
    {
        string? Env(string name) => name switch { "DARKLANDS_DIR" => "E", "DARKLANDS_MT32_ROMS" => "ER", "DARKLANDS_TEXT_FONT" => "EF", _ => null };
        var file = new GameSettings { GameFolder = "F", Mt32Roms = "FR", TextFont = "FF" };
        var fromEnvironment = ResolvedSettings.Resolve(new CommandLineOptions(), Env, file);
        Assert.Equal(("E", "ER", "EF"), (fromEnvironment.GameFolder, fromEnvironment.Mt32Roms, fromEnvironment.TextFont));
        var cli = new CommandLineOptions { GameFolder = "C", Mt32Roms = "CR", TextFont = "CF" };
        var fromCli = ResolvedSettings.Resolve(cli, Env, file);
        Assert.Equal(("C", "CR", "CF"), (fromCli.GameFolder, fromCli.Mt32Roms, fromCli.TextFont));
    }

    [Fact]
    public void CommandLineWindowReplacesTheFilesWindow()
    {
        var file = new GameSettings { Resolution = "800x600" };
        Assert.Equal((2160, 1200), ResolvedSettings.Resolve(new CommandLineOptions { Scale = "3" }, NoEnvironment, file).Window);
        Assert.Equal((1000, 500), ResolvedSettings.Resolve(new CommandLineOptions { Resolution = "1000x500" }, NoEnvironment, new GameSettings { Scale = 2 }).Window);
    }

    [Fact]
    public void CommandLineSoundAndStartupOverTheFile()
    {
        var file = new GameSettings { SoundCard = "none", Banner = true };
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), NoEnvironment, file).NoAudio);
        var r = ResolvedSettings.Resolve(new CommandLineOptions { Sound = "cm32l", NoBanner = true, GameCommandLine = [] }, NoEnvironment,
            new GameSettings { SoundCard = "none", Banner = true, CommandLine = ["-Q"] });
        Assert.False(r.NoAudio);
        Assert.Equal("cm32l", r.SoundChoice);
        Assert.False(r.ShowBanner);
        Assert.Empty(r.CommandLine);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions { NoAudio = true }, NoEnvironment, new GameSettings { SoundCard = "sb" }).NoAudio);
    }

    [Fact]
    public void ConfigCardMeansTheGamesOwnChoice()
    {
        Assert.Null(ResolvedSettings.Resolve(new CommandLineOptions { Sound = "config" }, NoEnvironment, new GameSettings { SoundCard = "adlib" }).SoundChoice);
    }

    [Fact]
    public void InvalidCommandLineValuesThrowWithAMessage()
    {
        Assert.Throws<ArgumentException>(() => ResolvedSettings.Resolve(new CommandLineOptions { Sound = "gravis" }, NoEnvironment, new GameSettings()));
        Assert.Throws<FormatException>(() => ResolvedSettings.Resolve(new CommandLineOptions { Resolution = "wide" }, NoEnvironment, new GameSettings()));
        Assert.Throws<FormatException>(() => ResolvedSettings.Resolve(new CommandLineOptions { Scale = "x" }, NoEnvironment, new GameSettings()));
        Assert.Throws<ArgumentException>(() => ResolvedSettings.Resolve(new CommandLineOptions { Scale = "2", Resolution = "800x600" }, NoEnvironment, new GameSettings()));
    }
}

public class ConfigDrkOverrideTests
{
    private static GameFiles Game(Scratch scratch, int[]? config = null)
    {
        var folder = scratch.Folder("game");
        if (config is not null)
        {
            File.WriteAllBytes(Path.Combine(folder, "CONFIG.DRK"), [.. config.SelectMany(w => new[] { (byte)w, (byte)(w >> 8) })]);
        }
        return new GameFiles(folder);
    }

    [Theory]
    [InlineData(0, 'a', "ASOUND.DLC")]
    [InlineData(2, 'a', "ASOUND.DLC")]
    [InlineData(4, 'p', "PSOUND.DLC")]
    [InlineData(7, 'r', "RSOUND.DLC")]
    [InlineData(0x7F, 'i', "ISOUND.DLC")]
    [InlineData(0xFFFF, 'n', "NSOUND.DLC")]
    public void CardOverrideSelectsTheDriverLetterAsAConfigDrkWould(int card, char letter, string towns)
    {
        using var scratch = new Scratch();
        var files = Game(scratch, [2, 0x220, 7, 1]);
        files.OverrideConfig(card, 0x240, 5, 3);
        var settings = SoundCardSettings.FromConfig(files);
        Assert.Equal(new SoundCardSettings((SoundCard)card, 0x240, 5, 3), settings);
        Assert.Equal(letter, settings!.DriverLetter);
        Assert.Equal(towns, SoundSetup.FromConfig(files).TownsDriverName);
    }

    [Fact]
    public void FieldsLeftOutKeepTheFilesWords()
    {
        using var scratch = new Scratch();
        var files = Game(scratch, [4, 0x230, 5, 3]);
        files.OverrideConfig(null, 0x260, null, null);
        Assert.Equal(new SoundCardSettings(SoundCard.SoundBlasterPro2, 0x260, 5, 3), SoundCardSettings.FromConfig(files));
    }

    [Fact]
    public void WithoutAConfigDrkTheOverrideMakesOne()
    {
        using var scratch = new Scratch();
        var files = Game(scratch);
        Assert.Null(SoundCardSettings.FromConfig(files));
        files.OverrideConfig(7, null, null, null);
        Assert.Equal(new SoundCardSettings(SoundCard.Roland, 0x220, 7, 1), SoundCardSettings.FromConfig(files));
        Assert.True(files.Exists("config.drk"));
    }

    [Fact]
    public void TheFileOnDiskIsNotTouched()
    {
        using var scratch = new Scratch();
        var files = Game(scratch, [2, 0x220, 7, 1]);
        files.OverrideConfig(4, null, null, null);
        Assert.Equal(2, File.ReadAllBytes(Path.Combine(scratch.Path, "game", "CONFIG.DRK"))[0]);
    }

    [Fact]
    public void AnOverriddenSoundBlasterCardKeepsItsResourcesForTheChosenCard()
    {
        using var scratch = new Scratch();
        var files = Game(scratch);
        files.OverrideConfig(2, 0x240, 5, 3);
        Assert.Equal(new SoundCardSettings(SoundCard.SoundBlaster, 0x240, 5, 3), SoundCardSettings.FromConfig(files));
    }

    [Fact]
    public void SoundCardNoneGivesNoSound()
    {
        using var scratch = new Scratch();
        var lines = new List<string>();
        Assert.Null(SoundSelection.Select(Game(scratch), "none", null, 44100, lines.Add));
        Assert.Single(lines);
    }
}

public class SettingsTemplateTests
{
    /// <summary>The template shows the defaults (no null): read, it resolves exactly as no settings file at all.</summary>
    [Fact]
    public void TheTemplateParsesCleanlyToTheDefaults()
    {
        var load = SettingsFile.Parse(SettingsFile.Template);
        Assert.Empty(load.Problems);
        Assert.DoesNotContain(": null", SettingsFile.Template);
        var cli = new CommandLineOptions();
        var fromTemplate = ResolvedSettings.Resolve(cli, _ => null, load.Settings);
        var fromNothing = ResolvedSettings.Resolve(cli, _ => null, new GameSettings());
        Assert.Equal(
            (fromNothing.GameFolder, fromNothing.SavesFolder, fromNothing.Window ?? DisplayLayout.WindowSize(null, null), fromNothing.Fullscreen, fromNothing.SoundChoice, fromNothing.NoAudio,
             fromNothing.Mt32Roms, fromNothing.ConfigDrk, fromNothing.ShowBanner, fromNothing.PlayIntro, string.Join(' ', fromNothing.CommandLine),
             fromNothing.TextFont, fromNothing.ScreenshotsFolder, fromNothing.SdlLibrary, fromNothing.ConsoleEnabled, fromNothing.ConsoleFont,
             fromNothing.ConsoleFontSize, fromNothing.HdPack, fromNothing.Filter, fromNothing.MouseWheel, fromNothing.CardMenuKeys),
            (fromTemplate.GameFolder, fromTemplate.SavesFolder, fromTemplate.Window ?? DisplayLayout.WindowSize(null, null), fromTemplate.Fullscreen, fromTemplate.SoundChoice, fromTemplate.NoAudio,
             fromTemplate.Mt32Roms, fromTemplate.ConfigDrk, fromTemplate.ShowBanner, fromTemplate.PlayIntro, string.Join(' ', fromTemplate.CommandLine),
             fromTemplate.TextFont, fromTemplate.ScreenshotsFolder, fromTemplate.SdlLibrary, fromTemplate.ConsoleEnabled, fromTemplate.ConsoleFont,
             fromTemplate.ConsoleFontSize, fromTemplate.HdPack, fromTemplate.Filter, fromTemplate.MouseWheel, fromTemplate.CardMenuKeys));
        Assert.Equal(fromNothing.AudioPack, fromTemplate.AudioPack);
        Assert.Equal(fromNothing.SoundFont, fromTemplate.SoundFont);
    }

    /// <summary>A resolution filled in beside the template's "scale": 1 replaces the scale, without a complaint.</summary>
    [Fact]
    public void AResolutionReplacesTheScale()
    {
        var load = SettingsFile.Parse(SettingsFile.Template.Replace("\"resolution\": \"\"", "\"resolution\": \"1440x800\""));
        Assert.Empty(load.Problems);
        Assert.Null(load.Settings.Scale);
        Assert.Equal((1440, 800), ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, load.Settings).Window);
    }

    /// <summary>Files written before the template showed its defaults (null everywhere) still mean the defaults.</summary>
    [Fact]
    public void NullStillMeansTheDefault()
    {
        var load = SettingsFile.Parse("""{ "gameFolder": null, "display": { "scale": null, "fullscreen": null }, "sound": { "card": null, "configDrk": null } }""");
        Assert.Empty(load.Problems);
        Assert.Null(load.Settings.GameFolder);
        Assert.Null(load.Settings.Scale);
        Assert.Null(load.Settings.SoundCard);
    }

    /// <summary>Developer mode (dev.mode, --dev; loader question 8): off unless the file or the command line turns it on; --dev fixes the key.</summary>
    [Fact]
    public void DeveloperModeIsOffUnlessTurnedOn()
    {
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()).DevMode);
        Assert.False(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, SettingsFile.Parse(SettingsFile.Template).Settings).DevMode);
        var file = SettingsFile.Parse("""{ "dev": { "mode": true } }""");
        Assert.Empty(file.Problems);
        Assert.True(file.Settings.DevMode);
        Assert.True(ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, file.Settings).DevMode);
        var cli = new CommandLineOptions { Dev = true };
        Assert.True(ResolvedSettings.Resolve(cli, _ => null, new GameSettings()).DevMode);
        Assert.Equal("--dev", cli.Overrides(_ => null)["dev.mode"]);
        Assert.Contains(SettingsFile.Parse("""{ "dev": { "mode": 3 } }""").Problems, p => p.Contains("dev.mode", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTemplateDocumentsEveryKey()
    {
        foreach (var key in new[] { "gameFolder", "savesFolder", "scale", "resolution", "fullscreen", "hdPack", "cleanDrawing", "filter", "card", "mt32Roms", "configDrk", "banner", "intro",
                     "commandLine", "textFont", "screenshotsFolder", "mods", "library", "display", "sound", "startup", "sdl", "dev" })
        {
            Assert.Contains($"\"{key}\":", SettingsFile.Template);
        }
        foreach (var option in new[] { "--saves", "--scale", "--resolution", "--fullscreen", "--hd-pack", "--clean-drawing", "--filter", "--sound", "--mt32-roms", "--no-banner", "--no-intro", "--text-font", "--screenshots", "--mod", "--sdl", "--dev" })
        {
            Assert.Contains(option, SettingsFile.Template);
        }
    }

    [Fact]
    public void WrittenTemplateRoundTripsAndIsNotOverwritten()
    {
        using var scratch = new Scratch();
        var path = Path.Combine(scratch.Folder("out"), "my.json");
        Assert.True(SettingsFile.TryWriteTemplate(path, out _));
        Assert.Equal(SettingsFile.Template, File.ReadAllText(path));
        var load = SettingsFile.Load(path);
        Assert.Empty(load.Problems);
        File.WriteAllText(path, "{}");
        Assert.False(SettingsFile.TryWriteTemplate(path, out var message));
        Assert.Contains("already exists", message);
        Assert.Equal("{}", File.ReadAllText(path));
    }

    [Fact]
    public void LookupOrderIsExplicitThenProgramFolderThenAppData()
    {
        using var scratch = new Scratch();
        var program = scratch.Folder("program");
        var appData = scratch.Folder("appdata");
        Assert.Null(SettingsFile.Locate(null, program, appData));
        var inAppData = SettingsFile.SearchPaths(program, appData)[1];
        Directory.CreateDirectory(Path.GetDirectoryName(inAppData)!);
        File.WriteAllText(inAppData, "{}");
        Assert.Equal(inAppData, SettingsFile.Locate(null, program, appData));
        var inProgram = Path.Combine(program, SettingsFile.FileName);
        File.WriteAllText(inProgram, "{}");
        Assert.Equal(inProgram, SettingsFile.Locate(null, program, appData));
        Assert.Equal("explicit.json", SettingsFile.Locate("explicit.json", program, appData));
        Assert.EndsWith(Path.Combine("Walpurgis", "walpurgis.settings.json"), inAppData);
    }

    [Fact]
    public void FirstRunWritesNextToTheProgramElseInAppData()
    {
        using var scratch = new Scratch();
        var lines = new List<string>();
        var program = scratch.Folder("program");
        var appData = scratch.Folder("appdata");
        var written = SettingsFile.WriteFirstRunTemplate(lines.Add, program, appData);
        Assert.Equal(Path.Combine(program, SettingsFile.FileName), written);
        Assert.Contains(written!, Assert.Single(lines));

        // a program folder that cannot be created (a file stands in its place)
        var blocked = Path.Combine(scratch.Path, "blocked");
        File.WriteAllText(blocked, "");
        lines.Clear();
        written = SettingsFile.WriteFirstRunTemplate(lines.Add, Path.Combine(blocked, "sub"), appData);
        Assert.Equal(SettingsFile.SearchPaths(Path.Combine(blocked, "sub"), appData)[1], written);
        Assert.True(File.Exists(written));
        Assert.Contains(written!, Assert.Single(lines));
    }
}
