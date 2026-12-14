using System.Globalization;
using Darklands.Content.Records;
using Darklands.Core.Characters;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's mod: its new saints (release 1.3 R5b; docs/modding/DATA-MODS.md "New saints"). Each is on a game saint, its base,
/// whose prayer it has: the mod gives its name, short name, description, picture and the numbers it changes.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the saints the mod adds (release 1.3 R5b), in its file's order
    private readonly List<NewSaint> _newSaints = [];

    /// <summary>The saints the mod adds (release 1.3 R5b), in its file's order: numbered 136 on in the game, in load order.</summary>
    public IReadOnlyList<NewSaint> AddedSaints => _newSaints;

    /// <summary>
    /// Adds a new saint on game saint <paramref name="baseSaint"/>, named <paramref name="name"/>; its id is the mod's id and the name in
    /// lower case with hyphens (<c>wayside-shrine:st-wayfarer</c>), numbered when another has it. Returns the saint, or why it was refused
    /// (the check's words): a saint the game would not take is never added.
    /// </summary>
    public (NewSaint? Saint, string? Refused) AddNewSaint(string name, int baseSaint)
    {
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "saint-" + plain;
        }
        var local = plain;
        for (var n = 2; _newSaints.Any(s => s.LocalName == local); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        var saint = new NewSaint($"{Id}:{local}", baseSaint, name, new Dictionary<string, int>());
        if (NewSaints.Problems(saint, Game) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (_newSaints.Count + 1 > NewSaints.MaxCount)
        {
            return (null, $"the played mods may add {NewSaints.MaxCount.ToString(CultureInfo.InvariantCulture)} saints in all");
        }
        _newSaints.Add(saint);
        Dirty = true;
        return (saint, null);
    }

    /// <summary>Makes new saint <paramref name="id"/> a saint on game saint <paramref name="baseSaint"/> instead (its own numbers stay). Returns why it was refused, or null.</summary>
    public string? SetNewSaintBase(string id, int baseSaint) => ChangeSaint(id, saint => saint with { Base = baseSaint });

    /// <summary>
    /// Sets a text of new saint <paramref name="id"/>: its name, short name or description (empty: for the short name the name's first
    /// letters, for the description none). Returns why it was refused, or null.
    /// </summary>
    public string? SetNewSaintText(string id, string field, string text)
    {
        var words = text.Trim();
        return ChangeSaint(id, saint => field switch
        {
            NewSaints.NameField => words.Length == 0 ? throw new ArgumentException("a new saint needs its name") : saint with { Name = words },
            NewSaints.ShortNameField => saint with { ShortName = words.Length == 0 ? null : words },
            NewSaints.DescriptionField => saint with { Description = words.Length == 0 ? null : words },
            _ => throw new ArgumentException($"a new saint has no text \"{field}\""),
        });
    }

    /// <summary>The game's number of <paramref name="field"/> for game saint <paramref name="baseSaint"/> (what a new saint on it takes when it sets none).</summary>
    public int BaseNumber(int baseSaint, string field) => SaintNumber(Game.Saints[baseSaint], field);

    /// <summary>The number a saint's record holds for <paramref name="field"/> (one of <see cref="NewSaints.NumberFields"/>).</summary>
    public static int SaintNumber(SaintInfo info, string field) => field switch
    {
        NewSaints.FeastDayField => info.FeastDay,
        NewSaints.BackgroundField => info.Background,
        NewSaints.MinFavorField => info.MinFavor,
        NewSaints.MaxFavorField => info.MaxFavor,
        NewSaints.MinVirtueField => info.MinVirtue,
        NewSaints.BaseChanceField => info.BaseChance,
        _ => throw new ArgumentException($"a saint has no number \"{field}\"", nameof(field)),
    };

    /// <summary>
    /// Sets number <paramref name="field"/> of new saint <paramref name="id"/> to <paramref name="value"/>, or back to the base's (null,
    /// or the base's own value). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewSaintNumber(string id, string field, int? value) => ChangeSaint(id, saint =>
    {
        var numbers = saint.Numbers.Where(n => n.Key != field).ToDictionary(n => n.Key, n => n.Value);
        if (value is { } set && set != BaseNumber(saint.Base, field))
        {
            numbers[field] = set;
        }
        return saint with { Numbers = numbers };
    });

    /// <summary>Takes new saint <paramref name="id"/> out of the mod. False: the mod has none.</summary>
    public bool RemoveNewSaint(string id)
    {
        var removed = _newSaints.RemoveAll(s => s.Id == id) > 0;
        Dirty |= removed;
        return removed;
    }

    // changes one new saint through the check: refused, with the check's words, when the game would not take the result
    private string? ChangeSaint(string id, Func<NewSaint, NewSaint> change)
    {
        var at = _newSaints.FindIndex(s => s.Id == id);
        if (at < 0)
        {
            return $"the mod adds no saint {id}";
        }
        NewSaint changed;
        try
        {
            changed = change(_newSaints[at]);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewSaints.Problems(changed, Game) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newSaints[at] = changed;
        Dirty = true;
        return null;
    }

    // two lists of new saints are the same: each saint's id, base, texts and numbers (in any order)
    private static bool SameSaints(IReadOnlyList<NewSaint> read, IReadOnlyList<NewSaint> held) =>
        read.Count == held.Count && read.Zip(held).All(p => p.First.Id == p.Second.Id && p.First.Base == p.Second.Base && p.First.Name == p.Second.Name
            && p.First.ShortName == p.Second.ShortName && p.First.Description == p.Second.Description
            && p.First.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal).SequenceEqual(p.Second.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal)));
}
