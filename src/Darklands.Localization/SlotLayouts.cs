using System.Text.Json;
using System.Text.Json.Serialization;

namespace Darklands.Localization;

/// <summary>
/// One slot of a screen. Of kind <see cref="SlotKinds.Text"/> (the default, the 1.1 slots): where and how a screen text (its key) is
/// drawn instead of the original's: at (<see cref="X"/>, <see cref="Y"/>) in game pixels (null: where the original draws it),
/// <see cref="Width"/> pixels wide (null: the room it had), on up to <see cref="Lines"/> lines, in font slot <see cref="Font"/> (0: its
/// own). Of kind <see cref="SlotKinds.Area"/>: a hit rectangle a view draws and tests (a row, a button), at (X, Y), Width by
/// <see cref="Height"/>. Of kind <see cref="SlotKinds.List"/>: a list of <see cref="Rows"/> rows of <see cref="RowHeight"/> pixels,
/// at (X, Y), Width wide, scrolled by the view. An area or a list is declared by a view (the 1.2 view registry: its drawing and its hit
/// tests read the same entry, so moving one moves the other). A column (an area) or a list may have <see cref="Cells"/>: where each of
/// its texts starts, in pixels from its left edge (plan 16a: a language pack moves a whole column and tightens its gaps).
/// </summary>
public sealed record SlotLayout(
    [property: JsonPropertyName("x")] int? X = null,
    [property: JsonPropertyName("y")] int? Y = null,
    [property: JsonPropertyName("width")] int? Width = null,
    [property: JsonPropertyName("lines")] int Lines = 1,
    [property: JsonPropertyName("font")] int Font = 0,
    [property: JsonPropertyName("kind")] string? Kind = null,
    [property: JsonPropertyName("height")] int? Height = null,
    [property: JsonPropertyName("rows")] int? Rows = null,
    [property: JsonPropertyName("rowHeight")] int? RowHeight = null,
    [property: JsonPropertyName("cells")] Dictionary<string, int>? Cells = null)
{
    /// <summary>The slot's kind: <see cref="SlotKinds.Text"/> when none is given.</summary>
    [JsonIgnore]
    public string KindOrText => Kind ?? SlotKinds.Text;

    /// <summary>Whether this is a screen text's layout (the 1.1 kind).</summary>
    [JsonIgnore]
    public bool IsText => KindOrText == SlotKinds.Text;

    /// <summary>Whether the layout changes nothing (a text where the original draws it; an area or a list is a declaration, never original).</summary>
    [JsonIgnore]
    public bool IsOriginal => IsText && X is null && Y is null && Width is null && Lines <= 1 && Font == 0 && Height is null && Rows is null && RowHeight is null && Cells is null;

    /// <summary>An area's or a list's rectangle in game pixels (a list: its rows' height together); null for a text or a slot missing a field.</summary>
    [JsonIgnore]
    public (int X, int Y, int Width, int Height)? Rectangle => KindOrText switch
    {
        SlotKinds.Area when X is { } x && Y is { } y && Width is { } w && Height is { } h => (x, y, w, h),
        SlotKinds.List when X is { } x && Y is { } y && Width is { } w && Rows is { } n && RowHeight is { } r => (x, y, w, n * r),
        _ => null,
    };

    /// <summary>The list row at game pixel (<paramref name="px"/>, <paramref name="py"/>), 0 the first (−1: off the list, or not a list).</summary>
    public int RowAt(int px, int py) =>
        KindOrText == SlotKinds.List && Rectangle is var (x, y, w, h) && RowHeight is > 0 and var r && px >= x && px < x + w && py >= y && py < y + h ? (py - y) / r : -1;

    /// <summary>Whether game pixel (<paramref name="px"/>, <paramref name="py"/>) is inside an area's or a list's rectangle.</summary>
    public bool Contains(int px, int py) => Rectangle is var (x, y, w, h) && px >= x && px < x + w && py >= y && py < y + h;
}

/// <summary>The kinds of slot (<see cref="SlotLayout.Kind"/>).</summary>
public static class SlotKinds
{
    /// <summary>A screen text, by its key (1.1).</summary>
    public const string Text = "text";

    /// <summary>A hit rectangle: a row, a button (1.2).</summary>
    public const string Area = "area";

    /// <summary>Rows of equal height, scrolled (1.2).</summary>
    public const string List = "list";
}

/// <summary>The limits a pack's layouts are checked against: the language packs' (strict), and the interface mods' (looser).</summary>
/// <param name="Name">How the check names it.</param>
/// <param name="MaxMove">How far a slot may move from the original's place, in game pixels each way (null: anywhere on the screen).</param>
/// <param name="MaxLines">The most lines a text may wrap onto.</param>
/// <param name="WithinRoom">Whether a slot must stay within the room its text had (the free space the original leaves it).</param>
/// <param name="Areas">Whether it may declare areas and lists (<see cref="SlotKinds"/>), or only lay out texts.</param>
/// <param name="MaxColumnMove">How far a slot a screen opens to language packs (<see cref="OpenSlot"/>) may move, and its cells shift, each way.</param>
public sealed record LayoutProfile(string Name, int? MaxMove, int MaxLines, bool WithinRoom, bool Areas = false, int MaxColumnMove = 24)
{
    /// <summary>
    /// A translation pack's: texts at most 16 px from the original's place, 1–3 lines, within the room the text had; and the slots a
    /// screen opens to language packs (<see cref="OpenSlot"/>): a column moved at most 24 px each way within its room, its cells, a
    /// list's rows (plan 16a).
    /// </summary>
    public static readonly LayoutProfile LanguagePack = new("language pack", 16, 3, true);

    /// <summary>An interface mod's (1.3, against the 1.2 view registry): texts anywhere on the screen, areas and lists.</summary>
    public static readonly LayoutProfile InterfaceMod = new("interface mod", null, 3, false, Areas: true);
}

/// <summary>
/// A slot a classic screen opens to language packs (plan 16a, CJK pixel fonts): its kind, where the original has it, the room it may
/// move in (the free space of the screen's picture around it) and its cells: the original offset of each of its texts from its left
/// edge (none of fixed place: a list's line is one text, and a pack that splits it at tabs places the pieces).
/// </summary>
/// <param name="Kind"><see cref="SlotKinds.Area"/> (a column) or <see cref="SlotKinds.List"/>.</param>
/// <param name="Original">The slot as the original lays it out.</param>
/// <param name="Room">The rectangle it must stay within, moved.</param>
/// <param name="Cells">The original cells (name: offset); null: none of fixed place.</param>
/// <param name="CellNames">The cells a pack may place, left to right.</param>
// Not in the original: the 1.2 language packs' column moves (plan 16a, GitHub issue 5).
public sealed record OpenSlot(string Kind, SlotLayout Original, (int X, int Y, int Width, int Height) Room,
    IReadOnlyDictionary<string, int>? Cells, IReadOnlyList<string> CellNames);

/// <summary>
/// The screen layouts of a pack (<c>interface/layout.json</c>, the folder the mod spec reserves for interface changes), by screen and
/// slot: <c>{"screens": {"BarterScreen": {"exe:DS:2FF2": {"y": 35, "width": 200, "lines": 2}}}}</c>. A translation pack uses it to give
/// its words room (a wider box where the screen has room, two or three lines, a narrower font of the pack, a small move); every other
/// slot, and every slot with no pack, is drawn exactly where and how the original draws it. The format holds plain places and sizes:
/// the limits are the check's (<see cref="LayoutProfile"/>).
/// </summary>
// Not in the original: the 1.1 translation packs (docs/LOCALISATION.md, screen layouts per language).
public static class SlotLayouts
{
    /// <summary>The file in a pack's folder.</summary>
    public const string FileName = "interface/layout.json";

    /// <summary>How a problem that is a warning starts: the layout may cover another text of the screen (if both are drawn at once).</summary>
    public const string MayCover = "it may cover";

    /// <summary>The screen's size in game pixels.</summary>
    public const int ScreenWidth = 320, ScreenHeight = 200;

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    private sealed record File([property: JsonPropertyName("screens")] Dictionary<string, Dictionary<string, SlotLayout>>? Screens);

    private static string PathIn(string folder) => Path.Combine(folder, "interface", "layout.json");

    /// <summary>The layouts of the pack in <paramref name="folder"/> by screen, then slot (empty: none, or a file that cannot be read, said in <paramref name="problem"/>).</summary>
    public static Dictionary<string, Dictionary<string, SlotLayout>> Load(string folder, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(folder);
        problem = null;
        var path = PathIn(folder);
        var none = new Dictionary<string, Dictionary<string, SlotLayout>>(StringComparer.Ordinal);
        if (!System.IO.File.Exists(path))
        {
            return none;
        }
        try
        {
            var file = JsonSerializer.Deserialize<File>(System.IO.File.ReadAllText(path));
            foreach (var (screen, slots) in file?.Screens ?? [])
            {
                none[screen] = new Dictionary<string, SlotLayout>(slots, StringComparer.Ordinal);
            }
            return none;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            problem = $"{FileName}: {e.Message}; the original layout is used";
            return new Dictionary<string, Dictionary<string, SlotLayout>>(StringComparer.Ordinal);
        }
    }

    /// <summary>Writes <paramref name="layouts"/> (the original ones left out; none: the file removed).</summary>
    public static void Save(string folder, IReadOnlyDictionary<string, Dictionary<string, SlotLayout>> layouts)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(layouts);
        var path = PathIn(folder);
        var kept = new SortedDictionary<string, Dictionary<string, SlotLayout>>(StringComparer.Ordinal);
        foreach (var (screen, slots) in layouts)
        {
            var changed = slots.Where(s => !s.Value.IsOriginal).OrderBy(s => s.Key, StringComparer.Ordinal).ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
            if (changed.Count > 0)
            {
                kept[screen] = changed;
            }
        }
        if (kept.Count == 0)
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, JsonSerializer.Serialize(new File(new Dictionary<string, Dictionary<string, SlotLayout>>(kept, StringComparer.Ordinal)), Options));
    }

    /// <summary>
    /// What is wrong with <paramref name="layouts"/> under <paramref name="profile"/>: a move past its limit (or a text whose place no
    /// session recorded, moved), lines past its limit, a font slot not 1–3, a width past the room the text has (its box in
    /// <paramref name="boxes"/>), off the screen, or over another text of the same screen (where the boxes have their places). Each:
    /// the screen, the slot and the reason.
    /// </summary>
    /// <param name="layouts">The pack's or mod's layouts: by screen, by slot name (a text's key, or an area's or list's name).</param>
    /// <param name="boxes">Where the original draws each text and how much room it has, by key (the recorded text boxes).</param>
    /// <param name="profile">Whose layouts they are: a language pack's (texts, and the slots a screen opens to it) or an interface mod's (whole areas).</param>
    /// <param name="lineHeight">The height of one line of text, for the room a text of several lines takes.</param>
    /// <param name="open">
    /// The slots each screen opens to language packs (plan 16a), by screen then name; null: none. A language pack's entry for one
    /// of them is checked by its own rules (a move within 24 pixels and its room, its cells, a list's rows).
    /// </param>
    /// <param name="rowFloor">
    /// The pack font's layout line (slot 1, the screens' text): a list's rows may be no lower than it, so that its glyphs do not
    /// overlap. 1 when the pack gives none.
    /// </param>
    public static IReadOnlyList<(string Screen, string Slot, string Problem)> Validate(IReadOnlyDictionary<string, Dictionary<string, SlotLayout>> layouts,
        IReadOnlyDictionary<string, TextBox> boxes, LayoutProfile profile, int lineHeight = 9,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, OpenSlot>>? open = null, int rowFloor = 1)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(boxes);
        ArgumentNullException.ThrowIfNull(profile);
        var problems = new List<(string, string, string)>();
        foreach (var (screen, slots) in layouts.OrderBy(l => l.Key, StringComparer.Ordinal))
        {
            foreach (var (slot, layout) in slots.OrderBy(l => l.Key, StringComparer.Ordinal))
            {
                void Add(string what) => problems.Add((screen, slot, what));
                if (!layout.IsText && !profile.Areas && open?.GetValueOrDefault(screen)?.GetValueOrDefault(slot) is { } opened)
                {
                    // a slot the screen opens to language packs (plan 16a)
                    foreach (var problem in OpenSlotProblems(layout, opened, profile, rowFloor))
                    {
                        Add(problem);
                    }
                    continue;
                }
                if (layout.Cells is not null)
                {
                    Add("cells are a column's or a list's that the screen opens to packs");
                }
                if (!layout.IsText)
                {
                    foreach (var problem in AreaProblems(layout, profile))
                    {
                        Add(problem);
                    }
                    if (boxes.ContainsKey(slot))
                    {
                        // the slots of a screen share one set of names: an area under a text's key would be taken for the text's layout
                        Add($"an {layout.KindOrText} is named like a text of the screen ({slot}): give it a name of its own");
                    }
                    continue;
                }
                if (layout.Height is not null || layout.Rows is not null || layout.RowHeight is not null)
                {
                    Add("height, rows and rowHeight are an area's or a list's: a text has lines");
                }
                if (layout.Lines < 1 || layout.Lines > profile.MaxLines)
                {
                    Add($"{layout.Lines} lines: 1 to {profile.MaxLines} in a {profile.Name}");
                }
                if (layout.Font is < 0 or > 3)
                {
                    Add($"font slot {layout.Font}: 1, 2 or 3 (0: the text's own)");
                }
                if (layout.Width is < 1)
                {
                    Add($"width {layout.Width}: at least 1 pixel");
                }
                boxes.TryGetValue(slot, out var box);
                if ((layout.X is not null || layout.Y is not null) && box is not { X: not null, Y: not null })
                {
                    Add("no session recorded where the original draws this text: it cannot be moved yet");
                    continue;
                }
                if (box is null)
                {
                    continue;
                }
                var (dx, dy) = ((layout.X ?? box.X ?? 0) - (box.X ?? 0), (layout.Y ?? box.Y ?? 0) - (box.Y ?? 0));
                if (profile.MaxMove is { } most && (Math.Abs(dx) > most || Math.Abs(dy) > most))
                {
                    Add($"moved by ({dx}, {dy}): at most {most} pixels each way in a {profile.Name}");
                }
                if (profile.WithinRoom && layout.Width is { } width && box.Room > 0 && width > box.Room - dx)
                {
                    Add($"{width} px wide: the text has {box.Room - dx} px of room {(box.Windowed ? "to its window's edge" : "to the screen's edge")}");
                }
                if (box.X is null || box.Y is null)
                {
                    continue;
                }
                var area = Area(box, layout, lineHeight);
                if (area.X < 0 || area.Y < 0 || area.X + area.Width > ScreenWidth || area.Y + area.Height > ScreenHeight)
                {
                    Add("it runs off the screen");
                }
                foreach (var other in boxes.Values)
                {
                    if (other.Key != slot && other.X is not null && other.Y is not null && other.Screens.Contains(screen, StringComparer.Ordinal)
                        && !Overlap(Area(box, null, lineHeight), Area(other, null, lineHeight))
                        && Overlap(area, Area(other, slots.GetValueOrDefault(other.Key), lineHeight)))
                    {
                        // a text of the same screen, not always drawn with it (another page, a menu's): a warning, not an error
                        Add($"{MayCover} {other.Key} if drawn at the same time");
                    }
                }
            }
        }
        return problems;
    }

    // an area's or a list's own checks: a kind the profile allows, its fields, on the screen
    private static IEnumerable<string> AreaProblems(SlotLayout layout, LayoutProfile profile)
    {
        var kind = layout.KindOrText;
        if (kind is not (SlotKinds.Area or SlotKinds.List))
        {
            yield return $"kind \"{kind}\": {SlotKinds.Text}, {SlotKinds.Area} or {SlotKinds.List}";
            yield break;
        }
        if (!profile.Areas)
        {
            yield return $"an {kind} is for interface views, not a {profile.Name} (it lays out texts, and only the columns and lists a screen opens to packs)";
            yield break;
        }
        if (layout.X is null || layout.Y is null || layout.Width is null)
        {
            yield return $"an {kind} needs x, y and width";
        }
        if (layout.Width is < 1)
        {
            yield return $"width {layout.Width}: at least 1 pixel";
        }
        if (kind == SlotKinds.Area && layout.Height is not >= 1)
        {
            yield return "an area needs a height of at least 1 pixel";
        }
        if (kind == SlotKinds.List && (layout.Rows is not >= 1 || layout.RowHeight is not >= 1))
        {
            yield return "a list needs rows and a rowHeight of at least 1";
        }
        if (layout.Lines != 1 || layout.Font != 0)
        {
            yield return "lines and font are a text's";
        }
        if (layout.Rectangle is var (x, y, w, h) && (x < 0 || y < 0 || x + w > ScreenWidth || y + h > ScreenHeight))
        {
            yield return "it runs off the screen";
        }
    }

    /// <summary>
    /// What is wrong with a language pack's entry for a slot the screen opens to it (plan 16a): another kind than the slot's, a text's
    /// fields, a new size, a move past the limit or out of its room, a list's rows that do not fit, cells out of place or order.
    /// </summary>
    private static IEnumerable<string> OpenSlotProblems(SlotLayout layout, OpenSlot open, LayoutProfile profile, int rowFloor)
    {
        if (layout.KindOrText != open.Kind)
        {
            var article = open.Kind == SlotKinds.List ? "a" : "an";
            return [$"kind \"{layout.KindOrText}\": this slot is {article} {open.Kind}"];
        }
        var problems = new List<string>();
        problems.AddRange(FieldProblems(layout, open, profile));
        problems.AddRange(MoveProblems(layout, open, profile));
        if (open.Kind == SlotKinds.List)
        {
            problems.AddRange(RowProblems(layout, open.Original, rowFloor));
        }
        problems.AddRange(RoomProblems(layout, open));
        problems.AddRange(CellProblems(layout, open, profile));
        return problems;
    }

    // a column or list keeps its size: a pack moves it and places its cells and rows; lines and fonts are a text's
    private static IEnumerable<string> FieldProblems(SlotLayout layout, OpenSlot open, LayoutProfile profile)
    {
        if (layout.Lines != 1 || layout.Font != 0)
        {
            yield return "lines and font are a text's";
        }
        var original = open.Original;
        var newWidth = layout.Width is { } width && width != original.Width;
        var newHeight = layout.Height is { } height && height != original.Height;
        if (newWidth || newHeight)
        {
            yield return $"width and height stay the screen's in a {profile.Name}: move the {open.Kind} or its cells";
        }
    }

    // a move of at most the profile's limit each way from the original's place
    private static IEnumerable<string> MoveProblems(SlotLayout layout, OpenSlot open, LayoutProfile profile)
    {
        var original = open.Original;
        var dx = (layout.X ?? original.X ?? 0) - (original.X ?? 0);
        var dy = (layout.Y ?? original.Y ?? 0) - (original.Y ?? 0);
        var most = profile.MaxColumnMove;
        if (Math.Abs(dx) > most || Math.Abs(dy) > most)
        {
            yield return $"moved by ({dx}, {dy}): at most {most} pixels each way in a {profile.Name}";
        }
        // a list's lines start where the screen draws them, its highlights and hit tests with them: only its cells move its texts across
        if (open.Kind == SlotKinds.List && dx != 0)
        {
            yield return $"x {layout.X}: a list keeps its x ({original.X}); its cells place its texts";
        }
    }

    // a list's rows: no more than its own, no lower than the font's line nor more than twice the original's, all within its height
    private static IEnumerable<string> RowProblems(SlotLayout layout, SlotLayout original, int rowFloor)
    {
        var originalRows = original.Rows ?? 0;
        var originalRowHeight = original.RowHeight ?? 0;
        var listHeight = originalRows * originalRowHeight;
        if (layout.Rows is { } asked && (asked < 1 || asked > originalRows))
        {
            yield return $"{asked} rows: 1 to {originalRows} (the list's own)";
        }
        var least = Math.Max(1, rowFloor);
        var tallest = 2 * originalRowHeight;
        if (layout.RowHeight is { } height && (height < least || height > tallest))
        {
            yield return $"rowHeight {height}: {least} to {tallest} (no lower than the font's line, at most twice the original's)";
        }
        var rows = layout.Rows ?? originalRows;
        var rowHeight = layout.RowHeight ?? originalRowHeight;
        if (rows * rowHeight > listHeight)
        {
            yield return $"{rows} rows of {rowHeight} px are {rows * rowHeight} px: the list has {listHeight} px (give fewer rows)";
        }
    }

    // the slot where the entry puts it, inside the room the screen gives it
    private static IEnumerable<string> RoomProblems(SlotLayout layout, OpenSlot open)
    {
        var original = open.Original;
        var x = layout.X ?? original.X ?? 0;
        var y = layout.Y ?? original.Y ?? 0;
        var width = original.Width ?? 0;
        var height = open.Kind == SlotKinds.List
            ? (layout.Rows ?? original.Rows ?? 0) * (layout.RowHeight ?? original.RowHeight ?? 0)
            : original.Height ?? 0;
        var room = open.Room;
        var inside = x >= room.X && y >= room.Y && x + width <= room.X + room.Width && y + height <= room.Y + room.Height;
        if (!inside)
        {
            yield return $"at ({x}, {y}), {width} x {height}, it leaves its room ({room.X}, {room.Y}, {room.Width} x {room.Height})";
        }
    }

    // each cell one the slot has, inside it, within the limit of the original's offset, and the cells in their order, left to right
    private static IEnumerable<string> CellProblems(SlotLayout layout, OpenSlot open, LayoutProfile profile)
    {
        if (layout.Cells is not { } cells)
        {
            yield break;
        }
        var width = open.Original.Width ?? 0;
        var most = profile.MaxColumnMove;
        var inOrder = cells.OrderBy(c => IndexOf(open.CellNames, c.Key)).ThenBy(c => c.Key, StringComparer.Ordinal);
        var previous = -1;
        foreach (var (name, offset) in inOrder)
        {
            if (IndexOf(open.CellNames, name) < 0)
            {
                yield return $"cell \"{name}\": this {open.Kind}'s cells are {string.Join(", ", open.CellNames)}";
                continue;
            }
            if (offset < 0 || offset >= width)
            {
                yield return $"cell \"{name}\" at {offset}: 0 to {width - 1}, inside the {open.Kind}";
            }
            if (open.Cells is { } originals && originals.TryGetValue(name, out var original) && Math.Abs(offset - original) > most)
            {
                yield return $"cell \"{name}\" moved by {offset - original}: at most {most} pixels each way in a {profile.Name}";
            }
            if (offset <= previous)
            {
                yield return $"cell \"{name}\" at {offset}: the cells keep their order, left to right";
            }
            previous = Math.Max(previous, offset);
        }
    }

    // where a name is in a list of names (-1: not there)
    private static int IndexOf(IReadOnlyList<string> names, string name)
    {
        for (var i = 0; i < names.Count; i++)
        {
            if (names[i] == name)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>Where a text is drawn with <paramref name="layout"/>: at its place (else its box's), as wide as given (else as the English), its lines tall.</summary>
    public static (int X, int Y, int Width, int Height) Area(TextBox box, SlotLayout? layout, int lineHeight = 9)
    {
        ArgumentNullException.ThrowIfNull(box);
        layout ??= new SlotLayout();
        return (layout.X ?? box.X ?? 0, layout.Y ?? box.Y ?? 0, layout.Width ?? box.English, Math.Max(1, layout.Lines) * lineHeight - 1);
    }

    private static bool Overlap((int X, int Y, int Width, int Height) a, (int X, int Y, int Width, int Height) b) =>
        a.X < b.X + b.Width && b.X < a.X + a.Width && a.Y < b.Y + b.Height && b.Y < a.Y + a.Height;
}
