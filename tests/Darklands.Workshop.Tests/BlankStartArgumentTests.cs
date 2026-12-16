using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using Darklands.Workshop.CardsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// A blank argument on the Workshop's command line (<c>""</c> or <c>"   "</c>) is taken as not given (StartArguments): the start
/// page opens as it does without one, one line says so, and nothing stops. Until 1.3 a blank pack folder stopped the Workshop at
/// its start ("The path is empty", in WorkshopApp.IsSample).
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class BlankStartArgumentTests
{
    private static readonly HashSet<string> ValueFlags = ["--game", CardsOptions.StoreFlag];

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankFolderIsLeftOutWithOneLine(string blank)
    {
        var lines = new List<string>();
        Assert.Empty(StartArguments.WithoutBlankPaths([blank], ValueFlags, lines.Add));
        Assert.Equal("start: an empty folder argument was ignored (the start page opens as without one)", Assert.Single(lines));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnOptionWithABlankValueIsLeftOutWithIt(string blank)
    {
        var lines = new List<string>();
        var kept = StartArguments.WithoutBlankPaths(["--game", blank, "--cards", @"D:\packs\fr"], ValueFlags, lines.Add);
        Assert.Equal(["--cards", @"D:\packs\fr"], kept);
        Assert.Equal("start: the empty value of --game was ignored (as if --game had not been given)", Assert.Single(lines));
    }

    [Fact]
    public void ArgumentsThatAreNotBlankStayAsTheyAre()
    {
        var lines = new List<string>();
        string[] args = ["--game", @"D:\Games\DARKLAND", "--cards", @"D:\packs\fr"];
        Assert.Equal(args, StartArguments.WithoutBlankPaths(args, ValueFlags, lines.Add));
        Assert.Empty(lines);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ABlankFolderIsNotASample(string blank)
    {
        Assert.False(WorkshopApp.IsSample(blank));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ACardsOptionWithABlankValueCountsAsNotGiven(string blank)
    {
        var options = CardsOptions.From([CardsOptions.StoreFlag, blank], null, _ => null);
        Assert.Equal(Path.Combine(WorkshopSettings.Folder, "cards"), options.StoreFolder);
    }

    /// <summary>The window itself, started with a blank folder: it opens on the start page, no pack open, nothing thrown.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TheWorkshopStartedWithABlankFolderOpensOnItsStartPage(string blank)
    {
        var session = WorkshopWindowTests.Session.Value;
        var (editorOpen, words) = await session.Dispatch(() =>
        {
            var window = new WorkshopWindow(new WorkshopSettings(), [blank]) { Width = 1280, Height = 800 };
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var shown = (window.Editor is not null,
                string.Join("\n", window.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(t => t.Text)));
            window.Close();
            return shown;
        }, CancellationToken.None);
        Assert.False(editorOpen);
        Assert.Contains("Translation packs", words, StringComparison.Ordinal);
    }
}
