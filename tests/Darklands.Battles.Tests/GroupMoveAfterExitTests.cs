using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixGroupMoveAfterExit (battle Q30, split audit row 28): fight-tick (R014+0x0F58) allows Group and Single file
/// (DS:D610) only with every able member on one floor. A member gone out through the exit keeps status 1 with the floor -99, so the
/// original keeps them greyed; fixed: he is left out of the test.
/// </summary>
public sealed class GroupMoveAfterExitTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMemberGoneOutLeavesGroupMoveAllowedInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixGroupMoveAfterExit = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(40, 1234, [(34, 4, 3), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var b = t.Battle;
        b.RealCombat = false;
        var gone = Enumerable.Range(1, Combatant.PartySlots - 1).First(i => b[i].IsAble);
        b[gone].Level = BattleEnd.LeftThroughExit;
        b.Clock = t.NextTickAt;
        Assert.True(t.Tick());
        Assert.Equal(fixOn, t.GroupMoveAllowed);
    }
}
