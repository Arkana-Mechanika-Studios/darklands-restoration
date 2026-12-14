using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's new saints (release 1.3 R5b), drawn without a screen, on a copy of the example mod in a temporary folder: a new
/// saint is added on a game saint, its texts and numbers set (a number out of range refused), saved and checked; the layer the page tries
/// holds it after the game's 136 with its own numbers and names; the translation template holds its texts; Try starts the game praying
/// to it at a church on its feast day. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of the panel is saved there. No game text is
/// written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class NewSaintFormTests
{
    private const int Raphael = 81, Agnes = 2;

    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    [Fact]
    public async Task ANewSaintIsAddedCheckedAndTried()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-new-saint-form").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        CopyFolder(SampleMod(), folder);
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1600 };
                window.Show();
                window.OpenMod(folder);
                var project = window.Project!;
                // the sample's own saint, St. Wayfarer (records/saints.json)
                Assert.Equal("wayside-shrine:travellers-patron", Assert.Single(project.AddedSaints).Id);
                var before = project.AddedSaints.Count;
                var kind = RecordCatalogue.Kind("saint")!;
                window.ShowKind(kind);
                window.ShowRecord(Raphael);
                // the picture: the sample's own saint (St. Wayfarer), before this test adds one
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var heading = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(window).OfType<Avalonia.Controls.TextBlock>()
                    .First(t => t.Text == "New saints");
                if (shots is { Length: > 0 })
                {
                    // the detail's scroll viewer, moved so the panel's heading is at its top
                    var scroll = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<Avalonia.Controls.ScrollViewer>(heading)!;
                    var at = Avalonia.VisualExtensions.TranslatePoint(heading, new Avalonia.Point(0, 0), (Avalonia.Visual)scroll.Content!)!.Value;
                    scroll.Offset = new Avalonia.Vector(0, Math.Max(0, at.Y - 20));
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-17-new-saints.png"));
                }

                // a name too long and a base that is not a game saint are refused
                Assert.Contains("23", window.AddNewSaint("St. A name far too long here", Raphael), StringComparison.Ordinal);
                Assert.NotNull(window.AddNewSaint("St. Wayfarer", 136));
                Assert.Equal(before, project.AddedSaints.Count);

                // a new saint on saint 81: its id from the name, its texts and numbers set, a feast day out of range refused
                Assert.Null(window.AddNewSaint("St. Wayfarer", Raphael));
                var saint = project.AddedSaints[before];
                Assert.Equal(("wayside-shrine:st-wayfarer", Raphael), (saint.Id, saint.Base));
                Assert.Null(window.SetNewSaintText(saint.Id, NewSaints.ShortNameField, "Wayfarer"));
                Assert.Null(window.SetNewSaintText(saint.Id, NewSaints.DescriptionField, "Walks beside those on the road."));
                Assert.Null(window.SetNewSaintNumber(saint.Id, NewSaints.FeastDayField, "200"));
                Assert.Null(window.SetNewSaintNumber(saint.Id, NewSaints.BackgroundField, "3"));
                Assert.NotNull(window.SetNewSaintNumber(saint.Id, NewSaints.FeastDayField, "365"));
                Assert.NotNull(window.SetNewSaintNumber(saint.Id, NewSaints.BackgroundField, "14"));
                saint = project.AddedSaints[before];
                Assert.Equal(("Wayfarer", "Walks beside those on the road."), (saint.ShortName, saint.Description));
                Assert.Equal(new Dictionary<string, int> { ["feastDay"] = 200, ["background"] = 3 }.OrderBy(n => n.Key), saint.Numbers.OrderBy(n => n.Key));
                // on saint 2 the page notes the base's condition
                Assert.Contains("able woman", Assert.Single(NewSaints.BaseNotes(Agnes)), StringComparison.Ordinal);
                // saved, read back as it is, and checked as the game checks it
                window.Save();
                Assert.True(project.SavedFilesMatch());
                Assert.Empty(window.RunCheck());
                var text = File.ReadAllText(Path.Combine(folder, "records", "saints.json"));
                Assert.Contains("\"wayside-shrine:st-wayfarer\": { \"base\": \"saint:81\", \"name\": \"St. Wayfarer\"", text, StringComparison.Ordinal);
                Assert.Contains(project.ChangeList(withGameValues: false), l => l.StartsWith("new saint \"wayside-shrine:st-wayfarer\"", StringComparison.Ordinal));
                // the layer the page tries: the saint after the game's 136 (and the mod's others), its numbers and names its own
                var number = 136 + before;
                var layered = project.Layered;
                Assert.Equal(number, layered.NewRecordCode("saint", saint.Id));
                Assert.Equal((200, 3), (layered.Saints[number].FeastDay, layered.Saints[number].Background));
                Assert.Equal(project.Game.Saints[Raphael].MinVirtue, layered.Saints[number].MinVirtue);
                Assert.Equal(("St. Wayfarer", "Wayfarer"), (layered.World.Items.Saints[number].FullName, layered.World.Items.Saints[number].ShortName));
                Assert.Equal("Walks beside those on the road.", layered.SaintDescription(number));
                // the translation template holds the new saint's texts
                var template = project.TextKeyTemplate();
                Assert.Contains("mod-wayside-shrine-saint-st-wayfarer-name = St. Wayfarer", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-saint-st-wayfarer-short = Wayfarer", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-saint-st-wayfarer-desc = Walks beside those on the road.", template, StringComparison.Ordinal);

                // Try: the first member prays to it at the church of city 3, on its feast day
                Assert.StartsWith("The game starts", window.TryNewSaint(saint.Id, 3, onFeastDay: true), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal((saint.Id, 3, (int?)200, "SaintPrayerScreen"), (scenario.NewSaint, scenario.Place, scenario.DayOfYear, scenario.Screen));

                // removed: the file no longer holds it
                Assert.True(project.RemoveNewSaint(saint.Id));
                window.Save();
                Assert.DoesNotContain("st-wayfarer", File.ReadAllText(Path.Combine(folder, "records", "saints.json")), StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }
}
