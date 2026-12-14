using System.IO.Compression;
using Darklands.Content;

namespace Darklands.Host.Sdl.Tests;

/// <summary>
/// The Mods tab's host side (LauncherMods, release 1.3 step L2): the game's own check of the mods named, a zip added, the old
/// unpacked copies counted and removed. Everything in a temporary folder (the program's data folder set to one too).
/// </summary>
public sealed class LauncherModsHostTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("dl-launcher-mods").FullName;
    private readonly string? _fallback = ModZips.FallbackFolder;

    public LauncherModsHostTests() => ModZips.FallbackFolder = Path.Combine(_root, "program-data");

    public void Dispose()
    {
        ModZips.FallbackFolder = _fallback;
        Directory.Delete(_root, recursive: true);
    }

    private static string Samples()
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !File.Exists(Path.Combine(at.FullName, "Darklands.slnx")))
        {
            at = at.Parent;
        }
        return Path.Combine(at!.FullName, "docs", "mods");
    }

    private string Mod(string id, string more)
    {
        var folder = Path.Combine(_root, "elsewhere", id);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "mod.json"), $$"""
            { "spec": 1, "id": "{{id}}", "name": "Mod {{id}}", "version": "1.0.0", "description": "A test.", "authors": ["Tests"],
              "licence": "MIT", "kinds": ["cards"], {{more}} }
            """);
        return folder;
    }

    [Fact]
    public void TheTickedModsAreCheckedTogetherAndTheOthersAlone()
    {
        var shrine = Path.Combine(Samples(), "wayside-shrine");
        // a second mod adding the shrine's new card 366 too: not played (mod spec 6.2; since 1.3 V8 the shrine overrides no game card)
        var toll = Mod("gate-toll", """ "engine": ">=1.3.0 <2.0.0", "cards": [ { "number": 366, "savesAs": 2, "name": "$GateTol", "pages": [ { "text": "x", "next": "previous" } ] } ] """);
        var future = Mod("future-mod", """ "engine": ">=2.0.0", "cards": [ { "number": 368, "savesAs": 2, "name": "$FUTURE", "pages": [ { "text": "x", "next": 12 } ] } ] """);
        var access = LauncherMods.For(null);
        var lines = access.Check([shrine, toll], [future], null, (null, null));
        Assert.Equal(3, lines.Count);
        Assert.True(lines[0].Played, lines[0].Reason);
        Assert.Equal(("The wayside shrine", "1.3.0", true, true), (lines[0].Title, lines[0].Version, lines[0].Gameplay, lines[0].Ticked));
        Assert.False(lines[1].Played);
        Assert.Contains("two mods cannot add the same new card", lines[1].Reason, StringComparison.Ordinal);
        Assert.False(lines[2].Ticked);
        Assert.Contains(">=2.0.0", lines[2].Reason, StringComparison.Ordinal);
        // a name found nowhere
        var missing = Assert.Single(access.Check(["no-such-mod"], [], null, (null, null)));
        Assert.Contains("not found", missing.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void PackFoldersInAModsFolderAreOfferedAsCosmeticModsAndOneLanguagePlays()
    {
        // packs as mods (loader question 6): two translations in the game's mods folder, ticked; the later one plays
        var game = Path.Combine(_root, "game");
        foreach (var (name, language) in new[] { ("first-words", "xx"), ("second-words", "yy") })
        {
            var pack = Path.Combine(game, "mods", name);
            Directory.CreateDirectory(Path.Combine(pack, "text", language));
            File.WriteAllText(Path.Combine(pack, "pack.json"), $$"""{ "name": "{{name}}", "language": "{{language}}" }""");
            File.WriteAllText(Path.Combine(pack, "text", language, "screens.ftl"), "a = b\n");
        }
        var access = LauncherMods.For(null);
        Assert.Equal(["first-words", "second-words"], access.Find(game).Where(n => n.EndsWith("-words", StringComparison.Ordinal)));
        var lines = access.Check(["first-words", "second-words"], [], game, (null, null));
        Assert.All(lines, l => Assert.False(l.Gameplay));
        Assert.False(lines[0].Played);
        // the line names the mod already: its reason does not start with its id
        Assert.StartsWith("only one language plays at a time in 1.3", lines[0].Reason, StringComparison.Ordinal);
        Assert.True(lines[1].Played, lines[1].Reason);
        // a language pack chosen on the Advanced tab wins over both
        var chosen = access.Check(["first-words", "second-words"], [], game, (Path.Combine(_root, "de"), null));
        Assert.All(chosen, l => Assert.Contains("the language pack chosen in the settings (de)", l.Reason, StringComparison.Ordinal));
    }

    [Fact]
    public void AZipInAModsFolderIsAddedAndItsOldCopiesCountedAndRemoved()
    {
        var game = Path.Combine(_root, "game");
        var mods = Path.Combine(game, "mods");
        Directory.CreateDirectory(mods);
        var zip = Path.Combine(mods, "small-mod-1.0.0.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("small-mod/mod.json");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("""{ "name": "Small", "version": "1.0", "cards": [ { "number": 369, "savesAs": 2, "name": "$SMALLM", "pages": [ { "text": "x", "next": 12 } ] } ] }""");
        }
        var access = LauncherMods.For(null);
        var (name, message) = access.Add(zip, game);
        Assert.Equal("small-mod", name);
        Assert.Contains("small-mod 1.0.0", message, StringComparison.Ordinal);
        Assert.Contains("small-mod", access.Find(game));

        // a copy of an older zip, and a half-written one: old; the zip's own copy is not
        Directory.CreateDirectory(Path.Combine(mods, ".unpacked", "small-mod-0.9.0-aaaaaaaaaaaa", "small-mod"));
        Directory.CreateDirectory(Path.Combine(mods, ".unpacked", "small-mod-1.0.0-bbbbbbbbbbbb.part-1234abcd"));
        Assert.Equal((2, (string?)null), access.OldCopies(game, false));
        Assert.Equal((2, (string?)null), access.OldCopies(game, true));
        Assert.Equal((0, (string?)null), access.OldCopies(game, false));
        Assert.Single(Directory.EnumerateDirectories(Path.Combine(mods, ".unpacked")));
    }

    [Fact]
    public void AZipWithoutAVersionInItsNameIsRefused()
    {
        var zip = Path.Combine(_root, "mod.zip");
        File.WriteAllBytes(zip, []);
        var (name, message) = LauncherMods.For(null).Add(zip, null);
        Assert.Null(name);
        Assert.Contains("<id>-<version>.zip", message, StringComparison.Ordinal);
    }
}
