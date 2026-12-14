using System.Text.Json;
using System.Text.RegularExpressions;
using Darklands.Content;

namespace Darklands.Simulation.Mods;

/// <summary>
/// What a mod.json says about the mod itself (mod spec §3.1): its spec, id, name, version, the program versions it runs on, the
/// kinds of content it holds and how it stands to other mods. A spec-0 mod.json (no <c>spec</c>, mod spec §3.2) gets the values
/// spec 1 gives it: the folder's name as its id, any program version, its kinds taken from what it holds.
/// </summary>
/// <remarks>Provisional while the spec is a public draft (loader question 2): a change the review asks for is a small edit here.</remarks>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public sealed record ModInfo
{
    /// <summary>The spec major versions this program reads (0: today's older mod.json; 1: mod spec version 1).</summary>
    public const int LatestSpec = 1;

    /// <summary>The kinds of content (mod spec §4) that make a mod gameplay: it marks the saves it plays in.</summary>
    public static readonly IReadOnlySet<string> GameplayKinds = new HashSet<string>(StringComparer.Ordinal) { "cards", "records", "rules", "world" };

    /// <summary>The kinds only seen or heard (mod spec §3.1): a mod of these alone is cosmetic.</summary>
    public static readonly IReadOnlySet<string> CosmeticKinds = new HashSet<string>(StringComparer.Ordinal) { "pictures", "sound", "fonts", "text", "interface" };

    /// <summary>Every kind of content mod spec §4 names.</summary>
    public static readonly IReadOnlyList<string> AllKinds = ["pictures", "sound", "fonts", "text", "interface", "cards", "records", "rules", "world"];

    /// <summary>The kinds this program does not read yet (mod spec §4 [reserved]): a mod that holds or declares one is not played.</summary>
    public static readonly IReadOnlySet<string> NotReadYet = new HashSet<string>(StringComparer.Ordinal) { "rules", "world" };

    /// <summary>The keys a spec-1 mod.json may have besides the cards' own (others are reported as a warning, never read).</summary>
    private static readonly HashSet<string> KnownKeys = new(StringComparer.Ordinal)
    {
        "spec", "id", "name", "version", "description", "authors", "licence", "homepage", "engine", "kinds", "requires", "loadAfter",
        "conflicts", "languages", "cards", "state", "quests", "encounters", "attachments",
    };

    /// <summary>An id: lowercase letters, digits and <c>-</c>, 3 to 40 characters (mod spec §3.1).</summary>
    private static readonly Regex IdForm = new("^[a-z0-9-]{3,40}$", RegexOptions.CultureInvariant);

    /// <summary>Whether a text can be a mod's id (and so its folder's name): 3 to 40 lowercase letters, digits or <c>-</c>.</summary>
    public static bool IsValidId(string id) => IdForm.IsMatch(id);

    /// <summary>0 for an older mod.json without <c>spec</c>, else the spec it is written for.</summary>
    public int Spec { get; init; }

    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    /// <summary>The version as written.</summary>
    public string Version { get; init; } = "";

    /// <summary>The version read as a semantic version (null: a spec-0 version that is not one, such as "beta").</summary>
    public SemanticVersion? SemanticVersion { get; init; }

    public string Description { get; init; } = "";

    public IReadOnlyList<string> Authors { get; init; } = [];

    public string Licence { get; init; } = "";

    public string Homepage { get; init; } = "";

    /// <summary>The program versions the mod runs on (<c>*</c> for a spec-0 mod).</summary>
    public VersionRange Engine { get; init; } = VersionRange.Any;

    /// <summary>The kinds the mod.json declares (null for a spec-0 mod: its kinds are what it holds, <see cref="ModFolder.Kinds"/>).</summary>
    public IReadOnlyList<string>? DeclaredKinds { get; init; }

    /// <summary>The mods that must be played too, and before it, with the versions accepted.</summary>
    public IReadOnlyDictionary<string, VersionRange> Requires { get; init; } = new Dictionary<string, VersionRange>();

    /// <summary>The mods it is played after when they are played too (no requirement).</summary>
    public IReadOnlyList<string> LoadAfter { get; init; } = [];

    /// <summary>The mods it is never played with, at the versions given.</summary>
    public IReadOnlyDictionary<string, VersionRange> Conflicts { get; init; } = new Dictionary<string, VersionRange>();

    /// <summary>The languages its own text exists in; the first is its source language.</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>Whether the mod lays over <paramref name="other"/> by its own word: it names it in <c>loadAfter</c> or <c>requires</c> (D4).</summary>
    public bool Declares(string other) => LoadAfter.Contains(other, StringComparer.Ordinal) || Requires.ContainsKey(other);

    /// <summary>
    /// Reads the mod's own fields from its mod.json (<paramref name="root"/>, an object). <paramref name="folderId"/> is the folder's
    /// name. What makes the mod unplayable goes to <paramref name="problems"/>, what only a mod's author needs to know to
    /// <paramref name="warnings"/>; each line starts with the mod's id.
    /// </summary>
    public static ModInfo Read(JsonElement root, string folderId, List<string> problems, List<string> warnings)
    {
        var spec = 0;
        if (root.TryGetProperty("spec", out var specValue))
        {
            if (specValue.ValueKind != JsonValueKind.Number || !specValue.TryGetInt32(out spec) || spec < 1)
            {
                problems.Add($"{folderId}: \"spec\" must be the spec's major version, 1");
                spec = 1;
            }
            else if (spec > LatestSpec)
            {
                problems.Add($"{folderId}: the mod is written for spec {spec}; this program reads spec {LatestSpec} (a newer program plays it)");
            }
        }
        if (spec == 0)
        {
            // an older mod.json (mod spec §3.2): only name, version and description are its own; the check suggests the upgrade
            var oldVersion = String(root, "version") ?? "";
            warnings.Add($"{folderId}: an older mod.json (no \"spec\"): it plays as before; add \"spec\": 1, \"id\", \"engine\" and \"kinds\" (docs/MODS.md, \"mod.json\")");
            return new ModInfo
            {
                Id = folderId,
                Name = String(root, "name") ?? folderId,
                Version = oldVersion,
                SemanticVersion = Content.SemanticVersion.Parse(oldVersion),
                Description = String(root, "description") ?? "",
            };
        }
        foreach (var property in root.EnumerateObject())
        {
            if (!KnownKeys.Contains(property.Name))
            {
                warnings.Add($"{folderId}: \"{property.Name}\" is not a key of mod.json: it is not read");
            }
        }
        var id = String(root, "id");
        if (id is null)
        {
            problems.Add($"{folderId}: \"id\" is missing: the mod's id, the name of its folder (\"{folderId}\")");
            id = folderId;
        }
        else if (!IdForm.IsMatch(id))
        {
            problems.Add($"{folderId}: the id \"{id}\" must be 3 to 40 lowercase letters, digits or '-'");
        }
        else if (!string.Equals(id, folderId, StringComparison.Ordinal))
        {
            // D3: the folder's name is the id, so two mods can never share one and the folder says what it holds
            problems.Add($"{folderId}: the id \"{id}\" is not the folder's name; rename the folder to \"{id}\" or the id to \"{folderId}\"");
        }
        var name = String(root, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            problems.Add($"{folderId}: \"name\" is missing: the mod's name as players see it");
        }
        var version = String(root, "version") ?? "";
        var semantic = Content.SemanticVersion.Parse(version);
        // spec 1 writes all three numbers (an older mod.json's "1.3" still reads as 1.3.0)
        if (semantic is null || version.Split('+')[0].Split('-')[0].Split('.').Length != 3)
        {
            problems.Add($"{folderId}: \"version\" must be a version such as \"1.0.0\" (semantic versioning), not \"{version}\"");
        }
        var engine = VersionRange.Any;
        if (String(root, "engine") is not { } engineText)
        {
            problems.Add($"{folderId}: \"engine\" is missing: the program versions the mod runs on, such as \">=1.3.0 <2.0.0\"");
        }
        else if (VersionRange.Parse(engineText) is { } range)
        {
            engine = range;
        }
        else
        {
            problems.Add($"{folderId}: \"engine\" \"{engineText}\" is not a range of versions (such as \">=1.3.0 <2.0.0\", or \"*\")");
        }
        var kinds = Strings(root, "kinds", folderId, problems);
        if (!root.TryGetProperty("kinds", out _))
        {
            problems.Add($"{folderId}: \"kinds\" is missing: the kinds of content the mod holds, such as [\"cards\", \"sound\"]");
        }
        foreach (var kind in kinds.Where(k => !AllKinds.Contains(k)))
        {
            problems.Add($"{folderId}: \"{kind}\" is not a kind of content (the kinds are {string.Join(", ", AllKinds)})");
        }
        foreach (var missing in new[] { "description", "authors", "licence" }.Where(k => !root.TryGetProperty(k, out _)))
        {
            warnings.Add($"{folderId}: \"{missing}\" is missing (players and sites show it)");
        }
        return new ModInfo
        {
            Spec = spec,
            Id = id,
            Name = name ?? id,
            Version = version,
            SemanticVersion = semantic,
            Description = String(root, "description") ?? "",
            Authors = Strings(root, "authors", folderId, problems),
            Licence = String(root, "licence") ?? "",
            Homepage = String(root, "homepage") ?? "",
            Engine = engine,
            DeclaredKinds = [.. kinds.Distinct(StringComparer.Ordinal)],
            Requires = Ranges(root, "requires", folderId, problems),
            LoadAfter = Strings(root, "loadAfter", folderId, problems),
            Conflicts = Ranges(root, "conflicts", folderId, problems),
            Languages = Strings(root, "languages", folderId, problems),
        };
    }

    private static string? String(JsonElement root, string key) =>
        root.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static List<string> Strings(JsonElement root, string key, string id, List<string> problems)
    {
        if (!root.TryGetProperty(key, out var value))
        {
            return [];
        }
        if (value.ValueKind != JsonValueKind.Array || value.EnumerateArray().Any(e => e.ValueKind != JsonValueKind.String))
        {
            problems.Add($"{id}: \"{key}\" must be a list of texts");
            return [];
        }
        return [.. value.EnumerateArray().Select(e => e.GetString()!)];
    }

    private static Dictionary<string, VersionRange> Ranges(JsonElement root, string key, string id, List<string> problems)
    {
        var ranges = new Dictionary<string, VersionRange>(StringComparer.Ordinal);
        if (!root.TryGetProperty(key, out var value))
        {
            return ranges;
        }
        if (value.ValueKind != JsonValueKind.Object)
        {
            problems.Add($"{id}: \"{key}\" must be an object of mod ids and versions, such as {{ \"other-mod\": \">=2.0.0\" }}");
            return ranges;
        }
        foreach (var entry in value.EnumerateObject())
        {
            if (entry.Value.ValueKind == JsonValueKind.String && VersionRange.Parse(entry.Value.GetString()) is { } range)
            {
                ranges[entry.Name] = range;
            }
            else
            {
                problems.Add($"{id}: \"{key}\": \"{entry.Name}\" needs a range of versions (such as \">=2.0.0\", or \"*\")");
            }
        }
        return ranges;
    }
}
