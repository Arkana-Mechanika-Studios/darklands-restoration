using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Rules;

/// <summary>A row of the alchemy screen: a formula the alchemist knows and how many batches of it to make.</summary>
public sealed class Batch(Formula formula)
{
    public Formula Formula { get; } = formula;

    public int Count { get; set; }
}

// orig: R033+0x0658 (1462:0658) draft (register-level diffs only); tests: CampAndSheetRulesTests
/// <summary>
/// The alchemist's bench (the alchemy screen's state): the formulas the member knows, the
/// party's ingredients still free, and brewing. Brewing records a <see cref="EventKinds.Brew"/>
/// event that ends when time next passes; its expiry handler makes the potions
/// (<see cref="EventExpiry.AlchemyResult"/>).
/// </summary>
public sealed class BrewingBench
{
    /// <summary>The ingredient items (0x48 Pure Gold … 0x5E Melancholic Base).</summary>
    public const int FirstIngredient = 0x48;
    public const int LastIngredient = 0x5E;

    private readonly GameState _s;
    private readonly int[] _stock;

    // orig: R033+0x0658: batch rows from known-recipes (3 bits per potion, in formula order), then R033+0x14E6, then the ingredient count
    /// <summary>
    /// Opens the bench: lists the member's formulas, takes back the member's unfinished brews
    /// (their batches are shown again and their ingredients return to the alchemist) and counts
    /// the ingredients the present members carry.
    /// </summary>
    public BrewingBench(GameState s, IReadOnlyList<Formula> formulas, int alchemist)
    {
        _s = s;
        Alchemist = alchemist;
        // a mod's new formulae (release 1.3 step R5c) follow the game's, as their numbers do
        var member = s.Party.Slot(alchemist);
        Batches = formulas.Where(f => member.KnowsFormula(f.Index)).OrderBy(f => f.Index).Select(f => new Batch(f)).ToList();
        TakeBackUnfinishedBrews();
        _stock = Brewing.IngredientsCarried(s);
    }

    public int Alchemist { get; }

    public IReadOnlyList<Batch> Batches { get; }

    /// <summary>How many of an ingredient are free (carried and not set aside for batches).</summary>
    public int Stock(int item) => item is >= 0 and < 256 ? _stock[item] : 0;

    // orig: R033+0x1334 (1462:1334) draft (bytes match)
    /// <summary>The party has the ingredients for one more batch.</summary>
    public bool HasIngredients(Formula f) => f.Ingredients.All(i => Stock(i.Item) >= i.Count);

    // orig: R033+0x125C (1462:125C) draft (bytes match)
    // C: the check stops at the first empty slot, the subtraction runs over all five (an empty slot subtracts 0 from item 0's count).
    /// <summary>Sets aside the ingredients of one batch; false (nothing set aside) when some are missing.</summary>
    public bool Reserve(Formula f)
    {
        if (!HasIngredients(f))
        {
            return false;
        }
        foreach (var i in f.Slots)
        {
            _stock[i.Item] -= i.Count;
        }
        return true;
    }

    /// <summary>
    /// Whether M (one batch more) may add a batch: the formula page's test as its last drawing left it (DS:8872), not as the stock is now.
    /// </summary>
    // orig: R033+0x094A stores R033+0x1334(formula)'s answer in DS:8872 while drawing the page; the page's keys (R033+0x0F6E) test DS:8872
    public bool MayAddBatch { get; private set; }

    /// <summary>The formula page's test of <paramref name="f"/>'s ingredients, kept for M (<see cref="MayAddBatch"/>); the answer.</summary>
    public bool CheckMayAddBatch(Formula f) => MayAddBatch = HasIngredients(f);

    /// <summary>Gives a batch's reserved ingredients back, one batch at a time, and leaves it at 0 batches.</summary>
    // orig: R033+0x14E6: k = count - x4 batches given back by R033+0x12EC each; x4 is never set by the screen (0), so all of them
    public void GiveBack(Batch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (var k = batch.Count; k > 0; k--)
        {
            Release(batch.Formula);
        }
        batch.Count = 0;
    }

    // orig: R033+0x12EC (1462:12EC) draft (bytes match)
    /// <summary>Frees the ingredients of one batch again.</summary>
    public void Release(Formula f)
    {
        foreach (var i in f.Ingredients)
        {
            _stock[i.Item] += i.Count;
        }
    }

    // orig: the chance of R033+0x094A and R033+0x1390 (both draft, register-level diffs)
    /// <summary>The chance of success of a batch row (<see cref="Brewing.SuccessChance"/>).</summary>
    public int Chance(Batch b)
    {
        var m = _s.Party.Slot(Alchemist);
        return Brewing.SuccessChance(m[Attribute.Intelligence], m[Skill.Alchemy], b.Formula.MysticNumber, _s.Party.PhilosophersStone, b.Count);
    }

    // orig: R033+0x1390 (1462:1390) draft (register-level diffs); tests: CampAndSheetRulesTests
    // C: the original calls event-refresh with nine arguments; the tenth, the tag it matches on and stores, is the key code that confirmed the brew (0x1F73 for s, 0x1F53 for S; the caller's saved SI, R033+0x060E), so two brews started with different keys are different events.
    // C: event-refresh extends a matching brew (same formula, place, owner, key) by 0 hours and keeps its old chance and batches.
    /// <summary>
    /// Brews the batches of a row: records the brew (ending at once, so the next passage of
    /// time completes it) and takes the ingredients from the party, the alchemist first.
    /// </summary>
    public void Brew(Batch b, int place, int key)
    {
        var log = _s.Events;
        log.Renew(Alchemist, _s.CurrentLocation, b.Count, EventKinds.Brew, b.Formula.Index, Chance(b),
            (int)ExpiryHandler.AlchemyResult, 0, (int)EventFlags.CallExpiryHandler, key);
        // C: event-refresh's return is not used: the place and risk go to events[latest-event]. With the log full (renew returns -1
        // C: without setting it) that is the last brew event its scan visited; latest-event -1 or 300 (no brew event at all, or
        // C: the scan ran past slot 299) points at events[-1]/[300], outside the table (the tail of text-slot-named[4] and the word after
        // C: the table: host memory, nothing written here).
        if (log[log.Last] is { } e)
        {
            e.Data1 = place;
            e.Data2 = b.Formula.Risk;
        }
        foreach (var i in b.Formula.Ingredients)
        {
            TakeFromParty(i.Item, i.Count * b.Count);
        }
    }

    // orig: R033+0x1630 (1462:1630) draft (bytes match)
    // C: members are visited first, 0, 1 ... first - 1, first + 1 ...; stack counts are unsigned bytes compared with the int still needed.
    /// <summary>
    /// Takes <paramref name="count"/> items of <paramref name="code"/>: the alchemist's packs
    /// first, then the others in order. Faithful quirk: after a stack is used up, the stack
    /// that moves into its place is skipped.
    /// </summary>
    private void TakeFromParty(int code, int count)
    {
        for (var k = 0; k < _s.Party.Slots.Count; k++)
        {
            var m = k == 0 ? Alchemist : k > Alchemist ? k : k - 1;
            if (_s.Party.OccupiedSlot(m) is not { } member)
            {
                continue;
            }
            for (var j = 0; j < member.Pack.Count; j++)
            {
                var st = member.Pack[j];
                if ((st.Code & 0xFFF) != code)
                {
                    continue;
                }
                if (st.Count > count)
                {
                    member.Pack[j] = st with { Count = st.Count - count };
                    return;
                }
                count -= st.Count;
                // BUG: the stack that slides into slot j is skipped (j still goes up), and whatever is still owed when the loop
                // ends is forgotten: a batch whose ingredient is spread over several stacks costs only part of it.
                Inventory.RemoveStack(_s, m, code);
            }
        }
    }

    // orig: R033+0x14E6 (1462:14E6) draft (bytes match)
    // C: the returned count is count x batches stored in an unsigned char (wraps above 255).
    /// <summary>The alchemist's brews not yet done: shown as batches again, ingredients back (quality 25), brew removed.</summary>
    public void TakeBackUnfinishedBrews()
    {
        var log = _s.Events;
        for (var i = 0; i < EventLog.Capacity; i++)
        {
            i = log.Next(EventKinds.Brew, i);
            if (i == -1)
            {
                break;
            }
            var e = log[i]!;
            if (e.Owner != Alchemist)
            {
                continue;
            }
            foreach (var b in Batches.Where(b => b.Formula.Index == e.Type))
            {
                b.Count = e.Extra;
                foreach (var ing in b.Formula.Ingredients)
                {
                    var d = _s.Item(ing.Item);
                    Inventory.AddStack(_s, Alchemist, new ItemStack(ing.Item, (byte)d.Type, 25, (byte)(ing.Count * e.Extra), (byte)d.Weight));
                }
            }
            log.Free(i);
        }
    }
}

// orig: the brewing rules of R033 and R036 (see each member)
/// <summary>Brewing rules used outside the alchemy screen.</summary>
public static class Brewing
{
    // orig: R033+0x094A and R033+0x1390 use a base of 100 for one or two batches. For larger batches, halve the count before dividing 100, discarding the remainder at each step.
    /// <summary>
    /// The chance of a brew of <paramref name="batches"/> batches: base 100 (100 / (batches / 2)
    /// for more than two) + Intelligence + Alchemy − the formula's mystic number + the
    /// philosopher's stone, kept in 0..99; 0 for no batches.
    /// </summary>
    public static int SuccessChance(int intelligence, int alchemy, int mysticNumber, int stone, int batches) =>
        batches == 0 ? 0 : Math.Clamp(BaseChance(batches) + intelligence + alchemy - mysticNumber + stone, 0, 99);

    /// <summary>The first term of the chance: 100, or 100 / (batches / 2) for more than two batches.</summary>
    public static int BaseChance(int batches) => batches > 2 ? 100 / (batches >> 1) : 100;

    // orig: the count of R033+0x0658 (1462:0658) draft: party[i].present, 0x48 <= id < 0x5f (unmasked), DS:E716[id & 0xfff] += qty
    /// <summary>How many of each ingredient (by item code) the present members carry (the brewing bench).</summary>
    public static int[] IngredientsCarried(GameState s)
    {
        var stock = new int[256];
        for (var i = 0; i < Party.MaxMembers; i++)
        {
            if (s.Party.OccupiedSlot(i) is { } m)
            {
                foreach (var st in m.Pack.Where(st => st.Code is >= BrewingBench.FirstIngredient and <= BrewingBench.LastIngredient))
                {
                    stock[st.Code & 0xFFF] += st.Count;
                }
            }
        }
        return stock;
    }

    /// <summary>
    /// How many of each ingredient the formula page counts: every party slot below the party size,
    /// even one whose member has left (status 0, the pack still in the slot), and the codes 0x48..0x5F.
    /// </summary>
    // orig: alchemy-data-load R033+0x17F6 (15D1:0106) matched. Sum each party inventory by item ID from 0x48 through 0x5F inclusive, starting at DS:E7A6 for ID 0x48.
    // C: DS:E7A6 has 0x17 entries (0x48..0x5E): the count of 0x5F (the first potion) is added to the word after it, DS:E7D4 = DS:E7D4, the
    // C: brewing bench's row, which the bench sets to 0 when it opens (R033+0x0000) before reading it; the formula page never shows it.
    public static int[] IngredientsOnTheFormulaPage(GameState s)
    {
        var stock = new int[256];
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            foreach (var st in s.Party.Slots[i].Pack.Where(st => st.Code is >= BrewingBench.FirstIngredient and <= BrewingBench.LastIngredient + 1))
            {
                stock[st.Code] += st.Count;
            }
        }
        return stock;
    }

    // orig: R036+0x191C (1462:191C) draft (bytes match)
    /// <summary>The batches of the member's first brew under way, 0 if none.</summary>
    public static int BatchesBrewing(GameState s, int member)
    {
        for (var i = 0; i < EventLog.Capacity; i++)
        {
            i = s.Events.Next(EventKinds.Brew, i);
            if (i == -1)
            {
                break;
            }
            if (s.Events[i]!.Owner == member)
            {
                return s.Events[i]!.Extra;
            }
        }
        return 0;
    }

    // orig: R036+0x1EC2 (1462:1EC2) draft (bytes match); tests: CampAndSheetRulesTests
    // BUG: all five ingredient slots are returned (FixUnbrewEmptyIngredientSlots).
    // BUG: the scan for the member's brews starts at the slot numbered as many as there are formulas (1462:1F71 `mov di, [bp - 8]`: the
    //   formula count the table loop of 1462:1F4A..1F6F added up is the scan's first slot), so a brew in a lower slot (every one in a
    //   game with fewer events than formulas) is never found: the brew goes on and its ingredients stay used (FixCallOffScansEveryEvent).
    /// <summary>
    /// Calls off the member's brews (a camp activity changes): each brew's ingredients return
    /// to the member at quality 25, one set per batch. Faithful quirk: all five ingredient slots
    /// are given back, so an empty slot adds an empty stack of item 0
    /// (<see cref="OriginalBehaviour.FixUnbrewEmptyIngredientSlots"/>). Faithful quirk: only brews in event slots from the number
    /// of formulas up are found (<see cref="OriginalBehaviour.FixCallOffScansEveryEvent"/>).
    /// </summary>
    public static void CallOff(GameState s, IReadOnlyList<Formula> formulas, int member)
    {
        // the bug's first slot is the game's own formula count: a mod's new formulae (release 1.3 step R5c) do not move it
        for (var i = s.Behaviour.FixCallOffScansEveryEvent ? 0 : Math.Min(formulas.Count, Character.FormulaCount); i < EventLog.Capacity; i++)
        {
            i = s.Events.Next(EventKinds.Brew, i);
            if (i == -1)
            {
                break;
            }
            var e = s.Events[i]!;
            if (e.Owner != member)
            {
                continue;
            }
            s.Events.Free(i);
            var formula = formulas.First(f => f.Index == e.Type);
            var slots = s.Behaviour.FixUnbrewEmptyIngredientSlots ? formula.Ingredients.ToList() : formula.Slots;
            for (var batch = 0; batch < e.Extra; batch++)
            {
                foreach (var ing in slots)
                {
                    var d = s.Item(ing.Item);
                    Inventory.AddStack(s, member, new ItemStack(ing.Item, (byte)d.Type, 25, (byte)ing.Count, (byte)d.Weight));
                }
            }
        }
    }

    // orig: event-delete(0x1D, -1, -1, -1, -1) in R036+0x082C (1462:082C) draft (bytes match)
    /// <summary>Leaving the camp: every brew not yet done is lost (its ingredients were used).</summary>
    public static void AbandonAll(GameState s) => s.Events.Remove(EventKinds.Brew, -1, -1, -1, -1);
}
