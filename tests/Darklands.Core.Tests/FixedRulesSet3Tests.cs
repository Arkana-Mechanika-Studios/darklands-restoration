using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Economy;
using Darklands.Core.Events;
using Darklands.Core.Items;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Tests;

/// <summary>
/// F-1 set 3 (the user's choices of 2026-11-27), the rules: Hardarmor's thickness and quality, a failed brew's mishap, and St. Nicholas,
/// St. Theodore Tiro, St. Eustace and St. Edward as their texts say. Each test shows the original's behaviour with the flag off and the
/// fixed one with it on, on the same situation.
/// </summary>
public sealed class FixedRulesSet3Tests
{
    private const int Hardarmor = 0x6D;
    private const int Edward = 41, Eustace = 47, Nicholas = 99, TheodoreTiro = 123;
    private const int Nancy = 0x59;

    private static GameState Game(Action<OriginalBehaviour> fix, bool fixedGame, int location = 5)
    {
        var s = TestGame.Create(location: location);
        if (fixedGame)
        {
            fix(s.Behaviour);
        }
        var items = ((TestData)s.Data).Items;
        items[Hardarmor] = items[Hardarmor] with { Flags = 0x800, Type = 0x90 };
        return s;
    }

    private static void Drink(GameState s, int code, int quality)
    {
        var d = s.Item(code);
        Inventory.AddStack(s, 0, new ItemStack(code, d.Type, quality, 1, d.Weight));
        PotionEffects.DrinkFromPack(s, 0, s.Party.Slots[0].Pack.FindIndex(st => st.Code == code && st.Quality == quality));
    }

    private static void HoursLater(GameState s, int hours)
    {
        s.Date = s.Date.AddHours(hours);
        EventExpiry.Run(s);
    }

    private static int Skill(GameState s, int slot, Skill k) => s.Party.Slot(slot).Skills[(int)k];

    private static int Attr(GameState s, int slot, Attribute a) => s.Party.Slot(slot).Attributes[(int)a];

    // ---- B-87887e Hardarmor ---------------------------------------------------------------------------------------------------

    /// <summary>
    /// FixHardarmorQuality (B-87887e): the original adds 1 / 2 / 3 (5 above 45) to the armour nibble for good; fixed, the nibble is untouched
    /// and the clue book's row runs for a day: grade 25 thickness +1 quality +19, 35 +2 / +22, 45 +2 / +31, a higher grade the top row.
    /// </summary>
    [Theory]
    [InlineData(false, 25, 1, 0, 0)]
    [InlineData(false, 35, 2, 0, 0)]
    [InlineData(false, 45, 3, 0, 0)]
    [InlineData(false, 60, 5, 0, 0)]
    [InlineData(true, 25, 0, 1, 19)]
    [InlineData(true, 35, 0, 2, 22)]
    [InlineData(true, 45, 0, 2, 31)]
    [InlineData(true, 60, 0, 2, 31)]
    public void HardarmorIsTheNibbleOrTheClueBooksRow(bool fixedGame, int grade, int nibble, int thickness, int quality)
    {
        var s = Game(b => b.FixHardarmorQuality = true, fixedGame);
        var m = s.Party.Slot(0);
        Drink(s, Hardarmor, grade);
        Assert.Equal(nibble, m.ArmourPotions & 0xF);
        Assert.Equal(thickness, DayProtections.Amount(s, 0, DayProtections.HardarmorThickness));
        Assert.Equal(quality, DayProtections.Amount(s, 0, DayProtections.HardarmorQuality));
        HoursLater(s, 36);
        Assert.Equal(0, DayProtections.Amount(s, 0, DayProtections.HardarmorThickness));
        Assert.Equal(0, DayProtections.Amount(s, 0, DayProtections.HardarmorQuality));
        Assert.Equal(fixedGame ? 0 : nibble, m.ArmourPotions & 0xF);
    }

    /// <summary>
    /// A dose of the earlier rule (set 1b: a marked type-0x6D event that added to the nibble) running when the new rule drinks a new one:
    /// it is taken back first, the nibble returns to what it was, and the two never stack.
    /// </summary>
    [Fact]
    public void ANewHardarmorDoseTakesBackAnOldTypeDose()
    {
        var s = Game(b => b.FixArmourPotionsWearOff = true, true);
        var m = s.Party.Slot(0);
        Drink(s, Hardarmor, 35);
        Assert.Equal(2, m.ArmourPotions & 0xF);
        Assert.Equal(2, DayProtections.Amount(s, 0, DayProtections.Hardarmor));

        s.Behaviour.FixHardarmorQuality = true;
        Drink(s, Hardarmor, 35);
        Assert.Equal(0, m.ArmourPotions & 0xF);
        Assert.Equal(0, DayProtections.Amount(s, 0, DayProtections.Hardarmor));
        Assert.Equal(2, DayProtections.Amount(s, 0, DayProtections.HardarmorThickness));
        Assert.Equal(22, DayProtections.Amount(s, 0, DayProtections.HardarmorQuality));
        // a second new dose replaces the first (no stacking with itself)
        Drink(s, Hardarmor, 25);
        Assert.Equal(1, DayProtections.Amount(s, 0, DayProtections.HardarmorThickness));
        Assert.Equal(19, DayProtections.Amount(s, 0, DayProtections.HardarmorQuality));
        HoursLater(s, 36);
        Assert.Equal(0, m.ArmourPotions & 0xF);
    }

    // the enemy (slot 5) strikes the member (slot 0): quality 25 against armour quality 25, damage 30
    private static int Blow(GameState game, OriginalBehaviour behaviour, int armourType)
    {
        var battle = new Battle(new CombatTables(new byte[CombatTables.Length], new byte[16]), new MscRandom(7)) { DifficultyOf = game, Behaviour = behaviour };
        battle[0].Member = game.Party.Slot(0);
        battle[5].StrikeQuality = 25;
        battle[5].WeaponDamage = 30;
        battle[5].WeaponClass = 15;   // penetration above any thickness here: only the quality term shows (the tables are zeros)
        battle[0].ArmourValue[0] = 2;
        battle[0].ArmourQuality[0] = 25;
        battle[0].ArmourType[0] = (sbyte)armourType;
        return Attacks.HitDamage(battle, 5, 0, HitResult.Hit, 0);
    }

    private static OriginalBehaviour With(bool on)
    {
        var b = OriginalBehaviour.Of(RulePreset.Original);
        b.FixHardarmorQuality = on;
        return b;
    }

    /// <summary>FixHardarmorQuality at the blow: a worn piece takes less damage; a bare place takes what it took; the flag off changes nothing.</summary>
    [Fact]
    public void HardarmorCountsAtTheBlowOnWornArmourOnly()
    {
        var s = Game(b => b.FixHardarmorQuality = true, true);
        var worn = Blow(s, With(false), 73);
        var bare = Blow(s, With(false), -1);
        Assert.True(worn > 0 && bare > 0);
        Drink(s, Hardarmor, 45);
        Assert.Equal(worn, Blow(s, With(false), 73));
        Assert.True(Blow(s, With(true), 73) < worn);
        Assert.Equal(bare, Blow(s, With(true), -1));
    }

    // ---- B-ace31b a failed brew -----------------------------------------------------------------------------------------------

    private static (bool Mishap, bool Longer, uint State) Fail(uint seed, int risk, bool fixedGame)
    {
        var s = TestGame.Create(seed);
        s.Behaviour.FixBrewMishapRisk = fixedGame;
        var i = s.Events.Create(2, 5, 3, 0x50, 7, -1, (int)ExpiryHandler.AlchemyResult, 5, 1, 0);
        s.Events[i]!.Data1 = 1;
        s.Events[i]!.Data2 = risk;
        var before = ((MscRandom)s.Random).State;
        EventExpiry.AlchemyResult(s, s.Events[i]!);
        var mishaps = s.Events.All().Where(x => x.Event.Kind == EventKinds.AlchemyMishap).Select(x => x.Event).ToList();
        _ = before;
        return (mishaps.Count == 1, mishaps.Count == 1 && mishaps[0].Value == 1, ((MscRandom)s.Random).State);
    }

    /// <summary>
    /// FixBrewMishapRisk (B-ace31b): the original draws Below(4 - risk) (explosion when not 0) then Below(2) (the mishap); fixed, two draws in
    /// that order: low risk never a mishap, moderate an explosion when Below(3) is 0, high when Below(4) is not 0. The generator ends in the
    /// same state either way.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AFailedBrewsMishapFollowsTheRisk(int risk)
    {
        var (mishaps, explosions) = (0, 0);
        var (fixedMishaps, fixedExplosions) = (0, 0);
        for (uint seed = 1; seed <= 400; seed++)
        {
            var twin = new MscRandom(seed);
            twin.Below(100);
            var first = twin.Below(4 - risk);
            var second = twin.Below(2);
            var twinFixed = new MscRandom(seed);
            twinFixed.Below(100);
            var explosionFixed = risk switch { 0 => twinFixed.Below(4) < 0, 1 => twinFixed.Below(3) == 0, _ => twinFixed.Below(4) != 0 };

            var original = Fail(seed, risk, false);
            Assert.Equal(second != 0, original.Mishap);
            Assert.Equal(second != 0 && first != 0, original.Longer);
            var fixedOne = Fail(seed, risk, true);
            Assert.Equal(risk > 0 && second != 0, fixedOne.Mishap);
            Assert.Equal(risk > 0 && second != 0 && explosionFixed, fixedOne.Longer);
            Assert.Equal(original.State, fixedOne.State);
            mishaps += original.Mishap ? 1 : 0;
            explosions += original.Longer ? 1 : 0;
            fixedMishaps += fixedOne.Mishap ? 1 : 0;
            fixedExplosions += fixedOne.Longer ? 1 : 0;
        }
        // the original: the explosion in 3 / 4, 2 / 3, 1 / 2 of the mishaps; fixed: none, 1 / 3, 3 / 4
        Assert.InRange((double)explosions / mishaps, new[] { 0.65, 0.55, 0.4 }[risk], new[] { 0.85, 0.78, 0.6 }[risk]);
        if (risk == 0)
        {
            Assert.Equal(0, fixedMishaps);
        }
        else
        {
            Assert.InRange((double)fixedExplosions / fixedMishaps, risk == 1 ? 0.22 : 0.65, risk == 1 ? 0.45 : 0.85);
        }
    }

    // ---- B-a1a2bc St. Nicholas ------------------------------------------------------------------------------------------------

    /// <summary>
    /// FixNicholasText (B-a1a2bc): Flail Weapons, Charisma, Endurance and the standing anywhere; fixed, Agility +8..15, Charisma +6..11,
    /// Riding +40..79, no Flail, no Endurance, and the standing only in Nancy.
    /// </summary>
    [Theory]
    [InlineData(false, 5)]
    [InlineData(true, 5)]
    [InlineData(false, Nancy)]
    [InlineData(true, Nancy)]
    public void NicholasGivesHisTextAndStandsOnlyInNancy(bool fixedGame, int location)
    {
        var s = Game(b => b.FixNicholasText = true, fixedGame, location);
        var (flail, riding, agility, endurance, charisma) = (Skill(s, 0, Characters.Skill.FlailWeapons), Skill(s, 0, Characters.Skill.Riding),
            Attr(s, 0, Attribute.Agility), Attr(s, 0, Attribute.Endurance), Attr(s, 0, Attribute.Charisma));
        var standing = s.Locations[location].Reputation;
        SaintBook.Help(s, 0, Nicholas);
        Assert.Equal(!fixedGame, Skill(s, 0, Characters.Skill.FlailWeapons) > flail);
        Assert.Equal(!fixedGame, Attr(s, 0, Attribute.Endurance) > endurance);
        Assert.Equal(fixedGame, Attr(s, 0, Attribute.Agility) - agility is >= 8 and <= 15);
        Assert.Equal(fixedGame, Skill(s, 0, Characters.Skill.Riding) - riding is >= 40 and <= 79);
        Assert.True(Attr(s, 0, Attribute.Charisma) > charisma);
        if (fixedGame)
        {
            Assert.Equal(location == Nancy, s.Locations[location].Reputation > standing);
        }
    }

    /// <summary>FixNicholasText in the open country: the standing goes to Nancy when it is the nearest city, and to no other city.</summary>
    [Fact]
    public void NicholasStandsInTheOpenCountryOnlyNearNancy()
    {
        var s = Game(b => b.FixNicholasText = true, true);
        s.CurrentLocation = GameState.Wilderness;
        s.MapPosition = new MapPosition(89, 179);
        var (nancy, other) = (s.Locations[Nancy].Reputation, s.Locations[Nancy + 1].Reputation);
        SaintBook.Help(s, 0, Nicholas);
        Assert.True(s.Locations[Nancy].Reputation > nancy);
        Assert.Equal(other, s.Locations[Nancy + 1].Reputation);

        var far = Game(b => b.FixNicholasText = true, true);
        far.CurrentLocation = GameState.Wilderness;
        far.MapPosition = new MapPosition(10, 20);
        var all = far.Locations.Select(l => l.Reputation).ToList();
        SaintBook.Help(far, 0, Nicholas);
        Assert.Equal(all, far.Locations.Select(l => l.Reputation).ToList());
    }

    // ---- B-bf6543 St. Theodore Tiro -------------------------------------------------------------------------------------------

    /// <summary>
    /// FixTheodoreTiroText (B-bf6543): the weapon in hand, Flail again, Charisma and Endurance; fixed, all seven weapon skills +15..29,
    /// Riding +25..49, Charisma, and no Endurance.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheodoreTiroGivesAllWeaponSkillsAndRiding(bool fixedGame)
    {
        var s = Game(b => b.FixTheodoreTiroText = true, fixedGame);
        var weapons = Enumerable.Range((int)Characters.Skill.EdgedWeapons, 7).Select(k => (Skill)k).ToList();
        var before = weapons.Select(k => Skill(s, 0, k)).ToList();
        var (riding, endurance, charisma) = (Skill(s, 0, Characters.Skill.Riding), Attr(s, 0, Attribute.Endurance), Attr(s, 0, Attribute.Charisma));
        SaintBook.Help(s, 0, TheodoreTiro);
        if (fixedGame)
        {
            Assert.All(weapons.Select((k, i) => Skill(s, 0, k) - before[i]), d => Assert.InRange(d, 15, 29));
            Assert.InRange(Skill(s, 0, Characters.Skill.Riding) - riding, 25, 49);
            Assert.Equal(endurance, Attr(s, 0, Attribute.Endurance));
        }
        else
        {
            Assert.Equal(riding, Skill(s, 0, Characters.Skill.Riding));
            Assert.True(Attr(s, 0, Attribute.Endurance) > endurance);
            Assert.Contains(weapons.Select((k, i) => Skill(s, 0, k) - before[i]), d => d == 0);
        }
        Assert.InRange(Attr(s, 0, Attribute.Charisma) - charisma, 6, 11);
    }

    // ---- B-e8ecd2 St. Eustace -------------------------------------------------------------------------------------------------

    /// <summary>
    /// FixEustaceHelp (B-e8ecd2): Edged, Thrown and Bows +6..11; fixed, Edged, Polearms, Thrown, Bows and Mechanical Missile +15..29 and a
    /// week (168 hours, about 164) of faster woodland steps.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EustaceRaisesFiveWeaponSkillsAndSpeedsTheWoods(bool fixedGame)
    {
        var s = Game(b => b.FixEustaceHelp = true, fixedGame);
        var skills = new[] { Characters.Skill.EdgedWeapons, Characters.Skill.Polearms, Characters.Skill.ThrownWeapons, Characters.Skill.Bows, Characters.Skill.MissileDevices };
        var before = skills.Select(k => Skill(s, 0, k)).ToList();
        var (riding, woodwise) = (Skill(s, 0, Characters.Skill.Riding), Skill(s, 0, Characters.Skill.Woodwise));
        SaintBook.Help(s, 0, Eustace);
        var gains = skills.Select((k, i) => Skill(s, 0, k) - before[i]).ToList();
        if (fixedGame)
        {
            Assert.All(gains, d => Assert.InRange(d, 15, 29));
        }
        else
        {
            Assert.InRange(gains[0], 6, 11);
            Assert.Equal(0, gains[1]);
            Assert.InRange(gains[2], 6, 11);
            Assert.InRange(gains[3], 6, 11);
            Assert.Equal(0, gains[4]);
        }
        Assert.InRange(Skill(s, 0, Characters.Skill.Riding) - riding, 10, 19);
        Assert.InRange(Skill(s, 0, Characters.Skill.Woodwise) - woodwise, 40, 69);
        Assert.Equal(fixedGame, DayProtections.RunsOnTheParty(s, DayProtections.EustaceTravel));
        HoursLater(s, 6 * 24);
        Assert.Equal(fixedGame, DayProtections.RunsOnTheParty(s, DayProtections.EustaceTravel));
        HoursLater(s, 2 * 24);
        Assert.False(DayProtections.RunsOnTheParty(s, DayProtections.EustaceTravel));
    }

    // ---- B-fe1d2c / B-32871d St. Edward ---------------------------------------------------------------------------------------

    private static void Purse(GameState s, int florins, int virtue)
    {
        s.Party.Purse = new Money((short)florins, 0, 0);
        for (var i = 0; i < s.Party.Slots.Count; i++)
        {
            if (s.Party.Slots[i].OccupiesSlot)
            {
                MemberRules.SetSkill(s, i, (int)Characters.Skill.Virtue, virtue);
            }
        }
    }

    /// <summary>
    /// FixEdwardPurse (B-fe1d2c): the original pays a quarter of the low 16 bits of the pfennig total (so 300 florins pay far less than a
    /// quarter), always when anyone is present; fixed, a true quarter of the whole purse, only when a Virtue was raised.
    /// </summary>
    [Theory]
    [InlineData(false, 100, 10, 18000)]
    [InlineData(true, 100, 10, 18000)]
    [InlineData(true, 150, 10, 27000)]
    [InlineData(true, 300, 10, 54000)]
    [InlineData(true, 300, 25, 72000)]
    [InlineData(true, 1000, 10, 180000)]
    public void EdwardChargesATrueQuarterOnlyWhenAVirtueWasRaised(bool fixedGame, int florins, int virtue, long expectedPfennigs)
    {
        var s = Game(b => b.FixEdwardPurse = true, fixedGame);
        Purse(s, florins, virtue);
        SaintBook.Help(s, 0, Edward);
        Assert.Equal(expectedPfennigs, s.Party.Purse.TotalPfennigs);
        Assert.All(Enumerable.Range(0, s.Party.Slots.Count).Where(i => s.Party.Slots[i].OccupiesSlot),
            i => Assert.True(MemberRules.Skill(s, i, (int)Characters.Skill.Virtue) >= 20));
    }

    /// <summary>The original's own figures stay with the flag off: 300 florins pay the quarter of 72000 mod 65536 (6464 / 4 = 1616 pfennigs), and no raise still pays.</summary>
    [Theory]
    [InlineData(300, 10, 72000 - 1616)]
    [InlineData(300, 25, 72000 - 1616)]
    [InlineData(100, 25, 24000 - 6000)]
    public void EdwardInTheOriginalWrapsAndAlwaysCharges(int florins, int virtue, long expectedPfennigs)
    {
        var s = Game(b => b.FixEdwardPurse = true, false);
        Purse(s, florins, virtue);
        SaintBook.Help(s, 0, Edward);
        Assert.Equal(expectedPfennigs, s.Party.Purse.TotalPfennigs);
    }

    /// <summary>FixEdwardHealingOnly (B-32871d): Endurance boosted past the maximum and taken back; fixed, healed 4..7 up to the maximum, kept.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EdwardBoostsOrHealsEndurance(bool fixedGame)
    {
        var s = Game(b => b.FixEdwardHealingOnly = true, fixedGame);
        var full = s.Party.Slot(0);
        full.AttributeMaximums[(int)Attribute.Endurance] = 40;
        full.Attributes[(int)Attribute.Endurance] = 40;
        SaintBook.Help(s, 0, Edward);
        Assert.Equal(fixedGame, full.Attributes[(int)Attribute.Endurance] == 40);
        var hurt = s.Party.Slot(1);
        hurt.AttributeMaximums[(int)Attribute.Endurance] = 40;
        hurt.Attributes[(int)Attribute.Endurance] = 30;
        SaintBook.Help(s, 1, Edward);
        var healed = hurt.Attributes[(int)Attribute.Endurance];
        Assert.InRange(healed, 34, 37);
        HoursLater(s, 36);
        Assert.Equal(fixedGame ? healed : 30, hurt.Attributes[(int)Attribute.Endurance]);
        var nearly = s.Party.Slot(2);
        nearly.AttributeMaximums[(int)Attribute.Endurance] = 40;
        nearly.Attributes[(int)Attribute.Endurance] = 38;
        SaintBook.Help(s, 2, Edward);
        if (fixedGame)
        {
            Assert.Equal(40, nearly.Attributes[(int)Attribute.Endurance]);
        }
        else
        {
            Assert.True(nearly.Attributes[(int)Attribute.Endurance] > 40);
        }
    }
}
