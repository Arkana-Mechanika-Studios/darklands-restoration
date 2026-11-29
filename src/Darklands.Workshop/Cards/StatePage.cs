using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.CardMap;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// The world-state view of the Cards page: every item the cards and the rules read or write (place flags and queries, events, facts,
/// quests, skills, the date, the banks), with who writes it, who reads and tests it, and which tests can never be true; the place
/// flags bit by bit.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed partial class StatePage
{
    private readonly CardsContext _ctx;
    private readonly ListBox _list = new();
    private readonly TextBox _filter = new() { Watermark = "Filter the items", Margin = new Thickness(12, 12, 12, 8) };
    private readonly ContentControl _detail = new();
    private readonly CheckBox _neverOnly = new() { Content = new TextBlock { Text = "Only items with a test never true", FontSize = 12 }, Margin = new Thickness(12, 0, 12, 8) };

    public StatePage(CardsContext ctx)
    {
        _ctx = ctx;
        _filter.TextChanged += (_, _) => Fill();
        _neverOnly.IsCheckedChanged += (_, _) => Fill();
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ListBoxItem { Tag: string key })
            {
                ShowItem(key);
            }
        };
        var side = new DockPanel();
        var top = new StackPanel { Children = { _filter, _neverOnly } };
        DockPanel.SetDock(top, Dock.Top);
        side.Children.Add(top);
        side.Children.Add(_list);
        var sidebar = new Border { Width = 340, Background = B(WorkshopTheme.Side), BorderBrush = B(WorkshopTheme.Line), BorderThickness = new Thickness(0, 0, 1, 0), Child = side };
        var root = new DockPanel();
        DockPanel.SetDock(sidebar, Dock.Left);
        root.Children.Add(sidebar);
        root.Children.Add(new ScrollViewer { Content = _detail });
        View = root;
        Fill();
    }

    public Control View { get; }

    public string? Shown { get; private set; }

    private void Fill()
    {
        _list.Items.Clear();
        var words = _filter.Text?.Trim() ?? "";
        var never = _ctx.Db.Sites.Where(s => s.Role == "reader" && s.Verdict == "never true").Select(s => s.Key).ToHashSet();
        string? category = null;
        foreach (var s in _ctx.Db.States.OrderBy(s => CategoryOrder(s.Category)).ThenBy(s => s.Key, StringComparer.Ordinal))
        {
            if (words.Length > 0 && !s.Key.Contains(words, StringComparison.OrdinalIgnoreCase) && !s.Label.Contains(words, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (_neverOnly.IsChecked == true && !never.Contains(s.Key))
            {
                continue;
            }
            if (s.Category != category)
            {
                category = s.Category;
                _list.Items.Add(new ListBoxItem
                {
                    IsEnabled = false,
                    Padding = new Thickness(12, 12, 12, 4),
                    Content = new TextBlock { Text = s.Category.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint) },
                });
            }
            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            if (never.Contains(s.Key))
            {
                right.Children.Add(Badge("never true", WorkshopTheme.Bad));
            }
            var row = new DockPanel();
            DockPanel.SetDock(right, Dock.Right);
            row.Children.Add(right);
            row.Children.Add(new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = s.Key, FontFamily = Mono, FontSize = 12 },
                    new TextBlock { Text = s.Label == s.Key ? s.Verdict : s.Label, FontSize = 11, Foreground = B(WorkshopTheme.Faint), TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 230 },
                },
            });
            _list.Items.Add(new ListBoxItem { Content = row, Tag = s.Key, Padding = new Thickness(12, 5) });
        }
    }

    private static int CategoryOrder(string category) => category switch
    {
        "place" => 0,
        "city data" => 1,
        "event" => 2,
        "fact" => 3,
        "quest" => 4,
        "quest-resolved" => 5,
        CardDatabaseBuilder.CardFieldCategory => 7,
        _ => 6,
    };

    /// <summary>Shows the item <paramref name="key"/>.</summary>
    public void Show(string key)
    {
        _filter.Text = "";
        _neverOnly.IsChecked = false;
        Fill();
        var item = _list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag as string == key);
        if (item is not null)
        {
            _list.SelectedItem = item;
            _list.ScrollIntoView(item);
        }
        else
        {
            ShowItem(key);
        }
    }

    private void ShowItem(string key)
    {
        Shown = key;
        var state = _ctx.Db.States.FirstOrDefault(s => s.Key == key);
        if (state is null)
        {
            _detail.Content = new Border { Padding = new Thickness(40), Child = None($"No world-state item {key}.") };
            return;
        }
        var sites = _ctx.Db.Sites.Where(s => s.Key == key).ToList();
        var writers = sites.Where(s => s.Role == "writer").ToList();
        var readers = sites.Where(s => s.Role == "reader").ToList();
        var tests = readers.Where(r => r.Kind == "test").ToList();
        var never = tests.Count(t => t.Verdict == "never true");

        var page = new StackPanel { Margin = new Thickness(28, 22, 28, 28) };
        page.Children.Add(new TextBlock { Text = state.Key, FontFamily = Mono, FontSize = 22, FontWeight = FontWeight.SemiBold });
        if (state.Label != state.Key)
        {
            page.Children.Add(Words(state.Label, 13.5, WorkshopTheme.Muted));
        }
        var badges = new WrapPanel { Margin = new Thickness(0, 10, 0, 18) };
        void Add(Control c)
        {
            c.Margin = new Thickness(0, 0, 6, 4);
            badges.Children.Add(c);
        }
        Add(Badge(state.Category, WorkshopTheme.Faint));
        Add(Badge($"{writers.Count(w => w.Live && w.Kind == "write")} live writers", writers.Any(w => w.Live && w.Kind == "write") ? WorkshopTheme.Ok : WorkshopTheme.Bad));
        if (writers.Any(w => !w.Live))
        {
            Add(Badge($"{writers.Count(w => !w.Live)} in code nothing calls", Color.Parse("#c07a5a")));
        }
        Add(Badge($"{readers.Count} readers", WorkshopTheme.Faint));
        if (tests.Count > 0)
        {
            Add(Badge($"{never} of {tests.Count} tests never true", never > 0 ? WorkshopTheme.Bad : WorkshopTheme.Ok, strong: never > 0));
        }
        page.Children.Add(badges);

        var summary = new StackPanel();
        summary.Children.Add(Field("Verdict", Words(state.Verdict)));
        if (state.Data.Length > 0)
        {
            summary.Children.Add(Field("Your game's data", Words(state.Data, 12.5, WorkshopTheme.Muted)));
        }
        if (state.Values.Count > 0)
        {
            var values = new WrapPanel();
            foreach (var v in state.Values)
            {
                var chip = Badge(v, WorkshopTheme.Faint);
                chip.Margin = new Thickness(0, 0, 5, 5);
                values.Children.Add(chip);
            }
            summary.Children.Add(Field("Values it can hold", values));
        }
        page.Children.Add(Panel("Summary", summary));

        if (state.Key == CardDatabase.PlaceFlags)
        {
            page.Children.Add(Bits(state, tests));
        }

        if (EventLifetime.Applies(state.Key))
        {
            page.Children.Add(Lifetime(state.Key, writers));
        }

        page.Children.Add(Panel("Writers", SiteTable(writers, writer: true), count: $"{writers.Count}"));
        page.Children.Add(Panel("Readers and tests", SiteTable(readers.OrderBy(r => r.Verdict == "never true" ? 0 : 1).ThenBy(r => r.Kind == "test" ? 0 : 1).ToList(), writer: false), count: $"{readers.Count}"));
        _detail.Content = page;
    }

    [GeneratedRegex(@"&\s*(0x[0-9A-Fa-f]+|\d+)\b")]
    private static partial Regex BitTest();

    [GeneratedRegex(@"[!=]=\s*(\d+)\b")]
    private static partial Regex ValueTest();

    /// <summary>The bits a test of the place flags looks at (0x80 for a sign test or the uprising constant).</summary>
    internal static HashSet<int> BitsOf(string test)
    {
        var bits = new HashSet<int>();
        foreach (Match m in BitTest().Matches(test))
        {
            var v = m.Groups[1].Value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? int.Parse(m.Groups[1].Value.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                : int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            for (var b = 1; b <= 0x80; b <<= 1)
            {
                if ((v & b) != 0)
                {
                    bits.Add(b);
                }
            }
        }
        if (test.Contains("0x20", StringComparison.Ordinal) || test.Contains(", 32)", StringComparison.Ordinal))
        {
            foreach (Match m in ValueTest().Matches(test))
            {
                var v = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                for (var b = 1; b <= 0x80; b <<= 1)
                {
                    if ((v & b) != 0)
                    {
                        bits.Add(b);
                    }
                }
            }
        }
        if (test.Contains("UprisingFlag", StringComparison.Ordinal) || Regex.IsMatch(test, @"\)\s*<\s*0\b"))
        {
            bits.Add(0x80);
        }
        if (test.Contains("DestroyedFlag", StringComparison.Ordinal))
        {
            bits.Add(0x04);
        }
        return bits;
    }

    /// <summary>What a bit of the flag byte means: the kind of place it is set on, the meaning, and whether it is inferred (from the design's papers, not the code).</summary>
    internal static (string Place, string Meaning, bool Inferred) Meaning(int bit) => bit switch
    {
        0x01 => ("city", "preparing for war", false),
        0x02 => ("city", "besieged", false),
        0x04 => ("keep, village", "destroyed (Location.DestroyedFlag): a burnt robber keep, a cleansed cult village", false),
        0x08 => ("city", "fair (the design's table; read only by the day jobs)", true),
        0x10 => ("village", "Devil's Bridge village (crossed into)", false),
        0x20 => ("village", "ravaged by the dragon", false),
        0x40 => ("city", "disputed: \"satanic\" in the design's jobs table; \"church connection\" for the prison priest (PriestVisitsTheCell.cs)", true),
        0x80 => ("city", "risen: the city's uprising (Location.UprisingFlag)", false),
        _ => ("", "", false),
    };

    // the day jobs that need a bit (DayJobs.All: a job is offered only where the place has one of its LocationFlags)
    private static int JobsNeeding(int bit) => Darklands.Core.Rules.DayJobs.All.Count(j => (j.LocationFlags & bit) != 0);

    private Control Bits(StateRow state, List<StateSiteRow> tests)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("62,300,*,320") };
        void Cell(Control c, int row, int column)
        {
            Grid.SetRow(c, row);
            Grid.SetColumn(c, column);
            c.Margin = new Thickness(0, 7, 14, 7);
            grid.Children.Add(c);
        }
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        string[] heads = ["Bit", "What it means", "Who sets it", "Who reads it"];
        for (var i = 0; i < heads.Length; i++)
        {
            Cell(new TextBlock { Text = heads[i].ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeight.SemiBold, LetterSpacing = 0.8, Foreground = B(WorkshopTheme.Faint) }, 0, i);
        }
        var row = 1;
        for (var bit = 1; bit <= 0x80; bit <<= 1, row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var line = state.Bits.FirstOrDefault(b => b.StartsWith($"0x{bit:X2}:", StringComparison.Ordinal)) ?? "";
            var who = line.Length > 5 ? line[5..].Trim() : "";
            var set = !who.StartsWith("no live writer", StringComparison.Ordinal) && who.Length > 0;
            var (place, meaning, inferred) = Meaning(bit);
            Cell(new TextBlock { Text = $"0x{bit:X2}", FontFamily = Mono, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = B(set ? WorkshopTheme.Text : WorkshopTheme.Faint) }, row, 0);
            var what = new StackPanel { Spacing = 4 };
            var kinds = new WrapPanel();
            var kind = Badge(place, WorkshopTheme.Faint);
            kind.Margin = new Thickness(0, 0, 6, 0);
            kinds.Children.Add(kind);
            if (inferred)
            {
                var tag = Badge("inferred", Color.Parse("#7aa7e0"));
                ToolTip.SetTip(tag, "From the design's papers and the code's use, not from a name in the code");
                kinds.Children.Add(tag);
            }
            what.Children.Add(kinds);
            what.Children.Add(Words(meaning, 12.5));
            Cell(what, row, 1);
            if (who.StartsWith("set only with a Fixed or Restored rule", StringComparison.Ordinal))
            {
                var restored = Badge("Restored only", Color.Parse("#c9a54a"));
                restored.HorizontalAlignment = HorizontalAlignment.Left;
                Cell(new StackPanel { Spacing = 4, Children = { restored, Words(who, 12, WorkshopTheme.Muted) } }, row, 2);
            }
            else
            {
                Cell(set ? Words(who, 12, WorkshopTheme.Muted) : Badge("nothing sets it", WorkshopTheme.Bad), row, 2);
            }

            // the readers: each card or rule that tests the bit, with its verdict; and the day jobs that need it
            var readers = new StackPanel { Spacing = 3 };
            foreach (var g in tests.Where(t => BitsOf(t.Detail).Contains(bit)).GroupBy(t => t.Card is int c ? $"card 0x{c:X2} {_ctx.Db.Card(c)?.MsgName}" : Short(t.Where)))
            {
                var r = new WrapPanel();
                r.Children.Add(new TextBlock { Text = g.Key, FontSize = 12, Margin = new Thickness(0, 0, 6, 2), VerticalAlignment = VerticalAlignment.Center });
                foreach (var v in g.GroupBy(t => t.Verdict))
                {
                    var badge = VerdictBadge(v.Key);
                    badge.Margin = new Thickness(0, 0, 4, 2);
                    if (v.Count() > 1)
                    {
                        ((TextBlock)badge.Child!).Text += $" ×{v.Count()}";
                    }
                    r.Children.Add(badge);
                }
                readers.Children.Add(r);
            }
            if (JobsNeeding(bit) is var jobs and > 0)
            {
                var r = new WrapPanel();
                r.Children.Add(new TextBlock { Text = "DayJobs.Best", FontSize = 12, Margin = new Thickness(0, 0, 6, 2), VerticalAlignment = VerticalAlignment.Center });
                r.Children.Add(Badge($"{jobs} job{(jobs == 1 ? "" : "s")} need{(jobs == 1 ? "s" : "")} it", WorkshopTheme.Faint));
                readers.Children.Add(r);
            }
            if (readers.Children.Count == 0)
            {
                readers.Children.Add(None("not read"));
            }
            Cell(readers, row, 3);
            if (bit < 0x80)
            {
                var rule = new Border { Height = 1, Background = B(WorkshopTheme.Line), VerticalAlignment = VerticalAlignment.Bottom };
                Grid.SetRow(rule, row);
                Grid.SetColumnSpan(rule, 4);
                grid.Children.Add(rule);
            }
        }
        return Panel("Bit by bit", new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("The flag byte means one thing for a city and another for a village or a keep: each bit's place kind is given. A meaning marked inferred comes from the design's papers and the code's use, not a name in the code.", 12, WorkshopTheme.Faint),
                grid,
            },
        });
    }

    // "Darklands.Core.Rules.DayJobs.Best" → "DayJobs.Best"
    private static string Short(string where)
    {
        var parts = where.Split('.');
        return parts.Length >= 2 ? $"{parts[^2]}.{parts[^1]}" : where;
    }

    // T4: how long the item lasts once made (by each kind of write) and what takes it away
    private Control Lifetime(string key, List<StateSiteRow> writers)
    {
        var body = new StackPanel { Spacing = 4 };
        var lasts = writers.Where(w => w.Kind == "write").Select(w => (w, life: EventLifetime.Of(w))).Where(x => x.life is not null)
            .GroupBy(x => x.life!).OrderByDescending(g => g.Count()).ToList();
        var made = new StackPanel { Spacing = 2 };
        foreach (var g in lasts)
        {
            made.Children.Add(Words($"{g.Key} — {g.Count()} {(g.Count() == 1 ? "writer" : "writers")}"
                + (g.Count() <= 3 ? ": " + string.Join(", ", g.Select(x => x.w.Card is int c ? $"0x{c:X2}" : Short(x.w.Where)).Distinct()) : ""), 12.5));
        }
        if (made.Children.Count == 0)
        {
            made.Children.Add(Words("The writers' calls do not say (helpers that make it): see their code.", 12.5, WorkshopTheme.Faint));
        }
        body.Children.Add(Field("Once made", made));
        body.Children.Add(Field("Ends", Words(EventLifetime.Expiry(key), 12.5, WorkshopTheme.Muted)));
        var cleared = EventLifetime.ClearedBy(_ctx.Db, key);
        var by = new StackPanel { Spacing = 2 };
        foreach (var s in cleared.Take(40))
        {
            var row = new WrapPanel();
            row.Children.Add(s.Card is int c ? CardLink(_ctx, c) : new TextBlock { Text = Short(s.Where), FontSize = 12.5, Margin = new Thickness(0, 0, 10, 4), VerticalAlignment = VerticalAlignment.Center });
            if (!s.Live)
            {
                var dead = Badge("code nothing calls", Color.Parse("#c07a5a"));
                dead.Margin = new Thickness(0, 0, 6, 4);
                row.Children.Add(dead);
            }
            row.Children.Add(Words(s.Key == key ? s.Detail : $"{s.Detail}  ({s.Key})", 11.5, WorkshopTheme.Faint));
            by.Children.Add(row);
        }
        if (cleared.Count == 0)
        {
            by.Children.Add(Words("Nothing removes it: only its time running out.", 12.5, WorkshopTheme.Faint));
        }
        body.Children.Add(Field("Cleared by", by));
        return Panel("Lifetime and what clears it", body, count: cleared.Count > 0 ? $"{cleared.Count} clear it" : null);
    }

    private Control SiteTable(List<StateSiteRow> sites, bool writer)
    {
        if (sites.Count == 0)
        {
            return None(writer ? "Nothing writes it." : "Nothing reads it.");
        }
        var list = new StackPanel();
        foreach (var (s, i) in sites.Take(300).Select((s, i) => (s, i)))
        {
            if (i > 0)
            {
                list.Children.Add(new Border { Height = 1, Background = B(WorkshopTheme.Line), Margin = new Thickness(0, 6) });
            }
            var top = new WrapPanel();
            if (s.Card is int c)
            {
                top.Children.Add(CardLink(_ctx, c));
            }
            else
            {
                top.Children.Add(new TextBlock { Text = s.Where, FontSize = 12.5, FontWeight = FontWeight.Medium, Margin = new Thickness(0, 0, 10, 6), VerticalAlignment = VerticalAlignment.Center });
            }
            var kind = Badge(s.Kind, s.Kind == "write" ? WorkshopTheme.Accent : s.Kind == "test" ? Color.Parse("#7aa7e0") : WorkshopTheme.Faint);
            kind.Margin = new Thickness(0, 0, 6, 6);
            top.Children.Add(kind);
            if (!s.Live)
            {
                var dead = Badge(writer ? "code nothing calls" : "card with no way in", Color.Parse("#c07a5a"));
                dead.Margin = new Thickness(0, 0, 6, 6);
                top.Children.Add(dead);
            }
            if (s.Verdict.Length > 0)
            {
                var v = VerdictBadge(s.Verdict);
                v.Margin = new Thickness(0, 0, 6, 6);
                top.Children.Add(v);
            }
            var row = new StackPanel { Spacing = 3, Children = { top } };
            if (s.Detail.Length > 0)
            {
                row.Children.Add(Code(s.Detail));
            }
            if (writer && EventLifetime.Applies(s.Key) && (EventLifetime.Clears(s) ? "takes it away" : EventLifetime.Of(s)) is { } life)
            {
                row.Children.Add(Words(life, 11.5, WorkshopTheme.Muted));
            }
            if (s.Card is not null && s.Where.Length > 0)
            {
                row.Children.Add(Words(s.Where, 11, WorkshopTheme.Faint));
            }
            row.Children.Add(Source(_ctx, s.At));
            list.Children.Add(row);
        }
        if (sites.Count > 300)
        {
            list.Children.Add(None($"… and {sites.Count - 300} more."));
        }
        return list;
    }
}
