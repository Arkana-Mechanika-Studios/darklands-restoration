using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation.Graphics;

namespace Darklands.Presentation;

/// <summary>
/// The card display: the card picture with its frame on the right, the party panel on the
/// left, card texts over the picture and option lines to choose from.
/// </summary>
// orig: the card engine draft (the byte-match summary counts 22 of its 28 functions as matching; R043 = the card engine overlay): card-run R043+0x0A9A (Show), card-text-block R043+0x0E40 (Text), card-option-lines R043+0x0F2A + R043+0x0F54 (the drawing of a block, Choose), card-choice-menu R043+0x1BD2 + card-mouse-handler R043+0x21D4 (Choose / Select), press-to-continue R043+0x32B6, R043+0x3376 (the frame), R043+0x1E82 (Redraw), R043+0x27E6 and R043+0x29D0 (side-window messages), hourglass-wait R043+0x3494 (PassTime); tests: none directly (CardSmokeTests use a scripted screen)
// C: the option menu with its item and saint pop-up boxes is in CardScreen.Menu.cs; the menu bar is GameUi's (MenuBar), reached from every wait.
public sealed partial class CardScreen(GameUi ui, Func<CardContext> context, PartyPanel panel) : ICardScreen
{
    /// <summary>The card window starts 60 pixels from the left, right of the party panel.</summary>
    // orig: gfx-rect-copy(screen-memory-pointer, 0x43, 6, 0xf5, 0xbc, card-text-window, 7, 6): the card window (DS:017C) is at screen x 0x3c = 60 and its text area at window (7, 6), 0xF5 x 0xBC
    public const int WindowX = 60;

    private const int TextAreaX = WindowX + 7;
    private const int TextAreaY = 6;
    private const int TextAreaWidth = 0xF5;
    private const int TextAreaHeight = 0xBC;

    /// <summary>The card's text area (the box of a card text: the translator's template and the pack check, L-7w).</summary>
    internal static (int X, int Y, int Width, int Height) TextArea => (TextAreaX, TextAreaY, TextAreaWidth, TextAreaHeight);

    /// <summary>Option lines are drawn as this colour by xor (colour word 0x380), invisible until the fade (see GreyThePicture).</summary>
    // orig: `if (color == 1) w->color = 0x380;` in text-paint-wrapped root 0265:0134 at the first option marker: colour 0x80, and bits 8..9 = 3 make the driver xor it in (TextMode)
    private const byte OptionColor = 0x80;

    private enum Mode
    {
        /// <summary>No text on the screen (DS:E898 = 0, or a plain text block).</summary>
        Text,

        /// <summary>An option list is shown, still waiting to be read (DS:E898 = 1).</summary>
        Options,

        /// <summary>The option list after the fade (DS:E898 = 2).</summary>
        OptionsFaded,
    }

    private readonly Canvas _canvas = ui.Canvas;
    private MessageFile? _messages;
    private SavedScreen? _picture;
    private string _pictureName = "";

    /// <summary>
    /// Whether the picture shown is a dark one, with white text: the game's pictures whose names start with x, and a mod's picture
    /// with "lightText". Such a picture fades toward dark and its option lines are white (GreyThePicture, FadePalette).
    /// </summary>
    private bool _darkPicture;

    /// <summary>card-title (DS:E3D4): the card the last <see cref="Show"/> or <see cref="NameTheCard"/> named; <see cref="_messages"/> may still be another card's.</summary>
    private string _cardName = "";

    /// <summary>image-buffer (DS:E3E3): the picture of the last <see cref="Show"/>, which <see cref="ShowPicture"/> does not change.</summary>
    private string _mainPicture = "";
    private byte _textColor;
    private Mode _mode = Mode.Text;
    private int _block = -1;
    private IReadOnlyList<OptionState> _options = [];

    // orig: card-run R043+0x0A9A (+ card-run-near R043+0x0BA0 for ShowPicture): image-paint-palette(1, "pics\\<pic>.pic") or, for an empty name, a fill of the whole screen with colour 0xFF; DS:EE59 = 15 for a name starting with 'x' else 0; party-panel-frame-set(0x100) and party-panel-row-set(0x100); text-bank-read(name) reads msgfiles\<name>.msg
    // DIVERGENCE: text-bank-read refuses a file of 6000 bytes or more with notice-box("<name>too large - <size>") (R029+0x5B40
    //   matched: text-paint(side-window, 10, 10, msg), getch(), exit-to-system()); a modding guard no game file reaches, not reproduced. The check is on the catalogue entry's size; the largest of the 420 message files in MSGFILES is 5991 bytes (test MessageFilesTests.NoMessageFileReachesMsgLoadsSizeLimit).
    // orig: the picture is drawn onto an off-screen page and shown at the first text (DS:EE55 = "picture not yet shown": the screen keeps the
    //   previous card until then): GameUi.HoldScreen until the first text, option list, a screen's wait (GameUi.Poll) or a battle
    // DIVERGENCE: with GameOptions.CleanDrawing (the Fixed and Classic + comfort presets) the new card's picture is shown at once.
    // C: DS:E959, the block a redraw draws again, is left over from the previous card in the original until the new card shows a text; here a new card starts without one.
    // C: card-run first appends its MEM.LOG line (R043+0x0000), whose lore level leaves the party query's results: PartyQueries.CardRunQuery
    public void Show(string cardName, string picture)
    {
        Core.Rules.PartyQueries.CardRunQuery(context().State);
        ShowCard(cardName, picture);
    }

    /// <summary>The card shown as card-run shows it, without card-run's MEM.LOG query (for the clean drawing's own loads).</summary>
    private void ShowCard(string cardName, string picture)
    {
        _cardName = cardName;
        if (!ui.Options.CleanDrawing)
        {
            ui.HoldScreen();
        }
        _messages = ui.Assets.Messages(cardName);
        _block = -1;
        _mode = Mode.Text;
        _mainPicture = picture;
        ShowPicture(picture);
    }

    // orig: card-run(card-title, image-buffer) R043+0x0A9A with image-buffer as the last card-run left it
    public void ShowWithTheLastPicture(string cardName) => Show(cardName, _mainPicture);

    // C: strcpy(card-title, name) and _fstrcpy(image-buffer, picture) with no card-run (R067+0x1ECE, R072+0x1494): the screen keeps the
    //   last card's picture and text-bank-file (DS:A895) the last card's texts; card-run-near(card-title, ..) (ShowPicture), the redraw R043+0x1E82
    //   and the card-run at the end of a battle load the named card's texts
    // DIVERGENCE: with GameOptions.CleanDrawing (the Fixed and Classic + comfort presets) the card is loaded and shown at once, with its own
    //   picture and texts (card-run R043+0x0A9A), not the previous card's screen and texts.
    public void NameTheCard(string cardName, string? picture)
    {
        if (ui.Options.CleanDrawing)
        {
            // C: no card-run here in the original, so no MEM.LOG query either (the game state stays as without clean drawing)
            ShowCard(cardName, picture ?? _mainPicture);
            return;
        }
        _cardName = cardName;
        if (picture is not null)
        {
            _mainPicture = picture;
        }
    }

    // orig: card-run(card-title, image-buffer) R043+0x0A9A: the named card's texts and its picture buffer
    // C: the last call of battle-driver R029+0x2278 (CardContext.RunBattle).
    // C: the block shown last and the menu state stay as they were (card-run does not touch DS:E959 or DS:E898).
    public void ReloadAfterBattle()
    {
        Core.Rules.PartyQueries.CardRunQuery(context().State);
        if (_cardName.Length == 0)
        {
            return;
        }
        _messages = ui.Assets.Messages(_cardName);
        // C: a card that never filled image-buffer here (it only drew pictures of its own) keeps its last picture
        ShowPicture(_mainPicture.Length > 0 ? _mainPicture : _pictureName);
    }

    // orig: R043+0x0A9A (150B:000A) again (thunk 09C0:1EA5) with the card's picture: the picture and the party column
    public void Reload()
    {
        Core.Rules.PartyQueries.CardRunQuery(context().State);
        ShowPicture(_pictureName);
    }

    // orig: card-run-near(card-title, pic) R043+0x0BA0: the picture, and text-bank-read(card-title): after a card that only named itself
    //   (NameTheCard) its own texts are loaded here
    public void ShowPicture(string picture)
    {
        LoadTheNamedTexts();
        _pictureName = picture;
        // DIVERGENCE: no original: a mod card's own picture (docs/MODS.md "Pictures"), drawn as the 320x200 picture the game makes from
        //   it (ModPictures); its text is black unless the card says "lightText". A picture that cannot be shown gives the card's
        //   fallback, one of the game's pictures. Classic never names one.
        Content.Formats.Graphics.Pic? modPicture = null;
        if (Simulation.Mods.ModFileNames.IsModName(picture))
        {
            modPicture = ui.ModPictures.Picture(picture);
            if (modPicture is null)
            {
                picture = ui.ModPictures.Find(picture)?.Fallback ?? "";
            }
        }
        _darkPicture = modPicture is not null ? ui.ModPictures.Find(_pictureName)?.LightText == true : picture.StartsWith('x');
        _textColor = _darkPicture ? Palette.White : Palette.Black;
        if (modPicture is not null)
        {
            _canvas.DrawPicture(modPicture);
        }
        else if (picture.Length > 0 && ui.Assets.PictureExists(picture))
        {
            _canvas.DrawPicture(ui.Assets.Picture(picture));
        }
        else
        {
            _canvas.Fill(0, 0, Canvas.Width, Canvas.Height, Palette.Blank);
        }
        panel.Draw(_canvas, context().State.Party);
        _picture = _canvas.SaveScreen();
        DrawFrame();
    }

    // orig: card-text-block(idx, how) R043+0x0E40: key-buffer-clear; DS:E959 = idx; how 0 or 2 restore the text area from the picture page and draw the
    // frame (28e6), how 1 (or more than 2) fill the text area with colour 0xFF first; then R043+0x0F54(card-text-window, idx, 0, how) draws the
    // block (colour 0 when how == 1 else DS:EE59), press-to-continue(), key-buffer-clear()
    public void Text(int block, TextFrame frame = TextFrame.OnPicture)
    {
        SkipPassedTexts();
        if (!Watching && PlannedText())
        {
            _block = block;
            return;
        }
        ui.FlushKeys();
        PrepareWindow(frame);
        _block = block;
        _mode = Mode.Text;
        DrawPages(block, frame == TextFrame.BlankPage ? Palette.Black : _textColor, [], frame);
        WaitToContinue();
        ui.FlushKeys();
    }

    // orig: card-option-lines(idx) R043+0x0F2A + 04c4 mode 1 (draw, press-to-continue, fade the picture and recolour the option lines) + card-choice-menu R043+0x1BD2 (key-buffer-clear, then the mouse / key loop)
    public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint = null) =>
        Choose(block, options, hint, null);

    // orig: card-choice-menu R043+0x1BD2 on the hotspot list DS:E96E the last text-paint-wrapped left (see ICardScreen.ChooseOnLastLayout)
    // C: the lines stay where that text put them; one is choosable when its option's state is enabled now. Nothing is drawn or faded.
    // DIVERGENCE: with no line to choose (a last text without option lines) the original's card-choice-menu waits for ever (only the menu bar
    // and the portraits answer); Select takes line 0 here, as it does for any empty option list.
    // C: after a choice in an item or saint box the layout is the box's (card-mouse-handler copied it there, R043+0x246B): a card that then calls
    // C: card-choice-menu without card-option-lines (0x7D, 0x109, 0x10B) works on the box's entries, at the places the box had (KeepTheBoxsLayout).
    public int ChooseOnLastLayout(IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint)
    {
        List<OptionArea> Enabled() => _lastAreas.Where(a => a.Option < options.Count && options[a.Option] == OptionState.Enabled).ToList();
        if ((Watching ? WatchedChoice(options, _lastAreas) : PlannedChoice(options)) is { } planned)
        {
            return planned;
        }
        ui.FlushKeys();
        _options = options;
        return Select(Enabled(), hint, popupHint, Enabled);
    }

    /// <summary>
    /// The developer's inspector's lines for frame point (<paramref name="x"/>, <paramref name="y"/>): the card last named, the text
    /// block last drawn and how (a text, its option lines before or after the fade), and the option line of the last layout there.
    /// The card is the one the game runs, also under another screen (a sheet opened from it).
    /// </summary>
    // Not in the original: a development aid (the dev-only inspector, step I-4). Reads only.
    public IReadOnlyList<string> Inspect(int x, int y)
    {
        if (_cardName.Length == 0)
        {
            return [];
        }
        var lines = new List<string> { "card " + _cardName + (_pictureName.Length == 0 ? "" : ", picture " + _pictureName) };
        if (_block >= 0)
        {
            lines.Add(System.FormattableString.Invariant($"text block {_block}") + _mode switch
            {
                Mode.Options => ", its option lines (before the fade)",
                Mode.OptionsFaded => ", its option lines",
                _ => "",
            });
        }
        if (x >= TextAreaX && x < TextAreaX + TextAreaWidth && _lastAreas.FirstOrDefault(a => a.Y <= y && y < a.Y + a.Height) is { } area)
        {
            var state = area.Option < _options.Count ? ", " + _options[area.Option] : "";
            lines.Add(System.FormattableString.Invariant($"option line {area.Option} ({area.Kind}{state})"));
        }
        return lines;
    }

    /// <summary>
    /// A translation pack's text of block <paramref name="block"/> of card <paramref name="card"/> (key <c>msg:$CARD#n</c>, written in
    /// <see cref="Content.Formats.Text.CardTextForm"/>), as block bytes, or as codes in <paramref name="codes"/> when it needs the
    /// Unicode path (a letter the game's bytes cannot hold, or the pack's own font for the card window); null to keep the original's:
    /// no pack, no such text, or one that does not keep the original's option lines, passages, $Names and code bytes
    /// (CardTextForm.Check; reported once).
    /// </summary>
    // Not in the original: the 1.1 translation packs (docs/LOCALISATION.md).
    private byte[]? TranslatedBlock(string card, int block, byte[] original, out int[]? codes)
    {
        codes = null;
        if (ui.Language is not { } pack)
        {
            return null;
        }
        string key;
        string translation;
        if (_messages?.Name == card && _messages.TextKeys is { } modKeys)
        {
            // a mod's card: its page's and option lines' own keys (ModTranslations)
            if (block >= modKeys.Count || ModBlock(pack, modKeys[block], original) is not { } modText)
            {
                return null;
            }
            key = modKeys[block][0];
            translation = modText;
        }
        else
        {
            key = System.FormattableString.Invariant($"msg:{card}#{block}");
            if (!pack.Localizer.IsTranslated(key))
            {
                return null;
            }
            translation = pack.Localizer.Get(key);
        }
        var problem = Content.Formats.Text.CardTextForm.Check(translation, original, pack.Variables);
        if (problem is null && (ui.CardText.PackFont is not null || !Darklands.Core.TextCodes.FitsBytes(translation)))
        {
            codes = Content.Formats.Text.CardTextForm.ToCodes(translation, out problem);
            return null;
        }
        var bytes = problem is null ? Content.Formats.Text.CardTextForm.ToBytes(translation, out problem) : null;
        if (bytes is null && _reported.Add(key))
        {
            ui.LanguageReport?.Invoke(_messages?.TextKeys is null ? $"language pack: {key}: {problem}; the original text is shown"
                : $"mod text: {key}: {problem}; the mod's own text is shown");
        }
        return bytes;
    }

    /// <summary>
    /// A mod card's block in the pack's language, in the written form of a card text: the page's translation, then each option line's
    /// (a line not translated keeps the mod's own words), put together as the mod's block is (CardTextForm.Check then holds it to the
    /// same option lines and $Names). Null when the page's text is not translated: the whole block stays the mod's.
    /// </summary>
    // Not in the original: the 1.3 mods' own texts (docs/MODS.md "Translating a mod").
    private string? ModBlock(Darklands.Localization.LanguagePack pack, IReadOnlyList<string> keys, byte[] original)
    {
        if (ui.ModTexts.Get(pack, keys[0]) is not { } page)
        {
            return null;
        }
        // the mod's own option lines, as ModFolder joins them: a line break, the option marker, the line
        var lines = SplitOptionLines(original);
        var written = new System.Text.StringBuilder(page.Trim());
        for (var i = 1; i < keys.Count && i < lines.Count; i++)
        {
            written.Append(OptionJoint).Append(ui.ModTexts.Get(pack, keys[i])?.Trim() ?? Content.Formats.Text.CardTextForm.ToWritten(lines[i]));
        }
        return written.ToString();
    }

    /// <summary>The written form of what joins a mod's option line to the text before it (a line break, then the option marker 0x15).</summary>
    private static readonly string OptionJoint = Content.Formats.Text.CardTextForm.ToWritten([0x0A, 0x15]);

    /// <summary>A mod block's parts: the page's text, then each option line (split at each line break followed by the marker 0x15).</summary>
    private static List<byte[]> SplitOptionLines(byte[] block)
    {
        var parts = new List<byte[]>();
        var start = 0;
        for (var i = 0; i + 1 < block.Length; i++)
        {
            if (block[i] == 0x0A && block[i + 1] == 0x15)
            {
                parts.Add(block[start..i]);
                start = i + 2;
                i++;
            }
        }
        parts.Add(block[start..]);
        return parts;
    }

    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);

    /// <summary>The option lines of the last text laid out (DS:E96E), kept for a menu that draws none.</summary>
    private List<OptionArea> _lastAreas = [];

    public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint) =>
        Choose(block, options, hint, popupHint, null);

    // orig: card-option-lines (draw, press-to-continue, fade), then whatever the card script calls (R061+0x2278: pass-hours(1)), then card-choice-menu
    public int Choose(int block, IReadOnlyList<OptionState> options, Func<int, OptionHint>? hint, Func<int, OptionHint>? popupHint, Action? afterOptions)
    {
        SkipPassedTexts();
        if (!Watching && PlannedChoice(options) is { } planned)
        {
            _block = block;
            afterOptions?.Invoke();
            return planned;
        }
        var areas = DrawOptionLines(block, options);
        afterOptions?.Invoke();
        // a watched branch: its choice, shown a moment before it is taken (a key or click then: the player chooses)
        if (Watching && WatchedChoice(options, areas) is { } watched)
        {
            return watched;
        }
        EndOfBranch();
        ui.FlushKeys();
        return Select(areas, hint, popupHint);
    }

    // orig: card-option-lines R043+0x0F2A with no card-choice-menu after it (card 0x16B, R134+0x1F26): the block drawn, press-to-continue
    //   (R043+0x10D0), the fade and the grey remap; vis10 session D-99119d: after the Enter the original's picture fades over 6 shots
    //   (183, 96, 165, 109, 135 and 44 palette entries changing) before the battle screen
    public void OptionLines(int block)
    {
        SkipPassedTexts();
        if (!Watching && PlannedText())
        {
            _block = block;
            return;
        }
        DrawOptionLines(block, []);
    }

    /// <summary>
    /// A translation test's steps to a card's passage (StartAt.Steps): each text passed over (-1) is not drawn, each menu takes its
    /// planned choice without being drawn. A step the game does not offer as planned ends the plan: the card goes on as played.
    /// </summary>
    // Not in the original: the 1.1 Workshop's translation test (DarklandsRP --start-at); null in normal play.
    public Queue<int>? Planned { get; set; }

    /// <summary>
    /// A notice shown once over the card when it first waits for the player (its text drawn, before "continue" or before a menu's
    /// choice): a translation test that could not open at its text says why over the card it opened (DarklandsGame.OpenFirst).
    /// </summary>
    // Not in the original: the 1.1 Workshop's translation test; null in normal play.
    public string? PendingNotice { get; set; }

    private void ShowPendingNotice()
    {
        if (PendingNotice is { } notice)
        {
            PendingNotice = null;
            new MessageBox(ui).Notice(notice);
        }
    }

    /// <summary>
    /// A branch played where it can be seen (the Workshop's "Play this branch", GameScenario.Watch): each text and menu is drawn and
    /// stays <see cref="PlanPause"/> milliseconds, the rolls of the moment beside it (<see cref="RollLog"/>), then the game goes on;
    /// a key or click during a pause takes over (the plan ends, the player plays on).
    /// </summary>
    // Not in the original: the Workshop's Cards page; false in normal play.
    public bool PlanShown { get; set; }

    public int PlanPause { get; set; } = 1500;

    /// <summary>The rolls since the last pause, in words (filled by the scenario's CardContext.Rolls), shown at the next pause.</summary>
    public List<string> RollLog { get; } = [];

    /// <summary>The choices the branch has taken so far, and how many it has.</summary>
    public (int Taken, int Total) PlanProgress { get; set; }

    // after the branch's last choice its rolls are still its own until the next screen waits: there it says so and hands over
    private bool _branchTail;

    /// <summary>Is a watched branch still playing (its choices to come, or its last one's consequences until the next wait).</summary>
    public bool BranchActive => PlanShown && (Planned is { Count: > 0 } || _branchTail);

    private bool Watching => BranchActive;

    // the next wait after the branch's last choice: its rolls shown, the player told the game is theirs
    private bool EndOfBranch()
    {
        if (!PlanShown || !_branchTail || Planned is { Count: > 0 })
        {
            return false;
        }
        _branchTail = false;
        PauseOrTakeOver("The branch is done: the game is yours.");
        return true;
    }

    // a watched branch skips the steps that stand for a text passed over: every text is drawn and goes on by itself
    private void SkipPassedTexts()
    {
        while (PlanShown && Planned is { Count: > 0 } plan && plan.Peek() == -1)
        {
            plan.Dequeue();
        }
    }

    /// <summary>A watched branch's choice taken: its line number and the line of the menu drawn it was (the scenario keeps them).</summary>
    public Action<int, int>? ChoiceTaken { get; set; }

    private int? WatchedChoice(IReadOnlyList<OptionState> options, IReadOnlyList<OptionArea> areas)
    {
        if (Planned is not { Count: > 0 } plan)
        {
            EndOfBranch();
            return null;
        }
        var choice = plan.Peek();
        if (choice < 0 || choice >= options.Count || options[choice] != OptionState.Enabled)
        {
            // the branch's line is not offered here (a roll or the world went another way): the player chooses
            plan.Clear();
            ShowAside(ui, $"The branch's line {choice + 1} is not offered here. Yours to choose.");
            return null;
        }
        if (PauseOrTakeOver($"Branch: choice {PlanProgress.Taken + 1} of {PlanProgress.Total}, line {choice + 1}"))
        {
            return null;
        }
        plan.Dequeue();
        ChoiceTaken?.Invoke(choice, areas.Select((a, i) => (a, i)).FirstOrDefault(x => x.a.Option == choice, (null!, -1)).Item2);
        PlanProgress = (PlanProgress.Taken + 1, PlanProgress.Total);
        _branchTail = plan.Count == 0;
        return choice;
    }

    // a watched step's pause: the rolls of the moment (and what comes next) beside the card; true when a key or click took over
    private bool PauseOrTakeOver(string? next)
    {
        var lines = RollLog.TakeLast(5).ToList();
        RollLog.Clear();
        if (next is not null)
        {
            lines.Add(next);
        }
        if (Planned is { Count: > 0 })
        {
            lines.Add("A key takes over.");
        }
        var aside = AsideBox(ui, string.Join(" ", lines));
        ui.Present();
        var taken = ui.Wait(PlanPause);
        ui.Canvas.Restore(aside);
        ui.Present();
        if (taken)
        {
            Planned?.Clear();
            _branchTail = false;
            ui.WaitForButtonRelease();
            ui.FlushKeys();
        }
        return taken;
    }

    // the side window's message drawn without a wait (the whole column, as Tell): what a watched branch says beside the card
    private static SavedRegion AsideBox(GameUi ui, string message)
    {
        var canvas = ui.Canvas;
        var saved = canvas.Save(0, 0, WindowX, Canvas.Height);
        SideWindowBackground(ui, OptionHint.WholeParty);
        var settings = new CardTextLayout.Settings { Color = Palette.White, Leading = 0, Alignment = TextAlignment.Center };
        new CardTextLayout(ui.Text).Draw(canvas, TextPainter.Encode(message), 3, 8, 0x37, settings);
        return saved;
    }

    // a message beside the card for a moment (a branch that ends early)
    private void ShowAside(GameUi ui, string message)
    {
        var aside = AsideBox(ui, message);
        ui.Present();
        ui.Wait(PlanPause);
        ui.Canvas.Restore(aside);
        ui.Present();
    }

    private bool PlannedText()
    {
        if (Planned is not { Count: > 0 } plan)
        {
            return false;
        }
        if (plan.Peek() == -1)
        {
            plan.Dequeue();
            return true;
        }
        plan.Clear();
        return false;
    }

    private int? PlannedChoice(IReadOnlyList<OptionState> options)
    {
        if (Planned is not { Count: > 0 } plan)
        {
            return null;
        }
        var choice = plan.Dequeue();
        if (choice >= 0 && choice < options.Count && options[choice] == OptionState.Enabled)
        {
            return choice;
        }
        plan.Clear();
        return null;
    }

    // orig: card-option-lines R043+0x0F2A: key-buffer-clear (root 0000:1384), DS:E959 = idx, R043+0x0F54(card-text-window, idx, 1, 2)
    private List<OptionArea> DrawOptionLines(int block, IReadOnlyList<OptionState> options)
    {
        ui.FlushKeys();
        PrepareWindow(TextFrame.OnPicture);
        _block = block;
        _options = options;
        _mode = Mode.Options;
        _lastPageOptionsOnly = false;
        var areas = DrawPages(block, _textColor, options, TextFrame.OnPicture);
        if (!(_pageCount > 1 && _lastPageOptionsOnly))
        {
            WaitToContinue();
        }
        GreyThePicture(areas, animate: true);
        _mode = Mode.OptionsFaded;
        return areas;
    }

    // orig: R043+0x29D0 (1F40): the message goes into the side window next to member `who` (-2 = the whole column): text centred in a 55-pixel column at x 3, y + 4 (y = 0x51 for the whole column, who * 0x28 + 1 for a member), then it waits for a key or the left button and eats the key
    // C: for the whole column it first clears the entire panel strip (3, 0, 0x36 x 0xC6) with the background sprite DS:A628 and centres the text in the middle at y 0x51; for one member the row (3, y, 0x36 x 0x26) with DS:A626.
    // DIVERGENCE: the text colour is the caller's (side-window->color = param-plus-8); ICardScreen.Tell has none, the text is drawn white. The original does not put the panel back afterwards (its callers redraw it); here the covered area is restored when the message is dismissed.
    public void Tell(GameText message, int member = OptionHint.WholeParty) => Tell(ui, ui.Words(message), member);

    /// <summary>The side window's message (R043+0x29D0) on whatever screen is shown: the card screen, a member sheet, the creation sheet.</summary>
    public static void Tell(GameUi ui, string message, int member = OptionHint.WholeParty)
    {
        var canvas = ui.Canvas;
        var saved = canvas.Save(0, 0, WindowX, Canvas.Height);
        var y = member == OptionHint.WholeParty ? 0x51 : member * 40 + 1;
        SideWindowBackground(ui, member);
        var settings = new CardTextLayout.Settings { Color = Palette.White, Leading = 0, Alignment = TextAlignment.Center };
        // with a translation pack by codes (its letters beyond the game's bytes; the 1.2 translations), else the bytes as the original
        if (ui.Language is not null)
        {
            new CardTextLayout(ui.Text).Draw(canvas, Darklands.Core.TextCodes.OfText(message), 3, y + 4, 0x37, settings);
        }
        else
        {
            new CardTextLayout(ui.Text).Draw(canvas, TextPainter.Encode(message), 3, y + 4, 0x37, settings);
        }
        // C: the wait is `while (!key-waiting-test() && !(mouse-button-state & 1)) menu-bar-loop(...)`, then the button is waited out and the key eaten: any key, or the left button anywhere.
        while (true)
        {
            var action = ui.WaitForAction();
            if (action.IsKey || action.IsLeftClick)
            {
                ui.WaitForButtonRelease();
                break;
            }
        }
        canvas.Restore(saved);
    }

    // Not in the original: F-1 set 3b, Q2d. A page of the rewrite's own words in the card's text window, laid out as a card text is in
    //   the place of the block drawn before it (its x, y and width), in the card's text colour, then press-to-continue as after a text:
    //   the heading, one blank line, then each line on its own, indented by OwnPageIndent when every line fits the indented column on
    //   one line (else none is indented, so a pack's longer words wrap as little as they can; when one wraps even so,
    //   OwnPageGap apart).
    //   A translation test's planned steps count the card's own texts only: the page is not one of them, so it is passed over unshown.
    public void TextPage(OwnPage page)
    {
        if (Planned is { Count: > 0 })
        {
            return;
        }
        var b = _lastBlock ?? (_messages is { Blocks.Count: > 0 } m ? m.Blocks[0] : null);
        if (b is null)
        {
            ((ICardScreen)this).TextPage(page);
            return;
        }
        ui.FlushKeys();
        PrepareWindow(TextFrame.OnPicture);
        _mode = Mode.Text;
        var layout = new CardTextLayout(ui.CardText);
        var settings = new CardTextLayout.Settings { Color = _textColor };
        // with a pack, or the pack's font in the card window, by codes (the pack's letters); else the original's bytes
        var byCodes = ui.Language is not null || ui.CardText.PackFont is not null;
        int Width(string words) => byCodes ? ui.CardText.MeasureCodes(Darklands.Core.TextCodes.OfText(words)) : ui.CardText.Measure(TextPainter.Encode(words));
        int Draw(string words, int x, int y, int width)
        {
            if (byCodes)
            {
                var codes = Darklands.Core.TextCodes.OfText(words);
                layout.Draw(_canvas, codes, x, y, width, settings);
                return y + layout.MeasureHeight(codes, width, settings.Leading);
            }
            var bytes = TextPainter.Encode(words);
            layout.Draw(_canvas, bytes, x, y, width, settings);
            return y + layout.MeasureHeight(bytes, width, settings.Leading);
        }
        var left = WindowX + b.X + 5;
        var column = b.Width - 10;
        var lines = page.Lines.Select(ui.Words).ToList();
        var indent = lines.All(l => Width(l) <= column - OwnPageIndent) ? OwnPageIndent : 0;
        // a line too long even for the whole column wraps: then a small gap between the lines keeps each one apart
        var gap = lines.All(l => Width(l) <= column) ? 0 : OwnPageGap;
        var at = Draw(ui.Words(page.Heading), left, b.Y + 5, column);
        at += ui.CardText.LineHeight + settings.Leading;
        foreach (var line in lines)
        {
            at = Draw(line, left + indent, at, column - indent) + gap;
        }
        _pageCount = 1;
        WaitToContinue();
        ui.FlushKeys();
    }

    /// <summary>The indent of an own page's lines under its heading (<see cref="TextPage"/>), in pixels.</summary>
    private const int OwnPageIndent = 8;

    /// <summary>The gap between an own page's lines when one of them wraps (<see cref="TextPage"/>), in pixels.</summary>
    private const int OwnPageGap = 4;

    // orig: notice-display root 0000:24BC(text, ticks) (MessageBox.Show)
    // C: a framed box for the ticks, not the side window's wait for a key (Tell)
    public void ShowMessage(GameText text, int ticks) => new MessageBox(ui).Show(ui.Words(text), ticks * 1000 / 60);

    public void Post(GameMessage message) => SideWindowMessages.Show(ui, message);

    /// <summary>The hourglass while hours pass (see <see cref="Hourglass"/>).</summary>
    public void PassTime(int hours) => Hourglass.Show(ui, context().State.Date, hours);

    // orig: the first lines of 04c4 for a text block, card-text-block's two arms, and R043+0x3376 (the frame): restores the text area from the picture page (gfx-rect-copy(screen-memory-pointer, 0x43, 6, 0xf5, 0xbc, card-text-window, 7, 6)), fills it with 0xFF for how == 1
    // C: a card screen that has drawn no picture yet (a card that only named itself, first after a load) restores from the picture page
    //   another screen left: after the load screen that is LOADSCRN.PIC without its labels and list (R037+0x83FE image-paint-palette(1, ..);
    //   vis10 session D-d4f515)
    private void PrepareWindow(TextFrame frame)
    {
        ui.ReleaseScreen();
        if ((_picture ?? ui.PicturePage) is { } page)
        {
            RestoreWindowFrom(page);
        }
        if (frame == TextFrame.BlankPage)
        {
            _canvas.Fill(TextAreaX, TextAreaY, TextAreaWidth, TextAreaHeight, Palette.Blank);
        }
        DrawFrame();
    }

    // DIVERGENCE: the whole window right of the panel is restored from the picture (the original restores only the text area and redraws the frame, which covers the rest identically)
    private void RestoreWindowFrom(SavedScreen picture)
    {
        // the picture's pixels with their owners and text plane: a copy of the pixels alone left the last screen's letters in the text plane
        //   (a font pack drew them again over the card's picture: the 1.1.4 fix of a Discord report); the pixels are the same
        _canvas.CopyFrom(picture, WindowX, 0, Canvas.Width - WindowX, Canvas.Height);
        picture.Palette.CopyTo(_canvas.Screen.Palette, 0);
    }

    /// <summary>The card frame: four border pictures around the text area.</summary>
    // orig: R043+0x3376 (150B:28E6): gfx-picture-draw of DS:A61E (rpbdrtop) at (7, 0), DS:A624 (rpbdrrgt) at (0xFC, 0),
    // DS:A622 (rpbdrlft) at (0, 0), DS:A620 (rpbdrbtm) at (7, 0xC2); the pictures are loaded once at start-up from pics\rpbdr*.pic,
    // filled by main root 03A1:000A
    private void DrawFrame()
    {
        DrawIfPresent("rpbdrtop", WindowX + 7, 0);
        DrawIfPresent("rpbdrrgt", WindowX + 0xFC, 0);
        DrawIfPresent("rpbdrlft", WindowX, 0);
        DrawIfPresent("rpbdrbtm", WindowX + 7, 0xC2);
    }

    private void DrawIfPresent(string picture, int x, int y)
    {
        if (ui.Assets.PictureExists(picture))
        {
            _canvas.Draw(ui.Assets.Picture(picture).Image, x, y, transparent: true);
        }
    }

    // orig: the block drawer R043+0x0F54 (04c4): text-substitute(idx, text-bank-buffer) (R043+0x118E, see TextVariables) then
    // text-paint-wrapped(card-text-window, text-bank-buffer, w - 10, x + 5, y + 5, font-line-height, &DS:E96E, 1, 0, 1, 1, 1): init, no stop, leading 1, drop
    // cap on, option colour on
    // C: the block's x, y and width come from the .msg file, x and y already clamped by the scanner (MessageBlock.From: R043+0x0C9E).
    private List<OptionArea> DrawBlock(int block, byte color, IReadOnlyList<OptionState> options)
    {
        if (_messages is null || block < 0 || block >= _messages.Blocks.Count)
        {
            return [];
        }
        var b = _messages.Blocks[block];
        _lastBlock = b;
        var c = context();
        c.MessageFileBytes = _messages.Bytes;
        var translated = TranslatedBlock(_messages.Name, block, b.Text, out var codes);
        // Not in the original: the 1.1 font packs. With a pack's font for the card window, a block it has no translation of is laid out
        //   by codes in that font too (its words the original's: a font-only pack's English)
        //   (its variables filled in on the bytes first, as a translation's bytes are)
        int[]? laid = null;
        if (codes is null && ui.CardText.PackFont is not null)
        {
            // with a translation pack its $variables by codes (a translated name keeps its letters; the 1.2 translations), else on the bytes
            laid = ui.Language is not null
                ? TextVariables.Expand(Darklands.Core.TextCodes.OfBytes(translated ?? b.Text), c)
                : Darklands.Core.TextCodes.OfBytes(TextVariables.Expand(translated ?? b.Text, c));
        }
        // Not in the original: the 1.2 translations. With a pack, a block laid out from its bytes takes its $variables by codes too, so a
        //   name the pack translated (a city's, a saint's) keeps its letters beyond the game's bytes
        if (codes is null && laid is null && ui.Language is not null)
        {
            codes = Darklands.Core.TextCodes.OfBytes(translated ?? b.Text);
        }
        var layout = new CardTextLayout(ui.CardText);
        var settings = new CardTextLayout.Settings
        {
            Options = options,
            Conditions = c.Variables.Conditions,
            Color = color,
            OptionColor = options.Count > 0 ? OptionColor : null,
            OptionMode = TextMode.Xor,
            DropCap = DropCap,
        };
        // Not in the original: the mods' lines added to a game card's menu (release 1.3 V8); none without a mod
        if (c.AttachedLines is { Count: > 0 } added && options.Count > 0)
        {
            return DrawWithAttached(b, c, added, translated, codes, laid, settings, layout);
        }
        // a pack's text that runs past the foot of the card's window: in pages (Not in the original: the 1.1 translations)
        if ((ui.Language is not null || laid is not null) && (codes is not null || translated is not null || laid is not null))
        {
            var expanded = laid ?? (codes is not null ? TextVariables.Expand(codes, c) : Darklands.Core.TextCodes.OfBytes(TextVariables.Expand(translated!, c)));
            if (Paging(expanded, b, settings) is { } paging)
            {
                return DrawPage(paging, b, settings, layout);
            }
        }
        _pageCount = 1;
        _lastPageOptionsOnly = false;
        // a translation with letters the game's bytes cannot hold, or in the pack's font, is laid out by codes (the same loop, L-6b)
        var areas = laid is not null ? layout.Draw(_canvas, laid, WindowX + b.X + 5, b.Y + 5, b.Width - 10, settings)
            : codes is not null
            ? layout.Draw(_canvas, TextVariables.Expand(codes, c), WindowX + b.X + 5, b.Y + 5, b.Width - 10, settings)
            : layout.Draw(_canvas, TextVariables.Expand(translated ?? b.Text, c), WindowX + b.X + 5, b.Y + 5, b.Width - 10, settings);
        // orig: text-paint-wrapped leaves the option lines in the hotspot list DS:E96E as soon as it has laid the text out (before press-to-continue), which is what a scripted host's option:<n> step reads
        _choosing = new OptionLayout(areas, WindowX + b.X + 5, b.Width - 10);
        return _lastAreas = areas;
    }

    private Content.Formats.Graphics.IndexedImage? DropCap(byte letter) => DropCaps.Get(ui.Assets, letter);

    // Not in the original: the 1.3 mods' lines added to a game card's menu (release 1.3 V8, docs/MODS.md "Attachments").
    // The block's text as the paths above draw it (the game's bytes, a translation's codes, a font pack's laid codes), then each mod's
    //   line after it as a mod card writes an option line (a line break, the option marker 0x15, the words: a translation's when the pack
    //   or the mod's own translation has them). The lines get the numbers after the block's own option lines (the menu learns the first
    //   from AttachedFrom) and are shown enabled; at most up to the menu's 20 lines. A text that then runs past the window's foot is
    //   drawn in pages, as a long translation is: the option lines on the last page.
    private List<OptionArea> DrawWithAttached(MessageBlock b, CardContext c, IReadOnlyList<AttachedLine> added, byte[]? translated,
        int[]? codes, int[]? laid, CardTextLayout.Settings settings, CardTextLayout layout)
    {
        // the game's bytes as drawn without a pack; else the codes the pack's paths draw
        var bytes = laid is null && codes is null ? TextVariables.Expand(translated ?? b.Text, c) : null;
        var expanded = laid ?? (codes is not null ? TextVariables.Expand(codes, c) : Darklands.Core.TextCodes.OfBytes(bytes!));
        var first = CardTextLayout.OptionNumbers(expanded, settings.Conditions);
        var count = Math.Min(added.Count, CardMenu.MaxLines - first);
        var states = Enumerable.Range(0, Math.Max(settings.Options.Count, first + Math.Max(count, 0)))
            .Select(k => k >= first && k < first + count ? OptionState.Enabled : k < settings.Options.Count ? settings.Options[k] : OptionState.Hidden)
            .ToArray();
        var allBytes = bytes is null ? null : new List<byte>(bytes);
        var allCodes = new List<int>(expanded);
        for (var j = 0; j < count; j++)
        {
            var translatedLine = ui.Language is { } pack ? ui.ModTexts.Get(pack, added[j].Key) : null;
            int[] lineCodes = translatedLine is not null
                ? TextVariables.Expand(Darklands.Core.TextCodes.OfText(translatedLine.Trim()), c)
                : Darklands.Core.TextCodes.OfBytes(TextVariables.Expand(added[j].Text, c));
            allCodes.AddRange([0x0A, CardTextLayout.PlainOption, .. lineCodes]);
            allBytes?.AddRange([0x0A, CardTextLayout.PlainOption, .. TextVariables.Expand(added[j].Text, c)]);
        }
        var withLines = settings.WithOptions(states);
        _options = states;
        c.AttachedFrom = count > 0 ? first : -1;
        if (Paging([.. allCodes], b, withLines) is { } paging)
        {
            return DrawPage(paging, b, withLines, layout);
        }
        _pageCount = 1;
        _lastPageOptionsOnly = false;
        var areas = allBytes is not null
            ? layout.Draw(_canvas, allBytes.ToArray(), WindowX + b.X + 5, b.Y + 5, b.Width - 10, withLines)
            : layout.Draw(_canvas, allCodes.ToArray(), WindowX + b.X + 5, b.Y + 5, b.Width - 10, withLines);
        _choosing = new OptionLayout(areas, WindowX + b.X + 5, b.Width - 10);
        return _lastAreas = areas;
    }

    // ---------------------------------------------------------------- pages (Not in the original: the 1.1 translations)
    // A pack's card text too long for the card's window is shown in pages: each but the last ends with the "more" prompt and waits as
    // press-to-continue does (its keys: the same), the option lines are on the last page (their numbers, states and areas the
    // original's). Without a pack, or a text that fits, the block is drawn as before.
    private int _page;
    private int _pageCount = 1;

    // the last page holds only option lines (drawn by xor until the picture fades): its press-to-continue has nothing to read
    private bool _lastPageOptionsOnly;

    private static int Bottom => TextAreaY + TextAreaHeight;

    private CardTextLayout.Settings PageSettings(CardTextLayout.Settings s, bool first, bool last) => new()
    {
        Options = last ? s.Options : [],
        Conditions = [],
        Color = s.Color,
        OptionColor = last ? s.OptionColor : null,
        OptionMode = s.OptionMode,
        DropCap = first ? s.DropCap : null,
    };

    // the pages of a block's expanded text, or null when it fits or cannot be paged (laid out as the pack check lays it out)
    private CardPaging? Paging(int[] expanded, MessageBlock b, CardTextLayout.Settings settings) =>
        CardPaging.ForBlock(ui.CardText, b, expanded, settings.Conditions, settings.Options, settings.DropCap);

    private List<OptionArea> DrawPage(CardPaging paging, MessageBlock b, CardTextLayout.Settings settings, CardTextLayout layout)
    {
        _pageCount = paging.Pages.Count;
        var k = Math.Clamp(_page, 0, _pageCount - 1);
        var last = k == _pageCount - 1;
        _lastPageOptionsOnly = last && paging.Pages[k].Length > 0 && CardTextLayout.IsOptionMarker(paging.Pages[k][0]);
        var areas = layout.Draw(_canvas, paging.Pages[k], WindowX + b.X + 5, b.Y + 5, b.Width - 10, PageSettings(settings, k == 0, last));
        if (!last)
        {
            // the prompt at the foot of the block's column, on the right
            var words = Darklands.Core.TextCodes.OfText(ui.Words(MorePrompt));
            var w = ui.CardText.MeasureCodes(words);
            ui.CardText.DrawCodes(_canvas, WindowX + b.X + b.Width - 5 - w, Bottom - ui.CardText.LineHeight - 1, words, settings.Color);
        }
        _choosing = new OptionLayout(areas, WindowX + b.X + 5, b.Width - 10);
        return _lastAreas = areas;
    }

    /// <summary>The "more" prompt at the foot of a page of a long translation (ui.ftl).</summary>
    public const string MorePrompt = "id:rw.card.more";

    // draws the block's pages one after another, each waiting as press-to-continue does, and returns the last's option areas
    private List<OptionArea> DrawPages(int block, byte color, IReadOnlyList<OptionState> options, TextFrame frame)
    {
        _page = 0;
        var areas = DrawBlock(block, color, options);
        while (_page < _pageCount - 1)
        {
            WaitToContinue();
            // the key that turned the page is not the next page's (key-buffer-clear, as card-text-block clears around its wait)
            ui.FlushKeys();
            _page++;
            PrepareWindow(frame);
            areas = DrawBlock(block, color, options);
        }
        return areas;
    }

    /// <summary>
    /// After reading, the picture fades: its colours 0x20..0x7F turn grey, its colours
    /// 0xA0..0xFF move 70% toward a light colour, and the option lines stand out.
    /// </summary>
    // orig: the second half of 04c4 (mode 1) after press-to-continue: `if (DS:9069 == 0)` palette-ramp(7, 100, 0x1f or 0xff, 0x46, 3) = R043+0x3838 (17E5:0008) matched, then the inline asm loop over A000:0000 (FA00 bytes: every pixel 0x20..0x7F becomes colour 7) and gfx-rect-recolour(card-text-window, x, y[i], w, h[i], 7, text colour) for each option line
    // C: the option lines were drawn as colour 0x80 by xor (OptionColor); pictures repeat colours 0x20..0x7F in 0xA0..0xFF, so the lines are
    //   invisible until the fade separates the two halves: the xor-ed pixels of a picture in 0xA0..0xFF fall in 0x20..0x7F and turn grey,
    //   the remap makes them colour 7 and the recolour makes the choosable lines the text colour; lines shown but not choosable stay grey.
    // DORMANT: DS:9069 != 0 (a no-fade setting) skips the fade and the grey remap, and the recolour loop then reads an uninitialised local in R043+0x1E82; nothing sets DS:9069 here.
    //   checked 2026-11-25 (writer scan of 483.07): the only write of DS:9069 stores 0 (R000+0x0547).
    private void GreyThePicture(List<OptionArea> areas, bool animate = false)
    {
        FadePalette(animate);
        var pixels = _canvas.Screen.Pixels;
        for (var i = 0; i < pixels.Length; i++)
        {
            if (pixels[i] is >= 0x20 and < 0x80)
            {
                pixels[i] = Palette.Grey;
            }
        }
        var block = _lastBlock;
        if (block is null)
        {
            return;
        }
        foreach (var area in areas)
        {
            _canvas.Recolor(WindowX + block.X + 5, area.Y, block.Width - 10, area.Height, Palette.Grey,
                _darkPicture ? Palette.White : Palette.Black);
        }
        _optionX = WindowX + block.X + 5;
        _optionWidth = block.Width - 10;
    }

    private MessageBlock? _lastBlock;
    private int _optionX;
    private int _optionWidth;

    /// <summary>The fade's step count: e * DS:5734 / 10 with e = 3 and DS:5734 the palette uploads that fit in 10 BIOS ticks.</summary>
    // C: every upload waits for the vertical retrace (drv+0x01B6), so DS:5734 is about 38 at 70 Hz (10 ticks = 549 ms) and the fade has
    //   3 * 38 / 10 = 11 steps of two uploads each (about 0.3 s).
    // C: the lockstep tester's emulator measures 14 (4 steps: the vis10 night-gate picture's colours 160/167/234/238 one step off, all 96 colours
    //   0xA0..0xFF recomputed from the DAC agree with 4 steps there and 11 here); matching it would tie the fade to the tester's
    //   emulated retrace speed, which no player's machine has, so the divergence below stays (re-checked 2026-11-05).
    // C: the step count is the only thing DS:5734 changes: PaletteRamp with the tester's 14 (4 steps) and with 38 (11 steps) gives, upload by
    //   upload, the DAC values the original's palette-ramp computes from the same DAC with DS:5734 set to 14 and to 38 (direct calls of
    //   R043+0x3838, tests: FadeRampTests); the last step's colours differ by one DAC step in a few entries between 4 and 11 steps (the
    //   rounding of saa / sca), which is the night gate's four colours.
    // DIVERGENCE: the original measures DS:5734 once per run (R043+0x3A1C) on the machine; a fixed 38 is used here.
    public const int FadeMeasure = 38;

    /// <summary>palette-ramp's step count for the measure DS:5734 and its fifth argument e: e * measure / 10, within 1..1000.</summary>
    // orig: R043+0x385E..0x387E: imul DS:5734, idiv 10, clamped to 1..0x3E8
    public static int RampSteps(int e, int measure) => Math.Clamp(e * measure / 10, 1, 1000);

    /// <summary>
    /// palette-ramp(a, b, c, d, e) over a 6-bit DAC (768 bytes): the uploads it makes, in order: per step the 96 colours 0x20..0x7F, then the
    /// 96 colours 0xA0..0xFF (288 bytes each, R, G, B).
    /// </summary>
    // orig: R043+0x3838 (17E5:0008) matched + R043+0x3AE6 (1810:0006) asm: the DAC is read (R043+0x384A into DS:530A); per step i (1..steps)
    //   colours 0x20..0x7F become blend(start, colour a, i * saa) and 0xA0..0xFF blend(start, colour c, i * sca), saa = b * 0xFFFF / (steps * 100),
    //   sca = d * 0xFFFF / (steps * 100) (long division, b and d within 0..100), the weights kept as words (0xFFFF less, and plus, saa each
    //   step); blend R043+0x3AE6 = (src * w0 + target * w1 + 0x8000) >> 16 on the 6-bit DAC values; each half uploaded by root 047C:058B.
    //   checked against asm and direct calls; tests: FadeRampTests
    public static List<byte[]> PaletteRamp(byte[] dac, int a, int b, int c, int d, int e, int measure)
    {
        var steps = RampSteps(e, measure);
        b = Math.Clamp(b, 0, 100);
        d = Math.Clamp(d, 0, 100);
        var saa = (int)(b * 0xFFFFL / (steps * 100L));
        var sca = (int)(d * 0xFFFFL / (steps * 100L));
        ushort downA = 0xFFFF, downC = 0xFFFF, upA = 0, upC = 0;
        var uploads = new List<byte[]>();
        for (var step = 1; step <= steps; step++)
        {
            downA = (ushort)(downA - saa);
            downC = (ushort)(downC - sca);
            upA = (ushort)(upA + saa);
            upC = (ushort)(upC + sca);
            uploads.Add(Half(0x20, a, downA, upA));
            uploads.Add(Half(0xA0, c, downC, upC));
        }
        return uploads;

        byte[] Half(int first, int target, ushort w0, ushort w1)
        {
            var values = new byte[0x60 * 3];
            for (var k = 0; k < values.Length; k++)
            {
                values[k] = (byte)((dac[first * 3 + k] * (long)w0 + dac[target * 3 + k % 3] * (long)w1 + 0x8000) >> 16);
            }
            return values;
        }
    }

    // orig: palette-ramp(7, 100, 0x1F or 0xFF, 70, 3) = R043+0x3838 (PaletteRamp) on the screen's DAC. tests: FadeRampTests, tools/visuals/compare.py
    //   (the end of the fade and the departure choice)
    private void FadePalette(bool animate)
    {
        var palette = _canvas.Screen.Palette;
        // C: the screen keeps 8-bit colours widened from the 6-bit DAC values (v << 2 | v >> 4), so v = c >> 2 exactly.
        var dac = new byte[768];
        for (var i = 0; i < 256; i++)
        {
            dac[3 * i] = (byte)(((palette[i] >> 16) & 0xFF) >> 2);
            dac[3 * i + 1] = (byte)(((palette[i] >> 8) & 0xFF) >> 2);
            dac[3 * i + 2] = (byte)((palette[i] & 0xFF) >> 2);
        }
        var uploads = PaletteRamp(dac, Palette.Grey, 100, _darkPicture ? 0x1F : 0xFF, 70, 3, FadeMeasure);
        for (var k = animate ? 0 : uploads.Count - 2; k < uploads.Count; k++)
        {
            var first = k % 2 == 0 ? 0x20 : 0xA0;
            var values = uploads[k];
            for (var i = 0; i < 0x60; i++)
            {
                palette[first + i] = 0xFF000000u | Widen(values[3 * i]) << 16 | Widen(values[3 * i + 1]) << 8 | Widen(values[3 * i + 2]);
            }
            if (animate && k % 2 == 1)
            {
                ui.Present();
                ui.Clock.Sleep(2 * 1000 / 70);
            }
        }

        static uint Widen(byte v) => (uint)((v << 2) | (v >> 4));
    }

    // orig: R043+0x27E6 (150B:1D56): nothing at Expert (difficulty-setting == 2); the side window (colour 15) gets the strip background, then the text (OptionHint.Describe: the chance sentence, "ERROR!!!" or the option function's message); centred in a 50-pixel column at x 5, vertically centred in the strip (h - text height) / 2 and at least 0
    private void ShowHint(OptionHint hint)
    {
        var state = context().State;
        if (state.Difficulty == Difficulty.Expert)
        {
            return;
        }
        var text = ui.Words(hint.Describe(state.Difficulty));
        var (top, height) = hint.Member == OptionHint.WholeParty ? (1, 0xC6) : (hint.Member * 40 + 1, 0x26);
        SideWindowBackground(ui, hint.Member);
        var layout = new CardTextLayout(ui.Text);
        var hintSettings = new CardTextLayout.Settings { Color = Palette.White, Leading = 0, Alignment = TextAlignment.Center };
        // with a translation pack by codes (the 1.2 translations), else the bytes as the original
        if (ui.Language is not null)
        {
            var codes = Darklands.Core.TextCodes.OfText(text);
            var codesHeight = layout.MeasureHeight(codes, 0x32, 0);
            layout.Draw(_canvas, codes, 5, top + Math.Max(0, (height - (codesHeight - 1)) / 2), 0x32, hintSettings);
            return;
        }
        var bytes = TextPainter.Encode(text);
        var textHeight = layout.MeasureHeight(bytes, 0x32, 0);
        var offset = Math.Max(0, (height - (textHeight - 1)) / 2);
        layout.Draw(_canvas, bytes, 5, top + offset, 0x32, hintSettings);
    }

    /// <summary>The background of the side window behind a message: one member's row, or the whole column.</summary>
    // orig: in R043+0x27E6 and R043+0x29D0: for the whole column `for (v = 0; v < 0xc6; v += 0xb) gfx-picture-draw(screen-memory-pointer, 3, v, DS:A628)` then gfx-rect-copy(screen-memory-pointer, 3, 1, 0x36, 0xc6, side-window, 3, 1); for member `who` gfx-picture-draw(side-window, 3, who * 0x28 + 1, DS:A626)
    // C: the column strips are drawn on the picture page (screen-memory-pointer) and only its rows 1 .. 0xC6, columns 3 .. 0x38 are copied to the screen; the strips stay on that page's panel column, which nothing here copies back (Redraw draws the panel again).
    private static void SideWindowBackground(GameUi ui, int member)
    {
        var sprites = ui.Assets.CommonSprites;
        var canvas = ui.Canvas;
        if (member == OptionHint.WholeParty)
        {
            var column = new Clip(3, 1, 3 + 0x36, 1 + 0xC6);
            for (var v = 0; v < 0xC6; v += 0xB)
            {
                SpriteDrawing.Draw(canvas, sprites.ColumnBackground, 3, v, column);
            }
        }
        else
        {
            SpriteDrawing.Draw(canvas, sprites.RowBackground, 3, member * 40 + 1);
        }
    }

    private void ClearHint()
    {
        if (context().State.Difficulty != Difficulty.Expert)
        {
            panel.Draw(_canvas, context().State.Party);
        }
    }

    // orig: press-to-continue R043+0x32B6: loops menu-bar-loop (the hot keys), the party-icons-stale redraw, `mouse-button-state & 1 && !13a0()` ends it (a left press that did not open a member sheet), a key: Enter (0x1C0D) or Space (0x3920, turned into Enter) end it, Alt-Q (0x1000) goes to exit-to-system, any other key goes to card-hotkeys; finally it waits out the button
    // C: a press on a portrait whose slot is empty (or beyond party-headcount) is not a sheet, so it continues the card like any other press; Alt-Q answered "n" also ends the wait (see HotKeys).
    private void WaitToContinue()
    {
        // a watched branch goes on by itself after a pause (a key or click there takes over and goes on too); after its last
        //   choice the next wait shows its last rolls and hands over, then waits for the player as usual
        if (!EndOfBranch() && Watching)
        {
            PauseOrTakeOver(null);
            return;
        }
        ShowPendingNotice();
        // host comfort (GameUi.SelectionList, the mouse wheel's ↑ / ↓): none: any key goes on
        using var wheel = ui.UseSelectionList(null);
        ui.Redraw = Redraw;
        try
        {
            while (true)
            {
                // orig: press-to-continue: any other key goes to card-hotkeys (F1..F6, Ctrl-F1..F5); quit-check root 0000:1338 ends every pass
                //   that goes on (R043+0x3343: after the key test, a key read or not), so a Ctrl-Break ends the program here
                PlayerAction? next;
                while ((next = ui.PollWithSheetKeys()) is null)
                {
                    ui.QuitCheck();
                    ui.Idle();
                }
                var action = next.Value;
                switch (Commands.CardIntent.Of(action, WindowX, menuKeys: false))
                {
                    case Commands.Confirm:
                        return;
                    case Commands.PressOnPortraits press when OpenSheetAt(press.Y, refresh: true):
                        break;
                    case Commands.PressOnPortraits or Commands.PressAt:
                        ui.WaitForButtonRelease();
                        return;
                }
                ui.QuitCheck();
            }
        }
        finally
        {
            ui.Redraw = null;
        }
    }

    // orig: R043+0x1E30 (150B:13A0): `if (pointer-column < 0x3c) { m = pointer-row / 0x28; if (party-headcount > m && party[m].status) { member-sheet-overlay-entry(m); party-panel-frame-set; party-panel-row-set; 13f2(); return 1; } } return 0`
    private bool OpenSheetAt(int y, bool refresh)
    {
        var member = y / PartyPanel.RowHeight;
        var party = context().State.Party;
        if (member < party.Slots.Count && party.Slots[member].OccupiesSlot)
        {
            context().Screens.CharacterSheet(member);
            if (refresh)
            {
                Redraw();
            }
            return true;
        }
        return false;
    }

    /// <summary>text-bank-read(card-title): the texts of the card named last, when the loaded ones are another card's.</summary>
    private void LoadTheNamedTexts()
    {
        if (_cardName.Length > 0 && _messages?.Name != _cardName)
        {
            _messages = ui.Assets.Messages(_cardName);
        }
    }

    // orig: R043+0x1E82 (150B:13F2): redraws the card after a full screen was shown over it: image-paint-palette of the picture DS:EE5B, palette-load, text-bank-read(DS:E957), text-substitute(DS:E959) and the block as 04c4 drew it: DS:E898 == 1 the option list unfaded, == 2 the option list with the fade and the recolouring, anything else the plain text
    // C: the plain-text arm draws the block with the card colour DS:EE59 over the PICTURE (a blank-page text, how == 1, comes back as ordinary picture text), and the fade arm's recolour loop uses the grey remap's colour variable even when the fade is switched off (DS:9069 != 0). Both are reproduced as far as they apply here: the blank page is not restored.
    private void Redraw()
    {
        if (_pictureName.Length == 0 && _picture is null)
        {
            return;
        }
        // C: text-bank-read(DS:E957): the name the last card-run was given, card-title's buffer, which a card that only named itself has changed
        ShowPicture(_pictureName);
        switch (_mode)
        {
            case Mode.Text:
                if (_block >= 0)
                {
                    PrepareWindow(TextFrame.OnPicture);
                    DrawBlock(_block, _textColor, []);
                }
                break;
            case Mode.Options:
                PrepareWindow(TextFrame.OnPicture);
                DrawBlock(_block, _textColor, _options);
                break;
            case Mode.OptionsFaded:
                PrepareWindow(TextFrame.OnPicture);
                GreyThePicture(DrawBlock(_block, _textColor, _options));
                break;
        }
    }
}
