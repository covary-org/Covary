using Covary.Numerics.Distributions;
using Covary.Numerics.HypothesisTests;
using Covary.Numerics.Predictions;
using Covary.Numerics.Regression;
using Covary.Numerics.Statistics;

namespace Covary.Numerics.Tests.Predictions;

public class RocCurveTests
{
    [Fact]
    public void Of_WhenGivenWorkedExample_CountsThePairs()
    {
        // of the 6 pairs, 0.8 beats all three nos and 0.4 beats two of them, so the AUC is 5/6
        var curve = RocCurve.Of([0.1, 0.4, 0.3, 0.8, 0.5], [false, true, false, true, false]);

        Assert.Equal(5 / 6.0, curve.Auc, 1e-15);
        Assert.Equal(2 / 3.0, curve.Gini, 1e-15);
        Assert.Equal(
            [
                new RocPoint(double.PositiveInfinity, 0, 0),
                new RocPoint(0.8, 0, 0.5),
                new RocPoint(0.5, 1 / 3.0, 0.5),
                new RocPoint(0.4, 1 / 3.0, 1),
                new RocPoint(0.3, 2 / 3.0, 1),
                new RocPoint(0.1, 1, 1),
            ],
            curve.Points);
    }

    [Fact]
    public void Of_WhenScoresTie_CountsHalfAndMovesOnce()
    {
        // the pairs of (2, 3) and (1, 2) are a half, a win, a win and a win
        var curve = RocCurve.Of([2, 3, 1, 2], [true, true, false, false]);

        Assert.Equal(3.5 / 4, curve.Auc);
        Assert.Equal(new RocPoint(2, 0.5, 1), curve.Points[2]);
        Assert.Equal(4, curve.Points.Count);

        Assert.Equal(0.5, RocCurve.Of([7, 7, 7], [true, false, false]).Auc);
    }

    [Fact]
    public void Auc_ForSmallSamplesWithTies_IsTheShareOfPairsWon()
    {
        var random = new Random(1);
        for (var sample = 0; sample < 500; sample++)
        {
            var (scores, y) = Sample(random, random.Next(2, 30), levels: random.Next(1, 12));
            var curve = RocCurve.Of(scores, y);

            // in halves, so that the count is a whole number
            var (won, pairs) = (0, 0);
            foreach (var (yes, _) in scores.Zip(y).Where(point => point.Second))
            {
                foreach (var (no, _) in scores.Zip(y).Where(point => !point.Second))
                {
                    won += 1 + Math.Sign(yes - no);
                    pairs += 2;
                }
            }

            Assert.Equal((double)won / pairs, curve.Auc, 1e-15);

            // the trapezium rule, along the points
            var area = curve.Points.Zip(curve.Points.Skip(1), (a, b) =>
                (b.FalsePositiveRate - a.FalsePositiveRate) * (a.TruePositiveRate + b.TruePositiveRate) / 2).Sum();
            Assert.Equal(area, curve.Auc, 1e-14);

            double[] yeses = [.. scores.Where((_, i) => y[i])];
            double[] nos = [.. scores.Where((_, i) => !y[i])];
            var u = HypothesisTest.MannWhitney(yeses, nos).Statistic;
            Assert.Equal(u / yeses.Length / nos.Length, curve.Auc, 1e-14);
        }
    }

    [Theory]
    [InlineData(1e-100)]
    [InlineData(1e-6)]
    [InlineData(1)]
    [InlineData(1e6)]
    [InlineData(1e100)]
    public void Auc_WhenOnlyTheOrderIsTheSame_DoesNotChange(double unit)
    {
        var random = new Random(2);
        var (scores, y) = Sample(random, count: 200, levels: 40);
        var curve = RocCurve.Of(scores, y);
        var interval = curve.ConfidenceIntervalForAuc(0.95);

        var scaled = RocCurve.Of([.. scores.Select(score => unit * score)], y);
        var curved = RocCurve.Of([.. scores.Select(score => Math.Exp(score / 10) - 1e3)], y);
        Assert.Equal((curve.Auc, interval), (scaled.Auc, scaled.ConfidenceIntervalForAuc(0.95)));
        Assert.Equal((curve.Auc, interval), (curved.Auc, curved.ConfidenceIntervalForAuc(0.95)));

        // the other way round, a pair that was won is lost
        var swapped = RocCurve.Of(scores, [.. y.Select(value => !value)]);
        var other = swapped.ConfidenceIntervalForAuc(0.95);
        Assert.Equal(1 - curve.Auc, swapped.Auc, 1e-15);
        Assert.Equal(1 - interval.Upper, other.Lower, 1e-14);
        Assert.Equal(1 - interval.Lower, other.Upper, 1e-14);

        var order = Enumerable.Range(0, y.Length).ToArray();
        random.Shuffle(order);
        var shuffled = RocCurve.Of([.. order.Select(i => scores[i])], [.. order.Select(i => y[i])]);
        Assert.Equal(curve.Auc, shuffled.Auc);
        Assert.Equal(curve.Points, shuffled.Points);
        Assert.Equal(interval.Lower, shuffled.ConfidenceIntervalForAuc(0.95).Lower, 1e-14);
    }

    [Fact]
    public void ConfidenceIntervalForAuc_WhenGivenWorkedExample_UsesDeLongsVariance()
    {
        // 2, 4 and 6 beat 1, 2 and 3 of the nos 1, 3 and 5, or 1/3, 2/3 and 1 of them, with a variance of 1/9
        // 1, 3 and 5 lose to 3, 2 and 1 of the yeses, with the same variance
        // so the variance of the area 2/3 is 1/9 / 3 + 1/9 / 3 = 2/27, and its odds are 2
        var interval = RocCurve.Of([2, 4, 6, 1, 3, 5], [true, true, true, false, false, false])
            .ConfidenceIntervalForAuc(0.95);

        var margin = 1.959963984540054 * Math.Sqrt(2 / 27.0) / (2 / 9.0);
        Assert.Equal(1 / (1 + Math.Exp(margin) / 2), interval.Lower, 1e-14);
        Assert.Equal(1 / (1 + Math.Exp(-margin) / 2), interval.Upper, 1e-14);
        Assert.Equal(0.95, interval.Confidence);
    }

    [Fact]
    public void ConfidenceIntervals_ForSmallSamplesWithTies_AgreeWithEveryPair()
    {
        const double z = 1.6448536269514722; // for 90%
        var random = new Random(3);
        var (refusedAreas, refusedDifferences) = (0, 0);
        for (var sample = 0; sample < 300; sample++)
        {
            var (first, y) = Sample(random, random.Next(8, 40), levels: random.Next(3, 12));
            double[] second = [.. first.Select(score => score + random.Next(-2, 3))];
            var (yeses, nos) = SharesWon(first, y);
            var (otherYeses, otherNos) = SharesWon(second, y);

            var auc = yeses.Average();
            var error = DeLongsError(yeses, nos);
            var passes = HasEnoughLostPairs(yeses, nos);
            if (passes && error > 1e-9)
            {
                var interval = RocCurve.Of(first, y).ConfidenceIntervalForAuc(0.9);
                var odds = auc / (1 - auc);
                var factor = Math.Exp(z * error / (auc * (1 - auc)));
                Assert.Equal(odds / factor / (1 + odds / factor), interval.Lower, 1e-12);
                Assert.Equal(odds * factor / (1 + odds * factor), interval.Upper, 1e-12);
            }
            else
            {
                Assert.Throws<CalculationException>(() => RocCurve.Of(first, y).ConfidenceIntervalForAuc(0.9));
                refusedAreas++;
            }

            var difference = auc - otherYeses.Average();
            var errorOfDifference = DeLongsError(
                [.. yeses.Zip(otherYeses, (a, b) => a - b)], [.. nos.Zip(otherNos, (a, b) => a - b)]);
            if ((passes || HasEnoughLostPairs(otherYeses, otherNos)) && errorOfDifference > 1e-9)
            {
                var interval = RocCurve.ConfidenceIntervalForDifference(first, second, y, 0.9);
                Assert.Equal(difference - z * errorOfDifference, interval.Lower, 1e-12);
                Assert.Equal(difference + z * errorOfDifference, interval.Upper, 1e-12);
            }
            else
            {
                Assert.Throws<CalculationException>(
                    () => RocCurve.ConfidenceIntervalForDifference(first, second, y, 0.9));
                refusedDifferences++;
            }
        }

        // these samples are small, so many have fewer lost pairs than yeses, or than nos
        Assert.Equal((93, 78), (refusedAreas, refusedDifferences));
    }

    [Fact]
    public void ConfidenceIntervals_WhenComputedWithManyDigits_AgreeWithMpmath()
    {
        // from the definition with every pair, in mpmath with 50 digits
        double[] first = [0.6, 0.7, 0.4, 0.9, 0.4, 0.75, 0.1, 0.8, 0.3, 0.5];
        double[] second = [0.3, 0.6, 0.6, 0.7, 0.2, 0.8, 0.1, 0.4, 0.4, 0.5];
        bool[] y = [false, true, false, true, true, false, false, true, false, true];

        var interval = RocCurve.Of(first, y).ConfidenceIntervalForAuc(0.95);
        var difference = RocCurve.ConfidenceIntervalForDifference(first, second, y, 0.95);

        Assert.Equal(0.36981163528322853, interval.Lower, 1e-14);
        Assert.Equal(0.95539835897946069, interval.Upper, 1e-14);
        Assert.Equal(-0.10679130223323983, difference.Lower, 1e-14);
        Assert.Equal(0.54679130223323983, difference.Upper, 1e-14);
    }

    [Theory]
    [InlineData(0.5, 1, 30, 30, 0.94, 0.98, 0)]
    [InlineData(0.8, 1, 50, 450, 0.93, 0.97, 0)]
    [InlineData(0.8, 3, 50, 450, 0.93, 0.97, 0)]
    [InlineData(0.98, 1, 200, 200, 0.92, 0.96, 1)]
    [InlineData(0.95, 1, 10, 100, 0.65, 0.77, 1834)] // the remarks warn of this one
    public void ConfidenceIntervalForAuc_ForNormalScores_ContainsTheTrueArea(
        double auc, double deviationOfYes, int yeses, int nos, double least, double most, int beyondLimit)
    {
        // a yes minus a no has a variance of deviation^2 + 1, and is above 0 with the probability auc
        var mean = Math.Sqrt(deviationOfYes * deviationOfYes + 1) * Normal.Standard.Quantile(auc);
        const int samples = 2000;
        var random = new Random(4);
        bool[] y = [.. Enumerable.Repeat(true, yeses), .. Enumerable.Repeat(false, nos)];

        var (contained, refused) = (0, 0);
        for (var sample = 0; sample < samples; sample++)
        {
            double[] scores = [.. y.Select(value =>
                Normal.Standard.Sample(random) * (value ? deviationOfYes : 1) + (value ? mean : 0))];
            var curve = RocCurve.Of(scores, y);
            if (Math.Min(curve.Auc, 1 - curve.Auc) * Math.Min(yeses, nos) < 1 - 1e-9)
            {
                Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalForAuc(0.95));
                refused++;
                continue;
            }

            var interval = curve.ConfidenceIntervalForAuc(0.95);
            if (interval.Lower <= auc && auc <= interval.Upper) contained++;
        }

        Assert.Equal(beyondLimit, refused);
        Assert.InRange(contained / (double)(samples - refused), least, most);
    }

    [Theory]
    [InlineData(0.7, 0.7, 50, 250, 0.93, 0.97)]
    [InlineData(0.9, 0.8, 50, 250, 0.93, 0.97)]
    [InlineData(0.95, 0.6, 10, 1000, 0.88, 0.94)] // the remarks warn of this one
    public void ConfidenceIntervalForDifference_ForNormalScores_ContainsTheTrueDifference(
        double auc, double other, int yeses, int nos, double least, double most)
    {
        // both scores share half of their variance, as two models of the same points do
        var mean = Math.Sqrt(2) * Normal.Standard.Quantile(auc);
        var otherMean = Math.Sqrt(2) * Normal.Standard.Quantile(other);
        var random = new Random(6);
        bool[] y = [.. Enumerable.Range(0, yeses + nos).Select(i => i < yeses)];

        var contained = 0;
        for (var sample = 0; sample < 700; sample++)
        {
            double[] shared = [.. y.Select(_ => Normal.Standard.Sample(random))];
            double[] Scores(double meanOfYes) => [.. y.Select((value, i) =>
                (shared[i] + Normal.Standard.Sample(random)) / Math.Sqrt(2) + (value ? meanOfYes : 0))];
            var interval = RocCurve.ConfidenceIntervalForDifference(Scores(mean), Scores(otherMean), y, 0.95);
            if (interval.Lower <= auc - other && auc - other <= interval.Upper) contained++;
        }

        Assert.InRange(contained / 700.0, least, most);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(10, 10)]
    [InlineData(49, 49)]
    [InlineData(3, 7)]
    [InlineData(10, 1000)]
    [InlineData(1000, 1000)]
    public void ConfidenceIntervals_OnBothSidesOfTheLimit_AnswerOrThrow(int yeses, int nos)
    {
        // the area is 1 - 1 / yeses if one yes is below every no, and all others above. That is on the limit, such as
        // 0.9 for 10 yeses. If it equals the lowest no, half a pair less is lost
        foreach (var unit in UnitSizes.Units)
        {
            foreach (var sign in new[] { 1, -1 })
            {
                foreach (var yesIsFewer in new[] { true, false })
                {
                    bool[] y = [.. Enumerable.Range(0, yeses + nos).Select(i => i < yeses == yesIsFewer)];
                    double[] Scores(double lowest) => [lowest * sign * unit, .. Enumerable.Repeat(
                        (nos + 1) * sign * unit, yeses - 1), .. Enumerable.Range(1, nos).Select(i => i * sign * unit)];

                    var interval = RocCurve.Of(Scores(0), y).ConfidenceIntervalForAuc(0.95);
                    Assert.True(0 < interval.Lower && interval.Lower < interval.Upper && interval.Upper < 1);

                    var curve = RocCurve.Of(Scores(1), y);
                    Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalForAuc(0.95));

                    // for a difference, one of the two has to be inside, and either may be above or below 0.5
                    double[] mirrored = [.. Scores(0).Select(score => -score)];
                    foreach (var inside in new[] { Scores(0), mirrored })
                    {
                        RocCurve.ConfidenceIntervalForDifference(inside, Scores(1), y, 0.95);
                        RocCurve.ConfidenceIntervalForDifference(Scores(1), inside, y, 0.95);
                    }

                    double[] mirroredOutside = [.. Scores(1).Select(score => -score)];
                    foreach (var outside in new[] { Scores(1.5), mirroredOutside })
                    {
                        Assert.Throws<CalculationException>(
                            () => RocCurve.ConfidenceIntervalForDifference(Scores(1), outside, y, 0.95));
                    }
                }
            }
        }
    }

    [Fact]
    public void ConfidenceIntervals_WhenNothingShowsHowFarOffTheyAre_Throw()
    {
        bool[] y = [false, false, false, true, true, true];
        double[] good = [1, 3, 5, 2, 4, 6];
        double[] separated = [1, 2, 3, 4, 5, 6];
        double[] equal = [1, 1, 1, 1, 1, 1];

        var error = Assert.Throws<CalculationException>(() => RocCurve.Of(separated, y).ConfidenceIntervalForAuc(0.95));
        Assert.StartsWith("The AUC is 1, too near 0 or 1 for an interval from 3 yeses and 3 nos.", error.Message);
        error = Assert.Throws<CalculationException>(() => RocCurve.Of(equal, y).ConfidenceIntervalForAuc(0.95));
        Assert.StartsWith("All scores are equal", error.Message);

        // one yes shows nothing about how much the yeses vary, even at an AUC of a half
        Assert.Throws<CalculationException>(
            () => RocCurve.Of([1, 3, 2], [false, false, true]).ConfidenceIntervalForAuc(0.95));

        // two scores that are both beyond the limit, one on each side
        error = Assert.Throws<CalculationException>(
            () => RocCurve.ConfidenceIntervalForDifference(separated, [6, 5, 4, 3, 2, 1], y, 0.95));
        Assert.StartsWith("The AUCs are 1 and 0, both too near 0 or 1", error.Message);

        // the share of pairs won is 1/2 higher for every yes, and for every no
        error = Assert.Throws<CalculationException>(
            () => RocCurve.ConfidenceIntervalForDifference(separated, equal, y, 0.95));
        Assert.StartsWith("The two areas differ by 0.5", error.Message);

        // the same order
        error = Assert.Throws<CalculationException>(
            () => RocCurve.ConfidenceIntervalForDifference(good, [10, 30, 50, 20, 40, 60], y, 0.95));
        Assert.StartsWith("The two areas differ by 0", error.Message);
    }

    [Fact]
    public void Of_WhenGivenBadArguments_ThrowsNamingThem()
    {
        var error = Assert.Throws<ArgumentException>("scores", () => RocCurve.Of([1, double.NaN], [true, false]));
        Assert.Contains("scores[1] is NaN", error.Message);
        Assert.Throws<ArgumentException>("scores", () => RocCurve.Of([1, double.PositiveInfinity], [true, false]));
        Assert.Throws<ArgumentException>("scores", () => RocCurve.Of([], []));
        Assert.Throws<ArgumentException>("y", () => RocCurve.Of([1, 2], [true]));
        Assert.Throws<ArgumentException>("y", () => RocCurve.Of([1, 2], [true, true]));
        Assert.Throws<ArgumentException>("y", () => RocCurve.Of([1, 2], [false, false]));

        bool[] y = [true, false];
        Assert.Throws<ArgumentException>(
            "second", () => RocCurve.ConfidenceIntervalForDifference([1, 2], [1, double.NaN], y, 0.95));
        Assert.Throws<ArgumentException>(
            "y", () => RocCurve.ConfidenceIntervalForDifference([1, 2], [1, 2, 3], y, 0.95));
        Assert.Throws<ArgumentException>(
            "y", () => RocCurve.ConfidenceIntervalForDifference([1, 2], [2, 1], [true, true], 0.95));
        foreach (var confidence in new[] { 0, 1, double.NaN })
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                "confidence", () => RocCurve.Of([1, 2], y).ConfidenceIntervalForAuc(confidence));
            Assert.Throws<ArgumentOutOfRangeException>(
                "confidence", () => RocCurve.ConfidenceIntervalForDifference([1, 2], [2, 1], y, confidence));
        }
    }

    [Fact]
    public void Of_AfterCrossValidation_TakesItsPredictions()
    {
        double[] x = [.. Enumerable.Range(0, 60).Select(i => i / 10.0)];
        var random = new Random(5);
        bool[] y = [.. x.Select(value => random.NextDouble() < 1 / (1 + Math.Exp(3 - value)))];

        var predictions = CrossValidation.Predict<bool>(
            x, y, folds: 5, new Random(1), (x, y) => LogisticRegression.Fit(x, y).Predict);

        Assert.InRange(RocCurve.Of(predictions, y).Auc, 0.7, 1);
    }

    /// <summary>Scores that are whole numbers, so many are equal, with at least one yes and one no.</summary>
    private static (double[] Scores, bool[] Y) Sample(Random random, int count, int levels)
    {
        var share = random.NextDouble();
        bool[] y = [true, false, .. Enumerable.Range(2, count - 2).Select(_ => random.NextDouble() < share)];

        return ([.. y.Select(value => (double)random.Next(levels) + (value ? 1 : 0))], y);
    }

    /// <summary>The share of the nos that each yes beats, and of the yeses that beat each no, by every pair.</summary>
    private static (double[] Yeses, double[] Nos) SharesWon(double[] scores, bool[] y)
    {
        double[] yeses = [.. scores.Where((_, i) => y[i])];
        double[] nos = [.. scores.Where((_, i) => !y[i])];
        static double Won(double yes, double no) => (1 + Math.Sign(yes - no)) / 2.0;

        return ([.. yeses.Select(yes => nos.Average(no => Won(yes, no)))],
            [.. nos.Select(no => yeses.Average(yes => Won(yes, no)))]);
    }

    /// <summary>The limit of the summary, with room for rounding, as lost pairs come in halves.</summary>
    private static bool HasEnoughLostPairs(double[] yeses, double[] nos)
    {
        var auc = yeses.Average();
        var lost = Math.Min(auc, 1 - auc) * yeses.Length * nos.Length;

        return lost > Math.Max(yeses.Length, nos.Length) - 0.25;
    }

    /// <summary>The root of variance / yeses + variance / nos, by DeLong, DeLong and Clarke-Pearson.</summary>
    private static double DeLongsError(double[] yeses, double[] nos)
    {
        static double VarianceOfMean(double[] shares)
        {
            var mean = shares.Average();

            return shares.Sum(share => (share - mean) * (share - mean)) / (shares.Length - 1) / shares.Length;
        }

        return Math.Sqrt(VarianceOfMean(yeses) + VarianceOfMean(nos));
    }
}
