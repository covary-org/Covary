using Covary.Numerics.HypothesisTests;
using Covary.Numerics.Statistics;
using static Covary.Numerics.Tests.Statistics.SurvivalSamples;

namespace Covary.Numerics.Tests.HypothesisTests;

public class HypothesisTestSurvivalTests
{
    [Fact]
    public void LogRank_WhenGivenWorkedExample_ComparesWithTheExpectedEvents()
    {
        // at 1 two of the four at risk are in the first group, and at 2 one of three, so it expects 1/2 + 1/3 = 5/6
        // of the events and has 1. The variance is 1/2 * 1/2 + 1/3 * 2/3 = 17/36, and (1/6)^2 / (17/36) = 1/17
        // at 4 only one is left, who tells nothing
        var result = HypothesisTest.LogRank([Read("1 3+"), Read("2 4")]);

        Assert.Equal(1 / 17.0, result.Statistic, 1e-15);
        Assert.Equal(1, result.NullDistribution.DegreesOfFreedom);
        Assert.Equal(0.8083651559145103, result.PValue, 1e-14); // erfc(root(1/34)), from mpmath
    }

    [Fact]
    public void LogRank_WhenEventsAreTied_HasTheHypergeometricVariance()
    {
        // at 1 three of six have the event, 3/2 expected in the first group, with a variance of
        // 3 * (6 - 3) / (6 - 1) * 1/2 * 1/2 = 9/20. At 2 all three that are left have it, which has no variance
        // the first group has 3 and expects 3/2 + 1, so (1/2)^2 / (9/20) = 5/9
        Assert.Equal(5 / 9.0, HypothesisTest.LogRank([Read("1 1 2"), Read("1 2 2")]).Statistic, 1e-15);
    }

    [Fact]
    public void LogRank_WhenComparedWithR_Agrees()
    {
        // survdiff of R's survival 3.8.12. lifelines 0.30.3 agrees to 15 digits, and so does logrank of SciPy for two
        var two = HypothesisTest.LogRank([First, Second]);
        Assert.Equal(4.590026918895776, two.Statistic, 1e-13);
        Assert.Equal(0.03215850917775184, two.PValue, 1e-14);

        var three = HypothesisTest.LogRank([First, Second, Third]);
        Assert.Equal(10.44701974400973, three.Statistic, 1e-13);
        Assert.Equal(0.005388383361373894, three.PValue, 1e-14);
        Assert.Equal(2, three.NullDistribution.DegreesOfFreedom);
    }

    [Fact]
    public void LogRank_WhenTwoGroupsAreTied_FollowsTheDefinition()
    {
        var random = new Random(1);
        for (var repeat = 0; repeat < 200; repeat++)
        {
            var first = Tied(random, random.Next(2, 30), censored: 0.4);
            var second = Tied(random, random.Next(2, 200), censored: 0.4);
            SurvivalTime[] both = [.. first, .. second];

            var (difference, variance) = (0.0, 0.0);
            for (var t = 0; t < 12; t++)
            {
                double n = both.Count(subject => subject.Time >= t);
                double d = both.Count(subject => subject.IsEvent && subject.Time == t);
                if (n < 2) break;

                var share = first.Count(subject => subject.Time >= t) / n;
                difference += first.Count(subject => subject.IsEvent && subject.Time == t) - d * share;
                variance += d * share * (1 - share) * (n - d) / (n - 1);
            }

            var statistic = difference * difference / variance;
            Assert.Equal(statistic, HypothesisTest.LogRank([first, second]).Statistic, 1e-11 * (1 + statistic));
        }
    }

    [Theory]
    [InlineData(1e-100)]
    [InlineData(1e-6)]
    [InlineData(1e6)]
    [InlineData(1e100)]
    public void LogRank_WhenOrderOrUnitsChange_GivesTheSameAnswer(double unit)
    {
        var expected = HypothesisTest.LogRank([First, Second, Third]).Statistic;
        var shuffled = InUnits(First, unit);
        new Random(2).Shuffle(shuffled);

        var result = HypothesisTest.LogRank([InUnits(Third, unit), shuffled, InUnits(Second, unit)]);

        Assert.Equal(expected, result.Statistic, 1e-13);
    }

    [Fact]
    public void LogRank_WhenGroupsAreTheSame_FindsNothing()
    {
        var result = HypothesisTest.LogRank([First, First, First]);

        Assert.Equal(0, result.Statistic, 1e-14);
        Assert.Equal(1, result.PValue, 1e-14);
    }

    [Fact]
    public void LogRank_WhenAGroupHasNoEvents_StillCountsIt()
    {
        // the first group expects 1/2 at 1 and 2/3 at 2, and has none. The variance is 1/4 + 2/9 = 17/36, so
        // chi-squared is (7/6)^2 / (17/36) = 49/17
        Assert.Equal(49 / 17.0, HypothesisTest.LogRank([Read("5+ 5+"), Read("1 2")]).Statistic, 1e-14);
    }

    [Fact]
    public void LogRank_WhenGroupsAreVeryUnequal_AgreesWithTheFormulaForOneDraw()
    {
        // one event, in a group of 1 beside groups of 1 and 100,000. Who has it is a single draw from the shares p, and
        // Pearson's chi-squared for that is (1 - p)^2 / p + sum_others(p) = 1 / p - 1 = 100,001
        var many = Enumerable.Repeat(SurvivalTime.CensoredAt(2), 100_000).ToArray();

        Assert.Equal(100_001, HypothesisTest.LogRank([Read("1"), Read("2+"), many]).Statistic, 1e-6);
        Assert.Equal(100_001, HypothesisTest.LogRank([many, Read("1"), Read("2+")]).Statistic, 1e-6);
        Assert.Equal(100_001, HypothesisTest.LogRank([Read("2+"), many, Read("1")]).Statistic, 1e-6);
    }

    [Fact]
    public void LogRank_WhenAGroupIsHardlyCompared_KeepsItsDigits()
    {
        // one subject has the first of 40,001 events, and is gone. The covariance of the other two groups is singular
        // but for 1 part in 10^9, so one of them has to be left out. The value is from mpmath, with 40 digits
        SurvivalTime[] fast = [.. Enumerable.Range(0, 20_000).Select(i => SurvivalTime.EventAt(2 * i + 3))];
        SurvivalTime[] slow = [.. Enumerable.Range(0, 20_000).Select(i => SurvivalTime.EventAt(4 * i + 4))];

        Assert.Equal(53315.31366655291, HypothesisTest.LogRank([fast, slow, Read("1")]).Statistic, 1e-7);
        Assert.Equal(53315.31366655291, HypothesisTest.LogRank([Read("1"), slow, fast]).Statistic, 1e-7);
    }

    [Fact]
    public void LogRank_WhenThereIsNothingToCompare_SaysWhy()
    {
        var noEvents = Assert.Throws<CalculationException>(() => HypothesisTest.LogRank([Read("1+"), Read("2+ 3+")]));
        Assert.Contains("No event", noEvents.Message);

        var atOnce = Assert.Throws<CalculationException>(() => HypothesisTest.LogRank([Read("1+ 2 2"), Read("2")]));
        Assert.Contains("at the same time, 2", atOnce.Message);

        // censored at the time of the first event still counts, and before it does not
        Assert.Equal(0.5, HypothesisTest.LogRank([Read("2+"), Read("2 3")]).Statistic, 1e-15);
        var gone = Assert.Throws<CalculationException>(
            () => HypothesisTest.LogRank([Read("2 3"), Read("2 4"), Read("1+ 1+")]));
        Assert.Contains("groups[2]", gone.Message);
    }

    [Fact]
    public void LogRank_WhenGivenBadGroups_NamesThem()
    {
        Assert.Throws<ArgumentException>("groups", () => HypothesisTest.LogRank([First]));
        Assert.Throws<ArgumentException>("groups[1]", () => HypothesisTest.LogRank([First, []]));
    }

    [Fact]
    public void LogRank_WhenGroupsHaveTheSameRisk_IsSmallAsOftenAsItSays()
    {
        const int Samples = 2_000;
        var random = new Random(5);
        var small = Enumerable.Range(0, Samples).Count(
            _ => HypothesisTest.LogRank([Exponential(random, 50), Exponential(random, 50)]).PValue <= 0.05);

        // 5%, and the share of 2,000 samples has a standard deviation of 0.5%
        Assert.InRange(small / (double)Samples, 0.035, 0.07);
    }
}
