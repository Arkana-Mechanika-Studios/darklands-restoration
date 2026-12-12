using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Time;
using Darklands.Persistence;

namespace Darklands.Workshop.RecordsPage;

/// <summary>A quest as a saved game's companion file holds it, with its status at the hour the game was saved.</summary>
/// <param name="Status">"active", "done", "failed" or "expired" (an active quest whose deadline came before the save reads expired).</param>
/// <param name="DaysLeft">The days left before its deadline at the save, while active with a deadline; else null.</param>
internal sealed record SavedQuest(string Id, string Status, int StartHour, int? DeadlineHour, int? DaysLeft, IReadOnlyList<string> Entries);

/// <summary>A declared value as a saved game holds it: its name, its place (null: the whole game) and its number.</summary>
internal sealed record SavedValue(string Name, int? Place, int Value);

/// <summary>
/// One saved game's state of a mod (release 1.3 V6): the save's file, comment and game date, and the mod's quests and values as its
/// companion file (<c>DKSAVEn.MODS.JSON</c>) holds them. What the Records page's "State and quests" shows of a game played with Try.
/// </summary>
/// <remarks>
/// Not in the original: the Workshop's Records page. It only reads (the saved games and their companion files); it never writes. A
/// companion file is shown as it is, even if its .SAV was replaced since (the game would then ignore it).
/// </remarks>
internal sealed record SavedModState(string Save, string Comment, GameDate Date, IReadOnlyList<SavedQuest> Quests, IReadOnlyList<SavedValue> Values)
{
    /// <summary>
    /// The state of mod <paramref name="mod"/> in each saved game of <paramref name="folder"/> that has some, newest name last
    /// (DKSAVE0, DKSAVE1 …). A save without a companion file, or one that holds nothing of the mod, is left out; so is a companion
    /// file that cannot be read.
    /// </summary>
    public static IReadOnlyList<SavedModState> Read(string folder, string mod)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }
        var saves = new SaveFolder(folder);
        var found = new List<SavedModState>();
        foreach (var name in saves.Names())
        {
            var companion = Path.Combine(folder, ModdedSaves.CompanionOf(name));
            if (!File.Exists(companion))
            {
                continue;
            }
            try
            {
                if (JsonNode.Parse(File.ReadAllText(companion)) is not JsonObject file || file["state"]?[mod] is not JsonObject state)
                {
                    continue;
                }
                var summary = saves.Summary(name);
                var date = new GameDate((short)summary.Hour, (short)summary.Day, (short)summary.Month, (short)summary.Year);
                found.Add(FromJson(name, summary.Comment, date, state));
            }
            catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or InvalidOperationException or FormatException)
            {
                // a file the Workshop cannot read is not shown; the game says the same when it loads it
            }
        }
        return found;
    }

    /// <summary>A mod's state object of a companion file (ModdedSaves' "state", one mod), read at the save's date.</summary>
    internal static SavedModState FromJson(string save, string comment, GameDate date, JsonObject state)
    {
        var hour = ModStates.HourNumber(date);
        static int? Number(JsonNode? n) => n?.GetValueKind() == JsonValueKind.Number
            && int.TryParse(n.ToJsonString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : null;
        var quests = new List<SavedQuest>();
        foreach (var (id, node) in state["quests"] as JsonObject ?? [])
        {
            if (node is not JsonObject one || ModQuest.FromWord((string?)one["status"]) is not { } status || Number(one["start"]) is not { } start)
            {
                continue;
            }
            var quest = new ModQuest { Status = status, StartHour = start, DeadlineHour = Number(one["deadline"]) };
            var now = quest.StatusAt(hour);
            int? left = now == QuestStatus.Active && quest.DeadlineHour is { } d ? (d - hour + GameDate.HoursPerDay - 1) / GameDate.HoursPerDay : null;
            var entries = (one["entries"] as JsonArray ?? []).Select(e => e?.GetValueKind() == JsonValueKind.String ? (string?)e : null).OfType<string>().ToList();
            quests.Add(new SavedQuest(id, ModQuest.Word(now), start, quest.DeadlineHour, left, entries));
        }
        var values = new List<SavedValue>();
        foreach (var (name, node) in state["game"] as JsonObject ?? [])
        {
            if (Number(node) is { } v)
            {
                values.Add(new SavedValue(name, null, v));
            }
        }
        foreach (var (place, names) in state["places"] as JsonObject ?? [])
        {
            if (int.TryParse(place, NumberStyles.None, CultureInfo.InvariantCulture, out var at) && names is JsonObject list)
            {
                values.AddRange(list.Select(p => (p.Key, Number(p.Value))).Where(p => p.Item2 is not null).Select(p => new SavedValue(p.Key, at, p.Item2!.Value)));
            }
        }
        return new SavedModState(save, comment, date, quests, values);
    }

    /// <summary>
    /// An absolute hour (<see cref="ModStates.HourNumber"/>) said from the save's own hour <paramref name="now"/>: "at the save's
    /// hour", "12 day(s) before the save", "28 day(s) after the save" (with the hours when not whole days).
    /// </summary>
    /// <remarks>
    /// Said from the save, not as a date: the game's calendar lets a date stand on day 0 of a month as on the last day of the one
    /// before (a day rolls over only past the month's length), so an absolute hour has two dates and only one of them is the
    /// date the game shows. The save's own date is shown beside it.
    /// </remarks>
    public static string FromSave(int hour, int now)
    {
        var span = Math.Abs(hour - now);
        if (span == 0)
        {
            return "at the save's hour";
        }
        var words = span % GameDate.HoursPerDay == 0
            ? $"{span / GameDate.HoursPerDay} day(s)"
            : $"{span / GameDate.HoursPerDay} day(s) {span % GameDate.HoursPerDay} hour(s)";
        return words + (hour < now ? " before the save" : " after the save");
    }

    /// <summary>A date in words, as the developer console writes it: "12 March 1412, 14:00".</summary>
    public static string Words(GameDate date) =>
        $"{date.Day} {CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(GameDate.Mod12(date.Month) + 1)} {date.Year}, {date.Hour:00}:00";
}
