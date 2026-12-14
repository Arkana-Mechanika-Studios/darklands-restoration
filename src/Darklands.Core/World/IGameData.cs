using Darklands.Core.Items;

namespace Darklands.Core.World;

/// <summary>
/// The fixed game data the rules need (Core reads no files): the item list and the city
/// records. Darklands.Content provides it from the player's game files.
/// </summary>
public interface IGameData
{
    /// <summary>The item list, by item code.</summary>
    IReadOnlyList<ItemDefinition> ItemDefinitions { get; }

    /// <summary>A fresh copy of a city's DARKLAND.CTY record (<c>city-read</c>).</summary>
    CityRecord LoadCity(int city);

    /// <summary>
    /// What a read of <paramref name="length"/> bytes at <paramref name="offset"/> of DARKLAND.CTY
    /// returns (shorter at the end of the file, empty past it); null without the file.
    /// </summary>
    byte[]? CityFileBytes(long offset, int length) => null;

    /// <summary>
    /// A saint's numbers (feast day, favor and virtue limits, base chance, use), as the data layer serves them; without game data,
    /// the original's own table.
    /// </summary>
    Characters.SaintInfo Saint(int saint) => Characters.SaintTable.Of(saint);

    /// <summary>
    /// How many saints there are: the game's 136, then the played mods' new saints (release 1.3 step R5b), numbered 136 and up. A
    /// screen that lists or offers saints counts to it.
    /// </summary>
    // Not in the original: the 1.3 mods' new saints.
    int SaintCount => Characters.SaintTable.Count;

    /// <summary>
    /// The game saint whose prayer saint <paramref name="saint"/> has: itself for a game saint, its base for a mod's new saint (release
    /// 1.3 step R5b). What a prayer does, and the conditions the game ties to a saint's number, are its origin's.
    /// </summary>
    // Not in the original: the 1.3 mods' new saints.
    int SaintOrigin(int saint) => saint;

    /// <summary>
    /// The game potion whose effect item <paramref name="code"/> has: itself for a game item, its base for a mod's new potion (release 1.3
    /// step R5c). What drinking or throwing a potion does is its origin's.
    /// </summary>
    // Not in the original: the 1.3 mods' new potions.
    int PotionOrigin(int code) => code;

    /// <summary>
    /// The potion formula <paramref name="formula"/> brews: potion 95 + f / 3 for the game's 66, a mod's new potion for its formulae
    /// (release 1.3 step R5c), 66 and up. The grade is f % 3 either way.
    /// </summary>
    // Not in the original: the 1.3 mods' new potions (the game's own formulae keep the original's arithmetic).
    int FormulaPotion(int formula) => Potions.FirstPotion + formula / 3;
}

/// <summary>No game data: items are unknown (weight 0, no flags) and cities empty.</summary>
public sealed class NoGameData : IGameData
{
    public static readonly NoGameData Instance = new();

    public IReadOnlyList<ItemDefinition> ItemDefinitions { get; } = [];

    public CityRecord LoadCity(int city) => new(city, new byte[CityRecord.Size]);
}
