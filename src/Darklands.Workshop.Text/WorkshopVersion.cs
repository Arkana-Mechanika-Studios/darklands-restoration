using System.Reflection;

namespace Darklands.Workshop.Text;

/// <summary>
/// The Workshop's own version (docs/LOCALISATION.md, "The Workshop's version"), apart from the game's: one source, the build's
/// <c>WorkshopVersion</c> (Directory.Build.props), put into this assembly. Every pack the Workshop saves records it in its
/// <c>pack.json</c> (<see cref="ManifestField"/>), and so does every export; the game ignores it but says it in a problem report.
/// </summary>
// Not in the original: the 1.1 Workshop.
public static class WorkshopVersion
{
    /// <summary>The field of <c>pack.json</c> that names the Workshop that last wrote the pack.</summary>
    public const string ManifestField = "workshop";

    /// <summary>The version, as <c>1.1.0-beta.1</c> ("unknown" when the build did not say it).</summary>
    public static string Current { get; } =
        typeof(WorkshopVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "WorkshopVersion")?.Value is { Length: > 0 } v
            ? v
            : "unknown";

    /// <summary>A beta: the Workshop shows its Beta badge.</summary>
    public static bool IsBeta => Current.Contains("-beta", StringComparison.Ordinal);

    /// <summary>The name and version, as an export records it: "Walpurgis Workshop 1.3.0-beta.1".</summary>
    public static string Label => Darklands.Platform.ProgramNames.Workshop + " " + Current;

    /// <summary>
    /// The oldest game program the Workshop plays with (the build's <c>WorkshopNeedsGame</c>, 1.3.0): the Records page's "Try in the
    /// game" passes <c>--no-mods</c> or <c>--mod</c> and a scenario with fields (<c>battle</c>, <c>screen</c>, <c>items</c>,
    /// <c>saints</c>) that came with 1.3.0 (the Cards page's "Play this card", <c>--scenario</c>, came with 1.2.0; Play in game's
    /// <c>--language-pack</c>, <c>--saves</c> and <c>--start-at</c> with 1.1.0); an older game refuses an option it does not know and
    /// quits without a word. One version for all the Workshop's play, so that a translator is told once which game to have. Only
    /// the numbers are compared (<see cref="IsOlderGame"/>), so a 1.3.0 release candidate plays. The fallback is only for a build
    /// that did not say it (a test sees that the build does).
    /// </summary>
    public static string NeedsGame { get; } =
        typeof(WorkshopVersion).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "WorkshopNeedsGame")?.Value is { Length: > 0 } v
            ? v
            : "1.3.0";

    /// <summary>
    /// The game's version as its program says it ("1.0.0", "1.1.0-rc1", "1.1.0+abc"): older than <see cref="NeedsGame"/>?
    /// Only the numbers count (a 1.3.0 release candidate, "1.3.0-rc1", plays with a Workshop that needs 1.3.0); a version that cannot be read is not
    /// called older (the game is tried as it is).
    /// </summary>
    public static bool IsOlderGame(string? game) =>
        Numbers(game) is { } have && Numbers(NeedsGame) is { } need && have < need;

    /// <summary>
    /// What the Workshop says when the game beside it is older than it needs (<paramref name="game"/> as its program says it), in
    /// plain words: what is wrong, why (what came with <see cref="NeedsGame"/>), and what to do (which release to download).
    /// </summary>
    public static string OlderGameWords(string game) =>
        $"The game beside the Workshop is version {Clean(game)}, and this Workshop plays only with version {NeedsGame} or later: "
        + $"{Reason} came with {NeedsGame}, and an older game does not know the Workshop's ways of "
        + $"starting it, so it quits at once. Download {Darklands.Platform.ProgramNames.Name} {NeedsGame} (or a later release) from the project's "
        + "releases page and unzip it over the old one: your saved games and settings stay. Until then the editor, the Cards "
        + "page and the Records page work as usual; only playing waits.";

    /// <summary>
    /// What came with <see cref="NeedsGame"/> that an older game cannot do, as the words say it: trying a mod from the Records page
    /// (1.3.0). Change it with <c>WorkshopNeedsGame</c>.
    /// </summary>
    private const string Reason = "trying a mod in the game from the Records page";

    /// <summary>
    /// The status line when a play is not started for an older game (<paramref name="game"/>): short, with the same reason as
    /// <see cref="OlderGameWords"/>, which the dialog or the Start page says in full. Not "Play in game needs …": a pack's play
    /// alone would work with an older game; the Workshop asks for one version for all its play.
    /// </summary>
    public static string OlderGameLine(string game) =>
        $"Not started: this Workshop plays only with the game {NeedsGame} or later ({Reason} came with "
        + $"{NeedsGame}); the one beside the Workshop is {Clean(game)}.";

    /// <summary>"1.0.0" from "1.0.0-rc6+abc1234".</summary>
    public static string Clean(string? version) => (version ?? "").Split('+')[0].Trim();

    private static Version? Numbers(string? version) =>
        Version.TryParse(Clean(version).Split('-')[0], out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
}
