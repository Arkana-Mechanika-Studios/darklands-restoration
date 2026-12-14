using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content.Records;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's "State and quests" (release 1.3 V6): what the mod remembers in a saved game. Its declared values and quests
/// (each quest's title and journal entries, what its cards do with it, the check's notes); the quests and values of the games played
/// with Try, read from their companion files; and a Try that starts the game on one of the mod's cards with a quest already where
/// the modder chooses (active with days left, past its deadline, done or failed). A quest shows in the Workshop only: the game
/// itself has no quest screen (the user's choice, V6 Q6).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    private readonly Button _stateButton = WorkshopTheme.Outline(new TextBlock { Text = "State and quests" });

    /// <summary>Whether the page shows the mod's state and quests rather than a record (the tests).</summary>
    internal bool StateShown { get; private set; }

    /// <summary>The saves folder "State and quests" reads (the Try folder's; the tests set their own).</summary>
    internal string SavesFolder { get; set; } = Path.Combine(RecordsTry.Folder, "saves");

    /// <summary>Shows the mod's state and quests in place of a record (the tests and the toolbar's button).</summary>
    internal void ShowModState()
    {
        if (Project is not { } project)
        {
            return;
        }
        StateShown = true;
        var (state, quests, cards) = project.Declared();
        var page = new StackPanel();
        page.Children.Add(new TextBlock { Text = "State and quests", FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        page.Children.Add(Words("What the mod remembers in a saved game, kept in the save's companion file (never in the .SAV): its declared values "
            + "and its quests. A quest shows in the Workshop only; in the game the player follows it through the cards' own pages.", 12, WorkshopTheme.Muted));
        page.Children.Add(Rule());
        var uses = project.CardUses();
        var notes = project.CardNotes();
        page.Children.Add(QuestsPanel(quests, uses, notes));
        page.Children.Add(ValuesPanel(state, uses, notes));
        page.Children.Add(EncountersPanel(project.Encounters()));
        page.Children.Add(AttachmentsPanel(project.Attachments()));
        page.Children.Add(SavedPanel(project.Id, quests));
        if (cards.Count > 0)
        {
            page.Children.Add(QuestTryPanel(state, quests, cards));
        }
        _detail.Content = page;
    }

    // each quest: its title and id, its journal entries in order, the card lines that start, move or end it, and the check's notes
    private static Control QuestsPanel(IReadOnlyList<QuestDeclaration> quests, IReadOnlyList<string> uses, IReadOnlyList<RecordFinding> notes)
    {
        var body = new StackPanel { Spacing = 10 };
        if (quests.Count == 0)
        {
            body.Children.Add(None("The mod declares no quests. A quest is declared in mod.json's \"quests\", with a title and named journal entries (docs/MODS.md \"Quests\")."));
        }
        foreach (var quest in quests)
        {
            var one = new StackPanel { Spacing = 3 };
            one.Children.Add(Row(Words(quest.Title, 14), Code(quest.Id)));
            foreach (var entry in quest.Entries)
            {
                one.Children.Add(Field(entry.Name, Words(entry.Text, 12)));
            }
            var marker = $"quest \"{quest.Id}\"";
            foreach (var line in uses.Where(u => u.Contains(marker, StringComparison.Ordinal) && !u.StartsWith("quest:", StringComparison.Ordinal)))
            {
                one.Children.Add(Words(line, 11.5, WorkshopTheme.Muted));
            }
            foreach (var note in notes.Where(n => n.Where.StartsWith(marker, StringComparison.Ordinal)))
            {
                one.Children.Add(Words("Note: " + (note.Where.Length > marker.Length ? note.Where[(marker.Length + 2)..] + " " : "") + note.Message, 11.5, WorkshopTheme.Warn));
            }
            body.Children.Add(one);
        }
        return Panel("Quests", body, $"{quests.Count} quest(s)");
    }

    // each declared value: its name, kind and scope, and the check's notes on it
    private static Control ValuesPanel(IReadOnlyList<StateValue> state, IReadOnlyList<string> uses, IReadOnlyList<RecordFinding> notes)
    {
        var body = new StackPanel { Spacing = 3 };
        if (state.Count == 0)
        {
            body.Children.Add(None("The mod declares no values (mod.json's \"state\")."));
        }
        foreach (var value in state)
        {
            var count = uses.Count(u => u.Contains($"state.{value.Name}", StringComparison.Ordinal));
            body.Children.Add(Field(value.Name, Words($"a {value.KindWord}{(value.PerPlace ? " per place" : " for the whole game")}; {count} card line(s) set or read it", 12)));
            foreach (var note in notes.Where(n => n.Where == $"state \"{value.Name}\""))
            {
                body.Children.Add(Words("Note: " + note.Message, 11.5, WorkshopTheme.Warn));
            }
        }
        return Panel("Values", body, $"{state.Count} value(s)");
    }

    // the games played with Try: for each save that holds some of the mod's state, its quests (status, dates, journal) and values
    private Control SavedPanel(string mod, IReadOnlyList<QuestDeclaration> quests)
    {
        var body = new StackPanel { Spacing = 10 };
        var saved = SavedModState.Read(SavesFolder, mod);
        body.Children.Add(Words($"From the saved games of Try ({SavesFolder}). Save a game while trying the mod, then press State and quests again.", 11.5, WorkshopTheme.Muted));
        if (saved.Count == 0)
        {
            body.Children.Add(None("No saved game there holds anything of the mod yet."));
        }
        foreach (var save in saved)
        {
            var one = new StackPanel { Spacing = 3 };
            one.Children.Add(Row(Words(save.Save, 13), Words(save.Comment, 12, WorkshopTheme.Muted), Words(SavedModState.Words(save.Date), 12, WorkshopTheme.Faint)));
            foreach (var quest in save.Quests)
            {
                var declared = quests.FirstOrDefault(q => q.Id == quest.Id);
                var lines = new StackPanel { Spacing = 2 };
                var now = Core.ModStates.HourNumber(save.Date);
                var when = $"started {SavedModState.FromSave(quest.StartHour, now)}"
                    + (quest.DeadlineHour is { } d ? $", deadline {SavedModState.FromSave(d, now)}" : ", no deadline")
                    + (quest.DaysLeft is { } left ? $" ({left} day(s) left)" : "");
                lines.Children.Add(Words($"{declared?.Title ?? quest.Id}: {quest.Status}", 12.5, StatusColour(quest.Status)));
                lines.Children.Add(Words(when, 11.5, WorkshopTheme.Muted));
                for (var i = quest.Entries.Count - 1; i >= 0; i--)
                {
                    var text = declared?.Entry(quest.Entries[i])?.Text ?? "(an entry the mod no longer has)";
                    lines.Children.Add(Field(i == quest.Entries.Count - 1 ? $"now: {quest.Entries[i]}" : quest.Entries[i], Words(text, 12, i == quest.Entries.Count - 1 ? null : WorkshopTheme.Faint)));
                }
                one.Children.Add(lines);
            }
            if (save.Values.Count > 0)
            {
                one.Children.Add(Words("Values: " + string.Join(", ", save.Values.Select(v => v.Place is { } p ? $"{v.Name} at place {p} = {v.Value}" : $"{v.Name} = {v.Value}")), 11.5, WorkshopTheme.Muted));
            }
            body.Children.Add(one);
        }
        return Panel("In the saved games of Try", body, $"{saved.Count} save(s)");
    }

    private static Color StatusColour(string status) => status switch
    {
        "active" => WorkshopTheme.Accent,
        "done" => WorkshopTheme.Ok,
        "failed" or "expired" => WorkshopTheme.Bad,
        _ => WorkshopTheme.Text,
    };

    /// <summary>The choices of the quest Try's status box, in order, with the scenario's status word (null: not started).</summary>
    internal static readonly IReadOnlyList<(string Words, string? Status)> TryStatuses =
    [
        ("not started", null),
        ("active", "active"),
        ("past its deadline", "expired"),
        ("done", "done"),
        ("failed", "failed"),
    ];

    // Try: one of the mod's cards at a city, the quest where the modder chooses, and the mod's whole-game values
    private Control QuestTryPanel(IReadOnlyList<StateValue> state, IReadOnlyList<QuestDeclaration> quests, IReadOnlyList<int> cards)
    {
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var card = new ComboBox { ItemsSource = cards.Select(n => $"card {n}").ToList(), SelectedIndex = 0, MinWidth = 120 };
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        var quest = new ComboBox { ItemsSource = quests.Select(q => q.Id).ToList(), SelectedIndex = quests.Count > 0 ? 0 : -1, MinWidth = 140, IsEnabled = quests.Count > 0 };
        var status = new ComboBox { ItemsSource = TryStatuses.Select(s => s.Words).ToList(), SelectedIndex = quests.Count > 0 ? 1 : 0, MinWidth = 140, IsEnabled = quests.Count > 0 };
        var days = new TextBox { Text = "10", Width = 60, Watermark = "days" };
        ToolTip.SetTip(days, "Days left before the deadline of an active quest (empty: no deadline)");
        var entry = new ComboBox { MinWidth = 140 };
        void Entries()
        {
            entry.ItemsSource = quest.SelectedIndex >= 0 ? quests[quest.SelectedIndex].Entries.Select(e => e.Name).ToList() : [];
            entry.SelectedIndex = quest.SelectedIndex >= 0 ? 0 : -1;
        }
        Entries();
        quest.SelectionChanged += (_, _) => Entries();
        var body = new StackPanel { Spacing = 8 };
        body.Children.Add(Words("Starts the game with the mod (saved first) on one of its cards, by day, with the quest already where you choose and the values "
            + "below, as if earlier cards had set them. Its saved games go to the Workshop's own folder, and show above.", 11.5, WorkshopTheme.Muted));
        body.Children.Add(Row(Words("the quest", 12.5), quest, status, Words("days left", 12.5), days, Words("journal at", 12.5), entry));
        var boxes = new List<(StateValue Value, TextBox Box)>();
        foreach (var value in state.Where(v => !v.PerPlace))
        {
            var box = new TextBox { Text = "0", Width = 70 };
            boxes.Add((value, box));
            body.Children.Add(Row(Words(value.Name, 12.5), box, Words(value.Kind == StateKind.Flag ? "1 yes, 0 no" : value.Kind == StateKind.Date ? "a day number, 0 never" : "a whole number", 11.5, WorkshopTheme.Faint)));
        }
        var play = WorkshopTheme.Outline(new TextBlock { Text = "Play the card" });
        play.Click += (_, _) =>
        {
            int? left = int.TryParse(days.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var d) ? d : null;
            var values = boxes.Select(b => (b.Value.Name, int.TryParse(b.Box.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : 0))
                .Where(v => v.Item2 != 0).ToList();
            TryQuest(cards[card.SelectedIndex], city.SelectedIndex, quest.SelectedIndex >= 0 ? quests[quest.SelectedIndex].Id : null,
                status.SelectedIndex, left, entry.SelectedItem as string, values);
        };
        body.Children.Add(Row(card, Words("at", 12.5), city, play));
        return Panel("Try a quest", body);
    }

    /// <summary>
    /// Saves the mod, checks it, and starts the game on one of its cards at a city with quest <paramref name="quest"/> as
    /// <see cref="TryStatuses"/>[<paramref name="status"/>] says (<paramref name="daysLeft"/> for an active one, the journal at
    /// <paramref name="entry"/>) and the mod's whole-game values set (the tests and Try a quest). Returns what happened.
    /// </summary>
    internal string TryQuest(int card, int city, string? quest, int status, int? daysLeft, string? entry, IReadOnlyList<(string Name, int Value)> values)
    {
        if (Project is not { } project)
        {
            return "";
        }
        var word = TryStatuses[Math.Clamp(status, 0, TryStatuses.Count - 1)].Status;
        var set = quest is null || word is null ? null : new ScenarioQuest
        {
            Mod = project.Id,
            Id = quest,
            Status = word,
            DaysLeft = word == "active" ? daysLeft : null,
            Entries = entry is null ? [] : [entry],
        };
        return Try(() => RecordsTry.Quest(card, city, project.Id, set, [.. values.Select(v => new ScenarioValue { Mod = project.Id, Name = v.Name, Value = v.Value })]));
    }
}
