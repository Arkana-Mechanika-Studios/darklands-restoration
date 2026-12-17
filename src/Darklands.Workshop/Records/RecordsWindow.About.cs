using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's "About this mod", opened by the toolbar's About (rough spot 3 of the 1.3 dry run: a new mod's mod.json was half placeholders, and no page
/// edited them): the mod's name, version, description, authors and licence in a small form, in place of a record. Saving it writes
/// those five values into mod.json at once (ModManifestAbout), keeping the file's other keys, its comments and its layout; the
/// record changes keep their own Save.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsWindow
{
    private readonly Button _aboutButton = WorkshopTheme.Outline(new TextBlock { Text = "About" });

    /// <summary>Whether the page shows the About form rather than a record (the tests).</summary>
    internal bool AboutShown { get; private set; }

    /// <summary>
    /// Writes the mod's name, version, description, authors (separated by commas) and licence into its mod.json, and says so in the
    /// strip. Returns why it was refused (no name, a version that is not three numbers), or null (the tests and the form's Save).
    /// </summary>
    internal string? SetAbout(string name, string version, string description, string authors, string licence)
    {
        if (Project is not { } project)
        {
            return "no mod is open";
        }
        string? refused;
        try
        {
            refused = ModManifestAbout.Write(project.Folder, new ModManifestAbout.About(name, version, description, ModManifestAbout.SplitAuthors(authors), licence));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            refused = e.Message;
        }
        Say([refused is null ? ($"Saved the mod's name, version, description, authors and licence in {Path.Combine(project.Folder, Darklands.Content.ModFolders.ManifestName)}.", WorkshopTheme.Ok)
            : ("Not saved: " + refused, WorkshopTheme.Bad)]);
        ModButtons();
        return refused;
    }

    /// <summary>Shows the About form in place of a record (the tests and the toolbar's button); a record chosen in the list shows it again.</summary>
    internal void ShowAbout()
    {
        if (Project is not { } project)
        {
            return;
        }
        AboutShown = true;
        var about = ModManifestAbout.Read(project.Folder);
        TextBox Box(string text, string watermark) => new() { Text = text, Watermark = watermark, Padding = new Thickness(6, 3), MinWidth = 420, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left };
        var name = Box(about.Name, "My first mod");
        var version = Box(about.Version, "1.0.0");
        version.MinWidth = 120;
        var description = Box(about.Description == ModManifestAbout.PlaceholderDescription ? "" : about.Description, ModManifestAbout.PlaceholderDescription);
        description.AcceptsReturn = true;
        description.TextWrapping = TextWrapping.Wrap;
        description.MinHeight = 60;
        description.Width = 520;
        var authors = Box(string.Join(", ", about.Authors), "your name, or several separated by commas");
        var licence = Box(about.Licence, "CC-BY-4.0, MIT, … or empty");
        var why = Words("", 11.5, WorkshopTheme.Bad);
        var save = WorkshopTheme.Primary(new TextBlock { Text = "Save these" });
        save.Click += (_, _) =>
            why.Text = SetAbout(name.Text ?? "", version.Text ?? "", description.Text ?? "", authors.Text ?? "", licence.Text ?? "") ?? "";

        var form = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*") };
        var line = 0;
        void Row(string label, Control box, string hint)
        {
            form.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var words = Words(label, 12.5);
            var cell = new StackPanel { Spacing = 2, Children = { box, Words(hint, 11, WorkshopTheme.Faint) } };
            Grid.SetRow(words, line);
            Grid.SetRow(cell, line);
            Grid.SetColumn(cell, 1);
            words.Margin = new Thickness(0, 6, 12, 6);
            cell.Margin = new Thickness(0, 3, 0, 8);
            form.Children.Add(words);
            form.Children.Add(cell);
            line++;
        }
        Row("Name", name, "As players see it.");
        Row("Version", version, "Three numbers, such as 1.0.0: raise it for each release you share.");
        Row("Description", description, "What the mod changes, in a sentence or two: the packed README.txt begins with it.");
        Row("Authors", authors, "Who made it, separated by commas.");
        Row("Licence", licence, "The terms others may share or change it under (a licence's name, such as CC-BY-4.0); empty: none given.");

        _detail.Content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = "About this mod", FontSize = 18, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 0, 6) },
                Words($"The mod's own words in its mod.json ({project.Id}). Its id is the folder's name and stays; Save these writes the five values at once, "
                    + "and keeps the file's other lines and comments.", 12, WorkshopTheme.Muted),
                Rule(),
                Panel("About this mod", new StackPanel { Spacing = 6, Children = { form, new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { save } }, why } }),
            },
        };
    }
}
