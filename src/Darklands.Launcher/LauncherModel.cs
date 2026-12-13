using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Platform;

namespace Darklands.Launcher;

/// <summary>The settings being edited on the launcher, what each shows, and what changed.</summary>
internal sealed partial class LauncherModel
{
    /// <summary>The game's own size; window sizes keep its shape.</summary>
    public const int BaseWidth = 720;
    public const int BaseHeight = 400;

    /// <summary>The sound choices offered, with their labels (the PC speaker is left out: it is silent here).</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> SoundCards =
    [
        ("config", "As in the game's setup"),
        ("adlib", "AdLib"),
        ("sb", "Sound Blaster"),
        ("sbpro2", "Sound Blaster Pro 2"),
        ("mt32", "Roland MT-32"),
        ("cm32l", "Roland CM-32L"),
        ("none", "No sound"),
    ];

    /// <summary>The picture filters offered (display.filter), with their labels, in the order ←/→ go through them.</summary>
    public static readonly IReadOnlyList<(string Value, string Label)> Filters =
        [.. Enum.GetValues<PictureFilter>().Select(f => (PictureFilters.Name(f), PictureFilters.Label(f)))];

    /// <summary>The label of the picture filter chosen.</summary>
    public string FilterLabel => Filters.FirstOrDefault(f => f.Value == Filter).Label ?? Filters[0].Label;

    /// <summary>The next (or, with -1, the previous) picture filter.</summary>
    public void StepFilter(int step)
    {
        var i = Math.Max(0, Filters.ToList().FindIndex(f => f.Value == Filter));
        Filter = Filters[((i + step) % Filters.Count + Filters.Count) % Filters.Count].Value;
    }

    /// <summary>How a mod's own card pictures are shown: "full" or "matched" (display.modPictures, <see cref="ModPictureModes"/>).</summary>
    public string ModPictures { get; set; } = ModPictureModes.Name(ModPictureMode.Full);

    /// <summary>The label of the way mod pictures are shown.</summary>
    public string ModPicturesLabel => ModPictureModes.Label(ModPictureModes.Parse(ModPictures) ?? ModPictureMode.Full);

    /// <summary>The other way of showing mod pictures (two ways: either step changes it).</summary>
    public void StepModPictures() =>
        ModPictures = ModPictureModes.Name(ModPictureModes.Parse(ModPictures) == ModPictureMode.Matched ? ModPictureMode.Full : ModPictureMode.Matched);

    /// <summary>The way of showing mod pictures as the settings file had it (a change is written).</summary>
    private readonly string _initialModPictures;

    private static readonly double[] WindowScaleFactors = [1, 1.5, 2, 2.5, 3, 4];

    private readonly LauncherContext _context;
    private readonly (string? GameFolder, (int W, int H) Window, bool Fullscreen, string Filter, string? HdPack, string SoundCard, string? Roms, string? AudioPack, string? SoundFont, bool Banner, bool Intro, string? LanguagePack, string? FontPack, bool ComfortInterface, string RulesPreset) _initial;
    // what each folder holds, and the languages' fonts: read once (WarmPacks reads them all as the launcher opens, on a thread of its
    //   own, so the first click on a pack row has nothing to read)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, PackStatus> _packs = new(StringComparer.Ordinal);

    /// <summary>The folder shown at the start without the player choosing it (given at the start or found), or null.</summary>
    private readonly string? _automatic;

    public LauncherModel(LauncherContext context, (int Width, int Height)? display)
    {
        _context = context;
        var s = context.Settings;
        Windows = WindowChoices(display, CurrentWindow(s));
        WindowIndex = Windows.IndexOf(CurrentWindow(s));
        Fullscreen = s.Fullscreen ?? false;
        Filter = PictureFilters.Name(PictureFilters.Parse(s.Filter) ?? PictureFilter.Sharp);
        ModPictures = ModPictureModes.Name(ModPictureModes.Parse(s.ModPictures) ?? ModPictureMode.Full);
        _initialModPictures = ModPictures;
        HdPack = string.IsNullOrWhiteSpace(s.HdPack) ? null : s.HdPack;
        SoundCard = SoundCards.Any(c => c.Value == s.SoundCard) ? s.SoundCard! : "config";
        Mt32Roms = string.IsNullOrWhiteSpace(s.Mt32Roms) ? null : s.Mt32Roms;
        AudioPack = string.IsNullOrWhiteSpace(s.AudioPack) ? null : s.AudioPack;
        SoundFont = string.IsNullOrWhiteSpace(s.SoundFont) ? null : s.SoundFont;
        LanguagePack = string.IsNullOrWhiteSpace(s.LanguagePack) ? null : s.LanguagePack;
        FontPack = string.IsNullOrWhiteSpace(s.FontPack) ? null : s.FontPack;
        Banner = s.Banner ?? true;
        Intro = s.Intro ?? true;
        ComfortInterface = (s.InterfaceMode ?? "comfort") == "comfort";
        // the settings file keeps only a known preset name (an unknown one is reported and dropped as the file is read); with none, the default
        RulesPreset = RulesPresetNames.Parse(s.RulesPreset) ?? RulesPresetNames.Default;
        Found = context.FoundGameFolders();
        var fileFolder = string.IsNullOrWhiteSpace(s.GameFolder) ? null : s.GameFolder;
        // the folder the command line (or DARKLANDS_DIR) gives is the one the game would start with: shown first
        var given = string.IsNullOrWhiteSpace(context.GivenGameFolder) ? null : context.GivenGameFolder;
        SetGameFolder(given ?? fileFolder, given is null ? null : "given at the start");
        if (GameFolder is null && Found.Count > 0)
        {
            SetGameFolder(Found[0].Folder, Found[0].Source);
        }
        _initial = (fileFolder, Windows[WindowIndex], Fullscreen, Filter, HdPack, SoundCard, Mt32Roms, AudioPack, SoundFont, Banner, Intro, LanguagePack, FontPack, ComfortInterface, RulesPreset);
        _automatic = GameFolder;
        // the Mods tab: the settings file's "mods", in its order (LauncherModel.Mods.cs)
        Mods = s.Mods?.Where(m => !string.IsNullOrWhiteSpace(m)).ToList() ?? [];
        _initialMods = [.. Mods];
        DevMode = s.DevMode ?? false;
        _initialDevMode = DevMode;
    }

    public IReadOnlyList<(string Folder, string Source)> Found { get; }

    /// <summary>The game folder as the player named it (or as it was found), null: none.</summary>
    public string? GameFolder { get; private set; }

    /// <summary>The folder with DARKLAND.EXE in <see cref="GameFolder"/>, null when it holds none.</summary>
    public string? GameFolderChecked { get; private set; }

    /// <summary>Where the game folder came from ("GOG's registration"), or null.</summary>
    public string? GameFolderSource { get; private set; }

    public List<(int Width, int Height)> Windows { get; }

    public int WindowIndex { get; set; }

    public bool Fullscreen { get; set; }

    /// <summary>The picture filter's settings-file name (one of <see cref="Filters"/>; display.filter).</summary>
    public string Filter { get; set; }

    public string? HdPack { get; set; }

    public string SoundCard { get; set; }

    /// <summary>The sound pack's folder (replacement music and battle effects); null: none.</summary>
    public string? AudioPack { get; set; }

    /// <summary>The SoundFont (.sf2 file) chosen for the audio pack's .mid files; null: the default (the first .sf2 in SOUNDFONT next to the program).</summary>
    public string? SoundFont { get; set; }

    /// <summary>The SoundFont that would play now (the one chosen if it exists, else the default folder's), null when none is found.</summary>
    public string? SoundFontFound => _context.FindSoundFont is { } find ? find(SoundFont) : SoundFont is { } chosen && File.Exists(chosen) ? chosen : null;

    /// <summary>The translation pack's folder (docs/LOCALISATION.md); null: none, the original English text.</summary>
    public string? LanguagePack { get; set; }

    /// <summary>The font pack's folder (the game's text in its fonts, high resolution); null: none, the game's fonts.</summary>
    public string? FontPack { get; set; }

    /// <summary>The picture pack's, the sound pack's or the translation pack's folder.</summary>
    public string? PackOf(PackKind kind) => kind switch
    {
        PackKind.Pictures => HdPack,
        PackKind.Sounds => AudioPack,
        PackKind.Fonts => FontPack,
        _ => LanguagePack,
    };

    public void SetPack(PackKind kind, string? folder)
    {
        if (kind == PackKind.Fonts)
        {
            // the player's own choice of fonts, even None: kept (the note warns about '?' when the language needs letters)
            _fontsAuto = false;
        }
        else if (kind == PackKind.Language && folder is not null && FontPack is null && NeedsFontsFor(folder) is not null && HdFonts is { } hd)
        {
            // a language whose letters the original fonts lack, and no font of its own: the HD fonts on, said in the note
            FontPack = hd;
            _fontsAuto = true;
        }
        switch (kind)
        {
            case PackKind.Pictures:
                HdPack = folder;
                break;
            case PackKind.Sounds:
                AudioPack = folder;
                break;
            case PackKind.Fonts:
                FontPack = folder;
                break;
            default:
                LanguagePack = folder;
                break;
        }
    }

    private bool _fontsAuto;

    private readonly System.Collections.Concurrent.ConcurrentDictionary<(string Pack, string? Game), string?> _needsFonts = new();

    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _ownFonts = new(StringComparer.Ordinal);

    /// <summary>
    /// Reads the packs offered (what each holds, and whether a language needs the HD fonts) on a thread of its own, so the pack rows'
    /// first clicks find them read: a language pack is parsed whole, which takes a moment for a large one. The results are the same
    /// as reading them on the first click; a row clicked meanwhile reads what it needs itself.
    /// </summary>
    public Task WarmPacks() => Task.Run(() =>
    {
        try
        {
            var game = GameFolderChecked;
            foreach (var folder in _context.FindPacks?.Invoke(game) ?? [])
            {
                if (Holds(folder, PackKind.Language))
                {
                    NeedsFontsFor(folder);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a folder that cannot be read: the click reads it again, and says so
        }
    });

    /// <summary>Whether the language pack in <paramref name="folder"/> brings fonts of its own (its fonts/ folder), which draw its text.</summary>
    public bool BringsOwnFonts(string folder) => _ownFonts.GetOrAdd(folder, f => Directory.Exists(Path.Combine(f, "fonts")));

    /// <summary>The language's name when the pack in <paramref name="folder"/> needs letters the original fonts lack (LauncherContext.NeedsFonts).</summary>
    public string? NeedsFontsFor(string? folder)
    {
        if (folder is null || _context.NeedsFonts is not { } needs)
        {
            return null;
        }
        return _needsFonts.GetOrAdd((folder, GameFolderChecked), key => needs(key.Pack, key.Game));
    }

    /// <summary>The HD fonts among the font packs offered (packs/fonts/hd-fonts), else the first font pack; null: none.</summary>
    public string? HdFonts
    {
        get
        {
            var fonts = PackChoices(PackKind.Fonts).OfType<string>().ToList();
            return fonts.FirstOrDefault(f => string.Equals(Path.GetFileName(Path.TrimEndingDirectorySeparator(f)), "hd-fonts", StringComparison.OrdinalIgnoreCase))
                ?? fonts.FirstOrDefault();
        }
    }

    /// <summary>
    /// The line about the fonts for the language pack chosen: why the HD fonts were turned on, or a warning when the language needs
    /// letters the original fonts lack and Fonts is None (they show as '?'); null when there is nothing to say.
    /// </summary>
    public (string Text, bool Warning)? FontsNote => NeedsFontsFor(LanguagePack) is not { } language
        ? LanguagePack is { } own && FontPack is null && Holds(own, PackKind.Language) && BringsOwnFonts(own)
            ? ($"{LanguagePackLabel(own)} brings its own fonts; they draw its text.", false)
            : null
        : FontPack is null
        ? ($"{language} needs letters the original fonts don't have: with Fonts on None they show as '?'. Choose HD fonts.", true)
        : _fontsAuto
        ? ($"{language} needs letters the original fonts don't have: HD fonts are on.", false)
        : null;

    /// <summary>What a folder holds as a pack (looked at once per folder: it reads the disk).</summary>
    public PackStatus Pack(string folder)
    {
        return _packs.GetOrAdd(folder, f => Directory.Exists(f)
            ? (_context.DescribePack ?? PackStatus.Count)(f)
            : new PackStatus(0, 0, "The folder does not exist."));
    }

    /// <summary>Whether a folder holds a pack of that kind.</summary>
    public bool Holds(string folder, PackKind kind) => kind switch
    {
        PackKind.Pictures => Pack(folder).Pictures > 0,
        PackKind.Sounds => Pack(folder).Sounds > 0,
        PackKind.Fonts => Pack(folder).Fonts > 0,
        _ => Pack(folder).Translations > 0,
    };

    /// <summary>None, then the packs of that kind found in the packs folders, then the one chosen when it is elsewhere.</summary>
    public IReadOnlyList<string?> PackChoices(PackKind kind)
    {
        var found = _context.FindPacks?.Invoke(GameFolderChecked) ?? [];
        var choices = new List<string?> { null };
        choices.AddRange(found.Where(f => Holds(f, kind)));
        if (PackOf(kind) is { } chosen && !choices.Contains(chosen))
        {
            choices.Add(chosen);
        }
        return choices;
    }

    /// <summary>The next (or previous) pack choice.</summary>
    public void CyclePack(PackKind kind, int step)
    {
        var choices = PackChoices(kind);
        var i = Math.Max(0, choices.ToList().IndexOf(PackOf(kind)));
        SetPack(kind, choices[(i + step + choices.Count) % choices.Count]);
    }

    /// <summary>A pack folder's name as shown ("None" for none).</summary>
    public static string PackLabel(string? folder) => folder is null ? "None" : Path.GetFileName(Path.TrimEndingDirectorySeparator(folder));

    /// <summary>
    /// A translation pack as the launcher names it: the name its pack.json gives it ("Français"), when the launcher's font can draw
    /// it, else its folder's name (a Chinese name would be drawn as boxes: the folder's, its language tag as the Workshop makes it).
    /// </summary>
    // Not in the original: the 1.2 launcher (the translator's path: the folder's name was shown, not the pack's).
    public string LanguagePackLabel(string folder) =>
        Pack(folder).Name is { } name && OnOneLine(name) is { Length: > 0 } shown && Drawable(shown) ? shown : PackLabel(folder);

    /// <summary>The most letters of a pack's name the row shows: a longer one is cut, with "…", so the row's arrows stay in place.</summary>
    public const int MostNameLetters = 24;

    /// <summary>
    /// A pack's name as one line of the row: its line breaks, tabs and runs of spaces one space each, and cut at
    /// <see cref="MostNameLetters"/> with "…" (a pack.json is written by hand; the row never breaks or runs over).
    /// </summary>
    public static string OnOneLine(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var letters = new System.Globalization.StringInfo(words);
        return letters.LengthInTextElements <= MostNameLetters ? words : letters.SubstringByTextElements(0, MostNameLetters - 1).TrimEnd() + "…";
    }

    // whether the launcher's text font has every letter of the text
    private static bool Drawable(string text) =>
        text.EnumerateRunes().All(r => System.Text.Rune.IsWhiteSpace(r) || Drawing.Assets.Text.Has(r.Value));

    /// <summary>The Roland (MT-32 / CM-32L) ROM folder chosen; null: the default (MT32_ROMS next to the program).</summary>
    public string? Mt32Roms
    {
        get => _mt32Roms;
        set
        {
            _mt32Roms = value;
            _roms = null;
        }
    }

    private string? _mt32Roms;
    private RomStatus? _roms;

    public bool Banner { get; set; }

    public bool Intro { get; set; }

    /// <summary>
    /// The Interface switch (interface.mode): true Comfort (the comfort features, the mouse wheel and the card menu keys among them),
    /// false Classic (the original interface).
    /// </summary>
    public bool ComfortInterface { get; set; }

    /// <summary>
    /// The rules preset of new games (rules.preset): "original", "fixed" (the default) or "restored", one of
    /// <see cref="RulesPresetNames.Offered"/>.
    /// </summary>
    public string RulesPreset { get; set; }

    /// <summary>Moves <see cref="RulesPreset"/> by <paramref name="step"/> through the offered presets, going round at either end.</summary>
    public void CycleRulesPreset(int step) => RulesPreset = RulesPresetNames.Next(RulesPreset, step);

    public bool CanPlay => GameFolderChecked is not null;

    /// <summary>What the ROM folder holds; looked at once for each folder (it reads the disk).</summary>
    public RomStatus Roms => _roms ??= _context.DescribeRoms(Mt32Roms);

    public bool IsFixed(string key, out string by) => _context.FixedKeys.TryGetValue(key, out by!);

    public void SetGameFolder(string? folder, string? source = null)
    {
        GameFolder = folder;
        GameFolderChecked = folder is null ? null : _context.CheckGameFolder(folder);
        GameFolderSource = GameFolderChecked is null ? null : source;
    }

    /// <summary>The next (or previous) of the folders found, after the current one.</summary>
    public void CycleFoundFolder(int step)
    {
        if (Found.Count == 0)
        {
            return;
        }
        var i = Found.ToList().FindIndex(f => f.Folder == GameFolder);
        i = i < 0 ? 0 : (i + step + Found.Count) % Found.Count;
        SetGameFolder(Found[i].Folder, Found[i].Source);
    }

    public void CycleSoundCard(int step)
    {
        var i = SoundCards.ToList().FindIndex(c => c.Value == SoundCard);
        SoundCard = SoundCards[(i + step + SoundCards.Count) % SoundCards.Count].Value;
    }

    public void CycleWindow(int step) => WindowIndex = (WindowIndex + step + Windows.Count) % Windows.Count;

    public static string SizeLabel((int Width, int Height) size) => $"{size.Width} × {size.Height}";

    public string SoundCardLabel => SoundCards.First(c => c.Value == SoundCard).Label;

    /// <summary>The settings-file keys that changed, with their new values.</summary>
    /// <param name="playing">The player pressed Play: a folder they did not choose themselves (given at the start or found) is
    /// written only then; else (the launcher closed) it is left to the next start.</param>
    public IReadOnlyDictionary<string, JsonNode?> Changes(bool playing = true)
    {
        var changes = new Dictionary<string, JsonNode?>(StringComparer.Ordinal);
        // a folder fixed by the command line goes into the file only when the file names none (the next start then finds it)
        if (GameFolder != _initial.GameFolder && GameFolderChecked is not null && (_initial.GameFolder is null || !IsFixed("gameFolder", out _))
            && (playing || GameFolder != _automatic))
        {
            changes["gameFolder"] = GameFolder!.Replace('\\', '/');
        }
        var window = Windows[WindowIndex];
        if (window != _initial.Window)
        {
            if (window.Width % BaseWidth == 0 && window.Height == window.Width / BaseWidth * BaseHeight)
            {
                changes["display.scale"] = window.Width / BaseWidth;
                changes["display.resolution"] = "";
            }
            else
            {
                changes["display.resolution"] = $"{window.Width}x{window.Height}";
            }
        }
        if (Fullscreen != _initial.Fullscreen)
        {
            changes["display.fullscreen"] = Fullscreen;
        }
        if (Filter != _initial.Filter)
        {
            changes["display.filter"] = Filter;
        }
        if (ModPictures != _initialModPictures)
        {
            changes["display.modPictures"] = ModPictures;
        }
        if (HdPack != _initial.HdPack)
        {
            changes[PackSettingKeys.HdPack] = HdPack?.Replace('\\', '/') ?? "";
        }
        if (SoundCard != _initial.SoundCard)
        {
            changes["sound.card"] = SoundCard;
        }
        if (Mt32Roms != _initial.Roms)
        {
            changes["sound.mt32Roms"] = Mt32Roms?.Replace('\\', '/') ?? "";
        }
        if (AudioPack != _initial.AudioPack)
        {
            changes[PackSettingKeys.AudioPack] = AudioPack?.Replace('\\', '/') ?? "";
        }
        if (LanguagePack != _initial.LanguagePack)
        {
            changes[PackSettingKeys.LanguagePack] = LanguagePack?.Replace('\\', '/') ?? "";
        }
        if (FontPack != _initial.FontPack)
        {
            changes[PackSettingKeys.FontPack] = FontPack?.Replace('\\', '/') ?? "";
        }
        if (SoundFont != _initial.SoundFont)
        {
            changes["sound.soundFont"] = SoundFont?.Replace('\\', '/') ?? "";
        }
        if (Banner != _initial.Banner)
        {
            changes["startup.banner"] = Banner;
        }
        if (Intro != _initial.Intro)
        {
            changes["startup.intro"] = Intro;
        }
        if (ComfortInterface != _initial.ComfortInterface)
        {
            changes["interface.mode"] = ComfortInterface ? "comfort" : "classic";
        }
        if (RulesPreset != _initial.RulesPreset)
        {
            changes["rules.preset"] = RulesPreset;
        }
        if (!Mods.SequenceEqual(_initialMods, StringComparer.Ordinal))
        {
            changes["mods"] = new JsonArray([.. Mods.Select(m => (JsonNode?)JsonValue.Create(m.Replace('\\', '/')))]);
        }
        if (DevMode != _initialDevMode)
        {
            changes["dev.mode"] = DevMode;
        }
        return changes;
    }

    /// <summary>The settings to run with: the file's, with the changes.</summary>
    public GameSettings Settings()
    {
        // every key of the file (cleanDrawing, mods, crtCurvature, console ...), the launcher's rows over it
        var s = _context.Settings.Copy();
        var window = Windows[WindowIndex];
        var exact = window.Width % BaseWidth == 0 && window.Height == window.Width / BaseWidth * BaseHeight;
        s.GameFolder = GameFolderChecked is not null ? GameFolder : s.GameFolder;
        s.Scale = exact ? window.Width / BaseWidth : null;
        s.Resolution = exact ? null : $"{window.Width}x{window.Height}";
        s.Fullscreen = Fullscreen;
        s.Filter = Filter;
        s.ModPictures = ModPictures;
        s.HdPack = HdPack;
        s.SoundCard = SoundCard;
        s.Mt32Roms = Mt32Roms;
        s.AudioPack = AudioPack;
        s.SoundFont = SoundFont;
        s.LanguagePack = LanguagePack;
        s.FontPack = FontPack;
        s.Banner = Banner;
        s.Intro = Intro;
        s.InterfaceMode = ComfortInterface ? "comfort" : "classic";
        s.RulesPreset = RulesPreset;
        s.Mods = [.. Mods];
        s.DevMode = DevMode;
        return s;
    }

    private static (int Width, int Height) CurrentWindow(GameSettings s)
    {
        if (!string.IsNullOrWhiteSpace(s.Resolution))
        {
            var parts = s.Resolution.Split('x', 'X');
            if (parts.Length == 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var w)
                && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var h) && w > 0 && h > 0)
            {
                return (w, h);
            }
        }
        var scale = s.Scale ?? 1;
        return (BaseWidth * scale, BaseHeight * scale);
    }

    /// <summary>The sizes that fit the screen (all of them when its size is unknown), and the current one.</summary>
    private static List<(int Width, int Height)> WindowChoices((int Width, int Height)? display, (int Width, int Height) current)
    {
        var sizes = WindowScaleFactors
            .Select(f => ((int)(BaseWidth * f), (int)(BaseHeight * f)))
            .Where(size => display is not { } d || (size.Item1 <= d.Width && size.Item2 <= d.Height))
            .ToList();
        if (sizes.Count == 0)
        {
            sizes.Add((BaseWidth, BaseHeight));
        }
        if (!sizes.Contains(current))
        {
            sizes.Add(current);
            sizes.Sort((a, b) => a.Item1.CompareTo(b.Item1));
        }
        return sizes;
    }
}

/// <summary>The two kinds of pack the launcher sets: pictures (display.hdPack) and sounds (sound.audioPack).</summary>
internal enum PackKind
{
    Pictures,
    Sounds,

    /// <summary>A translation pack (pack.json with a "language", Fluent files).</summary>
    Language,

    /// <summary>A font pack (pack.json with "fonts": true, its fonts in fonts/): the game's text in high resolution.</summary>
    Fonts,
}
