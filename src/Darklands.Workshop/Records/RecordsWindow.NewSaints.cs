using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's new saints (release 1.3 R5b; design note "R5b decisions"): with a mod open, under the saint form, the saints the
/// mod adds. Each is on a game saint, its base: a prayer to it does what a prayer to the base does, under the base's conditions; the mod
/// gives its name, short name, description, picture and the numbers it changes (the base's where it sets none). The game numbers new
/// saints from 136, 24 in all. The mod's cards teach them ("teachSaint" with the saint's id) and test them ("knows"); Try prays to one
/// at a city's church.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the texts of a new saint typed in a box, with their labels and the most letters each holds
    private static readonly IReadOnlyList<(string Field, string Label, int Length)> NewSaintTexts =
    [
        (NewSaints.NameField, "Name", NewSaints.NameLength),
        (NewSaints.ShortNameField, "Short name", NewSaints.ShortNameLength),
        (NewSaints.DescriptionField, "Description", NewSaints.DescriptionLength),
    ];

    // the numbers of a new saint, with their labels (in the saints' record order)
    private static readonly IReadOnlyList<(string Field, string Label)> NewSaintNumbers =
    [
        (NewSaints.FeastDayField, "Feast day (1 to 364)"),
        (NewSaints.BackgroundField, "Picture (0 to 13)"),
        (NewSaints.MinFavorField, "Least Divine Favor"),
        (NewSaints.MaxFavorField, "Most Divine Favor"),
        (NewSaints.MinVirtueField, "Least Virtue"),
        (NewSaints.BaseChanceField, "Base chance"),
    ];

    /// <summary>
    /// Adds a new saint to the mod, named <paramref name="name"/>, on game saint <paramref name="baseSaint"/>, and shows the form again
    /// (the tests and Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewSaint(string name, int baseSaint)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (saint, refused) = project.AddNewSaint(name, baseSaint);
        Say([refused is null ? ($"Added the new saint {saint!.Id}, praying as saint:{baseSaint.ToString(CultureInfo.InvariantCulture)}.", WorkshopTheme.Ok)
            : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModButtons();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>Sets a text of a new saint (name, short name, description; empty: the default). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewSaintText(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var refused = project.SetNewSaintText(id, field, text);
        ModButtons();
        return refused;
    }

    /// <summary>Sets a number of a new saint to the text typed (empty: the base's). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewSaintNumber(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        int? value = null;
        if (text.Trim().Length > 0)
        {
            if (!int.TryParse(text.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            {
                return "type a whole number";
            }
            value = number;
        }
        var refused = project.SetNewSaintNumber(id, field, value);
        ModButtons();
        return refused;
    }

    /// <summary>Saves the mod, checks it, and starts the game praying to a new saint at a city's church (the tests and Try). Returns what happened.</summary>
    internal string TryNewSaint(string id, int city, bool onFeastDay)
    {
        var project = Project!;
        var number = project.Layered.NewRecordCode("saint", id);
        return Try(() => RecordsTry.Prayer(id, city, onFeastDay && number is { } n ? project.Layered.Saints[n].FeastDay : null, project.Id));
    }

    // the mod's new saints: what a new saint is, one block per saint, a way to add one (the base proposed: the saint shown)
    private Control NewSaintsPanel(int shown)
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Words("A new saint is on one of the game's saints, its base: a prayer to it does what a prayer to the base does, under "
            + "the base's own conditions (a saint some prayers need a woman for keeps that). The mod gives its name, short name and "
            + "description, one of the prayer screen's pictures, and its numbers (feast day, Divine Favor, Virtue, base chance); the rest is "
            + "the base's. The game numbers new saints from 136 on, in load order, 24 in all. The game's monasteries and cards never teach "
            + "them: the mod's cards do (\"teachSaint\" with the saint's id) and test them (\"knows\").", 11.5, WorkshopTheme.Muted));
        foreach (var saint in project.AddedSaints)
        {
            body.Children.Add(NewSaintBlock(saint));
        }

        var name = new TextBox { Watermark = "Name, like St. Wayfarer", Width = 200, Padding = new Thickness(6, 3) };
        var baseSaint = SaintBaseList(shown);
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new saint" });
        var why = Words("", 11, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewSaint(name.Text ?? "", baseSaint.SelectedIndex) is { } refused)
            {
                why.Text = refused;
            }
        };
        body.Children.Add(Row(name, Words("praying as", 12.5), baseSaint, add));
        body.Children.Add(why);
        return Panel("New saints", body,
            $"{project.AddedSaints.Count.ToString(CultureInfo.InvariantCulture)} of the mod, of {NewSaints.MaxCount.ToString(CultureInfo.InvariantCulture)} the played mods may add");
    }

    // one new saint: its id and base, the notes on its base, its texts and numbers in boxes (empty: the default), a way out, its Try
    private Border NewSaintBlock(NewSaint saint)
    {
        var project = Project!;
        var why = Words("", 11, WorkshopTheme.Bad);
        var baseSaint = SaintBaseList(saint.Base);
        baseSaint.SelectionChanged += (_, _) =>
        {
            if (baseSaint.SelectedIndex >= 0 && baseSaint.SelectedIndex != saint.Base)
            {
                if (project.SetNewSaintBase(saint.Id, baseSaint.SelectedIndex) is { } refused)
                {
                    why.Text = refused;
                    return;
                }
                ModButtons();
                ShowSelected();
            }
        };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 11.5 }, "Takes the saint out of the mod; its cards then name a saint no mod adds");
        remove.Click += (_, _) =>
        {
            project.RemoveNewSaint(saint.Id);
            Say([($"Removed the new saint {saint.Id}.", WorkshopTheme.Muted)]);
            ModButtons();
            ShowSelected();
        };

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("170,330,*") };
        var line = 0;
        void Field(string label, TextBox box, string beside, Func<string, string?> apply)
        {
            var last = box.Text;
            void Apply()
            {
                if (box.Text == last)
                {
                    return;
                }
                if (apply(box.Text ?? "") is { } refused)
                {
                    why.Text = $"{label}: {refused}";
                    box.BorderBrush = B(WorkshopTheme.Bad);
                    return;
                }
                last = box.Text;
                why.Text = "";
                box.BorderBrush = B(WorkshopTheme.Accent);
            }
            box.AddHandler(KeyDownEvent, (_, e) =>
            {
                if (e.Key == Avalonia.Input.Key.Enter && !box.AcceptsReturn)
                {
                    Apply();
                    e.Handled = true;
                }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            box.LostFocus += (_, _) => Apply();
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            foreach (var (c, column) in new (Control, int)[] { (Words(label, 12), 0), (box, 1), (Words(beside, 11, WorkshopTheme.Faint), 2) })
            {
                Grid.SetColumn(c, column);
                Grid.SetRow(c, line);
                c.Margin = new Thickness(0, 1, 10, 1);
                c.VerticalAlignment = column == 2 ? VerticalAlignment.Center : VerticalAlignment.Top;
                fields.Children.Add(c);
            }
            line++;
        }
        foreach (var (field, label, length) in NewSaintTexts)
        {
            var text = field switch
            {
                NewSaints.NameField => saint.Name,
                NewSaints.ShortNameField => saint.ShortName,
                _ => saint.Description,
            };
            var description = field == NewSaints.DescriptionField;
            var box = new TextBox
            {
                Text = text ?? "",
                Width = 320,
                Padding = new Thickness(6, 3),
                TextWrapping = description ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
                Height = description ? 90 : double.NaN,
                Watermark = field switch { NewSaints.ShortNameField => saint.ShownShortName, NewSaints.DescriptionField => "none", _ => "" },
            };
            ToolTip.SetTip(box, $"{length.ToString(CultureInfo.InvariantCulture)} letters at most; " + (description ? "leave the box to keep it" : "press Enter"));
            Field(label, box, field == NewSaints.ShortNameField ? "empty: the name's first letters" : "", t => SetNewSaintText(saint.Id, field, t));
        }
        foreach (var (field, label) in NewSaintNumbers)
        {
            var own = saint.Numbers.TryGetValue(field, out var set) ? set.ToString(CultureInfo.InvariantCulture) : "";
            var standing = project.BaseNumber(saint.Base, field).ToString(CultureInfo.InvariantCulture);
            var box = new TextBox { Text = own, Width = 100, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 2), Watermark = standing };
            ToolTip.SetTip(box, "Press Enter; empty: the base's");
            Field(label, box, "the base's: " + standing, t => SetNewSaintNumber(saint.Id, field, t));
        }

        // Try: a prayer at a city's church, on its feast day if asked
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        var feast = new CheckBox { Content = "on its feast day", IsChecked = true };
        var pray = WorkshopTheme.Outline(new TextBlock { Text = "Pray at the church" });
        pray.Click += (_, _) => TryNewSaint(saint.Id, city.SelectedIndex, feast.IsChecked == true);

        var block = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Row(new TextBlock { Text = saint.Name, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.SemiBold }, Code(saint.Id, 11),
                    Words("praying as", 12.5), baseSaint, remove),
            },
        };
        foreach (var note in NewSaints.BaseNotes(saint.Base))
        {
            block.Children.Add(Words("Note: " + note + ".", 11.5, WorkshopTheme.Warn));
        }
        block.Children.Add(fields);
        block.Children.Add(why);
        block.Children.Add(Row(Words("Try: the first member knows it and prays at", 12, WorkshopTheme.Muted), city, feast, pray));
        return new Border
        {
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            Child = block,
        };
    }

    // the game's saints a new saint may be on, by number, named from the player's files
    private ComboBox SaintBaseList(int selected)
    {
        var names = Project!.Game.World.Items.Saints;
        var list = new ComboBox { MinWidth = 260, MaxDropDownHeight = 420 };
        for (var s = 0; s < NewSaints.FirstNumber; s++)
        {
            list.Items.Add(new ComboBoxItem { Content = $"{s.ToString(CultureInfo.InvariantCulture)} {(s < names.Count ? names[s].FullName : "")}" });
        }
        list.SelectedIndex = Math.Clamp(selected, 0, NewSaints.FirstNumber - 1);
        return list;
    }
}
