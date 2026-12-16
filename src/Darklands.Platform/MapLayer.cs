namespace Darklands.Platform;

/// <summary>
/// The travel map as the high-resolution layer draws it: the map's pictures in the order the map drawing drew them (row by row,
/// the party between the rows the original draws it between), so that a picture pack's tiles can each have their own outline and
/// still cover one another as in 1992. The 320x200 frame is drawn as ever; this is a record beside it, like <see cref="Screen.Owners"/>.
/// </summary>
/// <param name="Background">The palette index of the map's background colour (behind the tiles' transparent pixels).</param>
/// <param name="Items">The pictures in drawing order; a later one covers an earlier one.</param>
/// <param name="Season">
/// The season step the season files are chosen by (<see cref="MapSeasons.StepOf"/>); null: the base pictures (summer, or a pack
/// whose seasons follow the palette).
/// </param>
/// <param name="OwnPalette">
/// The map icons' own colours, before the season changed them (a pack with <c>"seasons": "palette"</c>: its pictures follow the
/// change by the colour fit); null: replacements keep their own colours.
/// </param>
// Not in the original: MAPTILES-Q2 (each pack picture its own outline, the original's draw order kept).
public sealed record MapLayer(byte Background, IReadOnlyList<MapLayerItem> Items, string? Season, uint[]? OwnPalette)
{
    /// <summary>The map's area on the frame: the layer draws inside it only.</summary>
    public static (int X, int Y, int Width, int Height) Area => (TileGeometry.AreaX, TileGeometry.AreaY, TileGeometry.AreaWidth, TileGeometry.AreaHeight);
}

/// <summary>
/// One picture of the <see cref="MapLayer"/>: the asset <paramref name="Owner"/> (a <see cref="ScreenOwners"/> id whose pixels are
/// recorded, <see cref="ScreenOwners.PixelsOf"/>) stretched over the frame rectangle (<paramref name="X"/>, <paramref name="Y"/>,
/// <paramref name="Width"/>, <paramref name="Height"/>), clipped to the map's area.
/// </summary>
public readonly record struct MapLayerItem(int Owner, int X, int Y, int Width, int Height);
