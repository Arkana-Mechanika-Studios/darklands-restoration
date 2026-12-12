using Darklands.Content.Formats.Exe;
using Darklands.Core.Battles;

namespace Darklands.Content.Records;

/// <summary>
/// An enemy's sheet in the words the battle's information screen (E, "Enemy info") draws, for the Workshop's enemy form (release 1.3
/// step R3): its armour, shield, hand weapons and missile weapon by their type names, with the grade word of its weapon skills. The
/// names and words are read from the player's own DARKLAND.EXE, as the screen reads them; nothing of the game is shipped.
/// </summary>
/// <remarks>
/// The screen draws one fighter of a band (BattleScreen.DrawEnemyInfo, R021+0x03FE): its armour pieces, its shield, the hand weapon
/// the battle gave it with the grade of its edged-weapon skill (skill / 20), and its missile weapon with the grade of its bow skill.
/// The sheet is what the band starts from: the battle picks one of the hand weapons the type may carry, and adds the band's group
/// bonus to the skills, so a fighter's grade can be one higher than the sheet's. Not in the original: the Workshop's Records page.
/// </remarks>
public static class EnemyInfoLines
{
    // the far pointer table of the weapon, armour and shield type names (286B:base + 4 × type), as the screen reads it
    private const int NamesSegment = 0x286B;
    private const int WeaponNames = 0x0277, ArmourNames = 0x01F7, ShieldNames = 0x01CF;

    // grade-words (DS:4FCE): "very poor" … "superb", seven of them
    private const int GradeWords = 0x4FCE;

    /// <summary>
    /// The lines of <paramref name="sheet"/> as the information screen would draw them for a fighter of <paramref name="type"/>: each a
    /// label and the words. A creature (a figure family not starting with E) has no armour or weapons on the screen: one line says so.
    /// </summary>
    public static IReadOnlyList<(string Label, string Words)> Of(DarklandsExecutable exe, EnemyType type, EnemyTemplate sheet)
    {
        if (!sheet.Image.StartsWith('E'))
        {
            return [("Shown as", "a creature: the screen names its natural attack and grades its skill")];
        }
        var lines = new List<(string, string)>();
        for (var piece = 0; piece < 2; piece++)
        {
            lines.Add(($"Armour {piece + 1}", Name(exe, ArmourNames, sheet.ArmourTypes[piece])));
        }
        if (sheet.ShieldType != -1)
        {
            lines.Add(("Shield", Name(exe, ShieldNames, sheet.ShieldType)));
        }
        var edged = Grade(exe, sheet.Skills[0]);
        for (var w = 0; w < 6 && sheet.WeaponTypes[w] >= 0; w++)
        {
            // only the hand weapons the type may carry (its weapon bits); the battle gives each fighter one of them
            if ((type.Flags & (1 << w)) != 0 && sheet.WeaponTypes[w] <= 0x21)
            {
                lines.Add(($"Hand weapon {w + 1}", $"{Name(exe, WeaponNames, sheet.WeaponTypes[w])} - {edged}"));
            }
        }
        if (type.UsesMissiles && sheet.MissileType != -1)
        {
            lines.Add(("Missile weapon", $"{Name(exe, WeaponNames, sheet.MissileType)} - {Grade(exe, sheet.Skills[5])}"));
        }
        return lines;
    }

    /// <summary>The grade word of a skill as the screen gives it: skill / 20, kept to the seven words (0..6).</summary>
    public static string Grade(DarklandsExecutable exe, int skill)
    {
        var k = Math.Clamp(Math.Clamp(skill, 0, 100) / 20, 0, 6);
        var table = exe.DataSegment(GradeWords, 14);
        return exe.String(table[2 * k] | table[2 * k + 1] << 8);
    }

    /// <summary>The short name of a weapon, armour or shield type (the screen's table; empty for a type outside it).</summary>
    public static string Name(DarklandsExecutable exe, int tableBase, int type)
    {
        var at = tableBase + 4 * type;
        if (type < 0 || at > 0x400)
        {
            return "";
        }
        var p = exe.Far(NamesSegment, at, 4);
        int offset = p[0] | p[1] << 8, segment = p[2] | p[3] << 8;
        if (segment != NamesSegment)
        {
            return "";
        }
        var bytes = exe.Far(segment, offset, 40);
        var end = bytes.IndexOf((byte)0);
        return Core.GameTextCodec.Decode(end < 0 ? bytes : bytes[..end]);
    }
}
