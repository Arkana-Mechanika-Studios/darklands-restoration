using System.Text.Json;

namespace Darklands.Rendering;

/// <summary>
/// A picture layer's optional travel-map art (<c>travel-art.json</c> beside its <c>pack.json</c>, docs/PACKS.md "Travel art"):
/// taller terrain pictures with room above their cell, and a traveller drawn from an atlas of walking poses. Presentation only:
/// nothing here changes the map's geometry, the game's drawing or anything the game reads.
/// </summary>
/// <remarks>
/// <para>The file is read with the layer (<see cref="HdPack.Load(string)"/>). Each of its two parts is optional and checked on its
/// own: a part that is not valid is told once (in the pack's problems) and left out, the other part still works, and the pack's
/// standard pictures are always drawn where no enhancement applies. A file of another <c>version</c> is left out whole.</para>
/// <para>Builds without this support index the PNGs under the sidecar's folder as pictures of names no asset has (never drawn)
/// and do not read <c>travel-art.json</c>, so a pack carrying it shows its standard pictures there.</para>
/// New code (replacement graphics, not part of the game; DESIGN-canopy-travel-art-2026-12-16).
/// </remarks>
public sealed class TravelArt
{
    /// <summary>The sidecar's file name inside a picture layer.</summary>
    public const string FileName = "travel-art.json";

    /// <summary>The only <c>version</c> this build reads.</summary>
    public const int SupportedVersion = 1;

    /// <summary>The largest sidecar read (it holds a few numbers).</summary>
    private const long MaxFileBytes = 64 * 1024;

    /// <summary>The largest side of an atlas, in pixels (the decoded atlas is at most 8192x8192x4 bytes).</summary>
    internal const int MaxAtlasSide = 8192;

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private TravelArt(TerrainArt? terrain, TravellerArt? traveller, IReadOnlyList<string> refused, ForegroundMasks? foreground)
    {
        Terrain = terrain;
        Traveller = traveller;
        Refused = refused;
        Foreground = foreground;
    }

    /// <summary>The taller terrain pictures (null: none, or not valid).</summary>
    public TerrainArt? Terrain { get; }

    /// <summary>The traveller's atlas (null: none, or not valid).</summary>
    public TravellerArt? Traveller { get; }

    /// <summary>
    /// The foreground masks of the taller pictures (<see cref="ForegroundMasks.FileName"/>, read with them; null: none, not valid, or
    /// no valid taller pictures). Used for terrain layering only (<see cref="TravelArtOptions.TerrainLayering"/>).
    /// </summary>
    public ForegroundMasks? Foreground { get; }

    /// <summary>
    /// The pictures the sidecar names but refused by their header (an atlas of another size, or one that cannot be read): never
    /// drawn, and never decoded by the pack's preload either.
    /// </summary>
    internal IReadOnlyList<string> Refused { get; }

    /// <summary>
    /// The sidecar of the layer folder <paramref name="layer"/>; null when it has none or none of it is valid (each problem added to
    /// <paramref name="problems"/>, once: the layer is read once).
    /// </summary>
    public static TravelArt? Read(string layer, List<string> problems)
    {
        var path = Path.Combine(layer, FileName);
        if (!File.Exists(path))
        {
            return null;
        }
        void Tell(string what) => problems.Add($"travel art: {path}: {what}");
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
            {
                Tell($"larger than {MaxFileBytes / 1024} KB; ignored, the standard pictures are drawn");
                return null;
            }
            using var document = JsonDocument.Parse(File.ReadAllText(path), Options);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                Tell("the top level must be an object; ignored, the standard pictures are drawn");
                return null;
            }
            if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
                || !version.TryGetInt32(out var number) || number != SupportedVersion)
            {
                Tell($"\"version\" must be {SupportedVersion} for this build (found {(root.TryGetProperty("version", out var v) ? v.GetRawText() : "none")}); "
                    + "ignored, the standard pictures are drawn");
                return null;
            }
            TerrainArt? terrain = null;
            TravellerArt? traveller = null;
            var refused = new List<string>();
            foreach (var property in root.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "version":
                        break;
                    case "terrain":
                        terrain = TerrainArt.Read(layer, property.Value, what => Tell($"\"terrain\": {what}"));
                        break;
                    case "traveller":
                        traveller = TravellerArt.Read(layer, property.Value, what => Tell($"\"traveller\": {what}"), refused.Add);
                        break;
                    default:
                        Tell($"unknown key \"{property.Name}\" ignored");
                        break;
                }
            }
            // the optional foreground masks of the taller pictures (named by nothing in the sidecar: version 1 stays as it is)
            var foreground = terrain is not null ? ForegroundMasks.Read(layer, terrain, what => problems.Add($"travel art: {what}")) : null;
            return terrain is null && traveller is null && refused.Count == 0 ? null : new TravelArt(terrain, traveller, refused, foreground);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Tell($"{e.Message}; ignored, the standard pictures are drawn");
            return null;
        }
    }

    /// <summary>
    /// The full path of <paramref name="relative"/> inside <paramref name="layer"/>; null when it is not a plain relative path that stays
    /// inside it (a root, a drive, <c>..</c>, or a path that leaves the folder are refused).
    /// </summary>
    internal static string? Inside(string layer, string relative)
    {
        relative = relative.TrimEnd('/', '\\');
        if (relative.Length == 0 || relative[0] is '/' or '\\' || relative.Contains(':', StringComparison.Ordinal)
            || relative.Replace('\\', '/').Split('/').Any(part => part is ".." or ""))
        {
            return null;
        }
        var root = Path.GetFullPath(layer);
        var full = Path.GetFullPath(Path.Combine(root, relative));
        return full.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    /// <summary>A JSON value as [a, b] of two finite numbers above 0 (whole numbers when <paramref name="whole"/>); null otherwise.</summary>
    internal static (double A, double B)? Pair(JsonElement value, bool whole, double minimum = double.Epsilon)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 2
            || Number(value[0], whole, minimum) is not { } a || Number(value[1], whole, minimum) is not { } b)
        {
            return null;
        }
        return (a, b);
    }

    /// <summary>A JSON number that is finite, at least <paramref name="minimum"/> and whole when asked; null otherwise.</summary>
    internal static double? Number(JsonElement value, bool whole, double minimum = double.Epsilon)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var n) || !double.IsFinite(n) || n < minimum
            || whole && (n != Math.Floor(n) || n > int.MaxValue))
        {
            return null;
        }
        return n;
    }
}

/// <summary>
/// The taller terrain pictures of a travel-art sidecar: in <see cref="Folder"/>, a picture for a map icon of the pack's
/// <c>PICS/</c> under the same file name (<c>MAPICONS.PIC#r1c0.winter.png</c>). Each is the standard picture's footprint
/// (<see cref="FootprintWidth"/> by <see cref="FootprintHeight"/>, the bottom of the picture) with <see cref="ExtraTop"/> more
/// rows above it, drawn so that its bottom stays the cell's bottom.
/// </summary>
public sealed class TerrainArt
{
    private readonly Dictionary<string, string> _files;

    private TerrainArt(string folder, int width, int height, int extraTop, Dictionary<string, string> files)
    {
        Folder = folder;
        FootprintWidth = width;
        FootprintHeight = height;
        ExtraTop = extraTop;
        _files = files;
    }

    /// <summary>The folder of the taller pictures (full path).</summary>
    public string Folder { get; }

    /// <summary>The width of the standard picture the taller one extends (96 for the 2x art).</summary>
    public int FootprintWidth { get; }

    /// <summary>The height of the standard picture the taller one extends (72 for the 2x art).</summary>
    public int FootprintHeight { get; }

    /// <summary>The rows added above the footprint (24 for the 2x art: a 96x96 picture).</summary>
    public int ExtraTop { get; }

    /// <summary>How many taller pictures the folder holds.</summary>
    public int Count => _files.Count;

    /// <summary>The file of the taller picture of an asset (a map icon's name in <c>PICS\</c>), null when the folder has none.</summary>
    internal string? FileOf(string assetName) => _files.GetValueOrDefault(HdPack.Key(assetName));

    /// <summary>The files of the taller pictures, as <see cref="FileOf"/> gives them (the pack's preload reads them with their size checked).</summary>
    internal IEnumerable<string> Files => _files.Values;

    /// <summary>
    /// The frame rows a cell of <paramref name="width"/> by <paramref name="height"/> is raised by: <see cref="ExtraTop"/> scaled as
    /// the footprint is; null when the cell's shape is not the footprint's or the raise is not a whole number of rows (the standard
    /// picture is then drawn).
    /// </summary>
    public int? Raise(int width, int height)
    {
        if (width <= 0 || height <= 0 || (long)width * FootprintHeight != (long)height * FootprintWidth || ExtraTop * (long)width % FootprintWidth != 0)
        {
            return null;
        }
        return (int)(ExtraTop * (long)width / FootprintWidth);
    }

    internal static TerrainArt? Read(string layer, JsonElement value, Action<string> tell)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            tell("must be an object; the standard terrain pictures are drawn");
            return null;
        }
        string? directory = null;
        (double A, double B)? footprint = null;
        double? extraTop = null;
        var valid = true;
        foreach (var key in value.EnumerateObject())
        {
            switch (key.Name)
            {
                case "directory":
                    directory = key.Value.ValueKind == JsonValueKind.String ? key.Value.GetString() : null;
                    valid &= directory is not null;
                    break;
                case "footprintPx":
                    footprint = TravelArt.Pair(key.Value, whole: true, minimum: 1);
                    valid &= footprint is not null;
                    break;
                case "extraTopPx":
                    extraTop = TravelArt.Number(key.Value, whole: true, minimum: 1);
                    valid &= extraTop is not null;
                    break;
                default:
                    tell($"unknown key \"{key.Name}\" ignored");
                    break;
            }
        }
        if (!valid || directory is null || footprint is not { } size || extraTop is not { } extra)
        {
            tell("needs \"directory\" (a folder), \"footprintPx\" ([width, height] above 0) and \"extraTopPx\" (above 0); "
                + "the standard terrain pictures are drawn");
            return null;
        }
        if (size.A > 1024 || size.B > 1024 || extra > 1024)
        {
            tell("\"footprintPx\" and \"extraTopPx\" must be at most 1024; the standard terrain pictures are drawn");
            return null;
        }
        var folder = TravelArt.Inside(layer, directory);
        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(layer));
        if (folder is null || string.Equals(Path.TrimEndingDirectorySeparator(folder), Path.Combine(root, "PICS"), StringComparison.OrdinalIgnoreCase))
        {
            // the taller pictures stay out of the standard names: an older build would squeeze a taller PICS picture into its cell
            tell($"\"directory\" \"{directory}\" must be a folder inside the pack other than PICS; the standard terrain pictures are drawn");
            return null;
        }
        if (!Directory.Exists(folder))
        {
            tell($"the folder {folder} is not there; the standard terrain pictures are drawn");
            return null;
        }
        // the folder stands for the pack's PICS\: a file MAPICONS.PIC#r1c0.png there is the taller picture of PICS\MAPICONS.PIC#r1c0
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(folder, "*.png", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            files.TryAdd(HdPack.Key("PICS/" + Path.GetRelativePath(folder, path)[..^4]), path);
        }
        return new TerrainArt(folder, (int)size.A, (int)size.B, (int)extra, files);
    }
}

/// <summary>
/// The traveller of a travel-art sidecar: an atlas of <see cref="Columns"/> walking phases (one walk cycle) by 9 rows (row 0 the
/// idle pose, rows 1..8 the game's directions north to north-west), each cell <see cref="CellWidth"/> by
/// <see cref="CellHeight"/>, the boots at (<see cref="FootX"/>, <see cref="FootY"/>) of the cell. The figure stands at
/// (<see cref="AnchorX"/>, <see cref="AnchorY"/>) of the original 13x13 marker, scaled to <see cref="Scale"/> of a marker drawn at
/// <see cref="PixelsPerUnit"/> atlas pixels to a marker pixel.
/// </summary>
public sealed record TravellerArt(
    string Atlas, int CellWidth, int CellHeight, int Columns, int Rows, double FootX, double FootY, double AnchorX, double AnchorY,
    double PixelsPerUnit, double Scale, bool Shadow)
{
    /// <summary>The rows an atlas has: the idle pose and the eight directions (the original's waiting row keeps its own frames).</summary>
    public const int AtlasRows = 9;

    /// <summary>The original marker's size the anchor is measured in.</summary>
    public const double MarkerUnits = 13;

    /// <summary>The atlas columns of one of the original's eight walking frames (4 for a 32-column atlas).</summary>
    public int ColumnsPerFrame => Columns / 8;

    internal static TravellerArt? Read(string layer, JsonElement value, Action<string> tell, Action<string> refused)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            tell("must be an object; the standard traveller is drawn");
            return null;
        }
        string? atlas = null, place = "aboveTerrain";
        (double A, double B)? cell = null, foot = null, anchor = null;
        double? columns = null, rows = null, unit = null, scale = null;
        var shadow = true;
        var valid = true;
        foreach (var key in value.EnumerateObject())
        {
            switch (key.Name)
            {
                case "atlas":
                    atlas = key.Value.ValueKind == JsonValueKind.String ? key.Value.GetString() : null;
                    valid &= atlas is not null;
                    break;
                case "cellPx": valid &= (cell = TravelArt.Pair(key.Value, whole: true, minimum: 1)) is not null; break;
                case "columns": valid &= (columns = TravelArt.Number(key.Value, whole: true, minimum: 1)) is not null; break;
                case "rows": valid &= (rows = TravelArt.Number(key.Value, whole: true, minimum: 1)) is not null; break;
                case "footPx": valid &= (foot = TravelArt.Pair(key.Value, whole: false, minimum: 0)) is not null; break;
                case "anchorIn13": valid &= (anchor = TravelArt.Pair(key.Value, whole: false, minimum: 0)) is not null; break;
                case "pixelsPerUnit": valid &= (unit = TravelArt.Number(key.Value, whole: false)) is not null; break;
                case "scalePermille": valid &= (scale = TravelArt.Number(key.Value, whole: true, minimum: 1)) is not null; break;
                case "layer":
                    place = key.Value.ValueKind == JsonValueKind.String ? key.Value.GetString() : null;
                    break;
                case "shadow":
                    if (key.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    {
                        shadow = key.Value.GetBoolean();
                    }
                    else
                    {
                        valid = false;
                    }
                    break;
                default:
                    tell($"unknown key \"{key.Name}\" ignored");
                    break;
            }
        }
        string? Why()
        {
            if (!valid || atlas is null || cell is null || columns is null || rows is null || foot is null || anchor is null || unit is null || scale is null)
            {
                return "needs \"atlas\", \"cellPx\", \"columns\", \"rows\", \"footPx\", \"anchorIn13\", \"pixelsPerUnit\" and \"scalePermille\" "
                    + "as docs/PACKS.md gives them (finite numbers, sizes above 0), and \"shadow\" true or false";
            }
            if (place != "aboveTerrain")
            {
                return $"\"layer\" must be \"aboveTerrain\" (the only placement this build draws), not \"{place}\"";
            }
            if (columns % 8 != 0 || rows != AtlasRows)
            {
                return $"the atlas must have a multiple of 8 columns (the eight walking frames) and {AtlasRows} rows, not {columns}x{rows}";
            }
            if (cell!.Value.A * columns > TravelArt.MaxAtlasSide || cell.Value.B * rows > TravelArt.MaxAtlasSide)
            {
                return $"the atlas would be larger than {TravelArt.MaxAtlasSide} pixels a side";
            }
            if (foot!.Value.A > cell.Value.A || foot.Value.B > cell.Value.B)
            {
                return "\"footPx\" must lie inside a cell";
            }
            if (anchor!.Value.A > MarkerUnits || anchor.Value.B > MarkerUnits)
            {
                return "\"anchorIn13\" must lie inside the 13x13 marker";
            }
            if (scale is < 100 or > 2000)
            {
                return "\"scalePermille\" must be 100 to 2000";
            }
            return null;
        }
        if (Why() is { } why)
        {
            tell(why + "; the standard traveller is drawn");
            return null;
        }
        var file = TravelArt.Inside(layer, atlas!);
        if (file is null || !File.Exists(file))
        {
            tell($"the atlas \"{atlas}\" is not a file inside the pack; the standard traveller is drawn");
            return null;
        }
        var (cellWidth, cellHeight) = ((int)cell!.Value.A, (int)cell.Value.B);
        try
        {
            // the size from the file's header, before any decoding
            var (width, height) = PngCodec.ReadSize(file);
            if (width != cellWidth * (int)columns! || height != cellHeight * (int)rows!)
            {
                tell($"the atlas {file} is {width}x{height}, not {cellWidth * columns}x{cellHeight * rows} ({columns}x{rows} cells of "
                    + $"{cellWidth}x{cellHeight}); the standard traveller is drawn");
                refused(file);
                return null;
            }
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            tell($"the atlas {file}: {e.Message}; the standard traveller is drawn");
            refused(file);
            return null;
        }
        return new TravellerArt(file, cellWidth, cellHeight, (int)columns!, (int)rows!, foot!.Value.A, foot.Value.B, anchor!.Value.A,
            anchor.Value.B, unit!.Value, scale!.Value / 1000.0, shadow);
    }
}

/// <summary>
/// The player's display options for a picture pack's travel art (settings <c>display.naturalTerrain</c>,
/// <c>display.smoothTravel</c>, <c>display.travellerShadow</c>): each acts only when a pack carries the art, and none of them
/// reaches the game, its saves or its recordings.
/// </summary>
/// <param name="NaturalTerrain">Taller terrain pictures drawn from their cell's bottom up (else the standard pictures).</param>
/// <param name="SmoothTravel">The traveller from the atlas, moving smoothly and drawn over the map (else the original's eight frames in the original's order).</param>
/// <param name="TravellerShadow">The traveller's ground shadow (with <paramref name="SmoothTravel"/> and a pack that allows it).</param>
/// <remarks>Also <see cref="TerrainLayering"/> (<c>display.terrainLayering</c>), set apart so that the three above keep their meaning.</remarks>
public sealed record TravelArtOptions(bool NaturalTerrain, bool SmoothTravel, bool TravellerShadow)
{
    /// <summary>
    /// Terrain layering (setting <c>display.terrainLayering</c>; off by default and in <see cref="Standard"/>): with the taller terrain
    /// pictures and the smooth traveller of one pack that has foreground masks (<see cref="ForegroundMasks"/>), the traveller walking
    /// behind a tree's, a ridge's or a roof's foot is drawn under it. Without such masks, or off, the drawing is exactly as without it.
    /// </summary>
    public bool TerrainLayering { get; init; }

    /// <summary>The defaults: everything a pack's travel art offers.</summary>
    public static TravelArtOptions Standard { get; } = new(true, true, true);

    /// <summary>All off: a pack's standard pictures only, as a build without travel art draws them.</summary>
    public static TravelArtOptions Off { get; } = new(false, false, false);
}
