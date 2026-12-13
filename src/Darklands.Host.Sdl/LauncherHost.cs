using Darklands.Audio;
using Darklands.Audio.Mt32;
using Darklands.Content;
using Darklands.Launcher;
using Darklands.Platform;

namespace Darklands.Host.Sdl;

/// <summary>
/// The launcher (Darklands.Launcher) in the SDL window: what it is given from this program (the game-folder checks, the ROM
/// status, the release notes, the browser) and the saving of what the player changed. Any <see cref="ILauncher"/> fits here.
/// </summary>
internal static class LauncherHost
{
    /// <summary>
    /// The launcher's window sizes (its design's shape, 1280 x 720, the painting's), largest first: the first that fits the screen is taken. The
    /// last is the smallest the window can be made while the launcher shows: its texts are laid out to fit down to it.
    /// </summary>
    internal static readonly (int Width, int Height)[] Sizes = [(1280, 720), (1080, 608), (960, 540)];

    /// <summary>Opens the window at the launcher's size.</summary>
    public static SdlHost Open(string title, bool gpu = false)
    {
        var (width, height) = SizeFor(SdlHost.MainScreen());
        var host = new SdlHost(title, width, height, frameless: true, gpu: gpu);
        host.MinimumSize(Sizes[^1].Width, Sizes[^1].Height);
        host.Clear();
        return host;
    }

    /// <summary>A launcher's window again (after the game's, or one opened for the game): frameless, at the launcher's size.</summary>
    public static void Fit(SdlHost host)
    {
        var (width, height) = SizeFor(host.UsableScreen());
        // a new frameless window (a framed one given its frame away leaves Windows painting its old title bar now and then)
        host.Reopen(width, height, fullscreen: false, frameless: true, gpu: host.Gpu);
        host.MinimumSize(Sizes[^1].Width, Sizes[^1].Height);
    }

    /// <summary>The largest of <see cref="Sizes"/> that fits the screen with room to spare.</summary>
    private static (int Width, int Height) SizeFor((int Width, int Height)? screen) =>
        Sizes.FirstOrDefault(s => screen is not { } u || (s.Width * 1.1 <= u.Width && s.Height * 1.15 <= u.Height), Sizes[^1]);

    /// <summary>
    /// Shows the launcher; saves the changes into <paramref name="settingsPath"/> (its template is written when the file is
    /// missing). Returns the settings to play with, or null when the player left; <paramref name="saved"/>: changes were saved.
    /// </summary>
    public static GameSettings? Run(SdlHost host, LauncherReason reason, string? problem, GameSettings settings,
        CommandLineOptions cli, string? settingsPath, string version, Darklands.Platform.Reporting.ReportService reports, out bool saved)
    {
        using var soundTest = new SoundTest(cli.GameCommandLine ?? settings.CommandLine ?? [], SdlLauncherSurface.Wake);
        var (given, fixedKeys) = GivenGameFolder(cli, Environment.GetEnvironmentVariable,
            folder => GameFolderSearch.GameFolderIn(folder, GameFiles.IsGameFolder) is not null);
        var context = new LauncherContext(
            settings,
            fixedKeys,
            version,
            reason,
            problem,
            folder => GameFolderSearch.GameFolderIn(folder, GameFiles.IsGameFolder),
            FoundGameFolders,
            DescribeRoms,
            soundTest,
            ReleaseNotes(),
            url => SdlNative.SDL_OpenURL(url),
            ReleasesPage + "/tag/v" + version,
            PackFolders,
            DescribePack,
            PackGuide,
            given,
            chosen => Darklands.Audio.Packs.SoundFontLocator.Find(null, null, chosen, AppContext.BaseDirectory, _ => { }),
            () => ReportProblem(reports, settings, cli, settingsPath),
            new FilterPreviews(),
            Darklands.Presentation.PackLetters.NeedsFonts,
            LauncherMods.For(settingsPath));
        LauncherResult result;
        using (var surface = new SdlLauncherSurface(host))
        {
            result = new Launcher.Launcher().Run(context, surface);
            // Play: the game's window has its frame; otherwise the frameless window is hidden as it is (no title bar as it closes)
            if (result.Choice == LauncherChoice.Play)
            {
                surface.ToGame();
            }
            else
            {
                surface.Leave();
            }
        }
        // the game's window may be smaller than the launcher's
        host.MinimumSize(1, 1);
        Save(settingsPath, result);
        saved = result.Changes.Count > 0;
        return result.Choice == LauncherChoice.Play ? result.Settings : null;
    }

    /// <summary>
    /// "Report a problem": a report from the logs of the last sessions (the launcher's own is nearly empty, so three go in) and the
    /// saves; its folder and the issue form are opened. Returns the message for the launcher.
    /// </summary>
    private static string ReportProblem(Darklands.Platform.Reporting.ReportService reports, GameSettings settings, CommandLineOptions cli, string? settingsPath)
    {
        // the game folder and saves as the launcher's settings name them now
        reports.SettingsFile = settingsPath is not null && File.Exists(settingsPath) ? settingsPath : reports.SettingsFile;
        var named = cli.GameFolder ?? settings.GameFolder;
        if (GameFolderSearch.GameFolderIn(named, GameFiles.IsGameFolder) is { } game)
        {
            reports.GameFolder = game;
            reports.SavesFolders.Clear();
            reports.SavesFolders.AddRange(new[] { cli.SavesFolder ?? settings.SavesFolder, Darklands.Presentation.DarklandsGame.DefaultSaveDirectory(game), SaveLocation.UserFolder() }.OfType<string>());
        }
        var lines = ReportHost.Manual(reports, "launcher", null, logCount: 3);
        lines.ToList().ForEach(Console.WriteLine);
        return lines.Count > 0 && lines[0].StartsWith("Report saved", StringComparison.Ordinal)
            ? lines[0] + " The folder and the report form are open; attach the zip to the form. Nothing was sent."
            : string.Join(' ', lines);
    }

    /// <summary>
    /// The game folder the command line (else DARKLANDS_DIR) names, and the settings the launcher cannot change. A named folder
    /// that holds no game is not fixed: the player chooses another on the launcher (else the launcher could never start the game).
    /// </summary>
    internal static (string? Given, IReadOnlyDictionary<string, string> FixedKeys) GivenGameFolder(CommandLineOptions cli,
        Func<string, string?> environment, Func<string, bool> holdsGame)
    {
        var fixedKeys = new Dictionary<string, string>(cli.Overrides(environment), StringComparer.Ordinal);
        var given = !string.IsNullOrWhiteSpace(cli.GameFolder) ? cli.GameFolder
            : environment("DARKLANDS_DIR") is { } dir && !string.IsNullOrWhiteSpace(dir) ? dir : null;
        if (given is not null && !holdsGame(given))
        {
            fixedKeys.Remove("gameFolder");
        }
        return (given, fixedKeys);
    }

    private static void Save(string? settingsPath, LauncherResult result)
    {
        if (result.Changes.Count == 0)
        {
            return;
        }
        if (settingsPath is null)
        {
            Console.Error.WriteLine("Settings: no settings file could be written; the changes last until the program ends.");
            return;
        }
        if (!File.Exists(settingsPath) && !SettingsFile.TryWriteTemplate(settingsPath, out var written))
        {
            Console.Error.WriteLine("Settings: " + written);
            return;
        }
        var saved = SettingsFileEdits.TrySet(settingsPath, RelativePacks(result.Changes, Path.GetDirectoryName(Path.GetFullPath(settingsPath))!), out var message);
        (saved ? Console.Out : Console.Error).WriteLine("Settings: " + message);
    }

    /// <summary>
    /// The changes with each pack folder inside <paramref name="settingsFolder"/> written relative to it ("packs/languages/fr"; the
    /// folder itself: "."), as the settings file reads a relative path: the game's folder can then be moved or copied whole with its
    /// packs. A folder elsewhere (above it, another drive) stays whole, and so does a value that is not a folder's text.
    /// </summary>
    // Not in the original: the 1.2 launcher (the translator's path: an absolute path of a pack beside the program was stored).
    internal static IReadOnlyDictionary<string, System.Text.Json.Nodes.JsonNode?> RelativePacks(
        IReadOnlyDictionary<string, System.Text.Json.Nodes.JsonNode?> changes, string settingsFolder)
    {
        var result = new Dictionary<string, System.Text.Json.Nodes.JsonNode?>(changes, StringComparer.Ordinal);
        foreach (var key in PackSettingKeys.All)
        {
            if (result.GetValueOrDefault(key) is System.Text.Json.Nodes.JsonValue value && value.TryGetValue<string>(out var folder)
                && RelativeInside(settingsFolder, folder) is { } relative)
            {
                result[key] = relative;
            }
        }
        return result;
    }

    // `folder` relative to `settingsFolder` with forward slashes when it is inside it ("." for the folder itself); null when it is
    //   not a whole path, or lies elsewhere (its first part ".." exactly: a folder named "..old" inside is fine)
    private static string? RelativeInside(string settingsFolder, string folder)
    {
        if (folder.Length == 0 || !Path.IsPathRooted(folder))
        {
            return null;
        }
        var relative = Path.GetRelativePath(settingsFolder, folder);
        // another drive: GetRelativePath gives the folder back whole
        if (Path.IsPathRooted(relative))
        {
            return null;
        }
        var first = relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first == ".." ? null : relative.Replace('\\', '/');
    }

    /// <summary>The game folders of the usual places (the program's folder, GOG, Steam, installed programs ...), each once.</summary>
    private static IReadOnlyList<(string Folder, string Source)> FoundGameFolders() =>
        [.. GameFolderSearch.Candidates(AppContext.BaseDirectory)
            .Select(c => (Folder: GameFolderSearch.GameFolderIn(c.Folder, GameFiles.IsGameFolder), c.Source))
            .Where(c => c.Folder is not null)
            .Select(c => (c.Folder!, c.Source))
            .DistinctBy(c => Path.GetFullPath(c.Item1).TrimEnd('\\', '/'), StringComparer.OrdinalIgnoreCase)];

    private static RomStatus DescribeRoms(string? chosen)
    {
        var folder = SoundSelection.RomFolder(chosen);
        var mt32 = Mt32Roms.Find(folder, RolandModule.Mt32, out _) is not null;
        var cm32l = Mt32Roms.Find(folder, RolandModule.Cm32l, out _) is not null;
        return new RomStatus(folder, mt32, cm32l);
    }

    /// <summary>The guide for pack makers on the web (a copy is docs/PACKS.md beside the program).</summary>
    private const string PackGuide = Darklands.Platform.ProjectLinks.PackGuide;

    /// <summary>
    /// The packs of the packs folders (Darklands.Platform.PackLayout: their fonts, languages and audio subfolders, and loose packs):
    /// next to the program (the release's packs are there) and next to the game.
    /// </summary>
    internal static IReadOnlyList<string> PackFolders(string? gameFolder)
    {
        var roots = new List<string> { Path.Combine(AppContext.BaseDirectory, PackLayout.Packs) };
        if (gameFolder is not null)
        {
            roots.Add(Path.Combine(gameFolder, PackLayout.Packs));
            if (Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(gameFolder)) is { } above)
            {
                roots.Add(Path.Combine(above, PackLayout.Packs));
            }
        }
        return [.. roots.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(PackLayout.PacksIn).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>A folder as the game would read it: its pictures (an HD pack) and sounds (an audio pack, with audio.json's problems).</summary>
    internal static PackStatus DescribePack(string folder)
    {
        var pictures = Darklands.Rendering.HdPack.Load(folder);
        var sounds = Darklands.Audio.Packs.AudioPack.Load(folder);
        // a translation pack: read as the game reads it (its first Fluent error is the row's problem)
        var language = Darklands.Localization.LanguagePack.IsPack(folder) ? Darklands.Localization.LanguagePack.Load(folder, out _) : null;
        var problem = sounds.Problems.Concat(pictures.Problems).FirstOrDefault(p => p.Contains(".json", StringComparison.Ordinal) && language is null)
            ?? sounds.Problems.FirstOrDefault(p => !p.Contains("SoundFont", StringComparison.Ordinal) && language is null)
            ?? language?.Problems.Select(p => p.ToString()).FirstOrDefault();
        // a font pack (pack.json "fonts": true, no language): its font slots
        var fonts = Darklands.Localization.LanguagePack.IsFontPack(folder) && Directory.Exists(Path.Combine(folder, "fonts"))
            ? Directory.EnumerateFiles(Path.Combine(folder, "fonts"), "slot?.json").Count()
            : 0;
        return new PackStatus(pictures.Count, sounds.Count, problem, language is { FontsOnly: false } ? language.Files : 0, fonts,
            language is { FontsOnly: false, Name: { Length: > 0 } name } ? name : null);
    }

    /// <summary>The project's releases on GitHub (each version's page is /tag/v&lt;version&gt;).</summary>
    private const string ReleasesPage = Darklands.Platform.ProjectLinks.Releases;

    /// <summary>RELEASE_NOTES.md next to the program (the release's notes, copied there by the build), or nothing.</summary>
    private static string ReleaseNotes()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "RELEASE_NOTES.md");
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }
}
