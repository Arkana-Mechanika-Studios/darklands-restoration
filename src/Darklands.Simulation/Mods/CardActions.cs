using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Simulation.Mods;

/// <summary>
/// Whom an item or saint action, or a test, is for: the leader, each present member, the first present member who has the item
/// (or any present member, for a test), or one member by the party's order (1 to 5 in mod.json, a slot 0 to 4 here).
/// </summary>
/// <param name="Slot">The member's slot for <see cref="WhoKind.Member"/>; unused otherwise.</param>
public sealed record CardWho(WhoKind Kind, int Slot = 0)
{
    public static readonly CardWho Leader = new(WhoKind.Leader);
    public static readonly CardWho Party = new(WhoKind.Party);
    public static readonly CardWho Anyone = new(WhoKind.Anyone);

    /// <summary>The word mod.json uses ("leader", "party", "anyone", or the member's number 1 to 5).</summary>
    public override string ToString() => Kind == WhoKind.Member ? (Slot + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : Kind.ToString().ToLowerInvariant();

    /// <summary>The present members it means, in party order: the leader; every present member; or the one member (none when absent).</summary>
    /// <remarks>For <see cref="WhoKind.Anyone"/> every present member, in party order: the caller takes the first that fits.</remarks>
    public IReadOnlyList<int> Members(GameState s) => Kind switch
    {
        WhoKind.Leader => [s.Party.LeaderIndex],
        WhoKind.Member => s.Party.OccupiedSlot(Slot) is null ? [] : [Slot],
        _ => PresentMembers(s),
    };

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
public abstract record CardAction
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
            foreach (var member in To.Members(s))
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
                    : From.Members(c.State).Select(m => Inventory.Take(c.State, m, Code)).DefaultIfEmpty(-1).First();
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
            foreach (var member in Who.Members(c.State))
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
            foreach (var member in Who.Members(c.State))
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
            foreach (var member in To.Members(c.State))
            {
                Saints.Learn(c.State, member, Saint);
            }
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
            return Who.Members(c.State).Any(m => Inventory.Count(c.State, m, Code) >= Count && Inventory.BestQuality(c.State, m, Code) >= Quality);
        }
    }

    /// <summary><c>knows</c>: a member knows saint <paramref name="Saint"/> (with <c>anyone</c>: any present member).</summary>
    public sealed record Knows(int Saint, CardWho Who) : CardTest
    {
        public override bool Holds(CardContext c) => Who.Members(c.State).Any(m => Saints.Knows(c.State, m, Saint));
    }

    /// <summary><c>not</c>: the opposite of one test.</summary>
    public sealed record Not(CardTest Test) : CardTest
    {
        public override bool Holds(CardContext c) => !Test.Holds(c);
    }
}
