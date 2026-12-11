using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>What the running game tells the save folder about its mods (null on a <see cref="SaveFolder"/>: none, Classic).</summary>
public sealed class SaveMods
{
    /// <summary>The mods loaded now, with a card registered.</summary>
    public IReadOnlyList<ModMark> Active { get; init; } = [];

    /// <summary>
    /// The game's card (0..365) the original save format names for a mod's new card, null when no mod has that number.
    /// Called only for numbers above <see cref="OriginalSaves.LastOriginalCard"/>.
    /// </summary>
    public Func<int, int?> SavedCardOf { get; init; } = _ => null;

    /// <summary>True when a card of that number can run now (a mod's new card read back from a companion file).</summary>
    public Func<int, bool> HasCard { get; init; } = number => number <= OriginalSaves.LastOriginalCard;

    /// <summary>The kinds of record each loaded mod changes ("item", "city"), by mod id: the companion file records them.</summary>
    public IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)> Records { get; init; } = [];
}

/// <summary>What a saved game's companion file changed while it loaded, and what it could not do.</summary>
/// <param name="MissingMods">Mods the game was saved with that are not loaded now: it goes on without them, at the game's cards the save names.</param>
/// <param name="Problem">Why the companion file was not used (unreadable, or it belongs to an earlier save of that name), else null.</param>
public sealed record ModdedLoad(IReadOnlyList<ModMark> MissingMods, string? Problem)
{
    public static readonly ModdedLoad None = new([], null);
}

/// <summary>
/// The companion file of a saved game with mods (SAVES\DKSAVEn.MODS.JSON beside DKSAVEn.SAV): which mods the game was saved
/// with and played with, the card numbers above 365 the .SAV could not hold, and the kinds of record each mod changes (what was
/// different in the game when it was saved; the records themselves are the mod's, read again when the game is loaded with it). The .SAV itself stays in the original format and
/// names only the game's cards, so the original game (and the restoration without the mod) loads it. A game without mods writes
/// none: its rules are in the .SAV (<see cref="RulesRecord"/>).
/// </summary>
/// <remarks>
/// New code (no original). The file carries the SHA-256 of its .SAV: when the .SAV was replaced since (the original game
/// deleted it and saved again under that name), the companion file is ignored. A build before 1.2 wrote a <c>rules</c> object here
/// for a while; no release shipped it, so it is neither written nor read (a file that has one loads as if it had not).
/// </remarks>
public static class ModdedSaves
{
    /// <summary>The companion file's ending, after the save's name less ".SAV".</summary>
    public const string Ending = ".MODS.JSON";

    public const int Format = 1;

    /// <summary>The mods each game being played has been played with (kept beside the game, not in its state: the state is the original's).</summary>
    private static readonly ConditionalWeakTable<GameState, List<ModMark>> Used = new();

    /// <summary>
    /// The mods this game has been played with: empty for a game of the game's own cards only (Classic). Not in the original
    /// save format: the companion file keeps it, so a game stays marked modded after the mod is gone.
    /// </summary>
    public static IReadOnlyList<ModMark> ModsUsed(GameState state) => Used.TryGetValue(state, out var marks) ? marks : [];

    /// <summary>Marks a game as played with these mods (each mod and version once).</summary>
    public static void MarkUsed(GameState state, IEnumerable<ModMark> marks)
    {
        foreach (var mark in marks)
        {
            var used = Used.GetValue(state, _ => []);
            if (!used.Any(m => m.Id == mark.Id && m.Version == mark.Version))
            {
                used.Add(mark);
            }
        }
    }

    private static readonly JsonSerializerOptions IndentedJson = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The companion file's name for a saved game's name ("DKSAVE3.SAV" gives "DKSAVE3.MODS.JSON").</summary>
    public static string CompanionOf(string savName)
    {
        var stem = savName.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) ? savName[..^4] : savName;
        return (stem + Ending).ToUpperInvariant();
    }

    /// <summary>The four card numbers of a game as its header holds them: the card, the two remembered ones and the previous one.</summary>
    public static int[] CardsOf(GameState state) => [state.CurrentCard, state.SavedCard, state.SavedCard2, state.PreviousCard];

    private static readonly string[] CardKeys = ["current", "saved", "saved2", "previous"];

    /// <summary>The companion file's text for a game just saved as <paramref name="sav"/> under <paramref name="savName"/>.</summary>
    /// <param name="cards">The game's real card numbers (<see cref="CardsOf"/>), those above 365 included.</param>
    /// <param name="active">The mods loaded now.</param>
    /// <param name="records">The kinds of record each loaded mod changes (a mod that changes none is not listed).</param>
    public static string Write(GameState state, byte[] sav, string savName, int[] cards, IReadOnlyList<ModMark> active,
        IReadOnlyList<(string Mod, IReadOnlyList<string> Kinds)>? records = null)
    {
        var header = SaveFile.Parse(sav).Header;
        var saved = new JsonObject();
        var real = new JsonObject();
        for (var i = 0; i < CardKeys.Length; i++)
        {
            real[CardKeys[i]] = cards[i];
            saved[CardKeys[i]] = (int)RecordBytes.Word(header, OriginalSaves.CardFieldOffsets[i]);
        }
        static JsonArray MarksToJson(IEnumerable<ModMark> marks) =>
            new(marks.Select(m => (JsonNode)new JsonObject { ["id"] = m.Id, ["name"] = m.Name, ["version"] = m.Version }).ToArray());
        var file = new JsonObject
        {
            ["format"] = Format,
            ["modded"] = active.Count > 0 || ModsUsed(state).Count > 0,
            ["note"] = "Written by the Darklands Restoration beside a game saved with mods. The .SAV is in the original format and names only the game's own cards (savedAs); this file keeps the mods' card numbers (cards).",
            ["save"] = savName.ToUpperInvariant(),
            ["sha256"] = Convert.ToHexString(SHA256.HashData(sav)),
            ["mods"] = MarksToJson(active),
            ["playedWith"] = MarksToJson(ModsUsed(state)),
            ["cards"] = real,
            ["savedAs"] = saved,
        };
        // the kinds of record the mods change, by mod (only when one does: a card mod's companion file stays as before)
        if (records is { Count: > 0 })
        {
            var changed = new JsonObject();
            foreach (var (mod, kinds) in records)
            {
                changed[mod] = new JsonArray(kinds.Select(k => (JsonNode)JsonValue.Create(k)!).ToArray());
            }
            file["records"] = changed;
        }
        return file.ToJsonString(IndentedJson);
    }

    /// <summary>
    /// Applies a companion file to a game just read from <paramref name="sav"/>: the game is marked with the mods it was played
    /// with, and the mods' card numbers come back where a loaded mod has the card. Never throws for a bad file.
    /// </summary>
    public static ModdedLoad Apply(string json, byte[] sav, GameState state, SaveMods? mods)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException e)
        {
            return new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game");
        }
        if (root is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number)
        {
            return new ModdedLoad([], "the companion file is not one this program writes; the game loads as a plain saved game");
        }
        try
        {
            if ((int)file["format"]! > Format)
            {
                return new ModdedLoad([], "the companion file was written by a newer version; the game loads as a plain saved game");
            }
            if (!string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase))
            {
                return new ModdedLoad([], "the companion file belongs to an earlier game saved under this name; it is ignored");
            }
            var savedWith = MarksFromJson(file["mods"]);
            MarkUsed(state, MarksFromJson(file["playedWith"]).Concat(savedWith));
            var active = mods?.Active ?? [];
            var missing = savedWith.Where(m => active.All(a => a.Id != m.Id)).ToList();
            if (file["cards"] is JsonObject cards)
            {
                var hasCard = mods?.HasCard ?? (n => n <= OriginalSaves.LastOriginalCard);
                int? RealCardAt(string key) => cards[key]?.GetValueKind() == JsonValueKind.Number ? (int)cards[key]! : null;
                // only a mod's new card (above 365) comes back from the file, and only when it can run now
                if (RealCardAt("current") is { } current && current > OriginalSaves.LastOriginalCard && hasCard(current))
                {
                    state.CurrentCard = current;
                }
                if (RealCardAt("saved") is { } saved && saved > OriginalSaves.LastOriginalCard && hasCard(saved))
                {
                    state.SavedCard = saved;
                }
                if (RealCardAt("saved2") is { } saved2 && saved2 > OriginalSaves.LastOriginalCard && hasCard(saved2))
                {
                    state.SavedCard2 = saved2;
                }
                if (RealCardAt("previous") is { } previous && previous > OriginalSaves.LastOriginalCard && hasCard(previous))
                {
                    state.PreviousCard = previous;
                }
            }
            return new ModdedLoad(missing, null);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or JsonException or OverflowException)
        {
            return new ModdedLoad([], $"the companion file cannot be read ({e.Message}); the game loads as a plain saved game");
        }
    }

    /// <summary>
    /// In a game played with mods that change items' type or weight (<paramref name="changed"/>: those items), the copies of the type
    /// and weight its members' pack stacks hold are refreshed from the items as the game knows them now (<see cref="GameState.Data"/>,
    /// the data layer with the mods), so the item behaves as the mod says (design note, question 5). Other items' copies, and every
    /// copy in a game without such a mod, stay as the .SAV holds them. Returns the number of stacks refreshed.
    /// </summary>
    // New code (no original): the divergence is registered where the game calls it, DarklandsGame.LoadSavedGame.
    public static int RefreshItemCopies(GameState state, IReadOnlySet<int> changed)
    {
        var refreshed = 0;
        if (changed.Count == 0)
        {
            return 0;
        }
        foreach (var member in state.Party.Slots)
        {
            var pack = member.Pack;
            for (var i = 0; i < pack.Count; i++)
            {
                var stack = pack[i];
                if (changed.Contains(stack.Code) && state.Item(stack.Code) is { } item && (stack.Type != item.Type || stack.Weight != item.Weight))
                {
                    pack[i] = stack with { Type = item.Type, Weight = item.Weight };
                    refreshed++;
                }
            }
        }
        return refreshed;
    }

    /// <summary>
    /// Whether <paramref name="json"/> is a companion file this program would use for <paramref name="sav"/>: readable, of a format it
    /// knows, carrying that very .SAV's SHA-256, and naming a mod. What the load screen marks (in the presets that draw clean). Never throws.
    /// </summary>
    public static bool IsCompanionOf(string json, byte[] sav)
    {
        try
        {
            if (JsonNode.Parse(json) is not JsonObject file || file["format"]?.GetValueKind() != JsonValueKind.Number || (int)file["format"]! > Format)
            {
                return false;
            }
            return string.Equals((string?)file["sha256"], Convert.ToHexString(SHA256.HashData(sav)), StringComparison.OrdinalIgnoreCase)
                && MarksFromJson(file["mods"]).Concat(MarksFromJson(file["playedWith"])).Any();
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException or JsonException or OverflowException)
        {
            return false;
        }
    }

    private static List<ModMark> MarksFromJson(JsonNode? list) =>
        list is JsonArray array
            ? array.OfType<JsonObject>()
                .Select(o => new ModMark((string?)o["id"] ?? "", (string?)o["name"] ?? (string?)o["id"] ?? "", (string?)o["version"] ?? ""))
                .Where(m => m.Id.Length > 0)
                .ToList()
            : [];
}
