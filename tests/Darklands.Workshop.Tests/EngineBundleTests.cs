using System.IO.Compression;
using System.Reflection;
using Darklands.Workshop.Cards;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The card engine's bundle: the sources and reference assemblies a published single-file Workshop carries, unpacked on the player's
/// machine, build the same card database as the repository does.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class EngineBundleTests(CardDatabaseFixture fixture) : IClassFixture<CardDatabaseFixture>
{
    [Fact]
    public void TheBundleCarriesTheCommittedSourcesOnly()
    {
        Assert.True(EngineBundle.Available);
        Assert.Matches("^[0-9a-f]{8}$", EngineBundle.Commit!);
        using var stream = typeof(EngineBundle).Assembly.GetManifestResourceStream("cards-sources.zip")!;
        using var zip = new ZipArchive(stream);
        var names = zip.Entries.Where(e => e.Name.Length > 0).Select(e => e.FullName).ToList();
        // src/**/*.cs only: nothing outside src/, no other kind of file
        Assert.All(names, n => Assert.True(n.StartsWith("src/", StringComparison.Ordinal) && n.EndsWith(".cs", StringComparison.Ordinal), n));
        Assert.Contains("src/Darklands.Cards/Scripts/S072/BeforeTheCityWalls.cs", names);
        Assert.Contains(names, n => n.StartsWith("src/Darklands.Core/", StringComparison.Ordinal));
        using var refs = new ZipArchive(typeof(EngineBundle).Assembly.GetManifestResourceStream("cards-references.zip")!);
        Assert.Contains(refs.Entries, e => e.Name == "System.Runtime.dll");
    }

    [Fact]
    public void TheBundleUnpacksOnceAndBuildsTheSameDatabase()
    {
        var data = Path.Combine(Path.GetTempPath(), "dl-bundle-" + Guid.NewGuid().ToString("N"));
        try
        {
            EngineBundle.BindAsSingleFile(true);
            var root = EngineBundle.Unpack(data);
            Assert.EndsWith("engine-" + EngineBundle.Commit, root, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(root, "src", "Darklands.Cards", "Scripts", "S072", "BeforeTheCityWalls.cs")));
            Assert.True(File.Exists(Path.Combine(root, "ref", "System.Runtime.dll")));
            var marked = File.GetLastWriteTimeUtc(Path.Combine(root, ".complete"));
            Assert.Equal(root, EngineBundle.Unpack(data));
            Assert.Equal(marked, File.GetLastWriteTimeUtc(Path.Combine(root, ".complete")));

            // the engine on the bundle's sources and reference assemblies, as in a single-file Workshop: the repository's database
            var db = CardDatabaseBuilder.Build(root, fixture.Game);
            var repo = fixture.Database;
            Assert.Equal(repo.Cards.Select(c => (c.Number, c.Status)), db.Cards.Select(c => (c.Number, c.Status)));
            Assert.Equal(repo.Exits.Select(e => (e.From, e.To, e.Verdict)), db.Exits.Select(e => (e.From, e.To, e.Verdict)));
            Assert.Equal(repo.Texts.Select(t => (t.Card, t.File, t.Block, t.Verdict)), db.Texts.Select(t => (t.Card, t.File, t.Block, t.Verdict)));
            Assert.Equal(repo.Blocks.Select(b => (b.File, b.Index, b.Status)), db.Blocks.Select(b => (b.File, b.Index, b.Status)));
            Assert.Equal(repo.States.Select(s => (s.Key, s.Verdict)), db.States.Select(s => (s.Key, s.Verdict)));
            // stored under a stamp of the bundle's own folder (its commit), not the repository's
            Assert.NotEqual(Darklands.Workshop.Cards.CardDatabaseStore.Stamp(fixture.Sources, fixture.Game), Darklands.Workshop.Cards.CardDatabaseStore.Stamp(root, fixture.Game));
        }
        finally
        {
            EngineBundle.BindAsSingleFile(false);
            if (Directory.Exists(data))
            {
                Directory.Delete(data, recursive: true);
            }
        }
    }
}
