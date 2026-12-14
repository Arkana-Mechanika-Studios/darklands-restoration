using Darklands.Core;
using Darklands.Core.World;
using static Darklands.Persistence.RecordBytes;

namespace Darklands.Persistence;

/// <summary>What the load screen shows of a saved game: the start of its header.</summary>
/// <param name="FileName">The file's name in the folder ("DKSAVE3.SAV").</param>
/// <param name="Place">The place name (0x15 bytes).</param>
/// <param name="Comment">The comment (0x4F bytes).</param>
public sealed record SaveSummary(string FileName, string Place, string Comment, int Year, int Month, int Day, int Hour);

/// <summary>
/// The SAVES folder: the saved games (*.sav) with their battle files (*.bsv) and the companion files of modded games, the next free name,
/// deleting one.
/// </summary>
// orig: the folder as the save dialog (R037+0x2ACE: the first free saves\dksaveN.sav), the load screen's list
// (R037+0x8896, count R037+0x9C10) and its delete (R037+0x9B76) use it,
// matched; tests: SaveFolderTests
public sealed class SaveFolder(string path)
{
    public string Path { get; } = path;

    /// <summary>
    /// The mods of the game being played (null: none, Classic). With mods, or for a game played with mods before
    /// (<see cref="ModdedSaves.ModsUsed"/>), every save gets a companion file (<see cref="ModdedSaves"/>); the .SAV stays in the original format.
    /// </summary>
    public SaveMods? Mods { get; init; }

    /// <summary>
    /// Whether a saved game records its rules: the player's game (a game not played with Original's flags keeps them in its .SAV's
    /// header, <see cref="RulesRecord"/>). Off for the testers' faithful game, which records nothing.
    /// </summary>
    public bool RecordRules { get; set; }

    /// <summary>
    /// A host's notice (null: none): called with the file name and true just before a saved game is read, and with the name and false
    /// after one is written. It reads and writes nothing of the game; a report helper copies the files with it (docs/REPORTING.md).
    /// </summary>
    // Host feature, not part of the original: the game's files and behaviour are unchanged.
    public Action<string, bool>? Used { get; init; }

    /// <summary>The saved games, as _dos_findfirst("saves\\*.sav") / _dos_findnext list them.</summary>
    // DIVERGENCE: DOS lists the files in directory order (the order they were made in, holes reused); here they are in name order.
    // C: *.sav in DOS matches 8.3 names with the extension SAV; longer extensions ("DKSAVE0.SAV.bak") are not listed.
    public IReadOnlyList<string> Names() =>
        Directory.Exists(Path)
            ? Directory.EnumerateFiles(Path)
                .Select(f => System.IO.Path.GetFileName(f))
                .Where(n => string.Equals(System.IO.Path.GetExtension(n), ".sav", StringComparison.OrdinalIgnoreCase))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList()
            : [];

    /// <summary>How many saved games there are.</summary>
    // orig: R037+0x9C10 (1C7D:1A60) matched
    public int Count() => Names().Count;

    /// <summary>The header fields the list shows.</summary>
    // orig: the _dos_read sequence of R037+0x8896: name 0x15, desc 0x4F, seed, a word, year, month, day, hour
    public SaveSummary Summary(string fileName)
    {
        using var file = File.OpenRead(FindIgnoringCase(fileName) ?? throw new FileNotFoundException(fileName));
        var h = new byte[0x70];
        file.ReadAtLeast(h, h.Length, throwOnEndOfStream: false);
        return new SaveSummary(fileName, Text(h, 0, 0x15), Text(h, 0x15, 0x4F), Word(h, 0x68), Word(h, 0x6A), Word(h, 0x6C), Word(h, 0x6E));
    }

    /// <summary>
    /// When the saved game was written, by this computer's clock: its file's time (the record holds only the game's own date). Null
    /// when the file cannot be read. For the comfort list of the load screen (the Interface switch); the game never reads it.
    /// </summary>
    public DateTime? SavedAt(string fileName)
    {
        try
        {
            return FindIgnoringCase(fileName) is { } path ? File.GetLastWriteTime(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether the saved game belongs to a modded game: its companion file is there and is its own (<see cref="ModdedSaves.IsCompanionOf"/>).
    /// False for a plain saved game, and for a companion file left from an earlier save of that name.
    /// </summary>
    // New code (no original): the load screen's mod mark (LoadGameScreen, only in the presets that draw clean).
    public bool IsModded(string fileName)
    {
        if (FindIgnoringCase(ModdedSaves.CompanionOf(fileName)) is not { } companion || FindIgnoringCase(fileName) is not { } sav)
        {
            return false;
        }
        try
        {
            return ModdedSaves.IsCompanionOf(File.ReadAllText(companion), File.ReadAllBytes(sav));
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>The name the next save takes: dksaveN.sav for the first N without a file.</summary>
    // orig: `do { strcpy(pathh, "saves\\dksave"); itoa(kh++, numk, 10); strcat(pathh, numk); strcat(pathh, ".sav"); } while (!_dos_findfirst(pathh, 0, &ffc));`
    // C: the name kept in DS:A680 is lower case ("dksave3.sav"); DOS stores it upper case.
    public string NextName()
    {
        for (var n = 0; ; n++)
        {
            var name = $"dksave{n}.sav";
            if (FindIgnoringCase(name) is null)
            {
                return name;
            }
        }
    }

    /// <summary>
    /// Whether the saved game is cut short: its file ends inside what its own counts say it holds (<see cref="SaveFile.RunsPastTheEnd"/>), or its
    /// battle file is there but cannot be read whole (<see cref="BattleSaveFile.IsReadable"/>: the original's restore reads it whatever the
    /// game was saved in, and ends the program on a short or corrupt one; a missing battle file is fine).
    /// </summary>
    public bool IsDamaged(string fileName) =>
        FindIgnoringCase(fileName) is { } file && (SaveFile.RunsPastTheEnd(File.ReadAllBytes(file))
            || FindIgnoringCase(BattleFileOf(fileName)) is { } battle && !BattleSaveFile.IsReadable(File.ReadAllBytes(battle)));

    /// <summary>What the saved game holds that no game has (<see cref="SaveFile.ImpossibleValue"/>), or null; null for a missing file.</summary>
    public string? ImpossibleValue(string fileName, int places) =>
        FindIgnoringCase(fileName) is { } file ? SaveFile.ImpossibleValue(File.ReadAllBytes(file), places) : null;

    /// <summary>Reads a saved game and its battle file.</summary>
    public LoadedGame Load(string fileName, IGameData data, GameState? running = null)
    {
        Used?.Invoke(fileName, true);
        var sav = File.ReadAllBytes(FindIgnoringCase(fileName) ?? throw new FileNotFoundException(fileName));
        var bsv = FindIgnoringCase(BattleFileOf(fileName)) is { } battle ? File.ReadAllBytes(battle) : [];
        var loaded = OriginalSaves.Read(sav, bsv, fileName, data, running);
        // DIVERGENCE: no original: with mods that add saints, the .SAV's bits past saint 135 (the original's overflow marks) are set aside
        //   so they do not read as the mods' saints, and written back into the file by the next save (release 1.3 R5b; NewSaintSaves)
        if (Mods?.NewSaints is { Count: > 0 })
        {
            NewSaintSaves.SetAside(loaded.State);
        }
        // a game saved with mods: its companion file marks it and gives the mods' card numbers back (ModdedSaves)
        if (FindIgnoringCase(ModdedSaves.CompanionOf(fileName)) is { } companion)
        {
            string text;
            try
            {
                text = File.ReadAllText(companion);
            }
            catch (IOException e)
            {
                return loaded with { Mods = new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game") };
            }
            return loaded with { Mods = ModdedSaves.Apply(text, sav, loaded.State, Mods) };
        }
        // a game saved without mods, loaded with a mod that changes places: it keeps its own places (release 1.3 R6)
        if (ModdedSaves.PlacesLater(Mods, []) is { Count: > 0 } placesLater)
        {
            return loaded with { Mods = new ModdedLoad([], null, [.. placesLater.Select(ModdedSaves.PlacesLaterNote)]) { PlacesLater = placesLater } };
        }
        return loaded;
    }

    /// <summary>Saves the game under the next free name and returns that name.</summary>
    // C: the battle-state save R003+0x00DC creates (truncates) the .bsv of the same name every time (saves\<name>.bsv, the name less ".sav").
    /// <param name="inBattle">The battle running when the game is saved inside one (its combatants are the party's records).</param>
    public string Save(GameState state, string comment, bool music, bool soundEffects, Core.Battles.Battle? inBattle = null)
    {
        Directory.CreateDirectory(Path);
        var name = NextName();
        var sav = WriteFiles(Path, name, state, comment, music, soundEffects, inBattle);
        OriginalSaves.Saved(state, name, sav);
        Used?.Invoke(name, false);
        return name;
    }

    /// <summary>The subfolder of the saves folder that holds the copies kept before a game's rules were changed (<see cref="SaveCopy"/>).</summary>
    public const string CopiesFolder = "rules-copies";

    /// <summary>
    /// Keeps a copy of the game as it is, before its rules are changed (docs/ORIGINAL-VS-FIXED.md): the same files a save writes (.SAV,
    /// .BSV and, for a game with mods, the companion file), in <see cref="CopiesFolder"/> under the saves folder, named
    /// <c>&lt;slot&gt;-&lt;date&gt;-&lt;time&gt;.SAV</c> (the slot the game was loaded from or last saved to, else "new-game"). An existing copy is never overwritten:
    /// a name already taken gets a number. The game's own save slots are untouched and the game is not marked as saved.
    /// </summary>
    /// <returns>The copy's file name inside <see cref="CopiesFolder"/>.</returns>
    // New code (no original). The subfolder is never listed: the game's list reads only the .sav files of the saves folder itself (Names), as
    // the original's _dos_findfirst("saves\*.sav") does, which finds no folder.
    public string SaveCopy(GameState state, string comment, bool music, bool soundEffects, DateTime now)
    {
        var folder = System.IO.Path.Combine(Path, CopiesFolder);
        Directory.CreateDirectory(folder);
        var slot = OriginalSaves.FileNameOf(state) is { } file ? System.IO.Path.GetFileNameWithoutExtension(file).ToLowerInvariant() : "new-game";
        var stem = $"{slot}-{now:yyyyMMdd-HHmmss}";
        var name = stem + ".sav";
        for (var n = 2; FindIgnoringCase(folder, name) is not null; n++)
        {
            name = $"{stem}-{n}.sav";
        }
        WriteFiles(folder, name, state, comment, music, soundEffects, inBattle: null);
        return name.ToUpperInvariant();
    }

    // the .SAV, its battle file and (a game with mods) its companion file, under <paramref name="folder"/>; the .SAV's bytes
    private byte[] WriteFiles(string folder, string name, GameState state, string comment, bool music, bool soundEffects, Core.Battles.Battle? inBattle)
    {
        var cards = ModdedSaves.CardsOf(state);
        var rules = RecordRules && RulesRecord.Records(state.Behaviour) ? state.Behaviour : null;
        // DIVERGENCE: no original: a mod's new item is written as its stand-in, in the battle file's loot and in the .SAV (release 1.3
        //   R5); the companion file lists where. Without new items the files are written exactly as before.
        var newItems = Mods?.NewItems ?? [];
        var stoodIn = new List<StoodIn>();
        var putBack = newItems.Count > 0 ? NewItemSaves.InBattleFile(state.BattleFile, newItems, stoodIn) : () => { };
        // DIVERGENCE: no original: a brew of a mod's new potion under way is written as its base's formula, and the new formulae the
        //   characters know are never in the .SAV; the companion file lists both (release 1.3 R5c). Without new potions, as before.
        var newPotions = Mods?.NewPotions ?? [];
        var brews = new List<BrewOfNewPotion>();
        var putBackBrews = newPotions.Count > 0 ? NewFormulaSaves.BrewsAsBase(state, newPotions, brews) : () => { };
        // the character each file record is written from: for the new formulae they know and the saint bits set aside (release 1.3 R5b, R5c)
        var written = newPotions.Count > 0 || Mods?.NewSaints is { Count: > 0 } ? new List<Core.Characters.Character>() : null;
        byte[] sav, bsv;
        try
        {
            (sav, bsv) = OriginalSaves.Write(state, comment, music, soundEffects, inBattle, Mods?.SavedCardOf, rules, written);
        }
        finally
        {
            putBack();
            putBackBrews();
        }
        var knownFormulae = written is null ? [] : NewFormulaSaves.Known(written, newPotions);
        if (newItems.Count > 0)
        {
            sav = NewItemSaves.InSave(sav, newItems, stoodIn);
        }
        // DIVERGENCE: no original: a mod's new saint is never in the .SAV; the companion file lists who knows it (release 1.3 R5b)
        var knownSaints = new List<KnownNewSaint>();
        if (Mods?.NewSaints is { Count: > 0 } newSaints)
        {
            sav = NewSaintSaves.InSave(sav, written!, newSaints, knownSaints);
        }
        File.WriteAllBytes(System.IO.Path.Combine(folder, name.ToUpperInvariant()), sav);
        var battle = BattleFileOf(name);
        File.WriteAllBytes(FindIgnoringCase(folder, battle) ?? System.IO.Path.Combine(folder, battle.ToUpperInvariant()), bsv);
        // DIVERGENCE: no original: a game with mods (loaded now, or played with before) is marked by a companion file beside the .SAV;
        //   a companion file left over from an earlier save of this name (deleted outside this program) is removed. A game without mods
        //   writes none (its rules, when not Original, are in the .SAV's header: RulesRecord).
        var active = Mods?.Active ?? [];
        ModdedSaves.MarkUsed(state, active);
        var companion = FindIgnoringCase(folder, ModdedSaves.CompanionOf(name));
        if (ModdedSaves.ModsUsed(state).Count > 0)
        {
            File.WriteAllText(companion ?? System.IO.Path.Combine(folder, ModdedSaves.CompanionOf(name)), ModdedSaves.Write(state, sav, name, cards, active, Mods?.Records, Mods?.State, stoodIn, knownSaints,
                knownFormulae, brews));
        }
        else if (companion is not null)
        {
            File.Delete(companion);
        }
        return sav;
    }

    /// <summary>
    /// Deletes a saved game and its battle file, unless it is the one being played
    /// (<paramref name="playing"/>, compared as the original compares the names: case matters).
    /// Returns whether it deleted.
    /// </summary>
    // orig: R037+0x9B76 (1C7D:19C6) matched: `if (_fstrcmp(DS:A680, file)) { remove(.sav); remove(.bsv); DS:8C4C--; }`
    // C: _fstrcmp is case-sensitive: a game saved in this session is named "dksave3.sav" in DS:A680 but listed as "DKSAVE3.SAV", so it can be deleted.
    public bool Delete(string fileName, string? playing)
    {
        if (string.Equals(fileName, playing, StringComparison.Ordinal))
        {
            return false;
        }
        if (FindIgnoringCase(fileName) is { } sav)
        {
            File.Delete(sav);
        }
        if (FindIgnoringCase(BattleFileOf(fileName)) is { } bsv)
        {
            File.Delete(bsv);
        }
        // DIVERGENCE: no original: a modded game's companion file goes with it
        if (FindIgnoringCase(ModdedSaves.CompanionOf(fileName)) is { } companion)
        {
            File.Delete(companion);
        }
        return true;
    }

    // C: `path[strlen(path) - 3] = 0; strcat(path, "bsv");` (the delete) and sprintf("saves\\%s.bsv", name less its last 4 characters) (battle-store).
    private static string BattleFileOf(string fileName) => fileName.Length >= 3 ? fileName[..^3] + "bsv" : fileName + ".bsv";

    /// <summary>The file of that name in the folder, whatever the case of its letters (DOS names are case-blind).</summary>
    private string? FindIgnoringCase(string fileName) => FindIgnoringCase(Path, fileName);

    private static string? FindIgnoringCase(string folder, string fileName) =>
        Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder).FirstOrDefault(f => string.Equals(System.IO.Path.GetFileName(f), fileName, StringComparison.OrdinalIgnoreCase))
            : null;
}
