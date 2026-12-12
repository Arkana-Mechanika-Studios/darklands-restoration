using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The start page's Tools section: a card for the Cards page and one for the Records page (beta), each with a sentence on what it
/// does and an Open button that opens that page in a window of its own, as the menu's Cards… and Records… do (without a game folder
/// the buttons are off). With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, the start page is saved there as a picture.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class StartToolsTests
{
    [Fact]
    public async Task TheRecordsCardOpensTheRecordsPage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new WorkshopWindow(new WorkshopSettings { GameFolder = files.Root }, []) { Width = 1280, Height = 960 };
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var start = window.StartPageForTests;
            Assert.NotNull(start);

            // the four tools are on the page (Pictures and Sounds since 1.3), with the words that say what they do
            var words = string.Join("\n", window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text));
            Assert.Contains("Tools", words, StringComparison.Ordinal);
            Assert.Contains("Change the game's items, cities and enemies for a mod", words, StringComparison.Ordinal);
            Assert.Contains("A mod's own pictures for its cards", words, StringComparison.Ordinal);
            Assert.Equal(["Cards", "Pictures", "Records", "Sounds"], start.ToolButtons.Keys.Order(StringComparer.Ordinal));
            Assert.All(start.ToolButtons.Values, b => Assert.True(b.IsEnabled));

            // the section scrolled into view, the start page as the player sees it
            window.GetVisualDescendants().OfType<ScrollViewer>().First().ScrollToEnd();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            if (shots is { Length: > 0 })
            {
                Directory.CreateDirectory(shots);
                window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "start-page-tools.png"));
            }

            // Open Records: the Records page, in a window of its own
            Assert.Null(window.RecordsForTests);
            start.ToolButtons["Records"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var records = window.RecordsForTests;
            Assert.NotNull(records);
            Assert.True(records.IsVisible);
            // a second click brings the same window forward instead of opening another
            start.ToolButtons["Records"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Same(records, window.RecordsForTests);
            records.Close();

            // Open Pictures and Open Sounds: each page in a window of its own
            start.ToolButtons["Pictures"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            start.ToolButtons["Sounds"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(window.PicturesForTests?.IsVisible);
            Assert.True(window.SoundsForTests?.IsVisible);
            window.PicturesForTests!.Close();
            window.SoundsForTests!.Close();
            window.Close();
        }, CancellationToken.None);
    }
}
