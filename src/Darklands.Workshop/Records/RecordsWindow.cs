using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Content;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Workshop's Records page (release 1.3, beta), a window of its own: every kind of the game's records (items, cities, places,
/// formulae, saints, enemy types and templates) as the data layer serves them, with each field's readable name, label, range and
/// when a change to it takes effect. The values are read from the player's own game folder, never shipped. With a mod open
/// (New mod… / Open mod…), the items', cities' and enemies' fields a mod may change are edited here (one at a time, or many records
/// at once by a percentage), checked as the game checks them, tried in the real game (a city's shops, arriving in a city, a battle
/// against an enemy: RecordsWindow.Enemies.cs) and packed into a zip to share. Opened from the "…" menu (Records…) or with <c>--records</c>.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow : Window
{
    private readonly GameData _data;
    private readonly string _gameFolder;
    private readonly CheckBox _onlyChanged = new() { Content = "Only what the mod changes", IsVisible = false, Margin = new Thickness(0, 0, 0, 8) };
    private readonly TextBlock _modLabel = new() { FontSize = 12.5, VerticalAlignment = VerticalAlignment.Center, Foreground = B(WorkshopTheme.Muted), Text = "no mod open: the game's records, read only" };
    private readonly StackPanel _status = new() { Spacing = 2 };
    private readonly Border _statusBar;
    private readonly Button _save = WorkshopTheme.Outline(new TextBlock { Text = "Save" });
    private readonly Button _check = WorkshopTheme.Outline(new TextBlock { Text = "Check" });
    private readonly Button _pack = WorkshopTheme.Primary(new TextBlock { Text = "Pack…" });
    private readonly Button _copyKeys = WorkshopTheme.Outline(new TextBlock { Text = "Copy keys" });
    private readonly ListBox _kinds = new() { Background = Brushes.Transparent };
    private readonly ListBox _records = new() { Background = Brushes.Transparent };
    private readonly TextBox _search = new() { Watermark = "Search this kind (a name or a number)", Margin = new Thickness(0, 0, 0, 8) };
    private string _kindAbout = "";
    private readonly ContentControl _detail = new();
    private RecordKind _kind = RecordCatalogue.Kinds[0];
    private IReadOnlyList<RecordRow> _rows = [];
    private string _listedFor = "";

    public RecordsWindow(string gameFolder)
    {
        _gameFolder = gameFolder;
        _data = GameData.For(new GameFiles(gameFolder));
        _statusBar = new Border { Background = B(WorkshopTheme.Surface), Padding = new Thickness(14, 8), IsVisible = false, Child = _status };
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Title = Darklands.Platform.ProgramNames.Workshop + " · Records";
        Icon = WorkshopTheme.Icon();
        Width = 1360;
        Height = 860;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        Content = Build();
        ShowKind(_kind);
    }

    /// <summary>The mod being made, or null (the page only reads).</summary>
    internal RecordsProject? Project { get; private set; }

    /// <summary>The lines the status strip shows (the tests).</summary>
    internal IReadOnlyList<string> Status => [.. _status.Children.OfType<TextBlock>().Select(t => t.Text ?? "")];

    /// <summary>The kind shown (the tests).</summary>
    internal RecordKind Kind => _kind;

    /// <summary>The records listed after the search (the tests).</summary>
    internal IReadOnlyList<RecordRow> Listed { get; private set; } = [];

    /// <summary>Shows a kind, its first record chosen (the tests and the kinds list).</summary>
    internal void ShowKind(RecordKind kind)
    {
        _kind = kind;
        _rows = kind.Rows(_data);
        _kindAbout = $"From {kind.Source}. In a saved game: {kind.InTheSave}";
        _kinds.SelectedIndex = RecordCatalogue.Kinds.ToList().IndexOf(kind);
        _search.Text = "";
        List();
    }

    /// <summary>The record shown on the right, or null (the tests).</summary>
    internal RecordRow? Shown => _records.SelectedIndex >= 0 && _records.SelectedIndex < Listed.Count ? Listed[_records.SelectedIndex] : null;

    /// <summary>Shows one record of the kind shown (the tests and the records list).</summary>
    internal void ShowRecord(int index)
    {
        var at = Listed.ToList().FindIndex(r => r.Index == index);
        if (at >= 0)
        {
            _records.SelectedIndex = at;
        }
    }

    private Control Build()
    {
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), ClipToBounds = true, Child = new Image { Source = WorkshopTheme.Emblem, Stretch = Stretch.UniformToFill } },
                new TextBlock { Text = "Records", FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "the game's records, read from your game folder", FontSize = 12.5, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        // the page is beta even in a release of the Workshop (the format of a mod's record files may still change)
        var beta = Badge("Beta", WorkshopTheme.Accent, strong: true);
        ToolTip.SetTip(beta, "The items', cities' and enemies' fields can be changed by a mod. The format of the mod's files is provisional: it may change before the mod format is final.");
        beta.VerticalAlignment = VerticalAlignment.Center;
        var newMod = WorkshopTheme.Ghost(new TextBlock { Text = "New mod…" }, "Make a new mod: its name, its id, and its own folder in the game's mods folder");
        var openMod = WorkshopTheme.Ghost(new TextBlock { Text = "Open mod…" }, "Open a mod folder (one with a mod.json)");
        newMod.Click += async (_, _) => await AskNewMod();
        openMod.Click += async (_, _) => await PickModFolder();
        _save.Click += (_, _) => Save();
        _check.Click += (_, _) => RunCheck();
        _pack.Click += (_, _) => PackBeside();
        _copyKeys.Click += async (_, _) => await CopyKeys();
        _stateButton.Click += (_, _) => ShowModState();
        _aboutButton.Click += (_, _) => ShowAbout();
        ToolTip.SetTip(_aboutButton, "The mod's name, version, description, authors and licence, as its mod.json gives them to players");
        ToolTip.SetTip(_stateButton, "The mod's declared values and quests, the quests of the games played with Try, and a Try that starts a quest where you choose");
        ToolTip.SetTip(_copyKeys, "Copies the mod's card texts as a Fluent file in English, to paste into text/<language>/cards.ftl and translate");
        ToolTip.SetTip(_check, "Checks the mod's files as saved, as the game will when it starts with it (Save first: changes not saved are not in the files)");
        ToolTip.SetTip(_pack, "Saves, checks, and packs the mod into <id>-<version>.zip beside its folder, ready to share");
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Children = { newMod, openMod, _aboutButton, _save, _check, _copyKeys, _stateButton, _pack, beta } };
        var bar = new DockPanel { Height = 52, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(brand, Dock.Left);
        DockPanel.SetDock(actions, Dock.Right);
        _modLabel.Margin = new Thickness(18, 0, 0, 0);
        bar.Children.Add(brand);
        bar.Children.Add(actions);
        bar.Children.Add(_modLabel);
        ModButtons();

        // the kinds, with their counts
        foreach (var kind in RecordCatalogue.Kinds)
        {
            _kinds.Items.Add(new ListBoxItem
            {
                Content = new DockPanel
                {
                    Children =
                    {
                        Right(Words(kind.Rows(_data).Count.ToString(System.Globalization.CultureInfo.InvariantCulture), 12, WorkshopTheme.Faint, wrap: false)),
                        Words(kind.Title, 13, wrap: false),
                    },
                },
                Padding = new Thickness(10, 7),
            });
        }
        _kinds.SelectionChanged += (_, _) =>
        {
            if (_kinds.SelectedIndex >= 0 && RecordCatalogue.Kinds[_kinds.SelectedIndex] != _kind)
            {
                ShowKind(RecordCatalogue.Kinds[_kinds.SelectedIndex]);
            }
        };
        // the box raises TextChanged later, through the dispatcher: a list made since for the same words is kept (and its choice)
        _search.TextChanged += (_, _) =>
        {
            if ((_search.Text ?? "").Trim() != _listedFor)
            {
                List();
            }
        };
        _records.SelectionChanged += (_, _) => ShowSelected();
        _onlyChanged.IsCheckedChanged += (_, _) => List();

        var left = Column(new DockPanel { Children = { Top(Words("Kinds", 12, WorkshopTheme.Faint)), _kinds } }, WorkshopTheme.Side);
        var middle = Column(new DockPanel { Children = { Top(_search), Top(_onlyChanged), _records } }, WorkshopTheme.Bg);
        // the page's spacing is the content's margin, not the scroll viewer's padding: the scroll viewer measures its content at
        //   its whole width and only arranges it inside the padding, so a page measured with the padding ran 36 pixels past the
        //   right edge (a wrapped paragraph and the panels' right borders cut off)
        _detail.Margin = new Thickness(18, 14);
        var right = new ScrollViewer { Content = _detail };

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("220,320,*") };
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(right, 2);
        grid.Children.Add(left);
        grid.Children.Add(middle);
        grid.Children.Add(right);

        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        var line = new Border { Height = 1, Background = B(WorkshopTheme.Line) };
        DockPanel.SetDock(line, Dock.Top);
        DockPanel.SetDock(_statusBar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(line);
        root.Children.Add(_statusBar);
        root.Children.Add(grid);
        return root;
    }

    // the records of the kind shown whose id, number or title holds the search
    private void List()
    {
        var words = (_search.Text ?? "").Trim();
        _listedFor = words;
        Listed = words.Length == 0 ? _rows : [.. _rows.Where(r => r.Title.Contains(words, StringComparison.OrdinalIgnoreCase)
            || r.Id.Equals(words, StringComparison.OrdinalIgnoreCase) || r.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) == words)];
        if (Project is { } project && _onlyChanged.IsChecked == true)
        {
            Listed = [.. Listed.Where(r => project.Changes(_kind, r.Index))];
        }
        _marks.Clear();
        _records.Items.Clear();
        foreach (var row in Listed)
        {
            _records.Items.Add(new ListBoxItem
            {
                Content = new DockPanel
                {
                    Children =
                    {
                        Right(Mark(row.Index)),
                        Left(new TextBlock { Text = row.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), Width = 40, FontFamily = Mono, FontSize = 11.5, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center }),
                        Words(row.Title.Length > 0 ? row.Title : "(no name)", 12.5, row.Title.Length > 0 ? null : WorkshopTheme.Faint, wrap: false),
                    },
                },
                Padding = new Thickness(8, 5),
            });
        }
        _records.SelectedIndex = Listed.Count > 0 ? 0 : -1;
        ShowSelected();
    }

    // the record chosen: its id, then one line per field (label, value, readable name, range, when a change takes effect)
    private void ShowSelected()
    {
        StateShown = false;
        AboutShown = false;
        if (_records.SelectedIndex < 0 || _records.SelectedIndex >= Listed.Count)
        {
            _detail.Content = new StackPanel { Children = { About(), Rule(), None("No record matches the search.") } };
            return;
        }
        var row = Listed[_records.SelectedIndex];
        var fields = new Grid { ColumnDefinitions = new ColumnDefinitions("190,*,150,170") };
        void Cell(Control c, int column, int line)
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 3, 12, 3);
            fields.Children.Add(c);
        }
        fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Cell(Words("Field", 11.5, WorkshopTheme.Faint), 0, 0);
        Cell(Words("Value", 11.5, WorkshopTheme.Faint), 1, 0);
        Cell(Words("Range", 11.5, WorkshopTheme.Faint), 2, 0);
        Cell(Words("A change takes effect", 11.5, WorkshopTheme.Faint), 3, 0);
        for (var f = 0; f < _kind.Fields.Count; f++)
        {
            var field = _kind.Fields[f];
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var name = new StackPanel { Children = { Words(field.Label, 12.5), Code(field.Name, 10.5) } };
            if (field.Note.Length > 0)
            {
                ToolTip.SetTip(name, field.Note);
            }
            var value = Project is not null && _kind.CanPatch && field.CanPatch
                ? field.Spot!.IsItem ? ItemEditor(row.Index, field) : IngredientField(field) ? ItemEditor(row.Index, field, Ingredients) : Editor(row.Index, field)
                : new StackPanel { Children = { Words(row.Values[f], 12.5) } };
            if (field.Note.Length > 0)
            {
                value.Children.Add(Words(field.Note, 11, WorkshopTheme.Faint));
            }
            Cell(name, 0, f + 1);
            Cell(value, 1, f + 1);
            Cell(Words(field.Range, 11.5, WorkshopTheme.Muted), 2, f + 1);
            Cell(Words(EffectWords(field.Effect), 11.5, EffectColour(field.Effect)), 3, f + 1);
        }
        _detail.Content = new StackPanel
        {
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 10,
                    Margin = new Thickness(0, 0, 0, 6),
                    Children =
                    {
                        new TextBlock { Text = row.Title.Length > 0 ? row.Title : "(no name)", FontSize = 18, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = row.Id, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Accent), VerticalAlignment = VerticalAlignment.Center },
                    },
                },
                About(),
                Rule(),
            },
        };
        // an enemy: the variant the record changes, the types sharing its kind, the sheet as the battle's information screen draws it;
        //   then the battles of the mod's cards (release 1.3 V5), which fight with what the form changes
        if (EnemiesShown && _detail.Content is StackPanel top)
        {
            top.Children.Add(EnemyPanel(row.Index));
            // the type's battle figures, which a mod may draw anew (release 1.3, battle seam Q2 and Q3)
            top.Children.Add(FiguresPanel(row.Index));
            if (Project is not null && CardBattlesPanel(row.Index) is { } battles)
            {
                top.Children.Add(battles);
            }
        }
        // a place: the piece of the map around it, where a click puts it (release 1.3 step R6)
        if (PlacesShown && _detail.Content is StackPanel mapped)
        {
            mapped.Children.Add(PlacePickerPanel(row.Index));
        }
        // a formula: its page as the alchemy screen draws it; a saint: its feast day and the prayer's chance (release 1.3 step R4)
        if (_detail.Content is StackPanel above && (FormulaeShown ? FormulaPanel(row.Index) : SaintsShown ? SaintPanel(row.Index) : null) is { } panel)
        {
            above.Children.Add(panel);
        }
        if (_detail.Content is StackPanel list)
        {
            list.Children.Add(Panel(_kind.Title, fields, $"{_kind.Fields.Count} fields"));
        }
        // the items the mod adds (release 1.3 R5), under the game's items
        if (Project is not null && _kind.Word == "item" && _detail.Content is StackPanel added)
        {
            added.Children.Add(NewItemsPanel());
        }
        // the enemy types the mod adds (release 1.3 R5a), under the game's enemies
        if (Project is not null && _kind.Word == "enemy" && _detail.Content is StackPanel addedEnemies)
        {
            addedEnemies.Children.Add(NewEnemiesPanel(row.Index));
        }
        // the potions the mod adds (release 1.3 R5c), under the game's formulae
        if (Project is not null && FormulaeShown && _detail.Content is StackPanel addedPotions)
        {
            addedPotions.Children.Add(NewPotionsPanel(row.Index));
        }
        // the saints the mod adds (release 1.3 R5b), under the game's saints
        if (Project is not null && _kind.Word == "saint" && _detail.Content is StackPanel addedSaints)
        {
            addedSaints.Children.Add(NewSaintsPanel(row.Index));
        }
        if (Project is not null && _kind.CanPatch && _detail.Content is StackPanel page)
        {
            page.Children.Add(ManyPanel());
            page.Children.Add(EnemiesShown ? EnemyTryPanel(row.Index) : FormulaeShown ? FormulaTryPanel(row.Index) : SaintsShown ? SaintTryPanel(row.Index)
                : PlacesShown ? PlaceTryPanel(row.Index) : TryPanel(row.Index));
        }
    }

    // ---- the mod being made ----

    // the changed mark of each listed record (a dot when the mod sets any of its fields)
    private readonly Dictionary<int, TextBlock> _marks = [];

    private TextBlock Mark(int index)
    {
        var mark = new TextBlock { FontSize = 12, Foreground = B(WorkshopTheme.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
        _marks[index] = mark;
        Remark(index);
        return mark;
    }

    private void Remark(int index)
    {
        if (_marks.TryGetValue(index, out var mark))
        {
            mark.Text = Project is { } p && _kind.CanPatch && p.Changes(_kind, index) ? "●" : "";
        }
    }

    /// <summary>Opens a mod folder (one with a mod.json) to edit its records (the tests and Open mod…).</summary>
    internal void OpenMod(string folder) => Use(RecordsProject.Open(folder, _data));

    /// <summary>
    /// Makes a new mod in a new or empty folder, its id the folder's name, its name <paramref name="name"/> (the id when not given)
    /// (the tests, and New mod… once its form is filled in). A folder that holds a mod, mods or other files is refused
    /// (<see cref="RecordsProject.NewFolderProblem"/>).
    /// </summary>
    internal void NewMod(string folder, string? name = null)
    {
        var project = RecordsProject.Create(folder, name ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), _data);
        Use(project);
        // the mod's own words are placeholders yet: say where they are changed
        Say([($"Made the mod {project.Id} in {project.Folder}. About, on the toolbar, sets its description, authors and licence; the records you change are saved into it.", WorkshopTheme.Ok)]);
    }

    // a mod opened or made: the toolbar, the strip, and the page as it was (rough spot 10 of the 1.3 dry run: the kind, the search
    //   and the record stay, so a modder stays on the enemy or item they were changing); a kind no mod can change gives way to the items
    private void Use(RecordsProject project)
    {
        Project = project;
        _onlyChanged.IsVisible = true;
        ModButtons();
        Say(project.OpenFindings.Count == 0 ? [($"Opened {project.Folder}: {project.Patches.Count} field(s) changed{NewItemWords(project)}.", WorkshopTheme.Muted)]
            : [($"Opened {project.Folder}. Some of its record files could not be read; saving writes what the page shows:", WorkshopTheme.Warn),
                .. project.OpenFindings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        if (!_kind.CanPatch)
        {
            ShowKind(RecordCatalogue.Kind("item")!);
            return;
        }
        var shown = Shown?.Index;
        List();
        if (shown is { } index)
        {
            ShowRecord(index);
        }
    }

    // New mod…: the form (name, id, place), then the mod made where it says
    private async Task AskNewMod()
    {
        var dialog = new NewModDialog(DefaultModsFolder);
        if (!await dialog.ShowDialog<bool>(this))
        {
            return;
        }
        try
        {
            NewMod(dialog.Folder, dialog.ModName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say([(e.Message, WorkshopTheme.Bad)]);
        }
    }

    /// <summary>
    /// The folder New mod… proposes: the game's mods folder, next to the game's program (the first place the game looks for mods,
    /// docs/MODS.md), which the launcher's Mods tab lists.
    /// </summary>
    internal static string DefaultModsFolder => Path.Combine(WorkshopApp.GameProgramFolder, "mods");

    // Open mod…: a folder with a mod.json
    private async Task PickModFolder()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
        {
            Title = "A mod folder (one with a mod.json)",
            AllowMultiple = false,
        });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder)
        {
            return;
        }
        try
        {
            OpenMod(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say([(e.Message, WorkshopTheme.Bad)]);
        }
    }

    // the toolbar's mod buttons and the mod's name, as the mod stands
    private void ModButtons()
    {
        _save.IsEnabled = _check.IsEnabled = _pack.IsEnabled = _copyKeys.IsEnabled = _stateButton.IsEnabled = _aboutButton.IsEnabled = Project is not null;
        if (Project is { } project)
        {
            var (name, version, _) = project.About;
            _modLabel.Text = $"mod: {name} {version} ({project.Id}){(project.Dirty ? " · not saved" : "")}";
            _modLabel.Foreground = B(project.Dirty ? WorkshopTheme.Warn : WorkshopTheme.Text);
        }
    }

    // shows lines in the status strip under the toolbar
    private void Say(IEnumerable<(string Text, Color Colour)> lines)
    {
        _status.Children.Clear();
        foreach (var (text, colour) in lines)
        {
            _status.Children.Add(Words(text, 12, colour));
        }
        _statusBar.IsVisible = _status.Children.Count > 0;
    }

    /// <summary>
    /// Sets a field of the record shown to the value typed (a whole number, 0x… for bits; empty: back to the game's value) and shows
    /// the record again. Returns why it was refused, or null (the tests).
    /// </summary>
    internal string? SetField(string name, string text)
    {
        var refused = Set(name, text);
        ShowSelected();
        return refused;
    }

    // sets a field of the record shown (the field's box keeps its own controls up to date)
    private string? Set(string name, string text)
    {
        if (Project is not { } project || Shown is not { } row || _kind.Field(name) is not { CanPatch: true } field)
        {
            return "no mod open, or the field cannot be changed";
        }
        long? value = text.Trim().Length == 0 ? null : RecordsProject.Parse(text);
        var refused = text.Trim().Length > 0 && value is null ? $"{field.Label} must be a whole number{(field.Spot!.Bits ? " (or 0x… for bits)" : "")}"
            : project.Set(_kind, row.Index, field, value);
        Changed(row.Index);
        return refused;
    }

    // a field the mod may change: the mod's value in a box (the game's when the mod leaves it), the game's below, a way back
    private StackPanel Editor(int index, RecordField field)
    {
        var project = Project!;
        var spot = field.Spot!;
        var game = project.GameValue(_kind, index, field);
        var mod = project.Value(_kind, index, field);
        var box = new TextBox
        {
            Text = spot.Show(mod ?? game),
            Width = 130,
            FontFamily = Mono,
            FontSize = 12.5,
            Padding = new Thickness(6, 3),
            BorderBrush = B(mod is null ? WorkshopTheme.Line2 : WorkshopTheme.Accent),
            Foreground = B(mod is null ? WorkshopTheme.Text : WorkshopTheme.Accent),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ToolTip.SetTip(box, $"Type a value from {spot.Show(spot.Min)} to {spot.Show(spot.Max)} and press Enter; empty: the game's value");
        var back = WorkshopTheme.Ghost(new TextBlock { Text = "↺ game's value", FontSize = 11.5 }, $"Back to the game's value, {spot.Show(game)}");
        back.IsVisible = mod is not null;
        back.Padding = new Thickness(6, 2);
        var why = Words(mod is null ? "" : $"the game's: {spot.Show(game)}", 11, WorkshopTheme.Faint);
        void Apply()
        {
            if (box.Text == spot.Show(project.Value(_kind, index, field) ?? game))
            {
                return;
            }
            if (Set(field.Name, box.Text ?? "") is { } refused)
            {
                why.Text = refused;
                why.Foreground = B(WorkshopTheme.Bad);
                return;
            }
            var now = project.Value(_kind, index, field);
            box.Text = spot.Show(now ?? game);
            box.BorderBrush = B(now is null ? WorkshopTheme.Line2 : WorkshopTheme.Accent);
            box.Foreground = B(now is null ? WorkshopTheme.Text : WorkshopTheme.Accent);
            back.IsVisible = now is not null;
            why.Text = now is null ? "" : $"the game's: {spot.Show(game)}";
            why.Foreground = B(WorkshopTheme.Faint);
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
        back.Click += (_, _) =>
        {
            box.Text = "";
            Apply();
        };
        return new StackPanel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { box, back } }, why } };
    }

    // after a change: the record's mark, the toolbar
    private void Changed(int index)
    {
        Remark(index);
        ModButtons();
    }

    /// <summary>
    /// Changes one field of every listed record by a percentage of the game's value (design note, question 4): each record gets its
    /// resulting value, rounded and kept within the field's range. Returns how many records it changed (the tests and the panel).
    /// </summary>
    internal int ChangeMany(string name, double percent)
    {
        if (Project is not { } project || _kind.Field(name) is not { CanPatch: true } field)
        {
            return 0;
        }
        var changed = project.ChangeBy(_kind, Listed.Select(r => r.Index), field, percent);
        var also = ManyAlsoChanged();
        Say([($"{field.Label}: {changed} of the {Listed.Count} listed record(s) changed by {percent.ToString("+0.##;-0.##", System.Globalization.CultureInfo.InvariantCulture)}% of the game's value.", WorkshopTheme.Ok),
            .. also.Count == 0 ? Array.Empty<(string, Color)>() : [(AlsoChangedWords(also), WorkshopTheme.Warn)]]);
        ModButtons();
        ShowSelected();
        foreach (var index in _marks.Keys)
        {
            Remark(index);
        }
        return changed;
    }

    // many records at once: a field, a percentage, applied to the records listed (the search and the filter choose them)
    private Control ManyPanel()
    {
        var fields = _kind.Fields.Where(f => f.CanPatch && !f.Spot!.Bits && !f.Spot.IsItem).ToList();
        var field = new ComboBox { ItemsSource = fields.Select(f => f.Label).ToList(), SelectedIndex = Math.Max(0, fields.FindIndex(f => f.Name == "value")), MinWidth = 170 };
        var percent = new TextBox { Text = "+10", Width = 70, FontFamily = Mono, Padding = new Thickness(6, 3) };
        var apply = WorkshopTheme.Outline(new TextBlock { Text = $"Apply to the {Listed.Count} listed" });
        apply.Click += (_, _) =>
        {
            if (!double.TryParse((percent.Text ?? "").Trim().TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var p) || field.SelectedIndex < 0)
            {
                Say([("The change must be a percentage, like +10 or -25.", WorkshopTheme.Bad)]);
                return;
            }
            ChangeMany(fields[field.SelectedIndex].Name, p);
        };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { field, Words("by", 12.5), percent, Words("%", 12.5), apply } };
        foreach (var c in row.Children.OfType<TextBlock>())
        {
            c.VerticalAlignment = VerticalAlignment.Center;
        }
        var body = new StackPanel { Spacing = 6, Children = { Words("Each listed record gets the game's value changed by the percentage, rounded; the mod's file holds the resulting values.", 11.5, WorkshopTheme.Muted), row } };
        // enemies: the types the list leaves out that fight with a listed type's kind change too; said before Apply, not after
        if (EnemiesShown)
        {
            var also = ManyAlsoChanged();
            body.Children.Add(also.Count == 0
                ? Words("No enemy type outside the list fights with a listed type's kind: Apply changes the listed types only.", 11.5, WorkshopTheme.Muted)
                : Words(AlsoChangedWords(also), 12, WorkshopTheme.Warn));
        }
        return Panel("Change many", body);
    }

    /// <summary>
    /// The enemy types Change many reaches without listing them (rough spot 8 of the 1.3 dry run): an enemy type's record changes the
    /// sheets of its kind, so every type that fights with the kind of a listed type changes too. Each such type, by number and name,
    /// with the listed type whose kind it shares; empty for other kinds of record (the tests and the panel).
    /// </summary>
    internal IReadOnlyList<(int Type, string Name, int Through, string ThroughName)> ManyAlsoChanged()
    {
        if (!EnemiesShown)
        {
            return [];
        }
        var enm = _data.Original.FileBytes("DARKLAND.ENM");
        var names = _data.Original.Enemies.Types;
        var listed = Listed.Select(r => r.Index).ToHashSet();
        var also = new List<(int, string, int, string)>();
        foreach (var type in Listed.Select(r => r.Index))
        {
            foreach (var other in EnemySheets.Sharing(enm, type).Where(t => !listed.Contains(t) && also.All(a => a.Item1 != t)))
            {
                also.Add((other, names[other].Name, type, names[type].Name));
            }
        }
        return also;
    }

    // "Also changed: …" in words, each type with the listed type whose kind it fights with
    private static string AlsoChangedWords(IReadOnlyList<(int Type, string Name, int Through, string ThroughName)> also) =>
        $"Also changed: {also.Count} enemy type(s) not in the list fight with the kind of a listed type, so Apply changes them too: "
        + string.Join(", ", also.Select(a => $"{a.Name} ({a.Type}, the kind of {a.ThroughName})"))
        + ". To leave them as they are, narrow the search so that the listed type whose kind they share is not in the list.";

    // the city and the shop last chosen in Try (kept while the page shows other records; null: the proposed ones)
    private int? _tryCity;
    private int _tryShop = 1;

    // try the mod in the game: a city's shop, or arriving in it (the city shown, or chosen for an item). The cities are named; the
    //   shops listed are only those the chosen city has, with the mod's changes (rough spot 6 of the 1.3 dry run)
    private Control TryPanel(int index)
    {
        var game = Project!.Layered;
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var chosen = _kind.Word == "city" ? index : _tryCity ?? RecordsTry.ShopCity(game);
        var city = new ComboBox { ItemsSource = cities.Select(c => c.Title.Length > 0 ? c.Title : $"city {c.Index}").ToList(), SelectedIndex = chosen, MinWidth = 170, IsEnabled = _kind.Word != "city" };
        var shop = new ComboBox { MinWidth = 220 };
        var offered = new List<(int Shop, int Card, string Words)>();
        // the shop list of the city chosen: the shop chosen before when the city has it, else the merchant (every city has one)
        void Shops()
        {
            var keep = offered.Count > 0 && shop.SelectedIndex >= 0 ? offered[shop.SelectedIndex].Shop : RecordsTry.Shops[_tryShop].Shop;
            offered = [.. RecordsTry.ShopsOf(game, city.SelectedIndex)];
            shop.ItemsSource = offered.Select(s => s.Words).ToList();
            shop.SelectedIndex = offered.FindIndex(s => s.Shop == keep) is >= 0 and var at ? at : Math.Max(0, offered.FindIndex(s => s.Shop == 1));
        }
        Shops();
        city.SelectionChanged += (_, _) =>
        {
            if (city.SelectedIndex >= 0 && _kind.Word != "city")
            {
                _tryCity = city.SelectedIndex;
                Shops();
            }
        };
        shop.SelectionChanged += (_, _) =>
        {
            if (shop.SelectedIndex >= 0 && shop.SelectedIndex < offered.Count)
            {
                _tryShop = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == offered[shop.SelectedIndex].Shop);
            }
        };
        var visit = WorkshopTheme.Outline(new TextBlock { Text = "Visit the shop" });
        var arrive = WorkshopTheme.Outline(new TextBlock { Text = "Arrive in the city" });
        visit.Click += (_, _) =>
        {
            if (shop.SelectedIndex >= 0 && shop.SelectedIndex < offered.Count)
            {
                TryShop(city.SelectedIndex, RecordsTry.Shops.ToList().FindIndex(s => s.Shop == offered[shop.SelectedIndex].Shop));
            }
        };
        arrive.Click += (_, _) => TryArrive(city.SelectedIndex);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts the game with the mod (saved first) at a city's shop by day, or arriving in the city. The shops listed are the ones the "
                    + "city has (a shop quality above 0, with the mod's changes). Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { city, shop, visit, arrive } },
            },
        };
        return Panel("Try in the game", body);
    }

    /// <summary>
    /// Saves the mod, checks it, and starts the game at one of a city's shops (<paramref name="shop"/>: its place in
    /// <see cref="RecordsTry.Shops"/>) (the tests and Try). A shop the city does not have (with the mod's changes) is refused, with the
    /// city's name. Returns what happened.
    /// </summary>
    internal string TryShop(int city, int shop)
    {
        if (Project is not { } project)
        {
            return "";
        }
        var game = project.Layered;
        var wanted = RecordsTry.Shops[shop];
        if (RecordsTry.ShopQuality(game, city, wanted.Shop) <= 0)
        {
            var refused = $"Not started: {RecordsTry.CityWords(game, city)} has no {(wanted.Words.StartsWith("the ", StringComparison.Ordinal) ? wanted.Words[4..] : wanted.Words)} (its quality there is 0). Choose a shop the city has.";
            Say([(refused, WorkshopTheme.Bad)]);
            return refused;
        }
        return Try(() => RecordsTry.Shop(city, wanted, game, project.Id));
    }

    /// <summary>Saves the mod, checks it, and starts the game arriving in a city (the tests and Try). Returns what happened.</summary>
    internal string TryArrive(int city) => Try(() => RecordsTry.Arrive(city, _data, Project!.Id));

    private string Try(Func<Darklands.Simulation.GameScenario> scenario)
    {
        if (Project is not { } project)
        {
            return "";
        }
        Save();
        // the check is shown; only the game's own findings keep the game from playing the mod (a picture or sound that cannot be
        //   used gives the card's fallback, and is the Pictures and Sounds pages' concern)
        RunCheck();
        if (project.Check().Count > 0)
        {
            return "The check found mistakes: the game would not play the mod.";
        }
        var said = RecordsTry.Start(scenario(), project.Folder, _gameFolder);
        Say([(said, said.StartsWith("The game starts", StringComparison.Ordinal) ? WorkshopTheme.Ok : WorkshopTheme.Bad)]);
        return said;
    }

    /// <summary>Writes the mod's record files (the tests and Save).</summary>
    internal void Save()
    {
        if (Project is not { } project)
        {
            return;
        }
        try
        {
            project.Save();
            Say([($"Saved: {project.Patches.Count} field(s){NewItemWords(project)} in {Path.Combine(project.Folder, RecordPatchFiles.Folder)}.", WorkshopTheme.Muted)]);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say([("Not saved: " + e.Message, WorkshopTheme.Bad)]);
        }
        ModButtons();
    }

    /// <summary>
    /// The game's check of the mod's files as saved on disk (what the game reads), shown in the status strip (the tests and Check).
    /// When those files no longer hold what the page shows (changes not saved yet, or the files edited outside the Workshop), the
    /// strip says so first, so a finding is never mistaken for the value in a box. With changes not saved yet the verdict is never
    /// the green "the game plays the mod" (rough spot 5 of the 1.3 dry run): it says plainly that only the saved files passed, and
    /// that the changes on the page were not checked. Empty: the game plays the files as saved.
    /// </summary>
    internal IReadOnlyList<RecordFinding> RunCheck()
    {
        if (Project is not { } project)
        {
            return [];
        }
        var findings = project.Check();
        var lines = new List<(string, Color)>();
        var unsaved = project.Dirty;
        if (unsaved)
        {
            lines.Add(("The page has changes not saved yet: this check is of the files as last saved, without them. Save, then Check again.", WorkshopTheme.Warn));
        }
        else if (!project.SavedFilesMatch())
        {
            lines.Add(("The mod's files were changed outside the Workshop and no longer hold what the page shows: the check is of the files. "
                + "Open mod… reads them again; Save writes the page's values over them.", WorkshopTheme.Warn));
        }
        lines.AddRange(findings.Count == 0
            ? [unsaved ? ("The files as last saved pass the game's check; the changes not saved yet are not in them and were not checked.", WorkshopTheme.Warn)
                : ("The check of the files as saved found nothing: the game plays the mod.", WorkshopTheme.Ok)]
            : [($"The check of the files as saved found {findings.Count} mistake(s): the game would not play the mod.", WorkshopTheme.Bad), .. findings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        // the mod's own pictures and sounds (the Pictures and Sounds pages check them the same way)
        var (media, notes) = project.CheckMedia();
        if (media.Count > 0)
        {
            lines.Add(($"Its pictures and sounds: {media.Count} problem(s); the game shows a card's fallback picture or plays nothing for them, and Pack refuses them.", WorkshopTheme.Bad));
            lines.AddRange(media.Select(f => (f.ToString(), WorkshopTheme.Bad)));
        }
        lines.AddRange(notes.Select(f => ("Note: " + f, WorkshopTheme.Warn)));
        // what the mod says about itself, while it is still the new mod's placeholders
        lines.AddRange(project.AboutNotes().Select(n => ("Note: " + n, WorkshopTheme.Warn)));
        // what the game reads the mod as (mod spec §3.1, §8; the same lines as Walpurgis --check-mod), and its author's warnings
        var (spec, kinds, kind, hash, warnings) = project.Describe();
        lines.Add(($"spec {spec}; kinds: {(kinds.Count > 0 ? string.Join(", ", kinds) : "none")}; {kind}; content hash {hash[..12]}…", WorkshopTheme.Muted));
        lines.AddRange(warnings.Select(w => ("Note: " + (w.StartsWith(project.Id + ": ", StringComparison.Ordinal) ? w[(project.Id.Length + 2)..] : w), WorkshopTheme.Warn)));
        // the cards' items and saints, named from the player's files, and their notes (a take nothing guards, a translation's keys)
        lines.AddRange(project.CardNotes().Select(f => ("Note: " + f, WorkshopTheme.Warn)));
        lines.AddRange(project.CardUses().Select(u => ("  " + u, WorkshopTheme.Muted)));
        Say(lines);
        return [.. findings, .. media];
    }

    /// <summary>Puts the English template of the mod's text keys on the clipboard (the tests and Copy keys); returns it (null: no mod).</summary>
    internal async Task<string?> CopyKeys()
    {
        if (Project is not { } project)
        {
            return null;
        }
        var template = project.TextKeyTemplate();
        if (Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(template);
        }
        var count = template.Split('\n').Count(l => l.Contains(" =", StringComparison.Ordinal) && !l.StartsWith('#'));
        Say([($"Copied {count} text key(s) in English: paste them into {project.Id}/text/<language>/cards.ftl and translate the words after each \"=\".", WorkshopTheme.Ok)]);
        return template;
    }

    /// <summary>Packs the mod into a zip in <paramref name="into"/> (the tests and Pack…). Returns the zip, or null when the check refused it.</summary>
    internal string? PackTo(string into)
    {
        if (Project is not { } project)
        {
            return null;
        }
        var (zip, findings) = project.Pack(into);
        Say(zip is not null ? [($"Packed: {zip}", WorkshopTheme.Ok), .. project.AboutNotes().Select(n => ("Note: " + n, WorkshopTheme.Warn)),
                .. project.ChangeList().Select(l => ("  " + l, WorkshopTheme.Muted))]
            : [($"Not packed: the check found {findings.Count} mistake(s).", WorkshopTheme.Bad), .. findings.Select(f => (f.ToString(), WorkshopTheme.Bad))]);
        ModButtons();
        return zip;
    }

    // Pack…: the zip goes beside the mod's folder
    private void PackBeside()
    {
        if (Project is { } project)
        {
            PackTo(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(project.Folder))!);
        }
    }


    /// <summary>When a change to a field takes effect, in words (docs/modding/RECORDS.md uses the same words).</summary>
    internal static string EffectWords(FieldEffect effect) => effect switch
    {
        FieldEffect.RunningGame => "at once",
        FieldEffect.NextBattle => "next battle",
        FieldEffect.NewGamesOnly => "new games only",
        FieldEffect.SavedCopy => "at once; packs keep a copy",
        FieldEffect.Text => "words: a language pack",
        _ => "not known yet",
    };

    private static Color EffectColour(FieldEffect effect) => effect switch
    {
        FieldEffect.RunningGame => WorkshopTheme.Ok,
        FieldEffect.NewGamesOnly or FieldEffect.SavedCopy or FieldEffect.NextBattle => WorkshopTheme.Warn,
        FieldEffect.Text => WorkshopTheme.ChipOption,
        _ => WorkshopTheme.Faint,
    };

    // ", 1 new item(s), 1 new enemy type(s), 1 new saint(s), 1 new potion(s)" after the fields a mod changes (nothing for what it adds none of)
    private static string NewItemWords(RecordsProject project) =>
        (project.AddedItems.Count == 0 ? "" : $", {project.AddedItems.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} new item(s)")
        + (project.AddedEnemies.Count == 0 ? "" : $", {project.AddedEnemies.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} new enemy type(s)")
        + (project.AddedSaints.Count == 0 ? "" : $", {project.AddedSaints.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} new saint(s)")
        + (project.AddedPotions.Count == 0 ? "" : $", {project.AddedPotions.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)} new potion(s)");

    // ---- small layout helpers ----

    // where the kind comes from and what a saved game keeps of it (a new block each time: a control has one parent)
    private TextBlock About() => Words(_kindAbout, 12, WorkshopTheme.Muted);

    private static Border Column(Control content, Color background) => new()
    {
        Background = B(background),
        BorderBrush = B(WorkshopTheme.Line),
        BorderThickness = new Thickness(0, 0, 1, 0),
        Padding = new Thickness(10, 12),
        Child = content,
    };

    private static T Top<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Top);
        return c;
    }

    private static T Left<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Left);
        return c;
    }

    private static T Right<T>(T c) where T : Control
    {
        DockPanel.SetDock(c, Dock.Right);
        return c;
    }
}
