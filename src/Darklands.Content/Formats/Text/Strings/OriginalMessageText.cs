using System.Globalization;
using Darklands.Content.Formats.Exe;
using Darklands.Core;

namespace Darklands.Content.Formats.Text.Strings;

/// <summary>
/// A rule's <see cref="GameMessage"/> or a card's <see cref="GameText"/> in the original's words, read from the player's
/// DARKLAND.EXE: the original-language source of the game's texts, beside <see cref="OriginalTextExtractor"/> (an <c>exe:DS:offset</c>
/// or <c>exe:290E:offset</c> id is the string there; a built sentence is put together from the EXE's pieces as the original does).
/// The rewrite's own notices (<c>id:rw.*</c>) are its own English. Only the presentation asks it (the game carries ids: the L-0
/// architecture test); the localiser takes its place in front of the screens with the language setting.
/// </summary>
public sealed class OriginalMessageText(DarklandsExecutable exe)
{
    private readonly OriginalWords _words = new(exe);

    // orig: raise-skill-by R029+0x02EA and ability-change-notice R021+0x0080: the skill's name (the far table 290E:2137, OriginalWords.SkillNames), " changed from " (DS:26BE), the old
    //   value, " to " (DS:26CD), the new value, in text-bank-buffer (DS:9085)
    private const int ChangedFrom = 0x26BE;
    private const int To = 0x26CD;

    // orig: chance-line R029+0x5B62: "Chance of success is " (DS:27CD), the low value, " to " (DS:27E5), the high value; a value is "N%" at
    //   Basic, else grade-words[v / 20]
    private const int ChanceOfSuccessIs = 0x27CD;
    private const int ChanceTo = 0x27E5;

    // orig: the Shift hint R043+0x27E6: "The chance of success is " (DS:5284), then "N%" (Basic) or a grade word, "hopeless" (DS:52A0) for 0
    private const int TheChanceOfSuccessIs = 0x5284;
    private const int Hopeless = 0x52A0;

    private const int MaxLength = 200;

    // The rewrite's own notices (no original text: the screens a test host does not have, the dispatcher's and mod cards' notices).
    private static readonly Dictionary<string, Func<GameText, string>> Own = new(StringComparer.Ordinal)
    {
        [GameTextIds.TradingUnavailable] = t => $"{t.Word("name")}: trading is not available here.",
        [GameTextIds.CampUnavailable] = _ => "Camping is not available here.",
        [GameTextIds.AlchemyUnavailable] = _ => "Alchemy is not available here.",
        [GameTextIds.ItemStoreUnavailable] = _ => "The item store is not available here.",
        [GameTextIds.CharacterSheetUnavailable] = _ => "The character sheet is not available here.",
        [GameTextIds.PartyInfoUnavailable] = _ => "Party information is not available here.",
        [GameTextIds.LootUnavailable] = _ => "Loot is not available here.",
        [GameTextIds.BattleUnavailable] = _ => "Battles are not available here: you win.",
        [GameTextIds.CardNotInTable] = t => $"Card {t.Word("number")} is not in the card table.",
        [GameTextIds.CardHasNoScript] = t => $"{t.Word("name")} has no script.",
        [GameTextIds.ModCardGoesRound] = t => $"{t.Word("name")} goes round in circles: back to the card before.",
        ["id:rw.notice.and-more"] = t => $"... and {t.Word("count")} more",
        // the load's refusals and the missing mods' notice (DarklandsGame), one box a line
        ["id:rw.save.damaged.1"] = _ => "This saved game is damaged and cannot be loaded.",
        // the item store's refused Put (Storing.NoRoomMessage, the data-safety fix FixCacheStoreLimit): own text
        ["id:rw.store.no-room"] = _ => Darklands.Core.Rules.Storing.NoRoomMessage,
        ["id:rw.save.impossible.1"] = _ => "This saved game holds values no game can have",
        ["id:rw.save.impossible.2"] = _ => "and cannot be loaded.",
        ["id:rw.notice.press-a-key"] = _ => "Press a key.",
        ["id:rw.card.more"] = _ => "(more ...)",
        ["id:rw.save.mods-missing.one"] = _ => "This game was saved with the mod",
        ["id:rw.save.mods-missing.many"] = _ => "This game was saved with the mods",
        ["id:rw.save.mods-missing.more"] = t => $"and {t.Word("count")} more",
        ["id:rw.save.mods-missing.one-end.1"] = _ => "which is not loaded now. It goes on",
        ["id:rw.save.mods-missing.one-end.2"] = _ => "without it. Press a key.",
        ["id:rw.save.mods-missing.many-end.1"] = _ => "which are not loaded now. It goes on",
        ["id:rw.save.mods-missing.many-end.2"] = _ => "without them. Press a key.",
        ["id:rw.save.mods-places.one"] = _ => "This game was started without the",
        ["id:rw.save.mods-places.many"] = _ => "This game was started without the",
        ["id:rw.save.mods-places.one-end.1"] = _ => "places of this mod. It keeps",
        ["id:rw.save.mods-places.many-end.1"] = _ => "places of these mods. It keeps",
        ["id:rw.save.mods-places.end.2"] = _ => "its own places. Press a key.",
        ["id:rw.save.mods-changed.one"] = _ => "This game was saved with another",
        ["id:rw.save.mods-changed.many"] = _ => "This game was saved with other",
        ["id:rw.save.mods-changed.one-end.1"] = _ => "version of this mod. It goes on",
        ["id:rw.save.mods-changed.one-end.2"] = _ => "with it as it is. Press a key.",
        ["id:rw.save.mods-changed.many-end.1"] = _ => "versions of these mods. It goes on",
        ["id:rw.save.mods-changed.many-end.2"] = _ => "with them as they are. Press a key.",
        ["id:rw.save.rules-kept.1"] = _ => "This game keeps the rules it was",
        ["id:rw.save.rules-kept.2"] = t => $"started with: {t.Word("rules")}.",
        // a saved game whose rules record cannot be read (RulesRecord: damaged, or of a newer version): it plays Original
        ["id:rw.save.rules-unreadable.1"] = _ => "This game's rules cannot be read;",
        ["id:rw.save.rules-unreadable.2"] = t => $"it is played with: {t.Word("rules")}.",
        // a saved game whose rules record turns on switches this version does not have (a newer version's): it goes on without them
        ["id:rw.save.rules-unknown.1"] = _ => "This game was saved with rules",
        ["id:rw.save.rules-unknown.2"] = _ => "this version does not have. It goes",
        ["id:rw.save.rules-unknown.3"] = _ => "on without them. Press a key.",
        // the load screen's comfort list (the Interface switch on Comfort): the real date and time a game was saved, short in the list
        //   (day, month: its number and its English short name, time) and whole under the buttons
        ["id:rw.save.list.saved-short"] = t => $"{t.Word("day")} {t.Word("monthName")} {t.Word("time")}",
        ["id:rw.save.list.saved-at"] = t => $"{t.Word("date")} {t.Word("time")}",
        ["id:rw.save.list.saved"] = _ => "Saved on",
        // the monastery's tutors in Fixed (FixTeacherFeeTold; Monastery_CityM00): the page's heading, and one tutor's line ($skill, $fee: the
        //   skill's name and the fee in the money words of $Money1)
        [GameTextIds.TutorFees] = _ => "Each tutor asks his own fee:",
        [GameTextIds.TutorFee] = t => $"{t.Word("skill")}, {t.Word("fee")} a day",
        // the money words a card's $Money fills an amount with, in a translation (Darklands.Presentation.MoneyWords; the game without a
        //   pack writes Money.ToString, these same words): a coin with its count ($count, a number for the plural; $amount, written with
        //   separators), and the joins of two and three parts
        // the settings screen (1.2; Darklands.Presentation.Views.SettingsView, SettingsTexts): its title, rows, values and notes
        ["id:rw.settings.title"] = _ => "Settings",
        ["id:rw.settings.close"] = _ => "Close",
        ["id:rw.settings.menu"] = _ => "Settings",
        ["id:rw.settings.applies.at-once"] = _ => "Changes at once.",
        ["id:rw.settings.applies.new-games"] = _ => "For new games. The game being played keeps its rules: see Rules for this game.",
        ["id:rw.settings.applies.this-game"] = _ => "Changes this game, after you confirm. A copy is kept first.",
        ["id:rw.settings.applies.next-start"] = _ => "At the next start of the program.",
        ["id:rw.settings.fixed-by"] = t => $"Set by {t.Word("by")} at the start: it cannot change here.",
        ["id:rw.settings.keys"] = _ => "Up/Down: row. Left/Right: change. Esc: close.",
        ["id:rw.settings.row.filter"] = _ => "Picture",
        ["id:rw.settings.row.window"] = _ => "Window size",
        ["id:rw.settings.row.fullscreen"] = _ => "Full screen",
        ["id:rw.settings.row.curvature"] = _ => "CRT curvature",
        ["id:rw.settings.row.interface"] = _ => "Interface",
        ["id:rw.settings.row.rules"] = _ => "Rules for new games",
        ["id:rw.settings.row.rules-game"] = _ => "Rules for this game",
        ["id:rw.settings.yes"] = _ => "Yes",
        ["id:rw.settings.no"] = _ => "No",
        // the row "Rules for this game": the question before the game's rules change (what stays), why it cannot change now, and the result
        ["id:rw.settings.rules-game.no-game"] = _ => "No game is being played.",
        ["id:rw.settings.rules-game.question"] = t => $"Switch this game to the {t.Word("rules")} rules?",
        ["id:rw.settings.rules-game.keeps-effects"] = _ => "Potion and saint effects already running keep working as they did.",
        ["id:rw.settings.rules-game.keeps-state"] = _ => "What the old rules already did to this game stays as it is: stats, items, quests.",
        ["id:rw.settings.rules-game.standings"] = _ => "The standings with the Fugger, the Medici and the Hanse start again at 0 (the original game never kept them).",
        ["id:rw.settings.rules-game.going-back"] = _ => "Effects the Fixed rules started, such as protections lasting a day, may stop working at once.",
        ["id:rw.settings.rules-game.copy"] = _ => "A copy of this game is kept first, in the folder rules-copies of your saved games. The game is then saved again as a new file.",
        ["id:rw.settings.rules-game.changed"] = t => $"This game now plays with the {t.Word("rules")} rules. Saved as {t.Word("file")}.",
        ["id:rw.settings.rules-game.not-changed"] = t => $"The rules were not changed: {t.Word("reason")}",
        ["id:rw.settings.rules-game.not-saved"] = t => $"This game now plays with the {t.Word("rules")} rules, but it could not be saved: {t.Word("reason")} Save it yourself.",
        ["id:rw.settings.rules-game.refused.battle"] = _ => "Not in a battle: finish the fight first.",
        ["id:rw.settings.rules-game.refused.saving"] = _ => "Not on this screen: the game cannot be saved here.",
        // a saved game whose rules differ from the ones chosen for new games: where to switch it (the settings screen's row)
        // the comments of the two saves a change of the game's rules writes (23 letters at most): the copy kept first, the game after
        ["id:rw.save.rules-copy-comment"] = _ => "Before rules changed",
        ["id:rw.save.rules-comment"] = _ => "Rules changed",
        ["id:rw.save.rules-switch.1"] = t => $"This game plays with the {t.Word("rules")} rules.",
        ["id:rw.save.rules-switch.2"] = t => $"To switch it to {t.Word("chosen")}, press Alt+T,",
        ["id:rw.save.rules-switch.3"] = _ => "then Rules for this game.",
        ["id:rw.settings.row.language"] = _ => "Language",
        ["id:rw.settings.row.fonts"] = _ => "Fonts",
        ["id:rw.settings.row.sound-card"] = _ => "Sound card",
        ["id:rw.settings.row.roms"] = _ => "Roland ROMs",
        ["id:rw.settings.row.audio-pack"] = _ => "Sound pack",
        ["id:rw.settings.row.soundfont"] = _ => "SoundFont",
        ["id:rw.settings.row.clean-drawing"] = _ => "Clean drawing",
        ["id:rw.settings.on"] = _ => "On",
        ["id:rw.settings.off"] = _ => "Off",
        ["id:rw.settings.none"] = _ => "None",
        ["id:rw.settings.default"] = _ => "Default",
        ["id:rw.settings.interface.classic"] = _ => "Classic",
        ["id:rw.settings.interface.comfort"] = _ => "Comfort",
        ["id:rw.settings.rules.original"] = _ => "Original",
        ["id:rw.settings.rules.fixed"] = _ => "Fixed",
        ["id:rw.settings.rules.restored"] = _ => "Restored",
        ["id:rw.settings.rules.custom-row"] = t => $"Custom ({t.Word("rules")})",
        ["id:rw.settings.rules-game.custom-note"] = t => $"{t.Word("count")} {(t.Word("count") == "1" ? "switch" : "switches")} set by hand (developer mode).",
        ["id:rw.settings.rules.custom"] = t => $"Custom ({t.Word("rules")}, {t.Word("count")} {(t.Word("count") == "1" ? "switch" : "switches")} set by hand)",
        ["id:rw.settings.fonts.original"] = _ => "Original",
        ["id:rw.settings.sound.as-set-up"] = _ => "As in the game's setup",
        ["id:rw.settings.sound.none"] = _ => "No sound",
        ["id:rw.settings.filter.sharp"] = _ => "Sharp",
        ["id:rw.settings.filter.even"] = _ => "Even",
        ["id:rw.settings.filter.soft"] = _ => "Soft",
        ["id:rw.settings.filter.softcrt"] = _ => "Soft CRT",
        ["id:rw.settings.filter.hq"] = _ => "HQ",
        ["id:rw.settings.filter.crt"] = _ => "CRT",
        ["id:rw.settings.filter.crtplus"] = _ => "CRT+",
        [GameTextIds.MoneyFlorins] = t => One(t) ? "1 florin" : $"{t.Word("amount")} florins",
        [GameTextIds.MoneyGroschen] = t => $"{t.Word("amount")} groschen",
        [GameTextIds.MoneyPfennigs] = t => One(t) ? "1 pfennig" : $"{t.Word("amount")} pfennigs",
        [GameTextIds.MoneyTwo] = t => $"{t.Word("a")} and {t.Word("b")}",
        [GameTextIds.MoneyThree] = t => $"{t.Word("a")}, {t.Word("b")} and {t.Word("c")}",
    };

    // a money text's count is one (its singular); a text asked without a count (the template: its plural form) is not
    private static bool One(GameText t) =>
        t.Args.TryGetValue("count", out var count) && Convert.ToString(count, System.Globalization.CultureInfo.InvariantCulture) == "1";

    // the translator's template of a coin's money text: its plural chosen by $count, so a pack's own plural forms use the variables the
    //   template has (the check holds a translation to the template's variables); the same words as Own's
    private static readonly Dictionary<string, string> OwnTemplates = new(StringComparer.Ordinal)
    {
        [GameTextIds.MoneyFlorins] = Plural("{ $amount } florin", "{ $amount } florins"),
        [GameTextIds.MoneyGroschen] = Plural(null, "{ $amount } groschen"),
        [GameTextIds.MoneyPfennigs] = Plural("{ $amount } pfennig", "{ $amount } pfennigs"),
    };

    private static string Plural(string? one, string other) =>
        "\n    { $count ->\n" + (one is null ? "" : "        [one] " + one + "\n") + "       *[other] " + other + "\n    }";

    /// <summary>The Fluent source the translator's template writes for one of the rewrite's own notices when its words choose a form by
    /// a variable (the money texts' plurals by <c>$count</c>); null when the template writes <see cref="OwnWords"/> as it is.</summary>
    public static string? OwnTemplate(string id) => OwnTemplates.GetValueOrDefault(id);

    /// <summary>The words of one of the rewrite's own notices (null for any other id): they need no EXE.</summary>
    public static string? OwnWords(GameText text) => text is not null && Own.TryGetValue(text.Id, out var own) ? own(text) : null;

    /// <summary>The ids of the rewrite's own notices (for tests: every one has words).</summary>
    public static IReadOnlyCollection<string> OwnIds => Own.Keys;

    /// <summary>The message's text; an id it does not know comes back as the id itself (never an empty string).</summary>
    public string Text(GameMessage message) => Text(new GameText(message.Id, message.Args));

    /// <summary>The text's words; <see cref="GameText.None"/> is "", an id it does not know comes back as the id itself.</summary>
    public string Text(GameText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        switch (text.Id)
        {
            case "":
                return "";
            case GameMessageIds.SkillChanged:
                return _words.Text(OriginalWords.SkillNames, text.Number("skill")) + exe.String(ChangedFrom) + Number(text, "from") +
                    exe.String(To) + Number(text, "to");
            case GameTextIds.ChanceRange:
                return exe.String(ChanceOfSuccessIs) + Chance(text, "low") + exe.String(ChanceTo) + Chance(text, "high");
            case GameTextIds.HintChance:
                var chance = text.Number("chance");
                return exe.String(TheChanceOfSuccessIs) + (text.Number("basic") != 0
                    ? Percent(chance)
                    : chance != 0 ? _words.GradeWord(chance / 20) : exe.String(Hopeless));
        }
        if (Own.TryGetValue(text.Id, out var own))
        {
            return own(text);
        }
        if (Exe(text.Id) is not { } words)
        {
            return text.Id;
        }
        // a format string of the original with its arguments "0", "1", ... (the screens' sprintf sentences): printed as the original prints it
        return text.Args.Count == 0 ? words : OriginalFormat.Format(words, Positional(text));
    }

    private static object[] Positional(GameText text)
    {
        var args = new object[text.Args.Count];
        for (var k = 0; k < args.Length; k++)
        {
            args[k] = text.Args.TryGetValue(k.ToString(CultureInfo.InvariantCulture), out var v)
                ? v
                : throw new ArgumentException($"{text.Id}: argument {k} missing (a format's arguments are \"0\", \"1\", ...)", nameof(text));
        }
        return args;
    }

    // exe:DS:XXXX or exe:SSSS:XXXX (a far segment, 290E): the zero-terminated string there
    private string? Exe(string id) => _words.ExeOrNull(id);

    // a value of chance-line: "N%" at Basic, else the grade word (the argument is then the word's index)
    private string Chance(GameText text, string name) =>
        text.Number("basic") != 0 ? Percent(text.Number(name)) : _words.GradeWord(text.Number(name));

    private static string Percent(int value) => value.ToString(CultureInfo.InvariantCulture) + "%";

    private static string Number(GameText text, string name) => text.Number(name).ToString(CultureInfo.InvariantCulture);
}
