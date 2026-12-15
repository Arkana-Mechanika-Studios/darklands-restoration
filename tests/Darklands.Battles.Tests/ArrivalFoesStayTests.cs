using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixArrivalFoesStay (battle Q23, split audit row 12): a lone member takes the stairs back to the party while it fights
/// an enemy. Original: the step for a party leaving a floor (R023+0x17D2) counts that enemy as left behind, so it vanishes or freezes
/// for a later placement, and real combat ends. Fixed: only enemies away from the party's floor count, so it stays and the fight goes on.
/// </summary>
public sealed class ArrivalFoesStayTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int StairsAt = 0x2FB8;
    private const int Lone = 1;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMemberRejoiningLeavesThePartysFoesInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixArrivalFoesStay = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x7C, 3434, [(8, 3, 2), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var b = t.Battle;
        var takeStairs = typeof(TacticalBattle).GetMethod("TakeStairs", Any)!;
        var party = b.PartyLevel;
        var enemy = Combatant.PartySlots;
        b[enemy].Status = CharacterStatus.Able;
        b[enemy].Level = party;
        var spot = b[enemy].Position;

        // the lone member goes down: the party is split
        takeStairs.Invoke(t, [0, Lone]);
        var other = b[Lone].Level;
        Assert.NotEqual(party, other);
        Assert.Equal(party, b.PartyLevel);
        t.SwitchLevel(other);

        // the party fights its enemy; the lone member takes the stairs of his floor that lead back
        b.RealCombat = true;
        var image = t.Levels.Shown.Image;
        var back = Enumerable.Range(0, 6).First(r => (sbyte)image[StairsAt + 14 * r + 6] == party);
        takeStairs.Invoke(t, [back, Lone]);
        Assert.Equal(party, b[Lone].Level);
        Assert.Equal(party, b.PartyLevel);

        if (fixOn)
        {
            Assert.True(b[enemy].IsAble);
            Assert.Equal(spot, b[enemy].Position);
            Assert.True(b.RealCombat);
            Assert.True(t.ActivationsEnabled);
        }

        // followers placed at the stairs later (R025+0x0CFC): the foe on the party's floor is moved only in the original
        if (b[enemy].Status != CharacterStatus.Empty)
        {
            var before = b[enemy].Position;
            t.InitialEnemySpot = (b[Lone].Position, 4);
            t.SwitchLevel(party);
            typeof(TacticalBattle).GetMethod("PlaceInitialEnemies", Any)!.Invoke(t, []);
            if (fixOn)
            {
                Assert.Equal(before, b[enemy].Position);
            }
        }
        else
        {
            // gone, or frozen until it is placed again at the stairs
            Assert.True(!b[enemy].IsAble || !t.ActivationsEnabled);
            Assert.False(b.RealCombat);
        }
    }
}
