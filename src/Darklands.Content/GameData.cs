using System.Runtime.CompilerServices;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Records;
using Darklands.Content.Formats.World;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Items;

namespace Darklands.Content;

/// <summary>
/// The data layer: the game's records, read once from the player's files and shared by every part of the program that
/// needs them (the game, its screens, the battles, the hosts and the Workshop).
/// </summary>
/// <remarks>
/// <para>
/// The records are the items, cities, places and descriptions (<see cref="World"/>), the alchemical formulae
/// (<see cref="Formulas"/>), the enemies (<see cref="Enemies"/>) and the saints' numbers and descriptions (<see cref="Saints"/>,
/// <see cref="SaintDescription"/>). Each kind is decoded on its first use, from the player's own files, and then kept: the
/// files are only ever read, never written.
/// </para>
/// <para>
/// This is the one place that decodes them (an architecture test fails on a decoder call anywhere else). Release 1.3 builds
/// moddable data on it (code/local/post-1.0/DESIGN-data-seam-2026-12-10.md): the played mods' changes to the records
/// (<see cref="ModRecords"/>: the items', the cities', the enemies', the formulae's and the saints' fields) are laid over the files' records here, in load order, so every
/// reader sees the same values. The game files themselves are never written: a changed file is a copy in memory.
/// </para>
/// <para>
/// Without a mod, what the layer serves is exactly what the files hold, and the tests "resolved = decoded" prove it field by field.
/// A host that plays mods installs their layer once at the start (<see cref="Use"/>); every reader then takes it from <see cref="For"/>.
/// </para>
/// </remarks>
public sealed class GameData
{
    /// <summary>The layer of each game folder, built on first use and kept as long as its <see cref="GameFiles"/> lives.</summary>
    private static readonly ConditionalWeakTable<GameFiles, GameData> Built = new();

    private readonly Lazy<WorldData> _world;
    private readonly Lazy<IReadOnlyList<Formula>> _formulas;
    private readonly Lazy<EnemyCatalogue> _enemies;
    private readonly Lazy<Formats.World.Saints?> _saintTexts;
    private readonly GameData? _original;

    // the game files the mods change, each a patched copy made on first use (the files themselves are never written)
    private readonly Dictionary<string, Lazy<byte[]>> _patchedFiles = new(StringComparer.OrdinalIgnoreCase);

    private GameData(GameFiles files, IReadOnlyList<ModRecords>? mods = null, GameData? original = null, Action<string>? log = null)
    {
        Files = files;
        _original = original;
        Mods = mods ?? [];
        Patches = RecordPatchLayers.Resolve(Mods, log);
        NewItems = Records.NewItems.Place(Mods);
        foreach (var kind in RecordPatchFiles.PatchableKinds.Where(k => Patches.Any(p => p.Kind == k.Word)))
        {
            // an item's number on an enemy's sheet takes the item's type from this layer's items (a mod may change an item's type too)
            _patchedFiles[kind.File!.GameFile] = new(() => RecordPatchLayers.Apply(Original.FileBytes(kind.File.GameFile), kind, Patches,
                code => World.Items.Items[code].Type));
        }
        if (NewItems.Count > 0)
        {
            // the new items (step R5) follow the game's in the item list, each its stand-in's record as the mods leave it, under its own name
            var list = _patchedFiles.TryGetValue(ItemList, out var changed) ? changed : new Lazy<byte[]>(() => Original.FileBytes(ItemList));
            _patchedFiles[ItemList] = new(() => Records.NewItems.AddTo(list.Value, NewItems));
        }
        ItemCopiesChanged = Patches.Where(p => p.Kind == "item" && p.Field is "type" or "weight").Select(p => p.Index).ToHashSet();
        _world = new(() => DecodeWorld(files, FileBytes));
        // through the layer (step R4): a mod's formula numbers reach the alchemy screen and the brewing; without one, the file as it is
        _formulas = new(() => FormulaBook.Build(AlchemyDecoder.DecodeBytes(FileBytes("DARKLAND.ALC"), "DARKLAND.ALC"), World));
        // through the layer (step R3): a mod's enemy sheets reach the battles; without one, the file's bytes as they are
        _enemies = new(() => EnemyCatalogueDecoder.Decode(FileBytes("DARKLAND.ENM")));
        _saintTexts = new(() => files.Exists("DARKLAND.SNT") ? SaintsDecoder.DecodeBytes(files.Read("DARKLAND.SNT"), "DARKLAND.SNT") : null);
    }

    /// <summary>
    /// The data layer of <paramref name="files"/>: the same object for every caller with the same game folder. It holds the played
    /// mods' changes once a host has installed them (<see cref="Use"/>); otherwise the files' records as they are.
    /// </summary>
    public static GameData For(GameFiles files) => Built.GetValue(files, f => new GameData(f));

    /// <summary>
    /// Installs the played mods' record changes as the layer of <paramref name="files"/> (a host does it once, at the start, when it
    /// sets the game's mods): from then on <see cref="For"/> serves the changed records to every reader. Mods that change no record
    /// leave the layer without mods, so a game with none (Original) reads exactly the files. <paramref name="log"/> receives a line
    /// for each field two mods set (the later wins).
    /// </summary>
    public static GameData Use(GameFiles files, IReadOnlyList<ModRecords> mods, Action<string>? log = null)
    {
        var layer = With(files, mods, log);
        Built.AddOrUpdate(files, layer);
        // the new items' names are keyed by their own ids (DataNames.Item), so a mod's translations name them
        DataNames.UseNewItems([.. layer.NewItems.Select(n => n.Item.Id)]);
        return layer;
    }

    /// <summary>
    /// A layer of <paramref name="files"/> with these mods' changes, not installed (the Workshop's view of the mod it edits, and the
    /// tests). No change: the layer without mods.
    /// </summary>
    public static GameData With(GameFiles files, IReadOnlyList<ModRecords> mods, Action<string>? log = null)
    {
        var original = For(files).Original;
        return mods.Any(m => m.ChangesRecords) ? new GameData(files, mods, original, log) : original;
    }

    /// <summary>
    /// Builds the layer of <paramref name="files"/> again, so the files are read again: <see cref="GameFiles.Replace"/> calls it (a file
    /// seen through a replacement must not be served from what was read before). The installed mods stay.
    /// </summary>
    internal static void Forget(GameFiles files)
    {
        if (Built.TryGetValue(files, out var layer) && layer.Mods.Count > 0)
        {
            Built.AddOrUpdate(files, new GameData(files, layer.Mods, new GameData(files)));
        }
        else
        {
            Built.Remove(files);
        }
    }

    /// <summary>The layer without mods: the files' records as they are (this layer itself when it has no mod).</summary>
    public GameData Original => _original ?? this;

    /// <summary>The mods whose changes this layer holds, in load order (none: the files' records as they are).</summary>
    public IReadOnlyList<ModRecords> Mods { get; }

    /// <summary>The changes laid over the files' records: one per changed field, the later mod's value where two set it.</summary>
    public IReadOnlyList<RecordPatch> Patches { get; }

    /// <summary>
    /// The mods' new items (release 1.3 step R5) with their numbers, 200 and up in load order: they follow the game's items in
    /// <see cref="World"/>'s list, so every reader sees them as items. None without such a mod.
    /// </summary>
    public IReadOnlyList<PlacedNewItem> NewItems { get; }

    /// <summary>The new item of number <paramref name="code"/>, or null (a game item, or no such number).</summary>
    public PlacedNewItem? NewItem(int code) => code >= Records.NewItems.FirstCode && code - Records.NewItems.FirstCode < NewItems.Count
        ? NewItems[code - Records.NewItems.FirstCode] : null;

    /// <summary>The number of the new item <paramref name="id"/> ("wayside-shrine:pilgrim-badge"), or null when no played mod adds it.</summary>
    public int? NewItemCode(string id) => NewItems.FirstOrDefault(n => n.Item.Id == id)?.Code;

    // the item list's file, which new items are added to
    private const string ItemList = "DARKLAND.LST";

    /// <summary>
    /// The items whose type or weight a mod changes: the copies a saved game's pack stacks hold of them are refreshed on load in a
    /// game played with the mods (design note, question 5). Empty without such a change.
    /// </summary>
    public IReadOnlySet<int> ItemCopiesChanged { get; }

    /// <summary>
    /// A game file's bytes as the layer reads them: the mods' changes written into a copy for a file they change, else the file as
    /// it is. The bytes are shared: never write into them.
    /// </summary>
    public byte[] FileBytes(string name)
    {
        if (_patchedFiles.TryGetValue(name, out var patched))
        {
            return patched.Value;
        }
        // a file no mod changes is read once and kept (the Workshop reads a record's fields one by one); the saints' numbers are the
        // program's own table written as bytes (SaintNumbers), as no game file holds them
        lock (_readFiles)
        {
            if (!_readFiles.TryGetValue(name, out var bytes))
            {
                _readFiles[name] = bytes = name == SaintNumbers.Name ? SaintNumbers.Bytes(SaintTable.All) : Files.Read(name);
            }
            return bytes;
        }
    }

    private readonly Dictionary<string, byte[]> _readFiles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The game folder the records are read from.</summary>
    public GameFiles Files { get; }

    /// <summary>The items, cities, places and city descriptions (DARKLAND.LST, .CTY, .LOC, .DSC).</summary>
    public WorldData World => _world.Value;

    /// <summary>The 66 alchemical formulae (DARKLAND.ALC, with their names from DARKLAND.LST).</summary>
    public IReadOnlyList<Formula> Formulas => _formulas.Value;

    /// <summary>The enemy templates and types (DARKLAND.ENM).</summary>
    public EnemyCatalogue Enemies => _enemies.Value;

    /// <summary>The saints' numbers (feast day, favor and virtue limits, base chance, use), in saint order.</summary>
    /// <remarks>They are not in a data file: the original keeps them in its code, and so does <see cref="SaintTable"/>, pinned by the
    /// oracle tests. The layer serves them as a table like the other records, written as bytes (<see cref="SaintNumbers"/>) so a mod's
    /// changes are laid over them as over a file's records (step R4).</remarks>
    public IReadOnlyList<SaintInfo> Saints => World.Saints;

    /// <summary>A saint's description for the prayer screen (DARKLAND.SNT), "" when there is none or no file.</summary>
    public string SaintDescription(int saint) =>
        _saintTexts.Value is { } texts && saint >= 0 && saint < texts.Descriptions.Count ? texts.Descriptions[saint].Text : "";

    /// <summary>Decodes the four world files, as the original's world-read reads them (see <see cref="WorldData"/>); <paramref name="read"/> gives a file's bytes with the mods' changes.</summary>
    // a missing DARKLAND.DSC gives empty descriptions: the divergence is registered at WorldData.Load, the world-read entry point
    private static WorldData DecodeWorld(GameFiles files, Func<string, byte[]> read) => new(
        new DarklandCitiesDecoder().Decode(read("DARKLAND.CTY"), "DARKLAND.CTY"),
        new DarklandLocationsDecoder().Decode(read("DARKLAND.LOC"), "DARKLAND.LOC"),
        DarklandListDecoder.DecodeBytes(read("DARKLAND.LST"), "DARKLAND.LST"),
        files.Exists("DARKLAND.DSC")
            ? new DarklandDescriptionsDecoder().Decode(files.Read("DARKLAND.DSC"), "DARKLAND.DSC")
            : new DarklandDescriptions("DARKLAND.DSC", []),
        SaintNumbers.Read(read(SaintNumbers.Name)),
        new Lazy<Formats.Text.Strings.OriginalWords>(() => Formats.Text.Strings.OriginalWords.Load(files)));
}
