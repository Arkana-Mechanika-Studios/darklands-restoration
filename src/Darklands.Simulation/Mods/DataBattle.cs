using Darklands.Cards;
using Darklands.Core.Battles.Generation;

namespace Darklands.Simulation.Mods;

/// <summary>
/// How many foes of a group come, or at what quality: a whole number, an expression of the party (<c>"lore / 4 + 1"</c>), or a range
/// the game's generator rolls when the battle starts (<c>{ "from": 3, "to": 7 }</c>), as the game's cards size their bands.
/// </summary>
/// <param name="Expression">The expression; null for a number or a range.</param>
/// <param name="From">The number, or the range's lowest value.</param>
/// <param name="To">The number again, or the range's highest value.</param>
public sealed record BattleAmount(CardExpression? Expression, int From, int To)
{
    /// <summary>A fixed number.</summary>
    public static BattleAmount Number(int value) => new(null, value, value);

    /// <summary>Whether the generator rolls it (a range of more than one value).</summary>
    public bool IsRange => Expression is null && To > From;

    /// <summary>The highest value it can have, when that is known before the game (a number, a range, a constant expression); null otherwise.</summary>
    public int? Highest => Expression is null ? To : Expression.IsConstant ? Expression.ConstantValue : null;

    /// <summary>The lowest value it can have, when that is known before the game; null otherwise.</summary>
    public int? Lowest => Expression is null ? From : Expression.IsConstant ? Expression.ConstantValue : null;

    /// <summary>
    /// Its value now: the number, the expression's value, or a roll of the game's generator (<c>From + roll-below(To - From + 1)</c>,
    /// as the game's cards write <c>Random(5) + 3</c>).
    /// </summary>
    public int Value(CardContext c) => Expression is { } e ? e.Number(c) : IsRange ? From + c.Random(To - From + 1) : From;

    /// <summary>The words mod.json uses: <c>5</c>, <c>3 to 7</c>, or the expression's text.</summary>
    public override string ToString() => Expression is { } e ? e.Text : IsRange ? $"{From} to {To}" : From.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>A group of a card's battle: enemy type <paramref name="Type"/> (0..81, DARKLAND.ENM; a mod's changes to it count), its quality and how many.</summary>
public sealed record BattleFoe(int Type, BattleAmount Quality, BattleAmount Count);

/// <summary>Where a battle page leads for each result. A missing <see cref="Fled"/> or <see cref="Surrendered"/> leads where <see cref="Beaten"/> does.</summary>
public sealed record BattleResults(CardTarget Won, CardTarget? Fled, CardTarget Beaten, CardTarget? Surrendered)
{
    /// <summary>
    /// The page for the battle's result (<c>battle-outcome</c>): 0 and 1 won (the game's cards take both as won), 2 fled, 3 beaten,
    /// 4 surrendered; 6 and 7 (a pit, a timed exit: only on fields with their own setup) as fled; anything else as beaten.
    /// </summary>
    public CardTarget For(int result) => result switch
    {
        0 or 1 => Won,
        2 or 6 or 7 => Fled ?? Beaten,
        4 => Surrendered ?? Beaten,
        _ => Beaten,
    };

    /// <summary>Every page it can lead to.</summary>
    public IEnumerable<CardTarget> All => new[] { Won, Fled, Beaten, Surrendered }.OfType<CardTarget>();
}

/// <summary>
/// A battle a data card starts (docs/MODS.md "Battles"): a battlefield type and up to three groups of foes. It is fought inside the
/// card, as the game's road ambushes are: the card calls the game's battle (<c>battle-driver</c>, <see cref="CardContext.RunBattle"/>)
/// and goes on at the page of the result.
/// </summary>
/// <remarks>New code (a mod card, no original). Without a mod nothing here runs.</remarks>
public sealed record DataBattle(int Field, IReadOnlyList<BattleFoe> Foes)
{
    /// <summary>The most groups a card's battle takes (the battle call's three).</summary>
    public const int MaxGroups = 3;

    /// <summary>The most foes on the field: the battle's records 5..12 (5 members and 8 enemies in all); more are not placed.</summary>
    public const int MaxFoes = 8;

    /// <summary>The highest quality: the variants of an enemy's kind run 1..9.</summary>
    public const int MaxQuality = 9;

    /// <summary>The highest battlefield type the battle builder knows (the mines' last).</summary>
    public const int MaxField = 0x89;

    /// <summary>The road ambush's battlefield, the default.</summary>
    public const int RoadField = 0x2F;

    /// <summary>
    /// The battlefields a card names: plain ones the game's own band cards use, with no timer and no reinforcement waves.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, int> NamedFields = new Dictionary<string, int>
    {
        // the road ambush (the robber knight's men, the wolf pack, the Hussite band)
        ["road"] = RoadField,
        // a stop on the road (the noble's toll, the bishop's tithe)
        ["roadside"] = 0x2E,
        // a camp in the open (the refugees, the Templars burning a friar)
        ["camp"] = 0x30,
        // a city street at night (the night market)
        ["street"] = 0x1D,
        // a city chase (chased by the city guard)
        ["alley"] = 0x1A,
    };

    /// <summary>The battlefields with a timer (the wilderness builder's timed fields).</summary>
    private static readonly int[] TimedFields = [0x31, 0x35, 0x47, 0x78];

    /// <summary>The battlefields whose groups get reinforcement waves (the city and wilderness builders').</summary>
    private static readonly int[] WaveFields = [0x23, 0x25, 0x3B, 0x48, 0x4D, 0x4E, 0x4F, 0x50, 0x51, 0x53, 0x72];

    /// <summary>The name of a battlefield type, or its number in hex.</summary>
    public static string FieldName(int field) =>
        NamedFields.FirstOrDefault(f => f.Value == field).Key ?? $"field 0x{field:X2}";

    /// <summary>
    /// What a battlefield type brings of its own that a card's band may not expect (a timer, reinforcement waves, a sabbat, a castle,
    /// a mine …), in words; null for a plain field.
    /// </summary>
    public static string? OwnSetup(int field)
    {
        if (NamedFields.Values.Contains(field))
        {
            return null;
        }
        var generator = BattlefieldBuilder.Generator(field);
        return generator switch
        {
            BattlefieldGenerator.City or BattlefieldGenerator.Wilderness when TimedFields.Contains(field) => "a timer",
            BattlefieldGenerator.City or BattlefieldGenerator.Wilderness when WaveFields.Contains(field) => "reinforcement waves",
            BattlefieldGenerator.Wilderness when field is >= 0x45 and <= 0x51 => "the sabbat's places",
            BattlefieldGenerator.City or BattlefieldGenerator.Wilderness => null,
            BattlefieldGenerator.Empty => "no map (an empty field)",
            _ => $"its own builder ({generator.ToString().ToLowerInvariant()})",
        };
    }

    /// <summary>
    /// The battle call's nine numbers (type, quality, count of each of the three groups; −1, 0, 0 for a group not there), each
    /// amount worked out now in the groups' order (quality, then count), then kept within the battle's limits: quality 1..9,
    /// count 1..8, at most 8 foes in all (a group that would bring none is left out).
    /// </summary>
    public int[] Groups(CardContext c)
    {
        var groups = new int[MaxGroups * 3];
        var placed = 0;
        for (var g = 0; g < MaxGroups; g++)
        {
            if (g >= Foes.Count)
            {
                (groups[g * 3], groups[g * 3 + 1], groups[g * 3 + 2]) = (-1, 0, 0);
                continue;
            }
            var foe = Foes[g];
            var quality = Math.Clamp(foe.Quality.Value(c), 1, MaxQuality);
            var count = Math.Min(Math.Clamp(foe.Count.Value(c), 1, MaxFoes), MaxFoes - placed);
            placed += count;
            (groups[g * 3], groups[g * 3 + 1], groups[g * 3 + 2]) = count > 0 ? (foe.Type, quality, count) : (-1, 0, 0);
        }
        return groups;
    }

    /// <summary>
    /// Fights the battle as a card of the game does: the groups are worked out, then the game's battle call (battlefield type, a
    /// seed the game draws, the groups). Returns the result (<c>battle-outcome</c>).
    /// </summary>
    public int Fight(CardContext c)
    {
        var groups = Groups(c);
        // seed −1: drawn by the game, as the road ambushes' calls do
        return c.RunBattle(Field, -1, groups);
    }
}
