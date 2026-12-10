using System.Text.Json;
using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.World;
using Darklands.Core.Characters;
using Darklands.Presentation.Battles;

namespace Darklands.Battles.Tests;

/// <summary>
/// The data layer (<see cref="GameData"/>, release 1.3 step 1): one set of records per game folder, shared by every reader, and,
/// with no mod, exactly what the player's files hold ("resolved = decoded"). Each kind is compared with a fresh decode of its
/// file, field by field (through a JSON form of the whole record, so no field can be left out by the test).
/// </summary>
public sealed class GameDataTests
{
    /// <summary>Every public property and field, arrays included: two records with the same form hold the same values.</summary>
    private static readonly JsonSerializerOptions Form = new() { IncludeFields = true, WriteIndented = false };

    private static string Of(object? value) => JsonSerializer.Serialize(value, value?.GetType() ?? typeof(object), Form);

    [Fact]
    public void OneGameFolderHasOneLayerThatEveryDoorReturns()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var data = GameData.For(files);
        Assert.Same(data, GameData.For(files));
        Assert.Same(data.World, WorldData.Load(files));
        Assert.Same(data.Formulas, FormulaBook.Load(files, data.World));
        var battle = new BattleAssets(files);
        Assert.Same(data.Enemies, battle.Enemies);
        Assert.Same(data.World.ItemDefinitions, battle.Items);
    }

    [Fact]
    public void AReplacedFileIsReadAgain()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        // a folder object of its own: the shared one is never changed by a test
        var files = new GameFiles(shared.Root);
        var before = GameData.For(files);
        files.Replace("CONFIG.DRK", [0, 0, 0x20, 2, 7, 0, 1, 0]);
        Assert.NotSame(before, GameData.For(files));
    }

    [Fact]
    public void TheItemsSaintNamesAndFormulaNamesAreTheFilesOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = GameData.For(files).World;
        var decoded = DarklandListDecoder.DecodeBytes(files.Read("DARKLAND.LST"), "DARKLAND.LST");
        Assert.Equal(Of(decoded), Of(world.Items));
        // the rules' item definitions are the list's records, one for one
        Assert.Equal(decoded.Items.Count, world.ItemDefinitions.Count);
        for (var code = 0; code < decoded.Items.Count; code++)
        {
            var (file, rule) = (decoded.Items[code], world.ItemDefinitions[code]);
            Assert.Equal((file.Code, file.Name, file.ShortName, file.Type, file.Weight, file.Quality, file.Value, file.Rarity),
                (rule.Code, rule.Name, rule.ShortName, rule.Type, rule.Weight, rule.Quality, rule.Value, rule.Rarity));
        }
    }

    [Fact]
    public void TheCitiesPlacesAndDescriptionsAreTheFilesOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var world = GameData.For(files).World;
        Assert.Equal(Of(new DarklandCitiesDecoder().Decode(files.Read("DARKLAND.CTY"), "DARKLAND.CTY")), Of(world.Cities));
        Assert.Equal(Of(new DarklandLocationsDecoder().Decode(files.Read("DARKLAND.LOC"), "DARKLAND.LOC")), Of(world.LocationRecords));
        Assert.Equal(Of(new DarklandDescriptionsDecoder().Decode(files.Read("DARKLAND.DSC"), "DARKLAND.DSC")), Of(world.Descriptions));
        // a city's working copy is its record's bytes, and a new game's places are the file's records
        for (var city = 0; city < world.Cities.Cities.Count; city++)
        {
            Assert.Equal(world.Cities.Cities[city].RawBytes, world.LoadCity(city).ToArray());
        }
        var places = world.CreateLocations();
        Assert.Equal(world.LocationRecords.Locations.Select(r => r.RawBytes), places.Select(p => p.OriginalRecord));
    }

    [Fact]
    public void TheFormulaeAreTheFilesOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var data = GameData.For(files);
        var alchemy = AlchemyDecoder.DecodeBytes(files.Read("DARKLAND.ALC"), "DARKLAND.ALC");
        var names = data.World.Items.Formulae;
        Assert.Equal(alchemy.Formulas.Count, data.Formulas.Count);
        foreach (var (file, formula) in alchemy.Formulas.Zip(data.Formulas))
        {
            Assert.Equal((file.Index, names[file.Index].FullName, names[file.Index].ShortName, file.Description, file.MysticalNumber, file.RiskFactor),
                (formula.Index, formula.Name, formula.ShortName, formula.Description, formula.MysticNumber, formula.Risk));
            Assert.Equal(file.RawIngredientSlots.Select(i => ((sbyte)(i.Quantity & 0xFF), i.ItemCode)),
                formula.Slots.Select(i => ((sbyte)i.Count, i.Item)));
        }
    }

    [Fact]
    public void TheEnemiesAreTheFilesOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        Assert.Equal(Of(EnemyCatalogueDecoder.Decode(files.Read("DARKLAND.ENM"))), Of(GameData.For(files).Enemies));
    }

    [Fact]
    public void TheSaintsAreTheOriginalsTableAndTheFilesTexts()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var data = GameData.For(files);
        Assert.Equal(SaintTable.Count, data.Saints.Count);
        for (var saint = 0; saint < SaintTable.Count; saint++)
        {
            Assert.Equal(SaintTable.Of(saint), data.Saints[saint]);
            Assert.Equal(SaintTable.Of(saint), data.World.Saint(saint));
        }
        var texts = SaintsDecoder.DecodeBytes(files.Read("DARKLAND.SNT"), "DARKLAND.SNT");
        Assert.Equal(texts.Descriptions.Select(d => d.Text), Enumerable.Range(0, texts.Descriptions.Count).Select(data.SaintDescription));
        Assert.Equal("", data.SaintDescription(texts.Descriptions.Count));
    }
}
