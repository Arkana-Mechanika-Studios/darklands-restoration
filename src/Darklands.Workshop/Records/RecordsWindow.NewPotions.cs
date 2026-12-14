using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's new potions (release 1.3 R5c; design note "R5c decisions"): with a mod open, under the formula form, the potions
/// the mod adds. Each is on a game potion, its base: drunk or thrown, it does what the base does, and its item record is the base's under
/// its own name, short name, value and weight. It has three formulae of its own (grades 1 to 3), which start as the base's. Each new
/// potion is also one of the mod's new items; the game numbers its formulae from 66 on. The mod's cards teach them ("teachFormula" with
/// the potion's id and a grade) and test them ("knowsFormula"); Try opens the bench with them known.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the texts of a new potion as an item, and of each of its formulae, with their labels and the most letters each holds
    private static readonly IReadOnlyList<(string Field, string Label, int Length)> NewPotionTexts =
    [
        (NewPotions.NameField, "Name", NewItems.NameLength),
        (NewPotions.ShortNameField, "Short name", NewItems.ShortNameLength),
    ];

    private static readonly IReadOnlyList<(string Field, string Label, int Length)> NewPotionGradeTexts =
    [
        (NewPotions.NameField, "Formula's name", NewPotions.FormulaNameLength),
        (NewPotions.ShortNameField, "Formula's short name", NewPotions.FormulaShortNameLength),
        (NewPotions.DescriptionField, "Description", NewPotions.DescriptionLength),
    ];

    /// <summary>
    /// Adds a new potion to the mod, named <paramref name="name"/>, on game potion <paramref name="basePotion"/> (item 95 to 116), and
    /// shows the form again (the tests and Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewPotion(string name, int basePotion)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (potion, refused) = project.AddNewPotion(name, basePotion);
        Say([refused is null ? ($"Added the new potion {potion!.Id}, on item:{basePotion.ToString(CultureInfo.InvariantCulture)}.", WorkshopTheme.Ok)
            : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModButtons();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>Sets a field of a new potion as an item (name, short name, value, weight; empty: the default). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewPotionField(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var refused = project.SetNewPotionField(id, field, text);
        ModButtons();
        return refused;
    }

    /// <summary>Sets a field of one of a new potion's formulae (grade 0 to 2). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewPotionGrade(string id, int grade, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var refused = project.SetNewPotionGrade(id, grade, field, text);
        ModButtons();
        return refused;
    }

    /// <summary>
    /// Saves the mod, checks it, and starts the game at the first member's bench knowing the new potion's formulae, with the ingredients
    /// of grade <paramref name="grade"/> (0 to 2) for <paramref name="batches"/> batches (the tests and Try). Returns what happened.
    /// </summary>
    internal string TryNewPotion(string id, int grade, int batches)
    {
        var project = Project!;
        var potion = project.AddedPotions.First(p => p.Id == id);
        return Try(() => RecordsTry.NewPotionAlchemy(id, potion.Grades[grade].Slots, batches, project.Id));
    }

    // the mod's new potions: what a new potion is, one block per potion, a way to add one (the base proposed: the potion of the formula shown)
    private Control NewPotionsPanel(int shown)
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Words("A new potion is on one of the game's potions, its base: drunk or thrown in battle, it does what the base does. "
            + "Its item is the base's under its own name, short name, value and weight, and a saved game holds the base in its place. It has "
            + "three formulae of its own, grades 1 to 3, which start as the base's: change their mystic numbers, risk and ingredients, and "
            + "give them names if you like. Each new potion is also one of the mod's new items. The game numbers new formulae from 66 on, "
            + "in load order: 20 potions in all. The game's alchemists never teach them: the mod's cards do (\"teachFormula\" with the "
            + "potion's id and a grade) and test them (\"knowsFormula\").", 11.5, WorkshopTheme.Muted));
        foreach (var potion in project.AddedPotions)
        {
            body.Children.Add(NewPotionBlock(potion));
        }

        var name = new TextBox { Watermark = "Name, like Pilgrim's draught", Width = 200, Padding = new Thickness(6, 3) };
        var basePotion = PotionBaseList(NewPotions.FirstBase + Math.Clamp(shown, 0, NewPotions.FirstFormula - 1) / NewPotions.Grades);
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new potion" });
        var why = Words("", 11, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewPotion(name.Text ?? "", NewPotions.FirstBase + basePotion.SelectedIndex) is { } refused)
            {
                why.Text = refused;
            }
        };
        body.Children.Add(Row(name, Words("on", 12.5), basePotion, add));
        body.Children.Add(why);
        var items = project.AddedItems.Count + project.AddedPotions.Count;
        return Panel("New potions", body,
            $"{project.AddedPotions.Count.ToString(CultureInfo.InvariantCulture)} of the mod, of {NewPotions.MaxCount.ToString(CultureInfo.InvariantCulture)} the played mods may add; "
            + $"with its new items, {items.ToString(CultureInfo.InvariantCulture)} of {NewItems.MaxCount.ToString(CultureInfo.InvariantCulture)} items");
    }

    // one new potion: its id and base, the notes on its base, its item's fields, its three formulae, a way out, its Try
    private Border NewPotionBlock(NewPotion potion)
    {
        var project = Project!;
        var items = project.Game.World.Items.Items;
        var baseItem = items[potion.Base];
        var why = Words("", 11, WorkshopTheme.Bad);
        var basePotion = PotionBaseList(potion.Base);
        basePotion.SelectionChanged += (_, _) =>
        {
            var chosen = NewPotions.FirstBase + basePotion.SelectedIndex;
            if (basePotion.SelectedIndex >= 0 && chosen != potion.Base)
            {
                if (project.SetNewPotionBase(potion.Id, chosen) is { } refused)
                {
                    why.Text = refused;
                    return;
                }
                ModButtons();
                ShowSelected();
            }
        };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 11.5 }, "Takes the potion out of the mod; its cards then name a potion no mod adds");
        remove.Click += (_, _) =>
        {
            project.RemoveNewPotion(potion.Id);
            Say([($"Removed the new potion {potion.Id}.", WorkshopTheme.Muted)]);
            ModButtons();
            ShowSelected();
        };

        var block = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Row(new TextBlock { Text = potion.Name, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.SemiBold }, Code(potion.Id, 11),
                    Words("on", 12.5), basePotion, remove),
            },
        };
        foreach (var note in NewPotions.BaseNotes(potion.Base))
        {
            block.Children.Add(Words("Note: " + note + ".", 11.5, WorkshopTheme.Warn));
        }

        // the potion as an item: name and short name, value and weight (the base's where empty)
        var item = FieldGrid(why);
        foreach (var (field, label, length) in NewPotionTexts)
        {
            var box = new TextBox
            {
                Text = field == NewPotions.NameField ? potion.Name : potion.ShortName ?? "",
                Width = 320,
                Padding = new Thickness(6, 3),
                Watermark = field == NewPotions.ShortNameField ? potion.AsItem.ShownShortName : "",
            };
            ToolTip.SetTip(box, $"{length.ToString(CultureInfo.InvariantCulture)} letters at most; press Enter");
            item.Add(label, box, field == NewPotions.ShortNameField ? "empty: the name's first letters" : "", t => SetNewPotionField(potion.Id, field, t));
        }
        foreach (var (field, label, own, standing) in new[]
        {
            (NewPotions.ValueField, "Value", potion.Value, baseItem.Value),
            (NewPotions.WeightField, "Weight", potion.Weight, baseItem.Weight),
        })
        {
            var shown = standing.ToString(CultureInfo.InvariantCulture);
            var box = new TextBox { Text = own?.ToString(CultureInfo.InvariantCulture) ?? "", Width = 100, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2), Watermark = shown };
            ToolTip.SetTip(box, "Press Enter; empty: the base's");
            item.Add(label, box, "the base's: " + shown, t => SetNewPotionField(potion.Id, field, t));
        }
        block.Children.Add(item.Grid);

        // its three formulae, each beside the base's
        for (var g = 0; g < NewPotions.Grades; g++)
        {
            block.Children.Add(NewPotionGradeBlock(potion, g, why));
        }
        block.Children.Add(why);

        // Try: the bench with the formulae known and one grade's ingredients
        var grade = new ComboBox { ItemsSource = Enumerable.Range(1, NewPotions.Grades).Select(n => $"grade {n}'s ingredients").ToList(), SelectedIndex = 0, MinWidth = 160 };
        var batches = new ComboBox { ItemsSource = Enumerable.Range(1, 4).Select(n => $"for {n} batch(es)").ToList(), SelectedIndex = 1, MinWidth = 130 };
        var brew = WorkshopTheme.Outline(new TextBlock { Text = "Open the alchemy bench" });
        brew.Click += (_, _) => TryNewPotion(potion.Id, grade.SelectedIndex, batches.SelectedIndex + 1);
        block.Children.Add(Row(Words("Try: the first member knows its formulae and carries", 12, WorkshopTheme.Muted), grade, batches, brew));
        return new Border
        {
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = block,
        };
    }

    // one of a new potion's formulae: its texts, mystic number and risk, and its five ingredient slots, the base's formula beside each
    private StackPanel NewPotionGradeBlock(NewPotion potion, int g, TextBlock why)
    {
        var project = Project!;
        var items = project.Game.World.Items.Items;
        var own = potion.Grades[g];
        var theirs = project.BaseFormula(potion.Base, g);
        var grid = FieldGrid(why);
        foreach (var (field, label, length) in NewPotionGradeTexts)
        {
            var text = field switch { NewPotions.NameField => own.Name, NewPotions.ShortNameField => own.ShortName, _ => own.Description };
            var description = field == NewPotions.DescriptionField;
            var box = new TextBox
            {
                Text = text ?? "",
                Width = 320,
                Padding = new Thickness(6, 3),
                TextWrapping = description ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
                Height = description ? 60 : double.NaN,
                Watermark = field switch
                {
                    NewPotions.NameField => potion.Name.Length <= NewPotions.FormulaNameLength ? potion.Name : potion.Name[..NewPotions.FormulaNameLength],
                    NewPotions.ShortNameField => potion.AsItem.ShownShortName,
                    _ => "none",
                },
            };
            ToolTip.SetTip(box, $"{length.ToString(CultureInfo.InvariantCulture)} letters at most; empty: the potion's; " + (description ? "leave the box to keep it" : "press Enter"));
            grid.Add(label, box, "", t => SetNewPotionGrade(potion.Id, g, field, t));
        }
        foreach (var (field, label, value, standing) in new[]
        {
            (NewPotions.MysticNumberField, "Mystic number", own.MysticNumber, theirs.MysticNumber),
            (NewPotions.RiskField, "Risk (0 to 2)", own.Risk, theirs.Risk),
        })
        {
            var box = new TextBox { Text = value.ToString(CultureInfo.InvariantCulture), Width = 100, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2) };
            ToolTip.SetTip(box, "Press Enter");
            grid.Add(label, box, "the base's: " + standing.ToString(CultureInfo.InvariantCulture), t => SetNewPotionGrade(potion.Id, g, field, t));
        }
        string Ingredient(Core.Items.Ingredient i) => i.Count == 0 ? "none" : $"{i.Count} x {(i.Item < items.Count ? items[i.Item].Name : "?")}";
        for (var at = 0; at < own.Slots.Count; at++)
        {
            var k = at;   // the slot, as each row's handlers keep it
            var slot = own.Slots[k];
            var n = (k + 1).ToString(CultureInfo.InvariantCulture);
            var count = new TextBox { Text = slot.Count.ToString(CultureInfo.InvariantCulture), Width = 50, Padding = new Thickness(6, 2) };
            ToolTip.SetTip(count, "Press Enter; 0 empties the slot");
            var ingredient = new ComboBox { MinWidth = 220, MaxDropDownHeight = 420 };
            foreach (var code in Ingredients)
            {
                ingredient.Items.Add(new ComboBoxItem { Content = $"{code.ToString(CultureInfo.InvariantCulture)} {items[(int)code].Name}" });
            }
            ingredient.SelectedIndex = slot.Count == 0 ? -1 : (int)(slot.Item - Ingredients[0]);
            ingredient.SelectionChanged += (_, _) =>
            {
                var chosen = (int)Ingredients[Math.Max(ingredient.SelectedIndex, 0)];
                if (ingredient.SelectedIndex >= 0 && chosen != slot.Item)
                {
                    var refused = SetNewPotionGrade(potion.Id, g, $"ingredient{n}Item", chosen.ToString(CultureInfo.InvariantCulture));
                    why.Text = refused is null ? "" : $"Ingredient {n}: {refused}";
                }
            };
            var both = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { count, ingredient } };
            grid.Add($"Ingredient {n}", both, "the base's: " + Ingredient(k < theirs.Slots.Count ? theirs.Slots[k] : default),
                t => SetNewPotionGrade(potion.Id, g, $"ingredient{n}Count", t), count);
        }
        var formula = NewPotions.FirstFormula + project.AddedPotions.ToList().IndexOf(potion) * NewPotions.Grades + g;
        return new StackPanel
        {
            Spacing = 4,
            Margin = new Thickness(0, 6, 0, 0),
            Children =
            {
                Words($"Grade {(g + 1).ToString(CultureInfo.InvariantCulture)}: formula {formula.ToString(CultureInfo.InvariantCulture)} when the mod is played alone "
                    + $"(the base's: formula {((potion.Base - NewPotions.FirstBase) * NewPotions.Grades + g).ToString(CultureInfo.InvariantCulture)})", 12.5, WorkshopTheme.Muted),
                grid.Grid,
            },
        };
    }

    // the game's potions a new potion may be on, items 95 to 116, named from the player's files
    private ComboBox PotionBaseList(int selected)
    {
        var items = Project!.Game.World.Items.Items;
        var list = new ComboBox { MinWidth = 220, MaxDropDownHeight = 420 };
        for (var code = NewPotions.FirstBase; code <= NewPotions.LastBase; code++)
        {
            list.Items.Add(new ComboBoxItem { Content = $"{code.ToString(CultureInfo.InvariantCulture)} {(code < items.Count ? items[code].Name : "")}" });
        }
        list.SelectedIndex = Math.Clamp(selected - NewPotions.FirstBase, 0, NewPotions.LastBase - NewPotions.FirstBase);
        return list;
    }

    // a grid of labelled boxes, each applied on Enter or when it is left: refused, its border turns red and `why` says why
    private static FieldRows FieldGrid(TextBlock why) => new(why);

    private sealed class FieldRows(TextBlock why)
    {
        public Grid Grid { get; } = new() { ColumnDefinitions = new ColumnDefinitions("170,330,*") };

        private int _line;

        // a row: its label, its control, a note beside it; `apply` takes the box's text (`box`: the text box inside the control, when not the control)
        public void Add(string label, Control control, string beside, Func<string, string?> apply, TextBox? box = null)
        {
            var typed = box ?? (TextBox)control;
            var last = typed.Text;
            void Apply()
            {
                if (typed.Text == last)
                {
                    return;
                }
                if (apply(typed.Text ?? "") is { } refused)
                {
                    why.Text = $"{label}: {refused}";
                    typed.BorderBrush = B(WorkshopTheme.Bad);
                    return;
                }
                last = typed.Text;
                why.Text = "";
                typed.BorderBrush = B(WorkshopTheme.Accent);
            }
            typed.AddHandler(Avalonia.Input.InputElement.KeyDownEvent, (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter && !typed.AcceptsReturn)
                {
                    Apply();
                    e.Handled = true;
                }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            typed.LostFocus += (_, _) => Apply();
            Grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            foreach (var (c, column) in new (Control, int)[] { (Words(label, 12), 0), (control, 1), (Words(beside, 11, WorkshopTheme.Faint), 2) })
            {
                Avalonia.Controls.Grid.SetColumn(c, column);
                Avalonia.Controls.Grid.SetRow(c, _line);
                c.Margin = new Thickness(0, 1, 10, 1);
                c.VerticalAlignment = column == 2 ? VerticalAlignment.Center : VerticalAlignment.Top;
                Grid.Children.Add(c);
            }
            _line++;
        }
    }
}
