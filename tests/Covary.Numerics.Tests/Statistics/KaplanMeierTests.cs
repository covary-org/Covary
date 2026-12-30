using Covary.Numerics.Statistics;
using static Covary.Numerics.Tests.Statistics.SurvivalSamples;

namespace Covary.Numerics.Tests.Statistics;

public class KaplanMeierTests
{
    [Fact]
    public void Fit_WhenGivenWorkedExample_MultipliesTheSharesThatGetPast()
    {
        // all 4 are at risk at 1, and 3 get past it. The one censored at 2 has gone by 3, so 2 are left, and 1 of them
        // gets past
        var curve = KaplanMeier.Fit(Read("1 2+ 3 4+"));

        Assert.Equal([(1, 4, 1), (3, 2, 1)], curve.Steps.Select(step => ((int)step.Time, step.AtRisk, step.Events)));
        Assert.Equal(3 / 4.0, curve.Steps[0].ProbabilityAbove, 1e-15);
        Assert.Equal(3 / 8.0, curve.Steps[1].ProbabilityAbove, 1e-15);

        // Greenwood: (3/4)^2 * 1 / (4 * 3) = 3/64, and (3/8)^2 * (1/12 + 1 / (2 * 1)) = 9/64 * 7/12 = 21/256
        Assert.Equal(Math.Sqrt(3 / 64.0), curve.Steps[0].StandardError, 1e-15);
        Assert.Equal(Math.Sqrt(21 / 256.0), curve.Steps[1].StandardError, 1e-15);
    }

    [Fact]
    public void ProbabilityAbove_WhenBetweenEvents_StaysAtTheLastStep()
    {
        var curve = KaplanMeier.Fit(Read("1 2+ 3 4+"));

        double[] times = [double.NegativeInfinity, -1, 0, 0.999, 1, 2, 2.999, 3, 4];
        double[] expected = [1, 1, 1, 1, 0.75, 0.75, 0.75, 0.375, 0.375];
        Assert.Equal(expected, times.Select(curve.ProbabilityAbove));
        Assert.Equal(0, curve.StandardErrorAt(0.5));
        Assert.Equal(curve.Steps[0].StandardError, curve.StandardErrorAt(2));
    }

    [Fact]
    public void ProbabilityAbove_WhenAfterTheLastTime_ThrowsUnlessTheCurveIsZero()
    {
        var unknown = KaplanMeier.Fit(Read("1 2+ 3 4+"));
        Assert.Equal(4, unknown.LastTime);
        Assert.Throws<ArgumentOutOfRangeException>("time", () => unknown.ProbabilityAbove(Math.BitIncrement(4.0)));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => unknown.StandardErrorAt(5));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => unknown.ConfidenceIntervalAt(5, 0.95));

        // both at risk at 3 and one of them censored then, so half get past it. Whether they get past 4 is not known
        Assert.Throws<ArgumentOutOfRangeException>("time", () => KaplanMeier.Fit(Read("3 3+")).ProbabilityAbove(4));

        var zero = KaplanMeier.Fit(Read("1 2+ 3"));
        Assert.Equal(0, zero.ProbabilityAbove(3));
        Assert.Equal(0, zero.ProbabilityAbove(double.PositiveInfinity));
        Assert.Equal(0, zero.StandardErrorAt(100));
    }

    [Fact]
    public void Fit_WhenNothingIsCensored_IsOneMinusTheEmpiricalDistribution()
    {
        // S(t) is the share above t, and Greenwood's error becomes that of a proportion, root(S * (1 - S) / n)
        var random = new Random(1);
        foreach (var count in new[] { 1, 2, 30, 5_000 })
        {
            double[] values = [.. Enumerable.Range(0, count).Select(_ => Math.Round(100 * random.NextDouble(), 1))];
            var curve = KaplanMeier.Fit([.. values.Select(SurvivalTime.EventAt)]);

            for (var t = 0.0; t <= 100; t += 2.5)
            {
                var share = values.Count(value => value > t) / (double)count;
                Assert.Equal(share, curve.ProbabilityAbove(t), 1e-13);
                Assert.Equal(Math.Sqrt(share * (1 - share) / count), curve.StandardErrorAt(t), 1e-13);
            }
        }
    }

    [Fact]
    public void Fit_WhenTimesAreTied_FollowsTheDefinition()
    {
        var random = new Random(2);
        for (var repeat = 0; repeat < 200; repeat++)
        {
            var times = Tied(random, random.Next(1, 40), censored: repeat % 5 / 5.0);
            var curve = KaplanMeier.Fit(times);

            for (var t = 0; t <= curve.LastTime; t++)
            {
                // for each time s up to t, the share of those at s or later that do not have the event at s
                var product = 1.0;
                for (var s = 0; s <= t; s++)
                {
                    double left = times.Count(subject => subject.Time >= s);
                    product *= 1 - times.Count(subject => subject.IsEvent && subject.Time == s) / left;
                }

                Assert.Equal(product, curve.ProbabilityAbove(t), 1e-14);
                Assert.Equal(times.Count(subject => subject.Time >= t), curve.AtRisk(t));
            }
        }
    }

    [Fact]
    public void Fit_WhenComparedWithR_Agrees()
    {
        // survfit(Surv(time, event) ~ 1, conf.type = "log-log") of R's survival 3.8.12
        (double Time, int AtRisk, int Events, double Probability, double Error, double Lower, double Upper)[] expected =
        [
            (2, 10, 1, 0.9, 0.09486832980505137, 0.4730092713620506, 0.9852813933673431),
            (3, 9, 2, 0.7, 0.14491376746189438, 0.3287165932797348, 0.8919490412248443),
            (5, 7, 1, 0.6, 0.15491933384829665, 0.2526688970038937, 0.8272209670285116),
            (8, 4, 1, 0.45, 0.17428425057933375, 0.1266884631244855, 0.7344604743279554),
            (9, 2, 1, 0.225, 0.18140079933671735, 0.0135327897890039, 0.5962278563913163),
        ];
        var curve = KaplanMeier.Fit(First);

        Assert.Equal(expected.Length, curve.Steps.Count);
        foreach (var (row, step) in expected.Zip(curve.Steps))
        {
            Assert.Equal((row.Time, row.AtRisk, row.Events), (step.Time, step.AtRisk, step.Events));
            Assert.Equal(row.Probability, step.ProbabilityAbove, 1e-14);
            Assert.Equal(row.Error, step.StandardError, 1e-14);

            var interval = curve.ConfidenceIntervalAt(row.Time, 0.95);
            Assert.Equal(row.Lower, interval.Lower, 1e-14);
            Assert.Equal(row.Upper, interval.Upper, 1e-14);
            Assert.Equal(0.95, interval.Confidence);
        }

        // and with conf.int = 0.8, between two events
        Assert.Equal(0.3766935605049182, curve.ConfidenceIntervalAt(6, 0.8).Lower, 1e-14);
        Assert.Equal(0.7654656616366903, curve.ConfidenceIntervalAt(6, 0.8).Upper, 1e-14);

        // quantile of R gives the times 3 and 8 for these, from 2 to 8, and from 2 with no upper end
        Assert.Equal((3, 8), (curve.Quantile(0.25), curve.Quantile(0.5)));
        Assert.Equal(new ConfidenceInterval(2, 8, 0.95), curve.ConfidenceIntervalForQuantile(0.25, 0.95));
        Assert.Equal(
            new ConfidenceInterval(2, double.PositiveInfinity, 0.95), curve.ConfidenceIntervalForQuantile(0.5, 0.95));
    }

    [Theory]
    [InlineData(1e-100)]
    [InlineData(1e-6)]
    [InlineData(1e6)]
    [InlineData(1e100)]
    public void Fit_WhenOrderOrUnitsChange_GivesTheSameCurve(double unit)
    {
        var curve = KaplanMeier.Fit(First);
        var shuffled = InUnits(First, unit);
        new Random(3).Shuffle(shuffled);
        var changed = KaplanMeier.Fit(shuffled);

        Assert.Equal(curve.Steps.Select(step => step with { Time = step.Time * unit }), changed.Steps);
        Assert.Equal(curve.Quantile(0.5) * unit, changed.Quantile(0.5));
        Assert.Equal(curve.ConfidenceIntervalAt(5, 0.95), changed.ConfidenceIntervalAt(5 * unit, 0.95));
    }

    [Fact]
    public void Quantile_WhenTheCurveIsFlatThere_IsWhereTheFlatPartBegins()
    {
        // the curve is exactly 1/2 from 2 to 3. R takes the middle, 2.5
        Assert.Equal(2, KaplanMeier.Fit(Read("1 2 3 4")).Quantile(0.5));
        Assert.Equal(3, KaplanMeier.Fit(Read("1 2 3 4")).Quantile(0.51));

        // k of the n are gone after k events, so that is where the share k / n is reached, whatever rounding does
        foreach (var n in new[] { 3, 7, 10, 49, 300 })
        {
            var curve = KaplanMeier.Fit([.. Enumerable.Range(1, n).Select(time => SurvivalTime.EventAt(time))]);
            for (var k = 1; k < n; k++)
            {
                Assert.Equal(k, curve.Quantile((double)k / n));
                Assert.Equal(k + 1, curve.Quantile((k + 1e-6) / n));
            }
        }
    }

    [Fact]
    public void Quantile_WhenTheCurveStaysAboveIt_Throws()
    {
        // it falls to 3/8
        var curve = KaplanMeier.Fit(Read("1 2+ 3 4+"));

        Assert.Equal(3, curve.Quantile(0.625));
        var error = Assert.Throws<CalculationException>(() => curve.Quantile(0.626));
        Assert.Contains("0.375 by the last time, 4", error.Message);
    }

    [Fact]
    public void Curve_WhenEverythingIsCensored_StaysAtOneAndHasNoInterval()
    {
        var curve = KaplanMeier.Fit(Read("1+ 2+ 5+"));

        Assert.Empty(curve.Steps);
        Assert.Equal(1, curve.ProbabilityAbove(5));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => curve.ProbabilityAbove(6));
        Assert.Throws<CalculationException>(() => curve.Quantile(0.01));
        Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalForQuantile(0.01, 0.95));

        // two are still at risk at 2, as the one that is censored then had no event by 2
        var error = Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalAt(2, 0.95));
        Assert.Contains("ForProportion(2, 2, 0.95)", error.Message);
    }

    [Fact]
    public void ConfidenceIntervalForQuantile_WhenOnlyTheEndOfTheCurveIsLowEnough_HasNoUpperEnd()
    {
        // S is 1/2 from 1 on, with an interval down to 0.006, and 0 at 2, where there is none. R gives 1 and NA
        var curve = KaplanMeier.Fit(Read("1 2"));

        Assert.Equal(2, curve.Quantile(0.9));
        Assert.Equal(
            new ConfidenceInterval(1, double.PositiveInfinity, 0.95), curve.ConfidenceIntervalForQuantile(0.9, 0.95));
    }

    [Fact]
    public void ConfidenceIntervals_WhenOnlyZeroAndOneAreReached_Throw()
    {
        var curve = KaplanMeier.Fit(Read("3 3"));

        Assert.Equal(3, curve.Quantile(0.5));
        Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalAt(2, 0.95));
        Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalAt(3, 0.95));
        Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalAt(4, 0.95));
        Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalForQuantile(0.5, 0.95));
    }

    [Fact]
    public void ConfidenceIntervals_WhenSamplesAreRepeated_ContainTheTruthAsOftenAsTheySay()
    {
        const int Samples = 2_000;
        var random = new Random(4);
        var (atOne, median) = (0, 0);
        for (var i = 0; i < Samples; i++)
        {
            var curve = KaplanMeier.Fit(Exponential(random, 50));
            if (Contains(curve.ConfidenceIntervalAt(1, 0.95), Math.Exp(-1))) atOne++;
            if (Contains(curve.ConfidenceIntervalForQuantile(0.5, 0.95), Math.Log(2))) median++;
        }

        // 95%, and the share of 2,000 samples has a standard deviation of 0.5%
        Assert.InRange(atOne / (double)Samples, 0.93, 0.97);
        Assert.InRange(median / (double)Samples, 0.93, 0.97);

        static bool Contains(ConfidenceInterval interval, double value) =>
            interval.Lower <= value && value <= interval.Upper;
    }

    [Fact]
    public void Curve_WhenGivenBadArguments_NamesThem()
    {
        var curve = KaplanMeier.Fit(First);

        Assert.Throws<ArgumentException>("times", () => KaplanMeier.Fit([]));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => curve.ProbabilityAbove(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>("time", () => curve.AtRisk(double.NaN));
        foreach (var share in new[] { 0, 1, -0.5, 95, double.NaN })
        {
            Assert.Throws<ArgumentOutOfRangeException>("probability", () => curve.Quantile(share));
            Assert.Throws<ArgumentOutOfRangeException>("confidence", () => curve.ConfidenceIntervalAt(5, share));
            Assert.Throws<ArgumentOutOfRangeException>(
                "probability", () => curve.ConfidenceIntervalForQuantile(share, 0.95));
            Assert.Throws<ArgumentOutOfRangeException>(
                "confidence", () => curve.ConfidenceIntervalForQuantile(0.5, share));
        }
    }
}
