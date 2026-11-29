using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.CardMap;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The card view of the Cards page: the card drawn as the game shows it (its picture, a text block and its menu lines) with a block
/// picker; for the block, its status and every place that shows it, with the conditions and the source line; the card's exits by
/// destination, its ways in, the world state it reads and writes, and its script's notes; the research layer's panels when it is on.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed class CardPage
{
    private readonly CardsContext _ctx;
    private readonly ContentControl _root = new();
    // the controls of the card shown (made again for each card: a control has one parent)
    private Image _image = new();
    private TextBlock _caption = new();
    private ListBox _blocks = new();
    private ComboBox _pictures = new();
    private StackPanel _blockPanel = new();
    private CardRow? _card;
    private string _file = "";
    private int? _block;

    public CardPage(CardsContext ctx)
    {
        _ctx = ctx;
        _root.Content = new Border { Padding = new Thickness(40), Child = None("Choose a card in the graph, or search for one above.") };
    }

    private void NewControls()
    {
        _image = new Image { Width = CardRenderer.Width * 2, Height = CardRenderer.Height * 2, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapInterpolationMode(_image, BitmapInterpolationMode.None);
        _caption = new TextBlock { FontSize = 11.5, Foreground = B(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap };
        _blocks = new ListBox { Height = 330 };
        _pictures = new ComboBox { MinWidth = 140 };
        _blockPanel = new StackPanel();
        var blocks = _blocks;
        blocks.SelectionChanged += (_, _) =>
        {
            if (blocks.SelectedItem is ListBoxItem { Tag: int block })
            {
                ShowBlock(block);
            }
        };
        _pictures.SelectionChanged += (_, _) => Draw();
    }

    public Control View => _root;

    public CardRow? Card => _card;

    public int? Block => _block;

    private Control? _research;

    /// <summary>Scrolls the card's research panel into view (the shots).</summary>
    public void ShowResearch() => (_research ?? _last)?.BringIntoView();

    private Control? _last;

    /// <summary>Shows card <paramref name="number"/> at its first shown block (or <paramref name="block"/>).</summary>
    public void Show(int number, int? block = null)
    {
        if (_ctx.Db.Card(number) is not { } card)
        {
            return;
        }
        _card = card;
        _file = _ctx.Db.OwnFile(card);
        _root.Content = Build(card);
        var blocks = _ctx.Db.BlocksOf(_file).OrderBy(b => b.Index).ToList();
        var first = block ?? Uses(card).Where(u => u.Block is not null).Select(u => u.Block).FirstOrDefault() ?? blocks.FirstOrDefault()?.Index;
        var item = _blocks.Items.OfType<ListBoxItem>().FirstOrDefault(i => (int)i.Tag! == first);
        if (item is not null)
        {
            _blocks.SelectedItem = item;
            _blocks.ScrollIntoView(item);
        }
        else
        {
            ShowBlock(first);
        }
    }

    // the card's own text uses: of its own file, and of "the previous card's file" (a card that never loads its own texts)
    private IEnumerable<TextUse> Uses(CardRow card) =>
        _ctx.Db.Texts.Where(t => t.Card == card.Number && (t.File == _file || t.File == CardDatabase.PreviousFile));

    private Control Build(CardRow card)
    {
        NewControls();
        _research = null;
        var page = new StackPanel { Spacing = 0, Margin = new Thickness(28, 22, 28, 28) };
        page.Children.Add(Header(card));

        // the left column: the card as the game draws it, its pictures, its blocks
        _pictures.Items.Clear();
        foreach (var p in card.Pictures)
        {
            _pictures.Items.Add(new ComboBoxItem { Content = p, Tag = p });
        }
        _pictures.SelectedIndex = card.Pictures.Count > 0 ? 0 : -1;
        _pictures.IsVisible = card.Pictures.Count > 1;
        var frame = new Border
        {
            CornerRadius = new CornerRadius(6),
            ClipToBounds = true,
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            Child = _image,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var pictureRow = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(_pictures, Dock.Right);
        pictureRow.Children.Add(_pictures);
        pictureRow.Children.Add(_caption);
        var shown = Panel("As the game shows it", new StackPanel { Children = { frame, pictureRow } },
            extra: Badge(_ctx.Renderer is null ? "no game folder" : "drawn from your game folder", _ctx.Renderer is null ? WorkshopTheme.Warn : WorkshopTheme.Faint));

        _blocks.Items.Clear();
        var blocks = _ctx.Db.BlocksOf(_file).OrderBy(b => b.Index).ToList();
        foreach (var b in blocks)
        {
            _blocks.Items.Add(BlockItem(b));
        }
        var blockList = blocks.Count == 0 ? (Control)None(card.MsgName.Length == 0 ? "This card has no texts of its own: it only moves on." : "The message file is not in your game folder.") : _blocks;
        var counts = blocks.GroupBy(b => b.Status).OrderByDescending(g => g.Key == BlockStatus.Shown).Select(g => $"{g.Count()} {VerdictWords(g.Key).ToLowerInvariant()}");
        var picker = Panel("Blocks", blockList, count: blocks.Count > 0 ? $"{_file} · {blocks.Count} · {string.Join(", ", counts)}" : null);

        var left = new StackPanel { Width = CardRenderer.Width * 2 + 34, Children = { shown, picker } };

        // the right column: the block, the exits, the ways in, the state, the notes, the research
        var right = new StackPanel { Margin = new Thickness(18, 0, 0, 0) };
        if (card.TextSource == "names-only")
        {
            right.Children.Add(PreviousFiles(card));
        }
        right.Children.Add(_blockPanel);
        right.Children.Add(Exits(card));
        right.Children.Add(WaysIn(card));
        right.Children.Add(State(card));
        if (_ctx.Db.Notes.Where(n => n.Card == card.Number).ToList() is { Count: > 0 } notes)
        {
            var list = new StackPanel { Spacing = 10 };
            foreach (var n in notes)
            {
                list.Children.Add(new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Badge(n.Kind, NoteColour(n.Kind)), Source(_ctx, n.At) } },
                        Words(n.Text, 12, WorkshopTheme.Muted),
                    },
                });
            }
            right.Children.Add(Panel("Script notes", list, count: $"{notes.Count}"));
        }
        if (_ctx.Research is { } research)
        {
            _research = ResearchPanel(card, research);
            right.Children.Add(_research);
        }

        _last = right.Children.LastOrDefault();
        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(right, 1);
        body.Children.Add(left);
        body.Children.Add(right);
        page.Children.Add(body);
        return new ScrollViewer { Content = page };
    }

    private Control Header(CardRow card)
    {
        var title = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = $"0x{card.Number:X2}", FontSize = 26, FontWeight = FontWeight.SemiBold },
                new TextBlock { Text = card.MsgName.Length > 0 ? card.MsgName : "(no texts)", FontSize = 20, Foreground = B(WorkshopTheme.Accent), VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = CardGraph.Words(card.Class), FontSize = 16, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        var badges = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        void Add(Control c)
        {
            c.Margin = new Thickness(0, 0, 6, 4);
            badges.Children.Add(c);
        }
        Add(Badge(CardStatus.Words(card.Status), Color.Parse(GraphColors.Status(card.Status)), strong: true));
        foreach (var t in card.Themes)
        {
            Add(Badge(char.ToUpperInvariant(t[0]) + t[1..], CardGraphView.ThemeColour(t), strong: true));
        }
        if (card.TextSource == "names-only")
        {
            Add(Badge("Never loads its own texts", WorkshopTheme.Bad));
        }
        if (card.Flags.Contains("has-impossible-paths"))
        {
            Add(Badge("Has impossible paths", WorkshopTheme.Bad));
        }
        if (card.Flags.Contains("reads-place-flags"))
        {
            Add(Badge("Reads the place flags", Color.Parse("#7aa7e0")));
        }
        var graph = WorkshopTheme.Outline(WorkshopTheme.IconText("eye", "Show in the graph", 13));
        graph.Click += (_, _) => _ctx.ShowInGraph(card.Number);
        var play = WorkshopTheme.Primary(WorkshopTheme.IconText("play", "Play this card", 13));
        ToolTip.SetTip(play, "Start the game at this card on a Quick Start party, the world set as its conditions need (a preview)");
        play.Click += (_, _) => _ctx.PlayScenario(ScenarioBuilder.ForCard(_ctx.Db, _ctx.SourceRoot, card.Number));
        var branch = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Play this branch…", 13));
        ToolTip.SetTip(branch, "Play a path of choices to this card by itself in the game, its rolls shown (fixed or forced); a key takes over");
        branch.Click += (_, _) => _ctx.PlayBranch(card.Number);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { graph, branch, play } };
        var head = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        DockPanel.SetDock(buttons, Dock.Right);
        head.Children.Add(buttons);
        head.Children.Add(title);
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 18), Children = { head, new StackPanel { Orientation = Orientation.Horizontal, Children = { Source(_ctx, card.At) } }, badges } };
        if (card.Summary.Length > 0)
        {
            var summary = Words(card.Summary, 13, WorkshopTheme.Muted);
            summary.MaxWidth = 1100;
            summary.HorizontalAlignment = HorizontalAlignment.Left;
            summary.Margin = new Thickness(0, 8, 0, 0);
            stack.Children.Add(summary);
        }
        if (card.TextSource == "names-only")
        {
            stack.Children.Add(Banner(
                "This card only names its message file and never loads it: in play the screen keeps the previous card's picture, and its menu "
                + "and result texts are read from the previous card's file until something reloads the card. Its own file is shown here."));
        }
        // the research layer: what the card's code was written for (a local finding, never shipped)
        foreach (var note in _ctx.Research?.NotesAbout(card.Number) ?? [])
        {
            stack.Children.Add(ResearchBanner(note));
        }
        return stack;
    }

    private static Border Banner(string text) => new()
    {
        Margin = new Thickness(0, 12, 0, 0),
        Padding = new Thickness(14, 10),
        CornerRadius = new CornerRadius(8),
        Background = B(Color.FromArgb(0x1A, 0xE0, 0x56, 0x4E)),
        BorderBrush = B(Color.FromArgb(0x55, 0xE0, 0x56, 0x4E)),
        BorderThickness = new Thickness(1),
        MaxWidth = 1100,
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Children = { WorkshopIcons.Make("alert", 16, B(WorkshopTheme.Bad)), new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, MaxWidth = 1040 } },
        },
    };

    private static Border ResearchBanner(CardNote note) => new()
    {
        Margin = new Thickness(0, 8, 0, 0),
        Padding = new Thickness(14, 10),
        CornerRadius = new CornerRadius(8),
        Background = B(Color.FromArgb(0x1A, 0x7a, 0xa7, 0xe0)),
        BorderBrush = B(Color.FromArgb(0x66, 0x7a, 0xa7, 0xe0)),
        BorderThickness = new Thickness(1),
        MaxWidth = 1100,
        HorizontalAlignment = HorizontalAlignment.Left,
        Child = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        Badge("research", Color.Parse("#7aa7e0"), strong: true),
                        new TextBlock { Text = note.File is { } f ? $"Written for {f}" : "Research", FontSize = 13, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
                new TextBlock { Text = note.What, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, MaxWidth = 1060 },
            },
        },
    };

    // what the screen shows in play for a card that names itself without loading its file: each block it names, read from the file
    //   of the card that led here (a block that file does not have: undefined memory in the original, nothing in the port)
    private Control PreviousFiles(CardRow card)
    {
        var named = Uses(card).Where(u => u.File == CardDatabase.PreviousFile && u.Block is not null).Select(u => u.Block!.Value).Distinct().Order().ToList();
        var verdicts = _ctx.Db.Exits.Where(e => e.To == card.Number && e.From != card.Number).GroupBy(e => e.From)
            .ToDictionary(g => g.Key, g => LinkKind.Of(g.Select(e => e.Verdict)));
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(Words("In play the screen shows these texts, read from the file of the card that led here, not the card's own.", 12, WorkshopTheme.Faint));
        foreach (var from in verdicts.Keys.Order().Where(n => n != 0 && _ctx.Db.Card(n) is not null))
        {
            var fromCard = _ctx.Db.Card(from)!;
            var file = _ctx.Db.OwnFile(fromCard);
            var head = new WrapPanel { Children = { CardLink(_ctx, from) } };
            var kind = Badge(LinkKind.Words(verdicts[from]), Color.Parse(GraphColors.Link(verdicts[from])));
            kind.Margin = new Thickness(0, 0, 8, 6);
            head.Children.Add(kind);
            head.Children.Add(new TextBlock { Text = file, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Accent), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
            var rows = new StackPanel { Spacing = 3, Margin = new Thickness(12, 0, 0, 0) };
            foreach (var b in named)
            {
                var block = _ctx.Db.Block(file, b);
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("44,*") };
                row.Children.Add(new TextBlock { Text = $"#{b}", FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Faint) });
                var words = block is null
                    ? Words($"{file} has no block {b}: the original prints undefined memory", 12, WorkshopTheme.Bad)
                    : Words(block.Opening.Length > 150 ? block.Opening[..150] + "…" : block.Opening, 12, WorkshopTheme.Muted);
                words.TextWrapping = TextWrapping.Wrap;
                Grid.SetColumn(words, 1);
                row.Children.Add(words);
                rows.Children.Add(row);
            }
            content.Children.Add(new StackPanel { Children = { head, rows } });
        }
        if (content.Children.Count == 1)
        {
            content.Children.Add(None("No card leads here: nothing to read from."));
        }
        return Panel("In play: the previous card's texts", content, count: $"{named.Count} blocks named", accent: WorkshopTheme.Bad);
    }

    private static Color NoteColour(string kind) => kind.ToUpperInvariant() switch
    {
        "DORMANT" => Color.Parse("#c07a5a"),
        "BUG" => WorkshopTheme.Bad,
        "DIVERGENCE" => Color.Parse("#7aa7e0"),
        _ => WorkshopTheme.Faint,
    };

    private ListBoxItem BlockItem(BlockRow b)
    {
        var markers = _ctx.Research?.MarkersOf(b.File, b.Index).Count ?? 0;
        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var t in b.Themes)
        {
            right.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = B(CardGraphView.ThemeColour(t)), VerticalAlignment = VerticalAlignment.Center });
        }
        if (markers > 0)
        {
            right.Children.Add(Badge("earlier release", Color.Parse("#7aa7e0")));
        }
        right.Children.Add(VerdictBadge(b.Status));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("36,*,Auto"), Margin = new Thickness(0, 1) };
        var index = new TextBlock { Text = $"#{b.Index}", FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center };
        var opening = new TextBlock { Text = b.Opening, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        right.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(opening, 1);
        Grid.SetColumn(right, 2);
        row.Children.Add(index);
        row.Children.Add(opening);
        row.Children.Add(right);
        return new ListBoxItem { Content = row, Tag = b.Index, Padding = new Thickness(8, 5) };
    }

    private void ShowBlock(int? block)
    {
        _block = block;
        Draw();
        _blockPanel.Children.Clear();
        if (_card is null || block is not int index)
        {
            return;
        }
        var b = _ctx.Db.Block(_file, index);
        var content = new StackPanel { Spacing = 10 };
        if (b is not null)
        {
            var status = new WrapPanel { Children = { VerdictBadge(b.Status) } };
            if (b.MenuTwins.Count > 0)
            {
                status.Children.Add(new TextBlock { Text = $"  Menu twin of {string.Join(", ", b.MenuTwins.Select(t => $"#{t}"))}: the same choices, another opening", FontSize = 12, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center });
            }
            content.Children.Add(status);
            content.Children.Add(BlockText(b));
        }
        // every place that shows it: this card's and other cards'
        var uses = _ctx.Db.Texts.Where(t => t.Block == index && (t.File == _file || t.Card == _card.Number && t.File == CardDatabase.PreviousFile))
            .OrderBy(t => t.Card == _card.Number ? 0 : 1).ThenBy(t => t.Card).ToList();
        var shownBy = new StackPanel { Spacing = 0 };
        if (uses.Count == 0)
        {
            shownBy.Children.Add(None(b?.Status == BlockStatus.Maybe ? "No card names it by a constant; a card that loads the file computes its block at run time." : "No card names this block."));
        }
        foreach (var (u, i) in uses.Select((TextUse u, int i) => (u, i)))
        {
            if (i > 0)
            {
                shownBy.Children.Add(Rule());
            }
            shownBy.Children.Add(UseRow(u));
        }
        content.Children.Add(new TextBlock { Text = "SHOWN BY", FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint), Margin = new Thickness(0, 6, 0, 0) });
        content.Children.Add(shownBy);
        if (_ctx.Research is { } research)
        {
            content.Children.Add(BlockResearch(research, index, b));
        }
        var playBlock = WorkshopTheme.Outline(WorkshopTheme.IconText("play", "Play at this block", 13));
        var number = _card.Number;
        playBlock.Click += (_, _) => _ctx.PlayScenario(ScenarioBuilder.ForCard(_ctx.Db, _ctx.SourceRoot, number, index));
        _blockPanel.Children.Add(Panel($"Block #{index}", content, count: _file, extra: playBlock));
    }

    private Control UseRow(TextUse u)
    {
        var top = new WrapPanel();
        top.Children.Add(CardLink(_ctx, u.Card));
        var how = u.Via switch
        {
            "menu" => "its option menu",
            "text" => "a text",
            "choose" => "a choice",
            "option-lines" => "option lines",
            _ => u.Via,
        };
        top.Children.Add(new TextBlock { Text = how + (u.MenuLine is int l ? $" · after menu line {l}" : "") + (u.File == CardDatabase.PreviousFile ? " · read from the previous card's file" : ""), FontSize = 12, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 10, 6) });
        top.Children.Add(VerdictBadge(u.Verdict));
        var row = new StackPanel { Spacing = 2, Children = { top } };
        if (u.Conditions.Count > 0)
        {
            row.Children.Add(Conditions(u.Conditions));
        }
        row.Children.Add(Source(_ctx, u.At));
        return row;
    }

    // a block's words: its opening, then its menu lines numbered as the game counts them
    private static Control BlockText(BlockRow b)
    {
        if (b.Options.Count == 0)
        {
            return Quote(b.Text);
        }
        var lines = new StackPanel { Spacing = 5, Margin = new Thickness(0, 10, 0, 0) };
        for (var i = 0; i < b.Options.Count; i++)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("26,*") };
            var number = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = B(WorkshopTheme.Raised),
                VerticalAlignment = VerticalAlignment.Top,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = $"{i}", FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Muted), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            var words = new SelectableTextBlock { Text = b.Options[i].Trim(), TextWrapping = TextWrapping.Wrap, FontSize = 12.5, Foreground = B(WorkshopTheme.Text) };
            Grid.SetColumn(words, 1);
            row.Children.Add(number);
            row.Children.Add(words);
            lines.Children.Add(row);
        }
        return new Border
        {
            Background = B(WorkshopTheme.Bg),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(3, 0, 0, 0),
            Padding = new Thickness(14, 10),
            CornerRadius = new CornerRadius(0, 6, 6, 0),
            Child = new StackPanel
            {
                Children =
                {
                    new SelectableTextBlock { Text = b.Opening.Trim(), TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 19, Foreground = B(WorkshopTheme.Text) },
                    lines,
                },
            },
        };
    }

    private static Border Quote(string text) => new()
    {
        Background = B(WorkshopTheme.Bg),
        BorderBrush = B(WorkshopTheme.Line),
        BorderThickness = new Thickness(3, 0, 0, 0),
        Padding = new Thickness(14, 10),
        CornerRadius = new CornerRadius(0, 6, 6, 0),
        Child = new SelectableTextBlock { Text = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\n\s*\n(\s*\n)+", "\n\n"), TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 19, Foreground = B(WorkshopTheme.Text) },
    };

    private void Draw()
    {
        if (_card is null)
        {
            return;
        }
        var picture = (_pictures.SelectedItem as ComboBoxItem)?.Tag as string ?? _card.Pictures.FirstOrDefault() ?? "";
        if (_ctx.Renderer is { } renderer)
        {
            try
            {
                _image.Source = Bitmap(renderer.Card(picture, _file, _block));
            }
            catch (Exception e) when (e is IOException or InvalidDataException or Content.Formats.Graphics.PicDecodeException)
            {
                _image.Source = null;
            }
        }
        _caption.Text = $"{(picture.Length > 0 ? $"Picture {picture}" : "No picture")}{(_block is int b ? $" · block #{b} of {_file}" : "")} · the text's variables as written";
    }

    private Control Exits(CardRow card)
    {
        var exits = _ctx.Db.Exits.Where(e => e.From == card.Number).ToList();
        var list = new StackPanel();
        if (exits.Count == 0)
        {
            list.Children.Add(None("No exit traced."));
        }
        var groups = exits.GroupBy(e => e.To is int t ? $"card:{t}" : $"special:{e.Special}{e.Expression}")
            .OrderBy(g => g.First().To == card.Number ? 1 : 0).ThenBy(g => g.First().To ?? int.MaxValue).ToList();
        foreach (var (g, i) in groups.Select((g, i) => (g, i)))
        {
            if (i > 0)
            {
                list.Children.Add(Rule());
            }
            var first = g.First();
            var kind = LinkKind.Of(g.Select(e => e.Verdict));
            var head = new WrapPanel();
            if (first.To is int to)
            {
                head.Children.Add(CardLink(_ctx, to, to == card.Number ? "(stays on the card)" : null));
            }
            else
            {
                head.Children.Add(new TextBlock { Text = first.Special.Length > 0 ? first.Special : first.Expression, FontSize = 12.5, FontWeight = FontWeight.Medium, Margin = new Thickness(0, 0, 10, 6), VerticalAlignment = VerticalAlignment.Center });
            }
            var badge = Badge(LinkKind.Words(kind), Color.Parse(GraphColors.Link(kind)));
            badge.Margin = new Thickness(0, 0, 8, 6);
            head.Children.Add(badge);
            head.Children.Add(new TextBlock { Text = $"{g.Count()} exit{(g.Count() == 1 ? "" : "s")}", FontSize = 12, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
            list.Children.Add(head);
            // the exits with the same conditions, verdict and source line once, with all their menu lines
            foreach (var same in g.GroupBy(e => (e.Verdict, e.At, Others: string.Join(" && ", e.Conditions.Where(c => !c.Text.StartsWith("menu line ", StringComparison.Ordinal)).Select(c => c.Text))))
                .OrderBy(x => x.Min(e => e.MenuLine ?? -1)))
            {
                var e = same.First();
                var lines = same.Where(x => x.MenuLine is not null).Select(x => x.MenuLine!.Value).Distinct().Order().ToList();
                var line = new Grid { ColumnDefinitions = new ColumnDefinitions("112,*"), Margin = new Thickness(4, 2, 0, 6) };
                var left = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new TextBlock { Text = lines.Count == 0 ? "Always" : lines.Count == 1 ? $"Menu line {lines[0]}" : $"Menu lines {Ranges(lines)}", FontSize = 11.5, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap },
                        VerdictBadge(e.Verdict),
                    },
                };
                left.Children[1].HorizontalAlignment = HorizontalAlignment.Left;
                var detail = new StackPanel { Spacing = 2 };
                var conditions = e.Conditions.Where(c => !c.Text.StartsWith("menu line ", StringComparison.Ordinal)).ToList();
                detail.Children.Add(conditions.Count > 0 ? Conditions(conditions) : None("no other condition"));
                detail.Children.Add(Source(_ctx, e.At));
                Grid.SetColumn(detail, 1);
                line.Children.Add(left);
                line.Children.Add(detail);
                list.Children.Add(line);
            }
        }
        var kinds = exits.GroupBy(e => e.Verdict).Select(g => $"{g.Count()} {VerdictWords(g.Key).ToLowerInvariant()}");
        return Panel("Exits", list, count: exits.Count > 0 ? string.Join(" · ", kinds) : null);
    }

    // 0, 1, 2, 3, 5 → "0–3, 5"
    private static string Ranges(List<int> numbers)
    {
        var parts = new List<string>();
        for (var i = 0; i < numbers.Count; i++)
        {
            var j = i;
            while (j + 1 < numbers.Count && numbers[j + 1] == numbers[j] + 1)
            {
                j++;
            }
            parts.Add(j - i >= 2 ? $"{numbers[i]}–{numbers[j]}" : j > i ? $"{numbers[i]}, {numbers[j]}" : $"{numbers[i]}");
            i = j;
        }
        return string.Join(", ", parts);
    }

    private Control WaysIn(CardRow card)
    {
        var content = new StackPanel { Spacing = 8 };
        var into = _ctx.Db.Into(card.Number).ToList();
        if (into.Count > 0)
        {
            var possible = _ctx.Db.Exits.Where(e => e.To == card.Number && e.From != card.Number).GroupBy(e => e.From).ToDictionary(g => g.Key, g => LinkKind.Of(g.Select(e => e.Verdict)));
            var chips = new WrapPanel();
            foreach (var n in into)
            {
                chips.Children.Add(CardLink(_ctx, n, possible.GetValueOrDefault(n) is LinkKind.Possible or null ? null : $"({LinkKind.Words(possible[n]).ToLowerInvariant()})"));
            }
            content.Children.Add(new TextBlock { Text = "FROM THESE CARDS", FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint) });
            content.Children.Add(chips);
        }
        foreach (var mode in card.ModeEntries)
        {
            var badge = Badge("Restored only", Color.Parse("#c9a54a"));
            content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { badge, Words(mode, 12, WorkshopTheme.Muted) } });
        }
        foreach (var other in card.OtherEntries)
        {
            content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { WorkshopIcons.Make("arrow-right", 13, B(WorkshopTheme.Faint)), Words(other, 12, WorkshopTheme.Muted) } });
        }
        if (card.Status == CardStatus.RestoredOnly)
        {
            content.Children.Add(Words("In the original's play nothing reaches this card: every way in needs a Fixed or Restored rule.", 12, Color.Parse("#c9a54a")));
        }
        if (into.Count == 0 && card.OtherEntries.Count == 0 && card.ModeEntries.Count == 0)
        {
            content.Children.Add(None("No traced way in. A battle map the game builds from its data may place it (mines, castles)."));
        }
        var outs = _ctx.Db.OutOf(card.Number).ToList();
        if (outs.Count > 0)
        {
            var chips = new WrapPanel();
            foreach (var n in outs)
            {
                chips.Children.Add(CardLink(_ctx, n));
            }
            content.Children.Add(new TextBlock { Text = "LEADS TO", FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint), Margin = new Thickness(0, 6, 0, 0) });
            content.Children.Add(chips);
        }
        return Panel("Ways in and out", content, count: $"{into.Count} in · {outs.Count} out");
    }

    private Control State(CardRow card)
    {
        var access = _ctx.Db.Access.Where(a => a.Card == card.Number).ToList();
        if (access.Count == 0)
        {
            return new Border();
        }
        var list = new StackPanel { Spacing = 6 };
        foreach (var g in access.GroupBy(a => a.Key).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var key = new Button
            {
                Content = new TextBlock { Text = g.Key, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Accent) },
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
            };
            ToolTip.SetTip(key, "Open the world-state item");
            key.Click += (_, _) => _ctx.OpenState(g.Key);
            var rows = new StackPanel { Spacing = 3, Margin = new Thickness(12, 2, 0, 4) };
            foreach (var a in g.DistinctBy(a => (a.Kind, a.Detail, a.At)).Take(12))
            {
                var line = new WrapPanel();
                var kind = Badge(a.Kind, a.Kind == "write" ? WorkshopTheme.Accent : a.Kind == "test" ? Color.Parse("#7aa7e0") : WorkshopTheme.Faint);
                kind.Margin = new Thickness(0, 0, 8, 2);
                line.Children.Add(kind);
                var code = Code(a.Detail.Length > 0 ? a.Detail : a.Expression);
                code.MaxWidth = 560;
                code.Margin = new Thickness(0, 0, 8, 2);
                line.Children.Add(code);
                if (a.Kind == "test" && a.Verdict.Length > 0)
                {
                    var verdict = VerdictBadge(a.Verdict);
                    if (a.Why.Length > 0)
                    {
                        ToolTip.SetTip(verdict, a.Why);
                    }
                    line.Children.Add(verdict);
                }
                rows.Children.Add(line);
            }
            list.Children.Add(key);
            list.Children.Add(rows);
        }
        return Panel("World state", list, count: $"{access.Select(a => a.Key).Distinct().Count()} items · {access.Count(a => a.Verdict == "never true")} tests never true");
    }

    // ---------------------------------------------------------------- the research layer

    private Control ResearchPanel(CardRow card, ResearchLayer research)
    {
        var content = new StackPanel { Spacing = 10 };
        var rows = research.RegisterRows(card);
        content.Children.Add(Sub("Restoration register", rows.Count));
        if (rows.Count == 0)
        {
            content.Children.Add(None("No row names this card."));
        }
        foreach (var r in rows)
        {
            content.Children.Add(new StackPanel
            {
                Spacing = 3,
                Children =
                {
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = r.Id, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Accent) }, Badge(r.Status, WorkshopTheme.Faint), Badge(r.Kind, WorkshopTheme.Faint) } },
                    Words(r.Title, 12.5),
                    Words($"names it as “{r.Matched}”", 11, WorkshopTheme.Faint),
                },
            });
        }
        var markers = research.MarkersOf(card, _ctx.Db);
        content.Children.Add(Sub("Earlier releases", markers.Count));
        if (markers.Count == 0)
        {
            content.Children.Add(None("No proven difference of 483.04–.06 here."));
        }
        foreach (var m in markers)
        {
            content.Children.Add(MarkerRow(m));
        }
        var notes = research.Notes(card);
        content.Children.Add(Sub("Local notes", notes.Count));
        if (notes.Count == 0)
        {
            content.Children.Add(None(research.LocalFolder is null ? "No local notes folder." : "No local note names this card."));
        }
        foreach (var n in notes.Take(25))
        {
            content.Children.Add(new StackPanel
            {
                Spacing = 2,
                Children = { new TextBlock { Text = $"{n.File}:{n.Line}", FontFamily = Mono, FontSize = 10.5, Foreground = B(WorkshopTheme.Faint) }, Words(n.Text, 12, WorkshopTheme.Muted) },
            });
        }
        return Panel("Research", content, extra: Badge("developer layer · not shipped", Color.Parse("#7aa7e0")), accent: Color.Parse("#7aa7e0"));
    }

    private static Control Sub(string title, int count) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 6,
        Margin = new Thickness(0, 6, 0, 0),
        Children =
        {
            new TextBlock { Text = title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint) },
            new TextBlock { Text = $"{count}", FontSize = 10.5, Foreground = B(WorkshopTheme.Faint) },
        },
    };

    private static Control MarkerRow(ReleaseMarker m)
    {
        var where = m.File is not null ? $"{m.File}{(m.Blocks is { Count: > 0 } b ? " " + string.Join(", ", b) : "")}" : m.Card is int c ? $"card 0x{c:X2}" : m.Link ?? "";
        return new StackPanel
        {
            Spacing = 3,
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Badge(m.Releases, Color.Parse("#7aa7e0"), strong: true), new TextBlock { Text = where, FontFamily = Mono, FontSize = 11.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center } } },
                Words(m.What, 12.5),
            },
        };
    }

    private Control BlockResearch(ResearchLayer research, int index, BlockRow? b)
    {
        var content = new StackPanel { Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var m in research.MarkersOf(_file, index))
        {
            content.Children.Add(MarkerRow(m));
        }
        foreach (var r in research.RegisterRows(_file, index))
        {
            content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { new TextBlock { Text = r.Id, FontFamily = Mono, FontSize = 12, Foreground = B(WorkshopTheme.Accent) }, Words(r.Title, 12) } });
        }
        if (research.CompareFolder is { } folder)
        {
            var other = research.CompareBlock(_file, index);
            var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,14,*") };
            var mine = new StackPanel { Spacing = 4, Children = { Words("Your game (483.07)", 11, WorkshopTheme.Faint), b is null ? None("—") : BlockText(b) } };
            var theirs = new StackPanel { Spacing = 4, Children = { Words(Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), 11, WorkshopTheme.Faint), other is null ? None("Not in that folder.") : BlockText(other) } };
            Grid.SetColumn(theirs, 2);
            grid.Children.Add(mine);
            grid.Children.Add(theirs);
            var same = other is not null && b is not null && other.Text.Trim() == b.Text.Trim();
            content.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Words("Beside another release", 11.5, WorkshopTheme.Muted), Badge(other is null ? "missing there" : same ? "same text" : "differs", other is null ? WorkshopTheme.Warn : same ? WorkshopTheme.Ok : Color.Parse("#7aa7e0")) } });
            content.Children.Add(grid);
        }
        if (content.Children.Count == 0)
        {
            return new Border();
        }
        return new Border
        {
            BorderBrush = B(Color.FromArgb(0x60, 0x7a, 0xa7, 0xe0)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 4, 12, 10),
            Margin = new Thickness(0, 8, 0, 0),
            Child = new StackPanel { Children = { Sub("Research", content.Children.Count), content } },
        };
    }
}
