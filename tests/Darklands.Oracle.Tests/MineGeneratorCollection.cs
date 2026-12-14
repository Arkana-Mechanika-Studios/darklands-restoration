namespace Darklands.Oracle.Tests;

/// <summary>
/// The test classes that build mines run one after the other, never beside each other: MineOracleTests feeds the mine
/// filler's stale pile words through a static (MineBuilder.PileWords) while one of its tests runs, and a mine built in
/// another class meanwhile would take them.
/// </summary>
[CollectionDefinition(Name)]
public sealed class MineGeneratorCollection
{
    public const string Name = "Mine generator statics";
}
