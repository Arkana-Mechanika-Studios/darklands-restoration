using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page (release 1.3 step 1, beta, read only) drawn without a screen: every kind opens and lists its records, a search
/// narrows them, and a record shows one line per field. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, pictures of it are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RecordsPageTests
{
    [Fact]
    public async Task EveryKindOpensAndASearchNarrowsIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        await WorkshopWindowTests.Session.Value.Dispatch(() =>
        {
            var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
            window.Show();
            void Shot(string name)
            {
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, name + ".png"));
                }
            }
            foreach (var kind in RecordCatalogue.Kinds)
            {
                window.ShowKind(kind);
                Assert.Same(kind, window.Kind);
                Assert.NotEmpty(window.Listed);
            }
            window.ShowKind(RecordCatalogue.Kind("item")!);
            window.ShowRecord(20);
            Assert.Equal(20, window.Shown?.Index);
            Shot("records-1-items");
            Assert.Equal(20, window.Shown?.Index);
            window.ShowKind(RecordCatalogue.Kind("saint")!);
            window.ShowRecord(4);
            Assert.Equal(4, window.Shown?.Index);
            Shot("records-2-saints");
            window.ShowKind(RecordCatalogue.Kind("enemy-template")!);
            window.ShowRecord(3);
            Shot("records-3-enemy-template");
            // a search by number finds that record only
            window.ShowKind(RecordCatalogue.Kind("place")!);
            window.FindChild<Avalonia.Controls.TextBox>()!.Text = "12";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Contains(window.Listed, r => r.Index == 12);
            Assert.True(window.Listed.Count < RecordCatalogue.Kind("place")!.Rows(Darklands.Content.GameData.For(files)).Count);
            window.Close();
        }, CancellationToken.None);
    }
}

/// <summary>Finding a control in a window (the tests).</summary>
internal static class ControlSearch
{
    public static T? FindChild<T>(this Avalonia.Visual root) where T : Avalonia.Visual =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(root).OfType<T>().FirstOrDefault();
}
