using Darklands.Core.Characters;
using Darklands.Core.Events;

namespace Darklands.Core.Rules;

/// <summary>What a conversion of a game's rules did besides turning the switches (see <see cref="RulesConversion.Convert"/>).</summary>
/// <param name="Rules">The rules the game plays with now (the same object as <see cref="GameState.Behaviour"/>).</param>
/// <param name="SkillBoostsMadePermanent">Running whole-party skill boosts that were freed, so their effect stays for good (clean-up a).</param>
/// <param name="PackCountsRepaired">Characters whose pack count of -1 was set to 0 (clean-up b).</param>
/// <param name="StandingsReset">The bank standings were set to 0, 0, 0 (clean-up c).</param>
public sealed record RulesConversionResult(OriginalBehaviour Rules, int SkillBoostsMadePermanent, int PackCountsRepaired, bool StandingsReset);

/// <summary>
/// Moves a game being played from one set of rules to another (Original, Fixed or Restored, any way), in the middle of the game.
/// It does what a switch cannot do by itself: where turning a fix on would meet state the other rules left behind, it makes that state
/// safe. The research behind each clean-up is in docs/ORIGINAL-VS-FIXED.md ("Changing the rules of a game you are playing").
/// </summary>
/// <remarks>
/// Not in the original: the rules presets are this program's. The conversion works on the game state only; the host that offers it
/// keeps a copy of the save before, refuses it inside a battle, and saves the game after it (DarklandsGame.ConvertRules).
/// <para>The clean-ups run when a switch turns <em>on</em>, because only then does the fixed path meet what the original path left:</para>
/// <list type="bullet">
/// <item><c>fix.events.everybody-boosts-undone</c>: skill boosts of the whole party (kind 0x49, owner -2) still running were made by the
/// original path, which never takes them back; the fixed path would, and a member capped at 99 or one who joined later would end below
/// the skill held before. They are freed, which makes them permanent, as the original would have left them.</item>
/// <item><c>fix.items.keep-percent-off-by-one</c>: a pack count of -1 that the original left on an empty pack (the next item given is lost
/// or lands in the previous pack) is set to 0.</item>
/// <item><c>fix.saves.bank-standings</c>: the standings with the Fugger, the Medici and the Hanse are not in an original save, so after
/// a load they are what the program held (another game's, or 0); they are set to 0 before the first save that records them.</item>
/// </list>
/// Lasting potion and saint bonuses given under the original rules (potion bonus +0x34, charm +0x41, fire protection +0x10) are
/// <em>kept</em>: nothing can tell which potion or saint gave what, and the player is told that effects already running keep working
/// as they did.
/// </remarks>
public static class RulesConversion
{
    /// <summary>
    /// The rules a game plays with after the switch to <paramref name="preset"/>: that preset's flags, then every flag the game's
    /// present rules have turned on or off by hand (<see cref="OriginalBehaviour.Differences"/>) as it has it, so a hand-set switch survives.
    /// </summary>
    public static OriginalBehaviour Target(OriginalBehaviour current, RulePreset preset)
    {
        ArgumentNullException.ThrowIfNull(current);
        var target = OriginalBehaviour.Of(preset);
        foreach (var (id, on) in current.Differences())
        {
            target.Set(id, on);
        }
        // the switches set by hand (developer mode, loader question 7) stay set by hand: the game stays Custom on its new preset
        foreach (var id in current.SetByHandIds)
        {
            target.Set(id, current.IsOn(id));
            target.MarkSetByHand(id);
        }
        return target;
    }

    /// <summary>
    /// Switches <paramref name="state"/> to the rules of <paramref name="preset"/> (hand-set flags kept) and makes its data safe for the
    /// switches that turned on. <see cref="GameState.Behaviour"/> is replaced, never changed in place: a battle takes the rules object it
    /// was built with, so the caller must not convert inside one.
    /// </summary>
    public static RulesConversionResult Convert(GameState state, RulePreset preset)
    {
        ArgumentNullException.ThrowIfNull(state);
        var before = state.Behaviour;
        var after = Target(before, preset);
        var boosts = 0;
        var packs = 0;
        var standings = false;
        if (after.FixEverybodyBoostsUndone && !before.FixEverybodyBoostsUndone)
        {
            boosts = MakeSkillBoostsPermanent(state);
        }
        if (after.FixKeepItemsOffByOne && !before.FixKeepItemsOffByOne)
        {
            packs = RepairPackCounts(state);
        }
        if (after.FixBankStandingsSaved && !before.FixBankStandingsSaved)
        {
            (state.FuggerStanding, state.MediciStanding, state.HanseStanding) = (0, 0, 0);
            standings = true;
        }
        state.Behaviour = after;
        return new RulesConversionResult(after, boosts, packs, standings);
    }

    /// <summary>Frees the whole party's running skill boosts (kind 0x49, owner -2); their boost stays on the members.</summary>
    private static int MakeSkillBoostsPermanent(GameState state)
    {
        var slots = state.Events.All().Where(s => s.Event.Kind == EventKinds.SkillBoost && s.Event.Owner == WholeParty).Select(s => s.Slot).ToList();
        foreach (var slot in slots)
        {
            state.Events.Free(slot);
        }
        return slots.Count;
    }

    /// <summary>The owner of an event made for the whole party.</summary>
    private const int WholeParty = -2;

    /// <summary>Sets every pack count of -1 to 0: the members, the roster's characters and the records the file still holds for the members.</summary>
    private static int RepairPackCounts(GameState state)
    {
        var seen = new HashSet<Character>(ReferenceEqualityComparer.Instance);
        var repaired = 0;
        void Repair(Character? character)
        {
            if (character is not null && seen.Add(character) && character.Pack.Stacks < 0)
            {
                character.Pack.Stacks = 0;
                repaired++;
            }
        }
        foreach (var member in state.Party.Slots)
        {
            Repair(member);
        }
        for (var entry = 0; entry < state.Roster.Characters.Count; entry++)
        {
            Repair(state.Roster.Characters[entry]);
            Repair(state.Roster.StoredRecord(entry));
        }
        return repaired;
    }
}
