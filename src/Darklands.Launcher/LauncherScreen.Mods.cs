using Darklands.Launcher.Drawing;

namespace Darklands.Launcher;

/// <summary>
/// The settings panel's Mods tab (docs/MODS.md "The launcher's Mods tab"): one line per mod in the mods folders, the ticked ones
/// first in the order they are played, then the others by name. A line shows a tick box, the mod's name and version, whether it
/// changes play (gameplay) or only the look, sound or text (cosmetic), and for a ticked mod two small arrows that move it; under it,
/// why the game would not play it, as the mod check says. Below the list: the mods folder, and the unpacked copies of zips no zip
/// needs any more.
/// </summary>
/// <remarks>
/// The keyboard: ↑/↓ go from line to line, Enter or Space ticks or unticks, Alt+↑/↓ move the ticked mod; a list longer than the
/// tab scrolls with the line chosen, and the marks "more above" / "more below" scroll it by a click. A mod's zip dropped on the
/// window is copied into the mods folder and ticked.
/// </remarks>
// Not in the original: the launcher's Mods tab (release 1.3 step L2, loader question 5).
internal sealed partial class LauncherScreen
{
    // the line chosen (keyboard and clicks), the line under the pointer (-1: none), the first line shown
    private int _modFocus;
    private int _modHover = -1;
    private int _modScroll;

    // where each line shown was drawn (its row and its status line), with its place in the list
    private readonly List<(Rect Area, int Index)> _modSpots = [];

    // what "Remove old copies" would remove, counted once per game folder (it reads every zip)
    private (string? Game, int Count)? _oldCopies;

    /// <summary>The line drawn at a point, or -1.</summary>
    private int ModSpotAt(int x, int y) => _modSpots.LastOrDefault(s => s.Area.Contains(x, y), (default, -1)).Index;

    /// <summary>A press on the tab: the line under it becomes the one chosen.</summary>
    private void ModLineAt(int x, int y)
    {
        if (ModSpotAt(x, y) is >= 0 and var index)
        {
            _modFocus = index;
        }
    }

    /// <summary>
    /// A key on a mod's line: ↑/↓ the line before or after (past the first or the last, the focus leaves the list as elsewhere),
    /// Alt+↑/↓ move the mod. False when the key is not the list's.
    /// </summary>
    private bool ModKey(KeyPressed key)
    {
        if (key.Key is not (LauncherKey.Up or LauncherKey.Down))
        {
            return false;
        }
        var step = key.Key == LauncherKey.Up ? -1 : 1;
        if (key.Alt)
        {
            ModsAction(step < 0 ? Item.ModUp : Item.ModDown);
            return true;
        }
        var count = _model.ModNames.Count;
        if (_modFocus + step < 0 || _modFocus + step >= count)
        {
            return false;
        }
        _modFocus += step;
        return true;
    }

    /// <summary>What a mod line, arrow, more-mark or plate does.</summary>
    private void ModsAction(Item item)
    {
        var names = _model.ModNames;
        var name = _modFocus >= 0 && _modFocus < names.Count ? names[_modFocus] : null;
        var game = _model.GameFolderChecked;
        switch (item)
        {
            case Item.ModLine when name is not null:
                var ticking = !_model.Mods.Contains(name, StringComparer.OrdinalIgnoreCase);
                _model.ToggleMod(name);
                // the line follows its mod: to the end of the ticked ones, or among the others by name
                _modFocus = _model.ModNames.ToList().FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
                _message = ticking ? $"{name} is ticked: it is played after the mods above it." : null;
                _messageColour = PaleCream;
                break;
            case Item.ModUp or Item.ModDown when name is not null:
                if (!_model.Mods.Contains(name, StringComparer.OrdinalIgnoreCase))
                {
                    _message = "Tick a mod to give it a place in the order.";
                    _messageColour = PaleCream;
                }
                else if (_model.MoveMod(name, item == Item.ModUp ? -1 : 1))
                {
                    _modFocus += item == Item.ModUp ? -1 : 1;
                }
                break;
            case Item.ModsAbove:
                _modScroll = Math.Max(0, _modScroll - 1);
                _modFocus = Math.Min(_modFocus, _modScroll);
                break;
            case Item.ModsBelow:
                _modScroll++;
                _modFocus = Math.Max(_modFocus, _modScroll);
                break;
            case Item.ModsFolder:
                if (_context.Mods?.Folder(game) is { } folder)
                {
                    _context.OpenLink(new Uri(Path.GetFullPath(folder)).AbsoluteUri);
                    _message = $"Opened {folder}: put a mod's folder or zip there, then come back here.";
                    _messageColour = PaleCream;
                    _model.RefreshMods();
                    _oldCopies = null;
                }
                else
                {
                    _message = "No mods folder can be written: next to the program, in the game folder or next to it.";
                }
                break;
            case Item.ModsClean when _context.Mods is { } access:
                var (removed, problem) = access.OldCopies(game, true);
                _oldCopies = null;
                _model.RefreshMods();
                _message = problem ?? (removed == 0 ? "No old copies to remove." : $"Removed {removed} old unpacked {(removed == 1 ? "copy" : "copies")}; the zips are unpacked again when played.");
                _messageColour = problem is null ? PaleCream : PaleRed;
                break;
        }
    }

    /// <summary>A mod's zip dropped on the window: copied into the mods folder, ticked, and shown on the Mods tab.</summary>
    private void AddModZip(string path)
    {
        var (name, message) = _context.Mods!.Add(path, _model.GameFolderChecked);
        _model.RefreshMods();
        _oldCopies = null;
        _tab = Tab.Mods;
        _focus = Item.ModLine;
        if (name is not null)
        {
            if (!_model.Mods.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                _model.ToggleMod(name);
            }
            _modFocus = _model.ModNames.ToList().FindIndex(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }
        _message = message;
        _messageColour = name is not null ? PaleCream : PaleRed;
    }

    /// <summary>The tooltip of the Mods tab's controls (the line under the pointer, or chosen with the keyboard).</summary>
    private string ModsHelp(Item item)
    {
        var lines = _model.ModLines;
        var index = _tipByKeyboard || _modHover < 0 ? _modFocus : _modHover;
        var mod = index >= 0 && index < lines.Count ? lines[index] : null;
        return item switch
        {
            Item.TabMods => "The mods in the mods folders: tick the ones to play, in the order they are played. A mod's zip dropped on this window is added. Ctrl+Tab: the next tab.",
            Item.ModLine when mod is not null =>
                $"{mod.Title}{(mod.Version.Length > 0 ? " " + mod.Version : "")} ({mod.Name}): {(mod.Gameplay ? "gameplay: it changes how the game plays; a saved game keeps it" : "cosmetic: its pictures, sound or text only")}."
                + (mod.Reason is { } reason ? $"\n{(mod.Ticked ? "Not played" : "Would not be played")}: {reason}" : "")
                + "\nClick, Enter or Space: tick or untick. Alt+↑/↓: move a ticked mod.",
            Item.ModUp => "Plays this mod earlier (Alt+↑).",
            Item.ModDown => "Plays this mod later (Alt+↓).",
            Item.ModsAbove or Item.ModsBelow => "More mods: click to scroll (or ↑/↓ on the list).",
            Item.ModsFolder => "Opens the mods folder next to the program (made when missing): put a mod's folder or its zip there.",
            Item.DevMode => "For making mods: F9 in the game names what is under the pointer; the console (F11) gets reload (the packs and cosmetic mods "
                + "read again) and rule (a gameplay switch set by hand: the game becomes Custom). Off: the game as players have it.",
            Item.ModsClean => "Removes the unpacked copies of zips that are gone or changed (a zip is unpacked once, into mods\\.unpacked). The zips themselves stay.",
            _ => "",
        };
    }

    /// <summary>
    /// Draws the Mods tab from <paramref name="y"/> down to <paramref name="bottom"/>: a heading, a line of help (or why the list
    /// cannot be read), the lines that fit, and the two plates; returns where it ended.
    /// </summary>
    private int DrawMods(Canvas canvas, View v, RowLayout layout, int y, int bottom, Func<string, string, int, int> section,
        Func<int, Item, (string Text, uint Colour), int> status, TextFace text, TextFace line, TextFace small)
    {
        _modSpots.Clear();
        y = section("Mods", "icon-startup", y);
        if (!_model.ModsOffered)
        {
            return status(y, Item.ModLine, ("Mods are not offered here.", PaleCream));
        }
        var lines = _model.ModLines;
        var tickedNotPlayed = lines.Count(l => l.Ticked && !l.Played);
        var help = _model.ModsCheckFailed is { } failed ? ($"The mods could not be checked: {failed}", PaleRed)
            : lines.Count == 0 ? ("No mods yet: drop a mod's zip on this window, or put its folder in the mods folder.", PaleCream)
            : _model.ModsChecking ? ("Checking the mods…", PaleCream)
            : tickedNotPlayed > 0 ? ($"{tickedNotPlayed} ticked {(tickedNotPlayed == 1 ? "mod is" : "mods are")} not played: see why under {(tickedNotPlayed == 1 ? "it" : "them")}.", PaleRed)
            : ("Ticked mods play from top to bottom. Drop a mod's zip here to add it.", PaleCream);
        y = status(y, Item.ModLine, help);
        y += v.Len(4);

        // the plates' row at the foot of the list, and the developer mode's box over it
        var rowHeight = v.Len(RowHeight);
        var plateHeight = v.Len(PlateHeight);
        var platesTop = bottom - rowHeight;
        var devModeTop = platesTop - rowHeight;
        var listBottom = devModeTop - v.Len(6);

        // each line's height: its row, and a status line when the check has something to say of it
        var heights = lines.Select(l => rowHeight + (Note(l, lines) is null ? 0 : v.Len(StatusHeight))).ToList();
        _modFocus = Math.Clamp(_modFocus, 0, Math.Max(0, lines.Count - 1));
        var markHeight = v.Len(StatusHeight);
        int LastFitting(int first)
        {
            // the last line that fits from `first` on, room kept for the marks
            var room = listBottom - y - (first > 0 ? markHeight : 0);
            var last = first - 1;
            for (var i = first; i < lines.Count; i++)
            {
                var needed = heights[i] + (i < lines.Count - 1 ? markHeight : 0);
                if (room < needed && last >= first)
                {
                    break;
                }
                room -= heights[i];
                last = i;
            }
            return last;
        }
        // the line chosen stays in sight
        _modScroll = Math.Clamp(_modScroll, 0, Math.Max(0, lines.Count - 1));
        if (_modFocus < _modScroll)
        {
            _modScroll = _modFocus;
        }
        while (_modScroll < _modFocus && LastFitting(_modScroll) < _modFocus)
        {
            _modScroll++;
        }
        var lastShown = LastFitting(_modScroll);

        if (_modScroll > 0)
        {
            y = MoreMark(canvas, v, layout, y, $"{_modScroll} more above", Item.ModsAbove, line);
        }
        var tickedCount = lines.Count(l => l.Ticked);
        for (var i = _modScroll; i <= lastShown && i < lines.Count; i++)
        {
            var top = y;
            y = ModRow(canvas, v, layout, y, lines[i], i, i < tickedCount, text, line);
            if (Note(lines[i], lines) is { } note)
            {
                y = status(y, Item.ModLine, note);
            }
            _modSpots.Add((new Rect(layout.Label - v.Len(8), top, layout.Right - layout.Label + v.Len(8), y - top), i));
        }
        if (lastShown < lines.Count - 1)
        {
            MoreMark(canvas, v, layout, y, $"{lines.Count - 1 - lastShown} more below", Item.ModsBelow, line);
        }

        // the foot: the mods folder, and the old copies (counted once per game folder)
        if (_oldCopies is not { } old || old.Game != _model.GameFolderChecked)
        {
            old = (_model.GameFolderChecked, _context.Mods!.OldCopies(_model.GameFolderChecked, false).Count);
            _oldCopies = old;
        }
        var plateWidth = v.Len(150);
        var plateY = platesTop + (rowHeight - plateHeight) / 2;
        Plate(canvas, v, new Rect(layout.Label, plateY, plateWidth, plateHeight), "Open mods folder…", small, Item.ModsFolder, Part.Row);
        Plate(canvas, v, new Rect(layout.Label + plateWidth + v.Len(16), plateY, plateWidth + v.Len(30), plateHeight),
            old.Count == 0 ? "No old copies" : $"Remove old copies ({old.Count})", small, Item.ModsClean, Part.Row);
        Leaf(new Rect(layout.Label, plateY, 2 * plateWidth + v.Len(46), plateHeight), "plates mods");
        DevModeBox(canvas, v, layout, devModeTop, layout.Label, text);
        return platesTop + rowHeight;
    }

    /// <summary>The box "Developer mode (for making mods)" on its row over the plates, from <paramref name="left"/> to the tab's right.</summary>
    private void DevModeBox(Canvas canvas, View v, RowLayout layout, int top, int left, TextFace text)
    {
        var rowHeight = v.Len(RowHeight);
        var area = new Rect(left - v.Len(6), top, layout.Right - left + v.Len(6), rowHeight);
        RowLight(canvas, area, Item.DevMode);
        var size = v.Len(16);
        var box = new Rect(left, top + (rowHeight - size) / 2, size, size);
        canvas.Frame(box, Math.Max(1, v.Len(1.5)), InkSoft);
        if (_model.DevMode)
        {
            Icon(canvas, v, "icon-found", box.Inset(v.Len(2)), InkGreen);
        }
        var label = Fit(text, "Developer mode (for making mods)", layout.Right - box.Right - v.Len(10), fromEnd: false);
        text.Draw(canvas, label, box.Right + v.Len(10), top + (rowHeight - text.LineHeight) / 2, IsFixed(Item.DevMode, out _) ? InkSoft : Ink);
        Hot(area, Item.DevMode, Part.Row);
        Leaf(area, "dev mode");
    }

    /// <summary>
    /// What the line's status says, when it says anything: why the mod is not played (or would not be), or that the game plays a
    /// ticked mod elsewhere in the order (after the mods it needs).
    /// </summary>
    private static (string Text, uint Colour)? Note(ModLine mod, IReadOnlyList<ModLine> lines)
    {
        if (mod.Reason is { } reason)
        {
            return ((mod.Ticked ? "Not played: " : "Would not be played: ") + reason, PaleRed);
        }
        if (mod.Played)
        {
            var place = lines.Where(l => l.Played).ToList().IndexOf(mod);
            if (mod.Order >= 0 && mod.Order != place)
            {
                return ($"Played as number {mod.Order + 1}: after the mods it requires or loads after.", PaleCream);
            }
        }
        return null;
    }

    /// <summary>One mod's row: its tick box, name and version, class, and (ticked) the arrows that move it.</summary>
    private int ModRow(Canvas canvas, View v, RowLayout layout, int top, ModLine mod, int index, bool ticked, TextFace text, TextFace line)
    {
        var rowHeight = v.Len(RowHeight);
        var row = new Rect(layout.Label - v.Len(8), top, layout.Right - layout.Label + v.Len(8), rowHeight);
        // the row's light: the line under the pointer, or the one chosen while the list has the focus
        var alpha = _hover is Item.ModLine or Item.ModUp or Item.ModDown && _modHover == index ? 110 : _focus == Item.ModLine && _modFocus == index ? 60 : 0;
        if (alpha > 0)
        {
            Shade(canvas, row, LampLight, alpha);
        }
        Hot(row, Item.ModLine, Part.Row);

        // the tick box, with a tick in it when the mod is ticked
        var size = v.Len(16);
        var box = new Rect(layout.Label, top + (rowHeight - size) / 2, size, size);
        canvas.Frame(box, Math.Max(1, v.Len(1.5)), InkSoft);
        if (ticked)
        {
            Icon(canvas, v, "icon-found", box.Inset(v.Len(2)), mod.Played ? InkGreen : InkRed);
        }
        Leaf(box, "tick " + mod.Name);

        // the class at the right, the arrows before it (ticked mods only), the name and version in the rest
        var ty = top + (rowHeight - text.LineHeight) / 2;
        var kind = mod.Version.Length == 0 && mod.Reason is null && _model.ModsChecking ? "" : mod.Gameplay ? "gameplay" : "cosmetic";
        var kindX = layout.Right - line.Measure("gameplay");
        line.Draw(canvas, kind, kindX, top + (rowHeight - line.LineHeight) / 2, InkSoft);
        var arrows = kindX - v.Len(52);
        if (ticked && !IsFixed(Item.ModLine, out _))
        {
            var arrow = v.Len(18);
            var up = new Rect(arrows, top + (rowHeight - arrow) / 2, arrow, arrow);
            var down = up with { X = up.X + arrow + v.Len(6) };
            Triangle(canvas, up.Inset(v.Len(4)), pointingUp: true, _hover == Item.ModUp && _modHover == index ? Ink : InkSoft);
            Triangle(canvas, down.Inset(v.Len(4)), pointingUp: false, _hover == Item.ModDown && _modHover == index ? Ink : InkSoft);
            Hot(up, Item.ModUp, Part.Row);
            Hot(down, Item.ModDown, Part.Row);
        }
        var nameX = box.Right + v.Len(10);
        var title = mod.Title + (mod.Version.Length > 0 ? "  " + mod.Version : "");
        var shown = Fit(text, title, arrows - v.Len(8) - nameX, fromEnd: false);
        text.Draw(canvas, shown, nameX, ty, ticked && !mod.Played && !_model.ModsChecking ? InkSoft : Ink);
        Leaf(new Rect(nameX, ty, text.Measure(shown), text.LineHeight), "mod " + mod.Name);
        return top + rowHeight;
    }

    /// <summary>A "more above" or "more below" mark: a short italic line a click scrolls by.</summary>
    private int MoreMark(Canvas canvas, View v, RowLayout layout, int top, string label, Item item, TextFace line)
    {
        var height = v.Len(StatusHeight);
        var ty = top + (height - line.LineHeight) / 2;
        var width = line.Measure(label);
        var area = new Rect(layout.Label + v.Len(26), Math.Max(top, ty), width, Math.Min(height, line.LineHeight));
        RowLight(canvas, area, item);
        line.Draw(canvas, label, area.X, ty, InkSoft);
        Hot(area, item, Part.Row);
        Leaf(area, "more " + label);
        return top + height;
    }

    /// <summary>A small solid triangle (a mod's move arrows), pointing up or down, in the area.</summary>
    private static void Triangle(Canvas canvas, Rect area, bool pointingUp, uint ink)
    {
        for (var row = 0; row < area.Height; row++)
        {
            // the width grows from the point to the base
            var fromPoint = pointingUp ? row : area.Height - 1 - row;
            var half = (fromPoint + 1) * area.Width / (2 * area.Height);
            canvas.Fill(new Rect(area.X + area.Width / 2 - half, area.Y + row, Math.Max(1, 2 * half), 1), ink);
        }
    }
}
