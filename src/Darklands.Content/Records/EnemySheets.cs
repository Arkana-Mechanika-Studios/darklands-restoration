using System.Buffers.Binary;
using Darklands.Content.Formats.Battles;
using Darklands.Core.Battles;

namespace Darklands.Content.Records;

/// <summary>
/// Which enemy sheets (templates of DARKLAND.ENM) an enemy type fights with: the sheets a mod's <c>"enemy:&lt;type&gt;"</c> record
/// changes (release 1.3 step R3, docs/modding/RECORDS.md "Enemies").
/// </summary>
/// <remarks>
/// <para>
/// An enemy <em>kind</em> is a first template (its variant count 1 or more) and the variants after it (−1). A type names a first
/// template, so it fights with that kind's sheets; the battle picks the variant by the band's quality, variant n for quality n (the
/// last one for a higher quality). Several types share one kind: a change to a kind's sheets reaches every type that fights with it.
/// </para>
/// <para>
/// The walk is the battle's own (BattlefieldForces, R004 monster-type-lookup): a type without weapon bits borrows the type before it
/// that has some, with its template; the template steps back to the first of its kind. The battle's code is not changed: this is a
/// copy of its first steps, read from the file's bytes, and the tests hold the two together.
/// </remarks>
public static class EnemySheets
{
    /// <summary>Where the enemy types start in DARKLAND.ENM: after the 71 templates.</summary>
    public const int TypesStart = EnemyCatalogueDecoder.TemplateCount * EnemyTemplate.Size;

    /// <summary>The first template of the kind type <paramref name="type"/> fights with (the battle's walk).</summary>
    public static int FirstTemplate(ReadOnlySpan<byte> enm, int type)
    {
        // a type without weapon bits borrows the bits, and the template, of the type before it that has some (type 0 is not tested)
        var typeIndex = type;
        if ((Flags(enm, typeIndex) & 0x3F) == 0)
        {
            while (typeIndex > 0 && (Flags(enm, typeIndex) & 0x3F) == 0)
            {
                typeIndex--;
            }
        }
        var first = (int)BinaryPrimitives.ReadInt16LittleEndian(enm[(TypesStart + typeIndex * EnemyType.Size)..]);
        // the template steps back to the first of its kind (variant count 1 or more; −1 on the variants after it)
        while (first > 0 && VariantCount(enm, first) < 0)
        {
            first--;
        }
        return first;
    }

    /// <summary>
    /// The first template of the kind type <paramref name="type"/> fights with, as <see cref="FirstTemplate(ReadOnlySpan{byte}, int)"/>, read
    /// from a decoded catalogue: the layer's, which holds the mods' new enemy types after the game's (release 1.3 step R5a).
    /// </summary>
    public static int FirstTemplate(EnemyCatalogue catalogue, int type)
    {
        var typeIndex = type;
        while (typeIndex > 0 && (catalogue.Types[typeIndex].Flags & 0x3F) == 0)
        {
            typeIndex--;
        }
        var first = (int)catalogue.Types[typeIndex].Template;
        while (first > 0 && catalogue.Templates[first].VariantCount < 0)
        {
            first--;
        }
        return first;
    }

    /// <summary>The kind's sheets type <paramref name="type"/> fights with: the first template and its variants, in order (variant 1 first).</summary>
    public static IReadOnlyList<int> Of(ReadOnlySpan<byte> enm, int type)
    {
        var first = FirstTemplate(enm, type);
        var variants = Math.Max((int)VariantCount(enm, first), 1);
        return [.. Enumerable.Range(first, Math.Min(variants, EnemyCatalogueDecoder.TemplateCount - first))];
    }

    /// <summary>Where each of type <paramref name="type"/>'s sheets starts in the file (the record starts a mod's change writes into).</summary>
    public static IReadOnlyList<int> Starts(byte[] enm, int type) => [.. Of(enm, type).Select(t => t * EnemyTemplate.Size)];

    /// <summary>The other types that fight with the same kind as <paramref name="type"/>: a change to its sheets changes them too.</summary>
    public static IReadOnlyList<int> Sharing(ReadOnlySpan<byte> enm, int type)
    {
        var first = FirstTemplate(enm, type);
        var sharing = new List<int>();
        for (var t = 0; t < EnemyCatalogueDecoder.TypeCount; t++)
        {
            if (t != type && FirstTemplate(enm, t) == first)
            {
                sharing.Add(t);
            }
        }
        return sharing;
    }

    private static byte Flags(ReadOnlySpan<byte> enm, int type) => enm[TypesStart + type * EnemyType.Size + 0x16];

    private static sbyte VariantCount(ReadOnlySpan<byte> enm, int template) => (sbyte)enm[template * EnemyTemplate.Size + 0x0E];
}
