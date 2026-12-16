using System.Text.Json;
using Darklands.Platform;

namespace Darklands.Rendering;

/// <summary>
/// The travel map as a picture pack declares it in <c>pack.json</c>:
/// <c>"map": { "tile": [32, 24], "rowStep": 8, "oddShift": 16, "party": [26, 26], "seasons": "files" }</c> (docs/PACKS.md).
/// Every key is optional: without <c>tile</c> the map stays 16x12, <c>rowStep</c> defaults to a third of the tile's height,
/// <c>oddShift</c> to half its width, <c>party</c> to 13/16 of the width by 13/12 of the height, <c>seasons</c> to <c>files</c>.
/// </summary>
/// <param name="Geometry">The size the map's cells are drawn at (display only: the game's own view keeps the original's numbers).</param>
/// <param name="Seasons">How the pack's map pictures follow the seasons.</param>
// Not in the original: the 1.3 map tiles in picture packs (PACKS-Q4, Q5, Q7).
public sealed record MapTiles(TileGeometry Geometry, MapSeasonMode Seasons)
{
    /// <summary>The original's 16x12 map, season files by default.</summary>
    public static MapTiles Original { get; } = new(TileGeometry.Original, MapSeasonMode.Files);

    /// <summary>
    /// The <c>map</c> object of a manifest; null (with each problem told) when it is not valid: the map then stays as the original's.
    /// </summary>
    public static MapTiles? Read(JsonElement map, Action<string> problem)
    {
        if (map.ValueKind != JsonValueKind.Object)
        {
            problem("must be an object; ignored");
            return null;
        }
        (int, int)? tile = null, party = null;
        int? rowStep = null, oddShift = null;
        var seasons = MapSeasonMode.Files;
        var valid = true;
        foreach (var key in map.EnumerateObject())
        {
            switch (key.Name)
            {
                case "tile":
                    tile = Pair(key, ref valid);
                    break;
                case "party":
                    party = Pair(key, ref valid);
                    break;
                case "rowStep":
                    rowStep = Whole(key, ref valid);
                    break;
                case "oddShift":
                    oddShift = Whole(key, ref valid);
                    break;
                case "seasons":
                    switch (key.Value.ValueKind == JsonValueKind.String ? key.Value.GetString() : null)
                    {
                        case "files":
                            seasons = MapSeasonMode.Files;
                            break;
                        case "palette":
                            seasons = MapSeasonMode.Palette;
                            break;
                        default:
                            problem("\"seasons\" must be \"files\" or \"palette\"; the map's tiles are ignored");
                            valid = false;
                            break;
                    }
                    break;
                default:
                    problem($"unknown key \"{key.Name}\" ignored");
                    break;
            }
        }
        if (!valid)
        {
            return null;
        }
        if (tile is null && (rowStep is not null || oddShift is not null || party is not null))
        {
            problem("\"rowStep\", \"oddShift\" and \"party\" need a \"tile\"; the map's tiles are ignored");
            return null;
        }
        string? why = null;
        var geometry = tile is { } size
            ? TileGeometry.Create(size.Item1, size.Item2, rowStep, oddShift, party, out why)
            : TileGeometry.Original;
        if (geometry is null)
        {
            problem($"{why}; the map stays 16x12");
            return null;
        }
        return new MapTiles(geometry, seasons);

        (int, int)? Pair(JsonProperty key, ref bool ok)
        {
            if (key.Value.ValueKind == JsonValueKind.Array && key.Value.GetArrayLength() == 2
                && key.Value[0].TryGetInt32(out var a) && key.Value[1].TryGetInt32(out var b))
            {
                return (a, b);
            }
            problem($"\"{key.Name}\" must be [width, height] in whole numbers; the map's tiles are ignored");
            ok = false;
            return null;
        }

        int? Whole(JsonProperty key, ref bool ok)
        {
            if (key.Value.ValueKind == JsonValueKind.Number && key.Value.TryGetInt32(out var n))
            {
                return n;
            }
            problem($"\"{key.Name}\" must be a whole number; the map's tiles are ignored");
            ok = false;
            return null;
        }
    }
}
