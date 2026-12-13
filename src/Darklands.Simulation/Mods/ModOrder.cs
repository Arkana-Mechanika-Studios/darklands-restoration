using Darklands.Content;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The order mods are played in (mod spec §6.1): the player's order, corrected so that each mod comes after the mods it
/// <c>requires</c> and after those of its <c>loadAfter</c> that are played too. A mod is left out, with a line that says why, when
/// the program's version is outside its <c>engine</c> range, a mod it requires is not played or not at a version it accepts, it
/// conflicts with a mod played before it, it is listed twice, or it is in a cycle of requires and loadAfter.
/// </summary>
/// <remarks>
/// The correction is a stable sort: of the mods whose own earlier mods are all placed, the one the player put first goes next, so
/// mods that say nothing of each other keep the player's order. Leaving a mod out can leave out a mod that requires it, so the
/// checks repeat until every mod kept is sound.
/// </remarks>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public static class ModOrder
{
    /// <summary>
    /// The mods to play, in their order, and a line for each mod left out (starting with the mod's id). <paramref name="program"/> is
    /// the program's version the <c>engine</c> ranges are read against (null: <see cref="ProgramVersion"/>).
    /// </summary>
    public static (IReadOnlyList<ModFolder> Order, IReadOnlyList<(ModFolder Mod, string Why)> LeftOut) Arrange(IReadOnlyList<ModFolder> mods,
        SemanticVersion? program = null)
    {
        program ??= ProgramVersion;
        var leftOut = new List<(ModFolder, string)>();
        var kept = new List<ModFolder>();
        foreach (var mod in mods)
        {
            if (kept.FirstOrDefault(k => k.Info.Id == mod.Info.Id) is { } first)
            {
                leftOut.Add((mod, $"{mod.Info.Id}: listed twice; the first is played ({first.Folder})"));
            }
            else if (!mod.Info.Engine.Holds(program))
            {
                leftOut.Add((mod, $"{mod.Info.Id}: runs on program versions {mod.Info.Engine}; this program is {program}"));
            }
            else
            {
                kept.Add(mod);
            }
        }
        while (true)
        {
            var changed = false;
            // what each mod asks of the others: the mods it requires, at the versions it accepts; none it conflicts with before it
            foreach (var mod in kept.ToList())
            {
                if (Why(mod, kept) is { } why)
                {
                    kept.Remove(mod);
                    leftOut.Add((mod, $"{mod.Info.Id}: {why}"));
                    changed = true;
                }
            }
            if (changed)
            {
                continue;
            }
            var (order, cycle) = Sort(kept);
            if (cycle.Count == 0)
            {
                return (order, leftOut);
            }
            var names = string.Join(", ", cycle.Select(m => m.Info.Id));
            foreach (var mod in cycle)
            {
                kept.Remove(mod);
                leftOut.Add((mod, $"{mod.Info.Id}: is in a cycle of \"requires\" and \"loadAfter\" ({names}): each must come after another"));
            }
        }
    }

    /// <summary>Why a mod cannot be played with the others kept, or null.</summary>
    private static string? Why(ModFolder mod, List<ModFolder> kept)
    {
        foreach (var (id, range) in mod.Info.Requires)
        {
            if (kept.FirstOrDefault(k => k.Info.Id == id) is not { } other)
            {
                return $"requires the mod \"{id}\" ({range}), which is not played";
            }
            if (!range.Holds(other.Info.SemanticVersion))
            {
                return $"requires the mod \"{id}\" at {range}; it is at {other.Info.Version}";
            }
        }
        // of a pair that conflicts (either may say so), the one the player put later is left out
        var place = kept.IndexOf(mod);
        foreach (var other in kept.Take(place))
        {
            if (mod.Info.Conflicts.TryGetValue(other.Info.Id, out var mine) && mine.Holds(other.Info.SemanticVersion))
            {
                return $"conflicts with the mod \"{other.Info.Id}\" {other.Info.Version} (its \"conflicts\"), played before it";
            }
            if (other.Info.Conflicts.TryGetValue(mod.Info.Id, out var theirs) && theirs.Holds(mod.Info.SemanticVersion))
            {
                return $"the mod \"{other.Info.Id}\", played before it, conflicts with it (its \"conflicts\")";
            }
        }
        return null;
    }

    /// <summary>The stable sort; the mods it cannot place are those in a cycle (and the mods after them, which come back next round).</summary>
    private static (List<ModFolder> Order, List<ModFolder> Cycle) Sort(List<ModFolder> mods)
    {
        var ids = mods.Select(m => m.Info.Id).ToHashSet(StringComparer.Ordinal);
        List<string> Before(ModFolder mod) =>
            [.. mod.Info.Requires.Keys.Concat(mod.Info.LoadAfter).Where(ids.Contains).Where(id => id != mod.Info.Id).Distinct()];
        var order = new List<ModFolder>();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new List<ModFolder>(mods);
        while (waiting.FirstOrDefault(m => Before(m).All(placed.Contains)) is { } next)
        {
            order.Add(next);
            placed.Add(next.Info.Id);
            waiting.Remove(next);
        }
        if (waiting.Count == 0)
        {
            return (order, []);
        }
        // the mods that reach themselves through the mods they must come after are the cycle; the rest only wait for it
        bool Reaches(ModFolder from, string target, HashSet<string> seen)
        {
            foreach (var id in Before(from).Where(id => !placed.Contains(id)))
            {
                if (id == target)
                {
                    return true;
                }
                if (seen.Add(id) && waiting.FirstOrDefault(m => m.Info.Id == id) is { } next && Reaches(next, target, seen))
                {
                    return true;
                }
            }
            return false;
        }
        return (order, [.. waiting.Where(m => Reaches(m, m.Info.Id, []))]);
    }

    /// <summary>The first release that implements mod spec 1 (release 1.3.0, mod spec §10).</summary>
    public static readonly SemanticVersion FirstSpec1Release = new(1, 3, 0, "");

    /// <summary>
    /// The program's version as <c>engine</c> ranges read it: its build's version, the same for every part of the program, but never
    /// below <see cref="FirstSpec1Release"/>. A development build made before the 1.3 release sets its version still says 1.2.0 and
    /// already reads spec-1 mods, so a mod written for 1.3 (<c>"&gt;=1.3.0"</c>) plays on it; from the 1.3 release on, this is the
    /// build's version itself (a choice taken without a question, the loader's design note).
    /// </summary>
    public static SemanticVersion ProgramVersion { get; } = AtLeastSpec1(
        SemanticVersion.Parse((typeof(ModOrder).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "").Split('+')[0]));

    /// <summary>A build's version as <c>engine</c> reads it (see <see cref="ProgramVersion"/>).</summary>
    public static SemanticVersion AtLeastSpec1(SemanticVersion? build) =>
        build is not null && build >= FirstSpec1Release ? build : FirstSpec1Release;
}
