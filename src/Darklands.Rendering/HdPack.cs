using System.Text.Json;
using Darklands.Platform;

namespace Darklands.Rendering;

/// <summary>
/// A folder of replacement pictures, one PNG per asset, found by the asset's name
/// (<c>IndexedImage.AssetName</c>: <c>PICS\STARTSCR.PIC</c>, <c>COMMONSP.IMG#12</c>, <c>F01C.CAT/F01WKSW.IMC#3.5</c> ...).
/// </summary>
/// <remarks>
/// <para>A file is found by the name itself plus <c>.png</c>, with <c>\</c> and <c>/</c> as folders and <c>:</c> written
/// as <c>_</c>, in any letter case: <c>PICS/STARTSCR.PIC.png</c>, <c>COMMONSP.IMG#12.png</c>, <c>dropcap_D.png</c>.</para>
/// <para>An optional <c>pack.json</c> names other files: <c>{ "assets": { "PICS\\STARTSCR.PIC": "title.png" } }</c>
/// (comments and trailing commas allowed, paths relative to the pack); its entries win over the file names.</para>
/// <para>A picture replaces the whole asset: it is stretched over the asset's rectangle, so any multiple of the
/// asset's size (or none) works. Pictures are read when first asked for; a broken one is reported in
/// <see cref="Problems"/> and the asset keeps its original pixels.</para>
/// New code (replacement graphics, not part of the game).
/// </remarks>
public sealed class HdPack
{
    /// <summary>The manifest's file name inside the pack folder.</summary>
    public const string ManifestName = "pack.json";

    private static readonly JsonDocumentOptions ManifestOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private readonly Dictionary<string, string> _files;
    // the pictures read, by file path (a key names one file in a pack; the travel art's pictures share this cache)
    private readonly Dictionary<string, RgbaImage?> _loaded = new(StringComparer.Ordinal);
    private readonly List<string> _problems;
    private readonly Lock _gate = new();
    // where a problem found after the start is told as it is found (ReportProblems); none until a host asks
    private Action<string>? _later;
    // the travel art (travel-art.json) of each picture layer in load order, and the layer each key's file comes from (a key added by
    //   WithLayer: none); a picture's enhancement is only ever taken from the layer that supplied the picture (DESIGN-canopy-travel-art)
    private readonly IReadOnlyList<TravelArt?> _art;
    private readonly Dictionary<string, int> _origin;

    private HdPack(string? folder, Dictionary<string, string> files, List<string> problems, MapTiles? map = null,
        IReadOnlyList<TravelArt?>? art = null, Dictionary<string, int>? origin = null)
    {
        Folder = folder;
        _files = files;
        _problems = problems;
        Map = map ?? MapTiles.Original;
        _art = art ?? [];
        _origin = origin ?? new Dictionary<string, int>(StringComparer.Ordinal);
    }

    /// <summary>
    /// The travel map's tiles as the pack declares them (<c>"map"</c> in <c>pack.json</c>, docs/PACKS.md): the geometry the map is
    /// drawn at and how its pictures follow the seasons; the original's 16x12 with season files when the pack says nothing.
    /// </summary>
    public MapTiles Map { get; }

    /// <summary>No replacements: the frame is drawn as it is.</summary>
    public static HdPack Empty { get; } = new(null, new Dictionary<string, string>(StringComparer.Ordinal), []);

    /// <summary>The pack folder (null for <see cref="Empty"/>).</summary>
    public string? Folder { get; }

    /// <summary>How many assets have a replacement.</summary>
    public int Count => _files.Count;

    public bool IsEmpty => _files.Count == 0;

    /// <summary>What could not be read (a missing folder, a bad manifest entry, a broken picture), for the console.</summary>
    public IReadOnlyList<string> Problems
    {
        get
        {
            lock (_gate)
            {
                return [.. _problems];
            }
        }
    }

    /// <summary>
    /// The problems found so far (<see cref="Problems"/>), and from now on each new one told to <paramref name="later"/> as it is
    /// found: a travel art picture or a foreground mask is read only when first drawn, long after a host printed the pack's problems
    /// at the start. Both in one step, so a host that prints the list and passes its console misses none and tells none twice.
    /// </summary>
    public IReadOnlyList<string> ReportProblems(Action<string> later)
    {
        lock (_gate)
        {
            _later = later;
            return [.. _problems];
        }
    }

    /// <summary>A problem found, kept with the others and told where the host asked (<see cref="ReportProblems"/>); under the gate.</summary>
    private void AddProblem(string problem)
    {
        _problems.Add(problem);
        _later?.Invoke(problem);
    }

    /// <summary>The key an asset name or a file path is found by: <c>/</c> for <c>\</c>, <c>_</c> for <c>:</c>, upper case.</summary>
    public static string Key(string assetName) => assetName.Replace('\\', '/').Replace(':', '_').ToUpperInvariant();

    /// <summary>
    /// The key of a mod's own picture by the name docs/PACKS.md gives it in a pack: <c>mod:wayside-shrine/pictures/shrine.png</c> is
    /// the file <c>mod_wayside-shrine_pictures_shrine.png</c> (every <c>/</c> as <c>_</c>, the picture's own extension dropped). Null
    /// for an asset that is not a mod's.
    /// </summary>
    // Not in the original: a pack's name for a mod's picture (release 1.3, PACKS-Q1). The general rule (`/` as folders, the name
    //   plus .png: mod_wayside-shrine/pictures/shrine.png.png) still finds it, as it did before; Load says the documented name.
    public static string? ModPictureKey(string assetName)
    {
        if (!assetName.StartsWith("mod:", StringComparison.Ordinal))
        {
            return null;
        }
        var path = assetName.Replace('\\', '/');
        var lastSlash = path.LastIndexOf('/');
        var dot = path.LastIndexOf('.');
        var stem = dot > lastSlash ? path[..dot] : path;
        return stem.Replace(':', '_').Replace('/', '_').ToUpperInvariant();
    }

    // the key a file is found by for an asset: a mod's picture by its documented name first, then by the general rule
    private string? FileKey(string assetName) =>
        ModPictureKey(assetName) is { } documented && _files.ContainsKey(documented) ? documented
        : _files.ContainsKey(Key(assetName)) ? Key(assetName) : null;

    /// <summary>Indexes the folder's PNG files and its manifest (the pictures are read later).</summary>
    public static HdPack Load(string folder) => WithMapWarning(LoadLayer(folder));

    private static HdPack LoadLayer(string folder)
    {
        var problems = new List<string>();
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var full = Path.GetFullPath(folder);
        if (!Directory.Exists(full))
        {
            problems.Add($"HD pack: folder {full} not found; no replacements");
            return new HdPack(full, files, problems);
        }
        // sorted, so that two files of one key (a.png and A.PNG on a case-sensitive disk) resolve the same way every run
        foreach (var path in Directory.EnumerateFiles(full, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                var key = Key(Path.GetRelativePath(full, path)[..^4]);
                files.TryAdd(key, path);
                // a mod's picture in folders with its own extension kept (mod_<id>/pictures/<file>.png.png): found, and the
                //   documented name said (docs/PACKS.md)
                if (key.StartsWith("MOD_", StringComparison.Ordinal) && key.Contains('/', StringComparison.Ordinal)
                    && Path.GetExtension(key).Length > 0)
                {
                    problems.Add($"HD pack: {path}: a mod's picture; it is found, but its name in a pack is "
                        + $"{ModPictureKey("mod:" + key[4..])!.ToLowerInvariant()}.png (docs/PACKS.md)");
                }
            }
        }
        var manifest = Path.Combine(full, ManifestName);
        MapTiles? map = null;
        if (File.Exists(manifest))
        {
            map = ReadManifest(full, manifest, files, problems);
        }
        // the optional travel art beside the manifest (presentation only; it never declares the map's geometry)
        var art = TravelArt.Read(full, problems);
        var origin = files.Keys.ToDictionary(key => key, _ => 0, StringComparer.Ordinal);
        return new HdPack(full, files, problems, map, [art], origin) { _declaresMap = map is not null };
    }

    /// <summary>
    /// The pictures of several packs in one (packs as mods, loader question 6): the folders in order, the later winning an asset (the
    /// picture pack the settings choose first, then each played mod's). A folder that is not there is left out without a problem. The
    /// pack's <see cref="Folder"/> is the first one's.
    /// </summary>
    // Not in the original: packs as mods (release 1.3 step L2).
    public static HdPack Load(IReadOnlyList<string> folders)
    {
        if (folders.Count == 1)
        {
            return Load(folders[0]);
        }
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        var problems = new List<string>();
        var art = new List<TravelArt?>();
        var origin = new Dictionary<string, int>(StringComparer.Ordinal);
        MapTiles? map = null;
        foreach (var folder in folders.Where(Directory.Exists))
        {
            var layer = LoadLayer(folder);
            problems.AddRange(layer.Problems);
            // each key remembers the layer its winning file came from, with that layer's travel art
            art.Add(layer._art[0]);
            foreach (var (key, path) in layer._files)
            {
                files[key] = path;
                origin[key] = art.Count - 1;
            }
            // the last layer that declares a valid map wins, as a picture does (MAPTILES, packs as mods)
            if (layer._declaresMap)
            {
                map = layer.Map;
            }
        }
        return WithMapWarning(new HdPack(folders.Count > 0 ? Path.GetFullPath(folders[0]) : "", files, problems, map, art, origin));
    }

    // whether the layer's manifest declared a valid "map" (a stacked pack keeps the last one)
    private bool _declaresMap;

    /// <summary>
    /// The pack with a warning (in <see cref="Problems"/>) when it declares a bigger map tile than the original's and does not replace
    /// every map icon: those show the original scaled up (PACKS-Q6), and the warning names them for the artist.
    /// </summary>
    private static HdPack WithMapWarning(HdPack pack)
    {
        if (pack.Map.Geometry.IsOriginal)
        {
            return pack;
        }
        var missing = MapIcons.All.Where(name => !pack.Has(name)).ToList();
        if (missing.Count > 0)
        {
            const int Named = 12;
            pack._problems.Add($"HD pack: map tiles {pack.Map.Geometry.CellWidth}x{pack.Map.Geometry.CellHeight}: {missing.Count} of "
                + $"{MapIcons.All.Count()} map icons have no picture and show the original scaled up: "
                + string.Join(", ", missing.Take(Named).Select(name => Key(name) + ".png"))
                + (missing.Count > Named ? $" and {missing.Count - Named} more" : "") + " (docs/PACKS.md, \"The travel map\")");
        }
        return pack;
    }

    /// <summary>Reads the manifest's asset names into <paramref name="files"/>; returns its valid <c>map</c> (null: none, or not valid).</summary>
    private static MapTiles? ReadManifest(string folder, string manifest, Dictionary<string, string> files, List<string> problems)
    {
        MapTiles? map = null;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(manifest), ManifestOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                problems.Add($"HD pack: {manifest}: the top level must be an object; ignored");
                return null;
            }
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Name == "soundfont" || property.Name.StartsWith("card:", StringComparison.Ordinal))
                {
                    continue;   // the sound pack's keys (docs/PACKS.md), which share this file
                }
                if (property.Name is "name" or "author" or "description")
                {
                    continue;   // what the pack is, for the launcher and the Mods tab (a pack folder played as a mod, release 1.3 step L2)
                }
                if (property.Name == "map")
                {
                    // the travel map's tile size and seasons (release 1.3, PACKS-Q4/Q5/Q7)
                    map = MapTiles.Read(property.Value, problem => problems.Add($"HD pack: {manifest}: \"map\": {problem}"));
                    continue;
                }
                if (property.Name != "assets")
                {
                    problems.Add($"HD pack: {manifest}: unknown key \"{property.Name}\" ignored");
                    continue;
                }
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    problems.Add($"HD pack: {manifest}: \"assets\" must be an object of asset name: file; ignored");
                    continue;
                }
                foreach (var asset in property.Value.EnumerateObject())
                {
                    if (asset.Value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(asset.Value.GetString()))
                    {
                        problems.Add($"HD pack: {manifest}: \"{asset.Name}\" must name a file; ignored");
                        continue;
                    }
                    var path = Path.GetFullPath(Path.Combine(folder, asset.Value.GetString()!));
                    if (!File.Exists(path))
                    {
                        problems.Add($"HD pack: {manifest}: \"{asset.Name}\": {path} not found; ignored");
                        continue;
                    }
                    files[Key(asset.Name)] = path;
                }
            }
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            problems.Add($"HD pack: {manifest}: {e.Message}; manifest ignored");
            return null;
        }
        return map;
    }

    /// <summary>
    /// This pack with a layer of pictures under it (asset name and file): the large pictures of mods' cards (docs/MODS.md "Pictures",
    /// the player setting display.modPictures "full"). The pack's own files win: a picture pack may replace a mod's picture by its
    /// name too. The files are read when first asked for, as the pack's are. Without any, the pack itself.
    /// </summary>
    // New code (a mod's own pictures, no original): drawn over the 320x200 picture the game made from the same file.
    public HdPack WithLayer(IEnumerable<(string Asset, string Path)> layer)
    {
        var files = new Dictionary<string, string>(_files, StringComparer.Ordinal);
        foreach (var (asset, path) in layer)
        {
            files.TryAdd(Key(asset), path);
        }
        if (files.Count == _files.Count)
        {
            return this;
        }
        lock (_gate)
        {
            // the added pictures come from no picture layer: they never take a layer's travel art
            // (the problems found later are told where this pack's were: the travel art and its masks are shared)
            return new HdPack(Folder, files, [.. _problems], Map, _art, new Dictionary<string, int>(_origin, StringComparer.Ordinal))
            {
                _declaresMap = _declaresMap, _later = _later,
            };
        }
    }

    /// <summary>Whether the asset has a replacement file (read or not).</summary>
    public bool Has(string assetName) => FileKey(assetName) is not null;

    /// <summary>The asset's replacement picture, null when it has none or its file cannot be read.</summary>
    public RgbaImage? Find(string assetName)
    {
        return FileKey(assetName) is { } key ? Load(key, _files[key], assetName) : null;
    }

    /// <summary>
    /// Reads every picture of the pack on worker threads, so that a picture's first appearance does not wait for its
    /// file (a large PNG takes a tenth of a second). The pictures then stay in memory, as the ones read on demand do.
    /// </summary>
    /// <remarks>The travel art's pictures are read as the drawing reads them (<see cref="LoadSized"/>): one whose header gives another size
    /// than its sidecar's is refused before it is decoded and told once, whether the preload or a drawing meets it first.</remarks>
    public Task PreloadAsync() => Task.Run(() =>
    {
        var sized = SizedFiles();
        // the travel art's pictures are read below with their size checked; the ones its sidecar refused are not read at all
        var known = new HashSet<string>(sized.Select(f => Path.GetFullPath(f.Path)).Concat(_art.SelectMany(a => a?.Refused ?? []).Select(Path.GetFullPath)),
            StringComparer.OrdinalIgnoreCase);
        Parallel.ForEach(_files.Where(f => !known.Contains(Path.GetFullPath(f.Value))).OrderBy(f => f.Key, StringComparer.Ordinal),
            f => Load(f.Key, f.Value, f.Key));
        Parallel.ForEach(sized, f => LoadSized(f.Path, f.Width, f.Height, f.What));
    });

    /// <summary>
    /// The travel art's pictures with the size each must have: every layer's taller pictures and traveller atlas, under the very path
    /// string the drawing reads them by (<see cref="Taller"/>, <see cref="Atlas"/>), so that both share one cache entry.
    /// </summary>
    private List<(string Path, int Width, int Height, string What)> SizedFiles()
    {
        var sized = new List<(string, int, int, string)>();
        foreach (var art in _art)
        {
            if (art?.Terrain is { } terrain)
            {
                sized.AddRange(terrain.Files.Select(file => (file, terrain.FootprintWidth, terrain.FootprintHeight + terrain.ExtraTop, TallerPicture)));
            }
            if (art?.Traveller is { } traveller)
            {
                sized.Add((traveller.Atlas, traveller.CellWidth * traveller.Columns, traveller.CellHeight * traveller.Rows, TravellerAtlas));
            }
        }
        return sized;
    }

    // what a size problem names (the file's path is in the line too): the same words whichever reader meets the picture first
    private const string TallerPicture = "the taller picture", TravellerAtlas = "the traveller's atlas";

    /// <summary>The picture of a key, read once (outside the lock, so that a reader on another thread never waits for it).</summary>
    private RgbaImage? Load(string key, string path, string assetName)
    {
        lock (_gate)
        {
            if (_loaded.TryGetValue(path, out var known))
            {
                return known;
            }
        }
        RgbaImage? image;
        string? problem = null;
        try
        {
            image = PngCodec.Read(path);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            problem = $"HD pack: {path}: {e.Message}; {assetName} keeps its original pixels";
            image = null;
        }
        lock (_gate)
        {
            if (_loaded.TryGetValue(path, out var first))
            {
                return first;
            }
            if (problem is not null)
            {
                AddProblem(problem);
            }
            _loaded[path] = image;
            return image;
        }
    }

    // ---- the travel art (travel-art.json; New code, DESIGN-canopy-travel-art-2026-12-16) ----

    /// <summary>The travel art of the layer the asset's replacement comes from; null when it has none or the asset no replacement.</summary>
    private TravelArt? ArtOf(string assetName) =>
        FileKey(assetName) is { } key && _origin.TryGetValue(key, out var layer) && layer >= 0 && layer < _art.Count ? _art[layer] : null;

    /// <summary>
    /// The taller terrain picture of an asset name exactly as the pack resolved it (a season file's name for a season file), from the
    /// layer that supplied the asset's standard picture only, with that layer's terrain art; null when there is none, or it cannot be
    /// read or does not have the size its sidecar gives (told once). A later layer's standard picture of the same name therefore has no
    /// taller picture unless that layer brings its own.
    /// </summary>
    internal (RgbaImage Picture, TerrainArt Art)? Taller(string assetName)
    {
        if (ArtOf(assetName)?.Terrain is not { } terrain || terrain.FileOf(assetName) is not { } file)
        {
            return null;
        }
        return LoadSized(file, terrain.FootprintWidth, terrain.FootprintHeight + terrain.ExtraTop, TallerPicture) is { } picture
            ? (picture, terrain)
            : null;
    }

    /// <summary>
    /// The traveller's atlas: the one of the layer every replaced party pose comes from (null when no pose is replaced, when the poses
    /// come from more than one layer, or when that layer has no valid traveller: the standard poses are then drawn).
    /// </summary>
    internal TravellerArt? Traveller
    {
        get
        {
            int? owner = null;
            foreach (var pose in MapIcons.All.Where(name => name.StartsWith(MapIcons.PartySheet + "#", StringComparison.Ordinal)))
            {
                if (FileKey(pose) is not { } key)
                {
                    continue;
                }
                var layer = _origin.TryGetValue(key, out var l) ? l : -1;
                if (owner is { } known && known != layer)
                {
                    return null;    // a later layer overrides some poses: whose atlas they belong to is not clear, the standard poses win
                }
                owner = layer;
            }
            return owner is { } found && found >= 0 && found < _art.Count ? _art[found]?.Traveller : null;
        }
    }

    /// <summary>
    /// The foreground mask of the taller picture of an asset name exactly as the pack resolved it (<see cref="Taller"/>), for terrain
    /// layering: only when the layer that supplied the standard picture has that taller picture, a mask for it, and the very traveller
    /// <paramref name="traveller"/> being drawn (the figure and the objects that hide it come from one pack), and the mask was made
    /// for that picture's very pixels (<see cref="ForegroundMasks.MaskOf"/>); null otherwise. Unpacked on the first call only.
    /// </summary>
    internal ForegroundMask? Foreground(string assetName, TravellerArt traveller)
    {
        if (ArtOf(assetName) is not { Terrain: { } terrain, Foreground: { } masks } art || !ReferenceEquals(art.Traveller, traveller)
            || terrain.FileOf(assetName) is not { } file
            || LoadSized(file, terrain.FootprintWidth, terrain.FootprintHeight + terrain.ExtraTop, TallerPicture) is not { } picture)
        {
            return null;
        }
        return masks.MaskOf(file, picture, problem =>
        {
            lock (_gate)
            {
                AddProblem($"travel art: {problem}");
            }
        });
    }

    /// <summary>The traveller's atlas picture (read once; null when it cannot be read, told once).</summary>
    internal RgbaImage? Atlas(TravellerArt traveller) =>
        LoadSized(traveller.Atlas, traveller.CellWidth * traveller.Columns, traveller.CellHeight * traveller.Rows, TravellerAtlas);

    /// <summary>A picture of the travel art, refused (told once) when its header gives another size than its sidecar's, before decoding.</summary>
    private RgbaImage? LoadSized(string path, int width, int height, string what)
    {
        lock (_gate)
        {
            if (_loaded.TryGetValue(path, out var known))
            {
                return known is { } image && image.Width == width && image.Height == height ? image : null;
            }
        }
        try
        {
            var (w, h) = PngCodec.ReadSize(path);
            if (w != width || h != height)
            {
                lock (_gate)
                {
                    if (_loaded.TryAdd(path, null))
                    {
                        AddProblem($"travel art: {path}: {what} is {w}x{h}, not {width}x{height}; the standard picture is drawn");
                    }
                }
                return null;
            }
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            lock (_gate)
            {
                if (_loaded.TryAdd(path, null))
                {
                    AddProblem($"travel art: {path}: {e.Message}; the standard picture is drawn");
                }
            }
            return null;
        }
        return Load(path, path, what) is { } read && read.Width == width && read.Height == height ? read : null;
    }
}
