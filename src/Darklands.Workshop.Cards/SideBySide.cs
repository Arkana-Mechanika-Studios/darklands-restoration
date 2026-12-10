using System.Diagnostics;
using System.Globalization;
using System.Text;
using Darklands.Content;
using Darklands.Persistence;
using Darklands.Simulation;

namespace Darklands.Workshop.Cards;

/// <summary>
/// Research layer only (behind the developer switch, compiled out of a release build): a scenario or a branch played side by side
/// with the original game under the project's oracle (tools/oracle/vis10.py). The scenario is written as the original's saved game
/// (a real saved game loaded, the scenario's world set on it, written back by the game's own writer), both games load it, take the
/// same keys (each text continued, each choice of the branch chosen) and save their screens at every step; vis10 then puts the two
/// screens of each step side by side. Rolls are the seed's on both sides (the original's cannot be forced). The run takes the
/// project's heavy lock (scratch/locks/heavy) and writes into a new folder of its own; nothing is ever removed.
/// </summary>
// Not in the original: the Workshop's Cards page (research layer).
public static class SideBySide
{
    /// <summary>Where a side-by-side run reads and writes: the project's root and the files it uses.</summary>
    public sealed record Setup(string Root, string Sources, string Python, string Vis10, string Original, string BaseSave, string Headless)
    {
        public string Lock => Path.Combine(Root, "scratch", "locks", "heavy");

        public string Runs => Path.Combine(Root, "scratch", "workshop-cards", "side-by-side");
    }

    /// <summary>A run's outcome: its folder, the side-by-side pictures (one per step), and what it said.</summary>
    public sealed record Result(bool Ran, string Folder, IReadOnlyList<string> Pictures, string Message);

    /// <summary>Is side by side possible in this build (never in a release build).</summary>
    public static bool Available => ResearchSwitch.Available;

    /// <summary>The setup for the sources at <paramref name="sources"/>, or null with <paramref name="why"/> when a part is missing.</summary>
    public static Setup? Find(string sources, out string why)
    {
        ArgumentNullException.ThrowIfNull(sources);
        // the project's root holds code\ (or worktrees\<name>), game\, scratch\, tools\python
        var root = Environment.GetEnvironmentVariable("DARKLANDS_ROOT") is { Length: > 0 } r ? r
            : new[] { Path.GetFullPath(Path.Combine(sources, "..")), Path.GetFullPath(Path.Combine(sources, "..", "..")) }
                .FirstOrDefault(d => File.Exists(Path.Combine(d, "game", "DARKLAND", "DARKLAND.EXE")));
        if (root is null)
        {
            why = "The project's root (with game\\DARKLAND\\DARKLAND.EXE) is not above the sources; set DARKLANDS_ROOT.";
            return null;
        }
        var python = Path.Combine(root, "tools", "python", "Scripts", OperatingSystem.IsWindows() ? "python.exe" : "python");
        var vis10 = Path.Combine(sources, "tools", "oracle", "vis10.py");
        var original = Path.Combine(root, "game", "DARKLAND", "DARKLAND.EXE");
        var baseSave = Path.Combine(root, "game", "DARKLAND", "SAVES", "DKSAVE0.SAV");
        var headless = new[] { "Release", "Debug" }
            .Select(c => Path.Combine(sources, "src", "Darklands.Host.Headless", "bin", c, "net10.0", OperatingSystem.IsWindows() ? "Darklands.Host.Headless.exe" : "Darklands.Host.Headless"))
            .FirstOrDefault(File.Exists);
        why = !File.Exists(python) ? $"The project's Python is missing ({python})."
            : !File.Exists(vis10) ? $"The oracle's vis10.py is missing ({vis10})."
            : !File.Exists(baseSave) ? $"The base saved game is missing ({baseSave})."
            : headless is null ? "The headless host is not built (dotnet build -c Release src/Darklands.Host.Headless)."
            : "";
        return why.Length > 0 ? null : new Setup(root, sources, python, vis10, original, baseSave, headless!);
    }

    /// <summary>
    /// The scenario as the original's saved game: <paramref name="baseSave"/> loaded with the player's <paramref name="gameFolder"/>,
    /// the scenario's world set on it (its place, flags, hour, events, the card and the one before), written by the game's writer
    /// to <paramref name="sav"/> (and its .BSV beside it).
    /// </summary>
    public static void WriteSave(GameScenario scenario, string gameFolder, string baseSave, string sav)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        var state = LoadBase(gameFolder, baseSave);
        scenario.Apply(state);
        var (bytes, battle) = OriginalSaves.Write(state, comment: "Workshop scenario");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(sav))!);
        File.WriteAllBytes(sav, bytes);
        File.WriteAllBytes(Path.ChangeExtension(sav, ".BSV"), battle);
    }

    private static Darklands.Core.GameState LoadBase(string gameFolder, string baseSave)
    {
        var world = Darklands.Content.GameData.For(new GameFiles(gameFolder)).World;
        return new SaveFolder(Path.GetDirectoryName(Path.GetFullPath(baseSave))!).Load(Path.GetFileName(baseSave), world).State;
    }

    /// <summary>The place the base saved game is at (the side by side plays there).</summary>
    public static int BasePlace(string gameFolder, string baseSave) => LoadBase(gameFolder, baseSave).CurrentLocation;

    /// <summary>
    /// The oracle's script: the saved game loaded (as every vis10 session: t, l), a shot; then for each step of the scenario the text
    /// continued and a shot, and for a choice the line of the menu drawn chosen (<paramref name="linesDrawn"/>: the pointer onto it,
    /// Enter) and a shot. Both games take the same keys. A choice whose drawn line is not known stops the script there.
    /// </summary>
    public static string Script(GameScenario scenario, IReadOnlyList<int> linesDrawn)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(linesDrawn);
        var s = new StringBuilder();
        s.AppendLine(CultureInfo.InvariantCulture, $"# Workshop side by side: {scenario.Title} (card 0x{scenario.Card:X2}; a preview: the way there skipped)");
        s.AppendLine("key:t").AppendLine("wait:5").AppendLine("key:l").AppendLine("wait:300").AppendLine("shot:s00-loaded");
        var k = 0;
        var choice = 0;
        foreach (var step in scenario.Steps)
        {
            k++;
            s.AppendLine("key:space").AppendLine("wait:100").AppendLine(CultureInfo.InvariantCulture, $"shot:s{k:D2}-text");
            if (step < 0)
            {
                continue;
            }
            if (choice >= linesDrawn.Count || linesDrawn[choice] < 0)
            {
                s.AppendLine(CultureInfo.InvariantCulture, $"# the branch's choice {choice + 1} (line {step + 1}) was not taken by the restoration's own play: the script ends here");
                return s.ToString();
            }
            s.AppendLine(CultureInfo.InvariantCulture, $"option:{linesDrawn[choice]}").AppendLine("wait:30").AppendLine("key:enter").AppendLine("wait:150")
                .AppendLine(CultureInfo.InvariantCulture, $"shot:s{k:D2}-line{step + 1}");
            choice++;
        }
        // the screen the branch leads to, its first text continued once
        s.AppendLine("key:space").AppendLine("wait:150").AppendLine("shot:s99-end");
        return s.ToString();
    }

    /// <summary>
    /// Runs the side by side: takes the heavy lock (when another run holds it: nothing runs, and the message says whose it is),
    /// writes the save and the script into a new run folder, runs vis10 (the original under the oracle and the headless host), composes
    /// each step's pictures and lets the lock go. <paramref name="progress"/> hears each stage.
    /// </summary>
    public static async Task<Result> RunAsync(Setup setup, GameScenario scenario, string gameFolder, Action<string>? progress = null, CancellationToken cancel = default)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(scenario);
        if (!Available)
        {
            return new Result(false, "", [], "Side by side is not part of this build.");
        }
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var folder = Path.Combine(setup.Runs, $"{(scenario.Watch ? "branch" : "card")}-{scenario.Card:X2}-{stamp}");
        // the heavy lock: atomic (a folder made or not), its owner written in it
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(setup.Lock)!);
            if (Directory.Exists(setup.Lock))
            {
                var owner = File.Exists(Path.Combine(setup.Lock, "owner.txt")) ? File.ReadAllText(Path.Combine(setup.Lock, "owner.txt")).Trim() : "unknown";
                return new Result(false, folder, [], $"The heavy lock is held ({owner}): try again when that run ends.");
            }
            Directory.CreateDirectory(setup.Lock);
        }
        catch (IOException e)
        {
            return new Result(false, folder, [], "The heavy lock could not be taken: " + e.Message);
        }
        var ownerFile = Path.Combine(setup.Lock, "owner.txt");
        try
        {
            await File.WriteAllTextAsync(ownerFile, $"Workshop side by side (card 0x{scenario.Card:X2}) {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n", cancel).ConfigureAwait(false);
            Directory.CreateDirectory(folder);
            progress?.Invoke("Writing the saved game and the script…");
            var sav = Path.Combine(folder, "DKSAVE0.SAV");
            WriteSave(scenario, gameFolder, setup.BaseSave, sav);
            // the lines of the menus drawn: the branch played first by the restoration alone, at the saved game's place
            progress?.Invoke("Playing the branch in the restoration to find the lines its menus draw…");
            var lines = await LinesDrawn(setup, scenario with { Place = BasePlace(gameFolder, setup.BaseSave) }, gameFolder, folder, cancel).ConfigureAwait(false);
            var script = Path.Combine(folder, "side-by-side.steps");
            await File.WriteAllTextAsync(script, Script(scenario, lines), cancel).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(folder, "scenario.json"), scenario.ToJson(), cancel).ConfigureAwait(false);
            progress?.Invoke("Running the original under the oracle and the restoration beside it (minutes)…");
            var run = Path.Combine(folder, "run");
            var code = await Python(setup, ["run", script, run, "--save", sav, "--headless", setup.Headless], Path.Combine(folder, "run.log"), cancel).ConfigureAwait(false);
            if (code != 0)
            {
                return new Result(false, folder, [], $"The oracle's run ended with {code}: see {Path.Combine(folder, "run.log")}.");
            }
            progress?.Invoke("Composing the pictures…");
            var shots = Directory.Exists(Path.Combine(run, "orig"))
                ? Directory.GetFiles(Path.Combine(run, "orig"), "s*.idx").Select(Path.GetFileNameWithoutExtension).Order(StringComparer.Ordinal).ToList()
                : [];
            var pictures = new List<string>();
            foreach (var shot in shots)
            {
                if (!File.Exists(Path.Combine(run, "cs", shot + ".idx")))
                {
                    continue;
                }
                var stem = Path.Combine(folder, shot!);
                await Python(setup, ["compose", run, shot!, "Original (DARKLAND.EXE)", "Restoration", stem], Path.Combine(folder, "compose.log"), cancel).ConfigureAwait(false);
                if (File.Exists(stem + ".png"))
                {
                    pictures.Add(stem + ".png");
                }
            }
            return new Result(true, folder, pictures, $"{pictures.Count} steps side by side in {folder}.");
        }
        finally
        {
            // the lock is ours: let it go, also on failure
            if (File.Exists(ownerFile))
            {
                File.Delete(ownerFile);
            }
            if (Directory.Exists(setup.Lock) && !Directory.EnumerateFileSystemEntries(setup.Lock).Any())
            {
                Directory.Delete(setup.Lock);
            }
        }
    }

    // the scenario played as a watched branch by the headless host alone: the line of each menu drawn its choices were
    private static async Task<IReadOnlyList<int>> LinesDrawn(Setup setup, GameScenario scenario, string gameFolder, string folder, CancellationToken cancel)
    {
        var pre = Path.Combine(folder, "pre-pass");
        Directory.CreateDirectory(pre);
        var file = Path.Combine(pre, "scenario.json");
        await File.WriteAllTextAsync(file, (scenario with { Watch = true, PauseMilliseconds = 200, Rolls = GameScenario.RollsFixed }).ToJson(), cancel).ConfigureAwait(false);
        var start = new ProcessStartInfo(setup.Headless) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { gameFolder, pre, "saves:" + Path.Combine(pre, "saves"), "scenario:" + file, "wait:30", "key:enter", $"wait:{300 + 100 * scenario.Steps.Count}", "shot:end" })
        {
            start.ArgumentList.Add(a);
        }
        using var process = Process.Start(start) ?? throw new InvalidOperationException("the headless host could not be started");
        var output = await process.StandardOutput.ReadToEndAsync(cancel).ConfigureAwait(false);
        await process.WaitForExitAsync(cancel).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(pre, "headless.log"), output, cancel).ConfigureAwait(false);
        const string Marker = "scenario lines drawn: ";
        var line = output.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith(Marker, StringComparison.Ordinal));
        return line is null || line.Length == Marker.Length ? []
            : [.. line[Marker.Length..].Split(',').Select(x => int.Parse(x, CultureInfo.InvariantCulture))];
    }

    private static async Task<int> Python(Setup setup, IReadOnlyList<string> args, string log, CancellationToken cancel)
    {
        var start = new ProcessStartInfo(setup.Python) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "-I", "-B", setup.Vis10 }.Concat(args))
        {
            start.ArgumentList.Add(a);
        }
        start.Environment["DARKLANDS_ROOT"] = setup.Root;
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Python could not be started");
        var output = process.StandardOutput.ReadToEndAsync(cancel);
        var errors = process.StandardError.ReadToEndAsync(cancel);
        await process.WaitForExitAsync(cancel).ConfigureAwait(false);
        await File.AppendAllTextAsync(log, $"> vis10.py {string.Join(' ', args)}\n{await output.ConfigureAwait(false)}{await errors.ConfigureAwait(false)}\n", cancel).ConfigureAwait(false);
        return process.ExitCode;
    }
}
