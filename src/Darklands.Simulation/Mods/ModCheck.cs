using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;

namespace Darklands.Simulation.Mods;

/// <summary>
/// The mod check (mod spec §11; <c>DarklandsRP --check-mod &lt;folder or name&gt;</c>, and the Workshop): the game's own reading and
/// checks of the mods named, in their order, without starting the game, plus the warnings only a mod's author needs (an older
/// mod.json, a kind declared with nothing behind it, files the game does not read). It says, for each mod, whether the game would
/// play it, its kinds and class, its content hash, and why it would not.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public static class ModCheck
{
    /// <summary>One mod's result.</summary>
    /// <param name="Mod">The mod as read.</param>
    /// <param name="Played">Whether the game would play it with the other mods checked.</param>
    /// <param name="Problems">Why it would not be played (empty when it is).</param>
    /// <param name="Hash">Its content hash (mod spec §8), empty when its folder is not there.</param>
    /// <param name="Order">Its place among the mods played (0 the first), or -1 when it is not played.</param>
    public sealed record Result(ModFolder Mod, bool Played, IReadOnlyList<string> Problems, string Hash, int Order = -1)
    {
        /// <summary>The mod's class in words: gameplay (it marks saves) or cosmetic.</summary>
        public string Class => Mod.IsGameplay ? "gameplay" : "cosmetic";
    }

    /// <summary>
    /// Checks the mods of <paramref name="manifests"/> together, in that order, against the game's files (<paramref name="files"/>:
    /// the records their changes are checked against and the message files their cards may not name; null: neither is checked).
    /// Returns one result per mod and the loader's whole log. <paramref name="packs"/>: the language and font packs the settings choose
    /// (a mod that gives another is not played).
    /// </summary>
    public static (IReadOnlyList<Result> Results, IReadOnlyList<string> Log) Run(IReadOnlyList<ModManifest> manifests, GameFiles? files,
        SemanticVersion? program = null, ModPackSettings? packs = null)
    {
        var assets = files is null ? null : new GameAssets(files);
        var set = ModSet.Load(manifests, null, assets is null ? null : assets.IsGameMessageFile, files is null ? null : GameData.For(files), program, packs);
        var results = new List<Result>();
        foreach (var mod in set.Mods)
        {
            var order = set.Played.ToList().FindIndex(p => p.Source.Id == mod.Source.Id && p.Folder == mod.Folder);
            var played = order >= 0;
            var problems = played ? [] : set.WhyNotPlayed(mod);
            results.Add(new Result(mod, played, problems, ModLimits.ContentHashIfOnDisk(mod.Folder), order));
        }
        return (results, set.Log);
    }

    /// <summary>
    /// The check as the command line prints it: for each mod, played or not, its kinds, class and hash, then its problems and
    /// warnings, one per line. Returns the exit code: 0 when every mod would be played, 1 otherwise.
    /// </summary>
    public static int Print(IReadOnlyList<Result> results, TextWriter say)
    {
        // the order the game would play them in, when it is not the order given (mod spec §6.1)
        var played = results.Where(r => r.Played).ToList();
        if (played.Count > 1 && !played.Select(r => r.Order).SequenceEqual(played.Select(r => r.Order).Order()))
        {
            say.WriteLine($"played in the order: {string.Join(", ", played.OrderBy(r => r.Order).Select(r => r.Mod.Source.Id))} (after the mods each requires or loads after)");
        }
        foreach (var result in results)
        {
            var mod = result.Mod;
            say.WriteLine($"{mod.Source}: {(result.Played ? "would be played" : "would NOT be played")}");
            say.WriteLine($"  {(mod.IsPackFolder ? "a pack folder, no mod.json" : $"spec {mod.Info.Spec}")}; kinds: {(mod.Kinds.Count > 0 ? string.Join(", ", mod.Kinds) : "none")}; {result.Class}"
                + (result.Hash.Length > 0 ? $"; content hash {result.Hash}" : ""));
            foreach (var problem in result.Problems)
            {
                say.WriteLine($"  problem: {problem}");
            }
            foreach (var warning in mod.Warnings)
            {
                say.WriteLine($"  warning: {warning}");
            }
        }
        if (results.Count == 0)
        {
            say.WriteLine("no mod found to check");
            return 1;
        }
        return results.All(r => r.Played) ? 0 : 1;
    }

    /// <summary>The check as JSON for tools (mod spec §11): <c>{"mods": [{ "id", "folder", "played", "spec", "pack", "kinds", "class", "hash", "problems", "warnings" }], "log": [...]}</c>.</summary>
    public static string Json(IReadOnlyList<Result> results, IReadOnlyList<string> log)
    {
        var mods = new JsonArray();
        foreach (var result in results)
        {
            mods.Add(new JsonObject
            {
                ["id"] = result.Mod.Source.Id,
                ["name"] = result.Mod.Source.Name,
                ["version"] = result.Mod.Source.Version,
                ["folder"] = result.Mod.Folder,
                ["played"] = result.Played,
                ["order"] = result.Order,
                ["spec"] = result.Mod.Info.Spec,
                ["pack"] = result.Mod.IsPackFolder,
                ["kinds"] = new JsonArray([.. result.Mod.Kinds.Select(k => (JsonNode)k)]),
                ["class"] = result.Class,
                ["hash"] = result.Hash,
                ["problems"] = new JsonArray([.. result.Problems.Select(p => (JsonNode)p)]),
                ["warnings"] = new JsonArray([.. result.Mod.Warnings.Select(w => (JsonNode)w)]),
            });
        }
        var file = new JsonObject { ["mods"] = mods, ["log"] = new JsonArray([.. log.Select(l => (JsonNode)l)]) };
        return file.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
    }
}
