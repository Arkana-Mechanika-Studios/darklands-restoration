using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Randomness;
using Darklands.Core.Time;
using Darklands.Core.World;

namespace Darklands.Persistence.Tests;

/// <summary>
/// The copy kept before a game's rules are changed (SaveFolder.SaveCopy): a save of the game as it is, in the subfolder rules-copies, which
/// the game's save list never shows, never over an existing copy, with the rules the game played with then.
/// </summary>
public sealed class SaveCopyTests
{
    private static readonly DateTime Moment = new(2026, 12, 1, 9, 30, 15);

    private static GameState Game(RulePreset preset)
    {
        var state = new GameState(new MscRandom(99)) { Party = DefaultParty.Create(5, QuickstartTestNames.All), Date = new GameDate(9, 3, 4, 1401) };
        state.Roster.Reset(state.Party);
        state.Locations.Add(new Location { Index = 0, Name = "Koln", X = 10, Y = 20 });
        state.CurrentLocation = 0;
        state.Behaviour = OriginalBehaviour.Of(preset);
        return state;
    }

    private static SaveFolder Folder(string path) => new(path) { RecordRules = true };

    [Fact]
    public void TheCopyGoesToTheRulesCopiesFolderAndTheGamesListNeverShowsIt()
    {
        var path = TempCopies.Create("save-copy");
        var folder = Folder(path);
        var state = Game(RulePreset.Fixed);
        var slot = folder.Save(state, "game", true, true);
        Assert.Equal("dksave0.sav", slot);
        var copy = folder.SaveCopy(state, "before", true, true, Moment);
        Assert.Equal("DKSAVE0-20261201-093015.SAV", copy);
        Assert.True(File.Exists(Path.Combine(path, SaveFolder.CopiesFolder, copy)));
        Assert.True(File.Exists(Path.Combine(path, SaveFolder.CopiesFolder, "DKSAVE0-20261201-093015.BSV")));
        // the list reads the saves folder's own .sav files only: the copy is not a game of the list, and is not counted
        Assert.Equal(["DKSAVE0.SAV"], folder.Names());
        Assert.Equal(1, folder.Count());
        Assert.Equal("dksave1.sav", folder.NextName());
    }

    [Fact]
    public void ACopyNeverOverwritesAnotherAndTheGameIsNotMarkedSaved()
    {
        var path = TempCopies.Create("save-copy");
        var folder = Folder(path);
        var state = Game(RulePreset.Original);
        var first = folder.SaveCopy(state, "one", true, true, Moment);
        var firstBytes = File.ReadAllBytes(Path.Combine(path, SaveFolder.CopiesFolder, first));
        state.Party.Slots[0].Pack.Stacks = 2;
        var second = folder.SaveCopy(state, "two", true, true, Moment);
        var third = folder.SaveCopy(state, "three", true, true, Moment);
        Assert.Equal("NEW-GAME-20261201-093015.SAV", first);
        Assert.Equal("NEW-GAME-20261201-093015-2.SAV", second);
        Assert.Equal("NEW-GAME-20261201-093015-3.SAV", third);
        Assert.Equal(firstBytes, File.ReadAllBytes(Path.Combine(path, SaveFolder.CopiesFolder, first)));
        // a copy is not a save of the game: it has no slot of its own now
        Assert.Null(OriginalSaves.FileNameOf(state));
        Assert.Empty(folder.Names());
    }

    [Fact]
    public void TheCopyHoldsTheGameAndTheRulesItPlayedWithAndLoads()
    {
        var path = TempCopies.Create("save-copy");
        var folder = Folder(path);
        var state = Game(RulePreset.Fixed);
        state.Behaviour.Set("fix.fame.cost-formula", false);
        var slot = folder.Save(state, "game", true, true);
        var copy = folder.SaveCopy(state, "before", true, true, Moment);
        Assert.StartsWith("DKSAVE0-", copy);
        var bytes = File.ReadAllBytes(Path.Combine(path, SaveFolder.CopiesFolder, copy));
        var loaded = OriginalSaves.Read(bytes, [], copy, NoGameData.Instance);
        Assert.Equal(RulePreset.Fixed, loaded.Rules.Rules!.Preset);
        Assert.False(loaded.Rules.Rules.IsOn("fix.fame.cost-formula"));
        // it is the game as it is, as the save of the same moment is
        Assert.Equal(File.ReadAllBytes(Path.Combine(path, slot.ToUpperInvariant())).AsSpan(0, 0x15).ToArray(), bytes.AsSpan(0, 0x15).ToArray());
    }

    [Fact]
    public void TheLoaderAndTheListDoNotChokeOnTheFolderWhateverItHolds()
    {
        var path = TempCopies.Create("save-copy");
        var folder = Folder(path);
        var state = Game(RulePreset.Original);
        folder.Save(state, "game", true, true);
        folder.SaveCopy(state, "before", true, true, Moment);
        // a folder of any name, and files in it that look like saves, are not saves of the folder
        Directory.CreateDirectory(Path.Combine(path, "other.sav"));
        File.WriteAllBytes(Path.Combine(path, SaveFolder.CopiesFolder, "x.sav"), [1, 2, 3]);
        Assert.Equal(["DKSAVE0.SAV"], folder.Names());
        var loaded = folder.Load("DKSAVE0.SAV", NoGameData.Instance);
        Assert.Equal(RulePreset.Original, state.Behaviour.Preset);
        Assert.NotNull(loaded.State);
    }
}
