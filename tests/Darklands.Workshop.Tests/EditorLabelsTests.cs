namespace Darklands.Workshop.Tests;

/// <summary>
/// 1.2 (the translator's path): the editor's labels say what a translator needs: a name's kind beside it in the list (an item's
/// name and short name are both "Falchion"), and the original's field size as letters, not as bytes a Unicode pack has no use for.
/// </summary>
public sealed class EditorLabelsTests
{
    [Theory]
    [InlineData("lst:item/12.name", "name")]
    [InlineData("lst:item/12.short", "short name")]
    [InlineData("lst:saint/3.short", "short name")]
    [InlineData("cty:4.full", "full name")]
    [InlineData("cty:4.short", "short name")]
    [InlineData("cty:4.church", "")]
    [InlineData("exe:DS:2DE7", "")]
    public void ANamesKindIsSaidBesideIt(string key, string kind) => Assert.Equal(kind, TextEditorView.NameKind(key));

    [Fact]
    public void AListItemsAccessibleNameIsItsWords()
    {
        Assert.Equal("CARDS, 12 of 300", new TextEditorView.SideItem(TextEditorView.SideKind.Section, "CARDS", "12 of 300", null, "", 0, 0, false).ToString());
        Assert.Equal("City church by day, 3 of 10 translated, open", new TextEditorView.SideItem(TextEditorView.SideKind.Group, "City church by day", "", null, "c", 3, 10, true).ToString());
        Assert.Equal("Falchion, short name", new TextEditorView.SideItem(TextEditorView.SideKind.Text, "Falchion", "short name", null, "items", 0, 0, false).ToString());
    }

    [Fact]
    public void TheOriginalsBytesAreSaidAsLettersAndTheWidthDecides()
    {
        Assert.Equal("an item's name (the original's has 20 letters at most; yours is measured by its width)",
            TextEditorView.ForAPack("an item's name (20 bytes in DARKLAND.LST)"));
        Assert.Equal("a place's name (the original's has 20 letters at most; yours is measured by its width; a save keeps the original's)",
            TextEditorView.ForAPack("a place's name (20 bytes in DARKLAND.LOC; a save keeps the original's)"));
        Assert.Equal("a saint's name", TextEditorView.ForAPack("a saint's name"));
    }
}
