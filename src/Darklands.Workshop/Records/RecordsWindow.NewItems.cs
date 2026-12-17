using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's new items (release 1.3 R5; design note "R5 decisions"): with a mod open, under the items, the items the mod
/// adds. Each is a game item, its stand-in, under the mod's own name and fields: it keeps the stand-in's type and kind (what it is
/// and does), and a saved game holds the stand-in, so the game loads without the mod. The stand-in is chosen among the game's items;
/// those the game or its cards test by number are greyed, with the reason. A new item starts from a neutral stand-in, the one the
/// wayside shrine's example uses (<see cref="DefaultStandIn"/>), never the item on screen (rough spot 4 of the 1.3 dry run: a charm
/// added while a sword was shown fought as a sword), and the form says in words what the chosen stand-in makes the item. Try starts the game with the first member carrying the
/// item, at a city's gate or one of the mod's cards; and opens the load screen on the Try's saved games with the mod or without it.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the fields of a new item typed in a box, with their labels (the stand-in has its own list, not traded its own choice)
    private static readonly IReadOnlyList<(string Field, string Label)> NewItemBoxes =
    [
        (NewItems.NameField, "Name"),
        (NewItems.ShortNameField, "Short name"),
        (NewItems.ValueField, "Value"),
        (NewItems.WeightField, "Weight"),
        (NewItems.QualityField, "Quality"),
        (NewItems.RarityField, "Rarity"),
    ];

    /// <summary>
    /// The stand-in a new item starts from: item 60, an ordinary carried item the game and its cards never test by number (the
    /// stand-in of the wayside shrine's pilgrim badge, docs/MODS.md "New items"). The modder changes it in the list.
    /// </summary>
    internal const int DefaultStandIn = 60;

    // the kind bits that make an item worn or carried in a battle, as the game's own item list sets them (every armour has 0x40, metal,
    //   or 0x04000000, the others; every shield 0x80) and the arrows, quarrels and balls (0x40000, 0x100000, 0x200000); the weapons'
    //   and the mounts' bits are the rules' own (Darklands.Core.Items.ItemFlags)
    private const uint ArmourBits = 0x0400_0040;
    private const uint ShieldBits = 0x0000_0080;
    private const uint AmmunitionBits = 0x0034_0000;

    /// <summary>
    /// What a stand-in makes a new item, in words, from the stand-in's kind bits: a hand weapon, a missile weapon, ammunition,
    /// armour, a shield, a mount, or an ordinary item (the tests and the form).
    /// </summary>
    internal static string StandInWords(Darklands.Content.Formats.World.DarklandItemDefinition item)
    {
        var bits = (uint)(item.Flags[0] | item.Flags[1] << 8 | item.Flags[2] << 16) | (uint)item.Flags[3] << 24;
        var name = item.Name.Length > 0 ? item.Name : $"item {item.Code.ToString(CultureInfo.InvariantCulture)}";
        var what = (bits & Darklands.Core.Items.ItemFlags.HandWeapon) != 0 ? "a hand weapon: the new item fights as one in a battle"
            : (bits & Darklands.Core.Items.ItemFlags.MissileWeapon) != 0 ? "a missile weapon: the new item shoots or is thrown as one in a battle"
            : (bits & AmmunitionBits) != 0 ? "ammunition: the new item is shot as it is"
            : (bits & ArmourBits) != 0 ? "armour: the new item is worn as it is, and protects as it does"
            : (bits & ShieldBits) != 0 ? "a shield: the new item is carried in a battle as one"
            : (bits & Darklands.Core.Items.ItemFlags.Mount) != 0 ? "a mount: the new item is ridden as one"
            : "an ordinary item, no weapon, armour, shield or mount: the new item is carried as one";
        return $"The stand-in decides what the new item is and does. {name} is {what}.";
    }

    // the choices of "not traded": the stand-in's, traded, not traded
    private static readonly string[] TradeChoices = ["as the stand-in", "traded", "not traded"];

    /// <summary>
    /// Adds a new item to the mod, named <paramref name="name"/>, standing in as game item <paramref name="standIn"/>, and shows the
    /// items again (the tests and Add). Returns why it was refused (the check's words), or null.
    /// </summary>
    internal string? AddNewItem(string name, int standIn)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var (item, refused) = project.AddNewItem(name, standIn);
        var standInName = standIn >= 0 && standIn < project.Game.World.Items.Items.Count ? project.Game.World.Items.Items[standIn].Name : "";
        Say([refused is null ? ($"Added the new item {item!.Id}, standing in as item:{standIn.ToString(CultureInfo.InvariantCulture)} ({standInName}): it is and does what that item is and does.", WorkshopTheme.Ok)
            : ("Not added: " + refused, WorkshopTheme.Bad)]);
        ModButtons();
        if (refused is null)
        {
            ShowSelected();
        }
        return refused;
    }

    /// <summary>Sets a field of a new item to the text typed (empty: the stand-in's). Returns why it was refused, or null (the tests and the boxes).</summary>
    internal string? SetNewItemField(string id, string field, string text)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        var refused = project.SetNewItem(id, field, text);
        ModButtons();
        return refused;
    }

    /// <summary>Saves the mod, checks it, and starts the game with the first member carrying a new item (the tests and Try). Returns what happened.</summary>
    internal string TryNewItem(string id, int card, int city) => Try(() => RecordsTry.NewItem(id, card, city, Project!.Id));

    /// <summary>Saves the mod, checks it, and opens the game's load screen on the Try's saved games, with the mod or without it (the tests and Try).</summary>
    internal string TrySavedGames(bool withMod)
    {
        if (withMod)
        {
            return Try(() => RecordsTry.SavedGames(Project!.Id, withMod: true));
        }
        if (Project is not { } project)
        {
            return "";
        }
        Save();
        var said = RecordsTry.Start(RecordsTry.SavedGames(project.Id, withMod: false), project.Folder, _gameFolder, withMod: false);
        Say([(said, said.StartsWith("The game starts", StringComparison.Ordinal) ? WorkshopTheme.Ok : WorkshopTheme.Bad)]);
        return said;
    }

    // the mod's new items: what a new item is, one block per item, a way to add one (the stand-in a choice of its own, proposed neutral,
    //   with what it makes the item in words)
    private Control NewItemsPanel()
    {
        var project = Project!;
        var body = new StackPanel { Spacing = 10 };
        body.Children.Add(Words("A new item is one of the game's items, its stand-in, under the mod's own name and fields. It keeps the stand-in's type "
            + "and kind: what it is, and what it does in a battle or on a member. A saved game holds the stand-in, and its companion file "
            + "where the new item was, so the game loads without the mod (the stand-in in its place) and brings the new item back with it. "
            + "The game numbers new items from 200 on, in load order (55 in all at most). Shops never stock them and random loot never draws "
            + "them: the mod's cards give them (\"giveItem\" with the item's id) and test them (\"has\").", 11.5, WorkshopTheme.Muted));
        foreach (var item in project.AddedItems)
        {
            body.Children.Add(NewItemBlock(item));
        }

        var name = new TextBox { Watermark = "Name, like Pilgrim's badge", Width = 200, Padding = new Thickness(6, 3) };
        var standIn = StandInList(DefaultStandIn);
        var standInSays = Words(StandInWords(project.Game.World.Items.Items[DefaultStandIn]), 11.5, WorkshopTheme.Muted);
        standIn.SelectionChanged += (_, _) =>
        {
            if (standIn.SelectedIndex >= 0 && standIn.SelectedIndex < project.Game.World.Items.Items.Count)
            {
                standInSays.Text = StandInWords(project.Game.World.Items.Items[standIn.SelectedIndex]);
            }
        };
        var add = WorkshopTheme.Outline(new TextBlock { Text = "Add a new item" });
        var why = Words("", 11, WorkshopTheme.Bad);
        add.Click += (_, _) =>
        {
            if (AddNewItem(name.Text ?? "", standIn.SelectedIndex) is { } refused)
            {
                why.Text = refused;
            }
        };
        body.Children.Add(Row(name, Words("Stand-in (what it is and does):", 12.5), standIn, add));
        body.Children.Add(standInSays);
        body.Children.Add(why);

        var without = WorkshopTheme.Outline(new TextBlock { Text = "Load a saved game without the mod" });
        var with = WorkshopTheme.Outline(new TextBlock { Text = "…with the mod" });
        without.Click += (_, _) => TrySavedGames(withMod: false);
        with.Click += (_, _) => TrySavedGames(withMod: true);
        body.Children.Add(Words("Try a saved game: carry a new item (Try below an item), save the game, then open the game's load screen on the "
            + "Try's saved games without the mod (the stand-in is in the pack) and with it (the new item is back).", 11.5, WorkshopTheme.Muted));
        body.Children.Add(Row(without, with));
        return Panel("New items", body, $"{project.AddedItems.Count} of the mod");
    }

    // one new item: its id and stand-in, its fields in boxes (empty: the stand-in's), traded or not, a way out, and its Try
    private Border NewItemBlock(NewItem item)
    {
        var project = Project!;
        var game = project.Game.World.Items.Items;
        var definition = game[item.StandIn];
        var why = Words("", 11, WorkshopTheme.Bad);
        var standIn = StandInList(item.StandIn);
        standIn.SelectionChanged += (_, _) =>
        {
            if (standIn.SelectedIndex >= 0 && standIn.SelectedIndex != item.StandIn)
            {
                if (SetNewItemField(item.Id, NewItems.StandInField, standIn.SelectedIndex.ToString(CultureInfo.InvariantCulture)) is { } refused)
                {
                    why.Text = refused;
                    return;
                }
                ShowSelected();
            }
        };
        var remove = WorkshopTheme.Ghost(new TextBlock { Text = "Remove", FontSize = 11.5 }, "Takes the item out of the mod; saved games that hold it keep its stand-in");
        remove.Click += (_, _) =>
        {
            project.RemoveNewItem(item.Id);
            Say([($"Removed the new item {item.Id}.", WorkshopTheme.Muted)]);
            ModButtons();
            ShowSelected();
        };

        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("110,210,*") };
        var line = 0;
        void Field(string label, Control box, string standInValue)
        {
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var words = Words(label, 12.5);
            var shownValue = Words(standInValue, 11, WorkshopTheme.Faint);
            foreach (var (c, column) in new (Control, int)[] { (words, 0), (box, 1), (shownValue, 2) })
            {
                Grid.SetColumn(c, column);
                Grid.SetRow(c, line);
                c.Margin = new Thickness(0, 2, 10, 2);
                c.VerticalAlignment = VerticalAlignment.Center;
                fields.Children.Add(c);
            }
            line++;
        }
        var standInValues = new Dictionary<string, string>
        {
            [NewItems.NameField] = "",
            [NewItems.ShortNameField] = $"the name's first {NewItems.ShortNameLength.ToString(CultureInfo.InvariantCulture)} letters",
            [NewItems.ValueField] = $"the stand-in's: {definition.Value.ToString(CultureInfo.InvariantCulture)}",
            [NewItems.WeightField] = $"the stand-in's: {definition.Weight.ToString(CultureInfo.InvariantCulture)}",
            [NewItems.QualityField] = $"the stand-in's: {definition.Quality.ToString(CultureInfo.InvariantCulture)}",
            [NewItems.RarityField] = $"the stand-in's: {definition.Rarity.ToString(CultureInfo.InvariantCulture)}",
        };
        foreach (var (field, label) in NewItemBoxes)
        {
            var text = field switch
            {
                NewItems.NameField => item.Name,
                NewItems.ShortNameField => item.ShortName,
                NewItems.ValueField => item.Value?.ToString(CultureInfo.InvariantCulture),
                NewItems.WeightField => item.Weight?.ToString(CultureInfo.InvariantCulture),
                NewItems.QualityField => item.Quality?.ToString(CultureInfo.InvariantCulture),
                _ => item.Rarity?.ToString(CultureInfo.InvariantCulture),
            };
            var box = new TextBox { Text = text ?? "", Width = 200, Padding = new Thickness(6, 3), Watermark = field == NewItems.NameField ? "" : "the stand-in's" };
            ToolTip.SetTip(box, field == NewItems.NameField ? $"The item's name, {NewItems.NameLength.ToString(CultureInfo.InvariantCulture)} letters at most; press Enter"
                : "Press Enter; empty: the stand-in's");
            var last = box.Text;
            void Apply()
            {
                if (box.Text == last)
                {
                    return;
                }
                if (SetNewItemField(item.Id, field, box.Text ?? "") is { } refused)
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
                if (e.Key == Avalonia.Input.Key.Enter)
                {
                    Apply();
                    e.Handled = true;
                }
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            box.LostFocus += (_, _) => Apply();
            Field(label, box, standInValues[field]);
        }
        var trade = new ComboBox { ItemsSource = TradeChoices, SelectedIndex = item.NotTraded switch { null => 0, false => 1, true => 2 }, Width = 200 };
        trade.SelectionChanged += (_, _) =>
        {
            var refused = SetNewItemField(item.Id, NewItems.NotTradedField, trade.SelectedIndex switch { 1 => "false", 2 => "true", _ => "" });
            why.Text = refused ?? "";
        };
        Field("Trade", trade, definition.Flags[4] >= 0x80 ? "the stand-in is not traded" : "the stand-in is traded");

        // Try: carrying it at a city's gate, or at one of the mod's cards
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 160 };
        var cards = new List<int> { RecordsTry.CityGate };
        cards.AddRange(project.Declared().Cards.Where(n => n != RecordsTry.CityGate));
        var card = new ComboBox
        {
            ItemsSource = cards.Select(n => n == RecordsTry.CityGate ? "the city gate" : $"the mod's card {n.ToString(CultureInfo.InvariantCulture)}").ToList(),
            SelectedIndex = 0,
            MinWidth = 160,
        };
        var carry = WorkshopTheme.Outline(new TextBlock { Text = "Carry it there" });
        carry.Click += (_, _) => TryNewItem(item.Id, cards[card.SelectedIndex], city.SelectedIndex);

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
                    Row(new TextBlock { Text = item.Name, FontSize = 14, FontWeight = Avalonia.Media.FontWeight.SemiBold }, Code(item.Id, 11), Words("Stand-in (what it is and does):", 12.5), standIn, remove),
                    Words(StandInWords(definition), 11.5, WorkshopTheme.Muted),
                    fields,
                    why,
                    Row(Words("Try: the first member carries it at", 12, WorkshopTheme.Muted), card, Words("of", 12, WorkshopTheme.Muted), city, carry),
                },
            },
        };
    }

    // the game's items a new item may stand in as, by number; those it may not (tested by number, empty slots) greyed, with the reason
    private ComboBox StandInList(int selected)
    {
        var items = Project!.Game.World.Items.Items;
        var list = new ComboBox { MinWidth = 260, MaxDropDownHeight = 420 };
        for (var code = 0; code < NewItems.FirstCode; code++)
        {
            var problem = NewItems.StandInProblem(code);
            var name = code < items.Count && items[code].Name.Length > 0 ? items[code].Name : "(no name)";
            var entry = new ComboBoxItem
            {
                Content = problem is null ? $"{code.ToString(CultureInfo.InvariantCulture)} {name}" : $"{code.ToString(CultureInfo.InvariantCulture)} {name}: {problem}",
                IsEnabled = problem is null,
            };
            if (problem is not null)
            {
                entry.Foreground = B(WorkshopTheme.Faint);
                ToolTip.SetTip(entry, problem);
            }
            list.Items.Add(entry);
        }
        list.SelectedIndex = selected;
        return list;
    }
}
