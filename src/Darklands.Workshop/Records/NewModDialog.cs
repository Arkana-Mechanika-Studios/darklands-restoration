using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Darklands.Content.Records;
using Darklands.Simulation.Mods;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's New mod… (rough spot 2 of the 1.3 dry run: it offered only a folder picker, and picking the mods folder itself
/// made it a mod). A small form: the mod's name as players see it; its id, proposed from the name (my-first-mod) and checked as the mod
/// spec asks (3 to 40 lowercase letters, digits or '-'), which is also its folder's name; and the folder the mod's folder is made in,
/// the game's mods folder by default. The mod goes into <c>&lt;that folder&gt;/&lt;id&gt;</c>, which the Workshop makes; a folder that is
/// a mod already, holds mods, or holds anything else is refused with the reason, before anything is written.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed class NewModDialog : Window
{
    private readonly TextBox _name = new() { Watermark = "My first mod" };
    private readonly TextBox _id = new() { FontFamily = new FontFamily("Cascadia Mono, Consolas, monospace") };
    private readonly TextBox _parent = new();
    private readonly TextBlock _where = new() { FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _problem = new() { FontSize = 12, Foreground = WorkshopTheme.Brush(WorkshopTheme.Bad), TextWrapping = TextWrapping.Wrap };
    private readonly Button _create = WorkshopTheme.Primary(new TextBlock { Text = "Make the mod" });

    // what the dialog last wrote into the id box: a box whose text differs is the modder's own, and keeps it (Avalonia posts
    //   TextChanged to the dispatcher, so a flag set there could not tell the dialog's writes from typing; as in the New pack dialog)
    private string _idWritten = "";

    /// <summary>A dialog proposing <paramref name="modsFolder"/> (the game's mods folder) as the place of the new mod.</summary>
    public NewModDialog(string modsFolder)
    {
        Title = "New mod";
        Width = 560;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = WorkshopTheme.Brush(WorkshopTheme.Side);
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text);
        FontFamily = WorkshopTheme.UiFont;
        _parent.Text = modsFolder;
        _name.TextChanged += (_, _) => NameTyped();
        _id.TextChanged += (_, _) => Validate();
        _parent.TextChanged += (_, _) => Validate();

        var cancel = WorkshopTheme.Outline(new TextBlock { Text = "Cancel" });
        cancel.Click += (_, _) => Close(false);
        _create.Click += (_, _) =>
        {
            if (Validate())
            {
                Close(true);
            }
        };
        var browse = WorkshopTheme.Outline(new TextBlock { Text = "Browse…" });
        browse.Click += async (_, _) =>
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "The folder the new mod's folder goes in (the game's mods folder)", AllowMultiple = false });
            if (picked.Count > 0 && picked[0].TryGetLocalPath() is { } path)
            {
                _parent.Text = path;
            }
        };
        var location = new DockPanel { Children = { browse, _parent } };
        DockPanel.SetDock(browse, Dock.Right);
        browse.Margin = new Thickness(8, 0, 0, 0);
        var body = new StackPanel
        {
            Margin = new Thickness(24, 20, 24, 16),
            Children =
            {
                new TextBlock { Text = "New mod", FontSize = 15, FontWeight = FontWeight.SemiBold },
                Label("Name"),
                _name,
                Hint("The mod's name as players see it in the launcher's Mods tab. The toolbar's About changes it later."),
                Label("Id (the name of the mod's folder)"),
                _id,
                Hint("3 to 40 lowercase letters, digits or '-': proposed from the name. Cards and saved games know the mod by it: keep it once the mod is shared."),
                Label("Made in"),
                location,
                _where,
                _problem,
            },
        };
        var footer = new Border
        {
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Line),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(24, 14),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, _create } },
        };
        var root = new DockPanel();
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);
        root.Children.Add(body);
        Content = root;
        Validate();
        Opened += (_, _) => _name.Focus();
    }

    /// <summary>The mod's name as typed.</summary>
    public string ModName => (_name.Text ?? "").Trim();

    /// <summary>The mod's id: its folder's name.</summary>
    public string Id => (_id.Text ?? "").Trim();

    /// <summary>The new mod's folder: the chosen folder and the id.</summary>
    public string Folder => Place((_parent.Text ?? "").Trim(), Id);

    /// <summary>Why the mod cannot be made as the form stands, or null (shown under the form; the tests).</summary>
    public string? Problem => Refusal(ModName, Id, (_parent.Text ?? "").Trim());

    /// <summary>Types a name, as a modder does (the tests).</summary>
    internal void TypeNameForTests(string text) => _name.Text = text;

    /// <summary>Types an id of one's own, as a modder does (the tests).</summary>
    internal void TypeIdForTests(string text) => _id.Text = text;

    /// <summary>Chooses the folder the mod's folder goes in (the tests).</summary>
    internal void ChooseParentForTests(string folder) => _parent.Text = folder;

    /// <summary>
    /// The id proposed for a mod named <paramref name="name"/>: lower case, every run of other characters a single '-', no '-' at
    /// either end, 40 characters at most ("My First Mod!" → my-first-mod). It may still be too short to be an id (<see cref="Refusal"/>).
    /// </summary>
    public static string IdFrom(string name)
    {
        var plain = new string([.. name.Trim().ToLowerInvariant().Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        return plain.Length <= 40 ? plain : plain[..40].TrimEnd('-');
    }

    /// <summary>The new mod's folder: <paramref name="parent"/>/<paramref name="id"/> (empty while either is missing).</summary>
    public static string Place(string parent, string id) => parent.Length == 0 || id.Length == 0 ? "" : Path.Combine(parent, id);

    /// <summary>
    /// Why a mod named <paramref name="name"/> with id <paramref name="id"/> cannot be made in <paramref name="parent"/>, or null:
    /// a name and an id are needed; the id must be one (mod spec §3.1) and not a kind of record (reserved); the folder it goes in must
    /// be given and must not be a mod itself; and the mod's own folder must be new or empty (<see cref="RecordsProject.NewFolderProblem"/>).
    /// </summary>
    public static string? Refusal(string name, string id, string parent)
    {
        if (name.Length == 0)
        {
            return "Type the mod's name.";
        }
        if (!ModInfo.IsValidId(id))
        {
            return $"\"{id}\" cannot be an id: use 3 to 40 lowercase letters, digits or '-', as my-first-mod.";
        }
        if (RecordCatalogue.Kind(id) is not null)
        {
            return $"\"{id}\" is a kind of record, which no mod may take as its id: choose another.";
        }
        if (parent.Length == 0)
        {
            return "Choose the folder the mod goes in: the game's mods folder.";
        }
        if (File.Exists(Path.Combine(parent, Darklands.Content.ModFolders.ManifestName)))
        {
            return $"{parent} is a mod itself: choose the folder that holds the mods (the game's mods folder).";
        }
        return RecordsProject.NewFolderProblem(Path.Combine(parent, id));
    }

    // the name typed: the id follows it until the modder types an id of their own
    private void NameTyped()
    {
        if ((_id.Text ?? "") == _idWritten)
        {
            _id.Text = _idWritten = IdFrom(_name.Text ?? "");
        }
        Validate();
    }

    // the folder the mod will have, and whether it can be made
    private bool Validate()
    {
        var problem = Problem;
        _where.Text = Folder.Length > 0 ? $"The Workshop makes the folder {Folder}, with the mod's mod.json in it." : "";
        _problem.Text = problem ?? "";
        _problem.Margin = new Thickness(0, problem is null ? 0 : 10, 0, 0);
        _create.IsEnabled = problem is null;
        return problem is null;
    }

    private static TextBlock Label(string text) => new() { Text = text, FontSize = 12, FontWeight = FontWeight.Medium, Foreground = WorkshopTheme.Brush(WorkshopTheme.Muted), Margin = new Thickness(0, 14, 0, 6) };

    private static TextBlock Hint(string text) => new() { Text = text, FontSize = 11.5, Foreground = WorkshopTheme.Brush(WorkshopTheme.Faint), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
}
