using System.Globalization;
using Avalonia.Controls;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's encounters (release 1.3 V7, on "State and quests"): each of the mod's encounters on the road, with its card,
/// terrains, time, weight and its share on each terrain, its "not again" days and whether it has an <c>if</c>; the check's lines
/// about it; and a Try that starts the game on its card as if just met on the map.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    // the encounters, one block each, or a line saying how to add one
    private Control EncountersPanel((IReadOnlyList<EncounterEntry> Encounters, IReadOnlyList<string> Notes) read)
    {
        var body = new StackPanel { Spacing = 10 };
        if (read.Encounters.Count == 0 && read.Notes.Count == 0)
        {
            body.Children.Add(Words("The mod has no encounters. An entry of \"encounters\" in mod.json makes one of its new cards met on the travel map "
                + "(docs/MODS.md, \"Encounters\").", 12, WorkshopTheme.Muted));
            return Panel("Encounters on the road", body);
        }
        body.Children.Add(Words("How often the party meets something stays the game's own; an encounter adds to what may be met. Its weight counts entries "
            + "of the terrain's own table (20 empty ones where the game meets nothing); the game's own encounters keep their odds between them.", 11.5, WorkshopTheme.Muted));
        var cities = RecordCatalogue.Kind("city")!.Rows(_data);
        var city = new ComboBox { ItemsSource = cities.Select(c => $"{c.Index} {c.Title}").ToList(), SelectedIndex = 0, MinWidth = 170 };
        foreach (var entry in read.Encounters)
        {
            var block = new StackPanel { Spacing = 3 };
            block.Children.Add(Words(EncounterLine(entry), 12.5));
            block.Children.Add(Words(string.Join("; ", Shares(entry)), 11.5, WorkshopTheme.Faint));
            var night = entry.When == EncounterTime.Night;
            var play = WorkshopTheme.Outline(new TextBlock { Text = night ? "Try it, by night" : "Try it, by day" });
            play.Click += (_, _) => TryEncounter(entry.Card, city.SelectedIndex, night);
            block.Children.Add(Row(play));
            body.Children.Add(block);
        }
        foreach (var note in read.Notes)
        {
            body.Children.Add(Words(note, 11.5, WorkshopTheme.Bad));
        }
        body.Children.Add(Row(Words("Try near", 12.5), city));
        return Panel("Encounters on the road", body);
    }

    /// <summary>One encounter in words: <c>card 366 on road, woods, by day, weight 2, not again for 7 days, with an if</c>.</summary>
    internal static string EncounterLine(EncounterEntry entry)
    {
        var when = entry.When switch { EncounterTime.Day => ", by day", EncounterTime.Night => ", by night", _ => "" };
        var again = entry.NotAgainDays is { } days ? $", not again for {days} day{(days == 1 ? "" : "s")}" : "";
        var condition = entry.If is null ? "" : ", with an if";
        return $"card {entry.Card} on {string.Join(", ", TerrainNames(entry.Terrains))}{when}, weight {entry.Weight}{again}{condition}";
    }

    // the terrains by the words a mod may write (the woods as one), the rest by number
    private static IEnumerable<string> TerrainNames(IReadOnlySet<int> terrains)
    {
        var left = new SortedSet<int>(terrains);
        foreach (var (word, codes) in ModEncounters.TerrainWords)
        {
            if (codes.All(left.Contains))
            {
                left.ExceptWith(codes);
                yield return word;
            }
        }
        foreach (var code in left)
        {
            yield return $"terrain {code}";
        }
    }

    /// <summary>
    /// Its share of the roll on each terrain it names, alone (other encounters there would take their own): <c>road 2 in 31 (6.5%)</c>,
    /// terrains of one table size together.
    /// </summary>
    internal static IEnumerable<string> Shares(EncounterEntry entry) =>
        entry.Terrains.GroupBy(t => OverlandTravel.GameTableSize(t)).OrderBy(g => g.Min()).Select(g =>
        {
            var table = g.Key > 0 ? g.Key : ModEncounters.EmptyTable;
            var total = table + entry.Weight;
            var percent = (100.0 * entry.Weight / total).ToString("0.#", CultureInfo.InvariantCulture);
            var where = string.Join(", ", TerrainNames(g.ToHashSet()));
            return $"{where} {entry.Weight} in {total} ({percent}%{(g.Key > 0 ? "" : ", where the game meets nothing")})";
        });

    /// <summary>Saves the mod, checks it, and starts the game on encounter card <paramref name="card"/> as if just met near city <paramref name="city"/> (the tests and Try).</summary>
    internal string TryEncounter(int card, int city, bool night) =>
        Project is { } project ? Try(() => RecordsTry.Encounter(card, city, night, project.Id)) : "";
}
