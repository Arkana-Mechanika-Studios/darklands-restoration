using Avalonia.Controls;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Records page's rough spots found by the dry run of the 1.3.0-rc1 Workshop (fixed for the next Workshop beta): New mod… asks a
/// name and makes the mod's own folder, refusing the mods folder itself (RS 2); a new mod.json is readable and its name, description,
/// authors and licence are edited on the page (RS 3); a new item's stand-in starts neutral and is said in words (RS 4); Check never
/// shows the green verdict over changes not saved (RS 5); Try offers only the shops a city has and names the city (RS 6); Change many
/// on enemies lists the types it reaches outside the list (RS 8); and opening or making a mod keeps the record shown (RS 10). Game
/// names are read from the player's files at run time; no game text is written here.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class RoughSpotsTests
{
    // ---- RS 2: New mod… ----

    [Theory]
    [InlineData("My first mod", "my-first-mod")]
    [InlineData("  Traveller's Charm!! ", "traveller-s-charm")]
    [InlineData("Über-Mod 2", "ber-mod-2")]
    [InlineData("ab", "ab")]
    public void TheIdIsProposedFromTheName(string name, string id) => Assert.Equal(id, NewModDialog.IdFrom(name));

    [Fact]
    public void AnIdIsAtMost40Letters() => Assert.Equal(40, NewModDialog.IdFrom(new string('a', 38) + " bc d").Length);

    [Fact]
    public void NewModRefusesTheModsFolderAModAndAFolderInUse()
    {
        var root = Directory.CreateTempSubdirectory("dl-new-mod-place").FullName;
        try
        {
            // the game's mods folder: a README and someone else's mod
            var mods = Path.Combine(root, "mods");
            Directory.CreateDirectory(Path.Combine(mods, "someone-elses-mod"));
            File.WriteAllText(Path.Combine(mods, "README.txt"), "mods go here");
            File.WriteAllText(Path.Combine(mods, "someone-elses-mod", ModFolders.ManifestName), "{}");

            // the mods folder itself cannot become a mod (its mod.json would sit beside the other mods)
            Assert.Contains("holds mods", RecordsProject.NewFolderProblem(mods), StringComparison.Ordinal);
            var refused = Assert.Throws<IOException>(() => RecordsProject.Create(mods, "Mods", null!));
            Assert.Contains("holds mods", refused.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(Path.Combine(mods, ModFolders.ManifestName)));
            // a mod's folder, and a folder holding other files, are refused too; a new or empty one is taken
            Assert.Contains("already holds a mod", RecordsProject.NewFolderProblem(Path.Combine(mods, "someone-elses-mod")), StringComparison.Ordinal);
            var used = Directory.CreateDirectory(Path.Combine(root, "used-folder")).FullName;
            File.WriteAllText(Path.Combine(used, "notes.txt"), "mine");
            Assert.Contains("is not empty", RecordsProject.NewFolderProblem(used), StringComparison.Ordinal);
            Assert.Null(RecordsProject.NewFolderProblem(Path.Combine(mods, "my-first-mod")));
            Assert.Null(RecordsProject.NewFolderProblem(Directory.CreateDirectory(Path.Combine(root, "empty-one")).FullName));

            // the dialog's checks: a name, an id, a place that is not a mod, and the mod's own folder new
            Assert.Equal("Type the mod's name.", NewModDialog.Refusal("", "my-first-mod", mods));
            Assert.Contains("cannot be an id", NewModDialog.Refusal("My First Mod", "My First Mod", mods), StringComparison.Ordinal);
            Assert.Contains("is a kind of record", NewModDialog.Refusal("Items", "item", mods), StringComparison.Ordinal);
            Assert.Contains("is a mod itself", NewModDialog.Refusal("Mine", "my-first-mod", Path.Combine(mods, "someone-elses-mod")), StringComparison.Ordinal);
            Assert.Contains("already holds a mod", NewModDialog.Refusal("Theirs", "someone-elses-mod", mods), StringComparison.Ordinal);
            Assert.Null(NewModDialog.Refusal("My first mod", "my-first-mod", mods));
            Assert.Equal(Path.Combine(mods, "my-first-mod"), NewModDialog.Place(mods, "my-first-mod"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task TheNewModFormProposesTheIdAndTheGamesModsFolder()
    {
        var root = Directory.CreateTempSubdirectory("dl-new-mod-form").FullName;
        try
        {
            var mods = Path.Combine(root, "mods");
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var dialog = new NewModDialog(mods);
                dialog.Show();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                // nothing typed: refused, with the reason
                Assert.Equal("Type the mod's name.", dialog.Problem);
                // the id follows the name, a letter at a time; the mod goes into the mods folder, in a folder of its own
                dialog.TypeNameForTests("My");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                dialog.TypeNameForTests("My first mod");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal("my-first-mod", dialog.Id);
                Assert.Equal("My first mod", dialog.ModName);
                Assert.Equal(Path.Combine(mods, "my-first-mod"), dialog.Folder);
                Assert.Null(dialog.Problem);
                // an id typed by the modder is kept when the name changes again
                dialog.TypeIdForTests("first-try");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                dialog.TypeNameForTests("My first mod, again");
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Equal("first-try", dialog.Id);
                // the mods folder itself as the mod's place: refused when it is a mod
                Directory.CreateDirectory(mods);
                File.WriteAllText(Path.Combine(mods, ModFolders.ManifestName), "{}");
                dialog.ChooseParentForTests(mods);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                Assert.Contains("is a mod itself", dialog.Problem, StringComparison.Ordinal);
                dialog.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void TheDefaultPlaceIsTheGamesModsFolder()
    {
        var before = WorkshopApp.GameProgramFolder;
        try
        {
            WorkshopApp.GameProgramFolder = Path.Combine(Path.GetTempPath(), "Walpurgis");
            Assert.Equal(Path.Combine(Path.GetTempPath(), "Walpurgis", "mods"), RecordsWindow.DefaultModsFolder);
        }
        finally
        {
            WorkshopApp.GameProgramFolder = before;
        }
    }

    // ---- RS 3: mod.json, readable, and its About ----

    [Fact]
    public void AboutWritesTheFiveValuesAndKeepsTheRest()
    {
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-about").FullName, "about-mod");
        Directory.CreateDirectory(folder);
        var manifest = Path.Combine(folder, ModFolders.ManifestName);
        File.WriteAllText(manifest, """
            // my notes about the mod
            {
              "spec": 1,
              "id": "about-mod",
              "name": "about-mod",
              "version": "1.0.0",
              "description": "What the mod changes, in a sentence.", // to do
              "engine": ">=1.3.0 <2.0.0",
              "kinds": ["records"],
              "state": [{ "name": "inner", "kind": "flag" }]
            }
            """);
        Assert.Null(ModManifestAbout.Write(folder, new ModManifestAbout.About("Pilgrims & <roads>", "1.2.0", "Dearer roads, \"safer\" inns.",
            ModManifestAbout.SplitAuthors("Anna, , Ben Ott "), "CC-BY-4.0")));
        var text = File.ReadAllText(manifest);
        // the comments, the other keys and a nested "name" stay as written
        Assert.StartsWith("// my notes about the mod", text, StringComparison.Ordinal);
        Assert.Contains("// to do", text, StringComparison.Ordinal);
        Assert.Contains("\"engine\": \">=1.3.0 <2.0.0\"", text, StringComparison.Ordinal);
        Assert.Contains("{ \"name\": \"inner\", \"kind\": \"flag\" }", text, StringComparison.Ordinal);
        // readable characters, not <
        Assert.Contains("\"name\": \"Pilgrims & <roads>\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\\u00", text, StringComparison.Ordinal);
        // the values as the game reads them; the two missing keys added
        var info = ModFolder.From(ModFolders.Read(folder)).Info;
        Assert.Equal(("Pilgrims & <roads>", "1.2.0", "Dearer roads, \"safer\" inns.", "CC-BY-4.0"), (info.Name, info.Version, info.Description, info.Licence));
        Assert.Equal(["Anna", "Ben Ott"], info.Authors);
        // refused: no name, a version that is not three numbers; the file is left as it was
        Assert.NotNull(ModManifestAbout.Write(folder, new ModManifestAbout.About(" ", "1.0.0", "", [], "")));
        Assert.Contains("three numbers", ModManifestAbout.Write(folder, new ModManifestAbout.About("A", "1.0", "", [], "")), StringComparison.Ordinal);
        Assert.Equal(text, File.ReadAllText(manifest));
    }

    [Fact]
    public void AModJsonWithoutAnIdGetsTheValuesFirst()
    {
        var spliced = ModManifestAbout.Splice("{ \"version\": \"1.0.0\" }", [("name", "\"A\"")]);
        Assert.Equal("{\n  \"name\": \"A\", \"version\": \"1.0.0\" }", spliced);
        Assert.Equal("{\n  \"name\": \"A\"\n}", ModManifestAbout.Splice("{}", [("name", "\"A\"")]));
        Assert.Null(ModManifestAbout.Splice("[1, 2]", [("name", "\"A\"")]));
        Assert.Null(ModManifestAbout.Splice("{ \"name\": ", [("name", "\"A\"")]));
    }

    [Fact]
    public async Task ANewModIsReadableAndItsAboutIsEditedOnThePage()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-about-page").FullName;
        var folder = Path.Combine(root, "mods", "my-first-mod");
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
                window.Show();
                window.NewMod(folder, "My first mod");
                var text = File.ReadAllText(Path.Combine(folder, ModFolders.ManifestName));
                Assert.Contains($"\"engine\": \">={ModOrder.FirstSpec1Release} <2.0.0\"", text, StringComparison.Ordinal);
                Assert.Contains("\"name\": \"My first mod\"", text, StringComparison.Ordinal);
                Assert.Contains(window.Status, l => l.Contains("About, on the toolbar", StringComparison.Ordinal));
                // Check notes the placeholder description and the missing author
                Assert.Equal(2, window.Project!.AboutNotes().Count);
                window.ShowAbout();
                Assert.True(window.AboutShown);
                Assert.Null(window.SetAbout("My first mod", "1.0.1", "Swords cost more.", "Anna", "CC0-1.0"));
                Assert.Empty(window.Project.AboutNotes());
                Assert.Equal(("My first mod", "1.0.1", "Swords cost more."), window.Project.About);
                Assert.Contains("three numbers", window.SetAbout("My first mod", "one", "", "", ""), StringComparison.Ordinal);
                Assert.StartsWith("Not saved", window.Status[0], StringComparison.Ordinal);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- RS 4, 5, 6, 10: the item page ----

    [Fact]
    public async Task TheStandInIsNeutralCheckIsHonestAndTryOffersTheCitysShops()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-rough-items").FullName;
        var folder = Path.Combine(root, "rough-items");
        var started = new List<System.Diagnostics.ProcessStartInfo>();
        var workshopBefore = WorkshopSettings.Folder;
        try
        {
            WorkshopSettings.Folder = Path.Combine(root, "workshop-settings");
            RecordsTry.StartProcessForTests = start => { started.Add(start); return true; };
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 940 };
                window.Show();
                var items = RecordCatalogue.Kind("item")!;
                var game = GameData.For(files);
                var list = game.World.Items.Items;
                // RS 10: the record shown (found by its number) stays when the mod is made
                window.ShowKind(items);
                window.FindChild<TextBox>()!.Text = "5";
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.ShowRecord(5);
                var listed = window.Listed.Count;
                window.NewMod(folder);
                Assert.Same(items, window.Kind);
                Assert.Equal(5, window.Shown?.Index);
                Assert.Equal("5", window.FindChild<TextBox>()!.Text);
                Assert.Equal(listed, window.Listed.Count);

                // RS 4: on a hand weapon's page the new item's stand-in is the neutral one, said in words
                Assert.Contains("a hand weapon", RecordsWindow.StandInWords(list[5]), StringComparison.Ordinal);
                Assert.Contains("an ordinary item", RecordsWindow.StandInWords(list[RecordsWindow.DefaultStandIn]), StringComparison.Ordinal);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var words = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                Assert.Contains(RecordsWindow.StandInWords(list[RecordsWindow.DefaultStandIn]), words);
                Assert.DoesNotContain(RecordsWindow.StandInWords(list[5]), words);
                Assert.Null(window.AddNewItem("Charm", RecordsWindow.DefaultStandIn));
                Assert.Equal(RecordsWindow.DefaultStandIn, Assert.Single(window.Project!.AddedItems).StandIn);
                Assert.Contains("it is and does what that item is and does", window.Status[0], StringComparison.Ordinal);

                // RS 5: Check over changes not saved never says the game plays the mod
                Assert.Null(window.SetField("value", (items.Read(game, 5, items.Field("value")!) + 10).ToString(System.Globalization.CultureInfo.InvariantCulture)));
                window.RunCheck();
                Assert.StartsWith("The page has changes not saved yet", window.Status[0], StringComparison.Ordinal);
                Assert.DoesNotContain(window.Status, l => l.Contains("the game plays the mod", StringComparison.Ordinal));
                window.Save();
                Assert.Empty(window.RunCheck());
                Assert.Contains(window.Status, l => l == "The check of the files as saved found nothing: the game plays the mod.");
                // its About notes, which do not stop the mod
                Assert.Contains(window.Status, l => l.StartsWith("Note: the mod's description is still to be written", StringComparison.Ordinal));

                // RS 6: the shops a city has; one it lacks is refused, with the city's name; the proposed city has the most shops
                var layered = window.Project.Layered;
                var swordsmith = RecordsTry.Shops.ToList().FindIndex(s => s.Shop == 2);
                var without = Enumerable.Range(0, game.World.Cities.Cities.Count).First(c => RecordsTry.ShopQuality(layered, c, 2) <= 0);
                Assert.DoesNotContain(RecordsTry.ShopsOf(layered, without), s => s.Shop == 2);
                var cityName = game.World.Cities.Find(without)!.ShortName;
                var refused = window.TryShop(without, swordsmith);
                Assert.StartsWith($"Not started: {cityName} (city {without}) has no swordsmith", refused, StringComparison.Ordinal);
                Assert.Empty(started);
                var proposed = RecordsTry.ShopCity(layered);
                Assert.Equal(Enumerable.Range(0, game.World.Cities.Cities.Count).Max(c => RecordsTry.ShopsOf(layered, c).Count), RecordsTry.ShopsOf(layered, proposed).Count);
                // a city whose shop the mod opens offers it
                window.ShowKind(RecordCatalogue.Kind("city")!);
                window.ShowRecord(without);
                Assert.Null(window.SetField("shopSwordsmith", "30"));
                Assert.Contains(RecordsTry.ShopsOf(window.Project.Layered, without), s => s.Shop == 2);
                // the status names the city by its name
                var said = window.TryShop(without, swordsmith);
                Assert.Equal($"The game starts: the swordsmith of {cityName} (city {without}), with the mod rough-items.", said);
                Assert.Single(started);
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            WorkshopSettings.Folder = workshopBefore;
            RecordsTry.StartProcessForTests = null;
            Directory.Delete(root, recursive: true);
        }
    }

    // ---- RS 8: Change many on enemies ----

    [Fact]
    public async Task ChangeManyOnEnemiesListsTheTypesItReachesOutsideTheList()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var root = Directory.CreateTempSubdirectory("dl-rough-many").FullName;
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 1100 };
                window.Show();
                var enemies = RecordCatalogue.Kind("enemy")!;
                var game = GameData.For(files);
                var enm = game.Original.FileBytes("DARKLAND.ENM");
                // a type whose kind other types fight with, listed alone (found by its number)
                var shared = Enumerable.Range(0, game.Original.Enemies.Types.Count).First(t => EnemySheets.Sharing(enm, t).Count > 0);
                window.NewMod(Path.Combine(root, "many-mod"));
                window.ShowKind(enemies);
                window.FindChild<TextBox>()!.Text = shared.ToString(System.Globalization.CultureInfo.InvariantCulture);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                window.ShowRecord(shared);
                var listed = window.Listed.Select(r => r.Index).ToHashSet();
                Assert.Contains(shared, listed);
                var also = window.ManyAlsoChanged();
                Assert.NotEmpty(also);
                Assert.All(also, a => Assert.DoesNotContain(a.Type, listed));
                Assert.All(EnemySheets.Sharing(enm, shared).Where(t => !listed.Contains(t)), t => Assert.Contains(also, a => a.Type == t));
                // said in the panel before Apply, and in the strip after it
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var words = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
                Assert.Contains(words, w => w.StartsWith($"Also changed: {also.Count} enemy type(s) not in the list", StringComparison.Ordinal));
                window.ChangeMany("attributeStrength", 20);
                Assert.Contains(window.Status, l => l.StartsWith("Also changed:", StringComparison.Ordinal));
                // the items have no such types
                window.ShowKind(RecordCatalogue.Kind("item")!);
                Assert.Empty(window.ManyAlsoChanged());
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
