using Darklands.Content.Formats.Text;

namespace Darklands.CardMap;

/// <summary>
/// The card map's sources read once (src/ parsed and bound, the cards walked, the state writers found, the player's data
/// and texts loaded), to judge again under a hypothesis (<see cref="Scenario"/>) in seconds: the "what if" of the Workshop's
/// Cards page. A run changes the cards' verdicts in place, so a caller copies what it keeps before the next run. One run at a
/// time.
/// </summary>
public sealed class CardMapSession
{
    private readonly object _gate = new();

    private CardMapSession()
    {
    }

    internal SourceSet Sources { get; private init; } = null!;

    internal StateCatalog Catalog { get; private init; } = null!;

    internal CardScanner Scanner { get; private init; } = null!;

    internal List<CardEntry> Cards { get; private init; } = [];

    internal WorldJoin Join { get; private init; } = null!;

    internal GameData? Data { get; private init; }

    internal Dictionary<string, MsgCardDocument>? Messages { get; private init; }

    internal List<string> Warnings { get; } = [];

    public string Commit { get; private init; } = "";

    public string? GameFolder { get; private init; }

    /// <summary>The cities of the player's data (index, name), for a hypothesis about one of them.</summary>
    public IReadOnlyList<(int Index, string Name)> Cities => Data is null ? [] : [.. Data.Cities.Select(c => (c.City, c.Name))];

    /// <summary>The Fixed and Restored rules the code knows (OriginalBehaviour's switches), by name.</summary>
    public static IReadOnlyList<string> RuleSwitches { get; } = [.. typeof(Darklands.Core.OriginalBehaviour).GetProperties()
        .Where(p => p.PropertyType == typeof(bool) && (p.Name.StartsWith("Restore", StringComparison.Ordinal) || p.Name.StartsWith("Fix", StringComparison.Ordinal)))
        .Select(p => p.Name).Order(StringComparer.Ordinal)];

    /// <summary>Reads the sources at <paramref name="repositoryRoot"/> and the player's <paramref name="gameFolder"/> (null: the code joins only).</summary>
    public static CardMapSession Load(string repositoryRoot, string? gameFolder, string commit = "", TextWriter? log = null)
    {
        log?.WriteLine("reading src/ ...");
        var src = SourceSet.Load(repositoryRoot);
        var catalog = new StateCatalog(src);
        var scanner = new CardScanner(src, catalog);
        var cards = scanner.ScanAll();
        log?.WriteLine($"{cards.Count} cards, {src.BindingErrors} binding errors");
        var warnings = new List<string>();
        GameData? data = null;
        Dictionary<string, MsgCardDocument>? messages = null;
        if (gameFolder is not null && Directory.Exists(gameFolder))
        {
            try
            {
                data = Darklands.CardMap.GameFolder.LoadData(gameFolder);
                messages = Darklands.CardMap.GameFolder.LoadMessages(gameFolder);
            }
            catch (Exception e) when (e is IOException or InvalidDataException or FileNotFoundException or UnauthorizedAccessException)
            {
                warnings.Add($"the game folder could not be read ({e.Message}): data and text joins left out");
            }
        }
        else
        {
            warnings.Add("no game folder: the data and text joins are left out");
        }
        var join = new WorldJoin(src, catalog, scanner.CardTypes, data);
        log?.WriteLine($"{join.Writers.Count} state writers, flags {join.FlagNote}");
        var session = new CardMapSession
        {
            Sources = src,
            Catalog = catalog,
            Scanner = scanner,
            Cards = cards,
            Join = join,
            Data = data,
            Messages = messages,
            Commit = commit,
            GameFolder = gameFolder,
        };
        session.Warnings.AddRange(warnings);
        return session;
    }

    /// <summary>The map judged under <paramref name="scenario"/> (<see cref="Scenario.None"/>: the original's play).</summary>
    public CardMapDocument Run(Scenario scenario, TextWriter? log = null)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        lock (_gate)
        {
            return CardMapBuilder.Run(this, scenario, log);
        }
    }
}
