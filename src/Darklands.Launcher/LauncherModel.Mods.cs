namespace Darklands.Launcher;

/// <summary>
/// The Mods tab's part of the settings being edited (docs/MODS.md "The launcher's Mods tab"): the mods ticked, in the order the
/// settings file's "mods" keeps them, the mods offered in the mods folders, and what the game's mod check says of them.
/// </summary>
/// <remarks>
/// The check reads every mod and the game's files, which takes a moment: it runs on a thread of its own each time the list
/// changes, and the tab shows the last result until the new one is in (<see cref="ModsChecking"/>). The order shown is the
/// player's; the game may still play a mod after the mods it requires or loads after, which the lines' <see cref="ModLine.Order"/>
/// says.
/// </remarks>
// Not in the original: the launcher's Mods tab (release 1.3 step L2, loader question 5).
internal sealed partial class LauncherModel
{
    /// <summary>The mods ticked, in the order they are played (the settings file's "mods").</summary>
    public List<string> Mods { get; }

    /// <summary>The ticked mods as the settings file had them (a change is written).</summary>
    private readonly IReadOnlyList<string> _initialMods;

    /// <summary>
    /// Developer mode, for making mods (dev.mode; loader question 8): the box under the Mods tab's list. With it on the game gives the
    /// inspector (F9) and the console's rule and reload.
    /// </summary>
    // Not in the original: developer mode (release 1.3 step L3).
    public bool DevMode { get; set; }

    private readonly bool _initialDevMode;

    // the mods found in the mods folders, for the game folder they were looked for with
    private (string? Game, IReadOnlyList<string> Names)? _offered;

    // the check under way or done: its list (ticked | others | game folder) and its result
    private (string Key, Task<IReadOnlyList<ModLine>> Task)? _check;

    /// <summary>How long a new check is waited for before the tab is drawn with the last one's lines.</summary>
    private static readonly TimeSpan QuickCheck = TimeSpan.FromMilliseconds(100);

    // the last check that finished, shown while a newer one runs
    private IReadOnlyList<ModLine> _lastLines = [];

    /// <summary>Whether the host offers mods at all (<see cref="LauncherContext.Mods"/>).</summary>
    public bool ModsOffered => _context.Mods is not null;

    /// <summary>The mods in the mods folders that are not ticked, sorted by name (read once per game folder).</summary>
    public IReadOnlyList<string> Unticked
    {
        get
        {
            if (_context.Mods is not { } access)
            {
                return [];
            }
            if (_offered is not { } offered || offered.Game != GameFolderChecked)
            {
                offered = (GameFolderChecked, access.Find(GameFolderChecked));
                _offered = offered;
            }
            return [.. offered.Names.Where(n => !Mods.Contains(n, StringComparer.OrdinalIgnoreCase))];
        }
    }

    /// <summary>Every mod line: the ticked ones in their order, then the others by name.</summary>
    public IReadOnlyList<string> ModNames => [.. Mods, .. Unticked];

    /// <summary>
    /// The lines of the Mods tab: the mod check's, when it has read the list as it is now (else the last check's, where it named the
    /// same mod, and a plain line for a mod it has not read yet). Starts the check when the list changed.
    /// </summary>
    public IReadOnlyList<ModLine> ModLines
    {
        get
        {
            var ticked = Mods.ToList();
            var others = Unticked;
            // the packs chosen on the Advanced tab take part: a mod's language or fonts are not played beside them
            var packs = (LanguagePack, FontPack);
            var key = string.Join('\u001f', ticked) + "\u001e" + string.Join('\u001f', others) + "\u001e" + GameFolderChecked + "\u001e" + packs;
            if (_check is not { } check || check.Key != key)
            {
                var game = GameFolderChecked;
                check = (key, Task.Run(() => _context.Mods!.Check(ticked, others, game, packs)));
                _check = check;
                // a quick check (a few small mods) is shown at once, without a frame of "Checking the mods…"
                try
                {
                    check.Task.Wait(QuickCheck);
                }
                catch (AggregateException)
                {
                    // the check failed: the tab says why (ModsCheckFailed)
                }
            }
            if (check.Task.IsCompletedSuccessfully)
            {
                _lastLines = check.Task.Result;
                return _lastLines;
            }
            // not read yet: the last result's line for each mod it named, the mod's name alone for one it did not
            return [.. ticked.Select(n => Earlier(n) with { Ticked = true }).Concat(others.Select(n => Earlier(n) with { Ticked = false }))];
        }
    }

    private ModLine Earlier(string name) =>
        _lastLines.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) ?? new ModLine(name, name, "", false, false, false, null);

    /// <summary>Whether the mod check is still reading the list as it is now (the tab is drawn again until it is done).</summary>
    public bool ModsChecking => _check is { } check && !check.Task.IsCompleted;

    /// <summary>The check's failure, when it could not run at all (shown on the tab); null when it ran or is running.</summary>
    public string? ModsCheckFailed => _check is { Task.IsFaulted: true } check ? check.Task.Exception!.GetBaseException().Message : null;

    /// <summary>Ticks a mod (it is played last) or unticks it.</summary>
    public void ToggleMod(string name)
    {
        var at = Mods.FindIndex(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0)
        {
            Mods.RemoveAt(at);
        }
        else
        {
            Mods.Add(name);
        }
    }

    /// <summary>Moves a ticked mod one place earlier (-1) or later (+1) among the ticked ones; false when it cannot go further.</summary>
    public bool MoveMod(string name, int step)
    {
        var at = Mods.FindIndex(m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase));
        var to = at + step;
        if (at < 0 || to < 0 || to >= Mods.Count)
        {
            return false;
        }
        (Mods[at], Mods[to]) = (Mods[to], Mods[at]);
        return true;
    }

    /// <summary>Looks in the mods folders again (a zip was added, old copies removed).</summary>
    public void RefreshMods()
    {
        _offered = null;
        _check = null;
    }
}
