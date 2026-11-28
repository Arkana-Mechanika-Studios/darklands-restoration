using System.Reflection;
using Darklands.Cards.Scripts;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Cards.Tests;

/// <summary>
/// F-1 set 3b (the user's choices of 2026-11-28), the card rows: the guild masters' audience (the Bowyers' teacher's skill, the texts 9 and 10
/// that tell the skill, the ability and the fee) and the fee the teachers' texts tell. The original's behaviour with the flags off, the fixed
/// one with them on (skipped without the game files).
/// </summary>
public sealed class FixedCardsSet3bTests
{
    private const int Dresden = 38;

    /// <summary>A screen that picks the given options in turn (the last one again) and notes the texts shown.</summary>
    private sealed class PlayScreen(params int[] choices) : ICardScreen
    {
        private int _menus;

        public List<int> Texts { get; } = [];

        /// <summary>Called with each text's number when it is shown (the card's variables are read there: a card may change them afterwards).</summary>
        public Action<int>? OnText { get; set; }

        public void Show(string cardName, string picture) { }

        public void ShowPicture(string picture) { }

        public void Text(int block, TextFrame frame = TextFrame.OnPicture)
        {
            Texts.Add(block);
            Shown.Add(block.ToString(System.Globalization.CultureInfo.InvariantCulture));
            OnText?.Invoke(block);
        }

        /// <summary>What the card showed in order: a text block's number, or a page of our own words (ICardScreen.TextPage).</summary>
        public List<string> Shown { get; } = [];

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null) => choices[Math.Min(_menus++, choices.Length - 1)];

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) { }

        /// <summary>The pages of our own words (ICardScreen.TextPage), in the original's English: the heading, then each line.</summary>
        public List<string[]> Pages { get; } = [];

        public void TextPage(OwnPage page)
        {
            Pages.Add(Words(page));
            Shown.Add("page");
        }

        public void PassTime(int hours) { }
    }

    private static GameState Game(uint seed, Action<OriginalBehaviour> set, int location = Dresden)
    {
        var state = CardHarness.NewGame(seed, location);
        state.Data = CardHarness.World!;
        set(state.Behaviour);
        return state;
    }

    private static CardContext Context(GameState state, ICardScreen screen) => new(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };

    private static List<TimedEvent> Teachers(GameState state) =>
        [.. state.Events.All().Where(x => x.Event.Kind == EventKinds.Teacher).Select(x => x.Event)];

    /// <summary>The audience of a guild with the training line certain (the guild is the politics' sponsor and the side -1).</summary>
    private static (CardContext Context, PlayScreen Screen) Audience(GameState state, int guild)
    {
        state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.LocationFact, 0x17, guild, 0, 100, 0, 2);
        state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.LocationFact, 0, -1, 0, 100, 0, 2);
        var screen = new PlayScreen(0, 9);
        var c = Context(state, screen);
        c.GuildCode = guild;
        new GuildMastersAudience().Run(c);
        return (c, screen);
    }

    /// <summary>
    /// FixBowyersTeacherSkill (B-08941b): the Bowyers' guild master's teacher teaches "skill" 0x80 in the original; fixed (data safety), the
    /// Bowyers' own journeyman's skill by the same (party seed + city) % 3 rule, with the same ability.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBowyersMasterHiresTheJourneymansSkillOrSkill0x80(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var seed in new uint[] { 51, 52, 53, 54, 55, 56 })
        {
            var state = Game(seed, b => b.FixBowyersTeacherSkill = fixedGame);
            var (c, _) = Audience(state, 8);
            var teachers = Teachers(state);
            Assert.Single(teachers);
            var expected = ((ushort)(state.Party.Seed + state.CurrentLocation) % 3) switch { 0 => 5, 1 => 4, _ => 6 };
            Assert.Equal(expected, BowyersGuild.JourneymanKind(c));
            Assert.Equal(fixedGame ? expected : 0x80, teachers[0].Type);
            // the ability is the shop's quality and the city's number, as before; the fee 50 pfennigs, a week
            Assert.Equal(c.HereQuery(6) + (ushort)c.HereQuery(0x21) % 15 - 5, teachers[0].Extra);
            Assert.Equal(0x32, teachers[0].Value);
        }
    }

    /// <summary>Under the switch the teacher the audience hires and the journeyman of the Bowyers' own card are of one skill: one teacher, as the design says.</summary>
    [Fact]
    public void TheAudienceAndTheJourneymanOfTheBowyersAreTheSameMarksman()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(61, b => { b.FixBowyersTeacherSkill = true; b.FixTeacherFeeTold = true; });
        Audience(state, 8);
        var c = Context(state, new PlayScreen(2));
        new BowyersGuild().Run(c);
        var teachers = Teachers(state);
        Assert.Single(teachers);
        Assert.NotEqual(0x80, teachers[0].Type);
    }

    /// <summary>
    /// FixTeacherAbilityLimit, Q0 / Q2c (the audience): the original's reply is text 2 only; fixed, text 2 and then 9 (a teacher with another to
    /// come) and 10 (the last or only one), with $Text1 the skill, $Text2 the teacher's ability and $Money1 the fee the camp charges.
    /// </summary>
    [Theory]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(4, true)]
    [InlineData(0x10, true)]
    [InlineData(8, true)]
    [InlineData(0x20, true)]
    public void TheAudienceTellsTheSkillTheAbilityAndTheFee(int guild, bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(71, b => { b.FixTeacherAbilityLimit = fixedGame; b.FixBowyersTeacherSkill = fixedGame; });
        var (c, screen) = Audience(state, guild);
        var teachers = Teachers(state);
        Assert.NotEmpty(teachers);
        if (!fixedGame)
        {
            Assert.Equal([2], screen.Texts);
            return;
        }
        var texts = teachers.Count == 2 ? new[] { 2, 9, 10 } : [2, 10];
        Assert.Equal(texts, screen.Texts);
        // the slots hold the last teacher's skill, ability and fee
        var last = teachers[^1];
        Assert.Equal(c.Word(OriginalWords.SkillNames, last.Type), c.Variables.Texts[0]);
        Assert.Equal(last.Extra.ToString(System.Globalization.CultureInfo.InvariantCulture), c.Variables.Texts[1]);
        Assert.Equal(Money.From(0, 0, last.Value), c.Variables.Money[0]);
        Assert.Equal(Money.From(0, 0, 50), c.Variables.Money[0]);
    }

    /// <summary>With FixTeacherAbilityLimit alone the audience still draws and shows its figure as before and names it in text 10; the draws are the same.</summary>
    [Fact]
    public void TheAudienceDrawsTheSameNumbersWhateverTheFlags()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var off = Game(72, _ => { });
        var on = Game(72, b => { b.FixTeacherAbilityLimit = true; b.FixTeacherFeeTold = true; b.FixBowyersTeacherSkill = true; });
        Audience(off, 2);
        Audience(on, 2);
        Assert.Equal(((MscRandom)off.Random).State, ((MscRandom)on.Random).State);
    }

    public static IEnumerable<object[]> Guilds() =>
    [
        [new BlacksmithsGuild(), new[] { 0, 1 }, 80, 150],
        [new SwordsmithsGuild(), new[] { 0 }, 0, 119],
        [new ArmorersGuild(), new[] { 0, 0x0E }, 0, 119],
        [new ArtificersGuild(), new[] { 0x0E }, 80, 150],
        [new BowyersGuild(), new[] { 4, 5, 6 }, 80, 150],
    ];

    /// <summary>
    /// FixTeacherFeeTold (B-8830f5): the journeymen's offers tell a random figure and the camp charges 50; fixed, the text tells 50, the
    /// draws are made as before (the generator ends in the same state) and nobody pays more.
    /// </summary>
    [Theory]
    [MemberData(nameof(Guilds))]
    public void TheGuildOffersTellWhatTheCampCharges(Card card, int[] skills, int low, int high)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var told = new List<long>();
        var states = new List<uint>();
        foreach (var fixedGame in new[] { false, true })
        {
            var state = Game(81, b => b.FixTeacherFeeTold = fixedGame);
            var c = Context(state, new PlayScreen(2));
            card.Run(c);
            var teachers = Teachers(state);
            Assert.NotEmpty(teachers);
            Assert.All(teachers, t => Assert.Equal(0x32, t.Value));
            Assert.All(teachers, t => Assert.Contains(t.Type, skills));
            told.Add(c.Variables.Money[0].TotalPfennigs);
            states.Add(((MscRandom)state.Random).State);
        }
        Assert.InRange(told[0], low, high);
        Assert.Equal(50, told[1]);
        Assert.Equal(states[0], states[1]);
    }

    /// <summary>The monastery's tutors (Religion 50, Latin and Reading and Writing 25 pfennigs): the text tells the dearest, 50, not the groschen scale.</summary>
    [Fact]
    public void TheMonasteryTutorsTellWhatTheCampCharges()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var checkedOnce = false;
        foreach (var seed in Enumerable.Range(1, 200).Select(i => (uint)i))
        {
            var results = new List<(int Teachers, long Told, uint State)>();
            var details = new List<string>();
            foreach (var fixedGame in new[] { false, true })
            {
                var state = Game(seed, b => b.FixTeacherFeeTold = fixedGame);
                var screen = new PlayScreen(1, 8);
                var c = Context(state, screen);
                long toldInText8 = -1;
                screen.OnText = block => toldInText8 = block == 8 ? c.Variables.Money[0].TotalPfennigs : toldInText8;
                new Monastery_CityM00().Run(c);
                results.Add((Teachers(state).Count, toldInText8, ((MscRandom)state.Random).State));
                details.Add(string.Join("; ", Teachers(state).Select(t => $"{t.Type}@{t.Location} fee {t.Value} ability {t.Extra}")));
            }
            Assert.Equal(results[0].Teachers, results[1].Teachers);
            Assert.Equal(results[0].State, results[1].State);
            if (results[0].Teachers == 3)
            {
                Assert.True(results[1].Told == 50, $"told {results[1].Told} (original {results[0].Told}); teachers: {details[1]}");
                Assert.NotEqual(50, results[0].Told);
                checkedOnce = true;
                break;
            }
        }
        Assert.True(checkedOnce, "no seed of 200 won the tutors' chance");
    }

    /// <summary>
    /// The page's words as approved by the user (2026-11-28, Q2d): the heading, then one line per tutor, in the money format $Money1 prints
    /// (12 pfennigs a groschen).
    /// </summary>
    private static readonly string[] TutorFeesPage =
    [
        "Each tutor asks his own fee:",
        "Religion, 4 groschen and 2 pfennigs a day",
        "Speak Latin, 2 groschen and 1 pfennig a day",
        "Read & Write, 2 groschen and 1 pfennig a day",
    ];

    private static string[] Words(OwnPage page) => [TestMessages.Words(page.Heading), .. page.Lines.Select(TestMessages.Words)];

    /// <summary>The monastery's tutors (Q2d): Fixed adds a page of our own after text 8 that names each tutor's own fee; Original shows text 8 alone.</summary>
    [Fact]
    public void TheMonasteryTutorsEachNameTheirOwnFeeInFixed()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var checkedOnce = false;
        foreach (var seed in Enumerable.Range(1, 200).Select(i => (uint)i))
        {
            var runs = new List<(PlayScreen Screen, GameState State, CardContext C)>();
            foreach (var fixedGame in new[] { false, true })
            {
                var state = Game(seed, b => b.FixTeacherFeeTold = fixedGame);
                var screen = new PlayScreen(1, 8);
                var c = Context(state, screen);
                new Monastery_CityM00().Run(c);
                runs.Add((screen, state, c));
            }
            if (Teachers(runs[1].State).Count != 3)
            {
                continue;
            }
            // Original: text 8 alone, no page. Fixed: text 8 whole, then the page of its own right after it, one only.
            Assert.Contains(8, runs[0].Screen.Texts);
            Assert.Empty(runs[0].Screen.Pages);
            Assert.Equal(TutorFeesPage, Assert.Single(runs[1].Screen.Pages));
            var shown = runs[1].Screen.Shown;
            Assert.Equal("page", shown[shown.IndexOf("8") + 1]);
            Assert.Equal(((MscRandom)runs[0].State.Random).State, ((MscRandom)runs[1].State.Random).State);

            // the line reads the fees from the events: a changed fee shows (75 pfennigs = 6 groschen and 3 pfennigs)
            var (_, state2, c2) = runs[1];
            var religion = state2.Events.Find(EventKinds.Teacher, 8, c2.Here, -1, -1, -1);
            Assert.True(religion >= 0);
            state2.Events[religion]!.Value = 75;
            Assert.Equal([TutorFeesPage[0], "Religion, 6 groschen and 3 pfennigs a day", .. TutorFeesPage[2..]], Words(TeacherFee.Each(c2, 8, 0x0B, 0x0C)!));
            // a card without the flag has no line to show
            state2.Behaviour.FixTeacherFeeTold = false;
            Assert.Null(TeacherFee.Each(c2, 8, 0x0B, 0x0C));
            checkedOnce = true;
            break;
        }
        Assert.True(checkedOnce, "no seed of 200 won the tutors' chance");
    }

    /// <summary>The dormant guard line (never offered): called directly, its text tells the dearest of its five teachers (50) when fixed.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGuardsTrainingTellsWhatTheCampChargesWhenAModOpensIt(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(91, b => b.FixTeacherFeeTold = fixedGame);
        var c = Context(state, new PlayScreen(0));
        var train = typeof(CouncilHall).GetMethod("TrainWithTheGuard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        train.Invoke(new CouncilHall(), [c, 100]);
        Assert.Equal(5, Teachers(state).Count);
        if (fixedGame)
        {
            Assert.Equal(50, c.Variables.Money[0].TotalPfennigs);
        }
        else
        {
            Assert.NotEqual(50, c.Variables.Money[0].TotalPfennigs);
        }
    }
}
