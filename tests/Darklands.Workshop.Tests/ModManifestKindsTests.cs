using Avalonia.Headless;
using Darklands.Content;
using Darklands.Simulation.Mods;
using Darklands.Workshop.RecordsPage;
using Xunit;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Workshop's side of the spec-1 loader (release 1.3 L1): New mod… writes a spec-1 mod.json named after its folder, which must
/// be an id; a page that adds pictures, sounds or record changes adds their kinds to <c>kinds</c>, keeping the file's comments.
/// All on the temporary folder.
/// </summary>
public sealed class ModManifestKindsTests
{
    [Fact]
    public void AKindTheModNowHoldsIsAddedAndTheCommentsStay()
    {
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-kinds-sync").FullName, "kind-mod");
        Directory.CreateDirectory(Path.Combine(folder, "pictures"));
        File.WriteAllBytes(Path.Combine(folder, "pictures", "a.png"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), """
            // my mod
            {
              "spec": 1, "id": "kind-mod", "name": "Kinds", "version": "1.0.0", "engine": "*",
              "kinds": ["records"] // what it holds
            }
            """);
        Assert.Contains(ModFolder.From(ModFolders.Read(folder)).Problems, p => p.Contains("do not name \"pictures\"", StringComparison.Ordinal));
        Assert.Equal(["pictures"], ModManifestKinds.Sync(folder));
        var text = File.ReadAllText(Path.Combine(folder, ModFolders.ManifestName));
        Assert.Contains("\"kinds\": [\"records\", \"pictures\"] // what it holds", text, StringComparison.Ordinal);
        Assert.StartsWith("// my mod", text, StringComparison.Ordinal);
        Assert.Empty(ModFolder.From(ModFolders.Read(folder)).Problems);
        // nothing more to add: the file is not written again
        var written = File.GetLastWriteTimeUtc(Path.Combine(folder, ModFolders.ManifestName));
        Assert.Empty(ModManifestKinds.Sync(folder));
        Assert.Equal(written, File.GetLastWriteTimeUtc(Path.Combine(folder, ModFolders.ManifestName)));
    }

    [Fact]
    public void AnOlderModJsonIsLeftAlone()
    {
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-kinds-old").FullName, "old-mod");
        Directory.CreateDirectory(Path.Combine(folder, "sound"));
        File.WriteAllBytes(Path.Combine(folder, "sound", "a.wav"), [1]);
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), """{ "name": "Old", "version": "1.0" }""");
        Assert.Empty(ModManifestKinds.Sync(folder));
        Assert.Equal("""{ "name": "Old", "version": "1.0" }""", File.ReadAllText(Path.Combine(folder, ModFolders.ManifestName)));
    }

    [Theory]
    [InlineData("My Mod")]
    [InlineData("ab")]
    [InlineData("under_score")]
    public void NewModRefusesAFolderNameThatIsNotAnId(string name)
    {
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-new-mod-id").FullName, name);
        var refused = Assert.Throws<IOException>(() => RecordsProject.Create(folder, name, null!));
        Assert.Contains("cannot be a mod's id", refused.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder));
    }

    /// <summary>New mod… writes a spec-1 mod.json the game plays once the mod changes a record.</summary>
    [Fact]
    public void NewModWritesASpec1ModJson()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var folder = Path.Combine(Directory.CreateTempSubdirectory("dl-new-mod-spec1").FullName, "fresh-mod");
        var project = RecordsProject.Create(folder, "Fresh", GameData.For(files));
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(1, mod.Info.Spec);
        Assert.Equal("fresh-mod", mod.Info.Id);
        Assert.Equal("1.0.0", mod.Info.Version);
        Assert.Equal(["records"], mod.Info.DeclaredKinds);
        Assert.True(mod.Info.Engine.Holds(ModOrder.ProgramVersion));
        Assert.Contains(mod.Warnings, w => w.Contains("names \"records\" but the mod holds none", StringComparison.Ordinal));
        Assert.Equal(1, project.Describe().Spec);
    }

    /// <summary>
    /// Check on the Records page says what the game reads the mod as: spec, kinds, class and content hash (a shot of it with
    /// DARKLANDS_WORKSHOP_RECORDS_SHOTS); the spec-1 sample has no finding and no warning.
    /// </summary>
    [Fact]
    public async Task CheckSaysTheSpecKindsClassAndHash()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_RECORDS_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-check-spec1").FullName;
        var folder = Path.Combine(root, "wayside-shrine");
        var sample = new DirectoryInfo(AppContext.BaseDirectory);
        while (sample is not null && !File.Exists(Path.Combine(sample.FullName, "Darklands.slnx")))
        {
            sample = sample.Parent;
        }
        var source = Path.Combine(sample!.FullName, "docs", "mods", "wayside-shrine");
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(folder, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                var window = new RecordsWindow(files.Root) { Width = 1500, Height = 900 };
                window.Show();
                window.OpenMod(folder);
                Assert.Empty(window.RunCheck());
                var (spec, kinds, kind, hash, warnings) = window.Project!.Describe();
                Assert.Equal((1, "gameplay"), (spec, kind));
                Assert.Equal(["pictures", "sound", "cards", "records"], kinds);
                Assert.Equal(ModLimits.ContentHash(folder), hash);
                Assert.Empty(warnings);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                if (shots is { Length: > 0 })
                {
                    Directory.CreateDirectory(shots);
                    window.CaptureRenderedFrame()?.Save(Path.Combine(shots, "records-16-check-spec1.png"));
                }
                window.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
