using System.Globalization;

namespace Darklands.CardMap;

/// <summary>
/// A hypothetical world state the map is judged under ("what if"): never the game, an instrument for the study of what the
/// texts and the code would do. Everything it sets is added to what the game can reach, so a diff against the base map shows
/// what opens:
/// <list type="bullet">
/// <item>the place flags can also hold their reachable values with <see cref="FlagBits"/> set (a city preparing for war, besieged, risen ...);</item>
/// <item>the politics season is started (the politics quest and its facts exist; the party's side is politics fact 0);</item>
/// <item>the named Fixed and Restored rules are on, each a switch of OriginalBehaviour.</item>
/// </list>
/// </summary>
public sealed record Scenario
{
    /// <summary>The base map: the original's play.</summary>
    public static readonly Scenario None = new();

    /// <summary>A label: the city the hypothesis is about (the joins judge the current place, whichever city it is).</summary>
    public string City { get; init; } = "";

    /// <summary>Place-flag bits the current place can also have.</summary>
    public int FlagBits { get; init; }

    /// <summary>The place's flags are exactly this value (a risen city 0x81, a city preparing for war 1, besieged 2); null: as the game reaches them.</summary>
    public int? ExactFlags { get; init; }

    /// <summary>The fair is on (place query 35 true): already possible in the game; kept so a diff says so.</summary>
    public bool FairDay { get; init; }

    /// <summary>The politics season started here: the politics quest (2) and its facts exist.</summary>
    public bool PoliticsSeason { get; init; }

    /// <summary>
    /// The party's side in the season (politics fact 0): -1 the rebels, 0 none, 1 the loyalists, or <see cref="SideNotChosen"/>: the
    /// season started and the party has not chosen yet.
    /// </summary>
    public int PoliticsSide { get; init; }

    /// <summary>
    /// The season started, the party has not chosen: fact 0 reads the city's number. The game's fact scans (kind 0x1C) also match
    /// the quest (kind 8, B-d8f504), whose type is the city, so until card 0x74 writes the side the "fact" is the quest's record.
    /// </summary>
    public const int SideNotChosen = int.MinValue;

    /// <summary>The value fact 0 reads before the party chooses: a city's number (not -1, 0 or 1, as for all but two cities).</summary>
    public const int CityNumberRead = 0x2A;

    /// <summary>The Fixed and Restored rules on (OriginalBehaviour switch names, e.g. RestoreHussiteRoadEncounter).</summary>
    public IReadOnlySet<string> Switches { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Where the hypothesis comes from, when not set by hand (a saved game: "DKSAVE3.SAV, Koblenz").</summary>
    public string Source { get; init; } = "";

    /// <summary>Events, facts and quests that exist (keys of the state catalog: event.0x11, quest.2, fact.2.3): from a saved game.</summary>
    public IReadOnlySet<string> Present { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The values facts hold (fact.2.0 → 1): from a saved game.</summary>
    public IReadOnlyDictionary<string, int> Facts { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>The politics quest's tag (the guild cards' PoliticsQuest, the season's quest group).</summary>
    public const int PoliticsTag = 2;

    public bool IsNone => FlagBits == 0 && ExactFlags is null && !FairDay && !PoliticsSeason && Switches.Count == 0 && Present.Count == 0 && Facts.Count == 0;

    /// <summary>Is a rule switch on.</summary>
    public bool On(string switchName) => Switches.Contains(switchName);

    /// <summary>Does the season make this state item exist (the politics quest and the facts of its group).</summary>
    public bool Writes(string key) => PoliticsSeason
        && (key == $"quest.{PoliticsTag}" || key.StartsWith($"fact.{PoliticsTag}.", StringComparison.Ordinal) || key == $"fact.{PoliticsTag}")
        // a saved game's items: the item itself, or a fact of the group read with its group alone
        || Present.Contains(key) || Facts.ContainsKey(key) || key.StartsWith("fact.", StringComparison.Ordinal) && key.Count(ch => ch == '.') == 1
            && Facts.Keys.Any(k => k.StartsWith(key + ".", StringComparison.Ordinal));

    /// <summary>The value a fact holds under the hypothesis (the party's side), or null.</summary>
    public int? FactValue(string key) => Facts.TryGetValue(key, out var saved) ? saved
        : PoliticsSeason && key == $"fact.{PoliticsTag}.0" ? (PoliticsSide == SideNotChosen ? CityNumberRead : PoliticsSide) : null;

    /// <summary>In words, for a report.</summary>
    public string Describe()
    {
        if (IsNone)
        {
            return "the original's play (no hypothesis)";
        }
        var parts = new List<string>();
        if (Source.Length > 0)
        {
            parts.Add($"the state of {Source}: {Present.Count} events, facts and quests at the place, {Facts.Count} fact values");
        }
        if (ExactFlags is int exact)
        {
            parts.Add($"the place's flags are exactly 0x{exact:X2}" + (City.Length > 0 ? $" ({City})" : ""));
        }
        if (FlagBits != 0)
        {
            parts.Add($"place flags can have 0x{FlagBits:X2}" + (City.Length > 0 ? $" ({City})" : ""));
        }
        if (FairDay)
        {
            parts.Add("the fair day is on");
        }
        if (PoliticsSeason)
        {
            parts.Add(PoliticsSide == SideNotChosen
                ? $"the politics season started, the party has not chosen (fact 0 reads the city's number, 0x{CityNumberRead:X2})"
                : $"the politics season started, party's side {PoliticsSide.ToString(CultureInfo.InvariantCulture)}");
        }
        parts.AddRange(Switches.Order(StringComparer.Ordinal).Select(s => $"rule {s} on"));
        return string.Join("; ", parts);
    }
}
