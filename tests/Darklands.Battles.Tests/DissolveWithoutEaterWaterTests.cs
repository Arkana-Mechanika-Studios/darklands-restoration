using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixDissolveWithoutEaterWater (battle Q25): a member's Dissolve Lock order is carried out (fighter-goto-action
/// R014+0x2170 case 7) after his Eater-Water has gone from his pack. Original (and with the stale-slot switch): the door opens all the
/// same; fixed: the order is cancelled and the door stays shut.
/// </summary>
public sealed class DissolveWithoutEaterWaterTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int DoorCountAt = 0x1F52, DoorsAt = 0x1F54, DoorOpenAt = 0x33D3;
    private const int EaterWater = 99;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADissolveOrderWithNoEaterWaterLeftOpensNothingInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixDissolveWithoutEaterWater = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x0B, 4242, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var level = t.Levels.Shown;
        var door = Enumerable.Range(0, level.GetByte(DoorCountAt)).First(k => level.GetByte(DoorOpenAt + k) == 0 && level.GetWord(DoorsAt + 14 * k) > 0);
        var member = t.Battle[0];
        for (var n = member.Items.Count - 1; n >= 0; n--)
        {
            if (member.Items[n].Code == EaterWater)
            {
                member.Items.RemoveAt(n);
            }
        }
        member.Door = door;
        member.DoorOpens = true;
        member.DissolveSlot = 0;
        member.Place = PlaceAction.DissolveLock;
        typeof(TacticalBattle).GetProperty("LockIsDoor", Any)!.SetValue(t, true);
        typeof(TacticalBattle).GetMethod("DoPlaceAction", Any)!.Invoke(t, [0]);
        Assert.Equal(PlaceAction.None, member.Place);
        Assert.Equal(!fixOn, level.GetByte(DoorOpenAt + door) != 0);
    }
}
