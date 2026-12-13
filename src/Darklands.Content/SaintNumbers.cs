using Darklands.Core.Characters;

namespace Darklands.Content;

/// <summary>
/// The saints' numbers as a table of bytes, so a mod changes them through the same layer as the records of the game's files
/// (release 1.3 step R4). The original keeps them in its code, not in a file, and so does <see cref="SaintTable"/>; the data layer
/// writes that table into these bytes once, lays the mods' changes over them, and reads the saints back from them
/// (<see cref="GameData.Saints"/>). Without a mod the saints read back are exactly the table's.
/// </summary>
/// <remarks>
/// Not in the original: a form of the program's own table for the data layer. The bytes are never written to a file. The layout
/// is a count byte, then one record of seven little-endian words per saint, in saint order: feast day, picture, least favor, most
/// favor, least Virtue, base chance, whom the saint is prayed for (the <see cref="SaintInfo"/> fields, in order).
/// </remarks>
public static class SaintNumbers
{
    /// <summary>The name the data layer serves these bytes under (<see cref="GameData.FileBytes"/>); no game file has it.</summary>
    public const string Name = "saint numbers";

    /// <summary>The bytes of one saint's record: seven words.</summary>
    public const int RecordSize = 14;

    /// <summary>Where each field sits in a saint's record.</summary>
    public const int FeastDayAt = 0, BackgroundAt = 2, MinFavorAt = 4, MaxFavorAt = 6, MinVirtueAt = 8, BaseChanceAt = 10, UseAt = 12;

    /// <summary>The saints' numbers as bytes: the count, then each saint's record.</summary>
    public static byte[] Bytes(IReadOnlyList<SaintInfo> saints)
    {
        var bytes = new byte[1 + saints.Count * RecordSize];
        bytes[0] = (byte)saints.Count;
        for (var i = 0; i < saints.Count; i++)
        {
            var s = saints[i];
            var at = 1 + i * RecordSize;
            foreach (var (offset, value) in new[] { (FeastDayAt, s.FeastDay), (BackgroundAt, s.Background), (MinFavorAt, s.MinFavor),
                (MaxFavorAt, s.MaxFavor), (MinVirtueAt, s.MinVirtue), (BaseChanceAt, s.BaseChance), (UseAt, (int)s.Use) })
            {
                bytes[at + offset] = (byte)value;
                bytes[at + offset + 1] = (byte)(value >> 8);
            }
        }
        return bytes;
    }

    /// <summary>The saints read back from their bytes (<see cref="Bytes"/>, with a mod's changes or without).</summary>
    public static IReadOnlyList<SaintInfo> Read(byte[] bytes)
    {
        var saints = new SaintInfo[bytes[0]];
        for (var i = 0; i < saints.Length; i++)
        {
            var at = 1 + i * RecordSize;
            int Word(int offset) => bytes[at + offset] | bytes[at + offset + 1] << 8;
            saints[i] = new SaintInfo(Word(FeastDayAt), Word(BackgroundAt), Word(MinFavorAt), Word(MaxFavorAt), Word(MinVirtueAt),
                Word(BaseChanceAt), Word(UseAt));
        }
        return saints;
    }
}
