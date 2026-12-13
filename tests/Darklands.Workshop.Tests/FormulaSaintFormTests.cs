using Avalonia.Headless;
using Darklands.Content.Records;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's formula and saint forms (release 1.3 step R4), drawn without a screen: a formula made cheaper shows its page as
/// the alchemy screen draws it, the game's beside the mod's; a gap in its ingredients is the check's finding; Try opens the bench with
/// the formula and its ingredients. A saint moved to another feast day and made easier shows its feast day and the prayer's chance;
/// Try prays to it at a church on that day. All in temporary folders. With DARKLANDS_WORKSHOP_RECORDS_SHOTS set, pictures of the two
/// forms are saved there. No game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class FormulaSaintFormTests
{
    private const int Formula = 12, Saint = 22;

    [Fact]
    public async Task AFormulaIsMadeCheaperCheckedAndBrewed()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-formula-form").FullName;
        var folder = Path.Combine(root, "cheaper-test");
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100 };
                window.Show();
                var game = Darklands.Content.GameData.For(files).Original.Formulas[Formula];
                window.NewMod(folder);
                window.ShowKind(RecordCatalogue.Kind("formula")!);
                window.ShowRecord(Formula);
                // the page before a change: the mod's is the game's
                Assert.Equal(window.FormulaLines(Formula, withMod: false), window.FormulaLines(Formula, withMod: true));

                // cheaper: an easier mystic number, one ingredient less of the first, and the last slot emptied
                var last = game.Ingredients.Count();
                Assert.Null(window.SetField("mysticNumber", (game.MysticNumber - 40).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                Assert.Null(window.SetField("ingredient1Count", "1"));
                Assert.Null(window.SetField($"ingredient{last}Count", "0"));
                Assert.Equal("Mystic number must be from 0 to 255", window.SetField("mysticNumber", "256"));
                Assert.Equal("Ingredient 1: item must be from 72 to 94", window.SetField("ingredient1Item", "58"));
                var before = window.FormulaLines(Formula, withMod: false);
                var after = window.FormulaLines(Formula, withMod: true);
                // the chance rises by 40 points (still at most 99); the emptied slot is no longer on the page
                Assert.NotEqual(before.Single(l => l.Label == "Chance").Words, after.Single(l => l.Label == "Chance").Words);
                Assert.Contains(before, l => l.Label == $"Ingredient {last}");
                Assert.DoesNotContain(after, l => l.Label == $"Ingredient {last}");
                Assert.Equal(last - 1, window.Project!.Layered.Formulas[Formula].Ingredients.Count());
                window.ShowRecord(Formula);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-13-formula-form.png"));
                }

                // saved and checked: a gap (slot 2 emptied with slot 3 still filled) is the check's finding, and filling it again clears it
                window.Save();
                Assert.Empty(window.RunCheck());
                Assert.Null(window.SetField("ingredient2Count", "0"));
                window.Save();
                Assert.Contains(window.RunCheck(), f => f.ToString().Contains("ingredient 2 is empty", StringComparison.Ordinal));
                Assert.Null(window.SetField("ingredient2Count", ""));
                window.Save();
                Assert.Empty(window.RunCheck());
                Assert.Contains($"\"formula:{Formula}\"", File.ReadAllText(Path.Combine(folder, "records", "formulae.json")), StringComparison.Ordinal);

                // Try: the bench, the first member knowing the formula and carrying its ingredients for two batches, as the mod leaves them
                Assert.StartsWith("The game starts", window.TryAlchemy(Formula, 2), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                Assert.Equal(folder, arguments[arguments.IndexOf("--mod") + 1]);
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal(("AlchemyScreen", Formula), (scenario.Screen, scenario.Formulas!.Single()));
                var first = game.Slots[0];
                Assert.Contains(scenario.Items!, i => i.Item == first.Item && i.Count == 2);
                // the emptied slot's ingredient is not given (formula 12's ingredients are five different items)
                Assert.Equal(last - 1, scenario.Items!.Count);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ASaintIsMovedToAnotherFeastDayAndPrayedToAtAChurch()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-saint-form").FullName;
        var folder = Path.Combine(root, "feast-test");
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        try
        {
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100 };
                window.Show();
                window.NewMod(folder);
                window.ShowKind(RecordCatalogue.Kind("saint")!);
                window.ShowRecord(Saint);
                Assert.Equal(window.FeastDayLine(Saint, withMod: false), window.FeastDayLine(Saint, withMod: true));

                // another feast day (day 200, 19 July) and an easier saint
                Assert.Null(window.SetField("feastDay", "200"));
                Assert.Null(window.SetField("minVirtue", "10"));
                Assert.Equal("Feast day must be from 1 to 364", window.SetField("feastDay", "365"));
                Assert.EndsWith(" 19", window.FeastDayLine(Saint, withMod: true), StringComparison.Ordinal);
                Assert.NotEqual(window.FeastDayLine(Saint, withMod: false), window.FeastDayLine(Saint, withMod: true));
                // a member of Virtue 20 now reaches the saint (its least Virtue was higher)
                Assert.NotEqual(window.SuccessLines(Saint, 20, withMod: false), window.SuccessLines(Saint, 20, withMod: true));
                window.ShowRecord(Saint);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-14-saint-form.png"));
                }

                // the least favor above the most is the check's finding
                window.Save();
                Assert.Empty(window.RunCheck());
                Assert.Null(window.SetField("minFavor", "90"));
                Assert.Null(window.SetField("maxFavor", "60"));
                window.Save();
                Assert.Contains(window.RunCheck(), f => f.ToString().Contains("is above the most", StringComparison.Ordinal));
                Assert.Null(window.SetField("minFavor", ""));
                Assert.Null(window.SetField("maxFavor", ""));
                window.Save();
                Assert.Empty(window.RunCheck());

                // Try: a prayer at the church of city 3 on the mod's feast day
                Assert.StartsWith("The game starts", window.TryPrayer(Saint, 3, onFeastDay: true), StringComparison.Ordinal);
                var arguments = Assert.Single(started).ArgumentList;
                var scenario = Darklands.Simulation.GameScenario.FromJson(File.ReadAllText(arguments[arguments.IndexOf("--scenario") + 1]), out var error)!;
                Assert.Null(error);
                Assert.Equal(("SaintPrayerScreen", Saint, RecordsTry.ChurchDistrict, 3, 200),
                    (scenario.Screen, scenario.Saints!.Single(), scenario.Card, scenario.Place, scenario.DayOfYear));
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
