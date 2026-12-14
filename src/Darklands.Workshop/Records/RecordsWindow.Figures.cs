using System.Globalization;
using Avalonia.Controls;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Records;
using Darklands.Rendering;
using Darklands.Simulation.Mods;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The enemy form's battle figures (release 1.3, battle seam Q2 and Q3; docs/modding/FIGURES.md): the type's animations, whether the
/// mod draws each anew and what the check says of it, and the button that writes the game's frames as templates to draw over.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the figures panel of the game's type `type`, under its sheet
    private Control FiguresPanel(int type)
    {
        var sheets = EnemySheets.Of(_data.Original.FileBytes("DARKLAND.ENM"), type);
        var others = ModFigures.SharingWith(_data.Original, type);
        var name = ModFigures.GameTypeFolder(type);
        var body = new StackPanel { Spacing = 6 };
        body.Children.Add(Words(
            $"A mod may draw this type anew in battle: a PNG per animation in {ModFigures.Folder}/{name}/, laid out as the game's frames (a row "
            + "per facing, a column per frame), in the game's colours. Only the pictures change: the type fights as before."
            + (others.Count == 0 ? "" : $" The battle draws by kind, so the figures are also those of the types {string.Join(", ", others)}."),
            11.5, WorkshopTheme.Muted));
        foreach (var (file, game) in RecordsProject.FigureAnimations(_data.Original, sheets))
        {
            var grid = FigureGrid.Of(game);
            var size = string.Create(CultureInfo.InvariantCulture, $"{game.FrameCount} frame(s), {grid.Width}x{grid.Height} pixels");
            body.Children.Add(Words($"{file}.png: {size}: {FigureState(Project?.FiguresFolder(name), file, grid)}", 12, WorkshopTheme.Text));
        }
        if (Project is not null)
        {
            var told = Words("", 11.5, WorkshopTheme.Muted);
            var write = WorkshopTheme.Outline(new TextBlock { Text = "Write the templates" });
            write.Click += (_, _) =>
            {
                var written = Project.WriteFigureTemplates(name, sheets);
                told.Text = written.Count == 0
                    ? "Every animation has its PNG already (none was overwritten)."
                    : $"Written: {written.Count} PNG(s) in {Project.FiguresFolder(name)}. They are the game's own frames, a starting point on "
                        + "this computer only: draw over them before the mod is shared (the check names a PNG that is still the game's).";
                ShowSelected();
            };
            body.Children.Add(Row(write));
            body.Children.Add(told);
        }
        return Panel("Battle figures", body);
    }

    /// <summary>What the mod's PNG for one animation is: none (the game's figure), the mod's, or what keeps it from being drawn.</summary>
    internal static string FigureState(string? folder, string file, FigureGrid grid)
    {
        var path = folder is null ? null : Path.Combine(folder, file + ".png");
        if (path is null || !File.Exists(path))
        {
            return "the game's";
        }
        try
        {
            var (width, height, indices) = PngCodec.ReadSizeAndIndices(path);
            if (grid.Problem(width, height, indices ?? new byte[width * height]) is { } problem)
            {
                return $"the mod's PNG {problem}: the game's is drawn";
            }
            return indices is not null && indices.AsSpan().SequenceEqual(grid.Indices())
                ? "the mod's, still the game's own frames (the template): draw over it before sharing"
                : "the mod's";
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return $"the mod's PNG cannot be read ({e.Message}): the game's is drawn";
        }
    }
}
