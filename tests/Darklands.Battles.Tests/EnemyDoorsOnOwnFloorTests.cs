using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixEnemyDoorsOnOwnFloor (battle Q24, split audit row 24): party-place-table (R014+0xDC14) opens a closed, unlocked
/// door of the level shown when an able enemy stands in its doorway (R014+0xDDE1), without testing the enemy's level. Original: an enemy
/// on another level at those coordinates opens it; fixed: only an enemy on the level shown does.
/// </summary>
public sealed class EnemyDoorsOnOwnFloorTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int DoorCountAt = 0x1F52, DoorsAt = 0x1F54, DoorOpenAt = 0x33D3;

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AnEnemyOnAnotherFloorOpensNoDoorInTheFixedRules(bool fixOn, bool onShownFloor)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixEnemyDoorsOnOwnFloor = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x0B, 4242, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var level = t.Levels.Shown;
        // a closed, unlocked door with a box
        var door = Enumerable.Range(0, level.GetByte(DoorCountAt)).First(k =>
            level.GetByte(DoorOpenAt + k) == 0 && level.GetByte(DoorsAt + 14 * k + 7) == 0 && level.GetWord(DoorsAt + 14 * k) > 0);
        var at = DoorsAt + 14 * door;
        int x = level.GetWord(at), y = level.GetWord(at + 2);
        var b = t.Battle;
        var enemy = Combatant.PartySlots;
        b[enemy].Status = CharacterStatus.Able;
        b[enemy].Position = new MapPoint((short)x, (short)y);
        b[enemy].Level = onShownFloor ? t.Levels.ShownIndex : t.Levels.ShownIndex + 1;
        typeof(TacticalBattle).GetMethod("PartyLocations", Any)!.Invoke(t, []);
        Assert.Equal(onShownFloor || !fixOn, level.GetByte(DoorOpenAt + door) != 0);
    }
}
