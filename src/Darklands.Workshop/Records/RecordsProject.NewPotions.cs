using System.Globalization;
using Darklands.Content.Records;
using Darklands.Core.Items;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's mod: its new potions (release 1.3 R5c; docs/modding/DATA-MODS.md "New potions"). Each is on a game potion, its
/// base, whose effect it has and which stands in for it; the mod gives its name, short name, value, weight and its three formulae.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the potions the mod adds (release 1.3 R5c), in its file's order
    private readonly List<NewPotion> _newPotions = [];

    /// <summary>
    /// The potions the mod adds (release 1.3 R5c), in its file's order: each is one of the mod's new items, after its own (200 on in the
    /// game, in load order), and its three formulae are numbered 66 on.
    /// </summary>
    public IReadOnlyList<NewPotion> AddedPotions => _newPotions;

    /// <summary>
    /// Adds a new potion on game potion <paramref name="basePotion"/> (item 95 to 116), named <paramref name="name"/>; its three formulae
    /// start as its base's (mystic number, risk and ingredients), to be changed. Its id is the mod's id and the name in lower case with
    /// hyphens (<c>wayside-shrine:pilgrims-draught</c>), numbered when another has it. Returns the potion, or why it was refused (the
    /// check's words): a potion the game would not take is never added.
    /// </summary>
    public (NewPotion? Potion, string? Refused) AddNewPotion(string name, int basePotion)
    {
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Where(ch => ch != '\'').Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "potion-" + plain;
        }
        var local = plain;
        for (var n = 2; _newPotions.Any(p => p.LocalName == local) || _newItems.Any(i => i.Id == $"{Id}:{local}"); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        // a base that is not a game potion has no formulae to start from: the check refuses it in its own words
        var grades = basePotion is >= NewPotions.FirstBase and <= NewPotions.LastBase ? BaseGrades(basePotion) : [];
        var potion = new NewPotion($"{Id}:{local}", basePotion, name, grades);
        if (NewPotions.Problems(potion, Game) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (_newPotions.Count + 1 > NewPotions.MaxCount)
        {
            return (null, $"the played mods may add {NewPotions.MaxCount.ToString(CultureInfo.InvariantCulture)} potions in all");
        }
        if (_newItems.Count + _newPotions.Count + 1 > NewItems.MaxCount)
        {
            return (null, $"a new potion is also a new item, and the played mods may add {NewItems.MaxCount.ToString(CultureInfo.InvariantCulture)} items in all");
        }
        _newPotions.Add(potion);
        Dirty = true;
        return (potion, null);
    }

    /// <summary>The three formulae of game potion <paramref name="basePotion"/> as a new potion's grades: their numbers, no texts of their own.</summary>
    public IReadOnlyList<NewPotionGrade> BaseGrades(int basePotion) =>
        [.. Enumerable.Range(0, NewPotions.Grades).Select(g => BaseFormula(basePotion, g)).Select(f => new NewPotionGrade(f.MysticNumber, f.Risk, f.Slots))];

    /// <summary>The game's formula of grade <paramref name="grade"/> (0 to 2) for game potion <paramref name="basePotion"/>.</summary>
    public Formula BaseFormula(int basePotion, int grade) => Game.Formulas[(basePotion - Potions.FirstPotion) * NewPotions.Grades + grade];

    /// <summary>Makes new potion <paramref name="id"/> a potion on game potion <paramref name="basePotion"/> instead (its formulae stay). Returns why it was refused, or null.</summary>
    public string? SetNewPotionBase(string id, int basePotion) => ChangePotion(id, potion => potion with { Base = basePotion });

    /// <summary>
    /// Sets a field of new potion <paramref name="id"/> as an item: its name, short name (empty: the name's first letters), value or
    /// weight (empty: the base's). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewPotionField(string id, string field, string text)
    {
        var words = text.Trim();
        int? Number()
        {
            if (words.Length == 0)
            {
                return null;
            }
            return int.TryParse(words, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException("type a whole number");
        }
        return ChangePotion(id, potion => field switch
        {
            NewPotions.NameField => words.Length == 0 ? throw new ArgumentException("a new potion needs its name") : potion with { Name = words },
            NewPotions.ShortNameField => potion with { ShortName = words.Length == 0 ? null : words },
            NewPotions.ValueField => potion with { Value = Number() },
            NewPotions.WeightField => potion with { Weight = Number() },
            _ => throw new ArgumentException($"a new potion has no field \"{field}\""),
        });
    }

    /// <summary>
    /// Sets a field of grade <paramref name="grade"/> (0 to 2) of new potion <paramref name="id"/>: a text (name, short name,
    /// description; empty: the potion's), its mystic number or risk, or an ingredient slot's count or item (<c>ingredient2Count</c>;
    /// a count of 0 empties the slot). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewPotionGrade(string id, int grade, string field, string text)
    {
        var words = text.Trim();
        return ChangePotion(id, potion =>
        {
            if (grade is < 0 or >= NewPotions.Grades)
            {
                throw new ArgumentException("a new potion has grades 1 to 3");
            }
            var old = potion.Grades[grade];
            int Number() => int.TryParse(words, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : throw new ArgumentException("type a whole number");
            var changed = field switch
            {
                NewPotions.NameField => old with { Name = words.Length == 0 ? null : words },
                NewPotions.ShortNameField => old with { ShortName = words.Length == 0 ? null : words },
                NewPotions.DescriptionField => old with { Description = words.Length == 0 ? null : words },
                NewPotions.MysticNumberField => old with { MysticNumber = Number() },
                NewPotions.RiskField => old with { Risk = Number() },
                _ => Slot(old, field, words.Length == 0 ? 0 : Number()),
            };
            return potion with { Grades = [.. potion.Grades.Select((g, k) => k == grade ? changed : g)] };
        });
    }

    // a grade with one ingredient slot's count or item changed ("ingredient<k>Count" / "ingredient<k>Item"); a count of 0 empties the slot
    private static NewPotionGrade Slot(NewPotionGrade grade, string field, int value)
    {
        var name = field.StartsWith("ingredient", StringComparison.Ordinal) ? field["ingredient".Length..] : "";
        var isCount = name.EndsWith("Count", StringComparison.Ordinal);
        if (!(isCount || name.EndsWith("Item", StringComparison.Ordinal))
            || !int.TryParse(name[..^(isCount ? 5 : 4)], NumberStyles.None, CultureInfo.InvariantCulture, out var k) || k < 1 || k > grade.Slots.Count)
        {
            throw new ArgumentException($"a formula has no field \"{field}\"");
        }
        var old = grade.Slots[k - 1];
        var slot = isCount ? (value == 0 ? new Ingredient(0, 0) : old with { Count = value }) : old with { Item = value };
        return grade with { Slots = [.. grade.Slots.Select((s, i) => i == k - 1 ? slot : s)] };
    }

    /// <summary>Takes new potion <paramref name="id"/> out of the mod. False: the mod has none.</summary>
    public bool RemoveNewPotion(string id)
    {
        var removed = _newPotions.RemoveAll(p => p.Id == id) > 0;
        Dirty |= removed;
        return removed;
    }

    // changes one new potion through the check: refused, with the check's words, when the game would not take the result
    private string? ChangePotion(string id, Func<NewPotion, NewPotion> change)
    {
        var at = _newPotions.FindIndex(p => p.Id == id);
        if (at < 0)
        {
            return $"the mod adds no potion {id}";
        }
        NewPotion changed;
        try
        {
            changed = change(_newPotions[at]);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewPotions.Problems(changed, Game) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newPotions[at] = changed;
        Dirty = true;
        return null;
    }

    // the item code of the mod's new item or potion `id` when the mod is played alone: its new items first, then its potions
    private int? ItemCodeAlone(string id) =>
        _newItems.FindIndex(i => i.Id == id) is >= 0 and var item ? NewItems.FirstCode + item
        : _newPotions.FindIndex(p => p.Id == id) is >= 0 and var potion ? NewItems.FirstCode + _newItems.Count + potion : null;

    // the first formula of the mod's new potion `id` when the mod is played alone (66 on, three to a potion)
    private int? FormulaAlone(string id) =>
        _newPotions.FindIndex(p => p.Id == id) is >= 0 and var at ? NewPotions.FirstFormula + at * NewPotions.Grades : null;

    // two lists of new potions are the same: each potion's fields and its three grades, in order
    private static bool SamePotions(IReadOnlyList<NewPotion> read, IReadOnlyList<NewPotion> held) =>
        read.Count == held.Count && read.Zip(held).All(p => p.First.SameAs(p.Second));
}
