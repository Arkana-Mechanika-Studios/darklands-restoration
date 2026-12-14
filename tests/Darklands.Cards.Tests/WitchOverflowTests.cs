using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Persistence;

namespace Darklands.Cards.Tests;

/// <summary>
/// The witch card's formula overflow (card 291, "her formulae"; design note "R5c decisions", the witch point): the original sets a
/// formula bit for the fourth member past the fifth member's row, into the first member's saint bytes, and draws 183 to 191 reach the
/// bits past saint 135. Without saint mods the bit is set there as the original sets it. While the played mods add saints those bits
/// are theirs: the bit goes to the bits set aside for the .SAV (Character.SetAsideSaintBits), never to a mod's saint, and a save writes
/// it into the .SAV as the original leaves it.
/// </summary>
public sealed class WitchOverflowTests
{
    // bytes 17 to 19 of a character's 20 saint bytes: saints 136 to 159
    private const int PastTheGames = SaintTable.Count / 8;

    private static byte[] PastTheGamesBits(Core.Characters.Character member) => member.Saints.Bytes[PastTheGames..];

    // the game with the witch's formulae chosen (menu line 1), on `seed`, with `data` (null: the game's own)
    private static GameState Witch(uint seed, WorldData? data)
    {
        var state = CardHarness.NewGame(seed: seed, location: 3);
        if (data is not null)
        {
            state.Data = data;
        }
        CardHarness.Run(new WitchAtYourMercy(), state, option: 1);
        return state;
    }

    [Fact]
    public void WithSaintModsTheWitchsOverflowIsSetAsideNotASaint()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // a seed whose draws reach the first member's bits past saint 135, as the original sets them
        var seed = Enumerable.Range(1, 2000).Select(n => (uint)n)
            .First(n => PastTheGamesBits(Witch(n, null).Party.Slots[0]).Any(b => b != 0));
        var plain = Witch(seed, null);
        var original = PastTheGamesBits(plain.Party.Slots[0]);
        Assert.Equal(new byte[Core.Characters.Character.SetAsideSaintBytes], plain.Party.Slots[0].SetAsideSaintBits);

        // with a mod that adds a saint: the same draws, but the bits set aside, no saint past 135 known
        var files = new GameFiles(Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR")!);
        var layer = GameData.With(files, [new ModRecords("m", "m", "1", []) { NewSaints = [new NewSaint("m:x", 81, "St. X", new Dictionary<string, int>())] }]);
        Assert.Equal(137, layer.World.SaintCount);
        var modded = Witch(seed, layer.World);
        var first = modded.Party.Slots[0];
        Assert.Equal(new byte[Core.Characters.Character.SetAsideSaintBytes], PastTheGamesBits(first));
        Assert.DoesNotContain(first.Saints, n => n >= SaintTable.Count);
        Assert.Equal(original, first.SetAsideSaintBits);
        Assert.Equal(plain.Party.Slots[0].Saints.Bytes[..PastTheGames], first.Saints.Bytes[..PastTheGames]);
        Assert.Equal(((Core.Randomness.MscRandom)plain.Random).State, ((Core.Randomness.MscRandom)modded.Random).State);

        // saved with the saint mod: the .SAV holds the bits where the original leaves them
        var folder = Directory.CreateTempSubdirectory("dl-witch-overflow").FullName;
        try
        {
            var saves = new SaveFolder(folder) { Mods = new SaveMods { NewSaints = [new SavedNewSaint(136, "m:x")] } };
            var name = saves.Save(modded, "the witch", true, true);
            var record = modded.Roster.Characters.IndexOf(first);
            var saved = SaveFile.Parse(File.ReadAllBytes(Path.Combine(folder, name))).Characters[record];
            Assert.Equal(original, saved[(CharacterRecords.SaintsAt + PastTheGames)..(CharacterRecords.SaintsAt + CharacterRecords.SaintBytes)]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
