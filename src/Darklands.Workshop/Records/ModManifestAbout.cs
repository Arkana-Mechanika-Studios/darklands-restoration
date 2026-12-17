using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Darklands.Content;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// What a mod says about itself in its mod.json (mod spec §3.1): its name, version, description, authors and licence, as the
/// Records page's "About this mod" form reads and writes them. Writing changes only those five values in the file's own text: the
/// other keys, the comments and the layout stay as the modder wrote them (as <see cref="ModManifestKinds"/> does for "kinds"). The
/// values are written with readable characters: <c>&gt;</c>, <c>&lt;</c>, <c>&amp;</c>, accents and the like as themselves, never
/// as <c>></c>.
/// </summary>
// Not in the original: the Workshop's Records page (rough spot 3 of the 1.3 dry run: a new mod's mod.json was half placeholders
//   that no page edited).
internal static class ModManifestAbout
{
    /// <summary>The description a new mod starts with, until its maker writes one (Check and Pack say so while it stays).</summary>
    public const string PlaceholderDescription = "What the mod changes, in a sentence.";

    /// <summary>
    /// The options every mod.json the Workshop writes uses: indented, and with readable characters (the relaxed escaping writes
    /// <c>&gt;=1.3.0 &lt;2.0.0</c> as it is typed, where the default escaping wrote <c>>=1.3.0 <2.0.0</c>). JSON stays valid:
    /// quotes, backslashes and control characters are still escaped.
    /// </summary>
    public static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A mod's own words about itself, as its mod.json holds them.</summary>
    /// <param name="Name">The name players see.</param>
    /// <param name="Version">The version, three numbers (1.0.0).</param>
    /// <param name="Description">What the mod changes, in a sentence or two.</param>
    /// <param name="Authors">Who made it, one entry each.</param>
    /// <param name="Licence">The terms it is shared under (a licence's name, such as CC-BY-4.0), or empty.</param>
    public sealed record About(string Name, string Version, string Description, IReadOnlyList<string> Authors, string Licence);

    /// <summary>Reads what the mod's mod.json says about the mod (the id stands for a missing name).</summary>
    public static About Read(string folder)
    {
        var info = ModFolder.From(ModFolders.Read(folder)).Info;
        return new About(info.Name, info.Version, info.Description, info.Authors, info.Licence);
    }

    /// <summary>
    /// Why the values cannot be written, in words, or null: a name is needed, and a version of three numbers (the game's check
    /// asks the same of a spec-1 mod.json).
    /// </summary>
    public static string? Problem(About about)
    {
        if (string.IsNullOrWhiteSpace(about.Name))
        {
            return "The mod needs a name: the one players see in the launcher's Mods tab.";
        }
        var version = about.Version.Trim();
        if (SemanticVersion.Parse(version) is null || version.Split('+')[0].Split('-')[0].Split('.').Length != 3)
        {
            return $"The version must be three numbers, such as 1.0.0 or 1.2.3 (not \"{version}\").";
        }
        return null;
    }

    /// <summary>
    /// Writes the five values into the mod's mod.json, each in place of the one there (a missing one is added after the id), and
    /// nothing else. Returns why it was refused (<see cref="Problem"/>, or a mod.json that is not an object), or null.
    /// </summary>
    public static string? Write(string folder, About about)
    {
        if (Problem(about) is { } problem)
        {
            return problem;
        }
        var path = Path.Combine(folder, ModFolders.ManifestName);
        var bytes = File.ReadAllBytes(path);
        var bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        var text = Encoding.UTF8.GetString(bytes, bom, bytes.Length - bom);
        var values = new (string Key, string Json)[]
        {
            ("name", JsonSerializer.Serialize(about.Name.Trim(), Written)),
            ("version", JsonSerializer.Serialize(about.Version.Trim(), Written)),
            ("description", JsonSerializer.Serialize(about.Description.Trim(), Written)),
            ("authors", "[" + string.Join(", ", Clean(about.Authors).Select(a => JsonSerializer.Serialize(a, Written))) + "]"),
            ("licence", JsonSerializer.Serialize(about.Licence.Trim(), Written)),
        };
        if (Splice(text, values) is not { } written)
        {
            return "mod.json could not be read as an object: open it in a text editor to mend it first.";
        }
        File.WriteAllText(path, written, new UTF8Encoding(encoderShouldEmitUTF8Identifier: bom > 0));
        return null;
    }

    /// <summary>The authors as typed in one box, separated by commas ("Anna, Ben Ott"): each trimmed, the empty ones left out.</summary>
    public static IReadOnlyList<string> SplitAuthors(string typed) => Clean(typed.Split(','));

    // the authors trimmed, the empty ones left out
    private static List<string> Clean(IEnumerable<string> authors) => [.. authors.Select(a => a.Trim()).Where(a => a.Length > 0)];

    /// <summary>
    /// The mod.json text with the top-level <paramref name="values"/> put in place of the ones it has, a missing key added after
    /// "id" (or first in the object); null when the text is not a JSON object. Comments and trailing commas are allowed, as the
    /// game reads them.
    /// </summary>
    internal static string? Splice(string text, IReadOnlyList<(string Key, string Json)> values)
    {
        // where each top-level value starts and ends in the text (the reader counts UTF-8 bytes: the text is spliced as bytes)
        var utf8 = Encoding.UTF8.GetBytes(text);
        var spans = new Dictionary<string, (int Start, int End)>(StringComparer.Ordinal);
        var objectStart = -1;
        try
        {
            var reader = new Utf8JsonReader(utf8, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.StartObject && reader.CurrentDepth == 0)
                {
                    objectStart = (int)reader.TokenStartIndex;
                }
                else if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth == 1)
                {
                    var key = reader.GetString()!;
                    reader.Read();
                    var start = (int)reader.TokenStartIndex;
                    // an array or an object: skipped to its closing bracket, which BytesConsumed is then past
                    reader.Skip();
                    spans.TryAdd(key, (start, (int)reader.BytesConsumed));
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }
        if (objectStart < 0)
        {
            return null;
        }
        // the changes from the end of the file back, so each splice leaves the places of the earlier ones as they were
        var edits = new List<(int At, int Length, string Text)>();
        var missing = new List<string>();
        foreach (var (key, json) in values)
        {
            if (spans.TryGetValue(key, out var span))
            {
                edits.Add((span.Start, span.End - span.Start, json));
            }
            else
            {
                missing.Add(JsonSerializer.Serialize(key) + ": " + json);
            }
        }
        if (missing.Count > 0)
        {
            // after the id's value ("id": "my-mod", "name": …), or, with no id, first in the object ({ "name": …, the rest)
            edits.Add(spans.TryGetValue("id", out var id)
                ? (id.End, 0, string.Concat(missing.Select(m => ",\n  " + m)))
                : (objectStart + 1, 0, "\n  " + string.Join(",\n  ", missing) + (spans.Count > 0 ? "," : "\n")));
        }
        var result = new List<byte>(utf8);
        foreach (var (at, length, replacement) in edits.OrderByDescending(e => e.At))
        {
            result.RemoveRange(at, length);
            result.InsertRange(at, Encoding.UTF8.GetBytes(replacement));
        }
        return Encoding.UTF8.GetString([.. result]);
    }
}
