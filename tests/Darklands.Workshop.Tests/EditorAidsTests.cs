using Darklands.Localization;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>The editor's aids (W-0 + E-text set 4): the glossary, the pack's variables, the chips left out or unknown.</summary>
public sealed class EditorAidsTests
{
    [Fact]
    public void TheGlossaryFindsItsTermsAndATranslationThatMissesOne()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dl-glossary-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            var glossary = Glossary.Load(folder);
            glossary.Set(new GlossaryTerm("florin", "Gulden", "the gold coin"));
            glossary.Set(new GlossaryTerm("St. Gall", "St. Gallus", ""));
            glossary.Save(folder);
            var again = Glossary.Load(folder);
            Assert.Equal(2, again.Terms.Count);
            Assert.Equal(["florin"], again.In("Pay 3 florins? No: one florin.").Select(t => t.Term).Where(t => t == "florin").Distinct());
            Assert.Empty(again.In("florinus"));
            Assert.Equal(["St. Gall"], again.Missed("Pray to St. Gall", "Betet zum Heiligen Gallus").Select(t => t.Term));
            Assert.Empty(again.Missed("Pray to St. Gall", "Betet zu St. Gallus"));
            again.Remove("florin");
            Assert.Single(again.Terms);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void ThePacksVariablesAreSetSavedAndReadByTheGame()
    {
        if (GameFolder.Files is null || Darklands.Platform.LocalPaths.Get("game", "DARKLANDS_DIR") is not { } game)
        {
            return;
        }
        var folder = Path.Combine(Path.GetTempPath(), "dl-vars-" + Guid.NewGuid().ToString("N"));
        try
        {
            var project = TextProject.Create(folder, "de", "Test", null, game);
            project.SetVariable("him1", "ihr", "ihm");
            project.SetVariable("Him1", "Ihr", "Ihm");
            Assert.Throws<ArgumentException>(() => project.SetVariable("him-1", "a", "b"));
            project.Save();
            var pack = LanguagePack.Load(folder, out _)!;
            Assert.Empty(pack.Problems);
            Assert.Equal("ihr", pack.Variable("him1", female: true));
            Assert.Equal("Ihm", pack.Variable("Him1", female: false));
            Assert.True(File.Exists(Path.Combine(project.TextFolder, TextProject.VariablesFile)));
            var again = TextProject.Open(folder, game);
            Assert.Equal([("Him1", "Ihr", "Ihm"), ("him1", "ihr", "ihm")], again.Variables.OrderBy(v => v.Name, StringComparer.Ordinal));
            again.RemoveVariable("Him1");
            again.Save();
            Assert.Null(LanguagePack.Load(folder, out _)!.Variable("Him1", female: false));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void TheChipsLeftOutOrUnknownAreNamed()
    {
        var (missing, unknown) = TextTokens.Compare("Give $ChosenOneName<br><opt>{ $arg0 }", "Gebt $him1<opt>{ $arg0 }", new HashSet<string> { "him1" });
        Assert.Equal(["$ChosenOneName", "<br>"], missing);
        Assert.Empty(unknown);
        var (_, strange) = TextTokens.Compare("Give $ChosenOneName", "Gebt $Nobody", null);
        Assert.Equal(["$Nobody"], strange);
    }

    [Fact]
    public void AChoiceIsComparedByItsSelectorNotItsForms()
    {
        // 1.2: a plural with the translator's own forms (and another number of them) keeps the English's choice
        var english = FluentChoice.Write("count", [new("one", "florin", false), new("other", "florins", true)]);
        var translated = FluentChoice.Write("count", [new("other", "弗洛林", true)]);
        var (missing, unknown) = TextTokens.Compare(english, translated);
        Assert.Empty(missing);
        Assert.Empty(unknown);
        // a choice by another selector is not the English's
        var (lost, other) = TextTokens.Compare(english, FluentChoice.Write("sex", [new("female", "a", false), new("male", "b", true)]));
        Assert.Equal(["{ $count -> … }"], lost);
        Assert.Equal(["{ $sex -> … }"], other);
    }

    [Fact]
    public void TheChecksEnglishOfAManyLineTemplateValueIsItsWordsNotItsKey()
    {
        // 1.2: an untranslated text is measured in the template's English (LanguagePackCheck.EnglishOf); a value of several lines
        //   (a plural, a text with line breaks) is formatted as Fluent formats it, never given back as its key
        var plural = new Darklands.Presentation.TranslatorTemplate.Message("ui.ftl", "id-rw-money-florins", "id:rw.money.florins",
            "\n    { $count ->\n        [one] { $amount } florin\n       *[other] { $amount } florins\n    }", []);
        var args = new Dictionary<string, object?>(StringComparer.Ordinal) { ["count"] = 1, ["amount"] = "1" };
        Assert.Equal("1 florin", Darklands.Presentation.LanguagePackCheck.EnglishOf(plural, args));
        args["count"] = 99;
        args["amount"] = "99";
        Assert.Equal("99 florins", Darklands.Presentation.LanguagePackCheck.EnglishOf(plural, args));
        var lines = new Darklands.Presentation.TranslatorTemplate.Message("exe.ftl", "exe-ds-0001", "exe:DS:0001", "\n    Age\n    in years", []);
        var text = Darklands.Presentation.LanguagePackCheck.EnglishOf(lines, new Dictionary<string, object?>());
        Assert.Equal("Age\nin years", text);
        Assert.NotEqual("exe:DS:0001", text);
    }

    [Fact]
    public void ATextWordForWordTheEnglishIsMarkedButOneWithNoWordsOfItsOwnIsNot()
    {
        Assert.True(TextEntry.IsSameAsEnglish("The merchant offers", "The  merchant\n offers "));
        Assert.False(TextEntry.IsSameAsEnglish("The merchant offers", "商人出价"));
        Assert.False(TextEntry.IsSameAsEnglish("The merchant offers", null));
        // a number, a placeable, punctuation: the same in every language
        Assert.False(TextEntry.IsSameAsEnglish("{ $arg0 }", "{ $arg0 }"));
        Assert.False(TextEntry.IsSameAsEnglish("<c12>(</c>{ $arg0 })", "<c12>(</c>{ $arg0 })"));
    }
}
