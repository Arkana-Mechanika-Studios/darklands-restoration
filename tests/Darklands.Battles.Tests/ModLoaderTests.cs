using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Darklands.Content;
using Darklands.Simulation;
using Darklands.Simulation.Mods;
using Xunit;

namespace Darklands.Battles.Tests;

/// <summary>
/// The spec-1 mod loader (release 1.3 step L1; mod spec §3.1, §3.2, §6, §8, §9): mod.json's own fields, the kinds against what a
/// mod holds, the order (requires, loadAfter, conflicts, engine), two mods on one card or one record field (D4), the layer under an
/// override (D5), zipped mods, the content hash and the mod check. Tests that read the game's records return early without them.
/// </summary>
public sealed class ModLoaderTests
{
    /// <summary>A spec-1 mod.json's start (id, name, version, engine, kinds), with more keys after.</summary>
    private static string Spec1(string id, string version = "1.0.0", string kinds = "\"cards\"", string more = "") =>
        $$"""{ "spec": 1, "id": "{{id}}", "name": "{{id}}", "version": "{{version}}", "engine": ">=1.3.0 <2.0.0", "kinds": [{{kinds}}], "description": "", "authors": [], "licence": "CC0-1.0"{{(more.Length > 0 ? ", " + more : "")}} }""";

    /// <summary>A card that overrides the game's card 2 and hands on to the card under it.</summary>
    private const string Override2 = """ "cards": [ { "number": 2, "overrides": true, "name": "$NAME", "pages": [ { "text": "over", "next": "original" } ] } ]""";

    /// <summary>A new mod folder (its id is the folder's name) with that mod.json and these other files.</summary>
    private static string Folder(string id, string manifest, params (string Path, string Text)[] files)
    {
        var folder = Path.Combine(TempCopies.Create("darklands-loader-"), id);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, ModFolders.ManifestName), manifest);
        foreach (var (path, text) in files)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!);
            File.WriteAllText(Path.Combine(folder, path), text);
        }
        return folder;
    }

    private static ModSet Load(params string[] folders) => ModSet.Load(folders.Select(ModFolders.Read));

    /// <summary>A mod that overrides card 2; its card's name is "$" and the id's first seven letters (a message file's name is 8 at most).</summary>
    private static string OverrideMod(string id, string more = "")
    {
        var letters = id.Replace("-", "", StringComparison.Ordinal).ToUpperInvariant();
        return Folder(id, Spec1(id, more: Override2.Replace("$NAME", "$" + letters[..Math.Min(7, letters.Length)], StringComparison.Ordinal)
            + (more.Length > 0 ? ", " + more : "")));
    }

    [Theory]
    [InlineData("1.3.0-beta.1", "1.3.0", -1)]
    [InlineData("1.3.0-beta.2", "1.3.0-beta.10", -1)]
    [InlineData("1.3.0-alpha", "1.3.0-beta", -1)]
    [InlineData("1.3", "1.3.0", 0)]
    [InlineData("2.0.0", "1.99.99", 1)]
    [InlineData("1.3.0+build.5", "1.3.0", 0)]
    public void VersionsCompareAsSemanticVersions(string a, string b, int sign) =>
        Assert.Equal(sign, Math.Sign(SemanticVersion.Parse(a)!.CompareTo(SemanticVersion.Parse(b))));

    [Theory]
    [InlineData("*", "0.1.0", true)]
    [InlineData(">=1.3.0 <2.0.0", "1.3.0", true)]
    [InlineData(">=1.3.0 <2.0.0", "2.0.0", false)]
    [InlineData(">=1.3.0 <2.0.0", "1.3.0-rc.1", false)]
    [InlineData("1.2.0", "1.2.0", true)]
    [InlineData("=1.2.0", "1.2.1", false)]
    [InlineData(">1.0.0 <=1.5.0", "1.5.0", true)]
    public void RangesHoldWhenEveryComparisonDoes(string range, string version, bool holds) =>
        Assert.Equal(holds, VersionRange.Parse(range)!.Holds(SemanticVersion.Parse(version)));

    [Theory]
    [InlineData("1.0")]
    [InlineData(">= 1.0.0")]
    [InlineData("^1.0.0")]
    public void ARangeThatCannotBeReadIsNone(string range)
    {
        // a lone number is a version (= that version); a space after the operator splits it from its version
        if (range == "1.0")
        {
            Assert.NotNull(VersionRange.Parse(range));
            return;
        }
        Assert.Null(VersionRange.Parse(range));
    }

    /// <summary>A development build that still says 1.2.0 reads spec-1 mods: engine ranges see it as 1.3.0; a later release is itself.</summary>
    [Fact]
    public void TheProgramIsAtLeastTheFirstSpec1Release()
    {
        Assert.Equal("1.3.0", ModOrder.AtLeastSpec1(SemanticVersion.Parse("1.2.0")).ToString());
        Assert.Equal("1.3.0", ModOrder.AtLeastSpec1(SemanticVersion.Parse("1.3.0-rc.1")).ToString());
        Assert.Equal("1.4.2", ModOrder.AtLeastSpec1(SemanticVersion.Parse("1.4.2")).ToString());
        Assert.True(ModOrder.ProgramVersion >= ModOrder.FirstSpec1Release);
    }

    [Fact]
    public void ASpec1ModReadsItsOwnFields()
    {
        var folder = Folder("pilgrim-way", Spec1("pilgrim-way", "2.1.0", more: """
            "homepage": "https://example.org", "requires": { "base-mod": ">=1.0.0" }, "loadAfter": ["some-pack"], "conflicts": { "bad-mod": "*" },
            "languages": ["en", "de"], "cards": [ { "number": 366, "savesAs": 2, "name": "$PILGRW", "pages": [ { "text": "hello", "next": 12 } ] } ]
            """));
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(1, mod.Info.Spec);
        Assert.Equal("2.1.0", mod.Info.SemanticVersion!.ToString());
        Assert.Equal(["base-mod"], mod.Info.Requires.Keys);
        Assert.Equal(["some-pack"], mod.Info.LoadAfter);
        Assert.Equal(["bad-mod"], mod.Info.Conflicts.Keys);
        Assert.Equal(["en", "de"], mod.Info.Languages);
        Assert.Equal(["cards"], mod.Kinds);
        Assert.True(mod.IsGameplay);
        Assert.True(mod.Info.Declares("base-mod") && mod.Info.Declares("some-pack") && !mod.Info.Declares("bad-mod"));
    }

    [Theory]
    [InlineData("""{ "spec": 1, "id": "other-name", "name": "x", "version": "1.0.0", "engine": "*", "kinds": [] }""", "is not the folder's name")]
    [InlineData("""{ "spec": 1, "id": "Bad_Id", "name": "x", "version": "1.0.0", "engine": "*", "kinds": [] }""", "3 to 40 lowercase")]
    [InlineData("""{ "spec": 1, "name": "x", "version": "1.0.0", "engine": "*", "kinds": [] }""", "\"id\" is missing")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0", "engine": "*", "kinds": [] }""", "semantic versioning")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "kinds": [] }""", "\"engine\" is missing")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "^1", "kinds": [] }""", "is not a range of versions")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "*" }""", "\"kinds\" is missing")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "*", "kinds": ["maps"] }""", "\"maps\" is not a kind")]
    [InlineData("""{ "spec": 2, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "*", "kinds": [] }""", "written for spec 2")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "*", "kinds": [], "requires": { "a-mod": "^1" } }""", "needs a range")]
    [InlineData("""{ "spec": 1, "id": "the-mod", "name": "x", "version": "1.0.0", "engine": "*", "kinds": ["rules"] }""", "does not read the kind \"rules\"")]
    public void ASpec1ModJsonThatCannotBePlayedSaysWhy(string manifest, string why)
    {
        var mod = ModFolder.From(ModFolders.Read(Folder("the-mod", manifest)));
        Assert.Contains(mod.Problems, p => p.Contains(why, StringComparison.Ordinal));
    }

    /// <summary>An older mod.json (no spec) plays as before: the folder's name is its id, any program, its kinds from what it holds.</summary>
    [Fact]
    public void ASpec0ModPlaysAsBeforeAndIsAskedToUpgrade()
    {
        var folder = Folder("old-mod", """{ "name": "Old", "version": "beta", "cards": [ { "number": 366, "savesAs": 2, "name": "$OLDMOD", "pages": [ { "text": "hi", "next": 12 } ] } ] }""");
        var mod = ModFolder.From(ModFolders.Read(folder));
        Assert.Empty(mod.Problems);
        Assert.Equal(0, mod.Info.Spec);
        Assert.Equal("old-mod", mod.Info.Id);
        Assert.Null(mod.Info.SemanticVersion);
        Assert.Same(VersionRange.Any, mod.Info.Engine);
        Assert.Equal(["cards"], mod.Kinds);
        Assert.Contains(mod.Warnings, w => w.Contains("add \"spec\": 1", StringComparison.Ordinal));
        Assert.Single(Load(folder).Played);
    }

    /// <summary>Loader question 4: content a mod holds but does not declare leaves it out; a declared kind with nothing behind it is a warning.</summary>
    [Fact]
    public void KindsMustNameWhatTheModHolds()
    {
        var undeclared = ModFolder.From(ModFolders.Read(Folder("hidden-cards", Spec1("hidden-cards", kinds: "\"text\"",
            more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$HIDDEN", "pages": [ { "text": "x", "next": 12 } ] } ]"""),
            ("text/en/cards.ftl", "a = b\n"))));
        Assert.Contains(undeclared.Problems, p => p.Contains("its \"kinds\" do not name \"cards\"", StringComparison.Ordinal));
        var empty = ModFolder.From(ModFolders.Read(Folder("empty-sound", Spec1("empty-sound", kinds: "\"cards\", \"sound\"",
            more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$EMPTYS", "pages": [ { "text": "x", "next": 12 } ] } ]"""))));
        Assert.Empty(empty.Problems);
        Assert.Contains(empty.Warnings, w => w.Contains("names \"sound\" but the mod holds none", StringComparison.Ordinal));
        var records = ModFolder.From(ModFolders.Read(Folder("record-mod", Spec1("record-mod", kinds: "\"cards\""), ("records/items.json", "{}"))));
        Assert.Contains(records.Problems, p => p.Contains("do not name \"records\"", StringComparison.Ordinal));
    }

    [Fact]
    public void FilesTheGameDoesNotKnowAreAWarning()
    {
        var mod = ModFolder.From(ModFolders.Read(Folder("tidy-mod", Spec1("tidy-mod", kinds: "\"cards\"",
            more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$TIDYMO", "pages": [ { "text": "x", "next": 12 } ] } ], "colour": "red" """),
            ("README.md", "people"), ("notes.txt", "mine"), ("tests/one.json", "{}"))));
        Assert.Empty(mod.Problems);
        Assert.Contains(mod.Warnings, w => w.Contains("notes.txt is not a file or folder the game knows", StringComparison.Ordinal));
        Assert.Contains(mod.Warnings, w => w.Contains("\"colour\" is not a key of mod.json", StringComparison.Ordinal));
        Assert.DoesNotContain(mod.Warnings, w => w.Contains("README", StringComparison.Ordinal) || w.Contains("tests", StringComparison.Ordinal));
    }

    /// <summary>The player's order, corrected so a mod comes after what it requires or loads after (mod spec §6.1).</summary>
    [Fact]
    public void TheOrderFollowsRequiresAndLoadAfterAndKeepsThePlayersOtherwise()
    {
        var after = Folder("late-mod", Spec1("late-mod", more: """ "requires": { "base-mod": ">=1.0.0" }, "cards": [ { "number": 367, "savesAs": 2, "name": "$LATEMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var plain = Folder("plain-mod", Spec1("plain-mod", more: """ "cards": [ { "number": 368, "savesAs": 2, "name": "$PLAINM", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var soft = Folder("soft-mod", Spec1("soft-mod", more: """ "loadAfter": ["base-mod", "absent-mod"], "cards": [ { "number": 369, "savesAs": 2, "name": "$SOFTMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var base1 = Folder("base-mod", Spec1("base-mod", "1.2.0", more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$BASEMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var set = Load(after, plain, soft, base1);
        Assert.Equal(["plain-mod", "base-mod", "late-mod", "soft-mod"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.StartsWith("mods played in the order plain-mod, base-mod, late-mod, soft-mod", StringComparison.Ordinal));
    }

    [Fact]
    public void AModIsLeftOutForAMissingOrWrongRequirementAndThatCanLeaveOutAnother()
    {
        var needsNew = Folder("needs-new", Spec1("needs-new", more: """ "requires": { "base-mod": ">=2.0.0" }, "cards": [ { "number": 367, "savesAs": 2, "name": "$NEEDSN", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var needsThat = Folder("needs-that", Spec1("needs-that", more: """ "requires": { "needs-new": "*" }, "cards": [ { "number": 368, "savesAs": 2, "name": "$NEEDST", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var needsGone = Folder("needs-gone", Spec1("needs-gone", more: """ "requires": { "gone-mod": "*" }, "cards": [ { "number": 369, "savesAs": 2, "name": "$NEEDSG", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var base1 = Folder("base-mod", Spec1("base-mod", "1.2.0", more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$BASEMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var set = Load(base1, needsNew, needsThat, needsGone);
        Assert.Equal(["base-mod"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l == "needs-new: requires the mod \"base-mod\" at >=2.0.0; it is at 1.2.0");
        Assert.Contains(set.Log, l => l == "needs-that: requires the mod \"needs-new\" (*), which is not played");
        Assert.Contains(set.Log, l => l == "needs-gone: requires the mod \"gone-mod\" (*), which is not played");
        Assert.Contains("requires the mod \"base-mod\" at >=2.0.0", set.WhyNotPlayed(set.Mods.Single(m => m.Source.Id == "needs-new"))[0]);
    }

    [Fact]
    public void ACycleAConflictAnEngineOrATwiceListedModLeavesItOut()
    {
        var one = Folder("cycle-one", Spec1("cycle-one", more: """ "loadAfter": ["cycle-two"], "cards": [ { "number": 366, "savesAs": 2, "name": "$CYCLE1", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var two = Folder("cycle-two", Spec1("cycle-two", more: """ "requires": { "cycle-one": "*" }, "cards": [ { "number": 367, "savesAs": 2, "name": "$CYCLE2", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var hater = Folder("hater-mod", Spec1("hater-mod", more: """ "conflicts": { "fine-mod": "<2.0.0" }, "cards": [ { "number": 368, "savesAs": 2, "name": "$HATERM", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var fine = Folder("fine-mod", Spec1("fine-mod", more: """ "cards": [ { "number": 369, "savesAs": 2, "name": "$FINEMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var future = Folder("future-mod", Spec1("future-mod", more: """ "cards": [ { "number": 370, "savesAs": 2, "name": "$FUTURE", "pages": [ { "text": "x", "next": 12 } ] } ]""").Replace(">=1.3.0 <2.0.0", ">=9.0.0"));
        var set = Load(one, two, fine, hater, future, fine);
        Assert.Equal(["fine-mod"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.StartsWith("cycle-one: is in a cycle", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l.StartsWith("cycle-two: ", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l == "hater-mod: conflicts with the mod \"fine-mod\" 1.0.0 (its \"conflicts\"), played before it");
        Assert.Contains(set.Log, l => l.StartsWith("future-mod: runs on program versions >=9.0.0; this program is", StringComparison.Ordinal));
        Assert.Contains(set.Log, l => l.StartsWith("fine-mod: listed twice", StringComparison.Ordinal));
    }

    /// <summary>D4: two mods on one game card conflict (the later is left out) unless the later names the earlier; D5: it then hands on to it.</summary>
    [Fact]
    public void TwoModsOnOneCardConflictUnlessTheLaterSaysSoAndThenItsOriginalIsTheEarliers()
    {
        var first = OverrideMod("first-mod");
        var rude = OverrideMod("rude-mod");
        var set = Load(first, rude);
        Assert.Equal(["first-mod"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.Contains("card 2: mod \"first-mod\" 1.0.0 (first-mod), played before it, overrides this card too; name \"first-mod\" in its \"loadAfter\"", StringComparison.Ordinal));

        var polite = OverrideMod("polite-mod", """ "loadAfter": ["first-mod"]""");
        set = Load(first, polite);
        Assert.Equal(["first-mod", "polite-mod"], set.Played.Select(m => m.Source.Id));
        var top = Assert.IsType<DataCard>(set.Cards.Find(2));
        var under = Assert.IsType<DataCard>(top.OriginalCard);
        Assert.Equal("$FIRSTMO", under.MessageName);
        Assert.Same(set.Cards.OriginalOf(2), under.OriginalCard);
        Assert.Contains(set.Log, l => l.Contains("lays", StringComparison.Ordinal) || l.Contains("played after it and says so", StringComparison.Ordinal));

        // alone, an override's original is the game's card, as before
        var alone = Load(first);
        Assert.Same(alone.Cards.OriginalOf(2), Assert.IsType<DataCard>(alone.Cards.Find(2)).OriginalCard);
    }

    [Fact]
    public void TwoModsCannotAddTheSameNewCardEvenWhenTheySaySo()
    {
        var first = Folder("first-new", Spec1("first-new", more: """ "cards": [ { "number": 400, "savesAs": 2, "name": "$FIRSTN", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var second = Folder("second-new", Spec1("second-new", more: """ "loadAfter": ["first-new"], "cards": [ { "number": 400, "savesAs": 2, "name": "$SECOND", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var set = Load(first, second);
        Assert.Equal(["first-new"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.Contains("two mods cannot add the same new card", StringComparison.Ordinal));
    }

    /// <summary>D4 for records: one field of one record from two mods is a conflict unless the later names the earlier; other fields both apply.</summary>
    [Fact]
    public void TwoModsOnOneRecordFieldConflictUnlessTheLaterSaysSo()
    {
        if (GameFolder.Files is not { } shared)
        {
            return;
        }
        var game = GameData.For(new GameFiles(shared.Root));
        var first = Folder("price-one", Spec1("price-one", kinds: "\"records\""), ("records/items.json", """{ "item:7": { "value": 9 } }"""));
        var other = Folder("price-two", Spec1("price-two", kinds: "\"records\""), ("records/items.json", """{ "item:7": { "value": 11 } }"""));
        var otherField = Folder("weight-mod", Spec1("weight-mod", kinds: "\"records\""), ("records/items.json", """{ "item:7": { "weight": 3 } }"""));
        var set = ModSet.Load([ModFolders.Read(first), ModFolders.Read(other), ModFolders.Read(otherField)], game: game);
        Assert.Equal(["price-one", "weight-mod"], set.Played.Select(m => m.Source.Id));
        Assert.Contains(set.Log, l => l.Contains("item:7 value: mod \"price-one\" 1.0.0 (price-one), played before it, changes this field too", StringComparison.Ordinal));

        var polite = Folder("price-two", Spec1("price-two", kinds: "\"records\"", more: """ "loadAfter": ["price-one"]"""), ("records/items.json", """{ "item:7": { "value": 11 } }"""));
        set = ModSet.Load([ModFolders.Read(first), ModFolders.Read(polite)], game: game);
        Assert.Equal(["price-one", "price-two"], set.Played.Select(m => m.Source.Id));
        var items = Darklands.Content.Records.RecordCatalogue.Kind("item")!;
        Assert.Equal(11, items.Read(GameData.With(game.Files, set.Records), 7, items.Field("value")!));
    }

    /// <summary>A zip &lt;id&gt;-&lt;version&gt;.zip in a mods folder is unpacked once beside it and played from there; a folder of the same mod wins.</summary>
    [Fact]
    public void AZippedModIsUnpackedOnceAndAFolderWinsOverIt()
    {
        var mods = Path.Combine(TempCopies.Create("darklands-loader-zip-"), "mods");
        Directory.CreateDirectory(mods);
        var zip = Path.Combine(mods, "zipped-mod-1.2.0.zip");
        var manifest = Spec1("zipped-mod", "1.2.0", more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$ZIPPED", "pages": [ { "text": "x", "next": 12 } ] } ]""");
        WriteZip(zip, ("zipped-mod/mod.json", manifest), ("zipped-mod/README.md", "people"));
        var found = ModFolders.Find(zip, null);
        Assert.NotNull(found);
        Assert.StartsWith(Path.Combine(mods, ModZips.UnpackedFolder, "zipped-mod-1.2.0-"), found);
        Assert.EndsWith(Path.DirectorySeparatorChar + "zipped-mod", found);
        Assert.Single(Load(found!).Played);
        // the second time: the same folder, not unpacked again
        File.WriteAllText(Path.Combine(found!, "marker.txt"), "kept");
        Assert.Equal(found, ModFolders.Find(zip, null));
        Assert.True(File.Exists(Path.Combine(found, "marker.txt")));
        // a changed zip: a new folder; the old one stays
        WriteZip(zip, ("zipped-mod/mod.json", manifest.Replace("\"x\"", "\"y\"")));
        var again = ModFolders.Find(zip, null);
        Assert.NotEqual(found, again);
        Assert.True(Directory.Exists(found));
    }

    [Theory]
    [InlineData("other-name/mod.json", "one folder named as its id")]
    [InlineData("zipped-mod/../escape.txt", "is not a path inside the mod")]
    [InlineData("/zipped-mod/mod.json", "is not a path inside the mod")]
    public void AZipThatIsNotOneModFolderIsRefusedBeforeAnythingIsWritten(string entry, string why)
    {
        var mods = TempCopies.Create("darklands-loader-badzip-");
        var zip = Path.Combine(mods, "zipped-mod-1.0.0.zip");
        WriteZip(zip, ("zipped-mod/mod.json", "{}"), (entry, "x"));
        Assert.Null(ModZips.Unpack(zip, out var problem));
        Assert.Contains(why, problem, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(mods, ModZips.UnpackedFolder)));
    }

    [Fact]
    public void AZipWhoseContentsListDoesNotMatchIsRefused()
    {
        var mods = TempCopies.Create("darklands-loader-sha-");
        var zip = Path.Combine(mods, "listed-mod-1.0.0.zip");
        var manifest = Spec1("listed-mod");
        var right = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(manifest)));
        WriteZip(zip, ("listed-mod/mod.json", manifest), ("listed-mod/CONTENTS.sha256", $"{right}  mod.json\n"));
        Assert.NotNull(ModZips.Unpack(zip, out var problem));
        Assert.Null(problem);
        var wrongZip = Path.Combine(mods, "listed-mod-1.0.1.zip");
        WriteZip(wrongZip, ("listed-mod/mod.json", manifest + " "), ("listed-mod/CONTENTS.sha256", $"{right}  mod.json\n"));
        Assert.Null(ModZips.Unpack(wrongZip, out problem));
        Assert.Contains("is not the file CONTENTS.sha256 lists", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void AFolderWinsOverAZipOfTheSameModAndTheLogSaysSo()
    {
        var root = TempCopies.Create("darklands-loader-both-");
        var game = Path.Combine(root, "game");
        var mods = Path.Combine(game, "mods");
        Directory.CreateDirectory(Path.Combine(mods, "both-mod"));
        File.WriteAllText(Path.Combine(mods, "both-mod", "mod.json"), Spec1("both-mod"));
        WriteZip(Path.Combine(mods, "both-mod-2.0.0.zip"), ("both-mod/mod.json", Spec1("both-mod", "2.0.0")));
        var log = new List<string>();
        Assert.Equal(Path.Combine(mods, "both-mod"), ModFolders.Find("both-mod", game, log: log.Add));
        Assert.Contains(log, l => l.Contains("a folder wins over a zip of the same mod", StringComparison.Ordinal));
        // without the folder, the zip is found by the mod's name, the highest version first
        Directory.Delete(Path.Combine(mods, "both-mod"), recursive: true);
        WriteZip(Path.Combine(mods, "both-mod-1.9.0.zip"), ("both-mod/mod.json", Spec1("both-mod", "1.9.0")));
        var found = ModFolders.Find("both-mod", game);
        Assert.Contains("both-mod-2.0.0-", found, StringComparison.Ordinal);
    }

    /// <summary>The content hash (mod spec §8): the same for the same files wherever they are; README, LICENSE, tests/ and CONTENTS.sha256 do not count.</summary>
    [Fact]
    public void TheContentHashFollowsTheModsOwnFilesOnly()
    {
        var one = Folder("hash-mod", Spec1("hash-mod"), ("sound/bell.wav", "ring"));
        var two = Folder("hash-mod", Spec1("hash-mod"), ("sound/bell.wav", "ring"), ("README.md", "people"), ("tests/a.json", "{}"), ("CONTENTS.sha256", ""));
        var three = Folder("hash-mod", Spec1("hash-mod"), ("sound/bell.wav", "rang"));
        var four = Folder("hash-mod", Spec1("hash-mod"), ("sound/bel.wav", "ring"));
        Assert.Matches("^[0-9a-f]{64}$", ModLimits.ContentHash(one));
        Assert.Equal(ModLimits.ContentHash(one), ModLimits.ContentHash(two));
        Assert.NotEqual(ModLimits.ContentHash(one), ModLimits.ContentHash(three));
        Assert.NotEqual(ModLimits.ContentHash(one), ModLimits.ContentHash(four));
    }

    [Fact]
    public void AModJsonLargerThanTheLimitIsNotRead()
    {
        var folder = Folder("huge-mod", Spec1("huge-mod", more: "\"description2\": \"" + new string('x', (int)ModLimits.MaxTextFileBytes) + "\""));
        var manifest = ModFolders.Read(folder);
        Assert.Null(manifest.Json);
        Assert.Contains("larger than 4 MB", manifest.Problem, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pictures/a.png", true)]
    [InlineData("../a.png", false)]
    [InlineData("pictures/../../a.png", false)]
    [InlineData("/a.png", false)]
    [InlineData("C:/a.png", false)]
    public void APathStaysInsideTheMod(string path, bool safe) => Assert.Equal(safe, ModLimits.IsSafeRelative(path));

    /// <summary>The mod check (mod spec §11): played or not with why, kinds, class and hash; JSON for tools; exit code 0 only when all play.</summary>
    [Fact]
    public void TheModCheckSaysWhatTheGameWouldDo()
    {
        var good = Folder("good-mod", Spec1("good-mod", more: """ "cards": [ { "number": 366, "savesAs": 2, "name": "$GOODMO", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var bad = Folder("bad-mod", Spec1("bad-mod", more: """ "requires": { "nobody-mod": "*" }, "cards": [ { "number": 367, "savesAs": 2, "name": "$BADMOD", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var (results, log) = ModCheck.Run([ModFolders.Read(good), ModFolders.Read(bad)], null);
        Assert.True(results[0].Played);
        Assert.False(results[1].Played);
        Assert.Equal(["bad-mod: requires the mod \"nobody-mod\" (*), which is not played"], results[1].Problems);
        Assert.Equal("gameplay", results[0].Class);
        var text = new StringWriter();
        Assert.Equal(1, ModCheck.Print(results, text));
        Assert.Contains("(good-mod): would be played", text.ToString(), StringComparison.Ordinal);
        Assert.Contains("(bad-mod): would NOT be played", text.ToString(), StringComparison.Ordinal);
        Assert.Contains("  problem: bad-mod: requires", text.ToString(), StringComparison.Ordinal);
        var json = System.Text.Json.Nodes.JsonNode.Parse(ModCheck.Json(results, log))!;
        Assert.Equal("good-mod", (string?)json["mods"]![0]!["id"]);
        Assert.False((bool)json["mods"]![1]!["played"]!);
        Assert.Equal(0, ModCheck.Print([results[0]], new StringWriter()));
    }

    /// <summary>When the game would play the mods in another order than given, the check's first line says that order.</summary>
    [Fact]
    public void TheModCheckSaysTheOrderWhenItDiffers()
    {
        var first = Folder("first-mod", Spec1("first-mod", more: """ "cards": [ { "number": 368, "savesAs": 2, "name": "$FIRSTM", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var later = Folder("later-mod", Spec1("later-mod", more: """ "loadAfter": ["first-mod"], "cards": [ { "number": 369, "savesAs": 2, "name": "$LATERM", "pages": [ { "text": "x", "next": 12 } ] } ]"""));
        var (results, _) = ModCheck.Run([ModFolders.Read(later), ModFolders.Read(first)], null);
        Assert.Equal([1, 0], results.Select(r => r.Order));
        var text = new StringWriter();
        Assert.Equal(0, ModCheck.Print(results, text));
        Assert.StartsWith("played in the order: first-mod, later-mod", text.ToString(), StringComparison.Ordinal);
        // given in the order played: no such line
        var (inOrder, _) = ModCheck.Run([ModFolders.Read(first), ModFolders.Read(later)], null);
        var plain = new StringWriter();
        ModCheck.Print(inOrder, plain);
        Assert.DoesNotContain("played in the order", plain.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The notice on loading a save names the mod with both versions, or says its files changed.</summary>
    [Fact]
    public void TheChangedModNoticeNamesBothVersions()
    {
        var saved = new Darklands.Core.ModMark("wayside-shrine", "The wayside shrine", "1.3") { Hash = "aaaa" };
        Assert.Equal("The wayside shrine 1.3, now 1.3.0", new Darklands.Persistence.ChangedMod(saved, saved with { Version = "1.3.0", Hash = "bbbb" }).NoticeLine);
        Assert.Equal("The wayside shrine 1.3, changed", new Darklands.Persistence.ChangedMod(saved, saved with { Hash = "bbbb" }).NoticeLine);
    }

    /// <summary>The five sample mods are spec-1 mods that play together without a conflict.</summary>
    [Fact]
    public void TheSampleModsAreSpec1AndPlayTogether()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Darklands.slnx")))
        {
            root = root.Parent;
        }
        var samples = new[] { "wayside-shrine", "dearer-roads", "feast-and-brew", "tougher-band", "moved-village" }
            .Select(m => ModFolders.Read(Path.Combine(root!.FullName, "docs", "mods", m))).ToList();
        foreach (var mod in samples.Select(m => ModFolder.From(m)))
        {
            Assert.Equal(1, mod.Info.Spec);
            Assert.Empty(mod.Problems);
            Assert.Empty(mod.Warnings);
        }
        var (results, _) = ModCheck.Run(samples, GameFolder.Files is { } files ? new GameFiles(files.Root) : null);
        Assert.All(results, r => Assert.True(r.Played, string.Join("\n", r.Problems)));
    }

    private static void WriteZip(string path, params (string Entry, string Text)[] entries)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entry, text) in entries)
        {
            using var writer = new StreamWriter(zip.CreateEntry(entry).Open());
            writer.Write(text);
        }
    }
}
