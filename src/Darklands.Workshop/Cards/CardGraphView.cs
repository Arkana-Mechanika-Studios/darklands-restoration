using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The cards' graph, drawn: each card a box with its picture, number, MSG name and status colour; each link a curve with an arrow,
/// solid when possible, dashed red when impossible, dotted gold when only a Restored or Fixed rule takes it. Drag to pan, the wheel
/// to zoom (about the pointer), a click selects, a double click opens the card.
/// </summary>
// Not in the original: the Workshop's Cards page (stage 1, the explorer).
internal sealed class CardGraphView : Control
{
    private CardDatabase? _db;
    private GraphLayout? _layout;
    private Func<int, Bitmap?>? _thumbnail;
    private IReadOnlySet<int>? _matches;
    private Point _offset;
    private double _zoom = 1;
    private Point? _dragFrom;
    private Point _dragOffset;
    private bool _dragged;
    private int? _hover;

    /// <summary>The selected card (the page's card).</summary>
    public int? Selected { get; private set; }

    public event Action<int>? CardSelected;

    public event Action<int>? CardOpened;

    public GraphLayout? Graph => _layout;

    /// <summary>Links a hypothesis opens (what if): drawn in their own colour, over the others.</summary>
    public IReadOnlySet<(int From, int To)> Opened { get; set; } = new HashSet<(int, int)>();

    /// <summary>The colour of what a hypothesis opens.</summary>
    internal static readonly Color OpenedColour = Color.Parse("#e0a03a");

    public double Zoom => _zoom;

    public CardGraphView()
    {
        ClipToBounds = true;
        Focusable = true;
    }

    /// <summary>Shows <paramref name="layout"/>; <paramref name="matches"/> are drawn strong, the rest dimmed (null: all strong).</summary>
    public void Show(CardDatabase db, GraphLayout layout, Func<int, Bitmap?> thumbnail, IReadOnlySet<int>? matches, int? selected, bool fit = true)
    {
        _db = db;
        _layout = layout;
        _thumbnail = thumbnail;
        _matches = matches;
        Selected = selected;
        if (fit)
        {
            Fit();
        }
        InvalidateVisual();
    }

    public void Select(int? card)
    {
        Selected = card;
        InvalidateVisual();
    }

    /// <summary>The whole graph in view (at most at 1:1).</summary>
    public void Fit()
    {
        if (_layout is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            _zoom = 1;
            _offset = new Point(24, 24);
            return;
        }
        // room at the top for the graph's title, at the bottom for the selection and the zoom buttons
        const double margin = 32;
        const double top = 78;
        const double bottom = 40;
        var zx = (Bounds.Width - 2 * margin) / Math.Max(1, _layout.Width);
        var zy = (Bounds.Height - top - bottom) / Math.Max(1, _layout.Height);
        _zoom = Math.Clamp(Math.Min(zx, zy), 0.05, 1.0);
        _offset = new Point((Bounds.Width - _layout.Width * _zoom) / 2, top + (Bounds.Height - top - bottom - _layout.Height * _zoom) / 2);
        InvalidateVisual();
    }

    /// <summary>Centres the view on a card (keeping the zoom, or bringing it to a readable size).</summary>
    public void CenterOn(int card)
    {
        if (_layout?.Node(card) is not { } n)
        {
            return;
        }
        _zoom = Math.Max(_zoom, 0.7);
        _offset = new Point(Bounds.Width / 2 - n.CenterX * _zoom, Bounds.Height / 2 - n.CenterY * _zoom);
        InvalidateVisual();
    }

    public void ZoomBy(double factor) => ZoomAt(new Point(Bounds.Width / 2, Bounds.Height / 2), factor);

    private void ZoomAt(Point at, double factor)
    {
        var zoom = Math.Clamp(_zoom * factor, 0.04, 3);
        var world = new Point((at.X - _offset.X) / _zoom, (at.Y - _offset.Y) / _zoom);
        _zoom = zoom;
        _offset = new Point(at.X - world.X * _zoom, at.Y - world.Y * _zoom);
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        if (e.PreviousSize.Width <= 0 || e.PreviousSize.Height <= 0)
        {
            Fit();
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        ZoomAt(e.GetPosition(this), e.Delta.Y > 0 ? 1.15 : 1 / 1.15);
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        _dragFrom = e.GetPosition(this);
        _dragOffset = _offset;
        _dragged = false;
        e.Pointer.Capture(this);
        if (e.ClickCount == 2 && Hit(e.GetPosition(this)) is int card)
        {
            CardOpened?.Invoke(card);
            _dragFrom = null;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var at = e.GetPosition(this);
        if (_dragFrom is { } from)
        {
            var d = at - from;
            if (Math.Abs(d.X) + Math.Abs(d.Y) > 3)
            {
                _dragged = true;
            }
            if (_dragged)
            {
                _offset = _dragOffset + d;
                InvalidateVisual();
            }
            return;
        }
        var hover = Hit(at);
        if (hover != _hover)
        {
            _hover = hover;
            Cursor = hover is null ? Cursor.Default : new Cursor(StandardCursorType.Hand);
            ToolTip.SetTip(this, hover is int h && _db?.Card(h) is { } c
                ? $"{c.Label} · {CardGraph.Words(c.Class)}\n{CardStatus.Words(c.Status)}" + (c.TextSource == "names-only" ? "\nNever loads its own texts: shows the previous card's" : "")
                : null);
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragFrom is not null && !_dragged && Hit(e.GetPosition(this)) is int card)
        {
            Selected = card;
            CardSelected?.Invoke(card);
            InvalidateVisual();
        }
        _dragFrom = null;
        e.Pointer.Capture(null);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Add or Key.OemPlus)
        {
            ZoomBy(1.2);
        }
        else if (e.Key is Key.Subtract or Key.OemMinus)
        {
            ZoomBy(1 / 1.2);
        }
        else if (e.Key == Key.D0 || e.Key == Key.F)
        {
            Fit();
        }
        else if (e.Key == Key.Enter && Selected is int s)
        {
            CardOpened?.Invoke(s);
        }
    }

    private int? Hit(Point at)
    {
        if (_layout is null)
        {
            return null;
        }
        var world = new Point((at.X - _offset.X) / _zoom, (at.Y - _offset.Y) / _zoom);
        return _layout.Nodes.FirstOrDefault(n => world.X >= n.X && world.X <= n.X + n.Width && world.Y >= n.Y && world.Y <= n.Y + n.Height)?.Card;
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(WorkshopTheme.Brush(WorkshopTheme.Bg), new Rect(Bounds.Size));
        DrawGrid(context);
        if (_layout is null || _db is null)
        {
            return;
        }
        using (context.PushTransform(Matrix.CreateScale(_zoom, _zoom) * Matrix.CreateTranslation(_offset.X, _offset.Y)))
        {
            Draw(context, _db, _layout, _thumbnail, _matches, Selected, _hover, _zoom, Opened);
        }
    }

    private void DrawGrid(DrawingContext context)
    {
        // a quiet dot grid that moves with the graph (the canvas reads as a canvas)
        var step = 32 * _zoom;
        if (step < 10)
        {
            return;
        }
        var brush = WorkshopTheme.Brush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
        var startX = _offset.X % step;
        var startY = _offset.Y % step;
        for (var x = startX; x < Bounds.Width; x += step)
        {
            for (var y = startY; y < Bounds.Height; y += step)
            {
                context.FillRectangle(brush, new Rect(x, y, 1.2, 1.2));
            }
        }
    }

    private static readonly Typeface Ui = new(WorkshopTheme.UiFont);
    private static readonly Typeface UiBold = new(WorkshopTheme.UiFont, FontStyle.Normal, FontWeight.SemiBold);

    /// <summary>Draws the graph in its own coordinates (the view and the PNG export).</summary>
    internal static void Draw(DrawingContext context, CardDatabase db, GraphLayout layout, Func<int, Bitmap?>? thumbnail, IReadOnlySet<int>? matches,
        int? selected, int? hover, double zoom, IReadOnlySet<(int From, int To)>? opened = null)
    {
        opened ??= new HashSet<(int, int)>();
        var detailed = zoom >= 0.32;
        var related = selected is int s ? layout.Edges.Where(e => e.From == s || e.To == s).SelectMany(e => new[] { e.From, e.To }).ToHashSet() : [];
        // a crowded graph (the whole map) keeps its links quiet; the selected card's stand out
        var crowded = layout.Nodes.Count > 120;
        // the links under the cards, the selected card's on top
        foreach (var edge in layout.Edges.OrderBy(e => selected is int sel && (e.From == sel || e.To == sel) ? 1 : opened.Contains((e.From, e.To)) ? 2 : 0))
        {
            if (opened.Contains((edge.From, edge.To)))
            {
                DrawEdge(context, edge with { Kind = LinkKind.Possible }, true, true, zoom, detailed, false, OpenedColour);
                continue;
            }
            var strong = (matches is null || matches.Contains(edge.From) && matches.Contains(edge.To)) && (selected is null || related.Count == 0 || edge.From == selected || edge.To == selected);
            var highlighted = selected is int sel2 && (edge.From == sel2 || edge.To == sel2);
            DrawEdge(context, edge, strong, highlighted, zoom, detailed, crowded);
        }
        foreach (var node in layout.Nodes)
        {
            if (db.Card(node.Card) is not { } card)
            {
                continue;
            }
            var dim = matches is not null && !matches.Contains(node.Card);
            DrawNode(context, node, card, thumbnail?.Invoke(node.Card), dim, node.Card == selected, node.Card == hover, layout.Focus == node.Card, detailed);
        }
    }

    private static void DrawEdge(DrawingContext context, GraphEdge edge, bool strong, bool highlighted, double zoom, bool detailed, bool crowded, Color? forced = null)
    {
        var colour = forced ?? Color.Parse(GraphColors.Link(edge.Kind));
        if (forced is null && highlighted && edge.Kind == LinkKind.Possible)
        {
            colour = WorkshopTheme.Accent;
        }
        var alpha = (byte)(strong ? (highlighted ? 0xFF : crowded ? 0x40 : 0xC0) : crowded ? 0x14 : 0x30);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, colour.R, colour.G, colour.B));
        var width = (highlighted ? 2.4 : 1.5) / Math.Max(0.5, Math.Min(1, zoom));
        var dash = edge.Kind switch
        {
            LinkKind.Impossible => new DashStyle([5, 4], 0),
            LinkKind.ModeOnly => new DashStyle([1.2, 3], 0),
            _ => null,
        };
        var pen = new Pen(brush, width, dash, PenLineCap.Round);
        var p = edge.Path;
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(p[0].X, p[0].Y), false);
            g.CubicBezierTo(new Point(p[1].X, p[1].Y), new Point(p[2].X, p[2].Y), new Point(p[3].X, p[3].Y));
            g.EndFigure(false);
        }
        context.DrawGeometry(null, pen, geometry);
        // the arrow at the end, along the curve's last tangent
        var (tx, ty) = (p[3].X - p[2].X, p[3].Y - p[2].Y);
        var length = Math.Sqrt(tx * tx + ty * ty);
        if (length > 0.01)
        {
            (tx, ty) = (tx / length, ty / length);
            var size = 9 / Math.Max(0.5, Math.Min(1, zoom));
            var tip = new Point(p[3].X, p[3].Y);
            var back = new Point(tip.X - tx * size, tip.Y - ty * size);
            var left = new Point(back.X - ty * size * 0.5, back.Y + tx * size * 0.5);
            var right = new Point(back.X + ty * size * 0.5, back.Y - tx * size * 0.5);
            var arrow = new StreamGeometry();
            using (var g = arrow.Open())
            {
                g.BeginFigure(tip, true);
                g.LineTo(left);
                g.LineTo(right);
                g.EndFigure(true);
            }
            context.DrawGeometry(brush, null, arrow);
        }
        // the label: how many exits the link stands for, and how many of them are impossible
        if (detailed && strong && (edge.Exits > 1 || edge.Impossible > 0) && zoom >= 0.55)
        {
            var mid = Bezier(p, 0.5);
            var words = edge.Impossible > 0 && edge.Impossible < edge.Exits ? $"{edge.Exits} · {edge.Impossible} impossible" : $"{edge.Exits}";
            var text = new FormattedText(words, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui, 10, WorkshopTheme.Brush(WorkshopTheme.Muted));
            var box = new Rect(mid.X - text.Width / 2 - 5, mid.Y - text.Height / 2 - 2, text.Width + 10, text.Height + 4);
            context.DrawRectangle(WorkshopTheme.Brush(WorkshopTheme.Side), new Pen(brush, 0.8), box, 6, 6);
            context.DrawText(text, new Point(box.X + 5, box.Y + 2));
        }
    }

    private static Point Bezier((double X, double Y)[] p, double t)
    {
        var u = 1 - t;
        return new Point(
            u * u * u * p[0].X + 3 * u * u * t * p[1].X + 3 * u * t * t * p[2].X + t * t * t * p[3].X,
            u * u * u * p[0].Y + 3 * u * u * t * p[1].Y + 3 * u * t * t * p[2].Y + t * t * t * p[3].Y);
    }

    private static void DrawNode(DrawingContext context, GraphNode node, CardRow card, Bitmap? thumb, bool dim, bool selected, bool hover, bool focus, bool detailed)
    {
        var status = Color.Parse(GraphColors.Status(card.Status));
        var rect = new Rect(node.X, node.Y, node.Width, node.Height);
        using var opacity = context.PushOpacity(dim ? 0.28 : 1);
        if (selected || focus)
        {
            // a soft glow round the selected (or focused) card
            context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x50, WorkshopTheme.Accent.R, WorkshopTheme.Accent.G, WorkshopTheme.Accent.B)), 8), rect.Inflate(3), 12, 12);
        }
        context.DrawRectangle(WorkshopTheme.Brush(hover ? WorkshopTheme.Hover : WorkshopTheme.Surface),
            new Pen(selected || focus ? WorkshopTheme.Brush(WorkshopTheme.Accent) : new SolidColorBrush(status), selected || focus ? 2 : 1.6,
                card.Status == CardStatus.RestoredOnly && !(selected || focus) ? new DashStyle([4, 3], 0) : null), rect, 8, 8);
        if (!detailed)
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromArgb(0x70, status.R, status.G, status.B)), null, rect.Deflate(2), 7, 7);
            var big = new FormattedText($"0x{card.Number:X2}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, UiBold, 30, WorkshopTheme.Brush(WorkshopTheme.Text));
            context.DrawText(big, new Point(rect.Center.X - big.Width / 2, rect.Center.Y - big.Height / 2));
            return;
        }
        // the picture across the top, the card's words under it
        var picture = new Rect(node.X + 6, node.Y + 6, node.Width - 12, 52);
        if (thumb is not null)
        {
            using (context.PushClip(new RoundedRect(picture, 5)))
            {
                var scale = picture.Width / thumb.Size.Width;
                var h = thumb.Size.Height * scale;
                context.DrawImage(thumb, new Rect(picture.X, picture.Y - (h - picture.Height) / 3, picture.Width, h));
            }
        }
        else
        {
            context.DrawRectangle(WorkshopTheme.Brush(WorkshopTheme.Raised), null, picture, 5, 5);
            var none = new FormattedText(card.MsgName.Length == 0 ? "no texts" : "no picture", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui, 10, WorkshopTheme.Brush(WorkshopTheme.Faint));
            context.DrawText(none, new Point(picture.Center.X - none.Width / 2, picture.Center.Y - none.Height / 2));
        }
        // the themes, as small letters on the picture
        var tx = picture.Right - 4;
        foreach (var theme in card.Themes.Reverse())
        {
            var letter = new FormattedText(theme[..1].ToUpperInvariant(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, UiBold, 9.5, Brushes.White);
            var chip = new Rect(tx - 14, picture.Y + 4, 14, 14);
            context.DrawRectangle(new SolidColorBrush(ThemeColour(theme)), null, chip, 7, 7);
            context.DrawText(letter, new Point(chip.Center.X - letter.Width / 2, chip.Center.Y - letter.Height / 2));
            tx -= 17;
        }
        var number = new FormattedText($"0x{card.Number:X2}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, UiBold, 12, WorkshopTheme.Brush(WorkshopTheme.Text));
        context.DrawText(number, new Point(node.X + 9, node.Y + 62));
        var name = new FormattedText(card.MsgName.Length > 0 ? card.MsgName : "—", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Ui, 11, WorkshopTheme.Brush(WorkshopTheme.Muted))
        {
            MaxTextWidth = node.Width - number.Width - 22,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        context.DrawText(name, new Point(node.X + 15 + number.Width, node.Y + 63));
        // a card that never loads its own texts prints the previous card's: said on the node, in red
        var namesOnly = card.TextSource == "names-only";
        var words = new FormattedText(namesOnly ? "⚠ not its own texts" : CardGraph.Words(card.Class), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, namesOnly ? UiBold : Ui, 10,
            namesOnly ? WorkshopTheme.Brush(WorkshopTheme.Bad) : WorkshopTheme.Brush(WorkshopTheme.Faint))
        {
            MaxTextWidth = node.Width - 30,
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
        };
        context.DrawText(words, new Point(node.X + 9, node.Y + 82));
        // the status, a dot at the foot's right
        context.DrawEllipse(new SolidColorBrush(status), null, new Point(node.X + node.Width - 12, node.Y + node.Height - 13), 4.5, 4.5);
    }

    /// <summary>A theme's colour (its chip on the cards and in the filters).</summary>
    internal static Color ThemeColour(string theme) => theme switch
    {
        CardTheme.War => Color.Parse("#b5473f"),
        CardTheme.Fair => Color.Parse("#3f8fb5"),
        CardTheme.Politics => Color.Parse("#8f5fc0"),
        _ => WorkshopTheme.Faint,
    };

    /// <summary>The graph as a PNG at <paramref name="scale"/> (its own coordinates, a margin round it).</summary>
    public void SavePng(string path, double scale = 1.5)
    {
        if (_layout is null || _db is null)
        {
            return;
        }
        const double margin = 40;
        var size = new PixelSize((int)Math.Ceiling((_layout.Width + 2 * margin) * scale), (int)Math.Ceiling((_layout.Height + 2 * margin) * scale));
        // a very large graph is drawn smaller (a bitmap's sides stay under 16k pixels)
        var fit = Math.Min(1, 16000.0 / Math.Max(size.Width, size.Height));
        scale *= fit;
        size = new PixelSize((int)Math.Ceiling((_layout.Width + 2 * margin) * scale), (int)Math.Ceiling((_layout.Height + 2 * margin) * scale));
        using var bitmap = new RenderTargetBitmap(size, new Vector(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(WorkshopTheme.Brush(WorkshopTheme.Bg), new Rect(0, 0, size.Width, size.Height));
            using (context.PushTransform(Matrix.CreateTranslation(margin, margin) * Matrix.CreateScale(scale, scale)))
            {
                Draw(context, _db, _layout, _thumbnail, _matches, Selected, null, 1, Opened);
            }
        }
        bitmap.Save(path);
    }
}
