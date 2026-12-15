using System.Reflection;
using Darklands.Cards;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;

namespace Darklands.Battles.Tests;

/// <summary>
/// OriginalBehaviour.FixEncountersFoundOnPartyFloor (battle Q28, split audit row 23): trigger-check (R014+0x4442) tests the hidden
/// encounters of the party's level against every able member's place. A lone member on another level, standing at an encounter's spot
/// in his own level's coordinates, finds it in the original (the record is taken from the list); fixed: only members on the party's level.
/// </summary>
public sealed class EncountersFoundOnPartyFloorTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALoneMemberOnAnotherFloorWakesNoEncounterInTheFixedRules(bool fixOn)
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixEncountersFoundOnPartyFloor = fixOn;
        var (_, t) = BattleScreenTests.Start(GameFolder.Files!, new BattleRequest(0x0B, 4242, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]), s => s.Behaviour = behaviour);
        var b = t.Battle;
        var party = t.Levels.ShownIndex;
        b.PartyLevel = party;
        var lone = b[0];
        var spot = lone.Position;
        // nobody else can find it: the others are down; the lone member stands on another level at the encounter's coordinates
        for (var i = 1; i < Combatant.PartySlots; i++)
        {
            b[i].Status = CharacterStatus.Unconscious;
        }
        lone.Level = party + 1;
        var list = t.Levels.Activations[party];
        list.Clear();
        list.Add(new EnemyGroup { X = (short)spot.X, Y = (short)spot.Y, Spread = 0x10 });
        t.PauseByte = 0;
        typeof(TacticalBattle).GetMethod("CheckActivations", Any)!.Invoke(t, []);
        Assert.Equal(fixOn ? 1 : 0, list.Count);
    }
}
