using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Cards;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Characters;
using Darklands.Core.Events;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// New potions (release 1.3 step R5c; design note "R5c decisions"): a mod's records/formulae.json adds potions of its own, each on a game
/// potion, its base, with three formulae of its own. Each is one of the mods' new items (after the mod's own new items), a copy of its
/// base's record under its own name; its formulae follow the game's 66 in the layer's list, not in the item list's formula names. It is
/// drunk or thrown as its base. The played mods may add 20 in all; cards teach and test a formula by the potion's id and a grade. No game
/// text is written here: names are compared as the player's files give them.
/// </summary>
public sealed class NewPotionTests
{
    private const int Sunburst = 0x65, Firewall = 0x73;

    // where a character record holds its 22 bytes of known formulae
    private const int FormulasAt = 0x94;

    // a formula of one ingredient (item 80): mystic number, risk, count
    private static string Grade(int mystic, int risk, int count) =>
        $$"""{ "mysticNumber": {{mystic}}, "risk": {{risk}}, "ingredient1Count": {{count}}, "ingredient1Item": 80 }""";

    private static string Potion(string id, int basePotion, string name = "Pilgrim's draught", string extra = "") =>
        $$"""
        "{{id}}": { "base": "item:{{basePotion}}", "name": "{{name}}", {{extra}}
                    "grades": [ {{Grade(30, 0, 1)}}, {{Grade(40, 1, 2)}}, {{Grade(50, 2, 3)}} ] }
        """;

    private static string Mod(string id, string formulae, string? items = null, string? manifest = null)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-new-potion-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), manifest ?? $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "formulae.json"), formulae);
        if (items is not null)
        {
            File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "items.json"), items);
        }
        return folder;
    }

    // one mod's records, read as the game reads them (no finding)
    private static ModRecords Records(GameData game, string id, string formulae, string? items = null)
    {
        var read = RecordPatchFiles.Read(Mod(id, formulae, items), game, id);
        Assert.Empty(read.Findings);
        return new ModRecords(id, id, "1", read.Patches) { NewItems = read.NewItems, NewPotions = read.NewPotions };
    }

    /// <summary>
    /// A new potion on item 115, after one plain new item: item 201, a copy of its base's record under its own name and value; its
    /// formulae 66 to 68 after the game's, named as the potion where a grade names none; it is its base's origin; the game's formula
    /// names in the item list are as before.
    /// </summary>
    [Fact]
    public void ANewPotionIsANewItemWithItsFormulaeAfterTheGames()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var layer = GameData.With(files, [Records(game, "m", "{ " + Potion("m:draught", 115, extra: "\"shortName\": \"Draught\", \"value\": 7,") + " }",
            """{ "m:badge": { "standIn": "item:60", "name": "Badge" } }""")]);
        var items = layer.World.Items.Items;
        Assert.Equal((202, 200), (items.Count, game.World.Items.Items.Count));
        var potion = items[201];
        var baseItem = game.World.Items.Items[115];
        Assert.Equal(("Pilgrim's draught", "Draught", 7), (potion.Name, potion.ShortName, potion.Value));
        Assert.Equal((baseItem.Type, baseItem.Quality, baseItem.Weight), (potion.Type, potion.Quality, potion.Weight));
        Assert.Equal(baseItem.Flags, potion.Flags);
        Assert.Equal((201, 66), (layer.NewRecordCode("item", "m:draught"), layer.NewRecordCode("formula", "m:draught")));
        Assert.Equal((115, Firewall, 60), (layer.World.PotionOrigin(201), layer.World.PotionOrigin(Firewall), layer.World.PotionOrigin(60)));
        Assert.Equal([201, 201, 201, 95 + 65 / 3], new[] { 66, 67, 68, 65 }.Select(layer.World.FormulaPotion));
        Assert.Equal(69, layer.Formulas.Count);
        Assert.Equal(game.Formulas.Select(f => (f.Index, f.Name, f.MysticNumber)), layer.Formulas.Take(66).Select(f => (f.Index, f.Name, f.MysticNumber)));
        var second = layer.Formulas[67];
        Assert.Equal((67, "Pilgrim's draught", "Draught", 40, 1), (second.Index, second.Name, second.ShortName, second.MysticNumber, second.Risk));
        Assert.Equal([(2, 80)], second.Ingredients.Select(i => (i.Count, i.Item)));
        Assert.Equal(game.World.Items.Formulae.Select(n => (n.FullName, n.ShortName)), layer.World.Items.Formulae.Select(n => (n.FullName, n.ShortName)));
        Assert.Equal(201, Assert.Single(layer.NewPotions).Code);
        Assert.Equal(201, layer.NewPotionOfFormula(68)!.Code);
        Assert.Null(layer.NewPotionOfFormula(65));
    }

    [Theory]
    [InlineData("""{ "m:x": { "name": "X", "grades": [] } }""", "names no base")]
    [InlineData("""{ "m:x": { "base": "item:115", "grades": [] } }""", "has no name")]
    [InlineData("""{ "m:x": { "base": "item:115", "name": "X" } }""", "has no formulae")]
    [InlineData("""{ "m:x": { "base": "item:94", "name": "X", "grades": [] } }""", "\"item:95\" to \"item:116\"")]
    [InlineData("""{ "m:x": { "base": "item:117", "name": "X", "grades": [] } }""", "\"item:95\" to \"item:116\"")]
    [InlineData("""{ "m:x": { "base": "item:115", "name": "X", "grades": [ {}, {} ] } }""", "a list of three formulae")]
    [InlineData("""{ "m:x": { "base": "item:115", "name": "X", "standIn": "item:60", "grades": [] } }""", "takes its base's item record")]
    [InlineData("""{ "m:x": { "base": "item:115", "name": "A name far too long here", "grades": [] } }""", "20 at most")]
    [InlineData("""{ "other:x": { "base": "item:115", "name": "X", "grades": [] } }""", "starts with the id of the mod")]
    public void TheCheckRefusesWhatANewPotionCannotBe(string formulae, string expected)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var read = RecordPatchFiles.Read(Mod("m", formulae), GameData.For(new GameFiles(shared.Root)).Original, "m");
        Assert.Contains(read.Findings, f => f.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Empty(read.NewPotions);
    }

    [Theory]
    [InlineData("""{ "risk": 0, "ingredient1Count": 1, "ingredient1Item": 80 }""", "needs its \"mysticNumber\"")]
    [InlineData("""{ "mysticNumber": 30, "risk": 3, "ingredient1Count": 1, "ingredient1Item": 80 }""", "0 to 2")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 50 }""", "72 to 94")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "ingredient1Count": 1 }""", "needs its item")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "ingredient1Item": 80 }""", "needs its count")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "ingredient1Count": 1, "ingredient1Item": 80, "ingredient3Count": 1, "ingredient3Item": 81 }""", "fill the slots in order")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "potion": 3, "ingredient1Count": 1, "ingredient1Item": 80 }""", "a formula has no field")]
    [InlineData("""{ "mysticNumber": 30, "risk": 0, "name": "A formula name much too long", "ingredient1Count": 1, "ingredient1Item": 80 }""", "26 at most")]
    public void TheCheckRefusesWhatAFormulaCannotBe(string grade, string expected)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var formulae = $$"""{ "m:x": { "base": "item:115", "name": "X", "grades": [ {{grade}}, {{Grade(40, 1, 2)}}, {{Grade(50, 2, 3)}} ] } }""";
        var read = RecordPatchFiles.Read(Mod("m", formulae), GameData.For(new GameFiles(shared.Root)).Original, "m");
        Assert.Contains(read.Findings, f => f.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Empty(read.NewPotions);
    }

    [Fact]
    public void ANewPotionReadsBackAsWritten()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root)).Original;
        var one = new Core.Items.Ingredient(2, 80);
        var none = new Core.Items.Ingredient(0, 0);
        var potion = new NewPotion("m:draught", 115, "Pilgrim's \"draught\"",
        [
            new NewPotionGrade(30, 0, [one, none, none, none, none]) { Name = "Hermit's draught", ShortName = "Her Draught", Description = "A plain brew." },
            new NewPotionGrade(40, 1, [one, new Core.Items.Ingredient(1, 72), none, none, none]),
            new NewPotionGrade(50, 2, [one, none, none, none, none]),
        ]) { ShortName = "Draught", Value = 7, Weight = 2 };
        var text = RecordPatchFiles.Text(RecordCatalogue.Kind("formula")!, [], newPotions: [potion]);
        var read = RecordPatchFiles.Read(Mod("m", text), game, "m");
        Assert.Empty(read.Findings);
        Assert.True(potion.SameAs(Assert.Single(read.NewPotions)), text);
        Assert.Empty(NewPotions.Problems(potion, game));
        Assert.Equal(["its base is drunk (the character sheet), not thrown, and so is this potion"], NewPotions.BaseNotes(115));
        Assert.Contains("thrown in battle", Assert.Single(NewPotions.BaseNotes(Sunburst)), StringComparison.Ordinal);
        Assert.Contains("neither", Assert.Single(NewPotions.BaseNotes(0x61)), StringComparison.Ordinal);
        Assert.Contains("Restored", NewPotions.BaseNotes(Firewall + 1)[1], StringComparison.Ordinal);
    }

    /// <summary>
    /// The played mods may add 20 potions in all (each one of the 55 new items too): a mod whose potions would pass it is not played. A card
    /// teaches a formula by the potion's id and a grade, or a game formula by its id, and tests one with "knowsFormula"; the potion is also
    /// an item a card gives by its id. Played, the card holds the numbers.
    /// </summary>
    [Fact]
    public void ThePotionsAreLimitedAndCardsTeachAndTestAFormula()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        string Potions(string id, int count) => "{ " + string.Join(", ", Enumerable.Range(0, count).Select(i => Potion($"{id}:p{i}", 115))) + " }";
        var card = """
            "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "x",
              "options": [ { "text": "learn", "if": { "not": { "knowsFormula": "two:p0", "grade": 2 } },
                             "do": [ { "teachFormula": "two:p0", "grade": 2, "to": "leader" }, { "teachFormula": "formula:12" },
                                     { "giveItem": "two:p0" } ], "next": 2 },
                           { "text": "boast", "if": { "knowsFormula": "formula:12", "who": "anyone" }, "next": 2 },
                           { "text": "leave", "next": 2 } ] } ] } ]
            """;
        var one = Mod("one", Potions("one", 17));
        var two = Mod("two", Potions("two", 4), manifest: $$"""{ "name": "two", "version": "1", {{card}} }""");
        var full = ModSet.Load([ModFolders.Read(one), ModFolders.Read(two)], game: game);
        Assert.Single(full.Played);
        Assert.Contains(full.Log, l => l.Contains("may add 20 in all", StringComparison.Ordinal));

        var fits = Mod("two", Potions("two", 3), manifest: $$"""{ "name": "two", "version": "1", {{card}} }""");
        var room = ModSet.Load([ModFolders.Read(one), ModFolders.Read(fits)], game: game);
        Assert.True(room.Played.Count == 2, string.Join("\n", room.Log));
        // the 18th potion: item 217, formulae 117 to 119
        Assert.Contains(room.Log, l => l.Contains("two:p0 (item 217, formulae 117 to 119, on item:115)", StringComparison.Ordinal));
        var options = room.Played[1].Cards.Single().Pages[0].Options;
        Assert.Contains(options[0].Effects.Actions, a => a is CardAction.TeachFormula { Formula: 118 });
        Assert.Contains(options[0].Effects.Actions, a => a is CardAction.TeachFormula { Formula: 12 });
        Assert.Contains(options[0].Effects.Actions, a => a is CardAction.GiveItem { Code: 217 });
        Assert.Contains(options[0].Condition.Tests, t => t is CardTest.Not { Test: CardTest.KnowsFormula { Formula: 118 } });
        Assert.Contains(options[1].Condition.Tests, t => t is CardTest.KnowsFormula { Formula: 12 });
    }

    [Theory]
    [InlineData("""{ "teachFormula": "m:p0" }""", "needs its \"grade\"")]
    [InlineData("""{ "teachFormula": "formula:12", "grade": 1 }""", "leave \"grade\" out")]
    [InlineData("""{ "teachFormula": "m:p0", "grade": 4 }""", "grade")]
    [InlineData("""{ "teachFormula": "formula:66" }""", "\"formula:0\" to \"formula:65\"")]
    public void ACardsFormulaIsAGameFormulaOrANewPotionWithItsGrade(string action, string expected)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var card = $$"""
            "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "x", "options": [ { "text": "learn", "do": {{action}}, "next": 2 } ] } ] } ]
            """;
        var mod = Mod("m", "{ " + Potion("m:p0", 115) + " }", manifest: $$"""{ "name": "m", "version": "1", {{card}} }""");
        var set = ModSet.Load([ModFolders.Read(mod)], game: game);
        Assert.Empty(set.Played);
        Assert.Contains(set.Log, l => l.Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>
    /// A saved game (release 1.3 R5c, questions 4 and 6): the .SAV never holds a new formula, the companion file lists who knows it, and a
    /// brew under way is written as its base's formula of the same grade. Loaded with the mod the member knows it again and the brew is
    /// the new potion's; without it the member does not know it and the brew ends as the base, with notes; a save without the mod keeps the
    /// known formula, so it is known again once the mod is back.
    /// </summary>
    [Fact]
    public void ASavedGameListsTheNewFormulaeAndWritesABrewAsItsBase()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var folder = TempCopies.Create("darklands-new-potion-saves-");
        var set = ModSet.Load([ModFolders.Read(Mod("shrine", "{ " + Potion("shrine:draught", 115) + " }"))], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var layer = GameData.With(files, set.Records);
        var mods = new SaveMods
        {
            Active = set.Marks,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
            NewItems = Presentation.DarklandsGame.SavedNewItems(layer),
            NewPotions = [.. layer.NewPotions.Select(n => new SavedNewPotion(n.Potion.Id, n.FirstFormula, n.Potion.Base))],
        };
        Assert.Equal([new SavedNewPotion("shrine:draught", 66, 115)], mods.NewPotions);
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));

        // loaded with the mod: the first member learns grade 2 and starts brewing it; the game is saved
        var state = new SaveFolder(folder) { Mods = mods }.Load("DKSAVE1.SAV", layer.World).State;
        var member = state.Party.Slots[0];
        var record = state.Roster.Characters.IndexOf(member);
        var bytes = member.Formulas.Bytes.ToArray();
        member.LearnFormula(67);
        var slot = state.Events.Create(0, state.CurrentLocation, 2, EventKinds.Brew, 67, 50, (int)ExpiryHandler.AlchemyResult, 0, 1, 0);
        var name = new SaveFolder(folder) { Mods = mods }.Save(state, "with a new formula", true, true);
        Assert.Equal(67, state.Events[slot]!.Type);
        // the .SAV: the member's formula bytes as they were, the brew as the base's grade 2 (formula 61); the companion file lists both
        var saved = SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder, name)));
        Assert.Equal(bytes, saved.Characters[record].AsSpan(FormulasAt, Character.FormulaCount / 3).ToArray());
        var place = state.Events.All().Select(e => e.Slot).ToList().IndexOf(slot);
        Assert.Equal(61, EventRecords.Read(saved.Events[place]).Type);
        var companion = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(name))))!;
        Assert.Equal($$"""[{"record":{{record}},"formula":"shrine:draught","grade":2}]""", companion["formulae"]!.ToJsonString());
        Assert.Equal($$"""[{"event":{{place}},"potion":"shrine:draught","grade":2}]""", companion["brews"]!.ToJsonString());

        // with the mod: known again, the brew the new potion's, no note
        var withMod = new SaveFolder(folder) { Mods = mods }.Load(name, layer.World);
        Assert.Empty(withMod.Mods.Notes);
        Assert.Equal([67], withMod.State.Roster.Characters[record].NewFormulas);
        Assert.Equal(67, withMod.State.Events[place]!.Type);

        // without it: not known, the brew the base's, a note each; saved again without the mod, the known formula is kept
        var without = new SaveFolder(folder).Load(name, game.World);
        Assert.Contains(without.Mods.Notes, n => n.Contains("shrine:draught, grade 2; its mod is not loaded", StringComparison.Ordinal));
        Assert.Contains(without.Mods.Notes, n => n.Contains("ends as the game potion", StringComparison.Ordinal));
        Assert.Empty(without.State.Roster.Characters[record].NewFormulas);
        Assert.Equal(61, without.State.Events[place]!.Type);
        var again = new SaveFolder(folder).Save(without.State, "without the mod", true, true);
        var back = new SaveFolder(folder) { Mods = mods }.Load(again, layer.World);
        Assert.Equal([67], back.State.Roster.Characters[record].NewFormulas);
        Assert.Equal(61, back.State.Events[place]!.Type);
    }

    /// <summary>
    /// A member throws a new potion on the Sunburst: its line follows the game's in the Throw list, by its item code; thrown, the Sunburst's
    /// effect lands and the new potion's own stack is used up, though the game's Sunburst has the same type and quality; a game Sunburst
    /// thrown after it is taken from the game's stack.
    /// </summary>
    [Fact]
    public void ANewPotionIsThrownAsItsBaseAndTakenFromItsOwnStack()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var layer = GameData.With(new GameFiles(files.Root), [Records(GameData.For(files).Original, "m", "{ " + Potion("m:sun", Sunburst) + " }")]);
        var (_, tactics) = BattleScreenTests.Start(files, new BattleRequest(0x14, 863, [(34, 4, 2), (-1, 0, 0), (-1, 0, 0)]),
            state => state.Data = layer.World);
        var b = tactics.Battle;
        var enemy = -1;
        for (var t = 0; t < 60 * 60 * 3 && enemy < 0; t++)
        {
            b.Clock++;
            tactics.Iterate();
            if (t % 30 == 0 && tactics.Paused)
            {
                tactics.TogglePause();
            }
            enemy = Enumerable.Range(Combatant.PartySlots, 8).FirstOrDefault(i => b[i].IsAble && b[i].Level == b.LevelShown, -1);
        }
        Assert.True(enemy >= 0, "an enemy came out");
        var member = Enumerable.Range(0, Combatant.PartySlots).First(i => b[i].IsAble);
        // the new potion first: the game's search by type and quality would find it before the Sunburst
        b[member].Items.Add(new ItemStack(200, 0x8A, 30, 3, 1));
        b[member].Items.Add(new ItemStack(Sunburst, 0x8A, 30, 2, 1));
        b[member].Action = CombatAction.None;
        var list = tactics.Effects.ThrowList(member);
        Assert.Contains((6, 30, 2), list);
        Assert.Equal((200, 30, 3), list[^1]);

        void Throw(int line)
        {
            var markers = tactics.Effects.MarkerCount;
            Assert.True(tactics.OrderThrow(member, line, 30, enemy, b[enemy].Position));
            if (tactics.Paused)
            {
                tactics.TogglePause();
            }
            var landed = false;
            for (var t = 0; t < 60 * 20 && !landed; t++)
            {
                b.Clock++;
                tactics.Iterate();
                landed = tactics.Effects.MarkerCount > markers;
            }
            Assert.True(landed, "the Sunburst's effect landed");
        }
        Throw(200);
        Assert.Equal((2, 2), (b[member].Items.Single(s => s.Code == 200).Count, b[member].Items.Single(s => s.Code == Sunburst).Count));
        for (var t = 0; t < 60 * 5; t++)
        {
            b.Clock++;
            tactics.Iterate();
        }
        b[member].Action = CombatAction.None;
        Throw(6);
        Assert.Equal((2, 1), (b[member].Items.Single(s => s.Code == 200).Count, b[member].Items.Single(s => s.Code == Sunburst).Count));
    }
}
