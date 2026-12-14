using System.Globalization;
using Darklands.Content;
using Darklands.Content.Records;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The played mods' battle figures (release 1.3, battle seam Q1 to Q3; docs/modding/FIGURES.md): a mod's <c>figures/</c> folder holds
/// a folder per enemy type it redraws, <c>enemy-N</c> for the game's type N or the name of one of its own new types (road-robbers of
/// wayside-shrine:road-robbers), and in it one PNG per animation of the type (WKSW.png, CBSW.png, DY.png, ...). The battle draws by
/// sheet, so a folder redraws the sheets of the kind its type fights with (every type that shares the kind with it); a later mod's
/// folder wins a sheet over an earlier one's.
/// </summary>
/// <remarks>Figures are only seen: the fight is the game's (the frames are drawn over the game's animations). Not in the original.</remarks>
public static class ModFigures
{
    /// <summary>The folder at the top of a mod that holds its figures.</summary>
    public const string Folder = ModFigureFiles.Folder;

    /// <summary>The folder name of the game's type <paramref name="type"/>: <c>enemy-7</c>.</summary>
    public static string GameTypeFolder(int type) => "enemy-" + type.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Where each redrawn sheet's figures are (the folder of PNGs), from the played mods in load order; a folder that names no type,
    /// and a sheet a later mod draws over an earlier one's, are told through <paramref name="warn"/> (with the mod's id first).
    /// </summary>
    public static IReadOnlyDictionary<int, string> Sheets(IEnumerable<ModFolder> played, GameData game, Action<string, string>? warn = null)
    {
        var sheets = new Dictionary<int, (string Path, string Mod)>();
        var enm = game.Original.FileBytes("DARKLAND.ENM");
        foreach (var mod in played)
        {
            foreach (var (name, path, _) in ModFigureFiles.Of(mod.Folder))
            {
                var of = SheetsOf(name, mod.Source.Id, enm, game);
                if (of is null)
                {
                    warn?.Invoke(mod.Source.Id, $"{Folder}/{name}: names no enemy type (enemy-N for the game's type N, or one of the mod's own new types); not drawn");
                    continue;
                }
                foreach (var sheet in of)
                {
                    if (sheets.TryGetValue(sheet, out var earlier) && earlier.Mod != mod.Source.Id)
                    {
                        warn?.Invoke(mod.Source.Id, $"{Folder}/{name}: draws over the figures of {earlier.Mod} for sheet {sheet}");
                    }
                    sheets[sheet] = (path, mod.Source.Id);
                }
            }
        }
        return sheets.ToDictionary(p => p.Key, p => p.Value.Path);
    }

    /// <summary>
    /// How the program reads a PNG for the check: its size, and its palette indices when it is a palette PNG (null otherwise). Set by
    /// the hosts and the Workshop, whose PNG reader it is; null: the PNGs are not opened (only their names are checked).
    /// </summary>
    public static Func<string, (int Width, int Height, byte[]? Indices)>? ReadPng { get; set; }

    /// <summary>
    /// What the authors of the played mods' figures should know (each with its mod): a folder that names no type, a sheet another mod's
    /// figures draw over, the other game types a folder redraws with its own, a PNG that names no animation of the type, does not fit
    /// the game's grid or is the game's own figure unchanged (the game's art is not to be shipped in a mod). A figure that does not fit
    /// is not drawn (the game's is); nothing here leaves a mod out.
    /// </summary>
    public static IEnumerable<(ModFolder Mod, string Warning)> Warnings(IReadOnlyList<ModFolder> played, GameData game)
    {
        var told = new List<(ModFolder, string)>();
        Sheets(played, game, (id, line) => told.Add((played.Last(m => m.Source.Id == id), line)));
        var animations = new Content.Formats.Battles.CombatAnimations(game.Files);
        foreach (var mod in played)
        {
            foreach (var (name, _, files) in ModFigureFiles.Of(mod.Folder))
            {
                if (SheetsOf(name, mod.Source.Id, game.Original.FileBytes("DARKLAND.ENM"), game) is not { } sheets)
                {
                    continue;
                }
                if (name.StartsWith("enemy-", StringComparison.OrdinalIgnoreCase) && SharingWith(game, int.Parse(name.AsSpan(6), CultureInfo.InvariantCulture)) is { Count: > 0 } others)
                {
                    told.Add((mod, $"{Folder}/{name}: redraws the kind it fights with, so also enemy types {string.Join(", ", others)}, which fight with the same kind"));
                }
                foreach (var file in files)
                {
                    if (FileWarning(file, $"{Folder}/{name}/{Path.GetFileName(file)}", sheets, game, animations) is { } warning)
                    {
                        told.Add((mod, warning));
                    }
                }
            }
        }
        return told;
    }

    /// <summary>What is wrong with one file of a figures folder for <paramref name="sheets"/>; null when it is drawn as it is.</summary>
    private static string? FileWarning(string path, string shown, IReadOnlyList<int> sheets, GameData game, Content.Formats.Battles.CombatAnimations animations)
    {
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return $"{shown}: is not a PNG; not read";
        }
        var file = Path.GetFileNameWithoutExtension(path).ToUpperInvariant();
        var (posture, weapon) = file.StartsWith("DY", StringComparison.Ordinal) ? ("DY", "") : (file[..Math.Min(2, file.Length)], file.Length > 2 ? file[2..] : "");
        var codes = sheets.Select(s => game.Enemies.Templates[s].Image).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var games = codes.Select(c => animations.Load(c, posture, weapon)).OfType<Content.Formats.Battles.CombatAnimation>().ToList();
        if (games.Count == 0 || file is not ("DY" or { Length: > 2 }) || posture is not ("WK" or "CB" or "DY"))
        {
            return $"{shown}: names no animation of the type (its figures are {string.Join(", ", codes)}: WK or CB and a weapon's letters, or DY); not drawn";
        }
        if (ReadPng is not { } read)
        {
            return null;
        }
        (int Width, int Height, byte[]? Indices) png;
        try
        {
            png = read(path);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return $"{shown}: cannot be read ({e.Message}); the game's figure is drawn";
        }
        foreach (var grid in games.Select(Content.Formats.Battles.FigureGrid.Of))
        {
            if (grid.Problem(png.Width, png.Height, png.Indices ?? new byte[png.Width * png.Height]) is { } problem)
            {
                return $"{shown}: {problem}; the game's figure is drawn";
            }
            if (png.Indices is { } indices && indices.AsSpan().SequenceEqual(grid.Indices()))
            {
                return $"{shown}: is the game's own figure, unchanged (the template the Workshop writes): the game's art is not to be shipped in a mod";
            }
        }
        return null;
    }

    /// <summary>The game types other than <paramref name="type"/> that share its kind (a figure for it redraws them too).</summary>
    public static IReadOnlyList<int> SharingWith(GameData game, int type)
    {
        var enm = game.Original.FileBytes("DARKLAND.ENM");
        var first = EnemySheets.FirstTemplate(enm, type);
        return [.. Enumerable.Range(0, Content.Formats.Battles.EnemyCatalogueDecoder.TypeCount)
            .Where(t => t != type && EnemySheets.FirstTemplate(enm, t) == first)];
    }

    /// <summary>The sheets a figures folder named <paramref name="name"/> of mod <paramref name="mod"/> redraws; null when it names no type.</summary>
    private static IReadOnlyList<int>? SheetsOf(string name, string mod, byte[] enm, GameData game)
    {
        if (name.StartsWith("enemy-", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var type)
            && type < Content.Formats.Battles.EnemyCatalogueDecoder.TypeCount)
        {
            return EnemySheets.Of(enm, type);
        }
        var own = game.NewEnemies.FirstOrDefault(p => p.Enemy.ModId == mod && string.Equals(p.Enemy.LocalName, name, StringComparison.OrdinalIgnoreCase));
        return own is null ? null : [.. Enumerable.Range(own.FirstSheet, own.Sheets)];
    }
}
