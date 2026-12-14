using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.Exe;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Generation;
using Darklands.Core.Randomness;
using Darklands.Persistence;

namespace Darklands.Oracle.Tests;

/// <summary>
/// Battle Q13 (B-ab0e37, B-f20e47), FixRelicsOwnQuality: the relics of the fortress monastery and of the mines' deepest
/// section are put in their piles with the type byte 0x9F and quality 35 in the original, and as the item list gives them
/// with the fix. The battlefields are built with the switch off and on over many seeds: the random generator ends in the
/// same state, and the level images differ only in those two bytes of a relic's entry.
/// </summary>
[Collection(MineGeneratorCollection.Name)]
public sealed class RelicsOwnQualityTests
{
    // the fortress monastery, and the dwarfs', kobolds' and vulcans' mines (both forms of each)
    private static readonly int[] Battlefields = [0x5E, 0x0E, 0x0F, 0x10, 0x84, 0x85, 0x86];

    [Fact]
    public void OnlyTheRelicsTypeAndQualityChange()
    {
        var folder = Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") ?? "";
        if (!GameFiles.IsGameFolder(folder))
        {
            return;
        }
        var files = new GameFiles(folder);
        var catalogue = EnemyCatalogueDecoder.Decode(files.Read("DARKLAND.ENM"));
        var items = WorldData.Load(files).ItemDefinitions;
        var tables = CombatTablesReader.Read(DarklandsExecutable.Load(files));
        var maps = PreparedMaps.Load(files);
        var relicsSeen = new HashSet<int>();
        foreach (var type in Battlefields)
        {
            for (var seed = 1; seed <= 25; seed++)
            {
                var (offLevels, offState) = Build(catalogue, items, tables, maps, type, seed, fixOn: false);
                var (onLevels, onState) = Build(catalogue, items, tables, maps, type, seed, fixOn: true);
                Assert.Equal(offState, onState);
                Assert.Equal(offLevels.Count, onLevels.Count);
                for (var l = 0; l < offLevels.Count; l++)
                {
                    byte[] off = offLevels[l], on = onLevels[l];
                    Assert.Equal(off.Length, on.Length);
                    for (var p = 0; p < off.Length; p++)
                    {
                        if (off[p] == on[p])
                        {
                            continue;
                        }
                        // an entry is the item's word, then its type and quality bytes: a difference is at one of the two
                        var at = off[p] == 0x9F && off[p + 1] == 0x23 ? p : off[p - 1] == 0x9F && off[p] == 0x23 ? p - 1 : -1;
                        Assert.True(at >= 2, $"battlefield 0x{type:X2} seed {seed} level {l}: byte 0x{p:X4} differs outside a relic's entry: off {Convert.ToHexString(off, p - 8, 16)} on {Convert.ToHexString(on, p - 8, 16)}");
                        var relic = off[at - 2] | off[at - 1] << 8;
                        Assert.InRange(relic, 0x96, 0xAB);
                        Assert.Equal(items[relic].Type & 0xFF, on[at]);
                        Assert.Equal(items[relic].Quality, on[at + 1]);
                        relicsSeen.Add(relic);
                        p = at + 1;
                    }
                }
            }
        }
        // the relic weapons among them now carry their weapon types (St. George's Greatsword, the Spear of Longinus ...)
        Assert.Contains(relicsSeen, r => items[r].Type < 0x40);
        Assert.True(relicsSeen.Count >= 5, $"only {relicsSeen.Count} relics met");
    }

    private static (List<byte[]> Levels, uint Random) Build(EnemyCatalogue catalogue, IReadOnlyList<Darklands.Core.Items.ItemDefinition> items,
        CombatTables tables, PreparedMaps maps, int type, int seed, bool fixOn)
    {
        var behaviour = OriginalBehaviour.Of(RulePreset.Original);
        behaviour.FixRelicsOwnQuality = fixOn;
        var random = new MscRandom((uint)seed);
        var context = new BattlefieldContext
        {
            Enemies = catalogue, Items = items, Tables = tables, Maps = maps, Random = random, Behaviour = behaviour,
        };
        var built = BattlefieldBuilder.Build(context, type, seed, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]);
        return ([.. built.Levels.Select(l => l.Image.ToArray())], random.State);
    }
}
