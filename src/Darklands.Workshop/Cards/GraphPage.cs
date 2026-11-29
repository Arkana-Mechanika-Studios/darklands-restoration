using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The graph view of the Cards page: the whole map, a neighbourhood round a card (depth 1 to 4) or a cluster (a theme's cards, or a
/// family of cards by their texts' names), with the filters that light up the cards they select, a legend, and the export as PNG or SVG.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed class GraphPage
{
    public const string Whole = "whole";
    public const string Around = "around";
    public const string Cluster = "cluster";

    /// <summary>The filters: the themes, and three of the card statuses.</summary>
    public static readonly (string Key, string Words)[] Filters =
    [
        (CardTheme.War, "War"),
        (CardTheme.Fair, "Fair"),
        (CardTheme.Politics, "Politics"),
        (CardStatus.Unshown, "Never shown"),
        (CardStatus.Impossible, "Impossible"),
        (CardStatus.NoEntry, "No way in"),
        (CardStatus.RestoredOnly, "Restored only"),
    ];

    private readonly CardsContext _ctx;
    private readonly CardGraphView _view = new();
    private readonly HashSet<string> _filters = [];
    private readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _subtitle = new() { FontSize = 12, Foreground = B(WorkshopTheme.Muted) };
    private readonly StackPanel _aroundPanel = new() { Spacing = 8 };
    private readonly StackPanel _clusterPanel = new() { Spacing = 8 };
    private readonly Slider _depth = new() { Minimum = 1, Maximum = 4, Value = 2, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 150 };
    private readonly TextBlock _depthWords = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _aroundWords = new() { FontSize = 12.5, TextWrapping = TextWrapping.Wrap };
    private readonly ComboBox _clusters = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly CheckBox _hideOthers = new() { Content = new TextBlock { Text = "Only the cards the filters select", FontSize = 12 } };
    private readonly CheckBox _impossibleLinks = new() { Content = new TextBlock { Text = "Follow impossible links", FontSize = 12 }, IsChecked = true };
    private readonly Border _selection = new() { IsVisible = false };
    private readonly Dictionary<string, Avalonia.Controls.Primitives.ToggleButton> _filterButtons = [];
    private Func<string, CardsUi.SegmentButton?> _modeButton = _ => null;
    private string _mode = Whole;
    private int _focus = 6;
    private readonly List<(string Key, string Words, HashSet<int> Cards)> _clusterList;

    public GraphPage(CardsContext ctx)
    {
        _ctx = ctx;
        _clusterList = Clusters(ctx.Db);
        View = Build();
        _view.CardSelected += Selected;
        _view.CardOpened += ctx.OpenCard;
    }

    public Control View { get; }

    /// <summary>The graph control (the tests and the shots).</summary>
    public CardGraphView Graph => _view;

    public string Mode => _mode;

    /// <summary>The clusters: each theme's cards with the cards they lead to and from (the context), then the families of the texts' names.</summary>
    internal static List<(string Key, string Words, HashSet<int> Cards)> Clusters(CardDatabase db)
    {
        var list = new List<(string, string, HashSet<int>)>();
        foreach (var theme in CardTheme.All)
        {
            var own = db.Cards.Where(c => c.Themes.Contains(theme)).Select(c => c.Number).ToHashSet();
            if (own.Count > 0)
            {
                list.Add(($"theme:{theme}", $"{char.ToUpperInvariant(theme[0])}{theme[1..]} cards ({own.Count})", own));
            }
        }
        foreach (var g in db.Cards.Where(c => c.MsgName.Length > 5).GroupBy(c => c.MsgName[1..^2].ToUpperInvariant()).Where(g => g.Count() >= 3).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var first = g.First().MsgName;
            list.Add(($"family:{g.Key}", $"{first[..^2]}… ({g.Count()})", g.Select(c => c.Number).ToHashSet()));
        }
        return list;
    }

    private Control Build()
    {
        var side = new StackPanel { Spacing = 18, Margin = new Thickness(16, 16, 16, 24) };

        // the view
        var mode = Segmented([(Whole, "Whole map"), (Around, "Around a card"), (Cluster, "Cluster")], _mode, m => { _mode = m; Refresh(); }, out _modeButton);
        side.Children.Add(Section("View", mode));

        _depth.PropertyChanged += (_, e) =>
        {
            if (e.Property == Avalonia.Controls.Primitives.RangeBase.ValueProperty)
            {
                Refresh();
            }
        };
        _aroundPanel.Children.Add(_aroundWords);
        _aroundPanel.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { new TextBlock { Text = "Depth", FontSize = 12, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center }, _depth, _depthWords } });
        _impossibleLinks.IsCheckedChanged += (_, _) => Refresh();
        _aroundPanel.Children.Add(_impossibleLinks);
        side.Children.Add(_aroundPanel);

        foreach (var (_, words, _) in _clusterList)
        {
            _clusters.Items.Add(new ComboBoxItem { Content = words });
        }
        _clusters.SelectedIndex = 0;
        _clusters.SelectionChanged += (_, _) => Refresh();
        _clusterPanel.Children.Add(_clusters);
        _clusterPanel.Children.Add(Words("A theme's cluster shows its cards with the cards just before and after them, quieter.", 11.5, WorkshopTheme.Faint));
        side.Children.Add(_clusterPanel);

        // the filters
        var chips = new WrapPanel();
        foreach (var (key, words) in Filters)
        {
            var colour = key switch
            {
                CardTheme.War or CardTheme.Fair or CardTheme.Politics => CardGraphView.ThemeColour(key),
                _ => Color.Parse(GraphColors.Status(key)),
            };
            var chip = new Avalonia.Controls.Primitives.ToggleButton
            {
                Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = B(colour), VerticalAlignment = VerticalAlignment.Center }, new TextBlock { Text = words, FontSize = 12 } } },
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 3),
                Margin = new Thickness(0, 0, 6, 6),
            };
            chip.IsCheckedChanged += (_, _) =>
            {
                if (chip.IsChecked == true)
                {
                    _filters.Add(key);
                }
                else
                {
                    _filters.Remove(key);
                }
                Refresh(fit: _hideOthers.IsChecked == true);
            };
            _filterButtons[key] = chip;
            chips.Children.Add(chip);
        }
        _hideOthers.IsCheckedChanged += (_, _) => Refresh();
        side.Children.Add(Section("Highlight", new StackPanel
        {
            Spacing = 6,
            Children = { chips, Words("A theme and a status together: the cards with both.", 11.5, WorkshopTheme.Faint), _hideOthers },
        }));

        side.Children.Add(Section("Legend", Legend()));

        var png = WorkshopTheme.Outline(WorkshopTheme.IconText("save", "PNG…", 13));
        png.Click += async (_, _) => await Export("png");
        var svg = WorkshopTheme.Outline(WorkshopTheme.IconText("code", "SVG…", 13));
        svg.Click += async (_, _) => await Export("svg");
        side.Children.Add(Section("Export", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { png, svg } }));

        var sidebar = new Border
        {
            Width = 290,
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = side },
        };

        // over the graph: its title, the zoom buttons, the selected card
        var head = new StackPanel { Spacing = 2, Margin = new Thickness(18, 14), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Children = { _title, _subtitle } };
        var zoom = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3),
            Margin = new Thickness(16),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                Children = { ZoomButton("−", "Zoom out", () => _view.ZoomBy(1 / 1.25)), ZoomButton("Fit", "The whole graph in view", _view.Fit), ZoomButton("+", "Zoom in", () => _view.ZoomBy(1.25)) },
            },
        };
        _selection.HorizontalAlignment = HorizontalAlignment.Left;
        _selection.VerticalAlignment = VerticalAlignment.Bottom;
        _selection.Margin = new Thickness(16);
        var stage = new Grid { Children = { _view, head, zoom, _selection } };

        var root = new DockPanel();
        DockPanel.SetDock(sidebar, Dock.Left);
        root.Children.Add(sidebar);
        root.Children.Add(stage);
        Refresh();
        return root;
    }

    private static Control Section(string title, Control content) => new StackPanel
    {
        Spacing = 8,
        Children =
        {
            new TextBlock { Text = title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint) },
            content,
        },
    };

    private static Button ZoomButton(string words, string tip, Action run)
    {
        var b = WorkshopTheme.Ghost(new TextBlock { Text = words, FontSize = 13, FontWeight = FontWeight.SemiBold, MinWidth = 18, TextAlignment = TextAlignment.Center }, tip);
        b.Padding = new Thickness(8, 3);
        b.Click += (_, _) => run();
        return b;
    }

    private static Control Legend()
    {
        var panel = new StackPanel { Spacing = 6 };
        foreach (var status in new[] { CardStatus.AllShown, CardStatus.Unshown, CardStatus.Impossible, CardStatus.NoEntry, CardStatus.RestoredOnly })
        {
            panel.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 9,
                Children =
                {
                    new Border { Width = 22, Height = 14, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1.5), BorderBrush = B(GraphColors.Status(status)), Background = B(WorkshopTheme.Surface) },
                    new TextBlock { Text = CardStatus.Words(status), FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                },
            });
        }
        panel.Children.Add(new Border { Height = 4 });
        foreach (var kind in new[] { LinkKind.Possible, LinkKind.Impossible, LinkKind.ModeOnly })
        {
            panel.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 9,
                Children = { new LinkSample(kind), new TextBlock { Text = LinkKind.Words(kind) + " link", FontSize = 12, VerticalAlignment = VerticalAlignment.Center } },
            });
        }
        panel.Children.Add(new Border { Height = 4 });
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Children =
            {
                ThemeLetter(CardTheme.War), ThemeLetter(CardTheme.Fair), ThemeLetter(CardTheme.Politics),
                new TextBlock { Text = "war, fair, politics", FontSize = 12, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center },
            },
        });
        return panel;
    }

    private static Control ThemeLetter(string theme) => new Border
    {
        Width = 16,
        Height = 16,
        CornerRadius = new CornerRadius(8),
        Background = B(CardGraphView.ThemeColour(theme)),
        Child = new TextBlock { Text = theme[..1].ToUpperInvariant(), FontSize = 10, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
    };

    private sealed class LinkSample : Control
    {
        private readonly string _kind;

        public LinkSample(string kind)
        {
            _kind = kind;
            Width = 22;
            Height = 14;
        }

        public override void Render(DrawingContext context)
        {
            var dash = _kind switch { LinkKind.Impossible => new DashStyle([4, 3], 0), LinkKind.ModeOnly => new DashStyle([1, 2.5], 0), _ => null };
            context.DrawLine(new Pen(B(GraphColors.Link(_kind)), 1.8, dash, PenLineCap.Round), new Point(1, 7), new Point(19, 7));
            context.DrawGeometry(B(GraphColors.Link(_kind)), null, StreamGeometry.Parse("M22,7 L16,3.5 L16,10.5 Z"));
        }
    }

    /// <summary>The cards the filters select (null: no filter on).</summary>
    internal HashSet<int>? Matches()
    {
        if (_filters.Count == 0)
        {
            return null;
        }
        var themes = _filters.Where(f => CardTheme.All.Contains(f)).ToList();
        var statuses = _filters.Except(themes).ToList();
        return [.. _ctx.Db.Cards.Where(c => (themes.Count == 0 || themes.Any(c.Themes.Contains)) && (statuses.Count == 0 || statuses.Contains(c.Status))).Select(c => c.Number)];
    }

    /// <summary>Turns a filter on or off (the tests and the shots).</summary>
    public void SetFilter(string key, bool on) => _filterButtons[key].IsChecked = on;

    /// <summary>Shows the map, a neighbourhood round <paramref name="card"/>, or the cluster <paramref name="cluster"/> (a key of the list).</summary>
    public void ShowMode(string mode, int? card = null, int? depth = null, string? cluster = null)
    {
        if (card is int c)
        {
            _focus = c;
        }
        if (depth is int d)
        {
            _depth.Value = d;
        }
        if (cluster is not null && _clusterList.FindIndex(x => x.Key == cluster) is var i and >= 0)
        {
            _clusters.SelectedIndex = i;
        }
        _modeButton(mode)?.Press();
        _mode = mode;
        Refresh();
    }

    /// <summary>A custom cluster (a list of cards), shown as the cluster view (the shots' war cluster, a document's figure).</summary>
    public void ShowCards(string title, IReadOnlySet<int> cards)
    {
        _modeButton(Cluster)?.Press();
        _mode = Cluster;
        _custom = (title, cards);
        Refresh();
        _custom = null;
    }

    private (string Title, IReadOnlySet<int> Cards)? _custom;

    /// <summary>
    /// A hypothesis's diff in the graph: the cards it touches with their neighbours, the touched ones lit, the exits it opens in
    /// the what-if colour, the title marked hypothetical.
    /// </summary>
    public void ShowWhatIf(WhatIfDiff diff, string title)
    {
        var touched = diff.Cards.Where(n => _ctx.Db.Card(n) is not null).ToHashSet();
        var cards = new HashSet<int>(touched);
        foreach (var n in touched.ToList())
        {
            cards.UnionWith(_ctx.Db.Into(n).Concat(_ctx.Db.OutOf(n)).Where(m => _ctx.Db.Card(m) is not null).Take(6));
        }
        _view.Opened = diff.Opens("exit").Where(c => c.Card is int && c.To is int).Select(c => (c.Card!.Value, c.To!.Value)).ToHashSet();
        _modeButton(Cluster)?.Mark();
        _mode = Cluster;
        _custom = ($"What if: {title} (hypothetical, not the game)", cards);
        _whatIfLit = touched;
        Refresh();
        _custom = null;
        _whatIfLit = null;
    }

    private HashSet<int>? _whatIfLit;
    private IReadOnlySet<int>? _lastLit;

    private void Selected(int card)
    {
        _focus = card;
        ShowSelection(card);
        if (_mode == Around)
        {
            Refresh();
        }
    }

    private void Refresh(bool fit = true)
    {
        _aroundPanel.IsVisible = _mode == Around;
        _clusterPanel.IsVisible = _mode == Cluster && _custom is null;
        _depthWords.Text = $"{(int)_depth.Value}";
        var matches = _whatIfLit ?? Matches();
        if (_whatIfLit is null && _custom is null)
        {
            _view.Opened = new HashSet<(int, int)>();
        }
        HashSet<int> cards;
        int? focus = null;
        string title;
        string subtitle;
        var db = _ctx.Db;
        switch (_mode)
        {
            case Around:
                var depth = (int)_depth.Value;
                cards = CardGraph.Neighbourhood(db, _focus, depth, _impossibleLinks.IsChecked == true);
                focus = _focus;
                var f = db.Card(_focus);
                title = $"Around {f?.Label ?? $"0x{_focus:X2}"}";
                subtitle = $"{cards.Count} cards within {depth} link{(depth == 1 ? "" : "s")} · ways in on the left, what it leads to on the right";
                _aroundWords.Text = f is null ? "Select a card in the graph." : $"{f.Label}: {CardGraph.Words(f.Class)}. Click another card to centre on it.";
                break;
            case Cluster:
                if (_custom is { } custom)
                {
                    cards = [.. custom.Cards];
                    title = custom.Title;
                    subtitle = $"{cards.Count} cards";
                    break;
                }
                var chosen = _clusterList.Count == 0 ? ("", "", new HashSet<int>()) : _clusterList[Math.Max(0, _clusters.SelectedIndex)];
                cards = [.. chosen.Item3];
                if (chosen.Item1.StartsWith("theme:", StringComparison.Ordinal))
                {
                    // a theme's cards with their neighbours, quieter (the context of the theme's paths)
                    var context = chosen.Item3.SelectMany(n => db.Into(n).Concat(db.OutOf(n))).Where(n => db.Card(n) is not null).ToHashSet();
                    cards.UnionWith(context);
                    matches ??= [.. chosen.Item3];
                }
                title = chosen.Item2;
                subtitle = $"{chosen.Item3.Count} cards{(cards.Count > chosen.Item3.Count ? $", with {cards.Count - chosen.Item3.Count} neighbours" : "")}";
                break;
            default:
                cards = [.. db.Cards.Select(c => c.Number)];
                title = "All cards";
                subtitle = $"{cards.Count} cards · {db.Exits.Count(e => e.To is not null)} exits";
                break;
        }
        if (matches is not null && _hideOthers.IsChecked == true)
        {
            cards.IntersectWith(matches);
            if (focus is int fc && db.Card(fc) is not null)
            {
                cards.Add(fc);
            }
        }
        if (matches is not null)
        {
            subtitle += $" · {cards.Count(matches.Contains)} lit by the filters";
        }
        _title.Text = title;
        _subtitle.Text = subtitle;
        var layout = CardGraph.Layout(db, cards, focus);
        // round a card, the card itself is marked as the focus; a selection is another card
        _view.Show(db, layout, _ctx.Thumbnail, matches, focus is not null && _view.Selected == focus ? null : _view.Selected, fit);
        _lastLit = matches;
        _currentTitle = title;
    }

    private string _currentTitle = "";

    private void ShowSelection(int number)
    {
        if (_ctx.Db.Card(number) is not { } card)
        {
            _selection.IsVisible = false;
            return;
        }
        var open = WorkshopTheme.Primary(WorkshopTheme.IconText("arrow-right", "Open the card", 13));
        open.Click += (_, _) => _ctx.OpenCard(number);
        var around = WorkshopTheme.Outline(new TextBlock { Text = "Around it", FontSize = 12.5 });
        around.Click += (_, _) => ShowMode(Around, number);
        var badges = new WrapPanel { Children = { Badge(CardStatus.Words(card.Status), Color.Parse(GraphColors.Status(card.Status))) } };
        foreach (var t in card.Themes)
        {
            badges.Children.Add(new Border { Width = 6 });
            badges.Children.Add(Badge(t, CardGraphView.ThemeColour(t)));
        }
        _selection.Child = new Border
        {
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12),
            Width = 360,
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = $"0x{card.Number:X2}", FontSize = 16, FontWeight = FontWeight.SemiBold }, new TextBlock { Text = card.MsgName, FontSize = 13, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center } } },
                    Words(CardGraph.Words(card.Class), 12.5, WorkshopTheme.Muted),
                    badges,
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { open, around } },
                },
            },
        };
        _selection.IsVisible = true;
    }

    /// <summary>Selects a card (and centres on it when it is in the graph).</summary>
    public void Focus(int card)
    {
        _focus = card;
        _view.Select(card);
        ShowSelection(card);
        if (_mode == Around)
        {
            Refresh();
        }
        else
        {
            _view.CenterOn(card);
        }
    }

    private async Task Export(string kind)
    {
        if (TopLevel.GetTopLevel(View) is not { } top || _view.Graph is null)
        {
            return;
        }
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = kind == "png" ? "Save the graph as a picture" : "Save the graph as SVG",
            SuggestedFileName = "cards-" + string.Concat(_currentTitle.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-') + "." + kind,
            FileTypeChoices = [new FilePickerFileType(kind.ToUpperInvariant()) { Patterns = ["*." + kind] }],
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }
        ExportTo(path);
    }

    /// <summary>Writes the graph shown to <paramref name="path"/>: a PNG, or SVG for a path ending in .svg.</summary>
    public void ExportTo(string path)
    {
        if (path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) && _view.Graph is { } layout)
        {
            File.WriteAllText(path, CardGraph.Svg(_ctx.Db, layout, _currentTitle, _view.Opened, _lastLit));
        }
        else
        {
            _view.SavePng(path);
        }
    }
}
