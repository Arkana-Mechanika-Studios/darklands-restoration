using Darklands.Localization;
using Darklands.Simulation.Mods;

namespace Darklands.Presentation;

/// <summary>
/// The played mods' own translations of their card texts (docs/MODS.md "Translating a mod"): the Fluent files under each mod's
/// <c>text/&lt;language&gt;/</c> (every <c>*.ftl</c> there, in path order), read for the language pack in use. A language pack may
/// translate a mod's keys too, and wins where both do (the user's choice, 2026-12-11): a translator can correct a mod. Without a
/// language pack nothing is read and every mod card shows the text of its mod.json.
/// </summary>
/// <remarks>
/// Not in the original: the 1.3 mods' own texts. A mod's file answers only its own keys (<c>mod:&lt;its id&gt;/…</c>), so one mod
/// cannot change another's words or the game's.
/// </remarks>
public sealed class ModTranslations
{
    /// <summary>No mod translations.</summary>
    public static readonly ModTranslations None = new(new Dictionary<string, string>(), null);

    // the mods' folders by id; the localizers read per (mod, language) on first use
    private readonly IReadOnlyDictionary<string, string> _folders;
    private readonly Dictionary<(string Mod, string Language), FluentLocalizer?> _read = [];
    private readonly Action<string>? _log;

    /// <summary>The translations of the mods in <paramref name="folders"/> (by id), whose load problems go to <paramref name="log"/>.</summary>
    public ModTranslations(IReadOnlyDictionary<string, string> folders, Action<string>? log)
    {
        _folders = folders;
        _log = log;
    }

    /// <summary>The played mods' translations (ModSet.Played).</summary>
    public static ModTranslations Of(ModSet mods, Action<string>? log) =>
        new(mods.Played.GroupBy(m => m.Source.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last().Folder, StringComparer.Ordinal), log);

    /// <summary>
    /// The text of a mod key in <paramref name="pack"/>'s language: the pack's own when it translates the key, else the mod's file's;
    /// null when neither does (or the key is no mod's, or cannot be a Fluent id).
    /// </summary>
    public string? Get(LanguagePack pack, string key)
    {
        if (ModTextKeys.ModOf(key) is not { } mod || !IsFluentKey(key))
        {
            return null;
        }
        if (pack.Localizer.IsTranslated(key))
        {
            return pack.Localizer.Get(key);
        }
        return Localizer(mod, pack.Language) is { } own && own.IsTranslated(key) ? own.Get(key) : null;
    }

    /// <summary>The mod's own Fluent files for a language, read once (null: the mod has none).</summary>
    private FluentLocalizer? Localizer(string mod, string language)
    {
        if (_read.TryGetValue((mod, language), out var known))
        {
            return known;
        }
        FluentLocalizer? localizer = null;
        if (_folders.TryGetValue(mod, out var folder) && Path.Combine(folder, LanguagePack.TextFolder(language)) is var texts && Directory.Exists(texts))
        {
            localizer = new FluentLocalizer(language, OriginalTable.Empty, null, pseudoTransform: false);
            foreach (var file in Directory.EnumerateFiles(texts, "*.ftl", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                foreach (var problem in localizer.AddOverlayFile(file))
                {
                    _log?.Invoke($"mod {mod}: {problem}");
                }
            }
        }
        _read[(mod, language)] = localizer;
        return localizer;
    }

    /// <summary>Whether a key can be a Fluent id (a page id with a space cannot: that page is not translated).</summary>
    public static bool IsFluentKey(string key)
    {
        try
        {
            _ = KeyMangling.ToFluentId(key);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
