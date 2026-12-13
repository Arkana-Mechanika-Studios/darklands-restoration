using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's formula and saint forms (release 1.3 step R4). Above a formula's fields: its page as the alchemy screen draws it
/// (mystic number, risk, ingredients and an alchemist's chance), the game's beside the mod's; the ingredients are chosen by name among
/// the 23 the bench counts. Above a saint's: its feast day as the prayer screen shows it, and the prayer's chance for members of a few
/// Virtues, the game's beside the mod's. Try brews the formula at the bench with its ingredients in the pack, or prays to the saint at
/// a city's church, on its feast day if asked. The words are the player's own game's.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the alchemist the formula page's chance is shown for, and the members the saint's chance is shown for
    internal const int ShownIntelligence = 30, ShownAlchemy = 30, ShownDivineFavor = 99;

    internal static readonly int[] ShownVirtues = [20, 40, 60, 80];

    /// <summary>The ingredients a formula's slot may hold: the items the brewing bench counts (Pure Gold to Melancholic Base).</summary>
    private static readonly IReadOnlyList<long> Ingredients =
        [.. Enumerable.Range(Core.Rules.BrewingBench.FirstIngredient, Core.Rules.BrewingBench.LastIngredient - Core.Rules.BrewingBench.FirstIngredient + 1).Select(i => (long)i)];

    /// <summary>The kind shown is the formulae.</summary>
    private bool FormulaeShown => _kind.Word == "formula";

    /// <summary>The kind shown is the saints.</summary>
    private bool SaintsShown => _kind.Word == "saint";

    // a formula's ingredient slot's item: picked by name among the ingredients
    private bool IngredientField(RecordField field) => FormulaeShown && field.Name.StartsWith("ingredient", StringComparison.Ordinal) && field.Name.EndsWith("Item", StringComparison.Ordinal);

    /// <summary>The game's layer, or with the mod's changes (the values the page holds) when <paramref name="withMod"/>.</summary>
    private GameData Layer(bool withMod) => withMod && Project is { } project ? project.Layered : _data.Original;

    /// <summary>Formula <paramref name="formula"/>'s page as the alchemy screen draws it, the game's or the mod's (the tests and the panel).</summary>
    internal IReadOnlyList<(string Label, string Words)> FormulaLines(int formula, bool withMod) =>
        FormulaSaintLines.Formula(Layer(withMod), Exe, formula, ShownIntelligence, ShownAlchemy);

    /// <summary>Saint <paramref name="saint"/>'s feast day as the prayer screen shows it, the game's or the mod's (the tests and the panel).</summary>
    internal string FeastDayLine(int saint, bool withMod) => FormulaSaintLines.FeastDay(Layer(withMod), Exe, saint);

    /// <summary>The prayer's "Success" lines for a member of Virtue <paramref name="virtue"/>, the game's or the mod's (the tests and the panel).</summary>
    internal (string Least, string Most) SuccessLines(int saint, int virtue, bool withMod) =>
        FormulaSaintLines.Success(Layer(withMod), Exe, saint, virtue, ShownDivineFavor);

    private Control FormulaPanel(int formula)
    {
        var game = FormulaLines(formula, withMod: false);
        var mod = FormulaLines(formula, withMod: true);
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Beside(game, mod));
        body.Children.Add(Words($"The chance is the batch page's, for one batch by an alchemist of Intelligence {ShownIntelligence} and Alchemy {ShownAlchemy} "
            + "without the philosopher's stone; more batches at once lower it. The number in brackets is how many of the ingredient the party carries "
            + "(here none). A formula makes the same potion whatever its numbers. The words are your game's own.", 11.5, WorkshopTheme.Faint));
        return Panel("The formula's page", body);
    }

    private Control SaintPanel(int saint)
    {
        var body = new StackPanel { Spacing = 8 };
        var lines = new List<(string, string)> { ("Feast day", FeastDayLine(saint, withMod: false)) };
        var modLines = new List<(string, string)> { ("Feast day", FeastDayLine(saint, withMod: true)) };
        foreach (var virtue in ShownVirtues)
        {
            var (least, most) = SuccessLines(saint, virtue, withMod: false);
            var (modLeast, modMost) = SuccessLines(saint, virtue, withMod: true);
            lines.Add(($"Virtue {virtue}", $"{least}  ·  {most}"));
            modLines.Add(($"Virtue {virtue}", $"{modLeast}  ·  {modMost}"));
        }
        body.Children.Add(Beside(lines, modLines));
        body.Children.Add(Words("The feast day as the prayer screen shows it under the saint's picture. Each Virtue line: the screen's \"Success\" as it opens "
            + "(the least Divine Favor offered), then with the most favor the saint takes, for a member with plenty of Divine Favor. A member below the "
            + "least favor or the least Virtue has no chance. "
            + (saint == Core.Characters.SaintTable.NeedsAWoman ? "This saint also needs an able woman in the party. " : "")
            + "The words are your game's own.", 11.5, WorkshopTheme.Faint));
        return Panel("The saint's prayer", body);
    }

    // the game's lines beside the mod's, a changed line in the accent colour (as the enemy's sheet)
    private Grid Beside(IReadOnlyList<(string Label, string Words)> game, IReadOnlyList<(string Label, string Words)> mod)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("130,330,330") };
        void Cell(Control c, int column, int line)
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 2, 12, 2);
            grid.Children.Add(c);
        }
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Cell(Words("", 11.5), 0, 0);
        Cell(Words("The game's", 11.5, WorkshopTheme.Faint), 1, 0);
        Cell(Words(Project is null ? "" : "With the mod", 11.5, WorkshopTheme.Faint), 2, 0);
        var labels = game.Select(l => l.Label).Union(mod.Select(l => l.Label)).ToList();
        for (var i = 0; i < labels.Count; i++)
        {
            var was = game.FirstOrDefault(l => l.Label == labels[i]).Words ?? "";
            var now = mod.FirstOrDefault(l => l.Label == labels[i]).Words ?? "";
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Cell(Words(labels[i], 12, WorkshopTheme.Muted), 0, i + 1);
            Cell(new TextBlock { Text = was, FontFamily = Mono, FontSize = 12.5, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, 1, i + 1);
            if (Project is not null)
            {
                Cell(new TextBlock { Text = now, FontFamily = Mono, FontSize = 12.5, TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                    Foreground = B(now == was ? WorkshopTheme.Text : WorkshopTheme.Accent) }, 2, i + 1);
            }
        }
        return grid;
    }

    // try the formula: the bench with the formula known and its ingredients in the first member's pack
    private Control FormulaTryPanel(int formula)
    {
        var batches = new ComboBox { ItemsSource = Enumerable.Range(1, 4).Select(n => $"ingredients for {n} batch(es)").ToList(), SelectedIndex = 1, MinWidth = 200 };
        var brew = WorkshopTheme.Outline(new TextBlock { Text = "Open the alchemy bench" });
        brew.Click += (_, _) => TryAlchemy(formula, batches.SelectedIndex + 1);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts the game with the mod (saved first) at the first member's alchemy bench: the member knows this formula and carries its "
                    + "ingredients as the mod leaves them. Brewing takes effect when time next passes. Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                Row(batches, brew),
            },
        };
        return Panel("Try in the game", body);
    }

    // try the saint: a prayer at a city's church, on the saint's feast day if asked
    private Control SaintTryPanel(int saint)
    {
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        var feast = new CheckBox { Content = "on its feast day", IsChecked = true };
        var pray = WorkshopTheme.Outline(new TextBlock { Text = "Pray at the church" });
        pray.Click += (_, _) => TryPrayer(saint, city.SelectedIndex, feast.IsChecked == true);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts the game with the mod (saved first) at a city's church by day, the first member knowing the saint and praying to it, on the "
                    + "saint's feast day as the mod leaves it if asked. Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                Row(Words("at", 12.5), city, feast, pray),
            },
        };
        return Panel("Try in the game", body);
    }

    /// <summary>Saves the mod, checks it, and starts the game at the bench with the formula and its ingredients (the tests and Try). Returns what happened.</summary>
    internal string TryAlchemy(int formula, int batches) =>
        Try(() => RecordsTry.Alchemy(formula, Project!.Layered.Formulas[formula].Slots, batches, Project!.Id));

    /// <summary>Saves the mod, checks it, and starts the game praying to the saint at a city's church (the tests and Try). Returns what happened.</summary>
    internal string TryPrayer(int saint, int city, bool onFeastDay) =>
        Try(() => RecordsTry.Prayer(saint, city, onFeastDay ? Project!.Layered.Saints[saint].FeastDay : null, Project!.Id));
}
