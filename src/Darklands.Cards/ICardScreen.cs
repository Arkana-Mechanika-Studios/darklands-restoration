using Darklands.Core;

namespace Darklands.Cards;

/// <summary>How an option line of a card text is offered.</summary>
public enum OptionState : byte
{
    /// <summary>The line is left out.</summary>
    Hidden = 0,

    /// <summary>The line can be chosen.</summary>
    Enabled = 1,

    /// <summary>The line is shown but cannot be chosen.</summary>
    Shown = 2,
}

/// <summary>The pop-up box of an option line: none, the card's items or its saints (the line's marker 0x10 / 0x16).</summary>
public enum PopupBox
{
    None = 0,
    Items = 1,
    Saints = 2,
}

/// <summary>Where a card text is drawn.</summary>
public enum TextFrame
{
    /// <summary>Over the card picture, inside the card frame.</summary>
    OnPicture = 0,

    /// <summary>On a blank page, with a dark text colour.</summary>
    BlankPage = 1,
}

/// <summary>A page of the rewrite's own words (<see cref="ICardScreen.TextPage"/>): a heading, then lines, each shown on its own.</summary>
// Not in the original: F-1 set 3b, Q2d.
public sealed record OwnPage(GameText Heading, IReadOnlyList<GameText> Lines);

/// <summary>
/// What an option shows while Shift is held over it: a chance of success (0..100), or a
/// text (Chance = -1; −2 is the original's error answer), for one member (0..4) or the whole party (-2).
/// </summary>
public readonly record struct OptionHint(int Chance, GameText Text, int Member)
{
    public const int WholeParty = -2;

    /// <summary>A hint with the text <paramref name="id"/> (none for "").</summary>
    public OptionHint(int chance, string id, int member)
        : this(chance, GameText.Of(id), member)
    {
    }

    /// <summary>A hint that says <paramref name="text"/>.</summary>
    public static OptionHint Say(GameText text, int member = WholeParty) => new(-1, text, member);

    /// <summary>A hint that says the text <paramref name="id"/> (<c>exe:DS:4F48</c>).</summary>
    public static OptionHint Say(string id, int member = WholeParty) => new(-1, GameText.Of(id), member);

    public static OptionHint ChanceOf(int percent, int member) => new(percent, GameText.None, member);

    /// <summary>
    /// The handler leaves its chance word (r.a) unset: the screen's Shift hint takes the word card-mouse-handler's path left there
    /// (<see cref="Chance"/> is what other callers get).
    /// </summary>
    public bool ChanceUnset { get; init; }

    /// <summary>A handler result whose chance word is unset (r.a never written), for <paramref name="member"/>; <paramref name="otherwise"/> outside a Shift hint.</summary>
    public static OptionHint UnsetChance(int otherwise, int member) => new(otherwise, GameText.None, member) { ChanceUnset = true };

    /// <summary>A hint function that only says something, for the member given now (the handler's <c>r.a = -1</c>).</summary>
    public static Func<OptionHint> Saying(string id, int member = WholeParty)
    {
        var hint = Say(id, member);
        return () => hint;
    }

    /// <summary>
    /// What the Shift hint shows at <paramref name="difficulty"/>: nothing at Expert; for a chance, "The chance of success is " and the
    /// percent (Basic) or the quality word; "ERROR!!!" for −2; otherwise the handler's text. A pure query: it reads only this value.
    /// </summary>
    // orig: R043+0x27E6 (150B:1D56): nothing at Expert (difficulty-setting == 2); pct >= 0: DS:5284 + N% (Basic) or grade-words[pct / 20] (DS:4FCE; "hopeless" DS:52A0
    //   for 0); pct == -2: "ERROR!!!" (DS:52A9); otherwise the message the option's function put in text-bank-buffer
    // C: pct is clamped to 0..100 first (limit-to-range), so "excellent" (index 5) is the highest word an option can show (grade-words has "superb" at 6).
    public GameText Describe(Difficulty difficulty)
    {
        if (difficulty == Difficulty.Expert)
        {
            return GameText.None;
        }
        if (Chance >= 0)
        {
            return GameText.Of(GameTextIds.HintChance, ("chance", Math.Clamp(Chance, 0, 100)), ("basic", difficulty == Difficulty.Basic ? 1 : 0));
        }
        return Chance == -2 ? GameText.Of(GameTextIds.HintError) : Text;
    }
}

/// <summary>The card display, as card scripts use it. Every call that waits returns once the player has acted.</summary>
public interface ICardScreen
{
    /// <summary>Shows a card: its picture, the party panel, and loads its texts.</summary>
    void Show(string cardName, string picture);

    /// <summary>Changes the picture behind the current card's texts.</summary>
    void ShowPicture(string picture);

    /// <summary>Shows a card with the picture the last <see cref="Show"/> drew (image-buffer left as it was): its texts are loaded.</summary>
    // orig: card-run(card-title, image-buffer) R043+0x0A9A with a image-buffer the card did not fill (R113+0x0656: no case of the picture switch matched)
    // C: a screen that keeps no picture (the scripted test screens) shows the card without one.
    void ShowWithTheLastPicture(string cardName) => Show(cardName, "");

    /// <summary>
    /// Names the card and its picture (null: the picture buffer as the last card left it) without showing it: the screen keeps the
    /// last card's picture and the texts stay the last card's, until the card shows a picture of its own (<see cref="ShowPicture"/>),
    /// the card is drawn again after a full screen, or a battle ends (<see cref="ReloadAfterBattle"/>): those load the named card's texts.
    /// </summary>
    // C: strcpy(card-title, ..) and _fstrcpy(image-buffer, ..) with no card-run: R067+0x1ECE (1A24:000E, "$Sneak00") and R072+0x1494
    //   (1981:0004, "$CityE00"), the only two card functions that name a card without loading it
    // C: a screen that keeps no texts of its own (the scripted test screens) shows the card, as before.
    void NameTheCard(string cardName, string? picture)
    {
        if (picture is null)
        {
            ShowWithTheLastPicture(cardName);
        }
        else
        {
            Show(cardName, picture);
        }
    }

    /// <summary>The card loaded again from its name and picture buffers at the end of a battle: its texts are the named card's.</summary>
    // orig: card-run(card-title, image-buffer) R043+0x0A9A
    // C: the last call of battle-driver R029+0x2278 (CardContext.RunBattle).
    // C: a screen that keeps no texts of its own does nothing.
    void ReloadAfterBattle()
    {
    }

    /// <summary>The card's picture and the party column drawn again after a full screen (the texts stay to be shown again).</summary>
    // orig: thunk 09C0:1EA5 = R043+0x0A9A (150B:000A) with the card's name and picture, as R029+0x2246 calls it after the inn's roster
    // C: a screen that keeps no picture (the scripted test screens) does nothing.
    void Reload()
    {
    }

    /// <summary>Shows a text block and waits for the player to continue.</summary>
    void Text(int block, TextFrame frame = TextFrame.OnPicture);

    /// <summary>
    /// Shows a text block as an option list with no menu after it: drawn, waited for like a text, then the picture fades as it does
    /// before a choice.
    /// </summary>
    // orig: card-option-lines R043+0x0F2A alone (key-buffer-clear, then R043+0x0F54 in mode 1: the block drawn, press-to-continue
    //   R043+0x32B6 at R043+0x10D0, then the fade R043+0x3838 and the grey remap); card-choice-menu is not called
    // C: a screen that does not fade (the scripted test screens) shows it as a text.
    void OptionLines(int block) => Text(block);

    /// <summary>Shows a text block with option lines and returns the option chosen.</summary>
    int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null);

    /// <summary>
    /// Shows a text block with option lines and returns the option chosen. An item or saint line opens
    /// its pop-up box (the card's <see cref="CardContext.CardItems"/> or <see cref="CardContext.CardSaints"/>
    /// for each member); a choice made there sets <see cref="CardContext.MenuMember"/>,
    /// <see cref="CardContext.MenuSlot"/> and <see cref="CardContext.MenuPopup"/> and returns the line.
    /// <paramref name="popupHint"/> is the hint of a choice in line k's box, asked with the member and slot set.
    /// </summary>
    // orig: card-option-lines R043+0x0F2A (150B:049A) draft (function matched) + card-choice-menu R043+0x1BD2 (150B:1142) draft (bytes match) with card-mouse-handler R043+0x21D4 (150B:1744) draft (bytes match): the pop-up's handler table is item-handler-table / saint-handler-table (DS:EC00 / DS:ECF6), copied into the menu's own with the box layout
    // C: a screen without pop-up boxes (the scripted test screens) chooses as the three-argument Choose does.
    int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint) =>
        Choose(block, options, hint);

    /// <summary>
    /// <see cref="Choose(int, IReadOnlyList{OptionState}, Func{int, OptionHint}?, Func{int, OptionHint}?)"/> with a step the card
    /// takes between card-option-lines (the text drawn, waited out and the lines faded in) and card-choice-menu (the choice).
    /// </summary>
    // orig: R061+0x2278 (1A5F:0008) `card-option-lines(1); pass-hours(1);` before `card-choice-menu(...)`: the hour passes after the text block was shown and continued, not before it
    // C: a screen that does not separate the two (the scripted test screens) takes the step first.
    int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint, Action? afterOptions)
    {
        afterOptions?.Invoke();
        return Choose(block, options, hint, popupHint);
    }

    /// <summary>
    /// Runs the menu without drawing a text: on the option lines of the last text the screen laid out
    /// (any card's, a result text's too), each choosable when its line's state here is enabled. For a
    /// card whose loop calls card-choice-menu without card-option-lines.
    /// </summary>
    // orig: card-choice-menu R043+0x1BD2 on the hotspot list DS:E96E (count, y[], height[], option index[], type[]) that the last
    // text-paint-wrapped left; card-option-enabled[k] sets only the enabled byte of the line whose option index is k
    // C: a screen without a text layout of its own (the scripted test screens) offers block 0.
    int ChooseOnLastLayout(IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint) =>
        Choose(0, options, hint, popupHint);

    /// <summary>Shows a short message beside a member's portrait (or the whole panel) and waits.</summary>
    void Tell(GameText message, int member = OptionHint.WholeParty);

    /// <summary>
    /// A page of the rewrite's own words in the card's text window, after the text block before it: drawn where that block was (its
    /// x, y and width), its heading, a blank line, then each line on its own, and waited for as a text is (the original has no such
    /// page; a screen without one tells each).
    /// </summary>
    // Not in the original: F-1 set 3b (the monastery's tutors' fees in Fixed, Q2d: a page of its own after the monk's reply, one line per tutor).
    void TextPage(OwnPage page)
    {
        Tell(page.Heading);
        foreach (var line in page.Lines)
        {
            Tell(line);
        }
    }

    /// <summary>A framed message for <paramref name="ticks"/> timer ticks, no key waited for (root 0000:24BC); a screen without one tells it.</summary>
    void ShowMessage(GameText text, int ticks) => Tell(text);

    /// <summary>
    /// A rule's message (<see cref="IGameMessages"/>), shown at once in the screen's words: a notice with <see cref="ShowMessage"/>, a
    /// member's report with <see cref="Tell"/>.
    /// </summary>
    void Post(GameMessage message);

    /// <summary>Shows the hourglass while time passes.</summary>
    void PassTime(int hours);
}
