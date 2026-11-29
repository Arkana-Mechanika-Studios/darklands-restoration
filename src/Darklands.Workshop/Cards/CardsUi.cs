using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Darklands.CardMap;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardsPage;

/// <summary>What the Cards page's views share: the database, the renderer, the research layer, and how to go to a card or a state item.</summary>
// Not in the original: the Workshop's Cards page.
internal sealed class CardsContext(CardDatabase db, CardRenderer? renderer, ResearchLayer? research, string sourceRoot)
{
    public CardDatabase Db { get; } = db;

    public CardRenderer? Renderer { get; } = renderer;

    /// <summary>The research layer (null: off, as in every release build).</summary>
    public ResearchLayer? Research { get; } = research;

    public string SourceRoot { get; } = sourceRoot;

    public Action<int> OpenCard { get; set; } = _ => { };

    public Action<int> ShowInGraph { get; set; } = _ => { };

    public Action<string> OpenState { get; set; } = _ => { };

    /// <summary>"Play this card": shows the scenario and starts the game with it.</summary>
    public Action<Darklands.Simulation.GameScenario> PlayScenario { get; set; } = _ => { };

    /// <summary>"Play this branch": the paths to a card, one picked and played by itself in the game.</summary>
    public Action<int> PlayBranch { get; set; } = _ => { };

    private readonly Dictionary<int, Bitmap?> _thumbs = [];

    /// <summary>A card's picture, small (its first picture), for the graph's nodes.</summary>
    public Bitmap? Thumbnail(int card)
    {
        if (_thumbs.TryGetValue(card, out var known))
        {
            return known;
        }
        Bitmap? result = null;
        if (Renderer is not null && Db.Card(card) is { Pictures.Count: > 0 } row)
        {
            var image = row.Pictures.Select(p => Renderer.Thumbnail(p, 124)).FirstOrDefault(i => i is not null);
            result = image is null ? null : CardsUi.Bitmap(image);
        }
        _thumbs[card] = result;
        return result;
    }
}

/// <summary>The Cards page's look: panels, badges, chips and links in the Workshop's theme.</summary>
internal static class CardsUi
{
    public static readonly FontFamily Mono = new("Cascadia Mono, Consolas, Menlo, DejaVu Sans Mono, monospace");

    public static IBrush B(Color c) => WorkshopTheme.Brush(c);

    public static IBrush B(string hex) => WorkshopTheme.Brush(Color.Parse(hex));

    /// <summary>An ARGB image as a bitmap.</summary>
    public static WriteableBitmap Bitmap(ArgbImage image)
    {
        var bitmap = new WriteableBitmap(new PixelSize(image.Width, image.Height), new Vector(96, 96), Avalonia.Platform.PixelFormat.Bgra8888, Avalonia.Platform.AlphaFormat.Opaque);
        using var frame = bitmap.Lock();
        for (var row = 0; row < image.Height; row++)
        {
            var line = Array.ConvertAll(image.Pixels[(row * image.Width)..((row + 1) * image.Width)], v => unchecked((int)v));
            System.Runtime.InteropServices.Marshal.Copy(line, 0, frame.Address + row * frame.RowBytes, image.Width);
        }
        return bitmap;
    }

    /// <summary>A verdict's colour (possible, impossible, dormant, mode-only, no-entry; a test's "never true").</summary>
    public static Color VerdictColour(string verdict) => verdict switch
    {
        Verdicts.Possible or "can be true" or "always true" or BlockStatus.Shown => WorkshopTheme.Ok,
        Verdicts.Impossible or "never true" or BlockStatus.Impossible => WorkshopTheme.Bad,
        "restored only" => Color.Parse("#c9a54a"),
        Verdicts.Dormant => Color.Parse("#c07a5a"),
        Verdicts.ModeOnly or BlockStatus.ModeOnly => Color.Parse("#c9a54a"),
        Verdicts.NoEntry or BlockStatus.NoEntry => Color.Parse("#7d8089"),
        BlockStatus.Maybe => Color.Parse("#7aa7e0"),
        BlockStatus.NeverNamed => WorkshopTheme.Warn,
        "offered" or CardStatus.AllShown or "All shown" => WorkshopTheme.Ok,
        "never" => WorkshopTheme.Bad,
        _ => WorkshopTheme.Faint,
    };

    /// <summary>The words for a verdict or a block status.</summary>
    public static string VerdictWords(string verdict) => verdict switch
    {
        Verdicts.Possible => "Possible",
        Verdicts.Impossible => "Impossible",
        Verdicts.Dormant => "Dormant",
        Verdicts.ModeOnly => "Restored / Fixed only",
        Verdicts.NoEntry => "No way in",
        BlockStatus.Shown => "Shown",
        BlockStatus.Maybe => "Maybe (computed)",
        BlockStatus.NeverNamed => "Never named",
        "never true" => "Never true",
        "restored only" => "Restored only",
        "can be true" => "Can be true",
        "always true" => "Always true",
        "" => "—",
        _ => verdict,
    };

    /// <summary>A small rounded badge: a tinted fill, the colour's text.</summary>
    public static Border Badge(string text, Color colour, bool strong = false) => new()
    {
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(8, 1.5, 8, 2),
        Background = B(Color.FromArgb(strong ? (byte)0x55 : (byte)0x26, colour.R, colour.G, colour.B)),
        BorderBrush = B(Color.FromArgb(0x60, colour.R, colour.G, colour.B)),
        BorderThickness = new Thickness(1),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = 11, FontWeight = FontWeight.Medium, Foreground = B(Lighter(colour)) },
    };

    public static Border VerdictBadge(string verdict) => Badge(VerdictWords(verdict), VerdictColour(verdict));

    public static Color Lighter(Color c) => Color.FromRgb((byte)(c.R + (255 - c.R) * 0.35), (byte)(c.G + (255 - c.G) * 0.35), (byte)(c.B + (255 - c.B) * 0.35));

    /// <summary>A condition as a chip: its code in a small monospace, its verdict as its edge colour; why on hover.</summary>
    public static Control ConditionChip(Condition c)
    {
        var colour = VerdictColour(c.Verdict);
        var chip = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2),
            Margin = new Thickness(0, 0, 5, 5),
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(Color.FromArgb(c.Verdict == Verdicts.Possible ? (byte)0x40 : (byte)0xC0, colour.R, colour.G, colour.B)),
            BorderThickness = new Thickness(c.Verdict == Verdicts.Possible ? 1 : 1.5),
            Child = new TextBlock
            {
                Text = c.Text,
                FontFamily = Mono,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 520,
                Foreground = B(c.Verdict == Verdicts.Possible ? WorkshopTheme.Muted : Lighter(colour)),
            },
        };
        if (c.Verdict != Verdicts.Possible || c.Why.Length > 0)
        {
            ToolTip.SetTip(chip, $"{VerdictWords(c.Verdict)}{(c.Why.Length > 0 ? ": " + c.Why : "")}");
        }
        return chip;
    }

    public static WrapPanel Conditions(IEnumerable<Condition> conditions, bool skipMenuLines = false)
    {
        var panel = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var c in conditions.Where(c => !skipMenuLines || !c.Text.StartsWith("menu line ", StringComparison.Ordinal)))
        {
            panel.Children.Add(ConditionChip(c));
        }
        return panel;
    }

    /// <summary>A source line, quiet and monospace; a click opens the file (its tip says where).</summary>
    public static Control Source(CardsContext ctx, Spot at)
    {
        var text = new TextBlock { Text = at.ToString(), FontFamily = Mono, FontSize = 10.5, Foreground = B(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis };
        var button = new Button
        {
            Content = text,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        ToolTip.SetTip(button, "Open the source file");
        button.Click += (_, _) =>
        {
            var path = Path.Combine(ctx.SourceRoot, at.File.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(path) && TopLevel.GetTopLevel(button) is { } top)
            {
                _ = top.Launcher.LaunchFileInfoAsync(new FileInfo(path));
            }
        };
        return button;
    }

    /// <summary>A card as a link chip: its status dot, number and MSG name; a click opens it.</summary>
    public static Button CardLink(CardsContext ctx, int number, string? note = null)
    {
        var card = ctx.Db.Card(number);
        var dot = new Ellipse(card is null ? WorkshopTheme.Faint : Color.Parse(GraphColors.Status(card.Status)));
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children =
            {
                dot,
                new TextBlock { Text = $"0x{number:X2}", FontWeight = FontWeight.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = card?.MsgName ?? "", FontSize = 11.5, Foreground = B(WorkshopTheme.Muted), VerticalAlignment = VerticalAlignment.Center },
            },
        };
        if (note is not null)
        {
            content.Children.Add(new TextBlock { Text = note, FontSize = 11, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center });
        }
        var button = new Button
        {
            Content = content,
            Background = B(WorkshopTheme.Raised),
            BorderBrush = B(WorkshopTheme.Line2),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(9, 3),
            Margin = new Thickness(0, 0, 6, 6),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        ToolTip.SetTip(button, card is null ? "not a card of the table" : $"{CardGraph.Words(card.Class)} · {CardStatus.Words(card.Status)}\nOpen the card");
        button.Click += (_, _) => ctx.OpenCard(number);
        return button;
    }

    private sealed class Ellipse : Control
    {
        private readonly IBrush _brush;

        public Ellipse(Color colour)
        {
            _brush = B(colour);
            Width = 8;
            Height = 8;
            VerticalAlignment = VerticalAlignment.Center;
        }

        public override void Render(DrawingContext context) => context.DrawEllipse(_brush, null, new Rect(Bounds.Size).Center, 4, 4);
    }

    /// <summary>A panel: a titled card of the page (a heading, an optional count, a right-side extra, its content).</summary>
    public static Border Panel(string title, Control content, string? count = null, Control? extra = null, Color? accent = null)
    {
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        if (extra is not null)
        {
            DockPanel.SetDock(extra, Dock.Right);
            heading.Children.Add(extra);
        }
        var words = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        words.Children.Add(new TextBlock { Text = title, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = B(WorkshopTheme.Text), VerticalAlignment = VerticalAlignment.Center });
        if (count is not null)
        {
            words.Children.Add(new TextBlock { Text = count, FontSize = 12, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Center });
        }
        heading.Children.Add(words);
        return new Border
        {
            Background = B(WorkshopTheme.Surface),
            BorderBrush = B(accent is { } a ? Color.FromArgb(0x70, a.R, a.G, a.B) : WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14),
            Margin = new Thickness(0, 0, 0, 14),
            Child = new StackPanel { Children = { heading, content } },
        };
    }

    /// <summary>A row of a panel: a quiet label on the left, the value on the right.</summary>
    public static Control Field(string label, Control value)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*"), Margin = new Thickness(0, 2, 0, 4) };
        var l = new TextBlock { Text = label, FontSize = 12, Foreground = B(WorkshopTheme.Faint), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0) };
        Grid.SetColumn(value, 1);
        grid.Children.Add(l);
        grid.Children.Add(value);
        return grid;
    }

    public static TextBlock Words(string text, double size = 12.5, Color? colour = null, bool wrap = true) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = B(colour ?? WorkshopTheme.Text),
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
    };

    public static TextBlock Code(string text, double size = 11.5) => new()
    {
        Text = text,
        FontFamily = Mono,
        FontSize = size,
        Foreground = B(WorkshopTheme.Muted),
        TextWrapping = TextWrapping.Wrap,
    };

    /// <summary>A thin rule between the items of a panel.</summary>
    public static Control Rule() => new Border { Height = 1, Background = B(WorkshopTheme.Line), Margin = new Thickness(0, 8) };

    /// <summary>Quiet words for an empty list.</summary>
    public static TextBlock None(string text) => Words(text, 12, WorkshopTheme.Faint);

    /// <summary>A segmented toggle: one of <paramref name="items"/> chosen.</summary>
    public static Border Segmented(IReadOnlyList<(string Key, string Words)> items, string chosen, Action<string> choose, out Func<string, SegmentButton?> find)
    {
        var buttons = new List<(string Key, Avalonia.Controls.Primitives.ToggleButton Button)>();
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (key, words) in items)
        {
            var b = new Avalonia.Controls.Primitives.ToggleButton
            {
                Content = new TextBlock { Text = words, FontSize = 12.5 },
                IsChecked = key == chosen,
                Padding = new Thickness(12, 4),
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(0),
            };
            buttons.Add((key, b));
            b.Click += (_, _) =>
            {
                foreach (var (k, other) in buttons)
                {
                    other.IsChecked = k == key;
                }
                choose(key);
            };
            row.Children.Add(b);
        }
        find = key => buttons.FirstOrDefault(b => b.Key == key).Button is { } t ? new SegmentButton(t, [.. buttons.Select(b => b.Button)]) : null;
        return new Border
        {
            Background = B(WorkshopTheme.Bg),
            BorderBrush = B(WorkshopTheme.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(3),
            Child = row,
        };
    }

    /// <summary>A segmented button, to press from the code (the views' own links and the tests).</summary>
    internal sealed class SegmentButton(Avalonia.Controls.Primitives.ToggleButton button, IReadOnlyList<Avalonia.Controls.Primitives.ToggleButton> all)
    {
        /// <summary>Pressed: chosen, and its action run.</summary>
        public void Press() => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        /// <summary>Shown as chosen, its action not run.</summary>
        public void Mark()
        {
            foreach (var b in all)
            {
                b.IsChecked = ReferenceEquals(b, button);
            }
        }
    }
}
