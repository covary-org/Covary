using Covary.Numerics.Distributions;
using Covary.Numerics.Predictions;
using Covary.Numerics.Regression;
using Covary.Numerics.Statistics;

namespace Covary.Numerics.Tests.Predictions;

public class CalibrationTests
{
    [Fact]
    public void WithEqualCounts_WhenGivenWorkedExample_ComparesEachGroup()
    {
        // the lower three have a mean of 0.2 and one yes, and the upper three a mean of 0.7 and two
        var table = Calibration.WithEqualCounts(
            [0.9, 0.1, 0.5, 0.2, 0.7, 0.3], [true, false, false, true, true, false], groups: 2);

        Assert.Equal(2, table.Length);
        Assert.Equal((1, 3), (table[0].Yeses, table[0].Count));
        Assert.Equal((2, 3), (table[1].Yeses, table[1].Count));
        Assert.Equal(0.2, table[0].MeanPrediction, 1e-15);
        Assert.Equal(0.7, table[1].MeanPrediction, 1e-15);
        Assert.Equal(1 / 3.0, table[0].ActualShare);
    }

    [Fact]
    public void WithEqualCounts_WhenGivenOneGroup_IsCalibrationInTheLarge()
    {
        var group = Assert.Single(Calibration.WithEqualCounts([0, 0.5, 1, 0.5], [false, true, true, true], groups: 1));

        Assert.Equal(new CalibrationGroup(0.5, 3, 4), group);
        Assert.Equal(0.75, group.ActualShare);
    }

    [Fact]
    public void WithEqualCounts_WhenAllDiffer_GivesCountsOneApart()
    {
        for (var count = 1; count <= 40; count++)
        {
            double[] predictions = [.. Enumerable.Range(0, count).Select(i => i / 100.0)];
            for (var groups = 1; groups <= count; groups++)
            {
                var counts = Calibration.WithEqualCounts(predictions, new bool[count], groups)
                    .Select(group => group.Count).ToArray();

                Assert.Equal(count, counts.Sum());
                Assert.InRange(counts.Max() - counts.Min(), 0, 1);
            }
        }
    }

    [Fact]
    public void WithEqualCounts_WhenPredictionsTie_KeepsThemTogetherInEveryOrder()
    {
        // half of the points have one prediction, and the rest share out the other two groups
        double[] predictions = [0, 0, 0, 0, 0, 0, 0.1, 0.2, 0.2, 0.3, 0.4, 0.5];
        bool[] y = [true, false, false, false, false, false, false, true, false, true, false, true];
        CalibrationGroup[] expected = Calibration.WithEqualCounts(predictions, y, groups: 3);
        Assert.Equal([6, 3, 3], expected.Select(group => group.Count));
        Assert.Equal([1, 1, 2], expected.Select(group => group.Yeses));

        var random = new Random(1);
        for (var shuffle = 0; shuffle < 50; shuffle++)
        {
            var order = Enumerable.Range(0, y.Length).ToArray();
            random.Shuffle(order);
            Assert.Equal(
                expected,
                Calibration.WithEqualCounts(
                    [.. order.Select(i => predictions[i])], [.. order.Select(i => y[i])], groups: 3));
        }

        // there are six different predictions, so six groups and no more
        Assert.Equal([6, 1, 2, 1, 1, 1],
            Calibration.WithEqualCounts(predictions, y, groups: 6).Select(group => group.Count));
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            "groups", () => Calibration.WithEqualCounts(predictions, y, groups: 7));
        Assert.Contains("Only 6 predictions are different", error.Message);
    }

    [Fact]
    public void WithCuts_WhenAPredictionIsOnACut_PutsItBelow()
    {
        var table = Calibration.WithCuts(
            [0, 0.01, 0.010000001, 0.05, 0.9, 1], [false, true, false, true, true, true], [0.01, 0.05, 0.5]);

        Assert.Equal([2, 2, 0, 2], table.Select(group => group.Count));
        Assert.Equal([1, 1, 0, 2], table.Select(group => group.Yeses));
        Assert.Equal(0.005, table[0].MeanPrediction, 1e-17);
        Assert.True(double.IsNaN(table[2].MeanPrediction) && double.IsNaN(table[2].ActualShare));

        // no cuts leave one group
        Assert.Equal(6, Assert.Single(Calibration.WithCuts([0, 0, 0, 0, 0, 0], new bool[6], [])).Count);
    }

    [Fact]
    public void Tables_WhenGivenScikitLearnsSamples_AgreeWithIt()
    {
        // 100 predictions without ties, and a yes with their probability. The shares and means are those of
        // calibration_curve in scikit-learn 1.10.0, with strategy="quantile" and then "uniform", and n_bins=5
        double[] predictions = [.. Enumerable.Range(0, 100).Select(i => i * 37 % 101 / 101.0)];
        bool[] y = [.. predictions.Select((p, i) => i * 53 % 97 / 97.0 < p)];

        var counts = Calibration.WithEqualCounts(predictions, y, groups: 5);
        var widths = Calibration.WithCuts(predictions, y, [0.2, 0.4, 0.6, 0.8]);

        AssertClose([0.3, 0.25, 0.4, 0.6, 0.95], counts.Select(group => group.ActualShare));
        AssertClose(
            [0.09405940594059406, 0.2920792079207921, 0.4900990099009902, 0.696039603960396, 0.8960396039603962],
            counts.Select(group => group.MeanPrediction));
        AssertClose(
            [0.2857142857142857, 0.25, 0.4, 0.631578947368421, 0.95],
            widths.Select(group => group.ActualShare));
        AssertClose(
            [0.09900990099009903, 0.3019801980198021, 0.5000000000000001, 0.7014069828035435, 0.8960396039603962],
            widths.Select(group => group.MeanPrediction));

        static void AssertClose(double[] expected, IEnumerable<double> actual)
        {
            Assert.Equal(expected.Length, actual.Count());
            foreach (var (right, ours) in expected.Zip(actual)) Assert.Equal(right, ours, 1e-14);
        }
    }

    [Fact]
    public void LogisticRegression_OfTheLogOdds_GivesTheCalibrationSlope()
    {
        // the true log odds are half of the predicted ones, so the slope is 1/2. The remarks promise this
        var random = new Random(2);
        var curve = new Logistic(0, 1);
        double[] logOdds = [.. Enumerable.Range(0, 5000).Select(_ => 4 * random.NextDouble() - 2)];
        double[] predictions = [.. logOdds.Select(curve.CumulativeProbability)];
        bool[] y = [.. logOdds.Select(z => random.NextDouble() < curve.CumulativeProbability(z / 2))];

        var fit = LogisticRegression.Fit([.. predictions.Select(curve.Quantile)], y);
        var slope = fit.ConfidenceIntervalForSlope(input: 0, confidence: 0.99);

        Assert.InRange(0.5, slope.Lower, slope.Upper);
        Assert.InRange(slope.Upper, 0.5, 0.8);
    }

    [Fact]
    public void Tables_WhenGivenBadArguments_ThrowNamingThem()
    {
        bool[] y = [true, false];
        foreach (var p in new[] { -1e-300, 1.0000000000000002, 2 })
        {
            var error = Assert.Throws<ArgumentException>(
                "predictions", () => Calibration.WithEqualCounts([0.5, p], y, groups: 1));
            Assert.Contains($"predictions[1] is {p}, but must be from 0 to 1", error.Message);
            Assert.Throws<ArgumentException>("predictions", () => Calibration.WithCuts([0.5, p], y, []));
        }

        Assert.Throws<ArgumentException>("predictions", () => Calibration.WithEqualCounts([0, double.NaN], y, 1));
        Assert.Throws<ArgumentException>("predictions", () => Calibration.WithEqualCounts([], [], 1));
        Assert.Throws<ArgumentException>("y", () => Calibration.WithEqualCounts([0.5], y, 1));
        Assert.Throws<ArgumentOutOfRangeException>("groups", () => Calibration.WithEqualCounts([0, 1], y, 0));

        foreach (double[] cuts in new double[][] { [0], [1], [0.2, 0.2], [0.3, 0.2], [double.NaN], [0.1, double.NaN] })
            Assert.Throws<ArgumentException>("cuts", () => Calibration.WithCuts([0, 1], y, cuts));

        // all one answer is fine here
        Assert.Equal(1, Calibration.WithCuts([0.2, 1], [true, true], [0.5])[0].ActualShare);
    }
}
