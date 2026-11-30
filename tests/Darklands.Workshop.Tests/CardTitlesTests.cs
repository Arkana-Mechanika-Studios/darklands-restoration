using Darklands.Presentation;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// 1.2 (the translator's path): every card file of the game has a readable title in the Workshop's list ("Barber surgeons
/// guild", never "$BARBE00"), so a card file added later cannot slip through without one; and no two card files share a title.
/// </summary>
public sealed class CardTitlesTests
{
    [Fact]
    public void EveryCardFileOfTheGameHasATitleOfItsOwn()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // the card files the template has texts of ("msg:$BARBE00#0" → "$BARBE00")
        var cardFiles = TranslatorTemplate.Build(files, [])
            .Where(m => m.Key.StartsWith("msg:", StringComparison.Ordinal))
            .Select(m => m.Key[4..m.Key.IndexOf('#', StringComparison.Ordinal)])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        Assert.True(cardFiles.Count > 400, $"{cardFiles.Count} card files");
        var untitled = cardFiles.Where(f => TextTitles.Card(f) == f).Order(StringComparer.Ordinal).ToList();
        Assert.True(untitled.Count == 0, "card files with no title in Resources/card-titles.json: " + string.Join(", ", untitled));
        var shared = cardFiles.GroupBy(TextTitles.Card, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .Select(g => $"{g.Key}: {string.Join(", ", g)}").ToList();
        Assert.True(shared.Count == 0, "titles shared by several card files: " + string.Join("; ", shared));
    }
}
