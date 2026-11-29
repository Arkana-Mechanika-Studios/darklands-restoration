namespace Darklands.CardMap;

/// <summary>Whether a text, an exit or a test can happen in play by the original's rules.</summary>
public static class Verdicts
{
    /// <summary>Nothing found that rules it out.</summary>
    public const string Possible = "possible";

    /// <summary>A condition on its path can never be true (the world-state join says so).</summary>
    public const string Impossible = "impossible";

    /// <summary>A dormant note of the script on its path says the original never takes it.</summary>
    public const string Dormant = "dormant";

    /// <summary>Only with a Fixed or Restored rule on (never in the original's play).</summary>
    public const string ModeOnly = "mode-only";

    /// <summary>The card that holds it has no known way in.</summary>
    public const string NoEntry = "no-entry";
}

/// <summary>What the map says of a message file's block.</summary>
public static class BlockStatus
{
    /// <summary>Some card shows it on a path nothing rules out.</summary>
    public const string Shown = "shown";

    /// <summary>Named by a card, but only behind a condition that can never be true (or a DORMANT path).</summary>
    public const string Impossible = "impossible";

    /// <summary>Named only on a path that needs a Fixed or Restored rule.</summary>
    public const string ModeOnly = "mode-only";

    /// <summary>Named only by a card with no known way in.</summary>
    public const string NoEntry = "no-entry";

    /// <summary>Not named by a constant, but a card that loads the file shows a block it computes at run time.</summary>
    public const string Maybe = "maybe";

    /// <summary>No card names it.</summary>
    public const string NeverNamed = "never-named";
}

/// <summary>The whole map: cards, message files and world state.</summary>
public sealed record CardMapDocument
{
    public string Generated { get; init; } = "";
    public string Commit { get; init; } = "";
    public string GameFolder { get; init; } = "";
    public int BindingErrors { get; init; }
    public List<CardEntry> Cards { get; init; } = [];
    public List<MsgFileEntry> Files { get; init; } = [];
    public List<StateEntry> States { get; init; } = [];
    public List<DeadMethod> UncalledMethods { get; init; } = [];
    public List<string> Warnings { get; init; } = [];

    /// <summary>The hypothesis the map was judged under, in words ("": the original's play).</summary>
    public string Scenario { get; init; } = "";
}

/// <summary>A source position (repository-relative path, 1-based line).</summary>
public sealed record SourceSpot(string File, int Line);

/// <summary>One condition on the way to a text, an exit or a state access, with what the joins say of it.</summary>
public sealed record GuardEntry
{
    public string Text { get; init; } = "";
    public string Verdict { get; init; } = Verdicts.Possible;
    public string Why { get; init; } = "";
}

/// <summary>A note of a card script (dormant, C, bug, divergence, coverage gap) and the code it stands above.</summary>
public sealed record NoteEntry
{
    public string Kind { get; init; } = "";
    public string Text { get; init; } = "";
    public SourceSpot At { get; init; } = new("", 0);
    public string Annotates { get; init; } = "";
}

/// <summary>A card: its file, what it loads and shows, where it goes and what world state it reads and writes.</summary>
public sealed record CardEntry
{
    public int Number { get; init; }
    public string Class { get; init; } = "";
    public string Summary { get; init; } = "";
    public SourceSpot At { get; init; } = new("", 0);

    /// <summary>The card table's MSG name ("" for a card without one).</summary>
    public string MsgName { get; init; } = "";

    /// <summary>How the card gets its texts: "loads" (it shows a card), "names-only" (it names one without loading it), "none".</summary>
    public string TextSource { get; init; } = "";

    public List<LoadEntry> Loads { get; init; } = [];
    public List<TextRef> Texts { get; init; } = [];
    public List<ExitRef> Exits { get; init; } = [];
    public List<AccessRef> Access { get; init; } = [];
    public List<NoteEntry> Notes { get; init; } = [];
    public List<int> Incoming { get; set; } = [];

    /// <summary>A way in other than another card's exit (arrival or encounter card in the location data, or a number the game's other code names).</summary>
    public List<string> OtherEntries { get; set; } = [];

    /// <summary>A way in only with a Fixed or Restored rule on (code that names the card behind such a rule's switch).</summary>
    public List<string> ModeEntries { get; set; } = [];

    public List<string> Flags { get; set; } = [];
}

/// <summary>A message file the card loads (or only names), with the conditions on the way.</summary>
public sealed record LoadEntry
{
    public string File { get; init; } = "";
    public string Kind { get; init; } = "";
    public SourceSpot At { get; init; } = new("", 0);
    public List<GuardEntry> Guards { get; init; } = [];
}

/// <summary>A text block a card can show.</summary>
public sealed record TextRef
{
    /// <summary>The block (null when the index is computed and could not be resolved).</summary>
    public int? Block { get; init; }

    public string Expression { get; init; } = "";

    /// <summary>The message file it is read from (a file name, or <see cref="CardScanner.PreviousFile"/>).</summary>
    public string File { get; init; } = "";

    /// <summary>text (Screen.Text), menu (an option menu's block), choose, option-lines.</summary>
    public string Via { get; init; } = "";

    public int? MenuLine { get; init; }
    public SourceSpot At { get; init; } = new("", 0);
    public List<GuardEntry> Guards { get; init; } = [];
    public string Verdict { get; set; } = Verdicts.Possible;
}

/// <summary>Where a card goes.</summary>
public sealed record ExitRef
{
    /// <summary>The card number, or null for a special target (see <see cref="Special"/>).</summary>
    public int? Target { get; init; }

    /// <summary>saved card, previous card, unresolved ... for a target that is not a constant.</summary>
    public string Special { get; init; } = "";

    public string Expression { get; init; } = "";
    public int? MenuLine { get; init; }
    public SourceSpot At { get; init; } = new("", 0);
    public List<GuardEntry> Guards { get; init; } = [];
    public string Verdict { get; set; } = Verdicts.Possible;
}

/// <summary>A read or a write of a world-state item.</summary>
public sealed record AccessRef
{
    public string Key { get; init; } = "";

    /// <summary>read, write or test (a read inside a condition).</summary>
    public string Kind { get; init; } = "";

    public string Expression { get; init; } = "";

    /// <summary>For a test: the whole condition; for a write: the operator and value.</summary>
    public string Detail { get; init; } = "";

    public int? MenuLine { get; init; }
    public SourceSpot At { get; init; } = new("", 0);
    public List<GuardEntry> Guards { get; init; } = [];

    /// <summary>For a test: can it be true (possible / impossible / always) by the state join.</summary>
    public string TestVerdict { get; set; } = "";

    public string Why { get; set; } = "";
}

/// <summary>A message file of the player's game and its blocks.</summary>
public sealed record MsgFileEntry
{
    public string Name { get; init; } = "";
    public List<int> Cards { get; init; } = [];
    public List<BlockEntry> Blocks { get; init; } = [];
    public string Status { get; set; } = "";
}

/// <summary>One block of a message file: its text, its option lines, and whether any card shows it.</summary>
public sealed record BlockEntry
{
    public int Index { get; init; }
    public string Opening { get; init; } = "";
    public List<string> Options { get; init; } = [];
    public string Text { get; init; } = "";
    public string Status { get; set; } = BlockStatus.NeverNamed;
    public List<string> Refs { get; set; } = [];

    /// <summary>Blocks of the same file with the same option lines and another opening (likely situation variants).</summary>
    public List<int> MenuTwins { get; set; } = [];
}

/// <summary>A world-state item: who writes it (and what), who reads and tests it, and whether the tests can be true.</summary>
public sealed record StateEntry
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Category { get; init; } = "";
    public List<StateSite> Writers { get; init; } = [];
    public List<StateSite> Readers { get; init; } = [];

    /// <summary>The values the item can hold (for the items the join follows value by value), as written.</summary>
    public List<string> Values { get; set; } = [];

    /// <summary>For a bit field (the place flags): who can set each bit.</summary>
    public List<string> Bits { get; set; } = [];

    /// <summary>What the player's data says (for example how many cities have a building).</summary>
    public string Data { get; set; } = "";

    public string Verdict { get; set; } = "";
}

/// <summary>A place in the code that reads, tests or writes a world-state item.</summary>
public sealed record StateSite
{
    public string Where { get; init; } = "";
    public int? Card { get; init; }
    public string Kind { get; init; } = "";
    public string Detail { get; init; } = "";
    public SourceSpot At { get; init; } = new("", 0);

    /// <summary>False when the code holding it is never called (an uncalled method or only uncalled callers).</summary>
    public bool Live { get; init; } = true;

    public string Verdict { get; init; } = "";
}

/// <summary>A method in src/ that nothing calls (or that only uncalled methods call).</summary>
public sealed record DeadMethod(string Name, SourceSpot At, List<string> Callers);
