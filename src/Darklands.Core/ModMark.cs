namespace Darklands.Core;

/// <summary>
/// A mod a game was played with: its id (the mod's folder name), its name and its version. Not part of the game's state
/// nor of the original save format: a saved game's companion file records the marks (Darklands.Persistence.ModdedSaves).
/// </summary>
public sealed record ModMark(string Id, string Name, string Version)
{
    /// <summary>
    /// The mod's content hash (SHA-256 of its files, mod spec §8, release 1.3 step L1) when it was played; empty in a mark written
    /// before the spec-1 loader, or for a mod not read from a folder.
    /// </summary>
    public string Hash { get; init; } = "";

    public override string ToString() => Version.Length > 0 ? $"{Name} {Version}" : Name;
}
