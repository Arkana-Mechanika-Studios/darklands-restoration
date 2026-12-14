using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.World;
using static Darklands.Core.Characters.Attribute;
using static Darklands.Core.Characters.Skill;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Rules;

/// <summary>The saints' help (<see cref="SaintBook"/>), for prayers and card scripts.</summary>
public sealed class SaintEffects : ISaintEffects
{
    public static readonly SaintEffects Instance = new();

    // orig: saint-handler-tables[s](who, x, 8) R136+0xAFC7 via R039 seg 165C (see SaintBook); x (the favor) is unused by every help
    public void Help(GameState state, int who, int saint, int favor) => SaintBook.Help(state, who, saint);
}

/// <summary>
/// What each of the 136 saints does when a prayer reaches them: the "help" (what = 8) of the
/// game's saint functions. Mostly boosts of attributes and skills for about a day, healing,
/// standing in a city, and a few gifts of their own. Each saint's help is a list of boons
/// granted in order, so the random draws come in the original order.
/// </summary>
/// <remarks>
/// <para>A boost "a..b" adds a + rnd(b − a + 1) points (<see cref="MemberRules.RaiseAttributeTemporarily"/>,
/// <see cref="MemberRules.RaiseSkillTemporarily"/>: skill boosts are reported only with the
/// "saintly changes" option). Standing changes go to the current location, or in the open
/// country to the city nearest to the party (<see cref="LocationRules.AdjustReputation"/>); with a
/// list of places, only there.</para>
/// <para>Faithful details: some saints take as well as give (St.Columba, St.John Chrysostom and
/// St.Reinold lower Perception or Charisma for a day, St.Giles lowers Agility and the weapon
/// skills, St.Paul and St.Peter halve Intelligence or Perception for a day, St.Giles of Portugal
/// costs a point of Strength and of Virtue for good); St.Januarius does nothing; St.Edward the
/// Confessor raises everybody's Virtue to 20 and takes a quarter of the purse; St.Alexis gives a
/// penniless party 3..9 groschen; St.Dorothy of Montau gives a long sword to a member without
/// an edged weapon.</para>
/// </remarks>
// orig: the 138 saint functions R039+0x1FD4 .. R039+0x986A (case 8 of each; one per Table row,
//   coordinate R039+0x1FA0+offset, linked 165C:offset) matched;
//   called through saint-handler-tables R136+0xAFC7 (the table order = saint order, checked by Oracle:saints.json);
//   tests: SaintBookTests, Oracle:saints.json
// C: every boost is `stat-temporary-boost/skill-temporary-drop(who, k, roll-below(n) + m, h)`: the one random draw in
//   the arguments is made before the callee runs (which draws again for the duration), so the order of
//   draws is the statement order; the other arguments are constants (MSC's right-to-left evaluation
//   changes nothing here).
// C: the accessors the saints call (stat-temporary-boost, skill-temporary-drop, heal-attribute-percent, give-one-item-form, item-tally-by-flags ...)
//   resolve who = -1 (a prayer "for the party", DS:89EA = -1) to the leader; the saint bodies that index the
//   records themselves do not: party[-1].f03 is DS:9BEC (in the menu-item records, 0) so the "man" branch is
//   taken, party[-1].f41 is DS:9C2A (the high byte of the UI word DS:9C29: no member's charms change) and
//   saints-learned[-1] is member 4's formula bytes 2..21 (IfWoman, SetCharm, AddCharm, Teach).
// C: gear-bonus-sums R029+0x0792 does not resolve -1 either (its slot-item reads party[-1]): EquippedWeaponSkills.
// DORMANT: R039+0x9578 and R039+0x97B2 are saint functions that saint-handler-tables does not list
//   (Unlisted below); `what` outside 0..8 returns t[what] past the 7-entry table (stack garbage) — no
//   caller passes it.
public static class SaintBook
{
    /// <summary>
    /// One part of a saint's help, granted to member <c>who</c> (a slot 0..4, the leader for −1);
    /// <c>asGiven</c> is the <c>who</c> the prayer passed (−1 for a prayer for the party), which the
    /// saint functions use as it is where they index the member records themselves.
    /// </summary>
    public delegate void Boon(GameState s, int who, int asGiven);

    /// <summary>A saint's help and the original function it comes from (its coordinate <c>R039+0xPPPP</c>).</summary>
    public sealed record SaintHelp(string Original, Boon[] Boons)
    {
        /// <summary>The function's offset in its segment (linked address 165C:offset): payload − (165C − 1462) × 16.</summary>
        public int Offset => Convert.ToInt32(Original[(Original.IndexOf("0x", StringComparison.Ordinal) + 2)..], 16) - (0x165C - 0x1462) * 16;

        /// <summary>The atlas coordinate: R039, payload (165C − 1462) × 16 + offset.</summary>
        public string Coordinate => Original;
    }

    /// <summary>The saints St.Cosmas and St.Damian teach each other.</summary>
    private const int Cosmas = 27;
    private const int Damian = 30;

    /// <summary>The long sword (item code 3) and the item kind bit of edged weapons.</summary>
    private const int LongSword = 3;
    private const uint EdgedWeapon = 0x1;

    /// <summary>Saint <paramref name="saint"/> helps member <paramref name="who"/> (−1 the leader).</summary>
    public static void Help(GameState s, int who, int saint)
    {
        // C: a mod's new saint (release 1.3 step R5b) helps as its base does: the row of the game saint it names (its origin)
        Grant(s, s.Party.Resolve(who), who, Table[s.Data.SaintOrigin(saint)].Boons);
    }

    /// <summary>The saint's help and its original function.</summary>
    public static SaintHelp Of(int saint) => Table[saint];

    // ---- the boons ------------------------------------------------------------------

    /// <summary>An attribute raised by <paramref name="least"/>..<paramref name="most"/> points for a day.</summary>
    // orig: stat-temporary-boost(who, k, roll-below(n) + m, 0x18) R029+0x4C04
    private static Boon Boost(Attribute a, int least, int most) => (s, who, _) =>
        MemberRules.RaiseAttributeTemporarily(s, who, (int)a, s.Random.Below(most - least + 1) + least, 24);

    /// <summary>A skill raised by <paramref name="least"/>..<paramref name="most"/> points for <paramref name="hours"/> (24; St.Barbara 5 and 10).</summary>
    // orig: skill-temporary-drop(who, k, roll-below(n) + m, h) R029+0x4B08 (a misnomer; it raises)
    private static Boon Boost(Skill k, int least, int most, int hours = 24) => (s, who, _) =>
        MemberRules.RaiseSkillTemporarily(s, who, (int)k, s.Random.Below(most - least + 1) + least, hours);

    /// <summary>The seven weapon skills in order 0..6, each raised by <paramref name="least"/>..<paramref name="most"/>.</summary>
    private static Boon[] AllWeapons(int least, int most) =>
        [.. Enumerable.Range((int)EdgedWeapons, 7).Select(k => Boost((Skill)k, least, most))];

    /// <summary>A skill raised by rnd 4 + Virtue / 5 + 1 (St.John Climacus).</summary>
    // C: roll-below(4) + member-ability(who, 9) / 5 + 1 — member-ability draws nothing, so the evaluation order does
    //   not matter; Virtue is read afresh for each skill (none of the boosted skills is Virtue).
    private static Boon VirtueBoost(Skill k) => (s, who, _) =>
        MemberRules.RaiseSkillTemporarily(s, who, (int)k, s.Random.Below(4) + MemberRules.Skill(s, who, (int)Virtue) / 5 + 1, 24);

    /// <summary>An attribute lowered by <paramref name="least"/>..<paramref name="most"/> points for a day.</summary>
    // C: written -(roll-below(n) - 0xfffb): 0xfffb is an unsigned int, so the sum is computed modulo 2^16 and
    //   passed as int: -(rnd + 5), a penalty (the header comments of R039 seg 165C omit these).
    private static Boon Lower(Attribute a, int least, int most) => (s, who, _) =>
        MemberRules.RaiseAttributeTemporarily(s, who, (int)a, -(s.Random.Below(most - least + 1) + least), 24);

    /// <summary>An attribute lowered by half its maximum for a day.</summary>
    // C: -(member-stat-cap(who, k) / 2), signed division of a non-negative maximum.
    private static Boon LowerByHalf(Attribute a) => (s, who, _) =>
        MemberRules.RaiseAttributeTemporarily(s, who, (int)a, -(MemberRules.AttributeMaximum(s, who, (int)a) / 2), 24);

    /// <summary>Heals <paramref name="percent"/> % of what the attribute lacks of its maximum.</summary>
    // orig: heal-attribute-percent R029+0x08F2
    private static Boon Heal(Attribute a, int percent) => (s, who, _) => MemberRules.HealAttribute(s, who, (int)a, percent);

    /// <summary>The skills of the equipped weapons raised by <paramref name="least"/>..<paramref name="most"/> for a day.</summary>
    // orig: gear-bonus-sums R029+0x0792
    private static Boon WeaponSkills(int least, int most) => (s, who, given) =>
        EquippedWeaponSkills(s, who, given, s.Random.Below(most - least + 1) + least);

    /// <summary>A fixed weapon-skill boost (St.Michael: 20, no random draw).</summary>
    private static Boon WeaponSkillsBy(int points) => (s, who, given) => EquippedWeaponSkills(s, who, given, points);

    /// <summary>The equipped weapons' skills lowered (St.Giles: −(rnd 10 + 15), the unsigned-constant form as in <see cref="Lower"/>).</summary>
    private static Boon LowerWeaponSkills(int least, int most) => (s, who, given) =>
        EquippedWeaponSkills(s, who, given, -(s.Random.Below(most - least + 1) + least));

    /// <summary>gear-bonus-sums for the member as given: the points are drawn by the saint body before the call either way.</summary>
    // orig: R029+0x0792 passes who as it is to slot-item (thunk 09C0:1E9B -> R031+0x5D06), which does not resolve -1: it reads
    //   the record before the members' (weapon type DS:9C26, missile type DS:9BF7, pack count DS:9C53) and the pack bytes before
    //   the pack table (2E38:FEC0).
    // BUG: so for a prayer for the party (-1) the weapon-skill boost reaches nobody (FixSaintWeaponSkillsForParty: the leader's weapons).
    // DIVERGENCE (undefined-memory): DS:9C26 is the menu bar's keyboard mode and DS:9C53 its last sub-menu's text column (MenuBar); until a sub-menu
    //   has been opened the count (the low byte of DS:9C53, signed; root 0000:0000 sets it) is 0 and both lookups return -1 (as
    //   in the oracle's states). Afterwards R031+0x5D06 scans the records
    //   2E38:FEC0 + 6i (= DS:C0A0 + 6i, BSS) for type DS:9C26 (0/1; missile: DS:9BF7) and quality
    //   DS:9C2D (missile: DS:9C2F), returning the word at DS:C09E + 6i (first exact match, else the last type match; DS:99EB = i).
    //   DS:C09E..C3F3 are battle and battlefield-generation work variables left from the session's last battle (not saved; the
    //   word DS:C105 is a DOS segment), and DS:9C2D is the segment word of an "alc mem" buffer (R033+0x00CC, R033+0x185E,
    //   R036+0x1F12). What is found (and the item record R029+0x0792 then reads) depends on DOS memory and the session's past,
    //   not on the game's state: not modelled, here never a weapon.
    private static void EquippedWeaponSkills(GameState s, int who, int given, int points)
    {
        if (given == Who.Leader && !s.Behaviour.FixSaintWeaponSkillsForParty)
        {
            return;
        }
        MemberRules.BoostEquippedWeaponSkills(s, who, points);
    }

    /// <summary>
    /// The standing changes by <paramref name="a"/>/<paramref name="b"/> here, or at the city
    /// nearest to the party, if that place is one of <paramref name="places"/> (none: anywhere).
    /// </summary>
    // orig: what = location-now == -1 ? closest-city(party-map-column, party-map-row) : location-now; [switch (what) case ...:]
    //   place-standing-adjust(what, a, b) (19d0, LocationRules.AdjustReputation), repeated inline in the saint functions
    private static Boon Standing(int a, int b, params int[] places) => (s, _, _) =>
    {
        var where = s.CurrentLocation == GameState.Wilderness
            ? LocationRules.NearestCity(s, s.MapPosition.X, s.MapPosition.Y)
            : s.CurrentLocation;
        if (places.Length == 0 || places.Contains(where))
        {
            LocationRules.AdjustReputation(s, where, a, b);
        }
    };

    /// <summary>The standing changes only while the party is at <paramref name="place"/> itself (St.Stephen).</summary>
    // orig: if (location-now == 0x55) place-standing-adjust(location-now, 15, 0x19)
    private static Boon StandingOnlyAt(int place, int a, int b) => (s, _, _) =>
    {
        if (s.CurrentLocation == place)
        {
            LocationRules.AdjustReputation(s, place, a, b);
        }
    };

    /// <summary>The standing here changes when the member carries an item of the kinds <paramref name="mask"/> (St.Cecilia).</summary>
    // orig: if (item-tally-by-flags(who, 0x20000000L)) place-standing-adjust(location-now, 0x14, 0x3c)
    // C: in the open country location-now is -1: place-standing-adjust reads the null record locations[-1], draws its chance and writes nothing.
    // orig: R039+0x2FC4
    // BUG: so St.Cecilia called on in the open country raises no town's standing: the other saints' standing goes to the nearest
    //   city there (R039+0x2FC4 passes location-now as it is) (FixSaintStandingInOpenCountry).
    private static Boon StandingHereIfCarrying(uint mask, int a, int b) => (s, who, _) =>
    {
        if (Inventory.CountWithFlags(s, who, mask) != 0)
        {
            var where = s.CurrentLocation == GameState.Wilderness && s.Behaviour.FixSaintStandingInOpenCountry
                ? LocationRules.NearestCity(s, s.MapPosition.X, s.MapPosition.Y)
                : s.CurrentLocation;
            LocationRules.AdjustReputation(s, where, a, b);
        }
    };

    /// <summary>
    /// St.John Nepomuk: in Prague (0x46) the standing changes by 15/25; elsewhere by 10/20 when
    /// the place (or the nearest city) is one of the Bohemian ones (Prague included, which only
    /// the nearest-city case can reach).
    /// </summary>
    // orig: if (location-now == 0x46) place-standing-adjust(u, 15, 0x19); else { what = ...; switch (what) { case 0x44..0x47,
    //   0x49, 0x4a: place-standing-adjust(what, 10, 0x14); } } (R039+0x619A)
    // BUG: in Prague the standing goes to u, a local the function never sets (165C:42D4 pushes [bp-2]; its frame's other words
    //   are the what-table), not to Prague: Prague's own standing never changes by this saint.
    // DIVERGENCE: u is whatever the stack slot holds: for a prayer for the party (R034+0x0000) the return offset 0x0C84 that
    //   roll-below's call of rand left there, so place-standing-adjust reads the far pointer at locations + 4 * 0x0C84, past the
    //   414 places, draws its chance and may write a word through it (memory not modelled); here Prague's own standing changes.
    private static readonly Boon PragueStanding = (s, who, _) =>
    {
        const int prague = 0x46;
        if (s.CurrentLocation == prague)
        {
            LocationRules.AdjustReputation(s, prague, 15, 25);
        }
        else
        {
            Standing(10, 20, 0x44, 0x45, prague, 0x47, 0x49, 0x4A)(s, who, who);
        }
    };

    /// <summary>A day's travel blessing for the party (renewed while it is on water).</summary>
    // orig: event-create(-2, 0, 0x63, 0x4b, 0, 0, 9, 0x18, 1, 0) R029+0x2C4E
    // C: the meaning of kind 0x4B (EventKinds.TravelBlessing) is a guess from its expiry handler.
    private static readonly Boon TravelBlessing = (s, _, _) =>
        s.Events.Create(Who.Everybody, 0, 0x63, EventKinds.TravelBlessing, 0, 0, (int)ExpiryHandler.RenewTravelBlessing, 24, 1, 0);

    /// <summary>The party's event of <paramref name="kind"/> here for <paramref name="hours"/>.</summary>
    // orig: event-here-test(kind, hours)
    private static Boon EventHere(int kind, int hours) => (s, _, _) => s.Events.CreateHere(kind, hours);

    /// <summary>The help depends on whether the member is a woman (record byte +0x03).</summary>
    // orig: if (party[who].f03 == 0) ... else ...
    // C: +0x03 is taken as "is a woman" as elsewhere in the port (party-able-total counts it).
    // C: who as given: party[-1].f03 is DS:9BEC, inside the menu-item records, 0 unless the menu code stored there: the f03 == 0 branch.
    private static Boon IfWoman(Boon[] woman, Boon[] man) => (s, who, given) =>
        Grant(s, who, given, given != Who.Leader && s.Party.Slot(who).IsFemale ? woman : man);

    /// <summary>The help comes only while an able woman is in the party (St.Agnes; her chance needs one too).</summary>
    // orig: if (party-able-total()) { ... } R029+0x007C
    private static Boon IfAbleWomen(Boon[] boons) => (s, who, given) =>
    {
        if (PartyQueries.AbleWomen(s) != 0)
        {
            Grant(s, who, given, boons);
        }
    };

    private static void Grant(GameState s, int who, int given, Boon[] boons)
    {
        foreach (var boon in boons)
        {
            boon(s, who, given);
        }
    }

    /// <summary>The member learns another saint.</summary>
    // orig: saints-learned[who][3] |= 2 (bit 30, St.Damian) / |= 0x10 (bit 27, St.Cosmas): bits are MSB-first
    // C: who as given: for -1 the bit goes to member 4's formula byte 5 (Saints.Learn).
    private static Boon Teach(int saint) => (s, _, given) => Saints.Learn(s, given, saint);

    /// <summary>The member's battle charms keep their low nibble and get <paramref name="high"/> as the high one.</summary>
    // orig: party[who].f41 = (party[who].f41 & 0xf) - 0x60
    // C: computed as int and stored into a char: (low nibble − 0x60) mod 256 = low nibble + 0xA0.
    // C: who as given: party[-1].f41 is DS:9C2A, the high byte of the UI word DS:9C29 (not modelled): no member changes.
    // C: the only charm St.Charity, St.Erasmus and St.Pantaleon give (their rows have the BUG marker).
    private static Boon SetCharm(int high) => (s, _, given) =>
    {
        if (given == Who.Leader)
        {
            return;
        }
        var m = s.Party.Slot(given);
        m.BattleCharms = (byte)(m.BattleCharms & 0x0F | high);
    };

    /// <summary>Adds to the member's battle charms byte (St.Dunstan 1, St.Patrick 2).</summary>
    // orig: party[who].f41++ / party[who].f41 += 2
    // C: a char: wraps at 256; the carry runs into the high nibble.
    // C: who as given: for -1 the byte is DS:9C2A (see SetCharm): no member changes.
    // C: St.Dunstan's and St.Patrick's help (their rows have the BUG marker).
    private static Boon AddCharm(int points) => (s, _, given) =>
    {
        if (given == Who.Leader)
        {
            return;
        }
        var m = s.Party.Slot(given);
        m.BattleCharms = (byte)(m.BattleCharms + points);
    };

    // ---- The Fixed rules' day-long protections (F-1 set 1b: DayProtections). Not in the original. ----

    /// <summary>The original's help, or the Fixed rules' when <paramref name="on"/> says so for the game's rules.</summary>
    private static Boon Either(Func<OriginalBehaviour, bool> on, Boon original, Boon fixedHelp) =>
        (s, who, given) => (on(s.Behaviour) ? fixedHelp : original)(s, who, given);

    // the one prayed for: the member the prayer names (the leader when it names none)
    private static int PrayedFor(GameState s, int who, int given) => s.Party.Resolve(given == Who.Leader ? who : given);

    /// <summary>Fire protection for every present member for about a day: <paramref name="prayedFor"/> for the one prayed for, <paramref name="others"/> for the rest.</summary>
    private static Boon FireForTheParty(int saint, int prayedFor, int others) => (s, who, given) =>
    {
        var one = PrayedFor(s, who, given);
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (s.Party.OccupiedSlot(i) is not null)
            {
                DayProtections.Start(s, i, DayProtections.SaintFire + saint, i == one ? prayedFor : others);
            }
        }
    };

    /// <summary>A day's protection of <paramref name="type"/> for every present member.</summary>
    private static Boon ForTheParty(int type, int value) => (s, _, _) =>
    {
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (s.Party.OccupiedSlot(i) is not null)
            {
                DayProtections.Start(s, i, type, value);
            }
        }
    };

    /// <summary>A day's protection of <paramref name="type"/> for the one prayed for.</summary>
    private static Boon ForTheOnePrayedFor(int type, int value) => (s, who, given) => DayProtections.Start(s, PrayedFor(s, who, given), type, value);

    /// <summary>St. Pantaleon in the Fixed rules: fire 30 and +1 armour against the four animals, for the party, about a day.</summary>
    private static readonly Boon PantaleonsHelp = (s, who, given) =>
    {
        FireForTheParty(103, 30, 30)(s, who, given);
        ForTheParty(DayProtections.AnimalArmour, 1)(s, who, given);
    };

    // ---- F-1 set 2 (the user's decisions of 2026-11-27): the saints' help as their texts say. Not in the original. ----

    // Nancy, St.Nicholas's place (location 0x59: record 89 of DARKLAND.LOC)
    private const int Nancy = 0x59;

    /// <summary>No help (the original's side of a gift only the Fixed rules give).</summary>
    private static readonly Boon None = (_, _, _) => { };

    /// <summary>All of <paramref name="boons"/> in turn (as one boon).</summary>
    private static Boon All(params Boon[] boons) => (s, who, given) =>
    {
        foreach (var b in boons)
        {
            b(s, who, given);
        }
    };

    /// <summary>
    /// Heals an attribute by <paramref name="least"/>..<paramref name="most"/> points, up to its maximum and never above it (an
    /// attribute already at or above the maximum is left as it is): "healing only" (St. Anthony). No event: nothing is taken back.
    /// </summary>
    private static Boon HealBy(Attribute a, int least, int most) => (s, who, _) =>
    {
        var points = s.Random.Below(most - least + 1) + least;
        var m = s.Party.Slot(who);
        var max = m.AttributeMaximums[(int)a];
        if (m.Attributes[(int)a] < max)
        {
            m.Attributes[(int)a] = Math.Min(m.Attributes[(int)a] + points, max);
        }
    };

    // St. Dismas's skills in the original (R039+0x3C92)
    private static readonly Boon[] DismasSkills =
        [Boost(Woodwise, 10, 19), Boost(Streetwise, 20, 39), Boost(Artifice, 20, 39), Boost(Agility, 10, 19), Boost(Stealth, 10, 19)];

    /// <summary>
    /// St. Dismas as his text says: the one prayed for gets his five skills as in the original (the same draws, in the same order),
    /// every other present member Woodwise, Agility and Stealth (own draws, slot order), then the one prayed for Charisma and Speak
    /// Common +6..11.
    /// </summary>
    private static readonly Boon DismasForTheParty = (s, who, given) =>
    {
        var one = PrayedFor(s, who, given);
        foreach (var b in DismasSkills)
        {
            b(s, one, one);
        }
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (i != one && s.Party.OccupiedSlot(i) is not null)
            {
                Boost(Woodwise, 10, 19)(s, i, i);
                Boost(Agility, 10, 19)(s, i, i);
                Boost(Stealth, 10, 19)(s, i, i);
            }
        }
        Boost(Charisma, 6, 11)(s, one, one);
        Boost(SpeakCommon, 6, 11)(s, one, one);
    };

    /// <summary>St. Christopher's travel: a week in which an overland step takes 2/3 of its time (DayProtections.ChristopherTravel).</summary>
    private static readonly Boon ChristophersTravel = (s, who, given) =>
        DayProtections.Start(s, PrayedFor(s, who, given), DayProtections.ChristopherTravel, 1, 168);

    /// <summary>
    /// St. Eustace in the Fixed rules (after Riding and Woodwise): Edged, Polearms, Thrown, Bows and Mechanical Missile +15..29, and a week of
    /// faster steps through woods (DayProtections.EustaceTravel).
    /// </summary>
    private static readonly Boon EustacesHelp = (s, who, given) =>
    {
        foreach (var k in new[] { EdgedWeapons, Polearms, ThrownWeapons, Bows, MissileDevices })
        {
            Boost(k, 15, 29)(s, who, given);
        }
        DayProtections.Start(s, PrayedFor(s, who, given), DayProtections.EustaceTravel, 1, 168);
    };

    /// <summary>The standing +<paramref name="a"/>/<paramref name="b"/> here (the nearest city in the open country) if that city has a monastery or a university.</summary>
    private static Boon StandingAtLearning(int a, int b) => (s, _, _) =>
    {
        var where = s.CurrentLocation == GameState.Wilderness
            ? LocationRules.NearestCity(s, s.MapPosition.X, s.MapPosition.Y)
            : s.CurrentLocation;
        if (where is >= 0 and < Location.CityCount
            && (s.Data.LoadCity(where).Contents & (int)(CityContents.Monastery | CityContents.University)) != 0)
        {
            LocationRules.AdjustReputation(s, where, a, b);
        }
    };

    /// <summary>St.Polycarp: every present member gets the charm 0xB (high nibble) at a strength of 90.</summary>
    // orig: for (i = 0; i < 5; i++) if (party[i].status) { f41 = (f41 & 0xf) - 0x50; f10 = 0x5a; }
    private static readonly Boon FirewallForAll = (s, _, _) =>
    {
        foreach (var m in s.Party.Occupied)
        {
            m.BattleCharms = (byte)(m.BattleCharms & 0x0F | 0xB0);
            m.CharmStrength = 90;
        }
    };

    /// <summary>St.Crispin: the body and limb armour of every present member gain 10 quality.</summary>
    // orig: for (i = 0; i < 5; i++) if (party[i].status) { party[i].f3b += 10; party[i].f3c += 10; }
    // C: +0x3b/+0x3c are the signed char qualities of the vital and limb armour (also when none is worn):
    //   125 + 10 wraps to −121.
    // C: St.Crispin's row has the BUG marker.
    private static readonly Boon MendArmor = (s, _, _) =>
    {
        foreach (var m in s.Party.Occupied)
        {
            m.VitalArmor = m.VitalArmor with { Quality = (sbyte)(m.VitalArmor.Quality + 10) };
            m.LimbArmor = m.LimbArmor with { Quality = (sbyte)(m.LimbArmor.Quality + 10) };
        }
    };

    /// <summary>St.Alexis: a party with no florins and no groschen gets 3..9 groschen (its pfennigs stay).</summary>
    // orig: if (party-purse.fl == 0 && party-purse.gr == 0) party-purse.gr = roll-below(7) + 3
    private static readonly Boon AlmsForThePenniless = (s, _, _) =>
    {
        if (s.Party.Purse is { Florins: 0, Groschen: 0 })
        {
            s.Party.Purse = s.Party.Purse with { Groschen = (short)(s.Random.Below(7) + 3) };
        }
    };

    /// <summary>St.Dorothy of Montau: a member who carries no edged weapon gets a long sword.</summary>
    // orig: if (!item-tally-by-flags(who, 1L)) give-one-item-form(who, 3)
    private static readonly Boon SwordForTheUnarmed = (s, who, _) =>
    {
        if (Inventory.CountWithFlags(s, who, EdgedWeapon) == 0)
        {
            Inventory.Add(s, who, LongSword);
        }
    };

    /// <summary>
    /// St.Edward the Confessor: every present member's Virtue is raised to at least 20; then
    /// (when anyone is present) the purse loses a quarter of its pfennig total.
    /// </summary>
    // orig: for (flag = i = 0, p = party; p < party + 5; i++, p++) if (p->status) { if (member-ability(i, 9) < 0x14)
    //   ability-assign(i, 9, 0x14); flag = 1; } if (flag) purse-subtract-parts(&party-purse, 0, 0, (unsigned)purse-in-pfennigs(&party-purse) >> 2)
    // C: purse-in-pfennigs returns a long; the (unsigned) cast keeps its low 16 bits before the shift, so a purse
    //   of 65536 pfennigs or more loses a quarter of the remainder only.
    // BUG: R039+0x4375..0x4394 shifts only AX of purse-in-pfennigs (root 1367:00F2, DX:AX) right by two (`shr ax,2` at R039+0x4384) and
    //   pays that: the quarter wraps at 65536 pfennigs (about 273 florins), a larger purse pays far less than a quarter.
    //   Fixed (FixEdwardPurse): a true quarter of the whole purse from its 32-bit pfennig total (the purse is set from the total, not
    //   subtracted in 16-bit pfennigs, which wraps from 32768), and only when at least one member's Virtue was raised, as the manual
    //   ties the cost to the raising. Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 3).
    private static readonly Boon VirtueForAllAtAPrice = (s, _, _) =>
    {
        var anyone = false;
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (s.Party.Slots[i].OccupiesSlot)
            {
                if (MemberRules.Skill(s, i, (int)Virtue) < 20)
                {
                    MemberRules.SetSkill(s, i, (int)Virtue, 20);
                }
                anyone = true;
            }
        }
        if (anyone)
        {
            s.Party.Purse = s.Party.Purse.Subtract(0, 0, (ushort)s.Party.Purse.TotalPfennigs >> 2);
        }
    };

    /// <summary>
    /// St.Edward in the Fixed rules (FixEdwardPurse): the same Virtue raising; the price is a true quarter of the whole purse (its 32-bit pfennig
    /// total less a quarter, rounded down), paid only when at least one member's Virtue was raised.
    /// </summary>
    private static readonly Boon VirtueForAllAtATrueQuarter = (s, _, _) =>
    {
        var raised = false;
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (s.Party.Slots[i].OccupiesSlot && MemberRules.Skill(s, i, (int)Virtue) < 20)
            {
                MemberRules.SetSkill(s, i, (int)Virtue, 20);
                raised = true;
            }
        }
        var total = s.Party.Purse.TotalPfennigs;
        if (raised && total > 0)
        {
            var left = total - total / 4;
            s.Party.Purse = new Money((short)(left / (Money.GroschenPerFlorin * Money.PfennigsPerGroschen)),
                (short)(left / Money.PfennigsPerGroschen % Money.GroschenPerFlorin), (short)(left % Money.PfennigsPerGroschen));
        }
    };

    /// <summary>St.Giles of Portugal: a point of current Strength (rest restores it) and a point of Virtue.</summary>
    // orig: raise-attribute-by(who, 1, -1); raise-skill-by(who, 9, -1) (the Virtue loss is reported like any skill change)
    private static readonly Boon Penance = (s, who, _) =>
    {
        MemberRules.AddAttribute(s, who, (int)Strength, -1);
        MemberRules.AddSkill(s, who, (int)Virtue, -1);
    };

    /// <summary>St.Raymond Lull: an attribute below 9 is set to 9.</summary>
    // orig: if (member-stat(who, k) < 9) stat-assign(who, k, 9)
    private static Boon RaiseToNine(Attribute a) => (s, who, _) =>
    {
        if (MemberRules.Attribute(s, who, (int)a) < 9)
        {
            MemberRules.SetAttribute(s, who, (int)a, 9);
        }
    };

    /// <summary>St.Matthew: the standing with the Fugger and with the Medici bankers each rise by 20..39.</summary>
    // orig: DS:4BB6 += roll-below(0x14) + 0x14; DS:4BB8 += roll-below(0x14) + 0x14 (DS:4BB6 read by $fugge00, DS:4BB8 by $Medic00)
    // C: 16-bit ints: they wrap at 32767.
    private static readonly Boon BankersFavor = (s, _, _) =>
    {
        s.FuggerStanding = (short)(s.FuggerStanding + s.Random.Below(20) + 20);
        s.MediciStanding = (short)(s.MediciStanding + s.Random.Below(20) + 20);
    };

    // ---- the table ------------------------------------------------------------------

    /// <summary>
    /// Saint functions the game's table does not list (their table values: feast day 206, class 7,
    /// favor 27..52, Virtue 19, base 35; and feast day 244, class 5, favor 25..60, Virtue 31, base 23).
    /// </summary>
    // DORMANT: no saint number reaches them (saint-handler-tables lists R039+0x7D0C for St.Paul the Simple, whose
    //   table values R039+0x9578 duplicates, and nothing at all for R039+0x97B2). Kept for completeness.
    public static readonly SaintHelp[] Unlisted =
    [
        new("R039+0x9578", [Heal(Strength, 10), Boost(SpeakCommon, 20, 39), Boost(SpeakLatin, 10, 19), Boost(ReadWrite, 40, 79),
            Boost(Charisma, 8, 15), Boost(Endurance, 5, 9)]),
        new("R039+0x97B2", [Heal(Endurance, 50), Heal(Strength, 100), Boost(Religion, 8, 15), Boost(Healing, 12, 23)]),
    ];

    /// <summary>Each saint's help with its original function, in saint order (DARKLAND.LST, saint-handler-tables).</summary>
    private static readonly SaintHelp[] Table =
    [
        // 0 St.Adrian
        // orig: R039+0x1FD4
        // BUG: the text (DARKLAND.SNT) gives Endurance as "healing only"; the code raises it for a day (stat-temporary-boost), past its
        // maximum when unhurt, and takes it back when the day ends (so do St.Agatha and St.Anthony).
        new("R039+0x1FD4", [Boost(Endurance, 8, 15), Boost(Charisma, 6, 11), .. AllWeapons(15, 29)]),
        // 1 St.Agatha
        // orig: R039+0x2130
        // BUG: Endurance "healing only" by the text (DARKLAND.SNT), a day's boost in the code (see St.Adrian).
        new("R039+0x2130", [IfWoman([Boost(Endurance, 12, 23)], [Boost(Endurance, 6, 11)]), Boost(Charisma, 6, 11)]),
        // 2 St.Agnes
        new("R039+0x21EC", [IfAbleWomen([Standing(10, 20), Boost(Charisma, 10, 29)])]),
        // 3 St.Aidan
        new("R039+0x22AC", [Boost(Woodwise, 25, 29)]),
        // 4 St.Albert the Great
        new("R039+0x232E", [Boost(Intelligence, 8, 15), Boost(Perception, 6, 11), Boost(Alchemy, 30, 44), Boost(SpeakLatin, 15, 29),
            Boost(ReadWrite, 15, 29)]),
        // 5 St.Alcuin
        new("R039+0x241E", [Boost(Intelligence, 6, 11), Boost(SpeakLatin, 20, 39), Boost(ReadWrite, 20, 39)]),
        // 6 St.Alexis
        new("R039+0x24D6", [Standing(10, 20), Boost(Charisma, 6, 11), AlmsForThePenniless]),
        // 7 St.Andrew
        new("R039+0x25A4", [Boost(Endurance, 6, 11), Boost(Charisma, 8, 15)]),
        // 8 St.Andrew the Tribune
        new("R039+0x2642", [Boost(EdgedWeapons, 15, 29), Boost(ImpactWeapons, 15, 29), Boost(Polearms, 15, 29), Boost(ThrownWeapons, 15, 29),
            Boost(Bows, 15, 29)]),
        // 9 St.Anthony
        // orig: R039+0x2732
        // BUG: Strength and Endurance "healing only" by the text (DARKLAND.SNT), a day's boost of each in the code (see St.Adrian).
        //   Fixed (FixAnthonyHealingOnly): the same draws heal, up to the maximum and never above it, nothing taken back; the rest
        //   as the original. Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 2; the same reading serves St. Adrian,
        //   St. Agatha, St. Apollinarius and St. Edward when their rows come).
        new("R039+0x2732", [Either(b => b.FixAnthonyHealingOnly, Boost(Endurance, 4, 9), HealBy(Endurance, 4, 9)),
            Either(b => b.FixAnthonyHealingOnly, Boost(Strength, 5, 10), HealBy(Strength, 5, 10)), Boost(Charisma, 1, 10), Boost(SpeakCommon, 10, 19),
            Boost(SpeakLatin, 10, 19), Boost(ReadWrite, 20, 39)]),
        // 10 St.Anthony of Padua
        new("R039+0x2838", [Boost(Perception, 6, 11), Boost(Strength, 4, 7), Boost(Charisma, 15, 24), Boost(SpeakCommon, 20, 29),
            Boost(SpeakLatin, 10, 19), Boost(ImpactWeapons, 10, 19)]),
        // 11 St.Arnulf
        new("R039+0x2942", [Boost(Perception, 6, 11), Boost(Strength, 4, 7), Boost(Intelligence, 4, 7), .. AllWeapons(10, 19),
            Boost(Streetwise, 6, 11), Boost(SpeakLatin, 6, 11), Boost(ReadWrite, 8, 15), Boost(Riding, 8, 15)]),
        // 12 St.Apollinarius
        // orig: R039+0x2B22
        // BUG: the text (DARKLAND.SNT) heals "a small amount of lost Strength and a fair amount of lost Endurance"; the code raises both
        // for a day (stat-temporary-boost), past their maxima when unhurt (see St.Adrian).
        new("R039+0x2B22", [Boost(Strength, 2, 4), Boost(Endurance, 8, 23)]),
        // 13 St.Barbara
        // orig: R039+0x2BC0
        // BUG: her text (DARKLAND.SNT) also "prevents death from wounds for a period (strength never goes below 1)": nothing records
        // it, and damage-resolve (R014+0xAE1E, 18BF:098E) lets Strength fall to 0 (dead) in a real fight whoever prayed to her.
        new("R039+0x2BC0", [Boost(Artifice, 15, 29, hours: 5), Boost(MissileDevices, 20, 39, hours: 10)]),
        // 14 St.Bathildis
        new("R039+0x2C5E", [Boost(Intelligence, 4, 8), Boost(Perception, 3, 6)]),
        // 15 St.Boniface
        new("R039+0x2CFC", [Boost(Charisma, 8, 15), .. AllWeapons(10, 19), Boost(SpeakCommon, 8, 15)]),
        // 16 St.Catherine
        new("R039+0x2E56", [Boost(Charisma, 8, 15), Boost(Intelligence, 8, 15), Boost(SpeakCommon, 40, 99)]),
        // 17 St.Catherine of Siena
        new("R039+0x2F0E", [Boost(Charisma, 1, 15), Boost(Perception, 1, 15), Boost(SpeakCommon, 10, 29)]),
        // 18 St.Cecilia
        new("R039+0x2FC4", [Boost(Charisma, 3, 10), StandingHereIfCarrying(0x2000_0000, 20, 60)]),
        // 19 St.Ceolwulf
        new("R039+0x306A", [Boost(Perception, 3, 5), Boost(Strength, 6, 11), Boost(Intelligence, 3, 5), .. AllWeapons(6, 11),
            Boost(SpeakLatin, 6, 11)]),
        // 20 St.Charity
        // orig: R039+0x31FA
        // BUG: her text (DARKLAND.SNT) promises resistance to fire, as St.Erasmus's and St.Pantaleon's do; the code sets only the
        // charm nibble (SetCharm(0xA0)): no fire protection (+0x10, which St.Polycarp also sets) is given; bits 4-6 (0x20) count as
        // +32 armour in every hit and bit 7 makes the member's own blows test the target's fire protection (Attacks.HitDamage),
        // for good.
        //   Fixed (FixCharityFire): fire 90 for the one prayed for, 50 for the others, about a day, no charm. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x31FA", [Standing(10, 20), Boost(FlailWeapons, 15, 29), Boost(Charisma, 6, 11),
            Either(b => b.FixCharityFire, SetCharm(0xA0), FireForTheParty(20, prayedFor: 90, others: 50))]),
        // 21 St.Christina, Astonish.
        new("R039+0x32DA", [Boost(Agility, 8, 15), Boost(Charisma, 1, 10)]),
        // 22 St.Christopher
        // orig: R039+0x3374
        // BUG: the text (DARKLAND.SNT) "improves travel speeds" and restores a little Strength and Endurance; the code starts no
        // event and heals nothing.
        //   Fixed (FixChristopherTravelAndHealing): after his skills, Strength healed 20 % and Endurance 30 % of what is lost (St.
        //   Genevieve's amounts, the same words in her text), and for a week an overland step takes 2/3 of its time (half again as
        //   fast; encounters stay per step). Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 2).
        new("R039+0x3374", [Boost(Streetwise, 10, 19), Boost(Woodwise, 20, 39), Boost(Riding, 25, 74), Boost(Bows, 6, 11),
            Either(b => b.FixChristopherTravelAndHealing, None, All(Heal(Strength, 20), Heal(Endurance, 30), ChristophersTravel))]),
        // 23 St.Clare
        new("R039+0x3448", [Heal(Endurance, 100), Heal(Strength, 100)]),
        // 24 St.Clotilda
        new("R039+0x34CA", [Heal(Endurance, 25), Heal(Strength, 50), Boost(Healing, 10, 19), Boost(Charisma, 6, 11)]),
        // 25 St.Colman of Cloyne
        new("R039+0x3582", [Boost(SpeakCommon, 30, 89), Boost(SpeakLatin, 6, 11), Boost(ReadWrite, 10, 19), Boost(Charisma, 8, 15)]),
        // 26 St.Columba
        new("R039+0x3656", [Boost(Endurance, 8, 15), Boost(Strength, 6, 13), Boost(Charisma, 4, 7), Lower(Perception, 5, 9), WeaponSkills(10, 19)]),
        // 27 St.Cosmas
        new("R039+0x3744", [Heal(Endurance, 10), Heal(Strength, 10), Boost(Healing, 40, 79), Boost(Perception, 4, 7), Teach(Damian)]),
        // 28 St.Crispin
        // orig: R039+0x3808
        // BUG: the quality is raised for good and on metal armour too (the text, DARKLAND.SNT: "all non-metal armor"), with no
        // event (MendArmor); worn pieces are matched to their pack stacks by type and quality (Inventory.Unequip), so a mended
        // piece no longer matches its stack: taking that piece out of the pack (Inventory.TakeAt, RemoveStackAt) leaves the
        // armour worn.
        new("R039+0x3808", [MendArmor]),
        // 29 St.Cyprian
        new("R039+0x388A", [Boost(Alchemy, 5, 9), Boost(Intelligence, 5, 9)]),
        // 30 St.Damian
        new("R039+0x3928", [Teach(Cosmas), Heal(Endurance, 100), Heal(Strength, 30)]),
        // 31 St.David
        new("R039+0x39B8", [Boost(Intelligence, 4, 7), Boost(Charisma, 1, 6), Boost(Perception, 6, 11), WeaponSkills(8, 15), Boost(Riding, 6, 11)]),
        // 32 St.Denis
        // orig: R039+0x3AA2
        // BUG: the text (DARKLAND.SNT) also restores "a small amount of Endurance"; the code heals Strength only.
        new("R039+0x3AA2", [Heal(Strength, 100), Boost(SpeakCommon, 25, 49), Boost(Charisma, 15, 44)]),
        // 33 St.Derfel Gadarn
        new("R039+0x3B4C", [Boost(Strength, 5, 14), WeaponSkills(20, 59), Heal(Endurance, 30)]),
        // 34 St.Devota
        new("R039+0x3BF4", [Heal(Endurance, 100), Heal(Strength, 20), Boost(Charisma, 15, 29)]),
        // 35 St.Dismas
        // orig: R039+0x3C92
        // BUG: the text (DARKLAND.SNT) raises Agility, Woodwise and Stealth "for the entire party" and increases Charisma and Speak
        // Common; the code boosts the one member only and gives neither Charisma nor Speak Common.
        //   Fixed (FixDismasForTheParty): as the SNT says: every present member Agility, Woodwise and Stealth; the one prayed for also
        //   Streetwise and Artifice, and Charisma and Speak Common +6..11. Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 2).
        new("R039+0x3C92", [Either(b => b.FixDismasForTheParty, All(DismasSkills), DismasForTheParty)]),
        // 36 St.Dominic
        new("R039+0x3D82", [Boost(SpeakCommon, 10, 19), Boost(SpeakLatin, 10, 19), Boost(ReadWrite, 20, 39), Boost(Intelligence, 10, 19)]),
        // 37 St.Dorothy of Montau
        new("R039+0x3E56", [Boost(Charisma, 10, 19), Boost(Perception, 6, 11), Boost(Healing, 10, 19), SwordForTheUnarmed]),
        // 38 St.Drogo
        // orig: R039+0x3F2C
        // BUG: the text (DARKLAND.SNT) "increases the party speed, but not the frequency of encounters"; the code starts event 0x4F
        // here for a week, the kind that spares the party an ambush (Footpads), as St.Genevieve's does: no speed.
        new("R039+0x3F2C", [Boost(Perception, 6, 11), Boost(Healing, 10, 19), Boost(Woodwise, 20, 39), EventHere(0x4F, 168)]),
        // 39 St.Dunstan
        // orig: R039+0x3FF2
        // BUG: the text (DARKLAND.SNT) promises a better quality of the party's metal armour; the code adds 1 to the one member's
        // Hardarmor nibble (AddCharm(1)): armour against every blow, with no event, so it never wears off and piles up with each
        // prayer (past 15 into the fire-charm bits).
        //   Fixed (FixDunstanMetalArmour): as his text says, +20 quality to the party's worn metal armour (scale, chainmail,
        //   brigandine, plate), capped at 99, about a day; the items themselves never change. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x3FF2", [WeaponSkills(6, 11), Boost(Perception, 6, 11), Boost(Artifice, 25, 74), Boost(Streetwise, 6, 11), Boost(Alchemy, 5, 14),
            Either(b => b.FixDunstanMetalArmour, AddCharm(1), ForTheParty(DayProtections.MetalQuality, 20))]),
        // 40 St.Dymphna
        new("R039+0x40E2", [Heal(Endurance, 30), Boost(Agility, 4, 7), Boost(Stealth, 15, 29), Boost(Healing, 10, 19)]),
        // 41 St.Edward, Confessor
        // orig: R039+0x41A8
        // BUG: the text (DARKLAND.SNT) "heals a small amount of Endurance"; the code raises it for a day (see St.Adrian).
        //   Fixed (FixEdwardHealingOnly): the same draw heals, up to the maximum and never above it, nothing taken back (as St.Anthony);
        //   his price is mended under B-fe1d2c below. Decision: fix, in Fixed
        //   (the user's choice, 2026-11-27, F-1 set 3).
        new("R039+0x41A8", [Either(b => b.FixEdwardHealingOnly, Boost(Endurance, 4, 7), HealBy(Endurance, 4, 7)), Boost(Intelligence, 6, 11),
            Boost(Perception, 8, 15), Boost(Riding, 8, 15), .. AllWeapons(6, 11),
            Either(b => b.FixEdwardPurse, VirtueForAllAtAPrice, VirtueForAllAtATrueQuarter)]),
        // 42 St.Eligius
        // orig: R039+0x439E
        // BUG: the text (DARKLAND.SNT) "may improve edged weapons, hammers, maces, halberds, crossbows and handguns"; the code
        // touches no weapon (no quality, no skill).
        new("R039+0x439E", [Boost(Artifice, 25, 74), Boost(Alchemy, 8, 15)]),
        // 43 St.Emydius
        new("R039+0x443A", [Boost(SpeakCommon, 20, 39), Boost(Charisma, 15, 29)]),
        // 44 St.Engelbert
        new("R039+0x44D8", [Boost(Charisma, 5, 9), Boost(Riding, 10, 19), Boost(SpeakCommon, 6, 11), Boost(Woodwise, 10, 19), TravelBlessing]),
        // 45 St.Erasmus
        // orig: R039+0x45C8
        // BUG: resistance to fire by the text (DARKLAND.SNT), only the charm nibble in the code (see St.Charity).
        //   Fixed (FixErasmusFire): fire 50 for the party, about a day, no charm. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x45C8", [Boost(Agility, 6, 11), Boost(Perception, 6, 11),
            Either(b => b.FixErasmusFire, SetCharm(0xA0), FireForTheParty(45, prayedFor: 50, others: 50))]),
        // 46 St.Eric
        new("R039+0x4676", [Boost(Strength, 8, 23), Boost(Charisma, 4, 7), WeaponSkills(15, 24), Boost(Riding, 6, 11), Boost(SpeakCommon, 6, 11)]),
        // 47 St.Eustace
        // orig: R039+0x4762
        // BUG: the text (DARKLAND.SNT) gives "a large increase to all weapon skills except impact and flail" and "may speed travel
        // through woods"; the code raises Edged, Thrown and Bow by 6..11 only (no Polearms, no Mechanical Missile) and starts
        // no event.
        //   Fixed (FixEustaceHelp): Edged, Polearms, Thrown, Bows and Mechanical Missile +15..29 (Riding and Woodwise as the code), and for a
        //   week (168 hours) a step through woods (terrain 12..17, the game's own woods test) takes 2/3 of its time, not added to
        //   St.Christopher's. Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 3).
        new("R039+0x4762", [Boost(Riding, 10, 19), Boost(Woodwise, 40, 69),
            Either(b => b.FixEustaceHelp, All(Boost(EdgedWeapons, 6, 11), Boost(ThrownWeapons, 6, 11), Boost(Bows, 6, 11)), EustacesHelp)]),
        // 48 St.Felix of Nola
        new("R039+0x4850", [Boost(Stealth, 40, 119), Boost(Woodwise, 10, 19), Boost(Agility, 8, 15)]),
        // 49 St.Finbar
        new("R039+0x490A", [Boost(SpeakLatin, 10, 19), Boost(Charisma, 8, 15), Boost(Perception, 6, 11)]),
        // 50 St.Finnian
        new("R039+0x49C4", [Boost(Streetwise, 4, 7), Boost(SpeakCommon, 6, 11), Boost(ReadWrite, 6, 11), Boost(Agility, 8, 15),
            Boost(Charisma, 6, 11), TravelBlessing]),
        // 51 St.Florian
        // orig: R039+0x4AD0
        // BUG: the text (DARKLAND.SNT) "may add to local reputation in Poland and Austria"; the code (case 8, R039+0x4B52..0x4B63) adds it only in
        //   Passau, Salzburg, Linz, Steyr, Wien and Graz: no Polish town (Breslau, Bromberg, Elbing ...) is in the list.
        new("R039+0x4AD0", [Standing(15, 25, 0x43, 0x51, 0x52, 0x53, 0x54, 0x56), WeaponSkills(6, 11), Boost(Riding, 6, 11), TravelBlessing]),
        // 52 St.Francis
        // orig: R039+0x9674
        // BUG: the text (DARKLAND.SNT) gives Endurance, Perception, Charisma, Speak Common and "a very great increase to Virtue",
        // and may cost 10% of the cash; the code heals, adds Healing, Artifice and Woodwise as St.Thomas the
        // Apostle's text does, and gives no Virtue and takes no money.
        new("R039+0x9674", [Heal(Endurance, 30), Heal(Strength, 10), Boost(SpeakCommon, 4, 7), Boost(Healing, 10, 19), Boost(Artifice, 12, 23),
            Boost(Woodwise, 4, 7), Boost(Perception, 6, 11), Boost(Charisma, 15, 29), Boost(Endurance, 6, 11)]),
        // 53 St.Gabriel
        new("R039+0x4BCA", [Boost(Intelligence, 10, 29), Boost(Perception, 10, 29)]),
        // 54 St.Genevieve
        new("R039+0x4C68", [Heal(Endurance, 30), Heal(Strength, 20), EventHere(0x4F, 168)]),
        // 55 St.George
        // orig: R039+0x4CF8
        // BUG: the text (DARKLAND.SNT) "may improve the quality of weapons and armor"; the code changes no quality.
        new("R039+0x4CF8", [Boost(Strength, 10, 14), Boost(Agility, 5, 9), .. AllWeapons(25, 49), Boost(Riding, 25, 49)]),
        // 56 St.Gerlac
        // orig: R039+0x4E6E
        // BUG: the text (DARKLAND.SNT) also gives "a modest increase to Charisma"; the code gives none.
        new("R039+0x4E6E", [Heal(Endurance, 30), Heal(Strength, 20), Boost(Healing, 20, 39), WeaponSkills(15, 24)]),
        // 57 St.Gertrude o'Nivelles
        new("R039+0x4F22", [Boost(Riding, 5, 9), Boost(Woodwise, 15, 29), Boost(SpeakLatin, 15, 29), Boost(ReadWrite, 15, 29),
            Boost(Charisma, 6, 11), EventHere(0x5D, 1)]),
        // 58 St.Giles
        // orig: R039+0x501E
        // BUG: the text (DARKLAND.SNT) gives "a small increase to Streetwise" and "a tremendous increase to Woodwise", and money if
        // needed; the code swaps them (Streetwise 50..89, Woodwise 5..9) and gives no money.
        new("R039+0x501E", [Heal(Endurance, 40), Heal(Strength, 10), LowerWeaponSkills(15, 24), Lower(Agility, 4, 7), Boost(Stealth, 30, 59),
            Boost(Woodwise, 5, 9), Boost(Streetwise, 50, 89)]),
        // 59 St.Giles of Portugal
        new("R039+0x5126", [Penance, Boost(Alchemy, 40, 59), Boost(Artifice, 10, 19), Boost(Intelligence, 5, 9), Boost(Perception, 15, 24)]),
        // 60 St.Godehard
        new("R039+0x5214", [Heal(Endurance, 30), Boost(SpeakLatin, 20, 39), Boost(ReadWrite, 25, 49)]),
        // 61 St.Godfrey
        new("R039+0x52C0", [Heal(Endurance, 20), Boost(SpeakCommon, 15, 29), Boost(Artifice, 10, 19), EventHere(0x4F, 168)]),
        // 62 St.Gottschalk
        new("R039+0x5376", [Standing(20, 40, 4, 5, 6, 7, 10, 11, 12), .. AllWeapons(15, 29)]),
        // 63 St.Gregory Thaumaturg.
        new("R039+0x54DE", [Boost(Charisma, 8, 15), Boost(Alchemy, 10, 19), Boost(Artifice, 20, 39), Boost(SpeakCommon, 10, 19)]),
        // 64 St.Hedwig
        // orig: R039+0x55B2
        // BUG: the text (DARKLAND.SNT) also "heals a modest amount of Strength and Endurance"; the code heals nothing.
        new("R039+0x55B2", [Standing(30, 50, 0x25, 0x48, 0x49, 0x4B), Boost(Healing, 20, 29)]),
        // 65 St.Henry
        new("R039+0x5676", [.. AllWeapons(10, 19), Boost(Intelligence, 8, 23)]),
        // 66 St.Heribert
        new("R039+0x57B6", [Boost(Charisma, 10, 19), Boost(Strength, 4, 7)]),
        // 67 St.Herve
        new("R039+0x5854", [Boost(Perception, 15, 29)]),
        // 68 St.Hildegard
        // orig: R039+0x58D4
        // BUG: the text (DARKLAND.SNT) "sometimes your local reputation" and visions near the Rhine; the code (case 8, R039+0x5932) only raises
        //   Perception (one R029+0x4C04 call), nothing touches reputation.
        new("R039+0x58D4", [Boost(Perception, 20, 59)]),
        // 69 St.Hubert
        new("R039+0x5954", [Boost(Polearms, 15, 29), Boost(ThrownWeapons, 15, 29), Boost(Bows, 15, 29), Boost(MissileDevices, 10, 19),
            Boost(Stealth, 25, 49), Boost(Woodwise, 40, 79)]),
        // 70 St.Illtyd
        new("R039+0x5A5C", [Boost(Charisma, 15, 29), .. AllWeapons(10, 19), Boost(SpeakCommon, 10, 19), Boost(Riding, 5, 9)]),
        // 71 St.Isidore
        new("R039+0x5BD2", [Boost(Streetwise, 10, 19), Boost(SpeakCommon, 5, 9), Boost(Charisma, 8, 15)]),
        // 72 St.Ita
        new("R039+0x5C8C", [Heal(Endurance, 50), Heal(Strength, 100), Boost(Healing, 20, 39), Boost(Charisma, 8, 15)]),
        // 73 St.James
        // orig: R039+0x948A
        // BUG: the text (DARKLAND.SNT) "causes a temporary loss of a small amount of Intelligence"; the code lowers nothing (and heals
        // Endurance and Strength, which the text does not give).
        new("R039+0x948A", [Heal(Endurance, 20), Heal(Strength, 10), Boost(Virtue, 20, 34), Boost(Strength, 4, 7), Boost(Charisma, 3, 5),
            Boost(Endurance, 4, 7)]),
        // 74 St.Januarius
        new("R039+0x5D44", []),
        // 75 St.John of Bridlington
        new("R039+0x5DAA", [
            IfWoman(
                [Heal(Endurance, 100), Heal(Strength, 20), Boost(Endurance, 5, 9), Boost(Strength, 4, 7)],
                [Heal(Endurance, 30), Heal(Strength, 10)]),
        ]),
        // 76 St.John Chrysostom
        new("R039+0x5E8C", [Boost(SpeakCommon, 30, 59), Boost(SpeakLatin, 30, 59), Boost(Charisma, 8, 15), Lower(Perception, 6, 11)]),
        // 77 St.John Climacus
        // orig: R039+0x5F62
        // BUG: the text (DARKLAND.SNT) "enhances ALL skills"; the code leaves out the seven weapon skills and Riding.
        new("R039+0x5F62", [VirtueBoost(Alchemy), VirtueBoost(Religion), VirtueBoost(SpeakCommon), VirtueBoost(SpeakLatin), VirtueBoost(ReadWrite),
            VirtueBoost(Healing), VirtueBoost(Stealth), VirtueBoost(Artifice), VirtueBoost(Woodwise), VirtueBoost(Streetwise)]),
        // 78 St.John Nepolmuchen
        new("R039+0x619A", [Boost(SpeakCommon, 20, 39), Boost(Streetwise, 4, 7), Boost(Charisma, 8, 15), Boost(Intelligence, 6, 11), PragueStanding]),
        // 79 St.Joseph
        // orig: R039+0x62C0
        // BUG: the text (DARKLAND.SNT) gives Charisma "inside a city"; the code gives it everywhere.
        new("R039+0x62C0", [Boost(Artifice, 30, 59), Boost(Streetwise, 30, 59), Boost(Charisma, 6, 11)]),
        // 80 St.Jude
        // orig: R039+0x6378
        // BUG: the text (DARKLAND.SNT) improves "every skill by a modest amount"; the code raises only the equipped weapons' skills
        // (WeaponSkills) of the seven, and not Riding.
        new("R039+0x6378", [Boost(Endurance, 4, 8), Boost(Charisma, 4, 8), Boost(Strength, 4, 8), Boost(Perception, 4, 8), Boost(Agility, 4, 8),
            Boost(Intelligence, 4, 8), WeaponSkills(15, 24), Boost(Alchemy, 6, 11), Boost(Religion, 6, 11),
            Boost(SpeakCommon, 6, 11), Boost(SpeakLatin, 6, 11), Boost(ReadWrite, 6, 11), Boost(Healing, 6, 11),
            Boost(Stealth, 6, 11), Boost(Artifice, 6, 11), Boost(Woodwise, 6, 11), Boost(Streetwise, 6, 11)]),
        // 81 St.Julian, Hospitaler
        new("R039+0x65A8", [Boost(Woodwise, 20, 39), Boost(Riding, 6, 11), TravelBlessing]),
        // 82 St.Kessog
        new("R039+0x6662", [Heal(Endurance, 40), Heal(Strength, 20), Boost(Charisma, 6, 11), Boost(SpeakCommon, 15, 29), Boost(Riding, 4, 7),
            Boost(Healing, 10, 19)]),
        // 83 St.Lasdislaus
        new("R039+0x6750", [Boost(SpeakCommon, 6, 11), Boost(Riding, 10, 19), Boost(Strength, 4, 7), Boost(Agility, 3, 5), WeaponSkills(15, 24)]),
        // 84 St.Lawrence
        new("R039+0x683C", [Heal(Endurance, 100), Boost(SpeakCommon, 10, 19), Boost(Streetwise, 10, 19), Boost(Charisma, 12, 19)]),
        // 85 St.Lazarus
        new("R039+0x6902", [Heal(Endurance, 30), Heal(Strength, 100)]),
        // 86 St.Longinius
        // orig: R039+0x6984
        // BUG: the text (DARKLAND.SNT) "may increase the quality of one character's weapons"; the code changes no quality.
        new("R039+0x6984", [.. AllWeapons(10, 19)]),
        // 87 St.Lucy
        new("R039+0x6AAA", [Heal(Endurance, 100), Heal(Strength, 100), Boost(Perception, 6, 11)]),
        // 88 St.Luke
        new("R039+0x6B48", [Heal(Endurance, 50), Heal(Strength, 30), Boost(Healing, 20, 39)]),
        // 89 St.Lutgardis
        // orig: R039+0x6BE6
        // BUG: the text (DARKLAND.SNT): "Sharing her ecstasies in prayer costs Endurance"; the code raises Endurance for a day.
        new("R039+0x6BE6", [Boost(Charisma, 6, 11), Boost(Perception, 8, 15), Boost(Virtue, 6, 17), Boost(Endurance, 5, 9)]),
        // 90 St.Margaret
        // orig: R039+0x6CBA
        // BUG: the text (DARKLAND.SNT) also improves "the flame resistance of one person's armor"; the code sets no charm.
        new("R039+0x6CBA", [
            IfWoman(
                [
                    Heal(Endurance, 100), Heal(Strength, 50), Boost(Endurance, 3, 6), Boost(Charisma, 3, 6), Boost(Strength, 3, 6),
                    Boost(Perception, 3, 6), Boost(Agility, 3, 6), Boost(Intelligence, 3, 6), Boost(Alchemy, 5, 10),
                    Boost(Religion, 5, 10), Boost(SpeakCommon, 5, 10), Boost(SpeakLatin, 5, 10), Boost(ReadWrite, 5, 10),
                    Boost(Healing, 5, 10), Boost(Stealth, 5, 10), Boost(Artifice, 5, 10), Boost(Woodwise, 5, 10), Boost(Streetwise, 5, 10),
                ],
                [Heal(Endurance, 10), Heal(Strength, 10)]),
        ]),
        // 91 St.Margaret of Cortona
        new("R039+0x6F16", [Heal(Endurance, 100), Heal(Strength, 40), Boost(Healing, 20, 39), Boost(SpeakCommon, 10, 19)]),
        // 92 St.Mark
        new("R039+0x6FCE", [Boost(ReadWrite, 15, 29), Boost(Agility, 12, 23)]),
        // 93 St.Martin of Tours
        // orig: R039+0x706C
        // BUG: the text (DARKLAND.SNT) heals injuries "provided the character is wearing some armor"; the code (case 8, R039+0x70CC) heals
        //   Endurance and Strength with no look at the armour (no test before the two R029+0x08F2 calls).
        new("R039+0x706C", [Heal(Endurance, 30), Heal(Strength, 30), Boost(Charisma, 8, 15), Boost(Perception, 12, 19), Boost(SpeakCommon, 25, 49),
            Boost(Riding, 20, 39)]),
        // 94 St.Matthew
        new("R039+0x715A", [Boost(SpeakLatin, 15, 29), Boost(ReadWrite, 25, 49), Boost(Intelligence, 8, 15), BankersFavor]),
        // 95 St.Maurice
        // orig: R039+0x7236
        // BUG: the text (DARKLAND.SNT) "may improve the quality of any edged weapons carried"; the code changes no quality.
        new("R039+0x7236", [Boost(EdgedWeapons, 20, 39), Boost(Alchemy, 10, 19)]),
        // 96 St.Michael
        // orig: R039+0x72D4
        // BUG: the text (DARKLAND.SNT): "in combat, he may improve the party's weapons and armor"; the code changes no quality and
        // sets no charm.
        //   Fixed (FixMichaelArmsQuality): his gifts stay; for about a day every present member's weapons and armour count 20 better
        //   in quality in combat (up to 99), read at the blow, the items never change. Decision: fix, in Fixed (the user's choice,
        //   2026-11-27, F-1 set 2).
        new("R039+0x72D4", [WeaponSkillsBy(20), Boost(Healing, 20, 39), Boost(Charisma, 12, 19), Standing(20, 40),
            Either(b => b.FixMichaelArmsQuality, None, All(ForTheParty(DayProtections.MichaelWeaponQuality, 20), ForTheParty(DayProtections.MichaelArmourQuality, 20)))]),
        // 97 St.Milburga
        new("R039+0x73AA", [Boost(Healing, 20, 39), Boost(Charisma, 10, 19), TravelBlessing]),
        // 98 St.Moses the Black
        new("R039+0x7464", [.. AllWeapons(15, 29), Boost(Stealth, 20, 39), Boost(Woodwise, 10, 19), Boost(Streetwise, 10, 19)]),
        // 99 St.Nicholas
        // orig: R039+0x75DA
        // BUG: the text (DARKLAND.SNT) gives Agility, Charisma and "a tremendous increase to Riding", and reputation "in areas of
        // his patronage"; the code gives Flail Weapons and Endurance instead of Riding and Agility (St.Charity's and
        // St.Theodore Tiro's boosts), and the standing anywhere.
        //   Fixed (FixNicholasText): only what his text names: Agility +8..15, Charisma +6..11, Riding +40..79 ("tremendous"); Flail Weapons
        //   and Endurance removed; the standing +10..19 only in Nancy (location 0x59, DARKLAND.LOC record 89) or in the open country when Nancy
        //   is the nearest city. Decision: fix, in Fixed (the user's choice, 2026-11-27, F-1 set 3).
        new("R039+0x75DA", [Either(b => b.FixNicholasText, Standing(10, 20), Standing(10, 20, Nancy)),
            Either(b => b.FixNicholasText, Boost(FlailWeapons, 15, 29), None), Boost(Charisma, 6, 11),
            Either(b => b.FixNicholasText, Boost(Endurance, 4, 8), All(Boost(Agility, 8, 15), Boost(Riding, 40, 79)))]),
        // 100 St.Odilia
        new("R039+0x76C4", [Boost(Perception, 6, 11), Standing(15, 25, 0x36, 0x4C)]),
        // 101 St.Odo
        new("R039+0x777E", [.. AllWeapons(8, 22), Boost(SpeakCommon, 8, 15), Boost(Perception, 10, 19), Boost(Charisma, 4, 8)]),
        // 102 St.Olaf
        new("R039+0x78F2", [Heal(Endurance, 30), .. AllWeapons(8, 22)]),
        // 103 St.Pantaleon
        // orig: R039+0x7A24
        // BUG: his text (DARKLAND.SNT) also promises resistance to fire; the code sets only the charm nibble (see St.Charity).
        //   Fixed (FixPantaleonFireAndAnimals): as his text says, fire 30 for the party and +1 armour against wolves, boars, bears and
        //   spiders (the user's list), about a day, no charm. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x7A24", [Heal(Endurance, 30), Heal(Strength, 30), Boost(Alchemy, 10, 19), Boost(Healing, 15, 29), Boost(Charisma, 6, 11),
            TravelBlessing, Either(b => b.FixPantaleonFireAndAnimals, SetCharm(0xA0), PantaleonsHelp)]),
        // 104 St.Patrick
        // orig: R039+0x7B22
        // BUG: the text (DARKLAND.SNT) promises armour against missiles in combat; the code adds 2 to the one member's Hardarmor
        // nibble (AddCharm(2)), against every blow and for good (see St.Dunstan).
        //   Fixed (FixPatrickMissileArmour): +2 armour against missiles for the one prayed for, about a day, as the SNT and the manual
        //   say. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x7B22", [Boost(EdgedWeapons, 15, 29), Boost(ImpactWeapons, 15, 29), Boost(Polearms, 15, 29), Boost(SpeakCommon, 15, 29),
            Boost(SpeakLatin, 15, 29), Boost(ReadWrite, 15, 29), Boost(Charisma, 15, 24), Boost(Strength, 12, 19),
            Either(b => b.FixPatrickMissileArmour, AddCharm(2), ForTheOnePrayedFor(DayProtections.MissileArmour, 2))]),
        // 105 St.Paul
        // orig: R039+0x7C6A; R039+0x7D0C
        // BUG: the helps of the two Pauls are mixed up: St.Paul gets R039+0x7C6A, whose feast day (66) and help are
        // those DARKLAND.SNT gives St.Paul the Simple; St.Paul the Simple (106) gets R039+0x7D0C, a copy of St.Thomas
        // Aquinas's help (R039+0x8B58); the help described for St.Paul is R039+0x9578, which no saint number reaches
        // (Z-9318d7).
        new("R039+0x7C6A", [Heal(Endurance, 100), Heal(Strength, 100), LowerByHalf(Intelligence)]),
        // 106 St.Paul the Simple
        new("R039+0x7D0C", [Boost(SpeakCommon, 12, 26), Boost(SpeakLatin, 12, 26), Boost(ReadWrite, 15, 29), Boost(Healing, 10, 19),
            Boost(Intelligence, 12, 23)]),
        // 107 St.Perpetua
        new("R039+0x7DFC", [Boost(Charisma, 15, 29)]),
        // 108 St.Peter
        new("R039+0x7E7E", [Boost(SpeakCommon, 10, 19), Boost(SpeakLatin, 10, 19), Boost(Healing, 10, 19), Boost(EdgedWeapons, 15, 29),
            Boost(Charisma, 8, 15), Boost(Strength, 12, 19), LowerByHalf(Perception)]),
        // 109 St.Peter of Atroa
        new("R039+0x7FA8", [Boost(Alchemy, 10, 19), Boost(Stealth, 40, 79), Boost(Riding, 10, 19), Boost(Intelligence, 6, 11),
            Boost(Perception, 6, 11), Standing(-1, -5)]),
        // 110 St.Polycarp
        // orig: R039+0x80C2
        // BUG: the saints' charms never wear off: FirewallForAll, like SetCharm and AddCharm, sets the charm byte
        // (+0x41) and its strength (+0x10) with no event, and nothing takes them back.
        //   Fixed (FixPolycarpFireForADay): fire 90 for the party, about a day, no charm. Decision: fix, in Fixed (the user's choice, 2026-11-25, F-1 set 1b).
        new("R039+0x80C2", [Either(b => b.FixPolycarpFireForADay, FirewallForAll, FireForTheParty(110, prayedFor: 90, others: 90))]),
        // 111 St.Raphael
        new("R039+0x814A", [Heal(Endurance, 100), Heal(Strength, 100), Boost(Healing, 50, 139), Boost(Agility, 8, 15), Boost(Perception, 6, 11)]),
        // 112 St.Raymond Penafort
        new("R039+0x821E", [Boost(ReadWrite, 30, 89), Boost(Intelligence, 15, 29), TravelBlessing]),
        // 113 St.Raymond Lull
        new("R039+0x82D8", [Boost(Alchemy, 20, 39), Boost(ReadWrite, 30, 59), Boost(Intelligence, 12, 19), RaiseToNine(Endurance),
            RaiseToNine(Strength)]),
        // 114 St.Reinold
        new("R039+0x83CC", [Heal(Endurance, 30), Lower(Charisma, 6, 11), Boost(Alchemy, 6, 17), Boost(Artifice, 35, 69)]),
        // 115 St.Roch
        new("R039+0x8494", [Heal(Endurance, 20), Heal(Strength, 20), Boost(Healing, 10, 19), Boost(Artifice, 8, 15)]),
        // 116 St.Sabas the Goth
        new("R039+0x854C", [Heal(Endurance, 100), Heal(Strength, 100), Boost(Charisma, 10, 19)]),
        // 117 St.Sebastian
        // orig: R039+0x85EA
        // BUG: the text (DARKLAND.SNT) also gives "a modest increase to all other weapon skills"; the code raises Bows only.
        new("R039+0x85EA", [Heal(Endurance, 10), Heal(Strength, 10), Boost(Bows, 20, 39), Boost(Riding, 10, 19), Boost(Agility, 12, 19)]),
        // 118 St.Stanislaus
        // orig: R039+0x86BE
        // BUG: the text (DARKLAND.SNT) "can increase local reputation in Poland and Cracow"; the code changes no standing.
        new("R039+0x86BE", [Heal(Endurance, 20), Heal(Strength, 10), Boost(SpeakCommon, 30, 59), Boost(SpeakLatin, 20, 39), Boost(Charisma, 6, 11)]),
        // 119 St.Stephen
        new("R039+0x8792", [WeaponSkills(15, 24), StandingOnlyAt(0x55, 15, 25), Boost(SpeakCommon, 6, 11), Boost(Riding, 10, 19),
            Boost(Charisma, 6, 11), Boost(Intelligence, 8, 15)]),
        // 120 St.Swithbert
        new("R039+0x8894", [Heal(Endurance, 20), Heal(Strength, 10), Boost(SpeakCommon, 25, 49), Boost(Charisma, 10, 19)]),
        // 121 St.Tarachus
        new("R039+0x894C", [Heal(Endurance, 40), Heal(Strength, 20), Boost(Charisma, 6, 11)]),
        // 122 St.Thalelaeus,Merciful
        new("R039+0x89EA", [Heal(Endurance, 40), Heal(Strength, 20), Boost(Healing, 30, 59)]),
        // 123 St.Theodore Tiro
        // orig: R039+0x8A88
        // BUG: St.Theodore Tiro raises Flail Weapons twice for a flail wielder: WeaponSkills already raises it for a
        // member holding a flail, and the saint then raises it again; his help also does not match DARKLAND.SNT (all
        // weapon skills, Charisma, Riding): no Riding, Endurance instead.
        //   Fixed (FixTheodoreTiroText): exactly his text: all seven weapon skills +15..29 (St.Moses's figure for the same words), Riding
        //   +25..49, Charisma +6..11; the weapon-in-hand boost, the second Flail and Endurance removed. Decision: fix, in Fixed (the user's
        //   choice, 2026-11-27, F-1 set 3).
        new("R039+0x8A88", [Either(b => b.FixTheodoreTiroText, All(WeaponSkills(15, 24), Boost(FlailWeapons, 15, 29)), All(AllWeapons(15, 29))),
            Either(b => b.FixTheodoreTiroText, None, Boost(Riding, 25, 49)), Boost(Charisma, 6, 11),
            Either(b => b.FixTheodoreTiroText, Boost(Endurance, 4, 8), None)]),
        // 124 St.Thomas the Apostle
        new("R039+0x986A", [Boost(SpeakCommon, 4, 7), Boost(Healing, 10, 19), Boost(Artifice, 12, 23), Boost(Woodwise, 4, 7), Boost(Strength, 4, 8),
            Boost(Endurance, 4, 8)]),
        // 125 St.Thomas Aquinas
        // orig: R039+0x8B58
        // BUG: the text (DARKLAND.SNT) gives "a very great increase to Religion"; the code gives none (Healing 10..19 instead, which
        // the text does not give).
        //   Fixed (FixAquinasReligion): his gifts stay, then Religion +20..39 for a day and the standing +10..20 here (the nearest city in
        //   the open country) when that city has a monastery or a university, as the text says. Decision: fix, in Fixed (the user's
        //   choice, 2026-11-27, F-1 set 2).
        new("R039+0x8B58", [Boost(SpeakCommon, 12, 26), Boost(SpeakLatin, 12, 26), Boost(ReadWrite, 15, 29), Boost(Healing, 10, 19),
            Boost(Intelligence, 12, 23), Either(b => b.FixAquinasReligion, None, All(Boost(Religion, 20, 39), StandingAtLearning(10, 20)))]),
        // 126 St.Valentine
        new("R039+0x8C46", [Heal(Endurance, 10), Heal(Strength, 10), Boost(Stealth, 6, 11), Boost(Healing, 6, 11), Boost(SpeakCommon, 6, 11),
            Boost(Charisma, 10, 19)]),
        // 127 St.Victor o'Marseilles
        new("R039+0x8D32", [Heal(Endurance, 100), Heal(Strength, 20), WeaponSkills(15, 24), Boost(SpeakCommon, 10, 19), Boost(Charisma, 8, 15)]),
        // 128 St.Vitus
        // orig: R039+0x8E02
        // BUG: the text (DARKLAND.SNT) "There is risk that the invoker will lose some Endurance"; the code (case 8, R039+0x8E62..0x8EAB) raises
        //   Charisma and Agility and sets the event, and loses no Endurance.
        new("R039+0x8E02", [Boost(Charisma, 10, 19), Boost(Agility, 12, 23), EventHere(0x5D, 1)]),
        // 129 St.Wenceslaus
        new("R039+0x8EAC", [Boost(Riding, 8, 15), WeaponSkills(8, 15), Boost(Perception, 6, 11), Boost(Intelligence, 8, 13), Boost(Strength, 6, 11),
            Standing(15, 25, 0x44, 0x45, 0x46, 0x47, 0x49, 0x4A)]),
        // 130 St.Wilfrid
        // orig: R039+0x8FD8
        // BUG: the text (DARKLAND.SNT) "may double party travel speed"; the code starts event 0x4F here for a week, the kind that
        // spares the party an ambush (see St.Drogo): no speed.
        new("R039+0x8FD8", [Heal(Endurance, 20), Boost(Artifice, 6, 11), Boost(SpeakCommon, 20, 39), Boost(Charisma, 6, 11), EventHere(0x4F, 168)]),
        // 131 St.Willehad
        new("R039+0x90AA", [Boost(Woodwise, 8, 15), Boost(Riding, 10, 19), Boost(Agility, 8, 15), EventHere(0x4F, 168)]),
        // 132 St.Willebald
        new("R039+0x916E", [Boost(Woodwise, 6, 11), Boost(SpeakCommon, 25, 49), Boost(Charisma, 10, 19)]),
        // 133 St.Williborord
        // orig: R039+0x9228
        // BUG: the text (DARKLAND.SNT) "can enhance local reputation in northern Germany"; the code changes no standing.
        new("R039+0x9228", [Boost(Woodwise, 8, 15), Boost(SpeakCommon, 20, 39), Boost(Charisma, 10, 19)]),
        // 134 St.Wolfgang
        // orig: R039+0x92E2
        // BUG: the text (DARKLAND.SNT) "enhances local reputation in villages and with nobility"; the code changes no standing.
        new("R039+0x92E2", [Boost(Woodwise, 6, 11), Boost(Riding, 6, 11), Boost(SpeakCommon, 20, 39), Boost(Charisma, 8, 15),
            Boost(Intelligence, 6, 11)]),
        // 135 St.Zita
        new("R039+0x93D2", [Heal(Endurance, 20), Heal(Strength, 5), Boost(Streetwise, 6, 11), Boost(Perception, 6, 11)]),
    ];
}
