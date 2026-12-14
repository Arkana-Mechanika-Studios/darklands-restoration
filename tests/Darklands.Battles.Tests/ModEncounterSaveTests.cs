using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// A game saved in the cards of a mod's encounter (release 1.3 V7; design note "V7+V8 decisions", Q4, Q5, Q8): loaded again with the
/// mod it is on the same card, still knows the card before (so "previous" leads back to the gate when the shrine was reached from
/// the gate, to the map when met on the road), still has the encounter under way, and still knows when each encounter was met.
/// </summary>
public sealed class ModEncounterSaveTests
{
    [Fact]
    public void ASaveOnTheShrineKnowsWherePreviousLeadsAndTheEncounterUnderWay()
    {
        if (GameFolder.Files is not { } shared || !File.Exists(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV")))
        {
            return;
        }
        var files = new GameFiles(shared.Root);
        var game = GameData.For(files);
        var set = ModSet.Load([ModFolders.Read(ExampleMod())], game: game);
        Assert.True(set.Played.Count == 1, string.Join("\n", set.Log));
        var layer = GameData.With(files, set.Records);
        var mods = new SaveMods
        {
            Active = set.Marks,
            SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
            HasCard = set.Cards.Contains,
            Records = [.. set.Records.Select(r => (r.ModId, r.Kinds))],
            NewItems = Presentation.DarklandsGame.SavedNewItems(layer),
            State = set.State,
            Quests = set.Quests,
        };
        // the shrine reached from the gate (saved as the gate), and the pilgrim met on the road (saved as the map)
        foreach (var (card, savedAs, previous, underWay) in new[] { (366, 2, 2, false), (368, CardDispatcher.OverlandMap, CardDispatcher.OverlandMap, true) })
        {
            var folder = TempCopies.Create("darklands-mod-encounter-saves-");
            File.Copy(Path.Combine(shared.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
            var state = new SaveFolder(folder) { Mods = mods }.Load("DKSAVE1.SAV", layer.World).State;
            state.CurrentCard = card;
            state.PreviousCard = previous;
            ModStates.SetEncounterUnderWay(state, underWay);
            ModStates.Of(state, "wayside-shrine").EncountersMet[368] = 123456;
            var name = new SaveFolder(folder) { Mods = mods }.Save(state, "on the shrine", true, true);
            // the .SAV names only game cards: the mod's card as its savesAs, the card before as it was
            var sav = File.ReadAllBytes(Path.Combine(folder, name));
            int Word(int at) => sav[at] | sav[at + 1] << 8;
            Assert.Equal(savedAs, Word(OriginalSaves.CardFieldOffsets[0]));
            Assert.Equal(previous, Word(OriginalSaves.CardFieldOffsets[3]));

            var back = new SaveFolder(folder) { Mods = mods }.Load(name, layer.World).State;
            Assert.Equal((card, previous), (back.CurrentCard, back.PreviousCard));
            Assert.Equal(underWay, ModStates.EncounterUnderWay(back));
            Assert.Equal(123456, ModStates.Of(back, "wayside-shrine").EncountersMet[368]);
        }
    }

    // the example mod in the repository (read only)
    private static string ExampleMod()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        return Path.Combine(folder!.FullName, "docs", "mods", "wayside-shrine");
    }
}
