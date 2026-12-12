using Avalonia.Headless;
using Darklands.Rendering;
using Darklands.Workshop.MediaPage;

namespace Darklands.Workshop.Tests;

/// <summary>
/// The Pictures and Sounds pages (release 1.3, beta) drawn without a screen, on a copy of the example mod (the wayside shrine, with
/// its own picture and bell): each lists the mod's files, the Pictures page shows the card window and the 320x200 picture the game
/// makes, a file is imported into the mod's folder, the check finds a missing picture, and Pack refuses it until it is back. With
/// DARKLANDS_WORKSHOP_MEDIA_SHOTS set, pictures of the pages are saved there.
/// </summary>
[Collection(WorkshopWindowTests.Collection)]
public sealed class MediaPagesTests
{
    private const string Shrine = "mod:wayside-shrine/pictures/shrine.png";
    private const string Bell = "mod:wayside-shrine/sound/bell.wav";

    [Fact]
    public async Task ThePagesListPreviewImportCheckAndPackTheModsMedia()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var shots = Environment.GetEnvironmentVariable("DARKLANDS_WORKSHOP_MEDIA_SHOTS");
        var root = Directory.CreateTempSubdirectory("dl-media-mod").FullName;
        var mod = CopyExampleMod(Path.Combine(root, "wayside-shrine"));
        try
        {
            await WorkshopWindowTests.Session.Value.Dispatch(() =>
            {
                void Shot(MediaWindow window, string name)
                {
                    Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                    if (shots is { Length: > 0 })
                    {
                        Directory.CreateDirectory(shots);
                        window.CaptureRenderedFrame()?.Save(Path.Combine(shots, name + ".png"));
                    }
                }

                // the Pictures page: the shrine's picture, shown as the game draws it
                var pictures = new MediaWindow(files.Root, MediaKind.Pictures) { Width = 1500, Height = 1000 };
                pictures.Show();
                pictures.OpenMod(mod);
                Assert.Equal([Shrine], pictures.Listed);
                pictures.Choose(Shrine);
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                var (card, small, large) = pictures.Previews;
                Assert.NotNull(card);
                Assert.Equal((320, 200), (small!.Width, small.Height));
                Assert.Equal(Path.Combine(mod, "pictures", "shrine.png"), large);
                Assert.Empty(pictures.RunCheck());
                Shot(pictures, "media-1-pictures");

                // a picture imported: copied into pictures/, listed, and no card uses it yet (a note, not a problem)
                var outside = Path.Combine(root, "road.png");
                PngCodec.Write(new RgbaImage(640, 400, Enumerable.Repeat(0xFF406080u, 640 * 400).ToArray()), outside);
                Assert.Equal("mod:wayside-shrine/pictures/road.png", pictures.Import(outside));
                Assert.True(File.Exists(Path.Combine(mod, "pictures", "road.png")));
                Assert.Equal("mod:wayside-shrine/pictures/road-2.png", pictures.Import(outside));
                Assert.Contains("mod:wayside-shrine/pictures/road.png", pictures.Listed);
                Assert.Empty(pictures.RunCheck());
                Assert.Contains(pictures.Status, l => l.StartsWith("Note:", StringComparison.Ordinal) && l.Contains("road.png", StringComparison.Ordinal));
                // not a PNG: refused, nothing copied
                var text = Path.Combine(root, "notes.txt");
                File.WriteAllText(text, "x");
                Assert.Null(pictures.Import(text));
                Assert.False(File.Exists(Path.Combine(mod, "pictures", "notes.txt")));

                // the card's picture gone: the check says so, and Pack refuses until it is back
                var file = Path.Combine(mod, "pictures", "shrine.png");
                var kept = Path.Combine(root, "shrine-kept.png");
                File.Move(file, kept);
                pictures.OpenMod(mod);
                Assert.NotEmpty(pictures.RunCheck());
                Assert.Null(pictures.PackTo(root));
                File.Move(kept, file);
                pictures.OpenMod(mod);
                pictures.Close();

                // the Sounds page: the bell, with where the card plays it (both prayer lines: before and after a blessing)
                var sounds = new MediaWindow(files.Root, MediaKind.Sounds) { Width = 1500, Height = 1000 };
                sounds.Show();
                sounds.OpenMod(mod);
                Assert.Equal([Bell], sounds.Listed);
                var bell = Assert.Single(sounds.Media!.Sounds);
                Assert.Equal(2, bell.Uses.Count);
                Assert.Empty(sounds.RunCheck());
                Shot(sounds, "media-2-sounds");
                var zip = sounds.PackTo(root);
                Assert.NotNull(zip);
                using (var archive = System.IO.Compression.ZipFile.OpenRead(zip!))
                {
                    var names = archive.Entries.Select(e => e.FullName).ToList();
                    Assert.Contains("wayside-shrine/pictures/shrine.png", names);
                    Assert.Contains("wayside-shrine/sound/bell.wav", names);
                }
                sounds.Close();
            }, CancellationToken.None);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // a copy of the repository's example mod (docs/mods/wayside-shrine), found from the tests' folder up
    private static string CopyExampleMod(string into)
    {
        var at = new DirectoryInfo(AppContext.BaseDirectory);
        while (at is not null && !Directory.Exists(Path.Combine(at.FullName, "docs", "mods", "wayside-shrine")))
        {
            at = at.Parent;
        }
        var from = Path.Combine(at!.FullName, "docs", "mods", "wayside-shrine");
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(into, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        return into;
    }
}
