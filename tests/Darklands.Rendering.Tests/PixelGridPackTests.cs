using Darklands.Content;
using Darklands.Localization;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Rendering;

namespace Darklands.Rendering.Tests;

/// <summary>
/// Plan 16a, GitHub issue 5 (CJK pixel fonts): a language pack's font gives the screens' rows a layout line, and the pack moves the
/// columns and lists the screens open to it. Checked with the committed pixel-grid test pack (tests/packs/pixel-grid: our own
/// generated 8-pixel face, invented strings): the shops' page and the character sheet fit it; without a pack, or with a pack that
/// gives no layout line, every number is the original's.
/// </summary>
public sealed class PixelGridPackTests
{
    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "Darklands.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }
        return dir ?? throw new InvalidOperationException("the repository's root is not above the tests");
    }

    private static string TestPack => Path.Combine(RepoRoot(), "tests", "packs", "pixel-grid");

    // a copy of the test pack to change (the committed one stays as it is)
    private static string CopyOfTestPack()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-grid-" + Guid.NewGuid().ToString("N"));
        foreach (var file in Directory.GetFiles(TestPack, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(folder, Path.GetRelativePath(TestPack, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        return folder;
    }

    private sealed class Host : IHost, IVideo, IInput, IClock, IAudio
    {
        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio => this;
        public IClock Clock => this;
        public bool QuitRequested => false;
        public MouseState Mouse => new(0, 0, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => 0;

        public void Present(Screen screen) { }

        public void Pump() { }

        public void Sleep(int milliseconds) { }

        public bool TryReadKey(out int key)
        {
            key = 0;
            return false;
        }

        public void PlayMusic(int tune) { }

        public void StopMusic() { }

        public void PlaySound(int effect) { }
    }

    private static GameUi Ui(GameFiles files, string? pack)
    {
        FontPack.LoadScalable = json => (TtfFont.Load(json, out var why), why);
        var ui = new GameUi(new Host(), new GameAssets(files));
        if (pack is not null)
        {
            Assert.True(ui.UseLanguagePack(pack, _ => { }));
        }
        return ui;
    }

    private static BuySellPage Page(GameUi ui, string screen) => new(ui, new PartyPanel(ui)) { Screen = screen };

    [Fact]
    public void AFontSlotsLayoutLineIsReadAndANonsenseOneRefused()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-lines-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "fonts"));
        try
        {
            File.WriteAllText(Path.Combine(folder, "fonts", "slot1.json"), """{ "ttf": "x.ttf", "size": 8, "layout": { "line": 9 } }""");
            File.WriteAllText(Path.Combine(folder, "fonts", "slot2.json"), """{ "ttf": "x.ttf", "size": 8, "layout": { "line": 40 } }""");
            File.WriteAllText(Path.Combine(folder, "fonts", "slot3.json"), """{ "ttf": "x.ttf", "size": 10 }""");
            var problems = new List<string>();
            var lines = FontPack.LayoutLines(folder, problems.Add);
            Assert.Equal(9, lines[1]);
            Assert.False(lines.ContainsKey(2));
            Assert.False(lines.ContainsKey(3));
            Assert.Single(problems, p => p.Contains("slot2.json", StringComparison.Ordinal) && p.Contains("6 to 24", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void WithoutAPackTheShopsPageIsTheOriginals()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = Ui(files, null);
        foreach (var screen in new[] { "BarterScreen", "ItemStoreScreen", "LootScreen" })
        {
            var page = Page(ui, screen);
            foreach (var y in new[] { 9, 0x12, 0x1B, 0x23, 0x2B, 0x33, 0x3B, 0x13, 0x1B + 8 * 7 })
            {
                Assert.Equal(y, page.StackY(y));
            }
            Assert.Equal(0x49, page.StackX(0x49));
            Assert.Equal(9, page.StackStrip(9));
            Assert.Equal(4, page.UpperRows);
            Assert.Equal(4, page.LowerRows);
            for (var row = -1; row < 6; row++)
            {
                Assert.Equal(0x55 + 8 * row, page.UpperRowY(row));
                Assert.Equal(0x93 + 8 * row, page.LowerRowY(row));
            }
            // the menu and the lists answer as the original's tests do, at every pixel
            for (var y = 0; y < 200; y++)
            {
                for (var x = 0; x < 320; x++)
                {
                    Assert.Equal(BuySellPage.MenuLineAt(x, y), page.MenuLine(x, y));
                    Assert.Equal(BuySellPage.UpperRowAt(x, y), page.UpperRow(x, y));
                    Assert.Equal(BuySellPage.LowerRowAt(x, y), page.LowerRow(x, y));
                }
            }
        }
    }

    [Fact]
    public void ThePacksLayoutLineGivesTheShopsPageTallerRowsAndTheMenuFollows()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = Ui(files, TestPack);
        Assert.Equal(9, ui.RowFor(1, 8));
        Assert.Equal(8, ui.RowFor(3, 8));
        var page = Page(ui, "BarterScreen");
        // seven lines 9 apart, as high as lets the menu end above the title line at y 0x45: from y 6
        int[] lines = [9, 0x12, 0x1B, 0x23, 0x2B, 0x33, 0x3B];
        Assert.Equal([6, 15, 24, 33, 42, 51, 60], lines.Select(page.StackY));
        Assert.True(page.StackY(0x3B) + 9 <= BuySellLayout.TitleY);
        Assert.Equal(10, page.StackStrip(9));
        // the lists: three rows of 9 in their 32 pixels
        Assert.Equal(3, page.UpperRows);
        Assert.Equal(3, page.LowerRows);
        Assert.Equal(0x55 + 18, page.UpperRowY(2));
        // the menu's rows where they are drawn: row n from y 24 + 9 n
        Assert.Equal(3, page.MenuLine(0x60, 24 + 9 * 3 + 4));
        Assert.Equal(0, page.MenuLine(0x60, 25));
        Assert.Null(page.MenuLine(0x60, 24 + 9 * 5 + 1));
        // below a list's last row: none
        Assert.Equal(2, page.UpperRow(0x80, 0x55 + 26));
        Assert.Null(page.UpperRow(0x80, 0x55 + 28));
    }

    [Fact]
    public void ThePacksColumnsAreItsOwnAndTheSheetsAgeColumnMoves()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = Ui(files, TestPack);
        var age = ui.Slot(CharacterSheetScreen.ScreenId, CharacterSheetScreen.DeclaredSlots.Single(s => s.Name == "age.column"));
        Assert.Equal(283, age.X);
        Assert.Equal(1, age.Y);
        Assert.Equal(9, age.Cells!["sex"]);
        Assert.Equal(0, age.Cells["age"]);
        var upper = ui.Slot("BarterScreen", BuySellLayout.UpperRows);
        Assert.Equal((3, 9), (upper.Rows, upper.RowHeight));
        Assert.Equal(24, upper.Cells!["1"]);
        // another screen of the same page: the pack laid out the barter's lists only
        Assert.Null(ui.Slot("LootScreen", BuySellLayout.UpperRows).Cells);
        // a list of the sheet: rows of 9, as many as its height holds
        var pack = ui.Slot(CharacterSheetScreen.ScreenId, CharacterSheetScreen.DeclaredSlots.Single(s => s.Name == "box.9.rows"));
        var original = CharacterSheetScreen.DeclaredSlots.Single(s => s.Name == "box.9.rows").Layout;
        Assert.Equal(9, pack.RowHeight);
        Assert.Equal(original.Rows!.Value * 8 / 9, pack.Rows);
    }

    [Fact]
    public void TheTestPackPassesTheCheckAndTheChecksFindingsSayWhatDoesNotFit()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var template = TranslatorTemplate.Build(files, []);
        FontPack.LoadScalable = json => (TtfFont.Load(json, out var why), why);
        List<LanguagePackCheck.Finding> Check(string folder)
        {
            var pack = LanguagePack.Load(folder, out var why);
            Assert.True(pack is not null, why);
            return [.. LanguagePackCheck.Run(pack!, new GameAssets(files), template, [])];
        }
        var clean = Check(TestPack);
        Assert.DoesNotContain(clean, f => f.Severity != LanguagePackCheck.Severity.Note);
        var folder = CopyOfTestPack();
        try
        {
            // the age column where the original has it: "(F)" / "(M)" (24 px in the test face) runs past the box
            File.WriteAllText(Path.Combine(folder, "interface", "layout.json"), """{ "screens": {} }""");
            Assert.Contains(Check(folder), f => f.Severity == LanguagePackCheck.Severity.Overflow
                && f.Message.Contains("age.column", StringComparison.Ordinal) && f.Message.Contains("the box at 317", StringComparison.Ordinal));
            // a layout line of 10: the shops' seven lines (70 px in 63) and the sheet's lists (the learned skills: 60 px in 56) no longer
            // fit their room; a line of 9 fits them all (the clean check above)
            foreach (var slot in new[] { 1, 2 })
            {
                File.WriteAllText(Path.Combine(folder, "fonts", $"slot{slot}.json"), """{ "ttf": "GridTest8.ttf", "size": 8, "lineSpacing": 2, "layout": { "line": 10 } }""");
            }
            var tall = Check(folder);
            Assert.Contains(tall, f => f.Message.StartsWith("BarterScreen: the purse, barters and menu lines: 7 rows of 10 px", StringComparison.Ordinal));
            Assert.Contains(tall, f => f.Message.StartsWith("CharacterSheetScreen: the weapon skills: 7 rows of 10 px", StringComparison.Ordinal));
            Assert.Contains(tall, f => f.Message.StartsWith("CharacterSheetScreen: the learned skills: 6 rows of 10 px", StringComparison.Ordinal)
                && f.Message.Contains("the room is 56 px", StringComparison.Ordinal));
            // a column moved too far, a list's rows under the font's line, and an area the screen does not open: refused
            File.WriteAllText(Path.Combine(folder, "interface", "layout.json"), """
                { "screens": {
                    "CharacterSheetScreen": { "age.column": { "kind": "area", "x": 250 } },
                    "BarterScreen": { "upper.rows": { "kind": "list", "rowHeight": 8, "rows": 3 }, "menu": { "kind": "area", "x": 90 } } } }
                """);
            var refused = Check(folder).Where(f => f.Severity == LanguagePackCheck.Severity.Error).Select(f => f.Message).ToList();
            Assert.Contains(refused, m => m.Contains("moved by (-37, 0): at most 24", StringComparison.Ordinal));
            Assert.Contains(refused, m => m.Contains("rowHeight 8: 10 to 16", StringComparison.Ordinal));
            Assert.Contains(refused, m => m.Contains("menu", StringComparison.Ordinal) || m.StartsWith("BarterScreen: an area", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void AnAgeBoxTextNotTranslatedYetIsMeasuredInTheEnglishNotByItsKey()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var template = TranslatorTemplate.Build(files, []);
        FontPack.LoadScalable = json => (TtfFont.Load(json, out var why), why);
        var folder = CopyOfTestPack();
        try
        {
            // the age ("{ $arg0 }") not translated yet: the docs' column (x 283, sex 9) still fits, as it does in the game, which
            // shows the English "99"; measured by its key ("exe-ds-2de7", 44 px) it overflowed both of its neighbours
            var ftl = Path.Combine(folder, "text", "zh-Hans", "test.ftl");
            File.WriteAllLines(ftl, File.ReadAllLines(ftl).Where(line => !line.StartsWith("exe-ds-2de7 ", StringComparison.Ordinal)));
            var pack = LanguagePack.Load(folder, out var problem);
            Assert.True(pack is not null, problem);
            var findings = LanguagePackCheck.Run(pack!, new GameAssets(files), template, []);
            Assert.DoesNotContain(findings, f => f.Severity == LanguagePackCheck.Severity.Overflow && f.Message.Contains("age", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void EveryOpenSlotIsInsideItsRoomAndItsCellsInsideIt()
    {
        foreach (var (screen, slots) in ScreenLayouts.OpenSlots)
        {
            foreach (var (name, open) in slots)
            {
                var (x, y, w, h) = open.Original.Rectangle!.Value;
                var room = open.Room;
                Assert.True(x >= room.X && y >= room.Y && x + w <= room.X + room.Width && y + h <= room.Y + room.Height, $"{screen} {name}");
                foreach (var (cell, at) in open.Cells ?? new Dictionary<string, int>())
                {
                    Assert.True(at >= 0 && at < w, $"{screen} {name} {cell}");
                    Assert.Contains(cell, open.CellNames);
                }
            }
        }
        Assert.Contains("age.column", ScreenLayouts.OpenSlots[CharacterSheetScreen.ScreenId].Keys);
        Assert.Contains("lines", ScreenLayouts.OpenSlots["BarterScreen"].Keys);
        Assert.DoesNotContain("menu", ScreenLayouts.OpenSlots["BarterScreen"].Keys);
    }

    [Fact]
    public void FewerRowsScrollTheShopsListsAtTheirLastRow()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var state = Simulation.NewGame.Quickstart(WorldData.Load(files), 1);
        var store = new Simulation.StoreSession(state) { Rows = { Upper = 3, Lower = 3 } };
        store.Start();
        store.UseList(store: false);
        store.PackShown(10);
        // the cursor never stands below the third row (the original's cap, 3, is its four rows less one): the list scrolls instead
        var scrolled = 0;
        for (var i = 0; i < 6; i++)
        {
            scrolled += store.MoveDown() == Simulation.ListMove.LowerScrolled ? 1 : 0;
            Assert.InRange(store.PackRow, 0, 2);
        }
        Assert.Equal(4, scrolled);
        Assert.Equal(4, store.PackTop);
    }
}
