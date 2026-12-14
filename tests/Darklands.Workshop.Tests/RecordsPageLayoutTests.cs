using Avalonia.Headless;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's layout, drawn without a screen, with a copy of the example mod open in a temporary folder: for every kind of
/// record, every panel of the page shown fits the page's width, so no paragraph or panel border runs past the right edge (the page
/// was once measured wider than it is drawn: its spacing was the scroll viewer's padding). With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a
/// picture of the New saints and New enemy types panels is saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RecordsPageLayoutTests
{
    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    [Fact]
    public async Task EveryPanelFitsThePagesWidth()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-records-layout").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        foreach (var file in Directory.EnumerateFiles(SampleMod(), "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(SampleMod(), file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1600 };
                window.Show();
                window.OpenMod(folder);
                // a record with a panel of the mod's own where the kind has one: the Bandit (the road robbers' base), St. Julian
                //   (St. Wayfarer's base)
                foreach (var (kind, record, shot) in RecordCatalogue.Kinds.Select(k => (k, k.Word switch { "enemy" => 7, "saint" => 81, _ => 0 },
                    k.Word switch { "enemy" => ("New enemy types", "records-18-layout-new-enemies.png"), "saint" => ("New saints", "records-19-layout-new-saints.png"), _ => default })))
                {
                    window.ShowKind(kind);
                    window.ShowRecord(record);
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    var page = window.GetLogicalDescendants().OfType<ScrollViewer>()
                        .Single(s => s.Content is ContentControl { Content: StackPanel });
                    var column = ((ContentControl)page.Content!).Bounds.Width;
                    var panels = ((StackPanel)((ContentControl)page.Content!).Content!).Children;
                    foreach (var panel in panels)
                    {
                        var title = panel.GetLogicalDescendants().OfType<TextBlock>().FirstOrDefault(t => !string.IsNullOrEmpty(t.Text))?.Text;
                        Assert.True(panel.Bounds.Right <= column + 0.5,
                            $"{kind.Word} {record}: the panel \"{title}\" is {panel.Bounds.Width:0} wide in a page of {column:0}");
                    }
                    if (shots is { Length: > 0 } && shot.Item1 is { } heading)
                    {
                        // the page scrolled so the panel's heading is at its top
                        var top = window.GetLogicalDescendants().OfType<TextBlock>().First(t => t.Text == heading);
                        var at = Avalonia.VisualExtensions.TranslatePoint(top, new Avalonia.Point(0, 0), (Avalonia.Visual)page.Content!)!.Value;
                        page.Offset = new Avalonia.Vector(0, Math.Max(0, at.Y - 20));
                        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                        Directory.CreateDirectory(shots);
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, shot.Item2));
                    }
                }
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
