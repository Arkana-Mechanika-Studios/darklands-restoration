using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Core.Events;

namespace Darklands.Cards;

/// <summary>
/// The fee a card's text tells for a teacher it has just hired out: the original puts a figure made apart from the event
/// (80..150 pfennigs for the guild journeymen, the armorers' 0..119, the monastery's and the guard's own scales) in
/// <c>$Money1</c> while the camp charges the event's value (50 or 25). Fixed (<c>FixTeacherFeeTold</c>, B-8830f5): the text tells
/// what the camp charges.
/// </summary>
// Not in the original: F-1 set 3b (the user's choice, 2026-11-28).
internal static class TeacherFee
{
    /// <summary>
    /// The figure for <c>$Money1</c>: <paramref name="drawn"/> (the original's) unless fixed, then the dearest fee the camp charges for the
    /// teachers of <paramref name="skills"/> here (the teacher a lesson finds is the lowest slot of the skill, as the camp's own search),
    /// "nobody pays more". The cards' random draws are made as before; only the figure shown changes.
    /// </summary>
    public static Money Told(CardContext c, Money drawn, params int[] skills) =>
        c.State.Behaviour.FixTeacherFeeTold ? Charged(c, skills) ?? drawn : drawn;

    /// <summary>
    /// Fixed (<c>FixTeacherFeeTold</c>): a page of our own that names each tutor's own fee, built from the teacher events the card has just
    /// made: the heading "Each tutor asks his own fee:", then one line per tutor ("Religion, 4 groschen and 2 pfennigs a day"), the skill
    /// from the game's skill-name table and the fee in the money words <c>$Money1</c> is written in (a translation pack's when it has them),
    /// so a mod's fees show right. Null when the flag is off or no teacher of <paramref name="skills"/> is here. The original has no such page.
    /// </summary>
    // Not in the original: F-1 set 3b, Q2d (the user's choices, 2026-11-28: its own page, one line per tutor).
    public static OwnPage? Each(CardContext c, params int[] skills)
    {
        if (!c.State.Behaviour.FixTeacherFeeTold)
        {
            return null;
        }
        var items = new List<GameText>();
        foreach (var skill in skills)
        {
            if (Charged(c, skill) is { } fee)
            {
                items.Add(GameText.Of(GameTextIds.TutorFee, ("skill", c.Word(OriginalWords.SkillNames, skill)), ("fee", c.PackMoney?.Invoke(fee) ?? fee.ToString())));
            }
        }
        return items.Count == 0
            ? null
            : new OwnPage(GameText.Of(GameTextIds.TutorFees), items);
    }

    /// <summary>The dearest fee the camp charges for the teachers of <paramref name="skills"/> here (null: there is none).</summary>
    public static Money? Charged(CardContext c, params int[] skills)
    {
        var fee = -1;
        foreach (var skill in skills)
        {
            var slot = c.Events.Find(EventKinds.Teacher, skill, c.Here, -1, -1, -1);
            if (slot >= 0)
            {
                fee = Math.Max(fee, c.Events[slot]!.Value);
            }
        }
        return fee >= 0 ? Money.From(0, 0, fee) : null;
    }
}
