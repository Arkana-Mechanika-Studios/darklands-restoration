using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Darklands.CardMap;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The "what if" page (stage 2's instrument): a hypothesis about the world (a city's flag bits, the fair, the politics season with
/// the party's side, each Fixed or Restored rule), the whole map judged again under it, and what changes: the cards that become
/// reachable, the blocks shown, the exits and tests that open, the rules' tests and the day jobs. Marked hypothetical throughout;
/// shown in the graph and exported as markdown.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed class WhatIfPage
{
    private static readonly Color Hypo = Color.Parse("#e0a03a");

    private readonly CardsContext _ctx;
    private readonly Func<TextWriter, WhatIfEngine> _load;
    private readonly Action<WhatIfDiff, string> _showInGraph;
    private readonly ComboBox _city = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _exact = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly Action<WhatIfDiff, string, string> _exportGraph;
    private readonly Dictionary<int, CheckBox> _bits = [];
    private readonly CheckBox _fair = new() { Content = new TextBlock { Text = "The fair day is on (place query 35)", FontSize = 12, TextWrapping = TextWrapping.Wrap } };
    private readonly CheckBox _politics = new() { Content = new TextBlock { Text = "The politics season started here", FontSize = 12 } };
    private readonly ComboBox _side = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox _ruleFilter = new() { Watermark = "Filter the rules" };
    private readonly StackPanel _rules = new() { Spacing = 2 };
    private readonly Dictionary<string, CheckBox> _ruleBoxes = [];
    private readonly ContentControl _result = new();
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap };
    private WhatIfEngine? _engine;
    private string _title = "";

    // T6: the saved game the hypothesis was read from, in words (shown with its diff)
    private IReadOnlyList<string> _saveLines = [];

    public WhatIfPage(CardsContext ctx, Func<TextWriter, WhatIfEngine> load, Action<WhatIfDiff, string> showInGraph, Action<WhatIfDiff, string, string> exportGraph)
    {
        _ctx = ctx;
        _exportGraph = exportGraph;
        _load = load;
        _showInGraph = showInGraph;
        View = Build();
    }

    public Control View { get; }

    /// <summary>The last diff (the tests and the shots).</summary>
    public WhatIfDiff? Diff { get; private set; }

    /// <summary>The study's hypotheses, one click each.</summary>
    public static readonly (string Name, Scenario Scenario)[] Presets =
    [
        ("Preparing for war", new Scenario { FlagBits = 0x01 }),
        ("Besieged", new Scenario { FlagBits = 0x02 }),
        ("Fair day", new Scenario { FairDay = true, FlagBits = 0x08 }),
        ("Politics season (rebels)", new Scenario { PoliticsSeason = true, PoliticsSide = -1 }),
        ("Politics season (no side yet)", new Scenario { PoliticsSeason = true, PoliticsSide = Scenario.SideNotChosen }),
        ("Hussite band (held out of Restored)", new Scenario { Switches = new HashSet<string>(StringComparer.Ordinal) { "RestoreHussiteRoadEncounter" } }),
        ("Risen city, exactly 0x81", new Scenario { ExactFlags = 0x81 }),
    ];

    /// <summary>The exact values of the flags a hypothesis can set (null: as the game reaches them).</summary>
    private static readonly (string Words, int? Value)[] ExactValues =
    [
        ("As the game reaches them", null),
        ("0x81: risen, preparing for war (the Hussite band)", 0x81),
        ("0x01: preparing for war", 0x01),
        ("0x02: besieged", 0x02),
        ("0x80: risen", 0x80),
        ("0x00: none", 0x00),
    ];

    private Control Build()
    {
        var side = new StackPanel { Spacing = 16, Margin = new Thickness(16, 16, 16, 24) };
        side.Children.Add(HypotheticalBanner(compact: true));

        var presets = new WrapPanel();
        foreach (var (name, scenario) in Presets)
        {
            var b = WorkshopTheme.Outline(new TextBlock { Text = name, FontSize = 12 });
            b.Margin = new Thickness(0, 0, 6, 6);
            b.Padding = new Thickness(10, 4);
            b.Click += async (_, _) => await Evaluate(scenario, name);
            presets.Children.Add(b);
        }
        side.Children.Add(Section("The study's hypotheses", presets));

        _city.Items.Add(new ComboBoxItem { Content = "Any city (the place the party is in)", Tag = "" });
        _city.SelectedIndex = 0;
        var flags = new StackPanel { Spacing = 2 };
        for (var bit = 1; bit <= 0x80; bit <<= 1)
        {
            var (place, meaning, inferred) = StatePage.Meaning(bit);
            var box = new CheckBox
            {
                Content = new TextBlock { Text = $"0x{bit:X2}  {place}: {meaning}{(inferred ? " (inferred)" : "")}", FontSize = 11.5, TextWrapping = TextWrapping.Wrap, MaxWidth = 230 },
            };
            _bits[bit] = box;
            flags.Children.Add(box);
        }
        foreach (var (words, value) in ExactValues)
        {
            _exact.Items.Add(new ComboBoxItem { Content = words, Tag = value });
        }
        _exact.SelectedIndex = 0;
        side.Children.Add(Section("A city", new StackPanel
        {
            Spacing = 8,
            Children =
            {
                _city,
                Words("Its flags exactly (every test judged on this value alone):", 11.5, WorkshopTheme.Faint),
                _exact,
                Words("Or the place flags it can also have:", 11.5, WorkshopTheme.Faint),
                flags,
                _fair,
            },
        }));

        foreach (var (words, value) in new[]
        {
            ("the party sides with the rebels (−1)", -1), ("the party has no side (0)", 0), ("the party sides with the loyalists (1)", 1),
            ("the season started, the party has not chosen (fact 0 reads the city's number)", Scenario.SideNotChosen),
        })
        {
            _side.Items.Add(new ComboBoxItem { Content = words, Tag = value });
        }
        _side.SelectedIndex = 0;
        side.Children.Add(Section("The politics season", new StackPanel { Spacing = 8, Children = { _politics, _side } }));

        foreach (var name in WhatIfEngine.RuleSwitches.OrderBy(n => n.StartsWith("Restore", StringComparison.Ordinal) ? 0 : 1).ThenBy(n => n, StringComparer.Ordinal))
        {
            var box = new CheckBox { Content = new TextBlock { Text = name, FontSize = 11.5, FontFamily = Mono }, Tag = name };
            _ruleBoxes[name] = box;
            _rules.Children.Add(box);
        }
        _ruleFilter.TextChanged += (_, _) =>
        {
            var f = _ruleFilter.Text?.Trim() ?? "";
            foreach (var (name, box) in _ruleBoxes)
            {
                box.IsVisible = f.Length == 0 || name.Contains(f, StringComparison.OrdinalIgnoreCase);
            }
        };
        side.Children.Add(Section("Fixed and Restored rules", new StackPanel
        {
            Spacing = 6,
            Children = { _ruleFilter, new Border { Height = 220, Child = new ScrollViewer { Content = _rules } } },
        }));

        var evaluate = WorkshopTheme.Primary(WorkshopTheme.IconText("play", "Evaluate", 13));
        evaluate.Click += async (_, _) => await Evaluate(Current(), "");
        var fromSave = WorkshopTheme.Outline(WorkshopTheme.IconText("folder", "State from a saved game…", 13));
        fromSave.Click += async (_, _) => await PickSave();
        side.Children.Add(new StackPanel { Spacing = 8, Children = { evaluate, fromSave, _status } });

        var sidebar = new Border
        {
            Width = 310,
            Background = B(WorkshopTheme.Side),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 0, 1, 0),
            Child = new ScrollViewer { Content = side },
        };
        _result.Content = Empty();
        var root = new DockPanel();
        DockPanel.SetDock(sidebar, Dock.Left);
        root.Children.Add(sidebar);
        root.Children.Add(new ScrollViewer { Content = _result });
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

    // the warning that runs through the page: a hypothesis is not the game
    private static Border HypotheticalBanner(bool compact = false) => new()
    {
        Background = B(Color.FromArgb(0x22, Hypo.R, Hypo.G, Hypo.B)),
        BorderBrush = B(Color.FromArgb(0x99, Hypo.R, Hypo.G, Hypo.B)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(12, compact ? 8 : 10),
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children =
            {
                WorkshopIcons.Make("alert", 16, B(Hypo)),
                new TextBlock
                {
                    Text = compact ? "Hypothetical: not the game." : "Hypothetical: not the game. The map judged under a state the original's play does not reach, to see what the texts and the code would do.",
                    FontSize = 12.5,
                    FontWeight = FontWeight.Medium,
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = compact ? 230 : 1000,
                    Foreground = B(Lighter(Hypo)),
                },
            },
        },
    };

    private static Control Empty() => new StackPanel
    {
        Margin = new Thickness(40),
        Spacing = 14,
        MaxWidth = 720,
        HorizontalAlignment = HorizontalAlignment.Left,
        Children =
        {
            new TextBlock { Text = "What if", FontSize = 24, FontWeight = FontWeight.SemiBold },
            HypotheticalBanner(),
            Words("Choose a hypothesis on the left (or one of the study's), then Evaluate: the whole map is judged again under it and compared with the original's play. The first evaluation reads the card scripts (about a minute); each one after takes seconds.", 13, WorkshopTheme.Muted),
        },
    };

    /// <summary>The hypothesis the form describes.</summary>
    internal Scenario Current() => new()
    {
        City = (_city.SelectedItem as ComboBoxItem)?.Tag as string ?? "",
        FlagBits = _bits.Where(b => b.Value.IsChecked == true).Sum(b => b.Key),
        ExactFlags = (_exact.SelectedItem as ComboBoxItem)?.Tag as int?,
        FairDay = _fair.IsChecked == true,
        PoliticsSeason = _politics.IsChecked == true,
        PoliticsSide = (_side.SelectedItem as ComboBoxItem)?.Tag is int s ? s : 0,
        Switches = _ruleBoxes.Where(r => r.Value.IsChecked == true).Select(r => r.Key).ToHashSet(StringComparer.Ordinal),
    };

    // the form shows the hypothesis (a preset sets it)
    private void Fill(Scenario s)
    {
        foreach (var (bit, box) in _bits)
        {
            box.IsChecked = (s.FlagBits & bit) != 0;
        }
        _fair.IsChecked = s.FairDay;
        _exact.SelectedIndex = Math.Max(0, Array.FindIndex(ExactValues, v => v.Value == s.ExactFlags));
        _politics.IsChecked = s.PoliticsSeason;
        _side.SelectedIndex = s.PoliticsSide switch { -1 => 0, 0 => 1, Scenario.SideNotChosen => 3, _ => 2 };
        foreach (var (name, box) in _ruleBoxes)
        {
            box.IsChecked = s.On(name);
        }
    }

    private async Task PickSave()
    {
        var top = TopLevel.GetTopLevel(View);
        if (top is null)
        {
            return;
        }
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "The saved game to read the state from",
            FileTypeFilter = [new FilePickerFileType("Saved game") { Patterns = ["*.SAV", "*.sav"] }],
        });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            await EvaluateSave(path);
        }
    }

    /// <summary>T6: the state of a saved game as the hypothesis (the place's flags, its events, facts and quests), judged.</summary>
    internal async Task EvaluateSave(string path)
    {
        var game = _ctx.Db.Meta.GetValueOrDefault("game") ?? "";
        SaveHypothesis.Result read;
        try
        {
            read = SaveHypothesis.Read(path, game);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or ArgumentException or UnauthorizedAccessException)
        {
            _status.Text = "The saved game could not be read: " + e.Message;
            return;
        }
        _saveLines = read.Lines;
        await Evaluate(read.Scenario, "the state of " + read.Scenario.Source);
    }

    /// <summary>Judges the map under <paramref name="scenario"/> and shows what changes (the engine read on first use).</summary>
    internal async Task Evaluate(Scenario scenario, string title)
    {
        Fill(scenario);
        _title = title.Length > 0 ? title : scenario.Describe();
        var log = new Progress(text => Dispatcher.UIThread.Post(() => _status.Text = text));
        _status.Text = _engine is null ? "Reading the card scripts (about a minute, once)…" : "Judging the map again…";
        try
        {
            var (engine, diff) = await Task.Run(() =>
            {
                var e = _engine ?? _load(log);
                return (e, e.Evaluate(scenario, _ctx.Renderer is { } r ? r.JobName : null, log));
            });
            _engine = engine;
            Show(diff);
            _status.Text = $"Evaluated: {diff.Summary()}.";
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or InvalidDataException)
        {
            _status.Text = "The hypothesis could not be judged: " + e.Message;
        }
    }

    /// <summary>Shows a diff already computed (the tests).</summary>
    internal void Show(WhatIfDiff diff, string? title = null)
    {
        Diff = diff;
        if (title is not null)
        {
            _title = title;
            Fill(diff.Scenario);
        }
        _result.Content = Result(diff);
    }

    private sealed class Progress(Action<string> say) : TextWriter
    {
        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void WriteLine(string? value) => say(value ?? "");
    }

    private Control Result(WhatIfDiff diff)
    {
        var page = new StackPanel { Margin = new Thickness(28, 22, 28, 28), Spacing = 0 };
        var graph = WorkshopTheme.Outline(WorkshopTheme.IconText("eye", "Show in the graph", 13));
        graph.Click += (_, _) => _showInGraph(diff, _title);
        var export = WorkshopTheme.Outline(WorkshopTheme.IconText("save", "Markdown…", 13));
        export.Click += async (_, _) => await Export(diff);
        var image = WorkshopTheme.Outline(WorkshopTheme.IconText("save", "Graph image…", 13));
        image.Click += async (_, _) => await ExportGraph(diff);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { graph, image, export } };
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(actions, Dock.Right);
        head.Children.Add(actions);
        head.Children.Add(new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = "What if: " + _title, FontSize = 22, FontWeight = FontWeight.SemiBold },
                Words(diff.Scenario.Describe(), 13, WorkshopTheme.Muted),
            },
        });
        page.Children.Add(head);
        page.Children.Add(HypotheticalBanner());
        if (diff.Scenario.Source.Length > 0 && _saveLines.Count > 0)
        {
            page.Children.Add(new Border { Height = 12 });
            page.Children.Add(Panel("The saved game", Code(string.Join("\n", _saveLines)), count: $"{_saveLines.Count - 1} items at the place"));
        }

        // the summary: what opens and what closes, by kind
        var chips = new WrapPanel { Margin = new Thickness(0, 14, 0, 16) };
        foreach (var (kind, words) in Kinds)
        {
            var opens = diff.Opens(kind).Count();
            var closes = diff.Closes(kind).Count();
            if (opens > 0)
            {
                chips.Children.Add(Count($"opens {opens} {words(opens)}", WorkshopTheme.Ok));
            }
            if (closes > 0)
            {
                chips.Children.Add(Count($"closes {closes} {words(closes)}", WorkshopTheme.Bad));
            }
        }
        if (diff.StillWithoutAWayIn.Count() is > 0 and var stuck)
        {
            chips.Children.Add(Count($"{stuck} {(stuck == 1 ? "card" : "cards")} still without a way in", WorkshopTheme.Warn));
        }
        if (chips.Children.Count == 0)
        {
            chips.Children.Add(Count("nothing changes: the original's play already allows all of it", WorkshopTheme.Faint));
        }
        page.Children.Add(chips);
        foreach (var note in diff.Notes())
        {
            page.Children.Add(new Border
            {
                Margin = new Thickness(0, 0, 0, 12),
                Padding = new Thickness(14, 8),
                CornerRadius = new CornerRadius(8),
                Background = B(WorkshopTheme.Surface),
                BorderBrush = B(WorkshopTheme.Line2),
                BorderThickness = new Thickness(1),
                MaxWidth = 1100,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = Words(note, 12.5, WorkshopTheme.Muted),
            });
        }

        foreach (var (kind, words) in Kinds)
        {
            foreach (var change in new[] { "opens", "closes" })
            {
                var list = diff.Changes.Where(c => c.Kind == kind && c.Change == change).OrderBy(c => c.Card ?? int.MaxValue).ThenBy(c => c.File, StringComparer.Ordinal).ThenBy(c => c.Block).ToList();
                if (list.Count == 0)
                {
                    continue;
                }
                var rows = new StackPanel();
                foreach (var (c, i) in list.Take(250).Select((c, i) => (c, i)))
                {
                    if (i > 0)
                    {
                        rows.Children.Add(new Border { Height = 1, Background = B(WorkshopTheme.Line), Margin = new Thickness(0, 6) });
                    }
                    rows.Children.Add(Row(c));
                }
                if (list.Count > 250)
                {
                    rows.Children.Add(None($"… and {list.Count - 250} more (in the markdown export)."));
                }
                var title = $"{char.ToUpperInvariant(words(2)[0])}{words(2)[1..]} that {(change == "opens" ? "open" : "close")}";
                page.Children.Add(Panel(title, rows, count: $"{list.Count}", accent: change == "opens" ? WorkshopTheme.Ok : WorkshopTheme.Bad));
            }
        }
        // cards whose conditions open but that nothing sends the party to, even so
        var still = diff.StillWithoutAWayIn.OrderBy(c => c.Card).ToList();
        if (still.Count > 0)
        {
            var rows = new StackPanel();
            foreach (var (c, i) in still.Select((c, i) => (c, i)))
            {
                if (i > 0)
                {
                    rows.Children.Add(new Border { Height = 1, Background = B(WorkshopTheme.Line), Margin = new Thickness(0, 6) });
                }
                rows.Children.Add(Row(c));
            }
            page.Children.Add(Panel("Cards that still have no way in", rows, count: $"{still.Count}", accent: WorkshopTheme.Warn));
        }
        return page;
    }

    private static readonly (string Kind, Func<int, string> Words)[] Kinds =
    [
        ("card", n => n == 1 ? "card" : "cards"),
        ("exit", n => n == 1 ? "exit" : "exits"),
        ("block", n => n == 1 ? "block" : "blocks"),
        ("test", n => n == 1 ? "card test" : "card tests"),
        ("rule-test", n => n == 1 ? "rule test" : "rule tests"),
        ("reader", n => n == 1 ? "reader of a changed value" : "readers of a changed value"),
        ("day-job", n => n == 1 ? "day job" : "day jobs"),
    ];

    private static Border Count(string text, Color colour)
    {
        var b = Badge(text, colour, strong: true);
        b.Margin = new Thickness(0, 0, 8, 6);
        b.Padding = new Thickness(12, 4);
        ((TextBlock)b.Child!).FontSize = 12.5;
        return b;
    }

    private Control Row(WhatIfChange c)
    {
        var top = new WrapPanel();
        if (c.Card is int card)
        {
            top.Children.Add(CardLink(_ctx, card));
        }
        if (c.To is int to)
        {
            top.Children.Add(new TextBlock { Text = "→", Margin = new Thickness(0, 0, 6, 6), VerticalAlignment = VerticalAlignment.Center, Foreground = B(WorkshopTheme.Faint) });
            top.Children.Add(CardLink(_ctx, to));
        }
        if (c.File.Length > 0)
        {
            top.Children.Add(new TextBlock { Text = $"{c.File} #{c.Block}", FontFamily = Mono, FontSize = 12, Margin = new Thickness(0, 0, 10, 6), VerticalAlignment = VerticalAlignment.Center, Foreground = B(WorkshopTheme.Accent) });
        }
        var before = VerdictBadge(c.Before);
        before.Margin = new Thickness(0, 0, 4, 6);
        top.Children.Add(before);
        top.Children.Add(new TextBlock { Text = "→", Margin = new Thickness(0, 0, 4, 6), VerticalAlignment = VerticalAlignment.Center, Foreground = B(WorkshopTheme.Faint) });
        var after = VerdictBadge(c.After);
        after.Margin = new Thickness(0, 0, 4, 6);
        top.Children.Add(after);
        var row = new StackPanel { Spacing = 2, Children = { top } };
        var what = c.Kind is "test" or "rule-test" ? Code(c.What) : Words(c.What, 12.5, WorkshopTheme.Muted);
        what.MaxWidth = 1000;
        what.HorizontalAlignment = HorizontalAlignment.Left;
        row.Children.Add(what);
        if (c.At.Line > 0)
        {
            row.Children.Add(Source(_ctx, c.At));
        }
        return row;
    }

    // the hypothesis's graph (the cards it touches lit, the exits it opens in their colour) as a PNG or an SVG
    private async Task ExportGraph(WhatIfDiff diff)
    {
        if (TopLevel.GetTopLevel(View) is not { } top)
        {
            return;
        }
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the hypothesis's graph",
            SuggestedFileName = "what-if-" + string.Concat(_title.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-') + ".png",
            FileTypeChoices = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }, new FilePickerFileType("SVG") { Patterns = ["*.svg"] }],
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            _exportGraph(diff, _title, path);
        }
    }

    /// <summary>Writes the graph of the diff shown to <paramref name="path"/> (PNG, or SVG for .svg; the tests).</summary>
    internal void ExportGraphTo(string path)
    {
        if (Diff is { } diff)
        {
            _exportGraph(diff, _title, path);
        }
    }

    private async Task Export(WhatIfDiff diff)
    {
        if (TopLevel.GetTopLevel(View) is not { } top)
        {
            return;
        }
        var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the what-if as markdown",
            SuggestedFileName = "what-if-" + string.Concat(_title.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')).Trim('-') + ".md",
            FileTypeChoices = [new FilePickerFileType("Markdown") { Patterns = ["*.md"] }],
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            File.WriteAllText(path, diff.ToMarkdown(_title));
        }
    }
}
