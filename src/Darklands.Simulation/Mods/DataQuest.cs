using Darklands.Cards;
using Darklands.Core;

namespace Darklands.Simulation.Mods;

/// <summary>One journal entry a quest declares: its name (what cards and the saved game use) and its text, in the mod's words.</summary>
public sealed record QuestEntry(string Name, string Text);

/// <summary>
/// A quest a mod declares in its <c>quests</c> (docs/MODS.md "Quests", release 1.3 V6): an id, a title and named journal entries.
/// Cards start it (with a deadline or none), move its journal on and end it as done or failed; expressions read where it stands
/// (<c>quest.pilgrimage.active</c>). What the quest needs to remember besides (which shrines were visited) is the mod's declared
/// <c>state</c>. Its progress (<see cref="ModQuest"/>) is kept beside the game, in the companion file, never in the .SAV or the game's
/// event log (the user's decision, Q16).
/// </summary>
/// <param name="Mod">The mod's id: each mod's quests are its own.</param>
/// <param name="Entries">The journal entries in the order written; the first is the one a quest starts at unless a card names another.</param>
public sealed record QuestDeclaration(string Mod, string Id, string Title, IReadOnlyList<QuestEntry> Entries)
{
    /// <summary>The longest quest id and entry name.</summary>
    public const int MaxNameLength = 32;

    /// <summary>The most quests one mod may declare.</summary>
    public const int MaxQuests = 32;

    /// <summary>The most journal entries one quest may declare.</summary>
    public const int MaxEntries = 32;

    /// <summary>The longest deadline: one year of the game, in hours.</summary>
    public const int MaxDeadlineHours = 365 * 24;

    /// <summary>
    /// Whether a name may be a quest's id: a letter, then letters and digits (as a state value's name), since expressions read it
    /// (<c>quest.pilgrimage.active</c>, where <c>-</c> would be a minus).
    /// </summary>
    public static bool IsId(string name) =>
        name.Length is > 0 and <= MaxNameLength && char.IsAsciiLetter(name[0]) && name.All(char.IsAsciiLetterOrDigit);

    /// <summary>
    /// Whether a name may be a journal entry's: a letter, then letters, digits, <c>-</c> and <c>_</c> (the characters a Fluent id may
    /// hold, so its text key can be translated).
    /// </summary>
    public static bool IsEntryName(string name) =>
        name.Length is > 0 and <= MaxNameLength && char.IsAsciiLetter(name[0]) && name.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');

    /// <summary>The entry of that name, or null.</summary>
    public QuestEntry? Entry(string name) => Entries.FirstOrDefault(e => e.Name == name);

    /// <summary>Its progress in this game, or null when it was never started (or was forgotten).</summary>
    public ModQuest? Progress(CardContext c) =>
        ModStates.All(c.State).TryGetValue(Mod, out var state) ? state.Quests.GetValueOrDefault(Id) : null;

    /// <summary>Where it stands now (an active quest past its deadline reads as expired).</summary>
    public QuestStatus Status(CardContext c) => Progress(c)?.StatusAt(Now(c)) ?? QuestStatus.NotStarted;

    /// <summary>
    /// The days left before its deadline, rounded up (half a day left is 1), while it is active with a deadline; else 0.
    /// </summary>
    public int DaysLeft(CardContext c)
    {
        var now = Now(c);
        return Progress(c) is { DeadlineHour: { } deadline } quest && quest.StatusAt(now) == QuestStatus.Active
            ? (deadline - now + Core.Time.GameDate.HoursPerDay - 1) / Core.Time.GameDate.HoursPerDay
            : 0;
    }

    /// <summary>The game's hour as an absolute number (<see cref="ModStates.HourNumber"/>).</summary>
    internal static int Now(CardContext c) => ModStates.HourNumber(c.State.Date);

    /// <summary>How the Workshop's Check names it: <c>pilgrimage ("A pilgrimage to three shrines", 5 entries)</c>.</summary>
    public override string ToString() => $"{Id} (\"{Title}\", {Entries.Count} journal entr{(Entries.Count == 1 ? "y" : "ies")})";
}

public abstract partial record CardAction
{
    /// <summary>
    /// <c>startQuest</c>: a quest of the mod begins now, at journal entry <paramref name="Entry"/>, with a deadline
    /// <paramref name="ExpiresHours"/> hours away (null: none). A quest is started once per game: one that is active or over is left
    /// as it is (the user's choice, V6 Q5); a mod that wants it again ends it with <c>forget</c> first.
    /// </summary>
    public sealed record StartQuest(QuestDeclaration Quest, int? ExpiresHours, string Entry) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Quest.Progress(c) is not null)
            {
                return true;
            }
            var now = QuestDeclaration.Now(c);
            var quest = new ModQuest { StartHour = now, DeadlineHour = ExpiresHours is { } hours ? now + hours : null };
            quest.Reach(Entry);
            ModStates.Of(c.State, Quest.Mod).Quests[Quest.Id] = quest;
            return true;
        }
    }

    /// <summary>
    /// <c>journal</c>: the quest's journal moves on to entry <paramref name="Entry"/>, while the quest is active or has expired (an
    /// expired quest may still say how it ended); a quest not started, done or failed is left as it is.
    /// </summary>
    public sealed record QuestJournal(QuestDeclaration Quest, string Entry) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Quest.Progress(c) is { } quest && quest.StatusAt(QuestDeclaration.Now(c)) is QuestStatus.Active or QuestStatus.Expired)
            {
                quest.Reach(Entry);
            }
            return true;
        }
    }

    /// <summary>
    /// <c>endQuest</c>: an active quest ends as <paramref name="Outcome"/> (done or failed), its journal at <paramref name="Entry"/>
    /// when one is named. A quest not started, already over or expired is left as it is. With <paramref name="Forget"/> the quest,
    /// whatever its status, goes back to not started (it may be started again), and nothing of it is kept.
    /// </summary>
    public sealed record EndQuest(QuestDeclaration Quest, QuestStatus Outcome, string? Entry, bool Forget) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Forget)
            {
                if (ModStates.All(c.State).TryGetValue(Quest.Mod, out var state))
                {
                    state.Quests.Remove(Quest.Id);
                }
                return true;
            }
            if (Quest.Progress(c) is { } quest && quest.StatusAt(QuestDeclaration.Now(c)) == QuestStatus.Active)
            {
                quest.Status = Outcome;
                if (Entry is not null)
                {
                    quest.Reach(Entry);
                }
            }
            return true;
        }
    }
}
