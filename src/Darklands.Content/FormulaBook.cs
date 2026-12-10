using Darklands.Content.Formats.World;
using Darklands.Core.Items;

namespace Darklands.Content;

/// <summary>
/// The alchemical formulas: DARKLAND.ALC (mystic number, risk, ingredients) with their names from DARKLAND.LST. The data layer
/// builds them once (<see cref="GameData.Formulas"/>); every screen and rule takes them from there.
/// </summary>
public static class FormulaBook
{
    /// <summary>
    /// The formulas of a game folder: the data layer's (<see cref="GameData.Formulas"/>), the same list for every caller.
    /// <paramref name="world"/> is that folder's world; the names come from the layer's own, which is the same records.
    /// </summary>
    public static IReadOnlyList<Formula> Load(GameFiles files, WorldData world) => GameData.For(files).Formulas;

    /// <summary>The formulas of a decoded DARKLAND.ALC, named from the item list's formula names.</summary>
    internal static IReadOnlyList<Formula> Build(Alchemy alchemy, WorldData world)
    {
        var names = world.Items.Formulae;
        return alchemy.Formulas.Select(f => new Formula(
            f.Index,
            f.Index < names.Count ? names[f.Index].FullName : "",
            f.Index < names.Count ? names[f.Index].ShortName : "",
            f.Description,
            f.MysticalNumber,
            f.RiskFactor,
            f.RawIngredientSlots.Select(i => new Ingredient((sbyte)(i.Quantity & 0xFF), i.ItemCode)).ToList())).ToList();
    }
}
