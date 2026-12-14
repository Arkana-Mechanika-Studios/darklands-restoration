using System.Globalization;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The text keys of a mod's cards (docs/modding/SPEC-DRAFT.md §7.2): every page with text and every option line gets one, derived
/// from the mod's id, the card's number and the page's id, so a translation follows the pages when they are moved about. A
/// translation's Fluent file writes them as ids: <c>mod:wayside-shrine/card-366-shrine</c> is
/// <c>mod-wayside-shrine-card-366-shrine</c>, its second option <c>mod-wayside-shrine-card-366-shrine-option-2</c>.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' own texts. The text written in mod.json stays the source; a key only names it.</remarks>
public static class ModTextKeys
{
    /// <summary>What every mod text key starts with.</summary>
    public const string Prefix = "mod:";

    /// <summary>The key of a page's text.</summary>
    public static string Page(string mod, int card, string page) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/card-{card}-{page}");

    /// <summary>The key of a page's option line <paramref name="option"/> (from 1).</summary>
    public static string Option(string mod, int card, string page, int option) =>
        string.Create(CultureInfo.InvariantCulture, $"{Page(mod, card, page)}-option-{option}");

    /// <summary>The key of a quest's title (release 1.3 V6): <c>mod:wayside-shrine/quest-pilgrimage-title</c>.</summary>
    public static string QuestTitle(string mod, string quest) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/quest-{quest}-title");

    /// <summary>The key of a quest's journal entry: <c>mod:wayside-shrine/quest-pilgrimage-journal-asked</c>.</summary>
    public static string QuestEntry(string mod, string quest, string entry) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/quest-{quest}-journal-{entry}");

    /// <summary>
    /// The key of an attached line (release 1.3 V8): <c>mod:wayside-shrine/attach-cityGate-366</c>, the second line of the mod at the
    /// same way in to the same card <c>...-366-2</c>; its hint's is the key with <c>-hint</c>.
    /// </summary>
    public static string Attachment(string mod, string at, int card, int nth) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{mod}/attach-{at}-{card}{(nth > 1 ? $"-{nth}" : "")}");

    /// <summary>The mod a key belongs to (<c>wayside-shrine</c> of <c>mod:wayside-shrine/card-366-shrine</c>), or null for a game key.</summary>
    public static string? ModOf(string key) =>
        key.StartsWith(Prefix, StringComparison.Ordinal) && key.IndexOf('/', Prefix.Length) is var slash and > 0 ? key[Prefix.Length..slash] : null;

    /// <summary>
    /// Whether a key can be written in a Fluent file: letters, digits, <c>-</c> and <c>_</c> in the mod's id and the page's id (the
    /// characters a Fluent id may hold; a page id with a space or another sign cannot be translated). Upper-case letters are folded
    /// to lower case in the Fluent id, so two page ids that differ only by case share one.
    /// </summary>
    public static bool CanBeTranslated(string mod, string page) => Plain(mod) && Plain(page) && mod.Length > 0 && char.IsAsciiLetter(mod[0]);

    private static bool Plain(string word) => word.Length > 0 && word.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');
}
