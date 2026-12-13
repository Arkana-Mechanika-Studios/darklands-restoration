using System.Text.RegularExpressions;
using Darklands.Content;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// Keeps a spec-1 mod.json's <c>kinds</c> in step with what the Workshop puts in the mod (loader question 4: a kind the mod holds
/// but does not name leaves it out): when a page saves record changes or imports a picture or a sound, the kinds the mod now
/// holds are added to the list. Only that list is rewritten, so the file's comments and layout stay. An older mod.json (no
/// <c>spec</c>) needs none: its kinds are what it holds.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
internal static class ModManifestKinds
{
    private static readonly Regex KindsList = new("(\"kinds\"\\s*:\\s*)\\[[^\\]]*\\]", RegexOptions.CultureInvariant);

    /// <summary>Adds the kinds the mod holds but its mod.json does not name; returns those added (none: the file is not written).</summary>
    public static IReadOnlyList<string> Sync(string folder)
    {
        var manifest = ModFolders.Read(folder);
        if (manifest.Json is not { } json)
        {
            return [];
        }
        var mod = ModFolder.From(manifest);
        if (mod.Info.Spec != 1 || mod.Info.DeclaredKinds is not { } declared || !KindsList.IsMatch(json))
        {
            return [];
        }
        var missing = mod.Kinds.Where(k => !declared.Contains(k)).ToList();
        if (missing.Count == 0)
        {
            return [];
        }
        var list = "[" + string.Join(", ", declared.Concat(missing).Select(k => $"\"{k}\"")) + "]";
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), KindsList.Replace(json, m => m.Groups[1].Value + list, 1));
        return missing;
    }
}
