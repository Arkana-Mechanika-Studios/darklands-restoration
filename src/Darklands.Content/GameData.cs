using System.Runtime.CompilerServices;
using Darklands.Content.Formats.Battles;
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
/// moddable data on it (code/local/post-1.0/DESIGN-data-seam-2026-12-10.md): a mod's changes are laid over these records here,
/// so every reader sees the same values. Today no mod changes anything: what the layer serves is exactly what the files hold,
/// and the tests "resolved = decoded" prove it field by field.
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

    private GameData(GameFiles files)
    {
        Files = files;
        _world = new(() => DecodeWorld(files));
        _formulas = new(() => FormulaBook.Build(AlchemyDecoder.DecodeBytes(files.Read("DARKLAND.ALC"), "DARKLAND.ALC"), World));
        _enemies = new(() => EnemyCatalogueDecoder.Decode(files.Read("DARKLAND.ENM")));
        _saintTexts = new(() => files.Exists("DARKLAND.SNT") ? SaintsDecoder.DecodeBytes(files.Read("DARKLAND.SNT"), "DARKLAND.SNT") : null);
    }

    /// <summary>The data layer of <paramref name="files"/>: the same object for every caller with the same game folder.</summary>
    public static GameData For(GameFiles files) => Built.GetValue(files, f => new GameData(f));

    /// <summary>
    /// Drops the layer of <paramref name="files"/>, so the next <see cref="For"/> reads the files again. <see cref="GameFiles.Replace"/>
    /// calls it: a file seen through a replacement must not be served from what was read before.
    /// </summary>
    internal static void Forget(GameFiles files) => Built.Remove(files);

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
    /// oracle tests. The layer serves them as a table like the other records.</remarks>
    public IReadOnlyList<SaintInfo> Saints => World.Saints;

    /// <summary>A saint's description for the prayer screen (DARKLAND.SNT), "" when there is none or no file.</summary>
    public string SaintDescription(int saint) =>
        _saintTexts.Value is { } texts && saint >= 0 && saint < texts.Descriptions.Count ? texts.Descriptions[saint].Text : "";

    /// <summary>Decodes the four world files, as the original's world-read reads them (see <see cref="WorldData"/>).</summary>
    // a missing DARKLAND.DSC gives empty descriptions: the divergence is registered at WorldData.Load, the world-read entry point
    private static WorldData DecodeWorld(GameFiles files) => new(
        new DarklandCitiesDecoder().Decode(files.Read("DARKLAND.CTY"), "DARKLAND.CTY"),
        new DarklandLocationsDecoder().Decode(files.Read("DARKLAND.LOC"), "DARKLAND.LOC"),
        DarklandListDecoder.DecodeBytes(files.Read("DARKLAND.LST"), "DARKLAND.LST"),
        files.Exists("DARKLAND.DSC")
            ? new DarklandDescriptionsDecoder().Decode(files.Read("DARKLAND.DSC"), "DARKLAND.DSC")
            : new DarklandDescriptions("DARKLAND.DSC", []),
        SaintTable.All,
        new Lazy<Formats.Text.Strings.OriginalWords>(() => Formats.Text.Strings.OriginalWords.Load(files)));
}
