using Darklands.Content;
using Darklands.Content.Formats.Battles;
using Darklands.Content.Formats.Exe;
using Darklands.Core;
using Darklands.Core.Battles;
using Darklands.Core.Battles.Generation;
using Darklands.Core.Battles.Tactics;
using Darklands.Core.Randomness;
using Darklands.Persistence;

namespace Darklands.Oracle.Tests;

/// <summary>
/// Battle Q14 (B-61f351, FixVictoryKeptOnLoad): a loaded battle tells that its master fell by no group of his level holding
/// him any more. That holds only if every battlefield the game can be saved on starts with each such enemy in a group: a
/// master in no group would end a loaded battle at once. Built here for every castle, mine and the Templar fortress, 15
/// seeds each.
/// </summary>
[Collection(MineGeneratorCollection.Name)]
public sealed class VictoryKeptOnLoadTests
{
    [Fact]
    public void EveryMasterStartsInAGroupOfHisLevel()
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
        var mastersSeen = 0;
        var types = Enumerable.Range(0, 0x8A).Where(t => BattlefieldBuilder.Generator(t) is BattlefieldGenerator.Castle
            or BattlefieldGenerator.Mine or BattlefieldGenerator.TemplarFortress);
        foreach (var type in types)
        {
            for (var seed = 1; seed <= 15; seed++)
            {
                var context = new BattlefieldContext
                {
                    Enemies = catalogue, Items = items, Tables = tables, Maps = maps, Random = new MscRandom((uint)seed),
                    Behaviour = OriginalBehaviour.Of(RulePreset.Original),
                };
                var built = BattlefieldBuilder.Build(context, type, seed, [(-1, 0, 0), (-1, 0, 0), (-1, 0, 0)]);
                if (!built.Persistent)
                {
                    continue;
                }
                var kinds = built.Forces.Kinds;
                var groups = built.Forces.Groups;
                Assert.False(TacticalBattle.MasterHasFallen(kinds, groups), $"battlefield 0x{type:X2} seed {seed}: a master in no group");
                for (var level = 0; level < kinds.Length; level++)
                {
                    for (var kind = 0; kind < (kinds[level]?.Count ?? 0); kind++)
                    {
                        if (kinds[level]![kind].EndsBattleWhenKilled == 0)
                        {
                            continue;
                        }
                        // one of each: the death of one is the death of the kind (the read-back sees no other)
                        var held = (groups[level] ?? []).Sum(g => Enumerable.Range(0, 3).Where(j => g.Kinds[j] == kind).Sum(j => Math.Max(0, (int)g.Counts[j]))
                            + (g.ReinforcementKind == kind ? Math.Max(0, (int)g.ReinforcementPool) : 0));
                        Assert.True(held == 1, $"battlefield 0x{type:X2} seed {seed} level {level}: {held} of the master's kind {kind}");
                        mastersSeen++;
                    }
                }
            }
        }
        Assert.True(mastersSeen > 0);
    }
}
