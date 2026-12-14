using Avalonia.Controls;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's lines on the game's menus (release 1.3 V8, on "State and quests"): each of the mod's attachments with its way
/// in, the cards it is on, the card it leads to, its <c>if</c> and hint; the check's lines about them; and a Try that starts the
/// game on the way in's card in a city, where the line can be seen and chosen.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the attachments, one block each, or a line saying how to add one
    private Control AttachmentsPanel((IReadOnlyList<AttachmentEntry> Attachments, IReadOnlyList<string> Notes) read)
    {
        var body = new StackPanel { Spacing = 10 };
        if (read.Attachments.Count == 0 && read.Notes.Count == 0)
        {
            body.Children.Add(Words("The mod adds no line to the game's menus. An entry of \"attachments\" in mod.json adds one at the city gate, the "
                + "city square, the main street, the inn, the church or a village's square (docs/MODS.md, \"Attachments\").", 12, WorkshopTheme.Muted));
            return Panel("Lines on the game's menus", body);
        }
        body.Children.Add(Words("Each line comes after the card's own lines; at most 3 mods' lines fit on one card. Choosing it moves on to the mod's "
            + "card; \"previous\" leads back, and the game's card runs again from its start.", 11.5, WorkshopTheme.Muted));
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        foreach (var entry in read.Attachments)
        {
            var block = new StackPanel { Spacing = 3 };
            block.Children.Add(Words(System.Text.Encoding.ASCII.GetString(entry.Text), 12.5));
            block.Children.Add(Words(AttachmentLine(entry), 11.5, WorkshopTheme.Faint));
            // a city's way in can be tried in the city chosen below; a village's square is reached from the map
            if (entry.At.Name != "villageSquare")
            {
                var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
                foreach (var card in entry.At.Cards(entry.When))
                {
                    var night = card == entry.At.NightCard;
                    var play = WorkshopTheme.Outline(new TextBlock { Text = night ? "Try it, by night" : "Try it, by day" });
                    play.Click += (_, _) => TryAttachment(card, city.SelectedIndex, night);
                    row.Children.Add(play);
                }
                block.Children.Add(row);
            }
            body.Children.Add(block);
        }
        foreach (var note in read.Notes)
        {
            body.Children.Add(Words(note, 11.5, WorkshopTheme.Bad));
        }
        body.Children.Add(Row(Words("Try in", 12.5), city));
        return Panel("Lines on the game's menus", body);
    }

    /// <summary>One attachment in words: <c>on the cityGate by day (card 2), to card 366, with an if, hint "No danger."</c>.</summary>
    internal static string AttachmentLine(AttachmentEntry entry)
    {
        var cards = entry.At.Cards(entry.When).ToList();
        var when = entry.When switch
        {
            AttachmentTime.Day => " by day",
            AttachmentTime.Night => " by night",
            _ => entry.At.NightCard is null ? "" : " by day and night",
        };
        var condition = entry.If is null ? "" : ", with an if";
        var hint = entry.Hint is { } words ? $", hint \"{words}\"" : "";
        return $"on the {entry.At.Name}{when} (card{(cards.Count > 1 ? "s" : "")} {string.Join(" and ", cards)}), to card {entry.Card}{condition}{hint}";
    }

    /// <summary>Saves the mod, checks it, and starts the game on way-in card <paramref name="card"/> in city <paramref name="city"/> (the tests and Try).</summary>
    internal string TryAttachment(int card, int city, bool night) =>
        Project is { } project ? Try(() => RecordsTry.WayIn(card, city, night, project.Id)) : "";
}
