using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Core;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// The formulae's and the saints' numbers a mod changes (release 1.3 step R4): records/formulae.json and records/saints.json are
/// checked field by field and as whole records (a formula's ingredients in order, a saint's favor limits), and laid over the game's
/// records in the data layer, so the brewing and the prayers read the mod's numbers at once. Without a mod the layer serves the
/// file's formulae and the program's saint table exactly.
/// </summary>
public sealed class FormulaSaintPatchTests
{
    private static string Mod(string id, params (string File, string Text)[] records)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-formula-mod-"), id);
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
        return new ModRecords(Path.GetFileName(folder), "m", "1", patches);
    }

    /// <summary>Without a mod the saints' numbers the layer serves are the program's table, every field of every saint.</summary>
    [Fact]
    public void TheSaintsBytesReadBackAsTheProgramsTable()
    {
        Assert.Equal(SaintTable.All, SaintNumbers.Read(SaintNumbers.Bytes(SaintTable.All)));
        if (GameFolder.Files is { } files)
        {
            Assert.Equal(SaintTable.All, GameData.For(files).Saints);
        }
    }

    [Fact]
    public void AModsFormulaNumbersReachTheBrewingAtOnce()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var formula = game.Formulas[12];
        var first = formula.Slots[0];
        var mod = Mod("cheaper", ("formulae.json", $$"""
            { "formula:12": { "mysticNumber": {{formula.MysticNumber - 30}}, "risk": 0, "ingredient1Count": 1, "ingredient1Item": {{first.Item}} } }
            """));
        var layer = GameData.With(files, [Records(mod, game)]);
        var changed = layer.Formulas[12];
        Assert.Equal((formula.MysticNumber - 30, 0, 1), (changed.MysticNumber, changed.Risk, changed.Slots[0].Count));
        // the rest of the formula and every other formula as the file holds them
        Assert.Equal(formula.Slots.Skip(1), changed.Slots.Skip(1));
        Assert.Equal((formula.Name, formula.Description), (changed.Name, changed.Description));
        Assert.All(Enumerable.Range(0, 66).Where(i => i != 12), i => Assert.Equal(Numbers(game.Formulas[i]), Numbers(layer.Formulas[i])));
        // the brewing chance takes the mod's mystic number: 30 points more for the same alchemist
        Assert.Equal(BrewingChance(formula.MysticNumber) + 30, BrewingChance(changed.MysticNumber));
        // the catalogue reads the field from the layer
        var kind = RecordCatalogue.Kind("formula")!;
        Assert.Equal(1, kind.Read(layer, 12, kind.Field("ingredient1Count")!));

        static int BrewingChance(int mystic) => Brewing.SuccessChance(20, 20, mystic, 0, 1);
        static string Numbers(Darklands.Core.Items.Formula f) => $"{f.MysticNumber} {f.Risk} {string.Join(",", f.Slots)}";
    }

    [Fact]
    public void AModsSaintNumbersReachThePrayerChanceAtOnce()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var saint = game.Saints[22];
        var mod = Mod("feast", ("saints.json", """{ "saint:22": { "feastDay": 200, "minVirtue": 10, "baseChance": 40 } }"""));
        var layer = GameData.With(files, [Records(mod, game)]);
        Assert.Equal(saint with { FeastDay = 200, MinVirtue = 10, BaseChance = 40 }, layer.Saints[22]);
        // the rules read a saint through the world the game state holds: the layer's
        Assert.Equal(layer.Saints[22], layer.World.Saint(22));
        Assert.All(Enumerable.Range(0, SaintTable.Count).Where(i => i != 22), i => Assert.Equal(game.Saints[i], layer.Saints[i]));
        // the prayer screen's date: day 200 is 19 July
        Assert.Equal((6, 19), (Quests.MonthOf(layer.Saints[22].FeastDay), Quests.DayOfMonth(layer.Saints[22].FeastDay)));
    }

    /// <summary>
    /// A mod's feast day moves the saint's-day refund (restoration R-3d8065, Restored): St.Christopher moved to day 200 (19 July) gives
    /// half the offer back on 19 July and nothing on his own day, 26 July; Original gives nothing on either.
    /// </summary>
    [Fact]
    public void AModsFeastDayMovesTheSaintsDayRefund()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var layer = GameData.With(files, [Records(Mod("feast", ("saints.json", """{ "saint:22": { "feastDay": 200, "minVirtue": 0 } }""")), game)]);
        int Refund(GameData data, RulePreset preset, int month, int day)
        {
            // the game's records as the card engine gives them to a game when it starts (CardContext.Engine)
            var s = NewGame.Quickstart(data.World, 1);
            s.Data = data.World;
            s.Behaviour = OriginalBehaviour.Of(preset);
            s.Date = s.Date with { Month = (short)month, Day = (short)day };
            s.Party.Slots[0][Core.Characters.Attribute.DivineFavor] = 60;
            var prayer = new SaintPrayer(s, 0, 22, PrayerMode.ForParty);
            while (prayer.Favor < 30 && prayer.OfferMore())
            {
            }
            return prayer.FeastDayRefund;
        }
        Assert.Equal(207, game.Saints[22].FeastDay);
        Assert.True(Refund(layer, RulePreset.Restored, 6, 19) > 0);
        Assert.Equal(0, Refund(layer, RulePreset.Restored, 6, 26));
        Assert.True(Refund(game, RulePreset.Restored, 6, 26) > 0);
        Assert.Equal(0, Refund(layer, RulePreset.Original, 6, 19));
        Assert.Equal(0, Refund(layer, RulePreset.Fixed, 6, 19));
    }

    /// <summary>
    /// The example mod (docs/mods/feast-and-brew) passes the check and is played: formula 12 with a lower mystic number and four
    /// ingredients, the rest of it the game's; St. Edward the Confessor's feast day on 5 January, his other numbers the game's.
    /// </summary>
    [Fact]
    public void TheExampleFormulaAndSaintModIsPlayed()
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
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(Path.Combine(root!.FullName, "docs", "mods", "feast-and-brew"))], game: game.Original);
        var mod = Assert.Single(set.Records);
        Assert.Equal(["formula", "saint"], mod.Kinds.Order());
        var layer = GameData.With(files, set.Records);
        var (was, now) = (game.Formulas[12], layer.Formulas[12]);
        Assert.Equal((137, 97), (was.MysticNumber, now.MysticNumber));
        Assert.Equal((5, 4), (was.Ingredients.Count(), now.Ingredients.Count()));
        Assert.Equal(was.Ingredients.Take(4), now.Ingredients);
        Assert.Equal(was.RiskWord, now.RiskWord);
        Assert.Equal(game.Saints[41] with { FeastDay = 5 }, layer.Saints[41]);
        Assert.Equal((0, 5), (Quests.MonthOf(5), Quests.DayOfMonth(5)));
    }

    [Theory]
    [InlineData("formulae.json", """{ "formula:0": { "mysticNumber": 256 } }""", "formula:0 mysticNumber: is 256; it must be from 0 to 255")]
    [InlineData("formulae.json", """{ "formula:0": { "risk": 3 } }""", "formula:0 risk: is 3; it must be from 0 to 2")]
    [InlineData("formulae.json", """{ "formula:0": { "ingredient1Count": 100 } }""", "formula:0 ingredient1Count: is 100; it must be from 0 to 99")]
    [InlineData("formulae.json", """{ "formula:0": { "ingredient1Item": 58 } }""", "formula:0 ingredient1Item: is 58; it must be from 72 to 94")]
    [InlineData("formulae.json", """{ "formula:0": { "ingredient1Count": 0 } }""", "formula:0 ingredient1Count: a formula needs at least one ingredient")]
    [InlineData("formulae.json", """{ "formula:0": { "ingredient2Count": 0 } }""", "formula:0 ingredient3Count: ingredient 2 is empty, so the ingredients end there and ingredient 3 would never be used")]
    [InlineData("formulae.json", """{ "formula:0": { "potion": 1 } }""", "formula:0 potion: what the game does with this field is not known yet")]
    [InlineData("formulae.json", """{ "formula:66": { "risk": 1 } }""", "formula:66: the game has no such record: its formulae are numbered 0 to 65")]
    [InlineData("saints.json", """{ "saint:3": { "feastDay": 365 } }""", "saint:3 feastDay: is 365; it must be from 1 to 364")]
    [InlineData("saints.json", """{ "saint:3": { "feastDay": 0 } }""", "saint:3 feastDay: is 0; it must be from 1 to 364")]
    [InlineData("saints.json", """{ "saint:3": { "minVirtue": 100 } }""", "saint:3 minVirtue: is 100; it must be from 0 to 99")]
    [InlineData("saints.json", """{ "saint:3": { "baseChance": 101 } }""", "saint:3 baseChance: is 101; it must be from 0 to 100")]
    [InlineData("saints.json", """{ "saint:3": { "minFavor": 60, "maxFavor": 50 } }""", "saint:3 minFavor: the least Divine Favor (60) is above the most (50)")]
    [InlineData("saints.json", """{ "saint:3": { "background": 2 } }""", "saint:3 background: cannot be changed by a mod in this version")]
    [InlineData("saints.json", """{ "saint:3": { "use": 3 } }""", "saint:3 use: cannot be changed by a mod in this version")]
    [InlineData("saints.json", """{ "saint:136": { "baseChance": 1 } }""", "saint:136: the game has no such record: its saints are numbered 0 to 135")]
    public void TheCheckSaysWhatIsWrong(string file, string text, string expected)
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (_, findings) = RecordPatchFiles.Read(Mod("checked", (file, text)), GameData.For(files));
        Assert.Contains(findings, f => f.ToString().Contains(expected, StringComparison.Ordinal));
    }

    /// <summary>Fields that agree are played: a formula shortened to two ingredients (the rest emptied in order), a saint's limits moved together.</summary>
    [Fact]
    public void RecordsThatAgreeArePlayed()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        var (patches, findings) = RecordPatchFiles.Read(Mod("agreeing",
            ("formulae.json", """{ "formula:0": { "ingredient3Count": 0, "ingredient4Count": 0, "ingredient5Count": 0 } }"""),
            ("saints.json", """{ "saint:3": { "minFavor": 70, "maxFavor": 80 } }""")), game);
        Assert.Empty(findings);
        var layer = GameData.With(files, [new ModRecords("agreeing", "a", "1", patches)]);
        Assert.Equal(2, layer.Formulas[0].Ingredients.Count());
        Assert.Equal((70, 80), (layer.Saints[3].MinFavor, layer.Saints[3].MaxFavor));
    }
}
