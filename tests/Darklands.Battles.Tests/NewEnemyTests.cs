using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.Battles;
using Darklands.Core.Randomness;
using Darklands.Presentation.Battles;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// New enemy types (release 1.3 step R5a; design note "R5a decisions"): a mod's records/enemies.json adds types of its own, each a game
/// type, its base, with copies of the base's sheets numbered after the game's 71 and its own name and numbers; the copies fight as the
/// base's sheets do (the rules the game keys by a sheet's number ask the sheet it copies); another mod's change to the base does not reach
/// them; the played mods' new types take 185 sheets at most; cards name a new type by its id. No game text is written here: names are
/// compared as the player's files give them.
/// </summary>
public sealed class NewEnemyTests
{
    // the Bandit's type and the three sheets of its kind, in the player's DARKLAND.ENM
    private const int Bandit = 7;
    private static readonly int[] BanditSheets = [10, 11, 12];

    // the Hell Locust's type and its one sheet, 0x3D, which always carries potion 0x73
    private const int HellLocust = 56;

    private static string Mod(string id, string enemies, string? manifest = null)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-new-enemy-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), manifest ?? $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "enemies.json"), enemies);
        return folder;
    }

    // the layer with one mod's records, read as the game reads them (no finding)
    private static GameData Layer(GameFiles files, string id, string enemies)
    {
        var game = GameData.For(files).Original;
        var read = RecordPatchFiles.Read(Mod(id, enemies), game, id);
        Assert.Empty(read.Findings);
        return GameData.With(files, [new ModRecords(id, id, "1", read.Patches) { NewEnemies = read.NewEnemies }]);
    }

    /// <summary>
    /// A new type on the Bandit: three sheets after the game's 71, copies of the Bandit's with the mod's numbers (on every sheet, and the
    /// third variant's own), each remembering the game sheet it copies; the type after the game's 82 names its first sheet, the Bandit's
    /// flags and the mod's name. The game's records are as before.
    /// </summary>
    [Fact]
    public void ANewTypeCopiesItsBasesSheetsWithItsOwnNumbers()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var layer = Layer(files, "m", """
            { "m:road-robber": { "base": "enemy:7", "name": "Road robber", "attributeStrength": 24, "skillEdgedWeapons": 40,
                                 "variants": { "3": { "armourQuality": 40, "attributeStrength": 30 } } } }
            """);
        var enemies = layer.Enemies;
        Assert.Equal((71 + 3, 82 + 1), (enemies.Templates.Count, enemies.Types.Count));
        Assert.Equal((71, 82), (game.Enemies.Templates.Count, game.Enemies.Types.Count));
        var type = enemies.Types[82];
        Assert.Equal((71, "Road robber", game.Enemies.Types[Bandit].Flags, Bandit), ((int)type.Template, type.Name, type.Flags, type.Origin));
        for (var v = 0; v < 3; v++)
        {
            var copy = enemies.Templates[71 + v];
            var source = game.Enemies.Templates[BanditSheets[v]];
            Assert.Equal((71 + v, BanditSheets[v]), (copy.Index, copy.Origin));
            Assert.Equal((source.Image, source.VariantCount, source.FirstPalette, source.Byte12), (copy.Image, copy.VariantCount, copy.FirstPalette, copy.Byte12));
            Assert.Equal(v == 2 ? 30 : 24, (int)copy.Attributes[1]);
            Assert.Equal(40, (int)copy.Skills[0]);
            Assert.Equal(v == 2 ? 40 : source.ArmourQuality, copy.ArmourQuality);
            Assert.Equal(source.WeaponItems, copy.WeaponItems);
        }
        // a game sheet's origin is itself
        Assert.All(enemies.Templates.Take(71), t => Assert.Equal(t.Index, t.Origin));
        Assert.Equal(82, layer.NewRecordCode("enemy", "m:road-robber"));
        Assert.Equal("m:road-robber", layer.NewEnemy(82)!.Enemy.Id);
        Assert.Null(layer.NewEnemy(81));
    }

    /// <summary>Another mod's change to the base (a tougher band) does not reach a new type built on it: the copies are of the game's sheets.</summary>
    [Fact]
    public void AnotherModsChangeToTheBaseDoesNotReachTheNewType()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var tougher = RecordPatchFiles.Read(Mod("tougher", """{ "enemy:7": { "attributeStrength": 29 } }"""), game, "tougher");
        var robbers = RecordPatchFiles.Read(Mod("robbers", """{ "robbers:road-robber": { "base": "enemy:7", "name": "Road robber" } }"""), game, "robbers");
        var layer = GameData.With(files,
        [
            new ModRecords("tougher", "tougher", "1", tougher.Patches),
            new ModRecords("robbers", "robbers", "1", robbers.Patches) { NewEnemies = robbers.NewEnemies },
        ]);
        Assert.Equal(29, (int)layer.Enemies.Templates[10].Attributes[1]);
        Assert.Equal(game.Enemies.Templates[10].Attributes[1], layer.Enemies.Templates[71].Attributes[1]);
    }

    /// <summary>
    /// A battle builds a new type as it builds the game's: its kind holds its sheet's number (71 in the identity's high byte), its name and
    /// numbers; a copy of the Hell Locust's sheet carries the potion that sheet always carries (the origin answers the number check).
    /// </summary>
    [Fact]
    public void ABattleBuildsANewTypeAndTheCopyKeepsTheRulesOfItsSheet()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var layer = Layer(files, "m", """
            { "m:road-robber": { "base": "enemy:7", "name": "Road robber", "attributeEndurance": 41 },
              "m:locust": { "base": "enemy:56", "name": "Pale locust" } }
            """);
        var assets = new BattleAssets(files);
        var forces = new BattlefieldForces(layer.Enemies, assets.Items, assets.Tables, new MscRandom(3));
        var robber = forces.Kinds[0][forces.AddKind(0, 82, 1)];
        Assert.Equal((0x47, "Road robber", 41), (robber.Identity >> 8, robber.Name, (int)robber.Attributes[0]));
        var locust = forces.Kinds[0][forces.AddKind(0, 83, 1)];
        var game = new BattlefieldForces(layer.Enemies, assets.Items, assets.Tables, new MscRandom(3));
        var gameLocust = game.Kinds[0][game.AddKind(0, HellLocust, 1)];
        Assert.Contains(locust.Items, i => i.Code == 0x73);
        Assert.Equal(gameLocust.Items.Count(i => i.Code == 0x73), locust.Items.Count(i => i.Code == 0x73));
        Assert.Equal(0x3D, forces.SheetOrigin(locust.Identity >> 8));
        // a number after the last type is still refused, as the game's 0x52 was
        Assert.Equal(-1, forces.AddKind(0, 84, 1));
    }

    /// <summary>Without a mod the layer's catalogue is the file's: 71 sheets and 82 types, each its own origin.</summary>
    [Fact]
    public void WithoutAModTheCatalogueIsTheFiles()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root)).Original;
        Assert.Equal((71, 82), (game.Enemies.Templates.Count, game.Enemies.Types.Count));
        Assert.Empty(game.NewEnemies);
        Assert.All(game.Enemies.Types, t => Assert.Equal(t.Index, t.Origin));
    }

    /// <summary>What a new type cannot be: the check names the record and field and says why.</summary>
    [Theory]
    [InlineData("""{ "m:x": { "base": "enemy:82", "name": "X" } }""", "m:x base", "\"enemy:0\" to \"enemy:81\"")]
    [InlineData("""{ "m:x": { "base": 7, "name": "X" } }""", "m:x base", "one of the game's enemy types")]
    [InlineData("""{ "m:x": { "name": "X" } }""", "m:x", "names no base")]
    [InlineData("""{ "m:x": { "base": "enemy:7" } }""", "m:x", "has no name")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "A name longer than twenty" } }""", "m:x name", "20 at most")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "template": 3 } }""", "m:x template", "takes its sheets' looks")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "castsSpells": 1 } }""", "m:x castsSpells", "takes its sheets' looks")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "attributeStrength": 128 } }""", "m:x attributeStrength", "from 0 to 127")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "weapon1": 91 } }""", "m:x weapon1", "more than an enemy's sheet can hold")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "colour": 1 } }""", "m:x colour", "have no field")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "variant": 2 } }""", "m:x variant", "in \"variants\"")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "variants": { "4": { "armourQuality": 9 } } } }""", "m:x variants 4", "\"1\" to \"3\"")]
    [InlineData("""{ "m:x": { "base": "enemy:42", "name": "X", "variants": { "1": { "armourQuality": 9 } } } }""", "m:x variants 1", "one variant only")]
    [InlineData("""{ "m:x": { "base": "enemy:7", "name": "X", "variants": { "2": { "name": "Y" } } } }""", "m:x variants 2 name", "the whole type's")]
    [InlineData("""{ "other:x": { "base": "enemy:7", "name": "X" } }""", "other:x", "starts with the id of the mod")]
    [InlineData("""{ "m:Road_1": { "base": "enemy:7", "name": "X" } }""", "m:Road_1", "lower-case")]
    public void TheCheckRefusesWhatANewTypeCannotBe(string enemies, string where, string why)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var files = RecordPatchFiles.Read(Mod("m", enemies), game, "m");
        Assert.Empty(files.NewEnemies);
        Assert.Contains(files.Findings, f => f.Where == where && f.Message.Contains(why, StringComparison.Ordinal));
    }

    /// <summary>A mod's file reads back as the Workshop writes it: base, name, the numbers, then the variants'.</summary>
    [Fact]
    public void ANewTypeReadsBackAsWritten()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var enemy = new NewEnemy("m:road-robber", Bandit, "Road robber",
            [new NewEnemyField("skillEdgedWeapons", 40), new NewEnemyField("attributeStrength", 24), new NewEnemyField("armourQuality", 40, 3)]);
        Assert.Equal("""
            "m:road-robber": { "base": "enemy:7", "name": "Road robber", "attributeStrength": 24, "skillEdgedWeapons": 40, "variants": { "3": { "armourQuality": 40 } } }
            """, NewEnemies.Text(enemy));
        Assert.Empty(NewEnemies.Problems(enemy, game));
        var folder = Mod("m", "{}");
        RecordPatchFiles.Write(folder, RecordCatalogue.Kind("enemy")!, [], newEnemies: [enemy]);
        var read = RecordPatchFiles.Read(folder, game, "m");
        Assert.Empty(read.Findings);
        var back = Assert.Single(read.NewEnemies);
        Assert.Equal((enemy.Id, enemy.Base, enemy.Name), (back.Id, back.Base, back.Name));
        Assert.Equal(enemy.Fields.OrderBy(f => f.Field, StringComparer.Ordinal), back.Fields.OrderBy(f => f.Field, StringComparer.Ordinal));
    }

    /// <summary>
    /// The played mods' new types take 185 sheets at most: a mod whose types would pass it is refused whole, naming it; the mods before it
    /// are played. A card names a new type by its id, and holds its number once the mods are numbered.
    /// </summary>
    [Fact]
    public void TheSheetsAreLimitedAndCardsNameANewTypeByItsId()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        // 61 types on the Bandit take 183 sheets; one more Bandit copy would take 186
        string Types(string mod, int n) => "{" + string.Join(",", Enumerable.Range(1, n)
            .Select(i => $"\"{mod}:r{i}\": {{ \"base\": \"enemy:7\", \"name\": \"R{i}\" }}")) + "}";
        var card = """
            { "name": "second", "version": "1", "cards": [ { "number": 400, "name": "$Secnd00", "savesAs": 2, "picture": 145, "pages": [
                { "id": "start", "text": "Robbers.", "options": [ { "text": "Fight.", "next": "fight" } ] },
                { "id": "fight", "battle": { "field": "road", "foes": [ { "enemy": "first:r2", "count": 2 } ] },
                  "won": "start", "fled": "start", "beaten": "start", "surrendered": "start" } ] } ] }
            """;
        var first = ModFolders.Read(Mod("first", Types("first", 61)));
        var second = ModFolders.Read(Mod("second", Types("second", 1), card));
        var set = ModSet.Load([first, second], game: game);
        Assert.Contains(set.Log, l => l.Contains("adds 61 new enemy type(s): first:r1 (82, on enemy:7)", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l.Contains("second", StringComparison.Ordinal) && l.Contains("185 sheets in all", StringComparison.Ordinal));
        Assert.Equal(["first"], set.Played.Select(m => m.Source.Id));

        // with room, the second mod is played and its card holds the first mod's type's number
        var room = ModSet.Load([ModFolders.Read(Mod("first", Types("first", 2))), ModFolders.Read(Mod("second", Types("second", 1), card))], game: game);
        Assert.True(room.Played.Count == 2, string.Join("\n", room.Log));
        var battle = room.Played[1].Cards.Single().Pages.Single(p => p.Id == "fight").Battle!;
        Assert.Equal(83, battle.Foes.Single().Type);
    }
}
