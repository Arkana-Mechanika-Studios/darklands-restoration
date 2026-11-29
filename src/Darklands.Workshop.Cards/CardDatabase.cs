namespace Darklands.Workshop.Cards;

/// <summary>What a card's node says at a glance (its colour in the graph).</summary>
public static class CardStatus
{
    /// <summary>Every block of its own texts is shown by some path.</summary>
    public const string AllShown = "all-shown";

    /// <summary>Some block of its own texts is never shown.</summary>
    public const string Unshown = "unshown";

    /// <summary>Every way in is behind a condition that can never be true.</summary>
    public const string Impossible = "impossible";

    /// <summary>Nothing traced leads in (it may be placed by a battle map the game builds from its data).</summary>
    public const string NoEntry = "no-entry";

    /// <summary>No way in in the original's play: only a Fixed or Restored rule leads here.</summary>
    public const string RestoredOnly = "restored-only";

    /// <summary>The words for a status.</summary>
    public static string Words(string status) => status switch
    {
        AllShown => "All shown",
        Unshown => "Has never-shown blocks",
        Impossible => "Impossible",
        NoEntry => "No known way in",
        RestoredOnly => "Restored only (no way in in Original)",
        _ => status,
    };
}

/// <summary>The themes the filters select (from the code's conditions, and the player's texts for the blocks).</summary>
public static class CardTheme
{
    public const string War = "war";
    public const string Fair = "fair";
    public const string Politics = "politics";

    public static readonly string[] All = [War, Fair, Politics];
}

/// <summary>A source position (repository-relative path, 1-based line).</summary>
public sealed record Spot(string File, int Line)
{
    public override string ToString() => Line > 0 ? $"{File}:{Line}" : File;
}

/// <summary>A condition on a text, an exit or a test, with its verdict.</summary>
public sealed record Condition(string Text, string Verdict, string Why);

/// <summary>A card: one row of the cards table.</summary>
public sealed record CardRow
{
    public int Number { get; init; }
    public string Name { get; init; } = "";
    public string Class { get; init; } = "";
    public string Summary { get; init; } = "";
    public Spot At { get; init; } = new("", 0);
    public string MsgName { get; init; } = "";

    /// <summary>loads / names-only / none (CardMap's TextSource).</summary>
    public string TextSource { get; init; } = "";
    public string Status { get; init; } = CardStatus.AllShown;
    public IReadOnlyList<string> Themes { get; init; } = [];
    public IReadOnlyList<string> Flags { get; init; } = [];

    /// <summary>The picture names the card shows (its card-table picture first).</summary>
    public IReadOnlyList<string> Pictures { get; init; } = [];

    /// <summary>Message files it loads (its own texts, upper case keys).</summary>
    public IReadOnlyList<string> Files { get; init; } = [];
    public IReadOnlyList<string> OtherEntries { get; init; } = [];

    /// <summary>Ways in only with a Fixed or Restored rule on.</summary>
    public IReadOnlyList<string> ModeEntries { get; init; } = [];

    /// <summary>"0x73" with its MSG name, as the page names a card.</summary>
    public string Label => MsgName.Length > 0 ? $"0x{Number:X2} {MsgName}" : $"0x{Number:X2}";
}

/// <summary>A text block a card can show (one row of the texts table).</summary>
public sealed record TextUse
{
    public int Card { get; init; }
    public int? Block { get; init; }
    public string Expression { get; init; } = "";
    public string File { get; init; } = "";
    public string Via { get; init; } = "";
    public int? MenuLine { get; init; }
    public Spot At { get; init; } = new("", 0);
    public string Verdict { get; init; } = "";
    public IReadOnlyList<Condition> Conditions { get; init; } = [];
}

/// <summary>An exit of a card (one row of the exits table).</summary>
public sealed record ExitRow
{
    public int From { get; init; }
    public int? To { get; init; }
    public string Special { get; init; } = "";
    public string Expression { get; init; } = "";
    public int? MenuLine { get; init; }
    public Spot At { get; init; } = new("", 0);
    public string Verdict { get; init; } = "";
    public IReadOnlyList<Condition> Conditions { get; init; } = [];
}

/// <summary>A block of a message file of the player's game.</summary>
public sealed record BlockRow
{
    public string File { get; init; } = "";
    public int Index { get; init; }
    public string Opening { get; init; } = "";
    public IReadOnlyList<string> Options { get; init; } = [];
    public string Text { get; init; } = "";
    public string Status { get; init; } = "";
    public IReadOnlyList<string> Refs { get; init; } = [];
    public IReadOnlyList<int> MenuTwins { get; init; } = [];
    public IReadOnlyList<string> Themes { get; init; } = [];
}

/// <summary>A read, test or write of a world-state item by a card.</summary>
public sealed record AccessRow
{
    public int Card { get; init; }
    public string Key { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Expression { get; init; } = "";
    public string Detail { get; init; } = "";
    public int? MenuLine { get; init; }
    public Spot At { get; init; } = new("", 0);
    public string Verdict { get; init; } = "";
    public string Why { get; init; } = "";
}

/// <summary>A world-state item.</summary>
public sealed record StateRow
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Category { get; init; } = "";
    public string Verdict { get; init; } = "";
    public IReadOnlyList<string> Values { get; init; } = [];
    public IReadOnlyList<string> Bits { get; init; } = [];
    public string Data { get; init; } = "";
}

/// <summary>Who writes, reads or tests a world-state item (writer / reader).</summary>
public sealed record StateSiteRow
{
    public string Key { get; init; } = "";

    /// <summary>writer or reader.</summary>
    public string Role { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Where { get; init; } = "";
    public int? Card { get; init; }
    public string Detail { get; init; } = "";
    public Spot At { get; init; } = new("", 0);
    public bool Live { get; init; } = true;
    public string Verdict { get; init; } = "";
}

/// <summary>A note of a card script (dormant, C, bug, divergence).</summary>
public sealed record NoteRow(int Card, string Kind, string Text, Spot At, string Annotates);

/// <summary>
/// The card database: every table the Cards page reads. Built on demand from the player's folder and the card map's engine
/// (<see cref="CardDatabaseBuilder"/>), kept in the Workshop's own folder (<see cref="CardDatabaseStore"/>).
/// </summary>
public sealed class CardDatabase
{
    public IReadOnlyDictionary<string, string> Meta { get; init; } = new Dictionary<string, string>();
    public IReadOnlyList<CardRow> Cards { get; init; } = [];
    public IReadOnlyList<TextUse> Texts { get; init; } = [];
    public IReadOnlyList<ExitRow> Exits { get; init; } = [];
    public IReadOnlyList<BlockRow> Blocks { get; init; } = [];
    public IReadOnlyList<AccessRow> Access { get; init; } = [];
    public IReadOnlyList<StateRow> States { get; init; } = [];
    public IReadOnlyList<StateSiteRow> Sites { get; init; } = [];
    public IReadOnlyList<NoteRow> Notes { get; init; } = [];

    private Dictionary<int, CardRow>? _byNumber;
    private ILookup<string, BlockRow>? _blocksByFile;

    public CardRow? Card(int number) => (_byNumber ??= Cards.ToDictionary(c => c.Number)).GetValueOrDefault(number);

    /// <summary>The blocks of a message file (by its key, upper case, no ".MSG").</summary>
    public IEnumerable<BlockRow> BlocksOf(string file) => (_blocksByFile ??= Blocks.ToLookup(b => b.File, StringComparer.OrdinalIgnoreCase))[file];

    public BlockRow? Block(string file, int index) => BlocksOf(file).FirstOrDefault(b => b.Index == index);

    /// <summary>The cards whose exits lead to <paramref name="number"/> (any verdict), each once.</summary>
    public IEnumerable<int> Into(int number) => Exits.Where(e => e.To == number && e.From != number).Select(e => e.From).Distinct().Order();

    /// <summary>The cards <paramref name="number"/> leads to, each once.</summary>
    public IEnumerable<int> OutOf(int number) => Exits.Where(e => e.From == number && e.To is int t && t != number).Select(e => e.To!.Value).Distinct().Order();

    /// <summary>The message file the card's texts come from: its own MSG file (a card that only names it still means that file).</summary>
    public string OwnFile(CardRow card) => card.Files.FirstOrDefault() ?? (card.MsgName.Length > 0 ? Key(card.MsgName) : "");

    /// <summary>A card's MSG name as a file key ("$CityE00" → "$CITYE00").</summary>
    public static string Key(string name) => Darklands.CardMap.GameFolder.FileKey(name);

    /// <summary>The file a text is read from when the card never loaded its own (the previous card's).</summary>
    public const string PreviousFile = Darklands.CardMap.CardScanner.PreviousFile;

    /// <summary>The place flags' key.</summary>
    public const string PlaceFlags = Darklands.CardMap.StateCatalog.PlaceFlags;
}
