namespace Darklands.Platform;

/// <summary>
/// The settings file's keys of the pack folders (darklands.settings.json, as SettingsFileEdits writes them: section.key): the HD
/// pack, the audio pack, the language pack and the font pack. A relative folder in them is read relative to the file's folder.
/// </summary>
// Not in the original: the 1.2 launcher (one place for the keys the launcher writes and stores relative to the settings file).
public static class PackSettingKeys
{
    public const string HdPack = "display.hdPack";

    public const string AudioPack = "sound.audioPack";

    public const string LanguagePack = "text.languagePack";

    public const string FontPack = "text.fontPack";

    /// <summary>Every pack folder's key.</summary>
    public static IReadOnlyList<string> All { get; } = [HdPack, AudioPack, LanguagePack, FontPack];
}
