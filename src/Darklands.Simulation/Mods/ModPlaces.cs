using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.World;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The checks of a mod's place changes (records/places.json, release 1.3 step R6) that need the mod's cards or the game's other
/// places: the record file's own reader (<see cref="PlaceRules"/>) checks each place alone.
/// </summary>
/// <remarks>
/// New code (no original). A place may lead to one of the mod's own new cards (the user's decision R6 Q18): the .SAV's place record
/// holds the card's savesAs, a game card, and the companion file the mod's number, so the card must have a savesAs.
/// </remarks>
public static class ModPlaces
{
    /// <summary>The place fields that hold a card number.</summary>
    private static readonly string[] CardFields = ["arrivalCard", "encounterCard"];

    /// <summary>The place changes of these patches (the mod's records).</summary>
    public static IEnumerable<RecordPatch> Of(IEnumerable<RecordPatch> patches) => patches.Where(p => p.Kind == "place");

    /// <summary>
    /// The problems that keep the mod from being played: a place's card above the game's cards that is not one of the mod's own,
    /// or one of its own without a savesAs (a save could not hold it).
    /// </summary>
    public static IEnumerable<string> Problems(ModFolder mod, IEnumerable<RecordPatch> patches)
    {
        foreach (var patch in Of(patches).Where(p => CardFields.Contains(p.Field) && p.Value > CardRegistry.LastOriginalCard))
        {
            var where = $"{mod.Source.Id}: place:{patch.Index} {patch.Field}";
            var card = mod.Cards.FirstOrDefault(c => c.Number == patch.Value);
            if (card is null)
            {
                yield return $"{where}: card {patch.Value} is not one of the game's cards (0 to {CardRegistry.LastOriginalCard}) nor one of this mod's own";
            }
            else if (card.SavesAs is null)
            {
                yield return $"{where}: the mod's card {patch.Value} names no savesAs; a place's card must, as a saved game holds that game card in its place";
            }
        }
    }

    /// <summary>
    /// What the mod's author should know, once its places are laid on the game's: a place's new card whose savesAs is not the card
    /// the place shows in the game (a game loaded without the mod shows the savesAs there); a moved place within one square of
    /// another (the party arriving at either may enter the first of them by number). <paramref name="game"/>: the game without mods.
    /// </summary>
    public static IEnumerable<string> Warnings(ModFolder mod, GameData game, IReadOnlyList<RecordPatch> patches)
    {
        var changes = Of(patches).ToList();
        if (changes.Count == 0)
        {
            yield break;
        }
        var own = game.World.CreateLocations();
        foreach (var patch in changes.Where(p => CardFields.Contains(p.Field) && p.Value > CardRegistry.LastOriginalCard))
        {
            var place = own[patch.Index];
            var shown = patch.Field == "arrivalCard" ? place.ArrivalCard : place.EncounterCard;
            if (mod.Cards.FirstOrDefault(c => c.Number == patch.Value)?.SavesAs is { } savedAs && savedAs != shown)
            {
                yield return $"{mod.Source.Id}: place:{patch.Index} {patch.Field}: card {patch.Value} saves as card {savedAs}, but {place.Name} shows card {shown} "
                    + "in the game: a game saved with the mod and loaded without it shows card " + savedAs + " there";
            }
        }
        var moved = changes.Where(p => p.Field is "x" or "y").Select(p => p.Index).Distinct().ToList();
        if (moved.Count == 0)
        {
            yield break;
        }
        var laid = GameData.With(game.Files, [new ModRecords(mod.Source.Id, mod.Source.Name, mod.Source.Version, changes)]).World.CreateLocations();
        foreach (var index in moved)
        {
            var place = laid[index];
            foreach (var near in PlaceRules.Near(laid, index, place.X, place.Y))
            {
                yield return $"{mod.Source.Id}: place:{index}: {place.Name} at ({place.X}, {place.Y}) stands next to place {near.Index}, {near.Name} "
                    + $"({near.X}, {near.Y}): arriving at either, the party may enter {(near.Index < index ? near.Name : place.Name)}, the first by number";
            }
        }
    }
}
