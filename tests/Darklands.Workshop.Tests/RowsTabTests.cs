using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.VisualTree;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// 1.2 (the translator's path): in a card text's Rows view Tab goes to the next row and Shift+Tab to the previous one, as in a
/// form; no tab is typed into the card's words (a tab there is an invisible character in the game's card); past the first or the
/// last row the focus leaves the rows, as Tab goes anywhere else.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RowsTabTests
{
    private static void Click(Window window, Visual target)
    {
        var at = target.TranslatePoint(new Point(Math.Min(20, target.Bounds.Width / 2), Math.Min(10, target.Bounds.Height / 2)), window)
            ?? throw new InvalidOperationException("not in the window");
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Window window, RawInputModifiers modifiers)
    {
        window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, "\t");
        window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, "\t");
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    // whether the keyboard's focus is inside one of the rows' fields
    private static bool InARow(Window window, IReadOnlyList<TranslationBox> rows) =>
        window.FocusManager?.GetFocusedElement() is Visual focused && rows.Any(r => r == focused || r.IsVisualAncestorOf(focused));

    // where the focus is, for a failure's message: the element, and which row holds it
    private static string Focused(Window window, IReadOnlyList<TranslationBox> rows) =>
        window.FocusManager?.GetFocusedElement() is Visual focused
            ? $"{focused.GetType().Name} in row {rows.ToList().FindIndex(r => r == focused || r.IsVisualAncestorOf(focused))} of {rows.Count}"
            : "nothing focused";

    [Fact]
    public async Task TabGoesToTheNextRowAndShiftTabBackAndNoTabIsTyped()
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-rowtab-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "fr", "Test", null, game);
            // a card text with options: an introduction and option rows
            var card = project.Entries.First(e => e.Key.StartsWith("msg:", StringComparison.Ordinal) && e.English.Contains("<opt>", StringComparison.Ordinal));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new WorkshopWindow(new WorkshopSettings { GameFolder = game }, [folder]) { Width = 1280, Height = 800 };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var editor = window.Editor!;
                editor.Select(card.Key);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var rows = editor.RowBoxes;
                Assert.True(rows.Count >= 2, $"{card.Key}: {rows.Count} rows");
                Click(window, rows[0]);
                window.KeyTextInput("a");
                Press(window, RawInputModifiers.None);
                window.KeyTextInput("b");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                // Tab went on to the second row: "b" is there, and the first row has no tab
                Assert.Equal("a", rows[0].Text);
                Assert.Equal("b", rows[1].Text);
                Press(window, RawInputModifiers.Shift);
                window.KeyTextInput("c");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal("ac", rows[0].Text);
                Assert.DoesNotContain('\t', editor.Current!.Translation ?? "");
                // Shift+Tab at the first row and Tab at the last: the focus leaves the rows (no trap), and nothing is typed in them
                Press(window, RawInputModifiers.Shift);
                Assert.False(InARow(window, rows));
                // the last row may be scrolled out of view: the cursor put there as a click would
                rows[^1].FocusText();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal($"TextArea in row {rows.Count - 1} of {rows.Count}", Focused(window, rows));
                Press(window, RawInputModifiers.None);
                Assert.False(InARow(window, rows), Focused(window, rows));
                window.KeyTextInput("z");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.DoesNotContain(rows, r => r.Text.Contains('z', StringComparison.Ordinal));
                window.Close();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                return 0;
            }, CancellationToken.None);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
