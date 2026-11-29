// The card map command: builds the map of the card scripts (texts, exits, world state) joined with the player's game data,
// and writes it as JSON plus a static viewer (index.html, no server) into the output folder.
//
//   dotnet run -c Release --project tools/card-map -- [--root <repository>] [--game <game folder>] [--out <folder>]
//
// --game defaults to DARKLANDS_GAME_DIR; --out to <DARKLANDS_ROOT>/scratch/card-map. Nothing is written into the repository.
using System.Diagnostics;
using Darklands.CardMap;

var root = Option("--root") ?? FindRoot(Directory.GetCurrentDirectory());
var game = Option("--game") ?? Environment.GetEnvironmentVariable("DARKLANDS_GAME_DIR");
var output = Option("--out")
    ?? (Environment.GetEnvironmentVariable("DARKLANDS_ROOT") is { Length: > 0 } dr ? Path.Combine(dr, "scratch", "card-map") : null);
if (root is null || output is null)
{
    Console.Error.WriteLine("usage: card-map [--root <repository>] [--game <game folder>] --out <folder>");
    return 2;
}
var full = Path.GetFullPath(output);
if (full.StartsWith(Path.GetFullPath(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("the map holds the game's texts: write it outside the repository");
    return 2;
}

var doc = CardMapBuilder.Build(root, game, Commit(root), Console.Out);
Directory.CreateDirectory(full);
File.WriteAllText(Path.Combine(full, "card-map.json"), CardMapJson.Serialize(doc));
CardMapViewer.Write(doc, full);
Console.WriteLine($"{doc.Cards.Count} cards, {doc.Files.Count} message files, {doc.States.Count} state items -> {full}");
foreach (var w in doc.Warnings)
{
    Console.WriteLine("warning: " + w);
}
return 0;

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

static string? FindRoot(string from)
{
    for (var d = new DirectoryInfo(from); d is not null; d = d.Parent)
    {
        if (File.Exists(Path.Combine(d.FullName, "Darklands.slnx")))
        {
            return d.FullName;
        }
    }
    return null;
}

static string Commit(string root)
{
    try
    {
        using var p = Process.Start(new ProcessStartInfo("git", ["-C", root, "rev-parse", "--short", "HEAD"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        });
        var text = p?.StandardOutput.ReadToEnd().Trim() ?? "";
        p?.WaitForExit();
        return text;
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return "";
    }
}
