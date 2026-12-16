using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>Where the Cards page reads from: the card scripts' sources, the player's game, the stored database, the research layer's sources.</summary>
internal sealed record CardsOptions
{
    /// <summary>The folder with the sources (its src/ holds the card scripts the engine reads); null: not found.</summary>
    public string? SourceRoot { get; init; }

    public string? GameFolder { get; init; }

    /// <summary>The folder the database is kept in (the Workshop's own, cards/).</summary>
    public string StoreFolder { get; init; } = Path.Combine(WorkshopSettings.Folder, "cards");

    public bool Research { get; init; }

    /// <summary>The research layer's local folder (code\local): its notes and release-markers.json.</summary>
    public string? LocalFolder { get; init; }

    /// <summary>An earlier release's game folder whose texts the research layer shows beside the player's.</summary>
    public string? CompareFolder { get; init; }

    /// <summary>Load (or build) the database when the window opens (the tests show one already built).</summary>
    public bool LoadOnOpen { get; init; } = true;

    public const string SourcesFlag = "--sources";
    public const string StoreFlag = "--cards-db";
    public const string CompareFlag = "--compare";
    public const string LocalFlag = "--research-local";

    /// <summary>The options from the Workshop's command line and environment.</summary>
    public static CardsOptions From(IReadOnlyList<string> args, string? game, Func<string, string?> environment)
    {
        // an option's value; a blank one ("" or "   ") counts as not given, so the folder is looked for as without the option
        string? Option(string name)
        {
            var i = args.ToList().IndexOf(name);
            return i >= 0 && i + 1 < args.Count && !string.IsNullOrWhiteSpace(args[i + 1]) ? args[i + 1] : null;
        }
        var research = ResearchSwitch.IsOn(args, environment);
        var root = environment("DARKLANDS_ROOT");
        return new CardsOptions
        {
            SourceRoot = Option(SourcesFlag) ?? FindSources(AppContext.BaseDirectory) ?? FindSources(Environment.CurrentDirectory)
                ?? (root is { Length: > 0 } && File.Exists(Path.Combine(root, "code", "Darklands.slnx")) ? Path.Combine(root, "code") : null),
            GameFolder = game,
            StoreFolder = Option(StoreFlag) ?? Path.Combine(WorkshopSettings.Folder, "cards"),
            Research = research,
            // the research layer's sources are read only when it is on
            LocalFolder = !research ? null : Option(LocalFlag) ?? (root is { Length: > 0 } ? Path.Combine(root, "code", "local") : null),
            CompareFolder = !research ? null : Option(CompareFlag) ?? environment("DARKLANDS_WORKSHOP_COMPARE_DIR"),
        };
    }

    /// <summary>The sources above <paramref name="from"/> (the folder with Darklands.slnx and src/).</summary>
    public static string? FindSources(string from)
    {
        for (var d = new DirectoryInfo(from); d is not null; d = d.Parent)
        {
            if (File.Exists(Path.Combine(d.FullName, "Darklands.slnx")) && Directory.Exists(Path.Combine(d.FullName, "src")))
            {
                return d.FullName;
            }
        }
        return null;
    }
}

/// <summary>
/// The Workshop's Cards page (stage 1, the explorer), a window of its own: the card database built from the player's game folder and
/// the card scripts, as a graph, a card view and a world-state view, with a search across cards and state items. Opened from the
/// "…" menu (Cards…) or with <c>--cards</c>. It only reads.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed class CardsWindow : Window
{
    private readonly CardsOptions _options;
    private readonly ContentControl _centre = new();
    private readonly TextBlock _status = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = B(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBox _search = new() { Watermark = "Search cards (0x73, $MainS01, walls) or world state (place.flags)", Width = 420, VerticalAlignment = VerticalAlignment.Center };
    private readonly Popup _results = new() { Placement = PlacementMode.Bottom, IsLightDismissEnabled = true };
    private readonly ListBox _resultList = new() { MaxHeight = 380, Width = 420 };
    private readonly StackPanel _tabsHolder = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private Func<string, SegmentButton?> _tab = _ => null;
    private CardsContext? _ctx;
    private GraphPage? _graph;
    private CardPage? _card;
    private StatePage? _state;
    private WhatIfPage? _whatIf;

    /// <summary>The what-if engine, once read (the sources and data kept for re-judging; the tests may give one).</summary>
    internal WhatIfEngine? Engine { get; set; }

    public CardsWindow(CardsOptions options)
    {
        _options = options;
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Title = Darklands.Platform.ProgramNames.Workshop + " · Cards";
        Icon = WorkshopTheme.Icon();
        Width = 1440;
        Height = 900;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        Content = Build();
        if (options.LoadOnOpen)
        {
            Opened += async (_, _) => await LoadAsync(rebuild: false);
        }
    }

    /// <summary>The database once loaded (the tests).</summary>
    internal CardDatabase? Database => _ctx?.Db;

    internal GraphPage? Graph => _graph;

    internal CardPage? Card => _card;

    internal StatePage? State => _state;

    internal WhatIfPage? WhatIf => _whatIf;

    internal bool ResearchOn => _ctx?.Research is not null;

    /// <summary>Raised once the database is loaded and the views are built.</summary>
    public event Action? Ready;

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
                new TextBlock { Text = "Cards", FontSize = 15, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "the card database", FontSize = 12.5, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        var rebuild = WorkshopTheme.Ghost(WorkshopTheme.IconText("check-circle", "Rebuild", 14), "Build the database again from your game folder and the card scripts");
        rebuild.Click += async (_, _) => await LoadAsync(rebuild: true);
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        if (_options.Research)
        {
            var pill = Badge("Research layer on", Color.Parse("#7aa7e0"), strong: true);
            ToolTip.SetTip(pill, "The developer layer: register rows, local notes, earlier-release markers" + (_options.CompareFolder is { } c ? $", texts of {c}" : "") + ". Never in a release build.");
            right.Children.Add(pill);
        }
        right.Children.Add(rebuild);
        _results.Child = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(4),
            Child = _resultList,
        };
        _results.PlacementTarget = _search;
        _search.TextChanged += (_, _) => Search();
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _resultList.Items.Count > 0)
            {
                Go((ListBoxItem)_resultList.Items[0]!);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && _resultList.Items.Count > 0)
            {
                _resultList.SelectedIndex = 0;
                _resultList.Focus();
            }
        };
        _resultList.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && _resultList.SelectedItem is ListBoxItem item)
            {
                Go(item);
            }
        };
        _resultList.Tapped += (_, _) =>
        {
            if (_resultList.SelectedItem is ListBoxItem item)
            {
                Go(item);
            }
        };
        var middle = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 18, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Children = { _tabsHolder, new Panel { Children = { _search, _results } } } };
        var bar = new DockPanel { Height = 52, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(brand, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        bar.Children.Add(brand);
        bar.Children.Add(right);
        bar.Children.Add(middle);
        var top = new Border { Child = bar, Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 0, 1) };
        var statusLine = new Border
        {
            Height = 26,
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new Border { Margin = new Thickness(14, 0), Child = _status },
        };
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(statusLine, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(statusLine);
        root.Children.Add(_centre);
        return root;
    }

    private Control Waiting(string title, string words, bool spinner = true) => new StackPanel
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
        Spacing = 12,
        MaxWidth = 560,
        Children =
        {
            spinner ? new ProgressBar { IsIndeterminate = true, Width = 260, HorizontalAlignment = HorizontalAlignment.Center } : new Border(),
            new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center },
            new TextBlock { Text = words, FontSize = 13, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
        },
    };

    /// <summary>Loads the stored database, or builds it (the first time, or with <paramref name="rebuild"/>), then shows the views.</summary>
    internal async Task LoadAsync(bool rebuild)
    {
        var sources = await FindCardScriptsAsync();
        if (sources is null)
        {
            // the page already says why
            return;
        }
        if (_options.GameFolder is null)
        {
            _centre.Content = Waiting("No game folder", "Choose your Darklands folder in the Workshop first: the cards' texts and pictures come from it.", spinner: false);
            return;
        }
        var path = Path.Combine(_options.StoreFolder, CardDatabaseStore.FileName);
        var stamp = CardDatabaseStore.Stamp(sources, _options.GameFolder);
        // the engine compiles the scripts against the runtime's own assemblies, which a single-file program does not list: the
        //   bundle's reference assemblies stand in for them (set when it was unpacked)
        if (!EngineBundle.CanBind && (rebuild || CardDatabaseStore.Load(path, stamp) is null))
        {
            _centre.Content = Waiting("This Workshop cannot read the card scripts",
                "This single-file Workshop carries no reference assemblies to compile the card scripts against. Run the Workshop from the sources to build the card database.", spinner: false);
            return;
        }
        _centre.Content = Waiting(rebuild ? "Building the card database" : "Opening the card database",
            "Reading the card scripts and your game folder: the cards, their texts, exits and conditions, and the world state they share. The first time takes about a minute.");
        var log = new StatusLog(text => Dispatcher.UIThread.Post(() => _status.Text = text));
        try
        {
            var (db, research) = await Task.Run(() =>
            {
                var db = rebuild ? null : CardDatabaseStore.Load(path, stamp);
                if (db is null)
                {
                    db = CardDatabaseBuilder.Build(sources, _options.GameFolder, log);
                    CardDatabaseStore.Save(db, path, stamp);
                }
                var research = _options.Research ? ResearchLayer.Load(sources, _options.LocalFolder, _options.CompareFolder) : null;
                return (db, research);
            });
            Show(db, research, sources);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            _centre.Content = Waiting("The card database could not be built", e.Message, spinner: false);
        }
    }

    /// <summary>
    /// Finds the folder that holds the card scripts' <c>src/</c>: the repository's when the Workshop runs from it (or is given
    /// <c>--sources</c>), else the scripts this Workshop carries in its card engine bundle, unpacked once into its data folder.
    /// Returns null, with the reason shown on the page, when there are none or they cannot be unpacked.
    /// </summary>
    private async Task<string?> FindCardScriptsAsync()
    {
        try
        {
            if (_options.SourceRoot is { } repository)
            {
                // a single-file Workshop given the sources still needs the bundle's reference assemblies to compile them
                if (!EngineBundle.RuntimeListsAssemblies && EngineBundle.Available)
                {
                    await Task.Run(() => EngineBundle.Unpack(_options.StoreFolder));
                }
                return repository;
            }
            if (!EngineBundle.Available)
            {
                _centre.Content = Waiting("The card scripts are not here",
                    "This Workshop carries no card scripts (it was built without its repository). Start it from the sources, or give their folder with --sources <folder>.", spinner: false);
                return null;
            }
            _centre.Content = Waiting("Preparing the card scripts", "Unpacking the card scripts this Workshop carries (once for this version).");
            return await Task.Run(() => EngineBundle.Unpack(_options.StoreFolder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException)
        {
            _centre.Content = Waiting("The card scripts could not be unpacked",
                $"{e.Message} (into {EngineBundle.FolderIn(_options.StoreFolder)}). The Cards page needs about 15 MB there.", spinner: false);
            return null;
        }
    }

    private sealed class StatusLog(Action<string> say) : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void WriteLine(string? value) => say(value ?? "");
    }

    /// <summary>Shows a database already built (the tests, and the load).</summary>
    internal void Show(CardDatabase db, ResearchLayer? research, string sources)
    {
        CardRenderer? renderer = null;
        if (_options.GameFolder is { } game && Darklands.Content.GameFiles.IsGameFolder(game))
        {
            renderer = new CardRenderer(new Darklands.Content.GameFiles(game));
        }
        _ctx = new CardsContext(db, renderer, research, sources);
        _graph = new GraphPage(_ctx);
        _card = new CardPage(_ctx);
        _state = new StatePage(_ctx);
        var gameFolder = _options.GameFolder;
        _whatIf = new WhatIfPage(_ctx, log => Engine ??= WhatIfEngine.Load(sources, gameFolder, log), (diff, title) =>
        {
            ShowTab("graph");
            _graph.ShowWhatIf(diff, title);
        }, (diff, title, path) =>
        {
            // the graph drawn for the file from its own layout (no need to show it)
            _graph.ShowWhatIf(diff, title);
            _graph.ExportTo(path);
        });
        _ctx.OpenCard = n =>
        {
            _card.Show(n);
            ShowTab("card");
        };
        _ctx.ShowInGraph = n =>
        {
            ShowTab("graph");
            _graph.ShowMode(GraphPage.Around, n);
            _graph.Focus(n);
        };
        _ctx.PlayScenario = scenario => _ = new ScenarioWindow(scenario, _options.GameFolder, _ctx.Research is not null ? _ctx.SourceRoot : null).ShowDialog(this);
        _ctx.PlayBranch = card => _ = new ScenarioWindow(_ctx.Db, _ctx.SourceRoot, card, _options.GameFolder, research: _ctx.Research is not null).ShowDialog(this);
        _ctx.OpenState = key =>
        {
            _state.Show(key);
            ShowTab("state");
        };
        _tabsHolder.Children.Clear();
        _tabsHolder.Children.Add(Segmented([("graph", "Graph"), ("card", "Card"), ("state", "World state"), ("whatif", "What if")], "graph", ShowTab, out _tab));
        ShowTab("graph");
        var unshown = db.Blocks.Count(b => b.Status != Darklands.CardMap.BlockStatus.Shown);
        _status.Text = $"{db.Cards.Count} cards · {db.Blocks.Count} text blocks, {unshown} never shown · {db.States.Count} world-state items · built {db.Meta.GetValueOrDefault("built")} from {db.Meta.GetValueOrDefault("game")}"
            + (research is { Problems.Count: > 0 } ? $" · research: {string.Join("; ", research.Problems)}" : "");
        Ready?.Invoke();
    }

    /// <summary>Shows a view: graph, card or state.</summary>
    internal void ShowTab(string tab)
    {
        _tab(tab)?.Mark();
        _centre.Content = tab switch
        {
            "card" => _card?.View,
            "state" => _state?.View,
            "whatif" => _whatIf?.View,
            _ => _graph?.View,
        };
    }

    private void Search()
    {
        _resultList.Items.Clear();
        var words = _search.Text?.Trim() ?? "";
        if (_ctx is null || words.Length == 0)
        {
            _results.IsOpen = false;
            return;
        }
        var number = words.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && int.TryParse(words.AsSpan(2), System.Globalization.NumberStyles.HexNumber, null, out var hex) ? hex
            : int.TryParse(words, out var dec) ? dec : -1;
        var cards = _ctx.Db.Cards.Select(c => (Card: c, Score:
                c.Number == number ? 0
                : c.MsgName.Equals(words, StringComparison.OrdinalIgnoreCase) ? 1
                : c.MsgName.Contains(words, StringComparison.OrdinalIgnoreCase) ? 2
                : c.Class.Contains(words.Replace(" ", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase) ? 3
                : c.Summary.Contains(words, StringComparison.OrdinalIgnoreCase) ? 4 : 9))
            .Where(x => x.Score < 9).OrderBy(x => x.Score).ThenBy(x => x.Card.Number).Take(12);
        foreach (var (c, _) in cards)
        {
            _resultList.Items.Add(new ListBoxItem
            {
                Tag = $"card:{c.Number}",
                Padding = new Thickness(10, 5),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = B(GraphColors.Status(c.Status)), VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = $"0x{c.Number:X2}", FontWeight = FontWeight.SemiBold, Width = 46 },
                        new TextBlock { Text = c.MsgName, Width = 90, Foreground = B(WorkshopTheme.Muted) },
                        new TextBlock { Text = CardGraph.Words(c.Class), Foreground = B(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 },
                    },
                },
            });
        }
        foreach (var s in _ctx.Db.States.Where(s => s.Key.Contains(words, StringComparison.OrdinalIgnoreCase) || s.Label.Contains(words, StringComparison.OrdinalIgnoreCase)).Take(6))
        {
            _resultList.Items.Add(new ListBoxItem
            {
                Tag = $"state:{s.Key}",
                Padding = new Thickness(10, 5),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        Badge("state", WorkshopTheme.Faint),
                        new TextBlock { Text = s.Key, FontFamily = Mono, FontSize = 12 },
                        new TextBlock { Text = s.Label == s.Key ? "" : s.Label, Foreground = B(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 230 },
                    },
                },
            });
        }
        _results.IsOpen = _resultList.Items.Count > 0;
    }

    private void Go(ListBoxItem item)
    {
        _results.IsOpen = false;
        var tag = (string)item.Tag!;
        if (tag.StartsWith("card:", StringComparison.Ordinal))
        {
            _ctx?.OpenCard(int.Parse(tag[5..], System.Globalization.CultureInfo.InvariantCulture));
        }
        else
        {
            _ctx?.OpenState(tag[6..]);
        }
    }
}
