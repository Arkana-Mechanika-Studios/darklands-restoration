using Avalonia.Headless;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop's look at a mod's items, saints and texts (release 1.3, V1): Check names each item and saint from the player's
/// files and notes a take nothing guards and a translation's missing or unused keys; Copy keys gives the English template. With
/// DARKLANDS_WORKSHOP_RECORDS_SHOTS set, a picture of the Records page after Check and Copy keys is saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class ModCardCheckTests
{
    // a copy of the repository's example mod (docs/mods/wayside-shrine), found from the tests' folder up
    internal static string CopyExampleMod(string into)
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "docs", "mods", "wayside-shrine")))
        {
            at = at.Parent;
        }
        var from = Path.Combine(at!.FullName, "docs", "mods", "wayside-shrine");
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(into, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        return into;
    }

    [Fact]
    public void TheExampleHasNoNotesAndItsTemplateHoldsEveryText()
    {
        var root = Directory.CreateTempSubdirectory("dl-modcards").FullName;
        try
        {
            var folder = CopyExampleMod(Path.Combine(root, "wayside-shrine"));
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            Assert.Empty(ModCardCheck.Notes(mod, "wayside-shrine", folder));
            var template = ModCardCheck.KeyTemplate(mod);
            Assert.Contains("\nmod-wayside-shrine-card-366-shrine =\n    A stone's throw from the gate of $PlaceName", template, StringComparison.Ordinal);
            Assert.Contains("\nmod-wayside-shrine-card-366-shrine-option-4 =\n    ...light a candle at the shrine.", template, StringComparison.Ordinal);
            Assert.Contains("gives you a gift for the road: $ItemName.", template, StringComparison.Ordinal);
            Assert.Contains("# card 366, page \"no-room\"", template, StringComparison.Ordinal);
            // forty-five texts: the shrine's twenty-one pages and its ten option lines (the shrine's eight, the pilgrim's question's two);
            // the robbers' six pages and two option lines (1.3 V5); the pilgrimage's title and five journal entries (1.3 V6); the
            // badge's four pages and its option line are among the shrine's (1.3 R5); the pilgrim on the road's five pages and four
            // option lines (1.3 V7); the gate's two lines (1.3 V8): fifty-six
            Assert.Equal(56, template.Split('\n').Count(l => l.StartsWith("mod-", StringComparison.Ordinal)));
            Assert.Equal(2, template.Split('\n').Count(l => l == "# line on the cityGate to card 366"));
            Assert.Contains("...stop at the old pilgrim's shrine by the road.", template, StringComparison.Ordinal);
            Assert.Contains("...go to the old pilgrim, who is waving to you.", template, StringComparison.Ordinal);
            Assert.Contains("\nmod-wayside-shrine-quest-pilgrimage-title =\n    A pilgrimage to three shrines", template, StringComparison.Ordinal);
            Assert.Contains("# quest \"pilgrimage\", journal entry \"late\"", template, StringComparison.Ordinal);
            Assert.Contains("\nmod-wayside-shrine-card-366-again =\n    The old pilgrim is sitting by his shrine again", template, StringComparison.Ordinal);
            Assert.Contains("\nmod-wayside-shrine-card-366-blessed =\n    $ChosenOneName prays with the old pilgrim", template, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void AValueDeclaredButNeverSetOrNeverReadIsANote()
    {
        var root = Directory.CreateTempSubdirectory("dl-modcards").FullName;
        try
        {
            var folder = Path.Combine(root, "test-mod");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ModFolder.ManifestName), """
                { "state": { "unused": { "kind": "flag" }, "neverSet": { "kind": "counter" }, "neverRead": { "kind": "date" },
                             "both": { "kind": "flag", "scope": "place" } },
                  "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [
                    { "id": "p", "text": "Hello", "do": [ { "set": "neverRead", "to": "today" }, { "set": "both", "to": true, "for": { "days": 3 } } ],
                      "options": [ { "text": "a", "if": "state.neverSet > 2 and state.both(city:7)", "next": 2 }, { "text": "b", "next": 2 } ] } ] } ] }
                """);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            var notes = ModCardCheck.Notes(mod, "test-mod", folder).Select(n => n.ToString()).ToList();
            Assert.Contains(notes, n => n.Contains("state \"unused\": is declared but no card sets or reads it", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("state \"neverSet\": is read but no card sets it: it is always 0", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("state \"neverRead\": is set but no card reads it", StringComparison.Ordinal));
            Assert.DoesNotContain(notes, n => n.Contains("state \"both\"", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>
    /// A card's battle (1.3 V5): a field with a setup of its own, three groups of three kinds (the battle shows two looks at once) and
    /// results after which no page settles the members who left the field are notes; the example's battle has none.
    /// </summary>
    [Fact]
    public void ABattlesOwnFieldThreeKindsAndUnsettledResultsAreNotes()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-modcards").FullName;
        try
        {
            var folder = Path.Combine(root, "test-mod");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ModFolder.ManifestName), """
                { "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [
                    { "id": "fight", "battle": { "field": 49, "foes": [ { "enemy": "enemy:7", "count": 2 }, { "enemy": "enemy:3", "count": 2 }, { "enemy": "enemy:30", "count": 2 } ] },
                      "won": "home", "fled": 2, "beaten": "lost" },
                    { "id": "home", "text": "x", "do": { "rejoin": true }, "next": 2 },
                    { "id": "lost", "text": "x", "next": "gone" },
                    { "id": "gone", "text": "y", "do": { "dropAway": true }, "next": 2 } ] } ] }
                """);
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            var notes = ModCardCheck.Notes(mod, "test-mod", folder, GameData.For(files)).Select(n => n.ToString()).ToList();
            Assert.Contains(notes, n => n.Contains("card 366, page \"fight\": field 0x31 has a timer", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("card 366, page \"fight\": its three groups are three different kinds", StringComparison.Ordinal));
            // won and beaten settle them (beaten a page later); fled goes straight to a card
            Assert.Contains(notes, n => n.Contains("card 366, page \"fight\": after fled no page calls \"rejoin\" or \"dropAway\"", StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ATranslationsMissingAndUnusedKeysAndAnUnguardedTakeAreNotes()
    {
        var root = Directory.CreateTempSubdirectory("dl-modcards").FullName;
        try
        {
            var folder = Path.Combine(root, "test-mod");
            Directory.CreateDirectory(Path.Combine(folder, "text", "qps"));
            File.WriteAllText(Path.Combine(folder, ModFolder.ManifestName), """
                { "cards": [ { "number": 366, "savesAs": 2, "name": "$Test00", "pages": [
                    { "id": "p", "text": "Hello", "options": [ { "text": "take", "do": { "takeItem": "item:58" }, "next": 2 }, { "text": "go", "next": 2 } ] },
                    { "id": "two words", "text": "x", "do": { "fame": -2 }, "next": "t" },
                    { "id": "t", "test": { "skill": "Healing", "chance": "150" }, "next": 2, "otherwise": 3 } ] } ] }
                """);
            File.WriteAllText(Path.Combine(folder, "text", "qps", "cards.ftl"), "mod-test-mod-card-366-p = [Hello]\nmod-test-mod-card-366-gone = [old]\n");
            var mod = ModFolder.From(ModFolders.Read(folder));
            Assert.Empty(mod.Problems);
            var notes = ModCardCheck.Notes(mod, "test-mod", folder).Select(n => n.ToString()).ToList();
            Assert.Contains(notes, n => n.Contains("card 366, page \"p\", option 1: takes item:58 but no \"has\"", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("page \"two words\"", StringComparison.Ordinal) && n.Contains("cannot be translated", StringComparison.Ordinal));
            // a fame loss follows the original's bug under the Original preset; a chance that never changes is kept in 1..99
            Assert.Contains(notes, n => n.Contains("page \"two words\": a fame loss uses the game's fame-cost rule: under the Original preset it follows the original's bug", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.Contains("page \"t\": the test's chance is always 150, kept at 99", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.StartsWith("text/qps: 2 text(s) not translated", StringComparison.Ordinal)
                && n.Contains("mod-test-mod-card-366-p-option-1", StringComparison.Ordinal));
            Assert.Contains(notes, n => n.StartsWith("text/qps: 1 key(s) no page of the mod has", StringComparison.Ordinal)
                && n.Contains("mod-test-mod-card-366-gone", StringComparison.Ordinal));
            // the page whose id cannot be a key is left out of the template
            Assert.DoesNotContain("two words", ModCardCheck.KeyTemplate(mod), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CheckNamesTheItemsAndSaintsAndCopyKeysGivesTheTemplate()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-modcards").FullName;
        try
        {
            var folder = CopyExampleMod(Path.Combine(root, "wayside-shrine"));
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
                window.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.OpenMod(folder);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Empty(window.RunCheck());
                // the ids with their names from the player's files (only shown: the mod holds the numbers)
                var item = GameData.For(files).World.Items.Items[58].Name;
                Assert.Contains(window.Status, l => l.Contains($"option 1: gives item:58 ({item}) to leader", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains($"option 4: asks whether anyone has item:58 ({item})", StringComparison.Ordinal));
                // the shrine's own saint (1.3 R5b), named by its id and the mod's name for it
                Assert.Contains(window.Status, l => l.Contains("page \"saint\": teaches wayside-shrine:travellers-patron (St. Wayfarer) to leader", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("page \"light\": the opposite: asks whether leader knows wayside-shrine:travellers-patron (St. Wayfarer)", StringComparison.Ordinal));
                // the blessing (1.3 V2 + V3): the prayer's Religion test and the standing it raises
                Assert.Contains(window.Status, l => l.Contains("option 2: tests Religion (best:Religion), chance skill(chosen, Religion) + 15, practised", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("page \"blessed\": standing +1 to +3 at here (the place shown; on the road the nearest city)", StringComparison.Ordinal));
                // its state (1.3 V4): the values it declares, where cards set and read them
                Assert.Contains(window.Status, l => l.Contains("state: visits (a counter)", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("state: blessed (a flag per place)", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("page \"visit\": asks \"state.visits >= 1\"", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("page \"shrine\": sets state.visits to state.visits + 1", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("option 2: the opposite: asks \"state.blessed\"", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("page \"blessed\": sets state.blessed to true at here (the place shown; on the road the nearest city) for 30 day(s)", StringComparison.Ordinal));
                // the robbers' battle (1.3 V5): the band named from the player's files, where each result leads, and who comes back
                //   (the robbers: the mod's own enemy type, 1.3 R5a, named by its id and the mod's name)
                Assert.Contains(window.Status, l => l.Contains("card 367, page \"fight\": a battle on the road (field 0x2F): 3 to 5 x wayside-shrine:road-robbers (Road robber) at quality lore / 4 + 1; "
                    + "won: page \"won\", fled: page \"fled\", beaten: page \"beaten\", surrendered: page \"surrendered\"", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("card 367, page \"won\": brings back the members who left the battle's field", StringComparison.Ordinal));
                // the pilgrim's draught (1.3 R5c), taught by its id and grade, the formula named from the layer
                Assert.Contains(window.Status, l => l.Contains("card 367, page \"won\": teaches the formula wayside-shrine:pilgrims-draught, grade 1 (Pilgrim's draught) to best:Alchemy", StringComparison.Ordinal));
                Assert.Contains(window.Status, l => l.Contains("card 367, page \"beaten\": lets the members who left the battle's field go for good", StringComparison.Ordinal));
                // the only note is the picture's advised size (the user's painting, 1586x992): none of the cards'
                Assert.DoesNotContain(window.Status, l => l.StartsWith("Note: mod.json", StringComparison.Ordinal) || l.StartsWith("Note: text/", StringComparison.Ordinal));
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-8-mod-state-check.png"));
                }
                var template = window.CopyKeys().GetAwaiter().GetResult();
                Assert.NotNull(template);
                Assert.Contains("mod-wayside-shrine-card-366-saint =", template, StringComparison.Ordinal);
                Assert.DoesNotContain(item, template, StringComparison.Ordinal);
                // the cards' and lines' 56 texts, the pilgrim's badge's name and short name (1.3 R5), the road robbers' name (1.3 R5a) and St. Wayfarer's
                //   name, short name and description (1.3 R5b), the pilgrim's draught's name and short name and its three formulae's (1.3 R5c)
                Assert.Contains(window.Status, l => l.StartsWith("Copied 70 text key(s) in English", StringComparison.Ordinal));
                Assert.Contains("mod-wayside-shrine-formula-pilgrims-draught-1-name = Pilgrim's draught", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-saint-travellers-patron-name = St. Wayfarer", template, StringComparison.Ordinal);
                Assert.Contains("mod-wayside-shrine-enemy-road-robbers-name = Road robber", template, StringComparison.Ordinal);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-6-mod-copy-keys.png"));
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
