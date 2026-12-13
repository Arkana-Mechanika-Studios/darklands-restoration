using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Economy;

namespace Darklands.Simulation.Mods;

/// <summary>Where a page or an option leads: another page of the card, a card number, the overridden game card, or the card before.</summary>
public abstract record CardTarget
{
    /// <summary>Another page of the same card.</summary>
    public sealed record Page(string Id) : CardTarget;

    /// <summary>A card (the game's or a mod's) by number; CardDispatcher.OverlandMap (12) is the map.</summary>
    public sealed record Card(int Number) : CardTarget;

    /// <summary>The game's own card this card overrides, run as if the mod were not there.</summary>
    public sealed record Original : CardTarget;

    /// <summary>The card shown before this one.</summary>
    public sealed record Previous : CardTarget;
}

/// <summary>
/// What a page or an option changes: money (pfennigs; negative pays) and hours passing, then its item and saint actions in order
/// (<see cref="Actions"/>); and a sound it plays.
/// </summary>
/// <remarks>
/// A <c>do</c> object gives the money, the hours and at most one item or saint action, done in that order; a <c>do</c> list gives
/// everything as <see cref="Actions"/>, done in the list's order (docs/MODS.md "do").
/// </remarks>
public sealed record CardEffects(int Pfennigs = 0, int Hours = 0)
{
    public static readonly CardEffects None = new();

    /// <summary>A sound file of the mod played when the page shows or the option is chosen (null: none). Only heard: it changes nothing.</summary>
    public string? Sound { get; init; }

    /// <summary>What is done after the money and the hours, in order (items, saints; and a do list's money and hours).</summary>
    public IReadOnlyList<CardAction> Actions { get; init; } = [];

    /// <summary>Whether it gives an item (an <c>ifNoRoom</c> needs one).</summary>
    public bool GivesItem => Actions.Any(a => a is CardAction.GiveItem);
}

/// <summary>
/// What an option or a page's <c>if</c> asks: money the party must have (pfennigs, 0: none) and tests that must all hold.
/// </summary>
public sealed record CardCondition(int Pfennigs, IReadOnlyList<CardTest> Tests)
{
    public static readonly CardCondition None = new(0, []);

    /// <summary>Asks nothing.</summary>
    public bool IsNone => Pfennigs <= 0 && Tests.Count == 0;

    /// <summary>The party has the money.</summary>
    public bool HasMoney(CardContext c) => Pfennigs <= 0 || c.State.Party.Purse.TotalPfennigs >= Pfennigs;

    /// <summary>Every test holds (each is asked, in order: a <c>has</c> names the item for <c>$ItemName</c>).</summary>
    public bool TestsHold(CardContext c) => Tests.Aggregate(true, (all, t) => t.Holds(c) && all);

    /// <summary>The money and every test.</summary>
    public bool Holds(CardContext c) => TestsHold(c) && HasMoney(c);
}

/// <summary>
/// An option line of a page: its text, the money the party must have to choose it, what it does and where it leads. An option whose
/// tests do not hold (<see cref="Condition"/>) is left out; one the party lacks the money for is shown but cannot be chosen.
/// </summary>
public sealed record DataOption(string Text, int RequiresPfennigs, CardEffects Effects, CardTarget Next)
{
    /// <summary>The option's whole <c>if</c>: its money (<see cref="RequiresPfennigs"/>) and its tests.</summary>
    public CardCondition Condition { get; init; } = new(RequiresPfennigs, []);

    /// <summary>Where it leads instead when an item it gives found no member with room (null: <see cref="Next"/> all the same).</summary>
    public CardTarget? IfNoRoom { get; init; }

    /// <summary>A skill or attribute test made when it is chosen (after its <c>do</c>): <see cref="Next"/> if it passes, else <see cref="Otherwise"/>.</summary>
    public SkillTest? Test { get; init; }

    /// <summary>Where a failed <see cref="Test"/> leads.</summary>
    public CardTarget? Otherwise { get; init; }
}

/// <summary>
/// A page of a data card: a branch (no text: by chance, or by the card shown before), a text the player reads, or a text with
/// option lines. <see cref="Block"/> is the page's text block in the card's message file (-1 for a page without text).
/// </summary>
/// <param name="Chance">A chance branch: <see cref="Next"/> with this chance in 100 (the game's generator), else <see cref="Otherwise"/>.</param>
/// <param name="PreviousCards">A branch on the card before: <see cref="Next"/> when it is one of these, else <see cref="Otherwise"/>.</param>
public sealed record DataPage(string Id, int Block, int? Chance, IReadOnlyList<DataOption> Options, CardEffects Effects, CardTarget? Next, CardTarget? Otherwise)
{
    public IReadOnlyList<int>? PreviousCards { get; init; }

    /// <summary>A branch on an <c>if</c> (items, saints, money): <see cref="Next"/> when it holds, else <see cref="Otherwise"/>.</summary>
    public CardCondition? If { get; init; }

    /// <summary>A text page's way on when an item it gives found no member with room (null: <see cref="Next"/> all the same).</summary>
    public CardTarget? IfNoRoom { get; init; }

    /// <summary>A test page: <see cref="Next"/> when the skill or attribute test passes, else <see cref="Otherwise"/>.</summary>
    public SkillTest? Test { get; init; }

    /// <summary>A battle page: the battle fought when the page is reached (release 1.3 V5); <see cref="Results"/> say where each result leads.</summary>
    public DataBattle? Battle { get; init; }

    /// <summary>Where a <see cref="Battle"/> page leads for each result.</summary>
    public BattleResults? Results { get; init; }
}

/// <summary>
/// A card a mod describes in its mod.json instead of code: a picture, pages of text with option lines, a few effects
/// (money, hours) and where each choice leads. It runs on the same card screen as the game's cards.
/// </summary>
/// <remarks>
/// New code (a mod card, no original). It uses the game's random generator for its chance pages, so a game with the mod
/// draws differently from Classic: it is a modded game (its saves get a companion file).
/// </remarks>
// orig: stands where a card function of the table R136+0xD090[] would, called by the dispatch loop of root 03A1:000A (CardDispatcher); no card of the game is one
public sealed class DataCard(int number, string name, string picture, IReadOnlyList<DataPage> pages, MessageFile texts, Card? original) : Card
{
    /// <summary>How many pages a card may go through in one run before it is taken as a loop (a page leading to itself by chance).</summary>
    public const int MaxSteps = 1000;

    public override int Number => number;

    /// <summary>The card's message-file name ("$Shrin00"): its texts are found by it.</summary>
    public string MessageName => name;

    /// <summary>The card's texts, one block per page with text.</summary>
    public MessageFile Texts => texts;

    public IReadOnlyList<DataPage> Pages => pages;

    /// <summary>The card this one overrides: the card under it (D5: an earlier mod's it lays over, else the game's; null for a new card).</summary>
    public Card? OriginalCard => original;

    public override int Run(CardContext c)
    {
        var shown = false;
        var fought = false;
        var page = pages[0];
        // DIVERGENCE: no original: a mod's card (docs/MODS.md, CardRegistry); the game's table holds none, Classic never runs one.
        for (var step = 0; step < MaxSteps; step++)
        {
            CardTarget next;
            if (page.PreviousCards is { } before)
            {
                next = before.Contains(c.State.PreviousCard) ? page.Next! : page.Otherwise!;
            }
            else if (page.If is { } condition)
            {
                next = condition.Holds(c) ? page.Next! : page.Otherwise!;
            }
            else if (page.Test is { } test)
            {
                next = test.Run(c) ? page.Next! : page.Otherwise!;
            }
            else if (page.Battle is { } battle)
            {
                // the battle is fought inside the card, as the game's road ambushes fight theirs; the card goes on at its result's page
                fought = true;
                next = page.Results!.For(battle.Fight(c));
            }
            else if (page.Chance is { } chance)
            {
                next = c.Random(100) < chance ? page.Next! : page.Otherwise!;
            }
            else
            {
                if (!shown && page.Block >= 0)
                {
                    c.Screen.Show(name, picture);
                    shown = true;
                }
                PlaySound(c, page.Effects);
                if (page.Options.Count > 0)
                {
                    // an option whose tests fail is left out; one the party lacks the money for is shown, greyed (as before 1.3)
                    var states = page.Options
                        .Select(o => !o.Condition.TestsHold(c) ? OptionState.Hidden : o.Condition.HasMoney(c) ? OptionState.Enabled : OptionState.Shown)
                        .ToList();
                    // Shift over a line with a test shows its chance, for the member who would be tested, as on the game's cards
                    Func<int, OptionHint>? hint = page.Options.Any(o => o.Test is not null) ? i => Hint(c, page, i) : null;
                    var chosen = page.Options[Math.Clamp(c.Screen.Choose(page.Block, states, hint), 0, page.Options.Count - 1)];
                    PlaySound(c, chosen.Effects);
                    var given = Apply(c, page.Effects);
                    given &= Apply(c, chosen.Effects);
                    next = !given && (chosen.IfNoRoom ?? page.IfNoRoom) is { } noRoom ? noRoom
                        : chosen.Test is { } optionTest && !optionTest.Run(c) ? chosen.Otherwise! : chosen.Next;
                }
                else
                {
                    if (page.Block >= 0)
                    {
                        c.Screen.Text(page.Block);
                    }
                    next = !Apply(c, page.Effects) && page.IfNoRoom is { } noRoom ? noRoom : page.Next!;
                }
            }
            if (next is not CardTarget.Page && fought)
            {
                BringBackTheAway(c);
            }
            switch (next)
            {
                case CardTarget.Page p:
                    page = pages.First(x => x.Id == p.Id);
                    continue;
                case CardTarget.Card card:
                    return card.Number;
                case CardTarget.Original:
                    return original is null ? c.State.PreviousCard : original.Run(c);
                default:
                    return c.State.PreviousCard;
            }
        }
        // DIVERGENCE: no original: a mod card whose pages lead round in a circle (chance pages only) is ended here.
        c.Screen.Tell(GameText.Of(GameTextIds.ModCardGoesRound, ("name", name)));
        return c.State.PreviousCard;
    }

    /// <summary>
    /// The safety net after a card's battle (the user's choice, 2026-12-12, V5 Q4): members who left the field through an exit and
    /// whom the card neither called back (<c>rejoin</c>) nor let go (<c>dropAway</c>) come back as the card ends, so an oversight of
    /// the mod never loses one. The Workshop's check notes a battle card that leaves it to this.
    /// </summary>
    // DIVERGENCE: no original: a mod card's battle (docs/MODS.md "Battles"); the game's cards always call one of the two themselves.
    private static void BringBackTheAway(CardContext c)
    {
        if (c.State.Party.Slots.Any(m => m.Status == Core.Characters.CharacterStatus.Away))
        {
            c.RejoinAway();
        }
    }

    /// <summary>The Shift hint of option <paramref name="index"/>: its test's chance, or the game's "success assured" for a line without one.</summary>
    private static OptionHint Hint(CardContext c, DataPage page, int index) =>
        index >= 0 && index < page.Options.Count && page.Options[index].Test is { } test ? test.Hint(c) : OptionHint.Say(CardTexts.SuccessAssured);

    /// <summary>The mod's sound of a page or an option, if it names one (a host without sound, or without the file, plays nothing).</summary>
    // DIVERGENCE: no original: a mod's own sound (docs/MODS.md "sound"); nothing of the game's state changes and no random number is drawn.
    private static void PlaySound(CardContext c, CardEffects effects)
    {
        if (effects.Sound is { } sound)
        {
            c.PlayFileSound(sound);
        }
    }

    /// <summary>
    /// Does what a page or an option does: the money, the hours, then its actions in order. False when an item it gives found no
    /// member with room (every other action is still done).
    /// </summary>
    private static bool Apply(CardContext c, CardEffects effects)
    {
        new CardAction.Money(effects.Pfennigs).Apply(c);
        new CardAction.Hours(effects.Hours).Apply(c);
        var all = true;
        foreach (var action in effects.Actions)
        {
            all &= action.Apply(c);
        }
        return all;
    }
}
