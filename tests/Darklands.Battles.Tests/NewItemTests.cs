using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Persistence;
using Darklands.Presentation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// New items (release 1.3 step R5; design note "R5 decisions"): a mod's records/items.json adds items of its own, each the game item
/// it names as its stand-in under its own name and fields; the check refuses what a new item cannot be; the played mods add 55 at
/// most; a saved game holds the stand-ins and its companion file where they are, so the items come back with the mod and the stand-ins
/// stay without it.
/// </summary>
public sealed class NewItemTests
{
    private const string Badge = "wayside-shrine:pilgrim-badge";
    private const int IronSpike = 60;

    /// <summary>A new mod folder with a mod.json (<paramref name="manifest"/>: its text, else a bare one) and its records/items.json.</summary>
    private static string Mod(string id, string items, string? manifest = null)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-new-item-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), manifest ?? $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "items.json"), items);
        return folder;
    }

    private static string SampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }

    /// <summary>The sample's pilgrim's badge is the iron spike under its own name: the spike's type and kind bits, its own value and trade bit.</summary>
    [Fact]
    public void TheSamplesBadgeIsItsStandInUnderItsOwnNameAndFields()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(SampleMod())], game: game);
        Assert.True(set.Cards.HasModCards, string.Join("\n", set.Log));
        Assert.Contains(set.Log, l => l.Contains($"adds 1 new item(s): {Badge} (200)"));
        var layer = GameData.With(files, set.Records);
        Assert.Equal(200, layer.NewItemCode(Badge));
        Assert.Equal(Badge, layer.NewItem(200)!.Item.Id);
        Assert.Null(layer.NewItem(199));

        // the badge, then the sample's pilgrim's draught (a new potion is a new item too, 1.3 R5c: 201)
        var items = layer.World.Items.Items;
        Assert.Equal(202, items.Count);
        Assert.Equal("Pilgrim's draught", items[201].Name);
        Assert.Equal(200, game.World.Items.Items.Count);
        var spike = items[IronSpike];
        var badge = items[200];
        Assert.Equal(("Pilgrim's badge", "Badge"), (badge.Name, badge.ShortName));
        Assert.Equal(spike.Type, badge.Type);
        Assert.Equal(spike.Flags.Take(4), badge.Flags.Take(4));
        Assert.Equal((8, spike.Weight, spike.Quality, spike.Rarity), (badge.Value, badge.Weight, badge.Quality, badge.Rarity));
        Assert.Equal(0x80, badge.Flags[4] & 0x80);
        Assert.True(layer.World.ItemDefinitions[200].CannotBeTraded);
        // the saints' and formulae's names after the items are read as before (the game's 136 saints, then the sample's own, 1.3 R5b)
        Assert.Equal(game.World.Items.Saints.Select(s => s.FullName), layer.World.Items.Saints.Take(136).Select(s => s.FullName));
        Assert.Equal("St. Wayfarer", Assert.Single(layer.World.Items.Saints.Skip(136)).FullName);
        Assert.Equal(game.Formulas.Select(f => f.Name), layer.Formulas.Take(66).Select(f => f.Name));
        Assert.Equal(["Pilgrim's draught", "Pilgrim's draught", "Pilgrim's draught"], layer.Formulas.Skip(66).Select(f => f.Name));
        // the sample's cards hold the badge's number, and the robbers' card teaches the draught's grade 1 (formula 66)
        Assert.Contains(set.Played[0].Cards.Single(c => c.Number == 367).Pages.Single(p => p.Id == "won").Effects.Actions,
            a => a is CardAction.TeachFormula { Formula: 66 });
        var shrine = set.Played[0].Cards.Single(c => c.Number == 366);
        Assert.Contains(Badge, set.Played[0].NewItemsNamed);
        Assert.Contains(shrine.Pages.Single(p => p.Id == "fulfilled").Effects.Actions, a => a is CardAction.GiveItem { Code: 200 });
    }

    /// <summary>What a new item cannot be: the check names the record and field and says why.</summary>
    [Theory]
    [InlineData("""{ "m:thing": { "standIn": "item:95", "name": "Thing" } }""", "m:thing standIn", "potions")]
    [InlineData("""{ "m:thing": { "standIn": "item:64", "name": "Thing" } }""", "m:thing standIn", "the lockpick")]
    [InlineData("""{ "m:thing": { "standIn": "item:15", "name": "Thing" } }""", "m:thing standIn", "rope")]
    [InlineData("""{ "m:thing": { "standIn": "item:140", "name": "Thing" } }""", "m:thing standIn", "quest items")]
    [InlineData("""{ "m:thing": { "standIn": "item:180", "name": "Thing" } }""", "m:thing standIn", "an empty slot")]
    [InlineData("""{ "m:thing": { "standIn": "item:200", "name": "Thing" } }""", "m:thing standIn", "item:0 to item:199")]
    [InlineData("""{ "m:thing": { "standIn": 60, "name": "Thing" } }""", "m:thing standIn", "as \"item:60\"")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "Thing", "type": 3 } }""", "m:thing type", "takes its stand-in's type")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "A name longer than twenty" } }""", "m:thing name", "20 at most")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "Thing", "shortName": "Much too long" } }""", "m:thing shortName", "10 at most")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "Thing", "weight": 300 } }""", "m:thing weight", "0 to 255")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "Thing", "notTraded": 1 } }""", "m:thing notTraded", "must be true")]
    [InlineData("""{ "m:thing": { "standIn": "item:60", "name": "Thing", "colour": 1 } }""", "m:thing colour", "has no field")]
    [InlineData("""{ "m:thing": { "name": "Thing" } }""", "m:thing", "names no stand-in")]
    [InlineData("""{ "m:thing": { "standIn": "item:60" } }""", "m:thing", "has no name")]
    [InlineData("""{ "other:thing": { "standIn": "item:60", "name": "Thing" } }""", "other:thing", "starts with the id of the mod")]
    [InlineData("""{ "m:Thing_1": { "standIn": "item:60", "name": "Thing" } }""", "m:Thing_1", "lower-case")]
    public void TheCheckRefusesWhatANewItemCannotBe(string items, string where, string why)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var files = RecordPatchFiles.Read(Mod("m", items), game, "m");
        Assert.Empty(files.NewItems);
        Assert.Contains(files.Findings, f => f.Where == where && f.Message.Contains(why, StringComparison.Ordinal));
    }

    /// <summary>A sound new item beside a change to a game item: both are read, and the Workshop's writer keeps both.</summary>
    [Fact]
    public void ANewItemAndAGameItemsChangeShareTheFileAndTheWriterKeepsBoth()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var mod = Mod("m", """{ "item:20": { "value": 99 }, "m:thing": { "standIn": "item:60", "name": "Thing", "weight": 4 } }""");
        var files = RecordPatchFiles.Read(mod, game, "m");
        Assert.Empty(files.Findings);
        Assert.Equal([new RecordPatch("item", 20, "value", 99)], files.Patches);
        Assert.Equal([new NewItem("m:thing", IronSpike, "Thing", Weight: 4)], files.NewItems);
        RecordPatchFiles.Write(mod, RecordCatalogue.Kind("item")!, files.Patches, files.NewItems);
        var again = RecordPatchFiles.Read(mod, game, "m");
        Assert.Equal(files.Patches, again.Patches);
        Assert.Equal(files.NewItems, again.NewItems);
    }

    /// <summary>The played mods add 55 new items at most: the mod whose items pass the limit is left out whole, the one before it is played.</summary>
    [Fact]
    public void TheModWhoseNewItemsPassFiftyFiveIsLeftOut()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        static string Items(string mod, int n) =>
            "{ " + string.Join(", ", Enumerable.Range(1, n).Select(i => $$"""
                "{{mod}}:thing-{{i}}": { "standIn": "item:60", "name": "Thing {{i}}" }
                """)) + " }";
        var first = Mod("first", Items("first", 50));
        var second = Mod("second", Items("second", 6));
        var set = ModSet.Load([ModFolders.Read(first), ModFolders.Read(second)], game: game);
        Assert.Equal(["first"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.Contains("adds 6 new item(s), and the mods before it 50") && l.Contains("55 new items in all"));
        var layer = GameData.With(game.Files, set.Records);
        Assert.Equal(250, layer.World.Items.Items.Count);
        Assert.Equal(249, layer.NewItemCode("first:thing-50"));
    }

    /// <summary>A card that names a new item no played mod adds leaves its mod out; one that names another played mod's item is played.</summary>
    [Fact]
    public void ACardNamingANewItemNoPlayedModAddsLeavesItsModOut()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        static string Card(string item) => $$"""
            { "name": "giver", "version": "1",
              "cards": [ { "number": 400, "savesAs": 2, "pages": [ { "text": "x", "do": { "giveItem": "{{item}}" }, "next": 2 } ] } ] }
            """;
        var adder = Mod("adder", """{ "adder:thing": { "standIn": "item:60", "name": "Thing" } }""");
        var giver = Mod("giver", "{}", Card("adder:thing"));
        var set = ModSet.Load([ModFolders.Read(adder), ModFolders.Read(giver)], game: game);
        Assert.Equal(["adder", "giver"], set.Played.Select(m => m.Source.Id));
        var given = set.Played[1].Cards[0].Pages[0].Effects.Actions.OfType<CardAction.GiveItem>().Single();
        Assert.Equal(200, given.Code);

        var alone = ModSet.Load([ModFolders.Read(Mod("giver", "{}", Card("adder:thing")))], game: game);
        Assert.Empty(alone.Played);
        Assert.Contains(alone.Log, l => l.Contains("its cards name the item \"adder:thing\", which no played mod adds"));
    }

    /// <summary>
    /// A game saved with the badge in a pack, in a place's store and in the battle's loot: the .SAV and the battle file hold the iron
    /// spike (the pack's copy of the weight the spike's), the companion file lists the three places, and the game playing keeps the
    /// badge. Loaded with the mod the badge comes back in each; loaded without it, the party has the spike and the mod is named missing.
    /// </summary>
    [Fact]
    public void ASavedGameHoldsTheStandInAndTheBadgeComesBackWithTheMod()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var folder = TempCopies.Create("darklands-new-item-saves-");
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
        var set = ModSet.Load([ModFolders.Read(SampleMod())], game: game);
        var layer = GameData.With(files, set.Records);
        var badge = layer.World.ItemDefinitions[200];
        var spike = layer.World.ItemDefinitions[IronSpike];
        // a heavier badge than the spike, so the pack's copy of the weight shows which item it is
        Assert.Equal(1, spike.Weight);
        var mods = new SaveMods
        {
            Active = set.Marks,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
            NewItems = [.. DarklandsGame.SavedNewItems(layer).Select(n => n with { Weight = 3 })],
        };

        var state = new SaveFolder(folder).Load("DKSAVE1.SAV", layer.World).State;
        var member = state.Party.Slots[0];
        var entry = member.Pack.Stacks;
        member.Pack[entry] = new ItemStack(200, badge.Type, 25, 1, 3);
        member.Pack.Stacks = (sbyte)(entry + 1);
        var record = state.Roster.Characters.IndexOf(member);
        // a place's store of one entry (the offset table's word for store 1 at bytes 2..3, then its count and entry), and the loot file
        state.ItemStores.Load([4, 1, 4, 0, 1, 200, 0, 30, 2]);
        state.BattleFile = new Core.Battles.BattleFile { Loot = [3, 0, 0x10, 20, 1, 5, 200, 0, (byte)badge.Type, 25, 1, 3] };
        var name = new SaveFolder(folder) { Mods = mods }.Save(state, "with the badge", true, true);

        // the game playing keeps the badge everywhere
        Assert.Equal(200, member.Pack[entry].Code);
        Assert.Equal(200, state.BattleFile.Loot![6]);
        // the .SAV holds the spike, its weight in the pack's copy
        var sav = SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder, name)));
        var saved = sav.Characters[record].AsSpan(CharacterRecords.PackAt + 6 * entry, 6);
        Assert.Equal((IronSpike, 0, spike.Weight), (saved[0], saved[1], (int)saved[5]));
        Assert.Equal(IronSpike, sav.Cache[5]);
        var companion = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(name))))!;
        Assert.Equal(
            $$"""[{"in":"character","at":[{{record}},{{entry}}],"item":"{{Badge}}","standIn":60},{"in":"loot","at":[1],"item":"{{Badge}}","standIn":60},{"in":"store","at":[1,0],"item":"{{Badge}}","standIn":60}]""",
            new JsonArray([.. companion["items"]!.AsArray().Select(n => n!.DeepClone()).OrderBy(n => (string?)n!["in"], StringComparer.Ordinal)]).ToJsonString());

        // with the mod: the badge in all three, the pack's weight its own
        var withMod = new SaveFolder(folder) { Mods = mods }.Load(name, layer.World);
        Assert.Null(withMod.Mods.Problem);
        Assert.Empty(withMod.Mods.Notes);
        var back = withMod.State.Roster.Characters[record].Pack[entry];
        Assert.Equal((200, 3), (back.Code, back.Weight));
        Assert.Equal(200, withMod.State.ItemStores.File[5]);
        Assert.Equal(200, withMod.State.BattleFile!.Loot![6]);

        // without it: the spike stays, and the mod is named missing
        var without = new SaveFolder(folder).Load(name, game.World);
        Assert.Equal(["The wayside shrine 1.3.0"], without.Mods.MissingMods.Select(m => m.ToString()));
        Assert.Equal((IronSpike, spike.Weight), (without.State.Roster.Characters[record].Pack[entry].Code, without.State.Roster.Characters[record].Pack[entry].Weight));
        Assert.Equal(IronSpike, without.State.ItemStores.File[5]);
        Assert.Equal(IronSpike, without.State.BattleFile!.Loot![6]);
    }

    /// <summary>A played mod's new item is named by its own text key, which a translation of the mod gives; the game's items keep theirs.</summary>
    [Fact]
    public void ANewItemsNameIsKeyedByItsId()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var set = ModSet.Load([ModFolders.Read(SampleMod())], game: GameData.For(files));
        try
        {
            GameData.Use(files, set.Records);
            Assert.Equal("mod:wayside-shrine/item-pilgrim-badge-name", DataNames.Item(200));
            Assert.Equal("mod:wayside-shrine/item-pilgrim-badge-short", DataNames.ItemShort(200));
            Assert.Equal("lst:item/60.name", DataNames.Item(IronSpike));
        }
        finally
        {
            GameData.Use(files, []);
        }
        Assert.Equal("lst:item/200.name", DataNames.Item(200));
    }
}
