using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's new enemy types (release 1.3 R5a; design note "R5a decisions"): with a mod open, under the enemy form, the types
/// the mod adds. Each is a game type, its base, with copies of the base's sheets of its own: it looks and fights as the base (the weapons
/// it may carry, missiles, spells), under the mod's name, with the numbers the mod sets on every sheet or on one variant's. Another mod's
/// change to the base does not reach it. The game numbers new types from 82 and their sheets from 71 (185 sheets in all). Try fights a
/// band of it in the real game; the mod's cards fight it by its id.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the sheet each new type's block shows and sets numbers on: null every sheet, else a variant (1 the first)
    private readonly Dictionary<string, int?> _newEnemyScope = [];

    /// <summary>
    /// Adds a new enemy type to the mod, named <paramref name="name"/>, copying game type <paramref name="baseType"/>, and shows the form
    /// again (the tests and Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewEnemy(string name, int baseType)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (enemy, refused) = project.AddNewEnemy(name, baseType);
        Say([refused is null ? ($"Added the new enemy type {enemy!.Id}, a copy of enemy:{baseType.ToString(CultureInfo.InvariantCulture)}.", WorkshopTheme.Ok)
            : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModButtons();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>
    /// Sets a number of new type <paramref name="id"/> on every sheet (<paramref name="variant"/> null) or on one variant's, to the text
    /// typed (empty: the base's). Returns why it was refused, or null (the tests and the boxes).
    /// </summary>
    internal string? SetNewEnemyField(string id, string field, int? variant, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        if (RecordCatalogue.Kind("enemy")!.Field(field) is not { Spot: not null } known)
        {
            return $"an enemy has no number \"{field}\"";
        }
        long? value = null;
        if (text.Trim().Length > 0)
        {
            if (!long.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            {
                return "type a whole number";
            }
            value = number;
        }
        var refused = project.SetNewEnemyField(id, known, variant, value);
        ModButtons();
        return refused;
    }

    /// <summary>Saves the mod, checks it, and starts the game in a battle against a band of a new type (the tests and Try). Returns what happened.</summary>
    internal string TryNewEnemy(string id, int quality, int count) => Try(() => RecordsTry.Battle(id, quality, count, Project!.Id));

    // the mod's new types: what a new type is, one block per type, a way to add one (the base proposed: the type shown)
    private Control NewEnemiesPanel(int shown)
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Words("A new enemy type is one of the game's types, its base, with sheets of its own: copies of the base's sheets, one per "
            + "variant. It looks and fights as the base does (its figures and colours, the weapons it may carry, missiles and spells), under the "
            + "mod's name and with the numbers the mod sets, on every sheet or on one variant's. Another mod that changes the base does not change "
            + "it. The game numbers new types from 82 on, in load order; their sheets may number 185 in all. The game's own encounters never "
            + "bring them: the mod's cards fight them (a battle page's \"enemy\" with the type's id).", 11.5, WorkshopTheme.Muted));
        foreach (var enemy in project.AddedEnemies)
        {
            body.Children.Add(NewEnemyBlock(enemy));
        }

        var name = new TextBox { Watermark = "Name, like Road robber", Width = 200, Padding = new Thickness(6, 3) };
        var baseType = BaseList(shown);
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new enemy type" });
        var why = Words("", 11, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewEnemy(name.Text ?? "", baseType.SelectedIndex) is { } refused)
            {
                why.Text = refused;
            }
        };
        body.Children.Add(Row(name, Words("a copy of", 12.5), baseType, add));
        body.Children.Add(why);
        return Panel("New enemy types", body,
            $"{project.AddedEnemies.Count} of the mod, {project.SheetsTaken.ToString(CultureInfo.InvariantCulture)} sheet(s) of {NewEnemies.MaxSheets.ToString(CultureInfo.InvariantCulture)}");
    }

    // one new type: its name, id and base, the sheet its numbers go on, its numbers in boxes (empty: the base's), a way out, and its Try
    private Border NewEnemyBlock(NewEnemy enemy)
    {
        var project = Project!;
        var kind = RecordCatalogue.Kind("enemy")!;
        var variants = project.SheetsOf(enemy.Base);
        var scope = _newEnemyScope.TryGetValue(enemy.Id, out var s) && (s is null || s <= variants) ? s : null;
        var why = Words("", 11, WorkshopTheme.Bad);

        var name = new TextBox { Text = enemy.Name, Width = 200, Padding = new Thickness(6, 3) };
        ToolTip.SetTip(name, $"The type's name, {NewEnemies.NameLength.ToString(CultureInfo.InvariantCulture)} letters at most; press Enter");
        void Rename()
        {
            if (name.Text == enemy.Name)
            {
                return;
            }
            if (Project?.SetNewEnemyName(enemy.Id, name.Text ?? "") is { } refused)
            {
                why.Text = $"Name: {refused}";
                return;
            }
            ModButtons();
            ShowSelected();
        }
        name.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Avalonia.Input.Key.Enter)
            {
                Rename();
                e.Handled = true;
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        name.LostFocus += (_, _) => Rename();

        var baseType = BaseList(enemy.Base);
        baseType.SelectionChanged += (_, _) =>
        {
            if (baseType.SelectedIndex >= 0 && baseType.SelectedIndex != enemy.Base)
            {
                if (project.SetNewEnemyBase(enemy.Id, baseType.SelectedIndex) is { } refused)
                {
                    why.Text = refused;
                    return;
                }
                ModButtons();
                ShowSelected();
            }
        };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 11.5 }, "Takes the type out of the mod; its cards then name a type no mod adds");
        remove.Click += (_, _) =>
        {
            project.RemoveNewEnemy(enemy.Id);
            Say([($"Removed the new enemy type {enemy.Id}.", WorkshopTheme.Muted)]);
            ModButtons();
            ShowSelected();
        };

        // which sheet the boxes set: every sheet, or one variant's (the band's quality picks it)
        var choices = new List<string> { variants == 1 ? "its one sheet" : $"every sheet (all {variants.ToString(CultureInfo.InvariantCulture)})" };
        choices.AddRange(variants == 1 ? [] : Enumerable.Range(1, variants).Select(v => $"variant {v.ToString(CultureInfo.InvariantCulture)} only"));
        var pick = new ComboBox { ItemsSource = choices, SelectedIndex = scope ?? 0, MinWidth = 200 };
        pick.SelectionChanged += (_, _) =>
        {
            var chosen = pick.SelectedIndex <= 0 ? (int?)null : pick.SelectedIndex;
            if (chosen != scope)
            {
                _newEnemyScope[enemy.Id] = chosen;
                ShowSelected();
            }
        };

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("190,110,*") };
        var line = 0;
        foreach (var field in kind.Fields.Where(f => f.Spot is not null))
        {
            var own = RecordsProject.NewEnemyValue(enemy, field, scope);
            var everySheet = scope is null ? null : RecordsProject.NewEnemyValue(enemy, field, null);
            var standing = everySheet ?? project.BaseValue(enemy, field, scope);
            var box = new TextBox { Text = own?.ToString(CultureInfo.InvariantCulture) ?? "", Width = 100, Padding = new Thickness(6, 2), Watermark = field.Spot!.Show(standing) };
            ToolTip.SetTip(box, "Press Enter; empty: " + (everySheet is null ? "the base's" : "the value of every sheet"));
            var last = box.Text;
            void Apply()
            {
                if (box.Text == last)
                {
                    return;
                }
                if (SetNewEnemyField(enemy.Id, field.Name, scope, box.Text ?? "") is { } refused)
                {
                    why.Text = $"{field.Label}: {refused}";
                    box.BorderBrush = B(WorkshopTheme.Bad);
                    return;
                }
                last = box.Text;
                why.Text = "";
                box.BorderBrush = B(WorkshopTheme.Accent);
            }
            box.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    Apply();
                    e.Handled = true;
                }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            box.LostFocus += (_, _) => Apply();
            // an item's number with its name from the player's files
            var beside = (everySheet is null ? "the base's: " : "every sheet's: ") + field.Spot.Show(standing)
                + (field.Spot.IsItem && standing >= 0 && standing < project.Game.World.Items.Items.Count ? $" ({project.Game.World.Items.Items[(int)standing].Name})" : "");
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            foreach (var (c, column) in new (Control, int)[] { (Words(field.Label, 12), 0), (box, 1), (Words(beside, 11, WorkshopTheme.Faint), 2) })
            {
                Grid.SetColumn(c, column);
                Grid.SetRow(c, line);
                c.Margin = new Thickness(0, 1, 10, 1);
                c.VerticalAlignment = VerticalAlignment.Center;
                fields.Children.Add(c);
            }
            line++;
        }

        // Try: a band of it on the road, at a quality (its variant) and a size
        var quality = new ComboBox
        {
            ItemsSource = Enumerable.Range(1, variants).Select(v => $"quality {v} (variant {v})").ToList(),
            SelectedIndex = Math.Clamp((scope ?? variants) - 1, 0, variants - 1),
            MinWidth = 170,
        };
        var count = new ComboBox { ItemsSource = Enumerable.Range(1, 8).Select(n => $"{n} of them").ToList(), SelectedIndex = 3, MinWidth = 110 };
        var fight = WorkshopTheme.Outline(new TextBlock { Text = "Fight a band" });
        fight.Click += (_, _) => TryNewEnemy(enemy.Id, quality.SelectedIndex + 1, count.SelectedIndex + 1);

        return new Border
        {
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    Row(name, Code(enemy.Id, 11), Words("a copy of", 12.5), baseType, remove),
                    Words($"{variants.ToString(CultureInfo.InvariantCulture)} sheet(s) of its own.", 11.5, WorkshopTheme.Muted),
                    Row(Words("The numbers below go on", 12.5), pick),
                    fields,
                    why,
                    Row(Words("Try: on the road against", 12, WorkshopTheme.Muted), count, quality, fight),
                },
            },
        };
    }

    // the game's types a new type may copy, by number, with the sheets a copy takes
    private ComboBox BaseList(int selected)
    {
        var project = Project!;
        var types = project.Game.Enemies.Types;
        var list = new ComboBox { MinWidth = 260, MaxDropDownHeight = 420 };
        for (var t = 0; t < NewEnemies.FirstType; t++)
        {
            var sheets = project.SheetsOf(t);
            list.Items.Add(new ComboBoxItem
            {
                Content = $"{t.ToString(CultureInfo.InvariantCulture)} {types[t].Name} ({sheets.ToString(CultureInfo.InvariantCulture)} sheet{(sheets == 1 ? "" : "s")})",
            });
        }
        list.SelectedIndex = Math.Clamp(selected, 0, NewEnemies.FirstType - 1);
        return list;
    }
}
