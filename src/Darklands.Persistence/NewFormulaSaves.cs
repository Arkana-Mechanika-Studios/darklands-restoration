using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Events;

namespace Darklands.Persistence;

/// <summary>
/// What a saved game needs to know of a played mod's new potion (release 1.3 step R5c): its id, its first formula's number now (grade g
/// is <paramref name="FirstFormula"/> + g) and its base, the game potion that stands in for it.
/// </summary>
/// <param name="Id">Its id, <c>&lt;mod&gt;:&lt;name&gt;</c>.</param>
/// <param name="FirstFormula">The number of its grade 1 formula in this game (66 and up, three to a potion in load order).</param>
/// <param name="Base">The game potion it is on (item 95 to 116).</param>
public sealed record SavedNewPotion(string Id, int FirstFormula, int Base)
{
    /// <summary>The game formula of its base of grade <paramref name="grade"/> (0 to 2): potion 95 + f / 3 at grade f % 3.</summary>
    public int BaseFormula(int grade) => (Base - Core.Items.Potions.FirstPotion) * Grades + grade;

    /// <summary>Its grade (0 to 2) for formula <paramref name="formula"/>, or null when the formula is not one of its own.</summary>
    public int? GradeOf(int formula) => formula >= FirstFormula && formula < FirstFormula + Grades ? formula - FirstFormula : null;

    /// <summary>A potion's grades: three, as the game's.</summary>
    public const int Grades = 3;
}

/// <summary>A new potion's formula a character knows, as the companion file lists it (<c>formulae</c>): the record, the potion's id, the grade (1 to 3).</summary>
public sealed record KnownNewFormula(int Record, string Potion, int Grade);

/// <summary>A brew of a new potion under way, as the companion file lists it (<c>brews</c>): the event's place in the .SAV's list, the potion's id, the grade (1 to 3).</summary>
public sealed record BrewOfNewPotion(int Event, string Potion, int Grade);

/// <summary>
/// The played mods' new formulae in a saved game (release 1.3 step R5c; design note "R5c decisions", questions 4 and 6). The .SAV never
/// holds one:
/// <list type="bullet">
/// <item>the formulae a character knows are no bits of the record (they are a set of their own, <see cref="Character.NewFormulas"/>);
/// the companion file lists them by record, potion id and grade. Loaded with the mod, each is known again by its number in this game (the
/// mods' load order may have changed); loaded without it, the character does not know it, and the entry is kept for the next save, so
/// the formula is known again once the mod is back;</item>
/// <item>a brew under way (an event of the formula's number, ended by the next passage of time) is written as its base's game formula
/// of the same grade, and the companion file notes it. Loaded with the mod, it is the new potion's brew again; loaded without it, it ends
/// as the base potion, which stands in for the new one anyway (a broken camp then gives back the base formula's ingredients).</item>
/// </list>
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new potions. A game without new formulae is written and read exactly as before.</remarks>
public static class NewFormulaSaves
{
    // what a loaded game keeps for its next save: the known formulae of mods not loaded now, as they were read
    private sealed class Held
    {
        public List<JsonObject> Dormant { get; } = [];
    }

    private static readonly ConditionalWeakTable<GameState, Held> HeldBy = new();

    /// <summary>
    /// The new formulae the characters of a saved game just written know: <paramref name="written"/> holds the character each record was
    /// written from, in the file's order.
    /// </summary>
    public static List<KnownNewFormula> Known(IReadOnlyList<Character> written, IReadOnlyList<SavedNewPotion> potions)
    {
        var known = new List<KnownNewFormula>();
        for (var r = 0; r < written.Count; r++)
        {
            foreach (var formula in written[r].NewFormulas)
            {
                if (potions.FirstOrDefault(p => p.GradeOf(formula) is not null) is { } potion)
                {
                    known.Add(new KnownNewFormula(r, potion.Id, potion.GradeOf(formula)!.Value + 1));
                }
            }
        }
        return known;
    }

    /// <summary>
    /// The companion file's <c>formulae</c>: <c>[ { "record": 2, "formula": "wayside-shrine:pilgrims-draught", "grade": 1 } ]</c>, the
    /// new formulae the characters know now, then those of mods not loaded now as they were read (empty when none: the file is written as
    /// before).
    /// </summary>
    public static JsonArray KnownToJson(GameState state, IEnumerable<KnownNewFormula> known, IReadOnlyList<ModMark> active)
    {
        var list = new JsonArray(known.Select(k => (JsonNode)new JsonObject { ["record"] = k.Record, ["formula"] = k.Potion, ["grade"] = k.Grade }).ToArray());
        if (HeldBy.TryGetValue(state, out var held))
        {
            foreach (var dormant in held.Dormant.Where(d => active.All(m => m.Id != ModOf((string?)d["formula"]))))
            {
                list.Add(dormant.DeepClone());
            }
        }
        return list;
    }

    /// <summary>
    /// Reads the companion file's <c>formulae</c> into a game just loaded: a formula of a mod loaded now is known again by its number in
    /// this game (by the record's character, and by the record the roster keeps for it); one of a mod not loaded now is kept for the next
    /// save, with a line in <paramref name="notes"/>; one its mod no longer adds is dropped, with a line. Returns how many are known again.
    /// </summary>
    public static int RestoreKnown(JsonArray? saved, GameState state, IReadOnlyList<SavedNewPotion> potions, IReadOnlyList<ModMark> active, List<string> notes)
    {
        var restored = 0;
        foreach (var one in (saved ?? []).OfType<JsonObject>())
        {
            var id = (string?)one["formula"];
            var record = Number(one["record"]);
            var grade = Number(one["grade"]);
            if (id is null || record < 0 || grade is < 1 or > SavedNewPotion.Grades)
            {
                continue;
            }
            if (active.All(m => m.Id != ModOf(id)))
            {
                HeldBy.GetOrCreateValue(state).Dormant.Add((JsonObject)one.DeepClone());
                notes.Add($"record {record} knew the formula of {id}, grade {grade}; its mod is not loaded, so it is kept for when the mod returns");
                continue;
            }
            if (potions.FirstOrDefault(p => p.Id == id) is not { } potion)
            {
                notes.Add($"record {record} knew the formula of {id}, grade {grade}, a potion its mod no longer adds; it is forgotten");
                continue;
            }
            if (record >= state.Roster.Characters.Count)
            {
                notes.Add($"record {record} knew the formula of {id}, grade {grade}, but the game has no such record; it is forgotten");
                continue;
            }
            var formula = potion.FirstFormula + grade - 1;
            state.Roster.Characters[record].NewFormulas.Add(formula);
            // the record the roster keeps for a party member (CHARACTR.TMP's, as the game was loaded) knew it as well
            state.Roster.StoredRecord(record).NewFormulas.Add(formula);
            restored++;
        }
        return restored;
    }

    /// <summary>
    /// Writes each brew of a new potion under way as its base's game formula of the same grade, for a save about to be written, and adds it
    /// to <paramref name="brews"/> (by its place in the .SAV's event list: the events are written in slot order without the empty ones).
    /// Returns what puts the brews back as they were once the save is written.
    /// </summary>
    public static Action BrewsAsBase(GameState state, IReadOnlyList<SavedNewPotion> potions, List<BrewOfNewPotion> brews)
    {
        var changed = new List<(TimedEvent Event, int Type)>();
        var place = 0;
        foreach (var (_, e) in state.Events.All())
        {
            if (e.Kind == EventKinds.Brew && potions.FirstOrDefault(p => p.GradeOf(e.Type) is not null) is { } potion)
            {
                var grade = potion.GradeOf(e.Type)!.Value;
                brews.Add(new BrewOfNewPotion(place, potion.Id, grade + 1));
                changed.Add((e, e.Type));
                e.Type = potion.BaseFormula(grade);
            }
            place++;
        }
        return () =>
        {
            foreach (var (e, type) in changed)
            {
                e.Type = type;
            }
        };
    }

    /// <summary>The companion file's <c>brews</c>: <c>[ { "event": 4, "potion": "wayside-shrine:pilgrims-draught", "grade": 1 } ]</c>.</summary>
    public static JsonArray BrewsToJson(IEnumerable<BrewOfNewPotion> brews) =>
        new(brews.Select(b => (JsonNode)new JsonObject { ["event"] = b.Event, ["potion"] = b.Potion, ["grade"] = b.Grade }).ToArray());

    /// <summary>
    /// Reads the companion file's <c>brews</c> into a game just loaded: the brew of a new potion of a mod loaded now is that potion's again
    /// (the event still holds its base's formula of the grade); one of a mod not loaded now ends as its base potion, with a line in
    /// <paramref name="notes"/>. Returns how many are the new potions' again.
    /// </summary>
    public static int RestoreBrews(JsonArray? saved, GameState state, IReadOnlyList<SavedNewPotion> potions, IReadOnlyList<ModMark> active, List<string> notes)
    {
        var restored = 0;
        foreach (var one in (saved ?? []).OfType<JsonObject>())
        {
            var id = (string?)one["potion"];
            var place = Number(one["event"]);
            var grade = Number(one["grade"]);
            if (id is null || place is < 0 or >= EventLog.Capacity || grade is < 1 or > SavedNewPotion.Grades)
            {
                continue;
            }
            if (potions.FirstOrDefault(p => p.Id == id) is not { } potion || active.All(m => m.Id != ModOf(id)))
            {
                notes.Add($"a brew of {id}, grade {grade}, was under way; that potion is not played now, so it ends as the game potion that stands in for it");
                continue;
            }
            if (state.Events[place] is not { Kind: EventKinds.Brew } e || e.Type != potion.BaseFormula(grade - 1))
            {
                notes.Add($"a brew of {id}, grade {grade}, was under way, but the saved game's event {place} is no longer that brew; it is left as it is");
                continue;
            }
            e.Type = potion.FirstFormula + grade - 1;
            restored++;
        }
        return restored;
    }

    // a whole number of the file, or -1
    private static int Number(JsonNode? node) => node?.GetValueKind() == JsonValueKind.Number ? (int)node : -1;

    // the mod of a new record's id ("wayside-shrine" of "wayside-shrine:pilgrims-draught")
    private static string? ModOf(string? id) => id?.IndexOf(':') is > 0 and var at ? id[..at] : null;
}
