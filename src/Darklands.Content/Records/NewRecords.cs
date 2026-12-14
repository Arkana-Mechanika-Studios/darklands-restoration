namespace Darklands.Content.Records;

/// <summary>
/// The number the game gives a played mod's new record of <paramref name="kind"/> (<c>"item"</c>, <c>"enemy"</c>) named by its id
/// (<c>"wayside-shrine:pilgrim-badge"</c>), or null when no played mod adds it. A mod's cards and a Try scenario name new records by id;
/// the numbers follow the game's records in load order, so they are known only once the played mods are (release 1.3 steps R5, R5a).
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' new records.</remarks>
public delegate int? NewRecordNumber(string kind, string id);

/// <summary>A new record a mod's cards name: its kind (<c>"item"</c>, <c>"enemy"</c>) and its id (<c>"wayside-shrine:road-robbers"</c>).</summary>
/// <remarks>Not in the original: the 1.3 mods' new records.</remarks>
public readonly record struct NewRecordId(string Kind, string Id);
