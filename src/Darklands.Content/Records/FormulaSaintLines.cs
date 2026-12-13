using Darklands.Content.Formats.Exe;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.Rules;

namespace Darklands.Content.Records;

/// <summary>
/// A formula's page and a saint's prayer line in the words the game's screens draw them, for the Workshop's formula and saint forms
/// (release 1.3 step R4). The formats, the risk words and the month names are read from the player's own DARKLAND.EXE, as the screens
/// read them, and the item names from the player's DARKLAND.LST; nothing of the game is shipped. The numbers come from the data layer
/// given: the game's own, or with a mod's changes.
/// </summary>
/// <remarks>Not in the original: the Workshop's Records page. The screens are AlchemyScreen (the book's page and the batch page) and
/// SaintPrayerScreen (the feast day and "Success").</remarks>
public static class FormulaSaintLines
{
    // the alchemy screen's formats (AlchemyScreen): "Mystical Number - %d", "%s risk - magic #%d", "%d %Fs (%d)" (an ingredient and how
    //   many the party carries), and the batch page's sum "%d + %dps + %dint + %dalch - %dmn = %d%% success."
    private const string MysticLine = "exe:DS:33B8", RiskLine = "exe:DS:330E", IngredientLine = "exe:DS:33E2", ChanceLine = "exe:DS:32CC";

    // the prayer screen's words (ScreenTexts): "Saint Day", "is", "Success: %d"
    private const string SaintDay = "exe:DS:3614", SaintDayIs = "exe:DS:361E", SuccessLine = "exe:DS:3579";

    /// <summary>
    /// Formula <paramref name="formula"/>'s page as the alchemy screen draws it: its mystic number, its risk, each ingredient with the
    /// party's <paramref name="carried"/> count of it in brackets, and the batch page's chance for one batch by an alchemist of
    /// <paramref name="intelligence"/> and <paramref name="alchemy"/> without the philosopher's stone. Each line a label and the words.
    /// </summary>
    public static IReadOnlyList<(string Label, string Words)> Formula(GameData data, DarklandsExecutable exe, int formula, int intelligence, int alchemy,
        Func<int, int>? carried = null)
    {
        var text = new OriginalMessageText(exe);
        var f = data.Formulas[formula];
        var items = data.World.Items.Items;
        var lines = new List<(string, string)>
        {
            ("Mystic number", text.Text(GameText.Format(MysticLine, f.MysticNumber))),
            ("Risk", text.Text(GameText.Format(RiskLine, data.World.Words.Text(OriginalWords.RiskWords, f.RiskWord), f.MysticNumber))),
        };
        // the screen draws every slot with a count; a mod's formula has no gap (the check), so these are its ingredients in order
        foreach (var (slot, k) in f.Slots.Select((s, k) => (s, k)).Where(x => x.s.Count != 0))
        {
            var name = slot.Item >= 0 && slot.Item < items.Count ? items[slot.Item].Name : "";
            lines.Add(($"Ingredient {k + 1}", text.Text(GameText.Format(IngredientLine, slot.Count, name, carried?.Invoke(slot.Item) ?? 0))));
        }
        var chance = Brewing.SuccessChance(intelligence, alchemy, f.MysticNumber, 0, 1);
        lines.Add(("Chance", text.Text(GameText.Format(ChanceLine, Brewing.BaseChance(1), 0, intelligence, alchemy, f.MysticNumber, chance))));
        return lines;
    }

    /// <summary>
    /// Saint <paramref name="saint"/>'s feast day as the prayer screen draws it under the picture ("Saint Day", "is", the month and day),
    /// as one line of words.
    /// </summary>
    public static string FeastDay(GameData data, DarklandsExecutable exe, int saint)
    {
        var text = new OriginalMessageText(exe);
        var day = data.Saints[saint].FeastDay;
        var date = $"{data.World.Words.Text(OriginalWords.MonthNames, Quests.MonthOf(day))} {Quests.DayOfMonth(day)}";
        return $"{text.Text(GameText.Of(SaintDay))} {text.Text(GameText.Of(SaintDayIs))} {date}";
    }

    /// <summary>
    /// The prayer screen's "Success" line for a member of Virtue <paramref name="virtue"/> and Divine Favor <paramref name="favor"/>: as
    /// the screen opens (the least favor offered, or none when the member has less: SaintPrayer), and with the most favor the saint
    /// takes, or all the member has if that is less (what a card asks, Saints.ChanceHigh). Saint 2 also needs an able woman in the party
    /// (not counted here).
    /// </summary>
    public static (string Least, string Most) Success(GameData data, DarklandsExecutable exe, int saint, int virtue, int favor)
    {
        var text = new OriginalMessageText(exe);
        var info = data.Saints[saint];
        var least = Saints.ChanceOf(info, virtue, favor < info.MinFavor ? 0 : info.MinFavor);
        var most = Saints.ChanceOf(info, virtue, Math.Min(info.MaxFavor, favor));
        return (text.Text(GameText.Format(SuccessLine, Math.Clamp(least, 0, 99))), text.Text(GameText.Format(SuccessLine, Math.Clamp(most, 0, 99))));
    }
}
