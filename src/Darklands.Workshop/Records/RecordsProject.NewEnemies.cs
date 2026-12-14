using System.Globalization;
using Darklands.Content.Records;
using Darklands.Core.Battles;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's mod: its new enemy types (release 1.3 R5a; docs/modding/DATA-MODS.md "New enemy types"). Each is a game type, its
/// base, with sheets of its own: the mod gives its name and the numbers it changes on its copies of the base's sheets, on every sheet or
/// on one variant's.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the enemy types the mod adds (release 1.3 R5a), in its file's order
    private readonly List<NewEnemy> _newEnemies = [];

    /// <summary>The enemy types the mod adds (release 1.3 R5a), in its file's order: numbered 82 on in the game, in load order.</summary>
    public IReadOnlyList<NewEnemy> AddedEnemies => _newEnemies;

    /// <summary>How many sheets the new type of base <paramref name="baseType"/> takes: one per variant of the base's kind.</summary>
    public int SheetsOf(int baseType) => NewEnemies.SheetsOf(Game.FileBytes(EnemyFile), baseType);

    /// <summary>How many sheets the mod's new types take together (the played mods' may take <see cref="NewEnemies.MaxSheets"/>).</summary>
    public int SheetsTaken => _newEnemies.Sum(e => SheetsOf(e.Base));

    /// <summary>
    /// Adds a new enemy type copying game type <paramref name="baseType"/>, named <paramref name="name"/>; its id is the mod's id and the
    /// name in lower case with hyphens (<c>wayside-shrine:road-robber</c>), numbered when another has it. Returns the type, or why it was
    /// refused (the check's words): a type the game would not take is never added.
    /// </summary>
    public (NewEnemy? Enemy, string? Refused) AddNewEnemy(string name, int baseType)
    {
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "enemy-" + plain;
        }
        var local = plain;
        for (var n = 2; _newEnemies.Any(e => e.LocalName == local); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        var enemy = new NewEnemy($"{Id}:{local}", baseType, name, []);
        if (NewEnemies.Problems(enemy, Game) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (SheetsTaken + SheetsOf(baseType) > NewEnemies.MaxSheets)
        {
            return (null, $"the mod's new types would take more than {NewEnemies.MaxSheets.ToString(CultureInfo.InvariantCulture)} sheets, "
                + "all the played mods may add (a type takes one per variant of its base's kind)");
        }
        _newEnemies.Add(enemy);
        Dirty = true;
        return (enemy, null);
    }

    /// <summary>
    /// Renames new type <paramref name="id"/> (the id stays, so the cards that name it still do). Returns why it was refused, or null.
    /// </summary>
    public string? SetNewEnemyName(string id, string name) =>
        Change(id, enemy => name.Trim().Length == 0 ? throw new ArgumentException("a new enemy type needs its name") : enemy with { Name = name.Trim() });

    /// <summary>
    /// Makes new type <paramref name="id"/> copy game type <paramref name="baseType"/> instead. The numbers set on every sheet stay; a
    /// variant's own numbers stay when the new base's kind has that variant, else they go. Returns why it was refused, or null.
    /// </summary>
    public string? SetNewEnemyBase(string id, int baseType)
    {
        var at = _newEnemies.FindIndex(e => e.Id == id);
        if (at >= 0 && SheetsTaken - SheetsOf(_newEnemies[at].Base) + SheetsOf(baseType) > NewEnemies.MaxSheets)
        {
            return $"the mod's new types would take more than {NewEnemies.MaxSheets.ToString(CultureInfo.InvariantCulture)} sheets";
        }
        var variants = SheetsOf(baseType);
        return Change(id, enemy => enemy with { Base = baseType, Fields = [.. enemy.Fields.Where(f => f.Variant is null || f.Variant <= variants)] });
    }

    /// <summary>
    /// The game's value of <paramref name="field"/> on new type <paramref name="id"/>'s sheet of <paramref name="variant"/> (null: the
    /// first): its base's sheet as the game has it.
    /// </summary>
    public long BaseValue(NewEnemy enemy, RecordField field, int? variant)
    {
        var sheets = EnemySheets.Of(Game.FileBytes(EnemyFile), enemy.Base);
        var sheet = sheets[Math.Clamp((variant ?? 1) - 1, 0, sheets.Count - 1)];
        return field.Spot!.Read(Game.FileBytes(EnemyFile).AsSpan(sheet * EnemyTemplate.Size, EnemyTemplate.Size));
    }

    /// <summary>
    /// The value new type <paramref name="enemy"/> gives <paramref name="field"/> on <paramref name="variant"/>'s sheet (null: on every
    /// sheet), or null when it leaves the base's.
    /// </summary>
    public static long? NewEnemyValue(NewEnemy enemy, RecordField field, int? variant) =>
        enemy.Fields.LastOrDefault(f => f.Field == field.Name && f.Variant == variant)?.Value;

    /// <summary>
    /// Sets <paramref name="field"/> of new type <paramref name="id"/> on every sheet (<paramref name="variant"/> null) or on one variant's,
    /// to <paramref name="value"/>, or back to the base's (null, or the base's own value). Returns why it was refused, or null.
    /// </summary>
    public string? SetNewEnemyField(string id, RecordField field, int? variant, long? value)
    {
        var spot = field.Spot ?? throw new InvalidOperationException($"{field.Name} cannot be changed by a mod");
        if (value is { } v && (v < spot.Min || v > spot.Max))
        {
            return $"{field.Label} must be from {spot.Show(spot.Min)} to {spot.Show(spot.Max)}";
        }
        if (spot.IsItem && value is { } item && item >= 0 && RecordPatchFiles.ItemProblem(Game, (int)item) is { } problem)
        {
            return $"{field.Label}: {problem}";
        }
        return Change(id, enemy =>
        {
            var fields = enemy.Fields.Where(f => !(f.Field == field.Name && f.Variant == variant)).ToList();
            // the base's own value is no change (for a variant: no change from what every sheet gets)
            var standing = variant is null ? BaseValue(enemy, field, null) : NewEnemyValue(enemy, field, null) ?? BaseValue(enemy, field, variant);
            if (value is { } set && set != standing)
            {
                fields.Add(new NewEnemyField(field.Name, set, variant));
            }
            return enemy with { Fields = fields };
        });
    }

    /// <summary>Takes new type <paramref name="id"/> out of the mod. False: the mod has none.</summary>
    public bool RemoveNewEnemy(string id)
    {
        var removed = _newEnemies.RemoveAll(e => e.Id == id) > 0;
        Dirty |= removed;
        return removed;
    }

    // changes one new type through the check: refused, with the check's words, when the game would not take the result
    private string? Change(string id, Func<NewEnemy, NewEnemy> change)
    {
        var at = _newEnemies.FindIndex(e => e.Id == id);
        if (at < 0)
        {
            return $"the mod adds no enemy type {id}";
        }
        NewEnemy changed;
        try
        {
            changed = change(_newEnemies[at]);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewEnemies.Problems(changed, Game) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newEnemies[at] = changed;
        Dirty = true;
        return null;
    }

    // two lists of new types are the same: each type's id, base, name and numbers (in any order)
    private static bool SameEnemies(IReadOnlyList<NewEnemy> read, IReadOnlyList<NewEnemy> held) =>
        read.Count == held.Count && read.Zip(held).All(p => p.First.Id == p.Second.Id && p.First.Base == p.Second.Base && p.First.Name == p.Second.Name
            && p.First.Fields.OrderBy(f => f.Field, StringComparer.Ordinal).ThenBy(f => f.Variant)
                .SequenceEqual(p.Second.Fields.OrderBy(f => f.Field, StringComparer.Ordinal).ThenBy(f => f.Variant)));

    // the enemies' file
    private const string EnemyFile = "DARKLAND.ENM";
}
