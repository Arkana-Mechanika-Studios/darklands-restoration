using Darklands.Cards;
using Darklands.Core;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' lines on the game's menus (release 1.3 V8, docs/MODS.md "Attachments"): read from mod.json with their problems and
/// warnings, at most 3 per card, and on each of the six ways in: with no line applying the card runs as without a mod (the same
/// texts, menus, ways on and random draws); a line that applies is offered to the screen and leaves the rest as it was; choosing it
/// moves on to the mod's card and draws nothing.
/// </summary>
public sealed class ModAttachmentTests
{
    /// <summary>A card screen that answers texts, takes the card's lines in turn (as ScriptedScreen with no preference), and records the mods' lines it was given.</summary>
    private sealed class AttachScreen(bool chooseTheModsLine) : ICardScreen
    {
        private int _menus;

        public CardContext? Context { get; set; }

        public List<string> Log { get; } = [];

        /// <summary>How many mods' lines each menu was given.</summary>
        public List<int> Offered { get; } = [];

        public void Show(string cardName, string picture) => Log.Add($"show {cardName} {picture}");

        public void ShowPicture(string picture) => Log.Add($"picture {picture}");

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Log.Add($"text {block}");

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            if (++_menus > 50)
            {
                throw new InvalidOperationException("The card keeps asking: it never moves on.");
            }
            Log.Add($"menu {block} {string.Concat(options.Select(o => (int)o))}");
            var added = Context!.AttachedLines;
            Offered.Add(added?.Count ?? 0);
            if (chooseTheModsLine && added is { Count: > 0 })
            {
                // as the card screen does: the mods' lines numbered after the card's own (here past every line of the card)
                Context.AttachedFrom = CardMenu.MaxLines - added.Count;
                Assert.Equal(OptionHint.Say(CardTexts.SuccessAssured), hint!(Context.AttachedFrom));
                return Context.AttachedFrom;
            }
            var enabled = Enumerable.Range(0, options.Count).Where(i => options[i] == OptionState.Enabled).ToList();
            return enabled[(_menus - 1) % enabled.Count];
        }

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) => Log.Add($"tell {TestMessages.Words(message)}");

        public void PassTime(int hours) => Log.Add($"time {hours}");
    }

    // a mod with a card 366 and one line on the way in, shown while "if" holds
    private static IReadOnlyList<AttachmentEntry> Lines(string at, string condition) =>
        ModFolder.Parse("x", "m", $$"""
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [ { "at": "{{at}}", "card": 366, "text": "...visit the shrine.", "if": "{{condition}}" } ] }
            """).Attachments;

    // runs one way in's card on a seeded game in Thorn; the lines given (none: no mod). The card's log, where it went and the next draw.
    private static (List<string> Log, int Next, int NextDraw, List<int> Offered) Run(int card, IReadOnlyList<AttachmentEntry>? lines, bool chooseTheModsLine = false)
    {
        var state = CardHarness.NewGame(7, location: 3);
        var d = state.Date;
        state.Date = new Darklands.Core.Time.GameDate((short)(card is 0x03 or 0x19 or 0x08 or 0x1E or 0x35 ? 23 : 12), d.Day, d.Month, d.Year);
        var screen = new AttachScreen(chooseTheModsLine);
        var context = new CardContext(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };
        screen.Context = context;
        if (lines is not null)
        {
            context.Attachments = new ModAttachments(lines, context).At;
        }
        state.CurrentCard = card;
        var next = new CardRegistry().Find(card)!.Run(context);
        return (screen.Log, next, state.Random.Below(1000), screen.Offered);
    }

    public static TheoryData<string, int> WaysIn()
    {
        var data = new TheoryData<string, int>();
        foreach (var way in WayIn.All)
        {
            foreach (var card in way.Cards(AttachmentTime.Any))
            {
                data.Add(way.Name, card);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(WaysIn))]
    public void EachWayInRunsAsWithoutAModUnlessItsLineIsChosen(string at, int card)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var plain = Run(card, null);
        Assert.All(plain.Offered, n => Assert.Equal(0, n));

        // a mod's line whose "if" does not hold: nothing offered, the card as without a mod
        var notShown = Run(card, Lines(at, "fame < 0"));
        Assert.Equal(plain.Log, notShown.Log);
        Assert.Equal((plain.Next, plain.NextDraw), (notShown.Next, notShown.NextDraw));
        Assert.All(notShown.Offered, n => Assert.Equal(0, n));

        // the line shown but the card's own lines taken: offered at each menu, and nothing else changes
        var shown = Run(card, Lines(at, "fame >= 0"));
        Assert.Equal(plain.Log, shown.Log);
        Assert.Equal((plain.Next, plain.NextDraw), (shown.Next, shown.NextDraw));
        Assert.All(shown.Offered, n => Assert.Equal(1, n));

        // the line chosen at the first menu: on to the mod's card, nothing drawn after the menu (no hint rated, no time passed)
        var chosen = Run(card, Lines(at, "fame >= 0"), chooseTheModsLine: true);
        Assert.Equal(366, chosen.Next);
        Assert.StartsWith("menu ", chosen.Log[^1], StringComparison.Ordinal);
        Assert.Equal(plain.Log[..chosen.Log.Count], chosen.Log);
    }

    [Fact]
    public void TheModsAttachmentsAreReadWithTheirProblemsAndWarnings()
    {
        var mod = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": "previous" } ] },
                         { "number": 367, "savesAs": 12, "pages": [ { "text": "b", "next": "previous" } ] } ],
              "attachments": [
                { "at": "cityGate", "when": "day", "card": 366, "text": "...visit the shrine.", "if": "fame >= 0", "hint": "No danger." },
                { "at": "inn", "card": 367, "text": "...ask about the shrine." },
                { "at": "cityGate", "card": 366, "text": "...go to the old pilgrim." } ] }
            """);
        Assert.Empty(mod.Problems);
        Assert.Equal(3, mod.Attachments.Count);
        var gate = mod.Attachments[0];
        Assert.Equal(("cityGate", AttachmentTime.Day, 366, "...visit the shrine.", "No danger."),
            (gate.At.Name, gate.When, gate.Card, System.Text.Encoding.ASCII.GetString(gate.Text), gate.Hint));
        Assert.NotNull(gate.If);
        Assert.Equal("mod:m/attach-cityGate-366", gate.Key);
        Assert.Equal("mod:m/attach-cityGate-366-2", mod.Attachments[2].Key);
        Assert.Equal([0x02], gate.At.Cards(gate.When));
        Assert.Equal([0x1D, 0x1E], mod.Attachments[1].At.Cards(mod.Attachments[1].When));
        // the hint is the mod's own words, by its key
        Assert.Equal(OptionHint.Say(GameText.Of("mod:m/attach-cityGate-366-hint", ("text", "No danger."))), gate.Line().Hint);
        // card 367 saves as the map: loaded without the mod, a game saved there wakes away from the inn
        Assert.Contains(mod.Warnings, w => w.Contains("attachment #2: card 367 saves as card 12", StringComparison.Ordinal)
            && w.Contains("\"savesAs\": 29", StringComparison.Ordinal));
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("attachment #1", StringComparison.Ordinal));

        foreach (var (entry, problem) in new[]
        {
            ("""{ "at": "harbour", "card": 366, "text": "a" }""", "needs an \"at\": one of cityGate, citySquare, mainStreet, inn, church, villageSquare"),
            ("""{ "at": "villageSquare", "when": "night", "card": 366, "text": "a" }""", "the villageSquare has one card"),
            ("""{ "at": "inn", "when": "dusk", "card": 366, "text": "a" }""", "\"when\" is \"day\" (card 29), \"night\" (card 30) or \"any\""),
            ("""{ "at": "inn", "card": 2, "text": "a" }""", "needs a \"card\": the number of one of the mod's own new cards"),
            ("""{ "at": "inn", "card": 366 }""", "needs a \"text\""),
            ("""{ "at": "inn", "card": 366, "text": "zwölf" }""", "\"text\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "two\nlines" }""", "\"text\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "a", "hint": "" }""", "\"hint\" is one line of printable ASCII"),
            ("""{ "at": "inn", "card": 366, "text": "a", "chance": 5 }""", "not \"chance\""),
        })
        {
            var bad = ModFolder.Parse("x", "m", $$"""{ "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "a", "next": 2 } ] } ], "attachments": [ {{entry}} ] }""");
            Assert.Contains(bad.Problems, p => p.Contains(problem, StringComparison.Ordinal));
        }
    }

    [Fact]
    public void ACardsMenuHoldsThreeModsLinesAndTheFourthIsNamed()
    {
        var mod = ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 6, "pages": [ { "text": "a", "next": "previous" } ] } ],
              "attachments": [
                { "at": "mainStreet", "card": 366, "text": "one" }, { "at": "mainStreet", "when": "night", "card": 366, "text": "two" },
                { "at": "mainStreet", "when": "night", "card": 366, "text": "three" }, { "at": "mainStreet", "card": 366, "text": "four" } ] }
            """);
        Assert.Empty(mod.Problems);
        // by day: one and four (two lines); by night: one, two, three, and four left out
        var kept = ModAttachments.Kept(mod.Attachments, out var dropped);
        Assert.Equal(["one", "four"], kept[0x06].Select(e => System.Text.Encoding.ASCII.GetString(e.Text)));
        Assert.Equal(["one", "two", "three"], kept[0x08].Select(e => System.Text.Encoding.ASCII.GetString(e.Text)));
        var (left, card) = Assert.Single(dropped);
        Assert.Equal(("four", 0x08), (System.Text.Encoding.ASCII.GetString(left.Text), card));
        Assert.Contains(mod.Warnings, w => w == "m: its line on the mainStreet (card 8) to card 366 is left out: a card's menu holds at most 3 mods' lines");
    }
}
