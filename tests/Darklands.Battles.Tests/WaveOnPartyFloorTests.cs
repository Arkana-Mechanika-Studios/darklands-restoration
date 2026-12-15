using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixWaveOnPartyFloor (battle Q29, split audit row 8, data safety): a reinforcement wave (enemy-placement-entry
/// R025+0x0000 mode 1) is placed on the level SHOWN. With the view on a lone member's level the original places it there (or nothing,
/// when that level has no such kind); fixed: on the party's level, the view coming back.
/// </summary>
public sealed class WaveOnPartyFloorTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const int Lone = 1;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWaveComesOnThePartysFloorWithTheFix(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixWaveOnPartyFloor = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x7C, 3434, [(8, 3, 2), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var b = t.Battle;
        var party = t.Levels.ShownIndex;
        var leader = b[b.Leader].Position;
        typeof(TacticalBattle).GetMethod("TakeStairs", Any)!.Invoke(t, [0, Lone]);
        var other = b[Lone].Level;
        Assert.NotEqual(party, other);
        t.SwitchLevel(other);
        var wave = new EnemyGroup { ReinforcementKind = 0, ReinforcementX = (short)leader.X, ReinforcementY = (short)leader.Y, ReinforcementSpread = 0x10, ReinforcementBatch = 1, ReinforcementPool = 1 };
        typeof(TacticalBattle).GetProperty("WaveGroup", Any)!.SetValue(t, wave);
        int OnPartyFloor() => b.Combatants.Skip(Combatant.PartySlots).Count(c => c.Status != CharacterStatus.Empty && c.Level == party);
        var before = OnPartyFloor();
        typeof(TacticalBattle).GetMethod("PlaceEnemies", Any)!.Invoke(t, [1, null, -1]);
        Assert.Equal(fixOn ? before + 1 : before, OnPartyFloor());
        Assert.Equal(other, t.Levels.ShownIndex);
    }
}
