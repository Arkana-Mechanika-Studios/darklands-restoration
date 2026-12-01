using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.CardMap;
using Darklands.Simulation;
using Darklands.Workshop.Cards;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.CardsPage;

/// <summary>
/// "Play this card": the scenario the card's conditions need, shown before the game starts with it (a Quick Start party at the card,
/// the world set as it says), to play or to save and share. "Play this branch": a path of choices to the card, picked from where
/// it starts, played by itself where it can be seen, the cards' rolls as the game draws them or forced low or high (each shown
/// beside the card), a key taking over. Marked a preview: the way there is skipped.
/// </summary>
// Not in the original: the Workshop's Cards page.
internal sealed class ScenarioWindow : Window
{
    private GameScenario _scenario;
    private readonly string? _game;
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = B(WorkshopTheme.Muted), TextWrapping = TextWrapping.Wrap };
    private readonly ContentControl _summary = new();

    // the research layer's side by side with the original (null: the layer is off, the button is not there)
    private readonly string? _research;
    private readonly StackPanel _pictures = new() { Spacing = 10 };

    // a branch: where it can start, the rolls and the pace
    private readonly CardDatabase? _db;
    private readonly string? _sources;
    private readonly IReadOnlyList<IReadOnlyList<ExitRow>> _paths = [];
    private readonly ComboBox _start = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _rolls = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly ComboBox _pace = new() { HorizontalAlignment = HorizontalAlignment.Stretch };

    /// <summary>The folder scenarios are written to before the game starts with them, and the saves of those games.</summary>
    public static string Folder { get; internal set; } = Path.Combine(WorkshopSettings.Folder, "scenarios");

    /// <summary>The program a scenario is started with (the tests put a stand-in here).</summary>
    internal static Func<ProcessStartInfo, bool>? StartProcessForTests { get; set; }

    /// <summary>The scenario the window would play now.</summary>
    internal GameScenario Scenario => _scenario;

    public ScenarioWindow(GameScenario scenario, string? game, string? research = null)
    {
        _scenario = scenario;
        _game = game;
        _research = research;
        Setup("Play this card");
        Content = Build(branch: false);
    }

    /// <summary>"Play this branch" to <paramref name="card"/>: the paths that lead there, the nearest the original's play takes first.</summary>
    public ScenarioWindow(CardDatabase db, string sources, int card, string? game, bool research = false)
    {
        _db = db;
        _sources = sources;
        _game = game;
        _research = research ? sources : null;
        _paths = [.. ScenarioBuilder.Paths(db, card).Take(60)];
        Setup("Play this branch");
        foreach (var path in _paths)
        {
            var from = db.Card(path[0].From);
            var rule = path.Any(e => e.Verdict != Verdicts.Possible) || from?.Status == CardStatus.RestoredOnly ? ", needs a rule" : "";
            _start.Items.Add(new ComboBoxItem
            {
                Content = $"from 0x{path[0].From:X2} {from?.MsgName} {CardGraph.Words(from?.Class ?? "").ToLowerInvariant()} ({path.Count} {(path.Count == 1 ? "step" : "steps")}{rule})",
            });
        }
        foreach (var (words, value) in new[]
        {
            ("Rolls as the seed draws them (the same every play)", GameScenario.RollsFixed),
            ("Every roll at its lowest (a chance succeeds)", GameScenario.RollsLow),
            ("Every roll at its highest (a chance fails)", GameScenario.RollsHigh),
        })
        {
            _rolls.Items.Add(new ComboBoxItem { Content = words, Tag = value });
        }
        foreach (var (words, ms) in new[] { ("Slow (2.5 s a step)", 2500), ("Normal (1.5 s a step)", 1500), ("Fast (0.6 s a step)", 600) })
        {
            _pace.Items.Add(new ComboBoxItem { Content = words, Tag = ms });
        }
        _pace.SelectedIndex = 1;
        _start.SelectedIndex = _paths.Count > 0 ? 0 : -1;
        _rolls.SelectedIndex = RollIndex(_paths.Count > 0 ? ScenarioBuilder.RollsFor(_paths[0]) : null);
        _scenario = MakeBranch() ?? new GameScenario { Title = $"no branch leads to 0x{card:X2}", Card = card };
        _start.SelectionChanged += (_, _) =>
        {
            if (_start.SelectedIndex >= 0)
            {
                // the rolls the newly picked path asks for
                _rolls.SelectedIndex = RollIndex(ScenarioBuilder.RollsFor(_paths[_start.SelectedIndex]));
            }
            Refresh();
        };
        _rolls.SelectionChanged += (_, _) => Refresh();
        _pace.SelectionChanged += (_, _) => Refresh();
        Content = Build(branch: true);
    }

    private static int RollIndex(string? rolls) => rolls switch { GameScenario.RollsLow => 1, GameScenario.RollsHigh => 2, _ => 0 };

    private void Setup(string title)
    {
        Title = title;
        Icon = WorkshopTheme.Icon();
        Width = 780;
        Height = 680;
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = B(WorkshopTheme.Bg);
        Foreground = B(WorkshopTheme.Text);
    }

    private GameScenario? MakeBranch()
    {
        if (_db is null || _start.SelectedIndex < 0 || _start.SelectedIndex >= _paths.Count)
        {
            return null;
        }
        var rolls = (_rolls.SelectedItem as ComboBoxItem)?.Tag as string ?? GameScenario.RollsFixed;
        var pause = (_pace.SelectedItem as ComboBoxItem)?.Tag is int ms ? ms : 1500;
        return ScenarioBuilder.ForBranch(_db, _sources, _paths[_start.SelectedIndex], rolls) with { PauseMilliseconds = pause };
    }

    private void Refresh()
    {
        if (MakeBranch() is { } s)
        {
            _scenario = s;
        }
        _summary.Content = Summary();
    }

    private Control Build(bool branch)
    {
        var page = new StackPanel { Margin = new Thickness(24, 20), Spacing = 12 };
        page.Children.Add(new TextBlock { Text = branch ? "Play this branch" : "Play this card", FontSize = 20, FontWeight = FontWeight.SemiBold });
        page.Children.Add(new Border
        {
            Background = B(Color.FromArgb(0x22, 0xE0, 0xA0, 0x3A)),
            BorderBrush = B(Color.FromArgb(0x99, 0xE0, 0xA0, 0x3A)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(12, 8),
            Child = Words((branch
                    ? "A preview: the game starts on a Quick Start party at the branch's first card and plays its choices by itself, each text and menu "
                        + "on screen for a moment and each roll shown beside the card; a key or click during it takes over. "
                    : "A preview: the game jumps to the card on a Quick Start party with the world set as below. ")
                + "The way there is skipped, so what the cards before it would have set may be missing or made up. Its saves stay in the Workshop's own folder.",
                12.5, Lighter(Color.Parse("#e0a03a"))),
        });
        if (branch)
        {
            var pick = new StackPanel { Spacing = 2 };
            pick.Children.Add(Field("Starts", _paths.Count > 0 ? _start : Words("No path of possible exits leads here.", 12.5, WorkshopTheme.Faint)));
            pick.Children.Add(Field("Rolls", _rolls));
            pick.Children.Add(Field("Pace", _pace));
            page.Children.Add(Panel("The branch", pick));
        }
        _summary.Content = Summary();
        page.Children.Add(_summary);

        var play = WorkshopTheme.Primary(WorkshopTheme.IconText("play", "Play", 13));
        play.Click += (_, _) => Play();
        play.IsEnabled = !branch || _paths.Count > 0;
        var save = WorkshopTheme.Outline(WorkshopTheme.IconText("save", "Save scenario…", 13));
        save.Click += async (_, _) => await Save();
        var close = WorkshopTheme.Ghost(new TextBlock { Text = "Close" });
        close.Click += (_, _) => Close();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { play, save, close } };
        if (_research is not null && SideBySide.Available)
        {
            var side = WorkshopTheme.Outline(WorkshopTheme.IconText("eye", "Side by side with the original…", 13));
            ToolTip.SetTip(side, "Research layer: the scenario as the original's saved game, both games given the same keys under the oracle, each step's screens side by side (minutes; takes the heavy lock)");
            side.Click += async (_, _) =>
            {
                side.IsEnabled = false;
                try
                {
                    await RunSideBySide();
                }
                finally
                {
                    side.IsEnabled = true;
                }
            };
            buttons.Children.Add(side);
        }
        page.Children.Add(buttons);
        page.Children.Add(_status);
        page.Children.Add(_pictures);
        return new ScrollViewer { Content = page };
    }

    // what the scenario sets and assumes
    private Control Summary()
    {
        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(Words(_scenario.Title, 13.5, WorkshopTheme.Muted));
        var facts = new StackPanel { Spacing = 2 };
        var choices = _scenario.Steps.Where(s => s >= 0).Select(s => (s + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList();
        facts.Children.Add(Field("Opens at", Words($"card 0x{_scenario.Card:X2}" + (choices.Count > 0
            ? $", then {(_scenario.Watch ? "plays" : "takes")} the {(choices.Count == 1 ? "choice: line" : "choices: lines")} {string.Join(", ", choices)}" : ""))));
        facts.Children.Add(Field("Came from", Words(_scenario.PreviousCard is int p ? $"card 0x{p:X2}" : "as the Quick Start leaves it")));
        facts.Children.Add(Field("Place", Words(_scenario.Place is int place ? $"place {place}" : "the Quick Start's city")));
        facts.Children.Add(Field("Place flags", Words(_scenario.PlaceFlags is int f ? $"0x{f:X2}" : "as they are")));
        facts.Children.Add(Field("Hour", Words(_scenario.Hour is int h ? $"{h}:00" : "as it is")));
        var events = _scenario.Events.Count == 0 ? (Control)Words("none", 12.5, WorkshopTheme.Faint)
            : Code(string.Join("\n", _scenario.Events.Select(e => e.Kind switch
            {
                0x1C => $"fact: group {e.Tag}, type {e.Type} = {e.Value}",
                8 => $"quest: group {e.Tag}",
                _ => $"event 0x{e.Kind:X2}",
            })));
        facts.Children.Add(Field("Events, facts, quests", events));
        if (_scenario.Watch)
        {
            facts.Children.Add(Field("Rolls", Words(_scenario.Rolls switch
            {
                GameScenario.RollsLow => "forced to their lowest while the branch plays",
                GameScenario.RollsHigh => "forced to their highest while the branch plays",
                _ => "as the seed draws them",
            })));
        }
        stack.Children.Add(Panel("What the scenario sets", facts));
        if (_scenario.Notes.Count > 0)
        {
            var notes = new StackPanel { Spacing = 4 };
            foreach (var n in _scenario.Notes)
            {
                notes.Children.Add(Words("• " + n, 12.5, WorkshopTheme.Muted));
            }
            stack.Children.Add(Panel("Notes", notes));
        }
        return stack;
    }

    /// <summary>
    /// Writes the scenario to the Workshop's folder and starts the game with it; false when it cannot, said in the window's status
    /// line: the game's program missing or older than the Workshop needs, the scenario not written, the game not started. None of
    /// these ends the Workshop.
    /// </summary>
    internal bool Play()
    {
        var program = WorkshopApp.GameProgram;
        if (StartProcessForTests is null && !File.Exists(program))
        {
            _status.Text = $"The game's program is not beside the Workshop ({program}).";
            return false;
        }
        // a game older than the Workshop needs refuses --scenario and quits without a word: said here instead, as the Start page
        //   and Play in game say it
        if (WorkshopApp.OlderGame() is { } older)
        {
            _status.Text = older;
            return false;
        }
        string file;
        try
        {
            file = WriteScenario();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a full disk, a folder without the right to write, a file where the folder should be
            _status.Text = "The scenario could not be written: " + e.Message;
            return false;
        }
        try
        {
            return StartGame(program, file);
        }
        catch (System.ComponentModel.Win32Exception e)
        {
            // Process.Start's own failure: the program is blocked (by the system or a security program) or is not a program
            _status.Text = "The game could not be started: " + e.Message;
            return false;
        }
    }

    // the scenario written into its file in the scenarios' folder, and the folder of its saves made; the file's path. Its IO
    //   errors are Play's to catch and say
    private string WriteScenario()
    {
        Directory.CreateDirectory(Folder);
        var file = Path.Combine(Folder, $"{(_scenario.Watch ? "branch" : "card")}-{_scenario.Card:X2}.json");
        File.WriteAllText(file, _scenario.ToJson());
        Directory.CreateDirectory(Path.Combine(Folder, "saves"));
        return file;
    }

    // the game started with the scenario in `file` (its saves in the scenarios' own folder); false when the process did not
    //   start. Process.Start's error is Play's to catch and say
    private bool StartGame(string program, string file)
    {
        var saves = Path.Combine(Folder, "saves");
        var start = new ProcessStartInfo(program) { UseShellExecute = false };
        start.ArgumentList.Add("--scenario");
        start.ArgumentList.Add(file);
        start.ArgumentList.Add("--saves");
        start.ArgumentList.Add(saves);
        if (_game is not null)
        {
            start.ArgumentList.Add(_game);
        }
        var started = StartProcessForTests is { } stand ? stand(start) : Process.Start(start) is not null;
        _status.Text = started ? $"The game starts at card 0x{_scenario.Card:X2} ({file})." : "The game could not be started.";
        return started;
    }

    /// <summary>The status line under the buttons (tests: what Play said).</summary>
    internal string? StatusForTests => _status.Text;

    private async Task Save()
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save the scenario",
            SuggestedFileName = $"{(_scenario.Watch ? "branch" : "card")}-{_scenario.Card:X2}.json",
            FileTypeChoices = [new FilePickerFileType("Scenario") { Patterns = ["*.json"] }],
        });
        if (file?.TryGetLocalPath() is { } path)
        {
            File.WriteAllText(path, _scenario.ToJson());
            _status.Text = $"Saved: {path}. Start it with DarklandsRP --scenario <file>.";
        }
    }

    // the research layer: the scenario played side by side with the original under the oracle, the pictures shown here
    private async Task RunSideBySide()
    {
        if (SideBySide.Find(_research!, out var why) is not { } setup)
        {
            _status.Text = why;
            return;
        }
        if (_game is null)
        {
            _status.Text = "No game folder: the saved game needs the player's places.";
            return;
        }
        _pictures.Children.Clear();
        var result = await SideBySide.RunAsync(setup, _scenario, _game, text => Avalonia.Threading.Dispatcher.UIThread.Post(() => _status.Text = text));
        _status.Text = result.Message + (_scenario.Rolls != GameScenario.RollsFixed ? " Rolls are the seed's on both sides: the original's cannot be forced." : "");
        foreach (var picture in result.Pictures)
        {
            _pictures.Children.Add(Words(Path.GetFileNameWithoutExtension(picture), 12, WorkshopTheme.Faint));
            _pictures.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(picture), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left });
        }
    }

    /// <summary>The tests: pick a start among the branch's paths.</summary>
    internal void PickStart(int index) => _start.SelectedIndex = index;
}
