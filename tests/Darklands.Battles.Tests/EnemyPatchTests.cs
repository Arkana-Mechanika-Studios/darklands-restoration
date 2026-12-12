using Darklands.Content;
using Darklands.Content.Formats.Exe;
using Darklands.Content.Records;
using Darklands.Core.Battles;
using Darklands.Core.Randomness;
using Darklands.Presentation.Battles;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The enemies a mod changes (release 1.3 step R3, docs/modding/RECORDS.md "Enemies"): a record of records/enemies.json names an enemy
/// type and changes the sheets of the kind it fights with (every variant, or the one it names); the battle reads them through the data
/// layer from the next battle; an item's number on a sheet takes the item's type with it. Without a mod the layer is the file, byte
/// for byte. No game text is written here: names are compared as the player's files give them.
/// </summary>
public sealed class EnemyPatchTests
{
    // the Bandit's type and the three sheets of its kind, in the player's DARKLAND.ENM
    private const int Bandit = 7;
    private static readonly int[] BanditSheets = [10, 11, 12];

    private static string Mod(string id, string enemies)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-enemy-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "enemies.json"), enemies);
        return folder;
    }

    private static GameData Layer(GameFiles files, string folder)
    {
        var game = GameData.For(files).Original;
        var (patches, findings) = RecordPatchFiles.Read(folder, game);
        Assert.Empty(findings);
        return GameData.With(files, [new ModRecords("m", "m", "1", patches)]);
    }

    /// <summary>The sheets a type's record changes are the ones the battle fights it with, at every quality (EnemySheets copies the battle's walk).</summary>
    [Fact]
    public void ATypesSheetsAreTheOnesTheBattlePicksAtEachQuality()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var assets = new BattleAssets(files);
        var enm = GameData.For(files).FileBytes("DARKLAND.ENM");
        for (var type = 0; type < 82; type++)
        {
            var sheets = EnemySheets.Of(enm, type);
            for (var quality = 1; quality <= 6; quality++)
            {
                var forces = new BattlefieldForces(assets.Enemies, assets.Items, assets.Tables, new MscRandom(1));
                var k = forces.AddKind(0, type, quality);
                Assert.True(forces.Templates[0][k] == sheets[Math.Min(quality, sheets.Count) - 1], $"type {type} quality {quality}");
            }
        }
        Assert.Equal(BanditSheets, EnemySheets.Of(enm, Bandit));
        Assert.Equal(7, EnemySheets.Sharing(enm, Bandit).Count);
    }

    [Fact]
    public void WithoutAModTheEnemiesAreTheFilesBytes()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files).Original;
        Assert.Equal(files.Read("DARKLAND.ENM"), game.FileBytes("DARKLAND.ENM"));
        Assert.Empty(game.Patches);
    }

    /// <summary>A record without "variant" changes every sheet of the kind; with it, only that one; the other kinds stay as they are.</summary>
    [Fact]
    public void ARecordChangesEveryVariantOrTheOneItNames()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var all = Layer(files, Mod("all", """{ "enemy:7": { "attributeStrength": 33, "skillEdgedWeapons": 61 } }""")).Enemies;
        foreach (var t in BanditSheets)
        {
            Assert.Equal((33, 61), (all.Templates[t].Attributes[1], all.Templates[t].Skills[0]));
            Assert.Equal(game.Enemies.Templates[t].Attributes[0], all.Templates[t].Attributes[0]);
        }
        Assert.Equal(game.Enemies.Templates[9].Attributes[1], all.Templates[9].Attributes[1]);
        Assert.Equal(game.Enemies.Templates[13].Attributes[1], all.Templates[13].Attributes[1]);

        var one = Layer(files, Mod("one", """{ "enemy:7": { "variant": 2, "attributeStrength": 33 } }""")).Enemies;
        Assert.Equal([game.Enemies.Templates[10].Attributes[1], (sbyte)33, game.Enemies.Templates[12].Attributes[1]],
            BanditSheets.Select(t => one.Templates[t].Attributes[1]).ToArray());
        // a type sharing the kind fights with the changed sheets too
        var brigand = EnemySheets.Of(game.FileBytes("DARKLAND.ENM"), 8);
        Assert.Equal(BanditSheets, brigand);
    }

    /// <summary>An item's number on a sheet takes the item's own type with it; -1 leaves no item and no type.</summary>
    [Fact]
    public void AnItemOnASheetTakesItsTypeAndNoneClearsBoth()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var layer = Layer(files, Mod("armed", """{ "enemy:7": { "weapon2": 3, "armour2": -1 } }"""));
        var sheet = layer.Enemies.Templates[10];
        Assert.Equal((sbyte)3, sheet.WeaponItems[1]);
        Assert.Equal(game.World.Items.Items[3].Type, sheet.WeaponTypes[1]);
        Assert.Equal((-1, -1), ((int)sheet.ArmourItems[1], (int)sheet.ArmourTypes[1]));
        // the first weapon and armour piece are the file's
        Assert.Equal(game.Enemies.Templates[10].WeaponItems[0], sheet.WeaponItems[0]);
        Assert.Equal(game.Enemies.Templates[10].ArmourItems[0], sheet.ArmourItems[0]);
    }

    /// <summary>A battle built after the mod is installed reads the changed sheet (the next battle); the band's bonus is added on top.</summary>
    [Fact]
    public void TheNextBattleFightsWithTheChangedSheet()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var layer = Layer(files, Mod("next", """{ "enemy:7": { "attributeEndurance": 41, "skillPolearms": 66, "weapon1": 14 } }"""));
        var assets = new BattleAssets(files);
        var forces = new BattlefieldForces(layer.Enemies, assets.Items, assets.Tables, new MscRandom(3));
        var kind = forces.Kinds[0][forces.AddKind(0, Bandit, 2)];
        Assert.Equal((41, 66), ((int)kind.Attributes[0], (int)kind.Skills[3]));
        Assert.Contains(kind.WeaponType, new[] { (sbyte)layer.World.Items.Items[14].Type, layer.Enemies.Templates[11].WeaponTypes[1] });
    }

    [Theory]
    [InlineData("""{ "enemy:7": { "variant": 4, "attributeStrength": 30 } }""", "enemy:7 variant: must be a variant of this enemy's kind: 1 to 3")]
    [InlineData("""{ "enemy:7": { "variant": "2" } }""", "enemy:7 variant: must be a variant of this enemy's kind: 1 to 3")]
    [InlineData("""{ "enemy:42": { "variant": 2 } }""", "enemy:42 variant: this enemy's kind has one variant only")]
    [InlineData("""{ "enemy:82": { "attributeStrength": 30 } }""", "enemy:82: the game has no such record: its enemy types are numbered 0 to 81")]
    [InlineData("""{ "enemy:7": { "attributeStrength": 128 } }""", "enemy:7 attributeStrength: is 128; it must be from 0 to 127")]
    [InlineData("""{ "enemy:7": { "weapon1": -2 } }""", "enemy:7 weapon1: is -2; it must be from -1 to 127")]
    [InlineData("""{ "enemy:7": { "weapon1": 91 } }""", "enemy:7 weapon1: item 91's type is 128, more than an enemy's sheet can hold (0 to 127)")]
    [InlineData("""{ "enemy:7": { "template": 3 } }""", "enemy:7 template: cannot be changed by a mod in this version")]
    [InlineData("""{ "enemy:7": { "name": "x" } }""", "enemy:7 name: is words: a language pack changes it")]
    [InlineData("""{ "enemy-template:10": { "load": 3 } }""", "enemy-template:10: is not one of the enemy types; a mod cannot change enemy templates in this version")]
    public void TheCheckSaysWhatIsWrongWithAnEnemy(string text, string expected)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (_, findings) = RecordPatchFiles.Read(Mod("checked", text), GameData.For(files).Original);
        Assert.Contains(findings, f => f.ToString().Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void TheWorkshopWritesTheVariantFirstAndTheCheckReadsItBack()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var folder = Mod("written", "{}");
        var kind = RecordCatalogue.Kind("enemy")!;
        RecordPatch[] patches = [new("enemy", 7, "weapon2", 3) { Variant = 3 }, new("enemy", 7, "attributeStrength", 30) { Variant = 3 }];
        RecordPatchFiles.Write(folder, kind, patches);
        Assert.Contains("\"enemy:7\": { \"variant\": 3, \"attributeStrength\": 30, \"weapon2\": 3 }", File.ReadAllText(RecordPatchFiles.PathOf(folder, kind)));
        var (read, findings) = RecordPatchFiles.Read(folder, GameData.For(files).Original);
        Assert.Empty(findings);
        Assert.Equal(patches.OrderBy(p => p.Field), read.OrderBy(p => p.Field));
    }

    /// <summary>The example enemy mod (docs/mods/tougher-band) passes the check and is played: the Bandit's kind, every variant, tougher.</summary>
    [Fact]
    public void TheExampleEnemyModIsPlayed()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var set = ModSet.Load([ModFolders.Read(Path.Combine(root!.FullName, "docs", "mods", "tougher-band"))], game: game);
        var mod = Assert.Single(set.Records);
        Assert.Equal(["enemy"], mod.Kinds);
        Assert.All(mod.Patches, p => Assert.Equal((Bandit, (int?)null), (p.Index, p.Variant)));
        var layer = GameData.With(files, set.Records);
        foreach (var t in BanditSheets)
        {
            var (was, now) = (game.Enemies.Templates[t], layer.Enemies.Templates[t]);
            Assert.True(now.Attributes[1] > was.Attributes[1] && now.Skills[0] > was.Skills[0] && now.ArmourQuality > was.ArmourQuality, $"sheet {t}");
        }
        // what the battle's information screen draws changes: another hand weapon, a higher grade
        var exe = DarklandsExecutable.Load(files);
        var before = EnemyInfoLines.Of(exe, game.Enemies.Types[Bandit], game.Enemies.Templates[10]);
        var after = EnemyInfoLines.Of(exe, layer.Enemies.Types[Bandit], layer.Enemies.Templates[10]);
        Assert.Equal(before.Count, after.Count);
        Assert.NotEqual(before, after);
        Assert.Contains(after, l => l.Words.StartsWith(EnemyInfoLines.Name(exe, 0x0277, game.World.Items.Items[3].Type), StringComparison.Ordinal)
            && l.Words.EndsWith(EnemyInfoLines.Grade(exe, 50), StringComparison.Ordinal));
    }

    /// <summary>The Records page's battle step: written and read back as a scenario, refused out of range, the card battle's groups.</summary>
    [Fact]
    public void AScenarioBattleIsReadBackAndChecked()
    {
        var scenario = new GameScenario { Title = "t", Card = CardDispatcher.OverlandMap, Battle = new ScenarioBattle { Type = 7, Quality = 3, Count = 5 } };
        var read = GameScenario.FromJson(scenario.ToJson(), out var error);
        Assert.Null(error);
        Assert.Equal(scenario.Battle, read!.Battle);
        Assert.Equal([7, 3, 5, -1, 0, 0, -1, 0, 0], read.Battle!.Groups);
        Assert.Null(GameScenario.FromJson((scenario with { Battle = new ScenarioBattle { Type = 82 } }).ToJson(), out error));
        Assert.Contains("enemy type 82", error, StringComparison.Ordinal);
        // a band of 8 (the battle holds 8 foes, as a card's battle may have) is read; 9 is refused
        Assert.NotNull(GameScenario.FromJson((scenario with { Battle = new ScenarioBattle { Type = 7, Count = 8 } }).ToJson(), out error));
        Assert.Null(GameScenario.FromJson((scenario with { Battle = new ScenarioBattle { Type = 7, Count = 9 } }).ToJson(), out error));
        Assert.Contains("from 1 to 8", error, StringComparison.Ordinal);
    }
}
