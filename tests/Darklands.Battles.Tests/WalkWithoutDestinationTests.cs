using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixWalkWithoutDestination (battle Q27, the players' "rapid fire", groups.io #9306): a member whose missile order
/// stands is given F with no destination. Original (command-mode-end R014+0xBCA8): the hand weapon is readied (the missile flag 0x80 of
/// FullStrength cleared) and the missile order left; fixed: nothing changes, the missile weapon stays readied.
/// </summary>
public sealed class WalkWithoutDestinationTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FleeWithNoDestinationKeepsTheShotInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixWalkWithoutDestination = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(40, 1234, [(34, 4, 3), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var c = t.Battle[0];
        // a standing missile order: the missile weapon readied (missile flag 0x80), the action a shot
        typeof(TacticalBattle).GetMethod("ReadyWeapon", Any, [typeof(int), typeof(int), typeof(int)])!.Invoke(t, [0, c.MissileWeapon, 0x80]);
        c.Action = CombatAction.Missile;
        c.Target = (sbyte)Combatant.PartySlots;
        t.EnterOrderMode(0);
        // the cursor on the member's target, as order mode takes it when the target has a hot spot on the screen
        typeof(TacticalBattle).GetProperty("CursorTarget", Any)!.SetValue(t, (int)c.Target);
        typeof(TacticalBattle).GetProperty("Cursor", Any)!.SetValue(t, OrderCursor.Target);
        t.ChooseOrder(1, flee: true);
        t.LeaveOrderMode();
        Assert.Equal(CombatAction.Missile, c.Action);
        Assert.Equal(Combatant.PartySlots, c.Target);
        Assert.Equal(fixOn, (c.FullStrength & 0x80) != 0);
    }
}
