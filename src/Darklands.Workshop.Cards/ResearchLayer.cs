using System.Text.Json;
using System.Text.RegularExpressions;

namespace Darklands.Workshop.Cards;

/// <summary>
/// The developer switch of the Cards page's research layer. Off unless asked for, by <c>--research</c> on the Workshop's command line
/// or <c>DARKLANDS_WORKSHOP_RESEARCH=1</c>; never on in a release build (DarklandsRelease=true compiles it out).
/// </summary>
public static class ResearchSwitch
{
    public const string Flag = "--research";
    public const string Variable = "DARKLANDS_WORKSHOP_RESEARCH";

    /// <summary>True when this build can have the research layer at all (not a release build).</summary>
#if DARKLANDS_RELEASE
    public const bool Available = false;
#else
    public const bool Available = true;
#endif

    /// <summary>Is the research layer on, for these arguments and this environment.</summary>
    public static bool IsOn(IReadOnlyList<string> args, Func<string, string?> environment) => IsOn(args, environment, Available);

    /// <summary>The switch, with <paramref name="available"/> standing for the build (a release build passes false).</summary>
    internal static bool IsOn(IReadOnlyList<string> args, Func<string, string?> environment, bool available)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(environment);
        if (!available)
        {
            return false;
        }
        return args.Contains(Flag, StringComparer.Ordinal) || environment(Variable)?.Trim() is "1" or "true" or "on";
    }
}

/// <summary>A row of docs/faithfulness/restoration.csv that names a card or a block.</summary>
public sealed record RegisterRow(string Id, string Title, string Status, string Kind, string Matched);

/// <summary>A line of a local research note that names a card or a block.</summary>
public sealed record LocalNote(string File, int Line, string Text);

/// <summary>A research finding about a card (a local data file, card-notes.json): the file its code was written for, and why.</summary>
public sealed record CardNote(int Card, string What, string? File = null);

/// <summary>A proven difference of an earlier release (483.04–.06): a text, a card or a link only it had.</summary>
public sealed record ReleaseMarker(string Releases, string What, string? File = null, IReadOnlyList<int>? Blocks = null, int? Card = null, string? Link = null);

/// <summary>
/// The Cards page's research layer (internal, behind <see cref="ResearchSwitch"/>): the restoration register's rows, the local notes
/// under code\local, the earlier releases' proven differences (a local data file, release-markers.json, never in shipped code), and
/// an optional second game folder whose texts are shown beside the player's. It only reads.
/// </summary>
public sealed class ResearchLayer
{
    /// <summary>The local data file of the earlier releases' proven differences.</summary>
    public const string MarkersFile = "release-markers.json";

    /// <summary>The local data file of research findings about cards.</summary>
    public const string CardNotesFile = "card-notes.json";

    private readonly List<string[]> _register = [];
    private readonly List<(string File, string[] Lines)> _notes = [];

    public IReadOnlyList<ReleaseMarker> Markers { get; private set; } = [];

    public IReadOnlyList<CardNote> CardNotes { get; private set; } = [];

    /// <summary>The research findings about a card.</summary>
    public IReadOnlyList<CardNote> NotesAbout(int card) => [.. CardNotes.Where(n => n.Card == card)];

    /// <summary>The second game folder's message files (null: none given).</summary>
    public IReadOnlyDictionary<string, Darklands.Content.Formats.Text.MsgCardDocument>? Compare { get; private set; }

    public string? CompareFolder { get; private set; }

    public string? LocalFolder { get; private set; }

    public List<string> Problems { get; } = [];

    /// <summary>
    /// Reads the layer's sources: the register from <paramref name="sourceRoot"/>, the notes and markers from <paramref name="localFolder"/>
    /// (code\local), the second game folder <paramref name="compareFolder"/>.
    /// </summary>
    public static ResearchLayer Load(string sourceRoot, string? localFolder, string? compareFolder)
    {
        var layer = new ResearchLayer { LocalFolder = localFolder };
        var csv = Path.Combine(sourceRoot, "docs", "faithfulness", "restoration.csv");
        if (File.Exists(csv))
        {
            var rows = Csv(File.ReadAllText(csv));
            layer._register.AddRange(rows.Skip(1));
        }
        if (localFolder is not null && Directory.Exists(localFolder))
        {
            foreach (var file in Directory.EnumerateFiles(localFolder, "*.md", SearchOption.TopDirectoryOnly)
                .Concat(Directory.EnumerateDirectories(localFolder).SelectMany(d => Directory.EnumerateFiles(d, "*.md", SearchOption.TopDirectoryOnly))))
            {
                try
                {
                    if (new FileInfo(file).Length < 2_000_000)
                    {
                        layer._notes.Add((Path.GetRelativePath(localFolder, file), File.ReadAllLines(file)));
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    layer.Problems.Add($"{file}: {e.Message}");
                }
            }
            var markers = Path.Combine(localFolder, "workshop-cards", MarkersFile);
            if (File.Exists(markers))
            {
                try
                {
                    layer.Markers = JsonSerializer.Deserialize<List<ReleaseMarker>>(File.ReadAllText(markers), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
                }
                catch (JsonException e)
                {
                    layer.Problems.Add($"{markers}: {e.Message}");
                }
            }
            else
            {
                layer.Problems.Add($"no {MarkersFile} in {Path.Combine(localFolder, "workshop-cards")}");
            }
            var notes = Path.Combine(localFolder, "workshop-cards", CardNotesFile);
            if (File.Exists(notes))
            {
                try
                {
                    layer.CardNotes = JsonSerializer.Deserialize<List<CardNote>>(File.ReadAllText(notes), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
                }
                catch (JsonException e)
                {
                    layer.Problems.Add($"{notes}: {e.Message}");
                }
            }
        }
        if (compareFolder is not null)
        {
            try
            {
                layer.Compare = Darklands.CardMap.GameFolder.LoadMessages(compareFolder);
                layer.CompareFolder = compareFolder;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                layer.Problems.Add($"{compareFolder}: {e.Message}");
            }
        }
        return layer;
    }

    /// <summary>The words that name <paramref name="card"/>: "0x73", "card 0x73", its MSG name.</summary>
    private static List<Regex> Names(CardRow card)
    {
        var names = new List<Regex> { new($@"\b(card|cards|R-?\w*)?\s*0x{card.Number:X2}\b", RegexOptions.IgnoreCase) };
        if (card.MsgName.Length > 0)
        {
            names.Add(new Regex(Regex.Escape(CardDatabase.Key(card.MsgName)) + @"\b", RegexOptions.IgnoreCase));
        }
        return names;
    }

    /// <summary>The register's rows that name the card (its number or its MSG name).</summary>
    public IReadOnlyList<RegisterRow> RegisterRows(CardRow card)
    {
        ArgumentNullException.ThrowIfNull(card);
        var names = Names(card);
        return [.. _register.Where(r => r.Length > 9).Select(r =>
        {
            var all = string.Join(" ", r);
            var m = names.Select(n => n.Match(all)).FirstOrDefault(m => m.Success);
            return m is null ? null : new RegisterRow(r[0], r[2], r[9], r[3], m.Value.Trim());
        }).Where(r => r is not null).Select(r => r!)];
    }

    /// <summary>The register's rows that name a block ("$Situa01 9", "$SITUA01 block 9").</summary>
    public IReadOnlyList<RegisterRow> RegisterRows(string file, int block)
    {
        var name = new Regex($@"{Regex.Escape(file)}\s*(block\s*)?(\d+[-–, ]+)*{block}\b", RegexOptions.IgnoreCase);
        return [.. _register.Where(r => r.Length > 9).Select(r => (r, m: name.Match(string.Join(" ", r))))
            .Where(x => x.m.Success).Select(x => new RegisterRow(x.r[0], x.r[2], x.r[9], x.r[3], x.m.Value))];
    }

    /// <summary>The local notes' lines that name the card (at most <paramref name="limit"/>).</summary>
    public IReadOnlyList<LocalNote> Notes(CardRow card, int limit = 40)
    {
        ArgumentNullException.ThrowIfNull(card);
        var names = Names(card);
        var result = new List<LocalNote>();
        foreach (var (file, lines) in _notes)
        {
            for (var i = 0; i < lines.Length && result.Count < limit; i++)
            {
                if (names.Any(n => n.IsMatch(lines[i])))
                {
                    var text = lines[i].Trim();
                    result.Add(new LocalNote(file, i + 1, text.Length > 400 ? text[..400] + "…" : text));
                }
            }
        }
        return result;
    }

    /// <summary>The markers of a card (its own, its links, its blocks).</summary>
    public IReadOnlyList<ReleaseMarker> MarkersOf(CardRow card, CardDatabase db)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(db);
        var files = card.Files.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. Markers.Where(m => m.Card == card.Number || m.File is { } f && files.Contains(CardDatabase.Key(f)))];
    }

    /// <summary>The markers of one block.</summary>
    public IReadOnlyList<ReleaseMarker> MarkersOf(string file, int block) =>
        [.. Markers.Where(m => m.File is { } f && string.Equals(CardDatabase.Key(f), file, StringComparison.OrdinalIgnoreCase) && (m.Blocks is null || m.Blocks.Contains(block)))];

    /// <summary>The second game folder's text of a block (null: no such folder, file or block).</summary>
    public string? CompareText(string file, int block) => CompareBlock(file, block)?.Text;

    /// <summary>The second game folder's block, as a row (its opening, its menu lines, its text); null: not there.</summary>
    public BlockRow? CompareBlock(string file, int block)
    {
        if (Compare is null || !Compare.TryGetValue(file, out var doc))
        {
            return null;
        }
        var cards = doc.Cards;
        if (block < 0 || block >= cards.Count)
        {
            return null;
        }
        var (opening, options, full) = Darklands.CardMap.TextJoin.Decode(cards[block].RawTextBytes);
        return new BlockRow { File = file, Index = block, Opening = opening, Options = options, Text = full };
    }

    // RFC 4180 rows (quoted fields with commas, doubled quotes and line breaks)
    internal static List<string[]> Csv(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new System.Text.StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(ch);
                }
            }
            else if (ch == '"')
            {
                quoted = true;
            }
            else if (ch == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (ch == '\n')
            {
                row.Add(field.ToString().TrimEnd('\r'));
                field.Clear();
                rows.Add([.. row]);
                row.Clear();
            }
            else
            {
                field.Append(ch);
            }
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add([.. row]);
        }
        return rows;
    }
}
