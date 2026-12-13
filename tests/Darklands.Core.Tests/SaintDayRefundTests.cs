using Darklands.Core.Characters;
using Darklands.Core.Rules;
using Darklands.Core.Time;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Tests;

/// <summary>
/// The saint's-day refund (restoration R-3d8065, the Restored rules only): a prayer on the saint's feast day gives back half of the favor
/// offered, rounded down, on success or failure; on any other day, and in Original and Fixed on every day, the prayer costs the whole
/// offer, as in the original.
/// </summary>
public sealed class SaintDayRefundTests
{
    private const int Aidan = 3;      // feast day 31 (31 January), favor 15..99, Virtue 23, base 25
    private const int Ebhard = 3;     // the test party's fourth member: Virtue 52, a chance below 66 (no extra loss on failure)

    private sealed class NoHelp : ISaintEffects
    {
        public void Help(GameState state, int who, int saint, int favor)
        {
        }
    }

    /// <summary>The Divine Favor left after a prayer of 21 points to St. Aidan on <paramref name="month"/> (0-based) <paramref name="day"/>.</summary>
    private static int FavorLeft(RulePreset preset, int month, int day, uint seed = 1)
    {
        var s = TestGame.Create(seed);
        s.Behaviour = OriginalBehaviour.Of(preset);
        s.Date = s.Date with { Month = (short)month, Day = (short)day };
        s.Party.Slots[Ebhard][Attribute.DivineFavor] = 40;
        var prayer = new SaintPrayer(s, Ebhard, Aidan, PrayerMode.ForParty);
        while (prayer.Favor < 21)
        {
            prayer.OfferMore();
        }
        prayer.Pray(Who.Leader, new NoHelp());
        return s.Party.Slots[Ebhard][Attribute.DivineFavor];
    }

    [Theory]
    [InlineData(RulePreset.Original, 19)]
    [InlineData(RulePreset.Fixed, 19)]
    [InlineData(RulePreset.Restored, 29)]
    public void OnTheFeastDayOnlyRestoredGivesBackHalfTheOffer(RulePreset preset, int left)
    {
        Assert.Equal(31, SaintTable.All[Aidan].FeastDay);
        // 31 January: 40 − 21 everywhere, + 21 / 2 = 10 back in Restored
        Assert.Equal(left, FavorLeft(preset, 0, 31));
    }

    [Theory]
    [InlineData(RulePreset.Original)]
    [InlineData(RulePreset.Fixed)]
    [InlineData(RulePreset.Restored)]
    public void OnAnyOtherDayThePrayerCostsTheWholeOffer(RulePreset preset)
    {
        Assert.Equal(19, FavorLeft(preset, 0, 30));  // the day before
        Assert.Equal(19, FavorLeft(preset, 1, 1));   // the day after
        Assert.Equal(19, FavorLeft(preset, 11, 31)); // 31 December (day 365) is no saint's day
    }

    [Fact]
    public void TheRefundComesOnSuccessAndOnFailure()
    {
        // seeds whose roll succeeds and fails: both give the half back on the day
        var outcomes = new HashSet<bool>();
        for (uint seed = 1; seed < 40 && outcomes.Count < 2; seed++)
        {
            var s = TestGame.Create(seed);
            s.Behaviour = OriginalBehaviour.Of(RulePreset.Restored);
            s.Date = s.Date with { Month = 0, Day = 31 };
            s.Party.Slots[Ebhard][Attribute.DivineFavor] = 40;
            var prayer = new SaintPrayer(s, Ebhard, Aidan, PrayerMode.ForParty);
            Assert.Equal(15 / 2, prayer.FeastDayRefund);
            outcomes.Add(prayer.Pray(Who.Leader, new NoHelp()));
            Assert.Equal(40 - 15 + 7, s.Party.Slots[Ebhard][Attribute.DivineFavor]);
        }
        Assert.Equal(2, outcomes.Count);
    }

    [Fact]
    public void TheDayOfTheYearMatchesTheFeastDayOnce()
    {
        // each of the game's 365 days is the feast day 1..364 of one date only; 31 December (365) of none
        var days = Enumerable.Range(0, 12).SelectMany(m => Enumerable.Range(1, GameDate.DaysInMonth(m)).Select(d => new GameDate(12, (short)d, (short)m, 1400).DayOfYear)).ToList();
        Assert.Equal(Enumerable.Range(1, 365), days);
        Assert.All(Enumerable.Range(1, 364), f => Assert.Equal(f, new GameDate(12, (short)Quests.DayOfMonth(f), (short)Quests.MonthOf(f), 1400).DayOfYear));
    }
}
