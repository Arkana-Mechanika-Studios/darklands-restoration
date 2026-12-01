using Darklands.Content;
using Darklands.Localization;
using Darklands.Presentation;
using Darklands.Presentation.Views;

namespace Darklands.Rendering.Tests;

/// <summary>
/// The translator's check (the pack check and, through the same boxes, the Workshop) measures the texts of the rules switch too: each line of
/// the notices a loaded game gives (one framed box a line, 250 px of room) and the whole confirmation of the settings screen (a box that
/// grows to its lines up to the page): a translation that does not fit is an overflow the translator sees before it ships.
/// </summary>
public sealed class RulesTextCheckTests
{
    private static IReadOnlyList<LanguagePackCheck.Finding> Check(string ftl)
    {
        var files = GameFolder.Files!;
        var template = TranslatorTemplate.Build(files, []);
        var folder = Path.Combine(Path.GetTempPath(), "dl-rules-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(folder, "text", "de"));
            File.WriteAllText(Path.Combine(folder, "pack.json"), """{ "language": "de" }""");
            File.WriteAllText(Path.Combine(folder, "text", "de", "ui.ftl"), ftl);
            return LanguagePackCheck.Run(LanguagePack.Load(folder, out _)!, new GameAssets(files), template, []);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string Id(string id) => KeyMangling.ToFluentId(id);

    [Fact]
    public void ANoticeLineWiderThanItsBoxIsAnOverflowAndAFittingOneIsNot()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        var wide = string.Concat(Enumerable.Repeat("Dieses Spiel läuft mit den ", 6));
        var findings = Check($"{Id("id:rw.save.rules-switch.1")} = {wide}\n{Id("id:rw.save.rules-switch.3")} = Dann Regeln für dieses Spiel.\n");
        var overflow = Assert.Single(findings, f => f.Id == Id("id:rw.save.rules-switch.1") && f.Severity == LanguagePackCheck.Severity.Overflow);
        Assert.Equal(LanguagePackCheck.Severity.Overflow, overflow.Severity);
        Assert.Contains("runs off the screen", overflow.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(findings, f => f.Id == Id("id:rw.save.rules-switch.3"));
    }

    [Fact]
    public void AConfirmationThatFillsNoMoreThanItsBoxIsQuietAndOneTooLongForThePageIsAnOverflow()
    {
        if (GameFolder.Files is null)
        {
            return;
        }
        // the English-sized texts fit
        Assert.DoesNotContain(Check($"{Id("id:rw.settings.rules-game.copy")} = Eine Kopie dieses Spiels wird zuerst angelegt.\n"), f => f.Where.Contains("confirmation", StringComparison.Ordinal));
        // far too long for the page, whatever the font size: the text that would be cut is reported (never silently)
        var long1 = string.Concat(Enumerable.Repeat("Ein sehr langer Satz, der immer weitergeht und nicht in den Kasten passt. ", 25));
        var findings = Check($"{Id("id:rw.settings.rules-game.copy")} = {long1}\n");
        var overflow = findings.Where(f => f.Where.Contains("confirmation", StringComparison.Ordinal)).ToList();
        Assert.NotEmpty(overflow);
        Assert.All(overflow, f => Assert.Equal(LanguagePackCheck.Severity.Overflow, f.Severity));
        Assert.Contains("would be left out", overflow[0].Message, StringComparison.Ordinal);
        // a text that only needs the small font is a note
        var medium = string.Concat(Enumerable.Repeat("Ein langer Satz, der immer weitergeht und nicht in den Kasten passt. ", 4));
        var note = Check($"{Id("id:rw.settings.rules-game.copy")} = {medium}\n").Where(f => f.Where.Contains("confirmation", StringComparison.Ordinal)).ToList();
        Assert.All(note, f => Assert.NotEqual(LanguagePackCheck.Severity.Overflow, f.Severity));
    }

    [Fact]
    public void TheNoticeBoxesAreTheTemplatesToo()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var boxes = ColumnBoxes.For(new GameAssets(files)).Where(b => b.Screens.Contains("MessageBox")).ToList();
        Assert.Contains(boxes, b => b.Key == "id:rw.save.rules-switch.1" && b.Room == 250 && b.Font == 3 && !b.Windowed);
        Assert.All(boxes, b => Assert.True(b.English <= b.Room, $"{b.Key}: {b.English} px of {b.Room}"));
    }
}
