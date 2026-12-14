using Darklands.Content.Formats.Maps;
using Darklands.Core.World;

namespace Darklands.Content.Records;

/// <summary>
/// What a mod may change in the game's places (DARKLAND.LOC, release 1.3 step R6), beyond each field's own range: the record as
/// the mod leaves it is checked against the world map. A saved game holds its own 414 places, so these changes reach new games only.
/// </summary>
/// <remarks>
/// New code (no original). The rules follow how the game reads a place:
/// <list type="bullet">
/// <item>a city's square is part of DARKLAND.MAP's own terrain (code 29): the game never draws a city from its record, so a city's
/// x, y and icon stay as they are;</item>
/// <item>the eight dragon lairs (places 131 to 138) are the game's own: its dragon events pick one and open or close it;</item>
/// <item>every other place is laid on the map at its record's square with its record's icon (<c>WorldMap</c>), and the party enters
/// it there, so it may move, onto land and inside the map.</item>
/// </list>
/// No place has a position the game's code fixes: its events find places by reading the records (the 1.3 R6 research).
/// </remarks>
public static class PlaceRules
{
    /// <summary>The first and last of the dragon lairs (icon 15, hidden from the map).</summary>
    public const int FirstLair = 131;
    public const int LastLair = 138;

    /// <summary>The place fields that move a place or change how the map draws it: refused for a city.</summary>
    private static readonly string[] Drawn = ["x", "y", "icon"];

    /// <summary>
    /// The icons a mod may give a place: those the game's own places and events use outside the cities (0) and the lairs (15).
    /// </summary>
    public static readonly IReadOnlySet<int> Icons = new HashSet<int> { 1, 2, 3, 4, 5, 6, 8, 9, 13, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26 };

    /// <summary>
    /// The problems of place <paramref name="index"/> as a mod leaves it: <paramref name="changed"/> are the fields the mod sets,
    /// <paramref name="value"/> reads any field of the changed record (the game's value where the mod sets none). Each problem
    /// names its field.
    /// </summary>
    public static IEnumerable<(string Field, string Message)> Problems(GameData game, int index, IReadOnlyCollection<string> changed, Func<string, long> value)
    {
        if (index is >= FirstLair and <= LastLair)
        {
            foreach (var field in changed)
            {
                yield return (field, $"places {FirstLair} to {LastLair} are the dragon lairs, which the game's dragon events use: no mod changes them");
            }
            yield break;
        }
        if (index < Location.CityCount)
        {
            foreach (var field in changed.Where(f => Drawn.Contains(f)))
            {
                yield return (field, "a city's square is part of the world map itself (DARKLAND.MAP): moved, it would still be drawn and entered at its old "
                    + "square, so a city's x, y and icon stay as they are");
            }
            yield break;
        }
        if (changed.Contains("icon") && !Icons.Contains((int)value("icon")))
        {
            yield return ("icon", $"must be one of the icons the game's own places use: {string.Join(", ", Icons)} (0 is a city's, 15 a lair's)");
        }
        if (changed.Contains("x") || changed.Contains("y"))
        {
            var map = Map(game);
            var (x, y) = ((int)value("x"), (int)value("y"));
            var field = changed.Contains("x") ? "x" : "y";
            if (x < 1 || y < 1 || x >= map.Width - 1 || y >= map.Height - 1)
            {
                yield return (field, $"the square ({x}, {y}) is at or past the map's edge: a place stands at columns 1 to {map.Width - 2}, rows 1 to {map.Height - 2}");
            }
            else if (Unfit(map.ReadTile(x, y)) is { } why)
            {
                yield return (field, $"the square ({x}, {y}) is {why}: a place stands on land");
            }
        }
    }

    /// <summary>
    /// The places close enough to place <paramref name="index"/>, standing at (<paramref name="x"/>, <paramref name="y"/>), that the
    /// party arriving at one may enter the other, among <paramref name="places"/> (where every place stands in the game the mods make).
    /// The game enters the first place by number whose square lies one column or row before the party's to two after it (the
    /// arrival scan, OverlandTravel.PlaceAt), so two places that near each other share arrivals. A warning, not a problem: a few of
    /// the game's own places stand so.
    /// </summary>
    public static IEnumerable<Location> Near(IReadOnlyList<Location> places, int index, int x, int y) =>
        places.Where(p => p.Index != index && (Reaches(x, y, p.X, p.Y) || Reaches(p.X, p.Y, x, y)));

    // the arrival scan at the party's square (column, row) with the reach of a place's square (1) takes a place at (x, y)
    private static bool Reaches(int column, int row, int x, int y) => x >= column - 1 && x <= column + 2 && y >= row - 1 && y <= row + 2;

    // why a map square holds no place: water, a bridge or ford, or a city's own square (null: land a place may stand on)
    private static string? Unfit(int terrain) => terrain switch
    {
        Terrain.Ocean => "sea",
        Terrain.MajorRiver or Terrain.MinorRiver => "a river",
        Terrain.Bridge or Terrain.Ford => "a river crossing",
        Terrain.City => "a city's square",
        _ => null,
    };

    private static WorldMapData Map(GameData game) => WorldMapData.Decode(game.FileBytes("DARKLAND.MAP"));
}
