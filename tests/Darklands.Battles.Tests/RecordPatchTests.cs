using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The items' and cities' fields a mod changes (release 1.3 step 2): a mod's records/items.json and records/cities.json are checked,
/// laid over the game's records in the data layer in load order (the later mod wins a field two set), recorded in a saved game's
/// companion file, and refresh the copies a saved game's packs hold of a changed item's type and weight. Without a mod the layer
/// is the files' records, byte for byte.
/// </summary>
public sealed class RecordPatchTests
{
    /// <summary>A new mod folder with a mod.json and the given record files ("items.json" → its text).</summary>
    private static string Mod(string id, params (string File, string Text)[] records)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-record-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1" }""");
        foreach (var (file, text) in records)
        {
            File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, file), text);
        }
        return folder;
    }

    private static ModRecords Records(string folder, GameData game)
    {
        var (patches, findings) = RecordPatchFiles.Read(folder, game);
        Assert.Empty(findings);
        var id = Path.GetFileName(folder);
        return new ModRecords(id, id, "1", patches);
    }

    [Fact]
    public void AModsFieldsReachTheItemsAndCitiesTheGameReads()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var item = game.World.ItemDefinitions[20];
        var mod = Mod("dearer", ("items.json", $$"""
            // comments and a trailing comma are allowed, as in mod.json
            { "item:20": { "value": {{item.Value + 50}}, "weight": {{item.Weight + 2}} }, }
            """), ("cities.json", """{ "city:3": { "shopBlacksmith": 7, "contents": "0x0006" } }"""));
        var layer = GameData.With(files, [Records(mod, game)]);
        Assert.NotSame(game, layer);
        Assert.Same(game, layer.Original);
        // the changed fields, and the rest of the record as the file holds it
        var changed = layer.World.ItemDefinitions[20];
        Assert.Equal((item.Value + 50, item.Weight + 2), (changed.Value, changed.Weight));
        Assert.Equal((item.Name, item.Type, item.Quality, item.Rarity, item.Flags), (changed.Name, changed.Type, changed.Quality, changed.Rarity, changed.Flags));
        Assert.Equal(game.World.ItemDefinitions[21], layer.World.ItemDefinitions[21]);
        Assert.Equal([20], layer.ItemCopiesChanged);
        // the city's working copy is the changed record
        var city = layer.World.LoadCity(3);
        Assert.Equal(7, city.Shop(CityShop.Blacksmith));
        Assert.Equal(0x0006, city.Contents);
        Assert.Equal(game.World.LoadCity(3).Shop(CityShop.Merchant), city.Shop(CityShop.Merchant));
        Assert.Equal(game.World.Cities.Cities[4].RawBytes, layer.World.Cities.Cities[4].RawBytes);
        // the catalogue reads the mod's value through the layer, the game's through its original
        var items = RecordCatalogue.Kind("item")!;
        Assert.Equal(item.Value + 50, items.Read(layer, 20, items.Field("value")!));
        Assert.Equal(item.Value, items.Read(layer.Original, 20, items.Field("value")!));
        // the player's files are not written
        Assert.Equal(File.ReadAllBytes(Path.Combine(files.Root, "DARKLAND.LST")), game.FileBytes("DARKLAND.LST"));
    }

    [Fact]
    public void TheLaterModWinsAFieldBothSetAndBothApplyToDifferentFields()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var first = Records(Mod("first", ("items.json", """{ "item:5": { "value": 300, "rarity": 2 } }""")), game);
        var second = Records(Mod("second", ("items.json", """{ "item:5": { "value": 400 } }""")), game);
        var log = new List<string>();
        var layer = GameData.With(files, [first, second], log.Add);
        Assert.Equal((400, 2), (layer.World.ItemDefinitions[5].Value, layer.World.ItemDefinitions[5].Rarity));
        Assert.Equal("item:5 value: mod second sets 400 over mod first's 300 (it is played after it and says so)", Assert.Single(log));
    }

    [Theory]
    [InlineData("items.json", """{ "item:999": { "value": 1 } }""", "item:999: the game has no such record: its items are numbered 0 to")]
    [InlineData("items.json", """{ "city:2": { "size": 1 } }""", "city:2: is not one of the items; it belongs in records/cities.json")]
    [InlineData("items.json", """{ "place:2": { "x": 1 } }""", "place:2: is not one of the items; it belongs in records/places.json")]
    [InlineData("items.json", """{ "shrine:badge": { "value": 1 } }""", "shrine:badge: a new item's id starts with the id of the mod that adds it: \"checked:badge\"")]
    [InlineData("items.json", """{ "item:01": { "value": 1 } }""", "item:01: the number after \"item:\" must be a record number")]
    [InlineData("items.json", """{ "item:3": { "name": "x" } }""", "item:3 name: is words: a language pack changes it, not a data mod")]
    [InlineData("items.json", """{ "item:3": { "unnamed1": 1 } }""", "item:3 unnamed1: what the game does with this field is not known yet")]
    [InlineData("items.json", """{ "item:3": { "price": 1 } }""", "item:3 price: the items have no field \"price\"")]
    [InlineData("items.json", """{ "item:3": { "weight": 256 } }""", "item:3 weight: is 256; it must be from 0 to 255")]
    [InlineData("items.json", """{ "item:3": { "weight": "4" } }""", "item:3 weight: must be a whole number")]
    [InlineData("items.json", """{ "item:3": { "weight": 1 }, "item:3": { "value": 1 } }""", "item:3: is named twice in this file")]
    [InlineData("cities.json", """{ "city:3": { "shopBlacksmith": -1 } }""", "city:3 shopBlacksmith: is -1; it must be from 0 to 127")]
    [InlineData("cities.json", """{ "city:3": { "shopBlacksmith": 128 } }""", "city:3 shopBlacksmith: is 128; it must be from 0 to 127")]
    [InlineData("cities.json", """{ "city:3": { "docks": 1 } }""", "city:3 docks: cannot be changed by a mod in this version")]
    [InlineData("towns.json", """{ }""", "records/towns.json: no kind of record is changed by this file in this version (the record files are items.json, cities.json, places.json, formulae.json, saints.json and enemies.json)")]
    [InlineData("items.json", """[ 1 ]""", "records/items.json: must be an object")]
    [InlineData("items.json", """{ "item:3": { "weight": 1 } """, "records/items.json: is not readable JSON")]
    public void TheCheckSaysWhatIsWrong(string file, string text, string expected)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // any finding leaves the whole mod out (ModSet), so what was read beside it is never played
        var (_, findings) = RecordPatchFiles.Read(Mod("checked", (file, text)), GameData.For(files));
        Assert.Contains(findings, f => f.ToString().Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    /// A shop's quality is a signed byte, but a mod is held to 0..127 (the game's own cities hold 0 to 53, and a negative quality
    /// means nothing the documents give): 127 is played, -1 is refused (the case above).
    /// </summary>
    [Fact]
    public void AShopQualityOf127IsPlayed()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var layer = GameData.With(files, [Records(Mod("best-shops", ("cities.json", """{ "city:3": { "shopBlacksmith": 127 } }""")), game)]);
        Assert.Equal(127, layer.World.LoadCity(3).Shop(CityShop.Blacksmith));
        var cities = RecordCatalogue.Kind("city")!;
        var field = cities.Field("shopBlacksmith")!;
        Assert.Equal((0, 127), (field.Spot!.Min, field.Spot.Max));
        Assert.Equal("0 to 127", field.Range);
        Assert.Equal(127, cities.Read(layer, 3, field));
    }

    [Fact]
    public void AModOfRecordsOnlyIsPlayedAndOneWithABadRecordIsNot()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var good = Mod("good", ("items.json", """{ "item:7": { "value": 9 } }"""));
        var bad = Mod("bad", ("items.json", """{ "item:7": { "value": 99999 } }"""));
        var empty = Mod("empty");
        var set = ModSet.Load([ModFolders.Read(good), ModFolders.Read(bad), ModFolders.Read(empty)], game: GameData.For(files));
        Assert.Equal(["good"], set.Played.Select(m => m.Source.Id));
        Assert.Equal(["good"], set.Marks.Select(m => m.Id));
        Assert.True(set.Modded);
        Assert.Equal(["item"], Assert.Single(set.Records).Kinds);
        Assert.Contains(set.Log, l => l.Contains("bad: records/items.json: item:7 value: is 99999", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l.Contains("(empty) has no cards and changes no record: nothing to play", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l.Contains("(good) changes 1 items", StringComparison.Ordinal));
    }

    /// <summary>A mod's id may not be a kind of record: "item:42" must name the game's item, never a mod's own record.</summary>
    [Fact]
    public void AModNamedAfterAKindOfRecordIsNotPlayed()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var set = ModSet.Load([ModFolders.Read(Mod("city", ("items.json", """{ "item:7": { "value": 9 } }""")))], game: GameData.For(files));
        Assert.Empty(set.Played);
        Assert.Contains(set.Log, l => l.Contains("\"city\" is a kind of record, which no mod may take as its id", StringComparison.Ordinal));
    }

    [Fact]
    public void TheGameInstallsTheModsLayerAndWithoutRecordsTheFilesStayAsTheyAre()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        // no record change: the layer every reader gets is the files' records (Original)
        var plainFiles = new GameFiles(shared.Root);
        var plainLayer = GameData.For(plainFiles);
        var plain = new DarklandsGame(new BattleScreenTests.SilentHost(), plainFiles) { Mods = ModSet.None() };
        Assert.Same(plainLayer, GameData.For(plainFiles));
        Assert.Empty(plainLayer.Patches);
        Assert.Equal(File.ReadAllBytes(Path.Combine(shared.Root, "DARKLAND.CTY")), plainLayer.FileBytes("DARKLAND.CTY"));
        // a mod of records: every reader of that folder gets its values
        var files = new GameFiles(shared.Root);
        var mod = Mod("installed", ("items.json", """{ "item:11": { "value": 777 } }"""));
        var game = new DarklandsGame(new BattleScreenTests.SilentHost(), files)
        {
            Mods = ModSet.Load([ModFolders.Read(mod)], game: GameData.For(files)),
        };
        Assert.Equal(777, GameData.For(files).World.ItemDefinitions[11].Value);
        Assert.Equal(777, WorldData.Load(files).ItemDefinitions[11].Value);
        Assert.Equal(777, new Presentation.Battles.BattleAssets(files).Items[11].Value);
        Assert.NotEqual(777, GameData.For(plainFiles).World.ItemDefinitions[11].Value);
        // replacing CONFIG.DRK reads the files again and keeps the mods
        files.Replace("CONFIG.DRK", [0, 0, 0x20, 2, 7, 0, 1, 0]);
        Assert.Equal(777, GameData.For(files).World.ItemDefinitions[11].Value);
        GC.KeepAlive(plain);
        GC.KeepAlive(game);
    }

    [Fact]
    public void ASavedGameRecordsTheKindsAndItsPacksTakeTheChangedWeightOnLoad()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var folder = TempCopies.Create("darklands-record-saves-");
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
        var game = GameData.For(files);
        var plainState = new SaveFolder(folder).Load("DKSAVE1.SAV", game.World).State;
        var stack = plainState.Party.Slots.SelectMany(m => m.Pack).First(s => s.Code > 0);
        var weight = (stack.Weight + 5) % 256;
        var records = Records(Mod("heavier", ("items.json", $$"""{ "item:{{stack.Code}}": { "weight": {{weight}} } }"""),
            ("cities.json", """{ "city:0": { "shopMerchant": 3 } }""")), game);
        var layer = GameData.With(files, [records]);

        // loaded with the mod: the pack's copies take the changed weight; loaded without it they stay as the .SAV holds them
        var state = new SaveFolder(folder).Load("DKSAVE1.SAV", layer.World).State;
        var count = state.Party.Slots.Sum(m => m.Pack.Count(s => s.Code == stack.Code));
        Assert.Equal(count, ModdedSaves.RefreshItemCopies(state, layer.ItemCopiesChanged));
        Assert.All(state.Party.Slots.SelectMany(m => m.Pack).Where(s => s.Code == stack.Code), s => Assert.Equal(weight, s.Weight));
        Assert.Equal(0, ModdedSaves.RefreshItemCopies(plainState, game.ItemCopiesChanged));
        Assert.Contains(plainState.Party.Slots.SelectMany(m => m.Pack), s => s.Code == stack.Code && s.Weight == stack.Weight);

        // saved with the mod: the companion file names the kinds it changes; the .SAV loads without the mod as a plain saved game
        var mark = new ModMark(records.ModId, records.ModName, records.ModVersion);
        var saves = new SaveFolder(folder) { Mods = new SaveMods { Active = [mark], Records = [(records.ModId, records.Kinds)] } };
        var name = saves.Save(state, "heavier", true, true);
        var companion = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(name))))!;
        Assert.Equal("""["item","city"]""", companion["records"]!["heavier"]!.ToJsonString());
        Assert.True(new SaveFolder(folder).IsModded(name));
        var again = new SaveFolder(folder).Load(name, game.World);
        Assert.Null(again.Mods.Problem);
        Assert.Equal([mark], again.Mods.MissingMods);
        Assert.All(again.State.Party.Slots.SelectMany(m => m.Pack).Where(s => s.Code == stack.Code), s => Assert.Equal(weight, s.Weight));
    }

    /// <summary>The example data mod (docs/mods/dearer-roads) passes the check and is played: dearer travelling gear, a city's better shops.</summary>
    [Fact]
    public void TheExampleDataModIsPlayed()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(Path.Combine(folder!.FullName, "docs", "mods", "dearer-roads"))], game: game);
        var mod = Assert.Single(set.Records);
        Assert.Equal(("dearer-roads", "Dearer roads"), (mod.ModId, mod.ModName));
        Assert.Equal(["item", "city"], mod.Kinds);
        var layer = GameData.With(files, set.Records);
        Assert.All(mod.Patches.Where(p => p.Kind == "item" && p.Field == "value"),
            p => Assert.True(layer.World.ItemDefinitions[p.Index].Value > game.World.ItemDefinitions[p.Index].Value, p.Id));
        Assert.Equal(40, layer.World.LoadCity(5).Shop(CityShop.Merchant));
    }

    [Fact]
    public void TheWorkshopWritesAKindsFileTheCheckReadsBack()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var mod = Mod("written");
        var items = RecordCatalogue.Kind("item")!;
        RecordPatch[] patches = [new("item", 12, "value", -5), new("item", 3, "kinds", 0x81), new("item", 3, "weight", 9)];
        RecordPatchFiles.Write(mod, items, patches);
        var text = File.ReadAllText(RecordPatchFiles.PathOf(mod, items));
        Assert.Contains("\"item:3\": { \"kinds\": \"0x00000081\", \"weight\": 9 },\n  \"item:12\": { \"value\": -5 }", text);
        var (read, findings) = RecordPatchFiles.Read(mod, game);
        Assert.Empty(findings);
        Assert.Equal(patches.OrderBy(p => p.Index).ThenBy(p => p.Field), read.OrderBy(p => p.Index).ThenBy(p => p.Field));
        // no city change: no cities file is made
        RecordPatchFiles.Write(mod, RecordCatalogue.Kind("city")!, patches);
        Assert.False(File.Exists(RecordPatchFiles.PathOf(mod, RecordCatalogue.Kind("city")!)));
    }
}
