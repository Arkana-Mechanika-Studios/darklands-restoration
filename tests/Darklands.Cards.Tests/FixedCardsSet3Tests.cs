using Darklands.Cards.Scripts;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Rules;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Cards.Tests;

/// <summary>
/// F-1 set 3 (the user's choices of 2026-11-27), the card rows: the wolves' and the boars' outrun chance, the dwarf king's iron door,
/// the tenth at the city church and the guild's teachers. The original's behaviour with the flag off, the fixed one with it on (skipped
/// without the game files).
/// </summary>
public sealed class FixedCardsSet3Tests
{
    private sealed class Stop : Exception;

    /// <summary>A screen that picks the given options in turn (the last one again), records the hint chance of one line at the first menu and can stop there.</summary>
    private sealed class PlayScreen(int[] choices, int hintLine = -1, bool stopAtTheFirstMenu = false) : ICardScreen
    {
        private int _menus;

        public int HintChance { get; private set; } = int.MinValue;

        public List<int> Texts { get; } = [];

        public void Show(string cardName, string picture) { }

        public void ShowPicture(string picture) { }

        public void Text(int block, TextFrame frame = TextFrame.OnPicture) => Texts.Add(block);

        public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null)
        {
            if (_menus == 0 && hintLine >= 0 && hint is not null)
            {
                HintChance = hint(hintLine).Chance;
            }
            if (stopAtTheFirstMenu)
            {
                throw new Stop();
            }
            return choices[Math.Min(_menus++, choices.Length - 1)];
        }

        public void Post(GameMessage message) => TestMessages.Post(this, message);

        public void Tell(GameText message, int member = OptionHint.WholeParty) { }

        public void PassTime(int hours) { }
    }

    private static GameState Game(uint seed, Action<OriginalBehaviour> fix, bool fixedGame, int? location = null)
    {
        var state = CardHarness.NewGame(seed, location);
        state.Data = CardHarness.World!;
        if (fixedGame)
        {
            fix(state.Behaviour);
        }
        return state;
    }

    private static CardContext Context(GameState state, ICardScreen screen) => new(state, CardHarness.World!, screen) { PersonalNames = CardHarness.PersonalNames };

    private static IEnumerable<Character> Members(GameState state) => state.Party.Slots.Where(m => m.OccupiesSlot);

    /// <summary>Everybody mounted: member 0 (the weakest rider, Riding 10) on a quality-40 horse, the others (Riding 30) on quality-70 ones.</summary>
    private static void Mount(GameState state)
    {
        var horse = Enumerable.Range(0, 172).First(i => state.Item(i).Flags == ItemFlags.Mount);
        var d = state.Item(horse);
        var first = true;
        foreach (var m in Members(state))
        {
            m.Pack.Clear();
            m.Pack.Add(new ItemStack(horse, d.Type, first ? 40 : 70, 1, d.Weight));
            m.Skills[(int)Skill.Riding] = first ? 10 : 30;
            first = false;
        }
    }

    /// <summary>FixWolfPackMountQuality (B-3a767e): the line's chance is the weakest rider's Riding (10), the horses never counting; fixed, plus his own horse's 40.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWolvesOutrunChanceCountsTheHorsesOrNot(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(21, b => b.FixWolfPackMountQuality = true, fixedGame);
        Mount(state);
        var screen = new PlayScreen([0], hintLine: 1, stopAtTheFirstMenu: true);
        Assert.Throws<Stop>(() => new WolfPackOnTheTrail().Run(Context(state, screen)));
        Assert.Equal(fixedGame ? 50 : 10, screen.HintChance);
    }

    /// <summary>FixBoarsOutrunChance (B-cf6e40): the line's chance is always 1 %; fixed, the wolves' rule (10 + 40).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheBoarsOutrunChanceIsOnePercentOrTheWolvesRule(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(22, b => b.FixBoarsOutrunChance = true, fixedGame);
        Mount(state);
        var screen = new PlayScreen([0], hintLine: 1, stopAtTheFirstMenu: true);
        Assert.Throws<Stop>(() => new WildBoarsCharge().Run(Context(state, screen)));
        Assert.Equal(fixedGame ? 50 : 1, screen.HintChance);
    }

    /// <summary>The fixed rule clamps at 99 and at 1 like the wild hunt: a Superb Horse under a good rider is capped, no mount and no Riding is 1.</summary>
    [Fact]
    public void TheFixedOutrunChanceIsClampedFrom1To99()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(23, b => { b.FixWolfPackMountQuality = true; b.FixBoarsOutrunChance = true; }, true);
        Mount(state);
        foreach (var m in Members(state))
        {
            m.Skills[(int)Skill.Riding] = 60;
            m.Pack[0] = m.Pack[0] with { Quality = 70 };
        }
        var wolves = new PlayScreen([0], hintLine: 1, stopAtTheFirstMenu: true);
        Assert.Throws<Stop>(() => new WolfPackOnTheTrail().Run(Context(state, wolves)));
        Assert.Equal(99, wolves.HintChance);
        foreach (var m in Members(state))
        {
            m.Skills[(int)Skill.Riding] = 0;
            m.Pack[0] = m.Pack[0] with { Quality = 0 };
        }
        var boars = new PlayScreen([0], hintLine: 1, stopAtTheFirstMenu: true);
        Assert.Throws<Stop>(() => new WildBoarsCharge().Run(Context(state, boars)));
        Assert.Equal(1, boars.HintChance);
    }

    /// <summary>
    /// FixKingDoorRiddles (B-7ec55a): a right answer at $MineT24 and $MineT25 in a sort-0 mine leads to the king's first warning (0xE5);
    /// fixed, to the king's own card (0xE6).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheKingsDoorRiddlesLeadToTheKingsCardOrTheFirstWarning(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // $MineT24's right answer is its fourth line, $MineT25's its second
        var t24 = CardHarness.Run(new RiddleDoor_MineT24(), Game(31, b => b.FixKingDoorRiddles = true, fixedGame), 3).Next;
        var t25 = CardHarness.Run(new RiddleDoor_MineT25(), Game(32, b => b.FixKingDoorRiddles = true, fixedGame), 1).Next;
        Assert.Equal(fixedGame ? 0xE6 : 0xE5, t24);
        Assert.Equal(fixedGame ? 0xE6 : 0xE5, t25);
    }

    /// <summary>The other sorts' targets of the two riddles stay as they are.</summary>
    [Fact]
    public void TheOtherSortsOfTheKingsDoorRiddlesAreUnchanged()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        foreach (var sort in new[] { 1, 2 })
        {
            var state = Game(33, b => b.FixKingDoorRiddles = true, true);
            state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.Quest, sort, 0, 0, 100, 0, 12);
            Assert.Equal(sort, Quests.MineSort(state));
            Assert.Equal(sort == 1 ? 0xE7 : 0xEB, CardHarness.Run(new RiddleDoor_MineT24(), state, 3).Next);
        }
    }

    private static List<Character> FourMembers(GameState state, int[] religion, Func<int, int> favour)
    {
        var members = Members(state).Take(4).ToList();
        Assert.Equal(4, members.Count);
        for (var i = 0; i < 4; i++)
        {
            members[i].Skills[(int)Skill.Religion] = religion[i];
            members[i].AttributeMaximums[(int)Attribute.DivineFavor] = 60;
            members[i].Attributes[(int)Attribute.DivineFavor] = favour(i);
        }
        return members;
    }

    /// <summary>
    /// FixChurchTenthMember (B-f30456): a four-member party, the best Religion at member 2, each lacking 2 points of Divine Favor and a gift
    /// that reaches everybody (a share of 40). Original: the best Religion's value (40) is taken for a member's number (a phantom past the
    /// party that lacks 31, D-adef9f), the walk wraps to member 0 and the last member is never reached; fixed: member 2 first, then 3, 0 and 1:
    /// all four.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTenthReachesEveryoneOrSkipsTheLast(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(41, b => b.FixChurchTenthMember = true, fixedGame, location: 3);
        var members = FourMembers(state, [20, 30, 40, 25], _ => 58);
        state.Party.Purse = Money.From(0, 0, 9600);
        new CityChurchByDay().Run(Context(state, new PlayScreen([3, 6])));
        var favour = members.Select(m => m.Attributes[(int)Attribute.DivineFavor]).ToList();
        Assert.Equal(fixedGame ? new[] { 60, 60, 60, 60 } : new[] { 60, 60, 60, 58 }, favour);
    }

    /// <summary>
    /// The original's phantom member (D-adef9f, replayed: best Religion 40, after seven different screens): it lacks 31 of the share, so a share
    /// of 31 raises nobody and 32 raises member 0 (the walk wraps to him); each member lacks 2.
    /// </summary>
    [Theory]
    [InlineData(7440, new[] { 58, 58, 58, 58 })]
    [InlineData(7680, new[] { 60, 58, 58, 58 })]
    public void TheOriginalsPhantomMemberTakes31OfTheShare(int purse, int[] expected)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(43, _ => { }, false, location: 3);
        var members = FourMembers(state, [20, 30, 40, 25], _ => 58);
        state.Party.Purse = Money.From(0, 0, purse);
        new CityChurchByDay().Run(Context(state, new PlayScreen([3, 6])));
        Assert.Equal(expected, members.Select(m => m.Attributes[(int)Attribute.DivineFavor]).ToList());
    }

    /// <summary>A small gift (a share of 0): fixed, only the best Religion member (member 2) is healed, whoever is first in line.</summary>
    [Fact]
    public void TheFixedTenthHealsTheBestReligionMemberFirst()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game(42, b => b.FixChurchTenthMember = true, true, location: 3);
        var members = FourMembers(state, [20, 30, 40, 25], i => 10 + i);
        state.Party.Purse = Money.From(0, 0, 60);
        new CityChurchByDay().Run(Context(state, new PlayScreen([3, 6])));
        Assert.Equal([10, 11, 60, 13], members.Select(m => m.Attributes[(int)Attribute.DivineFavor]).ToList());
    }

    /// <summary>
    /// FixTeacherAbilityLimit (B-c0e7af): the guild audience marks the teachers it hires when fixed; the original's events are unmarked.
    /// The text shown (2) is the same in both.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGuildMarksItsTeachers(bool fixedGame)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        const int guild = 2;
        var state = Game(51, b => b.FixTeacherAbilityLimit = true, fixedGame);
        // the training offer is certain when this guild is the politics' sponsor and the side is -1
        state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.LocationFact, 0x17, guild, 0, 100, 0, 2);
        state.Events.Create(-2, state.CurrentLocation, 0, EventKinds.LocationFact, 0, -1, 0, 100, 0, 2);
        var screen = new PlayScreen([0, 9]);
        var c = Context(state, screen);
        c.GuildCode = guild;
        new GuildMastersAudience().Run(c);
        Assert.Contains(2, screen.Texts);
        var teachers = state.Events.All().Where(x => x.Event.Kind == EventKinds.Teacher).Select(x => x.Event).ToList();
        Assert.Equal(2, teachers.Count);
        Assert.All(teachers, t => Assert.Equal(fixedGame ? CampStay.GuildTeacherMark : 0, t.Data1));
    }
}
