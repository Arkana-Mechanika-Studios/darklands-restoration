using System.Globalization;
using Darklands.Content;
using Darklands.Content.Formats.Text;
using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation.Graphics;
using Darklands.Presentation.Views;

namespace Darklands.Presentation;

/// <summary>
/// The translation pack's check (docs/LOCALISATION.md, L-7w): what in a pack the game cannot use or show as the translator meant —
/// a Fluent error, an id no text has, a variable the screen does not give, a card text whose options or passages are not the
/// original's, a character the font lacks, and a text wider than its box (measured in the font it is drawn in) or a card text
/// that runs past the foot of the card's window.
/// </summary>
// Not in the original: the 1.1 translation packs. The fonts are the original's until font packs (L-6b) give a pack its own.
public static class LanguagePackCheck
{
    /// <summary>How bad a finding is: the pack's text is not used (<see cref="Error"/>), it does not fit (<see cref="Overflow"/>), or a note.</summary>
    public enum Severity
    {
        Error,
        Overflow,
        Note,
    }

    /// <summary>One finding: its severity, where (the file and line of the pack), the message id and what is wrong.</summary>
    public sealed record Finding(Severity Severity, string Where, string Id, string Message)
    {
        public override string ToString() =>
            $"{Where}: {Severity.ToString().ToLowerInvariant()}: {(Id.Length > 0 ? Id + ": " : "")}{Message}";
    }

    /// <summary>
    /// The findings for <paramref name="pack"/> against the <paramref name="template"/> of the player's game (its texts and keys) and the
    /// <paramref name="boxes"/> the screens drew; <paramref name="font"/> gives the painter of a font slot (default: the game's fonts).
    /// </summary>
    public static IReadOnlyList<Finding> Run(LanguagePack pack, GameAssets assets, IReadOnlyList<TranslatorTemplate.Message> template,
        IReadOnlyList<TextBox> boxes, Func<int, TextPainter>? font = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(boxes);
        var painters = new Dictionary<int, TextPainter>();
        var findings = new List<Finding>();
        // the pack's own fonts (fonts/slotN.json): a text of their slot is measured in them
        var packFonts = FontPack.Load(pack.Folder, problem => findings.Add(new Finding(Severity.Error, FontPack.Folder, "", problem)));
        // its own capitals (capitals/*.png): a card text is laid out beside the picture its first letter takes
        var capitals = PackCapitals.Load(pack.Folder, assets);
        foreach (var problem in capitals.Problems)
        {
            findings.Add(new Finding(Severity.Error, PackCapitals.Folder, "", problem));
        }
        TextPainter Painter(int slot) => painters.TryGetValue(slot, out var p)
            ? p
            : painters[slot] = font?.Invoke(slot) ?? new TextPainter(assets.Font(slot))
            {
                PackFont = packFonts.GetValueOrDefault(slot),
                BreakAfter = LineBreaks.For(pack.Language),
                Capitals = capitals.Letters.Count > 0 ? capitals.Get : null,
            };
        foreach (var problem in pack.Problems)
        {
            findings.Add(new Finding(Severity.Error, problem.Line > 0 ? $"{problem.Source}:{problem.Line}" : problem.Source, "", problem.Message));
        }
        var byId = template.ToDictionary(m => m.Id, StringComparer.Ordinal);
        // the fixed columns' boxes for the keys the given boxes lack (ColumnBoxes: the formulae's short names)
        var box = ColumnBoxes.With(boxes, assets).ToDictionary(b => b.Key, StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        // the texts of the age column when the pack moves it (plan 16a): measured where the column puts them (CheckAgeColumn), not at
        //   the original's place
        var inMovedColumn = pack.Layouts.GetValueOrDefault(CharacterSheetScreen.ScreenId)?.ContainsKey("age.column") == true
            ? CharacterSheetScreen.AgeBox.ColumnKeys.ToHashSet(StringComparer.Ordinal)
            : [];
        foreach (var (file, message) in pack.Messages)
        {
            var where = $"{file.Replace('\\', '/')}:{message.Line}";
            void Add(Severity s, string what) => findings.Add(new Finding(s, where, message.Id, what));
            if (!seen.Add(message.Id))
            {
                continue;
            }
            if (message.Id.StartsWith(LanguagePack.VariablePrefix, StringComparison.Ordinal))
            {
                // a pack's own card-text variable: a name of letters and digits, chosen by $sex only
                if (!pack.Variables.Contains(message.Id[LanguagePack.VariablePrefix.Length..]))
                {
                    Add(Severity.Error, "a variable's name is letters and digits only (var-him1): it is not used");
                }
                else if (message.Variables.Except(["sex"]).Any())
                {
                    Add(Severity.Error, $"a variable may only use $sex (female or male), not {string.Join(", ", message.Variables.Except(["sex"]).Select(v => "$" + v))}");
                }
                continue;
            }
            if (!byId.TryGetValue(message.Id, out var english))
            {
                Add(Severity.Error, "no text of the game has this id (a typing mistake, or a text not translatable yet): it is not used");
                continue;
            }
            // a name argument's forms ($arg0_acc, $arg0_gender: Core.DataName) go with the argument
            foreach (var extra in message.Variables.Except(english.Variables).Where(v => !IsNameForm(v, english.Variables)).Order(StringComparer.Ordinal))
            {
                Add(Severity.Error, $"uses ${extra}, which the screen does not give (it has {Names(english.Variables)})");
            }
            foreach (var missing in english.Variables.Except(message.Variables).Order(StringComparer.Ordinal))
            {
                Add(Severity.Note, $"does not use ${missing}");
            }
            if (english.Key.StartsWith("msg:", StringComparison.Ordinal))
            {
                CheckCardText(pack, assets, english.Key, Painter(3), Add);
                continue;
            }
            var arguments = box.GetValueOrDefault(english.Key)?.Arguments?.ToDictionary(a => a.Key, a => (object?)a.Value, StringComparer.Ordinal)
                ?? english.Variables.ToDictionary(v => v, v => (object?)"0", StringComparer.Ordinal);
            var words = Darklands.Core.TextCodes.FromTags(pack.Localizer.Get(english.Key, arguments));
            if (DescriptionBoxes.Of(english.Key) is { Count: > 0 } described)
            {
                // a description of the data files (1.1.3): a word-wrapped column, measured as the screen lays it out, to its foot
                CheckDescription(words, described, Painter, Add);
                continue;
            }
            var b = box.GetValueOrDefault(english.Key);
            // a city's description is drawn in the card texts that show $PlaceDesc (the card window's font)
            var painter = Painter(DescriptionBoxes.IsCityDescription(english.Key) ? 3 : b is { Font: > 0 } ? b.Font : 1);
            if (Unshowable(Darklands.Core.TextCodes.OfText(words), painter) is { Length: > 0 } lacking)
            {
                Add(Severity.Error, $"the font has no {lacking}: drawn as '?' (a font pack can add letters)");
            }
            if (english.HotKeys.Count > 0)
            {
                // every menu of these texts tests its keys in the code (the hot key's letter is fixed): the coloured letters must stay
                var keys = Darklands.Core.TextCodes.HotKeys(words);
                if (!keys.SequenceEqual(english.HotKeys, StringComparer.OrdinalIgnoreCase))
                {
                    Add(Severity.Error, $"its coloured hot keys ({Quoted(keys)}) are not the English's ({Quoted(english.HotKeys)}): the menu's keys are " +
                        "fixed in the code, so keep those letters coloured (<c12>M</c>)");
                }
            }
            if (b is { Room: >= 0 } && pack.Layouts.Values.Select(s => s.GetValueOrDefault(english.Key)).FirstOrDefault(l => l is not null) is { } layout)
            {
                // the pack's layout of the text (interface/layout.json): its font, its width (else the room left after its move), its lines
                var laidPainter = layout.Font is >= 1 and <= 3 ? Painter(layout.Font) : painter;
                var room = layout.Width ?? b.Room - ((layout.X ?? b.X ?? 0) - (b.X ?? 0));
                var lines = laidPainter.Wrap(words, room, Math.Max(1, layout.Lines));
                var widest = lines.Max(laidPainter.Measure);
                if (widest > room)
                {
                    Add(Severity.Overflow, string.Create(CultureInfo.InvariantCulture,
                        $"{widest} px wide on {lines.Count} line(s) of its layout, {room} px of room (the English {b.English} px)"));
                }
            }
            else if (b is { Room: >= 0 } && !inMovedColumn.Contains(english.Key))
            {
                var width = painter.Measure(words);
                if (width > b.Room)
                {
                    Add(Severity.Overflow, string.Create(CultureInfo.InvariantCulture,
                        $"{width} px wide, {b.Room} px of room ({(b.Windowed ? "cut at the window's edge" : "runs off the screen")}; the English {b.English} px)"));
                }
            }
        }
        // the settings screen's confirmation about a game's rules: a box that grows to its lines, up to the page (plan: the translator sees a
        //   text that does not fit before it ships)
        CheckConfirmation(pack, byId, Painter(3), Painter(1), findings);
        // the pack's layouts themselves: moves, lines, fonts, widths past the room, off the screen, over another text
        var idOf = template.GroupBy(m => m.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
        // a language pack's limits (LayoutProfile.LanguagePack: the room the text had, 16 px, 1-3 lines)
        // its fonts' layout lines (plan 16a): the screens' rows for the texts of a slot, no row of a pack's list lower than slot 1's
        var layoutLines = FontPack.LayoutLines(pack.Folder, problem => findings.Add(new Finding(Severity.Error, FontPack.Folder, "", problem)));
        var line = packFonts.ContainsKey(1) ? layoutLines.GetValueOrDefault(1) : 0;
        // and the columns and lists the screens open to language packs (ScreenLayouts.OpenSlots: moved, their cells, a list's rows)
        foreach (var (screen, key, problem) in SlotLayouts.Validate(pack.Layouts, box, LayoutProfile.LanguagePack, Painter(1).LineHeight,
            ScreenLayouts.OpenSlots, Math.Max(1, line)))
        {
            findings.Add(new Finding(problem.StartsWith(SlotLayouts.MayCover, StringComparison.Ordinal) ? Severity.Overflow : Severity.Error,
                SlotLayouts.FileName, idOf.GetValueOrDefault(key, key), $"{screen}: {problem}"));
        }
        foreach (var (screen, what, rows, height) in ScreenLayouts.RowBudgets)
        {
            if (line > 8 && rows * line > height)
            {
                findings.Add(new Finding(Severity.Overflow, FontPack.Folder, "", string.Create(CultureInfo.InvariantCulture,
                    $"{screen}: {what}: {rows} rows of {line} px (slot 1's layout line) need {rows * line} px, the room is {height} px: they overlap (a line of at most {height / rows} fits)")));
            }
        }
        CheckAgeColumn(pack, template, Painter(1), findings);
        return findings;
    }

    // the ids of the confirmation's paragraphs (SettingsModel.Confirm): the question, what is kept, then the lines of one direction, the copy
    private static readonly string[] ConfirmationBase = [SettingsTexts.RulesQuestion, SettingsTexts.RulesKeepsEffects, SettingsTexts.RulesKeepsState];

    /// <summary>
    /// The settings screen's confirmation for switching a game's rules, as the pack words it (its other texts in English): laid out as the
    /// screen lays it out (<see cref="QuestionLayout"/>) for the two longest directions, to Fixed or Restored from Original (the standings
    /// line) and back (the line about effects that may stop). The box grows to hold the lines; a text that makes the screen shrink it
    /// (the small font and tight lines) is a note, and one that does not fit even so (a line would be left out) an overflow.
    /// </summary>
    private static void CheckConfirmation(LanguagePack pack, IReadOnlyDictionary<string, TranslatorTemplate.Message> byId, TextPainter title, TextPainter body, List<Finding> findings)
    {
        var translated = pack.Messages.Select(m => m.Message.Id).Where(id => id.StartsWith("id-rw-settings-rules-game-", StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        if (translated.Count == 0)
        {
            return;
        }
        string Words(string id, params (string, object)[] arguments)
        {
            var english = Darklands.Content.Formats.Text.Strings.OriginalMessageText.OwnWords(Darklands.Core.GameText.Of(id, arguments))!;
            // the pack and the template name a text by its Fluent id (id-rw-settings-rules-game-copy)
            var fluent = KeyMangling.ToFluentId(id);
            if (!translated.Contains(fluent) || !byId.TryGetValue(fluent, out var message))
            {
                return english;
            }
            return Darklands.Core.TextCodes.FromTags(pack.Localizer.Get(message.Key, arguments.ToDictionary(a => a.Item1, a => (object?)a.Item2, StringComparer.Ordinal)));
        }
        var rules = ("rules", (object)"Restored");
        string[][] directions =
        [
            [Words(SettingsTexts.RulesQuestion, rules), Words(SettingsTexts.RulesKeepsEffects), Words(SettingsTexts.RulesKeepsState), Words(SettingsTexts.RulesStandings), Words(SettingsTexts.RulesCopy)],
            [Words(SettingsTexts.RulesQuestion, rules), Words(SettingsTexts.RulesKeepsEffects), Words(SettingsTexts.RulesKeepsState), Words(SettingsTexts.RulesGoingBack), Words(SettingsTexts.RulesCopy)],
        ];
        foreach (var paragraphs in directions)
        {
            var layout = QuestionLayout.Of(paragraphs, title, body, refused: false);
            var where = $"{SettingsLayout.Screen}: confirmation";
            if (layout.Hidden > 0)
            {
                findings.Add(new Finding(Severity.Overflow, where, SettingsTexts.RulesQuestion, string.Create(CultureInfo.InvariantCulture,
                    $"the confirmation for switching a game's rules does not fit the page even at the smallest size: {layout.Hidden} line(s) would be left out (it ends with an ellipsis); shorten the texts of rw.settings.rules-game")));
            }
            else if (layout.Compact)
            {
                findings.Add(new Finding(Severity.Note, where, SettingsTexts.RulesQuestion, string.Create(CultureInfo.InvariantCulture,
                    $"the confirmation for switching a game's rules is too long for its box at the normal size: it is shown in the small font ({layout.Lines.Count} lines in {layout.Height} px)")));
            }
        }
    }

    /// <summary>
    /// Plan 16a, GitHub issue 5: the sheet's age box, measured in the pack's font. The label, the age ("99") and "(F)" / "(M)", where
    /// the age column (the pack's interface/layout.json, else the original's place) puts them, must each end before the next starts,
    /// and the last inside the box.
    /// </summary>
    private static void CheckAgeColumn(LanguagePack pack, IReadOnlyList<TranslatorTemplate.Message> template, TextPainter painter, List<Finding> findings)
    {
        var age = AgeColumnAsLaidOut(pack, template, painter);
        void Add(string what) => findings.Add(new Finding(Severity.Overflow, SlotLayouts.FileName, "", $"{CharacterSheetScreen.ScreenId}: age.column: {what}"));
        if (age.LabelEnd > age.AgeX)
        {
            Add($"the label ends at x {age.LabelEnd}, the age starts at {age.AgeX}: move the column right or shorten the label");
        }
        if (age.AgeEnd > age.SexX)
        {
            Add($"the age (\"99\") ends at x {age.AgeEnd}, \"(F)\" / \"(M)\" starts at {age.SexX}: give the sex cell more room");
        }
        if (age.SexEnd > age.Right)
        {
            Add($"\"(F)\" / \"(M)\" ends at x {age.SexEnd}, the box at {age.Right}: move the column left or tighten its cells");
        }
    }

    /// <summary>Where the age box's texts start and end in the pack's font (plan 16a): the label, the age, the sex mark and the box's edge.</summary>
    private readonly record struct AgeColumnPlaces(int LabelEnd, int AgeX, int AgeEnd, int SexX, int SexEnd, int Right);

    // the age box's texts placed by the age column (the pack's move and cells, else the original's) and measured in the pack's font
    private static AgeColumnPlaces AgeColumnAsLaidOut(LanguagePack pack, IReadOnlyList<TranslatorTemplate.Message> template, TextPainter painter)
    {
        var column = CharacterSheetScreen.DeclaredSlots.First(s => s.Name == "age.column").Layout;
        var packEntry = pack.Layouts.GetValueOrDefault(CharacterSheetScreen.ScreenId)?.GetValueOrDefault("age.column");
        var box = CharacterSheetScreen.AgeBox;
        var columnX = packEntry?.X ?? column.X ?? 0;
        int Width(string key) => MeasuredAtNinetyNine(pack, template, painter, key);
        var ageX = columnX + CharacterSheetScreen.CellOffset(column, packEntry, "age");
        var sexX = columnX + CharacterSheetScreen.CellOffset(column, packEntry, "sex");
        var sexWidth = Math.Max(Width(box.MaleKey), Width(box.FemaleKey));
        return new AgeColumnPlaces(box.LabelX + Width(box.LabelKey), ageX, ageX + Width(box.AgeKey), sexX, sexX + sexWidth, box.Right);
    }

    // a text's width in the painter's font as the pack words it, each of its numbers at "99" (the widest an age is); a text the pack
    // has not translated yet is measured as the game shows it, in the template's English (not by its key, which the pack's
    // localizer gives back when the check has no original table: it made false overflows while the translator was half way)
    private static int MeasuredAtNinetyNine(LanguagePack pack, IReadOnlyList<TranslatorTemplate.Message> template, TextPainter painter, string key)
    {
        var english = template.FirstOrDefault(m => m.Key == key);
        var arguments = english?.Variables.ToDictionary(v => v, v => (object?)"99", StringComparer.Ordinal) ?? [];
        var text = english is not null && !pack.Localizer.IsTranslated(key)
            ? EnglishOf(english, arguments)
            : pack.Localizer.Get(key, arguments);
        return painter.Measure(Darklands.Core.TextCodes.FromTags(text));
    }

    /// <summary>
    /// The template's English for <paramref name="english"/> with <paramref name="arguments"/>, formatted as the game formats a pack's
    /// text (the template is Fluent source, as a pack is).
    /// </summary>
    public static string EnglishOf(TranslatorTemplate.Message english, IReadOnlyDictionary<string, object?> arguments)
    {
        ArgumentNullException.ThrowIfNull(english);
        ArgumentNullException.ThrowIfNull(arguments);
        var localizer = new FluentLocalizer(TranslatorTemplate.Language, OriginalTable.Empty);
        var separator = english.Value.StartsWith('\n') ? "" : " ";
        localizer.AddOverlay(english.File, $"{english.Id} ={separator}{english.Value}\n");
        return localizer.Get(english.Key, arguments);
    }

    private static string Names(IReadOnlySet<string> variables) =>
        variables.Count == 0 ? "none" : string.Join(", ", variables.Order(StringComparer.Ordinal).Select(v => "$" + v));

    private static string Quoted(IReadOnlyList<string> keys) => keys.Count == 0 ? "none" : string.Join(", ", keys.Select(k => "'" + k + "'"));

    /// <summary>Whether <paramref name="variable"/> is a form of one of <paramref name="given"/> (<c>arg0_acc</c> of <c>arg0</c>).</summary>
    // Not in the original: the 1.1 translations (the data files' names in sentences).
    public static bool IsNameForm(string variable, IReadOnlySet<string> given)
    {
        ArgumentNullException.ThrowIfNull(variable);
        ArgumentNullException.ThrowIfNull(given);
        var cut = variable.LastIndexOf('_');
        return cut > 0 && given.Contains(variable[..cut]) && Darklands.Core.DataName.Attributes.Contains(variable[(cut + 1)..]);
    }

    /// <summary>The letters of a text the painter's font has no glyph for (the game's font: those its bytes cannot hold), once each, quoted.</summary>
    public static string Unshowable(int[] codes, TextPainter painter)
    {
        var lacking = new List<int>();
        foreach (var code in codes)
        {
            if (code > ' ' && !Darklands.Core.TextCodes.IsColour(code) && !painter.CodeFont.Has(code) && !lacking.Contains(code))
            {
                lacking.Add(code);
            }
        }
        return string.Join(" ", lacking.Select(c => "'" + char.ConvertFromUtf32(c) + "'"));
    }

    private static void CheckCardText(LanguagePack pack, GameAssets assets, string key, TextPainter painter, Action<Severity, string> add)
    {
        var hash = key.IndexOf('#', StringComparison.Ordinal);
        var block = assets.Messages(key[4..hash]).Blocks[int.Parse(key.AsSpan(hash + 1), CultureInfo.InvariantCulture)];
        var translation = pack.Localizer.Get(key);
        if (CardTextForm.Check(translation, block.Text, pack.Variables) is { } problem)
        {
            add(Severity.Error, problem + ": the original text is shown");
            return;
        }
        // by codes, as the card screen lays a translation out when it needs the Unicode path (the same loop as the bytes')
        var codes = CardTextForm.ToCodes(translation, out _)!;
        if (Unshowable(codes, painter) is { Length: > 0 } lacking)
        {
            add(Severity.Error, $"the font has no {lacking}: drawn as '?' (a font pack can add letters)");
        }
        // its first letter with no decorated capital (none of the game's, of its Latin look-alike, nor the pack's): drawn in a box
        if (codes.Length > 0 && codes[0] is var first and > 0x7F and <= 0xFFFF && char.IsUpper((char)first) && Fonts.PixelFontBuilder.DropCapOf(first) == 0
            && painter.Capitals?.Invoke(first) is null)
        {
            add(Severity.Note, $"starts with '{char.ConvertFromUtf32(first)}', which has no decorated capital: drawn as the letter in a box " +
                $"(a pack's own picture: {PackCapitals.Folder}/{PackCapitals.FileNameOf(first)})");
        }
        var bottom = CardScreen.TextArea.Y + CardScreen.TextArea.Height;
        var english = Foot(assets, painter, block, Darklands.Core.TextCodes.OfBytes(block.Text));
        var translated = Foot(assets, painter, block, codes);
        if (translated >= bottom && translated > english)
        {
            // a text in pages (CardPaging: the game shows a pack's long text so) is a note; one that cannot be paged (its option lines
            //   alone do not fit, or a word is wider than the column) runs past the foot
            var conditions = Enumerable.Repeat(true, 32).ToList();
            if (Graphics.CardPaging.ForBlock(painter, block, codes, conditions, [], letter => DropCaps.Get(assets, letter)) is { } paging)
            {
                add(Severity.Note, string.Create(CultureInfo.InvariantCulture,
                    $"laid out in {paging.Pages.Count} pages (every passage shown, the $Names as written): the game shows it page by page"));
            }
            else
            {
                add(Severity.Overflow, string.Create(CultureInfo.InvariantCulture,
                    $"runs past the foot of the card's window (every passage shown, the $Names as written; the English ends at row {english})"));
            }
        }
    }

    // a description's boxes (DescriptionBoxes): the letters its font lacks, and the text laid out in each box: past the foot (where
    //   the screen draws something else or its page ends) and lower than the English is an overflow
    private static void CheckDescription(string words, IReadOnlyList<DescriptionBoxes.Box> boxes, Func<int, TextPainter> painter,
        Action<Severity, string> add)
    {
        var codes = Darklands.Core.TextCodes.OfText(words);
        foreach (var slot in boxes.Select(b => b.Font).Distinct())
        {
            if (Unshowable(codes, painter(slot)) is { Length: > 0 } lacking)
            {
                add(Severity.Error, $"the font has no {lacking}: drawn as '?' (a font pack can add letters)");
            }
        }
        foreach (var b in boxes)
        {
            var p = painter(b.Font);
            var bottom = DescriptionBoxes.Bottom(b, p, codes);
            if (bottom >= b.Foot)
            {
                var lines = (bottom - b.Y) / b.Step(p) + 1;
                add(Severity.Overflow, string.Create(CultureInfo.InvariantCulture,
                    $"runs past the foot of its box {b.Where} ({lines} lines of {b.Width} px; the box holds {b.Lines(p)})"));
            }
        }
    }

    // the lowest row a block's text reaches, laid out as the card screen does with every passage shown and every option line enabled
    private static int Foot(GameAssets assets, TextPainter painter, MessageBlock block, int[] text)
    {
        var canvas = new Canvas(new Screen());
        new CardTextLayout(painter).Draw(canvas, text, CardScreen.WindowX + block.X + 5, block.Y + 5, block.Width - 10, new CardTextLayout.Settings
        {
            Conditions = Enumerable.Repeat(true, 32).ToList(),
            Color = 15,
            OptionColor = 15,
            DropCap = letter => DropCaps.Get(assets, letter),
        });
        var pixels = canvas.Screen.Pixels;
        for (var y = Screen.Height - 1; y >= 0; y--)
        {
            for (var x = 0; x < Screen.Width; x++)
            {
                if (pixels[y * Screen.Width + x] != 0)
                {
                    return y;
                }
            }
        }
        return 0;
    }
}
