using System.Text.RegularExpressions;
using Darklands.Content;
using Darklands.Content.Records;

namespace Darklands.Battles.Tests;

/// <summary>
/// The record catalogue (Darklands.Content.Records, release 1.3 step 1): every kind lists every record of the player's files with
/// one value per field, and the modders' guide (docs/modding/RECORDS.md) names the same kinds and fields.
/// </summary>
public sealed class RecordCatalogueTests
{
    [Fact]
    public void EveryKindListsEveryRecordWithAValuePerField()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var data = GameData.For(files);
        var counts = new Dictionary<string, int>
        {
            ["item"] = data.World.Items.Items.Count,
            ["city"] = data.World.Cities.Cities.Count,
            ["place"] = 414,
            ["formula"] = 66,
            ["saint"] = 136,
            ["enemy"] = 82,
            ["enemy-template"] = 71,
        };
        Assert.Equal(counts.Keys.Order(), RecordCatalogue.Kinds.Select(k => k.Word).Order());
        foreach (var kind in RecordCatalogue.Kinds)
        {
            var rows = kind.Rows(data);
            Assert.Equal(counts[kind.Word], rows.Count);
            Assert.All(rows, r => Assert.Equal(kind.Fields.Count, r.Values.Count));
            Assert.Equal(rows.Count, rows.Select(r => r.Id).Distinct().Count());
            Assert.All(rows, r => Assert.Equal($"{kind.Word}:{r.Index}", r.Id));
            // a field's name is what a mod's file will use: unique in its kind, readable lower camel case
            Assert.Equal(kind.Fields.Count, kind.Fields.Select(f => f.Name).Distinct().Count());
            Assert.All(kind.Fields, f => Assert.Matches("^[a-z][A-Za-z0-9]*$", f.Name));
            Assert.All(kind.Fields, f => Assert.False(string.IsNullOrWhiteSpace(f.Label) || string.IsNullOrWhiteSpace(f.Range)));
        }
    }

    [Fact]
    public void TheValuesAreTheLayers()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var data = GameData.For(files);
        string Value(string word, int index, string field)
        {
            var kind = RecordCatalogue.Kind(word)!;
            return kind.Rows(data)[index].Values[kind.Fields.ToList().FindIndex(f => f.Name == field)];
        }
        var item = data.World.ItemDefinitions[0];
        Assert.Equal(item.Weight.ToString(), Value("item", 0, "weight"));
        Assert.Equal(((short)item.Value).ToString(), Value("item", 0, "value"));
        Assert.Equal(data.Formulas[5].MysticNumber.ToString(), Value("formula", 5, "mysticNumber"));
        Assert.Equal(data.Saints[7].FeastDay.ToString(), Value("saint", 7, "feastDay"));
        Assert.Equal(data.Enemies.Templates[3].Attributes[1].ToString(), Value("enemy-template", 3, "attributeStrength"));
        Assert.Equal(data.World.CreateLocations()[10].Danger.ToString(), Value("place", 10, "danger"));
    }

    /// <summary>The guide names every kind's word, has a section per kind, and names every field there (a run "`a` … `b`" covers the fields between).</summary>
    [Fact]
    public void TheGuideNamesEveryKindAndField()
    {
        var guide = File.ReadAllText(Path.Combine(RepositoryFolder(), "docs", "modding", "RECORDS.md"));
        var sections = Regex.Split(guide, "^## ", RegexOptions.Multiline).ToDictionary(s => s.Split('\n')[0].Trim(), s => s);
        foreach (var kind in RecordCatalogue.Kinds)
        {
            Assert.Contains($"`{kind.Word}`", sections["How a record is named"]);
            Assert.True(sections.TryGetValue(kind.Title, out var section), $"RECORDS.md has no section \"{kind.Title}\"");
            var names = kind.Fields.Select(f => f.Name).ToList();
            var covered = new HashSet<string>(Regex.Matches(section!, @"^\| `([A-Za-z0-9]+)` \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value));
            foreach (Match run in Regex.Matches(section!, @"^\| `([A-Za-z0-9]+)` … `([A-Za-z0-9]+)` \|", RegexOptions.Multiline))
            {
                var (from, to) = (names.IndexOf(run.Groups[1].Value), names.IndexOf(run.Groups[2].Value));
                Assert.True(from >= 0 && to > from, $"RECORDS.md, {kind.Title}: the run {run.Value} is not a run of fields");
                covered.UnionWith(names.Skip(from).Take(to - from + 1));
            }
            Assert.Empty(names.Except(covered));
            Assert.Empty(covered.Except(names));
        }
    }

    private static string RepositoryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent;
        }
        Assert.NotNull(folder);
        return folder.FullName;
    }
}
