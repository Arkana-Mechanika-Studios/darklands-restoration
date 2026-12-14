using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;

namespace Darklands.Battles.Tests;

/// <summary>
/// A weapon whose type byte is no weapon's (a relic of the fortress or the mines, stored as type 0x9F and read back at a
/// battle's start as the char −97) is readied as the original readies it: from the bytes around the weapon tables, which
/// the port keeps (CombatTables.FirstOffset). Until 1.3 the port stopped there with an index out of its tables.
/// </summary>
public sealed class OddWeaponTypeTests
{
    [Fact]
    public void EveryNegativeWeaponTypeIsReadiedFromTheOriginalsBytes()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var exe = DarklandsExecutable.Load(files);
        var tables = CombatTablesReader.Read(exe);
        int Byte(int table, int index) => exe.Far(CombatTablesReader.WeaponSegment, table + index, 1)[0];
        // −1 with the missile flag is the usual "no missile weapon"; −97 is the relics' type byte 0x9F read as a char
        for (var weapon = -128; weapon < 0; weapon++)
        {
            foreach (var missileFlag in new[] { 0, 0x80 })
            {
                var b = new Battle(tables, new MscRandom(1)) { Behaviour = OriginalBehaviour.Of(RulePreset.Original) };
                b[0].Status = CharacterStatus.Able;
                string? code = null;
                Attacks.ReadyWeapon(b, 0, weapon, missileFlag, s => code = s);
                var w = weapon == -1 && missileFlag == 0 ? CombatTables.BareHands : weapon;
                var c = b[0];
                Assert.Equal(Byte(0x7669, w), c.WeaponSpeed);
                Assert.Equal(Byte(0x76A8, w), c.WeaponClass);
                Assert.Equal(Byte(0x76E7, w), c.WeaponDamage & 0xFF);
                Assert.Equal(Byte(0x7726, w), c.ReadiedMinimumSkill & 0xFF);
                Assert.Equal(new string([(char)Byte(0x75EB, 2 * w), (char)Byte(0x75EB, 2 * w + 1)]), code);
            }
        }
    }
}
