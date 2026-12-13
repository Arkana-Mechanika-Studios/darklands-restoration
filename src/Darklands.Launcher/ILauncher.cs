using System.Text.Json.Nodes;
using Darklands.Platform;

namespace Darklands.Launcher;

/// <summary>
/// The settings screen shown before the game. A host gives it the settings and a few services, and a surface to draw on;
/// it returns what the player chose and the settings to save. It writes no file: the host saves the changes.
/// Any other launcher (another look, another toolkit) fits in by implementing this.
/// </summary>
public interface ILauncher
{
    LauncherResult Run(LauncherContext context, ILauncherSurface surface);
}

/// <summary>Why the launcher is shown.</summary>
public enum LauncherReason
{
    /// <summary>No settings file existed before this start.</summary>
    FirstRun,

    /// <summary>The game folder is not set or holds no Darklands.</summary>
    GameNotFound,

    /// <summary>The game could not start; <see cref="LauncherContext.Problem"/> says why.</summary>
    StartFailed,

    /// <summary>The player asked for it (--setup, Shift held).</summary>
    Asked,
}

/// <summary>What the launcher is given.</summary>
/// <param name="Settings">The settings file's values.</param>
/// <param name="FixedKeys">Settings-file keys the command line or the environment overrides, with what overrides them: shown, not editable.</param>
/// <param name="Version">The program's version.</param>
/// <param name="Reason">Why the launcher is shown.</param>
/// <param name="Problem">A message for the player (why the game could not start), or null.</param>
/// <param name="CheckGameFolder">A folder the player named → the game folder in it (it or its DARKLAND subfolder), or null.</param>
/// <param name="FoundGameFolders">The game folders found in the usual places, with where each was found.</param>
/// <param name="DescribeRoms">The Roland ROM folder of the settings (null: the default) → what is in the folder it stands for.</param>
/// <param name="SoundTest">Plays a few seconds of the game's music on request; null when the host cannot.</param>
/// <param name="ReleaseNotes">The release notes shipped with the program (Markdown; the first section is shown).</param>
/// <param name="OpenLink">Opens a web link in the player's browser.</param>
/// <param name="ReleaseNotesLink">The release notes of this version on the web, or null.</param>
/// <param name="FindPacks">The game folder chosen (or null) → the pack folders offered (the subfolders of a packs folder next to the
/// program or the game); null: none offered (a pack is still dropped or browsed for).</param>
/// <param name="DescribePack">A folder → what it holds as a picture or sound pack (null: the launcher only counts its files).</param>
/// <param name="PackGuide">The guide for pack makers (a link or a file), opened by "How to make a pack"; null: no link.</param>
/// <param name="FindSoundFont">The SoundFont file of the settings (null: none chosen) → the file that would play the audio pack's .mid
/// files (the file if it exists, else the first .sf2 of the default folder), or null when none is found; null: the launcher shows the file as it is.</param>
/// <param name="ReportProblem">Makes a problem report from the last sessions' logs and saves (a zip, its folder and the issue form opened) and
/// returns the message to show the player; null: the launcher offers none.</param>
/// <param name="GivenGameFolder">The game folder the command line or the environment names (it overrides the settings file's), or
/// null: the launcher shows it instead of the file's.</param>
/// <param name="NeedsFonts">A language pack's folder and the game folder → the language's name ("Russian") when the pack needs
/// letters the original fonts lack and has no font of its own (the launcher then turns the HD fonts on, saying why); null: never.</param>
/// <param name="Mods">The Mods tab's work on the disk (finding, checking and adding mods); null: the tab says mods are not offered.</param>
public sealed record LauncherContext(
    GameSettings Settings,
    IReadOnlyDictionary<string, string> FixedKeys,
    string Version,
    LauncherReason Reason,
    string? Problem,
    Func<string, string?> CheckGameFolder,
    Func<IReadOnlyList<(string Folder, string Source)>> FoundGameFolders,
    Func<string?, RomStatus> DescribeRoms,
    ISoundTest? SoundTest,
    string ReleaseNotes,
    Action<string> OpenLink,
    string? ReleaseNotesLink = null,
    Func<string?, IReadOnlyList<string>>? FindPacks = null,
    Func<string, PackStatus>? DescribePack = null,
    string? PackGuide = null,
    string? GivenGameFolder = null,
    Func<string?, string?>? FindSoundFont = null,
    Func<string>? ReportProblem = null,
    IFilterPreviews? Previews = null,
    Func<string, string?, string?>? NeedsFonts = null,
    ModsAccess? Mods = null);

/// <summary>
/// What the launcher's Mods tab asks of the host (docs/MODS.md "The launcher's Mods tab"): the mods in the mods folders, what the game
/// would do with them, a dropped zip copied in, the mods folder to open, and the old unpacked copies of zips.
/// </summary>
/// <param name="Find">The game folder chosen (or null) → the names of the mods in the mods folders (a folder's name, a zip's id), sorted.</param>
/// <param name="Check">The ticked mods in their order, the others, the game folder, and the language and font packs chosen (which win over
/// a mod's: one language and one set of fonts at a time) → one line each, the ticked ones first in their order, as the game's mod check
/// reads them (slow: the launcher asks on a thread of its own).</param>
/// <param name="Add">A dropped zip and the game folder → the mod's name when it was copied into a mods folder and can be played, and the
/// message for the player.</param>
/// <param name="Folder">The game folder → the mods folder a zip goes to (made when missing), or null when none can be written.</param>
/// <param name="OldCopies">The game folder and whether to remove them → how many unpacked copies no zip needs any more (removed, when
/// asked), and what could not be removed.</param>
// Not in the original: the launcher's Mods tab (release 1.3 step L2, loader question 5).
public sealed record ModsAccess(
    Func<string?, IReadOnlyList<string>> Find,
    Func<IReadOnlyList<string>, IReadOnlyList<string>, string?, (string? Language, string? Fonts), IReadOnlyList<ModLine>> Check,
    Func<string, string?, (string? Name, string Message)> Add,
    Func<string?, string?> Folder,
    Func<string?, bool, (int Count, string? Problem)> OldCopies);

/// <summary>One line of the Mods tab: a mod as the game would read it (<see cref="ModsAccess.Check"/>).</summary>
/// <param name="Name">The name the settings' "mods" list gives it (a folder's name, a zip's id or a folder's path).</param>
/// <param name="Title">The mod's own name (mod.json's "name"); the name when it cannot be read.</param>
/// <param name="Version">Its version; empty when it cannot be read.</param>
/// <param name="Gameplay">It changes how the game plays (cards, records ...), not only its look, sound or text.</param>
/// <param name="Ticked">It is in the settings' "mods" list.</param>
/// <param name="Played">Ticked, and the game would play it with the others ticked.</param>
/// <param name="Reason">Why it would not be played (the check's first problem); null when nothing stands in its way.</param>
/// <param name="Order">Its place among the mods played (0 the first: the game may play a mod after the ones it needs); -1 when not played.</param>
public sealed record ModLine(string Name, string Title, string Version, bool Gameplay, bool Ticked, bool Played, string? Reason, int Order = -1);

/// <summary>A picture filter's preview, ready to draw: <see cref="Width"/> x <see cref="Height"/> ARGB pixels.</summary>
/// <param name="FromGame">Made from the player's own game files (else from a pattern drawn in code).</param>
public sealed record FilterPreview(int Width, int Height, uint[] Argb, bool FromGame);

/// <summary>
/// The picture filters' previews (the launcher's Picture row): a piece of a game picture drawn through each filter as the game
/// window would show it, made away from the launcher's frames and kept. The launcher never waits on it: <see cref="Prepare"/>
/// only starts the work, <see cref="Get"/> only looks.
/// </summary>
public interface IFilterPreviews
{
    /// <summary>
    /// Have every filter's preview made at <paramref name="width"/> x <paramref name="height"/> from the game in
    /// <paramref name="gameFolder"/> (null or no game there: a pattern drawn in code), the CRT kinds curved when
    /// <paramref name="curvature"/> is set. Returns at once; asking again for what is made or being made does nothing.
    /// </summary>
    void Prepare(string? gameFolder, int width, int height, bool curvature);

    /// <summary>The preview of that filter for the last <see cref="Prepare"/>, or null while it is being made.</summary>
    FilterPreview? Get(PictureFilter filter);
}

/// <summary>A folder as a pack: how many pictures and sounds it replaces, and what could not be read (a broken manifest ...).</summary>
/// <param name="Translations">The Fluent (.ftl) files of a translation pack (a pack.json naming a "language"); 0 for other packs.</param>
/// <param name="Fonts">The font slots of a font pack (a pack.json saying "fonts": true, no language); 0 for other packs.</param>
/// <param name="Name">The name its pack.json gives it ("Français"), shown for it in the pack rows; null: none (its folder's name is shown).</param>
public sealed record PackStatus(int Pictures, int Sounds, string? Problem, int Translations = 0, int Fonts = 0, string? Name = null)
{
    /// <summary>What a folder holds by its files alone: PNG files (pictures), OGG, WAV and MIDI files (sounds), .ftl files of a translation pack.</summary>
    public static PackStatus Count(string folder)
    {
        try
        {
            var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Select(Path.GetExtension).ToList();
            return new PackStatus(
                files.Count(e => string.Equals(e, ".png", StringComparison.OrdinalIgnoreCase)),
                files.Count(e => string.Equals(e, ".ogg", StringComparison.OrdinalIgnoreCase) || string.Equals(e, ".wav", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(e, ".mid", StringComparison.OrdinalIgnoreCase) || string.Equals(e, ".midi", StringComparison.OrdinalIgnoreCase)),
                null,
                LanguageOf(folder) is { } language && Directory.Exists(Path.Combine(folder, "text", language))
                    ? Directory.EnumerateFiles(Path.Combine(folder, "text", language), "*.ftl", SearchOption.AllDirectories).Count()
                    : 0,
                LanguageOf(folder) is null && File.Exists(Path.Combine(folder, "pack.json")) && Directory.Exists(Path.Combine(folder, "fonts"))
                    ? Directory.EnumerateFiles(Path.Combine(folder, "fonts"), "slot?.json").Count()
                    : 0,
                ManifestText(folder, "name"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return new PackStatus(0, 0, e.Message);
        }
    }

    /// <summary>The language the folder's pack.json names (a translation pack's manifest; its files are under text/&lt;language&gt;), or null.</summary>
    private static string? LanguageOf(string folder) =>
        ManifestText(folder, "language") is { } tag && tag.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 ? tag : null;

    // a text field of the folder's pack.json (null: no manifest, no such field, an empty one, or a manifest that cannot be read)
    private static string? ManifestText(string folder, string field)
    {
        var manifest = Path.Combine(folder, "pack.json");
        if (!File.Exists(manifest))
        {
            return null;
        }
        try
        {
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifest),
                new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
            return json.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object && json.RootElement.TryGetProperty(field, out var value)
                && value.ValueKind == System.Text.Json.JsonValueKind.String && value.GetString() is { Length: > 0 } text ? text : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// The sound test: a little of the game's music on the chosen card. It may start in the background; whenever it starts
/// playing, fails or ends, the host wakes the launcher (an input from <see cref="ILauncherSurface.Wait"/>) to show it.
/// </summary>
public interface ISoundTest
{
    /// <summary>Starts the test (at once <see cref="Playing"/>, while it gets ready too).</summary>
    void Play(SoundTestRequest request);

    void Stop();

    /// <summary>Starting or playing.</summary>
    bool Playing { get; }

    /// <summary>What the test is doing ("Playing ..."), or why it could not play (then not <see cref="Playing"/>); null when stopped.</summary>
    string? Status { get; }
}

/// <summary>What the sound test should play on: the sound card choice ("config", "mt32" ...), the game folder (its drivers) and the ROM folder.</summary>
public sealed record SoundTestRequest(string Card, string GameFolder, string? RomFolder);

/// <summary>The Roland ROMs in a folder (one folder serves both modules: their files side by side, or MT32 and CM32L subfolders).</summary>
/// <param name="Folder">The folder looked in (the default one when none is set).</param>
/// <param name="Mt32">An MT-32's control and PCM ROMs are there.</param>
/// <param name="Cm32l">A CM-32L's control and PCM ROMs are there.</param>
public sealed record RomStatus(string Folder, bool Mt32, bool Cm32l)
{
    public bool Found => Mt32 || Cm32l;
}

public enum LauncherChoice
{
    /// <summary>Start the game with the settings.</summary>
    Play,

    /// <summary>Leave the program (after saving the changes, if any).</summary>
    Quit,
}

/// <summary>What the player chose, the settings to run with, and the settings-file keys that changed (dotted, with their new JSON values).</summary>
public sealed record LauncherResult(LauncherChoice Choice, GameSettings Settings, IReadOnlyDictionary<string, JsonNode?> Changes);

/// <summary>A window the launcher draws on and reads input from.</summary>
public interface ILauncherSurface
{
    /// <summary>The drawing area in pixels.</summary>
    (int Width, int Height) Size { get; }

    /// <summary>The screen's size, for the window sizes worth offering; null when unknown.</summary>
    (int Width, int Height)? DisplaySize { get; }

    /// <summary>Shows a finished frame: <paramref name="pixels"/> holds <see cref="Size"/> ARGB pixels, row by row.</summary>
    void Present(ReadOnlySpan<uint> pixels);

    /// <summary>Waits for input and returns what came (at least one item).</summary>
    IReadOnlyList<LauncherInput> Wait();

    /// <summary>Waits for input as <see cref="Wait()"/>, at most <paramref name="timeout"/>: then [<see cref="TimePassed"/>] (the pointer rested: a tooltip shows).</summary>
    IReadOnlyList<LauncherInput> Wait(TimeSpan timeout) => Wait();

    /// <summary>Starts or stops typed-text input (an on-screen keyboard or input method may show).</summary>
    void TextInput(bool on);

    /// <summary>The clipboard's text, or null.</summary>
    string? Clipboard();

    /// <summary>
    /// Asks the system for a folder (its own dialog), given its title and where it opens (a folder, or a file to show in its folder);
    /// null when not available. The function returns null when the player
    /// cancelled, and throws <see cref="NotSupportedException"/> (its message says why) when no dialog could be shown.
    /// </summary>
    Func<string, string, string?>? PickFolder { get; }

    /// <summary>Asks the system for a SoundFont file (its own dialog; title, where it opens, as <see cref="PickFolder"/>); null when not available. Cancelled: null; no dialog: <see cref="NotSupportedException"/>.</summary>
    Func<string, string, string?>? PickFile => null;

    /// <summary>
    /// The window has no frame of its own (no title bar): the launcher draws its close and minimise buttons at the top-right corner and
    /// says where its controls are (<see cref="Controls"/>), so that a drag elsewhere can move the window.
    /// </summary>
    bool Frameless => false;

    /// <summary>The window fills the screen (fullscreen, or a compositor such as gamescope that shows it so): no minimise button then.</summary>
    bool FillsScreen => false;

    /// <summary>Minimises the window (its minimise button).</summary>
    void Minimise()
    {
    }

    /// <summary>Where the controls were drawn, in surface pixels, after each frame (see <see cref="Frameless"/>).</summary>
    void Controls(IReadOnlyList<(int X, int Y, int Width, int Height)> areas)
    {
    }
}

/// <summary>An input event, in surface pixels.</summary>
public abstract record LauncherInput;

public sealed record PointerMoved(int X, int Y) : LauncherInput;

public sealed record PointerPressed(int X, int Y) : LauncherInput;

/// <summary>The button let go: a plate (Browse…, Play …) pressed and let go over itself acts then.</summary>
public sealed record PointerReleased(int X, int Y) : LauncherInput;

/// <param name="Alt">Alt held (Alt+Up / Alt+Down move a mod in the Mods tab).</param>
public sealed record KeyPressed(LauncherKey Key, bool Shift = false, bool Control = false, bool Alt = false) : LauncherInput;

public sealed record TextTyped(string Text) : LauncherInput;

public sealed record PathDropped(string Path) : LauncherInput;

/// <summary>The surface changed size; draw again at the new <see cref="ILauncherSurface.Size"/>.</summary>
public sealed record SurfaceResized : LauncherInput;

/// <summary>The window's close button.</summary>
public sealed record CloseRequested : LauncherInput;

/// <summary>Nothing came for the time <see cref="ILauncherSurface.Wait(TimeSpan)"/> was given.</summary>
public sealed record TimePassed : LauncherInput;

public enum LauncherKey
{
    Up,
    Down,
    Left,
    Right,
    Enter,
    Escape,
    Tab,
    Backspace,
    Delete,
    Home,
    End,
    Paste,
}
