using Darklands.Cards;
using Darklands.Core;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A named way in (release 1.3 V8, docs/MODS.md "Attachments"): a game card whose menu a mod may add a line to, by day and (where the
/// game has one) by night. The engine keeps the table; no game card's file names it.
/// </summary>
/// <param name="Name">The name an attachment's <c>"at"</c> gives.</param>
/// <param name="DayCard">The game's card for the place by day.</param>
/// <param name="NightCard">Its card by night, or null (a village square has one card).</param>
// Not in the original: the 1.3 mods' ways in. Each was checked to draw its own option lines from its text block (CardMenu.Run with
//   DrawsOptions), so a line added after them is laid out by the screen like the card's own; the table grows one way in at a time.
public sealed record WayIn(string Name, int DayCard, int? NightCard)
{
    /// <summary>The ways in, in the order the documents list them.</summary>
    public static IReadOnlyList<WayIn> All { get; } =
    [
        new("cityGate", 0x02, 0x03),
        new("citySquare", 0x12, 0x19),
        new("mainStreet", 0x06, 0x08),
        new("inn", 0x1D, 0x1E),
        new("church", 0x34, 0x35),
        new("villageSquare", 0x85, null),
    ];

    /// <summary>The way in called <paramref name="name"/>, or null.</summary>
    public static WayIn? Named(string name) => All.FirstOrDefault(w => w.Name == name);

    /// <summary>Its cards for a time: the day card, the night card, or both.</summary>
    public IEnumerable<int> Cards(AttachmentTime when)
    {
        if (when != AttachmentTime.Night)
        {
            yield return DayCard;
        }
        if (when != AttachmentTime.Day && NightCard is { } night)
        {
            yield return night;
        }
    }
}

/// <summary>Which of a way in's cards an attachment's line is on: the day card, the night card, or both.</summary>
public enum AttachmentTime
{
    Any,
    Day,
    Night,
}

/// <summary>
/// One attachment of a mod's <c>mod.json</c>: a line on a way in's menu that leads to one of the mod's own cards.
/// </summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="At">The way in.</param>
/// <param name="When">Which of its cards.</param>
/// <param name="Card">The mod's card the line leads to.</param>
/// <param name="Text">The line's words (printable ASCII; $Names filled in when drawn).</param>
/// <param name="Key">The line's text key; its hint's is the key with <c>-hint</c>.</param>
/// <param name="If">What must hold for the line to be shown (no random draw), or null: always.</param>
/// <param name="Hint">What Shift over the line says, or null: "Success is assured."</param>
// Not in the original: the 1.3 mods' ways in (V7+V8 Q10 to Q13).
public sealed record AttachmentEntry(string Mod, WayIn At, AttachmentTime When, int Card, byte[] Text, string Key, CardCondition? If, string? Hint)
{
    /// <summary>The most lines the mods add to one card's menu (V7+V8 Q11); a later one is left out, and the load says so.</summary>
    public const int MostPerCard = 3;

    /// <summary>The longest line or hint, in characters.</summary>
    public const int MaxText = 120;

    /// <summary>The line as the menu draws and answers it.</summary>
    public AttachedLine Line() =>
        new(Text, Key, Card, Hint is null ? OptionHint.Say(CardTexts.SuccessAssured) : OptionHint.Say(GameText.Of(Key + "-hint", ("text", Hint))));
}

/// <summary>
/// The played mods' attachments, asked by each game card's menu (<see cref="CardContext.Attachments"/>): the lines on the card's
/// menu whose <c>if</c> holds now, in load order. The engine keeps at most <see cref="AttachmentEntry.MostPerCard"/> per card
/// (<see cref="Kept"/>); with none for a card the menu is the original's.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' ways in. The menu draws no random number for them: an <c>if</c> reads state only.</remarks>
public sealed class ModAttachments(IReadOnlyList<AttachmentEntry> entries, CardContext context)
{
    private readonly Dictionary<int, List<AttachmentEntry>> _byCard = Kept(entries, out _);

    /// <summary>
    /// The entries kept per card: the first <see cref="AttachmentEntry.MostPerCard"/> in load order; the later ones are in
    /// <paramref name="dropped"/> (each with the card it was left out of), for the load's log and the mod check.
    /// </summary>
    public static Dictionary<int, List<AttachmentEntry>> Kept(IReadOnlyList<AttachmentEntry> entries, out List<(AttachmentEntry Entry, int Card)> dropped)
    {
        var byCard = new Dictionary<int, List<AttachmentEntry>>();
        dropped = [];
        foreach (var entry in entries)
        {
            foreach (var card in entry.At.Cards(entry.When))
            {
                if (!byCard.TryGetValue(card, out var lines))
                {
                    byCard[card] = lines = [];
                }
                if (lines.Count < AttachmentEntry.MostPerCard)
                {
                    lines.Add(entry);
                }
                else
                {
                    dropped.Add((entry, card));
                }
            }
        }
        return byCard;
    }

    /// <summary>The lines on game card <paramref name="card"/>'s menu now (their <c>if</c> holding), or null for none.</summary>
    public IReadOnlyList<AttachedLine>? At(int card)
    {
        if (!_byCard.TryGetValue(card, out var lines))
        {
            return null;
        }
        var shown = lines.Where(e => e.If is null || e.If.Holds(context)).Select(e => e.Line()).ToList();
        return shown.Count > 0 ? shown : null;
    }
}
