using Darklands.Core.Battles;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;

namespace Darklands.Core.Tests;

/// <summary>
/// F-1 set 1b in a fight: the day-long protections of St. Patrick (missiles), St. Pantaleon (the four animals) and St. Dunstan (metal
/// armour) change the harm a blow does only with their flag on (the same prayer, the same blow, the same dice). The blows are strong
/// enough that the damage level stays above 7 (no table lookup): level 8..20 does roll / 2 + level - 6, above 20 level + roll - 10.
/// </summary>
public sealed class FixedRulesSet1bBattleTests
{
    // a member (party slot 0) hit by an enemy combatant: armour 2, quality 25 where it is hit; the blow strike quality 25, damage 30
    private static int Hit(GameState game, bool flagOn, Action<OriginalBehaviour> flag, Action<Combatant, Combatant> blow)
    {
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        if (flagOn)
        {
            flag(behaviour);
        }
        var battle = new Battle(new CombatTables(new byte[CombatTables.Length], new byte[16]), new MscRandom(7)) { DifficultyOf = game, Behaviour = behaviour };
        var target = battle[0];
        target.Member = game.Party.Slot(0);
        target.ArmourValue[0] = 2;
        target.ArmourQuality[0] = 25;
        var attacker = battle[5];
        attacker.StrikeQuality = 25;
        attacker.WeaponDamage = 30;
        attacker.WeaponClass = 3;
        blow(attacker, target);
        return Attacks.HitDamage(battle, 5, 0, HitResult.Hit, 0);
    }

    private static GameState Prayed(int saint, Action<OriginalBehaviour> flag)
    {
        var s = TestGame.Create();
        flag(s.Behaviour);
        SaintBook.Help(s, 0, saint);
        return s;
    }

    /// <summary>St. Patrick (B-a19878): +2 armour against a missile only, with FixPatrickMissileArmour on.</summary>
    [Fact]
    public void PatricksArmourCountsAgainstMissilesOnly()
    {
        void Flag(OriginalBehaviour b) => b.FixPatrickMissileArmour = true;
        var game = Prayed(104, Flag);
        // penetration 4 against armour 2; +2 makes them equal: the bonus is halved (30 -> 15)
        void Missile(Combatant a, Combatant _)
        {
            a.WeaponClass = 4;
            a.Action = CombatAction.Missile;
        }
        void Melee(Combatant a, Combatant _) => a.WeaponClass = 4;
        Assert.True(Hit(game, true, Flag, Missile) < Hit(game, false, Flag, Missile));
        Assert.Equal(Hit(game, false, Flag, Melee), Hit(game, true, Flag, Melee));
    }

    /// <summary>St. Pantaleon (B-ce6144): +1 armour against the Wolf, Boar, Bear and Spider only, with FixPantaleonFireAndAnimals on.</summary>
    [Theory]
    [InlineData(44, true)]     // a wolf
    [InlineData(51, true)]     // a boar
    [InlineData(41, true)]     // a bear
    [InlineData(45, true)]     // a spider
    [InlineData(1, false)]     // a man with a weapon
    public void PantaleonsArmourCountsAgainstTheFourAnimals(int weapon, bool animal)
    {
        void Flag(OriginalBehaviour b) => b.FixPantaleonFireAndAnimals = true;
        var game = Prayed(103, Flag);
        // penetration 3 against armour 2; +1 makes them equal: the bonus is halved
        void Blow(Combatant a, Combatant _) => a.DefaultWeapon = (sbyte)weapon;
        var off = Hit(game, false, Flag, Blow);
        var on = Hit(game, true, Flag, Blow);
        Assert.Equal(animal, on < off);
        Assert.True(on <= off);
    }

    /// <summary>St. Dunstan (B-243faa): +20 quality on metal armour only (two damage levels less), with FixDunstanMetalArmour on.</summary>
    [Theory]
    [InlineData(73, true)]     // chainmail on the body
    [InlineData(84, true)]     // plate on a limb
    [InlineData(71, false)]    // leather
    public void DunstansQualityCountsOnMetalArmour(int armour, bool metal)
    {
        void Flag(OriginalBehaviour b) => b.FixDunstanMetalArmour = true;
        var game = Prayed(39, Flag);
        void Blow(Combatant _, Combatant t) => t.ArmourType[0] = (sbyte)armour;
        var off = Hit(game, false, Flag, Blow);
        var on = Hit(game, true, Flag, Blow);
        Assert.Equal(metal ? off - 2 : off, on);
    }

    /// <summary>FixCharityFire (B-315695) and FixErasmusFire (B-f32e0e) each act alone: the other saint keeps the original's charm.</summary>
    [Theory]
    [InlineData(20, 90)]
    [InlineData(45, 50)]
    public void CharityAndErasmusEachFollowTheirOwnFlag(int saint, int fire)
    {
        var charityOn = TestGame.Create();
        charityOn.Behaviour.FixCharityFire = true;
        SaintBook.Help(charityOn, 0, saint);
        var erasmusOn = TestGame.Create();
        erasmusOn.Behaviour.FixErasmusFire = true;
        SaintBook.Help(erasmusOn, 0, saint);
        var (fixedOne, otherOne) = saint == 20 ? (charityOn, erasmusOn) : (erasmusOn, charityOn);
        Assert.Equal(fire, fixedOne.Party.Slot(0).FirewallStrength);
        Assert.Equal(0, fixedOne.Party.Slot(0).BattleCharms & 0xF0);
        Assert.Equal(0, otherOne.Party.Slot(0).FirewallStrength);
        Assert.Equal(0xA0, otherOne.Party.Slot(0).BattleCharms & 0xF0);
    }

    /// <summary>
    /// Battle Q6 (B-2e264a): a target carrying the fire bits of the charm byte (0x70, as after Firewall and St. Polycarp under the
    /// Original rules) and 2 of armour charm takes a blow as if it had 112 + 2 more armour; with FixCharmFireBitsNotArmour on, only
    /// the 2 count. Without the fire bits the flag changes nothing.
    /// </summary>
    [Fact]
    public void TheCharmsFireBitsAreNotArmourInTheFixedRules()
    {
        void Flag(OriginalBehaviour b) => b.FixCharmFireBitsNotArmour = true;
        var game = TestGame.Create();
        // a blow of damage 120, so that even cut to an eighth (15) its level stays above 7 (no table lookup)
        void Charmed(Combatant a, Combatant t)
        {
            a.WeaponClass = 4;
            a.WeaponDamage = 120;
            t.Protection = 0x72;
        }
        void ArmourCharmOnly(Combatant a, Combatant t)
        {
            a.WeaponClass = 4;
            a.WeaponDamage = 120;
            t.Protection = 0x02;
        }
        Assert.True(Hit(game, true, Flag, Charmed) > Hit(game, false, Flag, Charmed));
        Assert.Equal(Hit(game, false, Flag, ArmourCharmOnly), Hit(game, true, Flag, Charmed));
        Assert.Equal(Hit(game, false, Flag, ArmourCharmOnly), Hit(game, true, Flag, ArmourCharmOnly));
    }

    /// <summary>
    /// Battle Q7 (B-0d81e6): a weapon of penetration 12 with 4 more from a potion wraps to 0 in the original, below armour 2, so the
    /// blow's bonus is cut to an eighth; with FixPenetrationNoWrap on it is 16, and the potion no longer makes the blow weaker.
    /// </summary>
    [Fact]
    public void ThePotionsPenetrationNoLongerWrapsInTheFixedRules()
    {
        void Flag(OriginalBehaviour b) => b.FixPenetrationNoWrap = true;
        var game = TestGame.Create();
        // a blow of damage 120, so that even cut to an eighth (15) its level stays above 7 (no table lookup)
        void WithPotion(Combatant a, Combatant _)
        {
            a.WeaponClass = 12;
            a.WeaponDamage = 120;
            a.WeaponBonus = 4;
        }
        void WithoutPotion(Combatant a, Combatant _)
        {
            a.WeaponClass = 12;
            a.WeaponDamage = 120;
        }
        Assert.True(Hit(game, false, Flag, WithPotion) < Hit(game, false, Flag, WithoutPotion));
        Assert.True(Hit(game, true, Flag, WithPotion) > Hit(game, false, Flag, WithPotion));
        Assert.True(Hit(game, true, Flag, WithPotion) >= Hit(game, true, Flag, WithoutPotion));
        Assert.Equal(Hit(game, false, Flag, WithoutPotion), Hit(game, true, Flag, WithoutPotion));
    }

    /// <summary>
    /// Battle Q7, with the weapons' real class bytes (0x11 to 0x27 for the party's weapons: the high nibble is the weapon's
    /// kind, the low nibble its penetration, 1 to 9): the fix adds only the two low nibbles. Wherever the original's sum does
    /// not pass 15 the fix gives the same penetration; past 15 it keeps the sum instead of wrapping (Great Power's +14 of the
    /// original rules on a weapon of penetration 4 gave 2, now 18). The kind nibble never counts.
    /// </summary>
    [Fact]
    public void ThePenetrationFixAddsOnlyTheLowNibbles()
    {
        var original = OriginalBehaviour.Of(RulePreset.Original);
        var fixedRules = OriginalBehaviour.Of(RulePreset.Original);
        fixedRules.FixPenetrationNoWrap = true;
        for (var weaponClass = 0x11; weaponClass <= 0x39; weaponClass++)
        {
            for (var bonus = 0; bonus <= 0xFF; bonus++)
            {
                var sum = (bonus & 0xF) + (weaponClass & 0xF);
                Assert.Equal(sum & 0xF, Attacks.Penetration(original, bonus, weaponClass));
                Assert.Equal(sum, Attacks.Penetration(fixedRules, bonus, weaponClass));
            }
        }
        Assert.Equal(2, Attacks.Penetration(original, 0x0E, 0x24));
        Assert.Equal(18, Attacks.Penetration(fixedRules, 0x0E, 0x24));
        Assert.Equal(4, Attacks.Penetration(fixedRules, 0x00, 0x24));
    }

    /// <summary>Battle Q7: a blow with a real class byte (0x24: a greatsword's kind and penetration 4) and no potion is the same
    /// with the fix as without it (the kind nibble is no penetration).</summary>
    [Fact]
    public void ABlowWithNoPotionIsTheSameWithThePenetrationFix()
    {
        void Flag(OriginalBehaviour b) => b.FixPenetrationNoWrap = true;
        var game = TestGame.Create();
        void Greatsword(Combatant a, Combatant t)
        {
            a.WeaponClass = 0x24;
            // a blow of damage 120 (no table lookup), against armour 6: penetration 4 does not pass it (the bonus is cut), the
            // whole byte 0x24 would
            a.WeaponDamage = 120;
            t.Protection = 0x06;
        }
        Assert.Equal(Hit(game, false, Flag, Greatsword), Hit(game, true, Flag, Greatsword));
    }

    /// <summary>
    /// Battle Q10 (B-08f8dd): four blows of level 40 (32 to 42 each) on one target before the queue is applied: in the original they wrap the
    /// endurance queue past 127 to a negative number; with FixDamageQueueStops on it stops at 127 (and the strength queue likewise
    /// never turns negative).
    /// </summary>
    [Fact]
    public void TheDamageQueueStopsAt127InTheFixedRules()
    {
        (int Endurance, int Strength) FourBlows(bool fixOn)
        {
            var behaviour = OriginalBehaviour.Of(RulePreset.Original);
            behaviour.FixDamageQueueStops = fixOn;
            var battle = new Battle(new CombatTables(new byte[CombatTables.Length], new byte[16]), new MscRandom(7)) { Behaviour = behaviour };
            var t = battle[5];
            Attacks.QueueDamage(battle, 40, 5, 9, 0);
            Attacks.QueueDamage(battle, 40, 5, 9, 0);
            Attacks.QueueDamage(battle, 40, 5, 9, 0);
            Attacks.QueueDamage(battle, 40, 5, 9, 0);
            return (t.QueuedEndurance, t.QueuedStrength);
        }
        var wrapped = FourBlows(fixOn: false);
        var stopped = FourBlows(fixOn: true);
        Assert.True(wrapped.Endurance < 0);
        Assert.Equal(127, stopped.Endurance);
        Assert.True(stopped.Strength > 0);
    }
}
