using Darklands.Content;
using Darklands.Content.Formats.Maps;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Darklands.Simulation.Overland;

namespace Darklands.Battles.Tests;

/// <summary>
/// A mod's changes to the game's places (records/places.json, release 1.3 step R6; design note "R6 decisions", Q16 to Q19): for new
/// games only; a village moves and is drawn and entered at its new square, a city does not move, the dragon lairs stay the game's,
/// a moved place stands on land; a place may lead to one of the mod's own cards, which a save holds as its savesAs; a game keeps
/// its own places whichever mods are loaded later. Without a mod the places and the map's icons are the game's, exactly.
/// </summary>
public sealed class PlaceModTests
{
    // Glogau, a village (icon 8) at (266, 415); three columns east is open land with no place near
    private const int Village = 128;
    private const int NewColumn = 269;

    private static string Mod(string id, string places, string cards = "")
    {
        var folder = Path.Combine(TempCopies.Create("darklands-place-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), $$"""{ "name": "{{id}}", "version": "1"{{cards}} }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "places.json"), places);
        return folder;
    }

    // the mod's card 366, the new well, saved as the village square (0x85) as the village's own arrival card is
    private const string Well = """, "cards": [ { "number": 366, "savesAs": 133, "pages": [ { "text": "a", "next": "previous" } ] } ]""";

    private static IReadOnlyList<RecordFinding> Findings(GameData game, string places) =>
        RecordPatchFiles.Read(Mod("check", places), game).Findings;

    /// <summary>Without a mod the layer's places are DARKLAND.LOC's, and the map lays the same icons, however often it lays them.</summary>
    [Fact]
    public void WithoutAModThePlacesAndTheMapsIconsAreTheGames()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // the game's own records, whatever layer another test installed on the shared files
        var game = GameData.For(files).Original;
        Assert.Same(game, GameData.With(files, []));
        var places = game.World.CreateLocations();
        var loc = files.Read("DARKLAND.LOC");
        Assert.Equal(414, places.Count);
        for (var i = 0; i < places.Count; i++)
        {
            Assert.Equal(loc.AsSpan(2 + i * 0x3A, 0x3A).ToArray(), LocationRecords.Write(places[i]));
        }
        var terrain = WorldMapData.Decode(files.Read("DARKLAND.MAP"));
        var map = new WorldMap(terrain, places);
        var before = map.IconList.ToList();
        map.LayIcons(game.World.CreateLocations());
        Assert.Equal(before, map.IconList);
        Assert.Equal(before, new WorldMap(terrain, game.World.CreateLocations()).IconList);
    }

    /// <summary>A moved village is where the mod puts it in a new game: in the layer's places, and on the map, gone from its old square.</summary>
    [Fact]
    public void AMovedVillageIsDrawnAndEnteredAtItsNewSquare()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(Mod("moved", $$"""{ "place:{{Village}}": { "x": {{NewColumn}}, "arrivalCard": 366, "danger": 9 } }""", Well))], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        Assert.Contains("place", set.Records[0].Kinds);
        var layer = GameData.With(files, set.Records);
        var places = layer.World.CreateLocations();
        var old = game.World.CreateLocations()[Village];
        Assert.Equal((NewColumn, old.Y, 366, 9), (places[Village].X, places[Village].Y, places[Village].ArrivalCard, places[Village].Danger));
        // every other place, and every other field of the village, as the game has it
        for (var i = 0; i < places.Count; i++)
        {
            if (i != Village)
            {
                Assert.Equal(LocationRecords.Write(game.World.CreateLocations()[i]), LocationRecords.Write(places[i]));
            }
        }
        Assert.Equal((old.Icon, old.Name, old.Reputation), (places[Village].Icon, places[Village].Name, places[Village].Reputation));
        var map = new WorldMap(WorldMapData.Decode(files.Read("DARKLAND.MAP")), places);
        Assert.Equal(Core.World.Terrain.PlaceIconCode(old.Icon), map.Cell(NewColumn, old.Y));
        Assert.DoesNotContain(map.IconList, i => (i.Column, i.Row) == (old.X, old.Y));
        Assert.True(Core.World.Terrain.CanEnterPlace(map.TerrainAt(NewColumn, old.Y)));
        Assert.False(Core.World.Terrain.CanEnterPlace(map.TerrainAt(old.X, old.Y)));
    }

    /// <summary>What the record file's check refuses: a city moved or redrawn, a lair, water, the map's edge, an icon no place uses, words, the flags.</summary>
    [Fact]
    public void TheCheckRefusesWhatWouldBreakAPlace()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var game = GameData.For(files);
        Assert.Empty(Findings(game, $$"""{ "place:{{Village}}": { "x": {{NewColumn}}, "icon": 3, "noticeRange": 4, "size": -2, "reputation": -100 }, "place:0": { "danger": 5, "arrivalCard": 2 } }"""));
        foreach (var (places, problem) in new[]
        {
            ("""{ "place:0": { "x": 10 } }""", "a city's square is part of the world map itself"),
            ("""{ "place:5": { "icon": 8 } }""", "a city's square is part of the world map itself"),
            ("""{ "place:131": { "danger": 1 } }""", "the dragon lairs"),
            ($$"""{ "place:{{Village}}": { "x": 0 } }""", "the map's edge"),
            ($$"""{ "place:{{Village}}": { "y": 930 } }""", "the map's edge"),
            ($$"""{ "place:{{Village}}": { "icon": 15 } }""", "one of the icons the game's own places use"),
            ($$"""{ "place:{{Village}}": { "icon": 0 } }""", "one of the icons the game's own places use"),
            ($$"""{ "place:{{Village}}": { "name": "Somewhere" } }""", "is words"),
            ($$"""{ "place:{{Village}}": { "flags": 0 } }""", "cannot be changed by a mod"),
            ("""{ "place:414": { "danger": 1 } }""", "414"),
        })
        {
            var found = Findings(game, places);
            Assert.True(found.Any(f => f.Message.Contains(problem, StringComparison.Ordinal) || f.ToString().Contains(problem, StringComparison.Ordinal)),
                $"{places}: {string.Join(" | ", found)}");
        }
        // a square at sea: the first one of the map's first full row of sea
        var terrain = WorldMapData.Decode(files.Read("DARKLAND.MAP"));
        var (seaX, seaY) = Enumerable.Range(1, terrain.Height - 2).SelectMany(y => Enumerable.Range(1, terrain.Width - 2).Select(x => (x, y)))
            .First(c => terrain.ReadTile(c.x, c.y) == Core.World.Terrain.Ocean);
        Assert.Contains(Findings(game, $$"""{ "place:{{Village}}": { "x": {{seaX}}, "y": {{seaY}} } }"""), f => f.Message.Contains("sea", StringComparison.Ordinal));
    }

    /// <summary>A place's card above the game's must be one of the mod's own, with a savesAs; one saved as another card, or a place next to another, is told.</summary>
    [Fact]
    public void APlacesNewCardIsCheckedAgainstTheModsCards()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        foreach (var (cards, problem) in new[]
        {
            ("", "is not one of the game's cards (0 to 365) nor one of this mod's own"),
            (""", "cards": [ { "number": 366, "pages": [ { "text": "a", "next": "previous" } ] } ]""", "names no savesAs"),
        })
        {
            var set = ModSet.Load([ModFolders.Read(Mod("bad", $$"""{ "place:{{Village}}": { "arrivalCard": 366 } }""", cards))], game: game);
            Assert.Empty(set.Played);
            Assert.Contains(set.Log, l => l.Contains(problem, StringComparison.Ordinal));
        }
        // saved as the map instead of the village square; and moved next to the village before it by number
        var other = game.World.CreateLocations()[Village - 1];
        var warned = ModSet.Load([ModFolders.Read(Mod("told", $$"""{ "place:{{Village}}": { "arrivalCard": 366, "x": {{other.X + 1}}, "y": {{other.Y}} } }""",
            """, "cards": [ { "number": 366, "savesAs": 12, "pages": [ { "text": "a", "next": "previous" } ] } ]"""))], game: game);
        var mod = Assert.Single(warned.Mods);
        Assert.Contains(mod.Warnings, w => w.Contains("saves as card 12", StringComparison.Ordinal));
        Assert.Contains(mod.Warnings, w => w.Contains($"stands next to place {Village - 1}", StringComparison.Ordinal));
    }

    /// <summary>
    /// A place leading to a mod's card is saved as the card's savesAs, the companion file keeping the number: it comes back with the
    /// mod; without it the place shows the savesAs, and is told. A game card writing the field wins, even with the savesAs's number.
    /// The mods the game was started with come back with it; a places mod it was not started with is told.
    /// </summary>
    [Fact]
    public void APlacesNewCardAndTheGamesPlacesModsComeBackFromASave()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(Mod("moved", $$"""{ "place:{{Village}}": { "x": {{NewColumn}}, "arrivalCard": 366 } }""", Well))], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var layer = GameData.With(files, set.Records);
        var withMod = new SaveMods
        {
            Active = set.Marks,
            SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
            HasCard = set.Cards.Contains,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
        };
        var folder = TempCopies.Create("darklands-place-mod-saves-");
        File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));

        // a game started without the mod (the file has no companion), loaded with it: it keeps its places, and is told
        var plain = new SaveFolder(folder) { Mods = withMod }.Load("DKSAVE1.SAV", layer.World);
        Assert.Equal(["moved"], plain.Mods.PlacesLater);
        Assert.Contains(plain.Mods.Notes, n => n.Contains("its places reach new games only", StringComparison.Ordinal));
        Assert.Equal(game.World.CreateLocations()[Village].X, plain.State.Locations[Village].X);

        // as if started with the mod: the village leads to the mod's card
        var state = plain.State;
        ModStates.SetPlacesFrom(state, ["moved"]);
        state.Locations[Village].ArrivalCard = 366;
        var name = new SaveFolder(folder) { Mods = withMod }.Save(state, "the new well", true, true);
        Assert.Equal(0x85, ArrivalCardInSav(Path.Combine(folder, name), Village));
        var back = new SaveFolder(folder) { Mods = withMod }.Load(name, layer.World);
        Assert.Equal(366, back.State.Locations[Village].ArrivalCard);
        Assert.Equal(["moved"], ModStates.PlacesFrom(back.State));
        Assert.Empty(back.Mods.PlacesLater);

        // without the mod: the village square, as the .SAV holds it, and a line saying so
        var without = new SaveFolder(folder) { Mods = new SaveMods() }.Load(name, game.World);
        Assert.Equal(0x85, without.State.Locations[Village].ArrivalCard);
        Assert.Contains(without.Mods.Notes, n => n.Contains("led to card 366", StringComparison.Ordinal));

        // a game card writes the field, with the very number the card saves as: the game's write wins, the companion keeps nothing
        back.State.Locations[Village].ArrivalCard = 0x85;
        var again = new SaveFolder(folder) { Mods = withMod }.Save(back.State, "written by the game", true, true);
        Assert.DoesNotContain("placeCards", File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(again))), StringComparison.Ordinal);
        Assert.Equal(0x85, new SaveFolder(folder) { Mods = withMod }.Load(again, layer.World).State.Locations[Village].ArrivalCard);
    }

    /// <summary>
    /// The two samples play together (R6 Q20): the moved village's card is 380, clear of the shrine's 366 to 368. A mod adding a card
    /// of the shrine's numbers is refused with the loader's clash line.
    /// </summary>
    [Fact]
    public void TheMovedVillageAndTheWaysideShrinePlayTogether()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(Sample("wayside-shrine")), ModFolders.Read(Sample("moved-village"))], game: game);
        Assert.True(set.Played.Count == 2, string.Join("\n", set.Log));
        Assert.All(set.Mods, m => Assert.DoesNotContain(m.Warnings, w => w.Contains("place:", StringComparison.Ordinal)));
        Assert.True(set.Cards.Contains(366) && set.Cards.Contains(380));
        var places = GameData.With(files, set.Records).World.CreateLocations();
        Assert.Equal((NewColumn, 380), (places[Village].X, places[Village].ArrivalCard));
        Assert.Equal(6, places[332].Danger);

        var clash = ModSet.Load([ModFolders.Read(Sample("wayside-shrine")),
            ModFolders.Read(Mod("clash", $$"""{ "place:{{Village}}": { "arrivalCard": 366 } }""", Well))], game: game);
        Assert.Equal(["wayside-shrine"], clash.Played.Select(m => m.Source.Id));
        Assert.Contains(clash.Log, l => l.Contains("two mods cannot add the same new card", StringComparison.Ordinal));
    }

    // a sample mod in the repository (read only)
    private static string Sample(string id)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", id);
    }

    // the arrival card the .SAV's record of place `index` holds
    private static int ArrivalCardInSav(string path, int index)
    {
        var file = SaveFile.Parse(File.ReadAllBytes(path));
        var record = file.Locations[index];
        return record[LocationRecords.ArrivalCardAt] | record[LocationRecords.ArrivalCardAt + 1] << 8;
    }
}
