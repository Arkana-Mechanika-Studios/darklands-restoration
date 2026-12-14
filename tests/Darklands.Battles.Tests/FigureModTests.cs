using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.Graphics;
using Darklands.Content.Records;
using Darklands.Presentation.Battles;
using Darklands.Rendering;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's battle figures (release 1.3, battle seam Q1 to Q3; design note DESIGN-battle-seam): a PNG per animation file of an enemy
/// type, laid out as the game's frames (a row per facing, a column per frame), drawn over the game's animation with every rule value
/// the game's; a folder per type, enemy-N for the game's type N or a new type's name; a later mod wins a sheet.
/// </summary>
public sealed class FigureModTests
{
    /// <summary>The first enemy animation of the game's E00C catalogue (a walking file).</summary>
    private static CombatAnimation? FirstEnemyAnimation(GameFiles files, out string code, out string file)
    {
        var name = CatArchive.Decode(files.Read("E00C.CAT")).Entries
            .Select(e => e.Name.ToUpperInvariant())
            .First(n => n.Length == 11 && n[3..5] == "WK" && n.EndsWith(".IMC", StringComparison.Ordinal));
        (code, file) = (name[..3], name[3..^4]);
        return new CombatAnimations(files).Load(code, "WK", file[2..]);
    }

    /// <summary>The grid of the game's frames gives the same frames back, and every rule value of the animation stays.</summary>
    [Fact]
    public void TheGridOfTheGamesFramesGivesThemBackUnchanged()
    {
        if (GameFolder.Files is not { } files || FirstEnemyAnimation(files, out _, out _) is not { } game)
        {
            return;
        }
        var grid = FigureGrid.Of(game);
        var indices = grid.Indices();
        Assert.Null(grid.Problem(grid.Width, grid.Height, indices));
        var redrawn = grid.Redrawn(indices);
        Assert.Equal(indices, FigureGrid.Of(redrawn).Indices());
        Assert.Equal(game.Header, redrawn.Header);
        Assert.Equal(game.StepX, redrawn.StepX);
        Assert.Equal(game.Widths, redrawn.Widths);
        Assert.Equal(game.FootX, redrawn.FootX);
        Assert.Equal((game.Height, game.FrameCount, game.BaseY), (redrawn.Height, redrawn.FrameCount, redrawn.BaseY));
    }

    /// <summary>A picture of another size, or with a pixel outside a facing's box, is refused with what is wrong.</summary>
    [Fact]
    public void TheGridRefusesAnotherSizeOrAPixelOutsideAFacingsBox()
    {
        if (GameFolder.Files is not { } files || FirstEnemyAnimation(files, out _, out _) is not { } game)
        {
            return;
        }
        var grid = FigureGrid.Of(game);
        Assert.Contains("the game's figure is", grid.Problem(grid.Width + 1, grid.Height, new byte[(grid.Width + 1) * grid.Height]));
        var narrow = Enumerable.Range(0, 8).First(f => grid.FacingWidths[f] < grid.CellWidth);
        var indices = new byte[grid.Width * grid.Height];
        indices[narrow * grid.CellHeight * grid.Width + grid.CellWidth - 1] = 7;
        Assert.Contains($"outside the box of facing {narrow}", grid.Problem(grid.Width, grid.Height, indices));
    }

    /// <summary>
    /// A figures folder names the sheets it redraws: enemy-7 the kind the Bandit fights with, a new type's name its own sheets; a
    /// folder that names no type is told and not drawn; a later mod wins a sheet and is told.
    /// </summary>
    [Fact]
    public void FiguresFoldersNameTheSheetsTheyRedraw()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shrine = Path.Combine(TempCopies.Create("darklands-figures-"), "wayside-shrine");
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        CopyFolder(Path.Combine(root!.FullName, "docs", "mods", "wayside-shrine"), shrine);
        foreach (var name in new[] { "enemy-7", "road-robbers", "nothing" })
        {
            Directory.CreateDirectory(Path.Combine(shrine, ModFigures.Folder, name));
            File.WriteAllBytes(Path.Combine(shrine, ModFigures.Folder, name, "WKSW.png"), []);
        }
        var later = Path.Combine(TempCopies.Create("darklands-figures-"), "later");
        Directory.CreateDirectory(Path.Combine(later, ModFigures.Folder, "enemy-7"));
        File.WriteAllBytes(Path.Combine(later, ModFigures.Folder, "enemy-7", "WKSW.png"), []);
        File.WriteAllText(Path.Combine(later, ModFolders.ManifestName), """{ "name": "later", "version": "1" }""");
        var set = ModSet.Load([ModFolders.Read(shrine), ModFolders.Read(later)], game: GameData.For(files).Original);
        var game = GameData.With(files, set.Records);
        var told = new List<string>();
        var sheets = ModFigures.Sheets(set.Played, game, (mod, line) => told.Add($"{mod}: {line}"));

        var bandit = EnemySheets.Of(game.Original.FileBytes("DARKLAND.ENM"), 7);
        var robbers = game.NewEnemies.Single(p => p.Enemy.LocalName == "road-robbers");
        Assert.All(bandit, s => Assert.EndsWith(Path.Combine("later", ModFigures.Folder, "enemy-7"), sheets[s]));
        Assert.All(Enumerable.Range(robbers.FirstSheet, robbers.Sheets), s => Assert.EndsWith("road-robbers", sheets[s]));
        Assert.Equal(bandit.Count + robbers.Sheets, sheets.Count);
        Assert.Contains(told, t => t.StartsWith("wayside-shrine: figures/nothing: names no enemy type", StringComparison.Ordinal));
        Assert.Contains(told, t => t.StartsWith("later: figures/enemy-7: draws over the figures of wayside-shrine", StringComparison.Ordinal));
        Assert.Contains("pictures", set.Played.Single(m => m.Source.Id == "later").Kinds);
    }

    /// <summary>
    /// The battle draws a sheet's figure from the mod's palette PNG: the game's frames with the mod's pixels, every rule value the
    /// game's; a PNG that does not fit is told once and the game's figure is drawn; another sheet keeps the game's.
    /// </summary>
    [Fact]
    public void TheBattleDrawsTheModsFramesOverTheGamesAnimation()
    {
        if (GameFolder.Files is not { } files || FirstEnemyAnimation(files, out _, out var file) is not { } game)
        {
            return;
        }
        var folder = TempCopies.Create("darklands-figures-");
        var grid = FigureGrid.Of(game);
        var indices = grid.Indices();
        var pixel = Array.FindIndex(indices, i => i != 0);
        indices[pixel] = (byte)(indices[pixel] == 9 ? 10 : 9);
        var palette = new byte[768];
        using (var png = File.Create(Path.Combine(folder, file + ".png")))
        {
            PngCodec.WriteIndexed(grid.Width, grid.Height, indices, palette, png);
        }
        using (var png = File.Create(Path.Combine(folder, "DY.png")))
        {
            PngCodec.WriteIndexed(3, 3, new byte[9], palette, png);
        }
        BattleFigures.ReadIndexed = path => PngCodec.ReadIndexed(File.ReadAllBytes(path));
        var told = new List<string>();
        var figures = new BattleFigures(new Dictionary<int, string> { [40] = folder }, told.Add);

        var drawn = figures.Drawn(40, file, game, _ => 0);
        Assert.Equal(indices, FigureGrid.Of(drawn).Indices());
        Assert.Equal(game.Header, drawn.Header);
        Assert.Same(game, figures.Drawn(41, file, game, _ => 0));
        Assert.Same(game, figures.Drawn(40, "DY", game, _ => 0));
        Assert.Same(game, figures.Drawn(40, "DY", game, _ => 0));
        Assert.Single(told, t => t.Contains("DY.png is 3x3 pixels", StringComparison.Ordinal));
        Assert.Same(game, figures.Drawn(40, "CBSW", game, _ => 0));
    }

    /// <summary>
    /// The check tells a figure's author what will not be drawn as made, and leaves the mod in: a PNG that names no animation, one of
    /// another size, the game's own figure unchanged (the template), and the other game types a folder redraws with its own.
    /// </summary>
    [Fact]
    public void TheCheckTellsWhatIsWrongWithAModsFigures()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files).Original;
        var sheet = EnemySheets.Of(game.FileBytes("DARKLAND.ENM"), 7)[0];
        var code = game.Enemies.Templates[sheet].Image.ToUpperInvariant();
        var catalogue = CatArchive.Decode(files.Read(CombatAnimations.CatalogueOf(code)!));
        var walk = catalogue.Entries.Select(e => e.Name.ToUpperInvariant()).First(n => n.StartsWith(code + "WK", StringComparison.Ordinal))[3..^4];
        var animation = new CombatAnimations(files).Load(code, "WK", walk[2..])!;
        var grid = FigureGrid.Of(animation);
        var mod = Path.Combine(TempCopies.Create("darklands-figures-"), "redrawn");
        var folder = Path.Combine(mod, ModFigures.Folder, "enemy-7");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(mod, ModFolders.ManifestName), """{ "name": "redrawn", "version": "1" }""");
        using (var png = File.Create(Path.Combine(folder, walk + ".png")))
        {
            PngCodec.WriteIndexed(grid.Width, grid.Height, grid.Indices(), new byte[768], png);
        }
        using (var png = File.Create(Path.Combine(folder, "DY.png")))
        {
            PngCodec.WriteIndexed(2, 2, new byte[4], new byte[768], png);
        }
        File.WriteAllBytes(Path.Combine(folder, "ZZ.png"), []);
        ModFigures.ReadPng = PngCodec.ReadSizeAndIndices;

        var set = ModSet.Load([ModFolders.Read(mod)], game: game);
        var warnings = set.Played.Single().Warnings;
        Assert.Contains(warnings, w => w.StartsWith($"figures/enemy-7/{walk}.png: is the game's own figure, unchanged", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("figures/enemy-7/DY.png: is 2x2 pixels", StringComparison.Ordinal));
        Assert.Contains(warnings, w => w.StartsWith("figures/enemy-7/ZZ.png: names no animation of the type", StringComparison.Ordinal));
        var others = ModFigures.SharingWith(game, 7);
        Assert.Equal(others.Count > 0, warnings.Any(w => w.StartsWith("figures/enemy-7: redraws the kind it fights with", StringComparison.Ordinal)));
    }

    private static void CopyFolder(string from, string to)
    {
        foreach (var path in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }
    }
}
