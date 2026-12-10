using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Workshop's Records page (release 1.3 step 1, beta), a window of its own: every kind of the game's records (items, cities,
/// places, formulae, saints, enemy types and templates) as the data layer serves them, with each field's readable name, label,
/// range and when a change to it would take effect. The values are read from the player's own game folder, never shipped. It
/// only reads: a later step of 1.3 lets a mod change the records here. Opened from the "…" menu (Records…) or with <c>--records</c>.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed class RecordsWindow : Window
{
    private readonly GameData _data;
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
        _data = GameData.For(new GameFiles(gameFolder));
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Title = "Darklands Workshop · Records";
        Icon = WorkshopTheme.Icon();
        Width = 1360;
        Height = 860;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
        Content = Build();
        ShowKind(_kind);
    }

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
        // the page is beta even in a release of the Workshop (its fields and names may still change before mods can use them)
        var beta = Badge("Beta · read only", WorkshopTheme.Accent, strong: true);
        ToolTip.SetTip(beta, "A first look at the records a mod will change. Nothing here can be edited yet, and the field names may still change.");
        var bar = new DockPanel { Height = 52, Margin = new Thickness(14, 0) };
        DockPanel.SetDock(brand, Dock.Left);
        DockPanel.SetDock(beta, Dock.Right);
        beta.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(brand);
        bar.Children.Add(beta);
        bar.Children.Add(new Panel());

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

        var left = Column(new DockPanel { Children = { Top(Words("Kinds", 12, WorkshopTheme.Faint)), _kinds } }, WorkshopTheme.Side);
        var middle = Column(new DockPanel { Children = { Top(_search), _records } }, WorkshopTheme.Bg);
        var right = new ScrollViewer { Content = _detail, Padding = new Thickness(18, 14) };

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
        root.Children.Add(bar);
        root.Children.Add(line);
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
        _records.Items.Clear();
        foreach (var row in Listed)
        {
            _records.Items.Add(new ListBoxItem
            {
                Content = new DockPanel
                {
                    Children =
                    {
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
            var value = new StackPanel { Children = { Words(row.Values[f], 12.5) } };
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
                Panel(_kind.Title, fields, $"{_kind.Fields.Count} fields"),
            },
        };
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
