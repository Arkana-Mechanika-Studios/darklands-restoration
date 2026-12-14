using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's enemy form (release 1.3 step R3): an enemy type's record changes the sheets of the kind it fights with. Above the
/// fields: which variant of the kind the record changes (every one, or the one the band's quality picks), the other types that fight
/// with the same kind (and so change too), and the sheet as the battle's information screen draws it, the game's beside the mod's.
/// The weapons and armour are chosen by name from the player's own items; the mod's file holds their numbers. Try fights a band of
/// the enemy in the real game.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    private DarklandsExecutable? _exe;

    // the variant whose sheet the information panel shows when the record changes every variant (1 the first)
    private int _shownVariant = 1;

    /// <summary>The player's game program, read once: the information screen's names and grade words come from it.</summary>
    private DarklandsExecutable Exe => _exe ??= DarklandsExecutable.Load(_data.Files);

    /// <summary>The kind shown is the enemies' (its records change the sheets of a kind).</summary>
    private bool EnemiesShown => _kind.File?.Sheets is not null;

    /// <summary>
    /// Makes the enemy shown change one variant of its kind (1..), or every variant (null), and shows it again. Returns why it was
    /// refused, or null (the tests and the variant list).
    /// </summary>
    internal string? SetVariant(int? variant)
    {
        if (Project is not { } project || Shown is not { } row)
        {
            return "no mod open";
        }
        var refused = project.SetVariant(_kind, row.Index, variant);
        if (refused is null && variant is { } v)
        {
            _shownVariant = v;
        }
        Changed(row.Index);
        ShowSelected();
        return refused;
    }

    /// <summary>
    /// The sheet of variant <paramref name="variant"/> of enemy type <paramref name="type"/>'s kind as the battle's information screen
    /// draws it: the game's, or with the mod's changes (the values the page holds) when <paramref name="withMod"/> (the tests and the panel).
    /// </summary>
    internal IReadOnlyList<(string Label, string Words)> InfoLines(int type, int variant, bool withMod)
    {
        var data = withMod && Project is { } project ? project.Layered : _data.Original;
        var sheets = EnemySheets.Of(data.FileBytes("DARKLAND.ENM"), type);
        var sheet = data.Enemies.Templates[sheets[Math.Clamp(variant, 1, sheets.Count) - 1]];
        return EnemyInfoLines.Of(Exe, data.Enemies.Types[type], sheet);
    }

    // the top of the enemy form: the variant the record changes, the types that share the kind, the sheet as the screen draws it
    private Control EnemyPanel(int type)
    {
        var variants = _kind.Variants(_data.Original, type);
        var body = new StackPanel { Spacing = 8 };
        var chosen = Project?.Variant(_kind, type);
        if (chosen is { } only)
        {
            _shownVariant = only;
        }
        _shownVariant = Math.Clamp(_shownVariant, 1, variants);

        // which variant: every one, or the one a band of that quality fights with
        if (variants > 1)
        {
            var choices = new List<string> { $"every variant (all {variants})" };
            choices.AddRange(Enumerable.Range(1, variants).Select(v => $"variant {v} (a band of quality {v}{(v == variants ? " or more" : "")})"));
            var pick = new ComboBox { ItemsSource = choices, SelectedIndex = chosen ?? 0, MinWidth = 260, IsEnabled = Project is not null };
            pick.SelectionChanged += (_, _) =>
            {
                if (pick.SelectedIndex >= 0 && (pick.SelectedIndex == 0 ? (int?)null : pick.SelectedIndex) is var v && v != Project?.Variant(_kind, type))
                {
                    SetVariant(v);
                }
            };
            body.Children.Add(Row(Words("The record changes", 12.5), pick,
                Words(Project is null ? "(open a mod to change it)" : "the band's quality picks the variant in a battle", 11.5, WorkshopTheme.Faint)));
        }
        else
        {
            body.Children.Add(Words("Its kind has one variant: the record changes it.", 12.5));
        }

        // the types that fight with the same kind: a change here reaches them too
        var sharing = EnemySheets.Sharing(_data.Original.FileBytes("DARKLAND.ENM"), type);
        var names = _data.Original.Enemies.Types;
        body.Children.Add(sharing.Count == 0
            ? Words("No other enemy type fights with this kind.", 12.5, WorkshopTheme.Muted)
            : Words($"Also changed: {sharing.Count} other type(s) fight with the same kind, so they change too: "
                + string.Join(", ", sharing.Select(t => $"{names[t].Name} ({t})")) + ".", 12.5, WorkshopTheme.Warn));

        // the sheet as the battle's information screen draws it (E in a battle), the game's and the mod's
        var shownChooser = new ComboBox
        {
            ItemsSource = Enumerable.Range(1, variants).Select(v => $"variant {v}").ToList(),
            SelectedIndex = _shownVariant - 1,
            IsEnabled = chosen is null && variants > 1,
            MinWidth = 120,
        };
        shownChooser.SelectionChanged += (_, _) =>
        {
            if (shownChooser.SelectedIndex >= 0 && shownChooser.SelectedIndex + 1 != _shownVariant)
            {
                _shownVariant = shownChooser.SelectedIndex + 1;
                ShowSelected();
            }
        };
        var game = InfoLines(type, _shownVariant, withMod: false);
        var mod = InfoLines(type, _shownVariant, withMod: true);
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("150,260,260") };
        void Cell(Control c, int column, int line)
        {
            Grid.SetColumn(c, column);
            Grid.SetRow(c, line);
            c.Margin = new Thickness(0, 2, 12, 2);
            grid.Children.Add(c);
        }
        grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Cell(Words("", 11.5), 0, 0);
        Cell(Words("The game's", 11.5, WorkshopTheme.Faint), 1, 0);
        Cell(Words(Project is null ? "" : "With the mod", 11.5, WorkshopTheme.Faint), 2, 0);
        var labels = game.Select(l => l.Label).Union(mod.Select(l => l.Label)).ToList();
        for (var i = 0; i < labels.Count; i++)
        {
            var was = game.FirstOrDefault(l => l.Label == labels[i]).Words ?? "";
            var now = mod.FirstOrDefault(l => l.Label == labels[i]).Words ?? "";
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Cell(Words(labels[i], 12, WorkshopTheme.Muted), 0, i + 1);
            Cell(new TextBlock { Text = was, FontFamily = Mono, FontSize = 12.5 }, 1, i + 1);
            if (Project is not null)
            {
                Cell(new TextBlock { Text = now, FontFamily = Mono, FontSize = 12.5, Foreground = B(now == was ? WorkshopTheme.Text : WorkshopTheme.Accent) }, 2, i + 1);
            }
        }
        body.Children.Add(Rule());
        body.Children.Add(Row(Words("The sheet as the battle's information screen (E) draws it, for", 12.5), shownChooser));
        body.Children.Add(grid);
        body.Children.Add(Words("In a battle each fighter carries one of the hand weapons listed. A kind whose sheet has bonus dice adds them to the "
            + "band's strength, endurance and weapon skills, so there the screen can show a higher grade than the sheet's. The words are your game's own.",
            11.5, WorkshopTheme.Faint));
        return Panel("The enemy's sheet", body);
    }

    // a field that holds an item: the item chosen by its name from the player's items (the file keeps its number); on an enemy's sheet
    //   any item a sheet can hold, or none; for a formula's ingredient one of <paramref name="only"/>
    private StackPanel ItemEditor(int index, RecordField field, IReadOnlyList<long>? only = null)
    {
        var project = Project!;
        var items = _data.Original.World.Items.Items;
        var game = project.GameValue(_kind, index, field);
        var mod = project.Value(_kind, index, field);
        var codes = only is not null ? [.. only] : new List<long> { -1 };
        if (only is null)
        {
            codes.AddRange(items.Where(i => RecordPatchFiles.ItemProblem(_data.Original, i.Code) is null).Select(i => (long)i.Code));
        }
        string Named(long code) => code < 0 ? "(none)" : code < items.Count ? $"{items[(int)code].Name}  ·  {code}" : code.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var pick = new ComboBox
        {
            ItemsSource = codes.Select(Named).ToList(),
            SelectedIndex = Math.Max(0, codes.IndexOf(mod ?? game)),
            MinWidth = 240,
            MaxDropDownHeight = 420,
            BorderBrush = B(mod is null ? WorkshopTheme.Line2 : WorkshopTheme.Accent),
        };
        var why = Words(mod is null ? "" : $"the game's: {Named(game)}", 11, WorkshopTheme.Faint);
        pick.SelectionChanged += (_, _) =>
        {
            if (pick.SelectedIndex < 0 || codes[pick.SelectedIndex] == (project.Value(_kind, index, field) ?? game))
            {
                return;
            }
            if (Set(field.Name, codes[pick.SelectedIndex].ToString(System.Globalization.CultureInfo.InvariantCulture)) is { } refused)
            {
                why.Text = refused;
                why.Foreground = B(WorkshopTheme.Bad);
                return;
            }
            ShowSelected();
        };
        var back = WorkshopTheme.Ghost(new TextBlock { Text = "↺ game's value", FontSize = 11.5 }, $"Back to the game's item, {Named(game)}");
        back.IsVisible = mod is not null;
        back.Padding = new Thickness(6, 2);
        back.Click += (_, _) =>
        {
            Set(field.Name, "");
            ShowSelected();
        };
        return new StackPanel { Children = { new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { pick, back } }, why } };
    }

    // try the enemy in the game: a band of it, at a quality (its variant) and a size, on the road
    private Control EnemyTryPanel(int type)
    {
        var variants = _kind.Variants(_data.Original, type);
        var quality = new ComboBox
        {
            ItemsSource = Enumerable.Range(1, variants).Select(v => $"quality {v} (variant {v})").ToList(),
            SelectedIndex = Math.Clamp((Project?.Variant(_kind, type) ?? variants) - 1, 0, variants - 1),
            MinWidth = 170,
        };
        var count = new ComboBox { ItemsSource = Enumerable.Range(1, 8).Select(n => $"{n} of them").ToList(), SelectedIndex = 3, MinWidth = 110 };
        var fight = WorkshopTheme.Outline(new TextBlock { Text = "Fight a band" });
        fight.Click += (_, _) => TryBattle(type, quality.SelectedIndex + 1, count.SelectedIndex + 1);
        var body = new StackPanel
        {
            Spacing = 6,
            Children =
            {
                Words("Starts the game with the mod (saved first) in a battle on the road against a band of this enemy, the same band each time. "
                    + "In the battle, E shows the enemy's sheet. Its saved games go to the Workshop's own folder.", 11.5, WorkshopTheme.Muted),
                Row(quality, count, fight),
            },
        };
        return Panel("Try in the game", body);
    }

    /// <summary>Saves the mod, checks it, and starts the game in a battle against a band of an enemy (the tests and Try). Returns what happened.</summary>
    internal string TryBattle(int type, int quality, int count) => Try(() => RecordsTry.Battle(type, quality, count, Project!.Id));

    /// <summary>
    /// The battles of the mod's own cards (release 1.3 V5), as the card form shows them: each battle page with its field, its groups
    /// (the enemies named from the player's files; the one shown marked) and where each result leads, then the check's notes on it
    /// and a Try that starts the game on the card. Null when the mod's cards fight no battle.
    /// </summary>
    private Control? CardBattlesPanel(int type)
    {
        if (Project is not { } project || project.CardBattles() is not { Count: > 0 } battles)
        {
            return null;
        }
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Words("A card's battle is fought inside the card, as the game's road ambushes are: the card goes on at the page of the result. "
            + "Changes to an enemy here count in it. Saving is not offered during such a battle (as in the game).", 11.5, WorkshopTheme.Muted));
        var notes = project.CardNotes();
        // the layer the page tries: it holds the mod's new enemy types (release 1.3 R5a), so the bands of a new type are named
        var layered = project.Layered;
        foreach (var battle in battles)
        {
            var fights = battle.Battle.Foes.Any(f => f.Type == type);
            // a band of one of the mod's new types built on this enemy: it fights as this one, on sheets of its own
            var copies = !fights && battle.Battle.Foes.Any(f => layered.NewEnemy(f.Type) is { } added && added.Enemy.Base == type);
            var lines = new StackPanel { Spacing = 2 };
            lines.Children.Add(Words($"Card {battle.Card}, page \"{battle.Page}\""
                + (fights ? "  (fights this enemy)" : copies ? "  (fights a new type built on this enemy)" : ""), 13,
                fights || copies ? WorkshopTheme.Accent : WorkshopTheme.Text));
            lines.Children.Add(Words(ModCardCheck.BattleWords(battle.Battle, layered), 12));
            lines.Children.Add(Words(ModCardCheck.ResultWords(battle.Results), 12, WorkshopTheme.Muted));
            foreach (var note in notes.Where(n => n.Where == $"card {battle.Card}, page \"{battle.Page}\""))
            {
                lines.Children.Add(Words("Note: " + note.Message, 11.5, WorkshopTheme.Warn));
            }
            var play = WorkshopTheme.Outline(new TextBlock { Text = $"Play card {battle.Card}" });
            var card = battle.Card;
            play.Click += (_, _) => TryCard(card, city.SelectedIndex);
            lines.Children.Add(Row(Words("at", 12.5), city, play));
            body.Children.Add(lines);
        }
        return Panel("Battles in the mod's cards", body, $"{battles.Count} battle(s)");
    }

    /// <summary>Saves the mod, checks it, and starts the game on one of the mod's cards at a city (the tests and Try). Returns what happened.</summary>
    internal string TryCard(int card, int city) => Try(() => RecordsTry.Card(card, city, Project!.Id));

    // a row of controls, centred on one line
    private static StackPanel Row(params Control[] controls)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        foreach (var c in controls)
        {
            c.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(c);
        }
        return row;
    }
}
