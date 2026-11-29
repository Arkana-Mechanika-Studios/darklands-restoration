using System.Text.Json.Nodes;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Persistence.Tests;

/// <summary>
/// A saved game records its rules (rules.preset) in its own .SAV: a game whose rules are not Original keeps a record in the header's
/// spare words after the bank standings (RulesRecord, +0xAF..+0xEE), no companion file is written for it, and loading gives the
/// recorded rules back. A save without the record (the original's, an older build's, a slot the original game saved over) has none
/// and loads as Original; a record that is there but cannot be read loads as Original with a reason; the original game's own format
/// reads our saves unchanged.
/// </summary>
public sealed class RulesRecordTests
{
    private static SaveFolder Folder(bool record = true) => new(TempCopies.Create("darklands-rules-")) { RecordRules = record };

    private static string Companion(SaveFolder folder, string name) => Path.Combine(folder.Path, ModdedSaves.CompanionOf(name));

    // a saved game's file as it is on disk: the game names it as the original does, in small letters ("dksave0.sav", DS:A680),
    //   and writes it in capitals ("DKSAVE0.SAV"); on a file system where case matters (Linux) only the name on disk opens it
    private static string OnDisk(SaveFolder folder, string name)
    {
        var files = Directory.GetFiles(folder.Path).Where(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Single(files);
        return files[0];
    }

    // the names on disk, compared with their case (so a name written in the wrong case fails on Windows too)
    private static List<string> Names(SaveFolder folder) => [.. Directory.GetFiles(folder.Path).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)];

    // a game of the sample, played with these rules, saved in a new folder: the folder and the save's name
    private static (SaveFolder Folder, string Name) Saved(OriginalBehaviour rules, bool record = true)
    {
        var folder = Folder(record);
        var state = OriginalSaveTests.SampleGame();
        state.Behaviour = rules;
        return (folder, folder.Save(state, "rules", true, true));
    }

    private static LoadedGame Load(SaveFolder folder, string name) => folder.Load(name, new OriginalSaveTests.FakeCities());

    // the record's place in the file and its fields (RulesRecord's layout, pinned here on purpose)
    private const int At = 0xAF;
    private static readonly int CheckAt = At + 5 + (RuleTable.BitCount + 7) / 8;

    // changes the file's bytes on disk, then writes the record's check byte anew (as a tool that knows the format would)
    private static void Edit(SaveFolder folder, string name, Action<byte[]> change, bool fixCheck = true)
    {
        var path = OnDisk(folder, name);
        var sav = File.ReadAllBytes(path);
        change(sav);
        if (fixCheck)
        {
            var checkAt = At + 5 + (sav[At + 4] + 7) / 8;
            sav[checkAt] = (byte)sav.AsSpan(At, checkAt - At).ToArray().Sum(b => b);
        }
        File.WriteAllBytes(path, sav);
    }

    [Theory]
    [InlineData(RulePreset.Fixed)]
    [InlineData(RulePreset.Restored)]
    public void AGameKeepsItsRulesInItsOwnSave(RulePreset preset)
    {
        var (folder, name) = Saved(OriginalBehaviour.Of(preset));
        // one .SAV and its battle file: no companion for a game without mods
        Assert.Equal(["DKSAVE0.BSV", "DKSAVE0.SAV"], Names(folder));
        var loaded = Load(folder, name);
        Assert.Equal(preset, loaded.Rules.Rules!.Preset);
        Assert.True(loaded.Rules.Rules.SameFlags(OriginalBehaviour.Of(preset)));
        Assert.Null(loaded.Rules.Unreadable);
        Assert.Empty(loaded.Rules.Problems);
    }

    [Fact]
    public void TheRecordsBytesAreItsLayout()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Restored);
        var (folder, name) = Saved(rules);
        var sav = File.ReadAllBytes(OnDisk(folder, name));
        // the marker "RL", format 1, preset 3 (Restored), and the number of bits: one more than the highest switch bit
        Assert.Equal(new byte[] { 0x52, 0x4C, 1, 3, (byte)RuleTable.BitCount }, sav[At..(At + 5)]);
        foreach (var rule in RuleTable.Flags)
        {
            var on = (sav[At + 5 + rule.Bit / 8] & (1 << (rule.Bit % 8))) != 0;
            Assert.True(on == rules.IsOn(rule.Id), rule.Id);
        }
        Assert.Equal((byte)sav[At..CheckAt].Sum(b => b), sav[CheckAt]);
        // the rest of the spare words stays zero, and the bank standings before the record are as they were (Fixed keeps them: "BK")
        Assert.All(sav[(CheckAt + 1)..0xEF], b => Assert.Equal(0, b));
        Assert.Equal(0, sav[0xA6]);
        Assert.Equal("BK"u8.ToArray(), sav[0xA7..0xA9]);
    }

    [Fact]
    public void AFlagChangedFromItsPresetIsRecordedAndComesBack()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Original);
        var gameplay = RuleTable.Flags.First(r => r.Class == "gameplay").Id;
        rules.Set(gameplay, true);
        var (folder, name) = Saved(rules);
        var loaded = Load(folder, name).Rules.Rules!;
        Assert.Equal(RulePreset.Original, loaded.Preset);
        Assert.Equal([(gameplay, true)], loaded.Differences());
    }

    [Fact]
    public void AnOriginalGameWritesTheOriginalsZerosAndLoadsWithoutARecord()
    {
        // Original and Fixed games write the same .SAV (no gameplay fix acted here) but for the spare words: Fixed keeps the bank
        //   standings (+0xA7..+0xAE) and its rules record (+0xAF..), where Original writes zeros as the original does
        var (original, nameA) = Saved(OriginalBehaviour.DataSafe);
        var (fixedRules, nameB) = Saved(OriginalBehaviour.Of(RulePreset.Fixed));
        var bytesA = File.ReadAllBytes(OnDisk(original, nameA));
        var bytesB = File.ReadAllBytes(OnDisk(fixedRules, nameB));
        Assert.All(bytesA[0xA6..0xEF], b => Assert.Equal(0, b));
        bytesB.AsSpan(0xA7, 0xEF - 0xA7).Clear();
        Assert.Equal(bytesA, bytesB);
        Assert.Same(SavedRules.None, Load(original, nameA).Rules);
        Assert.Equal(["DKSAVE0.BSV", "DKSAVE0.SAV"], Names(original));
    }

    [Fact]
    public void TheOriginalsFormatReadsOurSaveUnchanged()
    {
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Restored));
        var sav = File.ReadAllBytes(OnDisk(folder, name));
        Assert.False(SaveFile.RunsPastTheEnd(sav), "the .SAV is one the original reads to its end");
        // the original's file layout: parsed and written back byte for byte, the spare words included
        Assert.Equal(sav, SaveFile.Parse(sav).ToBytes());
        // loaded as the original loads it (no rules recorded: the spare words are read and set aside) and saved again as the original
        //   saves: the same file with zeros in the spare words, every field the original reads as it was
        var loaded = OriginalSaves.Read(sav, [], "DKSAVE0.SAV", NoGameData.Instance);
        loaded.State.Behaviour = OriginalBehaviour.Faithful;
        var (again, _) = OriginalSaves.Write(loaded.State, null, loaded.Music, loaded.SoundEffects);
        var expected = (byte[])sav.Clone();
        expected.AsSpan(0xA7, 0xEF - 0xA7).Clear();
        Assert.Equal(expected, again);
    }

    [Fact]
    public void ASlotTheOriginalGameSavedOverLoadsAsOriginalQuietly()
    {
        // the original game writes zeros in the spare words on its own save: no marker, no record
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Fixed));
        Edit(folder, name, sav => sav.AsSpan(0xA6, 0xEF - 0xA6).Clear(), fixCheck: false);
        var loaded = Load(folder, name);
        Assert.Same(SavedRules.None, loaded.Rules);
        Assert.Null(loaded.State.SavedStandings);
    }

    public static TheoryData<string, int, int> BrokenRecords => new()
    {
        { "a bit changed", At + 5, 0x01 },
        { "the check byte", CheckAt, 0x10 },
        { "an unknown preset", At + 3, 0x08 },
        { "a newer format", At + 2, 0x02 },
        // the count of bits made 0 (110 is 0x6E): no record this program writes
        { "no bits", At + 4, 0x6E },
    };

    [Theory]
    [MemberData(nameof(BrokenRecords))]
    public void ARecordThatCannotBeReadLoadsAsOriginalAndSaysWhy(string what, int at, int flip)
    {
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Fixed));
        // the byte changed after the check was made (a damaged file, or a version that writes another format or preset)
        Edit(folder, name, sav => sav[at] ^= (byte)flip, fixCheck: false);
        var loaded = Load(folder, name);
        Assert.Null(loaded.Rules.Rules);
        Assert.False(string.IsNullOrEmpty(loaded.Rules.Unreadable), what);
    }

    [Fact]
    public void AnEditorThatKeepsTheSpareBytesKeepsTheRules()
    {
        // a save editor (DKED) that changes the florins and the party's fame in the header, and leaves the spare words alone
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Restored));
        Edit(folder, name, sav =>
        {
            sav[0x70] = 0x63;
            sav[0x7A] = 0x20;
        }, fixCheck: false);
        var loaded = Load(folder, name);
        Assert.Equal(RulePreset.Restored, loaded.Rules.Rules!.Preset);
        Assert.True(loaded.Rules.Rules.SameFlags(OriginalBehaviour.Of(RulePreset.Restored)));
    }

    [Fact]
    public void ASwitchNewerThanTheRecordTakesItsPresetsStateAndAnUnknownOneIsReported()
    {
        // a record from an older version holding fewer bits: the switches past them take the preset's state
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        var last = RuleTable.Flags.MaxBy(r => r.Bit)!;
        rules.Set(last.Id, !last.Fixed);
        var (folder, name) = Saved(rules);
        Edit(folder, name, sav => sav[At + 4] = (byte)last.Bit);
        var older = Load(folder, name).Rules;
        Assert.Equal(last.Fixed, older.Rules!.IsOn(last.Id));
        Assert.Empty(older.Problems);

        // a record from a newer version, with a switch this version does not have turned on: reported, left out
        var (newer, newerName) = Saved(OriginalBehaviour.Of(RulePreset.Fixed));
        var unknown = RuleTable.BitCount;
        Edit(newer, newerName, sav =>
        {
            sav[At + 4] = (byte)(unknown + 1);
            sav[At + 5 + unknown / 8] |= (byte)(1 << (unknown % 8));
        });
        var loaded = Load(newer, newerName).Rules;
        Assert.True(loaded.Rules!.SameFlags(OriginalBehaviour.Of(RulePreset.Fixed)));
        Assert.Contains(loaded.Problems, p => p.Contains($"bit {unknown}", StringComparison.Ordinal));
    }

    [Fact]
    public void TheSwitchesFitTheRecordAndMoreAreRefused()
    {
        // every switch's bit fits a record; a record past MaxBits (n is one byte) is refused, not cut short
        Assert.InRange(RuleTable.BitCount, 1, RulesRecord.MaxBits);
        RulesRecord.CheckFits(RulesRecord.MaxBits);
        Assert.Throws<InvalidOperationException>(() => RulesRecord.CheckFits(RulesRecord.MaxBits + 1));
        Assert.Throws<InvalidOperationException>(() => RulesRecord.CheckFits(0));
        // and the largest record, its check byte included, stays inside the 64 bytes
        Assert.True(At + 5 + (RulesRecord.MaxBits + 7) / 8 < 0xEF);
    }

    [Fact]
    public void ARecordAtItsLargestIsRead()
    {
        // a record of MaxBits bits (a later version with many more switches): the switches this version has come back, the bits
        //   past them are off and say nothing; one of them on is a switch this version lacks
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Restored));
        Edit(folder, name, sav =>
        {
            // the old check byte now stands among the bits: cleared, as a writer of the larger record leaves those bits off
            sav[CheckAt] = 0;
            sav[At + 4] = RulesRecord.MaxBits;
        });
        var largest = Load(folder, name).Rules;
        Assert.True(largest.Rules!.SameFlags(OriginalBehaviour.Of(RulePreset.Restored)));
        Assert.Empty(largest.Problems);

        var last = RulesRecord.MaxBits - 1;
        Edit(folder, name, sav => sav[At + 5 + last / 8] |= (byte)(1 << (last % 8)));
        Assert.Contains(Load(folder, name).Rules.Problems, p => p.Contains($"bit {last}", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryPresetHasItsOwnRecordedNumber()
    {
        var presets = Enum.GetValues<RulePreset>();
        Assert.All(presets, p => Assert.Equal(p, RulesRecord.PresetOf(RulesRecord.PresetCode(p))));
        Assert.Equal(presets.Length, presets.Select(RulesRecord.PresetCode).Distinct().Count());
        // the numbers are fixed, whatever the enum's order: an existing save keeps its meaning
        Assert.Equal([1, 2, 3, 4], new[] { RulePreset.Original, RulePreset.Fixed, RulePreset.Restored, RulePreset.Faithful }.Select(p => (int)RulesRecord.PresetCode(p)));
        Assert.Null(RulesRecord.PresetOf(0));
        Assert.Null(RulesRecord.PresetOf(5));
    }

    [Theory]
    [InlineData(RulePreset.Restored, RulePreset.Fixed)]
    [InlineData(RulePreset.Original, RulePreset.Original)]
    public void ARecordedGameIsTheSameFileButForTheRecord(RulePreset recorded, RulePreset plain)
    {
        // the same game under two rule sets whose play here is alike: Restored against Fixed (both keep the bank standings), and an
        //   Original game with one switch changed (it then records its rules) against Original (no record): the files differ only
        //   in the record's 64 bytes, +0xAF..+0xEE
        var rules = OriginalBehaviour.Of(recorded);
        if (recorded == plain)
        {
            rules.Set("fix.cards.teacher-fee-told", true);
        }
        var (a, nameA) = Saved(rules);
        var (b, nameB) = Saved(OriginalBehaviour.Of(plain));
        var withRecord = File.ReadAllBytes(OnDisk(a, nameA));
        var without = File.ReadAllBytes(OnDisk(b, nameB));
        Assert.True(withRecord.AsSpan(At, 2).SequenceEqual("RL"u8));
        Assert.Equal(without[..At], withRecord[..At]);
        Assert.Equal(without[0xEF..], withRecord[0xEF..]);
    }

    [Fact]
    public void TheTestersGameRecordsNothing()
    {
        // without RecordRules (the faithful game of the replays and the headless host) the spare words stay zero, whatever the flags
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Fixed), record: false);
        Assert.Same(SavedRules.None, Load(folder, name).Rules);
        var (faithful, faithfulName) = Saved(OriginalBehaviour.Faithful, record: false);
        Assert.All(File.ReadAllBytes(OnDisk(faithful, faithfulName))[0xA6..0xEF], b => Assert.Equal(0, b));
    }

    [Fact]
    public void ACompanionsRulesFromABuildBefore12AreNotRead()
    {
        // a companion file of the save (its own SHA-256) with a rules object, as a development build before 1.2 wrote: the rules come
        //   from the .SAV, not from it
        var (folder, name) = Saved(OriginalBehaviour.Of(RulePreset.Fixed));
        var sav = File.ReadAllBytes(OnDisk(folder, name));
        var file = new JsonObject
        {
            ["format"] = ModdedSaves.Format,
            ["sha256"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sav)),
            ["rules"] = new JsonObject { ["preset"] = "restored", ["flags"] = new JsonObject() },
        };
        File.WriteAllText(Companion(folder, name), file.ToJsonString());
        Assert.Equal(RulePreset.Fixed, Load(folder, name).Rules.Rules!.Preset);
        // and a game without mods saved again leaves no companion of its own (the stale one goes)
        var state = Load(folder, name).State;
        state.Behaviour = OriginalBehaviour.Of(RulePreset.Fixed);
        File.Delete(OnDisk(folder, name));
        Assert.Equal(name, folder.Save(state, "again", true, true));
        Assert.False(File.Exists(Companion(folder, name)));
    }
}
