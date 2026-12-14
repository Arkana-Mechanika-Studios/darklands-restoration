using Avalonia;

namespace Darklands.Workshop;

/// <summary>
/// The Darklands Workshop (decision 13): <c>DarklandsWorkshop [--game &lt;game folder&gt;] [&lt;pack folder&gt;]</c>. Its first editor is
/// the translators' text editor (docs/LOCALISATION.md); the packs it writes live outside the program and the repository.
/// </summary>
// Not in the original: the 1.1 Workshop (W-0 + E-text).
internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // portable, as the game is: workshop-data next to the program while it can be written, else the per-user folder; the
        //   data of a Workshop before 1.3 (the roaming folder) is copied over once (WorkshopDataFolder)
        WorkshopSettings.Folder = WorkshopDataFolder.Decide(log: line => System.Diagnostics.Trace.WriteLine(line)).Folder;
        // the mod check opens the mods' battle figures (their size, and whether one is still the game's frames: release 1.3)
        Darklands.Simulation.Mods.ModFigures.ReadPng = Darklands.Rendering.PngCodec.ReadSizeAndIndices;
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure(() => new WorkshopApp()).UsePlatformDetect().LogToTrace();
}
