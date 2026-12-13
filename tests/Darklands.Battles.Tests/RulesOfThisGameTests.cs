using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Formats.Text.Strings;
using Darklands.Core;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Graphics;
using Darklands.Presentation.Views;

namespace Darklands.Battles.Tests;

/// <summary>
/// The settings screen's row "Rules for this game": it shows the game's rules, asks before it changes them (what stays, what is kept), does
/// nothing on No or Esc, hands the change to the game on Yes, says why when the game cannot change now (a battle, a screen that cannot
/// save, no game), tells what came of it, and writes nothing to the settings file.
/// </summary>
public sealed class RulesOfThisGameTests
{
    private sealed class FakeHost : ISettingsHost
    {
        public List<IReadOnlyDictionary<string, JsonNode?>> Written { get; } = [];

        public void SetFilter(PictureFilter filter)
        {
        }

        public void SetWindow(int width, int height, bool fullscreen)
        {
        }

        public void SetCurvature(bool on)
        {
        }

        public void SetMouseWheel(bool on)
        {
        }

        public (int Width, int Height)? UsableScreen => (1600, 900);

        public (IReadOnlyList<string> Packs, IReadOnlyList<string> SoundFonts) Found() => ([], []);

        public SettingsPackKind KindOf(string folder) => SettingsPackKind.None;

        public void Write(IReadOnlyDictionary<string, JsonNode?> values) => Written.Add(values);
    }

    /// <summary>A game with rules that can be switched (or not), recording what it was asked.</summary>
    private sealed class FakeGame(RulePreset preset) : IGameRules
    {
        public OriginalBehaviour? Rules { get; set; } = OriginalBehaviour.Of(preset);

        public string? Refused { get; set; }

        public List<RulePreset> Converted { get; } = [];

        public RulesChanged Result { get; set; } = new(true, "DKSAVE7.SAV", null);

        public OriginalBehaviour? Current => Rules;

        public string? Refusal() => Refused;

        public RulesChanged Convert(RulePreset target)
        {
            Converted.Add(target);
            if (Result.Converted)
            {
                Rules = OriginalBehaviour.Of(target);
            }
            return Result;
        }
    }

    private static (SettingsModel Model, FakeHost Host, FakeGame Game)? Model(RulePreset preset)
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        var host = new FakeHost();
        var game = new FakeGame(preset);
        var running = ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings());
        var model = new SettingsModel(host, ui, _ => { }, running, new GameSettings(), new Dictionary<string, string>()) { ThisGame = game };
        return (model, host, game);
    }

    private static ViewInput Key(int key) => new(key, default, false);

    // the index of the row "Rules for this game" in the screen, and the view opened with that row chosen
    private static int RowOf(SettingsModel model) => model.Rows().ToList().FindIndex(r => r.Key == "game.rules");

    private static SettingsView Open(SettingsModel model)
    {
        var view = model.View(Keys.AltT);
        for (var i = 0; i < RowOf(model); i++)
        {
            view.Handle(Key(Keys.Down));
        }
        return view;
    }

    [Fact]
    public void TheRowIsThereOnlyWhereAGameCanChangeAndShowsThePresetTheGamePlays()
    {
        if (Model(RulePreset.Fixed) is not var (model, _, game))
        {
            return;
        }
        var rows = model.Rows();
        Assert.Equal(["game.rules", "rules.preset"], rows.Select(r => r.Key).Where(k => k.StartsWith("game.", StringComparison.Ordinal) || k == "rules.preset"));
        var row = rows.Single(r => r.Key == "game.rules");
        Assert.Equal("Rules for this game", row.Label);
        Assert.Equal("Rules for new games", rows.Single(r => r.Key == "rules.preset").Label);
        Assert.Equal(["Original", "Fixed", "Restored"], row.Choices.Select(c => c.Label));
        Assert.Equal("Fixed", row.ValueLabel);
        Assert.Equal(SettingApplies.ThisGame, row.Applies);
        game.Rules = OriginalBehaviour.Of(RulePreset.Restored);
        Assert.Equal("Restored", model.Rows().Single(r => r.Key == "game.rules").ValueLabel);
        // a host with no game to change has no row at all
        Assert.DoesNotContain(new SettingsModel(new FakeHost(), new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(GameFolder.Files!)), _ => { },
            ResolvedSettings.Resolve(new CommandLineOptions(), _ => null, new GameSettings()), new GameSettings(), new Dictionary<string, string>()).Rows(), r => r.Key == "game.rules");
    }

    /// <summary>
    /// A game with switches set by hand (developer mode, loader question 7) shows as Custom on its preset's choice, "Custom (Fixed)", and
    /// the row's note says how many (the value column is narrow at 320x200; the notices give the whole name).
    /// </summary>
    [Fact]
    public void ACustomGameShowsAsCustomOnItsPreset()
    {
        if (Model(RulePreset.Fixed) is not var (model, _, game))
        {
            return;
        }
        var gameplay = RuleTable.Flags.Where(r => r.Class == "gameplay").Select(r => r.Id).Take(2).ToList();
        gameplay.ForEach(id => Assert.Null(game.Rules!.SetByHand(id, true)));
        var row = model.Rows().Single(r => r.Key == "game.rules");
        Assert.Equal("Custom (Fixed)", row.ValueLabel);
        Assert.Equal(["Original", "Custom (Fixed)", "Restored"], row.Choices.Select(c => c.Label));
        Assert.Equal("2 switches set by hand (developer mode).", row.Note);
    }

    [Fact]
    public void WithNoGameBeingPlayedTheRowSaysSoAndCannotChange()
    {
        if (Model(RulePreset.Fixed) is not var (model, _, game))
        {
            return;
        }
        game.Rules = null;
        game.Refused = SettingsTexts.RulesNoGame;
        var row = model.Rows().Single(r => r.Key == "game.rules");
        Assert.False(row.CanChange);
        Assert.Equal("No game is being played.", row.Note);
    }

    [Fact]
    public void StepAsksFirstAndOnlyYesChangesTheGame()
    {
        if (Model(RulePreset.Original) is not var (model, host, game))
        {
            return;
        }
        var view = Open(model);
        Assert.Equal(RowOf(model), view.Chosen);
        // Right on the row: the question, nothing done
        view.Handle(Key(Keys.Right));
        Assert.Empty(game.Converted);
        // the keys go to the question: Down does not move the row, Esc does not close the screen, N drops it
        Assert.Equal(ViewResult.Stay, view.Handle(Key(Keys.Down)));
        Assert.Equal(RowOf(model), view.Chosen);
        Assert.Equal(ViewResult.Stay, view.Handle(Key(Keys.Escape)));
        Assert.Empty(game.Converted);
        Assert.Equal(ViewResult.Close, view.Handle(Key(Keys.Escape)));
        // No (N) and Esc did nothing; Right again, then Enter: Yes
        view = Open(model);
        view.Handle(Key(Keys.Right));
        view.Handle(Key(Keys.ForCharacter('n')));
        Assert.Empty(game.Converted);
        view.Handle(Key(Keys.Right));
        Assert.Equal(ViewResult.Stay, view.Handle(Key(Keys.Enter)));
        Assert.Equal([RulePreset.Fixed], game.Converted);
        // any direction: back to Original
        view.Handle(Key(Keys.Left));
        view.Handle(Key(Keys.ForCharacter('y')));
        Assert.Equal([RulePreset.Fixed, RulePreset.Original], game.Converted);
        // nothing of it goes to the settings file
        Assert.Empty(host.Written);
    }

    [Fact]
    public void AClickOnYesChangesAndOnNoDoesNot()
    {
        if (Model(RulePreset.Original) is not var (model, _, game))
        {
            return;
        }
        var view = Open(model);
        var row = SettingsLayout.Rows(model.Rows().Count);
        var (rx, ry, _, _) = row.Rectangle!.Value;
        view.Handle(new ViewInput(null, new MouseState(rx + 5, ry + (RowOf(model) * row.RowHeight!.Value) + 2, MouseButtons.Left), true));
        var (nx, ny, _, _) = view.Question!.No;
        view.Handle(new ViewInput(null, new MouseState(nx + 3, ny + 3, MouseButtons.Left), true));
        Assert.Empty(game.Converted);
        view.Handle(new ViewInput(null, new MouseState(rx + 5, ry + (RowOf(model) * row.RowHeight!.Value) + 2, MouseButtons.Left), true));
        var (yx, yy, _, _) = view.Question!.Yes;
        view.Handle(new ViewInput(null, new MouseState(yx + 3, yy + 3, MouseButtons.Left), true));
        Assert.Equal([RulePreset.Fixed], game.Converted);
    }

    [Fact]
    public void ARefusedChangeShowsItsReasonAndDoesNothing()
    {
        if (Model(RulePreset.Fixed) is not var (model, _, game))
        {
            return;
        }
        game.Refused = SettingsTexts.RulesRefusedBattle;
        var view = Open(model);
        view.Handle(Key(Keys.Right));
        // Enter does not change a game that cannot change; it only closes the reason
        view.Handle(Key(Keys.Enter));
        Assert.Empty(game.Converted);
        Assert.Equal(ViewResult.Stay, view.Handle(Key(Keys.Down)));
        Assert.Equal(RowOf(model) + 1, view.Chosen);
        Assert.Equal("Not in a battle: finish the fight first.", OriginalMessageText.OwnWords(Core.GameText.Of(SettingsTexts.RulesRefusedBattle)));
    }

    [Fact]
    public void TheResultOfTheChangeIsTheNoteOfTheRowUntilTheScreenOpensAgain()
    {
        if (Model(RulePreset.Original) is not var (model, _, game))
        {
            return;
        }
        var view = Open(model);
        view.Handle(Key(Keys.Right));
        view.Handle(Key(Keys.Enter));
        Assert.Equal("This game now plays with the Fixed rules. Saved as DKSAVE7.SAV.", model.Rows().Single(r => r.Key == "game.rules").Note);
        Assert.Equal("Fixed", model.Rows().Single(r => r.Key == "game.rules").ValueLabel);
        game.Result = new RulesChanged(false, null, "the disk is full.");
        view.Handle(Key(Keys.Right));
        view.Handle(Key(Keys.Enter));
        Assert.Equal("The rules were not changed: the disk is full.", model.Rows().Single(r => r.Key == "game.rules").Note);
        game.Result = new RulesChanged(true, null, "the disk is full.");
        view.Handle(Key(Keys.Right));
        view.Handle(Key(Keys.Enter));
        Assert.StartsWith("This game now plays with the Restored rules, but it could not be saved: the disk is full.", model.Rows().Single(r => r.Key == "game.rules").Note);
        Open(model);
        Assert.Null(model.Rows().Single(r => r.Key == "game.rules").Note);
    }

    // the question the view asks after these keys on the row (the first one)
    private static SettingConfirmation Ask(SettingsModel model, params int[] keys)
    {
        var view = Open(model);
        foreach (var key in keys)
        {
            view.Handle(Key(key));
        }
        return view.Asking!;
    }

    [Fact]
    public void TheQuestionTellsWhatStaysAndOnlyWhatAppliesToThisChange()
    {
        if (Model(RulePreset.Original) is not var (model, _, _))
        {
            return;
        }
        var toFixed = Ask(model, Keys.Right).Lines;
        Assert.Equal("Switch this game to the Fixed rules?", toFixed[0]);
        Assert.Contains("Potion and saint effects already running keep working as they did.", toFixed);
        Assert.Contains(toFixed, l => l.StartsWith("What the old rules already did", StringComparison.Ordinal));
        Assert.Contains(toFixed, l => l.StartsWith("The standings with the Fugger", StringComparison.Ordinal));
        Assert.Contains(toFixed, l => l.StartsWith("A copy of this game is kept first", StringComparison.Ordinal));
        Assert.DoesNotContain(toFixed, l => l.StartsWith("Effects the Fixed rules started", StringComparison.Ordinal));
    }

    [Fact]
    public void TheQuestionWarnsThatFixedEffectsRunningMayStopWhenGoingBack()
    {
        if (Model(RulePreset.Fixed) is not var (model, _, _))
        {
            return;
        }
        // the row's Left: from Fixed to Original
        var asked = Ask(model, Keys.Left);
        Assert.Equal("Switch this game to the Original rules?", asked.Lines[0]);
        Assert.Contains(asked.Lines, l => l.StartsWith("Effects the Fixed rules started", StringComparison.Ordinal));
        Assert.DoesNotContain(asked.Lines, l => l.StartsWith("The standings with", StringComparison.Ordinal));
        // Fixed to Restored loses nothing: no warning
        Assert.DoesNotContain(Ask(model, Keys.Right).Lines, l => l.StartsWith("Effects the Fixed rules started", StringComparison.Ordinal));
    }

    /// <summary>Every new text has English words of its own (a language pack translates it), and the saves' comments fit the 23 letters of the save dialog.</summary>
    [Fact]
    public void EveryNewTextHasWordsAndTheCommentsFit()
    {
        string[] ids =
        [
            SettingsTexts.RulesThisGame, SettingsTexts.Yes, SettingsTexts.No, SettingsTexts.AppliesThisGame, SettingsTexts.RulesNoGame, SettingsTexts.RulesQuestion,
            SettingsTexts.RulesKeepsEffects, SettingsTexts.RulesKeepsState, SettingsTexts.RulesStandings, SettingsTexts.RulesGoingBack, SettingsTexts.RulesCopy,
            SettingsTexts.RulesChanged, SettingsTexts.RulesNotChanged, SettingsTexts.RulesNotSaved, SettingsTexts.RulesRefusedBattle, SettingsTexts.RulesRefusedSaving,
            "id:rw.save.rules-switch.1", "id:rw.save.rules-switch.2", "id:rw.save.rules-switch.3", "id:rw.save.rules-copy-comment", "id:rw.save.rules-comment",
        ];
        Assert.All(ids, id => Assert.Contains(id, OriginalMessageText.OwnIds));
        Assert.True(OriginalMessageText.OwnWords(Core.GameText.Of("id:rw.save.rules-copy-comment"))!.Length <= Darklands.Presentation.SaveGameDialog.CommentLength);
        Assert.True(OriginalMessageText.OwnWords(Core.GameText.Of("id:rw.save.rules-comment"))!.Length <= Darklands.Presentation.SaveGameDialog.CommentLength);
    }

    // ---- the confirmation box grows to its texts, and every text of the screen wraps in every language ----

    private static (SettingsLook Look, GameUi Ui)? Look()
    {
        if (GameFolder.Files is not { } files)
        {
            return null;
        }
        var ui = new GameUi(new BattleScreenTests.SilentHost(), new GameAssets(files));
        return (SettingsLook.Of(ui), ui);
    }

    /// <summary>Every direction in English: the whole question fits its box with the normal fonts, nothing left out, the buttons inside the box.</summary>
    [Theory]
    [InlineData(RulePreset.Original, Keys.Right, "Fixed")]
    [InlineData(RulePreset.Original, Keys.Left, "Restored")]
    [InlineData(RulePreset.Fixed, Keys.Right, "Restored")]
    [InlineData(RulePreset.Fixed, Keys.Left, "Original")]
    [InlineData(RulePreset.Restored, Keys.Right, "Original")]
    [InlineData(RulePreset.Restored, Keys.Left, "Fixed")]
    public void TheQuestionOfEveryDirectionFitsItsBox(RulePreset from, int key, string to)
    {
        if (Model(from) is not var (model, _, _))
        {
            return;
        }
        var view = Open(model);
        view.Handle(Key(key));
        var box = view.Question!;
        Assert.StartsWith($"Switch this game to the {to} rules?", view.Asking!.Lines[0]);
        Assert.Equal(0, box.Hidden);
        Assert.False(box.Compact, "the English fits at the normal size");
        Assert.True(box.Y + box.Height <= QuestionLayout.Floor);
        Assert.True(box.Yes.Y + box.Yes.Height <= box.Y + box.Height && box.Yes.Y > box.Lines[^1].Y);
        // every paragraph is there, its words in order
        var shown = string.Join(" ", box.Lines.Select(l => l.Text));
        foreach (var paragraph in view.Asking.Lines)
        {
            Assert.Contains(paragraph.Split(' ')[^1], shown);
        }
        Console.WriteLine($"{from} -> {to}: box {box.Height} px, {box.Lines.Count} lines");
    }

    /// <summary>A text twice as long (a longer language) makes the box taller, loses no line and keeps the buttons under the last one.</summary>
    [Fact]
    public void ALongerTextGrowsTheBoxAndLosesNoLine()
    {
        if (Look() is not var (look, _))
        {
            return;
        }
        string[] english = ["Switch this game to the Fixed rules?", "Potion and saint effects already running keep working as they did.", "What the old rules already did to this game stays as it is: stats, items, quests."];
        var normal = QuestionLayout.Of(english, look.Text, look.Small, refused: false);
        var doubled = QuestionLayout.Of([.. english.Select(p => p + " " + p)], look.Text, look.Small, refused: false);
        Assert.True(doubled.Height > normal.Height);
        Assert.Equal(0, doubled.Hidden);
        Assert.True(doubled.Lines.Count > normal.Lines.Count);
        Assert.True(doubled.Y + doubled.Height <= QuestionLayout.Floor);
        Assert.True(doubled.Yes.Y > doubled.Lines[^1].Y);
        // no word lost: the lines joined are the paragraphs joined
        var words = string.Join(" ", doubled.Lines.Select(l => l.Text)).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(string.Join(" ", english.Select(p => p + " " + p)).Split(' ', StringSplitOptions.RemoveEmptyEntries), words);
    }

    /// <summary>A text too long even for the whole page shrinks by the rule (the small font, tight lines), then ends with an ellipsis, counts what it left out and says so.</summary>
    [Fact]
    public void ATextTooLongForThePageShrinksThenIsCutWithAWordNeverSilently()
    {
        if (Look() is not var (look, _))
        {
            return;
        }
        var long1 = Enumerable.Repeat("Potion and saint effects already running keep working as they did.", 12).ToArray();
        var layout = QuestionLayout.Of(["The question?", .. long1], look.Text, look.Small, refused: false);
        Assert.True(layout.Compact);
        Assert.True(layout.Hidden > 0);
        Assert.EndsWith("...", layout.Lines[^1].Text);
        Assert.True(layout.Y + layout.Height <= QuestionLayout.Floor);
        // the screen tells (the same report the translator's pack check uses)
        var told = new List<string>();
        var row = new SettingRow("game.rules", "x", [new SettingChoice("a", "A"), new SettingChoice("b", "B")], 0, SettingApplies.ThisGame);
        var view = new SettingsView(look, () => [row], _ => { }, null, _ => new SettingConfirmation(["The question?", .. long1]), told.Add);
        view.Handle(Key(Keys.Right));
        Assert.Contains("left out", Assert.Single(told));
        Assert.NotNull(view.Question);
    }

    /// <summary>Chinese and Japanese texts have no spaces: they break between characters (the game's rule, LineBreaks), never before a closing mark, and the hint lines too.</summary>
    [Fact]
    public void ATextWithoutSpacesBreaksBetweenCharacters()
    {
        if (Look() is not var (look, ui))
        {
            return;
        }
        var cjk = new TextPainter(ui.Assets.Font(1)) { BreakAfter = LineBreaks.BetweenCharacters };
        var text = string.Concat(Enumerable.Repeat("这个游戏现在使用已修复的规则，已经在运行的药水和圣徒效果照常工作。", 3));
        var lines = SettingsWrap.Lines(cjk, text, 120);
        Assert.True(lines.Count > 2);
        Assert.All(lines, l => Assert.True(cjk.Measure(l) <= 120, l));
        Assert.Equal(text, string.Concat(lines));
        // no line starts with a closing mark
        Assert.All(lines, l => Assert.DoesNotContain(l[0], "，。"));
        // the game's own places are unchanged for a language without the rule: a word wider than the line is cut at its width, spaces break
        var latin = new TextPainter(ui.Assets.Font(1));
        var english = SettingsWrap.Lines(latin, "Potion and saint effects already running keep working as they did.", 100);
        Assert.True(english.Count > 1);
        Assert.Equal("Potion and saint effects already running keep working as they did.", string.Join(" ", english));
        Assert.All(english, l => Assert.True(latin.Measure(l) <= 100, l));
        // the box wraps the CJK text without a single space too
        var box = QuestionLayout.Of(["要把这个游戏切换到已修复的规则吗？", text], new TextPainter(ui.Assets.Font(3)) { BreakAfter = LineBreaks.BetweenCharacters }, cjk, refused: false);
        Assert.Equal(0, box.Hidden);
        Assert.All(box.Lines, l => Assert.True(cjk.Measure(l.Text) <= QuestionLayout.TextWidth || l.Title));
    }
}
