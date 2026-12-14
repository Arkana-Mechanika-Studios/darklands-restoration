using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Records;
using Darklands.Rendering;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's mod: its battle figures (release 1.3, battle seam Q2 and Q3; docs/modding/FIGURES.md). A folder per enemy type it
/// redraws (enemy-N for the game's type N, a new type's name for one of its own), a PNG per animation, laid out as the game's frames.
/// The Workshop writes the game's frames there as a template to draw over: the game's own art, a starting point on the author's
/// computer only, which the check names as long as it is unchanged.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    /// <summary>The standard 16 colours of the graphics driver (r, g, b), which the battle keeps for colours 0 to 15 but 13.</summary>
    private static readonly byte[] DriverColors =
    [
        0, 0, 0, 0, 0, 170, 0, 170, 0, 0, 170, 170, 170, 0, 0, 0, 0, 0, 170, 85, 0, 170, 170, 170,
        85, 85, 85, 85, 85, 255, 85, 255, 85, 85, 255, 255, 255, 85, 85, 255, 85, 255, 255, 255, 85, 255, 255, 255,
    ];

    /// <summary>The folder of the figures for a type: <c>enemy-N</c> for the game's type N, a new type's name for one of the mod's own.</summary>
    public string FiguresFolder(string name) => Path.Combine(Folder, ModFigures.Folder, name);

    /// <summary>
    /// The animations of <paramref name="sheets"/> by the name a figure's PNG takes (the file's name without its picture code:
    /// WKSW, CBSW, DY), each with the game's animation of the first sheet that has it.
    /// </summary>
    public static IReadOnlyList<(string Name, CombatAnimation Game)> FigureAnimations(GameData game, IReadOnlyList<int> sheets)
    {
        var animations = new CombatAnimations(game.Files);
        var found = new Dictionary<string, CombatAnimation>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in sheets.Select(s => game.Enemies.Templates[s].Image.ToUpperInvariant()).Where(c => c.Length == 3).Distinct())
        {
            if (CombatAnimations.CatalogueOf(code) is not { } catalogue || !game.Files.Exists(catalogue))
            {
                continue;
            }
            foreach (var entry in CatArchive.Decode(game.Files.Read(catalogue)).Entries.Select(e => e.Name.ToUpperInvariant()))
            {
                if (!entry.StartsWith(code, StringComparison.Ordinal) || !entry.EndsWith(".IMC", StringComparison.Ordinal) || entry.Length < 9)
                {
                    continue;
                }
                var name = entry[3..^4];
                var posture = name[..2];
                if (posture is not ("WK" or "CB" or "DY") || found.ContainsKey(name))
                {
                    continue;
                }
                if (animations.Load(code, posture, posture == "DY" ? "" : name[2..]) is { } animation)
                {
                    found[name] = animation;
                }
            }
        }
        return [.. found.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (p.Key, p.Value))];
    }

    /// <summary>
    /// Writes the game's frames of <paramref name="sheets"/> into the type's figures folder <paramref name="name"/>, a palette PNG per
    /// animation in the battle's colours (the sheet's first colour scheme in place); a PNG already there is kept. Returns the files written.
    /// </summary>
    public IReadOnlyList<string> WriteFigureTemplates(string name, IReadOnlyList<int> sheets)
    {
        var folder = FiguresFolder(name);
        Directory.CreateDirectory(folder);
        var palette = TemplatePalette(Game, sheets[0]);
        var written = new List<string>();
        foreach (var (file, animation) in FigureAnimations(Game, sheets))
        {
            var path = Path.Combine(folder, file + ".png");
            if (File.Exists(path))
            {
                continue;
            }
            var grid = FigureGrid.Of(animation);
            using (var png = File.Create(path))
            {
                PngCodec.WriteIndexed(grid.Width, grid.Height, grid.Indices(), palette, png);
            }
            written.Add(path);
        }
        return written;
    }

    /// <summary>The battle's colours for a template (r, g, b each): the driver's 16, the battlefield's on an open road, the sheet's schemes.</summary>
    private static byte[] TemplatePalette(GameData game, int sheet)
    {
        var palette = new byte[768];
        DriverColors.CopyTo(palette, 0);
        foreach (var (index, rgb) in BattlePalette.Colors(game.Files.Read("COMNCLRS.DAT"), game.Files.Read("BKGNDPAL.DAT"), 0, new byte[120]))
        {
            (palette[3 * index], palette[3 * index + 1], palette[3 * index + 2]) = (rgb.R, rgb.G, rgb.B);
        }
        var schemes = EnemyPalettes.Load(game.Files);
        var template = game.Enemies.Templates[sheet];
        for (var p = template.FirstPalette; p >= 0 && p < template.FirstPalette + Math.Max(1, (int)template.PalettesPerScheme) && p < schemes.Count; p++)
        {
            var first = schemes.FirstColor(p);
            var colors = schemes.Colors(p);
            for (var k = 0; k < 16 && first + k < 256; k++)
            {
                for (var c = 0; c < 3; c++)
                {
                    palette[3 * (first + k) + c] = BattlePalette.Expand(colors[3 * k + c]);
                }
            }
        }
        return palette;
    }
}
