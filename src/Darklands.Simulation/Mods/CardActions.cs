using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <summary>
/// Whom an action or a test is for: the leader, each present member, the first present member who has the item (or any present
/// member, for a test), one member by the party's order (1 to 5 in mod.json, a slot 0 to 4 here), the able member best or worst at a
/// skill or an attribute, or the member such a pick chose last (<c>chosen</c>, the game's <c>$ChosenOneName</c>).
/// </summary>
/// <param name="Slot">The member's slot for <see cref="WhoKind.Member"/>; unused otherwise.</param>
/// <param name="Measure">The skill or attribute of <see cref="WhoKind.Best"/> and <see cref="WhoKind.Worst"/>; null otherwise.</param>
public sealed record CardWho(WhoKind Kind, int Slot = 0, CardMeasure? Measure = null)
{
    public static readonly CardWho Leader = new(WhoKind.Leader);
    public static readonly CardWho Party = new(WhoKind.Party);
    public static readonly CardWho Anyone = new(WhoKind.Anyone);
    public static readonly CardWho Chosen = new(WhoKind.Chosen);

    /// <summary>The word mod.json uses ("leader", "party", "anyone", "chosen", "best:Religion", or the member's number 1 to 5).</summary>
    public override string ToString() => Kind switch
    {
        WhoKind.Member => (Slot + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
        WhoKind.Best or WhoKind.Worst => $"{Kind.ToString().ToLowerInvariant()}:{Measure}",
        _ => Kind.ToString().ToLowerInvariant(),
    };

    /// <summary>The present members it means, in party order (see <see cref="Members(CardContext, bool)"/>), without a pick.</summary>
    public IReadOnlyList<int> Members(GameState s) => Kind switch
    {
        WhoKind.Leader => [s.Party.LeaderIndex],
        WhoKind.Member => s.Party.OccupiedSlot(Slot) is null ? [] : [Slot],
        _ => PresentMembers(s),
    };

    /// <summary>
    /// The present members it means now, in party order: the leader; every present member; the one member (none when absent); the
    /// member <c>chosen</c> last; or the able member best or worst at the measure, by the game's own party queries (none when nobody
    /// is able). A pick of best or worst becomes the card's chosen member (and <c>$ChosenOneName</c>) when <paramref name="choose"/>.
    /// </summary>
    /// <remarks>For <see cref="WhoKind.Anyone"/> every present member, in party order: the caller takes the first that fits.</remarks>
    public IReadOnlyList<int> Members(CardContext c, bool choose = true)
    {
        var s = c.State;
        switch (Kind)
        {
            case WhoKind.Chosen:
                var chosen = c.Variables.Chosen[0];
                return chosen >= 0 && chosen < s.Party.Slots.Count && s.Party.OccupiedSlot(chosen) is not null ? [chosen] : [];
            case WhoKind.Best:
            case WhoKind.Worst:
                if (Pick(s) is not { } picked)
                {
                    return [];
                }
                if (choose)
                {
                    c.Variables.Chosen[0] = picked;
                }
                return [picked];
            default:
                return Members(s);
        }
    }

    /// <summary>
    /// The able member best (or worst) at the measure: the game's <c>party-ability-top</c> / <c>-low</c> and <c>party-stat-top</c> /
    /// <c>-low</c> (able members only, the first slot winning a tie). Null when nobody is able.
    /// </summary>
    private int? Pick(GameState s)
    {
        var able = Enumerable.Range(0, s.Party.Slots.Count).Where(i => s.Party.Slots[i].Status == CharacterStatus.Able).ToList();
        if (able.Count == 0 || Measure is not { } measure)
        {
            return null;
        }
        var best = Kind == WhoKind.Best;
        var value = measure.IsSkill
            ? best ? PartyQueries.MaxSkill(s, measure.Index) : PartyQueries.MinSkill(s, measure.Index)
            : best ? PartyQueries.MaxAttribute(s, measure.Index) : PartyQueries.MinAttribute(s, measure.Index);
        var member = s.Party.Last.Member;
        // the game's "best" query keeps its last finding when no member beats its start of 0 (every able member at 0): then the
        // first able member, as a strict comparison from the first member on would have found
        if (best && value == 0 || !able.Contains(member) || measure.Of(s, member) != value)
        {
            member = able.First(i => measure.Of(s, i) == value);
        }
        return member;
    }

    /// <summary>The present members (an occupied slot), in party order.</summary>
    public static IReadOnlyList<int> PresentMembers(GameState s) =>
        [.. Enumerable.Range(0, s.Party.Slots.Count).Where(i => s.Party.OccupiedSlot(i) is not null)];
}

/// <summary>The kinds of <see cref="CardWho"/>.</summary>
public enum WhoKind
{
    /// <summary>The party's leader (the default).</summary>
    Leader,

    /// <summary>Each present member.</summary>
    Party,

    /// <summary>The first present member who has it (taking), or any present member (a test).</summary>
    Anyone,

    /// <summary>One member by the party's order; an absent member does nothing (and passes no test).</summary>
    Member,

    /// <summary>The able member with the highest skill or attribute (<see cref="CardWho.Measure"/>); becomes the chosen member.</summary>
    Best,

    /// <summary>The able member with the lowest skill or attribute; becomes the chosen member.</summary>
    Worst,

    /// <summary>The member the last <see cref="Best"/> or <see cref="Worst"/> of the card picked (<c>$ChosenOneName</c>).</summary>
    Chosen,
}

/// <summary>A skill or an attribute, by its English identifier in mod.json (<c>Religion</c>, <c>DivineFavor</c>).</summary>
/// <param name="IsSkill">A skill (<see cref="Skill"/>), else an attribute (<see cref="Attribute"/>).</param>
/// <param name="Index">The skill's or attribute's number in the game's lists.</param>
public sealed record CardMeasure(bool IsSkill, int Index)
{
    /// <summary>The identifier as mod.json writes it.</summary>
    public override string ToString() => IsSkill ? ((Skill)Index).ToString() : ((Core.Characters.Attribute)Index).ToString();

    /// <summary>The member's value now (the skill, or the attribute's current value the game's party queries compare).</summary>
    public int Of(GameState s, int member) =>
        IsSkill ? s.Party.Slots[member].Skills[Index] : s.Party.Slots[member].Attributes[Index];

    /// <summary>A skill or an attribute by its identifier (case as written: <c>Religion</c>), or null.</summary>
    public static CardMeasure? Of(string word) =>
        SkillOf(word) is { } skill ? new CardMeasure(true, skill) : AttributeOf(word) is { } attribute ? new CardMeasure(false, attribute) : null;

    /// <summary>A skill's number by its identifier, or null.</summary>
    public static int? SkillOf(string word) => Enum.GetNames<Skill>().ToList().IndexOf(word) is >= 0 and var i ? i : null;

    /// <summary>An attribute's number by its identifier, or null.</summary>
    public static int? AttributeOf(string word) => Enum.GetNames<Core.Characters.Attribute>().ToList().IndexOf(word) is >= 0 and var i ? i : null;
}

/// <summary>
/// A place whose standing a card reads or changes: where the party is (<see cref="Here"/>; on the road the nearest city, as the
/// game's road cards do), or one of the game's locations by number (<c>city:N</c> is location N, cities being the first 92).
/// </summary>
/// <param name="Index">The location's number; −1 for <see cref="Here"/>.</param>
public sealed record CardPlace(int Index)
{
    public static readonly CardPlace Here = new(-1);

    /// <summary>How many locations the game has (CITIES and the other places together: <c>place:0</c> to <c>place:413</c>).</summary>
    public const int PlaceCount = 414;

    /// <summary>The location it means now: never the open country (the game's −1), which the reputation rules read as a null record.</summary>
    public int Location(CardContext c) => Index >= 0 ? Index : c.NearestCityToParty();

    public override string ToString() => Index < 0 ? "here" : Index < Core.World.Location.CityCount ? $"city:{Index}" : $"place:{Index}";
}

/// <summary>
/// One thing a page or an option does (docs/MODS.md "do"): money, hours, or an item or saint action. Each runs the game's own rule
/// (Inventory, Saints) on a member slot, so a mod's item is the game's item and the rules preset being played applies (the Fixed
/// switches of "items twice" and "keep each" act on a mod as on the game's cards).
/// </summary>
/// <remarks>
/// New code (a mod card, no original). The member is always a slot resolved here, never the game's −1 or −2, but for the two
/// rules whose −2 differs ("lose things" also empties the purse; "keep each" goes over the present members), which a mod's
/// <c>party</c> asks for as the game's cards do.
/// </remarks>
public abstract partial record CardAction
{
    /// <summary>Does it. False when an item found no member with room (a page's or an option's <c>ifNoRoom</c> then leads on).</summary>
    public abstract bool Apply(CardContext c);

    /// <summary>Money in pfennigs: given (positive) or paid (negative; a party with less pays what it has).</summary>
    public sealed record Money(int Pfennigs) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            var party = c.State.Party;
            if (Pfennigs > 0)
            {
                party.Purse = party.Purse.Add(Amount(Pfennigs));
            }
            else if (Pfennigs < 0)
            {
                var cost = Amount(-Pfennigs);
                party.Purse = party.Purse >= cost ? party.Purse.Subtract(cost) : Core.Economy.Money.Zero;
            }
            return true;
        }

        /// <summary>A sum of pfennigs as florins, groschen and pfennigs (ModFolder keeps it within 1,000 florins).</summary>
        private static Core.Economy.Money Amount(int pfennigs)
        {
            const int perFlorin = Core.Economy.Money.GroschenPerFlorin * Core.Economy.Money.PfennigsPerGroschen;
            return Core.Economy.Money.From(pfennigs / perFlorin, pfennigs % perFlorin / Core.Economy.Money.PfennigsPerGroschen,
                pfennigs % Core.Economy.Money.PfennigsPerGroschen);
        }
    }

    /// <summary>Hours passing, as the game's cards pass them.</summary>
    public sealed record Hours(int Count) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Count > 0)
            {
                c.PassHours(Count);
            }
            return true;
        }
    }

    /// <summary>
    /// <c>giveItem</c>: <paramref name="Count"/> of item <paramref name="Code"/> in one stack, of <paramref name="Quality"/> (null: the
    /// item's own). A member whose pack has no room for it (64 stacks, none to join) passes it to the next present member with room,
    /// in party order; when nobody has room it is not given (the user's choice, 2026-12-11). <c>$ItemName</c> then names the item.
    /// </summary>
    public sealed record GiveItem(int Code, int Count, int? Quality, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            var s = c.State;
            var item = s.Item(Code);
            var stack = new ItemStack(Code, (byte)item.Type, (byte)(Quality ?? item.Quality), Count, (byte)item.Weight);
            c.Variables.Item = Code;
            var present = CardWho.PresentMembers(s);
            var all = true;
            foreach (var member in To.Members(c))
            {
                // the member first, then the others in party order
                var taker = present.Prepend(member).FirstOrDefault(m => Inventory.HasRoom(s, m, stack), -1);
                if (taker < 0)
                {
                    all = false;
                    continue;
                }
                Inventory.AddStack(s, taker, stack);
            }
            return all;
        }
    }

    /// <summary>
    /// <c>takeItem</c>: up to <paramref name="Count"/> of item <paramref name="Code"/>, one at a time as the game's "take" does; from
    /// <c>anyone</c> each from the first present member who carries one. What is not carried is not taken (the card goes on).
    /// </summary>
    public sealed record TakeItem(int Code, int Count, CardWho From) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            c.Variables.Item = Code;
            for (var i = 0; i < Count; i++)
            {
                var taken = From.Kind == WhoKind.Anyone
                    ? Inventory.Take(c.State, Who.Everybody, Code)
                    : From.Members(c).Select(m => Inventory.Take(c.State, m, Code)).DefaultIfEmpty(-1).First();
                if (taken < 0)
                {
                    break;
                }
            }
            return true;
        }
    }

    /// <summary>
    /// <c>loseItems</c>: the game's "things lost" (heavy stacks always, light ones by Agility and Stealth); <c>party</c> is the game's
    /// whole party, which also empties the purse.
    /// </summary>
    public sealed record LoseItems(CardWho Who) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Who.Kind == WhoKind.Party)
            {
                Inventory.Lose(c.State, Core.Characters.Who.Everybody);
                return true;
            }
            foreach (var member in Who.Members(c))
            {
                Inventory.Lose(c.State, member);
            }
            return true;
        }
    }

    /// <summary><c>keepItems</c>: each stack is kept with <paramref name="Percent"/> in 100 (the game's "keep each").</summary>
    public sealed record KeepItems(CardWho Who, int Percent) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            if (Who.Kind == WhoKind.Party)
            {
                Inventory.KeepEach(c.State, Core.Characters.Who.Everybody, Percent);
                return true;
            }
            foreach (var member in Who.Members(c))
            {
                Inventory.KeepEach(c.State, member, Percent);
            }
            return true;
        }
    }

    /// <summary><c>teachSaint</c>: the member learns saint <paramref name="Saint"/> (one known already: nothing changes).</summary>
    public sealed record TeachSaint(int Saint, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            foreach (var member in To.Members(c))
            {
                Saints.Learn(c.State, member, Saint);
            }
            return true;
        }
    }

    /// <summary>
    /// <c>teachFormula</c> (release 1.3 step R5c): the member learns formula <paramref name="Formula"/>, a game formula (0 to 65) or a
    /// mod's new potion's formula of one grade (66 and up); one known already: nothing changes.
    /// </summary>
    public sealed record TeachFormula(int Formula, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            foreach (var member in To.Members(c))
            {
                c.State.Party.Slot(member).LearnFormula(Formula);
            }
            return true;
        }
    }
    // ---- skills, attributes, wounds, time, standing (1.3 V2 + V3) ---------------------------------------------------------------

    /// <summary>
    /// Runs a member rule for whom <paramref name="who"/> means: <c>party</c> as the game's cards ask for it (−2, every present
    /// member, the rule's own loop), anyone else one resolved slot at a time.
    /// </summary>
    private static void ForEach(CardContext c, CardWho who, Action<int> rule)
    {
        if (who.Kind == WhoKind.Party)
        {
            rule(Core.Characters.Who.Everybody);
            return;
        }
        foreach (var member in who.Members(c))
        {
            rule(member);
        }
    }

    /// <summary><c>addSkill</c>: the skill changes by <paramref name="By"/>, kept in 0..99, with the game's skill-change notice.</summary>
    public sealed record AddSkill(int Skill, int By, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ForEach(c, To, m => MemberRules.AddSkill(c.State, m, Skill, By));
            return true;
        }
    }

    /// <summary><c>addAttribute</c>: the attribute changes by <paramref name="By"/>, kept in 1..99 and under its maximum.</summary>
    public sealed record AddAttribute(int Attribute, int By, CardWho To) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ForEach(c, To, m => MemberRules.AddAttribute(c.State, m, Attribute, By));
            return true;
        }
    }

    /// <summary>
    /// <c>practice</c>: the game's learning by doing (<see cref="Practice.PracticeSkill"/>) at the values most of the game's cards use:
    /// a chance of 10 (× 3.3 % after a success, × 1.1 % after a failure; for the party each able member × 1.5 % or × 0.5 %), level 0.
    /// The rules' practice-chance setting applies.
    /// </summary>
    public sealed record PracticeSkill(int Skill, bool Success, CardWho Who) : CardAction
    {
        /// <summary>The practice chance of the game's usual call (exercise-skill's percent argument).</summary>
        public const int Percent = 10;

        public override bool Apply(CardContext c)
        {
            ForEach(c, Who, m => Practice.PracticeSkill(c.State, m, Skill, Success ? 1 : 0, Percent, 0));
            return true;
        }
    }

    /// <summary><c>injure</c>: the game's wound rule (<see cref="MemberRules.Injure"/>), at least the given Strength and Endurance lost.</summary>
    public sealed record Injure(CardWho Who, int Strength, int Endurance, int Times) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ForEach(c, Who, m => MemberRules.Injure(c.State, m, Strength, Endurance, Times));
            return true;
        }
    }

    /// <summary><c>heal</c>: <paramref name="Percent"/> of what an attribute lacks comes back (<see cref="MemberRules.HealAttribute"/>).</summary>
    public sealed record Heal(CardWho Who, int Attribute, int Percent) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            ForEach(c, Who, m => MemberRules.HealAttribute(c.State, m, Attribute, Percent));
            return true;
        }
    }

    /// <summary><c>days</c>: whole days pass, as the game's cards pass them (<c>TimePassage.AdvanceDays</c>).</summary>
    public sealed record Days(int Count) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            c.PassDays(Count);
            return true;
        }
    }

    /// <summary><c>until</c>: hours pass until the hour <paramref name="Hour"/> (0..23; the next day's if it has passed).</summary>
    public sealed record Until(int Hour) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            c.WaitUntilHour(Hour);
            return true;
        }
    }

    /// <summary>
    /// <c>reputation</c>: the game's random change of standing at a place (<see cref="LocationRules.AdjustReputation"/>): with chance
    /// (100 − |standing|) in 100 it moves by |Low| to |High| (up when High is above 0), kept in −99..99.
    /// </summary>
    public sealed record Reputation(int Low, int High, CardPlace At) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            LocationRules.AdjustReputation(c.State, At.Location(c), Low, High);
            return true;
        }
    }

    /// <summary>
    /// <c>fame</c>: a gain of the game's prize size 1..5 (<see cref="Practice.GiveReward"/>: 3, 10, 25, 64 or 200 fame, less at Basic,
    /// more at Expert), or a loss of the game's fame-cost size 1..4 (<see cref="Practice.ChargeFame"/>, written −1..−4). The loss
    /// follows the rules preset: under Original the cost goes through the original's bug (<c>FixFameCost</c> off), as on the game's
    /// cards (the user's choice, 2026-12-11).
    /// </summary>
    public sealed record Fame(int Size) : CardAction
    {
        public override bool Apply(CardContext c)
        {
            _ = Size > 0 ? Practice.GiveReward(c.State, Size) : Practice.ChargeFame(c.State, -Size);
            return true;
        }
    }

    /// <summary>
    /// <c>rejoin</c>: the members who left a battle's field through an exit come back to the party (the game's
    /// <c>party-recall-away</c>, as the game's cards call it after a fight).
    /// </summary>
    public sealed record Rejoin : CardAction
    {
        public override bool Apply(CardContext c)
        {
            c.RejoinAway();
            return true;
        }
    }

    /// <summary>
    /// <c>dropAway</c>: the members who left a battle's field through an exit leave the party for good (the game's
    /// <c>party-dismiss-absent</c>, as the game's cards call it after a fight).
    /// </summary>
    public sealed record DropAway : CardAction
    {
        public override bool Apply(CardContext c)
        {
            c.DropAway();
            return true;
        }
    }
}

/// <summary>
/// A test of an option's or a page's <c>if</c> (docs/MODS.md "if"): an item carried, a saint known, or the opposite of one.
/// </summary>
public abstract record CardTest
{
    /// <summary>Whether it holds now.</summary>
    public abstract bool Holds(CardContext c);

    /// <summary>
    /// <c>has</c>: a member carries at least <paramref name="Count"/> of item <paramref name="Code"/> (all stacks together), the best of
    /// them at least <paramref name="Quality"/> (0: any). Carried only: the game's "carries" also answers for a known potion formula,
    /// which a mod's test does not. With <c>anyone</c>, one present member must have them all. <c>$ItemName</c> then names the item.
    /// </summary>
    public sealed record Has(int Code, int Count, int Quality, CardWho Who) : CardTest
    {
        public override bool Holds(CardContext c)
        {
            c.Variables.Item = Code;
            return Who.Members(c).Any(m => Inventory.Count(c.State, m, Code) >= Count && Inventory.BestQuality(c.State, m, Code) >= Quality);
        }
    }

    /// <summary><c>knows</c>: a member knows saint <paramref name="Saint"/> (with <c>anyone</c>: any present member).</summary>
    public sealed record Knows(int Saint, CardWho Who) : CardTest
    {
        public override bool Holds(CardContext c) => Who.Members(c).Any(m => Saints.Knows(c.State, m, Saint));
    }

    /// <summary>
    /// <c>knowsFormula</c> (release 1.3 step R5c): a member knows formula <paramref name="Formula"/>, a game formula or a mod's new potion's
    /// formula of one grade (with <c>anyone</c>: any present member).
    /// </summary>
    public sealed record KnowsFormula(int Formula, CardWho Who) : CardTest
    {
        public override bool Holds(CardContext c) => Who.Members(c).Any(m => c.State.Party.Slot(m).KnowsFormula(Formula));
    }

    /// <summary>An expression that says yes or no (docs/MODS.md "Expressions"), e.g. <c>"skill(leader, Religion) >= 30"</c>.</summary>
    public sealed record Expression(CardExpression Condition) : CardTest
    {
        public override bool Holds(CardContext c) => Condition.Holds(c);
    }

    /// <summary><c>not</c>: the opposite of one test.</summary>
    public sealed record Not(CardTest Test) : CardTest
    {
        public override bool Holds(CardContext c) => !Test.Holds(c);
    }
}

/// <summary>
/// A skill or attribute test (docs/MODS.md "Skill tests"), on an option or a <c>test</c> page: the member is picked (by default the
/// able member best at it) and becomes the card's chosen member; the chance (by default the member's skill or attribute) is kept in
/// 1..99 and rolled as the game's cards roll it (a roll 0..99 of at most the chance succeeds: "40" passes 41 times in 100); a skill
/// is then practised, success or failure, unless the test says <c>"practice": false</c> (the user's choices, 2026-12-11).
/// </summary>
/// <param name="Chance">The chance; null: the member's value of <paramref name="Measure"/>.</param>
public sealed record SkillTest(CardMeasure Measure, CardWho Who, CardExpression? Chance, bool Practises)
{
    /// <summary>The member tested now (null: nobody, e.g. nobody able for best), made the chosen member.</summary>
    private int? Member(CardContext c)
    {
        if (Who.Members(c) is not [var member, ..])
        {
            return null;
        }
        c.Variables.Chosen[0] = member;
        return member;
    }

    /// <summary>The chance for that member, 1..99, as the game's cards clamp theirs.</summary>
    private int ChanceFor(CardContext c, int member) =>
        Math.Clamp(Chance?.Number(c) ?? Measure.Of(c.State, member), 1, 99);

    /// <summary>What Shift over the option shows: the chance, for the member who would be tested (it draws no number).</summary>
    public OptionHint Hint(CardContext c) =>
        Member(c) is { } member ? OptionHint.ChanceOf(ChanceFor(c, member), member) : OptionHint.ChanceOf(0, OptionHint.WholeParty);

    /// <summary>Runs the test: false without a roll when nobody can be tested.</summary>
    public bool Run(CardContext c)
    {
        if (Member(c) is not { } member)
        {
            return false;
        }
        var passed = c.Succeeds(ChanceFor(c, member));
        if (Practises && Measure.IsSkill)
        {
            Practice.PracticeSkill(c.State, member, Measure.Index, passed ? 1 : 0, CardAction.PracticeSkill.Percent, 0);
        }
        return passed;
    }

    /// <summary>The test as mod.json writes it (for the Workshop's lists).</summary>
    public override string ToString() =>
        $"{Measure} ({Who}), chance {(Chance?.Text ?? (Measure.IsSkill ? "the skill" : "the attribute"))}{(Practises && Measure.IsSkill ? ", practised" : "")}";
}
