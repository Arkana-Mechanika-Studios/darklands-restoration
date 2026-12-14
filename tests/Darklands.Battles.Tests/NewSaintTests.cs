using Darklands.Content;
using System.Text.Json.Nodes;
using Darklands.Content.Records;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// New saints (release 1.3 step R5b; design note "R5b decisions"): a mod's records/saints.json adds saints of its own, each on a game
/// saint, its base, numbered after the game's 136, with its own name, short name, description and numbers (the base's where it sets
/// none). The layer serves them after the game's in the saints' numbers and the item list's saint names; the game's records are as
/// before. The played mods may add 24 in all; cards name a new saint by its id. No game text is written here: names are compared as
/// the player's files give them.
/// </summary>
public sealed class NewSaintTests
{
    private const int Christopher = 22, Raphael = 81;

    private static string Mod(string id, string saints, string? manifest = null)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-new-saint-mod-"), id);
        Directory.CreateDirectory(Path.Combine(folder, RecordPatchFiles.Folder));
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), manifest ?? $$"""{ "name": "{{id}}", "version": "1" }""");
        File.WriteAllText(Path.Combine(folder, RecordPatchFiles.Folder, "saints.json"), saints);
        return folder;
    }

    // the layer with one mod's records, read as the game reads them (no finding)
    private static GameData Layer(GameFiles files, string id, string saints)
    {
        var game = GameData.For(files).Original;
        var read = RecordPatchFiles.Read(Mod(id, saints), game, id);
        Assert.Empty(read.Findings);
        return GameData.With(files, [new ModRecords(id, id, "1", read.Patches) { NewSaints = read.NewSaints }]);
    }

    /// <summary>
    /// A new saint on saint 81: number 136, its numbers the base's with the mod's over them (whom it is prayed for stays the base's), its
    /// name and short name after the game saints' in the item list (the formulae's names after them unchanged), its description; its
    /// origin the base. The game's records are as before.
    /// </summary>
    [Fact]
    public void ANewSaintFollowsTheGamesWithItsOwnNamesAndNumbers()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var layer = Layer(files, "m", """
            { "m:travellers-patron": { "base": "saint:81", "name": "St. Wayfarer", "shortName": "Wayfarer", "description": "Keeps the road.",
                                       "feastDay": 200, "background": 3, "minVirtue": 10, "baseChance": 40 } }
            """);
        Assert.Equal((136, 137), (game.Saints.Count, layer.Saints.Count));
        var own = layer.Saints[136];
        var baseInfo = game.Saints[Raphael];
        Assert.Equal(baseInfo with { FeastDay = 200, Background = 3, MinVirtue = 10, BaseChance = 40 }, own);
        var names = layer.World.Items.Saints;
        Assert.Equal((137, "St. Wayfarer", "Wayfarer"), (names.Count, names[136].FullName, names[136].ShortName));
        Assert.Equal(game.World.Items.Saints.Select(n => (n.FullName, n.ShortName)), names.Take(136).Select(n => (n.FullName, n.ShortName)));
        Assert.Equal(game.World.Items.Formulae.Select(n => (n.FullName, n.ShortName)), layer.World.Items.Formulae.Select(n => (n.FullName, n.ShortName)));
        Assert.Equal(game.World.Items.Items.Count, layer.World.Items.Items.Count);
        Assert.Equal("Keeps the road.", layer.SaintDescription(136));
        Assert.Equal(game.SaintDescription(Christopher), layer.SaintDescription(Christopher));
        Assert.Equal((Raphael, Christopher, 137), (layer.World.SaintOrigin(136), layer.World.SaintOrigin(Christopher), layer.World.SaintCount));
        Assert.Equal(136, layer.NewRecordCode("saint", "m:travellers-patron"));
        Assert.Equal(136, game.World.SaintCount);
    }

    /// <summary>A short name not given is the name's first 12 letters; another mod's change to the base does not reach the new saint.</summary>
    [Fact]
    public void AnotherModsChangeToTheBaseDoesNotReachTheNewSaint()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files).Original;
        var changer = RecordPatchFiles.Read(Mod("changer", """{ "saint:81": { "baseChance": 90 } }"""), game, "changer");
        var adder = RecordPatchFiles.Read(Mod("adder", """{ "adder:patron": { "base": "saint:81", "name": "St. Long Name Of Road" } }"""), game, "adder");
        Assert.Empty(changer.Findings);
        Assert.Empty(adder.Findings);
        var layer = GameData.With(files, [new ModRecords("changer", "c", "1", changer.Patches), new ModRecords("adder", "a", "1", adder.Patches) { NewSaints = adder.NewSaints }]);
        Assert.Equal(90, layer.Saints[Raphael].BaseChance);
        Assert.Equal(game.Saints[Raphael].BaseChance, layer.Saints[136].BaseChance);
        Assert.Equal("St. Long Nam", layer.World.Items.Saints[136].ShortName);
    }

    [Theory]
    [InlineData("""{ "m:x": { "name": "St. X" } }""", "names no base")]
    [InlineData("""{ "m:x": { "base": "saint:81" } }""", "has no name")]
    [InlineData("""{ "m:x": { "base": "saint:136", "name": "St. X" } }""", "\"saint:0\" to \"saint:135\"")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. A name far too long here" } }""", "23 at most")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "shortName": "A short too long" } }""", "12 at most")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "background": 14 } }""", "0 to 13")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "use": 2 } }""", "is its base's")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "feastDay": 365 } }""", "1 to 364")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "minFavor": 30, "maxFavor": 10 } }""", "is above the most")]
    [InlineData("""{ "m:x": { "base": "saint:81", "name": "St. X", "colour": 1 } }""", "has no field")]
    [InlineData("""{ "other:x": { "base": "saint:81", "name": "St. X" } }""", "starts with the id of the mod")]
    public void TheCheckRefusesWhatANewSaintCannotBe(string saints, string expected)
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var read = RecordPatchFiles.Read(Mod("m", saints), GameData.For(new GameFiles(shared.Root)).Original, "m");
        Assert.Contains(read.Findings, f => f.Message.Contains(expected, StringComparison.Ordinal));
        Assert.Empty(read.NewSaints);
    }

    [Fact]
    public void ANewSaintReadsBackAsWritten()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root)).Original;
        var saint = new NewSaint("m:patron", Raphael, "St. Wayfarer", new Dictionary<string, int> { ["feastDay"] = 200, ["minVirtue"] = 10 })
        {
            ShortName = "Wayfarer",
            Description = "Keeps \"the road\".",
        };
        var text = RecordPatchFiles.Text(RecordCatalogue.Kind("saint")!, [], newSaints: [saint]);
        var read = RecordPatchFiles.Read(Mod("m", text), game, "m");
        Assert.Empty(read.Findings);
        var back = Assert.Single(read.NewSaints);
        Assert.Equal((saint.Id, saint.Base, saint.Name, saint.ShortName, saint.Description), (back.Id, back.Base, back.Name, back.ShortName, back.Description));
        Assert.Equal(saint.Numbers.OrderBy(n => n.Key), back.Numbers.OrderBy(n => n.Key));
        Assert.Empty(NewSaints.Problems(saint, game));
        Assert.Contains("teaches", Assert.Single(NewSaints.BaseNotes(27)), StringComparison.Ordinal);
        Assert.Contains("able woman", Assert.Single(NewSaints.BaseNotes(2)), StringComparison.Ordinal);
        Assert.Contains("Restored", Assert.Single(NewSaints.BaseNotes(Christopher)), StringComparison.Ordinal);
        Assert.Empty(NewSaints.BaseNotes(Raphael));
    }

    /// <summary>
    /// The played mods may add 24 saints in all: a mod whose saints would pass it is not played. A card teaches a new saint by its id
    /// and tests it with "knows"; played, the card holds its number.
    /// </summary>
    [Fact]
    public void TheSaintsAreLimitedAndCardsNameANewSaintByItsId()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        string Saints(string id, int count) => "{ " + string.Join(", ", Enumerable.Range(0, count)
            .Select(i => $$"""
                "{{id}}:s{{i}}": { "base": "saint:81", "name": "St. {{i}}" }
                """)) + " }";
        var card = """
            "cards": [ { "number": 366, "savesAs": 2, "pages": [ { "text": "x",
              "options": [ { "text": "learn", "if": { "knows": "two:s0", "who": "leader" }, "do": { "teachSaint": "two:s0", "to": "leader" }, "next": 2 },
                           { "text": "leave", "next": 2 } ] } ] } ]
            """;
        var one = Mod("one", Saints("one", 20), """{ "name": "one", "version": "1" }""");
        var two = Mod("two", Saints("two", 5), $$"""{ "name": "two", "version": "1", {{card}} }""");
        var full = ModSet.Load([ModFolders.Read(one), ModFolders.Read(two)], game: game);
        Assert.Single(full.Played);
        Assert.Contains(full.Log, l => l.Contains("may add 24 in all", StringComparison.Ordinal));

        var fits = Mod("two", Saints("two", 4), $$"""{ "name": "two", "version": "1", {{card}} }""");
        var room = ModSet.Load([ModFolders.Read(one), ModFolders.Read(fits)], game: game);
        Assert.True(room.Played.Count == 2, string.Join("\n", room.Log));
        Assert.Contains(room.Log, l => l.Contains("two:s0 (156, on saint:81)", StringComparison.Ordinal));
        var option = room.Played[1].Cards.Single().Pages[0].Options[0];
        Assert.Contains(option.Effects.Actions, a => a is CardAction.TeachSaint { Saint: 156 });
        Assert.Contains(option.Condition.Tests, t => t is CardTest.Knows { Saint: 156 });
    }

    /// <summary>
    /// A saved game (release 1.3 R5b, question 3): the .SAV never holds the new saint, the companion file lists who knows it, and the
    /// original's own bits past saint 135 (here 137, as the witch card's overflow sets them) are set aside on load and written back
    /// unchanged. Loaded with the mod the member knows the saint again; without it not, with a note, and a save without the mod keeps the
    /// entry, so the saint is known again once the mod is back.
    /// </summary>
    [Fact]
    public void ASavedGameListsTheNewSaintAndKeepsTheOriginalsOwnBits()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var folder = TempCopies.Create("darklands-new-saint-saves-");
        var set = ModSet.Load([ModFolders.Read(Mod("shrine", """{ "shrine:wayfarer": { "base": "saint:81", "name": "St. Wayfarer" } }"""))], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var layer = GameData.With(files, set.Records);
        var mods = new SaveMods
        {
            Active = set.Marks,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
            NewSaints = [.. layer.NewSaints.Select(n => new SavedNewSaint(n.Number, n.Saint.Id))],
        };
        Assert.Equal([new SavedNewSaint(136, "shrine:wayfarer")], mods.NewSaints);

        // the first member's record with bit 137 set, as the original's overflow could leave it
        var sav = File.ReadAllBytes(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"));
        var plain = new SaveFolder(folder);
        File.WriteAllBytes(Path.Combine(folder, "DKSAVE1.SAV"), sav);
        var first = plain.Load("DKSAVE1.SAV", game.World).State;
        var record = first.Roster.Characters.IndexOf(first.Party.Slots[0]);
        var file = SaveFile.Parse(sav);
        Assert.Equal(0, file.Characters[record][CharacterRecords.SaintsAt + 17]);
        file.Characters[record][CharacterRecords.SaintsAt + 17] = 0x40;
        File.WriteAllBytes(Path.Combine(folder, "DKSAVE1.SAV"), file.ToBytes());

        // loaded with the mod: bit 137 is set aside, the member knows no saint past 135; the member learns the new saint and the game is saved
        var state = new SaveFolder(folder) { Mods = mods }.Load("DKSAVE1.SAV", layer.World).State;
        var member = state.Roster.Characters[record];
        Assert.DoesNotContain(member.Saints, n => n >= 136);
        member.Saints.Add(136);
        var name = new SaveFolder(folder) { Mods = mods }.Save(state, "with a new saint", true, true);
        Assert.Contains(136, member.Saints);
        // the .SAV: no new saint, the original's bit back; the companion file lists the member's saint by id
        Assert.Equal(0x40, SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder, name))).Characters[record][CharacterRecords.SaintsAt + 17]);
        var companion = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, ModdedSaves.CompanionOf(name))))!;
        Assert.Equal($$"""[{"record":{{record}},"saint":"shrine:wayfarer"}]""", companion["saints"]!.ToJsonString());

        // with the mod: known again, no note
        var withMod = new SaveFolder(folder) { Mods = mods }.Load(name, layer.World);
        Assert.Empty(withMod.Mods.Notes);
        Assert.Equal([136], withMod.State.Roster.Characters[record].Saints.Where(n => n >= 136));

        // without it: not known, a note; saved again without the mod, the entry is kept
        var without = new SaveFolder(folder).Load(name, game.World);
        Assert.Contains(without.Mods.Notes, n => n.Contains("shrine:wayfarer", StringComparison.Ordinal) && n.Contains("not loaded", StringComparison.Ordinal));
        Assert.Equal(["shrine 1"], without.Mods.MissingMods.Select(m => m.ToString()));
        Assert.DoesNotContain(136, without.State.Roster.Characters[record].Saints);
        var again = new SaveFolder(folder).Save(without.State, "without the mod", true, true);
        Assert.Equal(0x40, SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder, again))).Characters[record][CharacterRecords.SaintsAt + 17]);
        var back = new SaveFolder(folder) { Mods = mods }.Load(again, layer.World);
        Assert.Equal([136], back.State.Roster.Characters[record].Saints.Where(n => n >= 136));
    }
}
