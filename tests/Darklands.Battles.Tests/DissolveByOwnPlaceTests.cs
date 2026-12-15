using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixDissolveByOwnPlace (battle Q26, split audit row 20): a member stands in the doorway of a locked door with a
/// Dissolve Lock order while the flag DS:CA99 says "a chest" (the leader at a locked chest). Original: he opens his last chest and the
/// door stays shut; fixed: his own place decides and the door opens.
/// </summary>
public sealed class DissolveByOwnPlaceTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int DoorCountAt = 0x1F52, DoorsAt = 0x1F54, DoorOpenAt = 0x33D3;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADissolveOrderWorksOnTheMembersOwnDoorInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixDissolveByOwnPlace = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x0B, 4242, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var level = t.Levels.Shown;
        var door = Enumerable.Range(0, level.GetByte(DoorCountAt)).First(k => level.GetByte(DoorOpenAt + k) == 0 && level.GetWord(DoorsAt + 14 * k) > 0);
        var member = t.Battle[0];
        member.Flags |= TacticalFlags.InDoorway;
        member.Door = door;
        member.DoorOpens = true;
        member.Chest = 0;
        member.Place = PlaceAction.DissolveLock;
        // the leader's place tests last saw a locked chest
        typeof(TacticalBattle).GetProperty("LockIsDoor", Any)!.SetValue(t, false);
        typeof(TacticalBattle).GetMethod("DoPlaceAction", Any)!.Invoke(t, [0]);
        Assert.Equal(fixOn, level.GetByte(DoorOpenAt + door) != 0);
    }
}
