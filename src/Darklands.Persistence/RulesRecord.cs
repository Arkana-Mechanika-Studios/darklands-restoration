using Darklands.Core;

namespace Darklands.Persistence;

/// <summary>What a saved game's header says of the rules it plays with (<see cref="RulesRecord"/>).</summary>
public sealed record SavedRules
{
    /// <summary>
    /// No record: the original's own save, one an earlier build of this program wrote, a slot the original game saved over, or an
    /// Original game. The game plays Original, quietly.
    /// </summary>
    public static readonly SavedRules None = new();

    /// <summary>The recorded rules; null when there is no record or it could not be read (the game then plays Original).</summary>
    public OriginalBehaviour? Rules { get; init; }

    /// <summary>
    /// Why a record was there and could not be read (a damaged byte, a preset or format this program does not know), else null:
    /// the game plays Original and the player is told so.
    /// </summary>
    public string? Unreadable { get; init; }

    /// <summary>
    /// The switches a readable record turns on that this program does not have (a newer version's, or retired), as messages: the
    /// game goes on without them and the player is told so.
    /// </summary>
    public IReadOnlyList<string> Problems { get; init; } = [];
}

/// <summary>
/// A saved game's rules record: the rules a game plays with, kept in the header's spare bytes after the bank standings
/// (<see cref="At"/>, 64 bytes the original game reads and throws away and its own save writes as zeros). A game without mods is
/// one .SAV, its rules travel with it, and the original game loads it unchanged.
/// </summary>
/// <remarks>
/// New code (no original). The layout, from <see cref="At"/>:
/// <list type="table">
/// <item><term>+0, +1</term><description>the marker "RL"</description></item>
/// <item><term>+2</term><description>the format, 1</description></item>
/// <item><term>+3</term><description>the preset (<see cref="PresetCode"/>: 1 Original, 2 Fixed, 3 Restored, 4 Faithful)</description></item>
/// <item><term>+4</term><description>the number of bits recorded, n (<see cref="RuleTable.BitCount"/> when written)</description></item>
/// <item><term>+5</term><description>n bits, one per switch by its permanent bit (switches.csv's <c>bit</c>): bit b in byte b / 8, mask 1 &lt;&lt; (b % 8); 1 is on</description></item>
/// <item><term>then</term><description>the check byte: the low byte of the sum of every byte of the record before it</description></item>
/// <item><term>then</term><description>only in a Custom game (since 1.3, loader question 7): the switches set by hand, "H", n again, n bits as
/// above (1: set by hand), and a check byte of its own; 1.2 reads the record without it, as it ignores the bytes after the first check byte</description></item>
/// </list>
/// The rest of the 64 bytes stays zero. The record holds every switch's state as played, not its difference from the preset, so a later
/// build that changes what a preset turns on still plays the game as it was saved; a switch newer than the record takes its preset's state.
/// </remarks>
public static class RulesRecord
{
    /// <summary>Where the record starts in the header: after the bank standings (+0xA7..+0xAE), in the 36 spare words the original discards.</summary>
    public const int At = 0xAF;

    /// <summary>The room for it: the rest of the header, +0xAF..+0xEE.</summary>
    public const int Room = SaveFile.HeaderSize - At;

    /// <summary>The marker "RL" (R, then L): tells a record from the zeros the original writes there.</summary>
    private static ReadOnlySpan<byte> Marker => "RL"u8;

    /// <summary>The record's format: this layout. A later layout takes another number, which this version refuses to read.</summary>
    public const byte Format = 1;

    /// <summary>The offset of the format byte in the record.</summary>
    private const int FormatAt = 2;

    /// <summary>The offset of the preset's number (<see cref="PresetCode"/>) in the record.</summary>
    private const int PresetAt = 3;

    /// <summary>The offset of n, the number of bits recorded, in the record.</summary>
    private const int CountAt = 4;

    /// <summary>The offset of the first byte of the bits in the record.</summary>
    private const int BitsAt = 5;

    /// <summary>The marker of the list of switches set by hand, after the check byte (a Custom game, release 1.3 step L3).</summary>
    private const byte ByHandMarker = (byte)'H';

    /// <summary>The bits one byte of the record holds.</summary>
    private const int BitsPerByte = 8;

    /// <summary>
    /// The most bits a record can hold: n is one byte, and the bits and the check byte must fit the room (which alone would take
    /// 464). Past it a new format is needed.
    /// </summary>
    public const int MaxBits = byte.MaxValue;

    /// <summary>
    /// The presets and the numbers they are recorded by: fixed numbers, not the enum's order, so that a new preset or a reordered enum
    /// never changes what an existing save means. One table for both ways.
    /// </summary>
    private static readonly (RulePreset Preset, byte Code)[] PresetCodes =
    [
        (RulePreset.Original, 1),
        (RulePreset.Fixed, 2),
        (RulePreset.Restored, 3),
        (RulePreset.Faithful, 4),
    ];

    /// <summary>The number a preset is recorded by (<see cref="PresetCodes"/>).</summary>
    public static byte PresetCode(RulePreset preset)
    {
        foreach (var (known, code) in PresetCodes)
        {
            if (known == preset)
            {
                return code;
            }
        }
        throw new ArgumentOutOfRangeException(nameof(preset), preset, "a preset without a recorded number: add it to PresetCodes");
    }

    /// <summary>The preset a recorded number stands for (<see cref="PresetCodes"/>), or null for a number this version does not know.</summary>
    public static RulePreset? PresetOf(byte code)
    {
        foreach (var (preset, known) in PresetCodes)
        {
            if (known == code)
            {
                return preset;
            }
        }
        return null;
    }

    /// <summary>Whether a game with these rules needs them recorded: any set but Original's flags (an Original game keeps the original's zeros).</summary>
    public static bool Records(OriginalBehaviour rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Preset != RulePreset.Original || rules.Differences().Count > 0;
    }

    /// <summary>
    /// Refuses a number of bits the record cannot hold (more than <see cref="MaxBits"/>): writing it would cut n to a byte or run past
    /// the room, and the save would load with the wrong rules. A test keeps <see cref="RuleTable.BitCount"/> within it.
    /// </summary>
    public static void CheckFits(int bits)
    {
        if (bits is < 1 or > MaxBits)
        {
            throw new InvalidOperationException(
                $"the rules record holds 1 to {MaxBits} switch bits, not {bits}: a new record format is needed (docs/SAVES.md, the rules record)");
        }
    }

    /// <summary>Writes the record of <paramref name="rules"/> into <paramref name="header"/> (the .SAV's first <see cref="SaveFile.HeaderSize"/> bytes).</summary>
    public static void Write(Span<byte> header, OriginalBehaviour rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var count = RuleTable.BitCount;
        CheckFits(count);
        var record = header.Slice(At, Room);
        // the whole room is written, so nothing of an earlier record or another tool's bytes is left after the check byte
        record.Clear();
        Marker.CopyTo(record);
        record[FormatAt] = Format;
        record[PresetAt] = PresetCode(rules.Preset);
        record[CountAt] = (byte)count;
        foreach (var rule in RuleTable.Flags)
        {
            if (rules.IsOn(rule.Id))
            {
                record[BitsAt + ByteOfBit(rule.Bit)] |= MaskOfBit(rule.Bit);
            }
        }
        var checkAt = CheckAt(count);
        record[checkAt] = Check(record[..checkAt]);
        WriteByHand(record, rules, checkAt + 1, count);
    }

    // the switches set by hand (a Custom game): "H", n, the bits, a check byte, after the record's own check byte
    private static void WriteByHand(Span<byte> record, OriginalBehaviour rules, int at, int count)
    {
        if (!rules.IsCustom)
        {
            return;
        }
        var checkAt = at + 2 + (count + BitsPerByte - 1) / BitsPerByte;
        if (checkAt >= Room)
        {
            throw new InvalidOperationException(
                $"the rules record's list of switches set by hand does not fit {count} switch bits: a new record format is needed (docs/SAVES.md, the rules record)");
        }
        record[at] = ByHandMarker;
        record[at + 1] = (byte)count;
        foreach (var id in rules.SetByHandIds)
        {
            var bit = RuleTable.Flags[RuleTable.IndexOf(id)].Bit;
            record[at + 2 + ByteOfBit(bit)] |= MaskOfBit(bit);
        }
        record[checkAt] = Check(record[at..checkAt]);
    }

    // the list of switches set by hand of a whole record, marked on its rules; a list that cannot be read leaves the rules as recorded
    //   (the game then shows its preset, not Custom) and says so
    private static SavedRules ReadByHand(ReadOnlySpan<byte> record, SavedRules saved)
    {
        var at = CheckAt(record[CountAt]) + 1;
        if (at + 1 >= Room || record[at] != ByHandMarker || saved.Rules is not { } rules)
        {
            return saved;
        }
        int count = record[at + 1];
        var checkAt = at + 2 + (count + BitsPerByte - 1) / BitsPerByte;
        if (count < 1 || checkAt >= Room || record[checkAt] != Check(record[at..checkAt]))
        {
            return saved with { Problems = [.. saved.Problems, "the rules record's list of switches set by hand cannot be read; the game plays its switches as recorded"] };
        }
        for (var bit = 0; bit < count; bit++)
        {
            if ((record[at + 2 + ByteOfBit(bit)] & MaskOfBit(bit)) != 0 && RuleTable.IndexOfBit(bit) is var index and >= 0)
            {
                rules.MarkSetByHand(RuleTable.Flags[index].Id);
            }
        }
        return saved;
    }

    /// <summary>
    /// Reads the record from <paramref name="header"/>: <see cref="SavedRules.None"/> without the marker, the recorded rules when the
    /// record is whole, the reason it is not otherwise. Never throws for a bad record.
    /// </summary>
    public static SavedRules Read(ReadOnlySpan<byte> header)
    {
        if (header.Length < SaveFile.HeaderSize || !header.Slice(At, Marker.Length).SequenceEqual(Marker))
        {
            return SavedRules.None;
        }
        var record = header.Slice(At, Room);
        return Unreadable(record) is { } why
            ? new SavedRules { Unreadable = why }
            : ReadByHand(record, ApplyBits(record, PresetOf(record[PresetAt])!.Value, record[CountAt]));
    }

    /// <summary>Why a record with the marker cannot be used (an unknown format or preset, a number of bits that does not fit, a check that fails), else null.</summary>
    private static string? Unreadable(ReadOnlySpan<byte> record)
    {
        if (record[FormatAt] != Format)
        {
            return $"the rules record is of format {record[FormatAt]}, which this version does not read";
        }
        if (PresetOf(record[PresetAt]) is null)
        {
            return $"the rules record names preset {record[PresetAt]}, which this version does not know";
        }
        int count = record[CountAt];
        // a count of 0 is not a record this program writes; past MaxBits the bits and the check would not fit the room
        if (count is < 1 or > MaxBits)
        {
            return $"the rules record holds {count} bits, which is not a record this program writes";
        }
        var checkAt = CheckAt(count);
        if (record[checkAt] != Check(record[..checkAt]))
        {
            return "the rules record's check byte does not match (the record was changed or damaged)";
        }
        return null;
    }

    /// <summary>
    /// The rules of a whole record: the preset's switches, each set as the record has it; a switch newer than the record (its bit at or
    /// past <paramref name="count"/>) keeps the preset's state, which is what the game was saved with before the switch existed.
    /// </summary>
    private static SavedRules ApplyBits(ReadOnlySpan<byte> record, RulePreset preset, int count)
    {
        var rules = OriginalBehaviour.Of(preset);
        var problems = new List<string>();
        for (var bit = 0; bit < count; bit++)
        {
            var on = (record[BitsAt + ByteOfBit(bit)] & MaskOfBit(bit)) != 0;
            var index = RuleTable.IndexOfBit(bit);
            if (index >= 0)
            {
                rules.Set(RuleTable.Flags[index].Id, on);
            }
            else if (on)
            {
                // a switch of a newer version, or one since retired: this program cannot play it, so the player is told
                problems.Add($"the rules record turns on switch bit {bit}, which this version does not have; it is left out");
            }
        }
        return new SavedRules { Rules = rules, Problems = problems };
    }

    /// <summary>The byte of the bits that holds switch bit <paramref name="bit"/>.</summary>
    private static int ByteOfBit(int bit) => bit / BitsPerByte;

    /// <summary>The mask of switch bit <paramref name="bit"/> in its byte.</summary>
    private static byte MaskOfBit(int bit) => (byte)(1 << (bit % BitsPerByte));

    /// <summary>Where the check byte stands in a record of <paramref name="count"/> bits: after the bytes the bits fill, the last one partly.</summary>
    private static int CheckAt(int count) => BitsAt + (count + BitsPerByte - 1) / BitsPerByte;

    // a sum, not a stronger hash: it is there to catch a damaged or hand-changed byte, not to resist a forger
    private static byte Check(ReadOnlySpan<byte> bytes)
    {
        var sum = 0;
        foreach (var b in bytes)
        {
            sum += b;
        }
        return (byte)sum;
    }
}
