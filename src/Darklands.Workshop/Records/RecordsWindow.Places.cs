using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Records;
using Darklands.Core.World;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's place form (release 1.3 step R6). Above a place's fields: a piece of the world map around it, where a click
/// sets where the place stands, with the check of that square as the game reads it (land, not a city's, not the map's edge;
/// a place next to it shares its arrivals); a city and a dragon lair say why they do not move. Try starts a new game with the mod
/// at the place, on its arrival card: a place's changes reach new games only.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    /// <summary>How many map columns and rows the picker shows on each side of the place.</summary>
    internal const int PickerColumns = 15, PickerRows = 40;

    // a map cell drawn as a block this many pixels wide and high (the map's rows are staggered: odd rows half a block right)
    private const int CellWidth = 10, CellHeight = 5;

    /// <summary>The kind shown is the places.</summary>
    private bool PlacesShown => _kind.Word == "place";

    private WorldMapData? _worldMap;

    private WorldMapData WorldMap => _worldMap ??= WorldMapData.Decode(_data.FileBytes("DARKLAND.MAP"));

    /// <summary>Where place <paramref name="index"/> stands: as the mod leaves it (the page's values), or the game's.</summary>
    internal (int X, int Y) PlaceSquare(int index, bool withMod)
    {
        var kind = RecordCatalogue.Kind("place")!;
        long Read(string name) => (withMod ? Project?.Value(kind, index, kind.Field(name)!) : null) ?? Project?.GameValue(kind, index, kind.Field(name)!)
            ?? kind.Read(_data.Original, index, kind.Field(name)!, null);
        return ((int)Read("x"), (int)Read("y"));
    }

    /// <summary>The check of place <paramref name="index"/> as the page leaves it, the lines the picker shows (empty: it stands well).</summary>
    internal IReadOnlyList<string> PlaceCheck(int index)
    {
        var kind = RecordCatalogue.Kind("place")!;
        var changed = kind.Fields.Where(f => f.CanPatch && Project?.Value(kind, index, f) is not null).Select(f => f.Name).ToList();
        long Read(string name) => Project?.Value(kind, index, kind.Field(name)!) ?? kind.Read(_data.Original, index, kind.Field(name)!, null);
        var lines = PlaceRules.Problems(_data.Original, index, changed, Read).Select(p => $"{p.Field}: {p.Message}").ToList();
        if (lines.Count == 0 && (changed.Contains("x") || changed.Contains("y")))
        {
            var (x, y) = PlaceSquare(index, withMod: true);
            var places = Layer(withMod: true).World.CreateLocations();
            lines.AddRange(PlaceRules.Near(places, index, x, y).Select(n => $"stands next to place {n.Index}, {n.Name}: arriving at either, the party may enter the first by number"));
        }
        return lines;
    }

    /// <summary>Sets where place <paramref name="index"/> (the one shown) stands, as a click on the picker does (the tests). Returns why it was refused, or null.</summary>
    internal string? PickSquare(int x, int y) => Set("x", x.ToString(System.Globalization.CultureInfo.InvariantCulture))
        ?? Set("y", y.ToString(System.Globalization.CultureInfo.InvariantCulture));

    // the piece of the map around the place: the terrain, the other places, the game's square (outlined) and the mod's (filled)
    private Control PlacePickerPanel(int index)
    {
        var game = PlaceSquare(index, withMod: false);
        var now = PlaceSquare(index, withMod: true);
        var fixedWhy = index < Core.World.Location.CityCount ? "A city's square is part of the world map itself: a city does not move."
            : index is >= PlaceRules.FirstLair and <= PlaceRules.LastLair ? "The dragon lairs are the game's own: no mod changes them."
            : null;
        var (left, top) = (game.X - PickerColumns, game.Y - PickerRows);
        var (columns, rows) = (2 * PickerColumns + 1, 2 * PickerRows + 1);
        var others = Layer(withMod: true).World.CreateLocations().Where(p => p.Index != index && p.Icon != 15).Select(p => (p.X, p.Y)).ToHashSet();
        var picture = new Image { Source = PickerBitmap(left, top, columns, rows, others, game, now), Width = columns * CellWidth + CellWidth / 2, Height = rows * CellHeight,
            HorizontalAlignment = HorizontalAlignment.Left, Cursor = fixedWhy is null && Project is not null ? new Cursor(StandardCursorType.Hand) : Cursor.Default };
        RenderOptions.SetBitmapInterpolationMode(picture, Avalonia.Media.Imaging.BitmapInterpolationMode.None);
        var check = PlaceCheck(index);
        var said = Words(fixedWhy ?? (check.Count == 0 ? $"Stands at ({now.X}, {now.Y}){(now == game ? ", as in the game" : $"; in the game at ({game.X}, {game.Y})")}." : string.Join("\n", check)),
            11.5, fixedWhy is null && check.Count > 0 ? WorkshopTheme.Bad : WorkshopTheme.Muted);
        if (fixedWhy is null && Project is not null)
        {
            picture.PointerPressed += (_, e) =>
            {
                var at = e.GetPosition(picture);
                var row = (int)(at.Y / CellHeight);
                var column = (int)((at.X - ((top + row) % 2 == 1 ? CellWidth / 2 : 0)) / CellWidth);
                if (column >= 0 && column < columns && row >= 0 && row < rows)
                {
                    PickSquare(left + column, top + row);
                    ShowSelected();
                }
            };
        }
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words(fixedWhy is null && Project is not null ? "Click a square to put the place there (new games only). Outlined: where the game has it; filled: where the mod puts it; dark: other places."
                    : "Outlined: where the place stands; dark: other places.", 11.5, WorkshopTheme.Muted),
                picture,
                said,
            },
        };
        return Panel("On the map", body);
    }

    // the picker's picture: each cell a block coloured by its terrain, odd rows shifted half a block, the places marked
    private static Avalonia.Media.Imaging.WriteableBitmap Bitmap(int width, int height, uint[] argb)
    {
        var bitmap = new Avalonia.Media.Imaging.WriteableBitmap(new PixelSize(width, height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using var frame = bitmap.Lock();
        for (var row = 0; row < height; row++)
        {
            var line = Array.ConvertAll(argb[(row * width)..((row + 1) * width)], v => unchecked((int)v));
            System.Runtime.InteropServices.Marshal.Copy(line, 0, frame.Address + row * frame.RowBytes, width);
        }
        return bitmap;
    }

    private Avalonia.Media.Imaging.WriteableBitmap PickerBitmap(int left, int top, int columns, int rows, HashSet<(int X, int Y)> others, (int X, int Y) game, (int X, int Y) now)
    {
        var width = columns * CellWidth + CellWidth / 2;
        var height = rows * CellHeight;
        var pixels = new uint[width * height];
        Array.Fill(pixels, 0xFF101010u);
        for (var r = 0; r < rows; r++)
        {
            for (var c = 0; c < columns; c++)
            {
                var (x, y) = (left + c, top + r);
                var inside = x >= 0 && y >= 0 && x < WorldMap.Width && y < WorldMap.Height;
                var colour = !inside ? 0xFF101010u : others.Contains((x, y)) ? 0xFF3A2A1Au : TerrainColour(WorldMap.ReadTile(x, y));
                var shift = y % 2 == 1 ? CellWidth / 2 : 0;
                Block(pixels, width, c * CellWidth + shift, r * CellHeight, colour, filled: true);
                if ((x, y) == game)
                {
                    Block(pixels, width, c * CellWidth + shift, r * CellHeight, 0xFFFFFFFFu, filled: false);
                }
                if ((x, y) == now && now != game)
                {
                    Block(pixels, width, c * CellWidth + shift, r * CellHeight, 0xFFE0A030u, filled: true);
                }
            }
        }
        return Bitmap(width, height, pixels);
    }

    // one cell's block, filled or outlined
    private static void Block(uint[] pixels, int width, int x0, int y0, uint colour, bool filled)
    {
        for (var y = 0; y < CellHeight; y++)
        {
            for (var x = 0; x < CellWidth; x++)
            {
                if (filled || x == 0 || y == 0 || x == CellWidth - 1 || y == CellHeight - 1)
                {
                    pixels[(y0 + y) * width + x0 + x] = colour;
                }
            }
        }
    }

    // a terrain's colour in the picker: water blue, marsh teal, woods green, hills grey, roads tan, a city red, other land pale green
    private static uint TerrainColour(int terrain) => terrain switch
    {
        Terrain.Ocean or Terrain.MajorRiver => 0xFF2A5A9Au,
        Terrain.MinorRiver or Terrain.Ford or Terrain.Bridge => 0xFF5A8ACAu,
        Terrain.TidalMarsh or Terrain.Marsh => 0xFF4A8A7Au,
        _ when Terrain.IsWoods(terrain) => 0xFF2E6A2Eu,
        >= 18 and <= 23 => 0xFF8A8278u,
        Terrain.Road => 0xFFC8A870u,
        Terrain.City => 0xFFC83A30u,
        _ => 0xFF8AB070u,
    };

    // try the place in a new game: the game starts with the mod at the place, on its arrival card as the mod leaves it
    private Control PlaceTryPanel(int index)
    {
        var start = WorkshopTheme.Outline(new TextBlock { Text = "New game at this place" });
        start.Click += (_, _) => TryPlace(index);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts a new game with the mod (saved first), the party standing at the place by day, on its arrival card: a place's changes reach new games only. Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                start,
            },
        };
        return Panel("Try in the game", body);
    }

    /// <summary>Saves the mod, checks it, and starts a new game at place <paramref name="index"/> (the tests and Try). Returns what happened.</summary>
    internal string TryPlace(int index) => Try(() => RecordsTry.Place(index, Layer(withMod: true), Project!.Id));
}
