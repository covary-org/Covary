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
        // 3 beats 1 and 2, and 5 beats all of 1, 2 and 4, so the yeses win 2/3 and 1, with a variance of 1/18
        // 1, 2 and 4 lose to 2, 2 and 1 of the 2 yeses, or 1, 1 and 1/2, with a variance of 1/12
        // the variance of the area 5/6 is 1/18 / 2 + 1/12 / 3 = 1/18
        var interval = RocCurve.Of([3, 5, 1, 2, 4], [true, true, false, false, false]).ConfidenceIntervalForAuc(0.95);

        var margin = 1.959963984540054 * Math.Sqrt(1 / 18.0) / (5 / 36.0);
        Assert.Equal(1 / (1 + Math.Exp(margin) / 5), interval.Lower, 1e-14);
        Assert.Equal(1 / (1 + Math.Exp(-margin) / 5), interval.Upper, 1e-14);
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
            if (y.Count(value => value) == 1 || y.Count(value => !value) == 1) continue;

            var (yeses, nos) = SharesWon(first, y);
            var (otherYeses, otherNos) = SharesWon(second, y);

            var auc = yeses.Average();
            var error = DeLongsError(yeses, nos);
            if (error > 1e-9)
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
            if (errorOfDifference > 1e-9)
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

        // only where no yes and no no differs from the others
        Assert.Equal((3, 1), (refusedAreas, refusedDifferences));
    }

    [Fact]
    public void ConfidenceIntervals_WhenComputedWithManyDigits_AgreeWithMpmath()
    {
        // from the definition with every pair, in mpmath with 50 digits
        double[] first = [0.2, 0.7, 0.4, 0.9, 0.4, 0.6, 0.1, 0.8, 0.3, 0.5];
        double[] second = [0.3, 0.6, 0.6, 0.7, 0.2, 0.8, 0.1, 0.4, 0.4, 0.5];
        bool[] y = [false, true, false, true, true, false, false, true, false, true];

        var interval = RocCurve.Of(first, y).ConfidenceIntervalForAuc(0.95);
        var difference = RocCurve.ConfidenceIntervalForDifference(first, second, y, 0.95);

        Assert.Equal(0.50487155002642793, interval.Lower, 1e-14);
        Assert.Equal(0.98756788675721602, interval.Upper, 1e-14);
        Assert.Equal(0.075586402511835461, difference.Lower, 1e-14);
        Assert.Equal(0.60441359748816454, difference.Upper, 1e-14);
    }

    [Theory]
    [InlineData(0.5, 30, 30, 0.94, 0.98, 0)]
    [InlineData(0.8, 50, 450, 0.93, 0.97, 0)]
    [InlineData(0.99, 200, 200, 0.92, 0.96, 0)]
    [InlineData(0.99, 10, 1000, 0.70, 0.78, 8)] // the remarks warn of this one
    public void ConfidenceIntervalForAuc_ForNormalScores_ContainsTheTrueArea(
        double auc, int yeses, int nos, double least, double most, int separated)
    {
        // a yes minus a no has a variance of 2, and is above 0 with the probability auc
        var mean = Math.Sqrt(2) * Normal.Standard.Quantile(auc);
        var random = new Random(4);
        bool[] y = [.. Enumerable.Repeat(true, yeses), .. Enumerable.Repeat(false, nos)];

        var (contained, refused) = (0, 0);
        for (var sample = 0; sample < 700; sample++)
        {
            double[] scores = [.. y.Select(value => Normal.Standard.Sample(random) + (value ? mean : 0))];
            var curve = RocCurve.Of(scores, y);
            if (curve.Auc == 1)
            {
                Assert.Throws<CalculationException>(() => curve.ConfidenceIntervalForAuc(0.95));
                refused++;
                continue;
            }

            var interval = curve.ConfidenceIntervalForAuc(0.95);
            if (interval.Lower <= auc && auc <= interval.Upper) contained++;
        }

        Assert.Equal(separated, refused);
        Assert.InRange(contained / (700.0 - refused), least, most);
    }

    [Theory]
    [InlineData(0.7, 0.7)]
    [InlineData(0.9, 0.8)]
    public void ConfidenceIntervalForDifference_ForNormalScores_ContainsTheTrueDifference(double auc, double other)
    {
        // both scores share half of their variance, as two models of the same points do
        var mean = Math.Sqrt(2) * Normal.Standard.Quantile(auc);
        var otherMean = Math.Sqrt(2) * Normal.Standard.Quantile(other);
        var random = new Random(6);
        bool[] y = [.. Enumerable.Range(0, 300).Select(i => i < 50)];

        var contained = 0;
        for (var sample = 0; sample < 700; sample++)
        {
            double[] shared = [.. y.Select(_ => Normal.Standard.Sample(random))];
            double[] Scores(double meanOfYes) => [.. y.Select((value, i) =>
                (shared[i] + Normal.Standard.Sample(random)) / Math.Sqrt(2) + (value ? meanOfYes : 0))];
            var interval = RocCurve.ConfidenceIntervalForDifference(Scores(mean), Scores(otherMean), y, 0.95);
            if (interval.Lower <= auc - other && auc - other <= interval.Upper) contained++;
        }

        Assert.InRange(contained / 700.0, 0.93, 0.97);
    }

    [Fact]
    public void ConfidenceIntervals_WhenNothingShowsHowFarOffTheyAre_Throw()
    {
        bool[] y = [false, false, true, true];

        // separated, all equal, and a single yes
        Assert.Throws<CalculationException>(() => RocCurve.Of([1, 2, 3, 4], y).ConfidenceIntervalForAuc(0.95));
        Assert.Throws<CalculationException>(() => RocCurve.Of([4, 3, 2, 1], y).ConfidenceIntervalForAuc(0.95));
        Assert.Throws<CalculationException>(() => RocCurve.Of([1, 1, 1, 1], y).ConfidenceIntervalForAuc(0.95));
        var error = Assert.Throws<CalculationException>(
            () => RocCurve.Of([1, 3, 2, 4], [false, false, true, false]).ConfidenceIntervalForAuc(0.95));
        Assert.Equal("At least two yeses and two nos are required, but there are 1 and 3", error.Message);

        // the same order, and a perfect score beside one that says nothing
        Assert.Throws<CalculationException>(
            () => RocCurve.ConfidenceIntervalForDifference([1, 3, 2, 4], [10, 30, 20, 40], y, 0.95));
        Assert.Throws<CalculationException>(
            () => RocCurve.ConfidenceIntervalForDifference([1, 2, 3, 4], [1, 1, 1, 1], y, 0.95));

        // one pair in the other order is enough
        var interval = RocCurve.Of([1, 3, 2, 4], y).ConfidenceIntervalForAuc(0.95);
        Assert.InRange(interval.Lower, 0, 0.75);
        Assert.InRange(interval.Upper, 0.75, 1);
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
