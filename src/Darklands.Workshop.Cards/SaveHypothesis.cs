using System.Globalization;
using Darklands.CardMap;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Persistence;

namespace Darklands.Workshop.Cards;

/// <summary>
/// "State from a saved game": a hypothesis read from a DKSAVEn.SAV, so a check such as "is this line open with fact 0 = 1 and no
/// quest" takes one step. The place the party is at gives the place's flags (exactly), the events, facts and quests there (with
/// the facts' values), and the politics season when its quest is there (the side from fact 0, or not chosen yet). The card words
/// (the current, previous and saved cards) are shown with it. Like every hypothesis, what it sets is added to what the game can
/// reach: an item the save does not hold is not taken away.
/// </summary>
public static class SaveHypothesis
{
    /// <summary>What was read: the hypothesis, and the save's state in words (for the page).</summary>
    public sealed record Result(Scenario Scenario, IReadOnlyList<string> Lines);

    /// <summary>Reads <paramref name="savePath"/> with the player's <paramref name="gameFolder"/> (its places and cities).</summary>
    public static Result Read(string savePath, string gameFolder)
    {
        ArgumentNullException.ThrowIfNull(savePath);
        var folder = new SaveFolder(Path.GetDirectoryName(Path.GetFullPath(savePath))!);
        var world = Darklands.Content.GameData.For(new GameFiles(gameFolder)).World;
        var state = folder.Load(Path.GetFileName(savePath), world).State;
        return From(state, Path.GetFileName(savePath).ToUpperInvariant());
    }

    /// <summary>The hypothesis of a game's state (<paramref name="name"/>: where it comes from, in words).</summary>
    public static Result From(GameState state, string name)
    {
        ArgumentNullException.ThrowIfNull(state);
        var here = state.CurrentLocation;
        var place = state.Here;
        var present = new HashSet<string>(StringComparer.Ordinal);
        var facts = new Dictionary<string, int>(StringComparer.Ordinal);
        var lines = new List<string>();
        foreach (var (_, e) in state.Events.All().Where(x => x.Event.Location == here || x.Event.Location == -1).OrderBy(x => x.Event.Kind).ThenBy(x => x.Event.Tag))
        {
            switch (e.Kind)
            {
                case EventKinds.Quest:
                    present.Add($"quest.{StateCatalog.Hex(e.Tag)}");
                    lines.Add($"quest {StateCatalog.Hex(e.Tag)} (type {StateCatalog.Hex(e.Type)}, value {e.Value}), ends {e.End}");
                    break;
                case EventKinds.LocationFact:
                {
                    var key = $"fact.{StateCatalog.Hex(e.Tag)}.{StateCatalog.Hex(e.Type)}";
                    present.Add(key);
                    facts.TryAdd(key, e.Value);
                    lines.Add($"fact {StateCatalog.Hex(e.Tag)}.{StateCatalog.Hex(e.Type)} = {e.Value}, ends {e.End}");
                    break;
                }
                default:
                    present.Add($"event.{StateCatalog.Hex(e.Kind)}");
                    lines.Add($"event {StateCatalog.Hex(e.Kind)} (type {StateCatalog.Hex(e.Type)}, value {e.Value}), ends {e.End}");
                    break;
            }
        }
        var politics = present.Contains($"quest.{Scenario.PoliticsTag}");
        var side = facts.TryGetValue($"fact.{Scenario.PoliticsTag}.0", out var s) ? s : Scenario.SideNotChosen;
        // a fact scan also matches the quest (B-d8f504): with the quest there and no fact 0 of its own, fact 0 reads the quest's type
        if (politics && side == Scenario.SideNotChosen)
        {
            lines.Add("politics fact 0 is not there: a fact scan reads the quest's type (the city's number) in its place");
        }
        var where = place is null ? "no place" : $"{place.Name} (place {here})";
        lines.Insert(0, string.Create(CultureInfo.InvariantCulture,
            $"{where}, flags 0x{place?.Flags ?? 0:X2}, {state.Date}; card 0x{state.CurrentCard:X2}, previous 0x{state.PreviousCard:X2}, saved 0x{state.SavedCard:X2} and 0x{state.SavedCard2:X2}"));
        var scenario = new Scenario
        {
            Source = $"{name}, {where}",
            City = place?.Name ?? "",
            ExactFlags = place?.Flags,
            PoliticsSeason = politics,
            PoliticsSide = politics ? side : 0,
            Present = present,
            Facts = facts,
        };
        return new Result(scenario, lines);
    }
}
