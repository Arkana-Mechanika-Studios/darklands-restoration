using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.World;

namespace Darklands.Simulation;

/// <summary>
/// A scenario: where a test of one card starts, as a small file to save and share (<c>darklands-scenario/1</c>). A Quick Start party is
/// put at a place, the world set as the card's conditions need (the place's flags, the hour, events, facts and quests), and the game
/// opens at the card, optionally playing a branch of menu choices first. A preview, not a play-through: the way there is skipped,
/// so what the cards before it would have set may be missing or made up.
/// </summary>
// Not in the original: the Workshop's Cards page ("Play this card", "Play this branch").
public sealed record GameScenario
{
    public const string FormatName = "darklands-scenario/1";

    [JsonPropertyName("format")]
    public string Format { get; init; } = FormatName;

    /// <summary>What the scenario is for, in words (shown in the game's preview notice).</summary>
    [JsonPropertyName("title")]
    public string Title { get; init; } = "";

    /// <summary>The card the game opens at.</summary>
    [JsonPropertyName("card")]
    public int Card { get; init; }

    /// <summary>The card the party came from (PreviousCard: some cards read it); null leaves the Quick Start's.</summary>
    [JsonPropertyName("previousCard")]
    public int? PreviousCard { get; init; }

    /// <summary>The place the party is at, by its index in DARKLAND.LOC (a city is 0..91); null leaves the Quick Start's city.</summary>
    [JsonPropertyName("place")]
    public int? Place { get; init; }

    /// <summary>The place's flag byte (a city preparing for war 1, besieged 2, risen 0x80 ...); null leaves it.</summary>
    [JsonPropertyName("placeFlags")]
    public int? PlaceFlags { get; init; }

    /// <summary>The hour (0..23); null leaves it.</summary>
    [JsonPropertyName("hour")]
    public int? Hour { get; init; }

    /// <summary>Events, facts and quests to create at the place (a fact: kind 0x1C, its tag and type; a quest: kind 8, its tag).</summary>
    [JsonPropertyName("events")]
    public List<ScenarioEvent> Events { get; init; } = [];

    /// <summary>The menu choices to play in turn once at the card (a branch): 0.. a line, -1 a text passed over.</summary>
    [JsonPropertyName("steps")]
    public List<int> Steps { get; init; } = [];

    /// <summary>
    /// A branch is played where it can be seen (each text and menu drawn, the game going on by itself after <see cref="PauseMilliseconds"/>;
    /// a key or click then takes over); false: the steps are taken without drawing (a card's own scenario).
    /// </summary>
    [JsonPropertyName("watch")]
    public bool Watch { get; init; }

    /// <summary>How long each step of a watched branch stays on screen.</summary>
    [JsonPropertyName("pauseMilliseconds")]
    public int PauseMilliseconds { get; init; } = 1500;

    /// <summary>
    /// The cards' rolls while the branch plays: <see cref="RollsFixed"/> as the seed draws them (the same every play), <see cref="RollsLow"/>
    /// every roll at its lowest (a chance succeeds, "Random(n) &lt; k" holds), <see cref="RollsHigh"/> at its highest (a chance fails).
    /// Each roll is shown beside the card. Once the player takes over, rolls are the game's own again.
    /// </summary>
    [JsonPropertyName("rolls")]
    public string Rolls { get; init; } = RollsFixed;

    public const string RollsFixed = "fixed", RollsLow = "low", RollsHigh = "high";

    /// <summary>
    /// While a watched branch plays: each choice it took, as the line of the menu drawn (0 the first line shown; hidden lines are not
    /// drawn, so it differs from the step's line number). The oracle's script chooses by the line drawn (tools/oracle: option:n).
    /// </summary>
    [JsonIgnore]
    public List<int> LinesDrawn { get; } = [];

    /// <summary>The draws the branch was found with (the Quick Start seed), so its rolls come out the same.</summary>
    [JsonPropertyName("seed")]
    public uint? Seed { get; init; }

    /// <summary>What the scenario had to assume or could not set (shown with the preview notice).</summary>
    [JsonPropertyName("notes")]
    public List<string> Notes { get; init; } = [];

    /// <summary>
    /// A battle fought as soon as the game opens (the Records page's "a battle against this enemy", release 1.3 step R3): the game
    /// orders it as a card's battle would (ScenarioBattle), then goes on at <see cref="Card"/>. Null: no battle.
    /// </summary>
    [JsonPropertyName("battle")]
    public ScenarioBattle? Battle { get; init; }

    /// <summary>
    /// A mod's quests as the game opens (the Workshop's quest Try, release 1.3 V6): each one's status, deadline and journal, set in
    /// the mod's state (<see cref="ModStates"/>) as if cards before had set them. Null (none) is not written to the file.
    /// </summary>
    [JsonPropertyName("modQuests")]
    public List<ScenarioQuest>? ModQuests { get; init; }

    /// <summary>A mod's declared values as the game opens (with <see cref="ModQuests"/>: a quest half done, three shrines less one).</summary>
    [JsonPropertyName("modValues")]
    public List<ScenarioValue>? ModValues { get; init; }

    /// <summary>
    /// The card opens as a mod's encounter just met on the road (the Workshop's encounter Try, release 1.3 V7): leading back to the
    /// map, the party is in the open country (ModEncounters.AfterCard). Null (no) is not written to the file.
    /// </summary>
    [JsonPropertyName("modEncounter")]
    public bool? ModEncounter { get; init; }

    /// <summary>
    /// A screen opened over the card as the game opens (the Records page's formula and saint Try, release 1.3 step R4): "AlchemyScreen",
    /// the first member's alchemy bench, or "SaintPrayerScreen", the first member praying to the first of <see cref="Saints"/>. When it
    /// is closed the game goes on at <see cref="Card"/>. Null: none.
    /// </summary>
    [JsonPropertyName("screen")]
    public string? Screen { get; init; }

    /// <summary>
    /// The day of the year the game opens on (1: 1 January, 364: 30 December, as a saint's feast day counts them: Quests.MonthOf and
    /// DayOfMonth), the year and the hour kept. The prayer Try opens on the saint's feast day. Null: the Quick Start's day.
    /// </summary>
    [JsonPropertyName("dayOfYear")]
    public int? DayOfYear { get; init; }

    /// <summary>The formulae the first member knows besides the Quick Start's (formula numbers). Null: none added.</summary>
    [JsonPropertyName("formulas")]
    public List<int>? Formulas { get; init; }

    /// <summary>The saints the first member knows besides the Quick Start's (saint numbers). Null: none added.</summary>
    [JsonPropertyName("saints")]
    public List<int>? Saints { get; init; }

    /// <summary>
    /// A mod's new saint by its id (the Records page's Try of a new saint, release 1.3 step R5b): the first member knows it, and the
    /// prayer screen (<see cref="Screen"/>) opens on it. Null: none.
    /// </summary>
    [JsonPropertyName("newSaint")]
    public string? NewSaint { get; init; }

    /// <summary>
    /// A mod's new potion by its id (the Records page's Try of a new potion, release 1.3 step R5c): the first member knows its three
    /// formulae, and the alchemy screen (<see cref="Screen"/>) lists them. Null: none.
    /// </summary>
    [JsonPropertyName("newPotion")]
    public string? NewPotion { get; init; }

    /// <summary>Items the first member carries besides the Quick Start's (a formula's ingredients). Null: none added.</summary>
    [JsonPropertyName("items")]
    public List<ScenarioItem>? Items { get; init; }

    // indented, the words as written (a shared file is read by people)
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>A scenario from its file's text; null with <paramref name="error"/> when it is not one.</summary>
    public static GameScenario? FromJson(string json, out string? error)
    {
        try
        {
            var s = JsonSerializer.Deserialize<GameScenario>(json, Options);
            if (s is null || s.Format != FormatName)
            {
                error = $"not a {FormatName} file";
                return null;
            }
            // a card of the game, or one a mod adds (the Workshop's Try of a mod's card; without the mod the game says it has none)
            error = s.Card is < 0 or > CardRegistry.LastModCard ? $"card {s.Card} is not a card of the game or of a mod" : s.Battle?.Problem;
            return error is null ? s : null;
        }
        catch (JsonException e)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>The preview notice the game shows when it opens at the card.</summary>
    [JsonIgnore]
    public string Notice => $"Preview: {Title} (card 0x{Card:X2}{(Steps.Count > 0 ? $", {Steps.Count} choices played" : "")}). The way here was skipped: "
        + "what the cards before it would have set may be missing or made up." + (Notes.Count > 0 ? " " + string.Join(" ", Notes) : "");

    /// <summary>The game's own words for it: a short page before the card is drawn (the full notes stay in the Workshop's dialog).</summary>
    [JsonIgnore]
    public string ShortNotice => Watch && Steps.Count > 0
        ? $"Preview from a scenario: the way here was skipped. A branch of {Steps.Count(s => s >= 0)} choices plays by itself; press a key during it to take over. Press a key."
        : "Preview from a scenario: the way here was skipped. Press a key.";

    /// <summary>The value a card sees for a roll below <paramref name="below"/> drawn as <paramref name="drawn"/>, as <see cref="Rolls"/> says.</summary>
    public int Roll(int below, int drawn) => Rolls switch
    {
        RollsLow => 0,
        RollsHigh => Math.Max(0, below - 1),
        _ => drawn,
    };

    /// <summary>
    /// Sets <paramref name="state"/> as the scenario says (the Quick Start party's state, before the game opens at the card).
    /// <paramref name="newRecordNumber"/> gives the number of a played mod's new record by its kind and id (release 1.3 R5, R5a), for an
    /// item the scenario names by id; null, or an id no played mod adds: that item is not given.
    /// </summary>
    public void Apply(GameState state, Content.Records.NewRecordNumber? newRecordNumber = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (Place is int place && place >= 0 && place < state.Locations.Count)
        {
            state.CurrentLocation = place;
            var at = state.Locations[place];
            state.MapPosition = new MapPosition(at.X, at.Y);
        }
        if (PlaceFlags is int flags && state.Here is { } here)
        {
            here.Flags = flags & 0xFF;
        }
        if (Hour is int hour)
        {
            state.Date = state.Date with { Hour = (short)Math.Clamp(hour, 0, 23) };
        }
        if (DayOfYear is int day)
        {
            state.Date = state.Date with { Month = (short)Core.Rules.Quests.MonthOf(day), Day = (short)Core.Rules.Quests.DayOfMonth(day) };
        }
        // facts and plain events before quests: a fact scan also sees the quests (EventLog.Next, the original's), and a quest of
        //   type 0 would answer a group's fact 0 before the fact set here
        foreach (var e in Events.OrderBy(e => e.Kind == EventKinds.Quest ? 1 : 0))
        {
            var location = e.Here ? state.CurrentLocation : e.Location;
            state.Events.Create(-2, location, e.Extra, e.Kind, e.Type, e.Value, 0, e.Hours, 0, e.Tag);
        }
        if (PreviousCard is int previous)
        {
            state.PreviousCard = previous;
        }
        // a mod's own state, after the place and the hour: a deadline counts from the hour the game opens at
        var now = ModStates.HourNumber(state.Date);
        foreach (var q in ModQuests ?? [])
        {
            ModStates.Of(state, q.Mod).Quests[q.Id] = q.Progress(now);
        }
        foreach (var v in ModValues ?? [])
        {
            ModStates.Of(state, v.Mod).Write(v.Name, v.Place, v.Value, null);
        }
        if (ModEncounter is true)
        {
            ModStates.SetEncounterUnderWay(state, true);
        }
        // what the first member knows and carries (a formula and its ingredients, a saint): the Records page's alchemy and prayer Try
        if (state.Party.Slots.Count > 0)
        {
            var first = state.Party.Slots[0];
            foreach (var formula in Formulas ?? [])
            {
                first.LearnFormula(formula);
            }
            if (NewPotion is { } potion && newRecordNumber?.Invoke("formula", potion) is { } firstFormula)
            {
                for (var grade = 0; grade < 3; grade++)
                {
                    first.LearnFormula(firstFormula + grade);
                }
            }
            foreach (var saint in Saints ?? [])
            {
                first.Saints.Add(saint);
            }
            if (NewSaint is { } named && newRecordNumber?.Invoke("saint", named) is { } numbered)
            {
                first.Saints.Add(numbered);
            }
            foreach (var item in Items ?? [])
            {
                // a mod's new item by its id (the Records page's Try of a new item), else the game's item by number
                var code = item.NewItem is { } id ? newRecordNumber?.Invoke("item", id) : item.Item;
                if (code is { } given)
                {
                    Core.Rules.Inventory.AddMany(state, 0, given, item.Count);
                }
            }
        }
        state.CurrentCard = Card;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"scenario '{Title}' at card 0x{Card:X2}");
}

/// <summary>
/// The battle a scenario starts with: one band of <see cref="Count"/> enemies of <see cref="Type"/> at quality <see cref="Quality"/>
/// (the quality picks the variant of the enemy's kind: variant n for quality n), on battlefield <see cref="Field"/>. The game orders
/// it as a card does (the card battle's call with these three numbers as its first group), with a fixed seed, so the same band
/// comes each time the scenario is played.
/// </summary>
// Not in the original: the Workshop's Records page (Try, an enemy).
public sealed record ScenarioBattle
{
    /// <summary>The road ambush's battlefield (the bandits' ambush card orders 0x2F): the default field.</summary>
    public const int RoadField = 0x2F;

    /// <summary>The enemy type (0..81, DARKLAND.ENM).</summary>
    [JsonPropertyName("type")]
    public int Type { get; init; }

    /// <summary>
    /// A played mod's new enemy type by its id (<c>"wayside-shrine:road-robbers"</c>, release 1.3 step R5a), fought instead of
    /// <see cref="Type"/>; the game numbers it when it starts with the mods. Null: the game's type <see cref="Type"/>.
    /// </summary>
    [JsonPropertyName("newEnemy")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NewEnemy { get; init; }

    /// <summary>The band's quality (1..): the variant of the enemy's kind it fights with.</summary>
    [JsonPropertyName("quality")]
    public int Quality { get; init; } = 1;

    /// <summary>How many enemies (1..8: the battle holds 8 foes).</summary>
    [JsonPropertyName("count")]
    public int Count { get; init; } = 4;

    /// <summary>The battlefield type the card's battle call takes (the road ambush's by default).</summary>
    [JsonPropertyName("field")]
    public int Field { get; init; } = RoadField;

    /// <summary>The seed the battle is ordered with (fixed: the same band and field each time).</summary>
    [JsonPropertyName("seed")]
    public int Seed { get; init; } = 1;

    /// <summary>Why the battle cannot be ordered, or null.</summary>
    [JsonIgnore]
    public string? Problem => NewEnemy is null && Type is < 0 or > 81 ? $"enemy type {Type} is not one of the game's (0 to 81)"
        : Quality is < 1 or > 9 ? $"the band's quality {Quality} must be from 1 to 9"
        : Count is < 1 or > 8 ? $"the band of {Count} must be from 1 to 8"
        : Seed < 0 ? "the battle's seed must be 0 or more"
        : null;

    /// <summary>The card battle call's parameters: the band as the first group, no second or third.</summary>
    [JsonIgnore]
    public int[] Groups => [Type, Quality, Count, -1, 0, 0, -1, 0, 0];
}

/// <summary>
/// A mod's quest a scenario sets (release 1.3 V6): <see cref="Status"/> "active" (its deadline <see cref="DaysLeft"/> days away, or
/// none), "expired" (its deadline just passed), "done" or "failed", at the journal entries <see cref="Entries"/> (the last one shown).
/// The names are the mod's; the game checks them when it plays the mod's cards, not here.
/// </summary>
public sealed record ScenarioQuest
{
    /// <summary>The mod's id.</summary>
    [JsonPropertyName("mod")]
    public string Mod { get; init; } = "";

    /// <summary>The quest's id in the mod's <c>quests</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>"active", "expired", "done" or "failed".</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "active";

    /// <summary>For an active quest: the days before its deadline (null: no deadline).</summary>
    [JsonPropertyName("daysLeft")]
    public int? DaysLeft { get; init; }

    /// <summary>How many days ago it started.</summary>
    [JsonPropertyName("startedDaysAgo")]
    public int StartedDaysAgo { get; init; }

    /// <summary>The journal entries reached, oldest first.</summary>
    [JsonPropertyName("entries")]
    public List<string> Entries { get; init; } = [];

    /// <summary>The quest's progress at the absolute hour <paramref name="now"/> (<see cref="ModStates.HourNumber"/>).</summary>
    public ModQuest Progress(int now)
    {
        var start = now - StartedDaysAgo * Core.Time.GameDate.HoursPerDay;
        var status = ModQuest.FromWord(Status) ?? QuestStatus.Active;
        // an expired quest is an active one whose deadline came: it reads as expired from that hour, as in play
        var quest = status == QuestStatus.Expired
            ? new ModQuest { Status = QuestStatus.Active, StartHour = start, DeadlineHour = now }
            : new ModQuest { Status = status, StartHour = start, DeadlineHour = DaysLeft is { } days ? now + days * Core.Time.GameDate.HoursPerDay : null };
        foreach (var entry in Entries)
        {
            quest.Reach(entry);
        }
        return quest;
    }
}

/// <summary>A mod's declared value a scenario sets (release 1.3 V6): a counter's number, a flag 1 or 0, a date's day number.</summary>
public sealed record ScenarioValue
{
    /// <summary>The mod's id.</summary>
    [JsonPropertyName("mod")]
    public string Mod { get; init; } = "";

    /// <summary>The value's name in the mod's <c>state</c>.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("value")]
    public int Value { get; init; }

    /// <summary>The location of a value per place; null for a value of the whole game.</summary>
    [JsonPropertyName("place")]
    public int? Place { get; init; }
}

/// <summary>An event, fact or quest a scenario creates (the event log's fields; <see cref="Here"/>: at the scenario's place).</summary>
/// <summary>
/// An item a scenario's first member carries: <see cref="Count"/> of item <see cref="Item"/>, of the item's own quality; or of a
/// played mod's new item named by its id in <see cref="NewItem"/> (release 1.3 R5: "wayside-shrine:pilgrim-badge").
/// </summary>
public sealed record ScenarioItem
{
    [JsonPropertyName("item")]
    public int Item { get; init; }

    /// <summary>A mod's new item by its id, given instead of <see cref="Item"/> (null: the game's item <see cref="Item"/>).</summary>
    [JsonPropertyName("newItem")]
    public string? NewItem { get; init; }

    [JsonPropertyName("count")]
    public int Count { get; init; } = 1;
}

public sealed record ScenarioEvent
{
    [JsonPropertyName("kind")]
    public int Kind { get; init; }

    [JsonPropertyName("tag")]
    public int Tag { get; init; }

    [JsonPropertyName("type")]
    public int Type { get; init; }

    [JsonPropertyName("value")]
    public int Value { get; init; }

    [JsonPropertyName("extra")]
    public int Extra { get; init; }

    /// <summary>How long it lasts (9999: until the end of 1499, the game's "forever").</summary>
    [JsonPropertyName("hours")]
    public int Hours { get; init; } = EventLog.UntilEndOf1499;

    [JsonPropertyName("here")]
    public bool Here { get; init; } = true;

    [JsonPropertyName("location")]
    public int Location { get; init; } = -1;

    /// <summary>A fact of a group (location fact, kind 0x1C).</summary>
    public static ScenarioEvent Fact(int tag, int type, int value) => new() { Kind = EventKinds.LocationFact, Tag = tag, Type = type, Value = value };

    /// <summary>A quest of a group at the place (kind 8).</summary>
    public static ScenarioEvent Quest(int tag) => new() { Kind = EventKinds.Quest, Tag = tag };

    /// <summary>A plain event of a kind at the place.</summary>
    public static ScenarioEvent Event(int kind) => new() { Kind = kind };
}
